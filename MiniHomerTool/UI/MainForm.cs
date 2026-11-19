using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using MiniHomerTool.Core;
using MiniHomerTool.Map;

namespace MiniHomerTool.UI
{
    internal sealed class MainForm : Form
    {
        private static readonly string[] SlotNames = { "Дом", "Машина", "Лодка", "Сердце", "Бар" };
        private static readonly string[] SlotEnglish = { "Home", "Car", "Boat", "Heart", "Bar" };
        private static readonly string[] SlotBadges = { "Д", "М", "Л", "С", "Б" };
        private static readonly Color[] SlotColors =
        {
            Color.FromArgb(229, 57, 53),
            Color.FromArgb(30, 136, 229),
            Color.FromArgb(0, 137, 123),
            Color.FromArgb(216, 27, 96),
            Color.FromArgb(109, 76, 65)
        };

        private readonly AppState _state;
        private readonly System.Collections.Generic.List<SlotEditor.Item> _slots =
            new System.Collections.Generic.List<SlotEditor.Item>();

        private MiniHomerDevice _device;
        private FixInfo _lastFix;
        private bool _autoFitDone;
        private bool _busy;

        private Panel _toolbar;
        private SplitContainer _split;
        private TableLayoutPanel _root;

        private FlatButton _btnConnect;
        private FlatButton _btnRead;
        private FlatButton _btnWrite;
        private FlatButton _btnExport;
        private FlatButton _btnImport;
        private Bitmap _iconSave;
        private Bitmap _iconOpen;

        private ComboBox _cmbProvider;
        private Label _lblMapTitle;

        private string _forcedPort;

        private CardPanel _cardSlots;
        private SlotEditor _slotEditor;

        private MapControl _map;
        private TileCache _tiles;
        private ToolTip _tip;

        private StatusStrip _status;
        private ToolStripStatusLabel _lblConn;
        private ToolStripStatusLabel _lblFix;
        private ToolStripStatusLabel _lblMsg;
        private ToolStripStatusLabel _lblCursor;
        private readonly Timer _msgTimer = new Timer();
        private readonly Timer _portTimer = new Timer();

        public MainForm()
        {
            _state = StateStore.Load();

            BuildWindow();
            BuildRoot();
            BuildToolbar();
            BuildStatus();
            BuildLeftPanel();
            BuildMap();

            InitSlots();
            ApplyState();

            _msgTimer.Interval = 7000;
            _msgTimer.Tick += (s, e) =>
            {
                _msgTimer.Stop();
                _lblMsg.Text = "";
            };

            _portTimer.Interval = 2000;
            _portTimer.Tick += (s, e) => VerifyConnection();
            _portTimer.Start();

            KeyPreview = true;
            UpdateButtons();
        }

        /// <summary>Автоподключение для проверки: --demo COM4</summary>
        internal void StartDemo(string port)
        {
            _forcedPort = port;
            ConnectClicked(null, EventArgs.Empty);
        }

        private void BuildWindow()
        {
            Text = "miniHomer Tool v.1.0.1 — точки и карта";
            ClientSize = new Size(1280, 820);
            MinimumSize = new Size(1100, 720);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Ui.PanelBg;
            Font = Ui.FontRegular(9f);
            DoubleBuffered = true;

            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // без иконки тоже работает
            }

            FormClosing += OnFormClosing;
            Shown += (s, e) =>
            {
                try { _split.SplitterDistance = 388; } catch { /* ignore */ }
                LayoutToolbar();
            };
        }

        private void BuildRoot()
        {
            _root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3,
                BackColor = Ui.PanelBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            _root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            _root.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));

            _toolbar = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = Padding.Empty };
            _toolbar.Paint += (s, e) =>
            {
                using (var pen = new Pen(Ui.Border))
                    e.Graphics.DrawLine(pen, 0, _toolbar.Height - 1, _toolbar.Width, _toolbar.Height - 1);
            };

            _split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterWidth = 1,
                FixedPanel = FixedPanel.Panel1,
                Panel1MinSize = 360,
                BackColor = Ui.Border,
                Margin = Padding.Empty
            };
            _split.Panel1.BackColor = Ui.PanelBg;
            _split.Panel1.Padding = new Padding(10, 10, 4, 10);
            _split.Panel2.BackColor = Ui.PanelBg;
            _split.Panel2.Padding = new Padding(6, 10, 10, 10);

            _status = new StatusStrip
            {
                Dock = DockStyle.Fill,
                SizingGrip = false,
                BackColor = Color.White,
                ForeColor = Ui.Muted,
                Font = Ui.FontRegular(8.75f),
                Padding = new Padding(8, 0, 8, 0),
                Margin = Padding.Empty
            };

            _root.Controls.Add(_toolbar, 0, 0);
            _root.Controls.Add(_split, 0, 1);
            _root.Controls.Add(_status, 0, 2);

            Controls.Add(_root);
        }

        private void BuildToolbar()
        {
            _toolbar.Resize += (s, e) => LayoutToolbar();

            _btnConnect = new FlatButton
            {
                Text = "Подключить",
                Left = 14,
                Top = 11,
                Width = 132,
                Height = 34
            };
            _btnConnect.Click += ConnectClicked;

            var sep = new Panel
            {
                Left = 158,
                Top = 12,
                Width = 1,
                Height = 32,
                BackColor = Ui.Border
            };

            _btnRead = new FlatButton
            {
                Text = "Считать",
                Left = 172,
                Top = 11,
                Width = 112,
                Height = 34,
                Ghost = true
            };
            _btnRead.Click += ReadClicked;

            _btnWrite = new FlatButton
            {
                Text = "Записать",
                Left = 296,
                Top = 11,
                Width = 120,
                Height = 34
            };
            _btnWrite.Click += WriteClicked;

            _iconSave = ShellIcons.Floppy(28);
            _iconOpen = ShellIcons.OpenFolder(28);

            _btnExport = new FlatButton
            {
                Text = "",
                Image = _iconSave,
                AccessibleName = "Сохранить в файл",
                AccessibleDescription = "Сохранить пять точек в GPX",
                Left = 428,
                Top = 11,
                Width = 44,
                Height = 34,
                Ghost = true
            };
            _btnExport.Click += ExportClicked;

            _btnImport = new FlatButton
            {
                Text = "",
                Image = _iconOpen,
                AccessibleName = "Загрузить из файла",
                AccessibleDescription = "Загрузить пять точек из GPX",
                Left = 480,
                Top = 11,
                Width = 44,
                Height = 34,
                Ghost = true
            };
            _btnImport.Click += ImportClicked;

            var lblAuto = new Label
            {
                Text = "порт и скорость — автоматически",
                AutoSize = true,
                Left = 540,
                Top = 20,
                ForeColor = Ui.Muted,
                Font = Ui.FontRegular(8.25f)
            };

            _tip = new ToolTip();
            _tip.SetToolTip(_btnWrite,
                "Записать в прибор изменённые метки (перетащенные на карте) или точку в выбранный слот");
            _tip.SetToolTip(_btnExport,
                "Сохранить пять точек в GPX (дискета)");
            _tip.SetToolTip(_btnImport,
                "Загрузить пять точек из GPX (открытая папка)");

            _lblMapTitle = new Label
            {
                Text = "Карта",
                AutoSize = true,
                Top = 20,
                ForeColor = Ui.Muted,
                Font = Ui.FontRegular(8.75f)
            };

            _cmbProvider = new ComboBox
            {
                Top = 15,
                Width = 178,
                DropDownStyle = ComboBoxStyle.DropDownList,
                FlatStyle = FlatStyle.Flat,
                Font = Ui.FontRegular(9f),
                DisplayMember = "Name"
            };
            foreach (var source in TileSource.All)
                _cmbProvider.Items.Add(source);
            _cmbProvider.SelectedIndex = 0;
            _cmbProvider.SelectedIndexChanged += (s, e) =>
            {
                var source = _cmbProvider.SelectedItem as TileSource;
                if (source != null && _map != null)
                    _map.SetSource(source);
            };

            _toolbar.Controls.Add(_btnConnect);
            _toolbar.Controls.Add(sep);
            _toolbar.Controls.Add(_btnRead);
            _toolbar.Controls.Add(_btnWrite);
            _toolbar.Controls.Add(_btnExport);
            _toolbar.Controls.Add(_btnImport);
            _toolbar.Controls.Add(lblAuto);
            _toolbar.Controls.Add(_lblMapTitle);
            _toolbar.Controls.Add(_cmbProvider);

            LayoutToolbar();
        }

        private void LayoutToolbar()
        {
            if (_cmbProvider == null)
                return;

            int right = _toolbar.ClientSize.Width - 16;
            _cmbProvider.Left = right - _cmbProvider.Width;
            _lblMapTitle.Left = _cmbProvider.Left - 46;
        }

        private void BuildStatus()
        {
            _lblConn = new ToolStripStatusLabel("Прибор не подключён")
            {
                ForeColor = Ui.Muted
            };

            _lblFix = new ToolStripStatusLabel("")
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Ui.Muted
            };

            _lblMsg = new ToolStripStatusLabel("")
            {
                ForeColor = Ui.Accent
            };

            _lblCursor = new ToolStripStatusLabel("")
            {
                ForeColor = Ui.Muted
            };

            _status.Items.Add(_lblConn);
            _status.Items.Add(new ToolStripStatusLabel("   ") { ForeColor = Ui.Border });
            _status.Items.Add(_lblFix);
            _status.Items.Add(_lblMsg);
            _status.Items.Add(new ToolStripStatusLabel("   ") { ForeColor = Ui.Border });
            _status.Items.Add(_lblCursor);
        }

        private void BuildLeftPanel()
        {
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 1,
                BackColor = Ui.PanelBg,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            _cardSlots = BuildSlotsCard();
            layout.Controls.Add(_cardSlots, 0, 0);

            _split.Panel1.Controls.Add(layout);
        }

        private CardPanel BuildSlotsCard()
        {
            var card = new CardPanel
            {
                Title = "Слоты прибора",
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Badge = "5 ячеек"
            };

            _slotEditor = new SlotEditor
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };
            _slotEditor.SlotEdited += SlotEdited;
            _slotEditor.SlotClicked += SlotClicked;
            _slotEditor.SlotActivated += SlotActivated;

            card.Controls.Add(_slotEditor);
            return card;
        }

        private void BuildMap()
        {
            _map = new MapControl
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty
            };

            _map.MarkerMoved += MapMarkerMoved;
            _map.MarkerMoveCompleted += MapMarkerMoveCompleted;
            _map.CursorMoved += (s, e) =>
            {
                _lblCursor.Text = e.Lat.ToString("0.00000", CultureInfo.InvariantCulture) + ", " +
                                  e.Lon.ToString("0.00000", CultureInfo.InvariantCulture);
            };

            _split.Panel2.Controls.Add(_map);

            _tiles = new TileCache(Path.Combine(StateStore.Folder, "tiles"), _map);
            _tiles.TileLoaded += (s, e) =>
            {
                _map.NotifyTileLoaded();
                _map.Invalidate();
            };
            _tiles.TileFailed += (s, e) => _map.NotifyTileFailed();
            _map.AttachCache(_tiles);
        }

        private void InitSlots()
        {
            _slots.Clear();
            for (int i = 0; i < 5; i++)
            {
                _slots.Add(new SlotEditor.Item
                {
                    Index = i,
                    Name = SlotNames[i],
                    English = SlotEnglish[i],
                    Color = SlotColors[i],
                    Badge = SlotBadges[i],
                    Loaded = false
                });
            }
            _slotEditor.SetSlots(_slots);
        }

        private void ApplyState()
        {
            var source = TileSource.ById(_state.Provider);
            int sourceIndex = _cmbProvider.Items.IndexOf(source);
            if (sourceIndex >= 0)
                _cmbProvider.SelectedIndex = sourceIndex;

            _map.SetSource(source);
            _map.CenterOn(_state.MapLat, _state.MapLng,
                Math.Max(2, Math.Min(source.MaxZoom, _state.Zoom)));

            RebuildMarkers();
        }

        /// <summary>Порты для автоматического поиска: последний рабочий, Prolific, остальные.</summary>
        private System.Collections.Generic.List<string> CandidatePorts()
        {
            string[] available;
            try
            {
                available = System.IO.Ports.SerialPort.GetPortNames();
            }
            catch
            {
                available = new string[0];
            }

            var result = new System.Collections.Generic.List<string>();

            Action<string> add = port =>
            {
                if (string.IsNullOrEmpty(port))
                    return;
                if (!available.Any(p => string.Equals(p, port, StringComparison.OrdinalIgnoreCase)))
                    return;
                if (!result.Any(p => string.Equals(p, port, StringComparison.OrdinalIgnoreCase)))
                    result.Add(port);
            };

            add(_forcedPort);
            add(FindProlificPort());
            add(_state.Port);

            foreach (var port in available.Distinct().OrderBy(PortNumber))
                add(port);

            return result;
        }

        private static int PortNumber(string name)
        {
            int n = 0;
            string digits = new string(name.Where(char.IsDigit).ToArray());
            int.TryParse(digits, out n);
            return n;
        }

        /// <summary>Ищет COM-порт адаптера Prolific (miniHomer) в реестре.</summary>
        private static string FindProlificPort()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(
                           @"HARDWARE\DEVICEMAP\SERIALCOMM"))
                {
                    if (key == null)
                        return null;

                    foreach (string name in key.GetValueNames())
                    {
                        if (name.IndexOf("Prolific", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string value = key.GetValue(name) as string;
                            if (!string.IsNullOrEmpty(value))
                                return value;
                        }
                    }
                }
            }
            catch
            {
                // нет доступа к реестру — не критично
            }

            return null;
        }

        private void UpdateButtons()
        {
            _btnConnect.Enabled = !_busy;
            _btnRead.Enabled = !_busy && _device != null;
            _btnWrite.Enabled = !_busy && _device != null;
        }

        private void SetStatus(string text)
        {
            _lblMsg.Text = text ?? "";
            _msgTimer.Stop();
            if (!string.IsNullOrEmpty(text))
                _msgTimer.Start();
        }

        private void ShowMessage(string text)
        {
            MessageBox.Show(this, text, "miniHomer Tool", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowError(string title, Exception ex)
        {
            string message = ex.Message;
            if (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                message += "\n\n" + ex.InnerException.Message;

            MessageBox.Show(this, message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        // ---------- прибор ----------

        private async void ConnectClicked(object sender, EventArgs e)
        {
            if (_busy)
                return;

            if (_device != null)
            {
                DisconnectDevice();
                return;
            }

            var ports = CandidatePorts();
            if (ports.Count == 0)
            {
                ShowMessage("Не найдено ни одного COM-порта. Подключите miniHomer и проверьте драйвер Prolific в Диспетчере устройств.");
                return;
            }

            _busy = true;
            _btnConnect.Text = "Поиск…";
            UpdateButtons();
            Cursor = Cursors.WaitCursor;
            SetStatus("Поиск прибора…");

            var device = new MiniHomerDevice();
            device.FixChanged += DeviceOnFix;
            device.ConnectionLost += DeviceOnConnectionLost;

            try
            {
                await Task.Run(() =>
                {
                    IOException last = null;

                    foreach (string port in ports)
                    {
                        try
                        {
                            device.Connect(port, 0);
                            return;
                        }
                        catch (IOException ex)
                        {
                            bool busy = ex.Message.IndexOf("занят", StringComparison.OrdinalIgnoreCase) >= 0;
                            bool isProlific = string.Equals(port, FindProlificPort(),
                                StringComparison.OrdinalIgnoreCase);

                            if (busy && isProlific)
                                throw;

                            last = ex;
                        }
                        catch (Exception ex)
                        {
                            last = new IOException(ex.Message, ex);
                        }
                    }

                    throw new IOException(
                        "Прибор miniHomer не найден ни на одном COM-порте (" +
                        string.Join(", ", ports.ToArray()) + ").", last);
                });

                if (IsDisposed)
                {
                    device.Dispose();
                    return;
                }

                _device = device;
                _state.Port = device.PortName;
                _state.Baud = device.Baud;
                _btnConnect.Text = "Отключить";
                _lblConn.Text = device.PortName + " · " + device.Baud + " бод · прошивка " + device.Firmware;
                _lblConn.ForeColor = Ui.Green;
                SetStatus("Прибор подключён, читаю точки…");

                await ReadAllAsync(true);
            }
            catch (Exception ex)
            {
                device.Dispose();
                _btnConnect.Text = "Подключить";
                ShowError("Не удалось подключиться", ex);
                SetStatus("Прибор не найден.");
            }
            finally
            {
                _busy = false;
                UpdateButtons();
                Cursor = Cursors.Default;
            }
        }

        private void DisconnectDevice()
        {
            var device = _device;
            _device = null;

            if (device != null)
            {
                try { device.Dispose(); } catch { /* ignore */ }
            }

            _btnConnect.Text = "Подключить";
            _lblConn.Text = "Прибор не подключён";
            _lblConn.ForeColor = Ui.Muted;
            _lblFix.Text = "";
            _lastFix = null;
            RebuildMarkers();
            UpdateButtons();
            SetStatus("Прибор отключён.");
        }

        private void DeviceOnConnectionLost(string reason)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new Action(() => HandleConnectionLost(reason)));
            }
            catch
            {
                // окно закрывается
            }
        }

        private void VerifyConnection()
        {
            var device = _device;
            if (device == null || _busy)
                return;

            bool present;
            try
            {
                present = System.IO.Ports.SerialPort.GetPortNames()
                    .Any(p => string.Equals(p, device.PortName, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                present = true;
            }

            if (!present || !device.IsConnected)
            {
                HandleConnectionLost("кабель отсоединён");
                return;
            }

            bool silent = device.HasData &&
                          (DateTime.UtcNow - device.LastDataUtc).TotalSeconds > 5.0;
            if (silent)
                HandleConnectionLost("нет данных от прибора");
        }

        private void HandleConnectionLost(string reason)
        {
            if (_device == null)
                return;

            DisconnectDevice();
            SetStatus("Прибор отключён: " + reason);
        }

        private void DeviceOnFix(FixInfo fix)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            try
            {
                BeginInvoke(new Action(() => ApplyFix(fix)));
            }
            catch
            {
                // окно закрывается
            }
        }

        private void ApplyFix(FixInfo fix)
        {
            _lastFix = fix;

            if (fix.Valid)
            {
                _lblFix.Text = string.Format(CultureInfo.InvariantCulture,
                    "Спутники: {0} · HDOP {1:0.0}", fix.Sats, fix.Hdop);
            }
            else
            {
                _lblFix.Text = "Нет решения GPS";
            }

            RebuildMarkers();
        }

        private async void ReadClicked(object sender, EventArgs e)
        {
            if (_busy)
                return;

            if (_device == null)
            {
                ShowMessage("Сначала подключите прибор.");
                return;
            }

            _busy = true;
            UpdateButtons();
            SetStatus("Чтение точек из прибора…");

            try
            {
                await ReadAllAsync(false);
            }
            finally
            {
                _busy = false;
                UpdateButtons();
            }
        }

        private async Task ReadAllAsync(bool fitIfFirst)
        {
            var device = _device;
            if (device == null)
                return;

            try
            {
                var points = await Task.Run(() =>
                {
                    var result = new PoiPoint[5];
                    for (int i = 0; i < 5; i++)
                        result[i] = device.ReadPoi(i);
                    return result;
                });

                for (int i = 0; i < 5; i++)
                {
                    _slots[i].Point = points[i];
                    _slots[i].Loaded = true;
                    _slots[i].Modified = false;
                    _slotEditor.UpdateSlot(i, points[i], true, false);
                }

                RebuildMarkers();

                if (fitIfFirst && !_autoFitDone)
                {
                    var present = points.Where(p => p.Present).Select(p => new LatLng(p.Lat, p.Lon)).ToList();
                    if (present.Count > 0)
                    {
                        _map.FitBounds(present);
                        _autoFitDone = true;
                    }
                }

                int count = points.Count(p => p.Present);
                SetStatus("Точки считаны: " + count + " из 5.");
            }
            catch (Exception ex)
            {
                ShowError("Не удалось считать точки", ex);
                SetStatus("Ошибка чтения точек.");
            }
        }

        private sealed class WriteItem
        {
            public SlotEditor.Item Slot;
            public double Lat;
            public double Lon;
        }

        private async void WriteClicked(object sender, EventArgs e)
        {
            if (_busy)
                return;

            if (_device == null)
            {
                ShowMessage("Сначала подключите прибор.");
                return;
            }

            var modified = _slots
                .Where(s => s.Modified && s.Point != null && s.Point.Present)
                .OrderBy(s => s.Index)
                .ToList();

            if (modified.Count == 0)
            {
                ShowMessage("Измените координаты в слотах или перетащите метку на карте.");
                return;
            }

            var items = modified.Select(s => new WriteItem
            {
                Slot = s,
                Lat = s.Point.Lat,
                Lon = s.Point.Lon
            }).ToList();

            if (!ConfirmWrite(items))
                return;

            await WriteItemsAsync(items);
        }

        private bool ConfirmWrite(System.Collections.Generic.List<WriteItem> items)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Записать в прибор изменённые точки (" + items.Count + ")?");
            sb.AppendLine();

            foreach (var item in items)
            {
                sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                    "• {0}: {1:0.0000000}, {2:0.0000000}",
                    item.Slot.Name, item.Lat, item.Lon));
            }

            sb.AppendLine();
            sb.Append("Точки записываются во флеш прибора.");

            return MessageBox.Show(this, sb.ToString(), "Запись в прибор",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        }

        private async Task WriteItemsAsync(System.Collections.Generic.List<WriteItem> items)
        {
            var device = _device;
            if (device == null || items.Count == 0)
                return;

            _busy = true;
            UpdateButtons();

            int done = 0;
            double maxDelta = 0.0;

            try
            {
                foreach (var item in items)
                {
                    SetStatus(string.Format(CultureInfo.InvariantCulture,
                        "Запись «{0}» ({1} из {2})…", item.Slot.Name, done + 1, items.Count));

                    int index = item.Slot.Index;
                    double lat = item.Lat;
                    double lon = item.Lon;

                    await Task.Run(() => device.WritePoi(index, lat, lon, true));
                    var back = await Task.Run(() => device.ReadPoi(index));

                    item.Slot.Point = back;
                    item.Slot.Loaded = true;
                    item.Slot.Modified = false;
                    maxDelta = Math.Max(maxDelta, GeoMath.DistanceMeters(back.Lat, back.Lon, lat, lon));

                    _slotEditor.UpdateSlot(index, back, true, false);
                    RebuildMarkers();
                    done++;
                }

                if (items.Count == 1)
                {
                    var only = items[0];
                    double distance = GeoMath.DistanceMeters(
                        only.Slot.Point.Lat, only.Slot.Point.Lon, only.Lat, only.Lon);

                    if (distance <= 5.0)
                        SetStatus("Записано в «" + only.Slot.Name + "» и проверено обратным чтением.");
                    else
                        SetStatus(string.Format(CultureInfo.InvariantCulture,
                            "Записано в «{0}», но чтение вернуло точку на {1:0} м дальше.",
                            only.Slot.Name, distance));
                }
                else if (maxDelta <= 5.0)
                {
                    SetStatus("Записано точек: " + done + ", все проверены обратным чтением.");
                }
                else
                {
                    SetStatus(string.Format(CultureInfo.InvariantCulture,
                        "Записано точек: {0}, максимальное расхождение {1:0} м.", done, maxDelta));
                }
            }
            catch (Exception ex)
            {
                ShowError("Не удалось записать точки", ex);
                SetStatus("Ошибка записи.");
            }
            finally
            {
                _busy = false;
                UpdateButtons();
            }
        }

        private string InitialDirectory(string remembered)
        {
            if (!string.IsNullOrEmpty(remembered) && Directory.Exists(remembered))
                return remembered;

            return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        private void RememberDirectory(string filePath, bool forSave)
        {
            string directory = Path.GetDirectoryName(filePath);
            if (string.IsNullOrEmpty(directory))
                return;

            if (forSave)
                _state.LastSaveDir = directory;
            else
                _state.LastOpenDir = directory;

            SaveState();
        }

        private void ExportClicked(object sender, EventArgs e)
        {
            var present = _slots.Where(s => s.Point != null && s.Point.Present).ToList();
            if (present.Count == 0)
            {
                ShowMessage("Нет точек для сохранения: сначала считайте прибор.");
                return;
            }

            string defaultName = "minihomer-" + DateTime.Now.ToString("yyyyMMdd-HHmm");

            using (var dialog = new SaveFileDialog())
            {
                dialog.Title = "Сохранить точки в файл";
                dialog.Filter = "GPX (*.gpx)|*.gpx";
                dialog.FileName = defaultName + ".gpx";
                dialog.DefaultExt = "gpx";
                dialog.AddExtension = true;
                dialog.OverwritePrompt = true;
                dialog.RestoreDirectory = true;
                dialog.InitialDirectory = InitialDirectory(_state.LastSaveDir);

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                string path = dialog.FileName;
                if (!path.EndsWith(".gpx", StringComparison.OrdinalIgnoreCase))
                    path += ".gpx";

                try
                {
                    var marks = new System.Collections.Generic.List<Mark>();
                    for (int i = 0; i < 5; i++)
                    {
                        var point = _slots[i].Point;
                        if (point == null || !point.Present)
                            continue;

                        marks.Add(new Mark
                        {
                            Name = SlotNames[i],
                            Lat = point.Lat,
                            Lon = point.Lon,
                            Alt = 0.0,
                            Created = DateTime.UtcNow
                        });
                    }

                    byte[] data = PointFile.BuildGpx(marks);
                    if (!WriteBytes(data, path))
                        return;

                    SetStatus("Сохранено: " + Path.GetFileName(path));
                    RememberDirectory(path, true);
                }
                catch (Exception ex)
                {
                    ShowError("Не удалось сохранить файл", ex);
                }
            }
        }

        private bool WriteBytes(byte[] data, string path)
        {
            try
            {
                File.WriteAllBytes(path, data);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                var answer = MessageBox.Show(this,
                    "Windows не разрешает запись в папку:\n" + Path.GetDirectoryName(path) +
                    "\n\nСохранить файл с правами администратора?",
                    "Сохранение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (answer != DialogResult.Yes)
                    return false;

                return WriteElevated(data, path);
            }
        }

        private bool WriteElevated(byte[] data, string path)
        {
            string temp = Path.Combine(Path.GetTempPath(),
                "minihomer-export-" + Guid.NewGuid().ToString("N") + ".bin");

            try
            {
                File.WriteAllBytes(temp, data);
            }
            catch
            {
                try
                {
                    temp = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "minihomer-export.bin");
                    File.WriteAllBytes(temp, data);
                }
                catch (Exception ex)
                {
                    ShowError("Не удалось подготовить файл для сохранения", ex);
                    return false;
                }
            }

            try
            {
                var info = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = Application.ExecutablePath,
                    Arguments = "--copyfile \"" + temp + "\" \"" + path + "\"",
                    Verb = "runas",
                    UseShellExecute = true
                };

                using (var process = System.Diagnostics.Process.Start(info))
                {
                    if (process != null)
                        process.WaitForExit(60000);
                }

                string result = temp + ".result";
                if (File.Exists(result))
                {
                    string text = File.ReadAllText(result);
                    if (text.StartsWith("1"))
                        return true;

                    ShowMessage("Не удалось сохранить файл с правами администратора.\n\n" + text);
                    return false;
                }

                ShowMessage("Сохранение не выполнено (запрос прав администратора отклонён?).");
                return false;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode == 1223)
                    ShowMessage("Сохранение отменено: запрос прав администратора отклонён.");
                else
                    ShowError("Не удалось сохранить с правами администратора", ex);
                return false;
            }
            catch (Exception ex)
            {
                ShowError("Не удалось сохранить с правами администратора", ex);
                return false;
            }
            finally
            {
                try { if (File.Exists(temp)) File.Delete(temp); } catch { /* ignore */ }
                try { if (File.Exists(temp + ".result")) File.Delete(temp + ".result"); } catch { /* ignore */ }
            }
        }

        private void ImportClicked(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Загрузить точки из файла";
                dialog.Filter = "GPX (*.gpx)|*.gpx";
                dialog.InitialDirectory = InitialDirectory(_state.LastOpenDir);

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                if (!dialog.FileName.EndsWith(".gpx", StringComparison.OrdinalIgnoreCase))
                {
                    ShowMessage("Поддерживается только формат GPX (.gpx). Формат GDX больше не используется.");
                    return;
                }

                try
                {
                    var loaded = PointImporter.Load(dialog.FileName, SlotNames);
                    int count = loaded.Count(p => p != null && p.Present);

                    if (count == 0)
                    {
                        ShowMessage("В файле не найдено ни одной точки.");
                        return;
                    }

                    var answer = MessageBox.Show(this,
                        "Загрузить точек: " + count + ".\n\n" +
                        "Заменить ими текущие положения соответствующих слотов?",
                        "Загрузка точек", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                    if (answer != DialogResult.Yes)
                        return;

                    for (int i = 0; i < 5; i++)
                    {
                        var point = loaded[i];
                        if (point == null || !point.Present)
                            continue;

                        _slots[i].Point = point;
                        _slots[i].Loaded = true;
                        _slots[i].Modified = true;
                        _slotEditor.UpdateSlot(i, point, true, true);
                    }

                    RebuildMarkers();

                    var positions = loaded
                        .Where(p => p != null && p.Present)
                        .Select(p => new LatLng(p.Lat, p.Lon))
                        .ToList();

                    if (positions.Count > 0)
                        _map.FitBounds(positions);

                    SetStatus("Загружено точек: " + count + ". Нажмите «Записать», чтобы отправить их в прибор.");
                    RememberDirectory(dialog.FileName, false);
                }
                catch (Exception ex)
                {
                    ShowError("Не удалось загрузить файл", ex);
                }
            }
        }

        // ---------- карта ----------

        private void MapMarkerMoved(object sender, MarkerMoveEventArgs e)
        {
            if (e.Marker.Kind != MarkerKind.Slot)
                return;

            int index = (int)e.Marker.Tag;
            if (index < 0 || index >= _slots.Count)
                return;

            var slot = _slots[index];
            if (slot.Point == null)
                slot.Point = new PoiPoint { Present = true };

            slot.Point.Present = true;
            slot.Point.Lat = e.Lat;
            slot.Point.Lon = e.Lon;
            slot.Point.Alt = 0.0;
            slot.Loaded = true;
            slot.Modified = true;
            _slotEditor.UpdateSlot(index, slot.Point, true, true);
        }

        private void MapMarkerMoveCompleted(object sender, MarkerMoveEventArgs e)
        {
            if (e.Marker.Kind != MarkerKind.Slot)
                return;

            int index = (int)e.Marker.Tag;
            RebuildMarkers();

            if (index >= 0 && index < _slots.Count)
            {
                SetStatus(string.Format(CultureInfo.InvariantCulture,
                    "«{0}» перемещена. Нажмите «Записать», чтобы сохранить в прибор.", _slots[index].Name));
            }
        }

        private void RebuildMarkers()
        {
            if (_map == null)
                return;

            var markers = new System.Collections.Generic.List<MapMarker>();

            if (_lastFix != null && _lastFix.Valid)
            {
                markers.Add(new MapMarker
                {
                    Kind = MarkerKind.Device,
                    Lat = _lastFix.Lat,
                    Lon = _lastFix.Lon,
                    Title = "прибор"
                });
            }

            foreach (var slot in _slots)
            {
                var point = slot.Point;
                if (point == null || !point.Present)
                    continue;

                markers.Add(new MapMarker
                {
                    Kind = MarkerKind.Slot,
                    Lat = point.Lat,
                    Lon = point.Lon,
                    Title = slot.Name,
                    Badge = slot.Badge,
                    Color = slot.Color,
                    Tag = slot.Index
                });
            }

            _map.SetMarkers(markers);
        }

        private void SlotEdited(int index, double lat, double lon)
        {
            if (index < 0 || index >= _slots.Count)
                return;

            var slot = _slots[index];
            slot.Point = new PoiPoint { Present = true, Lat = lat, Lon = lon, Alt = 0.0 };
            slot.Loaded = true;
            slot.Modified = true;

            RebuildMarkers();
        }

        private void SlotClicked(int index)
        {
            if (index < 0 || index >= _slots.Count)
                return;

            var slot = _slots[index];
            if (slot.Point == null || !slot.Point.Present)
                EnsureSlotPoint(index);
            else
                ShowSlotInfo(index);
        }

        private void SlotActivated(int index)
        {
            if (index < 0 || index >= _slots.Count)
                return;

            var point = _slots[index].Point;
            if (point != null && point.Present)
                _map.CenterOn(point.Lat, point.Lon, Math.Max(14, _map.Zoom));
        }

        /// <summary>Клик по пустому слоту создаёт метку в центре карты для перетаскивания.</summary>
        private void EnsureSlotPoint(int index)
        {
            if (index < 0 || index >= _slots.Count)
                return;

            var slot = _slots[index];
            if (slot.Point != null && slot.Point.Present)
                return;

            if (_map.Width <= 0 || _map.Height <= 0)
                return;

            var center = _map.ScreenToLatLng(new Point(_map.Width / 2, _map.Height / 2));

            slot.Point = new PoiPoint
            {
                Present = true,
                Lat = center.Lat,
                Lon = center.Lon,
                Alt = 0.0
            };
            slot.Loaded = true;
            slot.Modified = true;

            _slotEditor.UpdateSlot(index, slot.Point, true, true);
            RebuildMarkers();

            SetStatus(string.Format(CultureInfo.InvariantCulture,
                "«{0}»: метка создана в центре карты. Перетащите её или впишите координаты.", slot.Name));
        }

        private void ShowSlotInfo(int index)
        {
            if (index < 0 || index >= _slots.Count)
                return;

            var slot = _slots[index];
            if (slot.Point == null || !slot.Point.Present)
                return;

            if (_lastFix != null && _lastFix.Valid)
            {
                double distance = GeoMath.DistanceMeters(_lastFix.Lat, _lastFix.Lon, slot.Point.Lat, slot.Point.Lon);
                double bearing = GeoMath.BearingDeg(_lastFix.Lat, _lastFix.Lon, slot.Point.Lat, slot.Point.Lon);
                SetStatus(string.Format(CultureInfo.InvariantCulture,
                    "До «{0}» {1} · азимут {2:0}°", slot.Name, FormatDistance(distance), bearing));
            }
        }

        private static string FormatDistance(double meters)
        {
            if (meters >= 10000)
                return (meters / 1000.0).ToString("0", CultureInfo.InvariantCulture) + " км";
            if (meters >= 1000)
                return (meters / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " км";
            return meters.ToString("0", CultureInfo.InvariantCulture) + " м";
        }

        // ---------- метки ----------


        // ---------- состояние ----------

        private void SaveState()
        {
            _state.MapLat = _map.CenterLat;
            _state.MapLng = _map.CenterLng;
            _state.Zoom = _map.Zoom;
            _state.Provider = _map.Source != null ? _map.Source.Id : "osm";
            StateStore.Save(_state);
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            _portTimer.Stop();
            SaveState();

            if (_btnExport != null)
                _btnExport.Image = null;
            if (_btnImport != null)
                _btnImport.Image = null;
            if (_iconSave != null)
            {
                _iconSave.Dispose();
                _iconSave = null;
            }
            if (_iconOpen != null)
            {
                _iconOpen.Dispose();
                _iconOpen = null;
            }

            try { _tiles.Dispose(); } catch { /* ignore */ }

            var device = _device;
            _device = null;
            if (device != null)
            {
                try { device.Dispose(); } catch { /* ignore */ }
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);

            if (e.KeyCode == Keys.F5)
            {
                ReadClicked(null, EventArgs.Empty);
                e.Handled = true;
            }
            else if (e.Control && e.KeyCode == Keys.Enter)
            {
                WriteClicked(null, EventArgs.Empty);
                e.Handled = true;
            }
        }
    }
}




