using UnityEngine;

namespace ArtInspector.Data
{
    /// <summary>
    /// Day 하나의 난이도 파라미터.
    /// 난이도 곡선 전체가 이 에셋 7개로 표현된다. 기획이 인스펙터에서 직접 만진다.
    /// </summary>
    [CreateAssetMenu(fileName = "Day_", menuName = "ArtInspector/Day Config")]
    public class DayConfig : ScriptableObject
    {
        [Header("진행")]
        [Min(1)] public int dayNumber = 1;

        [Tooltip("이 Day에 검수해야 할 그림 수")]
        [Min(1)] public int quota = 4;

        [Tooltip("Day 제한시간(초). 소진되면 목숨 1 감소 후 다음 Day로")]
        [Min(1f)] public float timeLimitSeconds = 180f;

        [Header("난이도")]
        [Tooltip("할당량 중 가품의 비율")]
        [Range(0f, 1f)] public float fakeRatio = 0.5f;

        [Tooltip("가품 한 장에 들어갈 감별 특성 개수 (min, max) 포함 범위")]
        public Vector2Int tellCountRange = new Vector2Int(3, 4);

        [Tooltip("각 특성의 강도 (min, max). 낮을수록 눈에 안 띈다")]
        public Vector2 tellStrengthRange = new Vector2(0.9f, 1.0f);

        /// <summary>
        /// 그림 1장당 허용 시간. 난이도 체감을 결정하는 단일 지표.
        /// 밸런싱은 사실상 이 값만 보고 해도 된다.
        /// </summary>
        public float SecondsPerPainting => timeLimitSeconds / Mathf.Max(1, quota);

        /// <summary>이 Day에 등장할 가품 수. 반올림하되 최소 1장은 보장한다.</summary>
        public int FakeCount => Mathf.Clamp(Mathf.RoundToInt(quota * fakeRatio), 1, quota);

        void OnValidate()
        {
            tellCountRange.x = Mathf.Max(1, tellCountRange.x);
            tellCountRange.y = Mathf.Max(tellCountRange.x, tellCountRange.y);
            tellStrengthRange.x = Mathf.Clamp01(tellStrengthRange.x);
            tellStrengthRange.y = Mathf.Clamp(tellStrengthRange.y, tellStrengthRange.x, 1f);
        }
    }
}
