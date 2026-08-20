using UnityEngine;

namespace ArtInspector.Data
{
    /// <summary>
    /// 베이스 원화. 진품/가품 여부와 무관한 "그림 그 자체".
    /// 화풍이 서로 확실히 달라야 플레이어가 오판하며 재미를 느낀다.
    /// </summary>
    [CreateAssetMenu(fileName = "Base_", menuName = "ArtInspector/Base Artwork")]
    public class BaseArtworkData : ScriptableObject
    {
        public string id;

        [Tooltip("화면에 표시될 작품명")]
        public string title;

        [Tooltip("사조/화풍. 플레이어가 화풍 차이를 tell로 착각하게 만드는 요소")]
        public string style;

        public Sprite artwork;
    }
}
