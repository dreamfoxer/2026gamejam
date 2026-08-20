using UnityEngine;

namespace ArtInspector.Data
{
    /// <summary>
    /// 감별 특성(Tell) 하나. 가품임을 드러내는 단서.
    /// 인수인계서에 실리는 설명문과, 그림 위에 겹쳐 그릴 오버레이를 함께 들고 있다.
    /// </summary>
    [CreateAssetMenu(fileName = "Tell_", menuName = "ArtInspector/Tell")]
    public class TellData : ScriptableObject
    {
        [Tooltip("세이브/디버그용 고유 id. 파일명과 맞출 것")]
        public string id;

        [Tooltip("인수인계서에 표시될 이름. 예: 서명 위조")]
        public string displayName;

        [TextArea(2, 4)]
        [Tooltip("인수인계서 설명문. 예: 진품의 서명은 획이 끊기지 않는다.")]
        public string description;

        [Tooltip("베이스 원화 위에 겹쳐 그릴 오버레이. 어느 베이스에나 얹히도록 규격 고정")]
        public Sprite overlay;

        [Tooltip("그림 영역 기준 오버레이 위치. (0,0)이면 전체 오버레이")]
        public Vector2 anchoredPosition;

        /// <summary>
        /// 비교·중복 판정에 쓸 키. id를 비워둔 에셋이 하나라도 있으면
        /// 빈 문자열끼리 전부 같은 특성으로 취급돼 인수인계서가 1개에서 멈춘다.
        /// 그 사고를 막기 위해 id가 비었으면 에셋 이름으로 대체한다.
        /// </summary>
        public string Id => string.IsNullOrEmpty(id) ? name : id;

        /// <summary>표시명이 비어 있으면 id라도 보여준다. 더미 에셋으로 돌릴 때 화면이 비지 않게.</summary>
        public string DisplayName => string.IsNullOrEmpty(displayName) ? Id : displayName;
    }
}
