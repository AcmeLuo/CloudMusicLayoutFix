# 技术架构说明 —— AcmeNCMui (v3.1.0)

## 目录结构

```text
payload/payload.bundle.js      8 个纯净原版 @ppi-block 锚点模块（兼容网易云 2.x / 3.x 官方界面）
css/layout-fix.css             原版模式等效纯 CSS 参考对照版
server-tcb/
  ├── admin-cli.js             自动计算 8 位 SHA-256、裁剪废弃块历史并维护 LCS 差分快照
  ├── cloudbaserc.json         腾讯云 TCB 配置（envId: party-master-d2ga8povf8e7566d9）
  └── functions/ncm-ppi-sync/  云函数：HTTP 204 零字节响应 + 行级 Diff patch + 废弃块自动 delete + gzip/br
client/
  ├── AppConfig.cs             AcmeNCMui v3.1.0 配置管理（默认 auto 原版自适应模式，兼容旧目录自动迁移）
  ├── BlockPatcher.cs          内嵌版本校验刷新 + @ppi-block 解析 + 行级 patch 合并与 SHA-256 校验
  ├── CdpInjector.cs           双进程与官方自升级二进制识别、调试端口探测、原生 ClientWebSocket 注入
  ├── ShortcutManager.cs       顶替安装（自动刷新官方备份）、AppData 持久化自启与防覆盖守护、主窗口置前激活与工作区贴合
  ├── MainForm.cs              PerMonitorV2 高 DPI 管理面板与四种原版排版策略实时切换
  └── Program.cs               并行云同步零常驻启动器 + --boot-check 防官方热更自愈守护 + 端到端 --self-test 自检
```

## 核心设计契约

1. **100% 官方原版无损保留**
   * 不修改客户端 `orpheus` 离线包或签名二进制逻辑，仅通过 CEF `Page.addScriptToEvaluateOnNewDocument` 与 `Runtime.evaluate` 注入响应式 CSS 与 DOM 几何属性标记（`data-ncm-gen`、`data-ppi-width`、`data-ppi-mode`）。
   * 常规宽屏（`>1020px`）下保持官方原生布局像素级一致，窄屏与高分屏竖屏下按断点平滑收敛。
2. **CEF 内核与系统编译器兼容**
   * 网易云 3.x 内核为 `Chrome/91.0.4472.164`：所有样式严格兼容 Chromium 91（不使用 Chrome 105+ 的 `@container` 或 `:has()`）。
   * 客户端单文件采用 Windows 系统内置 `.NET Framework 4.8` `csc.exe`（C# 5.0 规范）直接编译，内嵌默认 `payload.bundle.js` 资源，零第三方依赖。
3. **极低带宽增量同步协议（`POST /ncm-ppi-sync`）**
   * 客户端上行仅携带版本号、视口尺寸与本地各 `@ppi-block` 的 8 位哈希字典 `{ p: 1, ncm, vw, vh, dpr, b: { "<id>": "<hash8>" } }`（约 `300 B`）。
   * 若全部哈希一致且无废弃块：服务端直接返回 **`HTTP 204 No Content`（下行 `0 B`）**。
   * 若服务端命中历史快照：下发紧凑行级拷贝/插入指令 `{ id, op: "patch", h, ops }`；否则下发单块 `{ id, op: "replace", h, c }`；服务端已移除的旧模块自动下发 `{ id, op: "delete" }` 触发客户端本地清理。
4. **虚拟列表 `<AutoSizer>` 宽度保护**
   * 网易云 3.x「播客」等页面使用 `ReactVirtualized` 的 `<AutoSizer>`（生成内联 `div[style*="overflow: visible; height: 0px; width: 0px;"]`）。在 `<=990px` 启用 `.ReactVirtualized__Grid { width: 100% !important; }` 时，同步将该 `0px` 测量包裹层设为 `width: 100% !important`，避免百分比宽度乘以 `0px` 导致卡片列表塌缩。

## 当前版本

* **3.1.0**：**100% 纯净官方原版修复架构**（单文件体积 `118 KB`），覆盖网易云 `2.x / 3.x` 顶栏搜索框防压扁、搜索下拉热搜面板防溢出、「播客」首页 `ReactVirtualized` `<AutoSizer>` 塌缩修复、「播客详情页」标签流式折行、底栏角标防碰撞、精选/关注/歌单时长列/设置页自适应、`--boot-check` 防官方自升级覆盖自愈机制，以及腾讯云 TCB `@ppi-block` 极低带宽增量热更。
