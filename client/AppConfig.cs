using System;
using System.IO;
using System.Web.Script.Serialization;

namespace CloudMusicLayoutFix
{
    public class AppConfig
    {
        public const string Version = "3.1.0";
        public const string AppName = "AcmeNCMui";
        public const string DataDirName = "AcmeNCMui";
        public const string LegacyDataDirName = "BetterNcmUI";
        public const string LegacyDataDirName2 = "CloudMusicLayoutFix";
        public const string DefaultEndpointUrl = "https://party-master-d2ga8povf8e7566d9-1460455995.ap-shanghai.app.tcloudbase.com/ncm-ppi-sync";
        public const string EnvId = "party-master-d2ga8povf8e7566d9";
        public const int DefaultDebugPort = 9222;
        public const string EmbeddedBundleResource = "AcmeNCMui.payload.bundle.js";

        public string EndpointUrl { get; set; }
        public int DebugPort { get; set; }
        public string UserMode { get; set; }
        public string NcmExePath { get; set; }
        public bool AutoSyncOnStart { get; set; }
        public bool AutoWatchTray { get; set; }
        public bool AutoFitNarrowWindow { get; set; }

        public AppConfig()
        {
            EndpointUrl = DefaultEndpointUrl;
            DebugPort = DefaultDebugPort;
            UserMode = "auto";
            NcmExePath = "";
            AutoSyncOnStart = true;
            AutoWatchTray = false;
            AutoFitNarrowWindow = true;
        }

        public static string DataDir
        {
            get
            {
                string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string dir = Path.Combine(baseDir, DataDirName);
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                    TryMigrateLegacyData(Path.Combine(baseDir, LegacyDataDirName), dir);
                    TryMigrateLegacyData(Path.Combine(baseDir, LegacyDataDirName2), dir);
                }
                return dir;
            }
        }

        private static void TryMigrateLegacyData(string legacyDir, string newDir)
        {
            try
            {
                if (!Directory.Exists(legacyDir)) return;
                string[] files = new string[] { "config.json", "shortcut_backup.json" };
                for (int i = 0; i < files.Length; i++)
                {
                    string src = Path.Combine(legacyDir, files[i]);
                    string dst = Path.Combine(newDir, files[i]);
                    if (File.Exists(src) && !File.Exists(dst))
                    {
                        File.Copy(src, dst, false);
                    }
                }
            }
            catch
            {
            }
        }

        public static string ConfigPath
        {
            get { return Path.Combine(DataDir, "config.json"); }
        }

        public static string LocalBundlePath
        {
            get { return Path.Combine(DataDir, "payload.bundle.js"); }
        }

        public static string BundleExeVersionPath
        {
            get { return Path.Combine(DataDir, "bundle_exe_version.txt"); }
        }

        public static string LogPath
        {
            get { return Path.Combine(DataDir, "acme-ncm-ui.log"); }
        }

        public static string BackupPath
        {
            get { return Path.Combine(DataDir, "shortcut_backup.json"); }
        }

        public static string InstalledLauncherPath
        {
            get { return Path.Combine(DataDir, "AcmeNCMui.exe"); }
        }

        private static readonly object LogLock = new object();

        public static void Log(string message)
        {
            string line = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + message;
            lock (LogLock)
            {
                try
                {
                    File.AppendAllText(LogPath, line + Environment.NewLine, new System.Text.UTF8Encoding(false));
                }
                catch
                {
                }
            }
        }

        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string json = File.ReadAllText(ConfigPath, System.Text.Encoding.UTF8);
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppConfig cfg = ser.Deserialize<AppConfig>(json);
                    if (cfg != null)
                    {
                        if (string.IsNullOrEmpty(cfg.EndpointUrl)) cfg.EndpointUrl = DefaultEndpointUrl;
                        if (cfg.DebugPort <= 0 || cfg.DebugPort > 65535) cfg.DebugPort = DefaultDebugPort;
                        if (string.IsNullOrEmpty(cfg.UserMode) ||
                            (cfg.UserMode != "auto" && cfg.UserMode != "compact" && cfg.UserMode != "zoom-fit" && cfg.UserMode != "icon-boost"))
                        {
                            cfg.UserMode = "auto";
                        }
                        return cfg;
                    }
                }
            }
            catch
            {
            }
            return new AppConfig();
        }

        public void Save()
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                string json = ser.Serialize(this);
                File.WriteAllText(ConfigPath, json, new System.Text.UTF8Encoding(false));
            }
            catch
            {
            }
        }
    }
}
