using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace ElenxOnlineInstaller
{
    internal static class Config
    {
        public const string GitHubRepo = "anshkumar258090-alt/elenx-app-player";
        public const string LatestApiUrl =
            "https://api.github.com/repos/anshkumar258090-alt/elenx-app-player/releases/latest";
        public const string FallbackLatestDownloadUrl =
            "https://github.com/anshkumar258090-alt/elenx-app-player/releases/latest/download/Elenx_5.22.125.1001_P64_Offline_Installer.exe";
        public const string FallbackLatestShaUrl =
            "https://github.com/anshkumar258090-alt/elenx-app-player/releases/latest/download/Elenx_5.22.125.1001_P64_Offline_Installer.exe.sha256";
        public const string DefaultTag = "v5.22.125.1001";
        public const string OfflineExeName = "Elenx_5.22.125.1001_P64_Offline_Installer.exe";
        public const string DiscordUrl = "https://discord.gg/673eRx5SXs";
        public const string WebsiteUrl = "https://elenx.in/";
        public const string YouTubeUrl = "https://youtube.com/@elenxbr7?si=ya2bBoquj0mw8u-6";
    }

    internal sealed class ReleaseManifest
    {
        public string TagName;
        public string AssetName;
        public string DownloadUrl;
        public string ExpectedSha256;
        public long ExpectedSize;
        public string PayloadSha256;
        public long PayloadOffset;
        public long PayloadSize;
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol =
                (SecurityProtocolType)3072 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 32;
            ServicePointManager.Expect100Continue = false;
            ServicePointManager.UseNagleAlgorithm = false;
            ServicePointManager.MaxServicePointIdleTime = 60000;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args != null && args.Length > 0 && string.Equals(args[0], "--uninstall", StringComparison.OrdinalIgnoreCase))
            {
                Application.Run(new UninstallForm());
                return;
            }
            Application.Run(new OnlineInstallerForm());
        }
    }

    internal static class DrawUtil
    {
        public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            var arc = new Rectangle(bounds.Location, new Size(d, d));
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - d;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - d;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal enum LinkKind
    {
        Discord,
        Website,
        YouTube
    }

    internal sealed class LinkTileButton : Control
    {
        private bool hovered;
        private bool pressed;
        public LinkKind Kind { get; set; }
        public Color AccentColor { get; set; }
        public string SubText { get; set; }

        public LinkTileButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            ForeColor = Color.FromArgb(15, 23, 42);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color fill = pressed ? Color.FromArgb(201, 209, 220)
                       : hovered ? Color.FromArgb(236, 240, 246)
                       : Color.FromArgb(224, 230, 238);
            Color border = hovered ? AccentColor : Color.FromArgb(175, 185, 199);

            using (var path = DrawUtil.RoundedRect(r, 10))
            using (var bgBrush = new SolidBrush(fill))
            using (var borderPen = new Pen(border, hovered ? 1.5f : 1f))
            {
                g.FillPath(bgBrush, path);
                g.DrawPath(borderPen, path);
            }

            // Left colored accent pill
            var badgeRect = new Rectangle(11, (Height - 28) / 2, 28, 28);
            using (var bPath = DrawUtil.RoundedRect(badgeRect, 8))
            using (var bBrush = new SolidBrush(AccentColor))
            {
                g.FillPath(bBrush, bPath);
            }

            DrawIconGlyph(g, badgeRect);

            var titleRect = new Rectangle(47, 7, Width - 55, 20);
            var subRect = new Rectangle(47, 25, Width - 55, 15);
            using (var tBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var sBrush = new SolidBrush(Color.FromArgb(100, 116, 139)))
            using (var subFont = new Font("Segoe UI", 7.8f, FontStyle.Regular))
            using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(Text, Font, tBrush, titleRect, sf);
                if (!string.IsNullOrEmpty(SubText))
                    g.DrawString(SubText, subFont, sBrush, subRect, sf);
            }
        }

        private void DrawIconGlyph(Graphics g, Rectangle b)
        {
            float cx = b.X + b.Width / 2f;
            float cy = b.Y + b.Height / 2f;
            if (Kind == LinkKind.YouTube)
            {
                // Play triangle
                var pts = new PointF[]
                {
                    new PointF(cx - 4f, cy - 5.5f),
                    new PointF(cx - 4f, cy + 5.5f),
                    new PointF(cx + 6f, cy)
                };
                using (var br = new SolidBrush(Color.White))
                    g.FillPolygon(br, pts);
            }
            else if (Kind == LinkKind.Website)
            {
                // Minimal globe
                using (var p = new Pen(Color.White, 1.5f))
                {
                    g.DrawEllipse(p, cx - 7, cy - 7, 14, 14);
                    g.DrawEllipse(p, cx - 3.5f, cy - 7, 7, 14);
                    g.DrawLine(p, cx - 7, cy, cx + 7, cy);
                }
            }
            else
            {
                // Discord stylized controller/head glyph
                var head = new RectangleF(cx - 7.5f, cy - 5f, 15f, 10.5f);
                using (var p = DrawUtil.RoundedRect(Rectangle.Round(head), 4))
                using (var br = new SolidBrush(Color.White))
                {
                    g.FillPath(br, p);
                }
                using (var eye = new SolidBrush(AccentColor))
                {
                    g.FillEllipse(eye, cx - 4.2f, cy - 1.5f, 2.8f, 2.8f);
                    g.FillEllipse(eye, cx + 1.4f, cy - 1.5f, 2.8f, 2.8f);
                }
            }
        }
    }

    internal sealed class RoundedActionButton : Control
    {
        private bool hovered;
        private bool pressed;
        public Color NormalBg { get; set; }
        public Color HoverBg { get; set; }
        public Color BorderColor { get; set; }
        public int CornerRadius { get; set; }

        public RoundedActionButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            NormalBg = Color.FromArgb(30, 41, 59);
            HoverBg = Color.FromArgb(15, 23, 42);
            BorderColor = Color.Transparent;
            CornerRadius = 9;
            ForeColor = Color.White;
            Font = new Font("Segoe UI", 9.8f, FontStyle.Bold);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            Color c1 = !Enabled ? Color.FromArgb(148, 163, 184) : (pressed ? HoverBg : (hovered ? HoverBg : NormalBg));
            Color c2 = !Enabled ? Color.FromArgb(148, 163, 184) : ControlPaint.Dark(c1, 0.08f);

            using (var path = DrawUtil.RoundedRect(r, CornerRadius))
            using (var brush = new LinearGradientBrush(r, c1, c2, 90f))
            {
                g.FillPath(brush, path);
                if (BorderColor.A > 0)
                {
                    using (var pen = new Pen(BorderColor, 1f))
                        g.DrawPath(pen, path);
                }
            }

            using (var tb = new SolidBrush(Enabled ? ForeColor : Color.FromArgb(241, 245, 249)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.DrawString(Text, Font, tb, new RectangleF(0, 0, Width, Height), sf);
            }
        }
    }

    internal sealed class SleekProgressBar : Control
    {
        private int val;
        public int Value
        {
            get { return val; }
            set
            {
                int clamped = value < 0 ? 0 : (value > 100 ? 100 : value);
                if (clamped != val) { val = clamped; Invalidate(); }
            }
        }

        public SleekProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var trackRect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var trackPath = DrawUtil.RoundedRect(trackRect, 9))
            using (var trackBrush = new SolidBrush(Color.FromArgb(218, 224, 232)))
            using (var trackPen = new Pen(Color.FromArgb(174, 184, 198), 1f))
            {
                g.FillPath(trackBrush, trackPath);
                g.DrawPath(trackPen, trackPath);
            }

            if (val > 0)
            {
                int fillW = (int)Math.Max(14, Math.Round((Width - 2) * (val / 100.0)));
                if (fillW > Width - 2) fillW = Width - 2;
                var fillRect = new Rectangle(1, 1, fillW, Height - 3);
                using (var fillPath = DrawUtil.RoundedRect(fillRect, 8))
                using (var fillBrush = new LinearGradientBrush(
                    fillRect, Color.FromArgb(71, 85, 105), Color.FromArgb(30, 41, 59), 0f))
                {
                    g.FillPath(fillBrush, fillPath);
                }
            }
        }
    }

    internal sealed class FolderSettingsDialog : Form
    {
        public string InstallDir { get; private set; }
        public string DataDir { get; private set; }
        private readonly TextBox txtInst;
        private readonly TextBox txtData;

        public FolderSettingsDialog(string currentInst, string currentData, Icon icon)
        {
            Text = "Customize Folders";
            ClientSize = new Size(460, 200);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(208, 214, 224);
            Font = new Font("Segoe UI", 9f);
            if (icon != null) Icon = icon;

            var lbl1 = new Label { Text = "Install Folder", Location = new Point(18, 16), AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) };
            txtInst = new TextBox { Text = currentInst, Location = new Point(18, 36), Width = 340, BackColor = Color.FromArgb(236, 240, 246), ForeColor = Color.FromArgb(15, 23, 42) };
            var b1 = new Button { Text = "Browse...", Location = new Point(366, 35), Size = new Size(76, 25), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(186, 194, 206) };
            b1.Click += (s, e) => Browse(txtInst);

            var lbl2 = new Label { Text = "Engine Data Folder (Pie64)", Location = new Point(18, 72), AutoSize = true, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold), ForeColor = Color.FromArgb(30, 41, 59) };
            txtData = new TextBox { Text = currentData, Location = new Point(18, 92), Width = 340, BackColor = Color.FromArgb(236, 240, 246), ForeColor = Color.FromArgb(15, 23, 42) };
            var b2 = new Button { Text = "Browse...", Location = new Point(366, 91), Size = new Size(76, 25), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(186, 194, 206) };
            b2.Click += (s, e) => Browse(txtData);

            var btnReset = new Button { Text = "Reset Default", Location = new Point(18, 144), Size = new Size(105, 32), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(186, 194, 206) };
            btnReset.Click += (s, e) =>
            {
                txtInst.Text = @"C:\Program Files\Elenx";
                txtData.Text = @"C:\ProgramData\Elenx";
            };

            var btnOk = new Button { Text = "Save", Location = new Point(268, 144), Size = new Size(84, 32), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(30, 41, 59), ForeColor = Color.White, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            btnOk.FlatAppearance.BorderSize = 0;
            btnOk.Click += (s, e) =>
            {
                InstallDir = InstallEngine.NormalizeDirPath(txtInst.Text);
                DataDir = InstallEngine.NormalizeDirPath(txtData.Text);
                if (string.IsNullOrEmpty(InstallDir) || string.IsNullOrEmpty(DataDir))
                {
                    MessageBox.Show(this, "Both folder paths must be non-empty.", "Elenx", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
                Close();
            };

            var btnCancel = new Button { Text = "Cancel", Location = new Point(358, 144), Size = new Size(84, 32), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(186, 194, 206) };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };

            Controls.AddRange(new Control[] { lbl1, txtInst, b1, lbl2, txtData, b2, btnReset, btnOk, btnCancel });
            InstallDir = currentInst;
            DataDir = currentData;
        }

        private void Browse(TextBox tb)
        {
            using (var dlg = new FolderBrowserDialog { SelectedPath = tb.Text })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    tb.Text = dlg.SelectedPath;
            }
        }
    }

    internal sealed class OnlineInstallerForm : Form
    {
        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();
        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
        private const int WM_NCLBUTTONDOWN = 0xA1;
        private const int HTCAPTION = 0x2;

        private string installDir = @"C:\Program Files\Elenx";
        private string dataDir = @"C:\ProgramData\Elenx";

        private readonly CheckBox chkShortcut;
        private readonly CheckBox chkLaunch;
        private readonly Label lblStatus;
        private readonly Label lblPercent;
        private readonly Label lblFooterPath;
        private readonly LinkLabel lnkChangePath;
        private readonly SleekProgressBar progressBar;
        private readonly RoundedActionButton btnInstall;
        private readonly LinkTileButton btnDiscord;
        private readonly LinkTileButton btnWebsite;
        private readonly LinkTileButton btnYouTube;
        private readonly Image logoImg;

        private CancellationTokenSource cts;
        private bool busy;
        private ReleaseManifest liveRelease;
        private Task<ReleaseManifest> prefetchTask;

        public OnlineInstallerForm()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            DoubleBuffered = true;

            Text = "Elenx App Player - Online Installer";
            ClientSize = new Size(660, 442);
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(204, 211, 221);
            Font = new Font("Segoe UI", 9.5f);

            using (Stream ls = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProductLogo.png"))
            {
                if (ls != null)
                {
                    logoImg = Image.FromStream(ls);
                    using (var bmp = new Bitmap(logoImg))
                    {
                        Icon = Icon.FromHandle(bmp.GetHicon());
                    }
                }
            }

            // Custom window controls (Minimize & Close)
            var btnMin = CreateChromeButton("—", new Point(588, 12), false);
            btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
            var btnClose = CreateChromeButton("✕", new Point(620, 12), true);
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnMin);
            Controls.Add(btnClose);

            // Links Card
            var card = new Panel
            {
                Location = new Point(26, 178),
                Size = new Size(608, 134),
                BackColor = Color.Transparent
            };
            card.Paint += PaintCard;

            var lblConnect = new Label
            {
                Text = "OFFICIAL LINKS & COMMUNITY",
                Location = new Point(16, 12),
                AutoSize = true,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            btnDiscord = new LinkTileButton
            {
                Text = "Discord",
                SubText = "Join Community",
                Kind = LinkKind.Discord,
                AccentColor = Color.FromArgb(88, 101, 242),
                Location = new Point(16, 36),
                Size = new Size(184, 46)
            };
            btnDiscord.Click += (s, e) => OpenUrl(Config.DiscordUrl);

            btnWebsite = new LinkTileButton
            {
                Text = "Website",
                SubText = "elenx.in",
                Kind = LinkKind.Website,
                AccentColor = Color.FromArgb(14, 165, 233),
                Location = new Point(212, 36),
                Size = new Size(184, 46)
            };
            btnWebsite.Click += (s, e) => OpenUrl(Config.WebsiteUrl);

            btnYouTube = new LinkTileButton
            {
                Text = "YouTube",
                SubText = "@elenxbr7",
                Kind = LinkKind.YouTube,
                AccentColor = Color.FromArgb(220, 38, 38),
                Location = new Point(408, 36),
                Size = new Size(184, 46)
            };
            btnYouTube.Click += (s, e) => OpenUrl(Config.YouTubeUrl);

            chkShortcut = new CheckBox
            {
                Text = "Create Desktop && Start Menu shortcuts",
                Checked = true,
                Location = new Point(18, 97),
                AutoSize = true,
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 8.8f),
                BackColor = Color.Transparent
            };
            chkLaunch = new CheckBox
            {
                Text = "Launch Elenx after installation",
                Checked = true,
                Location = new Point(312, 97),
                AutoSize = true,
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 8.8f),
                BackColor = Color.Transparent
            };

            card.Controls.AddRange(new Control[]
            {
                lblConnect, btnDiscord, btnWebsite, btnYouTube, chkShortcut, chkLaunch
            });
            Controls.Add(card);

            // Progress + Primary CTA
            lblStatus = new Label
            {
                Text = "Ready to download & install latest Elenx App Player (auto-sync GitHub)",
                Location = new Point(26, 326),
                Size = new Size(500, 20),
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9.0f, FontStyle.Regular),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
            lblPercent = new Label
            {
                Text = "",
                Location = new Point(534, 326),
                Size = new Size(100, 20),
                TextAlign = ContentAlignment.TopRight,
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };

            progressBar = new SleekProgressBar
            {
                Location = new Point(26, 352),
                Size = new Size(446, 38),
                Value = 0
            };

            btnInstall = new RoundedActionButton
            {
                Text = "Install Now",
                Location = new Point(484, 352),
                Size = new Size(150, 38),
                NormalBg = Color.FromArgb(30, 41, 59),
                HoverBg = Color.FromArgb(15, 23, 42),
                CornerRadius = 9
            };
            btnInstall.Click += async (s, e) => await OnInstallClickAsync();

            Controls.AddRange(new Control[] { lblStatus, lblPercent, progressBar, btnInstall });

            // Minimal subtle bottom path footer
            lblFooterPath = new Label
            {
                Location = new Point(26, 405),
                Size = new Size(496, 18),
                ForeColor = Color.FromArgb(90, 103, 120),
                Font = new Font("Segoe UI", 7.8f, FontStyle.Regular),
                BackColor = Color.Transparent,
                UseMnemonic = false
            };
            lnkChangePath = new LinkLabel
            {
                Text = "Change folders",
                Location = new Point(530, 405),
                Size = new Size(104, 18),
                TextAlign = ContentAlignment.TopRight,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                LinkColor = Color.FromArgb(51, 65, 85),
                ActiveLinkColor = Color.FromArgb(15, 23, 42),
                VisitedLinkColor = Color.FromArgb(51, 65, 85),
                LinkBehavior = LinkBehavior.HoverUnderline,
                BackColor = Color.Transparent
            };
            lnkChangePath.LinkClicked += (s, e) => OpenFolderSettings();

            Controls.Add(lblFooterPath);
            Controls.Add(lnkChangePath);
            RefreshFooterPath();

            MouseDown += OnDragForm;
            Shown += (s, e) => { prefetchTask = PrefetchReleaseMetadataAsync(); };
            FormClosing += (s, e) =>
            {
                if (busy && cts != null && !cts.IsCancellationRequested)
                    cts.Cancel();
            };
        }

        private Control CreateChromeButton(string symbol, Point loc, bool isClose)
        {
            var btn = new Label
            {
                Text = symbol,
                Location = loc,
                Size = new Size(28, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", isClose ? 9.5f : 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(51, 65, 85),
                BackColor = Color.Transparent,
                Cursor = Cursors.Hand
            };
            btn.MouseEnter += (s, e) =>
            {
                btn.BackColor = isClose ? Color.FromArgb(220, 38, 38) : Color.FromArgb(182, 190, 204);
                btn.ForeColor = isClose ? Color.White : Color.FromArgb(15, 23, 42);
            };
            btn.MouseLeave += (s, e) =>
            {
                btn.BackColor = Color.Transparent;
                btn.ForeColor = Color.FromArgb(51, 65, 85);
            };
            return btn;
        }

        private void OnDragForm(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Y < 176)
            {
                ReleaseCapture();
                SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // Main soft white-grey gradient background
            var full = new Rectangle(0, 0, Width, Height);
            using (var bg = new LinearGradientBrush(full, Color.FromArgb(223, 229, 237), Color.FromArgb(192, 200, 212), 115f))
            {
                g.FillRectangle(bg, full);
            }

            // Hero panel subtle layered waves inspired by Elenx animated wallpaper
            var hero = new Rectangle(0, 0, Width, 162);
            using (var hBrush = new LinearGradientBrush(hero, Color.FromArgb(238, 242, 247), Color.FromArgb(209, 216, 226), 135f))
            {
                g.FillRectangle(hBrush, hero);
            }

            g.SetClip(hero);
            using (var wave1 = new GraphicsPath())
            {
                wave1.AddBezier(-20, 128, 170, 52, 420, 168, 690, 72);
                wave1.AddLine(690, 170, -20, 170);
                wave1.CloseFigure();
                using (var wb1 = new SolidBrush(Color.FromArgb(42, 71, 85, 105)))
                    g.FillPath(wb1, wave1);
            }
            using (var wave2 = new GraphicsPath())
            {
                wave2.AddBezier(-20, 96, 210, 154, 460, 48, 690, 118);
                using (var wp = new Pen(Color.FromArgb(115, 255, 255, 255), 2f))
                    g.DrawPath(wp, wave2);
            }
            // Subtle diagonal geometric lines matching Elenx background motif
            using (var diagPen = new Pen(Color.FromArgb(24, 15, 23, 42), 1f))
            {
                for (int x = -60; x < Width + 120; x += 72)
                {
                    g.DrawLine(diagPen, x, 0, x + 55, 162);
                }
            }
            g.ResetClip();

            // Hero bottom divider
            using (var div = new Pen(Color.FromArgb(174, 184, 198), 1f))
                g.DrawLine(div, 0, 162, Width, 162);

            // Elenx Logo tile + glow
            var tileRect = new Rectangle(28, 32, 78, 78);
            using (var tilePath = DrawUtil.RoundedRect(tileRect, 18))
            using (var tileBg = new SolidBrush(Color.FromArgb(242, 245, 250)))
            using (var tileBorder = new Pen(Color.FromArgb(180, 190, 204), 1.2f))
            {
                g.FillPath(tileBg, tilePath);
                g.DrawPath(tileBorder, tilePath);
            }
            if (logoImg != null)
                g.DrawImage(logoImg, new Rectangle(37, 41, 60, 60));

            // Title & Badges
            using (var titleFont = new Font("Segoe UI", 20f, FontStyle.Bold))
            using (var subFont = new Font("Segoe UI", 9.6f, FontStyle.Regular))
            using (var titleBrush = new SolidBrush(Color.FromArgb(15, 23, 42)))
            using (var subBrush = new SolidBrush(Color.FromArgb(71, 85, 105)))
            {
                g.DrawString("ELENX APP PLAYER", titleFont, titleBrush, 122, 30);
                g.DrawString("P64 Edition  •  White-Grey Soft UI  •  Animated Wallpaper", subFont, subBrush, 124, 67);
            }

            string tagPill = (liveRelease != null && !string.IsNullOrEmpty(liveRelease.TagName))
                ? liveRelease.TagName
                : Config.DefaultTag;
            long showBytes = (liveRelease != null && liveRelease.PayloadSize > 0)
                ? liveRelease.PayloadSize
                : (liveRelease != null ? liveRelease.ExpectedSize : 0L);
            string sizePill = showBytes > 0
                ? string.Format("Download ~{0} MB", (long)Math.Round(showBytes / (1024.0 * 1024.0)))
                : "Latest GitHub Build";

            int px = DrawPill(g, 124, 96, tagPill, Color.FromArgb(51, 65, 85), Color.White);
            px = DrawPill(g, px, 96, "Up to 400 FPS", Color.FromArgb(220, 227, 236), Color.FromArgb(30, 41, 59));
            DrawPill(g, px, 96, sizePill, Color.FromArgb(220, 227, 236), Color.FromArgb(30, 41, 59));

            // Outer 1px frame border
            using (var framePen = new Pen(Color.FromArgb(148, 160, 176), 1f))
                g.DrawRectangle(framePen, 0, 0, Width - 1, Height - 1);
        }

        private static int DrawPill(Graphics g, int x, int y, string text, Color bg, Color fg)
        {
            using (var f = new Font("Segoe UI", 8.0f, FontStyle.Bold))
            {
                SizeF sz = g.MeasureString(text, f);
                var rect = new Rectangle(x, y, (int)Math.Ceiling(sz.Width) + 18, 22);
                using (var p = DrawUtil.RoundedRect(rect, 11))
                using (var b = new SolidBrush(bg))
                using (var pen = new Pen(Color.FromArgb(165, 177, 192), 1f))
                using (var tb = new SolidBrush(fg))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(b, p);
                    if (bg.R > 180) g.DrawPath(pen, p);
                    g.DrawString(text, f, tb, rect, sf);
                }
                return rect.Right + 8;
            }
        }

        private static void PaintCard(object sender, PaintEventArgs e)
        {
            var pnl = (Panel)sender;
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, pnl.Width - 1, pnl.Height - 1);
            using (var path = DrawUtil.RoundedRect(r, 12))
            using (var br = new SolidBrush(Color.FromArgb(235, 214, 221, 230)))
            using (var pen = new Pen(Color.FromArgb(174, 185, 200), 1f))
            {
                g.FillPath(br, path);
                g.DrawPath(pen, path);
            }
        }

        private void RefreshFooterPath()
        {
            string note = "";
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt"))
                {
                    if (k != null)
                    {
                        object vInst = k.GetValue("InstallDir");
                        string origInst = vInst != null ? vInst.ToString().TrimEnd('\\') : null;
                        if (!string.IsNullOrEmpty(origInst) && !File.Exists(Path.Combine(origInst, "ElenxUninstaller.exe")))
                            note = "  (auto-backups BlueStacks)";
                        else
                            note = "  (updates active Elenx)";
                    }
                }
            }
            catch { }
            lblFooterPath.Text = string.Format("Install: {0}  •  Data: {1}{2}", installDir, dataDir, note);
        }

        private void OpenFolderSettings()
        {
            if (busy) return;
            using (var dlg = new FolderSettingsDialog(installDir, dataDir, Icon))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    installDir = dlg.InstallDir;
                    dataDir = dlg.DataDir;
                    RefreshFooterPath();
                }
            }
        }

        private static void OpenUrl(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not open link:\n" + ex.Message, "Elenx", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SetInputsEnabled(bool enabled)
        {
            chkShortcut.Enabled = enabled;
            chkLaunch.Enabled = enabled;
            lnkChangePath.Enabled = enabled;
        }

        private void SetProgress(int pct, string msg)
        {
            if (InvokeRequired && IsHandleCreated)
            {
                BeginInvoke((Action)(() => SetProgress(pct, msg)));
                return;
            }
            if (InvokeRequired)
                return;
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            progressBar.Value = pct;
            lblStatus.Text = msg;
            lblPercent.Text = pct > 0 ? (pct + "%") : "";
        }

        private static long GetFreeBytes(string path)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(path));
                var di = new DriveInfo(root);
                return di.IsReady ? di.AvailableFreeSpace : 0L;
            }
            catch { return 0L; }
        }

        private static string ChooseTempBaseDir(string targetDataDir, string targetInstallDir, long payloadBytes)
        {
            long needOnData = payloadBytes > 0 ? (payloadBytes + 3000L * 1024L * 1024L) : 4000L * 1024L * 1024L;
            long dataFree = GetFreeBytes(targetDataDir);
            long tempFree = GetFreeBytes(Path.GetTempPath());
            string dataTempDir = Path.Combine(targetDataDir, "_ElenxOnlineTmp");
            string sysTempDir = Path.Combine(Path.GetTempPath(), "ElenxOnlineSetup");
            // Prefer DataDir's drive whenever it fits or beats TEMP so File.Move of Root.vhd (~2 GB) is instant O(1)
            string chosen = (dataFree >= needOnData || dataFree >= tempFree) ? dataTempDir : sysTempDir;
            Directory.CreateDirectory(chosen);
            return chosen;
        }

        private async Task<ReleaseManifest> PrefetchReleaseMetadataAsync()
        {
            try
            {
                var rel = await ResolveLatestReleaseAsync(CancellationToken.None).ConfigureAwait(false);
                if (!IsDisposed && rel != null && IsHandleCreated)
                {
                    BeginInvoke((Action)(() =>
                    {
                        liveRelease = rel;
                        Invalidate();
                        if (!busy)
                        {
                            long showSz = rel.PayloadSize > 0 ? rel.PayloadSize : rel.ExpectedSize;
                            double mb = showSz > 0 ? (showSz / (1024.0 * 1024.0)) : 0;
                            string ver = string.IsNullOrEmpty(rel.TagName) ? "Latest" : rel.TagName.TrimStart('v');
                            lblStatus.Text = mb > 0
                                ? string.Format("Ready to download & install Elenx {0} (~{1:F0} MB)", ver, mb)
                                : string.Format("Ready to download & install Elenx {0}", ver);
                        }
                    }));
                }
                return rel;
            }
            catch
            {
                return null;
            }
        }

        private static bool IsHexSha256(string s)
        {
            return !string.IsNullOrEmpty(s) && Regex.IsMatch(s, "^[0-9a-fA-F]{64}$");
        }

        private static string ParseSha256FromText(string text, out string parsedName)
        {
            string pSha;
            long pOff, pSize;
            return ParseSha256Manifest(text, out parsedName, out pSha, out pOff, out pSize);
        }

        private static string ParseSha256Manifest(
            string text, out string parsedName, out string payloadSha, out long payloadOffset, out long payloadSize)
        {
            parsedName = null;
            payloadSha = null;
            payloadOffset = 0L;
            payloadSize = 0L;
            if (string.IsNullOrEmpty(text)) return null;

            Match mp = Regex.Match(text, @"payload_sha256=([0-9a-fA-F]{64})\s+offset=(\d+)\s+size=(\d+)", RegexOptions.IgnoreCase);
            if (mp.Success)
            {
                payloadSha = mp.Groups[1].Value.ToLowerInvariant();
                long.TryParse(mp.Groups[2].Value, out payloadOffset);
                long.TryParse(mp.Groups[3].Value, out payloadSize);
            }

            Match m = Regex.Match(text.Trim(), @"^([0-9a-fA-F]{64})(?:\s+\*?(.+))?$", RegexOptions.Multiline);
            if (!m.Success) return null;
            if (m.Groups[2].Success)
            {
                string fn = m.Groups[2].Value.Trim();
                if (!string.IsNullOrEmpty(fn)) parsedName = Path.GetFileName(fn);
            }
            return m.Groups[1].Value.ToLowerInvariant();
        }

        internal static async Task<ReleaseManifest> ResolveLatestReleaseAsync(CancellationToken token)
        {
            Exception apiErr = null;
            try
            {
                var handler = new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
                };
                using (var client = new HttpClient(handler))
                {
                    client.Timeout = TimeSpan.FromSeconds(25);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.0");
                    client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

                    using (var resp = await client.GetAsync(Config.LatestApiUrl, token).ConfigureAwait(false))
                    {
                        resp.EnsureSuccessStatusCode();
                        string json = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        var ser = new JavaScriptSerializer();
                        var root = ser.DeserializeObject(json) as IDictionary<string, object>;
                        if (root != null && root.ContainsKey("assets"))
                        {
                            string tagName = root.ContainsKey("tag_name") && root["tag_name"] != null
                                ? root["tag_name"].ToString()
                                : Config.DefaultTag;
                            var assets = root["assets"] as IEnumerable;
                            IDictionary<string, object> chosenExe = null;
                            var shaAssets = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                            if (assets != null)
                            {
                                foreach (object item in assets)
                                {
                                    var asset = item as IDictionary<string, object>;
                                    if (asset == null || !asset.ContainsKey("name") || asset["name"] == null) continue;
                                    string name = asset["name"].ToString();
                                    string url = asset.ContainsKey("browser_download_url") && asset["browser_download_url"] != null
                                        ? asset["browser_download_url"].ToString() : null;

                                    if (name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(url))
                                    {
                                        shaAssets[name] = url;
                                        continue;
                                    }
                                    if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                                    if (name.IndexOf("Online", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                                    if (chosenExe == null || name.IndexOf("Offline", StringComparison.OrdinalIgnoreCase) >= 0)
                                        chosenExe = asset;
                                }
                            }

                            if (chosenExe != null)
                            {
                                string exeName = chosenExe["name"].ToString();
                                string exeUrl = chosenExe["browser_download_url"].ToString();
                                long exeSize = Convert.ToInt64(chosenExe["size"]);
                                string sha = null;

                                if (chosenExe.ContainsKey("digest") && chosenExe["digest"] != null)
                                {
                                    string dg = chosenExe["digest"].ToString().Trim();
                                    if (dg.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                                        dg = dg.Substring(7).Trim();
                                    if (IsHexSha256(dg))
                                        sha = dg.ToLowerInvariant();
                                }

                                string shaUrl = null;
                                if (shaAssets.ContainsKey(exeName + ".sha256"))
                                    shaUrl = shaAssets[exeName + ".sha256"];
                                else
                                {
                                    foreach (string k in shaAssets.Keys) { shaUrl = shaAssets[k]; break; }
                                }
                                string payloadSha = null;
                                long payloadOff = 0L;
                                long payloadSz = 0L;
                                if (!string.IsNullOrEmpty(shaUrl))
                                {
                                    string shaTxt = await client.GetStringAsync(shaUrl).ConfigureAwait(false);
                                    string unused;
                                    string parsedSha = ParseSha256Manifest(shaTxt, out unused, out payloadSha, out payloadOff, out payloadSz);
                                    if (string.IsNullOrEmpty(sha)) sha = parsedSha;
                                }

                                if (!string.IsNullOrEmpty(exeUrl) && exeSize > 0 && IsHexSha256(sha))
                                {
                                    return new ReleaseManifest
                                    {
                                        TagName = tagName,
                                        AssetName = exeName,
                                        DownloadUrl = exeUrl,
                                        ExpectedSha256 = sha,
                                        ExpectedSize = exeSize,
                                        PayloadSha256 = payloadSha,
                                        PayloadOffset = payloadOff,
                                        PayloadSize = payloadSz
                                    };
                                }
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { apiErr = ex; }

            // Fallback when GitHub API is rate-limited: read latest/download/*.sha256 + HEAD ContentLength
            try
            {
                var handler = new HttpClientHandler { AllowAutoRedirect = true };
                using (var client = new HttpClient(handler))
                {
                    client.Timeout = TimeSpan.FromSeconds(25);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.0");

                    string shaTxt = await client.GetStringAsync(Config.FallbackLatestShaUrl).ConfigureAwait(false);
                    string parsedName, payloadSha;
                    long payloadOff, payloadSz;
                    string sha = ParseSha256Manifest(shaTxt, out parsedName, out payloadSha, out payloadOff, out payloadSz);
                    string assetName = !string.IsNullOrEmpty(parsedName) ? parsedName : Config.OfflineExeName;
                    string dlUrl = "https://github.com/" + Config.GitHubRepo + "/releases/latest/download/" + assetName;

                    long size = 0;
                    string resolvedTag = Config.DefaultTag;
                    using (var headReq = new HttpRequestMessage(HttpMethod.Head, dlUrl))
                    using (var headResp = await client.SendAsync(headReq, token).ConfigureAwait(false))
                    {
                        headResp.EnsureSuccessStatusCode();
                        if (headResp.Content != null && headResp.Content.Headers.ContentLength.HasValue)
                            size = headResp.Content.Headers.ContentLength.Value;
                        if (headResp.RequestMessage != null && headResp.RequestMessage.RequestUri != null)
                        {
                            Match tm = Regex.Match(headResp.RequestMessage.RequestUri.AbsoluteUri, @"/releases/download/([^/]+)/");
                            if (tm.Success) resolvedTag = tm.Groups[1].Value;
                        }
                    }

                    if (size > 0 && IsHexSha256(sha))
                    {
                        return new ReleaseManifest
                        {
                            TagName = resolvedTag,
                            AssetName = assetName,
                            DownloadUrl = dlUrl,
                            ExpectedSha256 = sha,
                            ExpectedSize = size,
                            PayloadSha256 = payloadSha,
                            PayloadOffset = payloadOff,
                            PayloadSize = payloadSz
                        };
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception fbErr)
            {
                throw new InvalidOperationException(
                    "Could not resolve latest release metadata from GitHub: " +
                    (apiErr != null ? apiErr.Message + " / " : "") + fbErr.Message);
            }

            throw new InvalidOperationException("Latest GitHub release metadata is incomplete (missing EXE or SHA-256).");
        }

        private async Task OnInstallClickAsync()
        {
            if (busy)
            {
                if (cts != null && !cts.IsCancellationRequested)
                {
                    btnInstall.Enabled = false;
                    btnInstall.Invalidate();
                    cts.Cancel();
                    SetProgress(progressBar.Value, "Cancelling download...");
                }
                return;
            }

            long estPayload = (liveRelease != null && liveRelease.PayloadSize > 0) ? liveRelease.PayloadSize : 980L * 1024L * 1024L;
            long needDataBytes = estPayload + 3000L * 1024L * 1024L;
            long dataFree = GetFreeBytes(dataDir);
            long instFree = GetFreeBytes(installDir);
            if ((dataFree > 0 && dataFree < needDataBytes) || (instFree > 0 && instFree < 900L * 1024L * 1024L))
            {
                var r = MessageBox.Show(this,
                    string.Format("Low disk space detected (Data drive free: {0:F2} GB). At least 3.9 GB on the data drive is recommended.\n\nContinue anyway?", dataFree / (1024.0 * 1024.0 * 1024.0)),
                    "Low Disk Space", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (r != DialogResult.Yes) return;
            }

            busy = true;
            SetInputsEnabled(false);
            btnInstall.Text = "Cancel";
            btnInstall.NormalBg = Color.FromArgb(185, 28, 28);
            btnInstall.HoverBg = Color.FromArgb(153, 27, 27);
            btnInstall.Invalidate();
            cts = new CancellationTokenSource();

            string workRoot = null;
            string archivePath = null;
            string partPath = null;
            string metaPath = null;

            try
            {
                SetProgress(2, "Checking latest Elenx release on GitHub...");
                ReleaseManifest rel = liveRelease;
                if (rel == null && prefetchTask != null)
                {
                    try { rel = await prefetchTask; } catch { }
                }
                if (rel == null)
                    rel = await ResolveLatestReleaseAsync(cts.Token);

                if (rel.PayloadOffset <= 0 || rel.PayloadSize <= 0)
                {
                    SetProgress(3, "Reading Elenx package layout...");
                    await ResolvePayloadRangeAsync(rel, cts.Token);
                }

                liveRelease = rel;
                Invalidate();

                long dlTargetSize = rel.PayloadSize > 0 ? rel.PayloadSize : rel.ExpectedSize;
                long dlTargetOffset = (rel.PayloadOffset > 0 && rel.PayloadSize > 0) ? rel.PayloadOffset : 0L;
                bool isDirect7z = dlTargetOffset > 0 && rel.PayloadSize > 0;

                workRoot = ChooseTempBaseDir(dataDir, installDir, dlTargetSize);
                string fileName = isDirect7z ? "payload.7z" : (string.IsNullOrEmpty(rel.AssetName) ? Config.OfflineExeName : Path.GetFileName(rel.AssetName));
                archivePath = Path.Combine(workRoot, fileName);
                partPath = archivePath + ".part";
                metaPath = archivePath + ".meta";

                bool validCached = await Task.Run(() => VerifyDownloadedArtifact(archivePath, rel, isDirect7z)).ConfigureAwait(true);
                if (!validCached)
                {
                    if (File.Exists(archivePath))
                    {
                        try { File.Delete(archivePath); } catch { }
                    }

                    string expectedMeta = rel.DownloadUrl + "|" + dlTargetOffset + "|" + dlTargetSize + "|" + (isDirect7z ? (rel.PayloadSha256 ?? "7z") : rel.ExpectedSha256);
                    string mapPath = partPath + ".map";
                    if (File.Exists(partPath))
                    {
                        string oldMeta = File.Exists(metaPath) ? File.ReadAllText(metaPath, Encoding.UTF8).Trim() : "";
                        if (!string.Equals(oldMeta, expectedMeta, StringComparison.Ordinal))
                        {
                            try { File.Delete(partPath); } catch { }
                            try { if (File.Exists(mapPath)) File.Delete(mapPath); } catch { }
                        }
                    }
                    File.WriteAllText(metaPath, expectedMeta, Encoding.UTF8);

                    bool downloadedDirect = await DownloadWithResumeAsync(rel, dlTargetOffset, dlTargetSize, partPath, cts.Token);
                    if (!downloadedDirect)
                    {
                        // Non-Range fallback downloaded the full Offline EXE rather than the raw .7z slice
                        isDirect7z = false;
                    }

                    SetProgress(66, "Verifying downloaded Elenx package integrity...");
                    bool ok = await Task.Run(() => VerifyDownloadedArtifact(partPath, rel, isDirect7z));
                    if (!ok)
                    {
                        try { if (File.Exists(mapPath)) File.Delete(mapPath); } catch { }
                        try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                        throw new InvalidOperationException("Downloaded archive verification failed. Please retry.");
                    }
                    if (File.Exists(archivePath)) File.Delete(archivePath);
                    File.Move(partPath, archivePath);
                    try { if (File.Exists(mapPath)) File.Delete(mapPath); } catch { }
                    try { if (File.Exists(metaPath)) File.Delete(metaPath); } catch { }
                }
                else
                {
                    SetProgress(66, "Verified cached Elenx archive, starting setup...");
                }

                // Disable cancel once extraction & system installation begins
                btnInstall.Enabled = false;
                btnInstall.Text = "Installing...";
                btnInstall.NormalBg = Color.FromArgb(51, 65, 85);
                btnInstall.HoverBg = Color.FromArgb(51, 65, 85);
                btnInstall.Invalidate();

                bool doShortcut = chkShortcut.Checked;
                bool doLaunch = chkLaunch.Checked;
                string selfExe = Assembly.GetExecutingAssembly().Location;

                await Task.Run(() =>
                {
                    InstallEngine.RunInstallFromDownloadedPackage(
                        archivePath,
                        isDirect7z,
                        workRoot,
                        installDir,
                        dataDir,
                        doShortcut,
                        selfExe,
                        (pct, msg) => SetProgress(pct, msg));
                });

                try
                {
                    if (!string.IsNullOrEmpty(workRoot) && Directory.Exists(workRoot))
                        Directory.Delete(workRoot, true);
                }
                catch { }

                SetProgress(100, "Elenx App Player installed successfully!");
                if (doLaunch)
                {
                    string player = Path.Combine(installDir, "HD-Player.exe");
                    if (File.Exists(player))
                    {
                        Process.Start(new ProcessStartInfo(player, "--instance Pie64")
                        {
                            UseShellExecute = true,
                            WorkingDirectory = installDir
                        });
                    }
                }
                else
                {
                    MessageBox.Show(this, "Elenx App Player 5.22.125.1001 P64 installed successfully!",
                        "Elenx Installed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }

                Close();
            }
            catch (OperationCanceledException)
            {
                busy = false;
                SetProgress(0, "Download cancelled (partial progress saved for resume).");
                ResetButton();
            }
            catch (Exception ex)
            {
                busy = false;
                SetProgress(0, "Installation failed.");
                ResetButton();
                string logHint = Path.Combine(dataDir, "Logs", "ElenxSetup.log");
                MessageBox.Show(this,
                    "Could not complete Elenx installation:\n" + ex.Message +
                    (File.Exists(logHint) ? ("\n\nDetails saved in:\n" + logHint) : ""),
                    "Elenx Online Installer Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                if (cts != null) { cts.Dispose(); cts = null; }
            }
        }

        private void ResetButton()
        {
            SetInputsEnabled(true);
            btnInstall.Enabled = true;
            btnInstall.Text = "Install Now";
            btnInstall.NormalBg = Color.FromArgb(30, 41, 59);
            btnInstall.HoverBg = Color.FromArgb(15, 23, 42);
            btnInstall.Invalidate();
        }

        private static async Task ResolvePayloadRangeAsync(ReleaseManifest rel, CancellationToken token)
        {
            if (rel == null || rel.ExpectedSize < 24 || string.IsNullOrEmpty(rel.DownloadUrl))
                return;
            try
            {
                long start = rel.ExpectedSize - 24L;
                long end = rel.ExpectedSize - 1L;
                var handler = new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    AutomaticDecompression = DecompressionMethods.None,
                    UseProxy = !ShouldBypassProxy(rel.DownloadUrl)
                };
                using (var client = new HttpClient(handler))
                {
                    client.Timeout = TimeSpan.FromSeconds(25);
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.2");
                    using (var req = new HttpRequestMessage(HttpMethod.Get, rel.DownloadUrl))
                    {
                        req.Headers.Range = new RangeHeaderValue(start, end);
                        using (var resp = await client.SendAsync(req, HttpCompletionOption.ResponseContentRead, token).ConfigureAwait(false))
                        {
                            if (resp.StatusCode != HttpStatusCode.PartialContent)
                                return;
                            byte[] footer = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                            if (footer == null || footer.Length != 24)
                                return;
                            string magic = Encoding.ASCII.GetString(footer, 0, 8);
                            long off = BitConverter.ToInt64(footer, 8);
                            long psz = BitConverter.ToInt64(footer, 16);
                            if (magic == "ELENX7Z1" && off > 0 && psz > 0 && off + psz + 24 == rel.ExpectedSize)
                            {
                                rel.PayloadOffset = off;
                                rel.PayloadSize = psz;
                            }
                        }
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch { }
        }

        private static bool VerifyDownloadedArtifact(string path, ReleaseManifest rel, bool isDirect7z)
        {
            if (rel == null || !File.Exists(path)) return false;
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    if (isDirect7z)
                    {
                        if (rel.PayloadSize <= 64 || fs.Length != rel.PayloadSize)
                            return false;
                        byte[] sig = new byte[6];
                        int got = fs.Read(sig, 0, 6);
                        if (got != 6 || sig[0] != 0x37 || sig[1] != 0x7A || sig[2] != 0xBC || sig[3] != 0xAF || sig[4] != 0x27 || sig[5] != 0x1C)
                            return false;
                        if (IsHexSha256(rel.PayloadSha256))
                        {
                            fs.Seek(0, SeekOrigin.Begin);
                            return string.Equals(ComputeSha256Hex(fs), rel.PayloadSha256, StringComparison.OrdinalIgnoreCase);
                        }
                        return true;
                    }
                    else
                    {
                        if (fs.Length < 24 || (rel.ExpectedSize > 0 && fs.Length != rel.ExpectedSize))
                            return false;
                        fs.Seek(-24, SeekOrigin.End);
                        byte[] footer = new byte[24];
                        int r = 0;
                        while (r < 24)
                        {
                            int n = fs.Read(footer, r, 24 - r);
                            if (n <= 0) return false;
                            r += n;
                        }
                        string magic = Encoding.ASCII.GetString(footer, 0, 8);
                        long off = BitConverter.ToInt64(footer, 8);
                        long psz = BitConverter.ToInt64(footer, 16);
                        if (magic != "ELENX7Z1" || off <= 0 || psz <= 0 || off + psz + 24 != fs.Length)
                            return false;
                        fs.Seek(0, SeekOrigin.Begin);
                        return string.Equals(ComputeSha256Hex(fs), rel.ExpectedSha256, StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { return false; }
        }

        private static string ComputeSha256Hex(Stream s)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(s);
                var sb = new StringBuilder(64);
                for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            SafeFileHandle hDevice,
            uint dwIoControlCode,
            IntPtr lpInBuffer,
            int nInBufferSize,
            IntPtr lpOutBuffer,
            int nOutBufferSize,
            out int lpBytesReturned,
            IntPtr lpOverlapped);

        private static bool ShouldBypassProxy(string url)
        {
            try
            {
                Uri target = new Uri(url);
                IWebProxy wp = WebRequest.GetSystemWebProxy();
                if (wp == null) return true;
                Uri proxyUri = wp.GetProxy(target);
                return proxyUri == null || (string.Equals(proxyUri.Host, target.Host, StringComparison.OrdinalIgnoreCase) && proxyUri.Port == target.Port);
            }
            catch
            {
                return true;
            }
        }

        private async Task<bool> DownloadWithResumeAsync(ReleaseManifest rel, long rangeOffset, long targetSize, string partPath, CancellationToken token)
        {
            const int maxWorkers = 16;
            const int chunkSize = 4 * 1024 * 1024; // 4 MB fine-grained work-stealing chunks

            SetProgress(1, "Connecting with 16x multi-stream accelerator...");

            string resolvedUrl = rel.DownloadUrl;
            long total = targetSize;
            bool supportsRanges = false;
            bool bypassProxy = ShouldBypassProxy(rel.DownloadUrl);

            try
            {
                using (var probeHandler = new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    AutomaticDecompression = DecompressionMethods.None,
                    UseProxy = !bypassProxy
                })
                using (var probeClient = new HttpClient(probeHandler))
                {
                    probeClient.Timeout = TimeSpan.FromSeconds(25);
                    probeClient.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.2");
                    var probeReq = new HttpRequestMessage(HttpMethod.Get, rel.DownloadUrl);
                    probeReq.Headers.Range = new RangeHeaderValue(rangeOffset, rangeOffset);
                    using (var probeResp = await probeClient.SendAsync(probeReq, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                    {
                        probeResp.EnsureSuccessStatusCode();
                        if (probeResp.RequestMessage != null && probeResp.RequestMessage.RequestUri != null)
                            resolvedUrl = probeResp.RequestMessage.RequestUri.AbsoluteUri;
                        supportsRanges = probeResp.StatusCode == HttpStatusCode.PartialContent;
                        if (total <= 0 && probeResp.Content.Headers.ContentRange != null && probeResp.Content.Headers.ContentRange.Length.HasValue)
                            total = probeResp.Content.Headers.ContentRange.Length.Value - rangeOffset;
                    }
                }
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                supportsRanges = false;
            }

            if (supportsRanges && total > chunkSize)
            {
                bool parallelDone = await DownloadParallelRangeAsync(
                    rel, resolvedUrl, rangeOffset, total, partPath, maxWorkers, chunkSize, token).ConfigureAwait(false);
                if (parallelDone)
                    return true;
            }

            await DownloadSingleStreamAsync(rel, partPath, token).ConfigureAwait(false);
            return false;
        }

        private async Task<bool> DownloadParallelRangeAsync(
            ReleaseManifest rel, string initialUrl, long rangeOffset, long total, string partPath, int maxWorkers, int chunkSize, CancellationToken token)
        {
            int numChunks = (int)((total + chunkSize - 1L) / chunkSize);
            string mapPath = partPath + ".map";
            byte[] bitmap = new byte[numChunks];
            var queue = new ConcurrentQueue<int>();
            long alreadyDone = 0L;

            await Task.Run(() =>
            {
                bool canResume = File.Exists(partPath) && File.Exists(mapPath)
                    && new FileInfo(partPath).Length == total
                    && new FileInfo(mapPath).Length == numChunks;
                if (canResume)
                {
                    byte[] oldMap = File.ReadAllBytes(mapPath);
                    Buffer.BlockCopy(oldMap, 0, bitmap, 0, numChunks);
                }
                else
                {
                    using (var fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                    {
                        int dummy;
                        DeviceIoControl(fs.SafeFileHandle, 0x000900C4u, IntPtr.Zero, 0, IntPtr.Zero, 0, out dummy, IntPtr.Zero);
                        fs.SetLength(total);
                    }
                    File.WriteAllBytes(mapPath, bitmap);
                }

                for (int i = 0; i < numChunks; i++)
                {
                    if (bitmap[i] == 1)
                    {
                        long len = Math.Min((long)chunkSize, total - (long)i * chunkSize);
                        alreadyDone += len;
                    }
                    else
                    {
                        queue.Enqueue(i);
                    }
                }
            }, token).ConfigureAwait(false);

            if (queue.IsEmpty)
                return true;

            long downloaded = alreadyDone;
            int workers = Math.Min(maxWorkers, queue.Count);
            int globalFailures = 0;
            Exception fatalErr = null;
            string currentUrl = initialUrl;
            object urlLock = new object();
            object mapLock = new object();
            int completedSinceFlush = 0;
            bool bypassProxy = ShouldBypassProxy(initialUrl);

            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.None,
                MaxConnectionsPerServer = Math.Max(24, workers + 4),
                UseProxy = !bypassProxy
            };

            using (var client = new HttpClient(handler))
            using (var doneCts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                client.Timeout = Timeout.InfiniteTimeSpan; // Stall watchdog below guards each socket cleanly without aborting slow links
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.2");
                CancellationToken wToken = doneCts.Token;

                var sw = Stopwatch.StartNew();
                long lastBytes = Interlocked.Read(ref downloaded);
                long lastMs = 0L;
                double emaMbps = 0.0;

                var workerTasks = new Task[workers];
                for (int w = 0; w < workers; w++)
                {
                    workerTasks[w] = Task.Run(async () =>
                    {
                        byte[] buf = new byte[262144];
                        using (var fs = new FileStream(partPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 262144, false))
                        {
                            int chunkIdx;
                            while (!wToken.IsCancellationRequested && queue.TryDequeue(out chunkIdx))
                            {
                                long localStart = (long)chunkIdx * chunkSize;
                                long localEnd = Math.Min(total - 1L, localStart + chunkSize - 1L);
                                int expectedLen = (int)(localEnd - localStart + 1L);
                                long remoteStart = rangeOffset + localStart;
                                long remoteEnd = rangeOffset + localEnd;
                                bool chunkOk = false;

                                for (int retry = 0; retry < 5 && !wToken.IsCancellationRequested; retry++)
                                {
                                    int chunkGot = 0;
                                    int retryDelayMs = 0;
                                    try
                                    {
                                        string targetUrl;
                                        lock (urlLock) { targetUrl = currentUrl; }

                                        using (var stallCts = CancellationTokenSource.CreateLinkedTokenSource(wToken))
                                        {
                                            stallCts.CancelAfter(30000);
                                            using (var req = new HttpRequestMessage(HttpMethod.Get, targetUrl))
                                            {
                                                req.Headers.Range = new RangeHeaderValue(remoteStart, remoteEnd);
                                                using (var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, stallCts.Token).ConfigureAwait(false))
                                                {
                                                    if (resp.StatusCode == HttpStatusCode.Forbidden || (int)resp.StatusCode == 410)
                                                    {
                                                        string refreshed = await RefreshRedirectUrlAsync(rel.DownloadUrl, wToken).ConfigureAwait(false);
                                                        lock (urlLock) { currentUrl = refreshed; }
                                                        throw new IOException("Signed CDN URL refreshed.");
                                                    }
                                                    if (resp.StatusCode != HttpStatusCode.PartialContent)
                                                        throw new IOException("Unexpected HTTP status " + (int)resp.StatusCode + " for Range request.");

                                                    fs.Seek(localStart, SeekOrigin.Begin);
                                                    using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                                    {
                                                        while (chunkGot < expectedLen)
                                                        {
                                                            stallCts.CancelAfter(30000);
                                                            int toRead = Math.Min(buf.Length, expectedLen - chunkGot);
                                                            int n = await netStream.ReadAsync(buf, 0, toRead, stallCts.Token).ConfigureAwait(false);
                                                            if (n <= 0) break;
                                                            fs.Write(buf, 0, n);
                                                            chunkGot += n;
                                                            Interlocked.Add(ref downloaded, n);
                                                        }
                                                    }
                                                }
                                            }
                                        }

                                        if (chunkGot == expectedLen)
                                        {
                                            fs.Flush();
                                            chunkOk = true;
                                            lock (mapLock)
                                            {
                                                bitmap[chunkIdx] = 1;
                                                completedSinceFlush++;
                                                if (completedSinceFlush >= 4)
                                                {
                                                    File.WriteAllBytes(mapPath, bitmap);
                                                    completedSinceFlush = 0;
                                                }
                                            }
                                            break;
                                        }
                                        else
                                        {
                                            Interlocked.Add(ref downloaded, -chunkGot);
                                            retryDelayMs = 400 * (retry + 1);
                                        }
                                    }
                                    catch (OperationCanceledException ex)
                                    {
                                        if (chunkGot > 0) Interlocked.Add(ref downloaded, -chunkGot);
                                        if (wToken.IsCancellationRequested)
                                            throw;
                                        // 30s socket stall timeout: treat as transient error and retry cleanly
                                        if (retry < 4)
                                        {
                                            retryDelayMs = 500 * (retry + 1);
                                        }
                                        else
                                        {
                                            int fails = Interlocked.Increment(ref globalFailures);
                                            if (fails > 16) { fatalErr = ex; doneCts.Cancel(); }
                                            else { queue.Enqueue(chunkIdx); }
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        if (chunkGot > 0) Interlocked.Add(ref downloaded, -chunkGot);
                                        if (retry < 4 && !wToken.IsCancellationRequested)
                                        {
                                            retryDelayMs = 500 * (retry + 1);
                                        }
                                        else
                                        {
                                            int fails = Interlocked.Increment(ref globalFailures);
                                            if (fails > 16)
                                            {
                                                fatalErr = ex;
                                                doneCts.Cancel();
                                            }
                                            else
                                            {
                                                queue.Enqueue(chunkIdx);
                                            }
                                        }
                                    }
                                    if (retryDelayMs > 0)
                                        await Task.Delay(retryDelayMs, wToken).ConfigureAwait(false);
                                }
                                if (!chunkOk && fatalErr != null)
                                    break;
                            }
                        }
                    }, wToken);
                }

                Task allWorkers = Task.WhenAll(workerTasks);
                while (!allWorkers.IsCompleted)
                {
                    token.ThrowIfCancellationRequested();
                    await Task.Delay(300, token).ConfigureAwait(false);
                    long nowMs = sw.ElapsedMilliseconds;
                    long curBytes = Math.Min(total, Math.Max(0L, Interlocked.Read(ref downloaded)));
                    double dt = Math.Max(0.1, (nowMs - lastMs) / 1000.0);
                    double instMbps = (curBytes - lastBytes) / (1024.0 * 1024.0) / dt;
                    if (curBytes > lastBytes || dt > 1.0)
                    {
                        emaMbps = emaMbps <= 0.01 ? instMbps : (0.35 * instMbps + 0.65 * emaMbps);
                        lastBytes = curBytes;
                        lastMs = nowMs;
                    }

                    int pct = Math.Min(65, Math.Max(1, (int)(65.0 * curBytes / Math.Max(1L, total))));
                    double dlMb = curBytes / (1024.0 * 1024.0);
                    double totMb = total / (1024.0 * 1024.0);
                    string eta = emaMbps > 0.05
                        ? string.Format(" • ~{0}s left", (int)Math.Ceiling(Math.Max(0.0, totMb - dlMb) / emaMbps))
                        : "";
                    SetProgress(pct, string.Format("Downloading ({0}x)... {1:F1} / {2:F1} MB ({3:F1} MB/s){4}",
                        workers, dlMb, totMb, Math.Max(0.0, emaMbps), eta));
                }

                try { await allWorkers.ConfigureAwait(false); }
                catch
                {
                    lock (mapLock)
                    {
                        try { File.WriteAllBytes(mapPath, bitmap); } catch { }
                    }
                    throw;
                }
            }

            lock (mapLock)
            {
                try { File.WriteAllBytes(mapPath, bitmap); } catch { }
            }

            if (fatalErr != null)
                throw new IOException("Parallel download error: " + fatalErr.Message, fatalErr);

            for (int i = 0; i < numChunks; i++)
            {
                if (bitmap[i] != 1)
                    return false;
            }
            return true;
        }

        private static async Task<string> RefreshRedirectUrlAsync(string downloadUrl, CancellationToken token)
        {
            bool bypassProxy = ShouldBypassProxy(downloadUrl);
            using (var h = new HttpClientHandler { AllowAutoRedirect = true, AutomaticDecompression = DecompressionMethods.None, UseProxy = !bypassProxy })
            using (var c = new HttpClient(h))
            {
                c.Timeout = TimeSpan.FromSeconds(25);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.2");
                using (var req = new HttpRequestMessage(HttpMethod.Get, downloadUrl))
                {
                    req.Headers.Range = new RangeHeaderValue(0, 0);
                    using (var resp = await c.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                    {
                        resp.EnsureSuccessStatusCode();
                        if (resp.RequestMessage != null && resp.RequestMessage.RequestUri != null)
                            return resp.RequestMessage.RequestUri.AbsoluteUri;
                    }
                }
            }
            return downloadUrl;
        }

        private async Task DownloadSingleStreamAsync(ReleaseManifest rel, string partPath, CancellationToken token)
        {
            const int maxAttempts = 6;
            Exception lastEx = null;
            bool bypassProxy = ShouldBypassProxy(rel.DownloadUrl);

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    long existing = File.Exists(partPath) ? new FileInfo(partPath).Length : 0L;
                    if (existing > rel.ExpectedSize && rel.ExpectedSize > 0)
                    {
                        File.Delete(partPath);
                        existing = 0L;
                    }
                    if (existing == rel.ExpectedSize && rel.ExpectedSize > 0)
                        return;

                    var handler = new HttpClientHandler
                    {
                        AllowAutoRedirect = true,
                        AutomaticDecompression = DecompressionMethods.None,
                        UseProxy = !bypassProxy
                    };
                    using (var client = new HttpClient(handler))
                    {
                        client.Timeout = Timeout.InfiniteTimeSpan;
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.2");

                        var req = new HttpRequestMessage(HttpMethod.Get, rel.DownloadUrl);
                        if (existing > 0)
                            req.Headers.Range = new RangeHeaderValue(existing, null);

                        SetProgress((int)(65.0 * existing / Math.Max(1L, rel.ExpectedSize)),
                            existing > 0
                                ? string.Format("Resuming download from {0:F1} MB...", existing / (1024.0 * 1024.0))
                                : "Connecting to GitHub release server...");

                        using (var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                        {
                            if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && existing == rel.ExpectedSize)
                                return;
                            resp.EnsureSuccessStatusCode();

                            bool append = resp.StatusCode == HttpStatusCode.PartialContent && existing > 0;
                            if (!append) existing = 0L;

                            long total = rel.ExpectedSize;
                            if (resp.Content.Headers.ContentLength.HasValue)
                            {
                                total = append
                                    ? existing + resp.Content.Headers.ContentLength.Value
                                    : resp.Content.Headers.ContentLength.Value;
                            }

                            long downloaded = existing;
                            long lastSampleBytes = downloaded;
                            long lastSampleMs = 0;
                            double emaMbps = 0;

                            await Task.Run(async () =>
                            {
                                var sw = Stopwatch.StartNew();
                                using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                using (var fs = new FileStream(partPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 524288, false))
                                {
                                    byte[] buf = new byte[262144];
                                    while (true)
                                    {
                                        token.ThrowIfCancellationRequested();
                                        int n = await netStream.ReadAsync(buf, 0, buf.Length, token).ConfigureAwait(false);
                                        if (n <= 0) break;
                                        fs.Write(buf, 0, n);
                                        downloaded += n;

                                        long nowMs = sw.ElapsedMilliseconds;
                                        if (nowMs - lastSampleMs >= 350 || downloaded == total)
                                        {
                                            double dt = Math.Max(0.1, (nowMs - lastSampleMs) / 1000.0);
                                            double inst = (downloaded - lastSampleBytes) / (1024.0 * 1024.0) / dt;
                                            emaMbps = emaMbps <= 0.01 ? inst : (0.35 * inst + 0.65 * emaMbps);
                                            lastSampleMs = nowMs;
                                            lastSampleBytes = downloaded;

                                            int pct = Math.Min(65, Math.Max(1, (int)(65.0 * downloaded / Math.Max(1L, total))));
                                            double dlMb = downloaded / (1024.0 * 1024.0);
                                            double totMb = total / (1024.0 * 1024.0);
                                            string eta = emaMbps > 0.05
                                                ? string.Format(" • ~{0}s left", (int)Math.Ceiling(Math.Max(0.0, totMb - dlMb) / emaMbps))
                                                : "";
                                            SetProgress(pct, string.Format("Downloading... {0:F1} / {1:F1} MB ({2:F1} MB/s){3}", dlMb, totMb, emaMbps, eta));
                                        }
                                    }
                                    fs.Flush();
                                }
                            }, token).ConfigureAwait(false);

                            if (downloaded >= total && total > 0)
                                return;
                            throw new IOException(string.Format("Download ended early ({0} / {1} bytes).", downloaded, total));
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastEx = ex;
                }
                if (attempt < maxAttempts)
                {
                    SetProgress(progressBar.Value, string.Format("Connection interrupted, retrying ({0}/{1})...", attempt, maxAttempts));
                    await Task.Delay(attempt * 1500, token).ConfigureAwait(false);
                }
            }

            throw new Exception("Download failed after multiple attempts: " + (lastEx != null ? lastEx.Message : "Unknown network error"));
        }
    }

    internal static class InstallEngine
    {
        private const int PF_XMMI64_INSTRUCTIONS_AVAILABLE = 10;
        private const int PF_SSSE3_INSTRUCTIONS_AVAILABLE = 36;
        private const int PF_SSE4_1_INSTRUCTIONS_AVAILABLE = 37;
        private const uint MOVEFILE_DELAY_UNTIL_REBOOT = 0x00000004;

        [DllImport("kernel32.dll")]
        private static extern bool IsProcessorFeaturePresent(int processorFeature);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileExW(string lpExistingFileName, string lpNewFileName, uint dwFlags);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        [DllImport("WinHvPlatform.dll")]
        private static extern int WHvGetCapability(int capabilityCode, out int capabilityBuffer, int capabilityBufferSizeInBytes, out int writtenSizeInBytes);

        [StructLayout(LayoutKind.Sequential)]
        private struct SERVICE_STATUS
        {
            public uint dwServiceType;
            public uint dwCurrentState;
            public uint dwControlsAccepted;
            public uint dwWin32ExitCode;
            public uint dwServiceSpecificExitCode;
            public uint dwCheckPoint;
            public uint dwWaitHint;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenSCManagerW(string lpMachineName, string lpDatabaseName, uint dwDesiredAccess);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenServiceW(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateServiceW(
            IntPtr hSCManager, string lpServiceName, string lpDisplayName,
            uint dwDesiredAccess, uint dwServiceType, uint dwStartType, uint dwErrorControl,
            string lpBinaryPathName, string lpLoadOrderGroup, IntPtr lpdwTagId,
            string lpDependencies, string lpServiceStartName, string lpPassword);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool ChangeServiceConfigW(
            IntPtr hService, uint dwServiceType, uint dwStartType, uint dwErrorControl,
            string lpBinaryPathName, string lpLoadOrderGroup, IntPtr lpdwTagId,
            string lpDependencies, string lpServiceStartName, string lpPassword, string lpDisplayName);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool StartServiceW(IntPtr hService, uint dwNumServiceArgs, IntPtr lpServiceArgVectors);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool ControlService(IntPtr hService, uint dwControl, out SERVICE_STATUS lpServiceStatus);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool QueryServiceStatus(IntPtr hService, out SERVICE_STATUS lpServiceStatus);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CloseServiceHandle(IntPtr hSCObject);

        public static string NormalizeDirPath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string p = raw.Trim();
            if (p.Length == 2 && p[1] == ':') return p + "\\";
            if (p.Length == 3 && p[1] == ':' && p[2] == '\\') return p;
            return p.TrimEnd('\\');
        }

        private static void ExtractEmbeddedResource(string name, string outPath)
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            {
                if (s == null)
                    throw new InvalidOperationException("Missing embedded installer resource: " + name);
                using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
                {
                    s.CopyTo(fs);
                }
            }
        }

        private static string ExtractArchiveFromBundledExe(string exePath, string outArchivePath)
        {
            using (var src = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (src.Length < 24) throw new InvalidDataException("Downloaded package is too small.");
                src.Seek(-24, SeekOrigin.End);
                byte[] footer = new byte[24];
                int r = 0;
                while (r < 24)
                {
                    int n = src.Read(footer, r, 24 - r);
                    if (n <= 0) throw new EndOfStreamException("Unexpected end of package.");
                    r += n;
                }
                string magic = Encoding.ASCII.GetString(footer, 0, 8);
                long offset = BitConverter.ToInt64(footer, 8);
                long size = BitConverter.ToInt64(footer, 16);
                if (magic != "ELENX7Z1" || offset <= 0 || size <= 0 || offset + size + 24 != src.Length)
                    throw new InvalidDataException("Invalid ELENX7Z1 package footer.");

                src.Seek(offset, SeekOrigin.Begin);
                using (var dst = new FileStream(outArchivePath, FileMode.Create, FileAccess.Write))
                {
                    byte[] buf = new byte[4 * 1024 * 1024];
                    long rem = size;
                    while (rem > 0)
                    {
                        int toRead = (int)Math.Min(buf.Length, rem);
                        int got = src.Read(buf, 0, toRead);
                        if (got <= 0) break;
                        dst.Write(buf, 0, got);
                        rem -= got;
                    }
                }
            }
            return outArchivePath;
        }

        public static void RunInstallFromDownloadedPackage(
            string downloadedPath,
            bool isDirect7z,
            string tempDir,
            string installDir,
            string dataDir,
            bool createShortcut,
            string selfExePath,
            Action<int, string> reportProgress)
        {
            reportProgress(67, "Preparing installer extraction engine...");
            StopEmulatorProcesses();
            StopServiceIfExists("BlueStacksDrv_nxt", null);

            string sevenZr = Path.Combine(tempDir, "7zr.exe");
            ExtractEmbeddedResource("7zr.exe", sevenZr);

            string archivePath = downloadedPath;
            if (!isDirect7z)
            {
                reportProgress(68, "Unpacking offline archive...");
                archivePath = Path.Combine(tempDir, "payload.7z");
                ExtractArchiveFromBundledExe(downloadedPath, archivePath);
                try { File.Delete(downloadedPath); } catch { }
            }

            string stageExtract = Path.Combine(tempDir, "extracted");
            Directory.CreateDirectory(stageExtract);
            reportProgress(69, "Extracting Elenx engine & Pie64 image (please wait)...");

            var psi = new ProcessStartInfo(sevenZr, string.Format("x \"{0}\" -o\"{1}\" -y -bsp1", archivePath, stageExtract))
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = tempDir
            };

            string sevenErr = "";
            using (var proc = Process.Start(psi))
            {
                if (proc == null)
                    throw new InvalidOperationException("Could not start embedded 7zr extraction engine.");

                var errTask = Task.Run(() => proc.StandardError.ReadToEnd());
                string line;
                while ((line = proc.StandardOutput.ReadLine()) != null)
                {
                    Match m = Regex.Match(line, @"(\d+)%");
                    int p;
                    if (m.Success && int.TryParse(m.Groups[1].Value, out p))
                    {
                        reportProgress(69 + (int)(p * 0.19), string.Format("Extracting Elenx files... ({0}%)", p));
                    }
                }
                proc.WaitForExit();
                sevenErr = errTask.GetAwaiter().GetResult();
                if (proc.ExitCode != 0)
                    throw new InvalidOperationException("7zr extraction failed (exit " + proc.ExitCode + "): " + sevenErr);
            }

            // Free compressed archive space immediately before moving/copying files
            try { if (File.Exists(archivePath)) File.Delete(archivePath); } catch { }

            reportProgress(89, "Installing Elenx program and Pie64 engine files...");
            string pfSrc = Path.Combine(stageExtract, "ProgramFiles");
            string pdSrc = Path.Combine(stageExtract, "ProgramData");
            if (!Directory.Exists(pfSrc) || !Directory.Exists(pdSrc))
                throw new DirectoryNotFoundException("Extracted archive is missing ProgramFiles or ProgramData folders.");

            Directory.CreateDirectory(installDir);
            Directory.CreateDirectory(dataDir);
            MoveOrCopyDirectory(pfSrc, installDir);
            MoveOrCopyDirectory(pdSrc, dataDir);

            string logDirInit = Path.Combine(dataDir, "Logs");
            Directory.CreateDirectory(logDirInit);
            string setupLogPath = Path.Combine(logDirInit, "ElenxSetup.log");
            Action<string> Log = (string ln) =>
            {
                try { File.AppendAllText(setupLogPath, string.Format("[{0:yyyy-MM-dd HH:mm:ss}] {1}{2}", DateTime.Now, ln, Environment.NewLine), Encoding.UTF8); } catch { }
            };
            Log(string.Format("Elenx Online Installer 5.22.125.1001 P64 in-process setup start installDir={0} dataDir={1}", installDir, dataDir));

            RunExe("icacls.exe", string.Format("\"{0}\" /grant *S-1-1-0:(OI)(CI)F /T /Q", dataDir), true, Log, null);

            string pfRoot = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\');
            if (installDir.StartsWith(pfRoot, StringComparison.OrdinalIgnoreCase))
                RunExe("icacls.exe", string.Format("\"{0}\" /reset /T /Q", installDir), true, Log, null);
            else
                RunExe("icacls.exe", string.Format("\"{0}\" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX /T /Q", installDir), true, Log, null);

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string appCache in new[] { "HD-Player", "HD-MultiInstanceManager" })
            {
                string qmlCache = Path.Combine(localAppData, appCache, "cache", "qmlcache");
                try { if (Directory.Exists(qmlCache)) Directory.Delete(qmlCache, true); } catch { }
            }

            string engineDir = Path.Combine(dataDir, "Engine");
            string pieDir = Path.Combine(engineDir, "Pie64");
            string userDataDir = Path.Combine(engineDir, "UserData");
            Directory.CreateDirectory(Path.Combine(userDataDir, "SharedFolder"));
            Directory.CreateDirectory(Path.Combine(userDataDir, "InputMapper", "UserFiles"));
            Directory.CreateDirectory(Path.Combine(userDataDir, "InputMapper", "UserScripts"));

            string dataVhdx = Path.Combine(pieDir, "Data.vhdx");
            string dataOrig = Path.Combine(pieDir, "Data_orig.vhdx");
            if (!File.Exists(dataVhdx) && File.Exists(dataOrig))
                File.Copy(dataOrig, dataVhdx, false);

            reportProgress(92, "Probing GPU/CPU capabilities...");
            bool sse4Supported, ssse3Supported, vulkanSupported;
            DetectCpuCapabilities(installDir, Log, out sse4Supported, out ssse3Supported);
            string selectedRenderer = DetectBestRenderer(installDir, Log, out vulkanSupported);

            long hostRamMb = GetTotalPhysicalMemoryMb();
            int hostThreads = Math.Max(1, Environment.ProcessorCount);
            int vmRamMb = hostRamMb <= 3500 ? 1536 : (hostRamMb <= 4600 ? 2048 : (hostRamMb <= 8600 ? 3072 : 4096));
            int vmCpus = Math.Max(1, Math.Min(4, hostThreads <= 2 ? hostThreads : (hostThreads <= 4 ? 3 : 4)));
            int fbW = 1280;
            int fbH = 720;

            string userGuid = Guid.NewGuid().ToString();
            string installId = Guid.NewGuid().ToString();
            string androidId = Guid.NewGuid().ToString("N").Substring(0, 16);
            string vmUuid = Guid.NewGuid().ToString();
            var utf8NoBom = new UTF8Encoding(false);

            string confPath = Path.Combine(dataDir, "bluestacks.conf");
            string conf = File.ReadAllText(confPath, Encoding.UTF8);
            Action<string, string> SetConf = (string key, string val) =>
            {
                string pat = string.Format("^{0}=\"[^\"]*\"", Regex.Escape(key));
                if (Regex.IsMatch(conf, pat, RegexOptions.Multiline))
                    conf = Regex.Replace(conf, pat, string.Format("{0}=\"{1}\"", key, val), RegexOptions.Multiline);
                else
                    conf = conf.TrimEnd('\r', '\n') + string.Format("\n{0}=\"{1}\"\n", key, val);
            };
            SetConf("bst.guid", userGuid);
            SetConf("bst.machine_id", userGuid);
            SetConf("bst.version_machine_id", Guid.NewGuid().ToString());
            SetConf("bst.launcher_guid", Guid.NewGuid().ToString());
            SetConf("bst.install_id", installId);
            SetConf("bst.install_date", DateTime.Now.ToString("MM/dd/yyyy"));
            SetConf("bst.system_ram", hostRamMb.ToString());
            SetConf("bst.mem_pcr_enabled", hostRamMb <= 4600 ? "1" : "0");
            SetConf("bst.mem_pcr_pclimit", hostRamMb <= 4600 ? "65" : "80");
            SetConf("bst.mem_swap_enabled", "1");
            SetConf("bst.prefer_dedicated_gpu", "1");
            SetConf("bst.enable_gamepad_detection", "0");
            SetConf("bst.feature.creator_studio", "0");
            SetConf("bst.feature.live_stream", "0");
            SetConf("bst.feature.quicklaunch", "0");
            SetConf("bst.feature.show_cloud_instance", "0");
            SetConf("bst.launch_store_on_boot", "0");
            SetConf("bst.usage_stats_interval", "0");
            SetConf("bst.qt_renderer", "Auto");
            SetConf("bst.raw_incompatible_cpu", "0");
            SetConf("bst.microphone_device", "");
            SetConf("bst.status.hypervisor", "");
            SetConf("bst.status.raw_mode", "0");
            SetConf("bst.status.sse4_available", sse4Supported ? "1" : "0");
            SetConf("bst.status.ssse3_available", ssse3Supported ? "1" : "0");
            SetConf("bst.instance.Pie64.cpus", vmCpus.ToString());
            SetConf("bst.instance.Pie64.ram", vmRamMb.ToString());
            SetConf("bst.instance.Pie64.fb_width", fbW.ToString());
            SetConf("bst.instance.Pie64.fb_height", fbH.ToString());
            SetConf("bst.instance.Pie64.dpi", "240");
            SetConf("bst.instance.Pie64.max_fps", "400");
            SetConf("bst.instance.Pie64.enable_high_fps", "1");
            SetConf("bst.instance.Pie64.enable_vsync", "0");
            SetConf("bst.instance.Pie64.graphics_renderer", selectedRenderer);
            SetConf("bst.instance.Pie64.astc_decoding_mode", "software");
            SetConf("bst.instance.Pie64.vulkan_supported", vulkanSupported ? "1" : "0");
            SetConf("bst.instance.Pie64.boot_duration", "-1");
            SetConf("bst.instance.Pie64.camera_backend", "qt");
            SetConf("bst.instance.Pie64.camera_device", "Windows default");
            SetConf("bst.instance.Pie64.gl_win_screen", "");
            SetConf("bst.instance.Pie64.gl_win_x", "0");
            SetConf("bst.instance.Pie64.gl_win_y", "0");
            SetConf("bst.instance.Pie64.gl_win_height", "-1");
            SetConf("bst.instance.Pie64.android_google_ad_id", Guid.NewGuid().ToString());
            SetConf("bst.instance.Pie64.android_id", androidId);
            File.WriteAllText(confPath, conf, utf8NoBom);
            Log(string.Format("Configured bluestacks.conf: ram={0} cpus={1} renderer={2} vulkan={3} sse4={4} ssse3={5}",
                vmRamMb, vmCpus, selectedRenderer, vulkanSupported, sse4Supported, ssse3Supported));

            reportProgress(94, "Configuring registry and hypervisor driver...");
            string vmmgr = Path.Combine(installDir, "BstkVMMgr.exe");
            string bstkOut = Path.Combine(pieDir, "Pie64.bstk");

            BackupExistingBlueStacksIfNeeded(installDir, Log);
            WriteRegistryAndFileAssocs(installDir, dataDir, userGuid, selfExePath, Log);
            InstallHypervisorDriver(installDir, Log);
            ConfigureHyperVPermissions(installDir, Log);

            reportProgress(96, "Registering Elenx COM services and Pie64 VM...");
            RegisterComComponents(installDir, Log);

            string fastbootUuid = SetHddUuid(vmmgr, Path.Combine(pieDir, "fastboot.vdi"), Log) ?? "20131fc8-e33c-43ec-bb32-24b184a349f7";
            string rootUuid = SetHddUuid(vmmgr, Path.Combine(pieDir, "Root.vhd"), Log) ?? "8e0166f0-8566-4448-a32b-b7142ff58539";
            string dataUuid = SetHddUuid(vmmgr, dataVhdx, Log) ?? "52439b89-88eb-4dfa-92c0-1f7bdc85fc0f";
            if (File.Exists(dataOrig)) SetHddUuid(vmmgr, dataOrig, Log);

            string bstkIn = Path.Combine(pieDir, "Android.bstk.in");
            string bstkXml = File.ReadAllText(bstkIn, Encoding.UTF8)
                .Replace("{4e276be3-7cd1-41c4-9ae6-979f164c42ba}", "{" + vmUuid + "}")
                .Replace("{20131fc8-e33c-43ec-bb32-24b184a349f7}", "{" + fastbootUuid + "}")
                .Replace("{8e0166f0-8566-4448-a32b-b7142ff58539}", "{" + rootUuid + "}")
                .Replace("{52439b89-88eb-4dfa-92c0-1f7bdc85fc0f}", "{" + dataUuid + "}")
                .Replace("<CPU count=\"2\"", string.Format("<CPU count=\"{0}\"", vmCpus))
                .Replace("@@HD_VDES_SERVICE_DLL_PATH@@", Path.Combine(installDir, "HD-Vdes-Service.dll"))
                .Replace("@@BST_VM_MEMORY_SIZE@@", vmRamMb.ToString());
            File.WriteAllText(bstkOut, bstkXml, utf8NoBom);
            File.WriteAllText(bstkOut + "-prev", bstkXml, utf8NoBom);

            string mgrDir = Path.Combine(engineDir, "Manager");
            Directory.CreateDirectory(mgrDir);
            string globalIn = Path.Combine(mgrDir, "BstkGlobal.xml.in");
            string globalOut = Path.Combine(mgrDir, "BstkGlobal.xml");
            string globalXml = File.ReadAllText(globalIn, Encoding.UTF8)
                .Replace("<MachineRegistry>", string.Format("<MachineRegistry>\n      <MachineEntry uuid=\"{{{0}}}\" src=\"{1}\"/>", vmUuid, bstkOut));
            File.WriteAllText(globalOut, globalXml, utf8NoBom);

            VerifyVmRegistrationAndFinalize(installDir, dataDir, vmmgr, Log);

            if (createShortcut)
            {
                reportProgress(98, "Creating Desktop & Start Menu shortcuts...");
                CreateShortcuts(installDir);
            }
            Log("Elenx installation finished cleanly.");
        }

        private static string SetHddUuid(string vmmgr, string diskPath, Action<string> log)
        {
            if (!File.Exists(diskPath)) return null;
            int code;
            string outStr;
            RunExeWithOutput(vmmgr, string.Format("internalcommands sethduuid \"{0}\"", diskPath), Path.GetDirectoryName(vmmgr), log, out code, out outStr);
            Match m = Regex.Match(outStr, @"([0-9a-fA-F-]{36})");
            return m.Success ? m.Groups[1].Value : null;
        }

        private static void DetectCpuCapabilities(string installDir, Action<string> log, out bool sse4, out bool ssse3)
        {
            sse4 = false;
            ssse3 = false;
            try
            {
                sse4 = IsProcessorFeaturePresent(PF_SSE4_1_INSTRUCTIONS_AVAILABLE);
                ssse3 = IsProcessorFeaturePresent(PF_SSSE3_INSTRUCTIONS_AVAILABLE) || IsProcessorFeaturePresent(PF_XMMI64_INSTRUCTIONS_AVAILABLE);
            }
            catch { }
            string exe = Path.Combine(installDir, "HD-CheckCpu.exe");
            if (File.Exists(exe))
            {
                int e4, e3;
                string o4, o3;
                RunExeWithOutput(exe, "--cmd checkSSE4", installDir, log, out e4, out o4);
                RunExeWithOutput(exe, "--cmd checkSSE3", installDir, log, out e3, out o3);
                if (e4 == 1) sse4 = true;
                if (e3 == 1 || sse4) ssse3 = true;
            }
            if (log != null) log(string.Format("CPU check: SSE4={0} SSSE3={1}", sse4, ssse3));
        }

        private static string DetectBestRenderer(string installDir, Action<string> log, out bool vulkanSupported)
        {
            vulkanSupported = false;
            string glCheck = Path.Combine(installDir, "HD-GLCheck.exe");
            if (!File.Exists(glCheck)) return "gl";
            int code;
            string output;
            RunExeWithOutput(glCheck, "1 2", installDir, log, out code, out output);
            if (!string.IsNullOrEmpty(output) && output.IndexOf("got a vulkan device UUID", StringComparison.OrdinalIgnoreCase) >= 0)
                vulkanSupported = true;
            if (code == 0) return "gl";
            RunExeWithOutput(glCheck, "4 2", installDir, log, out code, out output);
            if (code == 0) return "dx";
            RunExeWithOutput(glCheck, "2 2", installDir, log, out code, out output);
            return code == 0 ? "dx" : "gl";
        }

        private static long GetTotalPhysicalMemoryMb()
        {
            try
            {
                var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX)) };
                if (GlobalMemoryStatusEx(ref mem))
                    return (long)(mem.ullTotalPhys / (1024UL * 1024UL));
            }
            catch { }
            return 8192;
        }

        private static bool IsHyperVPresent()
        {
            try
            {
                int present, written;
                if (WHvGetCapability(0, out present, sizeof(int), out written) == 0 && present != 0)
                    return true;
            }
            catch { }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\hvboot"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("Start");
                        if (v is int && (int)v == 0) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private static void BackupExistingBlueStacksIfNeeded(string targetInstallDir, Action<string> log)
        {
            try
            {
                using (var existing = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt"))
                {
                    if (existing == null) return;
                    object vInst = existing.GetValue("InstallDir");
                    string origInstall = vInst != null ? vInst.ToString().TrimEnd('\\') : null;
                    string targetNorm = targetInstallDir.TrimEnd('\\');
                    if (string.IsNullOrEmpty(origInstall) || string.Equals(origInstall, targetNorm, StringComparison.OrdinalIgnoreCase))
                        return;
                    if (!File.Exists(Path.Combine(origInstall, "HD-Player.exe")) ||
                        File.Exists(Path.Combine(origInstall, "ElenxUninstaller.exe")))
                        return;

                    using (var bak = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\ElenxBackup\BlueStacks_nxt"))
                    {
                        Func<string, string> gv = (string name) =>
                        {
                            object o = existing.GetValue(name);
                            return o != null ? o.ToString() : "";
                        };
                        bak.SetValue("InstallDir", gv("InstallDir"));
                        bak.SetValue("DataDir", gv("DataDir"));
                        bak.SetValue("LogDir", gv("LogDir"));
                        bak.SetValue("UserDefinedDir", gv("UserDefinedDir"));
                        bak.SetValue("USER_GUID", gv("USER_GUID"));
                        string ver = gv("Version");
                        bak.SetValue("Version", string.IsNullOrEmpty(ver) ? "5.22.125.1001" : ver);
                        bak.SetValue("CampaignJson", gv("CampaignJson"));
                        object iuObj = existing.GetValue("IsUpgrade");
                        bak.SetValue("IsUpgrade", iuObj is int ? (int)iuObj : 0, RegistryValueKind.DWord);
                        string apkProg = "";
                        using (var ak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\.apk"))
                        {
                            object av = ak != null ? ak.GetValue("") : null;
                            if (av != null) apkProg = av.ToString();
                        }
                        bak.SetValue("ApkProgId", apkProg);
                    }
                    if (log != null) log("Backed up existing BlueStacks_nxt registration (" + origInstall + ") -> HKLM\\SOFTWARE\\ElenxBackup");
                }
            }
            catch (Exception ex)
            {
                if (log != null) log("BackupExistingBlueStacksIfNeeded warning: " + ex.Message);
            }
        }

        private static void WriteRegistryAndFileAssocs(string installDir, string dataDir, string userGuid, string selfExePath, Action<string> log)
        {
            string logDir = Path.Combine(dataDir, "Logs") + "\\";
            string engineDir = Path.Combine(dataDir, "Engine") + "\\";
            Directory.CreateDirectory(logDir);

            using (var k = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\BlueStacks_nxt"))
            {
                k.SetValue("InstallDir", installDir + "\\");
                k.SetValue("DataDir", engineDir);
                k.SetValue("LogDir", logDir);
                k.SetValue("UserDefinedDir", dataDir);
                k.SetValue("USER_GUID", userGuid);
                k.SetValue("IsUpgrade", 0, RegistryValueKind.DWord);
                k.SetValue("Version", "5.22.125.1001");
                k.SetValue("CampaignJson", "");
            }

            string exeSelf = Path.Combine(installDir, "ElenxUninstaller.exe");
            CopyUninstallerSafely(selfExePath, exeSelf, log);

            using (var uk = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Elenx"))
            {
                uk.SetValue("DisplayName", "Elenx App Player");
                uk.SetValue("DisplayVersion", "5.22.125.1001");
                uk.SetValue("Publisher", "Elenx");
                uk.SetValue("InstallLocation", installDir);
                uk.SetValue("DisplayIcon", Path.Combine(installDir, "ProductLogo.ico"));
                uk.SetValue("UninstallString", string.Format("\"{0}\" --uninstall", exeSelf));
                uk.SetValue("NoModify", 1, RegistryValueKind.DWord);
                uk.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }

            using (var ak = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\.apk"))
                ak.SetValue("", "Elenx.Apk");
            using (var ek = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\Elenx.Apk"))
            {
                ek.SetValue("", "Elenx Android Package");
                using (var di = ek.CreateSubKey("DefaultIcon"))
                    di.SetValue("", Path.Combine(installDir, "ProductLogo.ico"));
                using (var cmd = ek.CreateSubKey(@"shell\open\command"))
                    cmd.SetValue("", string.Format("\"{0}\" --instance Pie64 --cmd installApk --filepath \"%1\"", Path.Combine(installDir, "HD-Player.exe")));
            }
            using (var fk = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\elenx-framegen"))
            {
                fk.SetValue("", "URL:Elenx FrameGen Protocol");
                fk.SetValue("URL Protocol", "");
                using (var di = fk.CreateSubKey("DefaultIcon"))
                    di.SetValue("", Path.Combine(installDir, "ProductLogo.ico"));
                using (var cmd = fk.CreateSubKey(@"shell\open\command"))
                    cmd.SetValue("", string.Format("\"{0}\" \"%1\"", Path.Combine(installDir, "ElenxFrameGen.exe")));
            }

            RunExe("netsh.exe", "advfirewall firewall delete rule name=\"Elenx App Player\"", true, log, null);
            RunExe("netsh.exe", string.Format("advfirewall firewall add rule name=\"Elenx App Player\" dir=in action=allow program=\"{0}\" enable=yes", Path.Combine(installDir, "HD-Player.exe")), true, log, null);
            RunExe("netsh.exe", "advfirewall firewall delete rule name=\"ElenxWeb\"", true, log, null);
            RunExe("netsh.exe", string.Format("advfirewall firewall add rule name=\"ElenxWeb\" dir=in action=allow program=\"{0}\" enable=yes", Path.Combine(installDir, "BlueStacksAppplayerWeb.exe")), true, log, null);
            string forceGpu = Path.Combine(installDir, "HD-ForceGPU.exe");
            if (File.Exists(forceGpu)) RunExe(forceGpu, string.Format("1 \"{0}\"", installDir), true, log, installDir);

            try
            {
                using (var perfKey = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HD-Player.exe\PerfOptions", true))
                {
                    if (perfKey != null) perfKey.SetValue("CpuPriorityClass", 6, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        private static void CopyUninstallerSafely(string srcExe, string dstExe, Action<string> log)
        {
            if (string.IsNullOrEmpty(srcExe) || !File.Exists(srcExe)) return;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    File.Copy(srcExe, dstExe, true);
                    return;
                }
                catch (Exception ex)
                {
                    if (File.Exists(dstExe))
                    {
                        try
                        {
                            string old = dstExe + ".old";
                            if (File.Exists(old)) File.Delete(old);
                            File.Move(dstExe, old);
                            MoveFileExW(old, null, MOVEFILE_DELAY_UNTIL_REBOOT);
                            File.Copy(srcExe, dstExe, true);
                            return;
                        }
                        catch { }
                    }
                    if (attempt == 2 && log != null) log("Warning writing ElenxUninstaller.exe: " + ex.Message);
                    Thread.Sleep(250);
                }
            }
        }

        public static void ConfigureHyperVPermissions(string installDir, Action<string> log)
        {
            if (!IsHyperVPresent()) return;
            string hvutl = Path.Combine(installDir, "HD-Hvutl.exe");
            if (!File.Exists(hvutl)) return;
            WindowsIdentity id = WindowsIdentity.GetCurrent();
            string curSid = (id != null && id.User != null) ? id.User.Value : null;
            if (!string.IsNullOrEmpty(curSid))
                RunExe(hvutl, string.Format("--cmd addToHyperVAdmin --sid {0}", curSid), true, log, installDir);
        }

        public static void InstallHypervisorDriver(string installDir, Action<string> log, string driverDisplayName = "Elenx Hypervisor")
        {
            const uint SC_MANAGER_ALL_ACCESS = 0xF003F;
            const uint SERVICE_ALL_ACCESS = 0xF01FF;
            const uint SERVICE_KERNEL_DRIVER = 1;
            const uint SERVICE_AUTO_START = 2;
            const uint SERVICE_ERROR_NORMAL = 1;
            const uint SERVICE_CONTROL_STOP = 1;
            const uint SERVICE_STOPPED = 1;
            const uint SERVICE_RUNNING = 4;

            string sysFile = Path.Combine(installDir, "BstkDrv_nxt.sys");
            if (!File.Exists(sysFile))
                throw new FileNotFoundException("Hypervisor driver file is missing.", sysFile);
            string ntImagePath = "\\??\\" + sysFile;
            bool hyperVOn = IsHyperVPresent();

            IntPtr scm = OpenSCManagerW(null, null, SC_MANAGER_ALL_ACCESS);
            if (scm == IntPtr.Zero)
                throw new InvalidOperationException("OpenSCManager failed (Win32 error " + Marshal.GetLastWin32Error() + ").");

            IntPtr svc = IntPtr.Zero;
            try
            {
                svc = OpenServiceW(scm, "BlueStacksDrv_nxt", SERVICE_ALL_ACCESS);
                if (svc != IntPtr.Zero)
                {
                    SERVICE_STATUS st;
                    if (QueryServiceStatus(svc, out st) && st.dwCurrentState != SERVICE_STOPPED)
                    {
                        ControlService(svc, SERVICE_CONTROL_STOP, out st);
                        for (int i = 0; i < 30; i++)
                        {
                            if (QueryServiceStatus(svc, out st) && st.dwCurrentState == SERVICE_STOPPED) break;
                            Thread.Sleep(300);
                        }
                    }
                    if (!ChangeServiceConfigW(svc, SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                        ntImagePath, null, IntPtr.Zero, null, null, null, driverDisplayName))
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (log != null) log("ChangeServiceConfigW failed err=" + err);
                        if (err == 1072)
                        {
                            // Wait briefly in case a prior handle was closing, otherwise inform cleanly
                            Thread.Sleep(2500);
                            if (!ChangeServiceConfigW(svc, SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                                ntImagePath, null, IntPtr.Zero, null, null, null, driverDisplayName))
                            {
                                if (hyperVOn) { if (log != null) log("Skipping driver update under Hyper-V (err=1072)"); return; }
                                throw new InvalidOperationException("A previous hypervisor driver service is marked for deletion. Please restart Windows and run Elenx installer again.");
                            }
                        }
                        else if (hyperVOn)
                        {
                            if (log != null) log("Skipping driver config error under Hyper-V (err=" + err + ")");
                            return;
                        }
                        else
                        {
                            throw new InvalidOperationException("Failed to update BlueStacksDrv_nxt service config (Win32 error " + err + ").");
                        }
                    }
                    if (log != null) log("Updated BlueStacksDrv_nxt binPath=" + ntImagePath);
                }
                else
                {
                    svc = CreateServiceW(scm, "BlueStacksDrv_nxt", driverDisplayName, SERVICE_ALL_ACCESS,
                        SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                        ntImagePath, null, IntPtr.Zero, null, null, null);
                    if (svc == IntPtr.Zero)
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (log != null) log("CreateServiceW failed err=" + err);
                        if (err == 1072)
                        {
                            Thread.Sleep(2500);
                            svc = CreateServiceW(scm, "BlueStacksDrv_nxt", driverDisplayName, SERVICE_ALL_ACCESS,
                                SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                                ntImagePath, null, IntPtr.Zero, null, null, null);
                        }
                        if (svc == IntPtr.Zero)
                        {
                            if (hyperVOn) { if (log != null) log("Skipping CreateServiceW under Hyper-V (err=" + err + ")"); return; }
                            if (err == 1072)
                                throw new InvalidOperationException("A previous hypervisor driver service is marked for deletion. Please restart Windows and run Elenx installer again.");
                            throw new InvalidOperationException("Failed to create BlueStacksDrv_nxt kernel driver service (Win32 error " + err + ").");
                        }
                    }
                    if (log != null) log("Created BlueStacksDrv_nxt binPath=" + ntImagePath);
                }

                int sdExit;
                string sdOut;
                RunExeWithOutput("sc.exe",
                    "sdset BlueStacksDrv_nxt D:(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;IU)(A;;CCLCSWLOCRRC;;;SU)(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)",
                    installDir, log, out sdExit, out sdOut);
                if (sdExit != 0 && !hyperVOn)
                    throw new InvalidOperationException("Failed to apply security DACL to BlueStacksDrv_nxt: " + sdOut);

                if (!StartServiceW(svc, 0, IntPtr.Zero))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err != 1056) // ERROR_SERVICE_ALREADY_RUNNING
                    {
                        if (log != null) log(string.Format("StartServiceW BlueStacksDrv_nxt err={0} (hyperVOn={1})", err, hyperVOn));
                        if (!hyperVOn)
                        {
                            throw new InvalidOperationException(
                                string.Format("Hypervisor driver BstkDrv_nxt.sys could not start (Win32 error {0}). Disable Windows Core Isolation / Memory Integrity or conflicting virtualization blocks, then retry.", err));
                        }
                    }
                }
                SERVICE_STATUS finalSt;
                if (QueryServiceStatus(svc, out finalSt) && log != null)
                    log(string.Format("BlueStacksDrv_nxt state={0} (RUNNING={1})", finalSt.dwCurrentState, finalSt.dwCurrentState == SERVICE_RUNNING));
            }
            finally
            {
                if (svc != IntPtr.Zero) CloseServiceHandle(svc);
                CloseServiceHandle(scm);
            }
        }

        public static void RegisterComComponents(string installDir, Action<string> log)
        {
            string comReg = Path.Combine(installDir, "HD-ComRegistrar.exe");
            RunExe(comReg, "-unreg", true, log, installDir);
            RunExe(Path.Combine(installDir, "BstkSVC.exe"), "/ReregServer", false, log, installDir);
            RunExe("regsvr32.exe", string.Format("/s \"{0}\"", Path.Combine(installDir, "BstkC.dll")), false, log, installDir);
            RunExe("regsvr32.exe", string.Format("/s \"{0}\"", Path.Combine(installDir, "BstkProxyStub.dll")), true, log, installDir);
            RunExe(comReg, "-reg", false, log, installDir);

            string svcPath = null;
            string bstkCPath = null;
            using (var k1 = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\CLSID\{b584bac7-d01f-49cf-a766-eb4c90cd3134}\LocalServer32"))
                if (k1 != null) svcPath = k1.GetValue("") != null ? k1.GetValue("").ToString() : null;
            using (var k2 = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\CLSID\{fb47eee0-00a8-4471-8748-86ac04d3d34c}\InprocServer32"))
                if (k2 != null) bstkCPath = k2.GetValue("") != null ? k2.GetValue("").ToString() : null;

            if (log != null) log(string.Format("COM check: BstkSVC={0} BstkC={1}", svcPath ?? "<missing>", bstkCPath ?? "<missing>"));
            if (string.IsNullOrEmpty(svcPath) || svcPath.IndexOf(installDir, StringComparison.OrdinalIgnoreCase) < 0 ||
                string.IsNullOrEmpty(bstkCPath) || bstkCPath.IndexOf(installDir, StringComparison.OrdinalIgnoreCase) < 0)
            {
                throw new InvalidOperationException(string.Format("COM registration did not bind to '{0}' (BstkSVC={1}, BstkC={2}).", installDir, svcPath, bstkCPath));
            }
        }

        private static void VerifyVmRegistrationAndFinalize(string installDir, string dataDir, string vmmgr, Action<string> log)
        {
            int listExit = -1, infoExit = -1;
            string listOut = "", infoOut = "";
            for (int attempt = 0; attempt < 2; attempt++)
            {
                RunExeWithOutput(vmmgr, "list vms", installDir, log, out listExit, out listOut);
                RunExeWithOutput(vmmgr, "showvminfo Pie64", installDir, log, out infoExit, out infoOut);
                if (listExit == 0 && infoExit == 0 && listOut.IndexOf("Pie64", StringComparison.Ordinal) >= 0)
                    break;
                Thread.Sleep(800);
            }
            StopEmulatorProcesses();
            if (listExit != 0 || infoExit != 0 || listOut.IndexOf("Pie64", StringComparison.Ordinal) < 0)
                throw new InvalidOperationException(string.Format("Pie64 VM COM verification failed (listExit={0}, infoExit={1}): {2}", listExit, infoExit, infoOut));

            RunExe("icacls.exe", string.Format("\"{0}\" /grant *S-1-1-0:(OI)(CI)F /T /Q", dataDir), true, log, null);
        }

        private static void CreateShortcuts(string installDir)
        {
            string playerExe = Path.Combine(installDir, "HD-Player.exe");
            string mimExe = Path.Combine(installDir, "HD-MultiInstanceManager.exe");
            string playerIco = Path.Combine(installDir, "ProductLogo.ico");
            string mimIco = Path.Combine(installDir, "Assets", "BlueStacksMIM.ico");
            if (!File.Exists(mimIco)) mimIco = Path.Combine(installDir, "Assets", "BlueStacks.ico");
            if (!File.Exists(mimIco)) mimIco = playerIco;

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string startMenu = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            Directory.CreateDirectory(startMenu);

            CreateShortcut(Path.Combine(desktop, "Elenx.lnk"), playerExe, "--instance Pie64", installDir, playerIco, "Elenx App Player");
            CreateShortcut(Path.Combine(startMenu, "Elenx.lnk"), playerExe, "--instance Pie64", installDir, playerIco, "Elenx App Player");
            CreateShortcut(Path.Combine(startMenu, "Elenx Multi-Instance Manager.lnk"), mimExe, "", installDir, mimIco, "Elenx Multi-Instance Manager");
            string fgExe = Path.Combine(installDir, "ElenxFrameGen.exe");
            if (File.Exists(fgExe))
                CreateShortcut(Path.Combine(startMenu, "Elenx FrameGen.lnk"), fgExe, "--open", installDir, playerIco, "Elenx FrameGen FPS & Latency Engine");
        }

        private static void CreateShortcut(string lnkPath, string target, string args, string workDir, string iconPath, string desc)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            if (shell == null) return;
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            if (sc == null) return;
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
            scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { args });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconPath });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { desc });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        public static void StopEmulatorProcesses()
        {
            var fgProcs = Process.GetProcessesByName("ElenxFrameGen");
            if (fgProcs.Length > 0)
            {
                try
                {
                    string fgExe = fgProcs[0].MainModule != null ? fgProcs[0].MainModule.FileName : null;
                    if (!string.IsNullOrEmpty(fgExe))
                    {
                        using (var gp = Process.Start(new ProcessStartInfo(fgExe, "--exit") { UseShellExecute = false, CreateNoWindow = true }))
                        {
                            if (gp != null) gp.WaitForExit(1200);
                        }
                    }
                }
                catch { }
                foreach (var p in fgProcs) { try { p.WaitForExit(600); p.Dispose(); } catch { } }
            }
            string[] names = new[]
            {
                "HD-Player", "HD-MultiInstanceManager", "ElenxFrameGen", "BstkSVC", "BstkVMMgr", "BstkHeadless",
                "BlueStacksHelper", "BlueStacksAppplayerWeb", "HD-Agent", "BlueStacksServices",
                "HD-Adb", "HD-LogRotatorService", "BstkSDS"
            };
            foreach (string procName in names)
            {
                foreach (Process p in Process.GetProcessesByName(procName))
                {
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
            }
        }

        public static void StopServiceIfExists(string svcName, Action<string> log)
        {
            RunExe("sc.exe", "stop " + svcName, true, log, null);
            for (int i = 0; i < 30; i++)
            {
                string q = RunExeCapture("sc.exe", "query " + svcName);
                if (q.IndexOf("1060", StringComparison.Ordinal) >= 0 ||
                    q.IndexOf("STOPPED", StringComparison.Ordinal) >= 0 ||
                    q.IndexOf("does not exist", StringComparison.OrdinalIgnoreCase) >= 0)
                    break;
                Thread.Sleep(300);
            }
        }

        public static void StopAndDeleteService(string svcName, Action<string> log)
        {
            StopServiceIfExists(svcName, log);
            RunExe("sc.exe", "delete " + svcName, true, log, null);
            for (int i = 0; i < 20; i++)
            {
                string q = RunExeCapture("sc.exe", "query " + svcName);
                if (q.IndexOf("1060", StringComparison.Ordinal) >= 0 ||
                    q.IndexOf("does not exist", StringComparison.OrdinalIgnoreCase) >= 0)
                    break;
                Thread.Sleep(300);
            }
        }

        public static string RunExeCapture(string exe, string args)
        {
            try
            {
                int exit;
                string outStr;
                RunExeWithOutput(exe, args, null, null, out exit, out outStr);
                return outStr;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public static void RunExeWithOutput(string exe, string args, string workingDir, Action<string> log, out int exitCode, out string output)
        {
            string wd = workingDir;
            if (string.IsNullOrEmpty(wd) && Path.IsPathRooted(exe))
                wd = Path.GetDirectoryName(exe);
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = string.IsNullOrEmpty(wd) ? Environment.CurrentDirectory : wd
            };
            using (var p = Process.Start(psi))
            {
                if (p == null)
                    throw new InvalidOperationException("Failed to start process: " + exe);
                var tOut = Task.Run(() => p.StandardOutput.ReadToEnd());
                var tErr = Task.Run(() => p.StandardError.ReadToEnd());
                if (!p.WaitForExit(90000))
                {
                    try { p.Kill(); } catch { }
                    throw new TimeoutException(string.Format("Command timed out after 90s: {0} {1}", exe, args));
                }
                Task.WaitAll(new Task[] { tOut, tErr }, 5000);
                exitCode = p.ExitCode;
                string stdout = tOut.IsCompleted ? tOut.Result : "";
                string stderr = tErr.IsCompleted ? tErr.Result : "";
                output = (stdout + "\n" + stderr).Trim();
                if (log != null)
                    log(string.Format("CMD [{0} {1}] exit={2} out={3}", exe, args, exitCode, output.Replace("\r\n", " | ").Replace("\n", " | ")));
            }
        }

        public static void RunExe(string exe, string args, bool ignoreError, Action<string> log, string workingDir)
        {
            try
            {
                int exitCode;
                string combined;
                RunExeWithOutput(exe, args, workingDir, log, out exitCode, out combined);
                if (!ignoreError && exitCode != 0)
                    throw new InvalidOperationException(string.Format("Command failed (exit={0}): {1} {2}\n{3}", exitCode, exe, args, combined));
            }
            catch (Exception ex)
            {
                if (log != null) log(string.Format("CMD [{0} {1}] EXCEPTION={2}", exe, args, ex.Message));
                if (!ignoreError) throw;
            }
        }

        private static void MoveOrCopyDirectory(string sourceDir, string destDir)
        {
            bool sameRoot = string.Equals(
                Path.GetPathRoot(Path.GetFullPath(sourceDir)),
                Path.GetPathRoot(Path.GetFullPath(destDir)),
                StringComparison.OrdinalIgnoreCase);
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir))
            {
                string dst = Path.Combine(destDir, Path.GetFileName(file));
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    try
                    {
                        if (sameRoot)
                        {
                            if (File.Exists(dst)) File.Delete(dst);
                            File.Move(file, dst);
                        }
                        else
                        {
                            File.Copy(file, dst, true);
                            try { File.Delete(file); } catch { }
                        }
                        break;
                    }
                    catch (IOException)
                    {
                        if (attempt == 4)
                        {
                            File.Copy(file, dst, true);
                            try { File.Delete(file); } catch { }
                        }
                        else Thread.Sleep(250);
                    }
                    catch (UnauthorizedAccessException)
                    {
                        if (attempt == 4) throw;
                        Thread.Sleep(250);
                    }
                }
            }
            foreach (string sub in Directory.GetDirectories(sourceDir))
            {
                MoveOrCopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)));
            }
        }
    }

    internal sealed class UninstallForm : Form
    {
        public UninstallForm()
        {
            Text = "Uninstall Elenx App Player";
            ClientSize = new Size(420, 170);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(196, 203, 213);
            Font = new Font("Segoe UI", 9.5f);

            var lbl = new Label
            {
                Text = "Are you sure you want to uninstall Elenx App Player and remove its engine files?",
                Location = new Point(22, 24),
                Size = new Size(376, 48),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            var btnYes = new Button
            {
                Text = "Uninstall",
                Location = new Point(200, 108),
                Size = new Size(96, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White
            };
            btnYes.FlatAppearance.BorderSize = 0;
            var btnNo = new Button
            {
                Text = "Cancel",
                Location = new Point(304, 108),
                Size = new Size(96, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(186, 193, 204),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            btnNo.Click += (s, e) => Close();
            btnYes.Click += (s, e) =>
            {
                btnYes.Enabled = false;
                lbl.Text = "Uninstalling Elenx App Player...";
                Application.DoEvents();
                DoUninstall();
                MessageBox.Show("Elenx App Player has been uninstalled.", "Elenx", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Close();
            };
            Controls.AddRange(new Control[] { lbl, btnYes, btnNo });
        }

        private static void DoUninstall()
        {
            InstallEngine.StopEmulatorProcesses();

            string installDir = null;
            string dataDir = null;
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt"))
            {
                if (k != null)
                {
                    object v1 = k.GetValue("InstallDir");
                    object v2 = k.GetValue("UserDefinedDir");
                    if (v1 != null) installDir = v1.ToString().TrimEnd('\\');
                    if (v2 != null) dataDir = v2.ToString().TrimEnd('\\');
                }
            }
            if (string.IsNullOrEmpty(installDir))
            {
                using (var uk = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Elenx"))
                {
                    object loc = uk != null ? uk.GetValue("InstallLocation") : null;
                    if (loc != null) installDir = loc.ToString().TrimEnd('\\');
                }
            }

            string origInstallDir = null, origDataDir = null, origLogDir = null, origUserDefinedDir = null;
            string origUserGuid = null, origVersion = null, origCampaign = null, origApkProgId = null;
            int origIsUpgrade = 0;
            using (var bak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ElenxBackup\BlueStacks_nxt"))
            {
                if (bak != null)
                {
                    Func<string, string> gv = (string name) =>
                    {
                        object o = bak.GetValue(name);
                        return o != null ? o.ToString() : null;
                    };
                    origInstallDir = gv("InstallDir");
                    origDataDir = gv("DataDir");
                    origLogDir = gv("LogDir");
                    origUserDefinedDir = gv("UserDefinedDir");
                    origUserGuid = gv("USER_GUID");
                    origVersion = gv("Version");
                    origCampaign = gv("CampaignJson");
                    origApkProgId = gv("ApkProgId");
                    object iuObj = bak.GetValue("IsUpgrade");
                    if (iuObj is int) origIsUpgrade = (int)iuObj;
                }
            }
            string origInstTrim = origInstallDir != null ? origInstallDir.TrimEnd('\\') : null;
            string origUdTrim = origUserDefinedDir != null ? origUserDefinedDir.TrimEnd('\\') : null;
            string origDataParent = null;
            if (!string.IsNullOrEmpty(origDataDir))
            {
                try
                {
                    var dp = Directory.GetParent(origDataDir.TrimEnd('\\'));
                    if (dp != null && !string.IsNullOrEmpty(dp.FullName))
                        origDataParent = dp.FullName.TrimEnd('\\');
                }
                catch { }
            }
            bool canRestoreOriginal = !string.IsNullOrEmpty(origInstTrim)
                && !string.Equals(origInstTrim, installDir, StringComparison.OrdinalIgnoreCase)
                && File.Exists(Path.Combine(origInstTrim, "HD-Player.exe"))
                && File.Exists(Path.Combine(origInstTrim, "BstkDrv_nxt.sys"));

            if (!string.IsNullOrEmpty(installDir))
            {
                string comReg = Path.Combine(installDir, "HD-ComRegistrar.exe");
                if (File.Exists(comReg)) InstallEngine.RunExe(comReg, "-unreg", true, null, installDir);
            }
            InstallEngine.RunExe("netsh.exe", "advfirewall firewall delete rule name=\"Elenx App Player\"", true, null, null);
            InstallEngine.RunExe("netsh.exe", "advfirewall firewall delete rule name=\"ElenxWeb\"", true, null, null);

            if (canRestoreOriginal)
            {
                using (var rk = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\BlueStacks_nxt"))
                {
                    rk.SetValue("InstallDir", origInstallDir ?? (origInstTrim + "\\"));
                    rk.SetValue("DataDir", origDataDir ?? "");
                    rk.SetValue("LogDir", origLogDir ?? "");
                    rk.SetValue("UserDefinedDir", origUserDefinedDir ?? "");
                    rk.SetValue("USER_GUID", origUserGuid ?? "");
                    rk.SetValue("IsUpgrade", origIsUpgrade, RegistryValueKind.DWord);
                    rk.SetValue("Version", string.IsNullOrEmpty(origVersion) ? "5.22.125.1001" : origVersion);
                    rk.SetValue("CampaignJson", origCampaign ?? "");
                }
                try { InstallEngine.InstallHypervisorDriver(origInstTrim, null, "BlueStacks Hypervisor_nxt"); } catch { }
                try { InstallEngine.ConfigureHyperVPermissions(origInstTrim, null); } catch { }
                try { InstallEngine.RegisterComComponents(origInstTrim, null); } catch { }
                try
                {
                    using (var ak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\.apk", true))
                    {
                        if (ak != null)
                        {
                            object cur = ak.GetValue("");
                            if (!string.IsNullOrEmpty(origApkProgId)) ak.SetValue("", origApkProgId);
                            else if (Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\BlueStacks.Apk") != null) ak.SetValue("", "BlueStacks.Apk");
                            else if (cur != null && string.Equals(cur.ToString(), "Elenx.Apk", StringComparison.OrdinalIgnoreCase)) ak.DeleteValue("", false);
                        }
                    }
                }
                catch { }
                try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\ElenxBackup", false); } catch { }
            }
            else
            {
                InstallEngine.StopAndDeleteService("BlueStacksDrv_nxt", null);
                try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\BlueStacks_nxt", false); } catch { }
                try
                {
                    using (var ak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\.apk", true))
                    {
                        object cur = ak != null ? ak.GetValue("") : null;
                        if (cur != null && string.Equals(cur.ToString(), "Elenx.Apk", StringComparison.OrdinalIgnoreCase))
                            ak.DeleteValue("", false);
                    }
                }
                catch { }
            }

            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Elenx", false); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\Elenx.Apk", false); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Classes\elenx-framegen", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\elenx-framegen", false); } catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HD-Player.exe", false); } catch { }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string appCache in new[] { "HD-Player", "HD-MultiInstanceManager" })
            {
                string qmlCache = Path.Combine(localAppData, appCache, "cache", "qmlcache");
                try { if (Directory.Exists(qmlCache)) Directory.Delete(qmlCache, true); } catch { }
            }

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string startMenu = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            foreach (var lnk in new[] { Path.Combine(desktop, "Elenx.lnk"), Path.Combine(startMenu, "Elenx.lnk"), Path.Combine(startMenu, "Elenx Multi-Instance Manager.lnk"), Path.Combine(startMenu, "Elenx FrameGen.lnk") })
            {
                try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
            }

            bool protectOrigData = canRestoreOriginal && (
                (!string.IsNullOrEmpty(origUdTrim) && string.Equals(dataDir, origUdTrim, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrEmpty(origDataParent) && string.Equals(dataDir, origDataParent, StringComparison.OrdinalIgnoreCase)) ||
                string.Equals(dataDir, @"C:\ProgramData\BlueStacks_nxt", StringComparison.OrdinalIgnoreCase));
            if (!protectOrigData && !string.IsNullOrEmpty(dataDir) && Directory.Exists(dataDir))
            {
                try { Directory.Delete(dataDir, true); } catch { }
            }
            if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir) &&
                !string.Equals(installDir, origInstTrim, StringComparison.OrdinalIgnoreCase))
            {
                Process.Start(new ProcessStartInfo("cmd.exe", string.Format("/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"{0}\"", installDir))
                {
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
            }
        }
    }
}
