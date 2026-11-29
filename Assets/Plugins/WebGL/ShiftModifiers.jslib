mergeInto(LibraryManager.library, {
  ShiftListenForModifiers: function (callback) {
    var buttons = 0;

    function change(event) {
      var bit = event.code === "ShiftLeft" ? 1 : event.code === "ShiftRight" ? 2 : 0;
      if (!bit && event.key === "Shift") {
        if (event.location === 1) bit = 1;
        if (event.location === 2) bit = 2;
      }
      if (!bit) return;

      var active = document.activeElement;
      var down = event.type === "keydown";
      if (down && (event.repeat || (active !== Module.canvas && active !== document.body))) return;
      var next = down ? buttons | bit : buttons & ~bit;
      if (next === buttons) return;
      buttons = next;
      {{{ makeDynCall('vi', 'callback') }}}(buttons);
    }

    function clear() {
      buttons = 0;
      {{{ makeDynCall('vi', 'callback') }}}(-1);
    }

    window.addEventListener("keydown", change, true);
    window.addEventListener("keyup", change, true);
    window.addEventListener("blur", clear);
    Module.shiftRemoveModifierListeners = function () {
      window.removeEventListener("keydown", change, true);
      window.removeEventListener("keyup", change, true);
      window.removeEventListener("blur", clear);
    };
  },
  ShiftStopListeningForModifiers: function () {
    if (!Module.shiftRemoveModifierListeners) return;
    Module.shiftRemoveModifierListeners();
    delete Module.shiftRemoveModifierListeners;
  }
});
