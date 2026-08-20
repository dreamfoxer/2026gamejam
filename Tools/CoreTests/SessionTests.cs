using System.Collections.Generic;
using System.Linq;
using ArtInspector.Core;
using ArtInspector.Data;

namespace ArtInspector.CoreTests
{
    /// <summary>
    /// 작업 흐름 문서의 "특히 확인할 것" 표를 그대로 테스트로 옮긴 것.
    /// 규칙이 바뀌면 문서와 이 파일을 같이 고칠 것.
    /// </summary>
    public static class SessionTests
    {
        public static void Register()
        {
            TestRunner.Add("진품을 진품이라 판정하면 정답이고 목숨이 그대로다", () =>
            {
                var session = Fixtures.Session();
                session.StartNextDay();

                // 진품이 나올 때까지 맞히며 넘긴다.
                while (!session.CurrentPainting.IsGenuine) session.JudgeCorrectly();

                var result = session.Judge(Verdict.Genuine);

                Assert.True(result.IsCorrect, "진품 판정이 정답이어야 한다");
                Assert.False(result.WasFake, "진품이었어야 한다");
                Assert.Equal(InspectionSession.StartingLives, session.Lives, "목숨이 줄면 안 된다");
            });

            TestRunner.Add("오판 3회면 해고된다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10) });
                bool? gameOverCleared = null;
                int gameOverCount = 0;
                var reasons = new List<LifeLossReason>();

                session.LifeLost += (_, reason) => reasons.Add(reason);
                session.GameOver += cleared => { gameOverCleared = cleared; gameOverCount++; };
                session.StartNextDay();

                for (int i = 0; i < 3; i++) session.JudgeWrongly();

                Assert.Equal(0, session.Lives, "목숨이 0이어야 한다");
                Assert.Equal(SessionState.GameOver, session.State, "게임오버 상태여야 한다");
                Assert.Equal(1, gameOverCount, "GameOver는 한 번만 발생해야 한다");
                Assert.Equal(false, gameOverCleared, "클리어가 아니라 해고여야 한다");
                Assert.True(reasons.All(r => r == LifeLossReason.Misjudge), "사유가 전부 오판이어야 한다");
            });

            TestRunner.Add("진품을 가품이라 오판해도 목숨이 깎인다 (양방향)", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10) });
                session.StartNextDay();

                while (!session.CurrentPainting.IsGenuine) session.JudgeCorrectly();
                var result = session.Judge(Verdict.Fake);

                Assert.False(result.IsCorrect, "오답이어야 한다");
                Assert.Equal(InspectionSession.StartingLives - 1, session.Lives, "목숨이 1 줄어야 한다");
            });

            TestRunner.Add("마지막 장을 오판해 목숨이 0이 되면 DayCompleted 없이 GameOver만 발생한다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 3) });
                bool dayCompleted = false;
                bool gameOver = false;

                session.DayCompleted += _ => dayCompleted = true;
                session.GameOver += _ => gameOver = true;
                session.StartNextDay();

                for (int i = 0; i < 3; i++) session.JudgeWrongly();

                Assert.True(gameOver, "GameOver가 발생해야 한다");
                Assert.False(dayCompleted, "DayCompleted는 발생하면 안 된다");
            });

            TestRunner.Add("제한시간이 끝나면 목숨 1을 잃고 Day가 시간 초과로 끝난다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10, timeLimit: 5f) });
                LifeLossReason? reason = null;
                DayResult? dayResult = null;

                session.LifeLost += (_, r) => reason = r;
                session.DayCompleted += r => dayResult = r;
                session.StartNextDay();

                session.Tick(4f);
                Assert.Equal(SessionState.Inspecting, session.State, "아직 시간이 남았다");

                session.Tick(2f);

                Assert.Equal(LifeLossReason.Timeout, reason.Value, "사유가 시간 초과여야 한다");
                Assert.Equal(InspectionSession.StartingLives - 1, session.Lives, "목숨이 1 줄어야 한다");
                Assert.True(dayResult.HasValue, "Day 결산이 나와야 한다");
                Assert.True(dayResult.Value.TimedOut, "TimedOut이 true여야 한다");
                Assert.Equal(0f, session.TimeRemaining, "남은 시간은 0으로 고정되어야 한다");
            });

            TestRunner.Add("시간 초과로 목숨이 0이 되면 DayCompleted 없이 GameOver만 발생한다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10, timeLimit: 5f) });
                bool dayCompleted = false;
                bool? cleared = null;

                session.DayCompleted += _ => dayCompleted = true;
                session.GameOver += c => cleared = c;
                session.StartNextDay();

                session.JudgeWrongly();
                session.JudgeWrongly();
                Assert.Equal(1, session.Lives, "목숨 1이 남아 있어야 한다");

                session.Tick(6f);

                Assert.Equal(false, cleared.Value, "해고여야 한다");
                Assert.False(dayCompleted, "DayCompleted는 발생하면 안 된다");
            });

            TestRunner.Add("Day가 끝난 뒤에는 타이머가 더 이상 흐르지 않는다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 2, timeLimit: 60f) });
                session.StartNextDay();
                session.PlayDayPerfectly();

                float remaining = session.TimeRemaining;
                session.Tick(10f);

                Assert.Equal(remaining, session.TimeRemaining, "결산 화면에서 시간이 줄면 안 된다");
            });

            TestRunner.Add("가품을 맞히면 그 특성을 배우고, 같은 특성은 다시 배우지 않는다", () =>
            {
                var pool = Fixtures.TellPool(3);
                var session = Fixtures.Session(
                    new List<DayConfig> { Fixtures.Day(1, quota: 12, fakeRatio: 1f, tellMin: 1, tellMax: 3) },
                    pool);

                var learnedEvents = new List<TellData>();
                session.TellLearned += t => learnedEvents.Add(t);
                session.StartNextDay();
                session.PlayDayPerfectly();

                Assert.Equal(3, session.KnownTells.Count, "풀에 있는 특성 3개를 전부 배워야 한다");
                Assert.Equal(session.KnownTells.Count, learnedEvents.Count, "TellLearned가 중복 발생하면 안 된다");
                Assert.Equal(
                    session.KnownTells.Count,
                    session.KnownTells.Select(t => t.Id).Distinct().Count(),
                    "인수인계서에 같은 특성이 두 번 실리면 안 된다");
            });

            TestRunner.Add("가품을 진품이라 오판하면 그 수법을 배우지 못한다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10, fakeRatio: 1f) });
                session.StartNextDay();

                var result = session.Judge(Verdict.Genuine);

                Assert.False(result.IsCorrect, "오답이어야 한다");
                Assert.Equal(0, result.LearnedTells.Count, "놓친 수법은 배울 수 없다");
                Assert.Equal(0, session.KnownTells.Count, "인수인계서가 비어 있어야 한다");
            });

            TestRunner.Add("id를 비워둔 특성 에셋도 서로 다른 특성으로 쌓인다", () =>
            {
                // id가 빈 문자열이면 전부 같은 특성으로 취급돼 인수인계서가 1개에서 멈추던 사고 방지.
                var pool = new List<TellData>
                {
                    Fixtures.TellWithoutId("Tell_A"),
                    Fixtures.TellWithoutId("Tell_B"),
                    Fixtures.TellWithoutId("Tell_C"),
                };

                var session = Fixtures.Session(
                    new List<DayConfig> { Fixtures.Day(1, quota: 12, fakeRatio: 1f, tellMin: 1, tellMax: 3) },
                    pool);

                session.StartNextDay();
                session.PlayDayPerfectly();

                Assert.Equal(3, session.KnownTells.Count, "3종이 따로 쌓여야 한다");
            });

            TestRunner.Add("DayResult의 신규 특성은 그 Day에 배운 것만 담는다", () =>
            {
                var days = new List<DayConfig>
                {
                    Fixtures.Day(1, quota: 12, fakeRatio: 1f, tellMin: 1, tellMax: 3),
                    Fixtures.Day(2, quota: 12, fakeRatio: 1f, tellMin: 1, tellMax: 3),
                };
                var session = Fixtures.Session(days, Fixtures.TellPool(3));
                var results = new List<DayResult>();
                session.DayCompleted += r => results.Add(r);

                session.StartNextDay();
                session.PlayDayPerfectly();
                session.StartNextDay();
                session.PlayDayPerfectly();

                Assert.Equal(2, results.Count, "Day 결산이 두 번 나와야 한다");
                Assert.Equal(3, results[0].NewlyLearnedTells.Count, "Day 1에 3종을 배웠어야 한다");
                Assert.Equal(0, results[1].NewlyLearnedTells.Count, "Day 2에는 새로 배울 게 없어야 한다");
            });

            TestRunner.Add("7 Day를 완주하면 클리어로 끝난다", () =>
            {
                var days = Enumerable.Range(1, 7).Select(i => Fixtures.Day(i, quota: 4)).ToList();
                var session = Fixtures.Session(days);
                bool? cleared = null;
                session.GameOver += c => cleared = c;

                session.StartNextDay();
                for (int i = 0; i < 7; i++)
                {
                    session.PlayDayPerfectly();
                    session.StartNextDay();
                }

                Assert.Equal(true, cleared.Value, "클리어여야 한다");
                Assert.Equal(7, session.Stats.DaysCompleted, "7일을 끝냈어야 한다");
                Assert.Equal(28, session.Stats.TotalCorrect, "4장 × 7일을 전부 맞혔어야 한다");
                Assert.Equal(0, session.Stats.TotalWrong, "오답이 없어야 한다");
                Assert.Equal(InspectionSession.StartingLives, session.Stats.RemainingLives, "목숨이 그대로여야 한다");
            });

            TestRunner.Add("해고된 뒤에는 Day를 더 시작할 수 없다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10) });
                session.StartNextDay();
                for (int i = 0; i < 3; i++) session.JudgeWrongly();

                session.StartNextDay();

                Assert.Equal(SessionState.GameOver, session.State, "게임오버 상태가 유지되어야 한다");
            });

            TestRunner.Add("검수 중이 아니면 Judge는 예외, TryJudge는 무시한다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 2) });
                session.StartNextDay();
                session.PlayDayPerfectly();

                Assert.Equal(SessionState.DayCompleted, session.State, "Day가 끝나 있어야 한다");
                Assert.Throws<System.InvalidOperationException>(
                    () => session.Judge(Verdict.Fake), "결산 중 Judge는 예외여야 한다");
                Assert.False(session.TryJudge(Verdict.Fake, out _), "TryJudge는 조용히 false여야 한다");
                Assert.False(session.CanJudge, "CanJudge가 false여야 한다");
            });

            TestRunner.Add("목숨 무한이면 오판을 반복해도 해고되지 않는다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 10) });
                session.InfiniteLives = true;
                int lifeLostEvents = 0;
                session.LifeLost += (_, __) => lifeLostEvents++;
                session.StartNextDay();

                for (int i = 0; i < 5; i++) session.JudgeWrongly();

                Assert.Equal(InspectionSession.StartingLives, session.Lives, "목숨이 줄면 안 된다");
                Assert.Equal(5, lifeLostEvents, "연출 확인용으로 이벤트는 그대로 발생해야 한다");
                Assert.Equal(SessionState.Inspecting, session.State, "계속 검수 중이어야 한다");
            });

            TestRunner.Add("Day 점프는 해당 Day 설정으로 시작하고 없는 Day는 거부한다", () =>
            {
                var days = Enumerable.Range(1, 7).Select(i => Fixtures.Day(i, quota: i + 3)).ToList();
                var session = Fixtures.Session(days);

                session.JumpToDay(7);

                Assert.Equal(7, session.CurrentDay.dayNumber, "Day 7로 가야 한다");
                Assert.Equal(10, session.DayQuota, "Day 7의 할당량으로 생성되어야 한다");
                Assert.Equal(SessionState.Inspecting, session.State, "바로 검수가 시작되어야 한다");
                Assert.Throws<System.ArgumentOutOfRangeException>(
                    () => session.JumpToDay(99), "없는 Day는 거부해야 한다");
            });

            TestRunner.Add("진행 카운터가 남은 장수와 맞아떨어진다", () =>
            {
                var session = Fixtures.Session(new List<DayConfig> { Fixtures.Day(1, quota: 5) });
                session.StartNextDay();

                Assert.Equal(5, session.DayQuota, "할당량이 5장이어야 한다");
                Assert.Equal(5, session.RemainingQuota, "시작 시 5장이 남아 있어야 한다");

                session.JudgeCorrectly();

                Assert.Equal(1, session.InspectedThisDay, "1장 검수했어야 한다");
                Assert.Equal(4, session.RemainingQuota, "4장이 남아야 한다");
            });
        }
    }
}
