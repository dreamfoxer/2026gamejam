using System.Collections.Generic;
using System.Linq;
using ArtInspector.Core;

namespace ArtInspector.CoreTests
{
    /// <summary>그림 생성 규칙 — 가품 수, 연속 제한, 강도 범위, 시드 재현.</summary>
    public static class GeneratorTests
    {
        public static void Register()
        {
            TestRunner.Add("할당량만큼 생성하고 가품 수가 비율과 맞는다", () =>
            {
                var day = Fixtures.Day(1, quota: 10, fakeRatio: 0.4f);
                var paintings = Fixtures.Generator().Generate(day);

                Assert.Equal(10, paintings.Count, "할당량만큼 나와야 한다");
                Assert.Equal(4, paintings.Count(p => !p.IsGenuine), "가품이 4장이어야 한다");
                Assert.Equal(day.FakeCount, paintings.Count(p => !p.IsGenuine), "FakeCount와 일치해야 한다");
            });

            TestRunner.Add("가품 비율이 0이어도 최소 1장은 가품이다", () =>
            {
                // 확률로 뽑으면 가품이 한 장도 없는 Day가 나온다. 그걸 막는 규칙.
                var paintings = Fixtures.Generator().Generate(Fixtures.Day(1, quota: 8, fakeRatio: 0f));

                Assert.Equal(1, paintings.Count(p => !p.IsGenuine), "가품이 정확히 1장이어야 한다");
            });

            TestRunner.Add("기획 수치표 어느 Day에서도 진품이 4장 이상 연속되지 않는다", () =>
            {
                // 이전 구현은 가품을 먼저 소진해서 Day 후반이 진품만 남았다. 그 회귀 방지.
                var table = new[]
                {
                    Fixtures.Day(1, quota: 4, fakeRatio: 0.50f),
                    Fixtures.Day(2, quota: 5, fakeRatio: 0.50f),
                    Fixtures.Day(3, quota: 6, fakeRatio: 0.45f),
                    Fixtures.Day(4, quota: 8, fakeRatio: 0.45f),
                    Fixtures.Day(5, quota: 10, fakeRatio: 0.40f),
                    Fixtures.Day(6, quota: 12, fakeRatio: 0.40f),
                    Fixtures.Day(7, quota: 15, fakeRatio: 0.35f),
                };

                for (int seed = 0; seed < 200; seed++)
                {
                    var generator = Fixtures.Generator(seed: seed);

                    foreach (var day in table)
                    {
                        int run = 0;
                        foreach (var painting in generator.Generate(day))
                        {
                            run = painting.IsGenuine ? run + 1 : 0;
                            Assert.True(run <= 3, $"Day {day.dayNumber}(시드 {seed})에서 진품이 {run}장 연속");
                        }
                    }
                }
            });

            TestRunner.Add("진품이 아주 많은 설정이면 연속 진품을 고르게 나눈다", () =>
            {
                // 가품 1장 + 진품 11장. 3장 제한은 물리적으로 못 지키므로 균등 분배가 최선이다.
                var day = Fixtures.Day(1, quota: 12, fakeRatio: 0f);
                var paintings = Fixtures.Generator().Generate(day);

                int run = 0, longest = 0;
                foreach (var painting in paintings)
                {
                    run = painting.IsGenuine ? run + 1 : 0;
                    longest = System.Math.Max(longest, run);
                }

                Assert.Equal(6, longest, "진품 11장을 칸 2개에 나눈 6장이 최선이다");
            });

            TestRunner.Add("가품의 특성 개수와 강도가 Day 설정 범위 안에 있다", () =>
            {
                var day = Fixtures.Day(1, quota: 20, fakeRatio: 1f, tellMin: 2, tellMax: 3,
                    strengthMin: 0.3f, strengthMax: 0.4f);
                var paintings = Fixtures.Generator().Generate(day);

                foreach (var painting in paintings.Where(p => !p.IsGenuine))
                {
                    Assert.True(painting.Tells.Count >= 2 && painting.Tells.Count <= 3,
                        $"특성 개수가 범위 밖이다: {painting.Tells.Count}");

                    foreach (var applied in painting.Tells)
                        Assert.InRange(applied.strength, 0.3f, 0.4f, "강도가 범위 밖이다");
                }
            });

            TestRunner.Add("특성 개수가 풀보다 커도 중복 없이 풀 크기로 잘린다", () =>
            {
                var pool = Fixtures.TellPool(2);
                var day = Fixtures.Day(1, quota: 6, fakeRatio: 1f, tellMin: 5, tellMax: 5);
                var paintings = Fixtures.Generator(pool).Generate(day);

                foreach (var painting in paintings.Where(p => !p.IsGenuine))
                {
                    Assert.Equal(2, painting.Tells.Count, "풀 크기까지만 얹혀야 한다");
                    Assert.Equal(2, painting.Tells.Select(t => t.tell.Id).Distinct().Count(),
                        "같은 특성이 한 그림에 두 번 얹히면 안 된다");
                }
            });

            TestRunner.Add("같은 조합의 가품이 연달아 나오지 않는다", () =>
            {
                var day = Fixtures.Day(1, quota: 20, fakeRatio: 1f, tellMin: 2, tellMax: 2);
                var fakes = Fixtures.Generator(Fixtures.TellPool(5)).Generate(day)
                    .Where(p => !p.IsGenuine)
                    .ToList();

                for (int i = 1; i < fakes.Count; i++)
                    Assert.True(fakes[i].CombinationKey != fakes[i - 1].CombinationKey,
                        $"{i}번째 가품이 직전과 같은 조합이다");
            });

            TestRunner.Add("시드를 고정하면 같은 결과가 재현된다", () =>
            {
                var day = Fixtures.Day(1, quota: 12, fakeRatio: 0.5f);
                var tells = Fixtures.TellPool();
                var bases = Fixtures.BasePool();

                var first = new PaintingGenerator(bases, tells, 777).Generate(day);
                var second = new PaintingGenerator(bases, tells, 777).Generate(day);
                var other = new PaintingGenerator(bases, tells, 778).Generate(day);

                Assert.Equal(
                    string.Join(",", first.Select(p => p.CombinationKey)),
                    string.Join(",", second.Select(p => p.CombinationKey)),
                    "같은 시드는 같은 순서를 만들어야 한다");

                Assert.True(
                    string.Join(",", first.Select(p => p.CombinationKey)) !=
                    string.Join(",", other.Select(p => p.CombinationKey)),
                    "다른 시드는 다른 순서를 만들어야 한다");
            });

            TestRunner.Add("디버그 옵션: 전부 가품 / 강도 고정", () =>
            {
                var generator = Fixtures.Generator();
                generator.ForceAllFake = true;
                generator.StrengthOverride = 0.25f;

                var paintings = generator.Generate(Fixtures.Day(1, quota: 6, fakeRatio: 0.5f,
                    strengthMin: 0.9f, strengthMax: 1f));

                Assert.Equal(6, paintings.Count(p => !p.IsGenuine), "전부 가품이어야 한다");
                foreach (var applied in paintings.SelectMany(p => p.Tells))
                    Assert.Equal(0.25f, applied.strength, "강도가 고정값이어야 한다");
            });

            TestRunner.Add("데이터가 비면 생성기 생성 단계에서 막힌다", () =>
            {
                Assert.Throws<System.ArgumentException>(
                    () => new PaintingGenerator(new List<Data.BaseArtworkData>(), Fixtures.TellPool()),
                    "베이스 원화가 없으면 거부해야 한다");

                Assert.Throws<System.ArgumentException>(
                    () => new PaintingGenerator(Fixtures.BasePool(), new List<Data.TellData>()),
                    "특성이 없으면 거부해야 한다");
            });

            TestRunner.Add("기획 수치표의 Day별 가품 수가 고정값과 일치한다", () =>
            {
                // Database/schema.sql 의 day_balance 뷰가 같은 값을 계산한다.
                // 반올림 규칙(정확히 .5면 짝수로)이 바뀌면 여기서 먼저 걸린다.
                var table = new[]
                {
                    (day: Fixtures.Day(1, quota: 4, fakeRatio: 0.50f), fakes: 2),
                    (day: Fixtures.Day(2, quota: 5, fakeRatio: 0.50f), fakes: 2),
                    (day: Fixtures.Day(3, quota: 6, fakeRatio: 0.45f), fakes: 3),
                    (day: Fixtures.Day(4, quota: 8, fakeRatio: 0.45f), fakes: 4),
                    (day: Fixtures.Day(5, quota: 10, fakeRatio: 0.40f), fakes: 4),
                    (day: Fixtures.Day(6, quota: 12, fakeRatio: 0.40f), fakes: 5),
                    (day: Fixtures.Day(7, quota: 15, fakeRatio: 0.35f), fakes: 5),
                };

                foreach (var (day, fakes) in table)
                    Assert.Equal(fakes, day.FakeCount, $"Day {day.dayNumber}의 가품 수");
            });

            TestRunner.Add("기획 수치표 7 Day가 장당 허용 시간을 단조 감소시킨다", () =>
            {
                // 난이도 곡선의 단일 지표. 뒤 Day가 더 촉박해야 곡선이 성립한다.
                var table = new[]
                {
                    Fixtures.Day(1, quota: 4), Fixtures.Day(2, quota: 5), Fixtures.Day(3, quota: 6),
                    Fixtures.Day(4, quota: 8), Fixtures.Day(5, quota: 10), Fixtures.Day(6, quota: 12),
                    Fixtures.Day(7, quota: 15),
                };

                for (int i = 1; i < table.Length; i++)
                    Assert.True(table[i].SecondsPerPainting < table[i - 1].SecondsPerPainting,
                        $"Day {table[i].dayNumber}이 앞 Day보다 여유롭다");
            });
        }
    }
}
