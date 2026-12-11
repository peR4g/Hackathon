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
    // Копирует грид из Alexey.unity в MaksimScene (GridView, камера, BuildingsRoot, WallsRoot) и привязывает
    // расстановку боёвки к сетке; вторым пунктом меню замыкает базу стенами с воротами.
    // YAML сцены руками не правим (AGENTS.md) — только через этот инструмент.
    // Повторный запуск безопасен: грид и маркёры не дублируются, обновляются только привязка и положение маркёров.
    // Отчёт пишется в консоль (без модальных окон, чтобы инструмент можно было запускать извне, через MCP).
    public static class MaksimSceneGridSetup
    {
        private const string MenuPath = "Hackathon/Scenes/Maksim Scene - Copy Grid From Alexey";
        private const string EncloseMenuPath = "Hackathon/Scenes/Maksim Scene - Enclose Base With Gates";
        private const string LogPrefix = "[MaksimSceneGridSetup] ";

        private const string SourceScenePath = "Assets/_Project/Scenes/TestScenes/Alexey.unity";
        private const string TargetScenePath = "Assets/_Project/Scenes/TestScenes/MaksimScene.unity";

        // корни сцены-источника, из которых состоит грид
        private const string GridViewName = "GridView";
        private const string BuildingsRootName = "BuildingsRoot";
        private const string WallsRootName = "WallsRoot";
        private const string GridCameraName = "MainCamera";

        private const string TargetCombatRootName = "CombatBootstrapper";
        private const string OldCameraName = "Main Camera";

        // папки маркёров под CombatBootstrapper — в них лежат маркёры для полей боёвки
        private const string ForbiddenZoneGroup = "Запретные зоны";
        private const string GateGroup = "Ворота";
        private const string EnemySpawnGroup = "Точки врагов";
        private const string AllySpawnGroup = "Точки союзников";
        private const string AllyStationGroup = "Станции союзников";

        // конфиги типов юнитов, которые ставятся на точки армии
        private const string EnemyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyConfig.asset";
        private const string AllyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/AllyConfig.asset";

        // сколько колец клеток обходить, если маркёр стоит там, где сетка его не принимает
        private const int NearestCellSearchRadius = 4;

        // Периметр базы: стены x = ±5 при z от −5 до 4, юг z = −5, север z = 4 (север идёт по z = 4, а не по 3:
        // на z = 3 стоят точки появления союзников). Ворота — по одному навстречу каждой армии врагов, в достроенных
        // участках стен, поэтому «Стена 1–3» не меняются. Существующие маркёры не трогаются.
        // Собирается заново на каждый запуск: статического состояния редакторский инструмент не держит.
        private static MarkerLayout[] CreatePerimeterLayout()
        {
            return new[]
            {
                new MarkerLayout("Стена 4", ForbiddenZoneGroup, new Vector3(-4.5f, 0.5f, -5f), new Vector3(2f, 1f, 1f)),
                new MarkerLayout("Стена 5", ForbiddenZoneGroup, new Vector3(5f, 0.5f, -5f), new Vector3(2f, 1f, 1f)),
                new MarkerLayout("Стена 6", ForbiddenZoneGroup, new Vector3(-5f, 0.5f, -3f), new Vector3(1f, 1f, 3f)),
                new MarkerLayout("Стена 7", ForbiddenZoneGroup, new Vector3(5f, 0.5f, -3f), new Vector3(1f, 1f, 3f)),
                new MarkerLayout("Стена 8", ForbiddenZoneGroup, new Vector3(0f, 0.5f, 4f), new Vector3(11f, 1f, 1f)),
                new MarkerLayout("Ворота 1", GateGroup, new Vector3(-5f, 0.5f, -1f), Vector3.one), // запад
                new MarkerLayout("Ворота 2", GateGroup, new Vector3(5f, 0.5f, -1f), Vector3.one),  // восток
                new MarkerLayout("Ворота 3", GateGroup, new Vector3(3.5f, 0.5f, -5f), Vector3.one), // юг
            };
        }

        private readonly struct MarkerLayout
        {
            public MarkerLayout(string name, string group, Vector3 position, Vector3 scale)
            {
                Name = name;
                Group = group;
                Position = position;
                Scale = scale;
            }

            public string Name { get; }
            public string Group { get; }
            public Vector3 Position { get; }
            public Vector3 Scale { get; }
        }

        [MenuItem(MenuPath)]
        public static void CopyGridFromAlexeyScene()
        {
            RunSetup("Copy Grid From Alexey Scene", (target, report) =>
            {
                CopyGridRoots(target, report);
                ReplaceOldCamera(target, report);
                SnapCombatMarkers(target, report);
            });
        }

        // Замыкает базу стенами с воротами: создаёт недостающие маркёры периметра и привязывает всё к сетке.
        [MenuItem(EncloseMenuPath)]
        public static void EncloseBaseWithGates()
        {
            RunSetup("Enclose Base With Gates", (target, report) =>
            {
                CreatePerimeterMarkers(target, report);
                SnapCombatMarkers(target, report);
            });
        }

        // Общая часть обоих пунктов меню: открывает сцену, выполняет настройку одной группой Undo и сохраняет результат.
        private static void RunSetup(string undoName, Action<Scene, List<string>> setup)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            Scene target = SceneManager.GetSceneByPath(TargetScenePath);
            if (!IsLoaded(target))
            {
                // переключение сцен сбросило бы несохранённые правки — сначала предлагаем их сохранить
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return;
                }

                target = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Single);
            }

            List<string> report = new List<string>();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName(undoName);
            try
            {
                setup(target, report);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.LogError(LogPrefix + "Setup failed, the scene is left unsaved: " + exception.Message);
                return;
            }

            Undo.CollapseUndoOperations(undoGroup);

            // вместе со сценой Unity записывает и другие изменённые (dirty) ассеты проекта — как Ctrl+S в редакторе
            if (!EditorSceneManager.SaveScene(target))
            {
                Debug.LogError(LogPrefix + "The scene was not saved:\n" + string.Join("\n", report));
                return;
            }

            Debug.Log(LogPrefix + "Done, " + target.name + " is saved.");
            foreach (string line in report)
            {
                if (line.StartsWith("⚠"))
                {
                    Debug.LogWarning(LogPrefix + line);
                }
                else
                {
                    Debug.Log(LogPrefix + line);
                }
            }
        }

        private static bool IsLoaded(Scene scene)
        {
            return scene.IsValid() && scene.isLoaded;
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

        // ---------- Копирование грида ----------

        private static void CopyGridRoots(Scene target, List<string> report)
        {
            if (IsLoaded(SceneManager.GetSceneByPath(SourceScenePath)))
            {
                throw new InvalidOperationException(
                    "Alexey.unity is open in the editor. Close it and run the tool again: the copy moves its grid objects out of it.");
            }

            List<string> missing = new List<string>();
            foreach (string rootName in new[] { GridViewName, GridCameraName, BuildingsRootName, WallsRootName })
            {
                if (FindRoot(target, rootName) == null)
                {
                    missing.Add(rootName);
                }
            }

            if (missing.Count == 0)
            {
                report.Add("Грид уже на месте — копирование пропущено.");
                return;
            }

            Scene source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (string rootName in missing)
                {
                    GameObject root = FindRoot(source, rootName);
                    if (root == null)
                    {
                        throw new InvalidOperationException($"{SourceScenePath} has no root '{rootName}'.");
                    }

                    if (rootName == GridViewName)
                    {
                        ReattachEmbeddedObjects(root);
                    }

                    SceneManager.MoveGameObjectToScene(root, target);
                    Undo.RegisterCreatedObjectUndo(root, "Copy Grid From Alexey Scene");
                    report.Add("Скопирован «" + rootName + "».");
                }
            }
            finally
            {
                EditorSceneManager.CloseScene(source, true); // без сохранения: Alexey.unity остаётся нетронутой
            }
        }

        // Объекты, «вшитые» в сцену-источник (не ассеты), закрываются вместе с ней — ссылки на них потерялись бы.
        // В Alexey.unity такой объект один: PhysicsMaterial коллайдера пола. Для него создаётся копия
        // в целевой сцене; любой другой вшитый объект попадёт в предупреждение.
        private static void ReattachEmbeddedObjects(GameObject gridView)
        {
            foreach (UnityEngine.Object dependency in EditorUtility.CollectDependencies(new UnityEngine.Object[] { gridView }))
            {
                bool embedded = dependency != null
                    && !EditorUtility.IsPersistent(dependency)
                    && !(dependency is GameObject)
                    && !(dependency is Component);
                if (!embedded)
                {
                    continue;
                }

                PhysicsMaterial physicsMaterial = dependency as PhysicsMaterial;
                if (physicsMaterial == null)
                {
                    Debug.LogWarning(LogPrefix
                        + $"'{gridView.name}' references an object embedded in the source scene ({dependency.GetType().Name} '{dependency.name}'); its reference is lost after the copy.");
                    continue;
                }

                foreach (Collider collider in gridView.GetComponentsInChildren<Collider>(true))
                {
                    if (collider.sharedMaterial == physicsMaterial)
                    {
                        collider.sharedMaterial = UnityEngine.Object.Instantiate(physicsMaterial);
                    }
                }
            }
        }

        // Камера грида приходит из Alexey.unity вместе с управлением. Старая «Main Camera» смотрит в горизонт
        // и даёт вторую камеру с тегом MainCamera — её убираем, AudioListener переносим на камеру грида.
        private static void ReplaceOldCamera(Scene target, List<string> report)
        {
            GameObject gridCamera = FindRoot(target, GridCameraName);
            GameObject oldCamera = FindRoot(target, OldCameraName);
            if (gridCamera == null || oldCamera == null)
            {
                return;
            }

            if (oldCamera.GetComponent<AudioListener>() != null && gridCamera.GetComponent<AudioListener>() == null)
            {
                Undo.AddComponent<AudioListener>(gridCamera);
            }

            Undo.DestroyObjectImmediate(oldCamera);
            report.Add("Старая «" + OldCameraName + "» удалена; AudioListener перенесён на «" + GridCameraName + "».");
        }

        // ---------- Расстановка боёвки на сетке ----------

        private static void SnapCombatMarkers(Scene target, List<string> report)
        {
            GameObject combatRoot = FindRoot(target, TargetCombatRootName);
            GameObject gridView = FindRoot(target, GridViewName);
            CombatBootstrapper combat = combatRoot != null ? combatRoot.GetComponent<CombatBootstrapper>() : null;
            GridBootstrapper gridBootstrapper = gridView != null ? gridView.GetComponent<GridBootstrapper>() : null;
            if (combat == null || gridBootstrapper == null)
            {
                throw new InvalidOperationException(
                    $"The scene needs '{TargetCombatRootName}' with a CombatBootstrapper and '{GridViewName}' with a GridBootstrapper.");
            }

            Transform[] forbiddenZones = ReadMarkers(combatRoot, ForbiddenZoneGroup);
            Transform[] gateMarkers = ReadMarkers(combatRoot, GateGroup, optional: true);
            Transform[] enemySpawnMarkers = ReadMarkers(combatRoot, EnemySpawnGroup);
            Transform[] allySpawnMarkers = ReadMarkers(combatRoot, AllySpawnGroup);
            Transform[] allyStationPoints = ReadMarkers(combatRoot, AllyStationGroup);

            ArmyPoint[] enemySpawnPoints = EnsureArmyPoints(enemySpawnMarkers, EnemyConfigPath, report);
            ArmyPoint[] allySpawnPoints = EnsureArmyPoints(allySpawnMarkers, AllyConfigPath, report);

            // временная сетка — та же, что GridBootstrapper создаёт в Play: на ней проверяем и резервируем клетки
            using (GridSystem grid = new GridSystem(LoadGridConfig(gridBootstrapper)))
            {
                CombatDeployment deployment = new CombatDeployment(grid);

                foreach (Transform marker in forbiddenZones)
                {
                    SnapForbiddenZone(marker, grid, deployment, report);
                }

                // ворота — после стен и до станций: так видно, что они не накрывают чужие клетки,
                // а станции не встают на ворота
                foreach (Transform marker in gateMarkers)
                {
                    SnapGate(marker, grid, deployment, report);
                }

                foreach (Transform marker in enemySpawnMarkers)
                {
                    SnapPoint(marker, grid, grid.IsWalkable, "точка армии врагов", report);
                }

                foreach (Transform marker in allySpawnMarkers)
                {
                    SnapPoint(marker, grid, grid.IsWalkable, "точка армии союзников", report);
                }

                // станции резервируются по очереди во временной сетке, чтобы две армии не выбрали одну клетку
                foreach (Transform marker in allyStationPoints)
                {
                    SnapStation(marker, grid, report);
                }
            }

            SetReference(combat, "_gridBootstrapper", gridBootstrapper);
            SetArray(combat, "_forbiddenZones", forbiddenZones);
            SetArray(combat, "_gateMarkers", gateMarkers);
            SetArray(combat, "_enemySpawnPoints", enemySpawnPoints);
            SetArray(combat, "_allySpawnPoints", allySpawnPoints);
            SetArray(combat, "_allyStationPoints", allyStationPoints);
            Selection.activeGameObject = combatRoot;
            report.Add("CombatBootstrapper привязан к GridBootstrapper; массивы маркёров и точек армии заполнены по папкам сцены."
                + (gateMarkers.Length == 0 ? " Ворота не привязаны: нет папки «" + GateGroup + "»." : string.Empty));
        }

        // Замыкает базу: создаёт недостающие маркёры периметра — как «Стена 1–3», куб без коллайдера
        // в своей папке под CombatBootstrapper. Маркёры, уже существующие с таким именем, не трогает.
        private static void CreatePerimeterMarkers(Scene target, List<string> report)
        {
            GameObject combatRoot = FindRoot(target, TargetCombatRootName);
            if (combatRoot == null)
            {
                throw new InvalidOperationException($"The scene needs '{TargetCombatRootName}'.");
            }

            int created = 0;
            MarkerLayout[] perimeter = CreatePerimeterLayout();
            foreach (MarkerLayout layout in perimeter)
            {
                Transform group = FindOrCreateGroup(combatRoot.transform, layout.Group);
                if (group.Find(layout.Name) != null)
                {
                    continue;
                }

                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(marker, "Enclose Base With Gates");
                if (marker.scene != target)
                {
                    SceneManager.MoveGameObjectToScene(marker, target);
                }

                marker.name = layout.Name;
                marker.transform.SetParent(group, false);
                marker.transform.position = layout.Position;
                marker.transform.localScale = layout.Scale;
                Undo.DestroyObjectImmediate(marker.GetComponent<Collider>()); // у остальных маркёров коллайдера нет
                created++;
            }

            report.Add("Периметр базы: создано маркёров " + created + ", уже стояло " + (perimeter.Length - created) + ".");
        }

        private static Transform FindOrCreateGroup(Transform combatRoot, string groupName)
        {
            Transform group = combatRoot.Find(groupName);
            if (group != null)
            {
                return group;
            }

            GameObject groupObject = new GameObject(groupName);
            Undo.RegisterCreatedObjectUndo(groupObject, "Enclose Base With Gates");
            groupObject.transform.SetParent(combatRoot, false);
            return groupObject.transform;
        }

        // На маркёрах появления ставится ArmyPoint — точка армии. Тип юнитов берётся из конфига
        // врага или союзника, число юнитов остаётся выставленным на точке (по умолчанию максимум).
        private static ArmyPoint[] EnsureArmyPoints(Transform[] markers, string configPath, List<string> report)
        {
            CombatUnitConfig config = AssetDatabase.LoadAssetAtPath<CombatUnitConfig>(configPath);
            if (config == null)
            {
                throw new InvalidOperationException($"Unit config '{configPath}' is missing.");
            }

            var points = new ArmyPoint[markers.Length];
            int added = 0;
            for (int i = 0; i < markers.Length; i++)
            {
                ArmyPoint point = markers[i].GetComponent<ArmyPoint>();
                if (point == null)
                {
                    point = Undo.AddComponent<ArmyPoint>(markers[i].gameObject);
                    added++;
                }

                if (point.UnitConfig == null)
                {
                    SetReference(point, "_unitConfig", config);
                }

                points[i] = point;
            }

            if (!string.IsNullOrWhiteSpace(config.UnitTag))
            {
                UnitTagSync.EnsureTagsExist(new[] { config.UnitTag }); // объект юнита получает этот Unity-тег
            }

            report.Add("Точки армии «" + config.name + "»: " + points.Length + " шт., компонент ArmyPoint добавлен на " + added + ".");
            return points;
        }

        // маркёры — дочерние объекты папки под CombatBootstrapper, в порядке иерархии.
        // Необязательная папка (ворота), которой нет, даёт пустой список вместо ошибки.
        private static Transform[] ReadMarkers(GameObject combatRoot, string groupName, bool optional = false)
        {
            Transform group = combatRoot.transform.Find(groupName);
            if (group == null)
            {
                if (optional)
                {
                    return Array.Empty<Transform>();
                }

                throw new InvalidOperationException($"CombatBootstrapper has no child folder '{groupName}'.");
            }

            Transform[] markers = new Transform[group.childCount];
            for (int i = 0; i < group.childCount; i++)
            {
                markers[i] = group.GetChild(i);
            }

            return markers;
        }

        private static GridConfig LoadGridConfig(GridBootstrapper gridBootstrapper)
        {
            SerializedProperty configProperty = new SerializedObject(gridBootstrapper).FindProperty("_config");
            GridConfig config = configProperty != null ? configProperty.objectReferenceValue as GridConfig : null;
            if (config == null)
            {
                throw new InvalidOperationException("GridBootstrapper has no GridConfig assigned.");
            }

            return config;
        }

        // Запретная зона: маркёр прижимается к накрытым клеткам (их центры внутри маркёра),
        // чтобы видимый куб совпадал с блокируемыми клетками.
        private static void SnapForbiddenZone(Transform marker, GridSystem grid, CombatDeployment deployment, List<string> report)
        {
            if (!CombatDeployment.TryGetZoneCells(grid, marker.position, marker.lossyScale, out RectInt cells))
            {
                report.Add("⚠ «" + marker.name + "» (запретная зона): не накрывает ни одной клетки карты — оставлена как есть.");
                return;
            }

            Undo.RecordObject(marker, "Snap Forbidden Zone To Grid");
            FitToCellRect(marker, grid, cells);

            int placed = deployment.PlaceObstacles(cells);
            int cellCount = cells.width * cells.height;
            report.Add("Зона «" + marker.name + "»: клеток " + cellCount + ", новых препятствий " + placed + "."
                + (placed < cellCount ? " Остальные уже заняты стеной, ратушей или другой зоной." : string.Empty));
        }

        // Ворота: маркёр прижимается к накрытым клеткам так же, как запретная зона; клетки должны быть свободны.
        private static void SnapGate(Transform marker, GridSystem grid, CombatDeployment deployment, List<string> report)
        {
            if (!CombatDeployment.TryGetZoneCells(grid, marker.position, marker.lossyScale, out RectInt cells))
            {
                report.Add("⚠ «" + marker.name + "» (ворота): не накрывают ни одной клетки карты — оставлены как есть.");
                return;
            }

            Undo.RecordObject(marker, "Snap Gate To Grid");
            FitToCellRect(marker, grid, cells);

            // прочность на временной сетке не важна: проверяем только, что клетки свободны
            if (!deployment.TryPlaceGate(cells, 1f, out _))
            {
                report.Add("⚠ «" + marker.name + "» (ворота): накрывают клетку, занятую стеной или другими воротами, — боёвка их отклонит.");
            }
        }

        // маркёр лежит в папке без поворота: позицию задаём в мире, размер пересчитываем в локальный масштаб
        private static void FitToCellRect(Transform marker, GridSystem grid, RectInt cells)
        {
            Vector3 min = grid.CellToWorldCenter(new Vector2Int(cells.xMin, cells.yMin));
            Vector3 max = grid.CellToWorldCenter(new Vector2Int(cells.xMax - 1, cells.yMax - 1));
            marker.position = new Vector3((min.x + max.x) * 0.5f, marker.position.y, (min.z + max.z) * 0.5f);

            Vector3 parentScale = marker.parent != null ? marker.parent.lossyScale : Vector3.one;
            marker.localScale = new Vector3(
                cells.width * grid.CellSize / (parentScale.x != 0f ? parentScale.x : 1f),
                marker.localScale.y,
                cells.height * grid.CellSize / (parentScale.z != 0f ? parentScale.z : 1f));
        }

        // Точка появления: маркёр ставится в центр своей клетки; клетка должна быть проходимой.
        private static void SnapPoint(Transform marker, GridSystem grid, Func<Vector2Int, bool> isAllowed, string role, List<string> report)
        {
            if (!TryFindCell(marker.position, grid, isAllowed, out Vector2Int from, out Vector2Int cell))
            {
                report.Add("⚠ «" + marker.name + "» (" + role + "): рядом нет подходящей клетки — оставлен на месте, боёвка его отклонит.");
                return;
            }

            MoveToCell(marker, grid, cell);
            ReportMove(marker, role, from, cell, report);
        }

        // Точка сбора: клетка должна принимать юнита (внутренняя зона или коридор) и быть свободной.
        private static void SnapStation(Transform marker, GridSystem grid, List<string> report)
        {
            if (!TryFindCell(marker.position, grid, grid.CanPlaceUnitAt, out Vector2Int from, out Vector2Int cell))
            {
                report.Add("⚠ «" + marker.name + "» (точка сбора): рядом нет свободной клетки для юнита — оставлена на месте, боёвка её отклонит.");
                return;
            }

            MoveToCell(marker, grid, cell);
            if (!grid.TryOccupy(cell, CellOccupantType.Unit))
            {
                throw new InvalidOperationException($"Station '{marker.name}' could not reserve cell {cell}.");
            }

            ReportMove(marker, "точка сбора", from, cell, report);
        }

        // Клетка маркёра — ближайшая к его позиции. Значение ровно между клетками (x.5) округляется к чётной,
        // чтобы симметричная расстановка (±2.5) оставалась симметричной (±2).
        // Если клетка не подходит — берётся ближайшая подходящая в радиусе NearestCellSearchRadius.
        private static bool TryFindCell(Vector3 position, GridSystem grid, Func<Vector2Int, bool> isAllowed, out Vector2Int from, out Vector2Int cell)
        {
            Vector2Int center = grid.WorldToCell(Vector3.zero);
            from = new Vector2Int(
                center.x + Mathf.RoundToInt(position.x / grid.CellSize),
                center.y + Mathf.RoundToInt(position.z / grid.CellSize));
            cell = from;
            return grid.IsInBounds(from) && (isAllowed(from) || TryFindNearestAllowed(grid, position, from, isAllowed, ref cell));
        }

        private static bool TryFindNearestAllowed(GridSystem grid, Vector3 position, Vector2Int from, Func<Vector2Int, bool> isAllowed, ref Vector2Int cell)
        {
            for (int radius = 1; radius <= NearestCellSearchRadius; radius++)
            {
                bool found = false;
                float bestSqrDistance = float.MaxValue;
                for (int dx = -radius; dx <= radius; dx++)
                {
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius)
                        {
                            continue; // только кольцо текущего радиуса
                        }

                        Vector2Int candidate = from + new Vector2Int(dx, dy);
                        if (!grid.IsInBounds(candidate) || !isAllowed(candidate))
                        {
                            continue;
                        }

                        float sqrDistance = (grid.CellToWorldCenter(candidate) - position).sqrMagnitude;
                        if (sqrDistance < bestSqrDistance)
                        {
                            bestSqrDistance = sqrDistance;
                            cell = candidate;
                            found = true;
                        }
                    }
                }

                if (found)
                {
                    return true; // ближайшее кольцо, где есть подходящая клетка
                }
            }

            return false;
        }

        private static void MoveToCell(Transform marker, GridSystem grid, Vector2Int cell)
        {
            Undo.RecordObject(marker, "Snap Marker To Grid");
            Vector3 center = grid.CellToWorldCenter(cell);
            marker.position = new Vector3(center.x, marker.position.y, center.z);
        }

        private static void ReportMove(Transform marker, string role, Vector2Int from, Vector2Int to, List<string> report)
        {
            if (from == to)
            {
                return;
            }

            report.Add("⚠ «" + marker.name + "» (" + role + "): клетка " + from + " не подходит — перенесён на " + to + ".");
        }

        // ---------- Привязка боёвки ----------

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
    }
}
