using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using QRCoder;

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
        private bool _mainTab = true;

        private ToolStripMenuItem _miOpen, _miExit;
        private Panel _pnlMain, _pnlAbout;
        private Label _navMain, _navAbout, _lblPin, _lblStatus, _lblAddrs, _lblUsb, _langEn, _langFa;
        private Button _btnToggle, _btnUsb, _btnNewPin, _btnVirtual;
        private CheckBox _chkTouch;
        private PictureBox _picQr;
        private string _qrPayload;
        private ComboBox _cmbQuality, _cmbFps, _cmbMonitor;
        private bool _loading = true;
        private bool _fillingMon;
        private string _statusCode = "OFF";
        private bool _statusConnected;

        private static readonly string[] QualityKeys = { "q_low", "q_bal", "q_high", "q_ultra" };
        private static readonly int[] QualityValues = { 45, 60, 78, 90 };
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

            BuildTray();
            BuildUi();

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

        // ------------------------------------------------------------ helpers

        private static Font Fnt(float size, FontStyle style)
        {
            return new Font(Lang.Fa ? "Tahoma" : "Georgia", size, style);
        }

        private static void Rtl(Control c)
        {
            if (Lang.Fa) c.RightToLeft = RightToLeft.Yes;
        }

        private Label MakeLabel(string text, Font font, Color color, Rectangle r, ContentAlignment align)
        {
            var l = new Label
            {
                Text = text, Font = font, ForeColor = color, BackColor = Color.Transparent,
                Bounds = r, TextAlign = align, AutoSize = false
            };
            Rtl(l);
            return l;
        }

        private Button MakeButton(string text, Rectangle r, bool filled)
        {
            var b = new Button
            {
                Text = text, Bounds = r, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                Font = Fnt(11f, FontStyle.Bold),
                BackColor = filled ? Fg : Bg, ForeColor = filled ? Bg : Fg, UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderColor = Fg;
            b.FlatAppearance.BorderSize = 1;
            b.FlatAppearance.MouseOverBackColor = filled ? Color.White : Color.FromArgb(38, 38, 36);
            b.FlatAppearance.MouseDownBackColor = filled ? Dim : Color.FromArgb(60, 60, 56);
            Rtl(b);
            return b;
        }

        private ComboBox MakeCombo(Rectangle r)
        {
            var c = new ComboBox
            {
                Bounds = r, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Surface, ForeColor = Fg, Font = Fnt(11f, FontStyle.Regular)
            };
            Rtl(c);
            return c;
        }

        // ------------------------------------------------------------ UI building

        private void BuildUi()
        {
            SuspendLayout();
            while (Controls.Count > 0)
            {
                Control c = Controls[0];
                Controls.RemoveAt(0);
                c.Dispose();
            }

            BuildHeader();
            BuildMainPanel();
            BuildAboutPanel();
            ShowTab(_mainTab);

            _miOpen.Text = Lang.T("tray_open");
            _miExit.Text = Lang.T("tray_exit");
            ResumeLayout();

            UpdateToggle();
            RefreshAddresses();
            SetStatus(_statusCode, _statusConnected);
        }

        private void BuildHeader()
        {
            _langEn = MakeLabel("English", new Font("Georgia", 9f, Lang.Fa ? FontStyle.Regular : FontStyle.Bold),
                Lang.Fa ? Dim : Fg, new Rectangle(24, 18, 62, 20), ContentAlignment.MiddleCenter);
            _langFa = MakeLabel("فارسی", new Font("Tahoma", 9f, Lang.Fa ? FontStyle.Bold : FontStyle.Regular),
                Lang.Fa ? Fg : Dim, new Rectangle(88, 18, 50, 20), ContentAlignment.MiddleCenter);
            _langEn.RightToLeft = _langFa.RightToLeft = RightToLeft.No;
            _langEn.Cursor = _langFa.Cursor = Cursors.Hand;
            _langEn.Click += delegate { SetLanguage(false); };
            _langFa.Click += delegate { SetLanguage(true); };
            Controls.Add(_langEn);
            Controls.Add(_langFa);

            var title = MakeLabel("W I N G A R T   S C R E E N", new Font("Georgia", 20f, FontStyle.Bold), Fg,
                new Rectangle(20, 42, 480, 40), ContentAlignment.MiddleCenter);
            title.RightToLeft = RightToLeft.No;
            Controls.Add(title);
            Controls.Add(MakeLabel(Lang.T("tagline"), Fnt(9f, FontStyle.Italic), Dim,
                new Rectangle(20, 84, 480, 22), ContentAlignment.MiddleCenter));

            _navMain = MakeLabel(Lang.T("nav_main"), Fnt(11f, FontStyle.Bold), Fg,
                new Rectangle(110, 116, 150, 28), ContentAlignment.MiddleCenter);
            _navAbout = MakeLabel(Lang.T("nav_about"), Fnt(11f, FontStyle.Bold), Dim,
                new Rectangle(260, 116, 150, 28), ContentAlignment.MiddleCenter);
            _navMain.Cursor = _navAbout.Cursor = Cursors.Hand;
            _navMain.Click += delegate { ShowTab(true); };
            _navAbout.Click += delegate { ShowTab(false); };
            Controls.Add(_navMain);
            Controls.Add(_navAbout);
        }

        private void BuildMainPanel()
        {
            _loading = true;
            _pnlMain = new Panel { Bounds = new Rectangle(30, 156, 460, 590), BackColor = Color.Transparent };

            _pnlMain.Controls.Add(MakeLabel(Lang.T("access_code"), Fnt(9f, FontStyle.Bold), Dim,
                new Rectangle(10, 0, 250, 20), ContentAlignment.MiddleCenter));

            var pinBox = new Panel { Bounds = new Rectangle(10, 24, 250, 74), BackColor = Surface, BorderStyle = BorderStyle.FixedSingle };
            _lblPin = MakeLabel(Settings.Pin, new Font("Courier New", 38f, FontStyle.Bold), Fg,
                new Rectangle(0, 0, 248, 72), ContentAlignment.MiddleCenter);
            _lblPin.RightToLeft = RightToLeft.No;
            pinBox.Controls.Add(_lblPin);
            _pnlMain.Controls.Add(pinBox);

            _btnNewPin = MakeButton(Lang.T("new_code"), new Rectangle(70, 108, 130, 30), false);
            _btnNewPin.Font = Fnt(9f, FontStyle.Bold);
            _btnNewPin.Click += delegate { Settings.Pin = Settings.NewPin(); Settings.Save(); _lblPin.Text = Settings.Pin; UpdateQr(); };
            _pnlMain.Controls.Add(_btnNewPin);

            _pnlMain.Controls.Add(MakeLabel(Lang.T("qr_hint"), Fnt(9f, FontStyle.Italic), Dim,
                new Rectangle(0, 144, 280, 20), ContentAlignment.MiddleCenter));

            _picQr = new PictureBox { Bounds = new Rectangle(290, 0, 164, 164), BackColor = Fg, SizeMode = PictureBoxSizeMode.Zoom };
            _pnlMain.Controls.Add(_picQr);
            _qrPayload = null;

            _lblStatus = MakeLabel("", Fnt(12f, FontStyle.Bold), Fg,
                new Rectangle(0, 172, 460, 26), ContentAlignment.MiddleCenter);
            _pnlMain.Controls.Add(_lblStatus);

            _lblAddrs = MakeLabel("", new Font("Courier New", 10f), Dim,
                new Rectangle(0, 200, 460, 46), ContentAlignment.TopCenter);
            _pnlMain.Controls.Add(_lblAddrs);

            _pnlMain.Controls.Add(MakeLabel(Lang.T("quality"), Fnt(9f, FontStyle.Bold), Dim,
                new Rectangle(20, 250, 200, 20), ContentAlignment.MiddleLeft));
            _pnlMain.Controls.Add(MakeLabel(Lang.T("fps"), Fnt(9f, FontStyle.Bold), Dim,
                new Rectangle(250, 250, 200, 20), ContentAlignment.MiddleLeft));

            _cmbQuality = MakeCombo(new Rectangle(20, 274, 200, 30));
            foreach (string k in QualityKeys) _cmbQuality.Items.Add(Lang.T(k));
            _cmbFps = MakeCombo(new Rectangle(250, 274, 190, 30));
            foreach (int f in FpsValues) _cmbFps.Items.Add(f + " fps");

            int qi = 0, fi = 2;
            for (int i = 0; i < QualityValues.Length; i++) if (QualityValues[i] <= Settings.Quality) qi = i;
            for (int i = 0; i < FpsValues.Length; i++) if (FpsValues[i] <= Settings.Fps) fi = i;
            _cmbQuality.SelectedIndex = qi;
            _cmbFps.SelectedIndex = fi;
            _loading = false;
            _cmbQuality.SelectedIndexChanged += delegate { ApplyChoices(); };
            _cmbFps.SelectedIndexChanged += delegate { ApplyChoices(); };
            _pnlMain.Controls.Add(_cmbQuality);
            _pnlMain.Controls.Add(_cmbFps);

            _pnlMain.Controls.Add(MakeLabel(Lang.T("screen"), Fnt(9f, FontStyle.Bold), Dim,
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
                Text = Lang.T("touch"), Checked = Settings.TouchEnabled,
                ForeColor = Fg, BackColor = Color.Transparent, Font = Fnt(10f, FontStyle.Regular),
                Bounds = new Rectangle(20, 380, 420, 26), AutoSize = false
            };
            Rtl(_chkTouch);
            _chkTouch.CheckedChanged += delegate { Settings.TouchEnabled = _chkTouch.Checked; Settings.Save(); };
            _pnlMain.Controls.Add(_chkTouch);

            _btnToggle = MakeButton(Lang.T("btn_stop"), new Rectangle(20, 418, 420, 46), true);
            _btnToggle.Click += delegate { ToggleBroadcast(); };
            _pnlMain.Controls.Add(_btnToggle);

            _btnUsb = MakeButton(Lang.T("btn_usb"), new Rectangle(20, 474, 420, 40), false);
            _btnUsb.Click += delegate { SetupUsb(); };
            _pnlMain.Controls.Add(_btnUsb);

            _btnVirtual = MakeButton(Lang.T("btn_virtual"), new Rectangle(20, 522, 420, 40), false);
            _btnVirtual.Click += delegate { ShowVirtualHelp(); };
            _pnlMain.Controls.Add(_btnVirtual);

            _lblUsb = MakeLabel("", Fnt(9f, FontStyle.Italic), Dim,
                new Rectangle(10, 566, 440, 40), ContentAlignment.TopCenter);
            _pnlMain.Controls.Add(_lblUsb);

            Controls.Add(_pnlMain);
        }

        private void BuildAboutPanel()
        {
            _pnlAbout = new Panel { Bounds = new Rectangle(30, 156, 460, 590), BackColor = Color.Transparent, Visible = false };

            var name = MakeLabel("WingArt Screen", new Font("Georgia", 18f, FontStyle.Bold), Fg,
                new Rectangle(0, 10, 460, 36), ContentAlignment.MiddleCenter);
            name.RightToLeft = RightToLeft.No;
            _pnlAbout.Controls.Add(name);

            Version v = Assembly.GetExecutingAssembly().GetName().Version;
            _pnlAbout.Controls.Add(MakeLabel(Lang.T("ver") + " " + v.Major + "." + v.Minor + "." + v.Build,
                Fnt(10f, FontStyle.Regular), Dim, new Rectangle(0, 46, 460, 22), ContentAlignment.MiddleCenter));

            _pnlAbout.Controls.Add(MakeLabel(Lang.T("about_desc"), Fnt(11f, FontStyle.Regular), Fg,
                new Rectangle(20, 92, 420, 100), ContentAlignment.TopCenter));

            _pnlAbout.Controls.Add(MakeLabel(Lang.T("nav_about"), Fnt(9f, FontStyle.Bold), Dim,
                new Rectangle(0, 210, 460, 20), ContentAlignment.MiddleCenter));
            _pnlAbout.Controls.Add(MakeLabel(Lang.T("about_made"), Fnt(12f, FontStyle.Italic), Fg,
                new Rectangle(0, 234, 460, 28), ContentAlignment.MiddleCenter));

            var link = new LinkLabel
            {
                Text = TelegramUrl, Font = new Font("Courier New", 12f, FontStyle.Bold), BackColor = Color.Transparent,
                LinkColor = Fg, ActiveLinkColor = Color.White, VisitedLinkColor = Dim,
                Bounds = new Rectangle(0, 280, 460, 28), TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand
            };
            link.LinkClicked += delegate { OpenUrl(TelegramUrl); };
            _pnlAbout.Controls.Add(link);

            var btnLog = MakeButton(Lang.T("open_log"), new Rectangle(90, 350, 280, 38), false);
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
            _miOpen = new ToolStripMenuItem(Lang.T("tray_open"));
            _miOpen.Click += delegate { ShowFromTray(); };
            _miExit = new ToolStripMenuItem(Lang.T("tray_exit"));
            _miExit.Click += delegate { ExitApp(); };
            menu.Items.Add(_miOpen);
            menu.Items.Add(_miExit);
            _tray.Text = "WingArt Screen";
            _tray.ContextMenuStrip = menu;
            _tray.Icon = Icon ?? SystemIcons.Application;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowFromTray(); };
        }

        private void ShowTab(bool main)
        {
            _mainTab = main;
            _pnlMain.Visible = main;
            _pnlAbout.Visible = !main;
            _navMain.ForeColor = main ? Fg : Dim;
            _navAbout.ForeColor = main ? Dim : Fg;
            Invalidate();
        }

        private void SetLanguage(bool fa)
        {
            if (Lang.Fa == fa) return;
            Lang.Fa = fa;
            Settings.Language = fa ? "fa" : "en";
            Settings.Save();
            // rebuild after the click handler has finished (it lives on a control we are about to dispose)
            BeginInvoke(new Action(delegate { BuildUi(); }));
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
                SetStatus("OFF", false);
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
            _btnToggle.Text = Lang.T(_server.Running ? "btn_stop" : "btn_start");
        }

        private void OnStatus(string code, bool connected)
        {
            if (!IsHandleCreated || IsDisposed) return;
            try { BeginInvoke(new Action(delegate { SetStatus(code, connected); UpdateToggle(); })); }
            catch (InvalidOperationException) { }
        }

        private static string StatusText(string code)
        {
            if (code == "WAIT") return Lang.T("st_wait");
            if (code == "OFF") return Lang.T("st_off");
            if (code.StartsWith("LIVE:")) return Lang.F("st_live", code.Substring(5));
            return code;
        }

        private void SetStatus(string code, bool connected)
        {
            _statusCode = code;
            _statusConnected = connected;
            string text = StatusText(code);
            bool on = _server.Running || connected;
            _lblStatus.Text = (on ? "\u25CF  " : "\u25CB  ") + text;
            _lblStatus.ForeColor = on ? Fg : Dim;
            _tray.Text = ("WingArt Screen - " + text).Length > 60 ? "WingArt Screen" : "WingArt Screen - " + text;
        }

        private static bool IsPrivateIp(string a)
        {
            if (a.StartsWith("192.168.") || a.StartsWith("10.")) return true;
            if (!a.StartsWith("172.")) return false;
            string[] p = a.Split('.');
            int n;
            return p.Length > 1 && int.TryParse(p[1], out n) && n >= 16 && n <= 31;
        }

        private static List<string> LanIps()
        {
            var list = new List<string>();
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
                        list.Add(a);
                    }
                }
            }
            catch (Exception ex) { Log.Write(ex, "LanIps"); }
            return list;
        }

        private void RefreshAddresses()
        {
            var sb = new StringBuilder();
            foreach (string a in LanIps())
            {
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(Lang.T("addr")).Append(a);
                if (_server.ActivePort > 0 && _server.ActivePort != StreamServer.StreamPort) sb.Append(":").Append(_server.ActivePort);
            }
            _lblAddrs.Text = sb.Length == 0 ? Lang.T("no_net") : sb.ToString();
            UpdateQr();
        }

        /// <summary>wingart://c?h=127.0.0.1,192.168.1.5&amp;p=47801&amp;c=1234 : USB tunnel first, then the LAN addresses.</summary>
        private string BuildQrPayload()
        {
            var hosts = new List<string> { "127.0.0.1" };
            var all = LanIps();
            var priv = all.FindAll(IsPrivateIp);
            hosts.AddRange(priv.Count > 0 ? priv : all);
            int port = _server.ActivePort > 0 ? _server.ActivePort : StreamServer.StreamPort;
            return "wingart://c?h=" + string.Join(",", hosts.ToArray()) + "&p=" + port + "&c=" + Settings.Pin;
        }

        private void UpdateQr()
        {
            if (_picQr == null) return;
            try
            {
                string payload = BuildQrPayload();
                if (payload == _qrPayload && _picQr.Image != null) return;
                _qrPayload = payload;
                var gen = new QRCodeGenerator();
                QRCodeData data = gen.CreateQrCode(payload, QRCodeGenerator.ECCLevel.M);
                var qr = new QRCode(data);
                Bitmap bmp = qr.GetGraphic(4, Color.FromArgb(8, 8, 8), Fg, true);
                Image old = _picQr.Image;
                _picQr.Image = bmp;
                if (old != null) old.Dispose();
            }
            catch (Exception ex) { Log.Write(ex, "QR"); }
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
                var main = new MonItem { Device = "", Text = Lang.T("mon_main") };
                _cmbMonitor.Items.Add(main);
                object sel = main;
                Screen[] all = Screen.AllScreens;
                for (int i = 0; i < all.Length; i++)
                {
                    var it = new MonItem
                    {
                        Device = all[i].DeviceName,
                        Text = Lang.T("mon_disp") + " " + (i + 1) + (all[i].Primary ? Lang.T("mon_tag") : "") + "  -  " +
                               all[i].Bounds.Width + " x " + all[i].Bounds.Height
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
            var r = MessageBox.Show(Lang.T("virt_text"), Lang.T("virt_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button1, Lang.Fa ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0);
            if (r == DialogResult.Yes) OpenUrl("https://github.com/VirtualDrivers/Virtual-Display-Driver/releases");
        }

        private void SetupUsb()
        {
            _btnUsb.Enabled = false;
            _lblUsb.Text = Lang.T("usb_looking");
            int pcPort = _server.ActivePort > 0 ? _server.ActivePort : StreamServer.StreamPort;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool ok;
                string msg = Usb.Setup(pcPort, out ok);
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
                    _tray.ShowBalloonTip(3000, "WingArt Screen", Lang.T("tray_balloon"), ToolTipIcon.Info);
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
