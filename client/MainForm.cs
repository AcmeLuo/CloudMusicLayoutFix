using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CloudMusicLayoutFix
{
    public class MainForm : Form
    {
        private AppConfig _cfg;
        private NotifyIcon _trayIcon;
        private Timer _watchTimer;

        private Label _lblNcmInfo;
        private Label _lblCdpInfo;
        private Label _lblBandwidth;
        private TextBox _txtEndpoint;
        private ComboBox _cmbMode;
        private ListView _lvBlocks;
        private TextBox _txtLog;
        private CheckBox _chkAutoFit;
        private CheckBox _chkWatch;
        private Button _btnApply;
        private Button _btnSyncOnly;

        private bool _allowExit = false;

        public MainForm(AppConfig cfg)
        {
            _cfg = cfg;
            InitializeUi();
            RefreshLocalBlocksView();
            RefreshStatusLabels("待检测");
            Shown += OnFormShown;
            FormClosing += OnFormClosing;
        }

        private void InitializeUi()
        {
            Text = "AcmeNCMui v" + AppConfig.Version + " - 网易云原版高分屏/竖屏排版修复 & TCB 增量热更";
            Size = new Size(760, 640);
            MinimumSize = new Size(700, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(24, 25, 30);
            ForeColor = Color.FromArgb(236, 238, 245);
            Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Regular);
            AutoScaleMode = AutoScaleMode.Dpi;

            // Header card
            Panel pnlStatus = CreateCard(16, 14, 710, 74);
            _lblNcmInfo = CreateLabel("网易云检测中...", 14, 12, 680, 22, true, Color.FromArgb(248, 249, 252));
            _lblCdpInfo = CreateLabel("CDP 通道: 检测中...", 14, 40, 680, 22, false, Color.FromArgb(168, 178, 198));
            pnlStatus.Controls.Add(_lblNcmInfo);
            pnlStatus.Controls.Add(_lblCdpInfo);
            Controls.Add(pnlStatus);

            // Cloud sync card
            Panel pnlCloud = CreateCard(16, 100, 710, 102);
            Label lblUrl = CreateLabel("TCB 增量同步接口 (party-master-d2ga8povf8e7566d9):", 14, 10, 480, 20, false, Color.FromArgb(180, 188, 206));
            _txtEndpoint = new TextBox();
            _txtEndpoint.Location = new Point(14, 34);
            _txtEndpoint.Size = new Size(540, 26);
            _txtEndpoint.BackColor = Color.FromArgb(36, 38, 46);
            _txtEndpoint.ForeColor = Color.White;
            _txtEndpoint.BorderStyle = BorderStyle.FixedSingle;
            _txtEndpoint.Text = _cfg.EndpointUrl;

            _btnSyncOnly = CreateButton("检测云端增量", 566, 32, 128, 28, Color.FromArgb(52, 118, 214));
            _btnSyncOnly.Click += OnSyncOnlyClick;

            _lblBandwidth = CreateLabel("流量统计: 尚未同步", 14, 68, 680, 22, false, Color.FromArgb(116, 214, 152));
            pnlCloud.Controls.Add(lblUrl);
            pnlCloud.Controls.Add(_txtEndpoint);
            pnlCloud.Controls.Add(_btnSyncOnly);
            pnlCloud.Controls.Add(_lblBandwidth);
            Controls.Add(pnlCloud);

            // Mode & actions card
            Panel pnlMode = CreateCard(16, 214, 710, 126);
            Label lblMode = CreateLabel("排版模式:", 14, 16, 70, 22, false, Color.FromArgb(200, 208, 222));
            _cmbMode = new ComboBox();
            _cmbMode.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbMode.Location = new Point(86, 13);
            _cmbMode.Size = new Size(195, 26);
            _cmbMode.BackColor = Color.FromArgb(36, 38, 46);
            _cmbMode.ForeColor = Color.White;
            _cmbMode.Items.AddRange(new object[]
            {
                "原版自适应修复 (auto)",
                "原版紧凑侧栏 (compact)",
                "原版等比缩放 (zoom-fit)",
                "高分屏图标增强 (icon-boost)"
            });
            SelectModeInCombo(_cfg.UserMode);
            _cmbMode.SelectedIndexChanged += OnModeChanged;

            _chkAutoFit = new CheckBox();
            _chkAutoFit.Text = "自动贴合窄屏窗口";
            _chkAutoFit.Location = new Point(304, 14);
            _chkAutoFit.Size = new Size(148, 24);
            _chkAutoFit.Checked = _cfg.AutoFitNarrowWindow;
            _chkAutoFit.CheckedChanged += delegate { _cfg.AutoFitNarrowWindow = _chkAutoFit.Checked; _cfg.Save(); };

            _chkWatch = new CheckBox();
            _chkWatch.Text = "托盘自动守护";
            _chkWatch.Location = new Point(462, 14);
            _chkWatch.Size = new Size(120, 24);
            _chkWatch.Checked = _cfg.AutoWatchTray;
            _chkWatch.CheckedChanged += OnWatchChanged;

            Button btnFitNow = CreateButton("立即贴合窗口", 590, 11, 104, 28, Color.FromArgb(62, 66, 78));
            btnFitNow.Click += OnFitWindowClick;

            _btnApply = CreateButton("一键同步并注入修复", 14, 50, 190, 30, Color.FromArgb(219, 58, 52));
            _btnApply.Click += OnApplyClick;

            Button btnInstall = CreateButton("一劳永逸顶替安装 (--install)", 216, 50, 190, 30, Color.FromArgb(46, 134, 88));
            btnInstall.Click += OnInstallClick;

            Button btnUpdate = CreateButton("不断歌更新 (--update)", 418, 50, 148, 30, Color.FromArgb(56, 62, 74));
            btnUpdate.Click += OnUpdateClick;

            Button btnRestoreExe = CreateButton("还原官方原版", 578, 50, 116, 30, Color.FromArgb(56, 62, 74));
            btnRestoreExe.Click += OnRestoreExeClick;

            Button btnTakeover = CreateButton("接管快捷方式与自启 (无顶替)", 14, 88, 210, 26, Color.FromArgb(48, 52, 62));
            btnTakeover.Click += OnTakeoverClick;

            Button btnRestoreLnk = CreateButton("还原快捷方式", 236, 88, 120, 26, Color.FromArgb(48, 52, 62));
            btnRestoreLnk.Click += OnRestoreLnkClick;

            Button btnReset = CreateButton("重置本地规则包", 368, 88, 130, 26, Color.FromArgb(48, 52, 62));
            btnReset.Click += OnResetBundleClick;

            Button btnOpenLog = CreateButton("打开日志", 510, 88, 90, 26, Color.FromArgb(48, 52, 62));
            btnOpenLog.Click += delegate { try { System.Diagnostics.Process.Start("notepad.exe", AppConfig.LogPath); } catch { } };

            pnlMode.Controls.Add(lblMode);
            pnlMode.Controls.Add(_cmbMode);
            pnlMode.Controls.Add(_chkAutoFit);
            pnlMode.Controls.Add(_chkWatch);
            pnlMode.Controls.Add(btnFitNow);
            pnlMode.Controls.Add(_btnApply);
            pnlMode.Controls.Add(btnInstall);
            pnlMode.Controls.Add(btnUpdate);
            pnlMode.Controls.Add(btnRestoreExe);
            pnlMode.Controls.Add(btnTakeover);
            pnlMode.Controls.Add(btnRestoreLnk);
            pnlMode.Controls.Add(btnReset);
            pnlMode.Controls.Add(btnOpenLog);
            Controls.Add(pnlMode);

            // Code blocks table
            _lvBlocks = new ListView();
            _lvBlocks.Location = new Point(16, 352);
            _lvBlocks.Size = new Size(710, 128);
            _lvBlocks.View = View.Details;
            _lvBlocks.FullRowSelect = true;
            _lvBlocks.GridLines = false;
            _lvBlocks.BackColor = Color.FromArgb(31, 33, 40);
            _lvBlocks.ForeColor = Color.FromArgb(228, 232, 240);
            _lvBlocks.BorderStyle = BorderStyle.FixedSingle;
            _lvBlocks.Columns.Add("代码块 ID (@ppi-block)", 240);
            _lvBlocks.Columns.Add("SHA-256 前8位", 120);
            _lvBlocks.Columns.Add("适用版本", 100);
            _lvBlocks.Columns.Add("代码大小", 110);
            _lvBlocks.Columns.Add("状态", 116);
            Controls.Add(_lvBlocks);

            // Log output
            _txtLog = new TextBox();
            _txtLog.Location = new Point(16, 490);
            _txtLog.Size = new Size(710, 98);
            _txtLog.Multiline = true;
            _txtLog.ReadOnly = true;
            _txtLog.ScrollBars = ScrollBars.Vertical;
            _txtLog.BackColor = Color.FromArgb(18, 19, 23);
            _txtLog.ForeColor = Color.FromArgb(180, 194, 214);
            _txtLog.BorderStyle = BorderStyle.FixedSingle;
            Controls.Add(_txtLog);

            // Tray icon
            _trayIcon = new NotifyIcon();
            _trayIcon.Icon = SystemIcons.Application;
            _trayIcon.Text = "AcmeNCMui v" + AppConfig.Version;
            _trayIcon.Visible = true;
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("显示主面板", null, delegate { Show(); WindowState = FormWindowState.Normal; Activate(); });
            menu.Items.Add("立即同步并注入", null, OnApplyClick);
            menu.Items.Add("退出", null, delegate { _allowExit = true; _trayIcon.Visible = false; Close(); });
            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += delegate { Show(); WindowState = FormWindowState.Normal; Activate(); };

            _watchTimer = new Timer();
            _watchTimer.Interval = 15000;
            _watchTimer.Tick += OnWatchTick;
            _watchTimer.Enabled = _cfg.AutoWatchTray;
        }

        private Panel CreateCard(int x, int y, int w, int h)
        {
            Panel p = new Panel();
            p.Location = new Point(x, y);
            p.Size = new Size(w, h);
            p.BackColor = Color.FromArgb(32, 34, 42);
            return p;
        }

        private Label CreateLabel(string text, int x, int y, int w, int h, bool bold, Color color)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.ForeColor = color;
            l.Font = new Font("Microsoft YaHei UI", bold ? 10F : 9F, bold ? FontStyle.Bold : FontStyle.Regular);
            return l;
        }

        private Button CreateButton(string text, int x, int y, int w, int h, Color bg)
        {
            Button b = new Button();
            b.Text = text;
            b.Location = new Point(x, y);
            b.Size = new Size(w, h);
            b.BackColor = bg;
            b.ForeColor = Color.White;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.Cursor = Cursors.Hand;
            return b;
        }

        private void SelectModeInCombo(string mode)
        {
            if (mode == "compact") _cmbMode.SelectedIndex = 1;
            else if (mode == "zoom-fit") _cmbMode.SelectedIndex = 2;
            else if (mode == "icon-boost") _cmbMode.SelectedIndex = 3;
            else _cmbMode.SelectedIndex = 0;
        }

        private string GetSelectedMode()
        {
            switch (_cmbMode.SelectedIndex)
            {
                case 1: return "compact";
                case 2: return "zoom-fit";
                case 3: return "icon-boost";
                default: return "auto";
            }
        }

        private void AppendLog(string msg)
        {
            AppConfig.Log(msg);
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(AppendLog), msg);
                return;
            }
            _txtLog.AppendText(string.Format("[{0:HH:mm:ss}] {1}\r\n", DateTime.Now, msg));
        }

        private void RefreshStatusLabels(string cdpStatus)
        {
            NcmInfo info = CdpInjector.DetectNcm(_cfg.NcmExePath);
            string verText = string.IsNullOrEmpty(info.Version) ? "未检测到安装" : info.Version;
            string runText = info.IsRunning ? string.Format("运行中 (PID {0})", info.RunningPid) : "未运行";
            string winText = ShortcutManager.GetNcmWindowSummary();
            string modeTag = ShortcutManager.IsInPlaceHealthy(info.ExePath) ? "原位零常驻" : "用户态防覆盖守护";
            _lblNcmInfo.Text = string.Format("网易云 {0} | {1} | {2} | 窗口: {3}", verText, runText, modeTag, winText);
            _lblCdpInfo.Text = "CDP 状态: " + cdpStatus;
        }

        private void RefreshLocalBlocksView()
        {
            _lvBlocks.Items.Clear();
            string bundle = BlockPatcher.ReadLocalBundleText();
            List<BlockInfo> blocks = BlockPatcher.ParseLocalBlocks(bundle);
            for (int i = 0; i < blocks.Count; i++)
            {
                BlockInfo b = blocks[i];
                string target = b.Id.StartsWith("ncm2-") ? "2.x" : (b.Id.StartsWith("ncm3-") ? "3.x" : "全部");
                ListViewItem item = new ListViewItem(b.Id);
                item.SubItems.Add(b.Hash);
                item.SubItems.Add(target);
                item.SubItems.Add(string.Format("{0} B", System.Text.Encoding.UTF8.GetByteCount(b.Code)));
                item.SubItems.Add("本地已就绪");
                _lvBlocks.Items.Add(item);
            }
        }

        private void OnFormShown(object sender, EventArgs e)
        {
            AppendLog("已加载本地模块缓存: " + AppConfig.LocalBundlePath);
            Task.Factory.StartNew(delegate
            {
                int port;
                CdpTarget t = CdpInjector.FindBestPageTarget(_cfg.DebugPort, out port);
                if (t != null)
                {
                    BeginInvoke(new Action(delegate { RefreshStatusLabels(string.Format("已连通端口 {0} ({1})", port, t.Url)); }));
                    string bundle = BlockPatcher.ReadLocalBundleText();
                    CdpInjector.InjectPayloadAndEvaluate(t.WsUrl, bundle, _cfg.UserMode, false);
                    AppendLog("检测到网易云已开启调试端口 " + port + "，已自动热注入最新布局规则。");
                }
                else
                {
                    BeginInvoke(new Action(delegate { RefreshStatusLabels("未连接（点击“一键同步并注入修复”或“顶替安装”）"); }));
                }
            });
        }

        private void OnSyncOnlyClick(object sender, EventArgs e)
        {
            _cfg.EndpointUrl = _txtEndpoint.Text.Trim();
            _cfg.Save();
            _btnSyncOnly.Enabled = false;
            Task.Factory.StartNew(delegate
            {
                NcmInfo info = CdpInjector.DetectNcm(_cfg.NcmExePath);
                SyncResult sr = BlockPatcher.SyncWithCloud(_cfg.EndpointUrl, info.Version, Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height, 1.5);
                BeginInvoke(new Action(delegate
                {
                    _lblBandwidth.Text = sr.Message;
                    _lblBandwidth.ForeColor = sr.Success ? Color.FromArgb(116, 214, 152) : Color.FromArgb(245, 130, 120);
                    AppendLog(sr.Message);
                    RefreshLocalBlocksView();
                    _btnSyncOnly.Enabled = true;
                }));
            });
        }

        private void OnApplyClick(object sender, EventArgs e)
        {
            _cfg.EndpointUrl = _txtEndpoint.Text.Trim();
            _cfg.UserMode = GetSelectedMode();
            _cfg.Save();
            _btnApply.Enabled = false;
            AppendLog("开始执行：云端增量同步 -> CDP 热注入...");

            Task.Factory.StartNew(delegate
            {
                try
                {
                    NcmInfo info = CdpInjector.DetectNcm(_cfg.NcmExePath);
                    if (_cfg.AutoSyncOnStart && !string.IsNullOrEmpty(_cfg.EndpointUrl))
                    {
                        SyncResult sr = BlockPatcher.SyncWithCloud(_cfg.EndpointUrl, info.Version, Screen.PrimaryScreen.Bounds.Width, Screen.PrimaryScreen.Bounds.Height, 1.5);
                        BeginInvoke(new Action(delegate
                        {
                            _lblBandwidth.Text = sr.Message;
                            _lblBandwidth.ForeColor = sr.Success ? Color.FromArgb(116, 214, 152) : Color.FromArgb(245, 190, 110);
                            AppendLog(sr.Message);
                            RefreshLocalBlocksView();
                        }));
                    }

                    int activePort;
                    string err;
                    CdpTarget target = CdpInjector.EnsureNcmWithDebugPort(info.ExePath, _cfg.DebugPort, true, null, out activePort, out err);
                    if (target == null)
                    {
                        AppendLog("注入中止: " + err);
                        return;
                    }

                    string bundle = BlockPatcher.ReadLocalBundleText();
                    string diag = CdpInjector.InjectPayloadAndEvaluate(target.WsUrl, bundle, _cfg.UserMode, true);
                    string fitMsg = "";
                    if (_cfg.AutoFitNarrowWindow) ShortcutManager.FitNcmWindowToWorkArea(out fitMsg);

                    string persisted = ShortcutManager.EnsureUserLauncherInstalled();
                    ShortcutManager.RegisterGuardAutostart(persisted, info.ExePath);
                    if (!ShortcutManager.IsInPlaceHealthy(info.ExePath))
                    {
                        ShortcutManager.StartBackgroundGuardDetached();
                    }

                    BeginInvoke(new Action(delegate
                    {
                        RefreshStatusLabels(string.Format("已注入 (端口 {0})", activePort));
                        AppendLog("注入成功并已持久化开机与防热更守护! " + fitMsg);
                        if (!string.IsNullOrEmpty(diag)) AppendLog("DOM 检测: " + diag);
                    }));
                }
                catch (Exception ex)
                {
                    AppendLog("操作异常: " + ex.Message);
                }
                finally
                {
                    BeginInvoke(new Action(delegate { _btnApply.Enabled = true; }));
                }
            });
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            NcmInfo info = CdpInjector.DetectNcm(_cfg.NcmExePath);
            int code = ShortcutManager.DoInstall(info.ExePath, true);
            AppendLog("顶替安装返回码: " + code);
        }

        private void OnUpdateClick(object sender, EventArgs e)
        {
            NcmInfo info = CdpInjector.DetectNcm(_cfg.NcmExePath);
            int code = ShortcutManager.DoUpdate(info.ExePath, true);
            AppendLog(code == 0 ? "启动器已无损更新（不断歌）！" : ("更新返回码: " + code));
        }

        private void OnRestoreExeClick(object sender, EventArgs e)
        {
            NcmInfo info = CdpInjector.DetectNcm(_cfg.NcmExePath);
            int code = ShortcutManager.DoRestore(info.ExePath, true);
            AppendLog("还原官方原版返回码: " + code);
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            _cfg.UserMode = GetSelectedMode();
            _cfg.Save();
            Task.Factory.StartNew(delegate
            {
                int port;
                CdpTarget t = CdpInjector.FindBestPageTarget(_cfg.DebugPort, out port);
                if (t != null)
                {
                    string bundle = BlockPatcher.ReadLocalBundleText();
                    CdpInjector.InjectPayloadAndEvaluate(t.WsUrl, bundle, _cfg.UserMode, false);
                    AppendLog("已实时切换排版模式为: " + _cfg.UserMode);
                }
            });
        }

        private void OnFitWindowClick(object sender, EventArgs e)
        {
            string msg;
            ShortcutManager.FitNcmWindowToWorkArea(out msg);
            RefreshStatusLabels(_lblCdpInfo.Text.Replace("CDP 状态: ", ""));
            AppendLog(msg);
        }

        private void OnTakeoverClick(object sender, EventArgs e)
        {
            AppendLog(ShortcutManager.TakeoverShortcutsAndAutorun(_cfg.DebugPort));
        }

        private void OnRestoreLnkClick(object sender, EventArgs e)
        {
            AppendLog(ShortcutManager.RestoreOriginals());
        }

        private void OnResetBundleClick(object sender, EventArgs e)
        {
            BlockPatcher.ResetLocalBundleFromEmbedded();
            RefreshLocalBlocksView();
            AppendLog("已将本地 payload.bundle.js 重置为 EXE 内嵌默认版本。");
        }

        private void OnWatchChanged(object sender, EventArgs e)
        {
            _cfg.AutoWatchTray = _chkWatch.Checked;
            _cfg.Save();
            _watchTimer.Enabled = _cfg.AutoWatchTray;
        }

        private void OnWatchTick(object sender, EventArgs e)
        {
            Task.Factory.StartNew(delegate
            {
                int port;
                CdpTarget t = CdpInjector.FindBestPageTarget(_cfg.DebugPort, out port);
                if (t != null)
                {
                    string bundle = BlockPatcher.ReadLocalBundleText();
                    CdpInjector.InjectPayloadAndEvaluate(t.WsUrl, bundle, _cfg.UserMode, false);
                }
            });
        }

        private void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!_allowExit && _cfg.AutoWatchTray && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            if (_trayIcon != null) _trayIcon.Visible = false;
        }
    }
}
