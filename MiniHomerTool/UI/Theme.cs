using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace MiniHomerTool.UI
{
    internal static class Ui
    {
        public static readonly Color Accent = Color.FromArgb(38, 99, 235);
        public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
        public static readonly Color AccentDown = Color.FromArgb(23, 63, 178);
        public static readonly Color Text = Color.FromArgb(33, 39, 46);
        public static readonly Color Muted = Color.FromArgb(118, 126, 137);
        public static readonly Color Border = Color.FromArgb(226, 230, 236);
        public static readonly Color PanelBg = Color.FromArgb(242, 244, 247);
        public static readonly Color CardBg = Color.White;
        public static readonly Color Green = Color.FromArgb(27, 158, 75);
        public static readonly Color Orange = Color.FromArgb(255, 106, 0);

        public static Font FontRegular(float size = 9f)
        {
            return new Font("Segoe UI", size, FontStyle.Regular);
        }

        public static Font FontBold(float size = 9f)
        {
            return new Font("Segoe UI Semibold", size, FontStyle.Regular);
        }

        public static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            var path = new GraphicsPath();
            float d = radius * 2f;
            if (d > r.Width) d = r.Width;
            if (d > r.Height) d = r.Height;

            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void StyleList(ListView list)
        {
            list.BorderStyle = BorderStyle.None;
            list.BackColor = Color.White;
            list.ForeColor = Text;
            list.Font = FontRegular(9f);
            list.FullRowSelect = true;
            list.HideSelection = false;
            list.MultiSelect = false;
            list.HeaderStyle = ColumnHeaderStyle.None;
            list.View = View.Details;
            list.OwnerDraw = false;
        }
    }

    /// <summary>Белая карточка с заголовком и скруглёнными углами.</summary>
    internal sealed class CardPanel : Panel
    {
        private string _title = "";
        private string _badge = "";

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);

            BackColor = Color.Transparent;
            Padding = new Padding(14, 40, 14, 12);
        }

        public string Title
        {
            get { return _title; }
            set { _title = value ?? ""; Invalidate(); }
        }

        public string Badge
        {
            get { return _badge; }
            set { _badge = value ?? ""; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Ui.RoundedRect(rect, 10f))
            {
                using (var brush = new SolidBrush(Ui.CardBg))
                    g.FillPath(brush, path);
                using (var pen = new Pen(Ui.Border))
                    g.DrawPath(pen, path);
            }

            using (var font = Ui.FontBold(10.5f))
            using (var brush = new SolidBrush(Ui.Text))
            {
                g.DrawString(_title, font, brush, 14, 12);
            }

            if (!string.IsNullOrEmpty(_badge))
            {
                using (var font = Ui.FontRegular(8.5f))
                using (var brush = new SolidBrush(Ui.Muted))
                {
                    var size = g.MeasureString(_badge, font);
                    g.DrawString(_badge, font, brush, Width - size.Width - 14, 15);
                }
            }

            base.OnPaint(e);
        }
    }

    internal sealed class FlatButton : Button
    {
        private bool _hover;
        private bool _down;

        public Color FillColor = Ui.Accent;
        public Color HoverColor = Ui.AccentHover;
        public Color DownColor = Ui.AccentDown;
        public Color TextColor = Color.White;
        public Color BorderColor = Color.Transparent;
        public int Radius = 8;
        public bool Ghost;

        public FlatButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);

            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            Font = Ui.FontBold(9f);
            Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
            TabStop = true;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _down = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            _down = true;
            Invalidate();
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _down = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);

            Color fill;
            Color border;
            Color text;

            if (!Enabled)
            {
                fill = Ghost ? Color.White : Color.FromArgb(228, 232, 238);
                border = Ghost ? Color.FromArgb(232, 235, 240) : Color.Transparent;
                text = Color.FromArgb(152, 158, 168);
            }
            else if (Ghost)
            {
                fill = _down ? Color.FromArgb(226, 235, 252) : _hover ? Color.FromArgb(240, 246, 255) : Color.White;
                border = _hover ? Ui.Accent : Ui.Border;
                text = Ui.Accent;
            }
            else
            {
                fill = _down ? DownColor : _hover ? HoverColor : FillColor;
                border = BorderColor;
                text = TextColor;
            }

            using (var path = Ui.RoundedRect(rect, Radius))
            {
                using (var brush = new SolidBrush(fill))
                    g.FillPath(brush, path);

                if (border.A > 0)
                {
                    using (var pen = new Pen(border))
                        g.DrawPath(pen, path);
                }
            }

            if (Image != null && string.IsNullOrEmpty(Text))
            {
                int x = (Width - Image.Width) / 2;
                int y = (Height - Image.Height) / 2;

                if (Enabled)
                    g.DrawImage(Image, x, y, Image.Width, Image.Height);
                else
                    ControlPaint.DrawImageDisabled(g, Image, x, y, fill);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, rect, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    internal sealed class NameDialog : Form
    {
        private readonly TextBox _text;
        private string _result;

        private NameDialog(string title, string prompt, string initial)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.White;
            Font = Ui.FontRegular(9f);
            ClientSize = new Size(360, 132);

            var label = new Label
            {
                Text = prompt,
                Left = 16,
                Top = 16,
                Width = 328,
                ForeColor = Ui.Muted
            };

            _text = new TextBox
            {
                Left = 16,
                Top = 40,
                Width = 328,
                Text = initial ?? "",
                BorderStyle = BorderStyle.FixedSingle
            };

            var ok = new FlatButton
            {
                Text = "Сохранить",
                Left = 178,
                Top = 84,
                Width = 80,
                Height = 32
            };
            ok.Click += (s, e) =>
            {
                _result = _text.Text;
                DialogResult = DialogResult.OK;
            };

            var cancel = new FlatButton
            {
                Text = "Отмена",
                Left = 264,
                Top = 84,
                Width = 80,
                Height = 32,
                Ghost = true
            };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;

            Controls.Add(label);
            Controls.Add(_text);
            Controls.Add(ok);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string initial)
        {
            using (var dialog = new NameDialog(title, prompt, initial))
            {
                if (dialog.ShowDialog(owner) != DialogResult.OK)
                    return null;

                string value = (dialog._result ?? "").Trim();
                return value.Length == 0 ? null : value;
            }
        }
    }
}
