// Pointer lock inside the click (T-263). Browsers grant requestPointerLock only during a user gesture; Unity's
// Cursor.lockState, set from an Input System callback in Update, came after the mousedown had returned and was refused
// or deferred to the next click (user play test in Brave: mouse look did not work). Here a mousedown listener on the
// Unity canvas asks for the lock inside the gesture while the game wants it (CursorLock.Want, every frame: in play and
// no panel open); C# polls the state with HvGamePointerLocked. A refused request is ignored: the next click asks again.
mergeInto(LibraryManager.library, {
  HvGamePointerLockWant: function (want) {
    var state = Module["hvPointerLock"] || (Module["hvPointerLock"] = { want: false, canvas: null });
    state.want = want !== 0;
    if (state.canvas) {
      return;
    }
    var canvas = Module["canvas"] || document.querySelector("canvas");
    if (!canvas || !canvas.requestPointerLock) {
      return;
    }
    state.canvas = canvas;
    canvas.addEventListener("mousedown", function () {
      if (!state.want || document.pointerLockElement === canvas) {
        return;
      }
      try {
        var request = canvas.requestPointerLock();
        if (request && request.catch) {
          request.catch(function () {});
        }
      } catch (e) {
        // Refused (no gesture, not focused, sandboxed frame): the next click asks again.
      }
    });
  },

  HvGamePointerLocked: function () {
    var state = Module["hvPointerLock"];
    var canvas = (state && state.canvas) || Module["canvas"];
    return canvas && document.pointerLockElement === canvas ? 1 : 0;
  },

  HvGamePointerLockExit: function () {
    var state = Module["hvPointerLock"];
    var canvas = (state && state.canvas) || Module["canvas"];
    if (canvas && document.pointerLockElement === canvas && document.exitPointerLock) {
      document.exitPointerLock();
    }
  },
});
