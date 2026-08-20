# 프로그래머 A — 작업 흐름

> 시간순으로 그대로 따라가면 되는 순서. 각 단계 끝에 **확인 방법**이 있으니 거기서 멈추고 검증할 것.

---

## 왜 이 순서인가

프로그래머 B는 내 인터페이스가 나와야 UI를 붙일 수 있다. 그래서:

1. **타입과 이벤트를 가장 먼저 확정**해서 B에게 넘긴다
2. 그 다음에 내부 구현을 채운다

B가 `InspectionSession`의 이벤트 이름만 알면, 내부가 비어 있어도 UI를 다 만들 수 있다.
**+1h 안에 `SessionTypes.cs`와 `InspectionSession.cs`의 이벤트 선언부를 커밋하는 것이 1번 목표.**

---

## 0단계 — 프로젝트 세팅 (+1h)

- [ ] Unity 프로젝트 생성 (2D, URP 불필요)
- [ ] 이 레포의 `Assets/` 를 프로젝트에 복사 (`Scripts/` 와 `Editor/` 둘 다)
- [ ] 어셈블리 정의(`.asmdef`)는 만들지 않는다 — 잼에서는 컴파일 분리 이득보다 설정 비용이 크다
- [ ] 해상도 1920×1080 고정 (Game 뷰에 고정 해상도 추가)
- [ ] 상단 메뉴 **ArtInspector → 기본 데이터 에셋 생성**
- [ ] 상단 메뉴 **ArtInspector → 씬에 GameRunner 만들기**
- [ ] 씬 저장

**확인**: 콘솔에 컴파일 에러가 없고, 플레이하면 그림 정보가 콘솔에 찍힌다.

---

## 1단계 — 판정이 되는 상태 (+4h)

### 1-1. 타입 확정하고 B에게 넘기기 (최우선)

`SessionTypes.cs`, `InspectionSession.cs`의 **public 시그니처만** 먼저 확정해서 커밋한다.

```csharp
event Action<Painting> PaintingPresented;
event Action<JudgementResult> Judged;
event Action<int, LifeLossReason> LifeLost;
event Action<TellData> TellLearned;
event Action<DayResult> DayCompleted;
event Action<bool> GameOver;
```

커밋하고 **B에게 "인터페이스 확정됐다"고 알린다.** 여기서 B의 대기가 풀린다.

### 1-2. 데이터 에셋 만들기

**ArtInspector → 기본 데이터 에셋 생성** 메뉴가 아래를 한 번에 찍어낸다.
기획의 특성 정의서가 아직 안 왔어도 더미 설명문이 들어가 있어 바로 돌아간다.

- [ ] `TellData` 에셋 5개 — `Tell_Signature`, `Tell_Brushwork`, `Tell_Crack`, `Tell_Pigment`, `Tell_Frame`
  - `id`는 파일명과 동일하게 들어간다. 설명문은 나중에 기획이 인스펙터에서 덮어쓴다
- [ ] `BaseArtworkData` 에셋 2개 — 스프라이트는 아트가 오면 꽂는다. 비어 있어도 코어는 돈다
- [ ] `DayConfig` 에셋 7개 — `Day_1` ~ `Day_7`, 아래 수치표가 그대로 들어간다

> 메뉴는 **이미 있는 에셋을 덮어쓰지 않는다.** 기획이 수치를 만진 뒤 다시 눌러도 안전하다.

<details>
<summary>DayConfig 초기값 (기획 수치표 초안)</summary>

| Day | quota | timeLimit | fakeRatio | tellCountRange | tellStrengthRange |
|---|---|---|---|---|---|
| 1 | 4 | 180 | 0.50 | (3, 4) | (0.9, 1.0) |
| 2 | 5 | 180 | 0.50 | (3, 3) | (0.8, 0.9) |
| 3 | 6 | 180 | 0.45 | (2, 3) | (0.7, 0.8) |
| 4 | 8 | 180 | 0.45 | (2, 2) | (0.6, 0.7) |
| 5 | 10 | 180 | 0.40 | (1, 2) | (0.5, 0.6) |
| 6 | 12 | 180 | 0.40 | (1, 1) | (0.4, 0.5) |
| 7 | 15 | 180 | 0.35 | (1, 1) | (0.3, 0.4) |

</details>

### 1-3. 콘솔로 관통 확인

**ArtInspector → 씬에 GameRunner 만들기** 로 만든 오브젝트에는
`GameRunner` + `ConsoleHarness` + `DebugPanel`이 이미 붙어 있다. 그대로 플레이한다.

조작: `G` 진품 · `F` 가품 · `N` 다음 Day · `R` 재시작 · `F1` 디버그 패널

**확인**:
- 그림 정보가 콘솔에 찍힌다
- 키 입력으로 판정이 되고 정답/오답이 나온다
- 3번 틀리면 게임오버가 뜬다

> **= +4h 마일스톤.** B가 회색 박스로 같은 걸 하고 있으면 이 시점에 붙여본다.

---

## 2단계 — 7 Day 관통 (+10h)

이미 `InspectionSession`에 다 들어 있으므로, 여기서는 **검증이 일**이다.

아래 항목은 `Tools/CoreTests`에 테스트로 박혀 있다. Unity를 켜기 전에 한 번 돌려보면
규칙이 깨졌는지 몇 초 만에 안다.

```bash
cd Tools/CoreTests && dotnet run
```

- [ ] Day 1 → Day 7 클리어 경로 확인
- [ ] 목숨 3 소진 → 해고 경로 확인
- [ ] **시간 초과 경로 확인** — 디버그 패널(F1)의 "시간 초과" 버튼으로 즉시 재현
- [ ] 감별 특성이 중복 없이 쌓이는지 확인
- [ ] `DayResult.NewlyLearnedTells`가 그 Day 것만 담고 있는지 확인

### 특히 확인할 것

| 상황 | 기대 동작 |
|---|---|
| 마지막 장을 오판해서 목숨 0 | `GameOver(false)`만 발생. `DayCompleted`는 발생하지 않음 |
| 시간 초과로 목숨 0 | 위와 동일 |
| 이미 아는 Tell이 또 나옴 | `TellLearned` 발생 안 함, 인수인계서 항목 수 그대로 |
| 가품을 진품이라고 오판 | Tell을 배우지 못함 (놓친 수법은 배울 수 없다) |

> **= +10h 마일스톤.** 회색 박스로 시작→클리어/해고까지 도달.

---

## 3단계 — 밸런싱 지원 (+18h)

기획이 **코드 없이 혼자 수치를 만질 수 있게** 만드는 것이 목표.

- [x] 디버그 패널(F1) — Day 점프 / 목숨 무한 / 타이머 정지 / 시간 초과 즉시 / 인수인계서 전부 학습
- [x] 시드 고정 · 강도 고정 · 전부 가품 — `GameRunner` 인스펙터의 디버그 항목
- [ ] `DayConfig`는 이미 ScriptableObject라 인스펙터에서 바로 수정 가능. 플레이 중 수정도 반영되는지 확인
- [ ] 기획에게 **어떤 에셋을 어디서 만지는지** 5분 설명

기획에게 넘길 말은 이 세 줄이면 된다.

| 바꾸고 싶은 것 | 만질 곳 |
|---|---|
| 할당량 · 제한시간 · 가품 비율 · 특성 개수/강도 | `Assets/Data/Days/Day_N` 인스펙터 |
| 특성 이름 · 인수인계서 설명문 | `Assets/Data/Tells/Tell_*` 인스펙터 |
| 7일치를 한눈에 놓고 조정 | `Database/artinspector.db` (SQL) → **DB → 에셋 가져오기** |
| 난이도가 실제로 어떻게 느껴지는지 | 플레이 중 `F1` → Day 점프 + 목숨 무한 |

> DB 쪽을 쓸 거면 인스펙터에서 고친 뒤 **에셋 → DB 내보내기** 를 먼저 해서
> 양쪽을 맞춰 놓을 것. 한쪽만 고치고 반대 방향으로 덮으면 작업이 날아간다.

> `DayConfig` 인스펙터의 **장당 허용 시간**(`SecondsPerPainting`)이 난이도의 단일 지표다.
> 밸런싱은 사실상 이 값만 보고 해도 된다.

---

## 막히면

| 증상 | 원인 |
|---|---|
| 가품이 한 장도 안 나옴 | `fakeRatio`가 0이거나 `quota`가 0. `FakeCount`는 최소 1을 보장하므로 대개 에셋 미할당 |
| 같은 그림만 반복 | `BaseArtworkData`가 1종뿐. 2종 이상 넣을 것 |
| Tell이 안 쌓임 | 가품을 **맞혀야** 배운다. 진품 판정으로는 안 쌓인다 |
| 타이머가 안 감 | `GameRunner.Paused`가 켜져 있거나, 디버그 패널의 "타이머 정지"가 눌려 있다 |
| 인수인계서가 1개에서 안 늘어남 | 과거 버그. 지금은 `id`가 비어도 에셋 이름으로 구분된다 — 재현되면 테스트부터 돌릴 것 |

---

## B와의 경계

**내가 하는 것**: 그림 생성, 판정, 목숨, Day 진행, 특성 획득, 타이머
**B가 하는 것**: 화면 표시, 입력 받기, 연출, 사운드

경계는 `GameRunner`다. B는 **GameRunner의 이벤트만 구독하고, 인자 없는 메서드 넷만 호출**한다
(`JudgeGenuine` / `JudgeFake` / `NextDay` / `Restart` — Button OnClick에 그대로 꽂힌다).

`InspectionSession`은 **Unity API를 쓰지 않는다.** `UnityEngine`을 import하고 싶어지면
그건 `GameRunner` 아래쪽, 즉 B의 영역이다.
