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

        int _daysCompleted;
        int _totalCorrect;
        int _totalWrong;
        int _timeoutCount;

        public SessionState State { get; private set; } = SessionState.Ready;
        public int Lives { get; private set; } = StartingLives;
        public float TimeRemaining { get; private set; }

        /// <summary>
        /// 디버그용. 켜면 목숨이 줄지 않는다 — <see cref="LifeLost"/>는 그대로 발생하므로
        /// 연출은 확인할 수 있고 해고만 안 된다. 밸런싱 중 Day 7까지 훑을 때 쓴다.
        /// </summary>
        public bool InfiniteLives { get; set; }

        public DayConfig CurrentDay => _dayIndex >= 0 && _dayIndex < _days.Count ? _days[_dayIndex] : null;
        public Painting CurrentPainting => _queueIndex < _queue.Count ? _queue[_queueIndex] : null;
        public int RemainingQuota => Math.Max(0, _queue.Count - _queueIndex);

        /// <summary>이번 Day에 지금까지 검수를 끝낸 장수. 진행 바에 쓴다.</summary>
        public int InspectedThisDay => _queueIndex;

        /// <summary>이번 Day의 총 할당량. <see cref="DayConfig.quota"/>와 같지만 생성 결과 기준이라 더 안전하다.</summary>
        public int DayQuota => _queue.Count;

        /// <summary>판정 입력을 받아도 되는 상태인지. 버튼 활성/비활성에 그대로 쓸 수 있다.</summary>
        public bool CanJudge => State == SessionState.Inspecting && CurrentPainting != null;

        /// <summary>인수인계서에 쌓인 감별 특성. 획득 순서를 유지한다(최근 획득순 정렬용).</summary>
        public IReadOnlyList<TellData> KnownTells => _knownTells;

        /// <summary>런 전체 누적 성적. 엔딩 화면용.</summary>
        public RunStats Stats => new RunStats(
            _daysCompleted, _totalCorrect, _totalWrong, _timeoutCount, Lives, _knownTells.Count);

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

            BeginDay(_dayIndex + 1);
        }

        /// <summary>
        /// 디버그용 Day 점프. 해당 <see cref="DayConfig.dayNumber"/>를 가진 Day부터 시작한다.
        /// 목숨과 인수인계서는 그대로 유지된다 — 후반 난이도만 보고 싶을 때 쓴다.
        /// </summary>
        public void JumpToDay(int dayNumber)
        {
            int index = -1;
            for (int i = 0; i < _days.Count; i++)
            {
                if (_days[i] == null || _days[i].dayNumber != dayNumber) continue;
                index = i;
                break;
            }

            if (index < 0)
                throw new ArgumentOutOfRangeException(nameof(dayNumber), $"Day {dayNumber} 설정이 없다.");

            State = SessionState.Ready;
            BeginDay(index);
        }

        void BeginDay(int index)
        {
            _dayIndex = index;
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
            _timeoutCount++;
            LoseLife(LifeLossReason.Timeout);
            if (State == SessionState.GameOver) return;

            CompleteDay(timedOut: true);
        }

        /// <summary>현재 그림을 판정한다.</summary>
        public JudgementResult Judge(Verdict verdict)
        {
            if (!CanJudge)
                throw new InvalidOperationException($"검수 중이 아니다. 현재 상태: {State}");

            var painting = CurrentPainting;
            bool wasFake = !painting.IsGenuine;
            bool isCorrect = wasFake == (verdict == Verdict.Fake);

            // 가품을 가품이라고 맞혔을 때만 그 수법을 배운다.
            var learned = isCorrect && wasFake ? LearnTellsFrom(painting) : Array.Empty<TellData>();

            if (isCorrect) { _correctCount++; _totalCorrect++; }
            else { _wrongCount++; _totalWrong++; }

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

        /// <summary>
        /// 예외 없는 판정. 연출 중 버튼 연타나 Day 결산 화면에서의 늦은 입력을 그냥 무시한다.
        /// UI는 이쪽을 쓰는 편이 안전하다.
        /// </summary>
        public bool TryJudge(Verdict verdict, out JudgementResult result)
        {
            if (!CanJudge)
            {
                result = default;
                return false;
            }

            result = Judge(verdict);
            return true;
        }

        /// <summary>
        /// 디버그용. 남은 시간을 직접 바꾼다. 제한시간 만료 경로를 3분 기다리지 않고 확인할 때 쓴다.
        /// </summary>
        public void SetTimeRemaining(float seconds)
        {
            if (State != SessionState.Inspecting) return;
            TimeRemaining = Math.Max(0f, seconds);
        }

        /// <summary>
        /// 인수인계서에 특성을 직접 얹는다. 게임 로직은 쓰지 않고,
        /// 디버그 패널이 "항목 20개일 때 스크롤" 같은 UI 상황을 재현할 때 쓴다.
        /// </summary>
        /// <returns>새로 추가됐으면 true. 이미 알고 있었으면 false.</returns>
        public bool TeachTell(TellData tell)
        {
            if (tell == null || !_knownTellIds.Add(tell.Id)) return false;

            _knownTells.Add(tell);
            TellLearned?.Invoke(tell);
            return true;
        }

        IReadOnlyList<TellData> LearnTellsFrom(Painting painting)
        {
            var learned = new List<TellData>();

            foreach (var applied in painting.Tells)
            {
                if (applied.tell == null) continue;
                if (!_knownTellIds.Add(applied.tell.Id)) continue;  // 이미 알고 있으면 건너뛴다

                _knownTells.Add(applied.tell);
                _learnedThisDay.Add(applied.tell);
                learned.Add(applied.tell);
                TellLearned?.Invoke(applied.tell);
            }

            return learned;
        }

        void LoseLife(LifeLossReason reason)
        {
            if (!InfiniteLives) Lives--;

            LifeLost?.Invoke(Lives, reason);

            if (Lives <= 0) EndGame(cleared: false);
        }

        void CompleteDay(bool timedOut)
        {
            State = SessionState.DayCompleted;
            _daysCompleted++;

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
