using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace CloudMusicLayoutFix
{
    public class NcmInfo
    {
        public string ExePath { get; set; }
        public string Version { get; set; }
        public string FoundVia { get; set; }
        public bool IsRunning { get; set; }
        public int RunningPid { get; set; }
    }

    public class CdpTarget
    {
        public string Id { get; set; }
        public string Type { get; set; }
        public string Title { get; set; }
        public string Url { get; set; }
        public string WsUrl { get; set; }
    }

    public static class CdpInjector
    {
        /// <summary>
        /// Find running NetEase Cloud Music client processes:
        /// 1) Both "cloudmusic" and "cloudmusic.real" must be checked (in-place install renames original).
        /// 2) Always exclude our own PID so launcher never kills itself.
        /// </summary>
        public static List<Process> FindClientProcesses()
        {
            List<Process> result = new List<Process>();
            int selfId = -1;
            try { selfId = Process.GetCurrentProcess().Id; } catch { }
            string[] names = new string[] { "cloudmusic", "cloudmusic.real" };
            for (int n = 0; n < names.Length; n++)
            {
                try
                {
                    Process[] procs = Process.GetProcessesByName(names[n]);
                    for (int i = 0; i < procs.Length; i++)
                    {
                        if (procs[i].Id != selfId)
                        {
                            result.Add(procs[i]);
                        }
                    }
                }
                catch
                {
                }
            }
            return result;
        }

        /// <summary>
        /// Inspect running cloudmusic/cloudmusic.real processes via WMI to find the main browser process
        /// (no --type= child flag) and check whether it lacks --remote-debugging-port.
        /// </summary>
        public static bool TryGetBrowserProcessWithoutDebugPort(out int browserPid, out string[] extractedArgs)
        {
            browserPid = 0;
            extractedArgs = new string[0];
            int selfId = -1;
            try { selfId = Process.GetCurrentProcess().Id; } catch { }

            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='cloudmusic.exe' OR Name='cloudmusic.real.exe'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        int pid = Convert.ToInt32(obj["ProcessId"]);
                        if (pid == selfId || pid <= 0) continue;
                        string cmd = obj["CommandLine"] != null ? obj["CommandLine"].ToString() : "";
                        if (string.IsNullOrEmpty(cmd)) continue;
                        if (cmd.IndexOf("--type=", StringComparison.OrdinalIgnoreCase) >= 0) continue;

                        browserPid = pid;
                        if (cmd.IndexOf("--remote-debugging-port=", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return false;
                        }
                        extractedArgs = ExtractTrailingArgsFromCommandLine(cmd);
                        return true;
                    }
                }
            }
            catch
            {
                List<Process> fallback = FindClientProcesses();
                if (fallback.Count > 0)
                {
                    Thread.Sleep(2000);
                    int activePort;
                    if (FindBestPageTarget(AppConfig.DefaultDebugPort, out activePort) == null && FindClientProcesses().Count > 0)
                    {
                        try { browserPid = fallback[0].Id; } catch { }
                        return browserPid > 0;
                    }
                }
            }
            return false;
        }

        public static int GetMainBrowserPid()
        {
            int selfId = -1;
            try { selfId = Process.GetCurrentProcess().Id; } catch { }
            try
            {
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name='cloudmusic.exe' OR Name='cloudmusic.real.exe'"))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementBaseObject obj in results)
                    {
                        int pid = Convert.ToInt32(obj["ProcessId"]);
                        if (pid == selfId || pid <= 0) continue;
                        string cmd = obj["CommandLine"] != null ? obj["CommandLine"].ToString() : "";
                        if (cmd.IndexOf("--type=", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            return pid;
                        }
                    }
                }
            }
            catch
            {
            }
            List<Process> procs = FindClientProcesses();
            if (procs.Count > 0)
            {
                try { return procs[0].Id; } catch { }
            }
            return 0;
        }

        private static string[] ExtractTrailingArgsFromCommandLine(string cmdLine)
        {
            if (string.IsNullOrEmpty(cmdLine)) return new string[0];
            string s = cmdLine.Trim();
            string rest = "";
            if (s.StartsWith("\"", StringComparison.Ordinal))
            {
                int endQuote = s.IndexOf('"', 1);
                if (endQuote > 0 && endQuote + 1 < s.Length)
                {
                    rest = s.Substring(endQuote + 1).Trim();
                }
            }
            else
            {
                int space = s.IndexOf(' ');
                if (space > 0 && space + 1 < s.Length)
                {
                    rest = s.Substring(space + 1).Trim();
                }
            }
            if (string.IsNullOrEmpty(rest)) return new string[0];

            List<string> tokens = new List<string>();
            StringBuilder cur = new StringBuilder();
            bool inQuotes = false;
            for (int i = 0; i < rest.Length; i++)
            {
                char c = rest[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (cur.Length > 0)
                    {
                        tokens.Add(cur.ToString());
                        cur.Length = 0;
                    }
                }
                else
                {
                    cur.Append(c);
                }
            }
            if (cur.Length > 0) tokens.Add(cur.ToString());
            return tokens.ToArray();
        }

        /// <summary>
        /// Prefer genuine official binary (>=512KB). If both cloudmusic.exe and cloudmusic.real.exe are >=512KB
        /// (e.g. official NCM self-updated cloudmusic.exe), pick the newer official binary.
        /// </summary>
        public static string ClientExeIn(string dir)
        {
            if (string.IsNullOrEmpty(dir)) return null;
            try
            {
                string real = Path.Combine(dir, "cloudmusic.real.exe");
                string normal = Path.Combine(dir, "cloudmusic.exe");
                bool hasReal = File.Exists(real);
                bool hasNormal = File.Exists(normal);
                if (hasReal && hasNormal)
                {
                    FileInfo fiNormal = new FileInfo(normal);
                    FileInfo fiReal = new FileInfo(real);
                    if (fiNormal.Length >= 512 * 1024)
                    {
                        return fiNormal.LastWriteTimeUtc >= fiReal.LastWriteTimeUtc ? normal : real;
                    }
                    return real;
                }
                if (hasReal) return real;
                if (hasNormal) return normal;
            }
            catch
            {
            }
            return null;
        }

        public static NcmInfo DetectNcm(string configuredPath)
        {
            NcmInfo info = new NcmInfo();
            info.ExePath = "";
            info.Version = "";
            info.FoundVia = "default";
            info.IsRunning = false;
            info.RunningPid = 0;

            string self = Application.ExecutablePath;
            string selfDir = Path.GetDirectoryName(self);

            List<Process> running = FindClientProcesses();
            if (running.Count > 0)
            {
                info.IsRunning = true;
                info.RunningPid = running[0].Id;
            }

            if (!string.IsNullOrEmpty(configuredPath) && File.Exists(configuredPath))
            {
                info.ExePath = configuredPath;
                info.FoundVia = "--app / config";
            }

            if (string.IsNullOrEmpty(info.ExePath) && !string.IsNullOrEmpty(selfDir))
            {
                string sibling = ClientExeIn(selfDir);
                if (!string.IsNullOrEmpty(sibling) && !string.Equals(sibling, self, StringComparison.OrdinalIgnoreCase))
                {
                    info.ExePath = sibling;
                    info.FoundVia = "next to launcher";
                }
            }

            if (string.IsNullOrEmpty(info.ExePath))
            {
                for (int i = 0; i < running.Count; i++)
                {
                    try
                    {
                        string file = running[i].MainModule != null ? running[i].MainModule.FileName : "";
                        if (!string.IsNullOrEmpty(file) && File.Exists(file))
                        {
                            info.ExePath = file;
                            info.FoundVia = "running process";
                            break;
                        }
                    }
                    catch
                    {
                    }
                }
            }

            if (string.IsNullOrEmpty(info.ExePath))
            {
                string fromReg = FindExeInRegistry();
                if (!string.IsNullOrEmpty(fromReg) && File.Exists(fromReg))
                {
                    info.ExePath = fromReg;
                    info.FoundVia = "registry";
                }
            }

            if (string.IsNullOrEmpty(info.ExePath))
            {
                string[] roots = new string[]
                {
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                    Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                };
                for (int r = 0; r < roots.Length && string.IsNullOrEmpty(info.ExePath); r++)
                {
                    if (string.IsNullOrEmpty(roots[r])) continue;
                    string[] subDirs = new string[]
                    {
                        Path.Combine(roots[r], @"NetEase\CloudMusic"),
                        Path.Combine(roots[r], "CloudMusic"),
                        Path.Combine(roots[r], @"Programs\NetEase\CloudMusic")
                    };
                    for (int s = 0; s < subDirs.Length; s++)
                    {
                        string exe = ClientExeIn(subDirs[s]);
                        if (exe != null)
                        {
                            info.ExePath = exe;
                            info.FoundVia = "common location";
                            break;
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(info.ExePath) && File.Exists(info.ExePath))
            {
                try
                {
                    FileVersionInfo fvi = FileVersionInfo.GetVersionInfo(info.ExePath);
                    info.Version = !string.IsNullOrEmpty(fvi.ProductVersion) ? fvi.ProductVersion : (fvi.FileVersion ?? "");
                }
                catch
                {
                }
            }

            return info;
        }

        private static string FindExeInRegistry()
        {
            string[] roots = new string[]
            {
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
                @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"
            };
            RegistryKey[] hives = new RegistryKey[] { Registry.LocalMachine, Registry.CurrentUser };
            for (int h = 0; h < hives.Length; h++)
            {
                for (int r = 0; r < roots.Length; r++)
                {
                    try
                    {
                        using (RegistryKey baseKey = hives[h].OpenSubKey(roots[r]))
                        {
                            if (baseKey == null) continue;
                            string[] subs = baseKey.GetSubKeyNames();
                            for (int i = 0; i < subs.Length; i++)
                            {
                                using (RegistryKey sub = baseKey.OpenSubKey(subs[i]))
                                {
                                    if (sub == null) continue;
                                    string name = Convert.ToString(sub.GetValue("DisplayName"));
                                    if (string.IsNullOrEmpty(name)) continue;
                                    if (name.IndexOf("云音乐", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        name.IndexOf("CloudMusic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                        name.IndexOf("NetEase", StringComparison.OrdinalIgnoreCase) >= 0)
                                    {
                                        string loc = Convert.ToString(sub.GetValue("InstallLocation"));
                                        if (!string.IsNullOrEmpty(loc))
                                        {
                                            string exe = ClientExeIn(loc.Trim().Trim('"'));
                                            if (exe != null) return exe;
                                        }
                                        string[] vals = new string[] { "DisplayIcon", "UninstallString" };
                                        for (int v = 0; v < vals.Length; v++)
                                        {
                                            string exe2 = ExeFromCommandLine(Convert.ToString(sub.GetValue(vals[v])));
                                            if (exe2 != null) return exe2;
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                    }
                }
            }
            return "";
        }

        private static string ExeFromCommandLine(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return null;
            string text = raw.Trim();
            if (text.StartsWith("\"", StringComparison.Ordinal))
            {
                int end = text.IndexOf('"', 1);
                if (end > 1) text = text.Substring(1, end - 1);
            }
            else
            {
                int exeAt = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
                if (exeAt > 0) text = text.Substring(0, exeAt + 4);
                int space = text.IndexOf(' ');
                if (space > 0) text = text.Substring(0, space);
            }
            try
            {
                string dir = Path.GetDirectoryName(text.Trim());
                string candidate = ClientExeIn(dir);
                if (candidate != null) return candidate;
                if (File.Exists(text.Trim())) return text.Trim();
            }
            catch
            {
            }
            return null;
        }

        public static bool PortOpen(int p)
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    return client.ConnectAsync("127.0.0.1", p).Wait(350) && client.Connected;
                }
            }
            catch
            {
                return false;
            }
        }

        public static void StopClient()
        {
            List<Process> procs = FindClientProcesses();
            for (int i = 0; i < procs.Count; i++)
            {
                try { procs[i].CloseMainWindow(); } catch { }
            }
            for (int attempt = 0; attempt < 20; attempt++)
            {
                if (FindClientProcesses().Count == 0) return;
                Thread.Sleep(250);
            }
            procs = FindClientProcesses();
            for (int i = 0; i < procs.Count; i++)
            {
                try { procs[i].Kill(); } catch { }
            }
            Thread.Sleep(1200);
        }

        public static List<CdpTarget> QueryTargets(int port)
        {
            List<CdpTarget> list = new List<CdpTarget>();
            try
            {
                string url = string.Format("http://127.0.0.1:{0}/json/list", port);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Proxy = null;
                req.Timeout = 1500;
                req.ReadWriteTimeout = 1500;
                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    ArrayList arr = ser.Deserialize<ArrayList>(json);
                    if (arr != null)
                    {
                        for (int i = 0; i < arr.Count; i++)
                        {
                            Dictionary<string, object> d = arr[i] as Dictionary<string, object>;
                            if (d == null) continue;
                            CdpTarget t = new CdpTarget();
                            t.Id = d.ContainsKey("id") ? Convert.ToString(d["id"]) : "";
                            t.Type = d.ContainsKey("type") ? Convert.ToString(d["type"]) : "";
                            t.Title = d.ContainsKey("title") ? Convert.ToString(d["title"]) : "";
                            t.Url = d.ContainsKey("url") ? Convert.ToString(d["url"]) : "";
                            t.WsUrl = d.ContainsKey("webSocketDebuggerUrl") ? Convert.ToString(d["webSocketDebuggerUrl"]) : "";
                            if (!string.IsNullOrEmpty(t.WsUrl))
                            {
                                list.Add(t);
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        public static CdpTarget FindBestPageTarget(int preferredPort, out int activePort)
        {
            activePort = preferredPort;
            List<int> ports = new List<int>();
            ports.Add(preferredPort);
            if (!ports.Contains(9222)) ports.Add(9222);
            if (!ports.Contains(19222)) ports.Add(19222);

            try
            {
                string localNcm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"NetEase\CloudMusic");
                if (Directory.Exists(localNcm))
                {
                    string[] dirs = Directory.GetDirectories(localNcm, "webapp*");
                    for (int i = 0; i < dirs.Length; i++)
                    {
                        string dtFile = Path.Combine(dirs[i], "DevToolsActivePort");
                        if (File.Exists(dtFile))
                        {
                            string[] lines = File.ReadAllLines(dtFile);
                            int p;
                            if (lines.Length > 0 && int.TryParse(lines[0].Trim(), out p) && !ports.Contains(p))
                            {
                                ports.Add(p);
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            for (int i = 0; i < ports.Count; i++)
            {
                if (!PortOpen(ports[i])) continue;
                List<CdpTarget> targets = QueryTargets(ports[i]);
                CdpTarget fallbackPage = null;
                for (int j = 0; j < targets.Count; j++)
                {
                    CdpTarget t = targets[j];
                    if (t.Type != "page") continue;
                    if (t.Url.IndexOf("start.html", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        activePort = ports[i];
                        return t;
                    }
                    fallbackPage = t;
                }
                if (fallbackPage != null)
                {
                    activePort = ports[i];
                    return fallbackPage;
                }
            }
            return null;
        }

        public static CdpTarget EnsureNcmWithDebugPort(string exePath, int port, bool allowRestart, string[] forwardArgs, out int activePort, out string errorMsg)
        {
            errorMsg = "";
            CdpTarget existing = FindBestPageTarget(port, out activePort);
            if (existing != null && existing.Url.IndexOf("start.html", StringComparison.OrdinalIgnoreCase) < 0)
            {
                return existing;
            }

            if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
            {
                errorMsg = "未找到 cloudmusic.exe / cloudmusic.real.exe 安装路径";
                return null;
            }

            List<Process> running = FindClientProcesses();
            if (running.Count > 0 && existing == null)
            {
                if (!allowRestart)
                {
                    errorMsg = "网易云正在运行但未开启调试端口";
                    return null;
                }
                StopClient();
            }

            if (existing == null)
            {
                string args = BuildClientArguments(port, forwardArgs);
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = exePath;
                psi.Arguments = args;
                psi.WorkingDirectory = Path.GetDirectoryName(exePath);
                psi.UseShellExecute = false;
                Process.Start(psi);
                AppConfig.Log("started client: " + exePath + " " + args);
            }

            for (int attempt = 0; attempt < 60; attempt++)
            {
                Thread.Sleep(300);
                CdpTarget target = FindBestPageTarget(port, out activePort);
                if (target != null && target.Url.IndexOf("start.html", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    Thread.Sleep(600);
                    return target;
                }
            }

            errorMsg = "等待网易云 CDP 调试端口超时";
            return null;
        }

        public static string BuildClientArguments(int port, string[] originalArgs)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("--remote-debugging-port=").Append(port).Append(" --remote-allow-origins=*");
            if (originalArgs == null) return sb.ToString();

            for (int i = 0; i < originalArgs.Length; i++)
            {
                string a = originalArgs[i];
                if (a == "--once" || a == "--no-launch" || a == "--update" || a == "--gui" ||
                    a == "--silent" || a == "--install" || a == "--restore" || a == "--uninstall" ||
                    a == "--reset-bundle" || a == "--skip-sync" || a == "--tray" || a == "--autorun" ||
                    a == "--boot-check" || a == "--guard" || a == "--takeover")
                {
                    continue;
                }
                if (a == "--watch" || a == "--port" || a == "--app" || a == "--self-test")
                {
                    if (i + 1 < originalArgs.Length && !originalArgs[i + 1].StartsWith("--"))
                    {
                        i++;
                    }
                    continue;
                }
                sb.Append(' ').Append(a.IndexOf(' ') >= 0 ? ("\"" + a + "\"") : a);
            }
            return sb.ToString();
        }

        private static string SendCdpCommand(ClientWebSocket ws, int id, string method, Dictionary<string, object> paramsObj)
        {
            Dictionary<string, object> cmd = new Dictionary<string, object>();
            cmd["id"] = id;
            cmd["method"] = method;
            if (paramsObj != null)
            {
                cmd["params"] = paramsObj;
            }
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 8 * 1024 * 1024;
            byte[] sendBytes = Encoding.UTF8.GetBytes(ser.Serialize(cmd));
            ws.SendAsync(new ArraySegment<byte>(sendBytes), WebSocketMessageType.Text, true, CancellationToken.None).Wait();

            byte[] recvBuf = new byte[16384];
            DateTime deadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < deadline)
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    WebSocketReceiveResult r;
                    do
                    {
                        r = ws.ReceiveAsync(new ArraySegment<byte>(recvBuf), CancellationToken.None).Result;
                        if (r.MessageType == WebSocketMessageType.Close) return "";
                        ms.Write(recvBuf, 0, r.Count);
                    } while (!r.EndOfMessage);

                    string text = Encoding.UTF8.GetString(ms.ToArray());
                    Dictionary<string, object> msg = ser.Deserialize<Dictionary<string, object>>(text);
                    if (msg != null && msg.ContainsKey("id"))
                    {
                        int msgId;
                        if (int.TryParse(Convert.ToString(msg["id"]), out msgId) && msgId == id)
                        {
                            return text;
                        }
                    }
                }
            }
            return "";
        }

        public static string InjectPayloadAndEvaluate(string wsUrl, string bundleJs, string userMode, bool evaluateDiagnostics)
        {
            string modeSafe = (userMode ?? "auto").Replace("\"", "").Replace("'", "").Replace("\\", "");
            string fullScript = string.Format("window.__NCM_PPI_USER_MODE__ = \"{0}\";\n{1}", modeSafe, bundleJs);

            using (ClientWebSocket ws = new ClientWebSocket())
            {
                CancellationTokenSource cts = new CancellationTokenSource(10000);
                ws.ConnectAsync(new Uri(wsUrl), cts.Token).Wait();

                SendCdpCommand(ws, 1, "Page.enable", null);

                Dictionary<string, object> docParams = new Dictionary<string, object>();
                docParams["source"] = fullScript;
                SendCdpCommand(ws, 2, "Page.addScriptToEvaluateOnNewDocument", docParams);

                Dictionary<string, object> evalParams = new Dictionary<string, object>();
                evalParams["expression"] = fullScript;
                evalParams["returnByValue"] = true;
                SendCdpCommand(ws, 3, "Runtime.evaluate", evalParams);

                string diagJson = "";
                if (evaluateDiagnostics)
                {
                    Dictionary<string, object> diagParams = new Dictionary<string, object>();
                    diagParams["expression"] = "window.__NCM_PPI__ ? JSON.stringify(window.__NCM_PPI__.getDiagnostics()) : ''";
                    diagParams["returnByValue"] = true;
                    string rawResp = SendCdpCommand(ws, 4, "Runtime.evaluate", diagParams);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    Dictionary<string, object> respObj = ser.Deserialize<Dictionary<string, object>>(rawResp);
                    if (respObj != null && respObj.ContainsKey("result"))
                    {
                        Dictionary<string, object> r1 = respObj["result"] as Dictionary<string, object>;
                        if (r1 != null && r1.ContainsKey("result"))
                        {
                            Dictionary<string, object> r2 = r1["result"] as Dictionary<string, object>;
                            if (r2 != null && r2.ContainsKey("value") && r2["value"] != null)
                            {
                                diagJson = r2["value"].ToString();
                            }
                        }
                    }
                }

                try { ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "done", CancellationToken.None).Wait(1000); } catch { }
                return diagJson;
            }
        }
    }
}
