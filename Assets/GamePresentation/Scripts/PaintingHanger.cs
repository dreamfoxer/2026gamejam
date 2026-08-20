using System;
using System.Collections;
using UnityEngine;

namespace ArtInspector.Presentation
{
    /// <summary>
    /// 사슬에 매달려 내려오는 그림. 검수 루프의 "배달" 부분.
    ///
    /// 새 그림 → 위에서 사슬이 풀리며 내려옴 → 판정 → 걷어 올라감 → 다음 그림.
    /// 코어(InspectionSession)를 직접 알지 않는다. 붙이는 방법은 README 참고.
    /// </summary>
    public class PaintingHanger : MonoBehaviour
    {
        [Header("참조")]
        [SerializeField] ChainScroller chain;
        [SerializeField] Transform painting;
        [SerializeField] SpriteRenderer paintingRenderer;

        [Header("위치 (월드 y)")]
        [Tooltip("화면 밖 대기 위치. 천장보다 조금 아래여야 사슬이 0 길이가 되지 않는다")]
        [SerializeField] float hiddenY = 5f;
        [Tooltip("검수 위치")]
        [SerializeField] float inspectY = 0f;

        [Header("속도")]
        [SerializeField, Min(0.05f)] float lowerDuration = 0.9f;
        [SerializeField, Min(0.05f)] float raiseDuration = 0.6f;
        [SerializeField] AnimationCurve ease = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

        [Header("흔들림")]
        [Tooltip("착지 후 남는 흔들림 각도(도). 0이면 끔")]
        [SerializeField] float swayAngle = 3.5f;
        [SerializeField, Min(0.1f)] float swayDamping = 1.9f;
        [SerializeField, Min(0.1f)] float swayFrequency = 8.5f;
        [SerializeField, Min(0f)]   float swayDuration = 2.5f;

        Coroutine _running;

        /// <summary>내려오거나 올라가는 중. 그 동안은 판정 입력을 막는 게 좋다.</summary>
        public bool IsMoving => _running != null;

        void Awake() => Place(hiddenY);

        /// <summary>새 그림을 사슬로 내린다. 도착하면 onArrived가 불린다.</summary>
        public void Present(Sprite sprite, Action onArrived = null)
        {
            if (paintingRenderer != null) paintingRenderer.sprite = sprite;
            Run(MoveRoutine(hiddenY, inspectY, lowerDuration, sway: true, onDone: onArrived));
        }

        /// <summary>판정 끝난 그림을 걷어 올린다.</summary>
        public void Retract(Action onDone = null)
        {
            Run(MoveRoutine(inspectY, hiddenY, raiseDuration, sway: false, onDone: onDone));
        }

        void Run(IEnumerator routine)
        {
            if (_running != null) StopCoroutine(_running);
            _running = StartCoroutine(routine);
        }

        IEnumerator MoveRoutine(float fromY, float toY, float duration, bool sway, Action onDone)
        {
            Place(fromY);

            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                Place(Mathf.LerpUnclamped(fromY, toY, ease.Evaluate(Mathf.Clamp01(t / duration))));
                yield return null;
            }
            Place(toY);

            if (sway) yield return Sway();

            _running = null;
            onDone?.Invoke();
        }

        IEnumerator Sway()
        {
            if (painting == null || swayAngle <= 0f || swayDuration <= 0f) yield break;

            for (float t = 0f; t < swayDuration; t += Time.deltaTime)
            {
                float a = swayAngle * Mathf.Exp(-swayDamping * t) * Mathf.Sin(swayFrequency * t);
                painting.localRotation = Quaternion.Euler(0f, 0f, a);
                yield return null;
            }
            painting.localRotation = Quaternion.identity;
        }

        /// 그림과 사슬을 같은 y에 맞춘다. 사슬은 이 한 줄로 길이·UV가 전부 따라온다.
        void Place(float y)
        {
            if (painting != null)
            {
                var p = painting.position;
                painting.position = new Vector3(p.x, y, p.z);
            }
            if (chain != null) chain.SetLoad(y);
        }
    }
}
