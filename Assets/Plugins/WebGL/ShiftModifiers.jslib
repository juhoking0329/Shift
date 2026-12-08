mergeInto(LibraryManager.library, {
  ShiftListenForModifiers: function (callback) {
    if (Module.shiftRemoveModifierListeners) Module.shiftRemoveModifierListeners();
    var buttons = 0;
    var capture = { capture: true };

    function change(event) {
      var bit = event.code === "ShiftLeft" ? 1 : event.code === "ShiftRight" ? 2 : 0;
      if (!bit && (event.key === "Shift" || event.keyCode === 16)) {
        if (event.location === 1) bit = 1;
        if (event.location === 2) bit = 2;
      }
      if (!bit) return;

      var down = event.type === "keydown";
      var target = event.target;
      if (down && (event.repeat || (target && (target.isContentEditable ||
          /^(INPUT|TEXTAREA|SELECT)$/.test(target.tagName))))) return;

      var next = down ? buttons | bit : buttons & ~bit;
      if (next === buttons) return;
      buttons = next;
      {{{ makeDynCall('vi', 'callback') }}}(down ? bit : -bit);
    }

    function clear() {
      if (!buttons) return;
      buttons = 0;
      {{{ makeDynCall('vi', 'callback') }}}(0);
    }

    function onVisibilityChange() {
      if (document.hidden) clear();
    }

    window.addEventListener("keydown", change, capture);
    window.addEventListener("keyup", change, capture);
    window.addEventListener("blur", clear);
    document.addEventListener("visibilitychange", onVisibilityChange);
    Module.shiftRemoveModifierListeners = function () {
      window.removeEventListener("keydown", change, capture);
      window.removeEventListener("keyup", change, capture);
      window.removeEventListener("blur", clear);
      document.removeEventListener("visibilitychange", onVisibilityChange);
    };
  },
  ShiftStopListeningForModifiers: function () {
    if (!Module.shiftRemoveModifierListeners) return;
    Module.shiftRemoveModifierListeners();
    delete Module.shiftRemoveModifierListeners;
  }
});
