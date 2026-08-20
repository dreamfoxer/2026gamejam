using UnityEngine;

namespace ArtInspector.Presentation
{
    /// <summary>
    /// 천장에 고정된 윈치에서 풀려 나오는 사슬.
    ///
    /// 길이가 변해도 링크 크기는 그대로고, 짐이 내려간 만큼 사슬이 실제로 풀려 나온다.
    /// 늘어난 길이에 맞춰 텍스처를 그냥 늘리면 링크가 고무줄처럼 늘어나 보여서 티가 크게 난다.
    ///
    /// **Quad(MeshRenderer)에 붙일 것.** SpriteRenderer는 안 된다 —
    /// Sprites/Default 셰이더가 _MainTex_ST를 무시해서 타일링·오프셋이 먹지 않는다.
    /// 머티리얼은 Unlit/Transparent 처럼 TRANSFORM_TEX를 쓰는 셰이더여야 한다.
    /// (메뉴 `ArtInspector > 사슬 머티리얼 셋업`이 맞는 머티리얼을 만들어 준다)
    /// </summary>
    [RequireComponent(typeof(MeshRenderer))]
    public class ChainScroller : MonoBehaviour
    {
        [Tooltip("사슬이 매달린 천장의 월드 y")]
        [SerializeField] float anchorY = 6f;

        [Tooltip("텍스처 한 주기(링크 2개)가 월드 몇 유닛인지. 이 값이 링크 크기를 정한다")]
        [SerializeField, Min(0.01f)] float tileWorldHeight = 1f;

        [Tooltip("가만히 있어도 계속 흐르게 할 때 (월드 유닛/초). 0이면 정지")]
        [SerializeField] float idleScrollSpeed = 0f;

        Material _material;   // 공유 에셋이 아니라 인스턴스 — .mat 파일이 더럽혀지지 않는다
        float _span = 0.01f;  // 현재 늘어난 길이
        float _payout;        // 윈치에서 풀려 나온 누적 길이

        public float AnchorY => anchorY;

        void Awake()
        {
            // .material에 접근하는 순간 이 렌더러 전용 인스턴스가 만들어진다
            _material = GetComponent<MeshRenderer>().material;
            SetLoad(anchorY - _span);
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }

        void Update()
        {
            if (!Mathf.Approximately(idleScrollSpeed, 0f))
                ScrollExtra(idleScrollSpeed * Time.deltaTime);
        }

        /// <summary>사슬 끝에 매달린 짐의 월드 y. 매 프레임 이것만 불러주면 된다.</summary>
        public void SetLoad(float loadY)
        {
            float newSpan = Mathf.Max(0.01f, anchorY - loadY);
            _payout += newSpan - _span;   // 늘어난 만큼 윈치에서 풀려 나온다
            _span = newSpan;

            // Quad는 1×1이므로 y 스케일이 곧 길이. 피벗이 가운데라 중점에 놓는다
            var s = transform.localScale;
            transform.localScale = new Vector3(s.x, _span, s.z);
            var p = transform.position;
            transform.position = new Vector3(p.x, anchorY - _span * 0.5f, p.z);

            ApplyUV();
        }

        /// <summary>길이는 그대로 두고 사슬만 흘린다. 컨베이어처럼 쓸 때. 양수 = 아래로.</summary>
        public void ScrollExtra(float worldDelta)
        {
            _payout += worldDelta;
            ApplyUV();
        }

        void ApplyUV()
        {
            if (_material == null) return;

            // 월드 y에 있는 사슬 조각의 텍스처 좌표를 t(y) = (y - anchorY + payout) / tile 로 두면
            //   · payout이 늘면 링크가 아래로 흘러가고
            //   · 길이가 변해도 링크 크기는 tile로 고정된다
            // Quad의 uv.y(0=아래, 1=위)로 풀면 아래 두 줄이 나온다.
            _material.mainTextureScale  = new Vector2(1f, _span / tileWorldHeight);
            _material.mainTextureOffset = new Vector2(0f, (_payout - _span) / tileWorldHeight);
        }
    }
}
