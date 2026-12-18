// Small browser helpers called from C# (WebGL only).
mergeInto(LibraryManager.library, {
  // Navigate in the same tab (pop-ups opened from inside the game are often blocked on phones).
  OC_GoTo: function (urlPtr) {
    window.location.href = UTF8ToString(urlPtr);
  }
});
