# AcmeNCMui

网易云音乐 PC 版在副屏、竖屏或特殊高分屏缩放下会出现排版错乱：右上角最小化/关闭按钮被裁出视口、顶栏搜索框与放大镜图标挤压变形、搜索热搜榜下拉浮层右侧溢出、歌单「时长」列消失、「播客」页虚拟列表宽度塌缩叠字、底栏红心角标与评论图标重叠。原因在于官方前端给主框架写死了约 **1056px** 的最小宽度，当屏幕可用 CSS 宽度低于该阈值（例如 1080p 竖屏 @125% = `864px`、1600p 竖屏 @200% = `800px`、`712×1098` 竖向副屏等）时便会触发溢出。

**AcmeNCMui** **不解包、不篡改客户端任何原始资源包**，**100% 保留网易云官方原版界面与全部原生功能**（私人漫游无限循环、心动模式、黑胶 VIP 无损/母带与空间音感、鲸云音效、桌面歌词、评论互动、播客、云盘与本地音乐），兼容 **网易云音乐 2.x 与 3.x 全版本**，通过 CEF 调试通道注入模块化响应式规则，并内置**腾讯云 CloudBase（TCB）极低带宽增量代码热更新**（无更新返回 `HTTP 204` **0 字节**，单块改动通过行级 Diff + Gzip/Brotli 仅下发 **数百字节**，无需重新下载完整 `.exe`）。

![修复前后原理对比](assets/preview.svg)

## 核心特性（v3.1.0 纯净原版修复）

* **100% 纯正原版体验**：零自定义覆盖界面、零功能缺失、零快捷键劫持；在常规宽屏（`>1020px`）下与官方原版像素级一致。
* **全页面响应式根治（兼容 Chrome 91 CEF 内核）**：
  * **顶栏与搜索框重构**：网格改弹性流式布局，锁定搜索框放大镜 `16px` 几何尺寸不被压扁；窄屏（`<=820px`）下完整保留搜索、听歌识曲、头像、消息、设置、换肤及窗口控制按钮。
  * **搜索下拉面板防溢出**：约束 `#panel_pc_search_start` 与 `#panel_pc_search_suggest` 浮层宽度，热搜榜、历史记录与联想列表在竖屏下完整收敛于视口内。
  * **歌单详情、播客与 `ReactVirtualized` 虚拟列表修复**：解除窄视口下「歌单详情页」（`#page_pc_songlist`）与「播客详情页」（`#page_pc_voicelist`）头部 `.info` 固定 `168px` 高度对「播放全部 / 收藏 / 下载 / 更多」按钮组的裁切隐藏，配平创建者与标签流式换行及曲目行悬浮操作按钮间距；解决 `<AutoSizer>` `0px` 测量层导致的「播客」页（`#page_pc_voice`）卡片宽度塌缩叠字，同时找回窄屏消失的歌单「时长」列。
  * **底部播放栏与子页面配平**：消除底栏红心 `100w+` 角标与评论图标碰撞（同时兼容默认底栏与黑胶歌词页底栏）；配平负边距滚动容器、搜索结果双列曲目卡、精选歌单网格、关注动态 `772px` 硬编码网格及设置页表单换行。
* **腾讯云 TCB 极低带宽增量热更**：规则包按 `/* @ppi-block:<id>@<hash8> */` 拆分为 8 个独立模块，服务端对比哈希后仅下发行级 LCS 差分 `patch`、单块 `replace` 或废弃块 `delete`，本地原地合并并执行 `SHA-256` 校验；已是最新时返回 **`HTTP 204`（下行 `0 B`）**。
* **零常驻启动器与防官方热更自愈守护**：
  * 云端增量同步与客户端启动并行执行，不拖慢冷启动；原位顶替状态（`--install`）下二次点击图标秒激活主窗口并自动退出，**零后台常驻进程**。
  * **双重防自升级覆盖保护**：工具自动持久化启动器副本至 `%LOCALAPPDATA%\AcmeNCMui\AcmeNCMui.exe` 并注册登录自检（`--boot-check`）。当原位顶替正常时自检毫秒级退出（零常驻）；一旦检测到网易云官方在线更新覆盖了 `cloudmusic.exe`（`>=512 KB`）或以免管理员模式运行，自动无缝切换至用户态自愈守护，拦截未带调试端口的原生启动并自动注入修复，同时 `--install` / `--update` 会自动用新版官方程序刷新 `cloudmusic.real.exe` 备份，绝不回退旧版客户端。
* **PerMonitorV2 高 DPI 管理面板**：支持一键顶替安装、不断歌无损更新、还原官方原版、窗口贴合工作区、实时流量统计，以及四种原版排版策略即时切换：
  * `auto`（默认）：原版自适应修复（完整保留原生 `204px` 侧栏）
  * `compact`：原版紧凑侧栏（窄屏下侧栏收窄至 `176px`，释放主内容区宽度）
  * `zoom-fit`：原版等比缩放（`<960px` 窗口按比例平滑缩放）
  * `icon-boost`：高分屏图标增强（`1.1x` 矢量几何精度放大）

## 修复效果对比

同一块竖屏副屏、同一个窗口，上方为官方原生未修复状态，下方为注入修复后效果：

![修复前](assets/before.png)

![修复后](assets/after.png)

## 快速使用

1. 下载单文件 [AcmeNCMui.exe](https://github.com/AcmeLuo/CloudMusicLayoutFix/releases/latest)（约 **121 KB**，基于系统内置 `.NET Framework 4.8` 编译，免安装、零外部 DLL 依赖，内嵌完整离线规则包）。
2. 双击打开可视化管理面板：
   * **方式 A — 一劳永逸顶替安装（推荐）**：点击 **「一劳永逸顶替安装 (--install)」**，工具会将官方主程序备份为 `cloudmusic.real.exe` 并接管启动入口（同时注册防官方热更自检）。此后无论从桌面、任务栏、开始菜单还是开机自启打开网易云，都会自动完成增量同步与排版注入，注入完毕即退出。
   * **方式 B — 免安装即时注入**：点击 **「一键同步并注入修复」**，不改动安装目录任何文件，直接热注入当前网易云进程并自动持久化用户态开机自愈守护。
   * **方式 C — 免管理员接管自启与守护**：点击 **「接管快捷方式与自启 (无顶替)」**（或命令行 `--takeover`），无需管理员权限即可持久化至 `%LOCALAPPDATA%\AcmeNCMui\`，接管快捷方式、开机自启及防覆盖自愈守护。
3. 若已顶替安装过旧版，点击 **「不断歌更新 (--update)」** 即可在不中断当前音乐播放的情况下更新启动器。

### 命令行参数

| 参数 | 作用 |
| :--- | :--- |
| `--gui` | 强制打开可视化管理面板（即使已完成顶替安装） |
| `--install` | 顶替安装为默认启动器（自动备份并刷新新版官方 `cloudmusic.real.exe`，并注册防覆盖自检） |
| `--update` | 无损更新已顶替安装的启动器（不中断正在播放的音乐） |
| `--takeover` | 免管理员持久化至 `%LOCALAPPDATA%\AcmeNCMui\`，接管快捷方式、开机自启与防覆盖自愈守护 |
| `--boot-check` | 登录自检：原位顶替完好时毫秒级退出（零常驻）；被官方热更覆盖时自动转入用户态自愈守护 |
| `--restore` / `--uninstall` | 完整还原官方原版 `cloudmusic.exe`、快捷方式与开机启动项 |
| `--once` / `--silent` | 静默增量同步并注入一次后立即退出 |
| `--watch <秒>` | 注入后继续守护页面重载指定秒数（默认 `20` 秒，上限 `120` 秒） |
| `--port <端口>` | 指定 CEF 调试端口（默认 `9222`） |
| `--app <路径>` | 手动指定 `cloudmusic.exe` 路径 |
| `--reset-bundle` | 将本地缓存规则重置为 EXE 内嵌默认版本 |
| `--self-test [URL]` | 执行端到端云同步 + CDP 注入 + 全界面溢出几何诊断并输出 JSON 报告 |

## 模块化增量架构（`server-tcb/`）

注入包 [payload/payload.bundle.js](payload/payload.bundle.js) 共包含 **8 个纯净原版 `@ppi-block` 模块**：

| 模块 ID | 适用版本 | 职责说明 |
| :--- | :---: | :--- |
| `core-bootstrap` | 全部 | 版本与视口状态探测、搜索 Portal 标记、旧版残留清理与几何溢出诊断 |
| `common-hidpi-icons` | 全部 | 分数倍 DPI 矢量图标防压缩与 `icon-boost` 增强 |
| `ncm3-topbar-search` | `3.x` | 顶栏弹性流式重构、搜索框防压扁、窄屏功能图标保留与搜索下拉浮层防溢出 |
| `ncm3-sidebar-responsive` | `3.x` | 原生 `204px` 侧栏保护与 `compact` 模式 `176px` 紧凑侧栏适配 |
| `ncm3-playbar-icons` | `3.x` | 默认底栏与黑胶页底栏自适应弹性间距、红心与评论角标防碰撞 |
| `ncm3-pages-and-scroll` | `3.x` | 负边距滚动容器、`ReactVirtualized` `<AutoSizer>`、播客首页与详情、精选、关注、歌单时长列、设置页与 `zoom-fit` 缩放 |
| `ncm3-vinyl-lyrics` | `3.x` | 官方黑胶播放歌词页与超窄歌单头部防横向裁切 |
| `ncm2-legacy-compat` | `2.x` | 网易云音乐 `2.x` 经典版顶栏、侧栏与播放栏窄屏兼容 |

自行编译与部署云端规则流程：

```powershell
# 1. 重算 @ppi-block SHA-256 哈希、更新 server-tcb/.../blocks.json 并编译单文件 AcmeNCMui.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 2. 部署增量同步云函数至腾讯云 TCB（客户端下次启动自动按块热更新，无需重发 exe）
powershell -ExecutionPolicy Bypass -File .\deploy-tcb.ps1
```

## 本地文件位置

* 配置与缓存目录：`%LOCALAPPDATA%\AcmeNCMui\`（自动兼容迁移旧版 `BetterNcmUI` / `CloudMusicLayoutFix` 配置）
* 本地热更规则缓存：`%LOCALAPPDATA%\AcmeNCMui\payload.bundle.js`
* 运行日志：`%LOCALAPPDATA%\AcmeNCMui\acme-ncm-ui.log`
* 技术架构文档：[docs/TECHNICAL.md](docs/TECHNICAL.md) ｜ [English README](README.en.md)

## License

MIT
