using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Windows.Forms;

namespace MiniHomerTool.Map
{
    public struct TileKey : IEquatable<TileKey>
    {
        public readonly string Source;
        public readonly int Z;
        public readonly int X;
        public readonly int Y;

        public TileKey(string source, int z, int x, int y)
        {
            Source = source;
            Z = z;
            X = x;
            Y = y;
        }

        public bool Equals(TileKey other)
        {
            return Z == other.Z && X == other.X && Y == other.Y &&
                   string.Equals(Source, other.Source, StringComparison.Ordinal);
        }

        public override bool Equals(object obj)
        {
            return obj is TileKey && Equals((TileKey)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int h = Z * 73856093 ^ X * 19349663 ^ Y * 83492791;
                return h ^ (Source != null ? Source.GetHashCode() : 0);
            }
        }
    }

    /// <summary>Память + диск + HTTP. Тайлы грузятся в фоне, отдаются на UI-потоке.</summary>
    public sealed class TileCache : IDisposable
    {
        private readonly string _root;
        private readonly Control _ui;
        private readonly HttpClient _http;
        private readonly BlockingCollection<TileKey> _queue = new BlockingCollection<TileKey>();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();

        private readonly Dictionary<TileKey, Bitmap> _memory = new Dictionary<TileKey, Bitmap>();
        private readonly LinkedList<TileKey> _lru = new LinkedList<TileKey>();
        private readonly HashSet<TileKey> _pending = new HashSet<TileKey>();
        private readonly Dictionary<TileKey, DateTime> _failed = new Dictionary<TileKey, DateTime>();
        private readonly object _lock = new object();

        private const int MemoryLimit = 240;

        public event EventHandler TileLoaded;
        public event EventHandler TileFailed;

        public TileCache(string root, Control ui)
        {
            _root = root;
            _ui = ui;

            _http = new HttpClient();
            _http.Timeout = TimeSpan.FromSeconds(20);
            _http.DefaultRequestHeaders.UserAgent.ParseAdd("MiniHomerTool/1.0 (Windows 10; personal use)");

            for (int i = 0; i < 2; i++)
            {
                var t = new Thread(WorkerLoop) { IsBackground = true, Name = "Tile loader " + i };
                t.Start();
            }
        }

        public Bitmap Get(TileKey key)
        {
            lock (_lock)
            {
                Bitmap bmp;
                if (_memory.TryGetValue(key, out bmp))
                    return bmp;
            }
            return null;
        }

        public void Request(TileKey key)
        {
            lock (_lock)
            {
                if (_memory.ContainsKey(key) || _pending.Contains(key))
                    return;

                DateTime when;
                if (_failed.TryGetValue(key, out when) && (DateTime.UtcNow - when).TotalMinutes < 3)
                    return;

                _pending.Add(key);
            }

            try
            {
                _queue.Add(key);
            }
            catch (InvalidOperationException)
            {
                // очередь закрыта при выходе
            }
        }

        private void WorkerLoop()
        {
            foreach (var key in _queue.GetConsumingEnumerable())
            {
                Bitmap bmp = null;
                try
                {
                    bmp = LoadTile(key);
                }
                catch
                {
                    bmp = null;
                }

                var captured = bmp;
                Post(() =>
                {
                    lock (_lock)
                    {
                        _pending.Remove(key);
                    }

                    if (captured != null)
                    {
                        AddToMemory(key, captured);
                        var h = TileLoaded;
                        if (h != null)
                            h(this, EventArgs.Empty);
                    }
                    else
                    {
                        lock (_lock)
                        {
                            _failed[key] = DateTime.UtcNow;
                        }
                        var h = TileFailed;
                        if (h != null)
                            h(this, EventArgs.Empty);
                    }
                });

                if (_cts.IsCancellationRequested)
                    break;
            }
        }

        private void Post(Action action)
        {
            if (_ui == null)
            {
                action();
                return;
            }

            try
            {
                if (_ui.IsDisposed)
                    return;
                if (_ui.IsHandleCreated)
                    _ui.BeginInvoke(action);
            }
            catch
            {
                // окно уже закрывается
            }
        }

        private void AddToMemory(TileKey key, Bitmap bmp)
        {
            lock (_lock)
            {
                Bitmap old;
                if (_memory.TryGetValue(key, out old))
                {
                    bmp.Dispose();
                    return;
                }

                _memory[key] = bmp;
                _lru.AddLast(key);

                while (_memory.Count > MemoryLimit && _lru.Count > 0)
                {
                    var first = _lru.First.Value;
                    _lru.RemoveFirst();
                    Bitmap victim;
                    if (_memory.TryGetValue(first, out victim))
                    {
                        _memory.Remove(first);
                        victim.Dispose();
                    }
                }
            }
        }

        private Bitmap LoadTile(TileKey key)
        {
            string path = TilePath(key);
            byte[] data = null;

            try
            {
                if (File.Exists(path))
                    data = File.ReadAllBytes(path);
            }
            catch
            {
                data = null;
            }

            if (data == null)
            {
                var source = TileSource.ById(key.Source);
                string url = source.Url(key.Z, key.X, key.Y);

                try
                {
                    data = _http.GetByteArrayAsync(url).GetAwaiter().GetResult();
                }
                catch
                {
                    return null;
                }

                if (data == null || data.Length < 100)
                    return null;

                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, data);
                }
                catch
                {
                    // кэш на диск не критичен
                }
            }

            try
            {
                using (var ms = new MemoryStream(data))
                using (var image = Image.FromStream(ms))
                    return new Bitmap(image);
            }
            catch
            {
                return null;
            }
        }

        private string TilePath(TileKey key)
        {
            return Path.Combine(_root, key.Source, key.Z.ToString(),
                key.X.ToString(), key.Y + ".png");
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { /* ignore */ }
            try { _queue.CompleteAdding(); } catch { /* ignore */ }

            lock (_lock)
            {
                foreach (var bmp in _memory.Values)
                {
                    try { bmp.Dispose(); } catch { /* ignore */ }
                }
                _memory.Clear();
                _lru.Clear();
            }

            try { _http.Dispose(); } catch { /* ignore */ }
            try { _cts.Dispose(); } catch { /* ignore */ }
        }
    }
}
