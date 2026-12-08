mergeInto(LibraryManager.library, {
  ShiftStartModifierInput: function () {
    var input = window.rhythmShiftInput;
    if (!input) return 0;
    input.start(Module.canvas);
    return input.diagnostics ? 2 : 1;
  },
  ShiftStopModifierInput: function () {
    var input = window.rhythmShiftInput;
    if (input) input.stop();
  },
  ShiftReadModifierEvent: function () {
    var input = window.rhythmShiftInput;
    return input ? input.read() : 0;
  },
  ShiftModifierEventAge: function () {
    var input = window.rhythmShiftInput;
    return input ? input.age() : 0;
  },
  ShiftTraceModifierEvent: function (message) {
    var input = window.rhythmShiftInput;
    if (input && input.diagnostics) input.report(UTF8ToString(message));
  }
});
