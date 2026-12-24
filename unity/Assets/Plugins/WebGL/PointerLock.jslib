// Pointer lock inside the click (T-263). Browsers grant requestPointerLock only during a user gesture; Unity's
// Cursor.lockState, set from an Input System callback in Update, came after the mousedown had returned and was refused
// or deferred to the next click (user play test in Brave: mouse look did not work). Here a mousedown listener on the
// Unity canvas asks for the lock inside the gesture while the game wants it (CursorLock.Want, every frame: in play and
// no panel open); C# polls the state with HvGamePointerLocked. A refused request is ignored: the next click asks again.
//
// A click that closes a panel (T-269: Resume on the pause screen, as main.js resume() on /play/). While the panel is
// open Want is false, so the mousedown asks for nothing; UI Toolkit fires the button on the pointer up and Unity runs
// it in a later frame, so neither the mousedown nor the mouseup listener can know the click resumes. Instead the
// listeners note the time of a click made while Want is false (a click on a panel), and when C# turns Want on within
// RESUME_CLICK_MS of it, the lock is asked for right there. That is still inside the click's user activation: browsers
// keep a gesture's transient activation for a few seconds (HTML "transient activation duration", about 5 s in
// Chromium and Firefox), not only for the event's own handler. Why this and not the alternatives: a "lock on the next
// click" flag would also lock on a click on Restart, New route or the Reduce-flashing checkbox, which keep the panel
// open, and the mouseup comes before Unity has run the button. Only clicks count, never keys: a key press on Resume
// (Enter) plays on unlocked with the "Click to look around" hint, as on /play/, and the browser's Esc is no gesture.
mergeInto(LibraryManager.library, {
  HvGamePointerLockWant: function (want) {
    var RESUME_CLICK_MS = 1500; // a few slow frames between the click and Want (software WebGL), well inside ~5 s
    var state = Module["hvPointerLock"] || (Module["hvPointerLock"] = { want: false, canvas: null, panelClick: -1 });
    var wanted = state.want;
    state.want = want !== 0;
    var canvas = state.canvas;
    if (!canvas) {
      canvas = Module["canvas"] || document.querySelector("canvas");
      if (!canvas || !canvas.requestPointerLock) {
        return;
      }
      state.canvas = canvas;
      var ask = function () {
        if (document.pointerLockElement === canvas) {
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
      };
      state.ask = ask;
      var noteClick = function () {
        if (!state.want) {
          state.panelClick = performance.now(); // a click on a panel: it may close it (T-269)
        }
      };
      canvas.addEventListener("mousedown", function () {
        noteClick();
        if (state.want) {
          ask();
        }
      });
      canvas.addEventListener("mouseup", noteClick);
      // A key after the click (Esc, Enter on Resume) makes it a keyboard resume: it stays unlocked, as on /play/.
      document.addEventListener("keydown", function () {
        state.panelClick = -1;
      }, true);
    }
    if (state.want && !wanted && state.panelClick >= 0) {
      var recent = performance.now() - state.panelClick <= RESUME_CLICK_MS;
      var activation = navigator.userActivation;
      state.panelClick = -1;
      if (recent && (!activation || activation.isActive)) {
        state.ask(); // the click closed the panel: lock inside its activation (T-269)
      }
    }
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
