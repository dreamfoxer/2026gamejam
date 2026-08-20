using System.Collections.Generic;
using ArtInspector.Data;

namespace ArtInspector.Core
{
    /// <summary>플레이어의 판정.</summary>
    public enum Verdict
    {
        Genuine,
        Fake
    }

    /// <summary>목숨이 깎인 이유. UI가 연출을 구분하는 데 쓴다.</summary>
    public enum LifeLossReason
    {
        /// <summary>진품/가품을 잘못 판정했다.</summary>
        Misjudge,

        /// <summary>제한시간 안에 할당량을 못 채웠다.</summary>
        Timeout
    }

    /// <summary>검수 세션의 현재 상태.</summary>
    public enum SessionState
    {
        Ready,
        Inspecting,
        DayCompleted,
        GameOver
    }

    /// <summary>Day 하나가 끝났을 때 결산 화면에 넘길 결과.</summary>
    public readonly struct DayResult
    {
        public int DayNumber { get; }
        public int CorrectCount { get; }
        public int WrongCount { get; }
        public int RemainingLives { get; }

        /// <summary>제한시간 초과로 Day가 끝났는지. true면 할당량 미달 화면을 띄운다.</summary>
        public bool TimedOut { get; }

        /// <summary>이번 Day에 새로 알아낸 감별 특성. 결산에서 카드로 보여준다.</summary>
        public IReadOnlyList<TellData> NewlyLearnedTells { get; }

        public DayResult(
            int dayNumber,
            int correctCount,
            int wrongCount,
            int remainingLives,
            bool timedOut,
            IReadOnlyList<TellData> newlyLearnedTells)
        {
            DayNumber = dayNumber;
            CorrectCount = correctCount;
            WrongCount = wrongCount;
            RemainingLives = remainingLives;
            TimedOut = timedOut;
            NewlyLearnedTells = newlyLearnedTells;
        }
    }

    /// <summary>
    /// 런 전체 누적 성적. 엔딩 화면이 "당신은 며칠을 버텼고 몇 장을 봤는가"를 보여줄 때 쓴다.
    /// Day 결산(<see cref="DayResult"/>)과 달리 Day 경계에서 리셋되지 않는다.
    /// </summary>
    public readonly struct RunStats
    {
        /// <summary>마지막으로 끝까지 검수한 Day 번호. 아직 하루도 못 끝냈으면 0.</summary>
        public int DaysCompleted { get; }

        public int TotalCorrect { get; }
        public int TotalWrong { get; }

        /// <summary>제한시간 초과로 끝난 Day 수. 오판과 구분해서 결산에 보여준다.</summary>
        public int TimeoutCount { get; }

        public int RemainingLives { get; }

        /// <summary>인수인계서에 최종적으로 남은 감별 특성 수.</summary>
        public int LearnedTellCount { get; }

        public RunStats(
            int daysCompleted,
            int totalCorrect,
            int totalWrong,
            int timeoutCount,
            int remainingLives,
            int learnedTellCount)
        {
            DaysCompleted = daysCompleted;
            TotalCorrect = totalCorrect;
            TotalWrong = totalWrong;
            TimeoutCount = timeoutCount;
            RemainingLives = remainingLives;
            LearnedTellCount = learnedTellCount;
        }
    }

    /// <summary>한 장에 대한 판정 결과.</summary>
    public readonly struct JudgementResult
    {
        public bool IsCorrect { get; }
        public bool WasFake { get; }

        /// <summary>이 판정으로 새로 알아낸 특성. 가품을 맞혔을 때만 채워진다.</summary>
        public IReadOnlyList<TellData> LearnedTells { get; }

        public JudgementResult(bool isCorrect, bool wasFake, IReadOnlyList<TellData> learnedTells)
        {
            IsCorrect = isCorrect;
            WasFake = wasFake;
            LearnedTells = learnedTells;
        }
    }
}
