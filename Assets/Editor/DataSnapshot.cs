using System;

namespace ArtInspector.DataSync
{
    /// <summary>
    /// 데이터 에셋 ↔ SQLite 사이를 오가는 중간 표현.
    ///
    /// Unity 에디터(<c>DataDatabaseSync</c>)와 리포 밖의 변환 도구(<c>Tools/DataSync</c>)가
    /// <b>이 파일 하나를 같이 컴파일한다.</b> 정의가 한 곳뿐이라 스키마가 갈라지지 않는다.
    ///
    /// 그래서 여기엔 Unity 타입을 쓰지 않는다. Vector2가 아니라 float 두 개인 이유.
    /// </summary>
    [Serializable]
    public class DataSnapshot
    {
        /// <summary>스키마가 바뀌면 올린다. 낡은 DB를 읽을 때 경고를 띄우기 위한 것.</summary>
        public int schemaVersion = CurrentSchemaVersion;

        public string exportedAt = "";

        public TellRow[] tells = new TellRow[0];
        public BaseArtworkRow[] baseArtworks = new BaseArtworkRow[0];
        public DayConfigRow[] days = new DayConfigRow[0];

        public const int CurrentSchemaVersion = 1;
    }

    [Serializable]
    public class TellRow
    {
        /// <summary>게임 로직이 쓰는 고유 id. 비어 있으면 에셋 이름이 대신 쓰인다.</summary>
        public string id = "";

        /// <summary>에셋 파일명. 이 값으로 프로젝트의 에셋과 짝을 맞춘다.</summary>
        public string assetName = "";

        public string displayName = "";
        public string description = "";

        // 스프라이트는 경로가 아니라 GUID로 들고 다닌다. 아트가 파일을 옮겨도 연결이 안 끊긴다.
        public string overlayGuid = "";
        public long overlayLocalId;

        /// <summary>사람이 DB를 열어봤을 때 알아보라고 넣는 값. 가져오기에는 쓰지 않는다.</summary>
        public string overlayPath = "";

        public float anchorX;
        public float anchorY;
    }

    [Serializable]
    public class BaseArtworkRow
    {
        public string id = "";
        public string assetName = "";
        public string title = "";
        public string style = "";

        public string artworkGuid = "";
        public long artworkLocalId;
        public string artworkPath = "";
    }

    [Serializable]
    public class DayConfigRow
    {
        public int dayNumber;
        public string assetName = "";
        public int quota;
        public float timeLimitSeconds;
        public float fakeRatio;
        public int tellCountMin;
        public int tellCountMax;
        public float tellStrengthMin;
        public float tellStrengthMax;
    }
}
