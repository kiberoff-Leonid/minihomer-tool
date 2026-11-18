using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using MiniHomerTool.Core;

namespace MiniHomerTool.UI
{
    /// <summary>Пять слотов с редактируемыми координатами.</summary>
    internal sealed class SlotEditor : Panel
    {
        internal sealed class Item
        {
            public int Index;
            public string Name;
            public string English;
            public Color Color;
            public string Badge;
            public PoiPoint Point;
            public bool Loaded;
            public bool Modified;
        }

        private sealed class Row
        {
            public Panel Panel;
            public TextBox Lat;
            public TextBox Lon;
            public Label Modified;
            public Item Item;
        }

        private readonly List<Item> _items = new List<Item>();
        private readonly List<Row> _rows = new List<Row>();
        private bool _updating;

        public event Action<int, double, double> SlotEdited;
        public event Action<int> SlotClicked;
        public event Action<int> SlotActivated;

        public SlotEditor()
        {
            AutoScroll = true;
            BackColor = Color.White;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetSlots(IEnumerable<Item> items)
        {
            _items.Clear();
            _items.AddRange(items);

            _updating = true;
            try
            {
                Controls.Clear();
                _rows.Clear();

                for (int i = 0; i < _items.Count; i++)
                    _rows.Add(BuildRow(_items[i], i));

                foreach (var row in _rows)
                    Controls.Add(row.Panel);

                for (int i = 0; i < _items.Count; i++)
                    UpdateSlot(i, _items[i].Point, _items[i].Loaded, _items[i].Modified);
            }
            finally
            {
                _updating = false;
            }

            LayoutRows();
        }

        private Row BuildRow(Item item, int index)
        {
            var row = new Row { Item = item };
            row.Panel = new Panel
            {
                Height = 80,
                Top = index * 80,
                BackColor = Color.White
            };

            var dot = new Label
            {
                Text = "●",
                ForeColor = item.Color,
                Font = new Font("Segoe UI", 12f),
                Left = 4,
                Top = 2,
                AutoSize = true
            };

            var name = new Label
            {
                Text = item.Name,
                Font = Ui.FontBold(9.75f),
                ForeColor = Ui.Text,
                Left = 22,
                Top = 6,
                AutoSize = true
            };

            row.Modified = new Label
            {
                Text = "изменено",
                Font = Ui.FontRegular(8f),
                ForeColor = Ui.Orange,
                AutoSize = false,
                Width = 76,
                Height = 16,
                TextAlign = ContentAlignment.MiddleRight,
                Visible = item.Modified,
                Top = 8
            };

            var latLabel = new Label
            {
                Text = "Широта",
                Font = Ui.FontRegular(7.75f),
                ForeColor = Ui.Muted,
                Left = 10,
                Top = 28,
                AutoSize = true
            };

            row.Lat = new TextBox
            {
                Left = 10,
                Top = 44,
                Width = 130,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Ui.FontRegular(9f)
            };

            var lonLabel = new Label
            {
                Text = "Долгота",
                Font = Ui.FontRegular(7.75f),
                ForeColor = Ui.Muted,
                Left = 150,
                Top = 28,
                AutoSize = true
            };

            row.Lon = new TextBox
            {
                Left = 150,
                Top = 44,
                Width = 130,
                BorderStyle = BorderStyle.FixedSingle,
                Font = Ui.FontRegular(9f)
            };

            row.Lat.TextChanged += (s, e) => OnEdited(row);
            row.Lon.TextChanged += (s, e) => OnEdited(row);

            row.Panel.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(240, 242, 245)))
                    e.Graphics.DrawLine(pen, 8, row.Panel.Height - 1, row.Panel.Width - 8, row.Panel.Height - 1);
            };

            EventHandler click = (s, e) =>
            {
                var h = SlotClicked;
                if (h != null) h(item.Index);
            };
            EventHandler activate = (s, e) =>
            {
                var h = SlotActivated;
                if (h != null) h(item.Index);
            };

            row.Panel.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) click(s, e); };
            row.Panel.DoubleClick += activate;
            name.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) click(s, e); };
            name.DoubleClick += activate;
            dot.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) click(s, e); };
            dot.DoubleClick += activate;

            row.Panel.Controls.Add(dot);
            row.Panel.Controls.Add(name);
            row.Panel.Controls.Add(row.Modified);
            row.Panel.Controls.Add(latLabel);
            row.Panel.Controls.Add(row.Lat);
            row.Panel.Controls.Add(lonLabel);
            row.Panel.Controls.Add(row.Lon);

            return row;
        }

        private void LayoutRows()
        {
            int width = ClientSize.Width;
            foreach (var row in _rows)
            {
                row.Panel.Width = Math.Max(280, width - 1);
                row.Modified.Left = row.Panel.Width - row.Modified.Width - 8;
            }
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutRows();
        }

        private static bool TryParse(string text, out double value)
        {
            value = 0.0;
            if (string.IsNullOrEmpty(text))
                return false;

            return double.TryParse(text.Trim().Replace(',', '.'),
                NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private void OnEdited(Row row)
        {
            if (_updating)
                return;

            double lat, lon;
            if (!TryParse(row.Lat.Text, out lat) || !TryParse(row.Lon.Text, out lon))
                return;

            if (Math.Abs(lat) > 90.0 || Math.Abs(lon) > 180.0)
                return;

            var item = row.Item;
            item.Point = new PoiPoint
            {
                Present = true,
                Lat = lat,
                Lon = lon,
                Alt = 0.0
            };
            item.Loaded = true;
            item.Modified = true;
            row.Modified.Visible = true;

            var handler = SlotEdited;
            if (handler != null)
                handler(item.Index, lat, lon);
        }

        public void UpdateSlot(int index, PoiPoint point, bool loaded, bool modified)
        {
            if (index < 0 || index >= _rows.Count)
                return;

            var row = _rows[index];
            row.Item.Loaded = loaded;
            row.Item.Modified = modified;

            bool old = _updating;
            _updating = true;
            try
            {
                if (point != null && point.Present)
                {
                    row.Lat.Text = point.Lat.ToString("0.0000000", CultureInfo.InvariantCulture);
                    row.Lon.Text = point.Lon.ToString("0.0000000", CultureInfo.InvariantCulture);
                }
                else
                {
                    row.Lat.Text = "";
                    row.Lon.Text = "";
                }

                row.Modified.Visible = modified;
            }
            finally
            {
                _updating = old;
            }
        }

        public void SetModified(int index, bool modified)
        {
            if (index < 0 || index >= _rows.Count)
                return;

            _rows[index].Item.Modified = modified;
            _rows[index].Modified.Visible = modified;
        }
    }
}
