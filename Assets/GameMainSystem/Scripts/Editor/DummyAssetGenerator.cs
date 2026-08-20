#if UNITY_EDITOR
using System.IO;
using ArtInspector.Data;
using UnityEditor;
using UnityEngine;

namespace ArtInspector.EditorTools
{
    /// <summary>
    /// 기획의 특성 정의서가 오기 전에 코어를 돌려보기 위한 더미 에셋 생성기.
    ///
    /// 메뉴: ArtInspector > 더미 에셋 생성
    ///
    /// 이미 있는 에셋은 건드리지 않는다 — 기획이 수정한 값을 덮어쓰면 안 되므로,
    /// 여러 번 눌러도 안전하다. 값을 초기화하고 싶으면 해당 .asset을 지우고 다시 누를 것.
    /// </summary>
    public static class DummyAssetGenerator
    {
        const string DataRoot = "Assets/GameMainSystem/Data";

        static int _created;
        static int _skipped;

        [MenuItem("ArtInspector/더미 에셋 생성", false, 1)]
        public static void Generate()
        {
            _created = 0;
            _skipped = 0;

            EnsureFolder($"{DataRoot}/Tells");
            EnsureFolder($"{DataRoot}/Artworks");
            EnsureFolder($"{DataRoot}/Days");

            CreateTells();
            CreateArtworks();
            CreateDays();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[더미 에셋] 생성 {_created}개 / 이미 있어 건너뜀 {_skipped}개.\n" +
                      "스프라이트는 비어 있다 — ConsoleHarness로 검증하는 데는 필요 없고, " +
                      "아트 리소스가 오면 인스펙터에서 끼우면 된다.");
        }

        // 5종. id는 파일명과 동일하게 맞춘다.
        // displayName / description은 기획의 특성 정의서가 오면 교체된다.
        static void CreateTells()
        {
            CreateTell("Tell_Signature", "서명 위조", "진품의 서명은 획이 끊기지 않는다.");
            CreateTell("Tell_Brushwork", "붓질 결", "덧칠 방향이 원작자의 습관과 어긋난다.");
            CreateTell("Tell_Crack", "균열 패턴", "세월이 만든 균열은 사방으로 뻗는다. 그려 넣은 균열은 결이 고르다.");
            CreateTell("Tell_Pigment", "안료 변색", "당대에 없던 안료가 섞여 색이 지나치게 선명하다.");
            CreateTell("Tell_Frame", "액자 마감", "액자 뒷면의 못 자국과 마감이 시대와 맞지 않는다.");
        }

        static void CreateTell(string id, string displayName, string description)
        {
            CreateOrSkip<TellData>($"{DataRoot}/Tells", id, asset =>
            {
                asset.id = id;
                asset.displayName = displayName;
                asset.description = description;
                asset.anchoredPosition = Vector2.zero; // 전체 오버레이
            });
        }

        // 최소 2종. 1종만 있으면 같은 그림만 반복돼서 검증이 안 된다.
        static void CreateArtworks()
        {
            CreateArtwork("Base_01", "이름 없는 초상", "고전주의");
            CreateArtwork("Base_02", "해질녘의 항구", "인상주의");
        }

        static void CreateArtwork(string id, string title, string style)
        {
            CreateOrSkip<BaseArtworkData>($"{DataRoot}/Artworks", id, asset =>
            {
                asset.id = id;
                asset.title = title;
                asset.style = style;
            });
        }

        // 기획 수치표 초안. 뒤로 갈수록 장수는 늘고 특성은 줄고 약해진다.
        static void CreateDays()
        {
            CreateDay(1, quota: 4, fakeRatio: 0.50f, tellCount: (3, 4), strength: (0.9f, 1.0f));
            CreateDay(2, quota: 5, fakeRatio: 0.50f, tellCount: (3, 3), strength: (0.8f, 0.9f));
            CreateDay(3, quota: 6, fakeRatio: 0.45f, tellCount: (2, 3), strength: (0.7f, 0.8f));
            CreateDay(4, quota: 8, fakeRatio: 0.45f, tellCount: (2, 2), strength: (0.6f, 0.7f));
            CreateDay(5, quota: 10, fakeRatio: 0.40f, tellCount: (1, 2), strength: (0.5f, 0.6f));
            CreateDay(6, quota: 12, fakeRatio: 0.40f, tellCount: (1, 1), strength: (0.4f, 0.5f));
            CreateDay(7, quota: 15, fakeRatio: 0.35f, tellCount: (1, 1), strength: (0.3f, 0.4f));
        }

        static void CreateDay(int day, int quota, float fakeRatio, (int min, int max) tellCount, (float min, float max) strength)
        {
            CreateOrSkip<DayConfig>($"{DataRoot}/Days", $"Day_{day}", asset =>
            {
                asset.dayNumber = day;
                asset.quota = quota;
                asset.timeLimitSeconds = 180f;
                asset.fakeRatio = fakeRatio;
                asset.tellCountRange = new Vector2Int(tellCount.min, tellCount.max);
                asset.tellStrengthRange = new Vector2(strength.min, strength.max);
            });
        }

        static void CreateOrSkip<T>(string folder, string fileName, System.Action<T> init) where T : ScriptableObject
        {
            string path = $"{folder}/{fileName}.asset";
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null)
            {
                _skipped++;
                return;
            }

            var asset = ScriptableObject.CreateInstance<T>();
            init(asset);
            AssetDatabase.CreateAsset(asset, path);
            _created++;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent); // "Assets"는 항상 유효하므로 여기서 멈춘다
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
