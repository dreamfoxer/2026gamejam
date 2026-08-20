using System;
using System.Collections.Generic;
using System.Linq;
using ArtInspector.Data;

namespace ArtInspector.Core
{
    /// <summary>
    /// 게임 한 판(런) 전체의 상태 기계. MonoBehaviour가 아니라서 UI 없이도 돌고 테스트가 쉽다.
    ///
    /// UI는 이벤트만 구독하고, 입력은 Judge/Tick만 호출한다.
    /// 이 클래스는 Unity API에 의존하지 않는다 — 프로그래머 B가 붙기 전에 콘솔로 먼저 검증할 것.
    /// </summary>
    public class InspectionSession
    {
        public const int StartingLives = 3;

        readonly IReadOnlyList<DayConfig> _days;
        readonly PaintingGenerator _generator;
        readonly HashSet<string> _knownTellIds = new HashSet<string>();
        readonly List<TellData> _knownTells = new List<TellData>();

        List<Painting> _queue = new List<Painting>();
        int _queueIndex;
        int _dayIndex = -1;
        int _correctCount;
        int _wrongCount;
        readonly List<TellData> _learnedThisDay = new List<TellData>();

        public SessionState State { get; private set; } = SessionState.Ready;
        public int Lives { get; private set; } = StartingLives;
        public float TimeRemaining { get; private set; }

        public DayConfig CurrentDay => _dayIndex >= 0 && _dayIndex < _days.Count ? _days[_dayIndex] : null;
        public Painting CurrentPainting => _queueIndex < _queue.Count ? _queue[_queueIndex] : null;
        public int RemainingQuota => Math.Max(0, _queue.Count - _queueIndex);

        /// <summary>인수인계서에 쌓인 감별 특성. 획득 순서를 유지한다(최근 획득순 정렬용).</summary>
        public IReadOnlyList<TellData> KnownTells => _knownTells;

        public event Action<Painting> PaintingPresented;
        public event Action<JudgementResult> Judged;
        public event Action<int, LifeLossReason> LifeLost;
        public event Action<TellData> TellLearned;
        public event Action<DayResult> DayCompleted;

        /// <summary>인자가 true면 7 Day 클리어, false면 해고.</summary>
        public event Action<bool> GameOver;

        public InspectionSession(IReadOnlyList<DayConfig> days, PaintingGenerator generator)
        {
            if (days == null || days.Count == 0)
                throw new ArgumentException("DayConfig가 최소 1개 필요하다.", nameof(days));

            _days = days;
            _generator = generator ?? throw new ArgumentNullException(nameof(generator));
        }

        /// <summary>다음 Day를 시작한다. 남은 Day가 없으면 클리어 처리.</summary>
        public void StartNextDay()
        {
            if (State == SessionState.GameOver) return;

            _dayIndex++;
            if (_dayIndex >= _days.Count)
            {
                EndGame(cleared: true);
                return;
            }

            var config = _days[_dayIndex];
            _queue = _generator.Generate(config);
            _queueIndex = 0;
            _correctCount = 0;
            _wrongCount = 0;
            _learnedThisDay.Clear();
            TimeRemaining = config.timeLimitSeconds;
            State = SessionState.Inspecting;

            PaintingPresented?.Invoke(CurrentPainting);
        }

        /// <summary>매 프레임 호출. 제한시간이 0이 되면 목숨 1을 잃고 Day가 끝난다.</summary>
        public void Tick(float deltaTime)
        {
            if (State != SessionState.Inspecting) return;

            TimeRemaining -= deltaTime;
            if (TimeRemaining > 0f) return;

            TimeRemaining = 0f;
            LoseLife(LifeLossReason.Timeout);
            if (State == SessionState.GameOver) return;

            CompleteDay(timedOut: true);
        }

        /// <summary>현재 그림을 판정한다.</summary>
        public JudgementResult Judge(Verdict verdict)
        {
            if (State != SessionState.Inspecting)
                throw new InvalidOperationException($"검수 중이 아니다. 현재 상태: {State}");

            var painting = CurrentPainting;
            bool wasFake = !painting.IsGenuine;
            bool isCorrect = wasFake == (verdict == Verdict.Fake);

            // 가품을 가품이라고 맞혔을 때만 그 수법을 배운다.
            var learned = isCorrect && wasFake ? LearnTellsFrom(painting) : Array.Empty<TellData>();

            if (isCorrect) _correctCount++;
            else _wrongCount++;

            var result = new JudgementResult(isCorrect, wasFake, learned);
            Judged?.Invoke(result);

            if (!isCorrect)
            {
                LoseLife(LifeLossReason.Misjudge);
                if (State == SessionState.GameOver) return result;
            }

            _queueIndex++;
            if (RemainingQuota == 0) CompleteDay(timedOut: false);
            else PaintingPresented?.Invoke(CurrentPainting);

            return result;
        }

        IReadOnlyList<TellData> LearnTellsFrom(Painting painting)
        {
            var learned = new List<TellData>();

            foreach (var applied in painting.Tells)
            {
                if (!_knownTellIds.Add(applied.tell.id)) continue;  // 이미 알고 있으면 건너뛴다

                _knownTells.Add(applied.tell);
                _learnedThisDay.Add(applied.tell);
                learned.Add(applied.tell);
                TellLearned?.Invoke(applied.tell);
            }

            return learned;
        }

        void LoseLife(LifeLossReason reason)
        {
            Lives--;
            LifeLost?.Invoke(Lives, reason);

            if (Lives <= 0) EndGame(cleared: false);
        }

        void CompleteDay(bool timedOut)
        {
            State = SessionState.DayCompleted;

            DayCompleted?.Invoke(new DayResult(
                CurrentDay.dayNumber,
                _correctCount,
                _wrongCount,
                Lives,
                timedOut,
                _learnedThisDay.ToList()));
        }

        void EndGame(bool cleared)
        {
            State = SessionState.GameOver;
            GameOver?.Invoke(cleared);
        }
    }
}
