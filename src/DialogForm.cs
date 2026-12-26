using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PowerTimer
{
    internal static class NativeMethods
    {
        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 0x2;

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        public static void BeginWindowDrag(IntPtr handle)
        {
            ReleaseCapture();
            SendMessage(handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, IntPtr.Zero);
        }
    }

    public sealed class DialogForm : Form
    {
        private readonly string _title;
        private readonly string _message;
        private readonly Color _accent;
        private readonly PillButton _confirmButton;
        private readonly PillButton _cancelButton;

        public bool Confirmed { get; private set; }

        private DialogForm(string title, string message, string confirmText, string cancelText, Color accent, bool destructive)
        {
            _title = title ?? string.Empty;
            _message = message ?? string.Empty;
            _accent = accent;
            Confirmed = false;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(17, 26, 45);
            Size = Ui.Sz(452, 256);
            MinimumSize = Size;
            MaximumSize = Size;
            Text = title;

            _confirmButton = new PillButton();
            _confirmButton.Variant = PillVariant.Primary;
            _confirmButton.AccentColor = accent;
            _confirmButton.Text = confirmText ?? "确定";
            _confirmButton.Size = Ui.Sz(150, 46);
            _confirmButton.Click += delegate { Confirmed = true; Close(); };

            if (!string.IsNullOrEmpty(cancelText))
            {
                _cancelButton = new PillButton();
                _cancelButton.Variant = PillVariant.Secondary;
                _cancelButton.AccentColor = accent;
                _cancelButton.Text = cancelText;
                _cancelButton.Size = Ui.Sz(132, 46);
                _cancelButton.Click += delegate { Confirmed = false; Close(); };
                Controls.Add(_cancelButton);
            }

            Controls.Add(_confirmButton);
            LayoutButtons();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000; // CS_DROPSHADOW
                return cp;
            }
        }

        private void LayoutButtons()
        {
            int confirmX = Width - Ui.S(28) - _confirmButton.Width;
            int y = Height - Ui.S(18) - _confirmButton.Height;
            _confirmButton.Location = new Point(confirmX, y);
            if (_cancelButton != null)
            {
                _cancelButton.Location = new Point(confirmX - Ui.S(12) - _cancelButton.Width, y);
            }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width > 0 && Height > 0)
            {
                using (GraphicsPath path = Ui.RoundPath(new RectangleF(0, 0, Width, Height), Ui.F(20f)))
                {
                    Region old = Region;
                    Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_cancelButton != null) ActiveControl = _cancelButton;
            else ActiveControl = _confirmButton;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.SetQuality(g);
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), Color.FromArgb(20, 31, 54), Color.FromArgb(12, 20, 37), 90f))
            {
                g.FillRectangle(bg, ClientRectangle);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Ui.SetQuality(g);

            // Icon roundel.
            float cx = Ui.F(54f);
            float cy = Ui.F(52f);
            float r = Ui.F(22f);
            RectangleF circle = new RectangleF(cx - r, cy - r, r * 2f, r * 2f);
            Ui.FillRound(g, Ui.A(_accent, 36), circle, r);
            Ui.DrawRound(g, Ui.A(_accent, 120), Ui.F(1f), new RectangleF(circle.X + Ui.F(0.5f), circle.Y + Ui.F(0.5f), circle.Width - Ui.F(1f), circle.Height - Ui.F(1f)), r);
            Icons.DrawAlert(g, new RectangleF(cx - Ui.F(12f), cy - Ui.F(12f), Ui.F(24f), Ui.F(24f)), _accent);

            Ui.DrawText(g, _title, Ui.GetFont(14f, FontStyle.Bold), Ui.Text,
                new RectangleF(Ui.F(90f), Ui.F(26f), Width - Ui.F(122f), Ui.F(32f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, "PowerTimer", Ui.GetFont(8f, FontStyle.Bold), Ui.A(_accent, 210),
                new RectangleF(Ui.F(90f), Ui.F(58f), Ui.F(250f), Ui.F(18f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawWrapped(g, _message, Ui.GetFont(9.4f), Ui.TextSoft,
                new RectangleF(Ui.F(34f), Ui.F(92f), Width - Ui.F(68f), Ui.F(82f)), StringAlignment.Near, StringAlignment.Near);

            float penW = Ui.F(1f);
            Ui.DrawRound(g, Color.FromArgb(50, 70, 102), penW, new RectangleF(penW / 2f, penW / 2f, Width - penW, Height - penW), Ui.F(20f));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.BeginWindowDrag(Handle);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                e.Handled = true;
                Confirmed = false;
                Close();
            }
        }

        public static bool Ask(IWin32Window owner, string title, string message, string confirmText, string cancelText, Color accent)
        {
            using (DialogForm dialog = new DialogForm(title, message, confirmText, cancelText, accent, true))
            {
                dialog.ShowDialog(owner);
                return dialog.Confirmed;
            }
        }

        public static void Inform(IWin32Window owner, string title, string message, Color accent)
        {
            using (DialogForm dialog = new DialogForm(title, message, "知道了", null, accent, false))
            {
                dialog.ShowDialog(owner);
            }
        }
    }
}
