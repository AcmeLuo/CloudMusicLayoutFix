using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace CloudMusicLayoutFix
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [STAThread]
        static int Main(string[] args)
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); } catch { }

            AppConfig cfg = AppConfig.Load();
            BlockPatcher.EnsureLocalBundle();

            bool forceGui = false;
            bool silent = false;
            bool once = false;
            bool noLaunch = false;
            bool autorun = false;
            bool selfTest = false;
            string selfTestUrl = "";
            bool resetBundle = false;
            bool skipSync = false;
            bool bootCheck = false;
            bool guardMode = false;
            bool takeover = false;
            int watchSeconds = 0;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (a == "--gui") forceGui = true;
                else if (a == "--silent") { silent = true; once = true; }
                else if (a == "--once") once = true;
                else if (a == "--no-launch") noLaunch = true;
                else if (a == "--reset-bundle") resetBundle = true;
                else if (a == "--skip-sync") skipSync = true;
                else if (a == "--boot-check") bootCheck = true;
                else if (a == "--guard") guardMode = true;
                else if (a == "--takeover") takeover = true;
                else if (a == "--autorun" || a.StartsWith("--orpheus-startup", StringComparison.OrdinalIgnoreCase)) autorun = true;
                else if (a == "--port" && i + 1 < args.Length)
                {
                    int p;
                    if (int.TryParse(args[++i], out p) && p > 0 && p < 65536) cfg.DebugPort = p;
                }
                else if (a == "--app" && i + 1 < args.Length)
                {
                    cfg.NcmExePath = args[++i];
                }
                else if (a == "--watch" && i + 1 < args.Length)
                {
                    once = true;
                    int.TryParse(args[++i], out watchSeconds);
                }
                else if (a == "--self-test")
                {
                    selfTest = true;
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                    {
                        selfTestUrl = args[++i];
                    }
                }
            }

            if (resetBundle)
            {
                BlockPatcher.ResetLocalBundleFromEmbedded();
            }

            NcmInfo ncm = CdpInjector.DetectNcm(cfg.NcmExePath);

            if (HasFlag(args, "--restore") || HasFlag(args, "--uninstall"))
            {
                return ShortcutManager.DoRestore(ncm.ExePath, !silent);
            }
            if (HasFlag(args, "--install"))
            {
                return ShortcutManager.DoInstall(ncm.ExePath, !silent);
            }
            if (HasFlag(args, "--update"))
            {
                return ShortcutManager.DoUpdate(ncm.ExePath, !silent);
            }
            if (selfTest)
            {
                return RunSelfTest(cfg, ncm, string.IsNullOrEmpty(selfTestUrl) ? cfg.EndpointUrl : selfTestUrl, skipSync);
            }
            if (takeover)
            {
                string msg = ShortcutManager.TakeoverShortcutsAndAutorun(cfg.DebugPort);
                AppConfig.Log("takeover: " + msg);
                if (!silent)
                {
                    try { AttachConsole(-1); Console.WriteLine(msg); } catch { }
                }
                return 0;
            }
            if (bootCheck || guardMode)
            {
                return RunFallbackGuard(cfg, bootCheck && !guardMode, skipSync);
            }

            // In-place launcher mode (cloudmusic.real.exe exists alongside us): zero-resident automatic flow
            bool installedInPlace = ShortcutManager.IsInstalledInPlace();
            bool isInstalledUserLauncher = string.Equals(Application.ExecutablePath, AppConfig.InstalledLauncherPath, StringComparison.OrdinalIgnoreCase);
            if ((installedInPlace || isInstalledUserLauncher) && !forceGui)
            {
                if (installedInPlace) ShortcutManager.RepairAutostartTarget();
                int rc = RunOneShotLauncher(cfg, ncm, args, autorun, noLaunch, skipSync, watchSeconds > 0 ? watchSeconds : 20);
                if (!ShortcutManager.IsInPlaceHealthy(ncm.ExePath))
                {
                    ShortcutManager.RegisterGuardAutostart(AppConfig.InstalledLauncherPath, ncm.ExePath);
                    ShortcutManager.StartBackgroundGuardDetached();
                }
                return rc;
            }

            if (once || silent)
            {
                int rc = RunOneShotLauncher(cfg, ncm, args, autorun, noLaunch, skipSync, watchSeconds);
                if (!ShortcutManager.IsInPlaceHealthy(ncm.ExePath))
                {
                    string persisted = ShortcutManager.EnsureUserLauncherInstalled();
                    ShortcutManager.RegisterGuardAutostart(persisted, ncm.ExePath);
                    ShortcutManager.StartBackgroundGuardDetached();
                }
                return rc;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm(cfg));
            return 0;
        }

        private static bool HasFlag(string[] args, string flag)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static int RunOneShotLauncher(AppConfig cfg, NcmInfo ncm, string[] args, bool isAutorun, bool noLaunch, bool skipSync, int watchSeconds)
        {
            try
            {
                // 1. If client already running with CDP port, activate main window, re-inject once, and exit immediately
                int activePort;
                CdpTarget existing = CdpInjector.FindBestPageTarget(cfg.DebugPort, out activePort);
                if (existing != null)
                {
                    ShortcutManager.ActivateClientWindow();
                    try
                    {
                        string quickBundle = BlockPatcher.ReadLocalBundleText();
                        CdpInjector.InjectPayloadAndEvaluate(existing.WsUrl, quickBundle, cfg.UserMode, false);
                    }
                    catch
                    {
                    }
                    if (!skipSync && cfg.AutoSyncOnStart && !string.IsNullOrEmpty(cfg.EndpointUrl))
                    {
                        try
                        {
                            SyncResult qsr = BlockPatcher.SyncWithCloud(cfg.EndpointUrl, ncm.Version, Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height, 1.5);
                            AppConfig.Log("sync (existing): " + qsr.Message);
                            if (qsr.Success && (qsr.PatchedBlocks.Count > 0 || qsr.UpdatedBlocks.Count > 0 || qsr.DeletedBlocks.Count > 0))
                            {
                                string updatedBundle = BlockPatcher.ReadLocalBundleText();
                                CdpInjector.InjectPayloadAndEvaluate(existing.WsUrl, updatedBundle, cfg.UserMode, false);
                            }
                        }
                        catch
                        {
                        }
                    }
                    return 0;
                }

                // 2. Start cloud incremental sync in parallel so NCM startup is never delayed by network
                Task<SyncResult> syncTask = null;
                if (!skipSync && cfg.AutoSyncOnStart && !string.IsNullOrEmpty(cfg.EndpointUrl))
                {
                    string endpoint = cfg.EndpointUrl;
                    string ver = ncm.Version;
                    int sw = Screen.PrimaryScreen.Bounds.Width;
                    int sh = Screen.PrimaryScreen.Bounds.Height;
                    syncTask = Task.Factory.StartNew(delegate
                    {
                        return BlockPatcher.SyncWithCloud(endpoint, ver, sw, sh, 1.5);
                    });
                }

                // 3. Ensure NCM is running with debugging port immediately
                CdpTarget target = null;
                if (!noLaunch)
                {
                    string err;
                    bool allowRestart = isAutorun || CdpInjector.FindClientProcesses().Count == 0;
                    if (!allowRestart)
                    {
                        DialogResult ans = MessageBox.Show(
                            "网易云音乐正在运行，但没有以修复方式启动。\r\n是否现在关闭它并重新以修复方式启动？（不会丢失播放进度）",
                            AppConfig.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                        if (ans != DialogResult.Yes)
                        {
                            ShortcutManager.ActivateClientWindow();
                            return 0;
                        }
                        allowRestart = true;
                    }
                    target = CdpInjector.EnsureNcmWithDebugPort(ncm.ExePath, cfg.DebugPort, allowRestart, args, out activePort, out err);
                }

                if (syncTask != null)
                {
                    try
                    {
                        if (syncTask.Wait(2500))
                        {
                            AppConfig.Log("sync: " + syncTask.Result.Message);
                        }
                        else
                        {
                            AppConfig.Log("sync: timeout (>2.5s), using local cached bundle immediately");
                        }
                    }
                    catch (Exception sex)
                    {
                        AppConfig.Log("sync error: " + sex.Message);
                    }
                }

                if (target == null) return 1;

                string bundle = BlockPatcher.ReadLocalBundleText();
                string diag = CdpInjector.InjectPayloadAndEvaluate(target.WsUrl, bundle, cfg.UserMode, true);
                AppConfig.Log("inject applied: " + diag);

                if (cfg.AutoFitNarrowWindow)
                {
                    string fitMsg;
                    ShortcutManager.FitNcmWindowToWorkArea(out fitMsg);
                }

                if (ShortcutManager.IsInstalledInPlace())
                {
                    ShortcutManager.RepairAutostartTarget();
                }

                // Short reload guard when --watch > 0
                if (watchSeconds > 0)
                {
                    DateTime end = DateTime.UtcNow.AddSeconds(Math.Min(watchSeconds, 120));
                    while (DateTime.UtcNow < end)
                    {
                        Thread.Sleep(4000);
                        if (CdpInjector.FindClientProcesses().Count == 0) break;
                        int wp;
                        CdpTarget wt = CdpInjector.FindBestPageTarget(cfg.DebugPort, out wp);
                        if (wt != null)
                        {
                            try { CdpInjector.InjectPayloadAndEvaluate(wt.WsUrl, bundle, cfg.UserMode, false); } catch { }
                        }
                    }
                }
                return 0;
            }
            catch (Exception ex)
            {
                AppConfig.Log("one-shot error: " + ex.Message);
                return 2;
            }
        }

        private static int RunSelfTest(AppConfig cfg, NcmInfo info, string endpointUrl, bool skipSync)
        {
            try { AttachConsole(-1); } catch { }

            Dictionary<string, object> report = new Dictionary<string, object>();
            report["version"] = AppConfig.Version;
            report["ncmExe"] = info.ExePath;
            report["ncmVersion"] = info.Version;
            report["foundVia"] = info.FoundVia;
            report["localBundlePath"] = AppConfig.LocalBundlePath;

            string beforeText = BlockPatcher.ReadLocalBundleText();
            List<BlockInfo> beforeBlocks = BlockPatcher.ParseLocalBlocks(beforeText);
            report["localBlockCount"] = beforeBlocks.Count;

            SyncResult sr = null;
            if (!skipSync)
            {
                sr = BlockPatcher.SyncWithCloud(endpointUrl, info.Version, 712, 1098, 2.25);
                report["sync"] = sr;
            }

            int activePort;
            string err;
            CdpTarget target = CdpInjector.EnsureNcmWithDebugPort(info.ExePath, cfg.DebugPort, false, null, out activePort, out err);
            if (target != null)
            {
                report["cdpPort"] = activePort;
                report["cdpUrl"] = target.Url;
                string bundle = BlockPatcher.ReadLocalBundleText();
                string diagJson = CdpInjector.InjectPayloadAndEvaluate(target.WsUrl, bundle, cfg.UserMode, true);
                report["domDiagnosticsRaw"] = diagJson;
            }
            else
            {
                report["cdpError"] = err;
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 4 * 1024 * 1024;
            Console.WriteLine(ser.Serialize(report));

            if (!skipSync && sr != null && !sr.Success) return 1;
            if (target == null) return 2;
            return 0;
        }

        /// <summary>
        /// Self-healing fallback guard:
        /// - If in-place replacement (Program Files\...\cloudmusic.exe &lt; 512KB) is intact and exitWhenHealthy is true,
        ///   exits immediately in 0ms (zero resident memory).
        /// - If official NetEase Cloud Music self-updated and overwrote cloudmusic.exe (&gt;= 512KB), or user installed
        ///   in non-admin mode, quietly watches for unpatched cloudmusic.exe launches and auto-heals them via CDP.
        /// </summary>
        private static int RunFallbackGuard(AppConfig cfg, bool exitWhenHealthy, bool skipSync)
        {
            NcmInfo ncm = CdpInjector.DetectNcm(cfg.NcmExePath);
            if (exitWhenHealthy && ShortcutManager.IsInPlaceHealthy(ncm.ExePath))
            {
                int rawPid;
                string[] rawArgs;
                if (CdpInjector.TryGetBrowserProcessWithoutDebugPort(out rawPid, out rawArgs))
                {
                    HealRunningClientOnce(cfg, ncm, rawArgs, skipSync);
                }
                return 0;
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\AcmeNCMui_FallbackGuard", out createdNew))
            {
                if (!createdNew) return 0;

                string launcher = ShortcutManager.EnsureUserLauncherInstalled();
                ShortcutManager.RegisterGuardAutostart(launcher, ncm.ExePath);
                AppConfig.Log("guard started: watching for unpatched cloudmusic.exe launches (in-place healthy=" + ShortcutManager.IsInPlaceHealthy(ncm.ExePath) + ")");

                HashSet<int> failedPids = new HashSet<int>();
                int lastInjectedPid = 0;
                DateTime lastHealUtc = DateTime.MinValue;
                DateTime lastSyncUtc = DateTime.MinValue;

                while (true)
                {
                    try
                    {
                        ncm = CdpInjector.DetectNcm(cfg.NcmExePath);
                        if (ShortcutManager.IsInPlaceHealthy(ncm.ExePath))
                        {
                            AppConfig.Log("guard exiting: in-place launcher is now healthy (zero-resident mode active)");
                            return 0;
                        }

                        if (CdpInjector.FindClientProcesses().Count == 0)
                        {
                            if (lastInjectedPid != 0)
                            {
                                lastInjectedPid = 0;
                                ShortcutManager.RegisterGuardAutostart(launcher, ncm.ExePath);
                            }
                            Thread.Sleep(1500);
                            continue;
                        }

                        int browserPid;
                        string[] trailingArgs;
                        bool lacksDebugPort = CdpInjector.TryGetBrowserProcessWithoutDebugPort(out browserPid, out trailingArgs);
                        if (lacksDebugPort)
                        {
                            if (browserPid > 0 && failedPids.Contains(browserPid))
                            {
                                Thread.Sleep(2000);
                                continue;
                            }
                            if ((DateTime.UtcNow - lastHealUtc).TotalSeconds < 12)
                            {
                                Thread.Sleep(1500);
                                continue;
                            }

                            lastHealUtc = DateTime.UtcNow;
                            AppConfig.Log("guard healing unpatched cloudmusic.exe (PID " + browserPid + ")");
                            bool doSync = !skipSync && (DateTime.UtcNow - lastSyncUtc).TotalMinutes >= 15;
                            if (HealRunningClientOnce(cfg, ncm, trailingArgs, !doSync))
                            {
                                if (doSync) lastSyncUtc = DateTime.UtcNow;
                                lastInjectedPid = CdpInjector.GetMainBrowserPid();
                                ShortcutManager.RegisterGuardAutostart(launcher, ncm.ExePath);
                            }
                            else if (browserPid > 0)
                            {
                                failedPids.Add(browserPid);
                            }
                        }
                        else if (browserPid > 0 && browserPid != lastInjectedPid)
                        {
                            int activePort;
                            CdpTarget wt = CdpInjector.FindBestPageTarget(cfg.DebugPort, out activePort);
                            if (wt != null && wt.Url.IndexOf("start.html", StringComparison.OrdinalIgnoreCase) < 0)
                            {
                                string bundle = BlockPatcher.ReadLocalBundleText();
                                CdpInjector.InjectPayloadAndEvaluate(wt.WsUrl, bundle, cfg.UserMode, false);
                                lastInjectedPid = browserPid;
                                AppConfig.Log("guard verified/injected CDP client (PID " + browserPid + ", port " + activePort + ")");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        AppConfig.Log("guard loop warning: " + ex.Message);
                    }

                    Thread.Sleep(1500);
                }
            }
        }

        private static bool HealRunningClientOnce(AppConfig cfg, NcmInfo ncm, string[] forwardArgs, bool skipSync)
        {
            try
            {
                Task<SyncResult> syncTask = null;
                if (!skipSync && cfg.AutoSyncOnStart && !string.IsNullOrEmpty(cfg.EndpointUrl))
                {
                    string endpoint = cfg.EndpointUrl;
                    string ver = ncm.Version;
                    int sw = Screen.PrimaryScreen.Bounds.Width;
                    int sh = Screen.PrimaryScreen.Bounds.Height;
                    syncTask = Task.Factory.StartNew(delegate
                    {
                        return BlockPatcher.SyncWithCloud(endpoint, ver, sw, sh, 1.5);
                    });
                }

                int activePort;
                string err;
                CdpTarget target = CdpInjector.EnsureNcmWithDebugPort(ncm.ExePath, cfg.DebugPort, true, forwardArgs, out activePort, out err);
                if (syncTask != null)
                {
                    try
                    {
                        if (syncTask.Wait(2500)) AppConfig.Log("guard sync: " + syncTask.Result.Message);
                    }
                    catch { }
                }

                if (target == null)
                {
                    AppConfig.Log("guard heal failed: " + err);
                    return false;
                }

                string bundle = BlockPatcher.ReadLocalBundleText();
                string diag = CdpInjector.InjectPayloadAndEvaluate(target.WsUrl, bundle, cfg.UserMode, true);
                AppConfig.Log("guard inject applied: " + diag);

                if (cfg.AutoFitNarrowWindow)
                {
                    string fitMsg;
                    ShortcutManager.FitNcmWindowToWorkArea(out fitMsg);
                }
                return true;
            }
            catch (Exception ex)
            {
                AppConfig.Log("guard heal exception: " + ex.Message);
                return false;
            }
        }
    }
}
