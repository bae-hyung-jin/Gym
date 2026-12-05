// [추가] 브라우저 speechSynthesis 한국어 음성 안내 (T7)
(function (global) {
  'use strict';

  let warnedNoKorean = false;
  let cachedKoVoice = null;

  function findKoreanVoice() {
    if (!('speechSynthesis' in global)) return null;
    const voices = global.speechSynthesis.getVoices() || [];
    for (let i = 0; i < voices.length; i++) {
      if (voices[i].lang && voices[i].lang.toLowerCase().startsWith('ko')) {
        return voices[i];
      }
    }
    return null;
  }

  function notifyNoKoreanVoice() {
    if (warnedNoKorean) return;
    warnedNoKorean = true;
    if (global.unityInstance) {
      try {
        global.unityInstance.SendMessage('MiriBridge', 'OnPoseStatus', 'no_korean_voice');
      } catch (e) {}
    }
  }

  global.miriSpeak = function (text) {
    if (!text || typeof text !== 'string') return;
    if (!('speechSynthesis' in global)) {
      notifyNoKoreanVoice();
      return;
    }

    try {
      global.speechSynthesis.cancel();
      const utter = new SpeechSynthesisUtterance(text);
      utter.lang = 'ko-KR';
      utter.rate = 0.9;
      utter.pitch = 1.0;

      if (!cachedKoVoice) cachedKoVoice = findKoreanVoice();
      if (cachedKoVoice) {
        utter.voice = cachedKoVoice;
      } else {
        const voices = global.speechSynthesis.getVoices();
        if (voices && voices.length > 0) {
          notifyNoKoreanVoice();
        }
      }
      global.speechSynthesis.speak(utter);
    } catch (err) {
      console.warn('[MiriSpeech] 발화 실패:', err);
    }
  };

  global.miriStopSpeak = function () {
    if ('speechSynthesis' in global) {
      try {
        global.speechSynthesis.cancel();
      } catch (e) {}
    }
  };

  if ('speechSynthesis' in global && typeof global.speechSynthesis.onvoiceschanged !== 'undefined') {
    global.speechSynthesis.onvoiceschanged = function () {
      cachedKoVoice = findKoreanVoice();
    };
  }
})(window);
