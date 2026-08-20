# 프로그래머 A — 코드 골격

레포의 `Assets/GameMainSystem/` 에 실제 파일로 들어 있다. Unity 프로젝트 만들고 폴더째 복사하면 된다.
**프로그래머 A의 작업은 전부 이 폴더 안에서 끝난다.**

```
Assets/GameMainSystem/
├── Scripts/
│   ├── Data/                 ArtInspector.Data
│   │   ├── TellData.cs           감별 특성 (ScriptableObject)
│   │   ├── BaseArtworkData.cs    베이스 원화 (ScriptableObject)
│   │   ├── DayConfig.cs          Day별 난이도 (ScriptableObject)
│   │   └── Painting.cs           런타임 그림 한 장
│   ├── Core/                 ArtInspector.Core
│   │   ├── SessionTypes.cs       Verdict / LifeLossReason / DayResult / JudgementResult
│   │   ├── PaintingGenerator.cs  DayConfig → 그림 목록
│   │   └── InspectionSession.cs  런 전체의 상태 기계
│   └── DebugTools/           ArtInspector.DebugTools
│       └── ConsoleHarness.cs     UI 없이 코어만 돌려보는 하네스
├── Data/                     ScriptableObject 에셋(.asset) — 기획이 만지는 곳
│   ├── Tells/                    Tell_Signature, Tell_Brushwork, ...
│   ├── Artworks/                 Base_01, Base_02, ...
│   └── Days/                     Day_1 ~ Day_7
└── Scenes/                   코어 검증용 씬 (CoreHarness.unity)
```

> **코드와 에셋을 분리해 둔 이유**: `Data/` 아래는 기획이 인스펙터로 직접 만지는 영역이다.
> 스크립트와 섞여 있으면 어디를 건드려야 하는지 매번 물어보게 된다.

---

## 설계 원칙 3가지

### 1. `InspectionSession`은 Unity API를 쓰지 않는다

MonoBehaviour가 아니고 `UnityEngine`도 import하지 않는다. 덕분에:
- UI가 없어도 돌아간다 → B를 기다리지 않아도 된다
- 콘솔로 전부 검증할 수 있다
- 나중에 테스트를 붙이기 쉽다

`UnityEngine`을 쓰고 싶어지면 그건 B의 영역이다.

### 2. 진품 = 특성이 하나도 없는 그림

```csharp
public bool IsGenuine => Tells.Count == 0;
```

진품/가품을 별도 플래그로 들고 있지 않다. 플래그와 특성 목록이 어긋나는 버그가 원천적으로 안 생긴다.

### 3. 랜덤에 다 맡기지 않는다

- **가품 수는 세어서 배치** — 확률로 뽑으면 가품이 하나도 없는 Day가 나온다
- **진품 3연속 제한** — 지루해진다
- **직전과 같은 특성 조합 회피** — 성의 없어 보인다

---

## 핵심 흐름

```mermaid
sequenceDiagram
    participant UI as UI (프로그래머 B)
    participant S as InspectionSession
    participant G as PaintingGenerator

    UI->>S: StartNextDay()
    S->>G: Generate(dayConfig)
    G-->>S: List<Painting>
    S-->>UI: PaintingPresented(painting)

    loop 할당량만큼
        UI->>S: Judge(Verdict.Fake)
        S-->>UI: Judged(result)
        alt 가품 적중
            S-->>UI: TellLearned(tell)
        else 오판
            S-->>UI: LifeLost(remaining, Misjudge)
        end
        S-->>UI: PaintingPresented(next)
    end

    S-->>UI: DayCompleted(dayResult)
```

**시간 초과 경로**는 `Tick()` 안에서 갈라진다:

```
Tick(dt) → TimeRemaining <= 0
         → LifeLost(remaining, Timeout)
         → DayCompleted(timedOut: true)
```

---

## B가 알아야 할 인터페이스

이것만 알면 코어 내부가 비어 있어도 UI를 다 만들 수 있다.

### 이벤트

| 이벤트 | 시점 | UI가 할 일 |
|---|---|---|
| `PaintingPresented(Painting)` | 새 그림이 올라옴 | 그림 렌더링, 타이머/할당량 갱신 |
| `Judged(JudgementResult)` | 판정 직후 | 도장 연출, 정답/오답 피드백 |
| `LifeLost(int, LifeLossReason)` | 목숨 감소 | 목숨 아이콘 감소. **사유별로 다른 연출** |
| `TellLearned(TellData)` | 특성 획득 | 인수인계서에 항목 추가 |
| `DayCompleted(DayResult)` | Day 종료 | 결산 화면. `TimedOut`이면 할당량 미달 표시 |
| `GameOver(bool cleared)` | 런 종료 | 클리어 / 해고 엔딩 |

### 읽기 전용 상태

```csharp
session.State            // Ready / Inspecting / DayCompleted / GameOver
session.Lives            // 남은 목숨
session.TimeRemaining    // 남은 초
session.RemainingQuota   // 남은 장수
session.CurrentDay       // 현재 DayConfig
session.CurrentPainting  // 현재 그림
session.KnownTells       // 인수인계서 목록 (획득 순서 유지)
```

### 호출

```csharp
session.Tick(Time.deltaTime);   // Update에서 매 프레임
session.Judge(Verdict.Fake);    // 판정 버튼
session.StartNextDay();         // 결산 화면 "다음 날" 버튼
```

---

## 그림 렌더링 규격 (B와 아트에게)

```csharp
foreach (var applied in painting.Tells)
{
    // applied.tell.overlay          겹쳐 그릴 스프라이트
    // applied.tell.anchoredPosition 그림 영역 기준 위치. (0,0)이면 전체 오버레이
    // applied.strength              0.0 ~ 1.0 → 알파/대비로 환산
}
```

> **강도 0.3에서도 형태가 식별되어야 한다.**
> 알파를 그대로 0.3으로 쓰면 대개 안 보인다. 알파 하한을 두거나 대비를 함께 조절할 것.
> 안 보이면 Day 6~7의 난이도 곡선 자체가 성립하지 않는다.

---

## 아직 안 만든 것

| 항목 | 시점 | 비고 |
|---|---|---|
| 디버그 패널 | 3단계 | Day 점프 / 목숨 무한 / 강도 오버라이드 |
| 세이브 | — | 런 내에서만 유지. 잼 범위에서는 불필요 |
| 인수인계서 정렬/필터 | B 담당 | 20개 넘어가면 필수 |
