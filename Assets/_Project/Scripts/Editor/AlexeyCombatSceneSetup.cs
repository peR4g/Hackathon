using System;
using System.Collections.Generic;
using Hackathon.Combat;
using Hackathon.Grid;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Вторая личная тестовая сцена Алексея: копия Alexey.unity (сетка, стены с воротами, камера, экономика,
    // HUD) плюс бой Максима на той же сетке. Кольцевые ворота боёвка берёт сама из
    // GridBootstrapper.Walls.Gates, поэтому маркеров ворот и запретных зон здесь нет: стены — наши.
    // Повторный запуск безопасен: корень и маркеры находятся по имени, позиции и привязки обновляются.
    // YAML сцены руками не правим (AGENTS.md) — только через этот инструмент.
    public static class AlexeyCombatSceneSetup
    {
        private const string MenuPath = "Hackathon/Scenes/Alexey 2 - Build Combat Test Scene";
        private const string LogPrefix = "[AlexeyCombatSceneSetup] ";

        private const string SourceScenePath = "Assets/_Project/Scenes/TestScenes/Alexey.unity";
        private const string TargetScenePath = "Assets/_Project/Scenes/TestScenes/Alexey2.unity";

        private const string GridViewName = "GridView";
        private const string CombatRootName = "CombatBootstrapper";
        private const string EnemyGroupName = "Точки врагов";
        private const string AllyGroupName = "Точки союзников";
        private const string StationGroupName = "Станции союзников";
        private const string ForbiddenGroupName = "Запретные зоны";

        private const string EnemyActionPath = "Assets/_Project/ScriptableObjects/Configs/Combat/AttackPointAction.asset";
        private const string AllyActionPath = "Assets/_Project/ScriptableObjects/Configs/Combat/GuardStationAction.asset";
        private const string ArcherActionPath = "Assets/_Project/ScriptableObjects/Configs/Combat/ShootFromStationAction.asset";
        private const string UnitDiedEventPath = "Assets/_Project/ScriptableObjects/Events/Combat/UnitDiedEvent.asset";
        private const string UnitCatalogPath = "Assets/_Project/ScriptableObjects/Configs/Combat/UnitCatalog.asset";
        private const string EnemyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyConfig.asset";
        private const string EnemyArcherConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyArcherConfig.asset";
        private const string AllyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/AllyConfig.asset";
        private const string RecruitPanelPrefabPath = "Assets/_Project/UI/Prefabs/RecruitPanel.prefab";
        private const string RecruitPanelRootName = "RecruitPanel";

        // Раскладка задана в КЛЕТКАХ от центра (как при CellSize 1): мировые позиции получаются
        // умножением на CellSize, поэтому размер клетки можно менять без переписывания координат.
        // Внутренняя зона — 12 клеток, кольца стен — 13/15, коридор юнитов — 14. Враги стоят снаружи
        // внешнего кольца, союзники — внутри, станции — в коридоре у ворот, чтобы врагам приходилось
        // ломать ворота на кольцах.
        private static readonly MarkerSpec[] EnemyPoints =
        {
            new MarkerSpec("Точка врага 1", new Vector3(0f, 0.5f, 22f), EnemyConfigPath, 5),
            new MarkerSpec("Точка врага 2", new Vector3(22f, 0.5f, 0f), EnemyConfigPath, 5),
            new MarkerSpec("Точка врага 3", new Vector3(0f, 0.5f, -22f), EnemyConfigPath, 5),
            new MarkerSpec("Точка врага 4", new Vector3(8f, 0.5f, 26f), EnemyArcherConfigPath, 5),
        };

        private static readonly MarkerSpec[] AllyPoints =
        {
            new MarkerSpec("Точка союзника 1", new Vector3(0f, 0.5f, 8f), AllyConfigPath, 5),
            new MarkerSpec("Точка союзника 2", new Vector3(-8f, 0.5f, 0f), AllyConfigPath, 5),
            new MarkerSpec("Точка союзника 3", new Vector3(8f, 0.5f, 0f), AllyConfigPath, 5),
        };

        private static readonly MarkerSpec[] AllyStations =
        {
            new MarkerSpec("Станция 1", new Vector3(0f, 0.5f, 14f), null, 0),
            new MarkerSpec("Станция 2", new Vector3(-14f, 0.5f, 0f), null, 0),
            new MarkerSpec("Станция 3", new Vector3(14f, 0.5f, 0f), null, 0),
        };

        [MenuItem(MenuPath)]
        public static void BuildScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!AssetDatabase.AssetPathExists(TargetScenePath))
            {
                // сцену-источник нельзя копировать открытой: сначала закрываем её пустой сценой
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!AssetDatabase.CopyAsset(SourceScenePath, TargetScenePath))
                {
                    Debug.LogError(LogPrefix + "Cannot copy " + SourceScenePath + " to " + TargetScenePath + ".");
                    return;
                }

                AssetDatabase.Refresh();
            }

            Scene scene = SceneManager.GetSceneByPath(TargetScenePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            List<string> report = new List<string>();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Build Alexey 2 Combat Scene");
            try
            {
                Build(scene, report);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.LogError(LogPrefix + "Setup failed, the scene is left unsaved: " + exception.Message);
                return;
            }

            Undo.CollapseUndoOperations(undoGroup);
            if (!SaveGuard.SaveScene(scene, new List<string>()))
            {
                Debug.LogError(LogPrefix + "The scene was not saved:\n" + string.Join("\n", report));
                return;
            }

            Debug.Log(LogPrefix + "Done, " + scene.name + " is saved.\n" + string.Join("\n", report));
        }

        private static void Build(Scene scene, List<string> report)
        {
            GameObject gridView = FindRoot(scene, GridViewName);
            GridBootstrapper gridBootstrapper = gridView != null ? gridView.GetComponent<GridBootstrapper>() : null;
            if (gridBootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{GridViewName}' with a GridBootstrapper.");
            }

            GridConfig gridConfig = GetGridConfig(gridBootstrapper);
            float cellSize = gridConfig.CellSize;
            Vector2Int centerCell = new Vector2Int(gridConfig.Width / 2, gridConfig.Height / 2);

            GameObject combatRoot = FindRoot(scene, CombatRootName);
            if (combatRoot == null)
            {
                combatRoot = new GameObject(CombatRootName);
                SceneManager.MoveGameObjectToScene(combatRoot, scene);
                Undo.RegisterCreatedObjectUndo(combatRoot, "Create CombatBootstrapper");
                report.Add("Корень CombatBootstrapper создан.");
            }
            else
            {
                report.Add("Корень CombatBootstrapper уже был — обновляю.");
            }

            CombatBootstrapper bootstrapper = combatRoot.GetComponent<CombatBootstrapper>();
            if (bootstrapper == null)
            {
                bootstrapper = combatRoot.AddComponent<CombatBootstrapper>();
            }

            SetReference(bootstrapper, "_enemyAction", LoadAsset<AttackPointActionSO>(EnemyActionPath));
            SetReference(bootstrapper, "_allyAction", LoadAsset<UnitActionSO>(AllyActionPath));
            SetReference(bootstrapper, "_archerAction", LoadAsset<UnitActionSO>(ArcherActionPath));
            SetReference(bootstrapper, "_unitDiedEvent", LoadAsset<UnitDiedEvent>(UnitDiedEventPath));
            SetReference(bootstrapper, "_unitCatalog", LoadAsset<UnitCatalog>(UnitCatalogPath));
            SetReference(bootstrapper, "_gridBootstrapper", gridBootstrapper);

            Transform enemyGroup = FindOrCreateGroup(combatRoot, EnemyGroupName);
            Transform allyGroup = FindOrCreateGroup(combatRoot, AllyGroupName);
            Transform stationGroup = FindOrCreateGroup(combatRoot, StationGroupName);
            FindOrCreateGroup(combatRoot, ForbiddenGroupName); // пустая: стены в этой сцене настоящие

            ArmyPoint[] enemies = CreateArmyPoints(enemyGroup, EnemyPoints, cellSize, centerCell);
            ArmyPoint[] allies = CreateArmyPoints(allyGroup, AllyPoints, cellSize, centerCell);
            Transform[] stations = CreateStationMarkers(stationGroup, AllyStations, cellSize, centerCell);

            SetArray(bootstrapper, "_enemySpawnPoints", enemies);
            SetArray(bootstrapper, "_allySpawnPoints", allies);
            SetArray(bootstrapper, "_allyStationPoints", stations);
            SetArray(bootstrapper, "_forbiddenZones", Array.Empty<UnityEngine.Object>());
            SetArray(bootstrapper, "_gateMarkers", Array.Empty<UnityEngine.Object>());

            EnsureRecruitPanel(scene, bootstrapper, report);
            ValidateMarkers(gridBootstrapper, enemies, allies, stations, report);
            report.Add("Ворота не маркируются: кольцевые ворота WallSystem боёвка регистрирует через GridBootstrapper.Walls.Gates.");
        }

        private static ArmyPoint[] CreateArmyPoints(
            Transform group, MarkerSpec[] specs, float cellSize, Vector2Int centerCell)
        {
            var points = new ArmyPoint[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                MarkerSpec spec = specs[i];
                GameObject marker = FindOrCreateChild(group, spec.Name);
                marker.transform.position = new Vector3(
                    spec.Position.x * cellSize, spec.Position.y, spec.Position.z * cellSize);
                SetMarkerCells(
                    marker,
                    centerCell + new Vector2Int(Mathf.RoundToInt(spec.Position.x), Mathf.RoundToInt(spec.Position.z)),
                    Vector3Int.one);
                ArmyPoint point = marker.GetComponent<ArmyPoint>();
                if (point == null)
                {
                    point = marker.AddComponent<ArmyPoint>();
                }

                SetReference(point, "_unitConfig", LoadAsset<CombatUnitConfig>(spec.ConfigPath));
                SetInteger(point, "_unitCount", spec.UnitCount);
                points[i] = point;
            }

            return points;
        }

        private static Transform[] CreateStationMarkers(
            Transform group, MarkerSpec[] specs, float cellSize, Vector2Int centerCell)
        {
            var markers = new Transform[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                MarkerSpec spec = specs[i];
                GameObject marker = FindOrCreateChild(group, spec.Name);
                marker.transform.position = new Vector3(
                    spec.Position.x * cellSize, spec.Position.y, spec.Position.z * cellSize);
                SetMarkerCells(
                    marker,
                    centerCell + new Vector2Int(Mathf.RoundToInt(spec.Position.x), Mathf.RoundToInt(spec.Position.z)),
                    Vector3Int.one);
                markers[i] = marker.transform;
            }

            return markers;
        }

        // Маркер помнит свои клетки: при смене CellSize CombatBootstrapper сам пересчитает его transform.
        private static void SetMarkerCells(GameObject marker, Vector2Int minCell, Vector3Int sizeCells)
        {
            CombatGridMarker cells = marker.GetComponent<CombatGridMarker>();
            if (cells == null)
            {
                cells = Undo.AddComponent<CombatGridMarker>(marker);
            }
            else
            {
                Undo.RecordObject(cells, "Set Marker Cells");
            }

            cells.SetCells(minCell, sizeCells);
        }

        // Панель найма — префаб в сцене; рантайм-UI не создаём (правило UI).
        private static void EnsureRecruitPanel(Scene scene, CombatBootstrapper bootstrapper, List<string> report)
        {
            GameObject panelRoot = FindRoot(scene, RecruitPanelRootName);
            if (panelRoot == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RecruitPanelPrefabPath);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"Missing prefab {RecruitPanelPrefabPath}.");
                }

                panelRoot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                report.Add("RecruitPanel добавлен из префаба.");
            }
            else
            {
                report.Add("RecruitPanel уже стоит в сцене.");
            }

            RecruitPanelView view = panelRoot.GetComponent<RecruitPanelView>();
            if (view == null)
            {
                throw new InvalidOperationException($"'{RecruitPanelRootName}' has no RecruitPanelView.");
            }

            SetReference(bootstrapper, "_recruitPanel", view);
            report.Add("RecruitPanel привязан к CombatBootstrapper.");
        }

        // Проверяет маркеры той же временной сеткой, что создаст GridBootstrapper в Play: клетки спавна
        // проходимы, клетки станций разрешают юнитов и не совпадают. Иначе сцена не сохраняется.
        private static void ValidateMarkers(
            GridBootstrapper gridBootstrapper,
            ArmyPoint[] enemies,
            ArmyPoint[] allies,
            Transform[] stations,
            List<string> report)
        {
            GridConfig config = GetGridConfig(gridBootstrapper);
            GridSystem grid = new GridSystem(config);
            CombatDeployment deployment = new CombatDeployment(grid);
            try
            {
                for (int i = 0; i < enemies.Length; i++)
                {
                    ValidateSpawnCell(deployment, grid, enemies[i].transform, "Точка врага", outsideWalls: true, report);
                }

                for (int i = 0; i < allies.Length; i++)
                {
                    ValidateSpawnCell(deployment, grid, allies[i].transform, "Точка союзника", outsideWalls: false, report);
                }

                var usedCells = new HashSet<Vector2Int>();
                for (int i = 0; i < stations.Length; i++)
                {
                    if (!deployment.TryGetCellPosition(stations[i].position, out Vector2Int cell, out _))
                    {
                        throw new InvalidOperationException($"Станция {stations[i].name} стоит за пределами карты.");
                    }

                    if (!grid.Layout.UnitCorridorRect.Contains(cell))
                    {
                        throw new InvalidOperationException(
                            $"Станция {stations[i].name} в клетке {cell} вне коридора юнитов {grid.Layout.UnitCorridorRect}.");
                    }

                    if (!deployment.CanPlaceStation(cell))
                    {
                        throw new InvalidOperationException(
                            $"Станция {stations[i].name} в клетке {cell} не разрешает юнитов (стена, постройка или зона).");
                    }

                    if (!usedCells.Add(cell))
                    {
                        throw new InvalidOperationException($"Две станции делят клетку {cell}.");
                    }

                    report.Add($"{stations[i].name}: клетка {cell} (станция).");
                }
            }
            finally
            {
                deployment.Dispose();
                grid.Dispose();
            }
        }

        private static void ValidateSpawnCell(
            CombatDeployment deployment, GridSystem grid, Transform marker, string role, bool outsideWalls, List<string> report)
        {
            if (!deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out _))
            {
                throw new InvalidOperationException($"{role} {marker.name} стоит за пределами карты.");
            }

            if (outsideWalls && grid.Layout.OuterWallRect.Contains(cell))
            {
                throw new InvalidOperationException(
                    $"{role} {marker.name} в клетке {cell} внутри стен: враг должен стоять снаружи внешнего кольца.");
            }

            if (!outsideWalls && !grid.Layout.InnerZoneRect.Contains(cell))
            {
                throw new InvalidOperationException(
                    $"{role} {marker.name} в клетке {cell} вне внутренней зоны {grid.Layout.InnerZoneRect}.");
            }

            if (!deployment.IsWalkable(cell))
            {
                throw new InvalidOperationException($"{role} {marker.name} в клетке {cell} непроходима (стена или зона).");
            }

            report.Add($"{marker.name}: клетка {cell}.");
        }

        private static GridConfig GetGridConfig(GridBootstrapper gridBootstrapper)
        {
            SerializedObject serialized = new SerializedObject(gridBootstrapper);
            SerializedProperty property = serialized.FindProperty("_config");
            GridConfig config = property != null ? property.objectReferenceValue as GridConfig : null;
            if (config == null)
            {
                throw new InvalidOperationException("GridBootstrapper has no GridConfig assigned.");
            }

            return config;
        }

        private static Transform FindOrCreateGroup(GameObject root, string name)
        {
            GameObject group = FindOrCreateChild(root.transform, name);
            return group.transform;
        }

        private static GameObject FindOrCreateChild(Transform parent, string name)
        {
            Transform existing = parent.Find(name);
            if (existing != null)
            {
                return existing.gameObject;
            }

            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(child, "Create " + name);
            return child;
        }

        private static T LoadAsset<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new InvalidOperationException($"Missing asset {path}.");
            }

            return asset;
        }

        private static void SetReference(UnityEngine.Object owner, string propertyName, UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"{owner.GetType().Name} has no serialized field '{propertyName}'.");
            }

            property.objectReferenceValue = value;
            serialized.ApplyModifiedProperties();
        }

        private static void SetInteger(UnityEngine.Object owner, string propertyName, int value)
        {
            SerializedObject serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"{owner.GetType().Name} has no serialized field '{propertyName}'.");
            }

            property.intValue = value;
            serialized.ApplyModifiedProperties();
        }

        private static void SetArray(UnityEngine.Object owner, string propertyName, UnityEngine.Object[] values)
        {
            SerializedObject serialized = new SerializedObject(owner);
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"{owner.GetType().Name} has no serialized field '{propertyName}'.");
            }

            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serialized.ApplyModifiedProperties();
        }

        private static GameObject FindRoot(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == name)
                {
                    return root;
                }
            }

            return null;
        }

        private readonly struct MarkerSpec
        {
            public MarkerSpec(string name, Vector3 position, string configPath, int unitCount)
            {
                Name = name;
                Position = position;
                ConfigPath = configPath;
                UnitCount = unitCount;
            }

            public string Name { get; }
            public Vector3 Position { get; }
            public string ConfigPath { get; }
            public int UnitCount { get; }
        }
    }
}
