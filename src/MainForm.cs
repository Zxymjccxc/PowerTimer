using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Windows.Forms;

namespace PowerTimer
{
    public sealed class MainForm : Form
    {
        private const int FormW = 940;
        private const int FormH = 720;
        private const int MarginX = 28;
        private const int LeftW = 558;
        private const int RightX = 602;
        private const int RightW = 310;
        private const int BodyY = 150;
        private const int BodyH = 514;
        private const int PrimaryY = 610;

        private readonly int[] _presetMinutes = new int[] { 15, 30, 60, 120 };
        private readonly ActionCard[] _cards = new ActionCard[3];
        private readonly Chip[] _chips = new Chip[4];

        private SegmentedControl _modeControl;
        private Stepper _hours;
        private Stepper _minutes;
        private PillButton _primary;
        private PillButton _cancel;
        private CountdownPanel _countdown;
        private IconButton _minButton;
        private IconButton _closeButton;

        private NotifyIcon _tray;
        private ContextMenuStrip _trayMenu;
        private ToolStripMenuItem _trayCancelItem;
        private System.Windows.Forms.Timer _tickTimer;

        private readonly CountdownModel _model = new CountdownModel();
        private PowerAction _selectedAction = PowerAction.Shutdown;
        private bool _timedMode = true;
        private int _selectedPreset = 30;
        private bool _osShutdownArmed;
        private bool _updating;
        private bool _triggering;
        private bool _reallyExit;
        private bool _trayBalloonShownForTimer;
        private string _errorText;
        private string _noticeText;
        private DateTime _noticeUntil;
        private string _lastTrayText = string.Empty;

        public MainForm()
        {
            Ui.Initialize();
            InitializeWindow();
            InitializeControls();
            InitializeTray();
            _tickTimer = new System.Windows.Forms.Timer();
            _tickTimer.Interval = 200;
            _tickTimer.Tick += OnTick;

            // Initial state: timed shutdown after 30 minutes, nothing running yet.
            _updating = true;
            _hours.Value = 30 / 60;
            _minutes.Value = 30 % 60;
            _updating = false;
            SelectAction(PowerAction.Shutdown);
            ApplyPresetVisuals();
            ApplyModeVisuals();
            UpdatePrimaryText();
            _countdown.SetIdle();
            UpdateTrayMenu();
            UpdateWindowTitle();
        }

        private void InitializeWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            KeyPreview = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Ui.BgTop;
            ClientSize = new Size(Ui.S(FormW), Ui.S(FormH));
            MinimumSize = ClientSize;
            MaximumSize = ClientSize;
            Text = "PowerTimer · 电源定时助手";
            Font = Ui.GetFont(9f);
        }

        private void InitializeControls()
        {
            _countdown = new CountdownPanel();
            _countdown.Location = Ui.R(RightX, BodyY, RightW, BodyH).Location;
            _countdown.Size = Ui.R(RightX, BodyY, RightW, BodyH).Size;
            Controls.Add(_countdown);

            for (int i = 0; i < 3; i++)
            {
                PowerAction action = (PowerAction)i;
                ActionCard card = new ActionCard(action);
                card.Available = PowerActions.IsAvailable(action);
                Rectangle r = Ui.R(MarginX + i * 190, 176, 178, 130);
                card.Location = r.Location;
                card.Size = r.Size;
                card.Click += OnActionCardClick;
                _cards[i] = card;
                Controls.Add(card);
            }

            _modeControl = new SegmentedControl("立即执行", "定时执行");
            _modeControl.Location = Ui.R(MarginX, 346, 236, 40).Location;
            _modeControl.Size = Ui.R(MarginX, 346, 236, 40).Size;
            _modeControl.SelectedIndex = 1;
            _modeControl.SelectedIndexChanged += OnModeChanged;
            Controls.Add(_modeControl);

            string[] labels = new string[] { "15 分钟", "30 分钟", "1 小时", "2 小时" };
            for (int i = 0; i < _chips.Length; i++)
            {
                Chip chip = new Chip(labels[i], Ui.Coral);
                chip.Tag = _presetMinutes[i];
                Rectangle r = Ui.R(MarginX + i * 142, 400, 132, 36);
                chip.Location = r.Location;
                chip.Size = r.Size;
                chip.Click += OnChipClick;
                _chips[i] = chip;
                Controls.Add(chip);
            }

            _hours = new Stepper("小时", TimeFormat.MaxHours, Ui.Coral);
            _hours.Location = Ui.R(MarginX, 446, 166, 64).Location;
            _hours.Size = Ui.R(MarginX, 446, 166, 64).Size;
            _hours.ValueChanged += OnStepperValueChanged;
            Controls.Add(_hours);

            _minutes = new Stepper("分钟", TimeFormat.MaxMinutes, Ui.Coral);
            _minutes.Location = Ui.R(MarginX + 178, 446, 166, 64).Location;
            _minutes.Size = Ui.R(MarginX + 178, 446, 166, 64).Size;
            _minutes.ValueChanged += OnStepperValueChanged;
            Controls.Add(_minutes);

            _primary = new PillButton();
            _primary.Location = Ui.R(MarginX, PrimaryY, LeftW, 54).Location;
            _primary.Size = Ui.R(MarginX, PrimaryY, LeftW, 54).Size;
            _primary.ShowArrow = true;
            _primary.Click += OnPrimaryClick;
            Controls.Add(_primary);

            _cancel = new PillButton();
            _cancel.Variant = PillVariant.Secondary;
            _cancel.Text = "取消定时";
            _cancel.Location = Ui.R(406, PrimaryY, 180, 54).Location;
            _cancel.Size = Ui.R(406, PrimaryY, 180, 54).Size;
            _cancel.Visible = false;
            _cancel.Click += OnCancelClick;
            Controls.Add(_cancel);

            _minButton = new IconButton(IconButtonKind.Minimize);
            _minButton.Location = Ui.R(FormW - 104, 17, 34, 34).Location;
            _minButton.Size = Ui.R(FormW - 104, 17, 34, 34).Size;
            _minButton.Click += delegate { WindowState = FormWindowState.Minimized; };
            Controls.Add(_minButton);

            _closeButton = new IconButton(IconButtonKind.Close);
            _closeButton.Location = Ui.R(FormW - 62, 17, 34, 34).Location;
            _closeButton.Size = Ui.R(FormW - 62, 17, 34, 34).Size;
            _closeButton.Click += delegate { Close(); };
            Controls.Add(_closeButton);
        }

        private void InitializeTray()
        {
            _trayMenu = new ContextMenuStrip();
            ToolStripMenuItem openItem = new ToolStripMenuItem("打开主界面");
            openItem.Font = new Font(openItem.Font, FontStyle.Bold);
            openItem.Click += delegate { ShowMain(); };
            _trayCancelItem = new ToolStripMenuItem("取消定时");
            _trayCancelItem.Enabled = false;
            _trayCancelItem.Click += delegate { CancelTimerFromTray(); };
            ToolStripMenuItem exitItem = new ToolStripMenuItem("退出 PowerTimer");
            exitItem.Click += delegate { ExitRequested(); };
            _trayMenu.Items.Add(openItem);
            _trayMenu.Items.Add(_trayCancelItem);
            _trayMenu.Items.Add(new ToolStripSeparator());
            _trayMenu.Items.Add(exitItem);

            _tray = new NotifyIcon();
            _tray.Icon = LoadTrayIcon();
            _tray.Text = "PowerTimer · 就绪";
            _tray.ContextMenuStrip = _trayMenu;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowMain(); };
        }

        private Icon LoadTrayIcon()
        {
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null) return icon;
            }
            catch { }
            return (Icon)SystemIcons.Application.Clone();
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

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyRoundedRegion();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ApplyRoundedRegion();
        }

        private void ApplyRoundedRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            using (GraphicsPath path = Ui.RoundPath(new RectangleF(0, 0, Width, Height), Ui.F(22f)))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _tickTimer.Start();
            UpdateCountdown(DateTime.Now);
            ActiveControl = _primary;
        }

        // ---------------------------------------------------------------- painting

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Ui.SetQuality(g);
            using (LinearGradientBrush bg = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)), Ui.BgTop, Ui.BgBottom, 90f))
            {
                g.FillRectangle(bg, ClientRectangle);
            }
            using (SolidBrush g1 = new SolidBrush(Ui.A(Ui.Mint, 15)))
            {
                g.FillEllipse(g1, Ui.F(-190f), Ui.F(-200f), Ui.F(660f), Ui.F(500f));
            }
            using (SolidBrush g2 = new SolidBrush(Ui.A(Ui.Sky, 20)))
            {
                g.FillEllipse(g2, Width - Ui.F(420f), Height - Ui.F(310f), Ui.F(600f), Ui.F(480f));
            }
            using (SolidBrush g3 = new SolidBrush(Ui.A(Ui.Violet, 12)))
            {
                g.FillEllipse(g3, Ui.F(470f), Ui.F(70f), Ui.F(380f), Ui.F(310f));
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            Ui.SetQuality(g);
            Color accent = Ui.ActionColor(_selectedAction);

            // Window border.
            float penW = Ui.F(1f);
            Ui.DrawRound(g, Color.FromArgb(54, 73, 106), penW,
                new RectangleF(penW / 2f, penW / 2f, Width - penW, Height - penW), Ui.F(22f));

            // Brand mark and title.
            RectangleF brand = Ui.RF(28f, 17f, 36f, 36f);
            Ui.FillRoundGradient(g, brand, Ui.F(11f), Color.FromArgb(104, 243, 219), Color.FromArgb(54, 178, 209));
            Icons.DrawPower(g, new RectangleF(brand.X + Ui.F(8f), brand.Y + Ui.F(8f), Ui.F(20f), Ui.F(20f)), Ui.Ink, 2.2f);
            Ui.DrawText(g, "电源定时助手", Ui.GetFont(10.8f, FontStyle.Bold), Ui.Text,
                Ui.RF(74f, 14f, 260f, 22f), StringAlignment.Near, StringAlignment.Center);
            string sub = PowerActions.DryRun ? "PowerTimer · 演练模式（不会真的执行）" : "PowerTimer · 离线电源助手";
            Ui.DrawText(g, sub, Ui.GetFont(7.9f, FontStyle.Bold), PowerActions.DryRun ? Ui.Amber : Ui.Muted,
                Ui.RF(74f, 35f, 420f, 17f), StringAlignment.Near, StringAlignment.Center);

            // Headline.
            Ui.DrawText(g, "该休息的时候，就休息。", Ui.GetFont(20.5f, FontStyle.Bold), Ui.Text,
                Ui.RF(28f, 68f, 640f, 40f), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, "选择关机、睡眠或休眠，立即执行，或交给倒计时。", Ui.GetFont(9.4f), Ui.Muted,
                Ui.RF(28f, 107f, 660f, 24f), StringAlignment.Near, StringAlignment.Center);

            DrawStatusChip(g);

            // Column labels.
            Ui.DrawText(g, "选择动作", Ui.GetFont(9.6f, FontStyle.Bold), Ui.TextSoft,
                Ui.RF(28f, 144f, 200f, 24f), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, "执行时间", Ui.GetFont(9.6f, FontStyle.Bold), Ui.TextSoft,
                Ui.RF(28f, 318f, 200f, 24f), StringAlignment.Near, StringAlignment.Center);
            if (_timedMode)
            {
                Ui.DrawText(g, "最长 23 小时 59 分钟", Ui.GetFont(8.1f), Ui.Dim,
                    Ui.RF(340f, 319f, 246f, 22f), StringAlignment.Far, StringAlignment.Center);
            }

            if (_timedMode) DrawTimedContent(g, accent);
            else DrawImmediateInfo(g, accent);

            // Footer.
            using (SolidBrush dot = new SolidBrush(Ui.A(Ui.Mint, 200)))
            {
                g.FillEllipse(dot, Ui.F(29f), Ui.F(690f), Ui.F(5f), Ui.F(5f));
            }
            Ui.DrawText(g, "计时进行中时，关闭窗口会最小化到系统托盘。", Ui.GetFont(8.1f), Ui.Muted,
                Ui.RF(42f, 680f, 480f, 22f), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, "v1.0.0  ·  MIT License  ·  完全离线", Ui.GetFont(8.1f), Ui.Dim,
                Ui.RF(FormW - 360f, 680f, 332f, 22f), StringAlignment.Far, StringAlignment.Center);
        }

        private void DrawStatusChip(Graphics g)
        {
            bool active = _model.IsActive;
            string text = active ? "倒计时中" : (PowerActions.DryRun ? "演练模式" : "就绪");
            Color color = active ? Ui.ActionColor(_model.Action) : (PowerActions.DryRun ? Ui.Amber : Ui.Mint);
            Font font = Ui.GetFont(8.9f, FontStyle.Bold);
            SizeF measured = g.MeasureString(text, font, 1000, StringFormat.GenericTypographic);
            float textW = measured.Width / Ui.Scale;
            float chipW = textW + 46f;
            RectangleF chip = new RectangleF(Width - Ui.F(28f) - Ui.F(chipW), Ui.F(83f), Ui.F(chipW), Ui.F(32f));
            Ui.FillRound(g, Ui.A(color, 20), chip, chip.Height / 2f);
            Ui.DrawRound(g, Ui.A(color, 82), Ui.F(1f), new RectangleF(chip.X + Ui.F(0.5f), chip.Y + Ui.F(0.5f), chip.Width - Ui.F(1f), chip.Height - Ui.F(1f)), chip.Height / 2f);

            float dotX = chip.X + Ui.F(17f);
            float dotY = chip.Y + chip.Height / 2f;
            float r = Ui.F(3.7f);
            using (SolidBrush glow = new SolidBrush(Ui.A(color, 60)))
            {
                g.FillEllipse(glow, dotX - r - Ui.F(4f), dotY - r - Ui.F(4f), (r + Ui.F(4f)) * 2f, (r + Ui.F(4f)) * 2f);
            }
            using (SolidBrush dot = new SolidBrush(color))
            {
                g.FillEllipse(dot, dotX - r, dotY - r, r * 2f, r * 2f);
            }
            Ui.DrawText(g, text, font, Ui.Mix(color, Color.White, 0.32f),
                new RectangleF(chip.X + Ui.F(28f), chip.Y, chip.Width - Ui.F(36f), chip.Height), StringAlignment.Near, StringAlignment.Center);
        }

        private void DrawImmediateInfo(Graphics g, Color accent)
        {
            RectangleF card = Ui.RF(28f, 402f, LeftW, 148f);
            Ui.FillRoundGradient(g, card, Ui.F(18f), Color.FromArgb(16, 26, 46), Color.FromArgb(12, 20, 36));
            Ui.DrawRound(g, Ui.Border, Ui.F(1f), new RectangleF(card.X + Ui.F(0.5f), card.Y + Ui.F(0.5f), card.Width - Ui.F(1f), card.Height - Ui.F(1f)), Ui.F(18f));
            Ui.FillRound(g, Ui.A(accent, 200), new RectangleF(card.X + Ui.F(1.5f), card.Y + Ui.F(24f), Ui.F(3f), card.Height - Ui.F(48f)), Ui.F(1.5f));

            float icx = card.X + Ui.F(46f);
            float icy = card.Y + Ui.F(47f);
            float ir = Ui.F(20f);
            RectangleF circle = new RectangleF(icx - ir, icy - ir, ir * 2f, ir * 2f);
            Ui.FillRound(g, Ui.A(accent, 34), circle, ir);
            Ui.DrawRound(g, Ui.A(accent, 105), Ui.F(1f), new RectangleF(circle.X + Ui.F(0.5f), circle.Y + Ui.F(0.5f), circle.Width - Ui.F(1f), circle.Height - Ui.F(1f)), ir);
            Icons.DrawAction(g, _selectedAction, new RectangleF(icx - Ui.F(11f), icy - Ui.F(11f), Ui.F(22f), Ui.F(22f)), accent);

            Ui.DrawText(g, "立即执行 · " + PowerActions.DisplayName(_selectedAction), Ui.GetFont(11.4f, FontStyle.Bold), Ui.Text,
                new RectangleF(card.X + Ui.F(80f), card.Y + Ui.F(21f), card.Width - Ui.F(100f), Ui.F(28f)), StringAlignment.Near, StringAlignment.Center);
            Ui.DrawText(g, "确认后会立刻向 Windows 发出「" + PowerActions.DisplayName(_selectedAction) + "」指令。", Ui.GetFont(9.1f), Ui.TextSoft,
                new RectangleF(card.X + Ui.F(80f), card.Y + Ui.F(51f), card.Width - Ui.F(96f), Ui.F(21f)), StringAlignment.Near, StringAlignment.Center);
            string detail = _selectedAction == PowerAction.Sleep
                ? "电脑会进入低功耗状态，未保存的工作会保留在内存中。"
                : (_selectedAction == PowerAction.Hibernate
                    ? "当前状态会保存到硬盘，随后完全断电。"
                    : "未保存的工作可能丢失，请先保存所有文件。");
            Ui.DrawText(g, detail, Ui.GetFont(9.1f), Ui.Muted,
                new RectangleF(card.X + Ui.F(80f), card.Y + Ui.F(73f), card.Width - Ui.F(96f), Ui.F(21f)), StringAlignment.Near, StringAlignment.Center);

            if (_noticeText != null)
            {
                DrawNoticeLine(g, new RectangleF(card.X + Ui.F(80f), card.Y + Ui.F(105f), card.Width - Ui.F(98f), Ui.F(26f)), Ui.Mint);
            }
            else
            {
                RectangleF badge = new RectangleF(card.X + Ui.F(80f), card.Y + Ui.F(106f), Ui.F(114f), Ui.F(25f));
                Ui.FillRound(g, Ui.A(accent, 22), badge, badge.Height / 2f);
                Ui.DrawRound(g, Ui.A(accent, 82), Ui.F(1f), new RectangleF(badge.X + Ui.F(0.5f), badge.Y + Ui.F(0.5f), badge.Width - Ui.F(1f), badge.Height - Ui.F(1f)), badge.Height / 2f);
                Ui.DrawText(g, "需要二次确认", Ui.GetFont(8.0f, FontStyle.Bold), Ui.Mix(accent, Color.White, 0.25f), badge, StringAlignment.Center, StringAlignment.Center);
            }
        }

        private void DrawTimedContent(Graphics g, Color accent)
        {
            RectangleF bar = Ui.RF(28f, 522f, LeftW, 46f);
            if (_errorText != null)
            {
                Ui.FillRound(g, Ui.A(Ui.Danger, 15), bar, Ui.F(14f));
                Ui.DrawRound(g, Ui.A(Ui.Danger, 95), Ui.F(1f), new RectangleF(bar.X + Ui.F(0.5f), bar.Y + Ui.F(0.5f), bar.Width - Ui.F(1f), bar.Height - Ui.F(1f)), Ui.F(14f));
                Icons.DrawAlert(g, new RectangleF(bar.X + Ui.F(16f), bar.Y + Ui.F(13f), Ui.F(20f), Ui.F(20f)), Ui.Danger);
                Ui.DrawText(g, _errorText, Ui.GetFont(9.1f, FontStyle.Bold), Ui.Mix(Ui.Danger, Color.White, 0.28f),
                    new RectangleF(bar.X + Ui.F(46f), bar.Y, bar.Width - Ui.F(62f), bar.Height), StringAlignment.Near, StringAlignment.Center);
                return;
            }
            if (_noticeText != null)
            {
                Ui.FillRound(g, Ui.A(Ui.Mint, 12), bar, Ui.F(14f));
                Ui.DrawRound(g, Ui.A(Ui.Mint, 70), Ui.F(1f), new RectangleF(bar.X + Ui.F(0.5f), bar.Y + Ui.F(0.5f), bar.Width - Ui.F(1f), bar.Height - Ui.F(1f)), Ui.F(14f));
                DrawNoticeLine(g, new RectangleF(bar.X + Ui.F(16f), bar.Y, bar.Width - Ui.F(32f), bar.Height), Ui.Mint);
                return;
            }

            bool active = _model.IsActive;
            Ui.FillRound(g, Color.FromArgb(11, 18, 33), bar, Ui.F(14f));
            Ui.DrawRound(g, active ? Ui.A(accent, 72) : Ui.Border, Ui.F(1f), new RectangleF(bar.X + Ui.F(0.5f), bar.Y + Ui.F(0.5f), bar.Width - Ui.F(1f), bar.Height - Ui.F(1f)), Ui.F(14f));
            Icons.DrawClock(g, new RectangleF(bar.X + Ui.F(16f), bar.Y + Ui.F(13f), Ui.F(20f), Ui.F(20f)), accent, 1.7f);
            Ui.DrawText(g, active ? "正在计时" : "预计执行", Ui.GetFont(8.9f), active ? accent : Ui.Muted,
                new RectangleF(bar.X + Ui.F(45f), bar.Y, Ui.F(70f), bar.Height), StringAlignment.Near, StringAlignment.Center);

            if (active)
            {
                DateTime now = DateTime.Now;
                string value = TimeFormat.FormatTarget(now, _model.Target) + "   ·   " + TimeFormat.FormatDelay(_model.Total) + " 后";
                Ui.DrawText(g, value, Ui.GetFont(9.2f, FontStyle.Bold), Ui.Mix(Ui.Text, accent, 0.16f),
                    new RectangleF(bar.X + Ui.F(112f), bar.Y, bar.Width - Ui.F(128f), bar.Height), StringAlignment.Near, StringAlignment.Center);
            }
            else if (TimeFormat.IsValidDelay(_hours.Value, _minutes.Value))
            {
                TimeSpan delay = TimeFormat.MakeDelay(_hours.Value, _minutes.Value);
                DateTime now = DateTime.Now;
                string value = TimeFormat.FormatTarget(now, now.Add(delay)) + "   ·   " + TimeFormat.FormatDelay(delay) + " 后";
                Ui.DrawText(g, value, Ui.GetFont(9.2f, FontStyle.Bold), Ui.Mix(Ui.Text, accent, 0.16f),
                    new RectangleF(bar.X + Ui.F(112f), bar.Y, bar.Width - Ui.F(128f), bar.Height), StringAlignment.Near, StringAlignment.Center);
            }
            else
            {
                Ui.DrawText(g, "设置大于 0 的时长后显示执行时间", Ui.GetFont(8.9f), Ui.Muted,
                    new RectangleF(bar.X + Ui.F(112f), bar.Y, bar.Width - Ui.F(128f), bar.Height), StringAlignment.Near, StringAlignment.Center);
            }
        }

        private void DrawNoticeLine(Graphics g, RectangleF rect, Color color)
        {
            float r = Ui.F(9f);
            RectangleF circle = new RectangleF(rect.X + Ui.F(1f), rect.Y + rect.Height / 2f - r, r * 2f, r * 2f);
            Ui.FillRound(g, Ui.A(color, 36), circle, r);
            Icons.DrawCheck(g, new RectangleF(circle.X + Ui.F(4f), circle.Y + Ui.F(4f), circle.Width - Ui.F(8f), circle.Height - Ui.F(8f)), color, 1.7f);
            Ui.DrawText(g, _noticeText, Ui.GetFont(8.7f, FontStyle.Bold), Ui.Mix(color, Color.White, 0.25f),
                new RectangleF(rect.X + Ui.F(27f), rect.Y, rect.Width - Ui.F(27f), rect.Height), StringAlignment.Near, StringAlignment.Center);
        }

        // ---------------------------------------------------------------- interaction logic

        private void OnActionCardClick(object sender, EventArgs e)
        {
            if (_model.IsActive) return;
            ActionCard card = sender as ActionCard;
            if (card == null) return;
            if (!card.Available)
            {
                string message = card.Action == PowerAction.Hibernate
                    ? "Windows 报告此设备当前未启用休眠。\n\n可在管理员终端运行 powercfg /hibernate on，然后重新打开本软件。"
                    : "Windows 报告当前设备不支持睡眠。\n\n请检查电源设置或设备驱动。";
                DialogForm.Inform(this, "「" + PowerActions.DisplayName(card.Action) + "」当前不可用", message, Ui.Amber);
                return;
            }
            SelectAction(card.Action);
        }

        private void SelectAction(PowerAction action)
        {
            _selectedAction = action;
            for (int i = 0; i < _cards.Length; i++) _cards[i].Selected = i == (int)action;
            ClearError();
            ClearNotice();
            ApplyAccent();
            UpdatePrimaryText();
            Invalidate();
        }

        private void ApplyAccent()
        {
            Color accent = Ui.ActionColor(_selectedAction);
            _primary.AccentColor = accent;
            _cancel.AccentColor = accent;
            _hours.AccentColor = accent;
            _minutes.AccentColor = accent;
            for (int i = 0; i < _chips.Length; i++) _chips[i].AccentColor = accent;
            _primary.Invalidate();
            _cancel.Invalidate();
            _hours.Invalidate();
            _minutes.Invalidate();
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            if (_model.IsActive) return;
            _timedMode = _modeControl.SelectedIndex == 1;
            ClearError();
            ClearNotice();
            ApplyModeVisuals();
            UpdatePrimaryText();
            Invalidate();
        }

        private void ApplyModeVisuals()
        {
            for (int i = 0; i < _chips.Length; i++) _chips[i].Visible = _timedMode;
            _hours.Visible = _timedMode;
            _minutes.Visible = _timedMode;
        }

        private void OnChipClick(object sender, EventArgs e)
        {
            if (_model.IsActive) return;
            Chip chip = sender as Chip;
            if (chip == null) return;
            int preset = (int)chip.Tag;
            _selectedPreset = preset;
            _updating = true;
            _hours.Value = preset / 60;
            _minutes.Value = preset % 60;
            _updating = false;
            ClearError();
            ClearNotice();
            ApplyPresetVisuals();
            Invalidate();
        }

        private void ApplyPresetVisuals()
        {
            for (int i = 0; i < _chips.Length; i++) _chips[i].Selected = _presetMinutes[i] == _selectedPreset;
        }

        private void OnStepperValueChanged(object sender, EventArgs e)
        {
            if (_updating) return;
            if (_selectedPreset != -1)
            {
                _selectedPreset = -1;
                ApplyPresetVisuals();
            }
            ClearError();
            ClearNotice();
            Invalidate();
        }

        private void UpdatePrimaryText()
        {
            if (_model.IsActive)
            {
                _primary.Text = "倒计时进行中";
                _primary.ShowArrow = false;
            }
            else if (_timedMode)
            {
                _primary.Text = "开始倒计时";
                _primary.ShowArrow = true;
            }
            else
            {
                _primary.Text = "立即" + PowerActions.DisplayName(_selectedAction);
                _primary.ShowArrow = true;
            }
            _primary.Invalidate();
        }

        private void ClearError()
        {
            _errorText = null;
        }

        private void ClearNotice()
        {
            _noticeText = null;
        }

        private void SetNotice(string text, int seconds)
        {
            _noticeText = text;
            _noticeUntil = DateTime.Now.AddSeconds(seconds);
            _errorText = null;
            Invalidate();
        }

        private void OnPrimaryClick(object sender, EventArgs e)
        {
            if (_model.IsActive) return;
            if (_timedMode) StartTimedFromUi();
            else ExecuteImmediateFromUi();
        }

        private void StartTimedFromUi()
        {
            if (!TimeFormat.IsValidDelay(_hours.Value, _minutes.Value))
            {
                _errorText = "请先设置大于 0 的时长。";
                _noticeText = null;
                Invalidate();
                _hours.Focus();
                return;
            }
            TimeSpan delay = TimeFormat.MakeDelay(_hours.Value, _minutes.Value);
            string actionName = PowerActions.DisplayName(_selectedAction);
            PowerExecutionKind kind = PowerActions.KindFor(_selectedAction, true);
            string message = "将在 " + TimeFormat.FormatDelay(delay) + " 后执行「" + actionName + "」。\n" +
                (kind == PowerExecutionKind.ScheduledByOs
                    ? "Windows 会接管关机倒计时，即使关闭本软件也会执行；可在本软件中取消。"
                    : "请保持本软件运行，倒计时结束前可随时取消。");
            bool confirmed = DialogForm.Ask(this, "开始倒计时？", message, PowerActions.DryRun ? "开始演练" : "开始倒计时", "再想想", Ui.ActionColor(_selectedAction));
            if (!confirmed) return;

            PowerExecutionResult armed = PowerActions.Arm(_selectedAction, delay);
            if (!armed.Success)
            {
                DialogForm.Inform(this, "无法开始倒计时", armed.Message, Ui.Danger);
                return;
            }

            ClearError();
            ClearNotice();
            _model.Start(_selectedAction, delay, DateTime.Now);
            _osShutdownArmed = kind == PowerExecutionKind.ScheduledByOs;
            _trayBalloonShownForTimer = false;
            LockControls(true);
            UpdateCountdown(DateTime.Now);
            UpdateWindowTitle(DateTime.Now);
            UpdateTrayMenu();
            Invalidate();
        }

        private void ExecuteImmediateFromUi()
        {
            string actionName = PowerActions.DisplayName(_selectedAction);
            string detail;
            if (_selectedAction == PowerAction.Shutdown)
                detail = "所有正在运行的程序都会被关闭，未保存的工作可能丢失。";
            else if (_selectedAction == PowerAction.Sleep)
                detail = "电脑会进入低功耗状态，未保存的工作会保留在内存中。";
            else
                detail = "系统会将当前状态保存到硬盘并完全断电，请确保磁盘空间充足。";

            bool confirmed = DialogForm.Ask(this, "立即" + actionName + "？", detail + "\n此操作会立即生效。",
                PowerActions.DryRun ? "模拟" + actionName : "立即" + actionName, "再想想", Ui.ActionColor(_selectedAction));
            if (!confirmed) return;

            ClearError();
            ClearNotice();
            PowerExecutionResult result = PowerActions.ExecuteNow(_selectedAction);
            if (!result.Success)
            {
                DialogForm.Inform(this, "执行失败", result.Message, Ui.Danger);
                return;
            }
            if (PowerActions.DryRun)
            {
                SetNotice("演练：已模拟「立即" + actionName + "」，没有执行真实操作。", 8);
                if (!Visible) _tray.ShowBalloonTip(4000, "PowerTimer 演练完成", "已模拟立即" + actionName + "，没有执行真实操作。", ToolTipIcon.Info);
            }
            else if (_selectedAction == PowerAction.Shutdown)
            {
                // The OS will close the app as part of the shutdown.
            }
            else
            {
                // Returning here means the machine resumed; show it is ready again.
                SetNotice("已从" + actionName + "恢复，PowerTimer 随时待命。", 6);
            }
        }

        private void OnCancelClick(object sender, EventArgs e)
        {
            TryCancelActiveTimer(false);
        }

        private void CancelTimerFromTray()
        {
            if (TryCancelActiveTimer(true))
            {
                if (!Visible)
                {
                    _tray.ShowBalloonTip(2500, "PowerTimer", "已取消定时。", ToolTipIcon.Info);
                }
            }
        }

        private bool TryCancelActiveTimer(bool fromTray)
        {
            if (!_model.IsActive) return true;
            if (_osShutdownArmed)
            {
                PowerExecutionResult result = PowerActions.CancelOsShutdown();
                if (!result.Success)
                {
                    ShowMain();
                    DialogForm.Inform(Visible ? this : null, "无法取消关机", result.Message, Ui.Danger);
                    return false;
                }
            }
            EndCountdown();
            SetNotice("已取消定时。", 4);
            return true;
        }

        private void OnTick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            if (_model.IsActive)
            {
                UpdateCountdown(now);
                UpdateWindowTitle(now);
                if (_model.IsDue(now))
                {
                    HandleDue();
                    return;
                }
            }
            if (_noticeText != null && now >= _noticeUntil)
            {
                _noticeText = null;
                Invalidate();
            }
        }

        private void HandleDue()
        {
            if (_triggering || !_model.IsActive) return;
            _triggering = true;
            PowerAction action = _model.Action;
            bool osArmed = _osShutdownArmed;

            if (osArmed)
            {
                // Windows has fired (or is firing) the shutdown it owns; release the UI state.
                EndCountdown();
                _triggering = false;
                return;
            }

            PowerExecutionResult result = PowerActions.ExecuteNow(action);
            bool dryRun = PowerActions.DryRun;
            EndCountdown();
            _triggering = false;

            if (!result.Success)
            {
                ShowMain();
                DialogForm.Inform(Visible ? this : null, "执行失败", result.Message, Ui.Danger);
                return;
            }
            if (dryRun)
            {
                string message = "演练：已模拟在到点后执行「" + PowerActions.DisplayName(action) + "」，没有真实操作。";
                SetNotice(message, 8);
                if (!Visible) _tray.ShowBalloonTip(4000, "PowerTimer 演练完成", message, ToolTipIcon.Info);
            }
            else
            {
                // A successful sleep/hibernate returns here after the machine wakes.
                SetNotice("已从" + PowerActions.DisplayName(action) + "恢复，PowerTimer 随时待命。", 6);
            }
        }

        private void UpdateCountdown(DateTime now)
        {
            if (!_model.IsActive)
            {
                _countdown.SetIdle();
                UpdateTrayStatus(null);
                return;
            }
            TimeSpan remaining = _model.RemainingAt(now);
            double progress = _model.ProgressAt(now);
            string targetText = TimeFormat.FormatTarget(now, _model.Target);
            string modeText = _osShutdownArmed ? "Windows 系统计划" : "应用内计时";
            string remainingText = TimeFormat.FormatCountdown(remaining);
            _countdown.SetActive(_model.Action, remainingText, progress, targetText, modeText);
            UpdateTrayStatus(remainingText + " 后" + PowerActions.DisplayName(_model.Action));
        }

        private void UpdateTrayStatus(string suffix)
        {
            string text;
            if (string.IsNullOrEmpty(suffix))
            {
                text = PowerActions.DryRun ? "PowerTimer · 演练就绪" : "PowerTimer · 就绪";
            }
            else
            {
                text = "PowerTimer · " + suffix;
            }
            if (text.Length > 63) text = text.Substring(0, 63);
            if (text == _lastTrayText) return;
            _lastTrayText = text;
            if (_tray != null) _tray.Text = text;
        }

        private void UpdateWindowTitle() { UpdateWindowTitle(DateTime.Now); }

        private void UpdateWindowTitle(DateTime now)
        {
            string title;
            if (_model.IsActive)
            {
                title = TimeFormat.FormatCountdown(_model.RemainingAt(now)) + " 后" + PowerActions.DisplayName(_model.Action) + " · PowerTimer";
            }
            else
            {
                title = "PowerTimer · 电源定时助手";
            }
            if (PowerActions.DryRun) title += " [演练模式]";
            if (Text != title) Text = title;
        }

        private void UpdateTrayMenu()
        {
            if (_trayCancelItem != null) _trayCancelItem.Enabled = _model.IsActive;
        }

        private void LockControls(bool locked)
        {
            for (int i = 0; i < _cards.Length; i++) _cards[i].Enabled = !locked;
            _modeControl.Enabled = !locked;
            for (int i = 0; i < _chips.Length; i++) _chips[i].Enabled = !locked;
            _hours.Enabled = !locked;
            _minutes.Enabled = !locked;
            _primary.Enabled = !locked;
            _cancel.Visible = locked;
            _cancel.Enabled = locked;
            _cancel.AccentColor = Ui.ActionColor(_selectedAction);

            if (locked)
            {
                _primary.Location = Ui.R(MarginX, PrimaryY, 366, 54).Location;
                _primary.Size = Ui.R(MarginX, PrimaryY, 366, 54).Size;
                _cancel.Location = Ui.R(406, PrimaryY, 180, 54).Location;
                _cancel.Size = Ui.R(406, PrimaryY, 180, 54).Size;
                UpdatePrimaryText();
            }
            else
            {
                _primary.Location = Ui.R(MarginX, PrimaryY, LeftW, 54).Location;
                _primary.Size = Ui.R(MarginX, PrimaryY, LeftW, 54).Size;
                UpdatePrimaryText();
            }
            _cancel.Invalidate();
            _modeControl.Invalidate();
        }

        private void EndCountdown()
        {
            _model.Stop();
            _osShutdownArmed = false;
            LockControls(false);
            _countdown.SetIdle();
            UpdateTrayStatus(null);
            UpdateTrayMenu();
            UpdateWindowTitle();
            Invalidate();
        }

        // ---------------------------------------------------------------- window, tray and exit

        public void ShowMain()
        {
            try
            {
                if (IsDisposed) return;
                if (!Visible) Show();
                if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
                ShowInTaskbar = true;
                Activate();
                BringToFront();
                Invalidate();
            }
            catch { }
        }

        private void HideToTray()
        {
            Hide();
            if (!_trayBalloonShownForTimer)
            {
                _trayBalloonShownForTimer = true;
                _tray.ShowBalloonTip(3500, "PowerTimer 仍在计时", "关闭窗口不会中断计时。点击托盘图标可恢复，右键可取消定时。", ToolTipIcon.Info);
            }
        }

        private void ExitRequested()
        {
            if (_model.IsActive)
            {
                string message = "计时仍在进行。退出会取消当前定时，确定退出吗？";
                IWin32Window owner = Visible ? this : null;
                bool confirmed = DialogForm.Ask(owner, "退出 PowerTimer？", message, "取消定时并退出", "继续计时", Ui.Amber);
                if (!confirmed) return;
                if (!TryCancelActiveTimer(false)) return;
            }
            _reallyExit = true;
            if (_tray != null) _tray.Visible = false;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_reallyExit && e.CloseReason == CloseReason.UserClosing)
            {
                if (_model.IsActive)
                {
                    e.Cancel = true;
                    HideToTray();
                    return;
                }
                _reallyExit = true;
            }
            base.OnFormClosing(e);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            if (_tickTimer != null)
            {
                _tickTimer.Stop();
                _tickTimer.Dispose();
            }
            if (_tray != null)
            {
                _tray.Visible = false;
                _tray.Dispose();
            }
            if (_trayMenu != null) _trayMenu.Dispose();
            base.OnFormClosed(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y < Ui.S(64))
            {
                NativeMethods.BeginWindowDrag(Handle);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape && _noticeText != null)
            {
                _noticeText = null;
                Invalidate();
            }
        }
    }
}
