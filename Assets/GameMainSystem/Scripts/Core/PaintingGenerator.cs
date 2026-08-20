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

        public List<Painting> Generate(DayConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            int fakeCount = config.FakeCount;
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
            float min = config.tellStrengthRange.x;
            float max = config.tellStrengthRange.y;
            return min + (float)_rng.NextDouble() * (max - min);
        }

        BaseArtworkData PickBaseArtwork() => _baseArtworks[_rng.Next(_baseArtworks.Count)];

        /// <summary>
        /// 진품이 <see cref="MaxConsecutiveGenuine"/>장을 넘겨 연속되지 않도록 섞는다.
        /// 남은 장수가 빠듯해지면 제약보다 "다 넣기"를 우선한다.
        /// </summary>
        List<Painting> Interleave(List<Painting> fakes, List<Painting> genuines)
        {
            var result = new List<Painting>(fakes.Count + genuines.Count);
            int fakeIndex = 0, genuineIndex = 0, consecutiveGenuine = 0;

            while (fakeIndex < fakes.Count || genuineIndex < genuines.Count)
            {
                bool fakesLeft = fakeIndex < fakes.Count;
                bool genuinesLeft = genuineIndex < genuines.Count;

                bool takeFake;
                if (!genuinesLeft) takeFake = true;
                else if (!fakesLeft) takeFake = false;
                else if (consecutiveGenuine >= MaxConsecutiveGenuine) takeFake = true;
                else takeFake = _rng.Next(2) == 0;

                if (takeFake)
                {
                    result.Add(fakes[fakeIndex++]);
                    consecutiveGenuine = 0;
                }
                else
                {
                    result.Add(genuines[genuineIndex++]);
                    consecutiveGenuine++;
                }
            }

            return result;
        }
    }
}
