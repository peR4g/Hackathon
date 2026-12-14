using Hackathon.Buildings;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // Пересобирает префабы зданий из FBX: меши кладутся прямо в префаб (как у юнитов),
    // все рендереры получают один общий материал Buildings.mat. Модель нормализуется
    // по футпринту конфига: низ на y = 0, центр XZ в нуле, габарит <= 0.9 клетки.
    // Повторный запуск безопасен: старые дочерние объекты удаляются и собираются заново.
    public static class BuildingPrefabBuilder
    {
        private const string MenuPath = "Hackathon/Buildings/Rebuild Building Prefabs";
        private const string MaterialPath = "Assets/_Project/Art/Materials/Buildings.mat";
        private const float CellFill = 0.9f;

        private const string ConfigFolder = "Assets/_Project/ScriptableObjects/Configs/Buildings/";
        private const string ModelFolder = "Assets/_Project/Art/Models/Buildings/";

        private sealed class Entry
        {
            public readonly string ConfigPath;
            public readonly string ModelPath;
            public readonly float Sink;

            public Entry(string configPath, string modelPath, float sink = 0f)
            {
                ConfigPath = configPath;
                ModelPath = modelPath;
                Sink = sink;
            }
        }

        [MenuItem(MenuPath)]
        public static void BuildAll()
        {
            Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                Debug.LogError($"{nameof(BuildingPrefabBuilder)}: material not found at {MaterialPath}.");
                return;
            }

            Entry[] entries = GetEntries();
            int rebuilt = 0;
            for (int i = 0; i < entries.Length; i++)
            {
                if (BuildOne(entries[i], material))
                {
                    rebuilt++;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"{nameof(BuildingPrefabBuilder)}: rebuilt {rebuilt}/{entries.Length} building prefabs.");
        }

        private static Entry[] GetEntries()
        {
            return new[]
            {
                new Entry(ConfigFolder + "HouseConfig.asset", ModelFolder + "House.fbx"),
                new Entry(ConfigFolder + "FarmConfig.asset", ModelFolder + "Field.fbx"),
                new Entry(ConfigFolder + "LumberCampConfig.asset", ModelFolder + "Forest.fbx"),
                // Скала шахты стоит на узкой нижней грани — чуть вкапываем, иначе выглядит парящей.
                new Entry(ConfigFolder + "MineConfig.asset", ModelFolder + "Mine.fbx", 0.08f),
                new Entry(ConfigFolder + "SmithyConfig.asset", ModelFolder + "Smith.fbx"),
                new Entry(ConfigFolder + "WatchtowerConfig.asset", ModelFolder + "Watchtower.fbx"),
                new Entry(ConfigFolder + "MortarConfig.asset", ModelFolder + "Mortar.fbx"),
                new Entry(ConfigFolder + "BarracksConfig.asset", ModelFolder + "BarracksMelee.fbx"),
                new Entry(ConfigFolder + "RangedBarracksConfig.asset", ModelFolder + "BarracksRanged.fbx"),
                new Entry(ConfigFolder + "MillConfig.asset", ModelFolder + "Mill.fbx"),
                new Entry(ConfigFolder + "SawmillConfig.asset", ModelFolder + "Sawmill.fbx"),
                new Entry(ConfigFolder + "TownHallConfig.asset", ModelFolder + "TownHall.fbx")
            };
        }

        private static bool BuildOne(Entry entry, Material material)
        {
            BuildingConfigBase config = AssetDatabase.LoadAssetAtPath<BuildingConfigBase>(entry.ConfigPath);
            if (config == null)
            {
                Debug.LogError($"{nameof(BuildingPrefabBuilder)}: config not found at {entry.ConfigPath}.");
                return false;
            }

            GameObject prefabAsset = config.Prefab;
            if (prefabAsset == null)
            {
                Debug.LogError($"{nameof(BuildingPrefabBuilder)}: prefab is not assigned on {entry.ConfigPath}.");
                return false;
            }

            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(entry.ModelPath);
            if (modelAsset == null)
            {
                Debug.LogError($"{nameof(BuildingPrefabBuilder)}: model not found at {entry.ModelPath}.");
                return false;
            }

            string prefabPath = AssetDatabase.GetAssetPath(prefabAsset);
            GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);

            try
            {
                for (int i = contents.transform.childCount - 1; i >= 0; i--)
                {
                    Object.DestroyImmediate(contents.transform.GetChild(i).gameObject);
                }

                GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, contents.transform);
                model.name = "Model";
                PrefabUtility.UnpackPrefabInstance(
                    model,
                    PrefabUnpackMode.Completely,
                    InteractionMode.AutomatedAction);
                model.transform.localPosition = Vector3.zero;

                Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length == 0)
                {
                    Debug.LogError($"{nameof(BuildingPrefabBuilder)}: {entry.ModelPath} has no renderers.");
                    return false;
                }

                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                float targetX = CellFill * config.Footprint.x;
                float targetZ = CellFill * config.Footprint.y;
                float factor = Mathf.Min(
                    bounds.size.x > 0f ? targetX / bounds.size.x : float.MaxValue,
                    bounds.size.z > 0f ? targetZ / bounds.size.z : float.MaxValue);
                if (factor == float.MaxValue || factor <= 0f)
                {
                    Debug.LogError($"{nameof(BuildingPrefabBuilder)}: {entry.ModelPath} has degenerate bounds {bounds.size}.");
                    return false;
                }

                model.transform.localScale = model.transform.localScale * factor;

                // Пивот модели стоит в нуле, поэтому границы масштабируются вокруг него.
                Vector3 scaledCenter = bounds.center * factor;
                Vector3 scaledMin = bounds.min * factor;
                model.transform.localPosition = new Vector3(-scaledCenter.x, -scaledMin.y - entry.Sink, -scaledCenter.z);

                for (int i = 0; i < renderers.Length; i++)
                {
                    renderers[i].sharedMaterial = material;
                }

                PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
                Debug.Log($"{nameof(BuildingPrefabBuilder)}: {prefabPath} <- {entry.ModelPath}, " +
                          $"scale x{factor:0.###}, renderers {renderers.Length}.");
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }
    }
}
