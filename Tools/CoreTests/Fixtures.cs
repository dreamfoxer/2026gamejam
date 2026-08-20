using System.Collections.Generic;
using System.Linq;
using ArtInspector.Core;
using ArtInspector.Data;
using UnityEngine;

namespace ArtInspector.CoreTests
{
    /// <summary>테스트용 데이터 조립기. 실제 에셋 대신 메모리에서 만든다.</summary>
    public static class Fixtures
    {
        public static TellData Tell(string id)
        {
            var tell = ScriptableObject.CreateInstance<TellData>();
            tell.name = id;
            tell.id = id;
            tell.displayName = id;
            return tell;
        }

        /// <summary>id를 비워둔 에셋. 기획이 인스펙터에서 id 칸을 안 채운 상황 재현용.</summary>
        public static TellData TellWithoutId(string assetName)
        {
            var tell = ScriptableObject.CreateInstance<TellData>();
            tell.name = assetName;
            return tell;
        }

        public static BaseArtworkData Base(string id)
        {
            var artwork = ScriptableObject.CreateInstance<BaseArtworkData>();
            artwork.name = id;
            artwork.id = id;
            artwork.title = id;
            return artwork;
        }

        public static DayConfig Day(
            int dayNumber,
            int quota = 4,
            float timeLimit = 180f,
            float fakeRatio = 0.5f,
            int tellMin = 1,
            int tellMax = 2,
            float strengthMin = 0.5f,
            float strengthMax = 1f)
        {
            var day = ScriptableObject.CreateInstance<DayConfig>();
            day.name = $"Day_{dayNumber}";
            day.dayNumber = dayNumber;
            day.quota = quota;
            day.timeLimitSeconds = timeLimit;
            day.fakeRatio = fakeRatio;
            day.tellCountRange = new Vector2Int(tellMin, tellMax);
            day.tellStrengthRange = new Vector2(strengthMin, strengthMax);
            return day;
        }

        public static List<TellData> TellPool(int count = 5)
            => Enumerable.Range(1, count).Select(i => Tell($"Tell_{i}")).ToList();

        public static List<BaseArtworkData> BasePool(int count = 2)
            => Enumerable.Range(1, count).Select(i => Base($"Base_{i}")).ToList();

        public static PaintingGenerator Generator(
            IReadOnlyList<TellData> tells = null,
            IReadOnlyList<BaseArtworkData> bases = null,
            int seed = 1234)
            => new PaintingGenerator(bases ?? BasePool(), tells ?? TellPool(), seed);

        public static InspectionSession Session(
            IReadOnlyList<DayConfig> days = null,
            IReadOnlyList<TellData> tells = null,
            int seed = 1234)
        {
            var pool = tells ?? TellPool();
            return new InspectionSession(
                days ?? new List<DayConfig> { Day(1) },
                Generator(pool, seed: seed));
        }

        /// <summary>현재 그림의 정답대로 판정한다.</summary>
        public static JudgementResult JudgeCorrectly(this InspectionSession session)
            => session.Judge(session.CurrentPainting.IsGenuine ? Verdict.Genuine : Verdict.Fake);

        /// <summary>현재 그림을 일부러 틀린다.</summary>
        public static JudgementResult JudgeWrongly(this InspectionSession session)
            => session.Judge(session.CurrentPainting.IsGenuine ? Verdict.Fake : Verdict.Genuine);

        /// <summary>이번 Day를 전부 맞히고 끝낸다.</summary>
        public static void PlayDayPerfectly(this InspectionSession session)
        {
            while (session.State == SessionState.Inspecting)
                session.JudgeCorrectly();
        }
    }
}
