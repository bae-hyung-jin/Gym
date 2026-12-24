#!/usr/bin/env bash
# 미리와봄 라즈베리파이5 키오스크 실행 스크립트 (P7)
# 사용법: ./start_station.sh [WebGL빌드폴더] [포트]
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD_DIR="${1:-$HOME/miriwabom_webgl}"
PORT="${2:-8000}"
URL="http://localhost:${PORT}"

if [ ! -d "$BUILD_DIR" ]; then
  echo "[MiriStation] WebGL 빌드 폴더를 찾을 수 없습니다: $BUILD_DIR" >&2
  echo "사용법: $0 /path/to/webgl_build [port]" >&2
  exit 1
fi

# 기존 서버가 떠 있으면 정리
if command -v pkill >/dev/null 2>&1; then
  pkill -f "serve_webgl.py ${PORT}" 2>/dev/null || true
fi

# 로컬 WebGL 서버 시작 (Brotli/WASM 헤더 지원)
python3 "${SCRIPT_DIR}/serve_webgl.py" "${PORT}" "${BUILD_DIR}" > /tmp/miri_server.log 2>&1 &
SERVER_PID=$!

cleanup() {
  kill "$SERVER_PID" 2>/dev/null || true
}
trap cleanup EXIT

# 서버 준비 대기 (최대 10초)
for _ in $(seq 1 20); do
  if curl -fsS "${URL}" >/dev/null 2>&1; then
    break
  fi
  sleep 0.5
done

# 화면 절전 끄기 (X11 환경일 때)
if command -v xset >/dev/null 2>&1 && [ -n "${DISPLAY:-}" ]; then
  xset s off || true
  xset -dpms || true
  xset s noblank || true
fi

BROWSER="$(command -v chromium-browser || command -v chromium || command -v google-chrome || true)"
if [ -z "$BROWSER" ]; then
  echo "[MiriStation] Chromium 브라우저를 찾을 수 없습니다." >&2
  exit 1
fi

exec "$BROWSER" \
  --kiosk \
  --noerrdialogs \
  --disable-infobars \
  --disable-session-crashed-bubble \
  --autoplay-policy=no-user-gesture-required \
  --use-fake-ui-for-media-stream \
  --check-for-update-interval=31536000 \
  "${URL}"
