using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CloudMusicLayoutFix
{
    public class ShortcutBackupItem
    {
        public string Path { get; set; }
        public string TargetPath { get; set; }
        public string Arguments { get; set; }
        public string WorkingDirectory { get; set; }
        public string IconLocation { get; set; }
    }

    public class ShortcutBackupData
    {
        public List<ShortcutBackupItem> Shortcuts { get; set; }
        public string RunRegistryValue { get; set; }
        public bool HadRunRegistryValue { get; set; }

        public ShortcutBackupData()
        {
            Shortcuts = new List<ShortcutBackupItem>();
        }
    }

    public static class ShortcutManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "cloudmusic";
        private const string GuardRunValueName = "AcmeNCMui";
        // Official cloudmusic.exe is > 2MB; our launcher is ~110KB. Threshold prevents clobbering official backup.
        private const long OfficialExeMinBytes = 512 * 1024;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr pid);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int cmd);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint attach, uint attachTo, bool doAttach);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_NOSENDCHANGING = 0x0400;

        // ---------------------------------------------------------------- In-place launcher install / update / restore (from v1.0.6 + backup refresh fix)

        public static bool IsInstalledInPlace()
        {
            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "cloudmusic.real.exe"));
        }

        /// <summary>
        /// Checks whether the NCM installation directory still has our &lt;512KB in-place launcher at cloudmusic.exe.
        /// Returns false if official NCM self-updated and overwrote cloudmusic.exe with a &gt;=512KB binary.
        /// </summary>
        public static bool IsInPlaceHealthy(string ncmExePath)
        {
            try
            {
                string dir = !string.IsNullOrEmpty(ncmExePath) ? Path.GetDirectoryName(ncmExePath) : null;
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return false;
                string real = Path.Combine(dir, "cloudmusic.real.exe");
                string target = Path.Combine(dir, "cloudmusic.exe");
                if (!File.Exists(real) || !File.Exists(target)) return false;
                FileInfo fi = new FileInfo(target);
                return fi.Length > 0 && fi.Length < OfficialExeMinBytes;
            }
            catch
            {
                return false;
            }
        }

        public static void StopOtherGuardInstances()
        {
            int selfId = -1;
            try { selfId = Process.GetCurrentProcess().Id; } catch { }
            bool killedAny = false;
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='AcmeNCMui.exe'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        int pid = Convert.ToInt32(obj["ProcessId"]);
                        if (pid == selfId || pid <= 0) continue;
                        string cmd = obj["CommandLine"] != null ? obj["CommandLine"].ToString() : "";
                        if (cmd.IndexOf("--guard", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            cmd.IndexOf("--boot-check", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            cmd.IndexOf(AppConfig.InstalledLauncherPath, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            try
                            {
                                Process.GetProcessById(pid).Kill();
                                killedAny = true;
                            }
                            catch
                            {
                            }
                        }
                    }
                }
            }
            catch
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName("AcmeNCMui");
                    for (int i = 0; i < procs.Length; i++)
                    {
                        if (procs[i].Id == selfId) continue;
                        try { procs[i].Kill(); killedAny = true; } catch { }
                    }
                }
                catch
                {
                }
            }
            if (killedAny) Thread.Sleep(300);
        }

        public static string EnsureUserLauncherInstalled()
        {
            string self = Application.ExecutablePath;
            string dst = AppConfig.InstalledLauncherPath;
            try
            {
                if (!string.Equals(self, dst, StringComparison.OrdinalIgnoreCase))
                {
                    bool needCopy = !File.Exists(dst);
                    if (!needCopy)
                    {
                        byte[] srcBytes = File.ReadAllBytes(self);
                        byte[] dstBytes = File.ReadAllBytes(dst);
                        if (srcBytes.Length != dstBytes.Length)
                        {
                            needCopy = true;
                        }
                        else
                        {
                            for (int i = 0; i < srcBytes.Length; i++)
                            {
                                if (srcBytes[i] != dstBytes[i]) { needCopy = true; break; }
                            }
                        }
                    }
                    if (needCopy)
                    {
                        StopOtherGuardInstances();
                        File.Copy(self, dst, true);
                        AppConfig.Log("persisted user launcher -> " + dst);
                    }
                }
            }
            catch (Exception ex)
            {
                AppConfig.Log("persist user launcher warning: " + ex.Message);
            }
            return File.Exists(dst) ? dst : self;
        }

        public static void RegisterGuardAutostart(string launcherExe, string ncmExePath)
        {
            if (string.IsNullOrEmpty(launcherExe)) launcherExe = EnsureUserLauncherInstalled();
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (rk == null) return;
                    string guardVal = string.Format("\"{0}\" --boot-check", launcherExe);
                    string curGuard = rk.GetValue(GuardRunValueName) as string;
                    if (!string.Equals(curGuard, guardVal, StringComparison.OrdinalIgnoreCase))
                    {
                        rk.SetValue(GuardRunValueName, guardVal, RegistryValueKind.String);
                        AppConfig.Log("autostart guard -> " + guardVal);
                    }

                    if (!IsInPlaceHealthy(ncmExePath))
                    {
                        string curRun = rk.GetValue(RunValueName) as string;
                        if (!string.IsNullOrEmpty(curRun) &&
                            curRun.IndexOf("AcmeNCMui.exe", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            ShortcutBackupData backup = LoadBackup();
                            if (!backup.HadRunRegistryValue)
                            {
                                backup.HadRunRegistryValue = true;
                                backup.RunRegistryValue = curRun;
                                SaveBackup(backup);
                            }
                            string nextRun = string.Format("\"{0}\" --silent --orpheus-startup=autorun", launcherExe);
                            rk.SetValue(RunValueName, nextRun, RegistryValueKind.String);
                            AppConfig.Log("autostart cloudmusic redirected -> " + nextRun);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppConfig.Log("register guard autostart failed: " + ex.Message);
            }
        }

        public static void RemoveGuardAutostart()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (rk != null && rk.GetValue(GuardRunValueName) != null)
                    {
                        rk.DeleteValue(GuardRunValueName, false);
                        AppConfig.Log("removed autostart guard registry key");
                    }
                }
            }
            catch
            {
            }
        }

        public static void StartBackgroundGuardDetached()
        {
            string launcher = EnsureUserLauncherInstalled();
            string cmdLine = string.Format("\"{0}\" --guard", launcher);
            try
            {
                using (ManagementClass processClass = new ManagementClass("Win32_Process"))
                {
                    object[] methodArgs = new object[] { cmdLine, AppConfig.DataDir, null, null };
                    object res = processClass.InvokeMethod("Create", methodArgs);
                    if (res != null && Convert.ToInt32(res) == 0)
                    {
                        return;
                    }
                }
            }
            catch
            {
            }

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = launcher;
                psi.Arguments = "--guard";
                psi.WorkingDirectory = AppConfig.DataDir;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                AppConfig.Log("start background guard failed: " + ex.Message);
            }
        }

        public static bool IsElevated()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        public static int ElevateAndExit(string argument)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(Application.ExecutablePath, argument);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                return 0;
            }
            catch
            {
                MessageBox.Show("这一步需要管理员权限（已被取消）。", AppConfig.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 1;
            }
        }

        public static int DoInstall(string appPath, bool showDialogs)
        {
            if (!IsElevated()) return ElevateAndExit("--install");

            string dir = Path.GetDirectoryName(appPath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                if (showDialogs)
                    MessageBox.Show("找不到网易云音乐安装目录。可用 --app <cloudmusic.exe 路径> 指定。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            string target = Path.Combine(dir, "cloudmusic.exe");
            string original = Path.Combine(dir, "cloudmusic.real.exe");
            if (!File.Exists(target))
            {
                if (showDialogs)
                    MessageBox.Show("找不到 " + target, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            CdpInjector.StopClient();
            try
            {
                // FIX vs 1.0.6: if official NCM updated cloudmusic.exe (>512KB), refresh cloudmusic.real.exe backup first!
                FileInfo targetInfo = new FileInfo(target);
                if (!File.Exists(original))
                {
                    File.Move(target, original);
                }
                else if (targetInfo.Length >= OfficialExeMinBytes)
                {
                    File.Copy(target, original, true);
                    AppConfig.Log("install: refreshed cloudmusic.real.exe backup from newer official cloudmusic.exe (" + targetInfo.Length + " B)");
                }

                File.Copy(Application.ExecutablePath, target, true);
                string persisted = EnsureUserLauncherInstalled();
                SetAutostartToTarget(target);
                RegisterGuardAutostart(persisted, target);
            }
            catch (Exception ex)
            {
                AppConfig.Log("install failed: " + ex.Message);
                if (showDialogs)
                    MessageBox.Show("安装失败：" + ex.Message, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            AppConfig.Log("install: replaced " + target + " (original -> cloudmusic.real.exe)");
            if (showDialogs)
            {
                MessageBox.Show(
                    "安装完成。\r\n\r\n" +
                    "以后无论从开始菜单、任务栏、开机自启还是直接双击启动网易云音乐，\r\n" +
                    "都会自动增量同步最新规则并注入修复，且不留常驻进程。\r\n\r\n" +
                    "客户端目录：" + dir + "\r\n" +
                    "官方原文件已备份为 cloudmusic.real.exe；如需还原，运行：\r\n" +
                    "    AcmeNCMui.exe --restore",
                    AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            return 0;
        }

        public static int DoUpdate(string appPath, bool showDialogs)
        {
            if (!IsElevated()) return ElevateAndExit("--update");

            string dir = Path.GetDirectoryName(appPath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
            {
                if (showDialogs)
                    MessageBox.Show("找不到网易云音乐安装目录。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            string target = Path.Combine(dir, "cloudmusic.exe");
            string original = Path.Combine(dir, "cloudmusic.real.exe");
            try
            {
                if (File.Exists(target) && new FileInfo(target).Length >= OfficialExeMinBytes)
                {
                    File.Copy(target, original, true);
                    AppConfig.Log("update: refreshed cloudmusic.real.exe from newer official cloudmusic.exe");
                }
                File.Copy(Application.ExecutablePath, target, true);
                string persisted = EnsureUserLauncherInstalled();
                RegisterGuardAutostart(persisted, target);
                AppConfig.Log("update: replaced " + target + " (client left running)");
                return 0;
            }
            catch (Exception ex)
            {
                AppConfig.Log("update failed: " + ex.Message);
                if (showDialogs)
                    MessageBox.Show("更新失败：" + ex.Message, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        public static int DoRestore(string appPath, bool showDialogs)
        {
            if (!IsElevated()) return ElevateAndExit("--restore");

            string dir = Path.GetDirectoryName(appPath);
            if (string.IsNullOrEmpty(dir)) return 1;
            string target = Path.Combine(dir, "cloudmusic.exe");
            string original = Path.Combine(dir, "cloudmusic.real.exe");
            if (!File.Exists(original))
            {
                if (showDialogs)
                    MessageBox.Show("没有找到 cloudmusic.real.exe，可能并未顶替安装过。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }
            try
            {
                StopOtherGuardInstances();
                RemoveGuardAutostart();
                CdpInjector.StopClient();
                File.Copy(original, target, true);
                File.Delete(original);
                SetAutostartToTarget(target);
            }
            catch (Exception ex)
            {
                if (showDialogs)
                    MessageBox.Show("还原失败：" + ex.Message, AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
            AppConfig.Log("restore: cloudmusic.exe restored from cloudmusic.real.exe");
            if (showDialogs)
                MessageBox.Show("已还原为官方原版 cloudmusic.exe。", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }

        private static void SetAutostartToTarget(string targetExe)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    string current = key.GetValue(RunValueName) as string;
                    if (string.IsNullOrEmpty(current)) return;
                    string extra = "";
                    Match match = Regex.Match(current, "^\"[^\"]*\"\\s*(.*)$");
                    if (match.Success) extra = match.Groups[1].Value;
                    else
                    {
                        string[] parts = current.Split(new char[] { ' ' }, 2);
                        if (parts.Length > 1) extra = parts[1];
                    }
                    extra = extra.Replace("--once", "").Replace("--tray", "").Replace("--silent", "").Trim();
                    string value = "\"" + targetExe + "\"" + (extra.Length > 0 ? (" " + extra) : "");
                    key.SetValue(RunValueName, value);
                    AppConfig.Log("autostart -> " + value);
                }
            }
            catch (Exception ex)
            {
                AppConfig.Log("autostart update failed: " + ex.Message);
            }
        }

        public static void RepairAutostartTarget()
        {
            try
            {
                string self = Application.ExecutablePath;
                string selfDir = Path.GetDirectoryName(self);
                if (string.IsNullOrEmpty(selfDir)) return;

                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    string current = key.GetValue(RunValueName) as string;
                    if (string.IsNullOrEmpty(current)) return;

                    string text = current.Trim();
                    Match match = Regex.Match(text, "^\\s*\"([^\"]*)\"\\s*(.*)$");
                    string exe;
                    string extra;
                    if (match.Success)
                    {
                        exe = match.Groups[1].Value;
                        extra = match.Groups[2].Value;
                    }
                    else
                    {
                        string[] parts = text.Split(new char[] { ' ' }, 2);
                        exe = parts[0];
                        extra = parts.Length > 1 ? parts[1] : "";
                    }

                    string exeDir = Path.GetDirectoryName(exe);
                    string exeName = Path.GetFileName(exe);
                    if (string.IsNullOrEmpty(exeDir) || !string.Equals(exeDir, selfDir, StringComparison.OrdinalIgnoreCase)) return;
                    if (!string.Equals(exeName, "cloudmusic.exe", StringComparison.OrdinalIgnoreCase) &&
                        !string.Equals(exeName, "cloudmusic.real.exe", StringComparison.OrdinalIgnoreCase)) return;

                    if (string.Equals(exe, self, StringComparison.OrdinalIgnoreCase) &&
                        text.IndexOf("--once", StringComparison.OrdinalIgnoreCase) < 0 &&
                        text.IndexOf("--tray", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        return;
                    }

                    extra = extra.Replace("--once", "").Replace("--tray", "").Trim();
                    if (extra.Length == 0) extra = "--orpheus-startup=autorun";
                    string value = "\"" + self + "\" " + extra;
                    if (string.Equals(text, value, StringComparison.OrdinalIgnoreCase)) return;
                    key.SetValue(RunValueName, value);
                    AppConfig.Log("autostart repaired -> " + value);
                }
            }
            catch (Exception ex)
            {
                AppConfig.Log("autostart repair failed: " + ex.Message);
            }
        }

        // ---------------------------------------------------------------- Activate main window (exclude SystemHint / lyric / mini windows)

        public static bool ActivateClientWindow()
        {
            try
            {
                HashSet<uint> pids = new HashSet<uint>();
                List<Process> procs = CdpInjector.FindClientProcesses();
                for (int i = 0; i < procs.Count; i++)
                {
                    try { pids.Add((uint)procs[i].Id); } catch { }
                }
                if (pids.Count == 0) return false;

                IntPtr best = IntPtr.Zero;
                long bestArea = -1;
                bool bestVisible = false;

                for (int attempt = 0; attempt < 8 && best == IntPtr.Zero; attempt++)
                {
                    EnumWindows(delegate(IntPtr h, IntPtr l)
                    {
                        uint pid;
                        if (GetWindowThreadProcessId(h, out pid) == 0 || !pids.Contains(pid)) return true;

                        StringBuilder title = new StringBuilder(512);
                        GetWindowText(h, title, title.Capacity);
                        if (IsAuxiliaryWindowTitle(title.ToString())) return true;

                        RECT r;
                        if (!GetWindowRect(h, out r)) return true;
                        long w = r.Right - r.Left;
                        long hh = r.Bottom - r.Top;
                        if (w < 360 || hh < 240) return true;

                        bool visible = IsWindowVisible(h);
                        long area = w * hh;
                        if ((visible && !bestVisible) || (visible == bestVisible && area > bestArea))
                        {
                            best = h;
                            bestArea = area;
                            bestVisible = visible;
                        }
                        return true;
                    }, IntPtr.Zero);

                    if (best == IntPtr.Zero) Thread.Sleep(250);
                }

                if (best == IntPtr.Zero) return false;

                if (!bestVisible) ShowWindow(best, 5);
                ShowWindow(best, IsIconic(best) ? 9 : 5);
                BringWindowToTop(best);
                SetForegroundWindow(best);

                IntPtr fg = GetForegroundWindow();
                if (fg != best)
                {
                    uint fgThread = GetWindowThreadProcessId(fg, IntPtr.Zero);
                    uint selfThread = GetCurrentThreadId();
                    bool attached = false;
                    try
                    {
                        if (fgThread != 0 && fgThread != selfThread)
                        {
                            attached = AttachThreadInput(selfThread, fgThread, true);
                        }
                        SetForegroundWindow(best);
                    }
                    finally
                    {
                        if (attached) AttachThreadInput(selfThread, fgThread, false);
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsAuxiliaryWindowTitle(string title)
        {
            if (string.IsNullOrEmpty(title)) return true;
            return title.IndexOf("SystemHint", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("GDI+ Window", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("Default IME", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("MediaPlayer SMTC", StringComparison.OrdinalIgnoreCase) >= 0
                || title.IndexOf("桌面歌词", StringComparison.Ordinal) >= 0
                || title.IndexOf("迷你播放器", StringComparison.Ordinal) >= 0;
        }

        // ---------------------------------------------------------------- Window info & narrow-screen fit

        public static string GetNcmWindowSummary()
        {
            IntPtr hWnd = FindWindow("OrpheusBrowserHost", null);
            if (hWnd == IntPtr.Zero) return "未检测到窗口";
            RECT r;
            if (!GetWindowRect(hWnd, out r)) return "句柄有效";
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            IntPtr mon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            string scr = "";
            if (GetMonitorInfo(mon, ref mi))
            {
                scr = string.Format(" / 所在屏 {0}x{1}", mi.rcWork.Right - mi.rcWork.Left, mi.rcWork.Bottom - mi.rcWork.Top);
            }
            return string.Format("{0}x{1}{2}{3}", w, h, IsZoomed(hWnd) ? " (最大化)" : "", scr);
        }

        public static bool FitNcmWindowToWorkArea(out string message)
        {
            message = "";
            IntPtr hWnd = FindWindow("OrpheusBrowserHost", null);
            if (hWnd == IntPtr.Zero)
            {
                message = "未找到网易云主窗口";
                return false;
            }
            if (IsIconic(hWnd) || IsZoomed(hWnd))
            {
                message = "窗口处于最大化或最小化状态，已自动贴合屏幕";
                return true;
            }
            RECT r;
            if (!GetWindowRect(hWnd, out r))
            {
                message = "无法读取窗口尺寸";
                return false;
            }
            IntPtr mon = MonitorFromWindow(hWnd, MONITOR_DEFAULTTONEAREST);
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (!GetMonitorInfo(mon, ref mi))
            {
                message = "无法读取显示器工作区";
                return false;
            }

            int workW = mi.rcWork.Right - mi.rcWork.Left;
            int workH = mi.rcWork.Bottom - mi.rcWork.Top;
            int curW = r.Right - r.Left;
            int curH = r.Bottom - r.Top;
            int newW = Math.Min(curW, workW);
            int newH = Math.Min(curH, workH);
            int newX = r.Left;
            int newY = r.Top;
            if (newX < mi.rcWork.Left) newX = mi.rcWork.Left;
            if (newX + newW > mi.rcWork.Right) newX = mi.rcWork.Right - newW;
            if (newY < mi.rcWork.Top) newY = mi.rcWork.Top;
            if (newY + newH > mi.rcWork.Bottom) newY = mi.rcWork.Bottom - newH;

            if (newW == curW && newH == curH && newX == r.Left && newY == r.Top)
            {
                message = "窗口已在当前屏幕工作区内";
                return true;
            }

            bool ok = SetWindowPos(hWnd, IntPtr.Zero, newX, newY, newW, newH, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSENDCHANGING);
            message = ok ? string.Format("已强制贴合至 {0}x{1}", newW, newH) : "SetWindowPos 失败";
            return ok;
        }

        // ---------------------------------------------------------------- Shortcut takeover / restore (optional non-invasive mode)

        private static List<string> FindNcmShortcuts()
        {
            List<string> results = new List<string>();
            string taskBarPinned = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            string[] dirs = new string[]
            {
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
                taskBarPinned
            };

            for (int i = 0; i < dirs.Length; i++)
            {
                try
                {
                    if (string.IsNullOrEmpty(dirs[i]) || !Directory.Exists(dirs[i])) continue;
                    string[] files = Directory.GetFiles(dirs[i], "*.lnk", SearchOption.AllDirectories);
                    for (int j = 0; j < files.Length; j++)
                    {
                        string name = Path.GetFileName(files[j]);
                        if (name.IndexOf("网易云", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            name.IndexOf("CloudMusic", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            if (!results.Contains(files[j])) results.Add(files[j]);
                        }
                    }
                }
                catch
                {
                }
            }
            return results;
        }

        public static string TakeoverShortcutsAndAutorun(int port)
        {
            string launcherExe = EnsureUserLauncherInstalled();
            NcmInfo ncm = CdpInjector.DetectNcm("");
            ShortcutBackupData backup = LoadBackup();
            int touchedShortcuts = 0;

            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                List<string> lnks = FindNcmShortcuts();

                for (int i = 0; i < lnks.Count; i++)
                {
                    try
                    {
                        if (lnks[i].IndexOf("卸载", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            lnks[i].IndexOf("uninstall", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            continue;
                        }

                        object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnks[i] });
                        Type scType = sc.GetType();
                        string curTarget = Convert.ToString(scType.InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null));
                        string curArgs = Convert.ToString(scType.InvokeMember("Arguments", BindingFlags.GetProperty, null, sc, null));
                        string curWork = Convert.ToString(scType.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, sc, null));
                        string curIcon = Convert.ToString(scType.InvokeMember("IconLocation", BindingFlags.GetProperty, null, sc, null));

                        if (!HasBackupFor(backup, lnks[i]) && curTarget.IndexOf("cloudmusic.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ShortcutBackupItem item = new ShortcutBackupItem();
                            item.Path = lnks[i];
                            item.TargetPath = curTarget;
                            item.Arguments = curArgs;
                            item.WorkingDirectory = curWork;
                            item.IconLocation = curIcon;
                            backup.Shortcuts.Add(item);
                        }

                        if (curTarget.IndexOf("cloudmusic.exe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            curTarget.IndexOf("AcmeNCMui.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            string iconExe = !string.IsNullOrEmpty(ncm.ExePath) ? ncm.ExePath : curTarget;
                            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { launcherExe });
                            scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { "--once" });
                            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { AppConfig.DataDir });
                            if (!string.IsNullOrEmpty(iconExe) && iconExe.IndexOf("cloudmusic", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { iconExe + ",0" });
                            }
                            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                            touchedShortcuts++;
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            SaveBackup(backup);
            RegisterGuardAutostart(launcherExe, ncm.ExePath);
            bool guardStarted = false;
            if (!IsInPlaceHealthy(ncm.ExePath))
            {
                StartBackgroundGuardDetached();
                guardStarted = true;
            }

            return string.Format("已持久化启动器至 AppData，接管 {0} 个可写快捷方式，开机自启与防官方热更守护: 已启用{1}",
                touchedShortcuts, guardStarted ? " (后台兜底已激活)" : "");
        }

        public static string RestoreOriginals()
        {
            StopOtherGuardInstances();
            RemoveGuardAutostart();
            ShortcutBackupData backup = LoadBackup();
            int restored = 0;

            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);

                for (int i = 0; i < backup.Shortcuts.Count; i++)
                {
                    ShortcutBackupItem item = backup.Shortcuts[i];
                    if (!File.Exists(item.Path)) continue;
                    try
                    {
                        object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { item.Path });
                        Type scType = sc.GetType();
                        scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { item.TargetPath });
                        scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { item.Arguments ?? "" });
                        scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { item.WorkingDirectory ?? "" });
                        if (!string.IsNullOrEmpty(item.IconLocation))
                        {
                            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { item.IconLocation });
                        }
                        scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                        restored++;
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            bool runRestored = false;
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (rk != null && backup.HadRunRegistryValue && !string.IsNullOrEmpty(backup.RunRegistryValue))
                    {
                        rk.SetValue(RunValueName, backup.RunRegistryValue, RegistryValueKind.String);
                        runRestored = true;
                    }
                }
            }
            catch
            {
            }

            return string.Format("已还原 {0} 个快捷方式，开机自启还原: {1}", restored, runRestored ? "成功" : "无记录");
        }

        private static bool HasBackupFor(ShortcutBackupData backup, string path)
        {
            for (int i = 0; i < backup.Shortcuts.Count; i++)
            {
                if (string.Equals(backup.Shortcuts[i].Path, path, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static ShortcutBackupData LoadBackup()
        {
            try
            {
                if (File.Exists(AppConfig.BackupPath))
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ShortcutBackupData d = ser.Deserialize<ShortcutBackupData>(File.ReadAllText(AppConfig.BackupPath, System.Text.Encoding.UTF8));
                    if (d != null) return d;
                }
            }
            catch
            {
            }
            return new ShortcutBackupData();
        }

        private static void SaveBackup(ShortcutBackupData data)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                File.WriteAllText(AppConfig.BackupPath, ser.Serialize(data), new System.Text.UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
