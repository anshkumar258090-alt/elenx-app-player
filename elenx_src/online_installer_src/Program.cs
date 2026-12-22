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
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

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
                InstallDir = txtInst.Text.Trim().TrimEnd('\\');
                DataDir = txtData.Text.Trim().TrimEnd('\\');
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
            string sizePill = (liveRelease != null && liveRelease.ExpectedSize > 0)
                ? string.Format("Offline Engine ~{0} MB", (long)Math.Round(liveRelease.ExpectedSize / (1024.0 * 1024.0)))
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
                    if (k != null) note = "  (switches active engine)";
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

        private static string ChooseTempExePath(string targetDataDir, string assetName)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ElenxOnlineSetup");
            string dataTempDir = Path.Combine(targetDataDir, "_DownloadTemp");
            long tempFree = GetFreeBytes(Path.GetTempPath());
            long dataFree = GetFreeBytes(targetDataDir);
            string chosenDir = (dataFree > tempFree && tempFree < 1500L * 1024L * 1024L) ? dataTempDir : tempDir;
            Directory.CreateDirectory(chosenDir);
            string safeName = string.IsNullOrEmpty(assetName) ? Config.OfflineExeName : Path.GetFileName(assetName);
            return Path.Combine(chosenDir, safeName);
        }

        private async Task<ReleaseManifest> PrefetchReleaseMetadataAsync()
        {
            try
            {
                var rel = await ResolveLatestReleaseAsync(CancellationToken.None);
                if (!IsDisposed && rel != null)
                {
                    BeginInvoke((Action)(() =>
                    {
                        liveRelease = rel;
                        Invalidate();
                        if (!busy)
                        {
                            double mb = rel.ExpectedSize > 0 ? (rel.ExpectedSize / (1024.0 * 1024.0)) : 0;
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
            parsedName = null;
            if (string.IsNullOrEmpty(text)) return null;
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

                                if (string.IsNullOrEmpty(sha))
                                {
                                    string shaUrl = null;
                                    if (shaAssets.ContainsKey(exeName + ".sha256"))
                                        shaUrl = shaAssets[exeName + ".sha256"];
                                    else
                                    {
                                        foreach (string k in shaAssets.Keys) { shaUrl = shaAssets[k]; break; }
                                    }
                                    if (!string.IsNullOrEmpty(shaUrl))
                                    {
                                        string shaTxt = await client.GetStringAsync(shaUrl).ConfigureAwait(false);
                                        string unused;
                                        sha = ParseSha256FromText(shaTxt, out unused);
                                    }
                                }

                                if (!string.IsNullOrEmpty(exeUrl) && exeSize > 0 && IsHexSha256(sha))
                                {
                                    return new ReleaseManifest
                                    {
                                        TagName = tagName,
                                        AssetName = exeName,
                                        DownloadUrl = exeUrl,
                                        ExpectedSha256 = sha,
                                        ExpectedSize = exeSize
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
                    string parsedName;
                    string sha = ParseSha256FromText(shaTxt, out parsedName);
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
                            ExpectedSize = size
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

            long needBytes = 4200L * 1024L * 1024L;
            long dataFree = GetFreeBytes(dataDir);
            long instFree = GetFreeBytes(installDir);
            if ((dataFree > 0 && dataFree < needBytes) || (instFree > 0 && instFree < 1200L * 1024L * 1024L))
            {
                var r = MessageBox.Show(this,
                    string.Format("Low disk space detected (Data drive free: {0:F2} GB). At least 4.5 GB is recommended.\n\nContinue anyway?", dataFree / (1024.0 * 1024.0 * 1024.0)),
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

            string stageExe = null;
            string partExe = null;
            string metaExe = null;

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

                liveRelease = rel;
                Invalidate();

                stageExe = ChooseTempExePath(dataDir, rel.AssetName);
                partExe = stageExe + ".part";
                metaExe = stageExe + ".meta";

                if (!IsValidCachedPackage(stageExe, rel))
                {
                    if (File.Exists(stageExe))
                    {
                        try { File.Delete(stageExe); } catch { }
                    }

                    string expectedMeta = rel.DownloadUrl + "|" + rel.ExpectedSize + "|" + rel.ExpectedSha256;
                    string mapExe = partExe + ".map";
                    if (File.Exists(partExe))
                    {
                        string oldMeta = File.Exists(metaExe) ? File.ReadAllText(metaExe, Encoding.UTF8).Trim() : "";
                        if (!string.Equals(oldMeta, expectedMeta, StringComparison.Ordinal))
                        {
                            try { File.Delete(partExe); } catch { }
                            try { if (File.Exists(mapExe)) File.Delete(mapExe); } catch { }
                        }
                    }
                    File.WriteAllText(metaExe, expectedMeta, Encoding.UTF8);

                    await DownloadWithResumeAsync(rel, partExe, cts.Token);
                    SetProgress(84, "Verifying downloaded Elenx package (SHA-256)...");
                    bool ok = await Task.Run(() => VerifySha256AndTrailer(partExe, rel));
                    if (!ok)
                    {
                        try { if (File.Exists(mapExe)) File.Delete(mapExe); } catch { }
                        try { if (File.Exists(partExe)) File.Delete(partExe); } catch { }
                        throw new InvalidOperationException("Downloaded file checksum verification failed. Please check your internet connection and retry.");
                    }
                    if (File.Exists(stageExe)) File.Delete(stageExe);
                    File.Move(partExe, stageExe);
                    try { if (File.Exists(mapExe)) File.Delete(mapExe); } catch { }
                    try { if (File.Exists(metaExe)) File.Delete(metaExe); } catch { }
                }
                else
                {
                    SetProgress(84, "Verified cached package, starting installer...");
                }

                btnInstall.Enabled = false;
                btnInstall.Text = "Installing...";
                btnInstall.NormalBg = Color.FromArgb(51, 65, 85);
                btnInstall.HoverBg = Color.FromArgb(51, 65, 85);
                btnInstall.Invalidate();
                SetProgress(88, "Running Elenx App Player setup (please wait)...");

                var argSb = new StringBuilder();
                argSb.Append("--auto-install ");
                argSb.AppendFormat("--install-dir \"{0}\" ", installDir);
                argSb.AppendFormat("--data-dir \"{0}\" ", dataDir);
                if (!chkShortcut.Checked) argSb.Append("--no-shortcut ");
                if (!chkLaunch.Checked) argSb.Append("--no-launch ");

                var psi = new ProcessStartInfo(stageExe, argSb.ToString().Trim())
                {
                    UseShellExecute = true,
                    WorkingDirectory = Path.GetDirectoryName(stageExe)
                };

                Hide();
                int setupExit;
                using (var proc = Process.Start(psi))
                {
                    if (proc == null)
                        throw new InvalidOperationException("Failed to launch downloaded Elenx installer.");
                    setupExit = await Task.Run(() =>
                    {
                        proc.WaitForExit();
                        return proc.ExitCode;
                    });
                }

                if (setupExit != 0)
                {
                    Show();
                    throw new InvalidOperationException("Elenx Setup exited with code " + setupExit + ".");
                }

                try { File.Delete(stageExe); } catch { }
                try { if (!string.IsNullOrEmpty(metaExe) && File.Exists(metaExe)) File.Delete(metaExe); } catch { }
                try
                {
                    string d = Path.GetDirectoryName(stageExe);
                    if (Directory.Exists(d) && Directory.GetFiles(d).Length == 0 && Directory.GetDirectories(d).Length == 0)
                        Directory.Delete(d);
                }
                catch { }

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
                Show();
                busy = false;
                SetProgress(0, "Installation failed.");
                ResetButton();
                MessageBox.Show(this, "Could not complete online install:\n" + ex.Message,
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

        private static bool IsValidCachedPackage(string path, ReleaseManifest rel)
        {
            if (rel == null || !File.Exists(path)) return false;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Length != rel.ExpectedSize) return false;
                return VerifySha256AndTrailer(path, rel);
            }
            catch { return false; }
        }

        private static bool VerifySha256AndTrailer(string path, ReleaseManifest rel)
        {
            if (rel == null || !File.Exists(path)) return false;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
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
                using (var sha = SHA256.Create())
                {
                    byte[] hash = sha.ComputeHash(fs);
                    var sb = new StringBuilder(64);
                    for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                    return string.Equals(sb.ToString(), rel.ExpectedSha256, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(
            Microsoft.Win32.SafeHandles.SafeFileHandle hDevice,
            uint dwIoControlCode,
            IntPtr lpInBuffer,
            int nInBufferSize,
            IntPtr lpOutBuffer,
            int nOutBufferSize,
            out int lpBytesReturned,
            IntPtr lpOverlapped);

        private async Task DownloadWithResumeAsync(ReleaseManifest rel, string partPath, CancellationToken token)
        {
            const int maxWorkers = 12;
            const int chunkSize = 8 * 1024 * 1024; // 8 MB parallel work-stealing segments

            SetProgress(1, "Connecting with multi-stream accelerator...");

            string resolvedUrl = rel.DownloadUrl;
            long total = rel.ExpectedSize;
            bool supportsRanges = false;

            try
            {
                using (var probeHandler = new HttpClientHandler { AllowAutoRedirect = true, AutomaticDecompression = DecompressionMethods.None })
                using (var probeClient = new HttpClient(probeHandler))
                {
                    probeClient.Timeout = TimeSpan.FromSeconds(25);
                    probeClient.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.1");
                    var probeReq = new HttpRequestMessage(HttpMethod.Get, rel.DownloadUrl);
                    probeReq.Headers.Range = new RangeHeaderValue(0, 0);
                    using (var probeResp = await probeClient.SendAsync(probeReq, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                    {
                        probeResp.EnsureSuccessStatusCode();
                        if (probeResp.RequestMessage != null && probeResp.RequestMessage.RequestUri != null)
                            resolvedUrl = probeResp.RequestMessage.RequestUri.AbsoluteUri;
                        supportsRanges = probeResp.StatusCode == HttpStatusCode.PartialContent;
                        if (total <= 0 && probeResp.Content.Headers.ContentRange != null && probeResp.Content.Headers.ContentRange.Length.HasValue)
                            total = probeResp.Content.Headers.ContentRange.Length.Value;
                        else if (total <= 0 && probeResp.Content.Headers.ContentLength.HasValue && !supportsRanges)
                            total = probeResp.Content.Headers.ContentLength.Value;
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
                bool parallelDone = await DownloadParallelRangeAsync(rel, resolvedUrl, total, partPath, maxWorkers, chunkSize, token).ConfigureAwait(false);
                if (parallelDone)
                    return;
            }

            await DownloadSingleStreamAsync(rel, partPath, token).ConfigureAwait(false);
        }

        private async Task<bool> DownloadParallelRangeAsync(
            ReleaseManifest rel, string initialUrl, long total, string partPath, int maxWorkers, int chunkSize, CancellationToken token)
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

            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                AutomaticDecompression = DecompressionMethods.None,
                MaxConnectionsPerServer = Math.Max(16, workers + 4)
            };

            using (var client = new HttpClient(handler))
            using (var doneCts = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                client.Timeout = TimeSpan.FromMinutes(4);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.1");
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
                        byte[] buf = new byte[262144]; // 256 KB read buffer off UI thread
                        using (var fs = new FileStream(partPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite, 262144, false))
                        {
                            int chunkIdx;
                            while (!wToken.IsCancellationRequested && queue.TryDequeue(out chunkIdx))
                            {
                                long start = (long)chunkIdx * chunkSize;
                                long end = Math.Min(total - 1L, start + chunkSize - 1L);
                                int expectedLen = (int)(end - start + 1L);
                                bool chunkOk = false;

                                for (int retry = 0; retry < 4 && !wToken.IsCancellationRequested; retry++)
                                {
                                    int chunkGot = 0;
                                    int retryDelayMs = 0;
                                    try
                                    {
                                        string targetUrl;
                                        lock (urlLock) { targetUrl = currentUrl; }

                                        using (var req = new HttpRequestMessage(HttpMethod.Get, targetUrl))
                                        {
                                            req.Headers.Range = new RangeHeaderValue(start, end);
                                            using (var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, wToken).ConfigureAwait(false))
                                            {
                                                if (resp.StatusCode == HttpStatusCode.Forbidden || (int)resp.StatusCode == 410)
                                                {
                                                    string refreshed = await RefreshRedirectUrlAsync(rel.DownloadUrl, wToken).ConfigureAwait(false);
                                                    lock (urlLock) { currentUrl = refreshed; }
                                                    throw new IOException("Signed CDN URL expired, refreshed.");
                                                }
                                                if (resp.StatusCode != HttpStatusCode.PartialContent)
                                                    throw new IOException("Unexpected HTTP status " + (int)resp.StatusCode + " for Range request.");

                                                fs.Seek(start, SeekOrigin.Begin);
                                                using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                                                {
                                                    while (chunkGot < expectedLen)
                                                    {
                                                        wToken.ThrowIfCancellationRequested();
                                                        int toRead = Math.Min(buf.Length, expectedLen - chunkGot);
                                                        int n = await netStream.ReadAsync(buf, 0, toRead, wToken).ConfigureAwait(false);
                                                        if (n <= 0) break;
                                                        fs.Write(buf, 0, n);
                                                        chunkGot += n;
                                                        Interlocked.Add(ref downloaded, n);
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
                                        }
                                    }
                                    catch (OperationCanceledException)
                                    {
                                        if (chunkGot > 0) Interlocked.Add(ref downloaded, -chunkGot);
                                        throw;
                                    }
                                    catch (Exception ex)
                                    {
                                        if (chunkGot > 0) Interlocked.Add(ref downloaded, -chunkGot);
                                        if (retry < 3 && !wToken.IsCancellationRequested)
                                        {
                                            retryDelayMs = 500 * (retry + 1);
                                        }
                                        else
                                        {
                                            int fails = Interlocked.Increment(ref globalFailures);
                                            if (fails > 8)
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
                    await Task.Delay(350, token).ConfigureAwait(false);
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

                    int pct = Math.Min(82, Math.Max(1, (int)(82.0 * curBytes / Math.Max(1L, total))));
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
            using (var h = new HttpClientHandler { AllowAutoRedirect = true, AutomaticDecompression = DecompressionMethods.None })
            using (var c = new HttpClient(h))
            {
                c.Timeout = TimeSpan.FromSeconds(20);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.1");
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

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    long existing = File.Exists(partPath) ? new FileInfo(partPath).Length : 0L;
                    if (existing > rel.ExpectedSize)
                    {
                        File.Delete(partPath);
                        existing = 0L;
                    }
                    if (existing == rel.ExpectedSize && rel.ExpectedSize > 0)
                        return;

                    var handler = new HttpClientHandler
                    {
                        AllowAutoRedirect = true,
                        AutomaticDecompression = DecompressionMethods.None
                    };
                    using (var client = new HttpClient(handler))
                    {
                        client.Timeout = Timeout.InfiniteTimeSpan;
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/2.1");

                        var req = new HttpRequestMessage(HttpMethod.Get, rel.DownloadUrl);
                        if (existing > 0)
                            req.Headers.Range = new RangeHeaderValue(existing, null);

                        SetProgress((int)(82.0 * existing / Math.Max(1L, rel.ExpectedSize)),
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

                                            int pct = Math.Min(82, Math.Max(1, (int)(82.0 * downloaded / Math.Max(1L, total))));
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
}
