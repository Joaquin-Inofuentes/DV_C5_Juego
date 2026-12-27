mergeInto(LibraryManager.library, {
  TabletTouchActive: function () { return window.tabletInput && window.tabletInput.touch ? 1 : 0; },
  TabletStick: function (i) { return window.tabletInput ? window.tabletInput.a[i] : 0; },
  TabletShowSticks: function (mode) { if (window.showSticks) window.showSticks(mode); },
  TabletNavReady: function () { window.unityNav = true; },
  TabletOpenMenu: function () { if (window.openMenu) window.openMenu(); },
  TabletState: function (s) { window.gameState = UTF8ToString(s); }
});
