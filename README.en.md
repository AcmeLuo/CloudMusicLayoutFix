# AcmeNCMui

NetEase Cloud Music PC hardcodes a ~**1056px** minimum layout width. On secondary monitors, portrait screens, or fractional HiDPI scaling (e.g. 1080p portrait @125% = `864px`, 1600p portrait @200% = `800px`, or `712×1098` portrait displays), window controls clip off the right edge, the search input squashes onto its magnifying-glass icon, search popovers overflow horizontally, Podcast virtualized shelves collapse to `0px`, playlist duration columns vanish, and bottom playbar badges collide.

**AcmeNCMui** fixes these layout defects cleanly at runtime via the CEF DevTools Protocol **without modifying any client packages**—**100% preserving the official NetEase Cloud Music UI and every native feature** across both **2.x and 3.x** clients—paired with **Tencent CloudBase (TCB) ultra-low-bandwidth `@ppi-block` incremental hot-patching** (`HTTP 204` / `0 B` when up-to-date, or a few hundred bytes via line-level LCS diffs + Gzip/Brotli when a rule updates).

![Before vs After Diagram](assets/preview.svg)

## Key Features (v3.1.0 Pure Native Fix)

* **100% Authentic Official UI**: Zero custom overlay UI, zero missing features, zero shortcut hijacking, and pixel-identical layout on standard wide screens (`>1020px`).
* **Full-App Responsive Coverage (Chrome 91 CEF Compatible)**:
  * **Topbar & Search Box**: Converts rigid header grids into fluid flex layouts, locks the `16px` search icon so it never squashes, keeps Settings/Inbox/Skin/Window controls reachable on narrow portrait screens, and constrains `#panel_pc_search_start` / `#panel_pc_search_suggest` popovers inside the viewport.
  * **Playlist Detail, Podcast & `ReactVirtualized` `<AutoSizer>` Recovery**: Eliminates fixed-`168px` `.info` clipping that hid Play All / Collect / Download / More buttons on `#page_pc_songlist` Playlist Detail and `#page_pc_voicelist` Podcast Detail headers, prevents `div[style*="width: 0px"]` AutoSizer wrappers from collapsing `#page_pc_voice` Podcast shelves to `0px`, tightens track-row hover actions, and restores playlist duration columns below `990px`.
  * **Playbar & Subpages**: Eliminates `100w+` like/comment badge collisions on both the default and vinyl playbars, and harmonizes negative-margin scroll containers, 2-column search track cards, Choice grids, Community feeds (`772px` inline grid override), and Settings forms.
* **Zero-Resident Launcher & Self-Healing Update Guard**:
  * Runs cloud incremental sync in parallel with client startup; when installed in-place (`--install`), subsequent launches activate the existing main window and exit immediately with **zero background resident processes**.
  * Persists a user-space launcher in `%LOCALAPPDATA%\AcmeNCMui\AcmeNCMui.exe` with `--boot-check`: exits in `0 ms` when the in-place launcher is intact, and automatically activates a lightweight user-space self-healing guard if an official NetEase Cloud Music self-update overwrites `cloudmusic.exe` (`>=512 KB`) or when running without admin privileges (`--takeover`).
* **Four Real-Time Native Layout Modes**: `auto` (default `204px` sidebar), `compact` (`176px` sidebar), `zoom-fit` (proportional zoom below `960px`), and `icon-boost` (`1.1x` HiDPI vector sharpening).

## Quick Start

1. Download single-file [AcmeNCMui.exe](https://github.com/AcmeLuo/CloudMusicLayoutFix/releases/latest) (~`121 KB`, zero external DLLs, built with Windows built-in `.NET Framework 4.8`).
2. Double-click to open the PerMonitorV2 HiDPI control panel:
   * Click **`--install`** (recommended) for zero-resident automatic injection on every launch, or **`--update`** to upgrade the launcher without interrupting playback.
   * Or click **Apply** for one-click live injection without modifying any files on disk.

## Build & Cloud Deploy

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1      # Syncs @ppi-block hashes & builds AcmeNCMui.exe
powershell -ExecutionPolicy Bypass -File .\deploy-tcb.ps1 # Deploys ncm-ppi-sync cloud function to Tencent CloudBase
```

Config, cached bundle, and logs are stored in `%LOCALAPPDATA%\AcmeNCMui\`.

## License

MIT
