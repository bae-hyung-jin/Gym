#!/bin/bash
# build_web → 서버 ~/public/seowon 배포 (백업 → 업로드 → md5 확인 → 주소 확인)
# ~/public/seowon 만 바꾼다. 홈페이지 파일(index.html, study.html, semester, files)과 ~/public/remote 는 건드리지 않는다.
# 쓰는 법: bash Tools/server/deploy_seowon.sh [백업 이름표]   예) bash Tools/server/deploy_seowon.sh armcurl
# SSH 키가 서버에 등록돼 있으면 비밀번호 없이 끝까지 돈다. 없으면 처음에 비밀번호를 한 번 묻는다.
set -euo pipefail
cd "$(dirname "$0")/../.."
SRC="$PWD/build_web"
HOST="s202210674@seowon2003.duckdns.org"
SOCK="$HOME/.ssh/cm-seowon-$$"
SSH=(ssh -o ControlMaster=auto -o ControlPath="$SOCK" -o ControlPersist=120)
TS="$(date +%Y-%m-%d_%H%M%S)_before-${1:-deploy}"

[ -f "$SRC/index.html" ] || { echo "build_web 없음: $SRC"; exit 1; }
echo "== 서버 접속"
"${SSH[@]}" "$HOST" true
trap '"${SSH[@]}" -O exit "$HOST" 2>/dev/null || true' EXIT

echo "== 1) 백업: ~/backups/$TS/seowon (매번 새 폴더, 기존 백업은 덮어쓰지 않음)"
"${SSH[@]}" "$HOST" "set -e; mkdir -p ~/backups; mkdir ~/backups/$TS; cp -a ~/public/seowon ~/backups/$TS/seowon; diff -rq ~/public/seowon ~/backups/$TS/seowon && echo '백업 확인: 원본과 같음'"

echo "== 2) build_web 내용 → ~/public/seowon"
# 맥 tar는 확장 속성을 ._ 파일로 따라 보내고, Unity 빌드 파일은 권한이 600이라 웹서버가 403을 낸다 → 둘 다 막는다
COPYFILE_DISABLE=1 tar -C "$SRC" --no-xattrs --exclude=".DS_Store" --exclude="._*" -cf - . \
  | "${SSH[@]}" "$HOST" "tar -C ~/public/seowon -xf - && chmod -R a+rX ~/public/seowon"

echo "== 3) md5 확인"
FILES=$(cd "$SRC" && find . -type f ! -name .DS_Store ! -name '._*' | sort)
LOCAL=$(cd "$SRC" && echo "$FILES" | xargs md5 -r | awk '{print $1"  "$2}')
REMOTE=$("${SSH[@]}" "$HOST" "cd ~/public/seowon && md5sum $(echo "$FILES" | tr '\n' ' ')")
if diff <(echo "$LOCAL") <(echo "$REMOTE" | sed 's/^\([0-9a-f]*\) \*\{0,1\} */\1  /'); then
  echo "md5: 파일 $(echo "$LOCAL" | wc -l | tr -d ' ')개 모두 같음"
else
  echo "md5가 다른 파일이 있음 (위 diff 참고)"; exit 1
fi

echo "== 4) 주소 확인 (모두 200이어야 함)"
for u in seowon/ seowon/miri/config.js seowon/Build/build_web.loader.js seowon/Build/build_web.data.unityweb \
         seowon/Build/build_web.wasm.unityweb seowon/Build/build_web.framework.js.unityweb remote/; do
  printf '%s  %s\n' "$(curl -s -o /dev/null -w '%{http_code}' "https://seowon2003.duckdns.org/s202210674/$u")" "/s202210674/$u"
done
echo "백업 폴더: ~/backups/$TS"
echo "되돌리기: ssh $HOST 'cp -a ~/backups/$TS/seowon/. ~/public/seowon/'"
