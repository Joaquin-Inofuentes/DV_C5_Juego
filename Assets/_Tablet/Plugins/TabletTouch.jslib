mergeInto(LibraryManager.library, {
  TabletTouchActive: function () { return window.tabletInput && window.tabletInput.touch ? 1 : 0; },
  TabletStick: function (i) { return window.tabletInput ? window.tabletInput.a[i] : 0; },
  TabletShowSticks: function (mode) { if (window.showSticks) window.showSticks(mode); },
  TabletNavReady: function () { window.unityNav = true; },
  TabletOpenMenu: function () { if (window.openMenu) window.openMenu(); },
  TabletCommandBits: function () { return window.commandBits || 0; },
  TabletLabels: function (s) { if (window.tabletLabels) window.tabletLabels(UTF8ToString(s)); },
  TabletShowCommands: function (v) { if (window.showCommands) window.showCommands(v); },
  TabletCommandState: function (g, a) { if (window.commandState) window.commandState(g, a); },
  TabletBite: function (slot, left, facing) { if (window.tabletBite) window.tabletBite(slot, left, facing); },
  TabletBiteTap: function (slot) { return window.tabletBiteTap ? window.tabletBiteTap(slot) : 0; },
  TabletDeviceName: function () {
    var name = window.deviceName || 'PC', size = lengthBytesUTF8(name) + 1, at = _malloc(size);
    stringToUTF8(name, at, size);
    return at;
  },
  TabletEditName: function (s) { if (window.editName) window.editName(UTF8ToString(s)); },
  TabletCredits: function () { if (window.openCredits) window.openCredits(); },
  TabletMusicOff: function () { return window.musicOff ? 1 : 0; },
  TabletState: function (s) { window.gameState = UTF8ToString(s); }
});
