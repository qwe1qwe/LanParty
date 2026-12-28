// Browser-Seite von WebPage.cs: WebSockets und Zwischenablage.
var LanPartyWeb = {
  $LPW: { list: [] },

  LPW_Open: function (url) {
    var s = { state: 0, inbox: [], socket: null };
    try {
      s.socket = new WebSocket(UTF8ToString(url));
      s.socket.binaryType = "arraybuffer";
      s.socket.onopen = function () { s.state = 1; };
      s.socket.onclose = function () { s.state = 2; };
      s.socket.onmessage = function (e) { if (e.data instanceof ArrayBuffer) s.inbox.push(new Uint8Array(e.data)); };
    } catch (e) {
      s.state = 2;
    }
    return LPW.list.push(s) - 1;
  },
  LPW_State: function (id) { return LPW.list[id].state; },

  // Länge der nächsten Nachricht oder -1
  LPW_Next: function (id) { var i = LPW.list[id].inbox; return i.length ? i[0].length : -1; },
  LPW_Read: function (id, target) { HEAPU8.set(LPW.list[id].inbox.shift(), target); },
  LPW_Waiting: function (id) { var s = LPW.list[id].socket; return s ? s.bufferedAmount : 0; },
  LPW_Send: function (id, data, length) {
    var s = LPW.list[id];
    if (s.state === 1) s.socket.send(HEAPU8.slice(data, data + length));
  },
  LPW_Close: function (id) { var s = LPW.list[id]; if (s.socket) s.socket.close(); },

  LPW_Copy: function (text) {
    var t = UTF8ToString(text);
    function old() {
      var a = document.createElement("textarea");
      a.value = t;
      document.body.appendChild(a);
      a.select();
      try { document.execCommand("copy"); } catch (e) { }
      document.body.removeChild(a);
    }
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(t).catch(old);
    else old();
  }
};
autoAddDeps(LanPartyWeb, "$LPW");
mergeInto(LibraryManager.library, LanPartyWeb);
