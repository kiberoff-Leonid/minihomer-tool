using System;
using System.Globalization;
using System.IO;

namespace MiniHomerTool.Core
{
    internal sealed class PoiPoint
    {
        public bool Present;
        public double Lat;
        public double Lon;
        public double Alt;
        public double X;
        public double Y;
        public double Z;
    }

    internal sealed class FixInfo
    {
        public bool Valid;
        public double Lat;
        public double Lon;
        public double Alt;
        public int Sats;
        public double Hdop;
        public string Utc;
    }

    /// <summary>Протокол miniHomer (SkyTraq Venus 6): чтение и запись пяти POI.</summary>
    internal sealed class MiniHomerDevice : IDisposable
    {
        private const byte MsgGetPoi = 0x4D;
        private const byte MsgSetPoi = 0x4C;
        private const byte MsgVersion = 0x02;
        private const byte MsgAck = 0x83;
        private const byte MsgNack = 0x84;
        private const byte MsgPoiReply = 0xBC;
        private const byte MsgVersionReply = 0x80;

        private static readonly int[] AutoBaudRates = { 38400, 9600, 115200, 57600, 4800, 19200, 230400 };

        private SkyTraqLink _link;

        public string PortName { get; private set; }
        public int Baud { get; private set; }
        public string Firmware { get; private set; }
        public bool IsConnected => _link != null && _link.IsOpen;

        /// <summary>Время последней NMEA-строки (UTC) и признак, что данные вообще были.</summary>
        public DateTime LastDataUtc { get; private set; }
        public bool HasData { get; private set; }

        public event Action<FixInfo> FixChanged;
        public event Action<string> ConnectionLost;

        /// <summary>Открывает порт и ищет прибор. baud = 0 — перебор скоростей.</summary>
        public void Connect(string portName, int baud)
        {
            if (IsConnected)
                return;

            Exception lastError = null;
            int[] rates = baud > 0 ? new[] { baud } : AutoBaudRates;

            foreach (int rate in rates)
            {
                var link = new SkyTraqLink();
                try
                {
                    link.Open(portName, rate);
                }
                catch (UnauthorizedAccessException ex)
                {
                    link.Dispose();
                    throw new IOException(
                        "Порт " + portName + " занят другой программой. Закройте её и попробуйте снова.", ex);
                }
                catch (Exception ex)
                {
                    link.Dispose();
                    lastError = ex;
                    break;
                }

                try
                {
                    link.Drain();
                    link.Send(new byte[] { MsgVersion, 0x01 });
                    var reply = link.WaitFrame(1200, f => f.Id == MsgVersionReply || f.Id == MsgNack);

                    if (reply == null)
                    {
                        lastError = new TimeoutException("Нет ответа на " + rate + " бод.");
                        link.Dispose();
                        continue;
                    }

                    if (reply.Id == MsgNack)
                    {
                        lastError = new IOException("Прибор ответил NACK на запрос версии.");
                        link.Dispose();
                        continue;
                    }

                    _link = link;
                    PortName = portName;
                    Baud = rate;
                    Firmware = ParseFirmware(reply.Payload);
                    link.NmeaLine += OnNmeaLine;
                    link.LinkLost += OnLinkLost;
                    link.Drain();
                    LastDataUtc = DateTime.UtcNow;
                    HasData = false;
                    return;
                }
                catch (Exception ex)
                {
                    link.Dispose();
                    lastError = ex;
                }
            }

            throw new IOException(
                "Прибор не отвечает на " + portName +
                ". Проверьте кабель, драйвер Prolific и что порт не занят GPSBabel.", lastError);
        }

        private static string ParseFirmware(byte[] p)
        {
            if (p == null || p.Length < 14)
                return "неизвестна";

            // id, sw_type, kernel[4], odm[4], revision[4]
            try
            {
                return string.Format(CultureInfo.InvariantCulture,
                    "{0}.{1}.{2} (ODM {3}.{4}.{5}, от {6:00}.{7:00}.{8:00})",
                    p[3], p[4], p[5],
                    p[7], p[8], p[9],
                    p[11], p[12], p[13]);
            }
            catch
            {
                return "неизвестна";
            }
        }

        public PoiPoint ReadPoi(int index)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Прибор не подключён.");
            if (index < 0 || index > 4)
                throw new ArgumentOutOfRangeException(nameof(index));

            var link = _link;
            link.Drain();
            link.Send(new byte[] { MsgGetPoi, 0x00, (byte)index });

            var reply = link.WaitFrame(3000,
                f => (f.Id == MsgPoiReply && f.Payload != null && f.Payload.Length >= 25) || f.Id == MsgNack);

            if (reply == null)
                throw new TimeoutException("Прибор не ответил на чтение точки №" + (index + 1) + ".");
            if (reply.Id == MsgNack)
                throw new IOException("Прибор отклонил чтение точки №" + (index + 1) + " (NACK).");

            var p = reply.Payload;
            double x = ReadBeDouble(p, 1);
            double y = ReadBeDouble(p, 9);
            double z = ReadBeDouble(p, 17);

            var poi = new PoiPoint { X = x, Y = y, Z = z };
            poi.Present = Math.Abs(x) > 100.0 || Math.Abs(y) > 100.0 || Math.Abs(z) > 100.0;

            if (poi.Present)
            {
                double lat, lon, alt;
                GeoMath.EcefToLla(x, y, z, out lat, out lon, out alt);
                poi.Lat = lat;
                poi.Lon = lon;
                poi.Alt = 0.0;
                if (double.IsNaN(poi.Lat) || double.IsNaN(poi.Lon) || Math.Abs(poi.Lat) > 90.0)
                    poi.Present = false;
            }

            return poi;
        }

        public void WritePoi(int index, double lat, double lon, bool toFlash = true)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Прибор не подключён.");
            if (index < 0 || index > 4)
                throw new ArgumentOutOfRangeException(nameof(index));

            double x, y, z;
            // Протокол требует три координаты ECEF; высоту не используем — пишем 0.
            GeoMath.LlaToEcef(lat, lon, 0.0, out x, out y, out z);

            var payload = new byte[28];
            payload[0] = MsgSetPoi;
            payload[1] = 0x00;
            payload[2] = (byte)index;
            WriteBeDouble(payload, 3, x);
            WriteBeDouble(payload, 11, y);
            WriteBeDouble(payload, 19, z);
            payload[27] = toFlash ? (byte)0x01 : (byte)0x00;

            var link = _link;
            link.Drain();
            link.Send(payload);

            var reply = link.WaitFrame(3000,
                f => (f.Id == MsgAck && f.Payload != null && f.Payload.Length >= 2 && f.Payload[1] == MsgSetPoi)
                     || f.Id == MsgNack);

            if (reply == null)
                throw new TimeoutException("Прибор не подтвердил запись точки №" + (index + 1) + ".");
            if (reply.Id == MsgNack)
                throw new IOException("Прибор отклонил запись точки №" + (index + 1) + " (NACK).");
        }

        private static double ReadBeDouble(byte[] buffer, int offset)
        {
            var tmp = new byte[8];
            for (int i = 0; i < 8; i++)
                tmp[7 - i] = buffer[offset + i];
            return BitConverter.ToDouble(tmp, 0);
        }

        private static void WriteBeDouble(byte[] buffer, int offset, double value)
        {
            var tmp = BitConverter.GetBytes(value);
            for (int i = 0; i < 8; i++)
                buffer[offset + i] = tmp[7 - i];
        }

        private void OnLinkLost(string message)
        {
            var handler = ConnectionLost;
            if (handler != null)
            {
                try { handler(message); } catch { /* ignore */ }
            }
        }

        private void OnNmeaLine(string line)
        {
            LastDataUtc = DateTime.UtcNow;
            HasData = true;

            try
            {
                int star = line.IndexOf('*');
                if (star > 1)
                {
                    byte cs = 0;
                    for (int i = 1; i < star; i++)
                        cs ^= (byte)line[i];

                    string hex = line.Substring(star + 1);
                    int expected;
                    if (hex.Length >= 2 && int.TryParse(hex.Substring(0, 2), NumberStyles.HexNumber,
                            CultureInfo.InvariantCulture, out expected) && expected != cs)
                        return;
                }

                string body = star > 1 ? line.Substring(1, star - 1) : line.TrimStart('$');
                string[] f = body.Split(',');
                if (f.Length < 10)
                    return;

                if (f[0].EndsWith("GGA", StringComparison.Ordinal))
                    ParseGga(f);
            }
            catch
            {
                // повреждённая строка — пропускаем
            }
        }

        private void ParseGga(string[] f)
        {
            var fix = new FixInfo { Utc = f[1] };

            double lat, lon;
            if (!TryParseCoord(f[2], f[3], out lat) || !TryParseCoord(f[4], f[5], out lon))
            {
                Publish(fix);
                return;
            }

            int quality;
            int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out quality);
            if (quality <= 0)
            {
                Publish(fix);
                return;
            }

            int sats;
            int.TryParse(f[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out sats);

            double hdop = 0.0;
            double.TryParse(f[8], NumberStyles.Float, CultureInfo.InvariantCulture, out hdop);

            double alt = 0.0;
            double.TryParse(f[9], NumberStyles.Float, CultureInfo.InvariantCulture, out alt);

            fix.Valid = true;
            fix.Lat = lat;
            fix.Lon = lon;
            fix.Alt = alt;
            fix.Sats = sats;
            fix.Hdop = hdop;
            Publish(fix);
        }

        private void Publish(FixInfo fix)
        {
            var handler = FixChanged;
            if (handler != null)
            {
                try { handler(fix); } catch { /* ignore */ }
            }
        }

        private static bool TryParseCoord(string value, string hemisphere, out double degrees)
        {
            degrees = 0.0;
            if (string.IsNullOrEmpty(value))
                return false;

            double raw;
            if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out raw))
                return false;

            int deg = (int)(raw / 100.0);
            double min = raw - deg * 100.0;
            double result = deg + min / 60.0;

            if (!string.IsNullOrEmpty(hemisphere) &&
                (hemisphere[0] == 'S' || hemisphere[0] == 'W'))
                result = -result;

            if (Math.Abs(result) > 180.0)
                return false;

            degrees = result;
            return true;
        }

        public void Dispose()
        {
            var link = _link;
            _link = null;
            if (link != null)
            {
                try { link.Dispose(); } catch { /* ignore */ }
            }
        }
    }
}

