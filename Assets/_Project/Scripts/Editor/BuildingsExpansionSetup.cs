using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Plan B: создаёт восемь новых зданий (конфиг + префаб-плейсхолдер + материал), конфиг рыцаря и
    // запись в каталоге, проставляет категории существующим конфигам. Повторный запуск идемпотентен.
    public static class BuildingsExpansionSetup
    {
        private const string LogPrefix = "[BuildingsExpansionSetup] ";

        private const string ConfigsFolder = "Assets/_Project/ScriptableObjects/Configs/Buildings";
        private const string CombatConfigsFolder = "Assets/_Project/ScriptableObjects/Configs/Combat";
        private const string PrefabsFolder = "Assets/_Project/Prefabs/Buildings";
        private const string MaterialsFolder = "Assets/_Project/Art/Materials";
        private const string UnitCatalogPath = CombatConfigsFolder + "/UnitCatalog.asset";

        private static readonly Color EconomyColor = new Color(0.32f, 0.55f, 0.28f);
        private static readonly Color MilitaryColor = new Color(0.24f, 0.38f, 0.68f);
        private static readonly Color DefenseColor = new Color(0.62f, 0.26f, 0.24f);
        private static readonly Color BarrierColor = new Color(0.45f, 0.45f, 0.45f);

        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/TestScenes/Alexey.unity",
            "Assets/_Project/Scenes/TestScenes/Alexey2.unity",
            "Assets/_Project/Scenes/TestScenes/MaksimScene.unity"
        };

        // Порядок палитры: Economy 8, Military 3, Defense 3.
        private static readonly string[] PaletteConfigNames =
        {
            "FarmConfig", "HouseConfig", "MillConfig", "ChurchConfig",
            "MineConfig", "LumberCampConfig", "SawmillConfig", "SmithyConfig",
            "BarracksConfig", "RangedBarracksConfig", "StableConfig",
            "WatchtowerConfig", "TrebuchetConfig", "BarricadeConfig"
        };

        [MenuItem("Hackathon/Buildings - Create Plan B Assets")]
        public static void CreatePlanBAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            // Ресурсные и бустерные здания создаются первыми: бустерам нужны цели.
            ResourceBuildingConfig mine = EnsureResourceBuilding(
                "Mine", "mine", "Mine", ResourceType.Iron, 5,
                new[] { new ResourceAmount(ResourceType.Wood, 20), new ResourceAmount(ResourceType.Food, 10) },
                EconomyColor);
            ResourceBuildingConfig lumberCamp = EnsureResourceBuilding(
                "LumberCamp", "lumberCamp", "Lumber Camp", ResourceType.Wood, 6,
                new[] { new ResourceAmount(ResourceType.Wood, 10), new ResourceAmount(ResourceType.Food, 10) },
                EconomyColor);

            EnsureBoosterBuilding(
                "Sawmill", "sawmill", "Sawmill", lumberCamp,
                new[] { new ResourceAmount(ResourceType.Wood, 25), new ResourceAmount(ResourceType.Iron, 5) },
                EconomyColor);
            EnsureBoosterBuilding(
                "Smithy", "smithy", "Smithy", mine,
                new[] { new ResourceAmount(ResourceType.Wood, 20), new ResourceAmount(ResourceType.Iron, 10) },
                EconomyColor);

            EnsureRecruitBuilding(
                "RangedBarracks", "rangedBarracks", "Ranged Barracks", new[] { "archer" },
                new[]
                {
                    new ResourceAmount(ResourceType.Wood, 35),
                    new ResourceAmount(ResourceType.Iron, 20)
                },
                MilitaryColor);
            EnsureRecruitBuilding(
                "Stable", "stable", "Stable", new[] { "knight" },
                new[]
                {
                    new ResourceAmount(ResourceType.Wood, 40),
                    new ResourceAmount(ResourceType.Iron, 25),
                    new ResourceAmount(ResourceType.Food, 10)
                },
                MilitaryColor);

            EnsureAttackBuilding(
                "Trebuchet", "trebuchet", "Trebuchet", 25f, 10f, 3f, 1.5f,
                new[] { new ResourceAmount(ResourceType.Wood, 30), new ResourceAmount(ResourceType.Iron, 30) },
                DefenseColor);
            EnsureBarrierBuilding(
                "Barricade", "barricade", "Barricade", 300,
                new[] { new ResourceAmount(ResourceType.Wood, 10) },
                BarrierColor);

            UpdateExistingCategories();
            EnsureKnight();
            ValidateAll();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(LogPrefix + "Plan B assets created/updated.");
        }

        [MenuItem("Hackathon/Buildings - Wire Scene Palettes")]
        public static void WireScenePalettes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            foreach (string path in ScenePaths)
            {
                WireScenePalette(path);
            }
        }

        private static void WireScenePalette(string path)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            // Конфиги загружаются после OpenScene: открытие сцены выгружает неиспользуемые ассеты.
            var palette = new List<BuildingConfigBase>(PaletteConfigNames.Length);
            for (int i = 0; i < PaletteConfigNames.Length; i++)
            {
                string configPath = ConfigsFolder + "/" + PaletteConfigNames[i] + ".asset";
                BuildingConfigBase config = AssetDatabase.LoadAssetAtPath<BuildingConfigBase>(configPath);
                if (config == null)
                {
                    Debug.LogError(LogPrefix + path + ": missing " + configPath);
                    return;
                }

                palette.Add(config);
            }

            GridBootstrapper bootstrapper = FindBootstrapper(scene);
            if (bootstrapper == null)
            {
                Debug.LogError(LogPrefix + path + " has no GridBootstrapper.");
                return;
            }

            SerializedObject serialized = new SerializedObject(bootstrapper);
            SerializedProperty array = serialized.FindProperty("_buildingPalette");
            array.arraySize = palette.Count;
            for (int i = 0; i < palette.Count; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = palette[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrapper);

            if (!SaveGuard.SaveScene(scene, new List<string>()))
            {
                Debug.LogError(LogPrefix + path + " was not saved.");
                return;
            }

            Debug.Log(LogPrefix + path + " palette wired: " + palette.Count + " configs.");
        }

        private static GridBootstrapper FindBootstrapper(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                GridBootstrapper bootstrapper = root.GetComponentInChildren<GridBootstrapper>(true);
                if (bootstrapper != null)
                {
                    return bootstrapper;
                }
            }

            return null;
        }

        private static ResourceBuildingConfig EnsureResourceBuilding(
            string name, string id, string displayName, ResourceType produced, int output,
            ResourceAmount[] cost, Color color)
        {
            ResourceBuildingConfig config = EnsureConfig<ResourceBuildingConfig>(name, id, displayName, cost, BuildingCategory.Economy, color);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_producedResource").intValue = (int)produced;
            serialized.FindProperty("_baseOutputPerCycle").intValue = output;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static BoosterBuildingConfig EnsureBoosterBuilding(
            string name, string id, string displayName, BuildingConfigBase target,
            ResourceAmount[] cost, Color color)
        {
            BoosterBuildingConfig config = EnsureConfig<BoosterBuildingConfig>(name, id, displayName, cost, BuildingCategory.Economy, color);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_radius").intValue = 1;
            serialized.FindProperty("_bonusPercent").floatValue = 25f;
            SerializedProperty targets = serialized.FindProperty("_targetConfigs");
            targets.arraySize = 1;
            targets.GetArrayElementAtIndex(0).objectReferenceValue = target;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static RecruitBuildingConfig EnsureRecruitBuilding(
            string name, string id, string displayName, string[] unitIds,
            ResourceAmount[] cost, Color color)
        {
            RecruitBuildingConfig config = EnsureConfig<RecruitBuildingConfig>(name, id, displayName, cost, BuildingCategory.Military, color);
            SerializedObject serialized = new SerializedObject(config);
            SerializedProperty ids = serialized.FindProperty("_unlockedUnitIds");
            ids.arraySize = unitIds.Length;
            for (int i = 0; i < unitIds.Length; i++)
            {
                ids.GetArrayElementAtIndex(i).stringValue = unitIds[i];
            }

            serialized.FindProperty("_maxUnits").intValue = 5;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static AttackBuildingConfig EnsureAttackBuilding(
            string name, string id, string displayName, float damage, float range, float interval, float aoe,
            ResourceAmount[] cost, Color color)
        {
            AttackBuildingConfig config = EnsureConfig<AttackBuildingConfig>(name, id, displayName, cost, BuildingCategory.Defense, color);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_damage").floatValue = damage;
            serialized.FindProperty("_range").floatValue = range;
            serialized.FindProperty("_attackInterval").floatValue = interval;
            serialized.FindProperty("_aoeRadius").floatValue = aoe;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static BarrierBuildingConfig EnsureBarrierBuilding(
            string name, string id, string displayName, int maxHp,
            ResourceAmount[] cost, Color color)
        {
            BarrierBuildingConfig config = EnsureConfig<BarrierBuildingConfig>(
                name, id, displayName, cost, BuildingCategory.Defense, color, maxHp);
            return config;
        }

        private static T EnsureConfig<T>(
            string name, string id, string displayName, ResourceAmount[] cost,
            BuildingCategory category, Color color, int maxHp = 100)
            where T : BuildingConfigBase
        {
            string path = ConfigsFolder + "/" + name + "Config.asset";
            T config = AssetDatabase.LoadAssetAtPath<T>(path);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(config, path);
            }

            Material material = EnsureMaterial(name, color);
            GameObject prefab = EnsurePrefab(name, material);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = displayName;
            serialized.FindProperty("_prefab").objectReferenceValue = prefab;
            serialized.FindProperty("_maxHp").intValue = maxHp;
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            SetCosts(serialized.FindProperty("_buildCost"), cost);
            SetCosts(serialized.FindProperty("_demolishCost"), new ResourceAmount[0]);
            serialized.FindProperty("_category").intValue = (int)category;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static Material EnsureMaterial(string name, Color color)
        {
            string path = MaterialsFolder + "/Building_" + name + "_Placeholder.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                {
                    Debug.LogError(LogPrefix + "URP Lit shader not found; cannot create " + path);
                    return null;
                }

                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }

            material.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static GameObject EnsurePrefab(string name, Material material)
        {
            string path = PrefabsFolder + "/" + name + "_Placeholder.prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab != null)
            {
                return prefab;
            }

            var root = new GameObject(name + "_Placeholder");
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.4f, 0f);
            body.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);
            Object.DestroyImmediate(body.GetComponent<BoxCollider>());
            body.GetComponent<MeshRenderer>().sharedMaterial = material;

            prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static void UpdateExistingCategories()
        {
            SetExistingCategory("FarmConfig", BuildingCategory.Economy);
            SetExistingCategory("HouseConfig", BuildingCategory.Economy);
            SetExistingCategory("MillConfig", BuildingCategory.Economy);
            SetExistingCategory("ChurchConfig", BuildingCategory.Economy);
            SetExistingCategory("TownHallConfig", BuildingCategory.Economy);
            SetExistingCategory("WatchtowerConfig", BuildingCategory.Defense);

            RecruitBuildingConfig barracks = AssetDatabase.LoadAssetAtPath<RecruitBuildingConfig>(ConfigsFolder + "/BarracksConfig.asset");
            if (barracks == null)
            {
                Debug.LogError(LogPrefix + "Missing BarracksConfig.asset");
                return;
            }

            SerializedObject serialized = new SerializedObject(barracks);
            serialized.FindProperty("_category").intValue = (int)BuildingCategory.Military;
            SerializedProperty ids = serialized.FindProperty("_unlockedUnitIds");
            ids.arraySize = 1;
            ids.GetArrayElementAtIndex(0).stringValue = "melee";
            serialized.FindProperty("_maxUnits").intValue = 5;
            SetCosts(serialized.FindProperty("_buildCost"), new[]
            {
                new ResourceAmount(ResourceType.Wood, 30),
                new ResourceAmount(ResourceType.Iron, 15)
            });
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetExistingCategory(string fileName, BuildingCategory category)
        {
            BuildingConfigBase config = AssetDatabase.LoadAssetAtPath<BuildingConfigBase>(ConfigsFolder + "/" + fileName + ".asset");
            if (config == null)
            {
                Debug.LogError(LogPrefix + "Missing " + fileName + ".asset");
                return;
            }

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_category").intValue = (int)category;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureKnight()
        {
            string path = CombatConfigsFolder + "/KnightConfig.asset";
            CombatUnitConfig knight = AssetDatabase.LoadAssetAtPath<CombatUnitConfig>(path);
            if (knight == null)
            {
                knight = ScriptableObject.CreateInstance<CombatUnitConfig>();
                AssetDatabase.CreateAsset(knight, path);
            }

            SerializedObject serialized = new SerializedObject(knight);
            serialized.FindProperty("_unitTag").stringValue = "Knight";
            serialized.FindProperty("_viewScale").floatValue = 0.38f;
            serialized.FindProperty("_maxHealth").floatValue = 80f;
            serialized.FindProperty("_damage").floatValue = 8f;
            serialized.FindProperty("_attackInterval").floatValue = 1.2f;
            serialized.FindProperty("_moveSpeed").floatValue = 2.2f;
            serialized.FindProperty("_attackRadius").floatValue = 2f;
            serialized.FindProperty("_detectionRadius").floatValue = 6f;
            serialized.FindProperty("_isRanged").boolValue = false;
            serialized.FindProperty("_wallOnly").boolValue = false;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            UnitCatalog catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(UnitCatalogPath);
            if (catalog == null)
            {
                Debug.LogError(LogPrefix + "Missing " + UnitCatalogPath);
                return;
            }

            SerializedObject catalogSerialized = new SerializedObject(catalog);
            SerializedProperty units = catalogSerialized.FindProperty("_units");
            for (int i = 0; i < units.arraySize; i++)
            {
                if (units.GetArrayElementAtIndex(i).FindPropertyRelative("_id").stringValue == "knight")
                {
                    catalogSerialized.ApplyModifiedPropertiesWithoutUndo();
                    return;
                }
            }

            units.arraySize++;
            SerializedProperty entry = units.GetArrayElementAtIndex(units.arraySize - 1);
            entry.FindPropertyRelative("_id").stringValue = "knight";
            entry.FindPropertyRelative("_displayName").stringValue = "Рыцарь";
            entry.FindPropertyRelative("_config").objectReferenceValue = knight;
            SetCosts(entry.FindPropertyRelative("_cost"), new[]
            {
                new ResourceAmount(ResourceType.Food, 8),
                new ResourceAmount(ResourceType.Wood, 10),
                new ResourceAmount(ResourceType.Iron, 5)
            });
            catalogSerialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ValidateAll()
        {
            var configs = new List<BuildingConfigBase>();
            foreach (string guid in AssetDatabase.FindAssets("t:BuildingConfigBase", new[] { ConfigsFolder }))
            {
                BuildingConfigBase config = AssetDatabase.LoadAssetAtPath<BuildingConfigBase>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null)
                {
                    configs.Add(config);
                }
            }

            for (int i = 0; i < configs.Count; i++)
            {
                if (!configs[i].TryValidate(out string error))
                {
                    Debug.LogError(LogPrefix + "Invalid config '" + configs[i].name + "': " + error);
                }
            }

            UnitCatalog catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(UnitCatalogPath);
            if (catalog != null && !catalog.TryValidate(out string catalogError))
            {
                Debug.LogError(LogPrefix + "Invalid UnitCatalog: " + catalogError);
            }

            Debug.Log(LogPrefix + "validated " + configs.Count + " building config(s).");
        }

        private static void SetCosts(SerializedProperty property, ResourceAmount[] costs)
        {
            property.arraySize = costs.Length;
            for (int i = 0; i < costs.Length; i++)
            {
                SerializedProperty entry = property.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("_type").intValue = (int)costs[i].Type;
                entry.FindPropertyRelative("_amount").intValue = costs[i].Amount;
            }
        }
    }
}
