using System.Collections.Generic;
using System.IO;
using System.Linq;
using ArtInspector.Core;
using ArtInspector.Data;
using ArtInspector.DebugTools;
using UnityEditor;
using UnityEngine;

namespace ArtInspector.EditorTools
{
    /// <summary>
    /// 데이터 에셋 14개(특성 5 · 베이스 2 · Day 7)를 손으로 만드는 대신 한 번에 찍어내는 도구.
    /// 잼에서 30분짜리 단순 작업을 없애고, 팀 전원이 같은 초기 수치에서 출발하게 만든다.
    ///
    /// 이미 있는 에셋은 건드리지 않는다 — 기획이 수치를 만진 뒤 다시 눌러도 덮어쓰지 않는다.
    /// </summary>
    public static class ArtInspectorDataBootstrap
    {
        public const string DataRoot = "Assets/Data";
        public const string TellFolder = DataRoot + "/Tells";
        public const string BaseFolder = DataRoot + "/Base";
        public const string DayFolder = DataRoot + "/Days";

        [MenuItem("ArtInspector/기본 데이터 에셋 생성", priority = 0)]
        public static void CreateDefaultAssets()
        {
            EnsureFolder(DataRoot);
            EnsureFolder(TellFolder);
            EnsureFolder(BaseFolder);
            EnsureFolder(DayFolder);

            CreateTells();
            CreateBaseArtworks();
            CreateDayConfigs();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[ArtInspector] 기본 데이터 에셋 준비 완료 — {DataRoot} 확인. " +
                      "설명문과 스프라이트는 기획·아트가 채운다.");
        }

        [MenuItem("ArtInspector/씬에 GameRunner 만들기", priority = 1)]
        public static void CreateRunnerInScene()
        {
#if UNITY_2023_1_OR_NEWER
            var existing = Object.FindFirstObjectByType<GameRunner>();
#else
            var existing = Object.FindObjectOfType<GameRunner>();
#endif
            if (existing != null)
            {
                AssignData(existing);
                Selection.activeGameObject = existing.gameObject;
                Debug.Log("[ArtInspector] 이미 있는 GameRunner에 데이터를 다시 채웠다.", existing);
                return;
            }

            var go = new GameObject("GameRunner");
            var runner = go.AddComponent<GameRunner>();
            go.AddComponent<ConsoleHarness>();
            go.AddComponent<DebugPanel>();

            AssignData(runner);

            Undo.RegisterCreatedObjectUndo(go, "Create GameRunner");
            Selection.activeGameObject = go;

            Debug.Log("[ArtInspector] GameRunner 생성 완료. 그대로 플레이하면 콘솔에서 G/F/N 키로 판정된다.", go);
        }

        /// <summary>프로젝트 안의 데이터 에셋을 전부 찾아 GameRunner에 꽂는다. Day는 번호순으로 정렬한다.</summary>
        static void AssignData(GameRunner runner)
        {
            var days = LoadAll<DayConfig>().OrderBy(d => d.dayNumber).ToList();
            var bases = LoadAll<BaseArtworkData>().OrderBy(b => b.name).ToList();
            var tells = LoadAll<TellData>().OrderBy(t => t.name).ToList();

            var so = new SerializedObject(runner);
            FillList(so.FindProperty("days"), days);
            FillList(so.FindProperty("baseArtworks"), bases);
            FillList(so.FindProperty("tellPool"), tells);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(runner);

            if (days.Count == 0 || bases.Count == 0 || tells.Count == 0)
                Debug.LogWarning("[ArtInspector] 데이터 에셋이 부족하다. 먼저 ArtInspector/기본 데이터 에셋 생성 을 실행할 것.");
        }

        static void FillList<T>(SerializedProperty property, IReadOnlyList<T> values) where T : Object
        {
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        /// <summary>프로젝트 안의 해당 타입 에셋을 전부 불러온다.</summary>
        public static List<T> LoadAll<T>() where T : Object
            => AssetDatabase.FindAssets($"t:{typeof(T).Name}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<T>)
                .Where(a => a != null)
                .ToList();

        static void CreateTells()
        {
            // 설명문은 기획이 확정할 때까지의 초안이다. 인수인계서에 그대로 실린다.
            CreateTell("Tell_Signature", "서명 위조", "진품의 서명은 획이 끊기지 않는다. 획 사이가 벌어졌다면 따라 그린 것이다.");
            CreateTell("Tell_Brushwork", "붓터치 불일치", "같은 화가의 붓은 방향이 일정하다. 결이 어긋난 구간을 찾을 것.");
            CreateTell("Tell_Crack", "균열 패턴", "세월이 만든 균열은 불규칙하다. 규칙적인 균열은 인위적으로 낸 것이다.");
            CreateTell("Tell_Pigment", "안료 변색", "진품의 변색은 화면 전체에 고르게 온다. 한 구역만 뜬 색은 덧칠이다.");
            CreateTell("Tell_Frame", "액자 각인", "액자 뒷면 각인은 미술관 등록번호와 일치해야 한다.");
        }

        static void CreateTell(string assetName, string displayName, string description)
        {
            var asset = CreateIfMissing<TellData>(TellFolder, assetName);
            if (asset == null) return;

            asset.id = assetName;
            asset.displayName = displayName;
            asset.description = description;
        }

        static void CreateBaseArtworks()
        {
            CreateBase("Base_01", "항구의 아침", "인상주의");
            CreateBase("Base_02", "붉은 방의 초상", "고전주의");
        }

        static void CreateBase(string assetName, string title, string style)
        {
            var asset = CreateIfMissing<BaseArtworkData>(BaseFolder, assetName);
            if (asset == null) return;

            asset.id = assetName;
            asset.title = title;
            asset.style = style;
        }

        static void CreateDayConfigs()
        {
            //          Day  quota  time  fake  tellCount        strength
            CreateDay(1, 4, 180f, 0.50f, 3, 4, 0.9f, 1.0f);
            CreateDay(2, 5, 180f, 0.50f, 3, 3, 0.8f, 0.9f);
            CreateDay(3, 6, 180f, 0.45f, 2, 3, 0.7f, 0.8f);
            CreateDay(4, 8, 180f, 0.45f, 2, 2, 0.6f, 0.7f);
            CreateDay(5, 10, 180f, 0.40f, 1, 2, 0.5f, 0.6f);
            CreateDay(6, 12, 180f, 0.40f, 1, 1, 0.4f, 0.5f);
            CreateDay(7, 15, 180f, 0.35f, 1, 1, 0.3f, 0.4f);
        }

        static void CreateDay(
            int dayNumber, int quota, float timeLimit, float fakeRatio,
            int tellCountMin, int tellCountMax, float strengthMin, float strengthMax)
        {
            var asset = CreateIfMissing<DayConfig>(DayFolder, $"Day_{dayNumber}");
            if (asset == null) return;

            asset.dayNumber = dayNumber;
            asset.quota = quota;
            asset.timeLimitSeconds = timeLimit;
            asset.fakeRatio = fakeRatio;
            asset.tellCountRange = new Vector2Int(tellCountMin, tellCountMax);
            asset.tellStrengthRange = new Vector2(strengthMin, strengthMax);
        }

        /// <returns>새로 만들었으면 그 에셋, 이미 있으면 null(= 손대지 않는다).</returns>
        static T CreateIfMissing<T>(string folder, string assetName) where T : ScriptableObject
        {
            string path = $"{folder}/{assetName}.asset";
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null) return null;

            var asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        /// <summary>없으면 상위 폴더까지 거슬러 올라가며 만든다.</summary>
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
