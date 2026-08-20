using System;
using System.Collections.Generic;
using System.Linq;

namespace ArtInspector.Data
{
    /// <summary>그림 위에 실제로 얹힌 감별 특성 하나와 그 강도.</summary>
    [Serializable]
    public struct AppliedTell
    {
        public TellData tell;

        /// <summary>0.0 = 안 보임 ~ 1.0 = 확연. UI에서 알파/대비로 환산된다.</summary>
        public float strength;

        public AppliedTell(TellData tell, float strength)
        {
            this.tell = tell;
            this.strength = strength;
        }
    }

    /// <summary>
    /// 검수대에 올라온 그림 한 장. 런타임 생성물이라 ScriptableObject가 아니다.
    /// 특성이 하나도 없으면 진품이다.
    /// </summary>
    public class Painting
    {
        public BaseArtworkData BaseArtwork { get; }
        public IReadOnlyList<AppliedTell> Tells { get; }

        public bool IsGenuine => Tells.Count == 0;

        public Painting(BaseArtworkData baseArtwork, IReadOnlyList<AppliedTell> tells)
        {
            BaseArtwork = baseArtwork ?? throw new ArgumentNullException(nameof(baseArtwork));
            Tells = tells ?? Array.Empty<AppliedTell>();
        }

        /// <summary>진품 생성용 단축 생성자.</summary>
        public static Painting Genuine(BaseArtworkData baseArtwork)
            => new Painting(baseArtwork, Array.Empty<AppliedTell>());

        /// <summary>
        /// 중복 조합 방지에 쓰는 서명값. 같은 Tell 집합이면 같은 값이 나온다.
        /// 강도는 무시한다 — 플레이어가 "같은 가품이 또 나왔다"고 느끼는 기준은 조합이기 때문.
        /// </summary>
        public string CombinationKey => Tells.Count == 0
            ? "genuine"
            : string.Join("|", Tells.Select(t => t.tell.Id).OrderBy(id => id));
    }
}
