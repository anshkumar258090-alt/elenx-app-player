using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ElenxFrameGen
{
    internal static class Theme
    {
        public static readonly Color ShellBg = Color.FromArgb(232, 236, 241);       // #E8ECF1 Soft Slate Grey
        public static readonly Color CardBg = Color.FromArgb(245, 247, 250);        // #F5F7FA Soft Off-White
        public static readonly Color WellBg = Color.FromArgb(222, 227, 234);        // #DEE3EA Recessed Grey
        public static readonly Color Border = Color.FromArgb(200, 208, 220);        // #C8D0DC
        public static readonly Color Ink = Color.FromArgb(15, 23, 42);              // #0F172A Deep Slate
        public static readonly Color SubInk = Color.FromArgb(71, 85, 105);          // #475569 Slate
        public static readonly Color MutedInk = Color.FromArgb(100, 116, 139);      // #64748B
        public static readonly Color AccentDark = Color.FromArgb(30, 41, 59);       // #1E293B
        public static readonly Color AccentHover = Color.FromArgb(51, 65, 85);      // #334155
        public static readonly Color EmeraldBg = Color.FromArgb(209, 250, 229);     // #D1FAE5
        public static readonly Color EmeraldBorder = Color.FromArgb(16, 185, 129);  // #10B981
        public static readonly Color EmeraldInk = Color.FromArgb(6, 95, 70);        // #065F46
        public static readonly Color DangerBg = Color.FromArgb(254, 226, 226);      // #FEE2E2
        public static readonly Color DangerBorder = Color.FromArgb(220, 38, 38);    // #DC2626
        public static readonly Color DangerInk = Color.FromArgb(153, 27, 27);       // #991B1B
    }

    internal static class DrawUtil
    {
        public static GraphicsPath RoundedRect(Rectangle b, int r)
        {
            var path = new GraphicsPath();
            int d = r * 2;
            if (d <= 0) { path.AddRectangle(b); return path; }
            if (d > b.Width) d = b.Width;
            if (d > b.Height) d = b.Height;
            var arc = new Rectangle(b.X, b.Y, d, d);
            path.AddArc(arc, 180, 90);
            arc.X = b.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = b.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = b.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void FillRound(Graphics g, Rectangle r, int radius, Color fill, Color border)
        {
            using (var p = RoundedRect(r, radius))
            using (var br = new SolidBrush(fill))
            using (var pen = new Pen(border, 1f))
            {
                g.FillPath(br, p);
                g.DrawPath(pen, p);
            }
        }
    }

    internal sealed class PillButton : Control
    {
        private bool _hover;
        private bool _down;
        public bool IsActive { get; set; }
        public bool IsPrimaryDark { get; set; }
        public bool IsEmeraldActive { get; set; }
        public bool IsDanger { get; set; }
        public int CornerRadius { get; set; }

        public PillButton()
        {
            CornerRadius = 8;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Font = new Font("Segoe UI Semibold", 9f);
            Cursor = Cursors.Hand;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            Color bg = Theme.WellBg;
            Color border = Theme.Border;
            Color fg = Theme.Ink;

            if (IsDanger)
            {
                bg = _hover ? Color.FromArgb(254, 202, 202) : Theme.DangerBg;
                border = Theme.DangerBorder;
                fg = Theme.DangerInk;
            }
            else if (IsEmeraldActive)
            {
                bg = _hover ? Color.FromArgb(167, 243, 208) : Theme.EmeraldBg;
                border = Theme.EmeraldBorder;
                fg = Theme.EmeraldInk;
            }
            else if (IsPrimaryDark || IsActive)
            {
                bg = _down ? Theme.Ink : (_hover ? Theme.AccentHover : Theme.AccentDark);
                border = Theme.AccentDark;
                fg = Color.White;
            }
            else if (_hover)
            {
                bg = Color.FromArgb(208, 215, 226);
                border = Color.FromArgb(148, 163, 184);
            }

            var rc = new Rectangle(0, 0, Width - 1, Height - 1);
            DrawUtil.FillRound(g, rc, CornerRadius, bg, border);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(4, 0, Width - 8, Height),
                fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    internal static class Program
    {
        private const string MutexName = @"Local\ElenxFrameGen_SingleInstance_v1";
        private const string PipeName = "ElenxFrameGen_IPC_v1";

        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            string cmdLine = ParseIncomingCommand(args);

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    SendIpcCommand(string.IsNullOrEmpty(cmdLine) ? "action=open" : cmdLine);
                    return;
                }

                EnsureUserUriRegistration();
                var form = new FrameGenForm(cmdLine);
                Application.Run(form);
            }
        }

        private static string ParseIncomingCommand(string[] args)
        {
            if (args == null || args.Length == 0) return "";
            var kv = new List<string>();
            foreach (string raw in args)
            {
                string a = (raw ?? "").Trim();
                if (a.StartsWith("elenx-framegen://", StringComparison.OrdinalIgnoreCase))
                {
                    string rest = a.Substring("elenx-framegen://".Length).Trim('/');
                    int qIdx = rest.IndexOf('?');
                    string pathPart = (qIdx >= 0 ? rest.Substring(0, qIdx) : rest).Trim('/');
                    string[] segs = pathPart.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                    if (segs.Length >= 1 && !string.IsNullOrEmpty(segs[0])) kv.Add("action=" + segs[0].ToLowerInvariant());
                    if (segs.Length >= 2)
                    {
                        int fv;
                        if (int.TryParse(segs[1], out fv) && fv >= 60 && fv <= 400) kv.Add("fps=" + fv);
                    }
                    if (segs.Length >= 3 && !string.IsNullOrEmpty(segs[2])) kv.Add("mode=" + segs[2].ToLowerInvariant());
                    if (segs.Length >= 4 && (segs[3] == "1" || segs[3].Equals("silent", StringComparison.OrdinalIgnoreCase) || segs[3].Equals("true", StringComparison.OrdinalIgnoreCase)))
                        kv.Add("silent=1");
                    if (qIdx >= 0)
                    {
                        string qs = rest.Substring(qIdx + 1);
                        foreach (string pair in qs.Split('&'))
                        {
                            if (!string.IsNullOrEmpty(pair)) kv.Add(pair);
                        }
                    }
                }
                else if (a.Equals("--start", StringComparison.OrdinalIgnoreCase)) kv.Add("action=start");
                else if (a.Equals("--stop", StringComparison.OrdinalIgnoreCase)) kv.Add("action=stop");
                else if (a.Equals("--toggle", StringComparison.OrdinalIgnoreCase)) kv.Add("action=toggle");
                else if (a.Equals("--trim", StringComparison.OrdinalIgnoreCase)) kv.Add("action=trim");
                else if (a.Equals("--open", StringComparison.OrdinalIgnoreCase)) kv.Add("action=open");
                else if (a.Equals("--exit", StringComparison.OrdinalIgnoreCase)) kv.Add("action=exit");
                else if (a.Equals("--silent", StringComparison.OrdinalIgnoreCase) || a.Equals("--background", StringComparison.OrdinalIgnoreCase))
                    kv.Add("silent=1");
                else if (a.StartsWith("--fps=", StringComparison.OrdinalIgnoreCase))
                    kv.Add("fps=" + a.Substring(6));
                else if (a.StartsWith("--mode=", StringComparison.OrdinalIgnoreCase))
                    kv.Add("mode=" + a.Substring(7));
            }
            return string.Join("&", kv.ToArray());
        }

        private static void SendIpcCommand(string cmd)
        {
            try
            {
                using (var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out))
                {
                    client.Connect(1500);
                    byte[] data = Encoding.UTF8.GetBytes(cmd);
                    client.Write(data, 0, data.Length);
                    client.Flush();
                }
            }
            catch { }
        }

        private static void EnsureUserUriRegistration()
        {
            try
            {
                string exePath = Process.GetCurrentProcess().MainModule.FileName;
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\elenx-framegen"))
                {
                    if (k != null)
                    {
                        k.SetValue("", "URL:Elenx FrameGen Protocol");
                        k.SetValue("URL Protocol", "");
                        using (var cmd = k.CreateSubKey(@"shell\open\command"))
                        {
                            if (cmd != null)
                                cmd.SetValue("", "\"" + exePath + "\" \"%1\"");
                        }
                    }
                }
            }
            catch { }
        }
    }

    internal sealed class FrameGenForm : Form
    {
        private readonly BoostEngine _engine;
        private readonly System.Windows.Forms.Timer _uiTimer;
        private readonly NotifyIcon _trayIcon;
        private readonly Thread _pipeThread;
        private volatile bool _exiting;
        private bool _startHidden;
        private Image _logoImg;

        private PillButton _btnAdbStatus;
        private PillButton _btnRestartAdb;
        private PillButton _btnScanEmu;
        private PillButton _btnStartStop;

        private Label _lblStatusVal, _lblStatusSub;
        private Label _lblCapVal, _lblCapSub;
        private Label _lblThreadsVal, _lblThreadsSub;

        private PillButton _btnModeThroughput, _btnModePacing, _btnModeLatency;
        private PillButton _btnFps120, _btnFps144, _btnFps240, _btnFps400;
        private PillButton _btnHighPrio, _btnMaxPotential;

        private Label _lblGuardianHeader, _lblGuardianAction;
        private PillButton _btnGuardianToggle, _btnTrimMinus, _btnTrimVal, _btnTrimPlus;
        private PillButton _btnCritMinus, _btnCritVal, _btnCritPlus;
        private PillButton _btnAdbTrim, _btnSmartTrim, _btnTrimNow;

        private Panel _windowsPanel;
        private Label _lblWindowInfo;

        public FrameGenForm(string initialCmd)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(920, 620);
            BackColor = Theme.ShellBg;
            DoubleBuffered = true;
            Text = "Elenx FrameGen";

            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProductLogo.png"))
                {
                    if (s != null) _logoImg = Image.FromStream(s);
                }
                Icon = Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
            }
            catch { }

            _engine = new BoostEngine(delegate { });
            _engine.StateChanged += delegate
            {
                try
                {
                    if (IsHandleCreated && !IsDisposed)
                        BeginInvoke((Action)RefreshUi);
                }
                catch { }
            };

            BuildUi();

            var trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Open Elenx FrameGen", null, delegate { ShowDashboard(); });
            trayMenu.Items.Add("Toggle FrameGen", null, delegate { _engine.Toggle(); });
            trayMenu.Items.Add("Trim Memory Now", null, delegate { _engine.RunManualTrim(true); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Stop && Exit", null, delegate { CleanExit(); });

            _trayIcon = new NotifyIcon
            {
                Text = "Elenx FrameGen Engine",
                Icon = Icon ?? SystemIcons.Application,
                Visible = true,
                ContextMenuStrip = trayMenu
            };
            _trayIcon.DoubleClick += delegate { ShowDashboard(); };

            _uiTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _uiTimer.Tick += delegate { RefreshUi(); };
            _uiTimer.Start();

            _pipeThread = new Thread(PipeServerLoop) { IsBackground = true };
            _pipeThread.Start();

            // Force handle creation early so IPC BeginInvoke works even when started hidden (--silent)
            CreateHandle();

            if (!string.IsNullOrEmpty(initialCmd))
                ApplyCommandString(initialCmd);

            _engine.TriggerScan();
            RefreshUi();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden && value)
            {
                _startHidden = false;
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        private void ShowDashboard()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            RefreshUi();
        }

        private void CleanExit()
        {
            _exiting = true;
            try { _uiTimer.Stop(); } catch { }
            try { _engine.Dispose(); } catch { }
            try { _trayIcon.Visible = false; _trayIcon.Dispose(); } catch { }
            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing && _engine.GetSnapshot().IsActive)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            _exiting = true;
            _engine.Dispose();
            if (_trayIcon != null) { _trayIcon.Visible = false; _trayIcon.Dispose(); }
            base.OnFormClosing(e);
        }

        private void PipeServerLoop()
        {
            while (!_exiting)
            {
                try
                {
                    using (var srv = new NamedPipeServerStream("ElenxFrameGen_IPC_v1", PipeDirection.In, 4))
                    {
                        srv.WaitForConnection();
                        byte[] buf = new byte[1024];
                        int n = srv.Read(buf, 0, buf.Length);
                        if (n > 0)
                        {
                            string cmd = Encoding.UTF8.GetString(buf, 0, n).Trim();
                            if (IsHandleCreated && !IsDisposed)
                                BeginInvoke((Action<string>)ApplyCommandString, cmd);
                        }
                    }
                }
                catch { Thread.Sleep(150); }
            }
        }

        private void ApplyCommandString(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return;
            string action = "open";
            int? fps = null;
            PacingMode? mode = null;
            bool silent = false;

            foreach (string part in cmd.Split('&'))
            {
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string k = part.Substring(0, eq).ToLowerInvariant();
                string v = Uri.UnescapeDataString(part.Substring(eq + 1)).ToLowerInvariant();

                if (k == "action") action = v;
                else if (k == "silent" && (v == "1" || v == "true")) silent = true;
                else if (k == "fps")
                {
                    int fv;
                    if (int.TryParse(v, out fv) && fv >= 60 && fv <= 400) fps = fv;
                }
                else if (k == "mode")
                {
                    if (v.Contains("pac")) mode = PacingMode.UltraPacing;
                    else if (v.Contains("lat")) mode = PacingMode.LowLatency;
                    else mode = PacingMode.MaxThroughput;
                }
            }

            if (silent && !Visible) _startHidden = true;

            if (action == "start") _engine.Start(mode, fps);
            else if (action == "stop") _engine.Stop();
            else if (action == "toggle") _engine.Toggle(mode, fps);
            else if (action == "trim") _engine.RunManualTrim(true);
            else if (action == "open") ShowDashboard();
            else if (action == "exit") { CleanExit(); return; }

            if (!silent && action != "stop" && action != "trim")
            {
                // Keep UI visible when opened manually
                if (!Visible && action == "open") ShowDashboard();
            }
            RefreshUi();
        }

        private void BuildUi()
        {
            var titleBar = new Panel { Dock = DockStyle.Top, Height = 54, BackColor = Theme.CardBg };
            titleBar.Paint += delegate(object s, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border, 1f))
                    e.Graphics.DrawLine(pen, 0, titleBar.Height - 1, titleBar.Width, titleBar.Height - 1);
            };
            titleBar.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    NativeMethods.ReleaseCapture();
                    NativeMethods.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
                }
            };
            Controls.Add(titleBar);

            var pic = new PictureBox { Location = new Point(16, 12), Size = new Size(30, 30), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.Transparent };
            if (_logoImg != null) pic.Image = _logoImg;
            titleBar.Controls.Add(pic);

            var lblTitle = new Label
            {
                Text = "ELENX // FRAMEGEN",
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                ForeColor = Theme.Ink,
                Location = new Point(54, 14),
                AutoSize = true
            };
            titleBar.Controls.Add(lblTitle);

            var lblTag = new Label
            {
                Text = "P64 FPS & LATENCY ENGINE",
                Font = new Font("Segoe UI Semibold", 8f),
                ForeColor = Theme.SubInk,
                Location = new Point(238, 19),
                AutoSize = true,
                UseMnemonic = false
            };
            titleBar.Controls.Add(lblTag);

            _btnAdbStatus = new PillButton { Location = new Point(536, 12), Size = new Size(216, 30), Text = "ADB SEARCHING...", CornerRadius = 6 };
            _btnAdbStatus.Click += delegate
            {
                var st = _engine.GetSnapshot();
                if (st.AdbDisabledInConf)
                {
                    MessageBox.Show(
                        "Android Debug Bridge (ADB) abhi Elenx Settings me OFF hai.\n\n" +
                        "Elenx Settings -> Advanced -> 'Android Debug Bridge (ADB)' ON karke 'Save changes' dabao, uske baad FrameGen real ADB connection detect karega.",
                        "Elenx FrameGen - ADB Disabled", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                _engine.TriggerScan();
            };
            titleBar.Controls.Add(_btnAdbStatus);

            _btnRestartAdb = new PillButton { Location = new Point(760, 12), Size = new Size(96, 30), Text = "RESTART ADB", CornerRadius = 6, Font = new Font("Segoe UI Semibold", 8f) };
            _btnRestartAdb.Click += delegate { _engine.RestartAdbServer(); };
            titleBar.Controls.Add(_btnRestartAdb);

            var btnMin = new PillButton { Location = new Point(862, 12), Size = new Size(24, 30), Text = "–", CornerRadius = 6 };
            btnMin.Click += delegate { WindowState = FormWindowState.Minimized; };
            titleBar.Controls.Add(btnMin);

            var btnClose = new PillButton { Location = new Point(890, 12), Size = new Size(24, 30), Text = "×", CornerRadius = 6 };
            btnClose.Click += delegate
            {
                if (_engine.GetSnapshot().IsActive) Hide();
                else CleanExit();
            };
            titleBar.Controls.Add(btnClose);

            // Header Action Row
            var lblSection = new Label
            {
                Text = "FRAMEGEN CONTROL",
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                ForeColor = Theme.Ink,
                Location = new Point(20, 68),
                AutoSize = true
            };
            Controls.Add(lblSection);

            _btnScanEmu = new PillButton { Location = new Point(628, 63), Size = new Size(126, 32), Text = "SCAN EMULATOR", CornerRadius = 7, Font = new Font("Segoe UI Semibold", 8.5f) };
            _btnScanEmu.Click += delegate { _engine.TriggerScan(); };
            Controls.Add(_btnScanEmu);

            _btnStartStop = new PillButton { Location = new Point(762, 63), Size = new Size(138, 32), Text = "START FRAMEGEN", IsPrimaryDark = true, CornerRadius = 7, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            _btnStartStop.Click += delegate { _engine.Toggle(); };
            Controls.Add(_btnStartStop);

            // 3 Telemetry Cards
            var c1 = CreateCard(20, 104, 286, 86);
            c1.Controls.Add(MakeMutedHeader("FRAMEGEN ENGINE", 14, 10));
            _lblStatusVal = MakeBigVal("STANDBY", 14, 30);
            _lblStatusSub = MakeSub("Ready to boost Elenx", 14, 60);
            c1.Controls.Add(_lblStatusVal); c1.Controls.Add(_lblStatusSub);

            var c2 = CreateCard(317, 104, 286, 86);
            c2.Controls.Add(MakeMutedHeader("TARGET CAP", 14, 10));
            _lblCapVal = MakeBigVal("240 FPS", 14, 30);
            _lblCapSub = MakeSub("VSync Off • Zero Swap Wait", 14, 60);
            c2.Controls.Add(_lblCapVal); c2.Controls.Add(_lblCapSub);

            var c3 = CreateCard(614, 104, 286, 86);
            c3.Controls.Add(MakeMutedHeader("BOOSTED THREADS", 14, 10));
            _lblThreadsVal = MakeBigVal("0", 14, 30);
            _lblThreadsSub = MakeSub("High Priority + EcoQoS Off", 14, 60);
            c3.Controls.Add(_lblThreadsVal); c3.Controls.Add(_lblThreadsSub);

            // Scheduler & FPS Card
            var schedCard = CreateCard(20, 200, 880, 146);
            schedCard.Controls.Add(MakeMutedHeader("SCHEDULER & PACING MODE", 16, 12));

            _btnModeThroughput = new PillButton { Location = new Point(16, 32), Size = new Size(274, 34), Text = "MAX THROUGHPUT", CornerRadius = 6 };
            _btnModeThroughput.Click += delegate { _engine.Configure(PacingMode.MaxThroughput, null, null, null, null, null, null, null, null); };
            _btnModePacing = new PillButton { Location = new Point(302, 32), Size = new Size(276, 34), Text = "ULTRA PACING", CornerRadius = 6 };
            _btnModePacing.Click += delegate { _engine.Configure(PacingMode.UltraPacing, null, null, null, null, null, null, null, null); };
            _btnModeLatency = new PillButton { Location = new Point(590, 32), Size = new Size(274, 34), Text = "LOW LATENCY", CornerRadius = 6 };
            _btnModeLatency.Click += delegate { _engine.Configure(PacingMode.LowLatency, null, null, null, null, null, null, null, null); };
            schedCard.Controls.Add(_btnModeThroughput);
            schedCard.Controls.Add(_btnModePacing);
            schedCard.Controls.Add(_btnModeLatency);

            schedCard.Controls.Add(MakeMutedHeader("TARGET FPS CEILING", 16, 76));
            _btnFps120 = new PillButton { Location = new Point(16, 98), Size = new Size(92, 34), Text = "120 FPS", CornerRadius = 6 };
            _btnFps120.Click += delegate { _engine.Configure(null, 120, null, null, null, null, null, null, null); };
            _btnFps144 = new PillButton { Location = new Point(116, 98), Size = new Size(92, 34), Text = "144 FPS", CornerRadius = 6 };
            _btnFps144.Click += delegate { _engine.Configure(null, 144, null, null, null, null, null, null, null); };
            _btnFps240 = new PillButton { Location = new Point(216, 98), Size = new Size(92, 34), Text = "240 FPS", CornerRadius = 6 };
            _btnFps240.Click += delegate { _engine.Configure(null, 240, null, null, null, null, null, null, null); };
            _btnFps400 = new PillButton { Location = new Point(316, 98), Size = new Size(92, 34), Text = "400 FPS", CornerRadius = 6 };
            _btnFps400.Click += delegate { _engine.Configure(null, 400, null, null, null, null, null, null, null); };

            _btnHighPrio = new PillButton { Location = new Point(428, 98), Size = new Size(210, 34), Text = "EMU HIGH PRIORITY: ON", CornerRadius = 6 };
            _btnHighPrio.Click += delegate
            {
                bool cur = _engine.GetSnapshot().EmuHighPriority;
                _engine.Configure(null, null, !cur, null, null, null, null, null, null);
            };
            _btnMaxPotential = new PillButton { Location = new Point(648, 98), Size = new Size(216, 34), Text = "FORCE MAX POTENTIAL: ON", CornerRadius = 6 };
            _btnMaxPotential.Click += delegate
            {
                bool cur = _engine.GetSnapshot().ForceMaxPotential;
                _engine.Configure(null, null, null, !cur, null, null, null, null, null);
            };
            schedCard.Controls.Add(_btnFps120); schedCard.Controls.Add(_btnFps144);
            schedCard.Controls.Add(_btnFps240); schedCard.Controls.Add(_btnFps400);
            schedCard.Controls.Add(_btnHighPrio); schedCard.Controls.Add(_btnMaxPotential);

            // Memory Guardian Card
            var memCard = CreateCard(20, 356, 880, 128);
            _lblGuardianHeader = MakeMutedHeader("MEMORY GUARDIAN [STANDBY] | RAM: --", 16, 12);
            _lblGuardianHeader.Size = new Size(848, 18);
            memCard.Controls.Add(_lblGuardianHeader);

            _btnGuardianToggle = new PillButton { Location = new Point(16, 40), Size = new Size(124, 34), Text = "GUARDIAN: ON", CornerRadius = 6 };
            _btnGuardianToggle.Click += delegate
            {
                bool cur = _engine.GetSnapshot().GuardianEnabled;
                _engine.Configure(null, null, null, null, !cur, null, null, null, null);
            };
            _btnTrimMinus = new PillButton { Location = new Point(148, 40), Size = new Size(26, 34), Text = "-", CornerRadius = 5 };
            _btnTrimMinus.Click += delegate { int t = _engine.GetSnapshot().TrimPct; _engine.Configure(null, null, null, null, null, t - 5, null, null, null); };
            _btnTrimVal = new PillButton { Location = new Point(176, 40), Size = new Size(82, 34), Text = "TRIM 90%", CornerRadius = 5 };
            _btnTrimPlus = new PillButton { Location = new Point(260, 40), Size = new Size(26, 34), Text = "+", CornerRadius = 5 };
            _btnTrimPlus.Click += delegate { int t = _engine.GetSnapshot().TrimPct; _engine.Configure(null, null, null, null, null, t + 5, null, null, null); };

            _btnCritMinus = new PillButton { Location = new Point(294, 40), Size = new Size(26, 34), Text = "-", CornerRadius = 5 };
            _btnCritMinus.Click += delegate { int c = _engine.GetSnapshot().CritPct; _engine.Configure(null, null, null, null, null, null, c - 2, null, null); };
            _btnCritVal = new PillButton { Location = new Point(322, 40), Size = new Size(82, 34), Text = "CRIT 95%", CornerRadius = 5 };
            _btnCritPlus = new PillButton { Location = new Point(406, 40), Size = new Size(26, 34), Text = "+", CornerRadius = 5 };
            _btnCritPlus.Click += delegate { int c = _engine.GetSnapshot().CritPct; _engine.Configure(null, null, null, null, null, null, c + 2, null, null); };

            _btnAdbTrim = new PillButton { Location = new Point(442, 40), Size = new Size(124, 34), Text = "ADB TRIM: ON", CornerRadius = 6 };
            _btnAdbTrim.Click += delegate { bool cur = _engine.GetSnapshot().AdbTrimEnabled; _engine.Configure(null, null, null, null, null, null, null, !cur, null); };
            _btnSmartTrim = new PillButton { Location = new Point(574, 40), Size = new Size(148, 34), Text = "TRIM BLOAT: ON", CornerRadius = 6 };
            _btnSmartTrim.Click += delegate { bool cur = _engine.GetSnapshot().TrimBloatEnabled; _engine.Configure(null, null, null, null, null, null, null, null, !cur); };
            _btnTrimNow = new PillButton { Location = new Point(730, 40), Size = new Size(134, 34), Text = "TRIM NOW", IsPrimaryDark = true, CornerRadius = 6 };
            _btnTrimNow.Click += delegate { _engine.RunManualTrim(true); };

            memCard.Controls.Add(_btnGuardianToggle);
            memCard.Controls.Add(_btnTrimMinus); memCard.Controls.Add(_btnTrimVal); memCard.Controls.Add(_btnTrimPlus);
            memCard.Controls.Add(_btnCritMinus); memCard.Controls.Add(_btnCritVal); memCard.Controls.Add(_btnCritPlus);
            memCard.Controls.Add(_btnAdbTrim); memCard.Controls.Add(_btnSmartTrim); memCard.Controls.Add(_btnTrimNow);

            _lblGuardianAction = MakeSub("ACTION: Standby | Events: 0 | Trimmed: 0 MB", 16, 88);
            _lblGuardianAction.Size = new Size(848, 22);
            memCard.Controls.Add(_lblGuardianAction);

            // Detected Emulator Windows Card
            _windowsPanel = CreateCard(20, 494, 880, 108);
            _windowsPanel.Controls.Add(MakeMutedHeader("DETECTED EMULATOR WINDOWS", 16, 12));
            _lblWindowInfo = new Label
            {
                Location = new Point(16, 40),
                Size = new Size(848, 48),
                Font = new Font("Segoe UI Semibold", 9.5f),
                ForeColor = Theme.Ink,
                BackColor = Theme.WellBg,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "No active Elenx window detected — Launch Elenx App Player"
            };
            _windowsPanel.Controls.Add(_lblWindowInfo);
        }

        private Panel CreateCard(int x, int y, int w, int h)
        {
            var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = Color.Transparent };
            p.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                DrawUtil.FillRound(e.Graphics, new Rectangle(0, 0, p.Width - 1, p.Height - 1), 10, Theme.CardBg, Theme.Border);
            };
            Controls.Add(p);
            return p;
        }

        private static Label MakeMutedHeader(string txt, int x, int y)
        {
            return new Label { Text = txt, Font = new Font("Segoe UI Semibold", 8f), ForeColor = Theme.MutedInk, Location = new Point(x, y), AutoSize = true, UseMnemonic = false };
        }

        private static Label MakeBigVal(string txt, int x, int y)
        {
            return new Label { Text = txt, Font = new Font("Segoe UI", 16f, FontStyle.Bold), ForeColor = Theme.Ink, Location = new Point(x, y), AutoSize = true, UseMnemonic = false };
        }

        private static Label MakeSub(string txt, int x, int y)
        {
            return new Label { Text = txt, Font = new Font("Segoe UI", 8.2f), ForeColor = Theme.SubInk, Location = new Point(x, y), AutoSize = true, UseMnemonic = false };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Border, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        private void RefreshUi()
        {
            var s = _engine.GetSnapshot();

            _btnAdbStatus.IsEmeraldActive = s.AdbConnected;
            _btnAdbStatus.IsDanger = !s.AdbConnected && s.AdbDisabledInConf;
            _btnAdbStatus.IsActive = false;
            _btnAdbStatus.Text = s.AdbConnected ? ("ADB CONNECTED • " + s.AdbEndpoint) : ("ADB • " + s.AdbEndpoint);
            _btnAdbStatus.Invalidate();

            if (s.IsActive)
            {
                _btnStartStop.IsPrimaryDark = false;
                _btnStartStop.IsDanger = true;
                _btnStartStop.Text = "STOP FRAMEGEN";
                _lblStatusVal.Text = "ACTIVE";
                _lblStatusVal.ForeColor = Theme.EmeraldInk;
                _lblStatusSub.Text = string.Format("{0:0.0} ms Timer • {1}{2}", s.TimerResMs, s.Mode, s.IsAdmin ? " (Kernel+)" : "");
            }
            else
            {
                _btnStartStop.IsDanger = false;
                _btnStartStop.IsPrimaryDark = true;
                _btnStartStop.Text = "START FRAMEGEN";
                _lblStatusVal.Text = "STANDBY";
                _lblStatusVal.ForeColor = Theme.Ink;
                _lblStatusSub.Text = "Ready to boost Elenx";
            }
            _btnStartStop.Invalidate();

            _lblCapVal.Text = s.TargetFps + " FPS";
            _lblCapSub.Text = s.Mode == PacingMode.UltraPacing ? "DWM Ultra Pacing • Tear-Free" : "VSync Off • Zero Swap Wait";

            _lblThreadsVal.Text = s.BoostedThreads.ToString();
            _lblThreadsSub.Text = string.Format("{0} Emu Procs • EcoQoS Off", s.BoostedProcesses);

            _btnModeThroughput.IsActive = (s.Mode == PacingMode.MaxThroughput); _btnModeThroughput.Invalidate();
            _btnModePacing.IsActive = (s.Mode == PacingMode.UltraPacing); _btnModePacing.Invalidate();
            _btnModeLatency.IsActive = (s.Mode == PacingMode.LowLatency); _btnModeLatency.Invalidate();

            _btnFps120.IsActive = (s.TargetFps == 120); _btnFps120.Invalidate();
            _btnFps144.IsActive = (s.TargetFps == 144); _btnFps144.Invalidate();
            _btnFps240.IsActive = (s.TargetFps == 240); _btnFps240.Invalidate();
            _btnFps400.IsActive = (s.TargetFps == 400); _btnFps400.Invalidate();

            _btnHighPrio.IsActive = s.EmuHighPriority;
            _btnHighPrio.Text = "EMU HIGH PRIORITY: " + (s.EmuHighPriority ? "ON" : "OFF");
            _btnHighPrio.Invalidate();

            _btnMaxPotential.IsActive = s.ForceMaxPotential;
            _btnMaxPotential.Text = "FORCE MAX POTENTIAL: " + (s.ForceMaxPotential ? "ON" : "OFF");
            _btnMaxPotential.Invalidate();

            string ramUsedG = (s.RamUsedMb / 1024.0).ToString("0.0");
            string ramTotG = (s.RamTotalMb / 1024.0).ToString("0.0");
            _lblGuardianHeader.Text = string.Format(
                "MEMORY GUARDIAN [{0}]  |  RAM: {1}% ({2}/{3} GB)  |  EMU: {4} MB",
                s.IsActive && s.GuardianEnabled ? "ACTIVE" : "STANDBY",
                s.RamLoadPct, ramUsedG, ramTotG, s.EmuWorkingSetMb);

            _btnGuardianToggle.IsActive = s.GuardianEnabled;
            _btnGuardianToggle.Text = "GUARDIAN: " + (s.GuardianEnabled ? "ON" : "OFF");
            _btnGuardianToggle.Invalidate();
            _btnTrimVal.Text = "TRIM " + s.TrimPct + "%"; _btnTrimVal.Invalidate();
            _btnCritVal.Text = "CRIT " + s.CritPct + "%"; _btnCritVal.Invalidate();

            _btnAdbTrim.IsActive = s.AdbTrimEnabled;
            _btnAdbTrim.Text = "ADB TRIM: " + (s.AdbTrimEnabled ? "ON" : "OFF");
            _btnAdbTrim.Invalidate();

            _btnSmartTrim.IsActive = s.TrimBloatEnabled;
            _btnSmartTrim.Text = "TRIM BLOAT: " + (s.TrimBloatEnabled ? "ON" : "OFF");
            _btnSmartTrim.Invalidate();

            _lblGuardianAction.Text = string.Format("ACTION: {0}  |  Events: {1}  |  Trimmed: {2} MB  (Elenx & Core Protected)",
                s.LastActionText, s.TrimEvents, s.TotalTrimmedMb);

            if (s.Windows.Count > 0)
            {
                var lines = new List<string>();
                foreach (var w in s.Windows)
                    lines.Add(string.Format("{0} [{1}x{2}] (PID {3})", w.Title, w.Width, w.Height, w.Pid));
                _lblWindowInfo.Text = string.Join("   •   ", lines.ToArray());
                _lblWindowInfo.BackColor = s.IsActive ? Theme.EmeraldBg : Theme.WellBg;
                _lblWindowInfo.ForeColor = s.IsActive ? Theme.EmeraldInk : Theme.Ink;
            }
            else
            {
                _lblWindowInfo.Text = "No active Elenx window detected — Launch Elenx App Player";
                _lblWindowInfo.BackColor = Theme.WellBg;
                _lblWindowInfo.ForeColor = Theme.SubInk;
            }

            if (_trayIcon != null)
            {
                _trayIcon.Text = s.IsActive
                    ? string.Format("Elenx FrameGen: ACTIVE ({0} FPS)", s.TargetFps)
                    : "Elenx FrameGen: STANDBY";
            }
        }
    }
}
