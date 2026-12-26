using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace PowerTimer
{
    public abstract class PaintedControl : Control
    {
        protected bool Hovered;
        protected bool Pressed;

        protected PaintedControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
            BackColor = Color.Transparent;
            DoubleBuffered = true;
            TabStop = true;
        }

        protected bool ShowFocus
        {
            get { return Focused && ShowFocusCues; }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            Hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            Hovered = false;
            Pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (CanFocus) Focus();
                Pressed = true;
                Invalidate();
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                Pressed = false;
                Invalidate();
            }
            base.OnMouseUp(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Hovered = false;
            Pressed = false;
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Ui.SetQuality(e.Graphics);
            PaintControl(e.Graphics);
            base.OnPaint(e);
        }

        protected abstract void PaintControl(Graphics g);

        protected void ActivateFromKeyboard(KeyEventArgs e)
        {
            if (!Enabled) return;
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
                OnClick(EventArgs.Empty);
            }
        }
    }

    public enum IconButtonKind
    {
        Minimize,
        Close
    }

    public sealed class IconButton : PaintedControl
    {
        public IconButtonKind Kind { get; private set; }

        public IconButton(IconButtonKind kind)
        {
            Kind = kind;
            Size = Ui.Sz(34, 34);
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            AccessibleName = kind == IconButtonKind.Close ? "关闭" : "最小化";
            AccessibleDescription = kind == IconButtonKind.Close ? "关闭或最小化到托盘" : "最小化到任务栏";
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // The title bar is painted by the form; keep the transparent backdrop untouched.
            base.OnPaintBackground(pevent);
        }

        protected override void PaintControl(Graphics g)
        {
            RectangleF rect = new RectangleF(Ui.F(3), Ui.F(3), Width - Ui.F(6), Height - Ui.F(6));
            Color fg = Ui.Muted;
            if (Hovered)
            {
                Color fill = Kind == IconButtonKind.Close ? Ui.A(Ui.Danger, 40) : Ui.A(Color.White, 18);
                Ui.FillRound(g, fill, rect, Ui.F(10));
                fg = Kind == IconButtonKind.Close ? Color.FromArgb(255, 196, 188) : Ui.Text;
            }
            if (Pressed) fg = Ui.Text;

            float cx = Width / 2f;
            float cy = Height / 2f;
            using (Pen pen = new Pen(fg, Ui.F(1.6f)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                if (Kind == IconButtonKind.Minimize)
                {
                    g.DrawLine(pen, cx - Ui.F(6), cy + Ui.F(1), cx + Ui.F(6), cy + Ui.F(1));
                }
                else
                {
                    float r = Ui.F(5.5f);
                    g.DrawLine(pen, cx - r, cy - r, cx + r, cy + r);
                    g.DrawLine(pen, cx + r, cy - r, cx - r, cy + r);
                }
            }
        }
    }

    public sealed class ActionCard : PaintedControl
    {
        private bool _selected;
        private bool _available = true;

        public PowerAction Action { get; private set; }

        public bool Selected
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; Invalidate(); } }
        }

        public bool Available
        {
            get { return _available; }
            set { if (_available != value) { _available = value; Invalidate(); } }
        }

        public ActionCard(PowerAction action)
        {
            Action = action;
            Size = Ui.Sz(178, 130);
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.RadioButton;
            AccessibleName = PowerActions.DisplayName(action);
            AccessibleDescription = PowerActions.Tagline(action);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            ActivateFromKeyboard(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) base.OnClick(e);
        }

        protected override void PaintControl(Graphics g)
        {
            float pad = Ui.F(4f);
            RectangleF card = new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f - Ui.F(2f));
            float radius = Ui.F(17f);
            Color accent = Available ? Ui.ActionColor(Action) : Ui.Dim;

            // Soft depth under the tile.
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(30, 0, 0, 0)))
            {
                RectangleF sh = card;
                sh.Y += Ui.F(4f);
                sh.Inflate(Ui.F(1f), Ui.F(2f));
                using (GraphicsPath sp = Ui.RoundPath(sh, radius + Ui.F(2f))) g.FillPath(shadow, sp);
            }

            Color top;
            Color bottom;
            Color border;
            if (!Available)
            {
                top = Color.FromArgb(15, 22, 37);
                bottom = Color.FromArgb(13, 19, 33);
                border = Color.FromArgb(30, 42, 64);
            }
            else if (Selected)
            {
                top = Ui.Mix(Color.FromArgb(28, 42, 68), accent, 0.12f);
                bottom = Ui.Mix(Color.FromArgb(18, 28, 48), accent, 0.035f);
                border = Ui.A(accent, 215);
            }
            else if (Hovered && Enabled)
            {
                top = Color.FromArgb(27, 39, 64);
                bottom = Color.FromArgb(19, 29, 50);
                border = Ui.A(accent, 105);
            }
            else
            {
                top = Color.FromArgb(19, 28, 48);
                bottom = Color.FromArgb(15, 23, 40);
                border = Ui.Border;
            }

            if (Selected && Available && Enabled)
            {
                Ui.DrawRound(g, Ui.A(accent, 26), Ui.F(5f), card, radius);
            }
            Ui.FillRoundGradient(g, card, radius, top, bottom);
            Ui.DrawRound(g, border, Ui.F(Selected && Available ? 1.5f : 1f), InsetForPen(card, Ui.F(Selected && Available ? 1.5f : 1f)), radius);

            // Icon roundel.
            float iconCx = card.X + Ui.F(42f);
            float iconCy = card.Y + Ui.F(41f);
            float iconR = Ui.F(21f);
            RectangleF iconCircle = new RectangleF(iconCx - iconR, iconCy - iconR, iconR * 2f, iconR * 2f);
            Color iconColor = Available ? accent : Ui.Dim;
            Ui.FillRound(g, Ui.A(iconColor, Available ? (Selected ? 50 : 30) : 18), iconCircle, iconR);
            Ui.DrawRound(g, Ui.A(iconColor, Available ? (Selected ? 115 : 70) : 45), Ui.F(1f), InsetForPen(iconCircle, Ui.F(1f)), iconR);
            RectangleF glyph = new RectangleF(iconCx - Ui.F(12f), iconCy - Ui.F(12f), Ui.F(24f), Ui.F(24f));
            Icons.DrawAction(g, Action, glyph, iconColor);

            // Selection indicator or unavailable tag.
            if (Selected && Available)
            {
                float cr = Ui.F(9.5f);
                RectangleF circ = new RectangleF(card.Right - Ui.F(21f) - cr, card.Y + Ui.F(21f) - cr, cr * 2f, cr * 2f);
                Ui.FillRound(g, accent, circ, cr);
                Icons.DrawCheck(g, new RectangleF(circ.X + Ui.F(4f), circ.Y + Ui.F(4f), circ.Width - Ui.F(8f), circ.Height - Ui.F(8f)), Ui.Ink, 1.9f);
            }
            else if (!Available)
            {
                RectangleF tag = new RectangleF(card.Right - Ui.F(64f), card.Y + Ui.F(13f), Ui.F(52f), Ui.F(22f));
                Ui.FillRound(g, Color.FromArgb(24, 34, 54), tag, Ui.F(11f));
                Ui.DrawText(g, "未启用", Ui.GetFont(7.4f, FontStyle.Bold), Ui.Dim, tag, StringAlignment.Center, StringAlignment.Center);
            }

            string title = PowerActions.DisplayName(Action);
            string subtitle = Available ? PowerActions.Tagline(Action) : "已在系统中关闭";
            Color titleColor = Available ? (Selected ? Ui.Text : Ui.TextSoft) : Ui.Dim;
            Color subColor = Available ? Ui.Muted : Color.FromArgb(75, 88, 112);
            Ui.DrawText(g, title, Ui.GetFont(12.5f, FontStyle.Bold), titleColor,
                new RectangleF(card.X + Ui.F(20f), card.Y + Ui.F(69f), card.Width - Ui.F(30f), Ui.F(26f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, subtitle, Ui.GetFont(8.2f), subColor,
                new RectangleF(card.X + Ui.F(20f), card.Y + Ui.F(95f), card.Width - Ui.F(26f), Ui.F(18f)), StringAlignment.Near, StringAlignment.Center);

            if (ShowFocus)
            {
                Ui.DrawRound(g, Ui.A(accent, 200), Ui.F(1.5f), InsetForPen(card, Ui.F(1.5f)), radius);
            }
        }

        private static RectangleF InsetForPen(RectangleF r, float penWidth)
        {
            float half = penWidth / 2f;
            return new RectangleF(r.X + half, r.Y + half, r.Width - penWidth, r.Height - penWidth);
        }
    }

    public enum PillVariant
    {
        Primary,
        Secondary
    }

    public sealed class PillButton : PaintedControl
    {
        public PillVariant Variant { get; set; }
        public Color AccentColor { get; set; }
        public bool ShowArrow { get; set; }

        public PillButton()
        {
            Variant = PillVariant.Primary;
            AccentColor = Ui.Mint;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.PushButton;
            Size = Ui.Sz(200, 54);
        }

        public override string Text
        {
            get { return base.Text; }
            set { base.Text = value; Invalidate(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            ActivateFromKeyboard(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) base.OnClick(e);
        }

        protected override void PaintControl(Graphics g)
        {
            float pad = Ui.F(2f);
            RectangleF rect = new RectangleF(pad, pad, Width - pad * 2f, Height - pad * 2f - Ui.F(1f));
            float radius = Ui.F(15f);
            Font font = Ui.GetFont(Variant == PillVariant.Primary ? 10.8f : 9.8f, FontStyle.Bold);

            if (!Enabled)
            {
                Ui.FillRound(g, Color.FromArgb(23, 32, 51), rect, radius);
                Ui.DrawRound(g, Ui.A(Ui.Border, 190), Ui.F(1f), InsetBy(rect, Ui.F(0.5f)), radius);
                Ui.DrawText(g, Text, font, Color.FromArgb(101, 116, 143), rect, StringAlignment.Center, StringAlignment.Center);
                return;
            }

            if (Variant == PillVariant.Primary)
            {
                Color top = Ui.Mix(AccentColor, Color.White, Hovered ? 0.22f : 0.14f);
                Color bottom = Ui.Mix(AccentColor, Color.Black, Pressed ? 0.16f : 0.05f);
                if (Pressed) top = Ui.Mix(AccentColor, Color.Black, 0.02f);
                Ui.FillRoundGradient(g, rect, radius, top, bottom);
                using (Pen highlight = new Pen(Color.FromArgb(95, 255, 255, 255), Ui.F(1f)))
                {
                    RectangleF inner = InsetBy(rect, Ui.F(1f));
                    using (GraphicsPath hp = Ui.RoundPath(inner, radius - Ui.F(1f))) g.DrawPath(highlight, hp);
                }
                RectangleF textRect = rect;
                Color textColor = Ui.Ink;
                if (ShowArrow)
                {
                    textRect.X -= Ui.F(12f);
                    Icons.DrawArrow(g, new RectangleF(rect.Right - Ui.F(42f), rect.Y + (rect.Height - Ui.F(20f)) / 2f, Ui.F(22f), Ui.F(20f)), textColor, 2.1f);
                }
                Ui.DrawText(g, Text, font, textColor, textRect, StringAlignment.Center, StringAlignment.Center);
                if (ShowFocus)
                {
                    Ui.DrawRound(g, Color.FromArgb(190, 255, 255, 255), Ui.F(1.5f), InsetBy(rect, Ui.F(0.75f)), radius - Ui.F(0.75f));
                }
            }
            else
            {
                Color top = Hovered ? Color.FromArgb(27, 39, 63) : Color.FromArgb(18, 28, 48);
                Color bottom = Hovered ? Color.FromArgb(21, 31, 52) : Color.FromArgb(14, 22, 39);
                Color border = Hovered ? Ui.BorderHi : Ui.Border;
                Ui.FillRoundGradient(g, rect, radius, top, bottom);
                Ui.DrawRound(g, border, Ui.F(1f), InsetBy(rect, Ui.F(0.5f)), radius);
                Ui.DrawText(g, Text, font, Hovered ? Ui.Text : Ui.TextSoft, rect, StringAlignment.Center, StringAlignment.Center);
                if (ShowFocus)
                {
                    Ui.DrawRound(g, Ui.A(AccentColor, 200), Ui.F(1.5f), InsetBy(rect, Ui.F(0.75f)), radius - Ui.F(0.75f));
                }
            }
        }

        private static RectangleF InsetBy(RectangleF r, float amount)
        {
            return new RectangleF(r.X + amount, r.Y + amount, r.Width - amount * 2f, r.Height - amount * 2f);
        }
    }

    public sealed class SegmentedControl : PaintedControl
    {
        private readonly string[] _items;
        private int _selectedIndex;
        private int _hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int clamped = Math.Max(0, Math.Min(_items.Length - 1, value));
                if (clamped == _selectedIndex) return;
                _selectedIndex = clamped;
                Invalidate();
                EventHandler handler = SelectedIndexChanged;
                if (handler != null) handler(this, EventArgs.Empty);
            }
        }

        public SegmentedControl(params string[] items)
        {
            _items = items ?? new string[0];
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "执行时间";
            AccessibleDescription = "切换立即执行或定时执行";
            Cursor = Cursors.Hand;
        }

        private float SegmentWidth
        {
            get { return (Width - Ui.F(8f)) / Math.Max(1, _items.Length); }
        }

        private int IndexAt(int x)
        {
            float local = x - Ui.F(4f);
            int idx = (int)Math.Floor(local / SegmentWidth);
            if (idx < 0) idx = 0;
            if (idx >= _items.Length) idx = _items.Length - 1;
            return idx;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = IndexAt(e.X);
            if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                SelectedIndex = IndexAt(e.X);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Up)
            {
                SelectedIndex = Math.Max(0, _selectedIndex - 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Down)
            {
                SelectedIndex = Math.Min(_items.Length - 1, _selectedIndex + 1);
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Home) { SelectedIndex = 0; e.Handled = true; }
            else if (e.KeyCode == Keys.End) { SelectedIndex = _items.Length - 1; e.Handled = true; }
        }

        protected override void PaintControl(Graphics g)
        {
            RectangleF rect = new RectangleF(Ui.F(1f), Ui.F(1f), Width - Ui.F(2f), Height - Ui.F(2f));
            float radius = Ui.F(13f);
            Ui.FillRound(g, Color.FromArgb(11, 18, 32), rect, radius);
            Ui.DrawRound(g, Ui.Border, Ui.F(1f), new RectangleF(rect.X + Ui.F(0.5f), rect.Y + Ui.F(0.5f), rect.Width - Ui.F(1f), rect.Height - Ui.F(1f)), radius);

            float segW = SegmentWidth;
            for (int i = 0; i < _items.Length; i++)
            {
                RectangleF seg = new RectangleF(Ui.F(4f) + segW * i + Ui.F(2f), Ui.F(5f), segW - Ui.F(4f), Height - Ui.F(10f));
                bool selected = i == _selectedIndex;
                if (selected)
                {
                    Color selTop = Enabled ? Color.FromArgb(44, 59, 88) : Color.FromArgb(31, 43, 67);
                    Color selBottom = Enabled ? Color.FromArgb(33, 46, 73) : Color.FromArgb(26, 37, 59);
                    Ui.FillRoundGradient(g, seg, Ui.F(9f), selTop, selBottom);
                    Ui.DrawRound(g, Enabled ? Color.FromArgb(72, 93, 130) : Color.FromArgb(54, 70, 100), Ui.F(1f), new RectangleF(seg.X + Ui.F(0.5f), seg.Y + Ui.F(0.5f), seg.Width - Ui.F(1f), seg.Height - Ui.F(1f)), Ui.F(9f));
                }
                else if (Hovered && _hoverIndex == i && Enabled)
                {
                    Ui.FillRound(g, Ui.A(Color.White, 8), seg, Ui.F(9f));
                }
                Color fg = !Enabled ? (selected ? Ui.TextSoft : Ui.Dim) : (selected ? Ui.Text : (Hovered && _hoverIndex == i ? Ui.TextSoft : Ui.Muted));
                Ui.DrawText(g, _items[i], Ui.GetFont(9.2f, selected ? FontStyle.Bold : FontStyle.Regular), fg, seg, StringAlignment.Center, StringAlignment.Center);
            }
            if (ShowFocus)
            {
                Ui.DrawRound(g, Ui.A(Ui.Mint, 180), Ui.F(1.5f), new RectangleF(rect.X + Ui.F(0.75f), rect.Y + Ui.F(0.75f), rect.Width - Ui.F(1.5f), rect.Height - Ui.F(1.5f)), radius);
            }
        }
    }

    public sealed class Chip : PaintedControl
    {
        private bool _selected;

        public bool Selected
        {
            get { return _selected; }
            set { if (_selected != value) { _selected = value; Invalidate(); } }
        }

        public Color AccentColor { get; set; }

        public Chip(string text, Color accent)
        {
            Text = text;
            AccentColor = accent;
            Cursor = Cursors.Hand;
            AccessibleRole = AccessibleRole.RadioButton;
            AccessibleName = text;
            Size = Ui.Sz(132, 36);
        }

        public override string Text
        {
            get { return base.Text; }
            set { base.Text = value; Invalidate(); }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            ActivateFromKeyboard(e);
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled) base.OnClick(e);
        }

        protected override void PaintControl(Graphics g)
        {
            RectangleF rect = new RectangleF(Ui.F(1f), Ui.F(1f), Width - Ui.F(2f), Height - Ui.F(2f) - Ui.F(1f));
            float radius = Ui.F(11f);
            Color accent = AccentColor;
            Color top;
            Color bottom;
            Color border;
            Color fg;
            if (!Enabled)
            {
                top = Color.FromArgb(17, 25, 42);
                bottom = Color.FromArgb(14, 21, 36);
                border = Ui.A(Ui.Border, 140);
                fg = Ui.Dim;
            }
            else if (Selected)
            {
                top = Ui.Mix(Color.FromArgb(23, 34, 56), accent, 0.16f);
                bottom = Ui.Mix(Color.FromArgb(16, 25, 43), accent, 0.06f);
                border = Ui.A(accent, 200);
                fg = Ui.Mix(Ui.Text, accent, 0.18f);
            }
            else if (Hovered)
            {
                top = Color.FromArgb(24, 35, 58);
                bottom = Color.FromArgb(18, 27, 46);
                border = Ui.BorderHi;
                fg = Ui.TextSoft;
            }
            else
            {
                top = Color.FromArgb(16, 25, 43);
                bottom = Color.FromArgb(13, 20, 36);
                border = Ui.Border;
                fg = Ui.Muted;
            }
            Ui.FillRoundGradient(g, rect, radius, top, bottom);
            Ui.DrawRound(g, border, Ui.F(Selected ? 1.4f : 1f), new RectangleF(rect.X + Ui.F(Selected ? 0.7f : 0.5f), rect.Y + Ui.F(Selected ? 0.7f : 0.5f), rect.Width - Ui.F(Selected ? 1.4f : 1f), rect.Height - Ui.F(Selected ? 1.4f : 1f)), radius);
            Ui.DrawText(g, Text, Ui.GetFont(9.2f, Selected ? FontStyle.Bold : FontStyle.Regular), fg, rect, StringAlignment.Center, StringAlignment.Center);
            if (ShowFocus)
            {
                Ui.DrawRound(g, Ui.A(Color.White, 150), Ui.F(1.4f), new RectangleF(rect.X + Ui.F(0.7f), rect.Y + Ui.F(0.7f), rect.Width - Ui.F(1.4f), rect.Height - Ui.F(1.4f)), radius);
            }
        }
    }

    public sealed class Stepper : PaintedControl
    {
        private int _value;
        private int _hotZone;

        public event EventHandler ValueChanged;

        public string Label { get; private set; }
        public int MaxValue { get; private set; }
        public Color AccentColor { get; set; }

        public int Value
        {
            get { return _value; }
            set
            {
                int clamped = Math.Max(0, Math.Min(MaxValue, value));
                if (clamped == _value) return;
                _value = clamped;
                Invalidate();
            }
        }

        public Stepper(string label, int maxValue, Color accent)
        {
            Label = label;
            MaxValue = maxValue;
            AccentColor = accent;
            AccessibleRole = AccessibleRole.SpinButton;
            AccessibleName = label;
            AccessibleDescription = "可用加减按钮、鼠标滚轮或上下方向键调整";
            Size = Ui.Sz(166, 64);
        }

        private float MinusCx { get { return Width - Ui.F(51f); } }
        private float PlusCx { get { return Width - Ui.F(19f); } }
        private float BtnCy { get { return Height / 2f - Ui.F(1f); } }
        private float BtnR { get { return Ui.F(15f); } }

        private int ZoneAt(int x, int y)
        {
            if (!Enabled) return 0;
            float dxMinus = x - MinusCx;
            float dxPlus = x - PlusCx;
            float dy = y - BtnCy;
            float hit = BtnR + Ui.F(4f);
            if (dxMinus * dxMinus + dy * dy <= hit * hit) return -1;
            if (dxPlus * dxPlus + dy * dy <= hit * hit) return 1;
            return 0;
        }

        private void Change(int delta)
        {
            if (!Enabled) return;
            int span = MaxValue + 1;
            int next = ((_value + delta) % span + span) % span;
            if (next == _value) return;
            _value = next;
            Invalidate();
            EventHandler handler = ValueChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int zone = ZoneAt(e.X, e.Y);
            if (zone != _hotZone) { _hotZone = zone; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hotZone = 0;
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            int zone = ZoneAt(e.X, e.Y);
            if (zone != 0)
            {
                Pressed = true;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            bool wasPressed = Pressed;
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            int zone = ZoneAt(e.X, e.Y);
            if (wasPressed && zone != 0) Change(zone);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Enabled) Change(e.Delta > 0 ? 1 : -1);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Right) { Change(1); e.Handled = true; }
            else if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Left) { Change(-1); e.Handled = true; }
            else if (e.KeyCode == Keys.Home) { SetValueDirect(0); e.Handled = true; }
            else if (e.KeyCode == Keys.End) { SetValueDirect(MaxValue); e.Handled = true; }
        }

        private void SetValueDirect(int value)
        {
            if (value == _value) return;
            _value = Math.Max(0, Math.Min(MaxValue, value));
            Invalidate();
            EventHandler handler = ValueChanged;
            if (handler != null) handler(this, EventArgs.Empty);
        }

        protected override void PaintControl(Graphics g)
        {
            RectangleF rect = new RectangleF(Ui.F(1f), Ui.F(1f), Width - Ui.F(2f), Height - Ui.F(2f));
            float radius = Ui.F(15f);
            Ui.FillRound(g, Color.FromArgb(12, 19, 34), rect, radius);
            Ui.DrawRound(g, Enabled ? Ui.Border : Ui.A(Ui.Border, 140), Ui.F(1f), new RectangleF(rect.X + Ui.F(0.5f), rect.Y + Ui.F(0.5f), rect.Width - Ui.F(1f), rect.Height - Ui.F(1f)), radius);

            Color labelColor = Enabled ? Ui.Muted : Ui.Dim;
            Color valueColor = Enabled ? Ui.Text : Ui.Dim;
            Ui.DrawText(g, Label, Ui.GetFont(8.2f), labelColor, new RectangleF(Ui.F(16f), Ui.F(9f), Ui.F(80f), Ui.F(16f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, _value.ToString("00"), Ui.NumFont(19f, FontStyle.Bold), valueColor,
                new RectangleF(Ui.F(15f), Ui.F(25f), Ui.F(78f), Ui.F(31f)), StringAlignment.Near, StringAlignment.Center);

            DrawRoundButton(g, MinusCx, false, -1, Enabled);
            DrawRoundButton(g, PlusCx, true, 1, Enabled);
            if (ShowFocus)
            {
                Ui.DrawRound(g, Ui.A(AccentColor, 200), Ui.F(1.5f), new RectangleF(rect.X + Ui.F(0.75f), rect.Y + Ui.F(0.75f), rect.Width - Ui.F(1.5f), rect.Height - Ui.F(1.5f)), radius);
            }
        }

        private void DrawRoundButton(Graphics g, float cx, bool plus, int zone, bool enabled)
        {
            float r = BtnR;
            float cy = BtnCy;
            RectangleF circle = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
            Color accent = AccentColor;
            bool hot = enabled && _hotZone == zone;
            Color fill = hot ? Ui.A(accent, 34) : Color.FromArgb(22, 32, 52);
            Color border = hot ? Ui.A(accent, 150) : (enabled ? Ui.Border : Color.FromArgb(28, 39, 60));
            Color glyph = enabled ? (hot ? accent : Ui.TextSoft) : Ui.Dim;
            if (hot && Pressed) fill = Ui.A(accent, 60);
            Ui.FillRound(g, fill, circle, r);
            Ui.DrawRound(g, border, Ui.F(1f), new RectangleF(circle.X + Ui.F(0.5f), circle.Y + Ui.F(0.5f), circle.Width - Ui.F(1f), circle.Height - Ui.F(1f)), r);
            Icons.DrawPlusMinus(g, new RectangleF(cx - Ui.F(8f), cy - Ui.F(8f), Ui.F(16f), Ui.F(16f)), glyph, plus);
        }
    }

    public sealed class CountdownPanel : PaintedControl
    {
        private bool _active;
        private PowerAction _action = PowerAction.Shutdown;
        private string _remainingText = "00:00:00";
        private double _progress;
        private string _targetText = "—";
        private string _modeText = "—";

        public CountdownPanel()
        {
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            AccessibleRole = AccessibleRole.Grouping;
            AccessibleName = "倒计时状态";
        }

        public void SetIdle()
        {
            _active = false;
            _progress = 0;
            _targetText = "—";
            _modeText = "—";
            Invalidate();
        }

        public void SetActive(PowerAction action, string remainingText, double progress, string targetText, string modeText)
        {
            _active = true;
            _action = action;
            _remainingText = remainingText ?? "00:00:00";
            _progress = Math.Max(0, Math.Min(1, progress));
            _targetText = targetText ?? "—";
            _modeText = modeText ?? "—";
            Invalidate();
        }

        protected override void PaintControl(Graphics g)
        {
            float w = Width;
            float h = Height;
            RectangleF card = new RectangleF(Ui.F(2f), Ui.F(2f), w - Ui.F(4f), h - Ui.F(6f));
            float radius = Ui.F(22f);
            Color accent = _active ? Ui.ActionColor(_action) : Ui.Mint;

            // Layered shadow.
            using (SolidBrush s1 = new SolidBrush(Color.FromArgb(26, 0, 0, 0)))
            using (SolidBrush s2 = new SolidBrush(Color.FromArgb(36, 0, 0, 0)))
            {
                RectangleF r1 = card; r1.Y += Ui.F(4f); r1.Inflate(Ui.F(1f), Ui.F(1f));
                using (GraphicsPath p = Ui.RoundPath(r1, radius + Ui.F(1f))) g.FillPath(s1, p);
            }
            Ui.FillRoundGradient(g, card, radius, Color.FromArgb(22, 32, 55), Color.FromArgb(14, 22, 40));

            using (GraphicsPath clip = Ui.RoundPath(card, radius))
            {
                g.SetClip(clip);
                if (_active)
                {
                    using (SolidBrush glow = new SolidBrush(Ui.A(accent, 24)))
                    {
                        g.FillEllipse(glow, w / 2f - Ui.F(150f), Ui.F(28f), Ui.F(300f), Ui.F(260f));
                    }
                }
                using (SolidBrush glow2 = new SolidBrush(Ui.A(Ui.Sky, 12)))
                {
                    g.FillEllipse(glow2, -Ui.F(100f), h - Ui.F(150f), Ui.F(280f), Ui.F(220f));
                }
                g.ResetClip();
            }
            Ui.DrawRound(g, Ui.Border, Ui.F(1f), new RectangleF(card.X + Ui.F(0.5f), card.Y + Ui.F(0.5f), card.Width - Ui.F(1f), card.Height - Ui.F(1f)), radius);

            // Heading and live state.
            Ui.DrawText(g, "倒计时", Ui.GetFont(9.6f, FontStyle.Bold), Ui.TextSoft, new RectangleF(Ui.F(24f), Ui.F(20f), Ui.F(120f), Ui.F(22f)), StringAlignment.Near, StringAlignment.Center);
            RectangleF stateRect = new RectangleF(w - Ui.F(96f), Ui.F(20f), Ui.F(76f), Ui.F(22f));
            if (_active)
            {
                float dotR = Ui.F(3.5f);
                using (SolidBrush glow = new SolidBrush(Ui.A(accent, 70))) g.FillEllipse(glow, w - Ui.F(72f) - dotR - Ui.F(3f), Ui.F(31f) - dotR - Ui.F(3f), (dotR + Ui.F(3f)) * 2f, (dotR + Ui.F(3f)) * 2f);
                using (SolidBrush dot = new SolidBrush(accent)) g.FillEllipse(dot, w - Ui.F(72f) - dotR, Ui.F(31f) - dotR, dotR * 2f, dotR * 2f);
                Ui.DrawText(g, "进行中", Ui.GetFont(8.4f, FontStyle.Bold), accent, new RectangleF(w - Ui.F(65f), Ui.F(20f), Ui.F(45f), Ui.F(22f)), StringAlignment.Near, StringAlignment.Center);
            }
            else
            {
                Ui.DrawText(g, "待命", Ui.GetFont(8.4f, FontStyle.Bold), Ui.Dim, stateRect, StringAlignment.Far, StringAlignment.Center);
            }

            // Ring.
            float cx = w / 2f;
            float cy = Ui.F(176f);
            float ringR = Ui.F(86f);
            float stroke = Ui.F(11f);
            RectangleF ring = new RectangleF(cx - ringR, cy - ringR, ringR * 2f, ringR * 2f);
            using (Pen track = new Pen(Color.FromArgb(24, 255, 255, 255), stroke))
            {
                g.DrawEllipse(track, ring);
            }
            using (Pen inner = new Pen(Color.FromArgb(12, 255, 255, 255), Ui.F(1f)))
            {
                float ir = ringR - stroke * 0.5f - Ui.F(4f);
                g.DrawEllipse(inner, cx - ir, cy - ir, ir * 2f, ir * 2f);
            }
            if (_active && _progress > 0.0005)
            {
                using (Pen glow = new Pen(Ui.A(accent, 40), stroke + Ui.F(10f)))
                {
                    glow.StartCap = LineCap.Round;
                    glow.EndCap = LineCap.Round;
                    g.DrawArc(glow, ring, -90f, (float)(359.8 * _progress));
                }
                using (Pen arc = new Pen(accent, stroke))
                {
                    arc.StartCap = LineCap.Round;
                    arc.EndCap = LineCap.Round;
                    g.DrawArc(arc, ring, -90f, (float)(359.8 * _progress));
                }
            }

            // Ring center.
            if (_active)
            {
                Ui.DrawText(g, _remainingText, Ui.NumFont(22f, FontStyle.Bold), Ui.Text,
                    new RectangleF(cx - Ui.F(82f), cy - Ui.F(29f), Ui.F(164f), Ui.F(38f)), StringAlignment.Center, StringAlignment.Center);
                Ui.DrawText(g, "后" + PowerActions.DisplayName(_action), Ui.GetFont(8.8f, FontStyle.Bold), accent,
                    new RectangleF(cx - Ui.F(70f), cy + Ui.F(13f), Ui.F(140f), Ui.F(22f)), StringAlignment.Center, StringAlignment.Center);
            }
            else
            {
                Ui.DrawText(g, "待命", Ui.GetFont(17f, FontStyle.Bold), Ui.TextSoft,
                    new RectangleF(cx - Ui.F(70f), cy - Ui.F(27f), Ui.F(140f), Ui.F(34f)), StringAlignment.Center, StringAlignment.Center);
                Ui.DrawText(g, "尚未开始计时", Ui.GetFont(8.4f), Ui.Muted,
                    new RectangleF(cx - Ui.F(80f), cy + Ui.F(8f), Ui.F(160f), Ui.F(22f)), StringAlignment.Center, StringAlignment.Center);
            }

            // Divider and plan rows.
            using (Pen div = new Pen(Color.FromArgb(14, 255, 255, 255), Ui.F(1f)))
            {
                g.DrawLine(div, Ui.F(24f), Ui.F(291f), w - Ui.F(24f), Ui.F(291f));
            }

            string actionText = _active ? PowerActions.DisplayName(_action) : "—";
            DrawRow(g, w, Ui.F(304f), "动作", actionText, _active ? Ui.Text : Ui.TextDim);
            DrawRow(g, w, Ui.F(338f), "执行时间", _active ? _targetText : "—", _active ? Ui.Text : Ui.TextDim);
            DrawRow(g, w, Ui.F(372f), "计时方式", _active ? _modeText : "—", _active ? Ui.TextSoft : Ui.TextDim);

            // Privacy badge.
            RectangleF badge = new RectangleF(Ui.F(18f), Ui.F(426f), w - Ui.F(36f), Ui.F(58f));
            Ui.FillRound(g, Ui.A(Ui.Mint, 9), badge, Ui.F(13f));
            Ui.DrawRound(g, Ui.A(Ui.Mint, 48), Ui.F(1f), new RectangleF(badge.X + Ui.F(0.5f), badge.Y + Ui.F(0.5f), badge.Width - Ui.F(1f), badge.Height - Ui.F(1f)), Ui.F(13f));
            Icons.DrawShield(g, new RectangleF(badge.X + Ui.F(13f), badge.Y + Ui.F(15f), Ui.F(24f), Ui.F(27f)), Ui.Mint, Color.FromArgb(17, 30, 44));
            Ui.DrawText(g, "本地运行 · 不联网", Ui.GetFont(8.7f, FontStyle.Bold), Color.FromArgb(164, 242, 226),
                new RectangleF(badge.X + Ui.F(47f), badge.Y + Ui.F(10f), badge.Width - Ui.F(54f), Ui.F(20f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, "不收集、不上传任何数据", Ui.GetFont(7.9f), Ui.Muted,
                new RectangleF(badge.X + Ui.F(47f), badge.Y + Ui.F(29f), badge.Width - Ui.F(54f), Ui.F(18f)), StringAlignment.Near, StringAlignment.Center);
        }

        private void DrawRow(Graphics g, float w, float y, string label, string value, Color valueColor)
        {
            Ui.DrawText(g, label, Ui.GetFont(8.9f), Ui.Muted, new RectangleF(Ui.F(24f), y, Ui.F(80f), Ui.F(22f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, value, Ui.GetFont(8.9f, FontStyle.Bold), valueColor, new RectangleF(w - Ui.F(188f), y, Ui.F(164f), Ui.F(22f)), StringAlignment.Far, StringAlignment.Center);
        }
    }
}
