# 웹서버 HTTPS 설정 (hyungjin.duckdns.org, Linux + nginx)

웹캠(손 커서, 스쿼트 자세 인식)은 브라우저가 **HTTPS 또는 localhost**에서만 켜 준다. Unity의 Brotli(`.br`) 빌드도 HTTPS에서만 빠르게 풀린다.
`http://211.233.201.85`처럼 접속하면 카메라가 꺼진 채로 동작하므로 아래 순서로 HTTPS를 붙인다. (Let's Encrypt 무료 인증서, 90일 자동 갱신)

## 0. 전제
- DuckDNS에서 `hyungjin.duckdns.org`가 서버 공인 IP(현재 211.233.201.85)를 가리키는지 확인한다. IP가 바뀌면 DuckDNS 갱신 스크립트로 다시 맞춘다.
- 공유기·방화벽에서 **80, 443 포트**를 서버로 연다. 우분투 방화벽: `sudo ufw allow 'Nginx Full'`

## 1. 인증서 발급
```bash
sudo apt update && sudo apt install -y certbot python3-certbot-nginx
sudo certbot --nginx -d hyungjin.duckdns.org
#  이메일 입력 → 약관 동의(Y) → "HTTP를 HTTPS로 리다이렉트" 질문에 2(Redirect)
```

## 2. Unity WebGL 압축 파일 설정
`Tools/server/nginx-unity-webgl.conf`의 `location` 3개를, certbot이 수정한 사이트 설정 파일(보통 `/etc/nginx/sites-available/default`)의
`listen 443 ssl`이 있는 `server { ... }` 블록 **안에** 넣는다. 또는:
```bash
sudo cp Tools/server/nginx-unity-webgl.conf /etc/nginx/snippets/unity-webgl.conf
# 443 server 블록 안에:  include snippets/unity-webgl.conf;
```

## 3. 적용·확인
```bash
sudo nginx -t                 # "syntax is ok"
sudo systemctl reload nginx
sudo certbot renew --dry-run  # 자동 갱신 확인
```
- 큰 화면: `https://hyungjin.duckdns.org/aigym/` → 카메라 허용 창 → 허용. F12 콘솔에 Brotli 경고가 없어야 한다.
- 아이패드 리모컨: `https://hyungjin.duckdns.org/remote/`
- Firebase는 원래 HTTPS라 설정을 바꿀 필요 없다.

## 4. Gemini 중계 (API 키를 서버에만 두기)

게임 빌드에는 Gemini API 키가 없다. 빌드는 `https://seowon2003.duckdns.org/gemini/...`로 보내고, nginx가 서버에만 있는 키를 붙여 Google로 전달한다.
허용한 모델 4개(`gemini-3.5-flash-lite`, `gemini-3.1-flash-lite`, `gemini-3.8-flash-tts`, `gemini-3.8-flash-lite-tts`)와 `interactions`만 통과하고, IP당 분당 30회로 제한한다.

**2026-12-05에 211.233.201.85(`ssh hjin@211.233.201.85`, 네이버 클라우드 VM, seowon2003.duckdns.org)에 설치했다.**
이 서버는 여러 사용자가 함께 쓰는 nginx다(`/etc/nginx/conf.d/users.conf`: 사용자 폴더, `/signup`, `/api/`). 설치 전 백업: `/root/nginx-backup-20261205-003250/`.

```bash
# 1) 설정 파일 복사
sudo cp Tools/server/gemini-relay-http.conf /etc/nginx/conf.d/gemini-relay-http.conf
sudo mkdir -p /etc/nginx/gemini
sudo cp Tools/server/nginx-gemini-relay.conf /etc/nginx/gemini/relay.conf

# 2) 키 파일 (서버에만 둔다. Git에 올리지 않는다)
echo 'set $gemini_key "여기에_API_키";' | sudo tee /etc/nginx/gemini/key.conf > /dev/null
sudo chmod 600 /etc/nginx/gemini/key.conf

# 3) users.conf의 443 server 블록에서 사용자 폴더 규칙 "location ~ ^/([a-zA-Z0-9_-]+)$" 바로 앞에 한 줄 추가
#    include /etc/nginx/gemini/relay.conf;
#    (정규식 location은 적힌 순서대로 검사한다. 뒤에 넣으면 /gemini/가 사용자 폴더로 잡힌다)

sudo nginx -t && sudo systemctl reload nginx

# 4) 확인: 200과 답변 JSON이 나오면 성공
curl -s -X POST https://seowon2003.duckdns.org/gemini/models/gemini-3.5-flash-lite:generateContent \
  -H 'Content-Type: application/json' \
  -d '{"contents":[{"parts":[{"text":"안녕"}]}]}' | head -c 300
```

- 키를 바꿀 때는 `/etc/nginx/gemini/key.conf`만 고치고 `sudo systemctl reload nginx`. 게임을 다시 빌드할 필요가 없다.
- 허용 모델을 바꾸면 `nginx-gemini-relay.conf`의 `location ~` 줄도 같이 고친다.
- 네이버 클라우드 VM은 바깥 DNS(1.1.1.1 등)가 막혀 있어 `resolver`는 VM 기본 DNS(`169.254.169.53`)를 쓴다.
- 허용 출처(게임 페이지 주소)는 `gemini-relay-http.conf`의 `map`에 있다. 지금은 `https://seowon2003.duckdns.org`와 로컬 테스트 주소다.
- `hyungjin.duckdns.org`는 다른 IP(35.208.135.45)를 가리키며 2026-12-05 현재 응답이 없다. 위 1~3번 HTTPS 설명은 그 도메인 기준이다.
- 에디터는 중계를 쓰지 않고 `UserSettings/gemini_key.txt`의 키로 Google에 바로 보낸다. 에디터에서 중계를 시험하려면 `GeminiClient`의 `Use Relay In Editor`를 켠다.

## 문제 해결
| 증상 | 확인할 것 |
|---|---|
| certbot 실패 (timeout, unauthorized) | 80 포트가 서버로 열려 있는지, DuckDNS IP가 현재 공인 IP와 같은지 |
| 카메라 허용 창이 안 뜸 | 주소가 `https://`인지, 브라우저 사이트 설정에서 카메라가 "차단"으로 저장돼 있지 않은지 |
| "Unable to parse Build/....br" / Brotli 경고 | 2번 설정이 443 server 블록 안에 들어갔는지, `nginx -t` 후 reload 했는지 |
| 새 빌드가 반영 안 됨 | `Ctrl+Shift+R`로 캐시 없이 새로 고침 |
| Gemini 중계가 403 | 게임 주소가 `gemini-relay-http.conf`의 `map` 허용 출처에 있는지 |
| Gemini 중계가 400/403 (Google 응답) | `gemini-key.conf`의 키가 맞는지, `nginx -t` 후 reload 했는지 |
| Gemini 중계가 404 | 게임이 허용하지 않은 모델을 부르는지 (`location ~` 목록 확인) |
| Gemini 중계가 502 | 서버가 외부 DNS(1.1.1.1)와 HTTPS에 나갈 수 있는지 |

포트를 열 수 없는 환경이면 Cloudflare Tunnel(`cloudflared`)로 포트 개방 없이 `https://` 주소를 받을 수 있다.
