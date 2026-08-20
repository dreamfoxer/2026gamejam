using System.Linq;
using ArtInspector.Core;
using ArtInspector.Data;
using UnityEngine;

namespace ArtInspector.DebugTools
{
    /// <summary>
    /// UI 없이 코어만 돌려보는 하네스. <see cref="GameRunner"/>와 같은 GameObject에 붙인다.
    /// 프로그래머 B의 UI가 붙기 전까지 이걸로 검증하고, UI가 붙은 뒤에도 로그용으로 남겨둘 만하다.
    ///
    /// 조작: G = 진품 판정, F = 가품 판정, N = 다음 Day, R = 재시작
    /// </summary>
    [RequireComponent(typeof(GameRunner))]
    public class ConsoleHarness : MonoBehaviour
    {
        [Tooltip("체크하면 그림이 나올 때마다 정답을 콘솔에 찍는다")]
        [SerializeField] bool revealAnswers = true;

        [Tooltip("체크하면 키보드 G/F/N/R로 조작할 수 있다. UI가 붙은 뒤엔 꺼두는 편이 낫다")]
        [SerializeField] bool acceptKeyboardInput = true;

        GameRunner _runner;

        void Awake() => _runner = GetComponent<GameRunner>();

        void OnEnable()
        {
            _runner.PaintingPresented += OnPaintingPresented;
            _runner.Judged += OnJudged;
            _runner.LifeLost += OnLifeLost;
            _runner.TellLearned += OnTellLearned;
            _runner.DayCompleted += OnDayCompleted;
            _runner.GameOver += OnGameOver;
        }

        void OnDisable()
        {
            _runner.PaintingPresented -= OnPaintingPresented;
            _runner.Judged -= OnJudged;
            _runner.LifeLost -= OnLifeLost;
            _runner.TellLearned -= OnTellLearned;
            _runner.DayCompleted -= OnDayCompleted;
            _runner.GameOver -= OnGameOver;
        }

        void Update()
        {
            if (!acceptKeyboardInput) return;

            var session = _runner.Session;
            if (session == null) return;

            if (session.State == SessionState.Inspecting)
            {
                if (Input.GetKeyDown(KeyCode.G)) _runner.JudgeGenuine();
                else if (Input.GetKeyDown(KeyCode.F)) _runner.JudgeFake();
            }
            else if (session.State == SessionState.DayCompleted && Input.GetKeyDown(KeyCode.N))
            {
                _runner.NextDay();
            }
            else if (session.State == SessionState.GameOver && Input.GetKeyDown(KeyCode.R))
            {
                _runner.Restart();
            }
        }

        void OnPaintingPresented(Painting p)
        {
            var session = _runner.Session;

            string answer = revealAnswers
                ? (p.IsGenuine
                    ? "  <정답: 진품>"
                    : $"  <정답: 가품 — {string.Join(", ", p.Tells.Select(t => $"{t.tell.DisplayName}({t.strength:F2})"))}>")
                : "";

            Debug.Log(
                $"[Day {session.CurrentDay.dayNumber}] " +
                $"남은 {session.RemainingQuota}장 / {session.TimeRemaining:F0}초 / 목숨 {session.Lives} " +
                $"— {p.BaseArtwork.title}{answer}");
        }

        void OnJudged(JudgementResult r)
            => Debug.Log(r.IsCorrect ? "  정답" : $"  <color=red>오답</color> (실제: {(r.WasFake ? "가품" : "진품")})");

        void OnTellLearned(TellData t) => Debug.Log($"  [인수인계서 추가] {t.DisplayName}");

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
        {
            var s = _runner.Session.Stats;
            Debug.Log(cleared
                ? $"=== 7 Day 완주 — 클리어 (정답 {s.TotalCorrect} / 오답 {s.TotalWrong} / 특성 {s.LearnedTellCount}개) === [R] 재시작"
                : $"=== 해고 — {s.DaysCompleted}일차까지, 인수인계서에 {s.LearnedTellCount}개를 남기고 떠났다 === [R] 재시작");
        }
    }
}
