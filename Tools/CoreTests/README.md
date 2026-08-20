# 코어 규칙 테스트

Unity를 켜지 않고 판정·목숨·Day 진행·그림 생성 규칙을 검증한다.
`Assets/Scripts/` 의 **원본 파일을 그대로 컴파일**하므로 복사본이 낡아 어긋날 일이 없다.

```bash
cd Tools/CoreTests
dotnet run
```

전부 통과하면 종료 코드 0, 하나라도 실패하면 1이다.

## 왜 Unity 테스트가 아닌가

Unity Test Framework를 쓰려면 `.asmdef`가 필요한데, 잼에서는 어셈블리 분리 비용이 이득보다 크다.
(작업 흐름 문서의 "asmdef는 만들지 않는다" 참고.)
그래서 의존성 없는 콘솔 러너로 대신한다 — `dotnet` 하나만 있으면 어디서든 몇 초 만에 돈다.

## 구조

| 파일 | 역할 |
|---|---|
| `UnityShim.cs` | `ScriptableObject` / `Mathf` / `Vector2` 등 최소 대역. 게임 로직은 여기 의존하지 않는다 |
| `Fixtures.cs` | 테스트용 Tell / BaseArtwork / DayConfig 조립기 |
| `SessionTests.cs` | 판정·목숨·시간 초과·특성 획득·Day 진행 규칙 |
| `GeneratorTests.cs` | 가품 수, 연속 진품 제한, 강도 범위, 시드 재현 |
| `TestRunner.cs` | 의존성 없는 초소형 러너 |

`MonoBehaviour`·Editor 스크립트(`GameRunner`, `ConsoleHarness`, `DebugPanel`, `Assets/Editor/`)는
여기서 제외된다. 그쪽은 Unity 에디터에서 확인할 몫이다.

## 규칙을 바꿀 때

`docs/tasks/programmer-a/workflow.md` 의 "특히 확인할 것" 표가 이 테스트의 원본이다.
규칙이 바뀌면 **문서와 테스트를 같이** 고칠 것.
