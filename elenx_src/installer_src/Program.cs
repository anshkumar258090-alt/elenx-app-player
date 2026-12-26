using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics.X86;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ElenxSetup;

internal sealed class InstallOptions
{
    public bool AutoInstall { get; set; }
    public string? InstallDir { get; set; }
    public string? DataDir { get; set; }
    public bool CreateShortcut { get; set; } = true;
    public bool LaunchAfter { get; set; } = true;

    public static InstallOptions Parse(string[] args)
    {
        var opts = new InstallOptions();
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i];
            if (a.Equals("--auto-install", StringComparison.OrdinalIgnoreCase)) opts.AutoInstall = true;
            else if (a.Equals("--no-shortcut", StringComparison.OrdinalIgnoreCase)) opts.CreateShortcut = false;
            else if (a.Equals("--no-launch", StringComparison.OrdinalIgnoreCase)) opts.LaunchAfter = false;
            else if (a.Equals("--install-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) opts.InstallDir = args[++i];
            else if (a.Equals("--data-dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) opts.DataDir = args[++i];
        }
        return opts;
    }
}

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        if (args.Length > 0 && args[0].Equals("--uninstall", StringComparison.OrdinalIgnoreCase))
        {
            Application.Run(new UninstallForm());
            return;
        }
        Application.Run(new InstallerForm(InstallOptions.Parse(args)));
    }
}

internal static class PayloadReader
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("ELENX7Z1");

    public static (long offset, long size)? FindPayload()
    {
        string? exePath = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath)) return null;
        using var fs = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (fs.Length < 24) return null;
        fs.Seek(-24, SeekOrigin.End);
        Span<byte> footer = stackalloc byte[24];
        fs.ReadExactly(footer);
        for (int i = 0; i < 8; i++)
        {
            if (footer[i] != Magic[i]) return null;
        }
        long offset = BitConverter.ToInt64(footer.Slice(8, 8));
        long size = BitConverter.ToInt64(footer.Slice(16, 8));
        if (offset <= 0 || size <= 0 || offset + size + 24 > fs.Length) return null;
        return (offset, size);
    }

    public static void ExtractEmbeddedResource(string name, string outPath)
    {
        using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded resource: {name}");
        using var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write);
        s.CopyTo(fs);
    }

    public static Image? LoadEmbeddedLogo()
    {
        using Stream? s = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProductLogo.png");
        return s != null ? Image.FromStream(s) : null;
    }
}

internal class InstallerForm : Form
{
    private readonly TextBox txtInstallDir;
    private readonly TextBox txtDataDir;
    private readonly CheckBox chkShortcut;
    private readonly CheckBox chkLaunch;
    private readonly Button btnInstall;
    private readonly Button btnBrowseInstall;
    private readonly Button btnBrowseData;
    private readonly ProgressBar progressBar;
    private readonly Label lblStatus;
    private readonly Label lblPercent;
    private readonly Label lblExistingWarning;
    private bool installing = false;
    private bool installedOk = false;
    private readonly bool autoInstall = false;

    public InstallerForm(InstallOptions? opts = null)
    {
        Text = "Elenx App Player Installer";
        ClientSize = new Size(600, 440);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(196, 203, 213);
        Font = new Font("Segoe UI", 9.5f);

        using var icoStream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ProductLogo.png");
        if (icoStream != null)
        {
            using var bmp = new Bitmap(icoStream);
            Icon = Icon.FromHandle(bmp.GetHicon());
        }

        // Top Soft Grey Header Panel
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 96,
            BackColor = Color.FromArgb(210, 216, 224),
            Padding = new Padding(24, 18, 24, 16)
        };
        header.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(176, 184, 196), 1);
            e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };

        var picLogo = new PictureBox
        {
            Size = new Size(56, 56),
            Location = new Point(24, 20),
            SizeMode = PictureBoxSizeMode.Zoom,
            Image = PayloadReader.LoadEmbeddedLogo()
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
            Text = "Version 5.22.125.1001 P64  •  Soft Grey + High-FPS Optimized  •  Offline",
            Font = new Font("Segoe UI", 9.2f),
            ForeColor = Color.FromArgb(100, 116, 139),
            Location = new Point(94, 52),
            AutoSize = true
        };
        header.Controls.AddRange(new Control[] { picLogo, lblTitle, lblSub });
        Controls.Add(header);

        // Main card
        var card = new Panel
        {
            Location = new Point(24, 114),
            Size = new Size(552, 240),
            BackColor = Color.FromArgb(212, 218, 226)
        };
        card.Paint += (s, e) =>
        {
            using var pen = new Pen(Color.FromArgb(176, 184, 196), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var lblInst = new Label { Text = "Install Folder", Location = new Point(20, 18), AutoSize = true, ForeColor = Color.FromArgb(30, 41, 59), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        txtInstallDir = new TextBox { Text = @"C:\Program Files\Elenx", Location = new Point(20, 40), Width = 426, BackColor = Color.FromArgb(226, 231, 238), ForeColor = Color.FromArgb(15, 23, 42) };
        btnBrowseInstall = new Button { Text = "Browse...", Location = new Point(454, 38), Size = new Size(78, 27), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(186, 193, 204), ForeColor = Color.FromArgb(15, 23, 42) };
        btnBrowseInstall.FlatAppearance.BorderColor = Color.FromArgb(155, 165, 180);
        btnBrowseInstall.Click += (_, _) => BrowseFolder(txtInstallDir);

        var lblData = new Label { Text = "Engine Data Folder (Pie64)", Location = new Point(20, 78), AutoSize = true, ForeColor = Color.FromArgb(30, 41, 59), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
        txtDataDir = new TextBox { Text = @"C:\ProgramData\Elenx", Location = new Point(20, 100), Width = 426, BackColor = Color.FromArgb(226, 231, 238), ForeColor = Color.FromArgb(15, 23, 42) };
        btnBrowseData = new Button { Text = "Browse...", Location = new Point(454, 98), Size = new Size(78, 27), FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(186, 193, 204), ForeColor = Color.FromArgb(15, 23, 42) };
        btnBrowseData.FlatAppearance.BorderColor = Color.FromArgb(155, 165, 180);
        btnBrowseData.Click += (_, _) => BrowseFolder(txtDataDir);

        chkShortcut = new CheckBox { Text = "Create Desktop && Start Menu shortcuts", Checked = true, Location = new Point(20, 140), AutoSize = true, ForeColor = Color.FromArgb(51, 65, 85) };
        chkLaunch = new CheckBox { Text = "Launch Elenx after installation finishes", Checked = true, Location = new Point(20, 166), AutoSize = true, ForeColor = Color.FromArgb(51, 65, 85) };

        bool hasExisting = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt") != null;
        lblExistingWarning = new Label
        {
            Text = hasExisting
                ? "Existing BlueStacks 5 detected — its registration will be backed up and auto-restored if Elenx is uninstalled."
                : "Offline package ready — White-Grey UI, Animated Wallpaper & auto-tuned High-FPS (up to 400 FPS).",
            Location = new Point(20, 195),
            Size = new Size(512, 36),
            ForeColor = hasExisting ? Color.FromArgb(146, 64, 14) : Color.FromArgb(100, 116, 139),
            Font = new Font("Segoe UI", 8.5f)
        };

        card.Controls.AddRange(new Control[] { lblInst, txtInstallDir, btnBrowseInstall, lblData, txtDataDir, btnBrowseData, chkShortcut, chkLaunch, lblExistingWarning });
        Controls.Add(card);

        // Progress + Action Bar
        lblStatus = new Label { Text = "Ready to install Elenx 5.22.125.1001 P64.", Location = new Point(24, 366), Size = new Size(460, 20), ForeColor = Color.FromArgb(51, 65, 85) };
        lblPercent = new Label { Text = "", Location = new Point(496, 366), Size = new Size(80, 20), TextAlign = ContentAlignment.TopRight, ForeColor = Color.FromArgb(71, 85, 105), Font = new Font("Segoe UI", 9f, FontStyle.Bold) };

        progressBar = new ProgressBar { Location = new Point(24, 390), Size = new Size(406, 32), Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };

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
        btnInstall.Click += async (_, _) => await OnInstallClickAsync();

        Controls.AddRange(new Control[] { lblStatus, lblPercent, progressBar, btnInstall });

        if (opts != null)
        {
            if (!string.IsNullOrWhiteSpace(opts.InstallDir)) txtInstallDir.Text = opts.InstallDir;
            if (!string.IsNullOrWhiteSpace(opts.DataDir)) txtDataDir.Text = opts.DataDir;
            chkShortcut.Checked = opts.CreateShortcut;
            chkLaunch.Checked = opts.LaunchAfter;
            autoInstall = opts.AutoInstall;
            if (autoInstall)
            {
                Shown += async (_, _) => await OnInstallClickAsync();
            }
        }
    }

    private void BrowseFolder(TextBox tb)
    {
        using var dlg = new FolderBrowserDialog { SelectedPath = tb.Text };
        if (dlg.ShowDialog(this) == DialogResult.OK) tb.Text = dlg.SelectedPath;
    }

    private async Task OnInstallClickAsync()
    {
        if (installedOk)
        {
            if (chkLaunch.Checked)
            {
                string installDirDone = txtInstallDir.Text.Trim().TrimEnd('\\');
                string player = Path.Combine(installDirDone, "HD-Player.exe");
                if (File.Exists(player))
                    Process.Start(new ProcessStartInfo(player, "--instance Pie64") { UseShellExecute = true, WorkingDirectory = installDirDone });
            }
            Close();
            return;
        }
        if (installing) return;

        var payload = PayloadReader.FindPayload();
        if (payload == null)
        {
            MessageBox.Show(this, "Offline payload not found inside this installer binary.", "Elenx Installer Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string installDir = txtInstallDir.Text.Trim().TrimEnd('\\');
        string dataDir = txtDataDir.Text.Trim().TrimEnd('\\');
        if (string.IsNullOrWhiteSpace(installDir) || string.IsNullOrWhiteSpace(dataDir))
        {
            MessageBox.Show(this, "Please select valid install and data directories.", "Elenx Installer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        installing = true;
        btnInstall.Enabled = false;
        txtInstallDir.Enabled = false;
        txtDataDir.Enabled = false;
        btnBrowseInstall.Enabled = false;
        btnBrowseData.Enabled = false;

        string tempDir = Path.Combine(Path.GetTempPath(), "ElenxSetup_" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(tempDir);

        try
        {
            await Task.Run(() => RunInstall(installDir, dataDir, payload.Value.offset, payload.Value.size, tempDir));
            installedOk = true;
            SetProgress(100, "Elenx installed successfully!");
            btnInstall.Text = chkLaunch.Checked ? "Launch Elenx" : "Finish";
            btnInstall.Enabled = true;
            if (chkLaunch.Checked)
            {
                string player = Path.Combine(installDir, "HD-Player.exe");
                if (File.Exists(player))
                    Process.Start(new ProcessStartInfo(player, "--instance Pie64") { UseShellExecute = true, WorkingDirectory = installDir });
                Close();
            }
            else if (autoInstall)
            {
                Close();
            }
        }
        catch (Exception ex)
        {
            if (autoInstall) Environment.ExitCode = 1;
            MessageBox.Show(this, "Installation failed:\n" + ex.Message, "Elenx Installer Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            SetProgress(0, "Installation failed.");
            installing = false;
            btnInstall.Enabled = true;
            txtInstallDir.Enabled = true;
            txtDataDir.Enabled = true;
            btnBrowseInstall.Enabled = true;
            btnBrowseData.Enabled = true;
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    private void SetProgress(int pct, string msg)
    {
        if (InvokeRequired)
        {
            BeginInvoke(() => SetProgress(pct, msg));
            return;
        }
        progressBar.Value = Math.Clamp(pct, 0, 100);
        lblStatus.Text = msg;
        lblPercent.Text = pct > 0 ? $"{pct}%" : "";
    }

    private void RunInstall(string installDir, string dataDir, long offset, long size, string tempDir)
    {
        SetProgress(3, "Stopping running emulator services...");
        StopEmulatorProcesses();
        StopServiceIfExists("BlueStacksDrv_nxt", null);

        SetProgress(8, "Preparing offline payload...");
        string sevenZr = Path.Combine(tempDir, "7zr.exe");
        PayloadReader.ExtractEmbeddedResource("7zr.exe", sevenZr);
        string archivePath = Path.Combine(tempDir, "payload.7z");
        using (var src = new FileStream(Environment.ProcessPath!, FileMode.Open, FileAccess.Read, FileShare.Read))
        using (var dst = new FileStream(archivePath, FileMode.Create, FileAccess.Write))
        {
            src.Seek(offset, SeekOrigin.Begin);
            byte[] buf = new byte[4 * 1024 * 1024];
            long rem = size;
            while (rem > 0)
            {
                int toRead = (int)Math.Min(buf.Length, rem);
                int r = src.Read(buf, 0, toRead);
                if (r <= 0) break;
                dst.Write(buf, 0, r);
                rem -= r;
                int pct = 8 + (int)(17 * (size - rem) / size);
                SetProgress(pct, "Staging compressed archive...");
            }
        }

        string stageExtract = Path.Combine(tempDir, "extracted");
        Directory.CreateDirectory(stageExtract);
        SetProgress(26, "Extracting Elenx engine & Pie64 image (this may take a minute)...");
        var psi = new ProcessStartInfo(sevenZr, $"x \"{archivePath}\" -o\"{stageExtract}\" -y -bsp1")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using (var proc = Process.Start(psi)!)
        {
            string? line;
            while ((line = proc.StandardOutput.ReadLine()) != null)
            {
                var m = Regex.Match(line, @"(\d+)%");
                if (m.Success && int.TryParse(m.Groups[1].Value, out int p))
                {
                    SetProgress(26 + (int)(p * 0.56), $"Extracting files... ({p}%)");
                }
            }
            proc.WaitForExit();
            if (proc.ExitCode != 0)
                throw new Exception("7zr extraction failed: " + proc.StandardError.ReadToEnd());
        }

        try { File.Delete(archivePath); } catch { }

        SetProgress(84, "Installing Elenx program and Pie64 engine files...");
        string pfSrc = Path.Combine(stageExtract, "ProgramFiles");
        string pdSrc = Path.Combine(stageExtract, "ProgramData");

        Directory.CreateDirectory(installDir);
        Directory.CreateDirectory(dataDir);
        CopyDirectory(pfSrc, installDir, overwrite: true);
        CopyDirectory(pdSrc, dataDir, overwrite: true);

        string logDirInit = Path.Combine(dataDir, "Logs");
        Directory.CreateDirectory(logDirInit);
        string setupLogPath = Path.Combine(logDirInit, "ElenxSetup.log");
        void Log(string line)
        {
            try { File.AppendAllText(setupLogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {line}{Environment.NewLine}", Encoding.UTF8); } catch { }
        }
        Log($"Elenx Offline Installer 5.22.125.1001 P64 starting installDir={installDir} dataDir={dataDir}");

        // Grant Everyone (S-1-1-0) Full Control on DataDir so unelevated HD-Player & BstkSVC can write logs/conf/Data.vhdx
        RunExe("icacls.exe", $"\"{dataDir}\" /grant *S-1-1-0:(OI)(CI)F /T /Q", ignoreError: true, log: Log);

        // Enforce trusted ACLs on InstallDir for VirtualBox/BstkRT SUPR3Hardened checks (Users = RX, Admins/SYSTEM = F)
        string pfRoot = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\');
        if (installDir.StartsWith(pfRoot, StringComparison.OrdinalIgnoreCase))
            RunExe("icacls.exe", $"\"{installDir}\" /reset /T /Q", ignoreError: true, log: Log);
        else
            RunExe("icacls.exe", $"\"{installDir}\" /inheritance:r /grant:r *S-1-5-18:(OI)(CI)F *S-1-5-32-544:(OI)(CI)F *S-1-5-32-545:(OI)(CI)RX /T /Q", ignoreError: true, log: Log);

        // Clear any stale Qt6 QML cache from previous BlueStacks installations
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
            File.Copy(dataOrig, dataVhdx, overwrite: false);

        SetProgress(88, "Probing GPU/CPU capabilities...");
        var (sse4Supported, ssse3Supported) = DetectCpuCapabilities(installDir, Log);
        var (selectedRenderer, vulkanSupported) = DetectBestRendererAndVulkan(installDir, Log);

        long hostRamMb = GetTotalPhysicalMemoryMb();
        int hostThreads = Math.Max(1, Environment.ProcessorCount);
        int vmRamMb = hostRamMb <= 3500 ? 1536 : (hostRamMb <= 4600 ? 2048 : (hostRamMb <= 8600 ? 3072 : 4096));
        int vmCpus = Math.Clamp(hostThreads <= 2 ? hostThreads : (hostThreads <= 4 ? 3 : 4), 1, 4);
        bool isLowSpec = hostRamMb <= 9000 || hostThreads <= 4;
        int fbW = 1280;
        int fbH = 720;

        string userGuid = Guid.NewGuid().ToString();
        string installId = Guid.NewGuid().ToString();
        string androidId = Guid.NewGuid().ToString("N")[..16];
        string vmUuid = Guid.NewGuid().ToString();
        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        // Configure bluestacks.conf dynamically before driver/COM registration (UTF-8 without BOM)
        string confPath = Path.Combine(dataDir, "bluestacks.conf");
        string conf = File.ReadAllText(confPath, Encoding.UTF8);
        void SetConf(string key, string value)
        {
            string pattern = $@"^{Regex.Escape(key)}=""[^""]*""";
            if (Regex.IsMatch(conf, pattern, RegexOptions.Multiline))
                conf = Regex.Replace(conf, pattern, $"{key}=\"{value}\"", RegexOptions.Multiline);
            else
                conf = conf.TrimEnd('\r', '\n') + $"\n{key}=\"{value}\"\n";
        }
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
        Log($"Configured bluestacks.conf: ram={vmRamMb} cpus={vmCpus} renderer={selectedRenderer} vulkan={vulkanSupported} sse4={sse4Supported} ssse3={ssse3Supported}");

        SetProgress(91, "Writing registry and hypervisor driver configuration...");
        string vmmgr = Path.Combine(installDir, "BstkVMMgr.exe");
        string bstkOut = Path.Combine(pieDir, "Pie64.bstk");

        // Preserve any prior BlueStacks 5 installation before switching shared BlueStacks_nxt COM/driver entries
        BackupExistingBlueStacksIfNeeded(installDir, Log);
        WriteRegistryAndFileAssocs(installDir, dataDir, userGuid, Log);
        InstallHypervisorDriver(installDir, Log);
        ConfigureHyperVPermissions(installDir, Log);

        SetProgress(94, "Registering Elenx COM services and Pie64 VM disks...");
        RegisterComComponents(installDir, Log);

        string? fastbootUuid = SetHddUuid(vmmgr, Path.Combine(pieDir, "fastboot.vdi"), Log);
        string? rootUuid = SetHddUuid(vmmgr, Path.Combine(pieDir, "Root.vhd"), Log);
        string? dataUuid = SetHddUuid(vmmgr, dataVhdx, Log);
        if (File.Exists(dataOrig)) SetHddUuid(vmmgr, dataOrig, Log);

        fastbootUuid ??= "20131fc8-e33c-43ec-bb32-24b184a349f7";
        rootUuid ??= "8e0166f0-8566-4448-a32b-b7142ff58539";
        dataUuid ??= "52439b89-88eb-4dfa-92c0-1f7bdc85fc0f";

        string bstkIn = Path.Combine(pieDir, "Android.bstk.in");
        string bstkXml = File.ReadAllText(bstkIn, Encoding.UTF8)
            .Replace("{4e276be3-7cd1-41c4-9ae6-979f164c42ba}", "{" + vmUuid + "}")
            .Replace("{20131fc8-e33c-43ec-bb32-24b184a349f7}", "{" + fastbootUuid + "}")
            .Replace("{8e0166f0-8566-4448-a32b-b7142ff58539}", "{" + rootUuid + "}")
            .Replace("{52439b89-88eb-4dfa-92c0-1f7bdc85fc0f}", "{" + dataUuid + "}")
            .Replace("<CPU count=\"2\"", $"<CPU count=\"{vmCpus}\"")
            .Replace("@@HD_VDES_SERVICE_DLL_PATH@@", Path.Combine(installDir, "HD-Vdes-Service.dll"))
            .Replace("@@BST_VM_MEMORY_SIZE@@", vmRamMb.ToString());
        File.WriteAllText(bstkOut, bstkXml, utf8NoBom);
        File.WriteAllText(bstkOut + "-prev", bstkXml, utf8NoBom);

        string mgrDir = Path.Combine(engineDir, "Manager");
        Directory.CreateDirectory(mgrDir);
        string globalIn = Path.Combine(mgrDir, "BstkGlobal.xml.in");
        string globalOut = Path.Combine(mgrDir, "BstkGlobal.xml");
        string globalXml = File.ReadAllText(globalIn, Encoding.UTF8)
            .Replace("<MachineRegistry>", $"<MachineRegistry>\n      <MachineEntry uuid=\"{{{vmUuid}}}\" src=\"{bstkOut}\"/>");
        File.WriteAllText(globalOut, globalXml, utf8NoBom);

        VerifyVmRegistrationAndFinalize(installDir, dataDir, vmmgr, Log);

        if (chkShortcut.Checked)
        {
            SetProgress(97, "Creating Desktop & Start Menu shortcuts...");
            CreateShortcuts(installDir);
        }
    }

    private static string? SetHddUuid(string vmmgr, string diskPath, Action<string>? log = null)
    {
        if (!File.Exists(diskPath)) return null;
        string workDir = Path.GetDirectoryName(vmmgr) ?? Environment.CurrentDirectory;
        var psi = new ProcessStartInfo(vmmgr, $"internalcommands sethduuid \"{diskPath}\"")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = workDir
        };
        using var p = Process.Start(psi);
        string outStr = p!.StandardOutput.ReadToEnd();
        string errStr = p.StandardError.ReadToEnd();
        p.WaitForExit();
        log?.Invoke($"sethduuid {Path.GetFileName(diskPath)} exit={p.ExitCode}: {outStr.Trim()} {errStr.Trim()}");
        var m = Regex.Match(outStr, @"([0-9a-fA-F-]{36})");
        return m.Success ? m.Groups[1].Value : null;
    }

    private static (bool sse4, bool ssse3) DetectCpuCapabilities(string installDir, Action<string> log)
    {
        bool sse4 = Sse41.IsSupported;
        bool ssse3 = Ssse3.IsSupported;
        log($"CPU Intrinsics: SSE4.1={sse4} SSSE3={ssse3} AVX={Avx.IsSupported} AVX2={Avx2.IsSupported}");
        string exe = Path.Combine(installDir, "HD-CheckCpu.exe");
        if (File.Exists(exe))
        {
            var (e4, _) = RunExeWithOutput(exe, "--cmd checkSSE4", installDir, log);
            var (e3, _) = RunExeWithOutput(exe, "--cmd checkSSE3", installDir, log);
            if (e4 == 1) sse4 = true;
            if (e3 == 1 || sse4) ssse3 = true;
        }
        return (sse4, ssse3);
    }

    private static (string renderer, bool vulkanSupported) DetectBestRendererAndVulkan(string installDir, Action<string> log)
    {
        string glCheck = Path.Combine(installDir, "HD-GLCheck.exe");
        if (!File.Exists(glCheck)) return ("gl", false);
        var (glExit, glOut) = RunExeWithOutput(glCheck, "1 2", installDir, log);
        bool vulkan = glOut.Contains("got a vulkan device UUID", StringComparison.OrdinalIgnoreCase);
        if (glExit == 0) return ("gl", vulkan);
        var (dxExit, _) = RunExeWithOutput(glCheck, "4 2", installDir, log);
        if (dxExit == 0) return ("dx", vulkan);
        var (dx9Exit, _) = RunExeWithOutput(glCheck, "2 2", installDir, log);
        return (dx9Exit == 0 ? "dx" : "gl", vulkan);
    }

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

    private static long GetTotalPhysicalMemoryMb()
    {
        try
        {
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (GlobalMemoryStatusEx(ref mem))
                return (long)(mem.ullTotalPhys / (1024UL * 1024UL));
        }
        catch { }
        return 8192;
    }

    [DllImport("WinHvPlatform.dll")]
    private static extern int WHvGetCapability(int capabilityCode, out int capabilityBuffer, int capabilityBufferSizeInBytes, out int writtenSizeInBytes);

    private static bool IsHyperVPresent()
    {
        try
        {
            if (WHvGetCapability(0, out int present, sizeof(int), out _) == 0 && present != 0)
                return true;
        }
        catch { }
        try
        {
            using var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\hvboot");
            if (k?.GetValue("Start") is int start && start == 0)
                return true;
        }
        catch { }
        return false;
    }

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
    private static extern IntPtr OpenSCManagerW(string? lpMachineName, string? lpDatabaseName, uint dwDesiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenServiceW(IntPtr hSCManager, string lpServiceName, uint dwDesiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateServiceW(
        IntPtr hSCManager, string lpServiceName, string lpDisplayName,
        uint dwDesiredAccess, uint dwServiceType, uint dwStartType, uint dwErrorControl,
        string lpBinaryPathName, string? lpLoadOrderGroup, IntPtr lpdwTagId,
        string? lpDependencies, string? lpServiceStartName, string? lpPassword);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ChangeServiceConfigW(
        IntPtr hService, uint dwServiceType, uint dwStartType, uint dwErrorControl,
        string lpBinaryPathName, string? lpLoadOrderGroup, IntPtr lpdwTagId,
        string? lpDependencies, string? lpServiceStartName, string? lpPassword, string? lpDisplayName);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool StartServiceW(IntPtr hService, uint dwNumServiceArgs, IntPtr lpServiceArgVectors);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool ControlService(IntPtr hService, uint dwControl, out SERVICE_STATUS lpServiceStatus);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool QueryServiceStatus(IntPtr hService, out SERVICE_STATUS lpServiceStatus);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool CloseServiceHandle(IntPtr hSCObject);

    private static void BackupExistingBlueStacksIfNeeded(string targetInstallDir, Action<string>? log = null)
    {
        try
        {
            using var existing = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt");
            if (existing == null) return;
            string? origInstall = existing.GetValue("InstallDir")?.ToString()?.TrimEnd('\\');
            string targetNorm = targetInstallDir.TrimEnd('\\');
            if (string.IsNullOrEmpty(origInstall) || string.Equals(origInstall, targetNorm, StringComparison.OrdinalIgnoreCase))
                return;
            if (!File.Exists(Path.Combine(origInstall, "HD-Player.exe")) ||
                File.Exists(Path.Combine(origInstall, "ElenxUninstaller.exe")))
                return;

            using var bak = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\ElenxBackup\BlueStacks_nxt");
            bak.SetValue("InstallDir", existing.GetValue("InstallDir")?.ToString() ?? "");
            bak.SetValue("DataDir", existing.GetValue("DataDir")?.ToString() ?? "");
            bak.SetValue("LogDir", existing.GetValue("LogDir")?.ToString() ?? "");
            bak.SetValue("UserDefinedDir", existing.GetValue("UserDefinedDir")?.ToString() ?? "");
            bak.SetValue("USER_GUID", existing.GetValue("USER_GUID")?.ToString() ?? "");
            bak.SetValue("Version", existing.GetValue("Version")?.ToString() ?? "5.22.125.1001");
            bak.SetValue("CampaignJson", existing.GetValue("CampaignJson")?.ToString() ?? "");
            bak.SetValue("IsUpgrade", existing.GetValue("IsUpgrade") is int iu ? iu : 0, RegistryValueKind.DWord);
            string? apkProg = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\.apk")?.GetValue("")?.ToString();
            bak.SetValue("ApkProgId", apkProg ?? "");
            log?.Invoke($"Backed up existing BlueStacks_nxt registration ({origInstall}) -> HKLM\\SOFTWARE\\ElenxBackup");
        }
        catch (Exception ex)
        {
            log?.Invoke("BackupExistingBlueStacksIfNeeded warning: " + ex.Message);
        }
    }

    private static void WriteRegistryAndFileAssocs(string installDir, string dataDir, string userGuid, Action<string>? log = null)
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
        WriteCleanUninstallerCopy(Environment.ProcessPath!, exeSelf);

        using (var uk = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Elenx"))
        {
            uk.SetValue("DisplayName", "Elenx App Player");
            uk.SetValue("DisplayVersion", "5.22.125.1001");
            uk.SetValue("Publisher", "Elenx");
            uk.SetValue("InstallLocation", installDir);
            uk.SetValue("DisplayIcon", Path.Combine(installDir, "ProductLogo.ico"));
            uk.SetValue("UninstallString", $"\"{exeSelf}\" --uninstall");
            uk.SetValue("NoModify", 1, RegistryValueKind.DWord);
            uk.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }

        using (var ak = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\.apk"))
            ak.SetValue("", "Elenx.Apk");
        using (var ek = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\Elenx.Apk"))
        {
            ek.SetValue("", "Elenx Android Package");
            using var di = ek.CreateSubKey("DefaultIcon");
            di.SetValue("", Path.Combine(installDir, "ProductLogo.ico"));
            using var cmd = ek.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", $"\"{Path.Combine(installDir, "HD-Player.exe")}\" --instance Pie64 --cmd installApk --filepath \"%1\"");
        }
        using (var fk = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\Classes\elenx-framegen"))
        {
            fk.SetValue("", "URL:Elenx FrameGen Protocol");
            fk.SetValue("URL Protocol", "");
            using var di = fk.CreateSubKey("DefaultIcon");
            di.SetValue("", Path.Combine(installDir, "ProductLogo.ico"));
            using var cmd = fk.CreateSubKey(@"shell\open\command");
            cmd.SetValue("", $"\"{Path.Combine(installDir, "ElenxFrameGen.exe")}\" \"%1\"");
        }

        // Firewall rules & Dedicated GPU preference (matching official installer)
        RunExe("netsh.exe", "advfirewall firewall delete rule name=\"Elenx App Player\"", ignoreError: true, log: log);
        RunExe("netsh.exe", $"advfirewall firewall add rule name=\"Elenx App Player\" dir=in action=allow program=\"{Path.Combine(installDir, "HD-Player.exe")}\" enable=yes", ignoreError: true, log: log);
        RunExe("netsh.exe", "advfirewall firewall delete rule name=\"ElenxWeb\"", ignoreError: true, log: log);
        RunExe("netsh.exe", $"advfirewall firewall add rule name=\"ElenxWeb\" dir=in action=allow program=\"{Path.Combine(installDir, "BlueStacksAppplayerWeb.exe")}\" enable=yes", ignoreError: true, log: log);
        string forceGpu = Path.Combine(installDir, "HD-ForceGPU.exe");
        if (File.Exists(forceGpu)) RunExe(forceGpu, $"1 \"{installDir}\"", ignoreError: true, log: log, workingDir: installDir);
        try
        {
            using var perfKey = Registry.LocalMachine.CreateSubKey(
                @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\HD-Player.exe\PerfOptions", true);
            perfKey?.SetValue("CpuPriorityClass", 6, RegistryValueKind.DWord);
        }
        catch { }
    }

    internal static void ConfigureHyperVPermissions(string installDir, Action<string>? log)
    {
        if (!IsHyperVPresent()) return;
        string hvutl = Path.Combine(installDir, "HD-Hvutl.exe");
        if (!File.Exists(hvutl)) return;
        string? curSid = WindowsIdentity.GetCurrent().User?.Value;
        if (!string.IsNullOrEmpty(curSid))
            RunExe(hvutl, $"--cmd addToHyperVAdmin --sid {curSid}", ignoreError: true, log: log, workingDir: installDir);
    }

    internal static void InstallHypervisorDriver(string installDir, Action<string>? log, string driverDisplayName = "Elenx Hypervisor")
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
        string ntImagePath = $"\\??\\{sysFile}";
        bool hyperVOn = IsHyperVPresent();

        IntPtr scm = OpenSCManagerW(null, null, SC_MANAGER_ALL_ACCESS);
        if (scm == IntPtr.Zero)
            throw new InvalidOperationException($"OpenSCManager failed (Win32 error {Marshal.GetLastWin32Error()}).");

        IntPtr svc = IntPtr.Zero;
        try
        {
            svc = OpenServiceW(scm, "BlueStacksDrv_nxt", SERVICE_ALL_ACCESS);
            if (svc != IntPtr.Zero)
            {
                if (QueryServiceStatus(svc, out var st) && st.dwCurrentState != SERVICE_STOPPED)
                {
                    ControlService(svc, SERVICE_CONTROL_STOP, out _);
                    for (int i = 0; i < 30; i++)
                    {
                        if (QueryServiceStatus(svc, out st) && st.dwCurrentState == SERVICE_STOPPED) break;
                        System.Threading.Thread.Sleep(300);
                    }
                }
                if (!ChangeServiceConfigW(svc, SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                    ntImagePath, null, IntPtr.Zero, null, null, null, driverDisplayName))
                {
                    int err = Marshal.GetLastWin32Error();
                    log?.Invoke($"ChangeServiceConfigW failed err={err}");
                    if (err == 1072)
                    {
                        System.Threading.Thread.Sleep(2500);
                        if (!ChangeServiceConfigW(svc, SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                            ntImagePath, null, IntPtr.Zero, null, null, null, driverDisplayName))
                        {
                            if (hyperVOn) { log?.Invoke($"Skipping driver update under Hyper-V (err={err})"); return; }
                            throw new InvalidOperationException("A previous hypervisor driver service is marked for deletion. Please restart Windows and run the Elenx installer again.");
                        }
                    }
                    else if (hyperVOn)
                    {
                        log?.Invoke($"Skipping driver config error under Hyper-V (err={err})");
                        return;
                    }
                    else
                    {
                        throw new InvalidOperationException($"Failed to update BlueStacksDrv_nxt service config (Win32 error {err}).");
                    }
                }
                log?.Invoke($"Updated BlueStacksDrv_nxt binPath={ntImagePath}");
            }
            else
            {
                svc = CreateServiceW(scm, "BlueStacksDrv_nxt", driverDisplayName, SERVICE_ALL_ACCESS,
                    SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                    ntImagePath, null, IntPtr.Zero, null, null, null);
                if (svc == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    log?.Invoke($"CreateServiceW failed err={err}");
                    if (err == 1072)
                    {
                        System.Threading.Thread.Sleep(2500);
                        svc = CreateServiceW(scm, "BlueStacksDrv_nxt", driverDisplayName, SERVICE_ALL_ACCESS,
                            SERVICE_KERNEL_DRIVER, SERVICE_AUTO_START, SERVICE_ERROR_NORMAL,
                            ntImagePath, null, IntPtr.Zero, null, null, null);
                    }
                    if (svc == IntPtr.Zero)
                    {
                        if (hyperVOn) { log?.Invoke($"Skipping CreateServiceW under Hyper-V (err={err})"); return; }
                        if (err == 1072)
                            throw new InvalidOperationException("A previous hypervisor driver service is marked for deletion. Please restart Windows and run the Elenx installer again.");
                        throw new InvalidOperationException($"Failed to create BlueStacksDrv_nxt kernel driver service (Win32 error {err}).");
                    }
                }
                log?.Invoke($"Created BlueStacksDrv_nxt binPath={ntImagePath}");
            }

            // Grant Interactive Users (IU) start/query access so unelevated HD-Player.exe OpenService(0xA0000000) succeeds
            var (sdExit, sdOut) = RunExeWithOutput("sc.exe",
                "sdset BlueStacksDrv_nxt D:(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;IU)(A;;CCLCSWLOCRRC;;;SU)(A;;CCLCSWRPWPDTLOCRRC;;;SY)(A;;CCDCLCSWRPWPDTLOCRSDRCWDWO;;;BA)",
                installDir, log);
            if (sdExit != 0 && !hyperVOn)
                throw new InvalidOperationException($"Failed to apply security DACL to BlueStacksDrv_nxt: {sdOut}");

            if (!StartServiceW(svc, 0, IntPtr.Zero))
            {
                int err = Marshal.GetLastWin32Error();
                if (err != 1056) // 1056 == ERROR_SERVICE_ALREADY_RUNNING
                {
                    log?.Invoke($"StartServiceW BlueStacksDrv_nxt failed err={err} (hyperVOn={hyperVOn})");
                    if (!hyperVOn)
                    {
                        throw new InvalidOperationException(
                            $"Hypervisor driver BstkDrv_nxt.sys could not start (Win32 error {err}). " +
                            "If Windows Core Isolation / Memory Integrity or an older BlueStacks driver lock is active, disable blocking or reboot and re-run setup.");
                    }
                }
            }
            if (QueryServiceStatus(svc, out var finalSt))
                log?.Invoke($"BlueStacksDrv_nxt state={finalSt.dwCurrentState} (RUNNING={finalSt.dwCurrentState == SERVICE_RUNNING})");
        }
        finally
        {
            if (svc != IntPtr.Zero) CloseServiceHandle(svc);
            CloseServiceHandle(scm);
        }
    }

    internal static void RegisterComComponents(string installDir, Action<string>? log)
    {
        string comReg = Path.Combine(installDir, "HD-ComRegistrar.exe");
        RunExe(comReg, "-unreg", ignoreError: true, log: log, workingDir: installDir);
        RunExe(Path.Combine(installDir, "BstkSVC.exe"), "/ReregServer", ignoreError: false, log: log, workingDir: installDir);
        RunExe("regsvr32.exe", $"/s \"{Path.Combine(installDir, "BstkC.dll")}\"", ignoreError: false, log: log, workingDir: installDir);
        RunExe("regsvr32.exe", $"/s \"{Path.Combine(installDir, "BstkProxyStub.dll")}\"", ignoreError: true, log: log, workingDir: installDir);
        RunExe(comReg, "-reg", ignoreError: false, log: log, workingDir: installDir);

        string? svcPath = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\CLSID\{b584bac7-d01f-49cf-a766-eb4c90cd3134}\LocalServer32")?.GetValue("")?.ToString();
        string? bstkCPath = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\CLSID\{fb47eee0-00a8-4471-8748-86ac04d3d34c}\InprocServer32")?.GetValue("")?.ToString();
        log?.Invoke($"COM check: BstkSVC={svcPath ?? "<missing>"} BstkC={bstkCPath ?? "<missing>"}");
        if (string.IsNullOrEmpty(svcPath) || !svcPath.Contains(installDir, StringComparison.OrdinalIgnoreCase) ||
            string.IsNullOrEmpty(bstkCPath) || !bstkCPath.Contains(installDir, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"COM registration did not bind to '{installDir}' (BstkSVC={svcPath}, BstkC={bstkCPath}).");
        }
    }

    private static void VerifyVmRegistrationAndFinalize(string installDir, string dataDir, string vmmgr, Action<string>? log)
    {
        var (listExit, listOut) = RunExeWithOutput(vmmgr, "list vms", installDir, log);
        var (infoExit, infoOut) = RunExeWithOutput(vmmgr, "showvminfo Pie64", installDir, log);
        StopEmulatorProcesses();
        if (listExit != 0 || infoExit != 0 || !listOut.Contains("Pie64", StringComparison.Ordinal))
            throw new InvalidOperationException($"Pie64 VM COM verification failed (listExit={listExit}, infoExit={infoExit}): {infoOut}");

        RunExe("icacls.exe", $"\"{dataDir}\" /grant *S-1-1-0:(OI)(CI)F /T /Q", ignoreError: true, log: log);
    }

    private static void WriteCleanUninstallerCopy(string srcExe, string dstExe)
    {
        var payload = PayloadReader.FindPayload();
        if (payload == null)
        {
            File.Copy(srcExe, dstExe, overwrite: true);
            return;
        }
        long exeLen = payload.Value.offset;
        using var src = new FileStream(srcExe, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var dst = new FileStream(dstExe, FileMode.Create, FileAccess.Write);
        byte[] buf = new byte[1024 * 1024];
        long rem = exeLen;
        while (rem > 0)
        {
            int r = src.Read(buf, 0, (int)Math.Min(buf.Length, rem));
            if (r <= 0) break;
            dst.Write(buf, 0, r);
            rem -= r;
        }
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
        string startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms));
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
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType == null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic sc = shell.CreateShortcut(lnkPath);
        sc.TargetPath = target;
        sc.Arguments = args;
        sc.WorkingDirectory = workDir;
        sc.IconLocation = iconPath;
        sc.Description = desc;
        sc.Save();
    }

    internal static void StopEmulatorProcesses()
    {
        var fgProcs = Process.GetProcessesByName("ElenxFrameGen");
        if (fgProcs.Length > 0)
        {
            try
            {
                string? fgExe = fgProcs[0].MainModule?.FileName;
                if (!string.IsNullOrEmpty(fgExe))
                    Process.Start(new ProcessStartInfo(fgExe, "--exit") { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(1200);
            }
            catch { }
            foreach (var p in fgProcs) { try { p.WaitForExit(600); p.Dispose(); } catch { } }
        }
        foreach (string procName in new[]
        {
            "HD-Player", "HD-MultiInstanceManager", "ElenxFrameGen", "BstkSVC", "BstkVMMgr", "BstkHeadless",
            "BlueStacksHelper", "BlueStacksAppplayerWeb", "HD-Agent", "BlueStacksServices",
            "HD-Adb", "HD-LogRotatorService", "BstkSDS"
        })
        {
            foreach (var p in Process.GetProcessesByName(procName))
            {
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }
        }
    }

    internal static void StopServiceIfExists(string svcName, Action<string>? log)
    {
        RunExe("sc.exe", $"stop {svcName}", ignoreError: true, log: log);
        for (int i = 0; i < 30; i++)
        {
            string q = RunExeCapture("sc.exe", $"query {svcName}");
            if (q.Contains("1060") || q.Contains("STOPPED") || q.Contains("does not exist")) break;
            System.Threading.Thread.Sleep(300);
        }
    }

    internal static void StopAndDeleteService(string svcName, Action<string>? log)
    {
        StopServiceIfExists(svcName, log);
        RunExe("sc.exe", $"delete {svcName}", ignoreError: true, log: log);
        for (int i = 0; i < 20; i++)
        {
            string q = RunExeCapture("sc.exe", $"query {svcName}");
            if (q.Contains("1060") || q.Contains("does not exist")) break;
            System.Threading.Thread.Sleep(300);
        }
    }

    internal static string RunExeCapture(string exe, string args, string? workingDir = null)
    {
        try
        {
            string? wd = workingDir ?? (Path.IsPathRooted(exe) ? Path.GetDirectoryName(exe) : null);
            var psi = new ProcessStartInfo(exe, args)
            {
                UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
                WorkingDirectory = wd ?? Environment.CurrentDirectory
            };
            using var p = Process.Start(psi);
            string s = p!.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(15000);
            return s;
        }
        catch (Exception ex) { return ex.Message; }
    }

    internal static (int exitCode, string output) RunExeWithOutput(string exe, string args, string? workingDir = null, Action<string>? log = null)
    {
        string? wd = workingDir ?? (Path.IsPathRooted(exe) ? Path.GetDirectoryName(exe) : null);
        var psi = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true,
            WorkingDirectory = wd ?? Environment.CurrentDirectory
        };
        using var p = Process.Start(psi)!;
        string stdout = p.StandardOutput.ReadToEnd();
        string stderr = p.StandardError.ReadToEnd();
        p.WaitForExit(25000);
        string combined = (stdout + "\n" + stderr).Trim();
        log?.Invoke($"CMD [{exe} {args}] exit={p.ExitCode} out={combined.Replace("\r\n", " | ").Replace("\n", " | ")}");
        return (p.ExitCode, combined);
    }

    internal static void RunExe(string exe, string args, bool ignoreError, Action<string>? log = null, string? workingDir = null)
    {
        try
        {
            var (exitCode, combined) = RunExeWithOutput(exe, args, workingDir, log);
            if (!ignoreError && exitCode != 0)
                throw new InvalidOperationException($"Command failed (exit={exitCode}): {exe} {args}\n{combined}");
        }
        catch (Exception ex)
        {
            log?.Invoke($"CMD [{exe} {args}] EXCEPTION={ex.Message}");
            if (!ignoreError) throw;
        }
    }

    private static void CopyDirectory(string sourceDir, string destDir, bool overwrite)
    {
        Directory.CreateDirectory(destDir);
        foreach (string file in Directory.GetFiles(sourceDir))
        {
            string dst = Path.Combine(destDir, Path.GetFileName(file));
            if (overwrite || !File.Exists(dst)) File.Copy(file, dst, overwrite: true);
        }
        foreach (string sub in Directory.GetDirectories(sourceDir))
        {
            CopyDirectory(sub, Path.Combine(destDir, Path.GetFileName(sub)), overwrite);
        }
    }
}

internal class UninstallForm : Form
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
        btnNo.Click += (_, _) => Close();
        btnYes.Click += (_, _) =>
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
        InstallerForm.StopEmulatorProcesses();

        string? installDir = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt")?.GetValue("InstallDir")?.ToString()?.TrimEnd('\\');
        string? dataDir = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt")?.GetValue("UserDefinedDir")?.ToString()?.TrimEnd('\\');
        if (string.IsNullOrEmpty(installDir))
            installDir = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Elenx")?.GetValue("InstallLocation")?.ToString()?.TrimEnd('\\');

        // Read backed-up pre-Elenx BlueStacks 5 registration (if any) BEFORE deleting keys
        string? origInstallDir = null, origDataDir = null, origLogDir = null, origUserDefinedDir = null;
        string? origUserGuid = null, origVersion = null, origCampaign = null, origApkProgId = null;
        int origIsUpgrade = 0;
        using (var bak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\ElenxBackup\BlueStacks_nxt"))
        {
            if (bak != null)
            {
                origInstallDir = bak.GetValue("InstallDir")?.ToString();
                origDataDir = bak.GetValue("DataDir")?.ToString();
                origLogDir = bak.GetValue("LogDir")?.ToString();
                origUserDefinedDir = bak.GetValue("UserDefinedDir")?.ToString();
                origUserGuid = bak.GetValue("USER_GUID")?.ToString();
                origVersion = bak.GetValue("Version")?.ToString();
                origCampaign = bak.GetValue("CampaignJson")?.ToString();
                origApkProgId = bak.GetValue("ApkProgId")?.ToString();
                origIsUpgrade = bak.GetValue("IsUpgrade") is int iu ? iu : 0;
            }
        }
        string? origInstTrim = origInstallDir?.TrimEnd('\\');
        string? origUdTrim = origUserDefinedDir?.TrimEnd('\\');
        string? origDataParent = string.IsNullOrEmpty(origDataDir) ? null : Directory.GetParent(origDataDir.TrimEnd('\\'))?.FullName?.TrimEnd('\\');
        bool canRestoreOriginal = !string.IsNullOrEmpty(origInstTrim)
            && !string.Equals(origInstTrim, installDir, StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(origInstTrim, "HD-Player.exe"))
            && File.Exists(Path.Combine(origInstTrim, "BstkDrv_nxt.sys"));

        if (!string.IsNullOrEmpty(installDir))
        {
            string comReg = Path.Combine(installDir, "HD-ComRegistrar.exe");
            if (File.Exists(comReg)) InstallerForm.RunExe(comReg, "-unreg", ignoreError: true);
        }
        InstallerForm.RunExe("netsh.exe", "advfirewall firewall delete rule name=\"Elenx App Player\"", ignoreError: true);
        InstallerForm.RunExe("netsh.exe", "advfirewall firewall delete rule name=\"ElenxWeb\"", ignoreError: true);

        if (canRestoreOriginal && origInstTrim != null)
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
            try { InstallerForm.InstallHypervisorDriver(origInstTrim, null, "BlueStacks Hypervisor_nxt"); } catch { }
            try { InstallerForm.ConfigureHyperVPermissions(origInstTrim, null); } catch { }
            try { InstallerForm.RegisterComComponents(origInstTrim, null); } catch { }
            try
            {
                using var ak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\.apk", true);
                if (ak != null)
                {
                    if (!string.IsNullOrEmpty(origApkProgId)) ak.SetValue("", origApkProgId);
                    else if (Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\BlueStacks.Apk") != null) ak.SetValue("", "BlueStacks.Apk");
                    else if (string.Equals(ak.GetValue("")?.ToString(), "Elenx.Apk", StringComparison.OrdinalIgnoreCase)) ak.DeleteValue("", false);
                }
            }
            catch { }
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\ElenxBackup", false); } catch { }
        }
        else
        {
            InstallerForm.StopAndDeleteService("BlueStacksDrv_nxt", null);
            try { Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\BlueStacks_nxt", false); } catch { }
            try
            {
                using var ak = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Classes\.apk", true);
                if (ak != null && string.Equals(ak.GetValue("")?.ToString(), "Elenx.Apk", StringComparison.OrdinalIgnoreCase))
                    ak.DeleteValue("", false);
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
            // Schedule self-delete after exit
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q \"{installDir}\"")
            {
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }
    }
}
