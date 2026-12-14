using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Grid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Собирает главную сцену Assets/_Project/Scenes/Main.unity из Alexey2: сетка 101x101 с базой 21x21,
    // 2 дома + 2 фермы бесплатно, 5 мечников внутри и 5 лучников на южной стене, волны 6/12/20 через 60 с.
    // Повторный запуск обновляет существующую сцену, а не плодит дубликаты маркеров.
    public static class MainSceneSetup
    {
        private const string MenuPath = "Hackathon/Scenes/Main - Build Main Scene";
        private const string SourceScenePath = "Assets/_Project/Scenes/TestScenes/Alexey2.unity";
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";
        private const string GridConfigPath = "Assets/_Project/ScriptableObjects/Configs/MainGridConfig.asset";
        private const string WavesConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/MainWavesConfig.asset";
        private const string AllyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/AllyConfig.asset";
        private const string ArcherConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/ArcherConfig.asset";
        private const string EnemyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyConfig.asset";
        private const string EnemyArcherConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyArcherConfig.asset";
        private const string HouseConfigPath = "Assets/_Project/ScriptableObjects/Configs/Buildings/HouseConfig.asset";
        private const string FarmConfigPath = "Assets/_Project/ScriptableObjects/Configs/Buildings/FarmConfig.asset";

        private const int MeleeCount = 5;
        private const int ArcherCount = 1;

        // Клетки считаются от центра сетки 101x101 (центр — (50, 50)); юг — меньший Y.
        private static readonly Vector2Int MeleeSpawnCell = new Vector2Int(50, 44);
        private static readonly Vector2Int MeleeStationCell = new Vector2Int(50, 45);

        private static readonly Vector2Int[] ArcherSpawnCells =
        {
            new Vector2Int(47, 41), new Vector2Int(48, 41), new Vector2Int(49, 41),
            new Vector2Int(51, 41), new Vector2Int(52, 41)
        };

        private static readonly Vector2Int[] ArcherStationCells =
        {
            new Vector2Int(47, 39), new Vector2Int(48, 39), new Vector2Int(49, 39),
            new Vector2Int(51, 39), new Vector2Int(52, 39)
        };

        private static readonly Vector2Int[] StartingBuildingCells =
        {
            new Vector2Int(45, 45), new Vector2Int(55, 45), new Vector2Int(45, 55), new Vector2Int(55, 55)
        };

        [MenuItem(MenuPath)]
        public static void Build()
        {
            if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(MainScenePath))
            {
                if (!AssetDatabase.CopyAsset(SourceScenePath, MainScenePath))
                {
                    Debug.LogError($"MainSceneSetup: could not copy {SourceScenePath} to {MainScenePath}.");
                    return;
                }

                AssetDatabase.Refresh();
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Scene scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            GridConfig gridConfig = LoadOrCreateGridConfig();
            CombatUnitConfig allyConfig = LoadRequired<CombatUnitConfig>(AllyConfigPath);
            CombatUnitConfig archerConfig = LoadRequired<CombatUnitConfig>(ArcherConfigPath);
            CombatUnitConfig enemyConfig = LoadRequired<CombatUnitConfig>(EnemyConfigPath);
            CombatUnitConfig enemyArcherConfig = LoadRequired<CombatUnitConfig>(EnemyArcherConfigPath);
            BuildingConfigBase houseConfig = LoadRequired<BuildingConfigBase>(HouseConfigPath);
            BuildingConfigBase farmConfig = LoadRequired<BuildingConfigBase>(FarmConfigPath);
            if (allyConfig == null || archerConfig == null || enemyConfig == null || enemyArcherConfig == null
                || houseConfig == null || farmConfig == null)
            {
                return;
            }

            CombatWaveConfig wavesConfig = LoadOrCreateWavesConfig(enemyConfig, enemyArcherConfig);

            GridBootstrapper gridBootstrapper = Object.FindFirstObjectByType<GridBootstrapper>();
            CombatBootstrapper combatBootstrapper = Object.FindFirstObjectByType<CombatBootstrapper>();
            if (gridBootstrapper == null || combatBootstrapper == null)
            {
                Debug.LogError("MainSceneSetup: the copied scene has no GridBootstrapper or CombatBootstrapper.");
                return;
            }

            ApplyGridConfig(gridBootstrapper, gridConfig);
            ApplyStartingBuildings(gridBootstrapper, houseConfig, farmConfig);
            ApplyWaves(combatBootstrapper, wavesConfig);

            Transform enemyRoot = ClearAndEnsureChild(combatBootstrapper.transform, "Точки врагов");
            Transform allyRoot = ClearAndEnsureChild(combatBootstrapper.transform, "Точки союзников");
            Transform stationRoot = ClearAndEnsureChild(combatBootstrapper.transform, "Станции союзников");
            BuildAllies(combatBootstrapper, allyRoot, stationRoot, gridConfig, allyConfig, archerConfig);

            EnsureFieldVisual();
            EnsureCameraFarClip();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EnsureBuildSettingsEntry();
            AssetDatabase.SaveAssets();
            Debug.Log("MainSceneSetup: Main.unity rebuilt (101x101 grid, 21x21 base, 2 houses + 2 farms, 5 melee + 5 wall archers).");
        }

        private static GridConfig LoadOrCreateGridConfig()
        {
            GridConfig config = AssetDatabase.LoadAssetAtPath<GridConfig>(GridConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GridConfig>();
                AssetDatabase.CreateAsset(config, GridConfigPath);
            }

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 101;
            serialized.FindProperty("_height").intValue = 101;
            serialized.FindProperty("_cellSize").floatValue = 3f;
            serialized.FindProperty("_townHallSize").vector2IntValue = new Vector2Int(3, 3);
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(21, 21);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 3;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            return config;
        }

        private static CombatWaveConfig LoadOrCreateWavesConfig(CombatUnitConfig enemyConfig, CombatUnitConfig enemyArcherConfig)
        {
            CombatWaveConfig config = AssetDatabase.LoadAssetAtPath<CombatWaveConfig>(WavesConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<CombatWaveConfig>();
                AssetDatabase.CreateAsset(config, WavesConfigPath);
            }

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_timeToFirstWave").floatValue = 60f;
            serialized.FindProperty("_intervalBetweenWaves").floatValue = 60f;

            SerializedProperty waves = serialized.FindProperty("_waves");
            waves.arraySize = 3;
            SetWave(waves.GetArrayElementAtIndex(0), enemyConfig, 6, null, 0);
            SetWave(waves.GetArrayElementAtIndex(1), enemyConfig, 6, enemyArcherConfig, 6);
            SetWave(waves.GetArrayElementAtIndex(2), enemyConfig, 10, enemyArcherConfig, 10);

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(config);
            return config;
        }

        private static void SetWave(SerializedProperty wave, CombatUnitConfig first, int firstCount,
            CombatUnitConfig second, int secondCount)
        {
            SerializedProperty enemies = wave.FindPropertyRelative("_enemies");
            bool hasSecond = second != null && secondCount > 0;
            enemies.arraySize = hasSecond ? 2 : 1;

            SerializedProperty firstEnemy = enemies.GetArrayElementAtIndex(0);
            firstEnemy.FindPropertyRelative("_unitConfig").objectReferenceValue = first;
            firstEnemy.FindPropertyRelative("_count").intValue = firstCount;

            if (hasSecond)
            {
                SerializedProperty secondEnemy = enemies.GetArrayElementAtIndex(1);
                secondEnemy.FindPropertyRelative("_unitConfig").objectReferenceValue = second;
                secondEnemy.FindPropertyRelative("_count").intValue = secondCount;
            }
        }

        private static void ApplyGridConfig(GridBootstrapper gridBootstrapper, GridConfig gridConfig)
        {
            SerializedObject serialized = new SerializedObject(gridBootstrapper);
            serialized.FindProperty("_config").objectReferenceValue = gridConfig;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gridBootstrapper);

            // GridDebugView держит собственную ссылку на конфиг — без неё гизмо рисуют старую сетку.
            GridDebugView debugView = Object.FindFirstObjectByType<GridDebugView>();
            if (debugView == null)
            {
                return;
            }

            SerializedObject debugSerialized = new SerializedObject(debugView);
            SerializedProperty debugConfig = debugSerialized.FindProperty("_config");
            if (debugConfig != null)
            {
                debugConfig.objectReferenceValue = gridConfig;
                debugSerialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(debugView);
            }
        }

        private static void ApplyStartingBuildings(GridBootstrapper gridBootstrapper,
            BuildingConfigBase houseConfig, BuildingConfigBase farmConfig)
        {
            SerializedObject serialized = new SerializedObject(gridBootstrapper);
            SerializedProperty starting = serialized.FindProperty("_startingBuildings");
            starting.arraySize = StartingBuildingCells.Length;
            for (int i = 0; i < StartingBuildingCells.Length; i++)
            {
                SerializedProperty element = starting.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_config").objectReferenceValue = i < 2 ? houseConfig : farmConfig;
                element.FindPropertyRelative("_cell").vector2IntValue = StartingBuildingCells[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(gridBootstrapper);
        }

        private static void ApplyWaves(CombatBootstrapper combatBootstrapper, CombatWaveConfig wavesConfig)
        {
            SerializedObject serialized = new SerializedObject(combatBootstrapper);
            serialized.FindProperty("_waveConfig").objectReferenceValue = wavesConfig;
            serialized.FindProperty("_enemySpawnPoints").arraySize = 0;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(combatBootstrapper);
        }

        private static void BuildAllies(CombatBootstrapper combatBootstrapper, Transform allyRoot, Transform stationRoot,
            GridConfig gridConfig, CombatUnitConfig allyConfig, CombatUnitConfig archerConfig)
        {
            var points = new List<ArmyPoint>();
            var stations = new List<Transform>();

            points.Add(CreateArmyPoint(allyRoot, "Точка союзников 1 (мечники)",
                CellToWorld(gridConfig, MeleeSpawnCell), allyConfig, MeleeCount));
            stations.Add(CreateMarker(stationRoot, "Станция союзников 1 (мечники)",
                CellToWorld(gridConfig, MeleeStationCell)));

            for (int i = 0; i < ArcherStationCells.Length; i++)
            {
                int number = i + 2;
                points.Add(CreateArmyPoint(allyRoot, $"Точка союзников {number} (лучник)",
                    CellToWorld(gridConfig, ArcherSpawnCells[i]), archerConfig, ArcherCount));
                stations.Add(CreateMarker(stationRoot, $"Станция союзников {number} (лучник)",
                    CellToWorld(gridConfig, ArcherStationCells[i])));
            }

            SerializedObject serialized = new SerializedObject(combatBootstrapper);
            SerializedProperty spawnProperty = serialized.FindProperty("_allySpawnPoints");
            spawnProperty.arraySize = points.Count;
            for (int i = 0; i < points.Count; i++)
            {
                spawnProperty.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            }

            SerializedProperty stationProperty = serialized.FindProperty("_allyStationPoints");
            stationProperty.arraySize = stations.Count;
            for (int i = 0; i < stations.Count; i++)
            {
                stationProperty.GetArrayElementAtIndex(i).objectReferenceValue = stations[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(combatBootstrapper);
        }

        private static ArmyPoint CreateArmyPoint(Transform parent, string name, Vector3 position,
            CombatUnitConfig config, int count)
        {
            GameObject marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.position = position;
            ArmyPoint point = marker.AddComponent<ArmyPoint>();

            SerializedObject serialized = new SerializedObject(point);
            serialized.FindProperty("_unitConfig").objectReferenceValue = config;
            serialized.FindProperty("_unitCount").intValue = count;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return point;
        }

        private static Transform CreateMarker(Transform parent, string name, Vector3 position)
        {
            GameObject marker = new GameObject(name);
            marker.transform.SetParent(parent, false);
            marker.transform.position = position;
            return marker.transform;
        }

        private static Transform ClearAndEnsureChild(Transform parent, string name)
        {
            Transform root = parent.Find(name);
            if (root == null)
            {
                GameObject created = new GameObject(name);
                created.transform.SetParent(parent, false);
                root = created.transform;
            }

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(root.GetChild(i).gameObject);
            }

            return root;
        }

        private static Vector3 CellToWorld(GridConfig config, Vector2Int cell)
        {
            Vector2Int center = new Vector2Int((config.Width - 1) / 2, (config.Height - 1) / 2);
            return new Vector3((cell.x - center.x) * config.CellSize, 0f, (cell.y - center.y) * config.CellSize);
        }

        private static void EnsureFieldVisual()
        {
            GridFloorView floorView = Object.FindFirstObjectByType<GridFloorView>();
            if (floorView == null)
            {
                return;
            }

            Transform field = floorView.transform.Find("FieldQuad");
            if (field == null)
            {
                return;
            }

            SerializedObject serialized = new SerializedObject(floorView);
            SerializedProperty fieldProperty = serialized.FindProperty("_fieldVisual");
            if (fieldProperty != null && fieldProperty.objectReferenceValue == null)
            {
                fieldProperty.objectReferenceValue = field;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(floorView);
            }
        }

        private static void EnsureCameraFarClip()
        {
            Camera camera = Object.FindFirstObjectByType<Camera>();
            if (camera == null || camera.farClipPlane >= 2500f)
            {
                return;
            }

            camera.farClipPlane = 2500f;
            EditorUtility.SetDirty(camera);
        }

        private static void EnsureBuildSettingsEntry()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(scene => scene.path == MainScenePath);
            scenes.Insert(0, new EditorBuildSettingsScene(MainScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static T LoadRequired<T>(string path)
            where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                Debug.LogError($"MainSceneSetup: required asset not found at {path}.");
            }

            return asset;
        }
    }
}
