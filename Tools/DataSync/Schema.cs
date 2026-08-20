namespace ArtInspector.DataSync
{
    /// <summary>
    /// DB 스키마. 컬럼 이름은 기획이 SQL로 직접 들여다볼 것을 전제로 지었다
    /// (C#의 timeLimitSeconds → time_limit_seconds).
    /// </summary>
    public static class Schema
    {
        public const string Sql = @"
PRAGMA foreign_keys = ON;

-- 내보낸 시점과 스키마 버전. 낡은 DB를 읽을 때 경고를 띄우는 근거.
CREATE TABLE meta (
    key   TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

-- 감별 특성. 인수인계서에 실리는 문장이 여기 있다.
CREATE TABLE tell (
    asset_name       TEXT PRIMARY KEY,   -- 에셋 파일명. 프로젝트의 에셋과 짝을 맞추는 키
    id               TEXT NOT NULL,      -- 게임 로직이 쓰는 고유 id
    display_name     TEXT NOT NULL DEFAULT '',
    description      TEXT NOT NULL DEFAULT '',
    overlay_guid     TEXT NOT NULL DEFAULT '',   -- 스프라이트 연결. 파일을 옮겨도 안 끊긴다
    overlay_local_id INTEGER NOT NULL DEFAULT 0,
    overlay_path     TEXT NOT NULL DEFAULT '',   -- 사람이 보라고 넣은 값. 가져오기에는 안 쓴다
    anchor_x         REAL NOT NULL DEFAULT 0,
    anchor_y         REAL NOT NULL DEFAULT 0
);

-- 베이스 원화. 진품/가품과 무관한 '그림 그 자체'.
CREATE TABLE base_artwork (
    asset_name        TEXT PRIMARY KEY,
    id                TEXT NOT NULL,
    title             TEXT NOT NULL DEFAULT '',
    style             TEXT NOT NULL DEFAULT '',
    artwork_guid      TEXT NOT NULL DEFAULT '',
    artwork_local_id  INTEGER NOT NULL DEFAULT 0,
    artwork_path      TEXT NOT NULL DEFAULT ''
);

-- Day별 난이도. 난이도 곡선 전체가 이 표 7줄이다.
CREATE TABLE day_config (
    day_number         INTEGER PRIMARY KEY,
    asset_name         TEXT NOT NULL,
    quota              INTEGER NOT NULL CHECK (quota >= 1),
    time_limit_seconds REAL    NOT NULL CHECK (time_limit_seconds > 0),
    fake_ratio         REAL    NOT NULL CHECK (fake_ratio BETWEEN 0 AND 1),
    tell_count_min     INTEGER NOT NULL CHECK (tell_count_min >= 1),
    tell_count_max     INTEGER NOT NULL,
    tell_strength_min  REAL    NOT NULL CHECK (tell_strength_min BETWEEN 0 AND 1),
    tell_strength_max  REAL    NOT NULL CHECK (tell_strength_max BETWEEN 0 AND 1),
    CHECK (tell_count_max >= tell_count_min),
    CHECK (tell_strength_max >= tell_strength_min)
);

-- 밸런싱용 뷰. 장당 허용 시간이 난이도의 단일 지표다 — 이 값만 보고 조정해도 된다.
-- fake_count는 게임의 DayConfig.FakeCount와 같은 값이 나와야 하므로
-- Mathf.RoundToInt와 동일하게 '정확히 .5면 짝수로' 반올림한다.
CREATE VIEW day_balance AS
WITH raw AS (
    SELECT *, quota * fake_ratio AS exact_fakes FROM day_config
),
rounded AS (
    SELECT *,
        MAX(1, MIN(quota,
            CAST(exact_fakes AS INTEGER) + CASE
                WHEN exact_fakes - CAST(exact_fakes AS INTEGER) > 0.5 THEN 1
                WHEN exact_fakes - CAST(exact_fakes AS INTEGER) < 0.5 THEN 0
                ELSE CAST(exact_fakes AS INTEGER) % 2
            END)) AS fake_count
    FROM raw
)
SELECT
    day_number,
    quota,
    time_limit_seconds,
    ROUND(time_limit_seconds / quota, 1)          AS seconds_per_painting,
    fake_count,
    quota - fake_count                            AS genuine_count,
    tell_count_min || '~' || tell_count_max       AS tell_count,
    tell_strength_min || '~' || tell_strength_max AS tell_strength
FROM rounded
ORDER BY day_number;
";
    }
}
