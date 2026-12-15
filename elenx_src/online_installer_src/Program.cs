using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ElenxOnlineInstaller
{
    internal static class Config
    {
        public const string DownloadUrl =
            "https://github.com/anshkumar258090-alt/elenx-app-player/releases/download/v5.22.125.1001/Elenx_5.22.125.1001_P64_Offline_Installer.exe";
        public const string ExpectedSha256 =
            "7c3af0168f7b4fe569c0485ccee6c6d69d55a5a6a4a763c941cd30e249697a18";
        public const long ExpectedSize = 1021279822L;
        public const string OfflineExeName = "Elenx_5.22.125.1001_P64_Offline_Installer.exe";
        public const string VersionText = "5.22.125.1001 P64";
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            ServicePointManager.SecurityProtocol =
                (SecurityProtocolType)3072 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls12;
            ServicePointManager.DefaultConnectionLimit = 8;

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new OnlineInstallerForm());
        }
    }

    internal class OnlineInstallerForm : Form
    {
        private readonly TextBox txtInstallDir;
        private readonly TextBox txtDataDir;
        private readonly Button btnBrowseInstall;
        private readonly Button btnBrowseData;
        private readonly CheckBox chkShortcut;
        private readonly CheckBox chkLaunch;
        private readonly Label lblNotice;
        private readonly Label lblStatus;
        private readonly Label lblPercent;
        private readonly ProgressBar progressBar;
        private readonly Button btnInstall;

        private CancellationTokenSource cts;
        private bool busy;

        public OnlineInstallerForm()
        {
            Text = "Elenx App Player - Online Installer";
            ClientSize = new Size(600, 440);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(196, 203, 213);
            Font = new Font("Segoe UI", 9.5f);

            using (Stream icoStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProductLogo.png"))
            {
                if (icoStream != null)
                {
                    using (var bmp = new Bitmap(icoStream))
                    {
                        Icon = Icon.FromHandle(bmp.GetHicon());
                    }
                }
            }

            var header = new Panel
            {
                Dock = DockStyle.Top,
                Height = 96,
                BackColor = Color.FromArgb(210, 216, 224),
                Padding = new Padding(24, 18, 24, 16)
            };
            header.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(176, 184, 196), 1))
                {
                    e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
                }
            };

            Image logoImg = null;
            using (Stream ls = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProductLogo.png"))
            {
                if (ls != null) logoImg = Image.FromStream(ls);
            }

            var picLogo = new PictureBox
            {
                Size = new Size(56, 56),
                Location = new Point(24, 20),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = logoImg
            };
            var lblTitle = new Label
            {
                Text = "Elenx App Player",
                Font = new Font("Segoe UI", 17f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Location = new Point(92, 18),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "Version 5.22.125.1001 P64  •  Soft Grey + Animated Wallpaper  •  Online Setup",
                Font = new Font("Segoe UI", 9.2f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(94, 52),
                AutoSize = true
            };
            header.Controls.AddRange(new Control[] { picLogo, lblTitle, lblSub });
            Controls.Add(header);

            var card = new Panel
            {
                Location = new Point(24, 114),
                Size = new Size(552, 240),
                BackColor = Color.FromArgb(212, 218, 226)
            };
            card.Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(176, 184, 196), 1))
                {
                    e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
                }
            };

            var lblInst = new Label
            {
                Text = "Install Folder",
                Location = new Point(20, 18),
                AutoSize = true,
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            txtInstallDir = new TextBox
            {
                Text = @"C:\Program Files\Elenx",
                Location = new Point(20, 40),
                Width = 426,
                BackColor = Color.FromArgb(226, 231, 238),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            btnBrowseInstall = new Button
            {
                Text = "Browse...",
                Location = new Point(454, 38),
                Size = new Size(78, 27),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(186, 193, 204),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            btnBrowseInstall.FlatAppearance.BorderColor = Color.FromArgb(155, 165, 180);
            btnBrowseInstall.Click += (s, e) => BrowseFolder(txtInstallDir);

            var lblData = new Label
            {
                Text = "Engine Data Folder (Pie64)",
                Location = new Point(20, 78),
                AutoSize = true,
                ForeColor = Color.FromArgb(30, 41, 59),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            txtDataDir = new TextBox
            {
                Text = @"C:\ProgramData\Elenx",
                Location = new Point(20, 100),
                Width = 426,
                BackColor = Color.FromArgb(226, 231, 238),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            btnBrowseData = new Button
            {
                Text = "Browse...",
                Location = new Point(454, 98),
                Size = new Size(78, 27),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(186, 193, 204),
                ForeColor = Color.FromArgb(15, 23, 42)
            };
            btnBrowseData.FlatAppearance.BorderColor = Color.FromArgb(155, 165, 180);
            btnBrowseData.Click += (s, e) => BrowseFolder(txtDataDir);

            chkShortcut = new CheckBox
            {
                Text = "Create Desktop && Start Menu shortcuts",
                Checked = true,
                Location = new Point(20, 140),
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            chkLaunch = new CheckBox
            {
                Text = "Launch Elenx after installation finishes",
                Checked = true,
                Location = new Point(20, 166),
                AutoSize = true,
                ForeColor = Color.FromArgb(51, 65, 85)
            };

            bool hasExisting = false;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt"))
                    hasExisting = k != null;
            }
            catch { }

            lblNotice = new Label
            {
                Text = hasExisting
                    ? "Note: Existing BlueStacks_nxt detected. Downloads ~974 MB from GitHub and switches active engine to Elenx."
                    : "Downloads ~974 MB Elenx P64 package from GitHub and automatically installs on this PC (requires ~4.5 GB free space).",
                Location = new Point(20, 195),
                Size = new Size(512, 36),
                ForeColor = hasExisting ? Color.FromArgb(146, 64, 14) : Color.FromArgb(100, 116, 139),
                Font = new Font("Segoe UI", 8.5f)
            };

            card.Controls.AddRange(new Control[]
            {
                lblInst, txtInstallDir, btnBrowseInstall,
                lblData, txtDataDir, btnBrowseData,
                chkShortcut, chkLaunch, lblNotice
            });
            Controls.Add(card);

            lblStatus = new Label
            {
                Text = "Click Install to download & install Elenx 5.22.125.1001 P64.",
                Location = new Point(24, 366),
                Size = new Size(460, 20),
                ForeColor = Color.FromArgb(51, 65, 85)
            };
            lblPercent = new Label
            {
                Text = "",
                Location = new Point(496, 366),
                Size = new Size(80, 20),
                TextAlign = ContentAlignment.TopRight,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            progressBar = new ProgressBar
            {
                Location = new Point(24, 390),
                Size = new Size(406, 32),
                Minimum = 0,
                Maximum = 100,
                Style = ProgressBarStyle.Continuous
            };

            btnInstall = new Button
            {
                Text = "Install Now",
                Location = new Point(442, 390),
                Size = new Size(134, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(51, 65, 85),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnInstall.FlatAppearance.BorderSize = 0;
            btnInstall.Click += async (s, e) => await OnInstallClickAsync();

            Controls.AddRange(new Control[] { lblStatus, lblPercent, progressBar, btnInstall });

            FormClosing += (s, e) =>
            {
                if (busy && cts != null && !cts.IsCancellationRequested)
                {
                    cts.Cancel();
                }
            };
        }

        private void BrowseFolder(TextBox tb)
        {
            using (var dlg = new FolderBrowserDialog { SelectedPath = tb.Text })
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                    tb.Text = dlg.SelectedPath;
            }
        }

        private void SetInputsEnabled(bool enabled)
        {
            txtInstallDir.Enabled = enabled;
            txtDataDir.Enabled = enabled;
            btnBrowseInstall.Enabled = enabled;
            btnBrowseData.Enabled = enabled;
            chkShortcut.Enabled = enabled;
            chkLaunch.Enabled = enabled;
        }

        private void SetProgress(int pct, string msg)
        {
            if (InvokeRequired)
            {
                BeginInvoke((Action)(() => SetProgress(pct, msg)));
                return;
            }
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

        private static string ChooseTempExePath(string dataDir)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ElenxOnlineSetup");
            string dataTempDir = Path.Combine(dataDir, "_DownloadTemp");
            long tempFree = GetFreeBytes(Path.GetTempPath());
            long dataFree = GetFreeBytes(dataDir);
            string chosenDir = (dataFree > tempFree && tempFree < 1500L * 1024L * 1024L) ? dataTempDir : tempDir;
            Directory.CreateDirectory(chosenDir);
            return Path.Combine(chosenDir, Config.OfflineExeName);
        }

        private async Task OnInstallClickAsync()
        {
            if (busy)
            {
                if (cts != null && !cts.IsCancellationRequested)
                {
                    btnInstall.Enabled = false;
                    cts.Cancel();
                    SetProgress(progressBar.Value, "Cancelling download...");
                }
                return;
            }

            string installDir = txtInstallDir.Text.Trim().TrimEnd('\\');
            string dataDir = txtDataDir.Text.Trim().TrimEnd('\\');
            if (string.IsNullOrEmpty(installDir) || string.IsNullOrEmpty(dataDir))
            {
                MessageBox.Show(this, "Please select valid Install and Engine Data folders.", "Elenx Online Installer",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            btnInstall.BackColor = Color.FromArgb(185, 28, 28);
            cts = new CancellationTokenSource();

            string stageExe = ChooseTempExePath(dataDir);
            string partExe = stageExe + ".part";

            try
            {
                if (!IsValidCachedPackage(stageExe))
                {
                    if (File.Exists(stageExe))
                    {
                        try { File.Delete(stageExe); } catch { }
                    }
                    await DownloadWithResumeAsync(Config.DownloadUrl, partExe, cts.Token);
                    SetProgress(84, "Verifying downloaded Elenx package (SHA-256)...");
                    bool ok = await Task.Run(() => VerifySha256AndTrailer(partExe));
                    if (!ok)
                        throw new InvalidOperationException("Downloaded file checksum verification failed. Please check your internet connection and retry.");
                    if (File.Exists(stageExe)) File.Delete(stageExe);
                    File.Move(partExe, stageExe);
                }
                else
                {
                    SetProgress(84, "Verified cached package, starting installer...");
                }

                btnInstall.Enabled = false;
                btnInstall.Text = "Installing...";
                btnInstall.BackColor = Color.FromArgb(51, 65, 85);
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
            btnInstall.BackColor = Color.FromArgb(51, 65, 85);
        }

        private static bool IsValidCachedPackage(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                var fi = new FileInfo(path);
                if (fi.Length != Config.ExpectedSize) return false;
                return VerifySha256AndTrailer(path);
            }
            catch { return false; }
        }

        private static bool VerifySha256AndTrailer(string path)
        {
            if (!File.Exists(path)) return false;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (fs.Length < 24 || (Config.ExpectedSize > 0 && fs.Length != Config.ExpectedSize))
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
                    return string.Equals(sb.ToString(), Config.ExpectedSha256, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        private async Task DownloadWithResumeAsync(string url, string partPath, CancellationToken token)
        {
            const int maxAttempts = 6;
            Exception lastEx = null;

            for (int attempt = 1; attempt <= maxAttempts; attempt++)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    long existing = File.Exists(partPath) ? new FileInfo(partPath).Length : 0L;
                    if (existing > Config.ExpectedSize)
                    {
                        File.Delete(partPath);
                        existing = 0L;
                    }
                    if (existing == Config.ExpectedSize)
                        return;

                    var handler = new HttpClientHandler
                    {
                        AllowAutoRedirect = true,
                        AutomaticDecompression = DecompressionMethods.None
                    };
                    using (var client = new HttpClient(handler))
                    {
                        client.Timeout = Timeout.InfiniteTimeSpan;
                        client.DefaultRequestHeaders.UserAgent.ParseAdd("ElenxOnlineInstaller/5.22.125.1001");

                        var req = new HttpRequestMessage(HttpMethod.Get, url);
                        if (existing > 0)
                            req.Headers.Range = new RangeHeaderValue(existing, null);

                        SetProgress((int)(82.0 * existing / Math.Max(1L, Config.ExpectedSize)),
                            existing > 0
                                ? string.Format("Resuming download from {0:F1} MB...", existing / (1024.0 * 1024.0))
                                : "Connecting to GitHub release server...");

                        using (var resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, token))
                        {
                            if (resp.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && existing == Config.ExpectedSize)
                                return;
                            resp.EnsureSuccessStatusCode();

                            bool append = resp.StatusCode == HttpStatusCode.PartialContent && existing > 0;
                            if (!append) existing = 0L;

                            long total = Config.ExpectedSize;
                            if (resp.Content.Headers.ContentLength.HasValue)
                            {
                                total = append
                                    ? existing + resp.Content.Headers.ContentLength.Value
                                    : resp.Content.Headers.ContentLength.Value;
                            }

                            long downloaded = existing;
                            var sw = Stopwatch.StartNew();
                            long lastSampleBytes = downloaded;
                            long lastSampleMs = 0;
                            double mbps = 0;

                            using (var netStream = await resp.Content.ReadAsStreamAsync())
                            using (var fs = new FileStream(partPath, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 262144, true))
                            {
                                byte[] buf = new byte[131072];
                                while (true)
                                {
                                    token.ThrowIfCancellationRequested();
                                    int n = await netStream.ReadAsync(buf, 0, buf.Length, token);
                                    if (n <= 0) break;
                                    await fs.WriteAsync(buf, 0, n, token);
                                    downloaded += n;

                                    long nowMs = sw.ElapsedMilliseconds;
                                    if (nowMs - lastSampleMs >= 350 || downloaded == total)
                                    {
                                        double dt = Math.Max(0.05, (nowMs - lastSampleMs) / 1000.0);
                                        mbps = (downloaded - lastSampleBytes) / (1024.0 * 1024.0) / dt;
                                        lastSampleMs = nowMs;
                                        lastSampleBytes = downloaded;

                                        int pct = Math.Min(82, Math.Max(1, (int)(82.0 * downloaded / Math.Max(1L, total))));
                                        double dlMb = downloaded / (1024.0 * 1024.0);
                                        double totMb = total / (1024.0 * 1024.0);
                                        string eta = mbps > 0.05
                                            ? string.Format(" • ~{0}s left", (int)Math.Ceiling((totMb - dlMb) / mbps))
                                            : "";
                                        SetProgress(pct, string.Format("Downloading... {0:F1} / {1:F1} MB ({2:F1} MB/s){3}", dlMb, totMb, mbps, eta));
                                    }
                                }
                                await fs.FlushAsync(token);
                            }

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
                    await Task.Delay(attempt * 1500, token);
                }
            }

            throw new Exception("Download failed after multiple attempts: " + (lastEx != null ? lastEx.Message : "Unknown network error"));
        }
    }
}
