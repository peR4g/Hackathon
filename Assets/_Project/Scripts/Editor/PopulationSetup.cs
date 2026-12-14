using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Grid;
using Hackathon.Population;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Plan A (residents/population/paid recruiting): создаёт ассеты населения, переносит House на
    // HousingBuildingConfig, перенастраивает цели ратуши/церкви и проводит новые поля GridBootstrapper
    // во все три тестовые сцены. Повторный запуск идемпотентен.
    public static class PopulationSetup
    {
        private const string LogPrefix = "[PopulationSetup] ";

        private const string ConfigsFolder = "Assets/_Project/ScriptableObjects/Configs";
        private const string EventsFolder = "Assets/_Project/ScriptableObjects/Events";
        private const string BuildingsFolder = ConfigsFolder + "/Buildings";
        private const string CombatFolder = ConfigsFolder + "/Combat";

        private const string PopulationConfigPath = ConfigsFolder + "/PopulationConfig.asset";
        private const string PopulationChangedPath = EventsFolder + "/PopulationChanged.asset";
        private const string HousePath = BuildingsFolder + "/HouseConfig.asset";
        private const string TownHallPath = BuildingsFolder + "/TownHallConfig.asset";
        private const string ChurchPath = BuildingsFolder + "/ChurchConfig.asset";
        private const string BarracksPath = BuildingsFolder + "/BarracksConfig.asset";
        private const string UnitCatalogPath = CombatFolder + "/UnitCatalog.asset";
        private const string EconomyConfigPath = ConfigsFolder + "/DefaultEconomyConfig.asset";

        private static readonly string[] ScenePaths =
        {
            "Assets/_Project/Scenes/TestScenes/Alexey.unity",
            "Assets/_Project/Scenes/TestScenes/Alexey2.unity",
            "Assets/_Project/Scenes/TestScenes/MaksimScene.unity"
        };

        [MenuItem("Hackathon/Population - Apply Plan A Assets")]
        public static void ApplyAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            PopulationConfig population = EnsurePopulationConfig();
            GameEvent populationChanged = EnsurePopulationChangedEvent();
            HousingBuildingConfig house = MigrateHouse();
            RewireBoosterTarget(TownHallPath, house);
            RewireBoosterTarget(ChurchPath, house);
            UpdateBarracks();
            UpdateUnitCatalog();
            UpdateEconomy();

            SaveGuard.SaveAsset(population);
            SaveGuard.SaveAsset(populationChanged);
            SaveGuard.SaveAsset(house);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log(LogPrefix + "Assets applied. House GUID: " + AssetDatabase.AssetPathToGUID(HousePath) +
                      "; population config: " + PopulationConfigPath + "; population event: " + PopulationChangedPath + ".");
        }

        [MenuItem("Hackathon/Population - Wire Scenes")]
        public static void WireScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            foreach (string path in ScenePaths)
            {
                WireScene(path);
            }
        }

        private static PopulationConfig EnsurePopulationConfig()
        {
            PopulationConfig config = AssetDatabase.LoadAssetAtPath<PopulationConfig>(PopulationConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<PopulationConfig>();
                AssetDatabase.CreateAsset(config, PopulationConfigPath);
            }

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_foodPerResidentPerCycle").intValue = 1;
            serialized.FindProperty("_countSceneArmies").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static GameEvent EnsurePopulationChangedEvent()
        {
            GameEvent gameEvent = AssetDatabase.LoadAssetAtPath<GameEvent>(PopulationChangedPath);
            if (gameEvent == null)
            {
                gameEvent = ScriptableObject.CreateInstance<GameEvent>();
                AssetDatabase.CreateAsset(gameEvent, PopulationChangedPath);
            }

            return gameEvent;
        }

        // House переезжает с ResourceBuildingConfig на HousingBuildingConfig: дом даёт только кап жилья
        // (+5) и больше не производит People за цикл. GUID ассета меняется — цели ратуши/церкви и палитры
        // трёх сцен перенастраиваются на новый ассет.
        private static HousingBuildingConfig MigrateHouse()
        {
            BuildingConfigBase oldHouse = AssetDatabase.LoadAssetAtPath<BuildingConfigBase>(HousePath);
            if (oldHouse is HousingBuildingConfig migrated)
            {
                SerializedObject existing = new SerializedObject(migrated);
                existing.FindProperty("_housingCapacity").intValue = 5;
                existing.ApplyModifiedPropertiesWithoutUndo();
                return migrated;
            }

            if (oldHouse == null)
            {
                Debug.LogError(LogPrefix + "HouseConfig.asset is missing.");
                return null;
            }

            SerializedObject source = new SerializedObject(oldHouse);
            string id = source.FindProperty("_id").stringValue;
            string displayName = source.FindProperty("_displayName").stringValue;
            Object prefab = source.FindProperty("_prefab").objectReferenceValue;
            int maxHp = source.FindProperty("_maxHp").intValue;
            Vector2Int footprint = source.FindProperty("_footprint").vector2IntValue;
            ResourceAmount[] buildCost = ReadCosts(source.FindProperty("_buildCost"));
            ResourceAmount[] demolishCost = ReadCosts(source.FindProperty("_demolishCost"));

            AssetDatabase.DeleteAsset(HousePath);

            HousingBuildingConfig house = ScriptableObject.CreateInstance<HousingBuildingConfig>();
            SerializedObject target = new SerializedObject(house);
            target.FindProperty("_id").stringValue = id;
            target.FindProperty("_displayName").stringValue = displayName;
            target.FindProperty("_prefab").objectReferenceValue = prefab;
            target.FindProperty("_maxHp").intValue = maxHp;
            target.FindProperty("_footprint").vector2IntValue = footprint;
            SetCosts(target.FindProperty("_buildCost"), buildCost);
            SetCosts(target.FindProperty("_demolishCost"), demolishCost);
            target.FindProperty("_housingCapacity").intValue = 5;
            target.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(house, HousePath);
            return house;
        }

        private static void RewireBoosterTarget(string path, BuildingConfigBase target)
        {
            BoosterBuildingConfig booster = AssetDatabase.LoadAssetAtPath<BoosterBuildingConfig>(path);
            if (booster == null)
            {
                Debug.LogError(LogPrefix + "Missing booster config " + path);
                return;
            }

            SerializedObject serialized = new SerializedObject(booster);
            SerializedProperty targets = serialized.FindProperty("_targetConfigs");
            targets.arraySize = 1;
            targets.GetArrayElementAtIndex(0).objectReferenceValue = target;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void UpdateBarracks()
        {
            RecruitBuildingConfig barracks = AssetDatabase.LoadAssetAtPath<RecruitBuildingConfig>(BarracksPath);
            if (barracks == null)
            {
                Debug.LogError(LogPrefix + "Missing " + BarracksPath);
                return;
            }

            SerializedObject serialized = new SerializedObject(barracks);
            serialized.FindProperty("_maxUnits").intValue = 5;
            SetCosts(serialized.FindProperty("_buildCost"), new[]
            {
                new ResourceAmount(ResourceType.Wood, 30),
                new ResourceAmount(ResourceType.Iron, 15)
            });
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void UpdateUnitCatalog()
        {
            UnitCatalog catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(UnitCatalogPath);
            if (catalog == null)
            {
                Debug.LogError(LogPrefix + "Missing " + UnitCatalogPath);
                return;
            }

            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty units = serialized.FindProperty("_units");
            for (int i = 0; i < units.arraySize; i++)
            {
                SerializedProperty entry = units.GetArrayElementAtIndex(i);
                string id = entry.FindPropertyRelative("_id").stringValue;
                ResourceAmount[] cost;
                if (id == "melee")
                {
                    cost = new[]
                    {
                        new ResourceAmount(ResourceType.Food, 5),
                        new ResourceAmount(ResourceType.Wood, 5),
                        new ResourceAmount(ResourceType.Iron, 2)
                    };
                }
                else if (id == "archer")
                {
                    cost = new[]
                    {
                        new ResourceAmount(ResourceType.Food, 3),
                        new ResourceAmount(ResourceType.Wood, 8),
                        new ResourceAmount(ResourceType.Iron, 3)
                    };
                }
                else
                {
                    continue;
                }

                SetCosts(entry.FindPropertyRelative("_cost"), cost);
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void UpdateEconomy()
        {
            EconomyConfig economy = AssetDatabase.LoadAssetAtPath<EconomyConfig>(EconomyConfigPath);
            if (economy == null)
            {
                Debug.LogError(LogPrefix + "Missing " + EconomyConfigPath);
                return;
            }

            SerializedObject serialized = new SerializedObject(economy);
            SetCosts(serialized.FindProperty("_startingResources"), new[]
            {
                new ResourceAmount(ResourceType.Food, 200),
                new ResourceAmount(ResourceType.Wood, 200),
                new ResourceAmount(ResourceType.Iron, 100)
            });
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WireScene(string path)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);

            // Ассеты загружаются после открытия сцены: OpenScene выгружает неиспользуемые ассеты, и ссылки,
            // загруженные до него, становятся null (fake-null).
            PopulationConfig population = AssetDatabase.LoadAssetAtPath<PopulationConfig>(PopulationConfigPath);
            GameEvent populationChanged = AssetDatabase.LoadAssetAtPath<GameEvent>(PopulationChangedPath);
            HousingBuildingConfig house = AssetDatabase.LoadAssetAtPath<HousingBuildingConfig>(HousePath);
            if (population == null || populationChanged == null || house == null)
            {
                Debug.LogError(LogPrefix + path + ": population assets are missing. Run 'Population - Apply Plan A Assets' first.");
                return;
            }

            GridBootstrapper bootstrapper = FindBootstrapper(scene);
            if (bootstrapper == null)
            {
                Debug.LogError(LogPrefix + path + " has no GridBootstrapper.");
                return;
            }

            SerializedObject serialized = new SerializedObject(bootstrapper);
            SerializedProperty configProperty = serialized.FindProperty("_populationConfig");
            SerializedProperty eventProperty = serialized.FindProperty("_populationChangedEvent");
            configProperty.objectReferenceValue = population;
            eventProperty.objectReferenceValue = populationChanged;

            SerializedProperty palette = serialized.FindProperty("_buildingPalette");
            bool hasHouse = false;
            int missingIndex = -1;
            int missingCount = 0;
            for (int i = 0; i < palette.arraySize; i++)
            {
                Object entry = palette.GetArrayElementAtIndex(i).objectReferenceValue;
                if (entry == house)
                {
                    hasHouse = true;
                }

                if (entry == null)
                {
                    missingCount++;
                    missingIndex = i;
                }
            }

            if (!hasHouse)
            {
                if (missingCount != 1)
                {
                    Debug.LogError(LogPrefix + path + ": expected exactly one missing palette entry (House), found " + missingCount + ".");
                    return;
                }

                palette.GetArrayElementAtIndex(missingIndex).objectReferenceValue = house;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bootstrapper);

            Object readBackConfig = configProperty.objectReferenceValue;
            Object readBackEvent = eventProperty.objectReferenceValue;
            List<string> keptUnsaved = new List<string>();
            if (!SaveGuard.SaveScene(scene, keptUnsaved))
            {
                Debug.LogError(LogPrefix + path + " was not saved.");
                return;
            }

            Debug.Log(LogPrefix + path + " wired: population config/event assigned (readback " +
                      (readBackConfig != null ? readBackConfig.name : "null") + "/" +
                      (readBackEvent != null ? readBackEvent.name : "null") + "), House palette entry " +
                      (hasHouse ? "kept" : "replaced at " + missingIndex) + ".");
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

        private static ResourceAmount[] ReadCosts(SerializedProperty property)
        {
            var costs = new ResourceAmount[property.arraySize];
            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty entry = property.GetArrayElementAtIndex(i);
                costs[i] = new ResourceAmount(
                    (ResourceType)entry.FindPropertyRelative("_type").intValue,
                    entry.FindPropertyRelative("_amount").intValue);
            }

            return costs;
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
