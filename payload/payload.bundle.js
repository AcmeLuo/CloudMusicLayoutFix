/* AcmeNCMui v3.1.0 Pure Native Layout Fix Payload - Auto-synced hashes via admin-cli.js */

/* @ppi-block:core-bootstrap@5ac7b8cd */
(function () {
  var ns = window.__NCM_PPI__ = window.__NCM_PPI__ || {};
  ns.brand = "AcmeNCMui";
  ns.version = "3.1.0";
  ns.active = true;
  ns.styles = ns.styles || {};

  function normalizeNativeMode(m) {
    if (m === "auto" || m === "compact" || m === "zoom-fit" || m === "icon-boost") return m;
    return "auto";
  }

  function resolveInitialMode() {
    return normalizeNativeMode(window.__NCM_PPI_USER_MODE__);
  }

  ns.uiMode = resolveInitialMode();

  ns.setStyle = function (id, css) {
    var existing = document.querySelector('style[data-ppi-block="' + id + '"]');
    if (!existing) {
      existing = document.createElement("style");
      existing.setAttribute("data-ppi-block", id);
      existing.type = "text/css";
      (document.head || document.documentElement).appendChild(existing);
    }
    if (existing.textContent !== css) {
      existing.textContent = css;
    }
    ns.styles[id] = css;
  };

  ns.detectGeneration = function () {
    if (document.getElementById("page_pc_main_nav") ||
        document.getElementById("page_pc_main_tab") ||
        document.getElementById("page_pc_mini_bar") ||
        document.querySelector('[class*="RightContainer_"]') ||
        document.querySelector('[class*="AppEle_"]')) {
      return "3";
    }
    if (document.getElementById("g-topbar") ||
        document.getElementById("music-163-com") ||
        document.querySelector(".m-playbar") ||
        document.querySelector(".g-sd")) {
      return "2";
    }
    var ua = navigator.userAgent || "";
    if (/NeteaseMusicDesktop\/3\./.test(ua)) return "3";
    if (/NeteaseMusicDesktop\/2\./.test(ua)) return "2";
    return "3";
  };

  ns.cleanupLegacyArtifacts = function () {
    // 1. Remove any legacy custom UI DOM nodes, timers, observers, and listeners
    var legacyIds = ["ppi-sidebar-toggle", "bncm-app-root", "bncm-return-pill", "bncm-toast", "bncm-spotlight-backdrop"];
    for (var d = 0; d < legacyIds.length; d++) {
      var el = document.getElementById(legacyIds[d]);
      if (el && el.parentNode) el.parentNode.removeChild(el);
    }
    if (ns._uiTicker) { clearInterval(ns._uiTicker); ns._uiTicker = null; }
    if (ns._bncmRo) { try { ns._bncmRo.disconnect(); } catch (e) {} ns._bncmRo = null; }
    if (ns._uiWinCleanup) { try { ns._uiWinCleanup(); } catch (e) {} ns._uiWinCleanup = null; }
    if (ns._onKeyDown) { document.removeEventListener("keydown", ns._onKeyDown, true); ns._onKeyDown = null; }
    if (ns._onKeyUp) { document.removeEventListener("keyup", ns._onKeyUp, true); ns._onKeyUp = null; }
    delete ns.uiApp;
    delete ns.bridge;
    try { localStorage.removeItem("bncm_ui_mode"); } catch (e) {}

    document.documentElement.removeAttribute("data-ppi-sidebar-expanded");
    document.documentElement.removeAttribute("data-bncm-ui");
    if (document.body && document.body.style && document.body.style.overflow === "hidden") {
      document.body.style.overflow = "";
    }

    // 2. Clean obsolete style blocks
    var obsolete = ["ncm3-topbar-layout", "ncm3-content-grid", "ncm3-ui-theme"];
    for (var i = 0; i < obsolete.length; i++) {
      var st = document.querySelector('style[data-ppi-block="' + obsolete[i] + '"]');
      if (st && st.parentNode) st.parentNode.removeChild(st);
      if (ns.styles && ns.styles[obsolete[i]]) delete ns.styles[obsolete[i]];
    }
  };

  ns.detectAndTagDom = function () {
    var root = document.documentElement;
    var gen = ns.detectGeneration();
    root.setAttribute("data-ncm-gen", gen);

    if (gen === "3") {
      var tab = document.getElementById("page_pc_main_tab");
      if (tab) tab.setAttribute("data-ppi-zone", "sidebar");

      var nav = document.getElementById("page_pc_main_nav");
      if (nav) {
        nav.setAttribute("data-ppi-zone", "topbar");
        var iconBar = nav.querySelector('[class*="IconBar_"]');
        if (iconBar) iconBar.setAttribute("data-ppi-zone", "winbtns");
        var search = nav.querySelector('[class*="DomWarpper_"], input[type="text"], [class*="Search"]');
        if (search) {
          var sBox = search.closest('[class*="DomWarpper_"]') || search;
          sBox.setAttribute("data-ppi-zone", "search");
        }
      }

      var rightSec = document.querySelector('section[class*="RightContainer_"]') ||
                     (nav ? nav.parentElement : null);
      if (rightSec && rightSec !== document.body) {
        rightSec.setAttribute("data-ppi-zone", "main-section");
      }

      var appEl = document.querySelector('[class*="AppEle_"]') ||
                  (document.getElementById("root") && document.getElementById("root").firstElementChild);
      if (appEl && appEl.tagName === "DIV") {
        appEl.setAttribute("data-ppi-zone", "app-shell");
      }

      var miniBars = document.querySelectorAll("#page_pc_mini_bar");
      for (var i = 0; i < miniBars.length; i++) {
        miniBars[i].setAttribute("data-ppi-zone", "playbar");
      }
    }
  };

  ns.tagPortals = function () {
    var inners = document.querySelectorAll(".cmd-portal-inner");
    for (var i = 0; i < inners.length; i++) {
      var el = inners[i];
      var isSearch = !!(
        el.querySelector("#panel_pc_search_start") ||
        el.querySelector("#panel_pc_search_suggest") ||
        el.querySelector('[class*="SearchResults_"]')
      );
      if (isSearch) {
        if (el.getAttribute("data-ppi-portal") !== "search") {
          el.setAttribute("data-ppi-portal", "search");
        }
      } else if (el.getAttribute("data-ppi-portal") === "search") {
        el.removeAttribute("data-ppi-portal");
      }
    }
  };

  ns.updateViewportState = function () {
    var root = document.documentElement;
    var vw = window.innerWidth || 1024;
    var vh = window.innerHeight || 768;
    var dpr = window.devicePixelRatio || 1;
    var mode = resolveInitialMode();
    ns.uiMode = mode;

    var widthCat = "normal";
    if (vw < 780) {
      widthCat = "ultra-narrow";
    } else if (vw < 1020) {
      widthCat = "narrow";
    }

    root.setAttribute("data-ppi-width", widthCat);
    root.setAttribute("data-ppi-aspect", vh > vw ? "portrait" : "landscape");
    root.setAttribute("data-ppi-dpr", (dpr % 1 !== 0) ? "fractional" : (dpr > 1 ? "retina" : "standard"));
    root.setAttribute("data-ppi-mode", mode);

    if (mode === "zoom-fit" && vw < 960) {
      root.style.setProperty("--ppi-zoom-scale", String(Math.max(0.75, Math.min(1, vw / 960)).toFixed(3)));
    } else {
      root.style.setProperty("--ppi-zoom-scale", "1");
    }

    ns.state = { vw: vw, vh: vh, dpr: dpr, widthCat: widthCat, mode: mode, gen: root.getAttribute("data-ncm-gen") };
  };

  ns.refresh = function () {
    ns.cleanupLegacyArtifacts();
    ns.detectAndTagDom();
    ns.tagPortals();
    ns.updateViewportState();
  };

  ns.setMode = function (mode) {
    var next = normalizeNativeMode(mode);
    window.__NCM_PPI_USER_MODE__ = next;
    ns.uiMode = next;
    ns.refresh();
  };

  ns.getDiagnostics = function () {
    ns.refresh();
    var vw = window.innerWidth;
    var vh = window.innerHeight;
    var nav = document.getElementById("page_pc_main_nav");
    var iconBar = nav ? nav.querySelector('[class*="IconBar_"]') : null;
    var winBar = nav ? nav.querySelector('[class*="WindowOpBarContainer_"]') : null;
    var search = nav ? nav.querySelector('[class*="DomWarpper_"]') : null;
    var searchIcon = nav ? nav.querySelector('[class*="SearchWrapper"] .cmd-icon-search') : null;
    var miniIcons = nav ? nav.querySelector('[class*="MiniModeIconBar"]') : null;
    var rightSec = document.querySelector('section[class*="RightContainer_"]');
    var sidebar = document.getElementById("page_pc_main_tab");

    var bars = document.querySelectorAll("#page_pc_mini_bar .default-bar-wrapper, #page_pc_mini_bar .vinyl-page-bar-wrapper");
    var playbarWrap = null;
    for (var i = 0; i < bars.length; i++) {
      var br = bars[i].getBoundingClientRect();
      if (br.height > 0 && br.top >= 0 && br.top < vh) {
        playbarWrap = bars[i];
        break;
      }
    }
    var midBar = playbarWrap ? playbarWrap.querySelector(".middle") : null;
    var rightSide = playbarWrap ? playbarWrap.querySelector(".right-side") : null;
    var leftSide = playbarWrap ? playbarWrap.querySelector(".side:first-child") : null;
    var songInfo = playbarWrap ? playbarWrap.querySelector('[class*="songPlayInfo"]') : null;
    var commentWrap = playbarWrap ? playbarWrap.querySelector(".red-star-comment-wrapper") : null;

    function rectObj(el) {
      if (!el) return null;
      var r = el.getBoundingClientRect();
      return { l: Math.round(r.left), t: Math.round(r.top), r: Math.round(r.right), b: Math.round(r.bottom), w: Math.round(r.width), h: Math.round(r.height) };
    }
    function overlaps(a, b) {
      if (!a || !b) return false;
      return a.l < b.r - 1 && a.r > b.l + 1 && a.t < b.b - 1 && a.b > b.t + 1;
    }

    var overflows = [];
    var seenKeys = {};
    var all = document.querySelectorAll("*");
    for (var k = 0; k < all.length; k++) {
      var el = all[k];
      var cls = typeof el.className === "string" ? el.className : "";
      if (cls.indexOf("item-sub") >= 0 || cls.indexOf("rail-wrapper") >= 0 ||
          cls.indexOf("marquee") >= 0 || cls.indexOf("StyledScrollContainer_") >= 0 ||
          cls.indexOf("initial-child-container") >= 0 || cls.indexOf("child") === 0) {
        continue;
      }
      var er = el.getBoundingClientRect();
      if (er.width <= 2 || er.height <= 2 || er.bottom < 0 || er.top > vh) continue;
      var ecs = getComputedStyle(el);
      if (ecs.display === "none" || ecs.visibility === "hidden" || parseFloat(ecs.opacity) === 0) continue;
      var insideClip = false;
      var p = el.parentElement;
      while (p && p !== document.body) {
        var pc = typeof p.className === "string" ? p.className : "";
        var pcs = getComputedStyle(p);
        if (pcs.overflowX === "hidden" || pcs.overflow === "hidden" ||
            pc.indexOf("BannerView") >= 0 || pc.indexOf("GridCarouselWrapper") >= 0 ||
            pc.indexOf("rail-wrapper") >= 0 || pc.indexOf("MarqueeWrapper") >= 0 || pc.indexOf("overflow-x") >= 0) {
          insideClip = true;
          break;
        }
        p = p.parentElement;
      }
      if (insideClip) continue;
      if (er.right > vw + 3 || er.left < -3) {
        var key = el.tagName + ":" + el.id + ":" + cls.split(" ")[0];
        if (!seenKeys[key]) {
          seenKeys[key] = true;
          overflows.push(key + "[" + Math.round(er.left) + ".." + Math.round(er.right) + "]");
        }
      }
    }

    var rSearch = rectObj(search);
    var rIconBar = rectObj(iconBar);
    var rWinBar = rectObj(winBar);
    var rRightSec = rectObj(rightSec);
    var rSidebar = rectObj(sidebar);
    var rLeft = rectObj(leftSide);
    var rMid = rectObj(midBar);
    var rRight = rectObj(rightSide);
    var rSongInfo = rectObj(songInfo);
    var rComment = rectObj(commentWrap);
    var rMini = rectObj(miniIcons);
    var closeVisible = rWinBar ? (rWinBar.r <= vw + 1) : (rIconBar ? rIconBar.r <= vw + 1 : true);

    return {
      active: true,
      brand: ns.brand,
      version: ns.version,
      mode: ns.uiMode,
      gen: document.documentElement.getAttribute("data-ncm-gen"),
      widthCat: document.documentElement.getAttribute("data-ppi-width"),
      aspect: document.documentElement.getAttribute("data-ppi-aspect"),
      dprCat: document.documentElement.getAttribute("data-ppi-dpr"),
      vw: vw,
      vh: vh,
      dpr: window.devicePixelRatio || 1,
      scrollWidth: document.documentElement.scrollWidth,
      rightSectionRect: rRightSec,
      sidebarRect: rSidebar,
      searchRect: rSearch,
      searchIconWidth: searchIcon ? Math.round(searchIcon.getBoundingClientRect().width) : 0,
      miniIconsVisible: !!(rMini && rMini.w > 0),
      iconBarRect: rIconBar,
      winBarRect: rWinBar,
      playbarType: playbarWrap ? playbarWrap.className : "",
      playbarLeftRect: rLeft,
      playbarSongInfoRect: rSongInfo,
      playbarCommentRect: rComment,
      playbarMidRect: rMid,
      playbarRightRect: rRight,
      closeVisible: closeVisible,
      winBarFitsViewport: closeVisible,
      searchOverlapsIconBar: overlaps(rSearch, rIconBar),
      playbarMidOverlapsRight: overlaps(rMid, rRight),
      playbarLeftOverlapsMid: overlaps(rLeft, rMid),
      playbarCommentOverlapsMid: overlaps(rComment, rMid),
      viewportOverflowCount: overflows.length,
      overflowSamples: overflows.slice(0, 15),
      blocksLoaded: Object.keys(ns.styles || {})
    };
  };

  if (!ns._listenersBound) {
    ns._listenersBound = true;
    var timer = null;
    var scheduleRefresh = function () {
      if (timer) clearTimeout(timer);
      timer = setTimeout(ns.refresh, 60);
    };
    window.addEventListener("resize", scheduleRefresh, { passive: true });
    window.addEventListener("DOMContentLoaded", scheduleRefresh);
    window.addEventListener("load", scheduleRefresh);
    document.addEventListener("focusin", function () { setTimeout(ns.tagPortals, 30); }, true);
    document.addEventListener("input", function () { setTimeout(ns.tagPortals, 50); }, true);

    if (typeof MutationObserver !== "undefined") {
      ns._mo = new MutationObserver(function (muts) {
        var needPortal = false;
        var needDom = false;
        for (var i = 0; i < muts.length; i++) {
          var t = muts[i].target;
          if (t && t.className && typeof t.className === "string") {
            if (t.className.indexOf("portal") >= 0 || t.className.indexOf("popover") >= 0) {
              needPortal = true;
            }
          }
          if (muts[i].addedNodes && muts[i].addedNodes.length > 0) {
            needPortal = true;
            if (t === document.body || (t && t.id === "root")) needDom = true;
          }
        }
        if (needPortal) ns.tagPortals();
        if (needDom) scheduleRefresh();
      });
      if (document.documentElement) {
        ns._mo.observe(document.documentElement, { childList: true, subtree: true });
      }
    }
  }

  ns.refresh();
})();
/* @ppi-end:core-bootstrap */

/* @ppi-block:common-hidpi-icons@094bd0a9 */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    'html[data-ppi-dpr="fractional"] svg, html[data-ppi-dpr="retina"] svg {',
    '  shape-rendering: geometricPrecision;',
    '}',
    'html[data-ncm-gen] button > svg, html[data-ncm-gen] [role="button"] > svg,',
    'html[data-ncm-gen] [class*="IconBar_"] svg, html[data-ncm-gen] [class*="WindowOpBarContainer_"] svg,',
    'html[data-ncm-gen] #page_pc_mini_bar svg, html[data-ncm-gen] .m-playbar svg {',
    '  flex-shrink: 0 !important;',
    '}',
    'html[data-ppi-mode="icon-boost"] #page_pc_main_nav svg,',
    'html[data-ppi-mode="icon-boost"] #page_pc_mini_bar svg,',
    'html[data-ppi-mode="icon-boost"] #page_pc_main_tab svg {',
    '  transform: scale(1.1);',
    '  transform-origin: center;',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("common-hidpi-icons", css);
})();
/* @ppi-end:common-hidpi-icons */

/* @ppi-block:ncm3-topbar-search@5d53f1f4 */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    '/* 1. Main content section: allow shrinking below hardcoded 852px (pixel-identical on wide screens) */',
    'html[data-ncm-gen="3"] [class*="RightContainer"],',
    'html[data-ncm-gen="3"] [data-ppi-zone="main-section"] {',
    '  flex: 1 1 0 !important;',
    '  min-width: 0 !important;',
    '}',
    '/* 2. HeaderRow: grid -> flex preserving original ordering & drag spacers */',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] {',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  min-width: 0 !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > .draggable:empty {',
    '  flex: 0 0 auto !important;',
    '  width: 8px !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > .draggable:empty:nth-child(6),',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > .draggable:empty:nth-child(8) {',
    '  width: 20px !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*="listening"] {',
    '  flex: 0 0 auto !important;',
    '  width: 36px !important;',
    '  align-self: stretch !important;',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  justify-content: center !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*="HistoryIcon"] {',
    '  flex: 0 0 auto !important;',
    '}',
    '/* 3. Window control bar always unclipped */',
    'html[data-ncm-gen="3"] [class*="IconBar"] {',
    '  flex: 0 0 auto !important;',
    '  width: auto !important;',
    '  max-width: none !important;',
    '  overflow: visible !important;',
    '}',
    '/* 4. Search input box rebuild: NEVER squash search magnifying glass icon onto text! */',
    'html[data-ncm-gen="3"] [class*="DomWarpper"],',
    'html[data-ncm-gen="3"] [data-ppi-zone="search"] {',
    '  flex: 1 1 110px !important;',
    '  width: auto !important;',
    '  min-width: 92px !important;',
    '  max-width: 258px !important;',
    '  overflow: hidden !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] {',
    '  width: 100% !important;',
    '  max-width: 100% !important;',
    '  min-width: 0 !important;',
    '  display: block !important;',
    '  overflow: hidden !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-input-wrapper,',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] [class*="searchbox"] {',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  width: 100% !important;',
    '  max-width: 100% !important;',
    '  min-width: 0 !important;',
    '  box-sizing: border-box !important;',
    '  overflow: hidden !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-input-prefix {',
    '  flex: 0 0 32px !important;',
    '  width: 32px !important;',
    '  min-width: 32px !important;',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  justify-content: center !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-input-prefix button,',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-input-prefix .cmd-button-content {',
    '  flex: 0 0 28px !important;',
    '  width: 28px !important;',
    '  min-width: 28px !important;',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  justify-content: center !important;',
    '  padding: 0 !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-icon-search {',
    '  flex: 0 0 16px !important;',
    '  width: 16px !important;',
    '  min-width: 16px !important;',
    '  height: 16px !important;',
    '  min-height: 16px !important;',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  justify-content: center !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-icon-search svg {',
    '  width: 16px !important;',
    '  height: 16px !important;',
    '  flex-shrink: 0 !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] input.cmd-input {',
    '  flex: 1 1 0% !important;',
    '  width: 0 !important;',
    '  min-width: 0 !important;',
    '  padding: 1px 6px 1px 2px !important;',
    '  box-sizing: border-box !important;',
    '  text-overflow: ellipsis !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-input-suffix,',
    'html[data-ncm-gen="3"] [class*="SearchWrapper"] .cmd-input-clear-icon {',
    '  flex: 0 0 auto !important;',
    '  margin-right: 4px !important;',
    '}',
    '/* 5. User profile bar (exact prefix Bar_, never match IconBar_ / MiniModeIconBar_) */',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > [class^="Bar_"],',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*=" Bar_"] {',
    '  flex: 0 1 auto !important;',
    '  min-width: 0 !important;',
    '  margin-left: auto !important;',
    '  margin-right: -10px !important;',
    '}',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > [class^="Bar_"] [class*="Row_"],',
    'html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*=" Bar_"] [class*="Row_"] {',
    '  min-width: 0 !important;',
    '  overflow: hidden !important;',
    '  text-overflow: ellipsis !important;',
    '  white-space: nowrap !important;',
    '}',
    '/* 6. Narrow screens (<960px): hide nickname text first */',
    '@media (max-width: 960px) {',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="Row_"] {',
    '    display: none !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class^="Bar_"],',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*=" Bar_"] {',
    '    flex: 0 0 auto !important;',
    '    margin-right: 0 !important;',
    '  }',
    '}',
    '/* 7. Extra-narrow (<820px, e.g. 712px portrait): KEEP Settings/Inbox/Skin icons visible and reachable! */',
    '@media (max-width: 820px) {',
    '  html[data-ncm-gen="3"] #page_pc_main_nav {',
    '    padding: 0 10px 0 14px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > .draggable:empty {',
    '    width: 4px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > .draggable:empty:nth-child(6),',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > .draggable:empty:nth-child(8) {',
    '    width: 6px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*="HistoryIcon"] {',
    '    width: 24px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*="listening"] {',
    '    width: 28px !important;',
    '  }',
    '  /* Keep avatar, hide redundant VIP badge text + dropdown arrow at <=780px to fit Settings gear */',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class^="Bar_"] > [class*="Content_"],',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*=" Bar_"] > [class*="Content_"],',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class^="Bar_"] .cmd-icon-unfold,',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] > [class*=" Bar_"] .cmd-icon-unfold {',
    '    display: none !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="IconBar"] {',
    '    gap: 6px !important;',
    '    display: flex !important;',
    '    align-items: center !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="IconBar"] > [class*="Divider"],',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="MiniModeIconBar"] > [class*="Divider"] {',
    '    display: none !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="MiniModeIconBar"] {',
    '    display: flex !important;',
    '    width: auto !important;',
    '    gap: 8px !important;',
    '    align-items: center !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="WindowOpBarContainer"] {',
    '    display: flex !important;',
    '    width: auto !important;',
    '    gap: 6px !important;',
    '    align-items: center !important;',
    '  }',
    '  /* Hide mini-player button inside WindowOpBarContainer on <=760px if space tight, keep min/max/close */',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="WindowOpBarContainer"] .cmd-icon-mini {',
    '    display: none !important;',
    '  }',
    '}',
    '@media (max-width: 640px) {',
    '  html[data-ncm-gen="3"] [class*="HeaderRow"] [class*="MiniModeIconBar"] {',
    '    display: none !important;',
    '  }',
    '}',
    '/* 8. Search dropdown popups (#panel_pc_search_start & #panel_pc_search_suggest): eliminate 289px right overflow! */',
    '@media (max-width: 1040px) {',
    '  .cmd-portal-inner[data-ppi-portal="search"] {',
    '    left: 212px !important;',
    '    right: 12px !important;',
    '    width: auto !important;',
    '    min-width: 0 !important;',
    '    max-width: calc(100vw - 224px) !important;',
    '    box-sizing: border-box !important;',
    '  }',
    '  .cmd-portal-inner[data-ppi-portal="search"] [class*="PopoverWrapper_"],',
    '  .cmd-portal-inner[data-ppi-portal="search"] .cmd-popover,',
    '  .cmd-portal-inner[data-ppi-portal="search"] .cmd-popover-content,',
    '  .cmd-portal-inner[data-ppi-portal="search"] [class*="SearchResults_"],',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start,',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_suggest {',
    '    margin-left: 0 !important;',
    '    margin-right: 0 !important;',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    box-sizing: border-box !important;',
    '    overflow-x: hidden !important;',
    '  }',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_suggest > div,',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_suggest [class*="Content_"] {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    box-sizing: border-box !important;',
    '    padding-right: 14px !important;',
    '    padding-left: 16px !important;',
    '  }',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start > div {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    box-sizing: border-box !important;',
    '  }',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start [class*="TitleRow_"] {',
    '    width: auto !important;',
    '    max-width: 100% !important;',
    '    margin-left: 14px !important;',
    '    margin-right: 14px !important;',
    '  }',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start [class*="FloadRow_"],',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start [class*="TagRow_"] {',
    '    width: auto !important;',
    '    max-width: 100% !important;',
    '    margin-left: 14px !important;',
    '    margin-right: 14px !important;',
    '    flex-wrap: wrap !important;',
    '    gap: 8px !important;',
    '  }',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start .history-tag {',
    '    max-width: 100% !important;',
    '  }',
    '  /* Hot search board cards wrap nicely inside popup */',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start [class*="Board"],',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start [class*="List_"],',
    '  .cmd-portal-inner[data-ppi-portal="search"] #panel_pc_search_start [class*="Hot_"] {',
    '    width: auto !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    box-sizing: border-box !important;',
    '  }',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("ncm3-topbar-search", css);
})();
/* @ppi-end:ncm3-topbar-search */

/* @ppi-block:ncm3-sidebar-responsive@981fe9d0 */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    '/* Default auto mode preserves native 204px sidebar intact so logo, icons, titles, and playlist covers never clip. */',
    'html[data-ncm-gen="3"][data-ppi-mode="compact"] #page_pc_main_tab,',
    'html[data-ncm-gen="3"][data-ppi-mode="compact"] #page_pc_main_tab [class*="normalResizeHandler_"] {',
    '  width: 176px !important;',
    '  min-width: 176px !important;',
    '  max-width: 176px !important;',
    '  flex: 0 0 176px !important;',
    '}',
    'html[data-ncm-gen="3"][data-ppi-mode="compact"] #page_pc_main_tab #contentContainer {',
    '  width: 174px !important;',
    '}',
    'html[data-ncm-gen="3"][data-ppi-mode="compact"] #page_pc_main_tab [class*="LeftScrollContainer_"] > .draggable {',
    '  padding-left: 14px !important;',
    '  padding-right: 6px !important;',
    '  width: 174px !important;',
    '  box-sizing: border-box !important;',
    '}',
    'html[data-ncm-gen="3"][data-ppi-mode="compact"] #page_pc_main_tab #topArea {',
    '  transform: translateX(-12px);',
    '}',
    'html[data-ncm-gen="3"][data-ppi-mode="compact"] #page_pc_main_tab img {',
    '  flex-shrink: 0 !important;',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("ncm3-sidebar-responsive", css);
})();
/* @ppi-end:ncm3-sidebar-responsive */

/* @ppi-block:ncm3-playbar-icons@53d00209 */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    '@media (max-width: 960px) {',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper {',
    '    display: flex !important;',
    '    align-items: center !important;',
    '    justify-content: space-between !important;',
    '    width: 100% !important;',
    '    box-sizing: border-box !important;',
    '    gap: 10px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .side:first-child,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper > .side:first-child {',
    '    flex: 1 1 0 !important;',
    '    width: auto !important;',
    '    min-width: 0 !important;',
    '    max-width: 100% !important;',
    '    overflow: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .side:first-child > .left,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper > .side:first-child > .left {',
    '    display: flex !important;',
    '    align-items: center !important;',
    '    width: 100% !important;',
    '    min-width: 0 !important;',
    '    overflow: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper .miniVinylWrapper,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper .miniVinylWrapper {',
    '    flex: 0 0 60px !important;',
    '    width: 60px !important;',
    '    min-width: 60px !important;',
    '    max-width: 60px !important;',
    '    margin-right: 10px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar [class*="songPlayInfo"] {',
    '    flex: 1 1 0 !important;',
    '    width: auto !important;',
    '    min-width: 0 !important;',
    '    max-width: 155px !important;',
    '    margin-right: 6px !important;',
    '    overflow: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar [class*="songPlayInfo"] [class*="info-wrapper"],',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar [class*="songPlayInfo"] [class*="TitleWrapper"],',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar [class*="songPlayInfo"] .main-title,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar [class*="songPlayInfo"] .author {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    overflow: hidden !important;',
    '    white-space: nowrap !important;',
    '    text-overflow: ellipsis !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar [class*="songPlayInfo"] [class*="MarqueeWrapper_"] {',
    '    min-width: 0 !important;',
    '    flex: 1 1 0 !important;',
    '    overflow: hidden !important;',
    '  }',
    '  /* Fix heart 100w+ badge colliding with comment icon! */',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .side:first-child > .left > div:last-child,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper > .side:first-child > .left > div:last-child {',
    '    flex: 0 0 auto !important;',
    '    margin-left: 4px !important;',
    '    width: auto !important;',
    '    padding-right: 12px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .red-star-comment-wrapper {',
    '    gap: 24px !important;',
    '    width: auto !important;',
    '    padding-right: 10px !important;',
    '    overflow: visible !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .middle,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper > .middle {',
    '    flex: 0 0 auto !important;',
    '    width: auto !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .middle .btns {',
    '    gap: 12px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .right-side,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper > .right-side {',
    '    flex: 0 0 auto !important;',
    '    width: auto !important;',
    '    display: flex !important;',
    '    justify-content: flex-end !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .right-side .cmd-space.right,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper > .right-side .cmd-space.right {',
    '    width: auto !important;',
    '    gap: 10px !important;',
    '  }',
    '}',
    '@media (max-width: 820px) {',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper,',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .vinyl-page-bar-wrapper {',
    '    padding: 0 14px 0 18px !important;',
    '    gap: 8px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .middle .btns {',
    '    gap: 10px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .right-side .cmd-space.right {',
    '    gap: 8px !important;',
    '  }',
    '}',
    '@media (max-width: 680px) {',
    '  html[data-ncm-gen="3"] #page_pc_mini_bar .default-bar-wrapper > .side:first-child > .left > div:last-child {',
    '    display: none !important;',
    '  }',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("ncm3-playbar-icons", css);
})();
/* @ppi-end:ncm3-playbar-icons */

/* @ppi-block:ncm3-pages-and-scroll@b1980b01 */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    '/* 1. Harmonize negative-margin scroll containers on narrow viewports (fixes -20px sidebar overlap & +24px right bleed) */',
    '@media (max-width: 820px) {',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] {',
    '    padding-left: 20px !important;',
    '    padding-right: 20px !important;',
    '    overflow-x: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting,',
    '  html[data-ncm-gen="3"] #page_pc_choice,',
    '  html[data-ncm-gen="3"] #search-results-tab-content,',
    '  html[data-ncm-gen="3"] #page_pc_community_event_feeds,',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] [class*="StyledScrollContainer_"] {',
    '    margin-left: -20px !important;',
    '    margin-right: -20px !important;',
    '    padding-left: 20px !important;',
    '    padding-right: 16px !important;',
    '    width: auto !important;',
    '    max-width: calc(100% + 40px) !important;',
    '    box-sizing: border-box !important;',
    '    overflow-x: hidden !important;',
    '  }',
    '}',
    '/* 2. Global Tabs & extra action buttons (Search results tabs, Choice category tabs, History actions) */',
    '@media (max-width: 1020px) {',
    '  html[data-ncm-gen="3"] main.right-container .cmd-tabs,',
    '  html[data-ncm-gen="3"] main.right-container [class*="TabsWrapper_"],',
    '  html[data-ncm-gen="3"] main.right-container [class*="TabWrapper_"],',
    '  html[data-ncm-gen="3"] main.right-container .tab-header,',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] .cmd-tabs,',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] [class*="TabsWrapper_"] {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] main.right-container .cmd-tabs-bar,',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] .cmd-tabs-bar {',
    '    display: flex !important;',
    '    flex-wrap: wrap !important;',
    '    align-items: center !important;',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    height: auto !important;',
    '    row-gap: 6px !important;',
    '  }',
    '  html[data-ncm-gen="3"] main.right-container .cmd-tabs-tab,',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] .cmd-tabs-tab {',
    '    padding-left: 8px !important;',
    '    padding-right: 8px !important;',
    '    flex-shrink: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] main.right-container .cmd-tabs-bar-extra,',
    '  html[data-ncm-gen="3"] [class*="AppScrollContainer_"] .cmd-tabs-bar-extra {',
    '    margin-left: auto !important;',
    '    width: auto !important;',
    '    max-width: 100% !important;',
    '    flex-wrap: wrap !important;',
    '  }',
    '}',
    '/* 3. Search results page: collapse 2x378px hardcoded track cards into clean single column */',
    '@media (max-width: 920px) {',
    '  html[data-ncm-gen="3"] [class*="DoubleBlock_"] {',
    '    display: grid !important;',
    '    grid-template-columns: minmax(0, 1fr) !important;',
    '    gap: 6px !important;',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"],',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] [class*="TapableWrapper_"],',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] [class*="MetaCardWrapper_"] {',
    '    width: 100% !important;',
    '    min-width: 0 !important;',
    '    max-width: 100% !important;',
    '    box-sizing: border-box !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] .cmd-metacard-content,',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] .header,',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] .middle,',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] .footer,',
    '  html[data-ncm-gen="3"] [class*="TrackCardWrapper_"] .tag {',
    '    width: auto !important;',
    '    min-width: 0 !important;',
    '    max-width: 100% !important;',
    '    flex: 1 1 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="RecommendWrapper_"] {',
    '    max-width: 100% !important;',
    '    overflow-x: hidden !important;',
    '  }',
    '}',
    '/* 4. Choice (精选) horizontal playlist shelf: keep cards inside viewport without right bleed */',
    '@media (max-width: 960px) {',
    '  html[data-ncm-gen="3"] #page_pc_choice [class*="CardWrapper_"] {',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_choice .grid-container,',
    '  html[data-ncm-gen="3"] #page_pc_choice [class*="CardList"],',
    '  html[data-ncm-gen="3"] #page_pc_choice [class*="PlaylistList"] {',
    '    display: grid !important;',
    '    grid-template-columns: repeat(auto-fill, minmax(130px, 1fr)) !important;',
    '    gap: 12px !important;',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '  }',
    '}',
    '/* 5. Community / Feeds (关注) page: override inline grid minmax(max(772px,...)) & margin-left: 588px button */',
    '@media (max-width: 1020px) {',
    '  html[data-ncm-gen="3"] #page_pc_community_event_feeds [style*="grid-template-columns"][style*="772px"],',
    '  html[data-ncm-gen="3"] #page_pc_community_event_feeds [style*="minmax(max(772px"] {',
    '    grid-template-columns: minmax(0, 1fr) !important;',
    '    justify-content: stretch !important;',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"],',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] .high-floor,',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] .top-info,',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] .message-content,',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] .message-title,',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] [class*="PictureListWrapper_"] {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    box-sizing: border-box !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] .top-info {',
    '    display: flex !important;',
    '    align-items: center !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] .top-info button {',
    '    margin-left: auto !important;',
    '    flex-shrink: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] [class*="PictureListWrapper_"] {',
    '    display: grid !important;',
    '    grid-template-columns: repeat(3, minmax(0, 1fr)) !important;',
    '    gap: 6px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] [class*="PictureListWrapper_"] .box {',
    '    width: 100% !important;',
    '    padding-top: 100% !important;',
    '    height: 0 !important;',
    '    position: relative !important;',
    '    overflow: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="EventCardWrapper_"] [class*="PictureListWrapper_"] .box img {',
    '    position: absolute !important;',
    '    inset: 0 !important;',
    '    width: 100% !important;',
    '    height: 100% !important;',
    '    object-fit: cover !important;',
    '  }',
    '}',
    '/* 6. Virtualized AutoSizer & Playlist / Podcast / Track list recovery (<990px) */',
    '@media (max-width: 990px) {',
    '  /* Crucial: ReactVirtualized <AutoSizer> wraps ListWrapper in div[style*="width: 0px"]; give it 100% so child width:100% never collapses to 0px! */',
    '  html[data-ncm-gen="3"] [class*="XVirtualizeListWrapper_"] {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="XVirtualizeListWrapper_"] > div[style*="width: 0px"],',
    '  html[data-ncm-gen="3"] div[style*="overflow: visible"][style*="width: 0px"] {',
    '    width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="ListWrapper"] {',
    '    left: 0 !important;',
    '    right: 0 !important;',
    '    width: auto !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="ReactVirtualized__Grid"],',
    '  html[data-ncm-gen="3"] [class*="innerScrollContainer"] {',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="tr-track"] {',
    '    width: 100% !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="tr-track"] > [class*="td-title"],',
    '  html[data-ncm-gen="3"] [class*="tr-track"] > [class*="td-album"],',
    '  html[data-ncm-gen="3"] [class*="tr-track"] > [class*="td-duration"],',
    '  html[data-ncm-gen="3"] [class*="tr-track"] > [class*="td-oper"] {',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="tr-track"] [class*="cell"] {',
    '    min-width: 0 !important;',
    '    overflow: hidden !important;',
    '  }',
    '  /* Podcast (#page_pc_voice) & Podcast Detail (#page_pc_voicelist) responsive polish */',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledRankCard_"] .top {',
    '    align-items: center !important;',
    '    gap: 8px !important;',
    '    flex-wrap: nowrap !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledRankCard_"] .top a {',
    '    white-space: nowrap !important;',
    '    font-size: 13px !important;',
    '    flex-shrink: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledRankCard_"] .top a.more {',
    '    font-size: 12px !important;',
    '    margin-left: auto !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledAudioGrid_"] .content-mini {',
    '    column-gap: 10px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledAudioGrid_"] .play-count {',
    '    display: inline-flex !important;',
    '    align-items: center !important;',
    '    white-space: nowrap !important;',
    '    font-size: 10px !important;',
    '    line-height: 1.2 !important;',
    '    gap: 1px !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledAudioGrid_"] .play-count span {',
    '    font-size: 10px !important;',
    '    white-space: nowrap !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="StyledAudioGrid_"] .play-count svg {',
    '    width: 10px !important;',
    '    height: 10px !important;',
    '  }',
    '  /* Universal Detail Header (Playlist #page_pc_songlist, Podcast #page_pc_voicelist, Album, Liked Music) */',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"],',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"].common-more {',
    '    height: auto !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info,',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"].common-more .info {',
    '    height: auto !important;',
    '    min-height: 168px !important;',
    '    min-width: 0 !important;',
    '    width: auto !important;',
    '    flex: 1 1 0 !important;',
    '    overflow: visible !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info .more {',
    '    flex-wrap: wrap !important;',
    '    row-gap: 6px !important;',
    '    column-gap: 10px !important;',
    '    margin: 10px 0 !important;',
    '    min-width: 0 !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info .more > * {',
    '    margin-right: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info .more .user {',
    '    white-space: nowrap !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info .btns {',
    '    display: flex !important;',
    '    flex-wrap: wrap !important;',
    '    align-items: center !important;',
    '    gap: 8px !important;',
    '    margin-top: auto !important;',
    '    padding-top: 4px !important;',
    '    width: 100% !important;',
    '    max-width: 100% !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info .btns > * {',
    '    margin-right: 0 !important;',
    '    flex-shrink: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="BatchOperationHeaderWrapper_"],',
    '  html[data-ncm-gen="3"] [class*="BatchOperationHeaderWrapper_"] .btns {',
    '    flex-wrap: wrap !important;',
    '    row-gap: 8px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="tr-track"] .cmd-metacard-content {',
    '    overflow: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="tr-track"] .cmd-metacard-extra {',
    '    margin-left: 4px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="tr-track"] [class*="StyledTableExtra_"] {',
    '    gap: 4px !important;',
    '  }',
    '}',
    '@media (max-width: 820px) {',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] [class*="StyledCover_"],',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] [class*="StyledCover_"] > img.img {',
    '    width: 144px !important;',
    '    height: 144px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info,',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"].common-more .info {',
    '    min-height: 144px !important;',
    '    margin-left: 16px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledCommon_"] .info .btns > button:not(.cmd-button-shape-round):not(.cmd-button-with-icon-only) {',
    '    width: auto !important;',
    '    padding-left: 10px !important;',
    '    padding-right: 10px !important;',
    '  }',
    '  html[data-ncm-gen="3"] [class*="StyledStickyOper_"] {',
    '    padding: 12px 20px !important;',
    '  }',
    '  html[data-ncm-gen="3"][data-ppi-mode="compact"] [class*="StyledStickyOper_"] {',
    '    left: 176px !important;',
    '  }',
    '}',
    '@media (max-width: 640px) {',
    '  html[data-ncm-gen="3"] #page_pc_voice [class*="TopBetterGrid_"] {',
    '    grid-template-columns: minmax(0, 1fr) !important;',
    '  }',
    '}',
    '/* 7. Settings & profile edit pages (<1100px): scoped strictly so topbar VIP badge is never touched */',
    '@media (max-width: 1100px) {',
    '  html[data-ncm-gen="3"] [class*="cmd-anchor-link-wrapper"] {',
    '    flex-wrap: wrap !important;',
    '    row-gap: 4px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting [class*="Content_"] > .right,',
    '  html[data-ncm-gen="3"] #page_pc_setting [class*="Content_"] > .table,',
    '  html[data-ncm-gen="3"] #page_pc_setting [class*="Content_"] > .preview,',
    '  html[data-ncm-gen="3"] [class*="StyledEdit_"] > .left,',
    '  html[data-ncm-gen="3"] [class*="StyledLayer_"] {',
    '    width: auto !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting [class*="Content_"],',
    '  html[data-ncm-gen="3"] #page_pc_setting .table,',
    '  html[data-ncm-gen="3"] #page_pc_setting .table-item,',
    '  html[data-ncm-gen="3"] #page_pc_setting .right,',
    '  html[data-ncm-gen="3"] #page_pc_setting .item,',
    '  html[data-ncm-gen="3"] #page_pc_setting form {',
    '    flex-wrap: wrap !important;',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting .time.list-item {',
    '    flex-wrap: nowrap !important;',
    '    align-items: center !important;',
    '    gap: 8px !important;',
    '    white-space: nowrap !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting .time.list-item .cmd-select {',
    '    width: 78px !important;',
    '    min-width: 72px !important;',
    '    flex: 0 0 78px !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting .time.list-item .right-text,',
    '  html[data-ncm-gen="3"] #page_pc_setting .time.list-item .text {',
    '    white-space: nowrap !important;',
    '    flex: 0 0 auto !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_setting [class*="select-item"] {',
    '    flex-wrap: wrap !important;',
    '    row-gap: 6px !important;',
    '  }',
    '}',
    'html[data-ncm-gen="3"][data-ppi-mode="zoom-fit"] [class*="AppEle_"] {',
    '  zoom: var(--ppi-zoom-scale, 1);',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("ncm3-pages-and-scroll", css);
})();
/* @ppi-end:ncm3-pages-and-scroll */

/* @ppi-block:ncm3-vinyl-lyrics@9efd9387 */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    'html[data-ncm-gen="3"][data-ppi-width="ultra-narrow"] #page_pc_main_content [class*="PlayListHeader"],',
    'html[data-ncm-gen="3"][data-ppi-width="ultra-narrow"] #page_pc_playlist_detail [class*="header"],',
    'html[data-ncm-gen="3"][data-ppi-width="ultra-narrow"] [class*="PlayListDetailHeader"] {',
    '  max-width: 100% !important;',
    '  overflow: hidden !important;',
    '}',
    '/* Fullscreen vinyl & lyrics view responsive tuning on narrow/portrait displays */',
    '@media (max-width: 860px) {',
    '  html[data-ncm-gen="3"] #page_pc_songplay {',
    '    max-width: 100vw !important;',
    '    overflow-x: hidden !important;',
    '  }',
    '  html[data-ncm-gen="3"] #page_pc_songplay [class*="lyric"],',
    '  html[data-ncm-gen="3"] #page_pc_songplay [class*="Lyric"] {',
    '    max-width: 100% !important;',
    '    min-width: 0 !important;',
    '    padding-right: 16px !important;',
    '    box-sizing: border-box !important;',
    '  }',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("ncm3-vinyl-lyrics", css);
})();
/* @ppi-end:ncm3-vinyl-lyrics */

/* @ppi-block:ncm2-legacy-compat@4854faff */
(function () {
  if (!window.__NCM_PPI__) return;
  var css = [
    '/* NetEase Cloud Music 2.x Classic (CEF legacy) compatibility */',
    'html[data-ncm-gen="2"], html[data-ncm-gen="2"] body {',
    '  min-width: 0 !important;',
    '  overflow-x: hidden !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="narrow"] #g-topbar,',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] #g-topbar,',
    'html[data-ncm-gen="2"][data-ppi-width="narrow"] .m-top,',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .m-top {',
    '  min-width: 0 !important;',
    '  width: 100vw !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .m-top .m-sch {',
    '  width: 140px !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="narrow"] .g-sd,',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .g-sd {',
    '  width: 160px !important;',
    '  min-width: 160px !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="narrow"] #g-mn,',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] #g-mn {',
    '  min-width: 0 !important;',
    '  margin-left: 160px !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="narrow"] .m-playbar,',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .m-playbar {',
    '  min-width: 0 !important;',
    '  width: 100vw !important;',
    '  display: flex !important;',
    '  align-items: center !important;',
    '  justify-content: space-between !important;',
    '  padding: 0 10px !important;',
    '  box-sizing: border-box !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .m-playbar .play {',
    '  width: auto !important;',
    '  flex: 1 1 auto !important;',
    '  min-width: 160px !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .m-playbar .m-pbar {',
    '  width: calc(100vw - 340px) !important;',
    '  min-width: 90px !important;',
    '}',
    'html[data-ncm-gen="2"][data-ppi-width="ultra-narrow"] .m-playbar .ctrl {',
    '  width: auto !important;',
    '  flex: 0 0 auto !important;',
    '}'
  ].join("\n");
  window.__NCM_PPI__.setStyle("ncm2-legacy-compat", css);
})();
/* @ppi-end:ncm2-legacy-compat */
