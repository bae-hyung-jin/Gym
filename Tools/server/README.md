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

## 문제 해결
| 증상 | 확인할 것 |
|---|---|
| certbot 실패 (timeout, unauthorized) | 80 포트가 서버로 열려 있는지, DuckDNS IP가 현재 공인 IP와 같은지 |
| 카메라 허용 창이 안 뜸 | 주소가 `https://`인지, 브라우저 사이트 설정에서 카메라가 "차단"으로 저장돼 있지 않은지 |
| "Unable to parse Build/....br" / Brotli 경고 | 2번 설정이 443 server 블록 안에 들어갔는지, `nginx -t` 후 reload 했는지 |
| 새 빌드가 반영 안 됨 | `Ctrl+Shift+R`로 캐시 없이 새로 고침 |

포트를 열 수 없는 환경이면 Cloudflare Tunnel(`cloudflared`)로 포트 개방 없이 `https://` 주소를 받을 수 있다.
