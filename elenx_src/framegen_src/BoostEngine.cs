using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace ElenxFrameGen
{
    internal enum PacingMode
    {
        MaxThroughput = 0,
        UltraPacing = 1,
        LowLatency = 2
    }

    internal sealed class EmuWindowInfo
    {
        public IntPtr Handle;
        public int Pid;
        public string ProcessName;
        public string Title;
        public int Width;
        public int Height;
    }

    internal sealed class FrameGenStateSnapshot
    {
        public bool IsActive;
        public PacingMode Mode = PacingMode.MaxThroughput;
        public int TargetFps = 240;
        public bool EmuHighPriority = true;
        public bool ForceMaxPotential = true;
        public bool GuardianEnabled = true;
        public int TrimPct = 90;
        public int CritPct = 95;
        public bool AdbTrimEnabled = true;
        public bool TrimBloatEnabled = true;

        public int BoostedThreads;
        public int BoostedProcesses;
        public double TimerResMs = 15.6;
        public bool IsAdmin;
        public bool AdbConnected;
        public bool AdbDisabledInConf;
        public string AdbEndpoint = "Standby";
        public ulong RamUsedMb;
        public ulong RamTotalMb;
        public uint RamLoadPct;
        public long EmuWorkingSetMb;
        public long TrimEvents;
        public long TotalTrimmedMb;
        public string LastActionText = "Standby (activates with FrameGen)";
        public List<EmuWindowInfo> Windows = new List<EmuWindowInfo>();
    }

    internal sealed class PersistedConfig
    {
        public bool IsActive { get; set; }
        public int Mode { get; set; }
        public int TargetFps { get; set; }
        public bool EmuHighPriority { get; set; }
        public bool ForceMaxPotential { get; set; }
        public bool GuardianEnabled { get; set; }
        public int TrimPct { get; set; }
        public int CritPct { get; set; }
        public bool AdbTrimEnabled { get; set; }
        public bool TrimBloatEnabled { get; set; }
    }

    internal sealed class BoostEngine : IDisposable
    {
        private readonly object _sync = new object();
        private readonly Action<string> _log;

        private bool _isActive;
        private PacingMode _mode = PacingMode.MaxThroughput;
        private int _targetFps = 240;
        private bool _emuHighPriority = true;
        private bool _forceMaxPotential = true;
        private bool _guardianEnabled = true;
        private int _trimPct = 90;
        private int _critPct = 95;
        private bool _adbTrimEnabled = true;
        private bool _trimBloatEnabled = true;

        private bool _timerSet;
        private double _currentTimerMs = 15.6;
        private IntPtr _avrtHandle = IntPtr.Zero;
        private Thread _workerThread;
        private volatile bool _stopRequested;

        private int _boostedThreads;
        private int _boostedProcesses;
        private bool _adbConnected;
        private bool _adbDisabledInConf;
        private string _adbEndpoint = "Standby (No Emu)";
        private long _trimEvents;
        private long _totalTrimmedMb;
        private string _lastActionText = "Standby (activates with FrameGen)";
        private DateTime _lastAutoTrimUtc = DateTime.MinValue;
        private DateTime _lastAdbCheckUtc = DateTime.MinValue;
        private DateTime _lastAdbApplyUtc = DateTime.MinValue;
        private string _lastAppliedAdbSig = "";

        private bool _hasSavedPowerScheme;
        private Guid _savedPowerScheme;
        private Guid _tempPowerScheme = Guid.Empty;
        private bool _hasTempPowerScheme;
        private readonly Dictionary<string, object> _savedHkcuGameDvr = new Dictionary<string, object>();
        private readonly Dictionary<string, object> _savedHklmKernel = new Dictionary<string, object>();
        private readonly HashSet<IntPtr> _adjustedWindows = new HashSet<IntPtr>();
        private bool _forceGpuRan;

        private static readonly string[] TargetProcessNames = new[]
        {
            "HD-Player", "BstkHeadless", "BstkSVC", "HD-Adb", "BlueStacksHelper", "BlueStacksAppplayerWeb"
        };

        private static readonly HashSet<string> ProtectedProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "idle", "system", "registry", "smss", "csrss", "wininit", "services", "lsass", "svchost",
            "dwm", "explorer", "audiodg", "conhost", "ctfmon", "fontdrvhost", "sihost", "taskhostw",
            "shellexperiencehost", "startmenuexperiencehost", "searchhost", "textinputhost", "runtimebroker",
            "memory compression", "msmpeng", "nissrv", "securityhealthservice", "spoolsv", "wlanext",
            "elenxframegen", "hd-player", "bstkheadless", "bstksvc", "bstkvmmgr", "hd-adb",
            "hd-multiinstancemanager", "bluestackshelper", "bluestacksappplayerweb", "hd-logrotatorservice"
        };

        public BoostEngine(Action<string> logger)
        {
            _log = logger ?? delegate { };
            LoadSettings();
            StartBackgroundMonitor();
        }

        public event Action StateChanged;

        private void RaiseStateChanged()
        {
            var h = StateChanged;
            if (h != null) h();
        }

        public string ResolveInstallDir()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt"))
                {
                    if (k != null)
                    {
                        string v = k.GetValue("InstallDir") as string;
                        if (!string.IsNullOrEmpty(v))
                        {
                            v = v.TrimEnd('\\');
                            if (Directory.Exists(v)) return v;
                        }
                    }
                }
            }
            catch { }

            string selfDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if (File.Exists(Path.Combine(selfDir, "HD-Adb.exe"))) return selfDir;
            if (Directory.Exists(@"C:\Program Files\Elenx") && File.Exists(@"C:\Program Files\Elenx\HD-Adb.exe"))
                return @"C:\Program Files\Elenx";
            if (Directory.Exists(@"C:\Program Files\BlueStacks_nxt") && File.Exists(@"C:\Program Files\BlueStacks_nxt\HD-Adb.exe"))
                return @"C:\Program Files\BlueStacks_nxt";
            return selfDir;
        }

        public string ResolveConfPath()
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\BlueStacks_nxt"))
                {
                    if (k != null)
                    {
                        string ud = k.GetValue("UserDefinedDir") as string;
                        if (!string.IsNullOrEmpty(ud))
                        {
                            string p = Path.Combine(ud.TrimEnd('\\'), "bluestacks.conf");
                            if (File.Exists(p)) return p;
                        }
                        string dd = k.GetValue("DataDir") as string;
                        if (!string.IsNullOrEmpty(dd))
                        {
                            string parent = Path.GetDirectoryName(dd.TrimEnd('\\'));
                            if (!string.IsNullOrEmpty(parent))
                            {
                                string p = Path.Combine(parent, "bluestacks.conf");
                                if (File.Exists(p)) return p;
                            }
                        }
                    }
                }
            }
            catch { }

            if (File.Exists(@"C:\ProgramData\Elenx\bluestacks.conf"))
                return @"C:\ProgramData\Elenx\bluestacks.conf";
            if (File.Exists(@"C:\ProgramData\BlueStacks_nxt\bluestacks.conf"))
                return @"C:\ProgramData\BlueStacks_nxt\bluestacks.conf";
            return @"C:\ProgramData\Elenx\bluestacks.conf";
        }

        private string GetStateFilePath()
        {
            string conf = ResolveConfPath();
            string dir = Path.GetDirectoryName(conf);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                return Path.Combine(dir, "elenx_framegen.json");
            string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Elenx");
            Directory.CreateDirectory(appData);
            return Path.Combine(appData, "elenx_framegen.json");
        }

        public void LoadSettings()
        {
            try
            {
                string path = GetStateFilePath();
                if (!File.Exists(path)) return;
                string json = File.ReadAllText(path, Encoding.UTF8);
                var ser = new JavaScriptSerializer();
                var cfg = ser.Deserialize<PersistedConfig>(json);
                if (cfg != null)
                {
                    if (Enum.IsDefined(typeof(PacingMode), cfg.Mode)) _mode = (PacingMode)cfg.Mode;
                    if (cfg.TargetFps >= 60 && cfg.TargetFps <= 400) _targetFps = cfg.TargetFps;
                    _emuHighPriority = cfg.EmuHighPriority;
                    _forceMaxPotential = cfg.ForceMaxPotential;
                    _guardianEnabled = cfg.GuardianEnabled;
                    if (cfg.TrimPct >= 65 && cfg.TrimPct <= 95) _trimPct = cfg.TrimPct;
                    if (cfg.CritPct >= 75 && cfg.CritPct <= 99) _critPct = Math.Max(_trimPct + 2, cfg.CritPct);
                    _adbTrimEnabled = cfg.AdbTrimEnabled;
                    _trimBloatEnabled = cfg.TrimBloatEnabled;
                }
            }
            catch { }
        }

        public void SaveSettings()
        {
            try
            {
                var cfg = new PersistedConfig
                {
                    IsActive = _isActive,
                    Mode = (int)_mode,
                    TargetFps = _targetFps,
                    EmuHighPriority = _emuHighPriority,
                    ForceMaxPotential = _forceMaxPotential,
                    GuardianEnabled = _guardianEnabled,
                    TrimPct = _trimPct,
                    CritPct = _critPct,
                    AdbTrimEnabled = _adbTrimEnabled,
                    TrimBloatEnabled = _trimBloatEnabled
                };
                string path = GetStateFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var ser = new JavaScriptSerializer();
                File.WriteAllText(path, ser.Serialize(cfg), new UTF8Encoding(false));
            }
            catch { }
        }

        public void Configure(PacingMode? mode, int? targetFps, bool? highPrio, bool? maxPotential,
                              bool? guardian, int? trimPct, int? critPct, bool? adbTrim, bool? trimBloat)
        {
            bool needReapply = false;
            lock (_sync)
            {
                if (mode.HasValue && _mode != mode.Value) { _mode = mode.Value; needReapply = true; }
                if (targetFps.HasValue && _targetFps != targetFps.Value) { _targetFps = targetFps.Value; needReapply = true; }
                if (highPrio.HasValue && _emuHighPriority != highPrio.Value) { _emuHighPriority = highPrio.Value; needReapply = true; }
                if (maxPotential.HasValue && _forceMaxPotential != maxPotential.Value) { _forceMaxPotential = maxPotential.Value; needReapply = true; }
                if (guardian.HasValue) _guardianEnabled = guardian.Value;
                if (trimPct.HasValue) _trimPct = Math.Max(65, Math.Min(95, trimPct.Value));
                if (critPct.HasValue) _critPct = Math.Max(_trimPct + 2, Math.Min(98, critPct.Value));
                if (adbTrim.HasValue) _adbTrimEnabled = adbTrim.Value;
                if (trimBloat.HasValue) _trimBloatEnabled = trimBloat.Value;
            }
            SaveSettings();
            if (_isActive && needReapply)
            {
                _lastAppliedAdbSig = "";
                ThreadPool.QueueUserWorkItem(delegate { ApplyAllActiveOptimizations(true); });
            }
            RaiseStateChanged();
        }

        public void Start(PacingMode? mode = null, int? targetFps = null)
        {
            lock (_sync)
            {
                if (mode.HasValue) _mode = mode.Value;
                if (targetFps.HasValue) _targetFps = targetFps.Value;
                if (_isActive)
                {
                    _lastAppliedAdbSig = "";
                    SaveSettings();
                    ThreadPool.QueueUserWorkItem(delegate { ApplyAllActiveOptimizations(true); });
                    RaiseStateChanged();
                    return;
                }
                _isActive = true;
                _lastActionText = "Active • Boosting emulator pipeline";
                SaveSettings();
            }

            _log(string.Format("Starting Elenx FrameGen: mode={0}, targetFps={1}", _mode, _targetFps));
            EnableHighResTimer();
            ApplyDwmMmcss();
            ApplyProcessAndThreadBoosts();
            ApplyWindowAttributesToEmulator();
            RaiseStateChanged();

            _lastAppliedAdbSig = "";
            ThreadPool.QueueUserWorkItem(delegate { ApplyAllActiveOptimizations(true); });
        }

        public void Stop()
        {
            lock (_sync)
            {
                if (!_isActive) return;
                _isActive = false;
                _lastActionText = "Standby (reverted cleanly)";
                SaveSettings();
            }

            _log("Stopping Elenx FrameGen and restoring system defaults...");
            DisableHighResTimer();
            RestoreDwmAndWindows();
            ResetEmulatorPrioritiesToBaseline();

            _boostedThreads = 0;
            _boostedProcesses = 0;
            RaiseStateChanged();

            ThreadPool.QueueUserWorkItem(delegate { RestoreSystemAndPowerTuning(); });
        }

        public void Toggle(PacingMode? mode = null, int? targetFps = null)
        {
            if (_isActive) Stop();
            else Start(mode, targetFps);
        }

        public void TriggerScan()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                DetectEmulatorWindows();
                CheckAdbStatus(true);
                if (_isActive) ApplyProcessAndThreadBoosts();
                RaiseStateChanged();
            });
        }

        public void RestartAdbServer()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                string adb = Path.Combine(ResolveInstallDir(), "HD-Adb.exe");
                if (!File.Exists(adb))
                {
                    _adbConnected = false;
                    _adbEndpoint = "HD-Adb.exe missing";
                    RaiseStateChanged();
                    return;
                }
                _adbEndpoint = "Restarting ADB...";
                RaiseStateChanged();
                RunToolCapture(adb, "kill-server", 3500);
                Thread.Sleep(250);
                RunToolCapture(adb, "start-server", 4500);
                CheckAdbStatus(true);
                if (_isActive && _adbConnected)
                {
                    _lastAppliedAdbSig = "";
                    ApplyAdbRuntimeBoosts();
                }
                RaiseStateChanged();
            });
        }

        public void RunManualTrim(bool includeAdb)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                ExecuteMemoryTrim(true, includeAdb && _adbTrimEnabled);
                RaiseStateChanged();
            });
        }

        private void StartBackgroundMonitor()
        {
            _workerThread = new Thread(MonitorLoop);
            _workerThread.IsBackground = true;
            _workerThread.Name = "ElenxFrameGenMonitor";
            _workerThread.Start();
        }

        private void MonitorLoop()
        {
            IntPtr pacingAvrt = IntPtr.Zero;
            uint taskIdx = 0;
            int tickCount = 0;

            while (!_stopRequested)
            {
                try
                {
                    tickCount++;
                    bool active = _isActive;

                    if (active)
                    {
                        if (pacingAvrt == IntPtr.Zero)
                        {
                            pacingAvrt = NativeMethods.AvSetMmThreadCharacteristicsW("Games", out taskIdx);
                            if (pacingAvrt != IntPtr.Zero)
                                NativeMethods.AvSetMmThreadPriority(pacingAvrt, 2);
                        }

                        if (_mode == PacingMode.UltraPacing)
                        {
                            // Keep DWM pacing lock without burning CPU
                            NativeMethods.DwmFlush();
                        }

                        if (tickCount % 5 == 0)
                        {
                            ApplyProcessAndThreadBoosts();
                            ApplyWindowAttributesToEmulator();
                        }

                        int adbIntervalSec = (_adbConnected ? 8 : 4);
                        if ((DateTime.UtcNow - _lastAdbCheckUtc).TotalSeconds >= adbIntervalSec)
                        {
                            bool prevAdb = _adbConnected;
                            CheckAdbStatus(!_adbConnected);
                            if (_adbConnected && (!prevAdb || (DateTime.UtcNow - _lastAdbApplyUtc).TotalSeconds >= 20))
                                ApplyAdbRuntimeBoosts();
                        }

                        if (_guardianEnabled)
                        {
                            EvaluateMemoryGuardian();
                        }
                    }
                    else
                    {
                        if (pacingAvrt != IntPtr.Zero)
                        {
                            NativeMethods.AvRevertMmThreadCharacteristics(pacingAvrt);
                            pacingAvrt = IntPtr.Zero;
                        }
                        if (tickCount % 8 == 0)
                            CheckAdbStatus(!_adbConnected);
                    }

                    if (tickCount % 4 == 0)
                    {
                        uint qMin, qMax, qCur;
                        if (NativeMethods.NtQueryTimerResolution(out qMin, out qMax, out qCur) == 0 && qCur > 0)
                            _currentTimerMs = Math.Round(qCur / 10000.0, 2);
                        RaiseStateChanged();
                    }
                }
                catch { }

                Thread.Sleep(_isActive && _mode == PacingMode.UltraPacing ? 8 : 500);
            }

            if (pacingAvrt != IntPtr.Zero)
                NativeMethods.AvRevertMmThreadCharacteristics(pacingAvrt);
        }

        private void ApplyAllActiveOptimizations(bool syncConfAndAdb)
        {
            try
            {
                if (!_isActive) return;
                ApplyProcessAndThreadBoosts();
                ApplyWindowAttributesToEmulator();
                if (syncConfAndAdb)
                {
                    ApplyGpuPreferencesOnce();
                    if (_forceMaxPotential && !_hasTempPowerScheme)
                        ApplySystemAndPowerTuning();
                    UpdateBlueStacksConfFps();
                    CheckAdbStatus(true);
                    ApplyAdbRuntimeBoosts();
                }
                RaiseStateChanged();
            }
            catch (Exception ex)
            {
                _log("ApplyAllActiveOptimizations error: " + ex.Message);
            }
        }

        private void EnableHighResTimer()
        {
            try
            {
                // Disable Windows 11 background timer resolution throttling + EcoQoS on self so 0.5ms sticks even in tray
                IntPtr self = Process.GetCurrentProcess().Handle;
                var pt = new NativeMethods.PROCESS_POWER_THROTTLING_STATE
                {
                    Version = NativeMethods.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                    ControlMask = NativeMethods.PROCESS_POWER_THROTTLING_EXECUTION_SPEED | NativeMethods.PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION,
                    StateMask = 0
                };
                if (!NativeMethods.SetProcessInformation(self, NativeMethods.ProcessPowerThrottling, ref pt,
                    Marshal.SizeOf(typeof(NativeMethods.PROCESS_POWER_THROTTLING_STATE))))
                {
                    pt.ControlMask = NativeMethods.PROCESS_POWER_THROTTLING_EXECUTION_SPEED;
                    NativeMethods.SetProcessInformation(self, NativeMethods.ProcessPowerThrottling, ref pt,
                        Marshal.SizeOf(typeof(NativeMethods.PROCESS_POWER_THROTTLING_STATE)));
                }

                // Call timeBeginPeriod(1) FIRST so NtSetTimerResolution(5000) takes final precedence per-process on Win10 2004+/Win11
                NativeMethods.timeBeginPeriod(1);
                uint cur;
                int st = NativeMethods.NtSetTimerResolution(5000, true, out cur);
                uint qMin, qMax, qCur;
                NativeMethods.NtQueryTimerResolution(out qMin, out qMax, out qCur);
                _timerSet = true;
                _currentTimerMs = (qCur > 0) ? Math.Round(qCur / 10000.0, 2) : (cur > 0 ? Math.Round(cur / 10000.0, 2) : 0.5);
                _log(string.Format("Timer resolution enabled: {0:0.00} ms (st=0x{1:X}, qCur={2})", _currentTimerMs, st, qCur));
            }
            catch (Exception ex)
            {
                _log("EnableHighResTimer warning: " + ex.Message);
            }
        }

        private void DisableHighResTimer()
        {
            if (!_timerSet) return;
            try
            {
                uint cur;
                NativeMethods.NtSetTimerResolution(5000, false, out cur);
                NativeMethods.timeEndPeriod(1);
                _timerSet = false;
                _currentTimerMs = cur > 0 ? Math.Round(cur / 10000.0, 1) : 15.6;
            }
            catch { }
        }

        private void ApplyDwmMmcss()
        {
            try
            {
                NativeMethods.DwmEnableMMCSS(true);
                uint idx;
                if (_avrtHandle == IntPtr.Zero)
                    _avrtHandle = NativeMethods.AvSetMmThreadCharacteristicsW("Games", out idx);
            }
            catch { }
        }

        private void RestoreDwmAndWindows()
        {
            try
            {
                if (_avrtHandle != IntPtr.Zero)
                {
                    NativeMethods.AvRevertMmThreadCharacteristics(_avrtHandle);
                    _avrtHandle = IntPtr.Zero;
                }
                int zero = 0;
                foreach (var hwnd in _adjustedWindows)
                {
                    try { NativeMethods.DwmSetWindowAttribute(hwnd, NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED, ref zero, 4); }
                    catch { }
                }
                _adjustedWindows.Clear();
            }
            catch { }
        }

        private void ApplyWindowAttributesToEmulator()
        {
            int one = 1;
            var wins = DetectEmulatorWindows();
            foreach (var w in wins)
            {
                try
                {
                    if (NativeMethods.DwmSetWindowAttribute(w.Handle, NativeMethods.DWMWA_TRANSITIONS_FORCEDISABLED, ref one, 4) == 0)
                        _adjustedWindows.Add(w.Handle);
                }
                catch { }
            }
        }

        private void ApplyGpuPreferencesOnce()
        {
            try
            {
                string inst = ResolveInstallDir();
                var exePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string exeName in new[] { "HD-Player.exe", "BstkHeadless.exe" })
                {
                    string p = Path.Combine(inst, exeName);
                    if (File.Exists(p)) exePaths.Add(p);
                }
                foreach (string pname in new[] { "HD-Player", "BstkHeadless" })
                {
                    foreach (var p in Process.GetProcessesByName(pname))
                    {
                        try
                        {
                            string fn = p.MainModule != null ? p.MainModule.FileName : null;
                            if (!string.IsNullOrEmpty(fn) && File.Exists(fn)) exePaths.Add(fn);
                        }
                        catch { }
                        finally { p.Dispose(); }
                    }
                }
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\DirectX\UserGpuPreferences"))
                {
                    if (k != null)
                    {
                        foreach (string ep in exePaths)
                            k.SetValue(ep, "GpuPreference=2;", RegistryValueKind.String);
                    }
                }
                if (!_forceGpuRan)
                {
                    string fg = Path.Combine(inst, "HD-ForceGPU.exe");
                    if (File.Exists(fg))
                    {
                        RunToolCapture(fg, string.Format("1 \"{0}\"", inst), 4000);
                        _forceGpuRan = true;
                    }
                }
            }
            catch (Exception ex)
            {
                _log("ApplyGpuPreferences warning: " + ex.Message);
            }
        }

        private void ApplySystemAndPowerTuning()
        {
            try
            {
                // Clean up any orphaned Elenx FrameGen Boost schemes and ensure _savedPowerScheme isn't itself our temp scheme
                string listOut = RunToolCapture("powercfg.exe", "/list", 2500);
                Guid? fallbackBase = null;
                var oldTemps = new List<string>();
                foreach (Match lm in Regex.Matches(listOut, @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\s+\(([^)]+)\)"))
                {
                    string g = lm.Groups[1].Value;
                    string nm = lm.Groups[2].Value.Trim();
                    if (nm.Equals("Elenx FrameGen Boost", StringComparison.OrdinalIgnoreCase))
                        oldTemps.Add(g);
                    else if (!fallbackBase.HasValue && (nm.IndexOf("Balanced", StringComparison.OrdinalIgnoreCase) >= 0 || nm.IndexOf("High performance", StringComparison.OrdinalIgnoreCase) >= 0))
                        fallbackBase = new Guid(g);
                }

                IntPtr ptr;
                if (NativeMethods.PowerGetActiveScheme(IntPtr.Zero, out ptr) == 0 && ptr != IntPtr.Zero)
                {
                    _savedPowerScheme = (Guid)Marshal.PtrToStructure(ptr, typeof(Guid));
                    _hasSavedPowerScheme = true;
                    NativeMethods.LocalFree(ptr);

                    if (oldTemps.Contains(_savedPowerScheme.ToString("D")) && fallbackBase.HasValue)
                        _savedPowerScheme = fallbackBase.Value;
                    foreach (string ot in oldTemps)
                    {
                        if (!ot.Equals(_savedPowerScheme.ToString("D"), StringComparison.OrdinalIgnoreCase))
                            RunToolCapture("powercfg.exe", "/delete " + ot, 2000);
                    }

                    // Create temporary unparked high-performance plan (works on Modern Standby laptops + desktops)
                    string dupOut = RunToolCapture("powercfg.exe", "/duplicatescheme " + _savedPowerScheme.ToString("D"), 3000);
                    Match gm = Regex.Match(dupOut, @"([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
                    if (gm.Success)
                    {
                        _tempPowerScheme = new Guid(gm.Groups[1].Value);
                        _hasTempPowerScheme = true;
                        string tid = _tempPowerScheme.ToString("D");
                        string batch = string.Format(
                            "/c powercfg /changename {0} \"Elenx FrameGen Boost\" & " +
                            "powercfg /setacvalueindex {0} SUB_PROCESSOR PROCTHROTTLEMIN 100 & " +
                            "powercfg /setdcvalueindex {0} SUB_PROCESSOR PROCTHROTTLEMIN 100 & " +
                            "powercfg /setacvalueindex {0} SUB_PROCESSOR PROCTHROTTLEMAX 100 & " +
                            "powercfg /setacvalueindex {0} SUB_PROCESSOR CPMINCORES 100 & " +
                            "powercfg /setdcvalueindex {0} SUB_PROCESSOR CPMINCORES 100 & " +
                            "powercfg /setacvalueindex {0} SUB_PROCESSOR PERFBOOSTMODE 2 & " +
                            "powercfg /setdcvalueindex {0} SUB_PROCESSOR PERFBOOSTMODE 2 & " +
                            "powercfg /setacvalueindex {0} SUB_PCIEXPRESS ASPM 0 & " +
                            "powercfg /setactive {0}", tid);
                        RunToolCapture("cmd.exe", batch, 5000);
                        Guid tg = _tempPowerScheme;
                        NativeMethods.PowerSetActiveScheme(IntPtr.Zero, ref tg);
                    }
                    else
                    {
                        Guid highPerf = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                        uint rc = NativeMethods.PowerSetActiveScheme(IntPtr.Zero, ref highPerf);
                        if (rc != 0)
                            RunToolCapture("powercfg.exe", "/setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", 2500);
                    }
                }
            }
            catch { }

            // HKCU GameDVR & Fullscreen Optimizations tuning (reversible)
            try
            {
                using (var gcs = Registry.CurrentUser.CreateSubKey(@"System\GameConfigStore"))
                {
                    if (gcs != null)
                    {
                        SaveAndSetReg(gcs, "GameDVR_Enabled", 0, RegistryValueKind.DWord, _savedHkcuGameDvr, "GameConfigStore");
                        SaveAndSetReg(gcs, "GameDVR_FSEBehavior", 2, RegistryValueKind.DWord, _savedHkcuGameDvr, "GameConfigStore");
                        SaveAndSetReg(gcs, "GameDVR_FSEBehaviorMode", 2, RegistryValueKind.DWord, _savedHkcuGameDvr, "GameConfigStore");
                        SaveAndSetReg(gcs, "GameDVR_HonorUserFSEBehaviorMode", 1, RegistryValueKind.DWord, _savedHkcuGameDvr, "GameConfigStore");
                        SaveAndSetReg(gcs, "GameDVR_DXGIHonorFSEWindowsCompatible", 1, RegistryValueKind.DWord, _savedHkcuGameDvr, "GameConfigStore");
                        SaveAndSetReg(gcs, "GameDVR_EFSEFeatureFlags", 0, RegistryValueKind.DWord, _savedHkcuGameDvr, "GameConfigStore");
                    }
                }
            }
            catch { }

            // HKLM MMCSS, HAGS & Scheduler keys (when admin rights available, cleanly reverted on Stop)
            try
            {
                using (var gd = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", true))
                {
                    if (gd != null)
                        SaveAndSetReg(gd, "HwSchMode", 2, RegistryValueKind.DWord, _savedHklmKernel, "GraphicsDrivers");
                }
                using (var pc = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\PriorityControl", true))
                {
                    if (pc != null)
                        SaveAndSetReg(pc, "Win32PrioritySeparation", 0x26, RegistryValueKind.DWord, _savedHklmKernel, "PriorityControl");
                }
                using (var sm = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", true))
                {
                    if (sm != null)
                        SaveAndSetReg(sm, "GlobalTimerResolutionRequests", 1, RegistryValueKind.DWord, _savedHklmKernel, "Kernel");
                }
                using (var mm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", true))
                {
                    if (mm != null)
                    {
                        SaveAndSetReg(mm, "SystemResponsiveness", 0, RegistryValueKind.DWord, _savedHklmKernel, "MMCSS");
                        SaveAndSetReg(mm, "NetworkThrottlingIndex", unchecked((int)0xffffffff), RegistryValueKind.DWord, _savedHklmKernel, "MMCSS");
                    }
                }
                using (var gm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", true))
                {
                    if (gm != null)
                    {
                        SaveAndSetReg(gm, "GPU Priority", 8, RegistryValueKind.DWord, _savedHklmKernel, "GamesTask");
                        SaveAndSetReg(gm, "Priority", 6, RegistryValueKind.DWord, _savedHklmKernel, "GamesTask");
                        SaveAndSetReg(gm, "Scheduling Category", "High", RegistryValueKind.String, _savedHklmKernel, "GamesTask");
                        SaveAndSetReg(gm, "SFIO Priority", "High", RegistryValueKind.String, _savedHklmKernel, "GamesTask");
                    }
                }
            }
            catch { }
        }

        private static void SaveAndSetReg(RegistryKey key, string name, object val, RegistryValueKind kind,
                                          Dictionary<string, object> backup, string prefix)
        {
            string bKey = prefix + "::" + name;
            if (!backup.ContainsKey(bKey))
            {
                object existing = key.GetValue(name, null);
                backup[bKey] = existing;
            }
            key.SetValue(name, val, kind);
        }

        private void RestoreSystemAndPowerTuning()
        {
            try
            {
                if (_hasSavedPowerScheme)
                {
                    Guid g = _savedPowerScheme;
                    if (NativeMethods.PowerSetActiveScheme(IntPtr.Zero, ref g) != 0)
                        RunToolCapture("powercfg.exe", "/setactive " + g.ToString("D"), 2500);
                    _hasSavedPowerScheme = false;
                }
                if (_hasTempPowerScheme)
                {
                    RunToolCapture("powercfg.exe", "/delete " + _tempPowerScheme.ToString("D"), 2500);
                    _hasTempPowerScheme = false;
                    _tempPowerScheme = Guid.Empty;
                }
            }
            catch { }

            try
            {
                using (var gcs = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore", true))
                {
                    if (gcs != null) RestoreRegGroup(gcs, _savedHkcuGameDvr, "GameConfigStore");
                }
                _savedHkcuGameDvr.Clear();
            }
            catch { }

            try
            {
                RestoreHklmSub(@"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "GraphicsDrivers");
                RestoreHklmSub(@"SYSTEM\CurrentControlSet\Control\PriorityControl", "PriorityControl");
                RestoreHklmSub(@"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "Kernel");
                RestoreHklmSub(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile", "MMCSS");
                RestoreHklmSub(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile\Tasks\Games", "GamesTask");
                _savedHklmKernel.Clear();
            }
            catch { }
        }

        private void RestoreHklmSub(string subKeyPath, string prefix)
        {
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(subKeyPath, true))
                {
                    if (k != null) RestoreRegGroup(k, _savedHklmKernel, prefix);
                }
            }
            catch { }
        }

        private static void RestoreRegGroup(RegistryKey key, Dictionary<string, object> backup, string prefix)
        {
            string tag = prefix + "::";
            foreach (var kv in backup)
            {
                if (!kv.Key.StartsWith(tag, StringComparison.Ordinal)) continue;
                string name = kv.Key.Substring(tag.Length);
                if (kv.Value == null)
                {
                    try { key.DeleteValue(name, false); } catch { }
                }
                else
                {
                    key.SetValue(name, kv.Value);
                }
            }
        }

        private void ApplyProcessAndThreadBoosts()
        {
            int procCount = 0;
            int threadCount = 0;
            bool highPrio = _emuHighPriority;
            int threadTargetPrio = (_mode == PacingMode.MaxThroughput)
                ? NativeMethods.THREAD_PRIORITY_HIGHEST
                : NativeMethods.THREAD_PRIORITY_ABOVE_NORMAL;

            foreach (string procName in TargetProcessNames)
            {
                Process[] procs = Process.GetProcessesByName(procName);
                foreach (var p in procs)
                {
                    try
                    {
                        IntPtr hProc = NativeMethods.OpenProcess(
                            NativeMethods.PROCESS_SET_INFORMATION | NativeMethods.PROCESS_QUERY_INFORMATION, false, p.Id);
                        if (hProc != IntPtr.Zero)
                        {
                            try
                            {
                                procCount++;
                                if (highPrio)
                                {
                                    NativeMethods.SetPriorityClass(hProc, NativeMethods.HIGH_PRIORITY_CLASS);
                                    NativeMethods.SetProcessPriorityBoost(hProc, false);
                                    IntPtr procAff, sysAff;
                                    if (NativeMethods.GetProcessAffinityMask(hProc, out procAff, out sysAff) && sysAff != IntPtr.Zero)
                                        NativeMethods.SetProcessAffinityMask(hProc, sysAff);
                                }

                                // Memory Priority Normal (5) to prevent background page demotion
                                int memPrio = 5;
                                NativeMethods.SetProcessInformation(hProc, 0, ref memPrio, 4);

                                // Disable EcoQoS + Timer Resolution throttling (with Win10 fallback)
                                var pt = new NativeMethods.PROCESS_POWER_THROTTLING_STATE
                                {
                                    Version = NativeMethods.PROCESS_POWER_THROTTLING_CURRENT_VERSION,
                                    ControlMask = NativeMethods.PROCESS_POWER_THROTTLING_EXECUTION_SPEED | NativeMethods.PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION,
                                    StateMask = 0
                                };
                                if (!NativeMethods.SetProcessInformation(
                                    hProc, NativeMethods.ProcessPowerThrottling, ref pt,
                                    Marshal.SizeOf(typeof(NativeMethods.PROCESS_POWER_THROTTLING_STATE))))
                                {
                                    pt.ControlMask = NativeMethods.PROCESS_POWER_THROTTLING_EXECUTION_SPEED;
                                    NativeMethods.SetProcessInformation(
                                        hProc, NativeMethods.ProcessPowerThrottling, ref pt,
                                        Marshal.SizeOf(typeof(NativeMethods.PROCESS_POWER_THROTTLING_STATE)));
                                }

                                // High I/O Priority (2 = Normal, 3 = High) & Page Priority 5
                                int ioPrio = highPrio ? 3 : 2;
                                if (NativeMethods.NtSetInformationProcess(hProc, NativeMethods.ProcessIoPriority, ref ioPrio, 4) != 0 && ioPrio == 3)
                                {
                                    ioPrio = 2;
                                    NativeMethods.NtSetInformationProcess(hProc, NativeMethods.ProcessIoPriority, ref ioPrio, 4);
                                }
                                int pagePrio = 5;
                                NativeMethods.NtSetInformationProcess(hProc, NativeMethods.ProcessPagePriority, ref pagePrio, 4);

                                // GPU Realtime Priority (4 = RealTime)
                                NativeMethods.D3DKMTSetProcessSchedulingPriorityClass(hProc, 4);
                            }
                            finally
                            {
                                NativeMethods.CloseHandle(hProc);
                            }
                        }

                        if (procName.Equals("HD-Player", StringComparison.OrdinalIgnoreCase) ||
                            procName.Equals("BstkHeadless", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (ProcessThread t in p.Threads)
                            {
                                IntPtr hT = NativeMethods.OpenThread(
                                    NativeMethods.THREAD_SET_INFORMATION | NativeMethods.THREAD_QUERY_INFORMATION, false, (uint)t.Id);
                                if (hT != IntPtr.Zero)
                                {
                                    try
                                    {
                                        if (NativeMethods.SetThreadPriority(hT, threadTargetPrio))
                                            threadCount++;
                                        NativeMethods.SetThreadPriorityBoost(hT, false);
                                    }
                                    finally
                                    {
                                        NativeMethods.CloseHandle(hT);
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }

            _boostedProcesses = procCount;
            _boostedThreads = threadCount;
        }

        private void ResetEmulatorPrioritiesToBaseline()
        {
            foreach (string procName in TargetProcessNames)
            {
                foreach (var p in Process.GetProcessesByName(procName))
                {
                    try
                    {
                        IntPtr hProc = NativeMethods.OpenProcess(
                            NativeMethods.PROCESS_SET_INFORMATION | NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                        if (hProc != IntPtr.Zero)
                        {
                            try
                            {
                                uint basePrio = procName.Equals("HD-Player", StringComparison.OrdinalIgnoreCase)
                                    ? NativeMethods.ABOVE_NORMAL_PRIORITY_CLASS
                                    : NativeMethods.NORMAL_PRIORITY_CLASS;
                                NativeMethods.SetPriorityClass(hProc, basePrio);
                                int ioPrio = 2;
                                NativeMethods.NtSetInformationProcess(hProc, NativeMethods.ProcessIoPriority, ref ioPrio, 4);
                            }
                            finally { NativeMethods.CloseHandle(hProc); }
                        }

                        if (procName.Equals("HD-Player", StringComparison.OrdinalIgnoreCase) ||
                            procName.Equals("BstkHeadless", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (ProcessThread t in p.Threads)
                            {
                                IntPtr hT = NativeMethods.OpenThread(NativeMethods.THREAD_SET_INFORMATION, false, (uint)t.Id);
                                if (hT != IntPtr.Zero)
                                {
                                    try { NativeMethods.SetThreadPriority(hT, NativeMethods.THREAD_PRIORITY_NORMAL); }
                                    finally { NativeMethods.CloseHandle(hT); }
                                }
                            }
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
        }

        private void UpdateBlueStacksConfFps()
        {
            try
            {
                string confPath = ResolveConfPath();
                if (!File.Exists(confPath)) return;
                string txt = File.ReadAllText(confPath, Encoding.UTF8);
                string fpsStr = _targetFps.ToString();

                string updated = Regex.Replace(txt, @"^(bst\.instance\.[^.=]+\.enable_high_fps)=.*$", "$1=\"1\"", RegexOptions.Multiline);
                updated = Regex.Replace(updated, @"^(bst\.instance\.[^.=]+\.enable_vsync)=.*$", "$1=\"0\"", RegexOptions.Multiline);
                updated = Regex.Replace(updated, @"^(bst\.instance\.[^.=]+\.max_fps)=.*$", "$1=\"" + fpsStr + "\"", RegexOptions.Multiline);
                updated = Regex.Replace(updated, @"^(bst\.prefer_dedicated_gpu)=.*$", "$1=\"1\"", RegexOptions.Multiline);
                if (updated != txt)
                    File.WriteAllText(confPath, updated, new UTF8Encoding(false));
            }
            catch { }
        }

        private bool IsAdbAccessEnabledInConf()
        {
            try
            {
                string confPath = ResolveConfPath();
                if (!File.Exists(confPath)) return false;
                string txt = File.ReadAllText(confPath, Encoding.UTF8);
                Match m = Regex.Match(txt, @"^bst\.enable_adb_access=""([^""]*)""", RegexOptions.Multiline);
                if (m.Success)
                    return m.Groups[1].Value.Trim() == "1";
            }
            catch { }
            return false;
        }

        private List<string> DiscoverAdbTargets()
        {
            var ports = new List<string>();
            try
            {
                string confPath = ResolveConfPath();
                if (File.Exists(confPath))
                {
                    string txt = File.ReadAllText(confPath, Encoding.UTF8);
                    foreach (Match m in Regex.Matches(txt, @"bst\.instance\.[^=]+\.(?:status\.)?adb_port=""(\d+)"""))
                    {
                        string ep = "127.0.0.1:" + m.Groups[1].Value;
                        if (!ports.Contains(ep)) ports.Add(ep);
                    }
                }
            }
            catch { }
            if (!ports.Contains("127.0.0.1:5555")) ports.Add("127.0.0.1:5555");
            return ports;
        }

        private bool IsAnyEmulatorProcessRunning()
        {
            foreach (string name in new[] { "HD-Player", "BstkHeadless" })
            {
                Process[] ps = Process.GetProcessesByName(name);
                bool any = ps.Length > 0;
                foreach (var p in ps) p.Dispose();
                if (any) return true;
            }
            return false;
        }

        private void CheckAdbStatus(bool reconnectIfNeeded)
        {
            _lastAdbCheckUtc = DateTime.UtcNow;
            string adb = Path.Combine(ResolveInstallDir(), "HD-Adb.exe");
            if (!File.Exists(adb))
            {
                _adbConnected = false;
                _adbDisabledInConf = false;
                _adbEndpoint = "No HD-Adb";
                return;
            }

            if (!IsAnyEmulatorProcessRunning())
            {
                _adbConnected = false;
                _adbDisabledInConf = false;
                _adbEndpoint = "Standby (No Emu)";
                return;
            }

            // Respect user's Android Debug Bridge (ADB) toggle in Elenx Settings — NEVER show fake connected!
            if (!IsAdbAccessEnabledInConf())
            {
                if (_adbConnected || _adbEndpoint.IndexOf("CONNECTED", StringComparison.OrdinalIgnoreCase) >= 0)
                    RunToolCapture(adb, "disconnect", 1500);
                _adbConnected = false;
                _adbDisabledInConf = true;
                _adbEndpoint = "OFF (Enable in Settings)";
                return;
            }
            _adbDisabledInConf = false;

            string outDevices = RunToolCapture(adb, "devices", 5500);
            string readyDev = ParseOnlineAdbDevice(outDevices);
            if (string.IsNullOrEmpty(readyDev) && reconnectIfNeeded)
            {
                foreach (string ep in DiscoverAdbTargets())
                {
                    RunToolCapture(adb, "connect " + ep, 4000);
                }
                outDevices = RunToolCapture(adb, "devices", 4500);
                readyDev = ParseOnlineAdbDevice(outDevices);
            }

            if (!string.IsNullOrEmpty(readyDev))
            {
                int pingRc;
                string pingOut = RunToolCaptureEx(adb, string.Format("-s {0} shell echo ELENX_ADB_OK", readyDev), 3500, out pingRc);
                if (pingRc == 0 && pingOut.IndexOf("ELENX_ADB_OK", StringComparison.Ordinal) >= 0)
                {
                    _adbConnected = true;
                    _adbEndpoint = readyDev;
                    return;
                }
            }

            _adbConnected = false;
            _adbEndpoint = "Connecting ADB...";
        }

        private static string ParseOnlineAdbDevice(string output)
        {
            if (string.IsNullOrEmpty(output)) return null;
            string fallback = null;
            foreach (string rawLine in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (line.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase)) continue;
                var parts = Regex.Split(line, @"\s+");
                if (parts.Length >= 2 && parts[1].Equals("device", StringComparison.OrdinalIgnoreCase))
                {
                    if (parts[0].StartsWith("127.0.0.1:", StringComparison.OrdinalIgnoreCase))
                        return parts[0];
                    if (fallback == null) fallback = parts[0];
                }
            }
            return fallback;
        }

        private void ApplyAdbRuntimeBoosts()
        {
            if (_adbDisabledInConf || !IsAdbAccessEnabledInConf())
            {
                _lastActionText = string.Format("Boosted ({0} • {1} FPS • ADB OFF in Settings)", _mode, _targetFps);
                return;
            }
            string adb = Path.Combine(ResolveInstallDir(), "HD-Adb.exe");
            if (!File.Exists(adb) || !_adbConnected || string.IsNullOrEmpty(_adbEndpoint))
            {
                _lastActionText = string.Format("Boosted ({0} • {1} FPS • Windows/GPU only)", _mode, _targetFps);
                return;
            }

            string sig = string.Format("{0}:{1}:{2}", _adbEndpoint, _targetFps, (int)_mode);
            _lastAdbApplyUtc = DateTime.UtcNow;
            bool fullApply = !sig.Equals(_lastAppliedAdbSig, StringComparison.Ordinal);

            string fpsStr = _targetFps.ToString();
            string latch = (_mode == PacingMode.UltraPacing) ? "0" : "1";
            string backp = (_mode == PacingMode.UltraPacing) ? "0" : "1";
            string swapInt = (_mode == PacingMode.LowLatency || _mode == PacingMode.MaxThroughput) ? "0" : "1";

            var sb = new StringBuilder();
            sb.Append("cmd thermalservice override-status 0 >/dev/null 2>&1; ");
            sb.Append("cmd power set-fixed-performance-mode-enabled true >/dev/null 2>&1; ");
            sb.Append("settings put global low_power 0; ");
            sb.Append("settings put global game_mode_enabled true; ");
            sb.Append("settings put secure game_mode_enabled 1; ");
            sb.Append("settings put global peak_refresh_rate ").Append(fpsStr).Append("; ");
            sb.Append("settings put global min_refresh_rate ").Append(fpsStr).Append("; ");
            sb.Append("settings put global user_refresh_rate ").Append(fpsStr).Append("; ");
            sb.Append("settings put global gamemode_fps ").Append(fpsStr).Append("; ");
            sb.Append("settings put global game_mode_max_framerate ").Append(fpsStr).Append("; ");
            sb.Append("settings put system peak_refresh_rate ").Append(fpsStr).Append("; ");
            sb.Append("settings put system min_refresh_rate ").Append(fpsStr).Append("; ");
            sb.Append("settings put system user_refresh_rate ").Append(fpsStr).Append("; ");
            sb.Append("setprop persist.sys.NV_FPSLIMIT ").Append(fpsStr).Append("; ");
            sb.Append("setprop debug.sf.frame_rate_multiple_threshold ").Append(fpsStr).Append("; ");
            sb.Append("setprop debug.egl.swapinterval ").Append(swapInt).Append("; ");
            sb.Append("setprop debug.hwui.disable_vsync true; ");
            sb.Append("setprop debug.cpurend.vsync false; ");
            sb.Append("setprop debug.gpurend.vsync false; ");
            sb.Append("setprop ro.surface_flinger.running_without_sync 1; ");
            sb.Append("setprop debug.sf.highfps 1; ");
            sb.Append("setprop debug.sf.enable_hwc_vds 1; ");
            sb.Append("setprop debug.egl.buffcount 4; ");
            sb.Append("setprop persist.sys.ui.touch_delay 0; ");
            sb.Append("setprop debug.sf.latch_unsignaled ").Append(latch).Append("; ");
            sb.Append("setprop debug.sf.disable_backpressure ").Append(backp).Append("; ");
            sb.Append("setprop windowsmgr.max_events_per_sec 1000; ");

            if (_mode == PacingMode.LowLatency)
            {
                sb.Append("setprop ro.surface_flinger.vsync_event_phase_offset_ns 0; ");
                sb.Append("setprop ro.surface_flinger.vsync_sf_event_phase_offset_ns 0; ");
            }

            if (fullApply)
            {
                sb.Append("settings put global window_animation_scale 0; ");
                sb.Append("settings put global transition_animation_scale 0; ");
                sb.Append("settings put global animator_duration_scale 0; ");
                foreach (string pkg in new[] { "com.dts.freefireth", "com.dts.freefiremax", "com.dts.freefireindia" })
                {
                    sb.Append("cmd game mode performance ").Append(pkg).Append(" >/dev/null 2>&1; ");
                    sb.Append("dumpsys deviceidle whitelist +").Append(pkg).Append(" >/dev/null 2>&1; ");
                }
            }

            string arg = string.Format("-s {0} shell \"{1}\"", _adbEndpoint, sb.ToString());
            int rc;
            RunToolCaptureEx(adb, arg, 4500, out rc);
            if (rc == 0)
            {
                _lastAppliedAdbSig = sig;
                _lastActionText = string.Format("Boosted ({0} • {1} FPS • ADB synced)", _mode, _targetFps);
            }
            else
            {
                _adbConnected = false;
                _lastActionText = string.Format("Boosted ({0} • {1} FPS • ADB offline)", _mode, _targetFps);
            }
        }

        private void EvaluateMemoryGuardian()
        {
            var mem = new NativeMethods.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            if (!NativeMethods.GlobalMemoryStatusEx(ref mem)) return;

            if (mem.dwMemoryLoad >= (uint)_trimPct && (DateTime.UtcNow - _lastAutoTrimUtc).TotalSeconds >= 12)
            {
                bool severe = mem.dwMemoryLoad >= (uint)_critPct;
                ExecuteMemoryTrim(severe, _adbTrimEnabled);
                _lastAutoTrimUtc = DateTime.UtcNow;
            }
        }

        private void ExecuteMemoryTrim(bool aggressive, bool includeAdb)
        {
            long freedBytes = 0;
            int procsTrimmed = 0;

            if (_trimBloatEnabled || aggressive)
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (ProtectedProcs.Contains(p.ProcessName)) continue;
                        long before = p.WorkingSet64;
                        if (before < 25L * 1024L * 1024L && !aggressive) continue;

                        IntPtr hProc = NativeMethods.OpenProcess(
                            NativeMethods.PROCESS_SET_QUOTA | NativeMethods.PROCESS_QUERY_INFORMATION, false, p.Id);
                        if (hProc != IntPtr.Zero)
                        {
                            try
                            {
                                if (NativeMethods.EmptyWorkingSet(hProc))
                                {
                                    p.Refresh();
                                    long after = p.WorkingSet64;
                                    if (before > after) freedBytes += (before - after);
                                    procsTrimmed++;
                                }
                            }
                            finally { NativeMethods.CloseHandle(hProc); }
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }

            if (includeAdb && _adbConnected && !string.IsNullOrEmpty(_adbEndpoint))
            {
                string adb = Path.Combine(ResolveInstallDir(), "HD-Adb.exe");
                if (File.Exists(adb))
                {
                    RunToolCapture(adb, string.Format("-s {0} shell \"am kill-all >/dev/null 2>&1\"", _adbEndpoint), 3000);
                }
            }

            long freedMb = Math.Max(0, freedBytes / (1024L * 1024L));
            _trimEvents++;
            _totalTrimmedMb += freedMb;
            _lastActionText = string.Format("Trimmed {0} procs ({1} MB){2}",
                procsTrimmed, freedMb, includeAdb && _adbConnected ? " + ADB cache" : "");
        }

        public List<EmuWindowInfo> DetectEmulatorWindows()
        {
            var result = new List<EmuWindowInfo>();
            var emuPids = new Dictionary<int, string>();
            foreach (string name in new[] { "HD-Player", "BstkHeadless" })
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    emuPids[p.Id] = p.ProcessName;
                    p.Dispose();
                }
            }
            if (emuPids.Count == 0) return result;

            NativeMethods.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (!NativeMethods.IsWindowVisible(hWnd)) return true;
                int pid;
                NativeMethods.GetWindowThreadProcessId(hWnd, out pid);
                string procName;
                if (!emuPids.TryGetValue(pid, out procName)) return true;

                var sb = new StringBuilder(256);
                NativeMethods.GetWindowTextW(hWnd, sb, sb.Capacity);
                string title = sb.ToString().Trim();
                if (string.IsNullOrEmpty(title)) return true;

                NativeMethods.RECT r;
                if (!NativeMethods.GetWindowRect(hWnd, out r)) return true;
                int w = r.Right - r.Left;
                int h = r.Bottom - r.Top;
                if (w < 200 || h < 150) return true;

                result.Add(new EmuWindowInfo
                {
                    Handle = hWnd,
                    Pid = pid,
                    ProcessName = procName,
                    Title = title,
                    Width = w,
                    Height = h
                });
                return true;
            }, IntPtr.Zero);

            return result;
        }

        public FrameGenStateSnapshot GetSnapshot()
        {
            var snap = new FrameGenStateSnapshot();
            lock (_sync)
            {
                snap.IsActive = _isActive;
                snap.Mode = _mode;
                snap.TargetFps = _targetFps;
                snap.EmuHighPriority = _emuHighPriority;
                snap.ForceMaxPotential = _forceMaxPotential;
                snap.GuardianEnabled = _guardianEnabled;
                snap.TrimPct = _trimPct;
                snap.CritPct = _critPct;
                snap.AdbTrimEnabled = _adbTrimEnabled;
                snap.TrimBloatEnabled = _trimBloatEnabled;
            }

            snap.BoostedThreads = _boostedThreads;
            snap.BoostedProcesses = _boostedProcesses;
            snap.TimerResMs = _currentTimerMs;
            snap.AdbConnected = _adbConnected;
            snap.AdbDisabledInConf = _adbDisabledInConf;
            snap.AdbEndpoint = _adbEndpoint;
            snap.TrimEvents = _trimEvents;
            snap.TotalTrimmedMb = _totalTrimmedMb;
            snap.LastActionText = _lastActionText;

            try
            {
                using (var id = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var pr = new System.Security.Principal.WindowsPrincipal(id);
                    snap.IsAdmin = pr.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { }

            var mem = new NativeMethods.MEMORYSTATUSEX();
            mem.dwLength = (uint)Marshal.SizeOf(typeof(NativeMethods.MEMORYSTATUSEX));
            if (NativeMethods.GlobalMemoryStatusEx(ref mem))
            {
                snap.RamTotalMb = mem.ullTotalPhys / (1024UL * 1024UL);
                ulong avail = mem.ullAvailPhys / (1024UL * 1024UL);
                snap.RamUsedMb = snap.RamTotalMb > avail ? snap.RamTotalMb - avail : 0;
                snap.RamLoadPct = mem.dwMemoryLoad;
            }

            long emuWs = 0;
            foreach (string n in new[] { "HD-Player", "BstkHeadless" })
            {
                foreach (var p in Process.GetProcessesByName(n))
                {
                    try { emuWs += p.WorkingSet64; } catch { }
                    finally { p.Dispose(); }
                }
            }
            snap.EmuWorkingSetMb = emuWs / (1024L * 1024L);
            snap.Windows = DetectEmulatorWindows();
            return snap;
        }

        private static string RunToolCapture(string exe, string args, int timeoutMs)
        {
            int dummy;
            return RunToolCaptureEx(exe, args, timeoutMs, out dummy);
        }

        private static string RunToolCaptureEx(string exe, string args, int timeoutMs, out int exitCode)
        {
            exitCode = -1;
            try
            {
                var psi = new ProcessStartInfo(exe, args)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? Environment.CurrentDirectory
                };
                using (var p = Process.Start(psi))
                {
                    if (p == null) return "";
                    string so = p.StandardOutput.ReadToEnd();
                    if (!p.WaitForExit(timeoutMs))
                    {
                        try { p.Kill(); } catch { }
                    }
                    else
                    {
                        exitCode = p.ExitCode;
                    }
                    return so;
                }
            }
            catch { return ""; }
        }

        public void Dispose()
        {
            _stopRequested = true;
            if (_isActive)
            {
                _isActive = false;
                DisableHighResTimer();
                RestoreDwmAndWindows();
                RestoreSystemAndPowerTuning();
                ResetEmulatorPrioritiesToBaseline();
            }
        }
    }
}
