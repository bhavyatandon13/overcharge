// Small browser helpers called from C# (WebGL only).
mergeInto(LibraryManager.library, {
  // Navigate in the same tab (pop-ups opened from inside the game are often blocked on phones).
  OC_GoTo: function (urlPtr) {
    window.location.href = UTF8ToString(urlPtr);
  },

  // Tilt steering: listen to the phone's motion sensor. Holding the phone sideways like a steering wheel,
  // turning it right gives a positive value. iPhones need permission, which can only be asked during a tap,
  // so we ask on the first touch.
  OC_TiltStart: function () {
    if (window.__ocTilt) return;
    window.__ocTilt = { value: 0, seen: false };
    var iOS = /iPad|iPhone|iPod/.test(navigator.userAgent);
    function onMotion(e) {
      var g = e.accelerationIncludingGravity;
      if (!g || g.y === null || g.y === undefined) return;
      var angle = (screen.orientation && typeof screen.orientation.angle === "number") ? screen.orientation.angle : (window.orientation || 0);
      var y = iOS ? -g.y : g.y;            // iOS reports the opposite sign to Android
      var v = angle === 90 ? y : (angle === 270 || angle === -90) ? -y : 0; // only in landscape
      window.__ocTilt.value = v;
      window.__ocTilt.seen = true;
    }
    function listen() { window.addEventListener("devicemotion", onMotion); }
    if (typeof DeviceMotionEvent !== "undefined" && typeof DeviceMotionEvent.requestPermission === "function") {
      var ask = function () {
        DeviceMotionEvent.requestPermission().then(function (r) { if (r === "granted") listen(); }).catch(function () {});
      };
      document.addEventListener("touchend", ask, { once: true });
      document.addEventListener("click", ask, { once: true });
    } else {
      listen();
    }
  },

  // Raw sideways tilt in m/s^2 (about 9.8 = phone fully on its side). 0 when there is no sensor.
  OC_TiltValue: function () {
    return window.__ocTilt ? window.__ocTilt.value : 0;
  },

  OC_TiltAvailable: function () {
    return window.__ocTilt && window.__ocTilt.seen ? 1 : 0;
  }
});
