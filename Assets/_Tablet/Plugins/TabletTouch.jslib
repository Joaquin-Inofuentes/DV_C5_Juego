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
  TabletVibrate: function (ms) { try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) {} },
  TabletMute: function (v) { if (window.setSound) window.setSound(!v); },
  TabletMuted: function () { return window.soundOff ? 1 : 0; },
  TabletDeviceName: function () {
    var name = window.deviceName || 'PC', size = lengthBytesUTF8(name) + 1, at = _malloc(size);
    stringToUTF8(name, at, size);
    return at;
  },
  TabletDeviceInfo: function () {
    var ua = navigator.userAgent, touch = !!(window.tabletInput && window.tabletInput.touch) || navigator.maxTouchPoints > 1;
    var mac = /Macintosh/.test(ua) && navigator.maxTouchPoints > 1;
    var system = /Android/.test(ua) ? 'Android' : (/iPhone|iPad|iPod/.test(ua) || mac) ? 'iOS' : /Windows/.test(ua) ? 'Windows' : /Mac OS/.test(ua) ? 'macOS' : /CrOS/.test(ua) ? 'ChromeOS' : /Linux/.test(ua) ? 'Linux' : 'otro';
    var browser = /Edg\//.test(ua) ? 'Edge' : /SamsungBrowser/.test(ua) ? 'Samsung' : /Firefox|FxiOS/.test(ua) ? 'Firefox' : /Chrome|CriOS/.test(ua) ? 'Chrome' : /Safari/.test(ua) ? 'Safari' : 'otro';
    var kind = !touch ? 'web-pc' : (/iPad/.test(ua) || mac || (/Android/.test(ua) && !/Mobile/.test(ua))) ? 'web-tablet' : /Mobi|iPhone/.test(ua) ? 'web-movil' : 'web-pc';
    var zone = '';
    try { zone = Intl.DateTimeFormat().resolvedOptions().timeZone || ''; } catch (e) {}
    var text = JSON.stringify({ plataforma: kind, sistema: system, navegador: browser, ancho: screen.width, alto: screen.height, tactil: touch, idioma: navigator.language || '', zona: zone });
    var size = lengthBytesUTF8(text) + 1, at = _malloc(size);
    stringToUTF8(text, at, size);
    return at;
  },
  TabletEditName: function (s) { if (window.editName) window.editName(UTF8ToString(s)); },
  TabletCredits: function () { if (window.openCredits) window.openCredits(); },
  TabletAudioBlocked: function () { return window.audioBlocked ? window.audioBlocked() : 0; },
  TabletMusicOff: function () { return window.musicOff ? 1 : 0; },
  TabletState: function (s) { window.gameState = UTF8ToString(s); },
  TabletSession: function (name, owner, playing) { if (window.session) window.session(UTF8ToString(name), owner, playing); },
  TabletMusic: function (name, level, restart) { if (window.tabletMusic) window.tabletMusic(UTF8ToString(name), level, restart); },
  TabletVoice: function (name) { if (window.tabletVoice) window.tabletVoice(UTF8ToString(name)); },
  TabletVoiceBusy: function () { return window.voiceBusy ? window.voiceBusy() : 0; },
  TabletKill: function (n) { if (window.killFx) window.killFx(n); },
  TabletParty: function (won) { if (window.party) window.party(!!won); },
  TabletToast: function (s) { if (window.tabletToast) window.tabletToast(UTF8ToString(s)); },
  TabletLoading: function (on, message) { if (window.boxing) window.boxing(!!on, UTF8ToString(message)); }
});
