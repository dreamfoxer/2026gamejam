using System;
using System.Collections.Generic;
using System.Linq;
using ArtInspector.Data;
using UnityEngine;

namespace ArtInspector.Core
{
    /// <summary>
    /// DayConfig를 받아 그 Day에 나올 그림 목록을 만든다.
    ///
    /// 랜덤에 전부 맡기지 않는 이유:
    ///  - 가품 수를 확률로 뽑으면 어떤 Day는 가품이 하나도 안 나온다. 정확히 세어서 배치한다.
    ///  - 진품이 연달아 나오면 지루하고, 같은 조합이 연달아 나오면 성의 없어 보인다. 둘 다 막는다.
    /// </summary>
    public class PaintingGenerator
    {
        /// <summary>진품이 연속으로 나올 수 있는 최대 장수.</summary>
        const int MaxConsecutiveGenuine = 3;

        readonly IReadOnlyList<BaseArtworkData> _baseArtworks;
        readonly IReadOnlyList<TellData> _tellPool;
        readonly System.Random _rng;

        /// <param name="seed">고정하면 같은 결과가 재현된다. 버그 재현과 밸런싱 비교에 쓴다.</param>
        public PaintingGenerator(
            IReadOnlyList<BaseArtworkData> baseArtworks,
            IReadOnlyList<TellData> tellPool,
            int? seed = null)
        {
            if (baseArtworks == null || baseArtworks.Count == 0)
                throw new ArgumentException("베이스 원화가 최소 1종 필요하다.", nameof(baseArtworks));
            if (tellPool == null || tellPool.Count == 0)
                throw new ArgumentException("감별 특성이 최소 1종 필요하다.", nameof(tellPool));

            _baseArtworks = baseArtworks;
            _tellPool = tellPool;
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        /// <summary>디버그용. 켜면 진품을 섞지 않고 전부 가품으로 만든다. 오버레이 확인에 쓴다.</summary>
        public bool ForceAllFake { get; set; }

        /// <summary>
        /// 디버그용. 값이 있으면 <see cref="DayConfig.tellStrengthRange"/>를 무시하고 이 강도로 고정한다.
        /// "강도 0.3이 화면에서 보이는가"를 Day와 무관하게 확인할 때 쓴다.
        /// </summary>
        public float? StrengthOverride { get; set; }

        public List<Painting> Generate(DayConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            int fakeCount = ForceAllFake ? config.quota : config.FakeCount;
            int genuineCount = config.quota - fakeCount;

            var fakes = new List<Painting>(fakeCount);
            string lastCombination = null;

            for (int i = 0; i < fakeCount; i++)
            {
                // 직전 가품과 같은 Tell 조합이면 다시 뽑는다. 몇 번 실패하면 그냥 통과시킨다.
                Painting fake = null;
                for (int attempt = 0; attempt < 8; attempt++)
                {
                    fake = CreateFake(config);
                    if (fake.CombinationKey != lastCombination) break;
                }
                lastCombination = fake.CombinationKey;
                fakes.Add(fake);
            }

            var genuines = new List<Painting>(genuineCount);
            for (int i = 0; i < genuineCount; i++)
                genuines.Add(Painting.Genuine(PickBaseArtwork()));

            return Interleave(fakes, genuines);
        }

        Painting CreateFake(DayConfig config)
        {
            int tellCount = Mathf.Clamp(
                _rng.Next(config.tellCountRange.x, config.tellCountRange.y + 1),
                1,
                _tellPool.Count);

            var chosen = _tellPool
                .OrderBy(_ => _rng.Next())
                .Take(tellCount)
                .Select(t => new AppliedTell(t, RandomStrength(config)))
                .ToList();

            return new Painting(PickBaseArtwork(), chosen);
        }

        float RandomStrength(DayConfig config)
        {
            if (StrengthOverride.HasValue) return Mathf.Clamp01(StrengthOverride.Value);

            float min = config.tellStrengthRange.x;
            float max = config.tellStrengthRange.y;
            return min + (float)_rng.NextDouble() * (max - min);
        }

        BaseArtworkData PickBaseArtwork() => _baseArtworks[_rng.Next(_baseArtworks.Count)];

        /// <summary>
        /// 가품 사이사이에 진품을 흩어 넣는다.
        ///
        /// 앞에서부터 동전을 던지듯 섞으면 가품이 먼저 소진돼 Day 후반이 진품만 남는다.
        /// 가장 촉박한 Day 7에서 마지막 몇 장이 전부 진품이 되면 곡선이 무너지므로,
        /// 가품 사이의 빈칸(gap)에 진품을 나눠 담는 방식으로 뒤집었다.
        ///
        /// 한 칸에 <see cref="MaxConsecutiveGenuine"/>장까지만 담는다. 진품이 너무 많아 그 안에
        /// 다 안 들어가는 설정이면 칸마다 고르게 넘겨서, 연속 진품이 항상 최소가 되게 한다.
        /// </summary>
        List<Painting> Interleave(List<Painting> fakes, List<Painting> genuines)
        {
            int gapCount = fakes.Count + 1;   // 첫 가품 앞, 가품들 사이, 마지막 가품 뒤
            int perGapLimit = Math.Max(
                MaxConsecutiveGenuine,
                (genuines.Count + gapCount - 1) / gapCount);   // 올림 나눗셈

            var gapSizes = new int[gapCount];
            var openGaps = new List<int>(gapCount);
            for (int i = 0; i < gapCount; i++) openGaps.Add(i);

            // 아직 자리가 남은 칸 중 무작위로 골라 진품을 한 장씩 떨어뜨린다.
            for (int placed = 0; placed < genuines.Count; placed++)
            {
                int pick = _rng.Next(openGaps.Count);
                int gap = openGaps[pick];

                if (++gapSizes[gap] >= perGapLimit) openGaps.RemoveAt(pick);
            }

            var result = new List<Painting>(fakes.Count + genuines.Count);
            int genuineIndex = 0;

            for (int gap = 0; gap < gapCount; gap++)
            {
                for (int i = 0; i < gapSizes[gap]; i++)
                    result.Add(genuines[genuineIndex++]);

                if (gap < fakes.Count) result.Add(fakes[gap]);
            }

            return result;
        }
    }
}
