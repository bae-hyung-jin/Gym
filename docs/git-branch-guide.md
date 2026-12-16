# 브랜치(분기) 쓰는 법

브랜치는 `main`을 건드리지 않고 따로 시험해 보는 작업 공간이에요. `main`이라는 줄기에서 가지가 갈라져 나가 따로 자라다가, 다 되면 다시 줄기로 합쳐요(병합, merge). 합친 뒤에는 가지를 잘라 내요(삭제).

## 왜 쓰나

1. **`main`을 늘 돌아가는 상태로 두려고.** 새 기능을 만들다 보면 중간에 깨진 상태가 생겨요. 그걸 `main`에서 하면 그동안 빌드도 시연도 못 해요.
2. **실패해도 버리기 쉬워서.** 별로면 브랜치만 지우면 끝이에요.
3. **여러 작업을 따로 진행하려고.** 설문, 리모컨 번호, 주먹 쥐기 버튼, 루틴 영상이 각자 브랜치에서 따로 만들어졌어요.
4. **골라서 올리려고.** 2026-12-16에 서버에 #9(번호·QR)는 빼고 주먹 쥐기 버튼만 올릴 수 있었던 게 브랜치가 나뉘어 있어서예요.

단점: 합치고 지우는 걸 미루면 브랜치가 쌓여서 지저분해지고, 뭐가 어디 있는지 헷갈려요([merge-log-2026-12-17.md](merge-log-2026-12-17.md)).

## 이 프로젝트의 규칙

- 평소 작은 수정은 그냥 `main`에서 해요.
- 크거나 위험한 작업(씬을 크게 바꾸기, 새 기능 시험)만 브랜치를 만들어요.
- 다 되면 바로 `main`에 합치고 그 브랜치는 지워요. 브랜치는 늘 0~1개만 있게 해요.

## 명령 (PowerShell, `G:\Unity_Gym\AI-Gym`에서)

아래에서 `grip-test`는 예시 이름이에요. 실제로 만들 때는 끝에 만든 날짜를 붙여요(예: `grip-test-2026-12-17`). 날짜가 없으면 어느 브랜치가 언제 것인지 헷갈려요.

### 1. 브랜치 만들기

```powershell
cd G:\Unity_Gym\AI-Gym
git switch main
git pull
git switch -c grip-test
```

`main`을 최신으로 맞춘 뒤 새 브랜치를 만들고 그쪽으로 옮겨 가요. 이제부터 커밋은 `grip-test`에만 쌓여요.

### 2. 작업하고 커밋하기

```powershell
git add -A
git commit -m "주먹 쥐기 버튼 시험"
git push -u origin grip-test
```

`git push`는 GitHub에도 올려 둘 때만 해요. `-u`는 처음 한 번만 붙여요.

### 3. main에 합치기

```powershell
git switch main
git merge grip-test
git push
```

충돌이 나면 Git이 어느 파일인지 알려 줘요. 고친 뒤 `git add 파일`을 하고 `git commit`을 하면 병합이 끝나요.

`.unity` 씬 파일은 손으로 고치기 어려우니 한쪽 것을 통째로 골라요.

```powershell
git checkout --ours Assets/Scenes/AIGym.unity
git add Assets/Scenes/AIGym.unity
git commit
```

- `--ours`: 지금 `main`에 있던 쪽
- `--theirs`: 합쳐 들어오는 브랜치 쪽

### 4. 브랜치 지우기

```powershell
git branch -d grip-test
git push origin --delete grip-test
```

- 첫 줄은 PC에서 지워요. `-d`는 `main`에 합쳐진 브랜치만 지워 주는 안전한 방법이에요.
- 둘째 줄은 GitHub에서 지워요.
- 합치지 않은 브랜치를 버리려면 `-D`(대문자)를 써요. 그 작업이 같이 사라지니 조심하세요.

### 확인 명령

```powershell
git status
git branch -a
```

- `git status`: 지금 어느 브랜치인지, 바뀐 파일이 있는지 보여 줘요.
- `git branch -a`: 브랜치 목록이에요. `*` 표시가 지금 있는 브랜치예요.

## Unity 쓸 때 주의할 것

- 브랜치를 바꾸기 전에 Unity에서 **Ctrl+S로 씬을 저장**해요. 저장 안 한 변경이 있으면 Git이 전환을 막거나 작업이 꼬일 수 있어요.
- 브랜치를 바꾸면 Unity가 파일을 다시 불러오느라 잠깐 멈춰요. 정상이에요.
- Unity 메뉴 **Tools > Git Auto Commit** 창에서도 브랜치를 만들고 골라서 커밋·푸시할 수 있어요. 합치기와 지우기는 위 명령으로 하는 게 확실해요.
