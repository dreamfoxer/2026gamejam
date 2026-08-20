# 데이터 ↔ SQLite 동기화

Day 난이도·감별 특성·베이스 원화를 **SQL로 들여다보고 고치기 위한 창구**다.
게임은 지금까지처럼 `Assets/Data/` 의 ScriptableObject를 읽는다 — DB는 원본이 아니라 편집 통로다.

```
Assets/Data/*.asset  ←→  Database/data.json  ←→  Database/artinspector.db
        (게임이 읽는 것)      (git에 올라가는 것)        (SQL로 만지는 것)
```

## 쓰는 법 (보통은 Unity 안에서)

| 메뉴 | 하는 일 |
|---|---|
| **ArtInspector → 데이터베이스 → 에셋 → DB 내보내기** | 현재 에셋 값을 DB로 굽는다 |
| **ArtInspector → 데이터베이스 → DB → 에셋 가져오기** | DB에서 고친 값을 에셋에 되돌린다 |
| **ArtInspector → 데이터베이스 → Database 폴더 열기** | `.db` 파일 위치를 연다 |

DB 파일은 [DB Browser for SQLite](https://sqlitebrowser.org) 같은 도구로 열어서
표처럼 고치면 된다. 고친 뒤 **가져오기**를 눌러야 게임에 반영된다.

## 쓰는 법 (Unity 없이)

```bash
dotnet run --project Tools/DataSync -- to-db     # data.json → artinspector.db
dotnet run --project Tools/DataSync -- to-json   # artinspector.db → data.json
```

경로를 생략하면 현재 폴더 기준 `Database/` 를 쓴다. 리포 루트에서 실행할 것.

## 왜 Unity 안에서 직접 SQLite를 안 쓰나

Unity에서 SQLite를 읽으려면 플랫폼마다 네이티브 플러그인(`sqlite3`)을 넣어야 하고,
**WebGL에서는 아예 동작하지 않는다.** 플랫폼이 아직 미정인 상태에서 빌드가 막히는 위험을
지고 갈 이유가 없어서, DB 입출력만 리포 밖(dotnet)으로 뺐다.
덕분에 게임 빌드에는 SQLite 코드가 한 줄도 들어가지 않는다.

## 밸런싱용 뷰

```sql
SELECT * FROM day_balance;
```

| 컬럼 | 뜻 |
|---|---|
| `seconds_per_painting` | **장당 허용 시간.** 난이도의 단일 지표 — 이 값만 보고 조정해도 된다 |
| `fake_count` / `genuine_count` | 그 Day에 실제로 나올 가품/진품 장수 |
| `tell_count` / `tell_strength` | 가품 한 장의 특성 개수와 강도 범위 |

`fake_count`는 게임의 `DayConfig.FakeCount`와 같은 값이 나오도록
반올림 규칙까지 맞춰 놨다 (정확히 .5면 짝수로). 이 일치는 `Tools/CoreTests`가 지킨다.

## 파일

| 경로 | git | 설명 |
|---|---|---|
| `Database/data.json` | ○ | 스냅샷. **이게 원본이자 리뷰 대상** |
| `Database/schema.sql` | ○ | 스키마 사본. 내보낼 때마다 다시 쓰인다 |
| `Database/artinspector.db` | ✕ | 바이너리라 머지 충돌을 풀 수 없다. 명령 한 줄로 다시 만든다 |

## 주의

- **DB에서 행을 지워도 에셋은 안 지워진다.** 실수로 아트 작업물이 날아가는 쪽이 훨씬 비싸서
  일부러 그렇게 했다. 지우려면 Unity에서 직접 지울 것.
- 스프라이트는 경로가 아니라 **GUID로** 오간다. 아트가 파일을 옮겨도 연결이 안 끊긴다.
  DB의 `overlay_path` 는 사람이 알아보라고 넣은 값이라 고쳐도 반영되지 않는다.
- `asset_name` 이 에셋과 짝을 맞추는 키다. DB에서 이 값을 바꾸면
  이름을 바꾸는 게 아니라 **새 에셋이 하나 생긴다.**
- 스키마를 고칠 때는 `Schema.cs` 와 `Assets/Editor/DataSnapshot.cs` 를 같이 고치고
  `DataSnapshot.CurrentSchemaVersion` 을 올릴 것.
