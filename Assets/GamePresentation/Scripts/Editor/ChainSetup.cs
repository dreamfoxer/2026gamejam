#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ArtInspector.Presentation.EditorTools
{
    /// <summary>
    /// 사슬 텍스처의 임포트 설정을 잡고 머티리얼을 만든다.
    ///
    /// 이걸 손으로 하면 두 군데서 꼭 막힌다:
    ///   1. 2D 프로젝트는 PNG를 Sprite로 임포트한다 → Wrap이 Clamp라 타일링이 늘어붙는다
    ///   2. Sprites/Default 셰이더는 타일링·오프셋을 무시한다 → 사슬이 안 흐른다
    /// 그래서 Texture Type을 Default + Repeat로 바꾸고, Unlit/Transparent로 머티리얼을 만든다.
    /// </summary>
    public static class ChainSetup
    {
        const string TexturePath  = "Assets/GamePresentation/Art/Chain/chain_placeholder.png";
        const string MaterialPath = "Assets/GamePresentation/Materials/Chain.mat";

        [MenuItem("ArtInspector/사슬 머티리얼 셋업", false, 20)]
        public static void Setup()
        {
            if (!ConfigureTexture()) return;

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            var material = CreateOrUpdateMaterial(texture);

            AssetDatabase.SaveAssets();
            Selection.activeObject = material;
            EditorGUIUtility.PingObject(material);

            Debug.Log($"[사슬] 머티리얼 준비 완료: {MaterialPath}\n" +
                      "Quad를 하나 만들어 이 머티리얼을 씌우고 ChainScroller를 붙이면 된다. " +
                      "타일 높이(tileWorldHeight)로 링크 크기를 맞출 것.");
        }

        static bool ConfigureTexture()
        {
            var importer = AssetImporter.GetAtPath(TexturePath) as TextureImporter;
            if (importer == null)
            {
                Debug.LogError($"[사슬] 텍스처를 찾을 수 없다: {TexturePath}");
                return false;
            }

            importer.textureType        = TextureImporterType.Default;
            importer.wrapModeU          = TextureWrapMode.Clamp;   // 가로는 사슬 한 줄뿐
            importer.wrapModeV          = TextureWrapMode.Repeat;  // 세로로만 이어진다
            importer.filterMode         = FilterMode.Bilinear;
            importer.mipmapEnabled      = true;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
            return true;
        }

        static Material CreateOrUpdateMaterial(Texture2D texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                // TRANSFORM_TEX를 쓰는 셰이더여야 타일링·오프셋이 먹는다
                var shader = Shader.Find("Unlit/Transparent");
                if (shader == null)
                {
                    Debug.LogError("[사슬] Unlit/Transparent 셰이더가 없다. URP 프로젝트라면 " +
                                   "Universal Render Pipeline/Unlit 으로 바꿔서 쓸 것.");
                    return null;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(MaterialPath));
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }

            material.mainTexture = texture;
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
#endif
