using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Ports;
using System.Text;
using System.Threading;

namespace MiniHomerTool.Core
{
    /// <summary>Кадр бинарного протокола SkyTraq: A0 A1 len(2) payload cs 0D 0A.</summary>
    internal sealed class SkyTraqFrame
    {
        public byte Id;
        public byte[] Payload;
    }

    /// <summary>
    /// Низкоуровневая связь с прибором: COM-порт, разбор потока на NMEA-строки
    /// и бинарные кадры SkyTraq.
    /// </summary>
    internal sealed class SkyTraqLink : IDisposable
    {
        private SerialPort _port;
        private Thread _thread;
        private volatile bool _running;
        private readonly BlockingCollection<SkyTraqFrame> _frames = new BlockingCollection<SkyTraqFrame>(1024);
        private readonly object _writeLock = new object();

        public string PortName { get; private set; }
        public int Baud { get; private set; }
        public bool IsOpen => _port != null && _port.IsOpen;

        /// <summary>Приходит на фоновом потоке.</summary>
        public event Action<string> NmeaLine;

        /// <summary>Порт пропал/закрылся — приходит на фоновом потоке.</summary>
        public event Action<string> LinkLost;

        public void Open(string portName, int baud)
        {
            if (IsOpen)
                throw new InvalidOperationException("Порт уже открыт.");

            PortName = portName;
            Baud = baud;

            var port = new SerialPort(portName, baud, Parity.None, 8, StopBits.One)
            {
                ReadTimeout = 100,
                WriteTimeout = 1500,
                Handshake = Handshake.None
            };
            port.Open();
            port.DiscardInBuffer();
            _port = port;

            _running = true;
            _thread = new Thread(ReadLoop)
            {
                IsBackground = true,
                Name = "SkyTraq reader"
            };
            _thread.Start();
        }

        public void Close()
        {
            _running = false;
            var port = _port;
            _port = null;
            if (port != null)
            {
                try { port.Close(); } catch { /* ignore */ }
                try { port.Dispose(); } catch { /* ignore */ }
            }

            var t = _thread;
            _thread = null;
            if (t != null && t.IsAlive)
            {
                try { t.Join(700); } catch { /* ignore */ }
            }
        }

        public void Send(byte[] payload)
        {
            var port = _port;
            if (port == null || !port.IsOpen)
                throw new InvalidOperationException("Порт не открыт.");

            var frame = new byte[payload.Length + 7];
            frame[0] = 0xA0;
            frame[1] = 0xA1;
            frame[2] = (byte)((payload.Length >> 8) & 0xFF);
            frame[3] = (byte)(payload.Length & 0xFF);
            Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);

            byte cs = 0;
            for (int i = 0; i < payload.Length; i++)
                cs ^= payload[i];

            frame[4 + payload.Length] = cs;
            frame[5 + payload.Length] = 0x0D;
            frame[6 + payload.Length] = 0x0A;

            lock (_writeLock)
                port.Write(frame, 0, frame.Length);
        }

        public void Drain()
        {
            SkyTraqFrame ignored;
            while (_frames.TryTake(out ignored)) { }
        }

        /// <summary>Ждёт кадр, удовлетворяющий условию. null — таймаут.</summary>
        public SkyTraqFrame WaitFrame(int timeoutMs, Func<SkyTraqFrame, bool> match)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < timeoutMs)
            {
                int left = timeoutMs - (int)sw.ElapsedMilliseconds;
                if (left < 1) left = 1;

                SkyTraqFrame frame;
                if (!_frames.TryTake(out frame, left))
                    break;

                if (match == null || match(frame))
                    return frame;
            }

            return null;
        }

        private void ReadLoop()
        {
            int state = 0;          // 0=ожидание, 1=A0, 2=len hi, 3=len lo, 4=payload, 5=cs, 6=CR, 7=LF, 10=NMEA
            int len = 0;
            int idx = 0;
            byte[] buf = null;
            var nmea = new StringBuilder(128);

            var port = _port;
            if (port == null)
                return;

            while (_running)
            {
                int b;
                try
                {
                    b = port.ReadByte();
                }
                catch (TimeoutException)
                {
                    continue;
                }
                catch (Exception ex)
                {
                    if (_running)
                    {
                        var handler = LinkLost;
                        if (handler != null)
                        {
                            try { handler(ex.Message); } catch { /* ignore */ }
                        }
                    }
                    break;
                }

                if (b < 0)
                    continue;

                switch (state)
                {
                    case 0:
                        if (b == 0xA0)
                        {
                            state = 1;
                        }
                        else if (b == '$')
                        {
                            nmea.Clear();
                            nmea.Append('$');
                            state = 10;
                        }
                        break;

                    case 1:
                        if (b == 0xA1) state = 2;
                        else if (b == 0xA0) state = 1;
                        else state = 0;
                        break;

                    case 2:
                        len = b << 8;
                        state = 3;
                        break;

                    case 3:
                        len |= b;
                        if (len <= 0 || len > 4096)
                        {
                            state = 0;
                            break;
                        }
                        buf = new byte[len];
                        idx = 0;
                        state = 4;
                        break;

                    case 4:
                        buf[idx++] = (byte)b;
                        if (idx >= len)
                            state = 5;
                        break;

                    case 5:
                        {
                            byte cs = 0;
                            for (int i = 0; i < len; i++)
                                cs ^= buf[i];

                            if (cs == (byte)b)
                            {
                                var frame = new SkyTraqFrame { Id = buf[0], Payload = buf };
                                if (!_frames.TryAdd(frame))
                                {
                                    SkyTraqFrame drop;
                                    _frames.TryTake(out drop);
                                    _frames.TryAdd(frame);
                                }
                            }
                            state = 6;
                        }
                        break;

                    case 6:
                        state = b == 0x0D ? 7 : 0;
                        break;

                    case 7:
                        state = 0;
                        break;

                    case 10:
                        if (b == '\n')
                        {
                            string line = nmea.ToString().TrimEnd('\r');
                            var handler = NmeaLine;
                            if (handler != null && line.Length > 6)
                            {
                                try { handler(line); } catch { /* ignore */ }
                            }
                            state = 0;
                        }
                        else if (b == '$')
                        {
                            nmea.Clear();
                            nmea.Append('$');
                        }
                        else
                        {
                            nmea.Append((char)b);
                            if (nmea.Length > 220)
                                state = 0;
                        }
                        break;
                }
            }
        }

        public void Dispose()
        {
            Close();
            try { _frames.Dispose(); } catch { /* ignore */ }
        }
    }
}
