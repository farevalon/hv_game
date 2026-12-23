// Copy seed on the final report (T-96): the browser clipboard, which Unity's GUIUtility.systemCopyBuffer does not
// reach in a WebGL build. Called from a button press, so the page has the transient user activation the Clipboard
// API asks for. Returns 1 if the copy was started, 0 if the page has no Clipboard API (e.g. not a secure context).
mergeInto(LibraryManager.library, {
  HvGameCopyText: function (text) {
    var value = UTF8ToString(text);
    if (typeof navigator === "undefined" || !navigator.clipboard || !navigator.clipboard.writeText) {
      return 0;
    }
    navigator.clipboard.writeText(value).catch(function () {});
    return 1;
  },
});
