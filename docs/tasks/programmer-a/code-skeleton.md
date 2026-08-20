# 프로그래머 A — 코드 골격

레포의 `Assets/Scripts/` 에 실제 파일로 들어 있다. Unity 프로젝트 만들고 그대로 복사하면 된다.

```
Assets/
├── Scripts/
│   ├── Data/
│   │   ├── TellData.cs           감별 특성 (ScriptableObject)
│   │   ├── BaseArtworkData.cs    베이스 원화 (ScriptableObject)
│   │   ├── DayConfig.cs          Day별 난이도 (ScriptableObject)
│   │   └── Painting.cs           런타임 그림 한 장
│   ├── Core/
│   │   ├── SessionTypes.cs       Verdict / LifeLossReason / DayResult / JudgementResult / RunStats
│   │   ├── PaintingGenerator.cs  DayConfig → 그림 목록
│   │   ├── InspectionSession.cs  런 전체의 상태 기계 (Unity 비의존)
│   │   └── GameRunner.cs         코어 ↔ Unity 접점. 씬에 하나. B는 여기에 붙는다
│   └── Debug/
│       ├── ConsoleHarness.cs     UI 없이 콘솔로 판정해보는 하네스
│       └── DebugPanel.cs         플레이 중 F1로 여는 밸런싱 패널
└── Editor/
    ├── ArtInspectorDataBootstrap.cs  데이터 에셋 14개 + 씬 GameRunner 생성 메뉴
    ├── DataDatabaseSync.cs           에셋 ↔ SQLite 양방향 동기화 메뉴
    └── DataSnapshot.cs               에셋 ↔ DB 사이를 오가는 중간 표현 (DTO)

Database/                         data.json(git) · schema.sql(git) · artinspector.db(생성물)
Tools/CoreTests/                  Unity 없이 도는 코어 규칙 테스트 (dotnet run)
Tools/DataSync/                   스냅샷 JSON ↔ SQLite 변환기 (dotnet run)
```

## 시작하는 법 (Unity 프로젝트를 만든 직후)

1. `Assets/` 를 프로젝트에 복사
2. 상단 메뉴 **ArtInspector → 기본 데이터 에셋 생성** — 특성 5 · 베이스 2 · Day 7이 `Assets/Data/` 에 생긴다
3. 상단 메뉴 **ArtInspector → 씬에 GameRunner 만들기** — 에셋이 자동으로 꽂힌 GameObject가 생긴다
4. 플레이 → 콘솔에 그림이 찍힌다. `G` 진품 / `F` 가품 / `N` 다음 Day / `R` 재시작, `F1` 디버그 패널

이미 있는 에셋은 덮어쓰지 않는다. 기획이 수치를 만진 뒤에 다시 눌러도 안전하다.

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

> **구독은 `InspectionSession`이 아니라 `GameRunner`에 건다.**
> 재시작하면 세션 객체는 새로 만들어지지만 GameRunner는 그대로다.
> 세션에 직접 붙으면 엔딩에서 "다시 시작"을 누른 순간 UI가 죽는다.

```csharp
[SerializeField] GameRunner runner;

void OnEnable()  => runner.PaintingPresented += Render;
void OnDisable() => runner.PaintingPresented -= Render;
```

### 이벤트

| 이벤트 | 시점 | UI가 할 일 |
|---|---|---|
| `PaintingPresented(Painting)` | 새 그림이 올라옴 | 그림 렌더링, 타이머/할당량 갱신 |
| `Judged(JudgementResult)` | 판정 직후 | 도장 연출, 정답/오답 피드백 |
| `LifeLost(int, LifeLossReason)` | 목숨 감소 | 목숨 아이콘 감소. **사유별로 다른 연출** |
| `TellLearned(TellData)` | 특성 획득 | 인수인계서에 항목 추가 |
| `DayCompleted(DayResult)` | Day 종료 | 결산 화면. `TimedOut`이면 할당량 미달 표시 |
| `GameOver(bool cleared)` | 런 종료 | 클리어 / 해고 엔딩 |

`GameRunner`에는 `RunStarted`가 하나 더 있다. 런이 시작될 때 UI 초기화용.

### 읽기 전용 상태

```csharp
var session = runner.Session;   // 런이 없으면 null

session.State             // Ready / Inspecting / DayCompleted / GameOver
session.Lives             // 남은 목숨
session.TimeRemaining     // 남은 초
session.RemainingQuota    // 남은 장수
session.InspectedThisDay  // 오늘 검수한 장수 (진행 바)
session.DayQuota          // 오늘 총 할당량
session.CanJudge          // 판정 버튼 활성 여부
session.CurrentDay        // 현재 DayConfig
session.CurrentPainting   // 현재 그림
session.KnownTells        // 인수인계서 목록 (획득 순서 유지)
session.Stats             // 런 누적 성적 (RunStats) — 엔딩 화면용
```

### 호출

타이머(`Tick`)는 GameRunner가 알아서 돌린다. UI는 이 넷만 쓰면 된다.

```csharp
runner.JudgeGenuine();   // 진품 버튼 — Button OnClick에 그대로 꽂을 수 있다
runner.JudgeFake();      // 가품 버튼
runner.NextDay();        // 결산 화면 "다음 날"
runner.Restart();        // 엔딩 화면 "다시 시작"

runner.Paused = true;    // 인수인계서를 크게 펼칠 때 등, 타이머만 멈춘다
```

버튼 연타나 결산 중 입력은 무시된다 — UI가 상태를 검사할 필요 없다.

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
| 세이브 | — | 런 내에서만 유지. 잼 범위에서는 불필요 |
| 인수인계서 정렬/필터 | B 담당 | 20개 넘어가면 필수. 디버그 패널의 "전부 학습"으로 미리 테스트할 것 |
| 실제 스프라이트 | 아트 담당 | `TellData.overlay` / `BaseArtworkData.artwork` 가 비어 있어도 코어는 돈다 |

---

## 데이터를 SQL로 만지기

기획이 7일치 수치를 한눈에 놓고 조정할 수 있도록 데이터 에셋을 SQLite와 양방향으로 잇는다.
**게임은 여전히 ScriptableObject를 읽는다** — DB는 편집 통로일 뿐이라
빌드에는 SQLite 코드가 한 줄도 들어가지 않는다 (WebGL에서 네이티브 SQLite는 못 쓴다).

```
Assets/Data/*.asset  ←→  Database/data.json  ←→  Database/artinspector.db
```

Unity 메뉴 **ArtInspector → 데이터베이스** 의 내보내기/가져오기로 오간다.
실제 DB 입출력은 `Tools/DataSync`(dotnet)가 맡는다. 자세한 건 `Tools/DataSync/README.md`.

> `.db`는 git에 올리지 않는다. 바이너리라 머지 충돌을 풀 수 없어서,
> `Database/data.json` 을 원본으로 두고 DB는 명령 한 줄로 다시 만든다.

---

## 코어 규칙 테스트

```bash
cd Tools/CoreTests && dotnet run
```

Unity를 켜지 않고 판정·목숨·시간 초과·특성 획득·그림 생성 규칙을 검증한다.
`Assets/Scripts/` 의 원본을 그대로 컴파일하므로 복사본이 낡을 일이 없다.
규칙을 고쳤으면 이걸 먼저 돌릴 것. 자세한 건 `Tools/CoreTests/README.md`.
