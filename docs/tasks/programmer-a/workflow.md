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
- [ ] `Assets/GameMainSystem/` 폴더째 복사 — 구조와 규칙은 `Assets/GameMainSystem/README.md`
- [ ] 어셈블리 정의(`.asmdef`)는 만들지 않는다 — 잼에서는 컴파일 분리 이득보다 설정 비용이 크다
- [ ] 해상도 1920×1080 고정 (Game 뷰에 고정 해상도 추가)

**확인**: 콘솔에 컴파일 에러가 없다.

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

기획의 특성 정의서가 아직 안 왔어도 **더미로 먼저 만든다.**
메뉴 `ArtInspector > 더미 에셋 생성`을 누르면 아래 14개가 한 번에 생긴다. 손으로 찍을 필요 없다.

- [ ] `TellData` 에셋 5개 — `Tell_Signature`, `Tell_Brushwork`, `Tell_Crack`, `Tell_Pigment`, `Tell_Frame`
  - `id`는 파일명과 동일하게. 설명문은 나중에 기획이 채운다
- [ ] `BaseArtworkData` 에셋 2개 — 스프라이트는 비워두거나 Unity 기본 사각형
- [ ] `DayConfig` 에셋 7개 — `Day_1` ~ `Day_7`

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

`ConsoleHarness.cs`(아래 코드 골격 페이지 참고)를 씬에 붙이고 실행한다.

**확인**:
- 그림 정보가 콘솔에 찍힌다
- 키 입력으로 판정이 되고 정답/오답이 나온다
- 3번 틀리면 게임오버가 뜬다

> **= +4h 마일스톤.** B가 회색 박스로 같은 걸 하고 있으면 이 시점에 붙여본다.

---

## 2단계 — 7 Day 관통 (+10h)

이미 `InspectionSession`에 다 들어 있으므로, 여기서는 **검증이 일**이다.

- [ ] Day 1 → Day 7 클리어 경로 확인
- [ ] 목숨 3 소진 → 해고 경로 확인
- [ ] **시간 초과 경로 확인** — `timeLimitSeconds`를 5초로 낮춰서 테스트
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

- [ ] 디버그 패널 — Day 점프 / 목숨 무한 / 강도 오버라이드 / 시드 고정
- [ ] `DayConfig`는 이미 ScriptableObject라 인스펙터에서 바로 수정 가능. 플레이 중 수정도 반영되는지 확인
- [ ] 기획에게 **어떤 에셋을 어디서 만지는지** 5분 설명

> 디버그 패널이 있으면 마지막 밸런싱 속도가 3배 빨라진다. 3단계에서 가장 먼저 할 것.

---

## 막히면

| 증상 | 원인 |
|---|---|
| 가품이 한 장도 안 나옴 | `fakeRatio`가 0이거나 `quota`가 0. `FakeCount`는 최소 1을 보장하므로 대개 에셋 미할당 |
| 같은 그림만 반복 | `BaseArtworkData`가 1종뿐. 2종 이상 넣을 것 |
| Tell이 안 쌓임 | 가품을 **맞혀야** 배운다. 진품 판정으로는 안 쌓인다 |
| 타이머가 안 감 | `Tick(Time.deltaTime)`을 `Update`에서 호출하고 있는지 확인 |

---

## B와의 경계

**내가 하는 것**: 그림 생성, 판정, 목숨, Day 진행, 특성 획득, 타이머
**B가 하는 것**: 화면 표시, 입력 받기, 연출, 사운드

`InspectionSession`은 **Unity API를 쓰지 않는다.** `UnityEngine`을 import하고 싶어지면 그건 B의 일이다.
