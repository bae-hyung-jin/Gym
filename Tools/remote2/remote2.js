// 미리와봄 리모컨 2 — 버튼 화면
// 하는 일은 두 가지뿐이다.
//   1) render(ui): 유니티가 보낸 화면(제목·설명·버튼 목록)을 그린다
//   2) send(id):   누른 버튼의 id를 유니티로 보낸다
// Firebase 연결은 다음 단계에서 붙인다. 지금은 아래 시험용 화면으로 확인한다.

const titleEl = document.getElementById("title");
const subEl = document.getElementById("sub");
const buttonsEl = document.getElementById("buttons");
const homeBtn = document.getElementById("home-btn");

// 첫 화면(이 step에서는 '메인으로'를 숨긴다)
const FIRST_STEP = "intro";

// ui 모양: { step, title, sub, options: [{ id, label, disabled? }] }
function render(ui) {
  titleEl.textContent = ui.title || "";
  subEl.textContent = ui.sub || "";

  buttonsEl.innerHTML = "";
  (ui.options || []).forEach(function (opt) {
    const btn = document.createElement("button");
    btn.type = "button";
    btn.textContent = opt.label;
    btn.dataset.id = opt.id;
    if (opt.disabled) btn.disabled = true;
    btn.addEventListener("click", function () { send(opt.id); });
    buttonsEl.appendChild(btn);
  });

  homeBtn.classList.toggle("hidden", ui.step === FIRST_STEP);
}

// 메인으로 = 기존 id go_intro (GymRemoteController가 intro 씬을 연다)
homeBtn.addEventListener("click", function () { send("go_intro"); });

function send(id) {
  // TODO(다음 단계): Firebase stations/{코드}/input 에 적기
  console.log("[remote2] send", id);
}

// ---------- 시험용 화면 (Firebase 붙이면 지운다) ----------
const DEMO = {
  intro: {
    step: "intro",
    title: "미리와봄",
    sub: "어르신들의 건강생활을 보다 쉽게",
    options: [
      { id: "go_gym", label: "체험 시작하기" },
      { id: "how_to", label: "사용 방법 보기" },
      { id: "go_squat", label: "의자 앉았다 일어나기" },
      { id: "go_grip", label: "주먹 꽉 쥐기" }
    ]
  },
  parts: {
    step: "gym_parts",
    title: "어디 운동 기구를 보실래요?",
    sub: "원하는 부위를 눌러 주세요",
    options: [
      { id: "part_survey", label: "맞춤 코스 선택" },
      { id: "part_upper", label: "가슴 · 팔 운동" },
      { id: "part_back", label: "등 · 바른 자세" },
      { id: "part_legs", label: "허벅지 · 무릎" },
      { id: "part_cardio", label: "계단 · 숨 차는 체력" },
      { id: "go_squat", label: "의자 앉았다 일어나기" },
      { id: "go_grip", label: "주먹 꽉 쥐기" }
    ]
  }
};

// 주소 끝에 ?demo=intro 를 붙이면 첫 화면, 없으면 부위 화면
const demoName = new URLSearchParams(location.search).get("demo") || "parts";
render(DEMO[demoName] || DEMO.parts);
