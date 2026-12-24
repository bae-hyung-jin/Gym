mergeInto(LibraryManager.library, {
  MiriPublishUi: function (jsonPtr) {
    var s = UTF8ToString(jsonPtr);
    if (typeof window !== 'undefined' && typeof window.miriPublishUi === 'function') {
      window.miriPublishUi(s);
    }
  },

  MiriSaveRecord: function (jsonPtr) {
    var s = UTF8ToString(jsonPtr);
    if (typeof window !== 'undefined' && typeof window.miriSaveRecord === 'function') {
      window.miriSaveRecord(s);
    }
  },

  MiriSpeak: function (textPtr) {
    var s = UTF8ToString(textPtr);
    if (typeof window !== 'undefined' && typeof window.miriSpeak === 'function') {
      window.miriSpeak(s);
    }
  },

  MiriStopSpeak: function () {
    if (typeof window !== 'undefined' && typeof window.miriStopSpeak === 'function') {
      window.miriStopSpeak();
    }
  },

  MiriSetPreview: function (on) {
    if (typeof window !== 'undefined' && typeof window.miriSetPreview === 'function') {
      window.miriSetPreview(!!on);
    }
  },

  MiriGetCoachUrl: function () {
    var url = (typeof window !== 'undefined' && window.MIRI_CONFIG && typeof window.MIRI_CONFIG.coachUrl === 'string')
      ? window.MIRI_CONFIG.coachUrl
      : '';
    var bufferSize = lengthBytesUTF8(url) + 1;
    var buffer = _malloc(bufferSize);
    stringToUTF8(url, buffer, bufferSize);
    return buffer;
  }
});
