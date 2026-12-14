using Hackathon.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hackathon.Editor
{
    // Собирает материал Assets/_Project/Art/Materials/RangeIndicator.mat (URP Unlit, прозрачный зелёный)
    // и префаб Assets/_Project/Prefabs/Combat/RangeIndicator.prefab: MeshFilter + MeshRenderer + RangeIndicatorView,
    // без коллайдера и теней. Меш кольца создаётся в рантайме и переиспользуется, пока не изменятся радиусы.
    public static class RangeIndicatorPrefabBuilder
    {
        private const string MenuPath = "Hackathon/Combat/Build Range Indicator Prefab";
        private const string MaterialPath = "Assets/_Project/Art/Materials/RangeIndicator.mat";
        private const string PrefabPath = "Assets/_Project/Prefabs/Combat/RangeIndicator.prefab";

        [MenuItem(MenuPath)]
        public static void Build()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                Debug.LogError("RangeIndicatorPrefabBuilder: URP Unlit shader not found.");
                return;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else
            {
                material.shader = shader;
            }

            material.SetFloat("_Surface", 1f); // Transparent
            material.SetFloat("_Blend", 0f);   // Alpha
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.SetColor("_BaseColor", new Color(0.25f, 1f, 0.35f, 0.25f));
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.renderQueue = 3000;
            EditorUtility.SetDirty(material);

            GameObject root = new GameObject("RangeIndicator", typeof(MeshFilter), typeof(MeshRenderer));
            MeshRenderer renderer = root.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false; // вьюха включает рендерер только когда есть что показать
            root.AddComponent<RangeIndicatorView>();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Range indicator prefab rebuilt at {PrefabPath}.");
        }
    }
}
