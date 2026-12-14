using Hackathon.Combat;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hackathon.Editor
{
    // Собирает материал Assets/_Project/Art/Materials/HealthBar.mat и префаб
    // Assets/_Project/Prefabs/Combat/UnitHealthBar.prefab: один quad 1x1 с общим материалом,
    // без коллайдера и текста. Размер задаёт корень префаба, значения полосы — через
    // MaterialPropertyBlock, поэтому материал один на всех юнитов.
    public static class HealthBarPrefabBuilder
    {
        private const string MenuPath = "Hackathon/Combat/Build Unit Health Bar Prefab";
        private const string ShaderPath = "Assets/_Project/VFX/HealthBar.shader";
        private const string MaterialPath = "Assets/_Project/Art/Materials/HealthBar.mat";
        private const string PrefabPath = "Assets/_Project/Prefabs/Combat/UnitHealthBar.prefab";

        private const float BarWidth = 1.5f;
        private const float BarHeight = 0.19f;

        [MenuItem(MenuPath)]
        public static void Build()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null)
            {
                Debug.LogError($"Health bar shader not found at {ShaderPath}.");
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

            material.SetFloat("_Fill", 1f);
            material.SetColor("_FillColor", new Color32(76, 217, 100, 255));
            material.SetColor("_BackgroundColor", new Color32(30, 30, 30, 217));
            material.SetColor("_BorderColor", new Color32(191, 191, 191, 153));
            material.SetFloat("_Aspect", BarWidth / BarHeight);
            material.SetFloat("_BorderWidth", 0.08f);
            material.SetFloat("_CornerRadius", 0.5f);
            EditorUtility.SetDirty(material);

            // Квад 1x1: полоса масштабируется корнем, поэтому её размер задан в единицах модели.
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Mesh quadMesh = quad.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(quad);

            GameObject root = new GameObject("UnitHealthBar");
            root.transform.localScale = new Vector3(BarWidth, BarHeight, 1f);

            MeshFilter filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = quadMesh;
            MeshRenderer renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            root.AddComponent<UnitHealthBarView>();

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"Health bar prefab rebuilt at {PrefabPath}.");
        }
    }
}
