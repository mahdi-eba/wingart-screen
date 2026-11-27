using System;
using System.Diagnostics;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WingArtScreen
{
    internal sealed class MainForm : Form
    {
        // --- noir palette
        private static readonly Color Bg = Color.FromArgb(8, 8, 8);
        private static readonly Color Surface = Color.FromArgb(20, 20, 19);
        private static readonly Color Fg = Color.FromArgb(233, 229, 218);
        private static readonly Color Dim = Color.FromArgb(140, 136, 128);
        private static readonly Color Line = Color.FromArgb(70, 68, 63);

        private const string TelegramUrl = "https://t.me/wingartstudio";

        private readonly StreamServer _server = new StreamServer();
        private readonly NotifyIcon _tray = new NotifyIcon();
        private readonly System.Windows.Forms.Timer _addrTimer = new System.Windows.Forms.Timer();
        private readonly bool _startHidden;
        private bool _exiting;
        private bool _balloonShown;

        private Panel _pnlMain, _pnlAbout;
        private Label _navMain, _navAbout, _lblPin, _lblStatus, _lblAddrs, _lblUsb;
        private Button _btnToggle, _btnUsb, _btnNewPin, _btnVirtual;
        private CheckBox _chkTouch;
        private bool _fillingMon;
        private ComboBox _cmbQuality, _cmbFps, _cmbMonitor;
        private bool _loading = true;

        private static readonly string[] QualityNames = { "Low  (fastest)", "Balanced", "High", "Ultra" };
        private static readonly int[] QualityValues = { 40, 60, 80, 92 };
        private static readonly int[] FpsValues = { 15, 24, 30, 45, 60 };

        public MainForm(bool startHidden)
        {
            _startHidden = startHidden;
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Text = "WingArt Screen";
            BackColor = Bg;
            ForeColor = Fg;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(520, 760);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildHeader();
            BuildMainPanel();
            BuildAboutPanel();
            BuildTray();
            ShowTab(true);

            _server.StatusChanged += OnStatus;
            _addrTimer.Interval = 5000;
            _addrTimer.Tick += delegate { RefreshAddresses(); };
            _addrTimer.Start();

            Load += delegate { StartBroadcast(); };
        }

        protected override void SetVisibleCore(bool value)
        {
            // Start in the tray when launched with --tray (autostart).
            if (_startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        // ------------------------------------------------------------ UI building

        private Label MakeLabel(string text, Font font, Color color, Rectangle r, ContentAlignment align)
        {
            return new Label
            {
                Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent,
                Bounds = r, TextAlign = align, AutoSize = false
            };
        }

        private Button MakeButton(string text, Rectangle r, bool filled)
        {
            var b = new Button
            {
                Text = text, Bounds = r, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Font = new Font("Georgia", 11f, FontStyle.Bold),
                BackColor = filled ? Fg : Bg, ForeColor = filled ? Bg : Fg, UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Fg;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = filled ? Color.White : Color.FromArgb(38, 38, 36);
            b.FlatAppearance.MouseDownBackColor = filled ? Dim : Color.FromArgb(60, 60, 56);
            return b;
        }

        private ComboBox MakeCombo(Rectangle r)
        {
            return new ComboBox
            {
                Bounds = r, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Surface, ForeColor = Fg, Font = new Font("Georgia", 11f)
            };
        }

        private void BuildHeader()
        {
            Controls.Add(MakeLabel("W I N G A R T   S C R E E N", new Font("Georgia", 20f, FontStyle.Bold), Fg,
                new Rectangle(20, 34, 480, 44), ContentAlignment.MiddleCenter));
            Controls.Add(MakeLabel("A SECOND SCREEN FOR THE SILVER AGE", new Font("Georgia", 9f, FontStyle.Italic), Dim,
                new Rectangle(20, 80, 480, 22), ContentAlignment.MiddleCenter));

            _navMain = MakeLabel("PROJECTION", new Font("Georgia", 11f, FontStyle.Bold), Fg,
                new Rectangle(110, 116, 150, 28), ContentAlignment.MiddleCenter);
            _navAbout = MakeLabel("ABOUT US", new Font("Georgia", 11f, FontStyle.Bold), Dim,
                new Rectangle(260, 116, 150, 28), ContentAlignment.MiddleCenter);
            _navMain.Cursor = _navAbout.Cursor = Cursors.Hand;
            _navMain.Click += delegate { ShowTab(true); };
            _navAbout.Click += delegate { ShowTab(false); };
            Controls.Add(_navMain);
            Controls.Add(_navAbout);
        }

        private void BuildMainPanel()
        {
            _pnlMain = new Panel { Bounds = new Rectangle(30, 156, 460, 590), BackColor = Color.Transparent };

            _pnlMain.Controls.Add(MakeLabel("ACCESS CODE", new Font("Georgia", 9f, FontStyle.Bold), Dim,
                new Rectangle(0, 0, 460, 20), ContentAlignment.MiddleCenter));

            var pinBox = new Panel { Bounds = new Rectangle(110, 24, 240, 74), BackColor = Surface, BorderStyle = BorderStyle.FixedSingle };
            _lblPin = MakeLabel(Settings.Pin, new Font("Courier New", 38f, FontStyle.Bold), Fg,
                new Rectangle(0, 0, 238, 72), ContentAlignment.MiddleCenter);
            pinBox.Controls.Add(_lblPin);
            _pnlMain.Controls.Add(pinBox);

            _btnNewPin = MakeButton("NEW CODE", new Rectangle(170, 108, 120, 30), false);
            _btnNewPin.Font = new Font("Georgia", 9f, FontStyle.Bold);
            _btnNewPin.Click += delegate { Settings.Pin = Settings.NewPin(); Settings.Save(); _lblPin.Text = Settings.Pin; };
            _pnlMain.Controls.Add(_btnNewPin);

            _lblStatus = MakeLabel("", new Font("Georgia", 12f, FontStyle.Bold), Fg,
                new Rectangle(0, 156, 460, 26), ContentAlignment.MiddleCenter);
            _pnlMain.Controls.Add(_lblStatus);

            _lblAddrs = MakeLabel("", new Font("Courier New", 10f), Dim,
                new Rectangle(0, 186, 460, 56), ContentAlignment.TopCenter);
            _pnlMain.Controls.Add(_lblAddrs);

            _pnlMain.Controls.Add(MakeLabel("PICTURE QUALITY", new Font("Georgia", 9f, FontStyle.Bold), Dim,
                new Rectangle(20, 250, 200, 20), ContentAlignment.MiddleLeft));
            _pnlMain.Controls.Add(MakeLabel("FRAME RATE", new Font("Georgia", 9f, FontStyle.Bold), Dim,
                new Rectangle(250, 250, 200, 20), ContentAlignment.MiddleLeft));

            _cmbQuality = MakeCombo(new Rectangle(20, 274, 200, 30));
            _cmbQuality.Items.AddRange(QualityNames);
            _cmbFps = MakeCombo(new Rectangle(250, 274, 190, 30));
            foreach (int f in FpsValues) _cmbFps.Items.Add(f + " fps");

            int qi = 1, fi = 2;
            for (int i = 0; i < QualityValues.Length; i++) if (QualityValues[i] <= Settings.Quality) qi = i;
            for (int i = 0; i < FpsValues.Length; i++) if (FpsValues[i] <= Settings.Fps) fi = i;
            _cmbQuality.SelectedIndex = qi;
            _cmbFps.SelectedIndex = fi;
            _loading = false;
            _cmbQuality.SelectedIndexChanged += delegate { ApplyChoices(); };
            _cmbFps.SelectedIndexChanged += delegate { ApplyChoices(); };
            _pnlMain.Controls.Add(_cmbQuality);
            _pnlMain.Controls.Add(_cmbFps);

            _pnlMain.Controls.Add(MakeLabel("SCREEN TO SHARE", new Font("Georgia", 9f, FontStyle.Bold), Dim,
                new Rectangle(20, 316, 420, 20), ContentAlignment.MiddleLeft));
            _cmbMonitor = MakeCombo(new Rectangle(20, 340, 420, 30));
            FillMonitors();
            _cmbMonitor.DropDown += delegate { if (_cmbMonitor.Items.Count != Screen.AllScreens.Length + 1) FillMonitors(); };
            _cmbMonitor.SelectedIndexChanged += delegate
            {
                var it = _cmbMonitor.SelectedItem as MonItem;
                if (it != null && !_fillingMon) { Settings.Monitor = it.Device; Settings.Save(); }
            };
            _pnlMain.Controls.Add(_cmbMonitor);

            _chkTouch = new CheckBox
            {
                Text = "Allow touch control from the phone / tablet", Checked = Settings.TouchEnabled,
                ForeColor = Fg, BackColor = Color.Transparent, Font = new Font("Georgia", 10f),
                Bounds = new Rectangle(20, 380, 420, 26), AutoSize = false
            };
            _chkTouch.CheckedChanged += delegate { Settings.TouchEnabled = _chkTouch.Checked; Settings.Save(); };
            _pnlMain.Controls.Add(_chkTouch);

            _btnToggle = MakeButton("STOP BROADCAST", new Rectangle(20, 418, 420, 46), true);
            _btnToggle.Click += delegate { ToggleBroadcast(); };
            _pnlMain.Controls.Add(_btnToggle);

            _btnUsb = MakeButton("USB CABLE SETUP", new Rectangle(20, 474, 420, 40), false);
            _btnUsb.Click += delegate { SetupUsb(); };
            _pnlMain.Controls.Add(_btnUsb);

            _btnVirtual = MakeButton("ADD A VIRTUAL SCREEN (EXTEND)", new Rectangle(20, 522, 420, 40), false);
            _btnVirtual.Click += delegate { ShowVirtualHelp(); };
            _pnlMain.Controls.Add(_btnVirtual);

            _lblUsb = MakeLabel("", new Font("Georgia", 9f, FontStyle.Italic), Dim,
                new Rectangle(10, 566, 440, 40), ContentAlignment.TopCenter);
            _pnlMain.Controls.Add(_lblUsb);

            Controls.Add(_pnlMain);
        }

        private void BuildAboutPanel()
        {
            _pnlAbout = new Panel { Bounds = new Rectangle(30, 156, 460, 590), BackColor = Color.Transparent, Visible = false };

            _pnlAbout.Controls.Add(MakeLabel("WingArt Screen", new Font("Georgia", 18f, FontStyle.Bold), Fg,
                new Rectangle(0, 10, 460, 36), ContentAlignment.MiddleCenter));

            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            _pnlAbout.Controls.Add(MakeLabel("version " + v.Major + "." + v.Minor + "." + v.Build,
                new Font("Courier New", 10f), Dim, new Rectangle(0, 46, 460, 22), ContentAlignment.MiddleCenter));

            _pnlAbout.Controls.Add(MakeLabel(
                "Turn your Android phone or tablet into a second screen for Windows, over Wi-Fi or a USB cable. " +
                "Light on resources, quiet, and dressed in black and white.",
                new Font("Georgia", 11f), Fg, new Rectangle(20, 92, 420, 90), ContentAlignment.TopCenter));

            _pnlAbout.Controls.Add(MakeLabel("ABOUT US", new Font("Georgia", 9f, FontStyle.Bold), Dim,
                new Rectangle(0, 200, 460, 20), ContentAlignment.MiddleCenter));
            _pnlAbout.Controls.Add(MakeLabel("Made with care by WingArt Studio.",
                new Font("Georgia", 12f, FontStyle.Italic), Fg, new Rectangle(0, 224, 460, 28), ContentAlignment.MiddleCenter));

            var fa = MakeLabel("\u062F\u0631\u0628\u0627\u0631\u0647 \u0645\u0627: \u0633\u0627\u062E\u062A\u0647\u200C\u0634\u062F\u0647 \u062A\u0648\u0633\u0637 \u0627\u0633\u062A\u0648\u062F\u06CC\u0648 \u0648\u06CC\u0646\u06AF\u200C\u0622\u0631\u062A",
                new Font("Tahoma", 11f), Fg, new Rectangle(0, 256, 460, 28), ContentAlignment.MiddleCenter);
            fa.RightToLeft = RightToLeft.Yes;
            _pnlAbout.Controls.Add(fa);

            var link = new LinkLabel
            {
                Text = TelegramUrl, Font = new Font("Courier New", 12f, FontStyle.Bold), BackColor = Color.Transparent,
                LinkColor = Fg, ActiveLinkColor = Color.White, VisitedLinkColor = Dim,
                Bounds = new Rectangle(0, 300, 460, 28), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand
            };
            link.LinkClicked += delegate { OpenUrl(TelegramUrl); };
            _pnlAbout.Controls.Add(link);

            var btnLog = MakeButton("OPEN LOG FOLDER", new Rectangle(110, 360, 240, 38), false);
            btnLog.Click += delegate
            {
                try { System.IO.Directory.CreateDirectory(Log.Dir); Process.Start("explorer.exe", Log.Dir); }
                catch (Exception ex) { Log.Write(ex, "open log"); }
            };
            _pnlAbout.Controls.Add(btnLog);

            Controls.Add(_pnlAbout);
        }

        private void BuildTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Open WingArt Screen", null, delegate { ShowFromTray(); });
            menu.Items.Add("Exit", null, delegate { ExitApp(); });
            _tray.Text = "WingArt Screen";
            _tray.ContextMenuStrip = menu;
            _tray.Icon = Icon ?? SystemIcons.Application;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowFromTray(); };
        }

        private void ShowTab(bool main)
        {
            _pnlMain.Visible = main;
            _pnlAbout.Visible = !main;
            _navMain.ForeColor = main ? Fg : Dim;
            _navAbout.ForeColor = main ? Dim : Fg;
            Invalidate();
        }

        // double film-frame border
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var outer = new Pen(Line, 2f))
            using (var inner = new Pen(Color.FromArgb(45, 44, 41), 1f))
            using (var rule = new Pen(Line, 1f))
            {
                e.Graphics.DrawRectangle(outer, 8, 8, ClientSize.Width - 17, ClientSize.Height - 17);
                e.Graphics.DrawRectangle(inner, 14, 14, ClientSize.Width - 29, ClientSize.Height - 29);
                e.Graphics.DrawLine(rule, 90, 150, ClientSize.Width - 90, 150);
            }
        }

        // ------------------------------------------------------------ behaviour

        private void ApplyChoices()
        {
            if (_loading) return;
            if (_cmbQuality.SelectedIndex >= 0) Settings.Quality = QualityValues[_cmbQuality.SelectedIndex];
            if (_cmbFps.SelectedIndex >= 0) Settings.Fps = FpsValues[_cmbFps.SelectedIndex];
            Settings.Save();
        }

        private void StartBroadcast()
        {
            string err;
            if (!_server.Start(out err))
            {
                SetStatus("OFF AIR", false);
                MessageBox.Show(err, "WingArt Screen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            RefreshAddresses();
            UpdateToggle();
        }

        private void ToggleBroadcast()
        {
            if (_server.Running) _server.Stop(); else StartBroadcast();
            UpdateToggle();
        }

        private void UpdateToggle()
        {
            _btnToggle.Text = _server.Running ? "STOP BROADCAST" : "START BROADCAST";
        }

        private void OnStatus(string text, bool connected)
        {
            if (!IsHandleCreated || IsDisposed) return;
            try { BeginInvoke(new Action(delegate { SetStatus(text, connected); UpdateToggle(); })); }
            catch (InvalidOperationException) { }
        }

        private void SetStatus(string text, bool connected)
        {
            _lblStatus.Text = (_server.Running || connected ? "\u25CF  " : "\u25CB  ") + text;
            _lblStatus.ForeColor = (_server.Running || connected) ? Fg : Dim;
            _tray.Text = text.Length > 60 ? "WingArt Screen" : "WingArt Screen - " + text;
        }

        private void RefreshAddresses()
        {
            var sb = new StringBuilder();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string a = ua.Address.ToString();
                        if (a.StartsWith("169.254.")) continue;
                        if (sb.Length > 0) sb.AppendLine();
                        sb.Append("PC address:  ").Append(a);
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex, "RefreshAddresses"); }
            _lblAddrs.Text = sb.Length == 0 ? "Not connected to a network.\r\nUSB cable mode still works." : sb.ToString();
        }

        private sealed class MonItem
        {
            public string Device, Text;
            public override string ToString() { return Text; }
        }

        private void FillMonitors()
        {
            _fillingMon = true;
            try
            {
                _cmbMonitor.Items.Clear();
                var main = new MonItem { Device = "", Text = "Main display (mirror)" };
                _cmbMonitor.Items.Add(main);
                object sel = main;
                Screen[] all = Screen.AllScreens;
                for (int i = 0; i < all.Length; i++)
                {
                    var it = new MonItem
                    {
                        Device = all[i].DeviceName,
                        Text = "Display " + (i + 1) + (all[i].Primary ? " (main)" : "") + "  -  " + all[i].Bounds.Width + " x " + all[i].Bounds.Height
                    };
                    _cmbMonitor.Items.Add(it);
                    if (Settings.Monitor == it.Device) sel = it;
                }
                _cmbMonitor.SelectedItem = sel;
            }
            catch (Exception ex) { Log.Write(ex, "FillMonitors"); }
            finally { _fillingMon = false; }
        }

        private void ShowVirtualHelp()
        {
            var r = MessageBox.Show(
                "Extend mode needs a virtual monitor. WingArt Screen can stream any display you choose, so any virtual display driver works.\n\n" +
                "Free and open source option for Windows 10/11: Virtual Display Driver.\n" +
                "1. Download and install it from its releases page.\n" +
                "2. In Windows Settings > System > Display, set the new monitor to \"Extend these displays\".\n" +
                "3. Come back here and pick it under \"Screen to share\".\n\n" +
                "Open the download page now?",
                "WingArt Screen - Extend mode", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (r == DialogResult.Yes) OpenUrl("https://github.com/VirtualDrivers/Virtual-Display-Driver/releases");
        }

        private void SetupUsb()
        {
            _btnUsb.Enabled = false;
            _lblUsb.Text = "Looking for your phone...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok;
                string msg = Usb.Setup(out ok);
                try
                {
                    BeginInvoke(new Action(delegate { _lblUsb.Text = msg; _btnUsb.Enabled = true; }));
                }
                catch (InvalidOperationException) { }
            });
        }

        private static void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Exception ex) { Log.Write(ex, "OpenUrl"); }
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
        }

        private void ExitApp()
        {
            _exiting = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!_balloonShown)
                {
                    _balloonShown = true;
                    _tray.ShowBalloonTip(3000, "WingArt Screen", "Still running in the tray. Right-click the icon to exit.", ToolTipIcon.Info);
                }
                return;
            }
            _addrTimer.Stop();
            _server.StatusChanged -= OnStatus;
            _server.Stop();
            _tray.Visible = false;
            _tray.Dispose();
            base.OnFormClosing(e);
        }
    }
}
