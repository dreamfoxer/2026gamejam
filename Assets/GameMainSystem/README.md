# GameMainSystem

프로그래머 A 담당 영역. **판정 루프와 상태 관리**가 전부 여기 들어간다.
화면 표시 · 입력 · 연출 · 사운드(프로그래머 B)는 이 폴더에 들어오지 않는다.

## 구조

```
Assets/GameMainSystem/
├── Scripts/
│   ├── Data/                 ScriptableObject 정의 + 런타임 데이터 (namespace ArtInspector.Data)
│   │   ├── TellData.cs           감별 특성
│   │   ├── BaseArtworkData.cs    베이스 원화
│   │   ├── DayConfig.cs          Day별 난이도
│   │   └── Painting.cs           런타임 그림 한 장
│   ├── Core/                 상태 기계 (namespace ArtInspector.Core)
│   │   ├── SessionTypes.cs       Verdict / LifeLossReason / DayResult / JudgementResult
│   │   ├── PaintingGenerator.cs  DayConfig → 그림 목록
│   │   └── InspectionSession.cs  런 전체의 상태 기계
│   └── DebugTools/           (namespace ArtInspector.DebugTools)
│       └── ConsoleHarness.cs     UI 없이 코어만 돌려보는 하네스
├── Data/                     ScriptableObject 에셋(.asset) — 기획이 만지는 곳
│   ├── Tells/                    Tell_Signature, Tell_Brushwork, ...
│   ├── Artworks/                 Base_01, Base_02, ...
│   └── Days/                     Day_1 ~ Day_7
└── Scenes/                   코어 검증용 씬 (CoreHarness.unity)
```

## 규칙

- **`Core/`는 `UnityEngine`을 import하지 않는다.** `InspectionSession`은 MonoBehaviour가 아니고,
  UI 없이 콘솔만으로 전부 검증된다. `UnityEngine`을 쓰고 싶어지면 그건 B의 영역이다.
  (`PaintingGenerator`는 `Mathf.Clamp` 하나 때문에만 `UnityEngine`을 쓴다. 난수는 `System.Random` — 시드 고정용)
- **폴더 이름과 namespace는 맞춘다** — `Scripts/Core/` → `ArtInspector.Core`.
  단 `DebugTools/`는 `UnityEngine.Debug`와 헷갈리지 않게 폴더도 `Debug`가 아닌 `DebugTools`.
- **에셋 id는 파일명과 동일하게.** `Tell_Signature.asset`의 `id`는 `Tell_Signature`.
- **`.asmdef`는 만들지 않는다** — 잼에서는 컴파일 분리 이득보다 설정 비용이 크다.
- 에셋 생성은 Project 창 우클릭 → `Create > ArtInspector > Tell / Base Artwork / Day Config`.
- **처음 세팅할 땐 메뉴 `ArtInspector > 더미 에셋 생성`** 한 번이면 Tell 5 · Base 2 · Day 1~7이 한꺼번에 생긴다.
  이미 있는 에셋은 건드리지 않으니 여러 번 눌러도 안전하다.

## B와의 경계

| | 담당 |
|---|---|
| 그림 생성, 판정, 목숨, Day 진행, 특성 획득, 타이머 | A — `GameMainSystem/` |
| 화면 표시, 입력 받기, 연출, 사운드 | B — 별도 폴더 |

B는 `InspectionSession`의 이벤트만 구독하고, 입력은 `Judge()` / `Tick()` / `StartNextDay()`만 호출한다.
상세는 `docs/tasks/programmer-a/code-skeleton.md` 참고.
