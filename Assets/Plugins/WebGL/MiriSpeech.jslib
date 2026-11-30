mergeInto(LibraryManager.library, {
  // [추가] T7: WebGL 브라우저 speechSynthesis (window.miriSpeak / window.miriStopSpeak) 연동
  MiriSpeak: function (textPtr) {
    var text = UTF8ToString(textPtr);
    if (typeof window !== 'undefined' && typeof window.miriSpeak === 'function') {
      window.miriSpeak(text);
    }
  },

  MiriStopSpeak: function () {
    if (typeof window !== 'undefined' && typeof window.miriStopSpeak === 'function') {
      window.miriStopSpeak();
    }
  },

  // [추가] SquatStation 씬 진입/퇴장 시 웹캠 미리보기 창 자동 표시/숨김
  MiriSetPreviewVisible: function (visible) {
    if (typeof window !== 'undefined' && typeof window.miriSetPreviewVisible === 'function') {
      window.miriSetPreviewVisible(visible !== 0);
    }
  }
});
