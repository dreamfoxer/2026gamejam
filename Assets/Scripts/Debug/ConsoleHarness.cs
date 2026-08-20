using System.Collections.Generic;
using System.Linq;
using ArtInspector.Core;
using ArtInspector.Data;
using UnityEngine;

namespace ArtInspector.DebugTools
{
    /// <summary>
    /// UI 없이 코어만 돌려보는 하네스. 빈 GameObject에 붙이고 에셋만 채우면 된다.
    /// 프로그래머 B의 UI가 붙기 전까지 이걸로 검증한다.
    ///
    /// 조작: G = 진품 판정, F = 가품 판정, N = 다음 Day
    /// </summary>
    public class ConsoleHarness : MonoBehaviour
    {
        [Header("데이터")]
        [SerializeField] List<DayConfig> days = new List<DayConfig>();
        [SerializeField] List<BaseArtworkData> baseArtworks = new List<BaseArtworkData>();
        [SerializeField] List<TellData> tellPool = new List<TellData>();

        [Header("디버그")]
        [Tooltip("체크하면 같은 결과가 재현된다")]
        [SerializeField] bool useFixedSeed = true;
        [SerializeField] int seed = 12345;

        [Tooltip("체크하면 그림이 나올 때마다 정답을 콘솔에 찍는다")]
        [SerializeField] bool revealAnswers = true;

        InspectionSession _session;

        void Start()
        {
            var generator = new PaintingGenerator(
                baseArtworks,
                tellPool,
                useFixedSeed ? seed : (int?)null);

            _session = new InspectionSession(days, generator);

            _session.PaintingPresented += OnPaintingPresented;
            _session.Judged += OnJudged;
            _session.LifeLost += OnLifeLost;
            _session.TellLearned += t => Debug.Log($"  [인수인계서 추가] {t.displayName}");
            _session.DayCompleted += OnDayCompleted;
            _session.GameOver += OnGameOver;

            _session.StartNextDay();
        }

        void Update()
        {
            if (_session == null) return;

            _session.Tick(Time.deltaTime);

            if (_session.State == SessionState.Inspecting)
            {
                if (Input.GetKeyDown(KeyCode.G)) _session.Judge(Verdict.Genuine);
                else if (Input.GetKeyDown(KeyCode.F)) _session.Judge(Verdict.Fake);
            }
            else if (_session.State == SessionState.DayCompleted && Input.GetKeyDown(KeyCode.N))
            {
                _session.StartNextDay();
            }
        }

        void OnPaintingPresented(Painting p)
        {
            string answer = revealAnswers
                ? (p.IsGenuine
                    ? "  <정답: 진품>"
                    : $"  <정답: 가품 — {string.Join(", ", p.Tells.Select(t => $"{t.tell.displayName}({t.strength:F2})"))}>")
                : "";

            Debug.Log(
                $"[Day {_session.CurrentDay.dayNumber}] " +
                $"남은 {_session.RemainingQuota}장 / {_session.TimeRemaining:F0}초 / 목숨 {_session.Lives} " +
                $"— {p.BaseArtwork.title}{answer}");
        }

        void OnJudged(JudgementResult r)
            => Debug.Log(r.IsCorrect ? "  정답" : $"  <color=red>오답</color> (실제: {(r.WasFake ? "가품" : "진품")})");

        void OnLifeLost(int remaining, LifeLossReason reason)
        {
            string label = reason == LifeLossReason.Timeout ? "시간 초과" : "오판";
            Debug.LogWarning($"  목숨 감소 [{label}] — 남은 목숨 {remaining}");
        }

        void OnDayCompleted(DayResult r)
        {
            Debug.Log(
                $"=== Day {r.DayNumber} 종료 {(r.TimedOut ? "(할당량 미달)" : "")} — " +
                $"정답 {r.CorrectCount} / 오답 {r.WrongCount} / 목숨 {r.RemainingLives} / " +
                $"신규 특성 {r.NewlyLearnedTells.Count}개 === [N] 다음 Day");
        }

        void OnGameOver(bool cleared)
            => Debug.Log(cleared
                ? "=== 7 Day 완주 — 클리어 ==="
                : $"=== 해고 — 인수인계서에 {_session.KnownTells.Count}개를 남기고 떠났다 ===");
    }
}
