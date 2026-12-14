using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Grid;
using Hackathon.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace Hackathon.Editor
{
    // Копирует грид из Alexey.unity в MaksimScene (GridView, камера, BuildingsRoot, WallsRoot) и привязывает
    // расстановку боёвки к сетке; вторым пунктом меню замыкает базу стенами с воротами; третьим переносит
    // в GridBootstrapper ссылки на ассеты из Alexey.unity (палитра зданий, ратуша, события, стены);
    // четвёртый добавляет лучников (конфиги, действие лучника, найм из казармы и армия вражеских лучников);
    // пятый ставит GameplayHud и EventSystem, шестой — префаб панели найма RecruitPanel; без них
    // GridBootstrapper/CombatBootstrapper падают fail-fast.
    // YAML сцены руками не правим (AGENTS.md) — только через этот инструмент.
    // Повторный запуск безопасен: грид и маркёры не дублируются, обновляются только привязка и положение маркёров.
    // Отчёт пишется в консоль (без модальных окон, чтобы инструмент можно было запускать извне, через MCP).
    public static class MaksimSceneGridSetup
    {
        private const string MenuPath = "Hackathon/Scenes/Maksim Scene - Copy Grid From Alexey";
        private const string EncloseMenuPath = "Hackathon/Scenes/Maksim Scene - Enclose Base With Gates";
        private const string SyncMenuPath = "Hackathon/Scenes/Maksim Scene - Sync Grid Wiring From Alexey";
        private const string ArchersMenuPath = "Hackathon/Scenes/Maksim Scene - Add Archers";
        private const string HudMenuPath = "Hackathon/Scenes/Maksim Scene - Add Gameplay HUD";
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
        private const string GameplayHudPrefabPath = "Assets/_Project/UI/Prefabs/GameplayHud.prefab";
        private const string GameplayHudRootName = "GameplayHud";
        private const string EventSystemName = "EventSystem";
        private const string RecruitPanelMenuPath = "Hackathon/Scenes/Maksim Scene - Add Recruit Panel";
        private const string RecruitPanelPrefabPath = "Assets/_Project/UI/Prefabs/RecruitPanel.prefab";
        private const string RecruitPanelRootName = "RecruitPanel";
        private const string AlignMenuPath = "Hackathon/Scenes/Maksim Scene - Align Combat With Alexey 2";
        private const string KingMenuPath = "Hackathon/Scenes/Maksim Scene - Add King";
        private const string KingPrefabPath = "Assets/_Project/UI/Prefabs/King.prefab";
        private const string KingRootName = "King";

        // папки маркёров под CombatBootstrapper — в них лежат маркёры для полей боёвки
        private const string ForbiddenZoneGroup = "Запретные зоны";
        private const string GateGroup = "Ворота";
        private const string EnemySpawnGroup = "Точки врагов";
        private const string AllySpawnGroup = "Точки союзников";
        private const string AllyStationGroup = "Станции союзников";

        // конфиги типов юнитов, которые ставятся на точки армии
        private const string EnemyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyConfig.asset";
        private const string AllyConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/AllyConfig.asset";

        // каталог юнитов для найма: id, под которым казарма открывает юнита, → конфиг юнита
        private const string UnitCatalogPath = "Assets/_Project/ScriptableObjects/Configs/Combat/UnitCatalog.asset";
        private const string DefaultRecruitUnitId = "melee";     // так юнит записан в BarracksConfig
        private const string DefaultRecruitUnitName = "Мечник"; // как он зовётся в панели найма
        private const string EnemyArcherConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyArcherConfig.asset";

        // GameBootstrapper: в MaksimScene его нет, а без него не настраивается лог и состояние игры
        private const string GameBootstrapperRootName = "GameBootstrapper";
        private const string DebugLogConfigPath = "Assets/_Project/ScriptableObjects/Configs/DebugLogConfig.asset";
        private const string GameStateChangedPath = "Assets/_Project/ScriptableObjects/Events/GameStateChanged.asset";

        // волны врагов: ассет конфига и стартовые значения — три волны с ростом, первая через 20 с
        private const string WaveConfigPath = "Assets/_Project/ScriptableObjects/Configs/Combat/EnemyWavesConfig.asset";
        private const float FirstWaveDelay = 20f;
        private const float WaveInterval = 45f;
        private static readonly int[] WaveSizes = { 8, 14, 20 };

        // лучники: конфиги юнитов и действие ставятся рядом с остальной боёвкой
        private const string CombatConfigFolder = "Assets/_Project/ScriptableObjects/Configs/Combat";
        private const string ArcherConfigName = "ArcherConfig";
        private const string EnemyArcherConfigName = "EnemyArcherConfig";
        private const string ArcherActionName = "ShootFromStationAction";
        private const string ArcherTag = "Archer";
        private const string EnemyArcherTag = "EnemyArcher";
        private const string ArcherRecruitUnitId = "archer";
        private const string ArcherRecruitUnitName = "Лучник";
        private const string RangedBarracksConfigPath = "Assets/_Project/ScriptableObjects/Configs/Buildings/RangedBarracksConfig.asset";

        // стартовые характеристики лучников; дальше правятся в конфигах
        private const float ArcherMaxHealth = 40f;
        private const float EnemyArcherMaxHealth = 45f;
        private const float ArcherDamage = 4f;
        private const float ArcherAttackInterval = 1.5f;
        private const float ArcherMoveSpeed = 2f;
        private const float ArcherAttackRadius = 7f;
        private const float ArcherDetectionRadius = 7f;

        // армия вражеских лучников: к северу от базы, за стеной — видно, как они держат дистанцию и идут к воротам
        private const string EnemyArcherPointName = "Точка врага 4";
        private const int EnemyArcherCount = 5;
        private static readonly Vector3 EnemyArcherPointPosition = new Vector3(0f, 0.5f, 9f);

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

        // Позиция и масштаб маркера — в клетках: при постановке обе умножаются на CellSize.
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
                CreatePerimeterMarkers(target, LoadGridConfig(FindGridBootstrapper(target)).CellSize, report);
                SnapCombatMarkers(target, report);
            });
        }

        // Переносит в GridBootstrapper ссылки на ассеты из Alexey.unity — когда коллега добавляет в бустраппер
        // новое поле, в MaksimScene оно остаётся пустым, и грид в Play не создаётся.
        [MenuItem(SyncMenuPath)]
        public static void SyncGridWiringFromAlexeyScene()
        {
            RunSetup("Sync Grid Wiring From Alexey Scene", SyncGridWiring);
        }

        // Добавляет лучников: конфиги союзного и вражеского лучника, действие лучника, запись в каталоге найма
        // и в списке юнитов казармы, теги юнитов, армию вражеских лучников в сцене и привязку действия к боёвке.
        [MenuItem(ArchersMenuPath)]
        public static void AddArchers()
        {
            RunSetup("Add Archers", AddArchersToScene);
        }

        // Ставит в сцену префаб GameplayHud (ресурсы и палитра) и EventSystem с InputSystemUIInputModule,
        // затем привязывает оба вида к GridBootstrapper. Без них бустраппер падает fail-fast: полей камеры,
        // экономики и HUD в сцене нет.
        [MenuItem(HudMenuPath)]
        public static void AddGameplayHud()
        {
            RunSetup("Add Gameplay HUD", AddGameplayHudToScene);
        }

        private static void AddGameplayHudToScene(Scene target, List<string> report)
        {
            GameObject gridView = FindRoot(target, GridViewName);
            GridBootstrapper gridBootstrapper = gridView != null ? gridView.GetComponent<GridBootstrapper>() : null;
            if (gridBootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{GridViewName}' with a GridBootstrapper.");
            }

            GameObject hud = FindRoot(target, GameplayHudRootName);
            if (hud == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(GameplayHudPrefabPath);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"Missing prefab {GameplayHudPrefabPath}.");
                }

                hud = (GameObject)PrefabUtility.InstantiatePrefab(prefab, target);
                report.Add("GameplayHud добавлен из префаба.");
            }
            else
            {
                report.Add("GameplayHud уже стоит в сцене.");
            }

            ResourceHudView resourceHud = hud.GetComponentInChildren<ResourceHudView>(true);
            BuildPaletteHudView paletteHud = hud.GetComponentInChildren<BuildPaletteHudView>(true);
            if (resourceHud == null || paletteHud == null)
            {
                throw new InvalidOperationException(
                    $"'{GameplayHudRootName}' has no {nameof(ResourceHudView)}/{nameof(BuildPaletteHudView)}.");
            }

            SetReference(gridBootstrapper, "_resourceHudView", resourceHud);
            SetReference(gridBootstrapper, "_buildPaletteHudView", paletteHud);
            report.Add("GameplayHud привязан к GridBootstrapper.");

            GameObject eventSystemRoot = FindRoot(target, EventSystemName);
            if (eventSystemRoot == null)
            {
                eventSystemRoot = new GameObject(EventSystemName, typeof(EventSystem), typeof(InputSystemUIInputModule));
                SceneManager.MoveGameObjectToScene(eventSystemRoot, target);
                report.Add("EventSystem с InputSystemUIInputModule добавлен.");
            }
            else if (eventSystemRoot.GetComponent<InputSystemUIInputModule>() == null)
            {
                Undo.AddComponent<InputSystemUIInputModule>(eventSystemRoot);
                report.Add("К существующему EventSystem добавлен InputSystemUIInputModule.");
            }
            else
            {
                report.Add("EventSystem уже стоит в сцене.");
            }

            EnsureKing(target, gridBootstrapper, report);
        }

        // Король в правом нижнем углу: префаб King в сцене, привязан к GridBootstrapper.
        private static void EnsureKing(Scene target, GridBootstrapper gridBootstrapper, List<string> report)
        {
            GameObject king = FindRoot(target, KingRootName);
            if (king == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(KingPrefabPath);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"Missing prefab {KingPrefabPath} (run {nameof(KingPrefabBuilder)}).");
                }

                king = (GameObject)PrefabUtility.InstantiatePrefab(prefab, target);
                report.Add("King добавлен из префаба.");
            }
            else
            {
                report.Add("King уже стоит в сцене.");
            }

            KingView view = king.GetComponent<KingView>();
            if (view == null)
            {
                throw new InvalidOperationException($"'{KingRootName}' has no {nameof(KingView)}.");
            }

            SetReference(gridBootstrapper, "_kingView", view);
            report.Add("King привязан к GridBootstrapper.");
        }

        // Шестой пункт: ставит в сцену префаб RecruitPanel и привязывает его к CombatBootstrapper.
        // Панель найма — авторингованный UI, в рантайме ничего не создаётся.
        [MenuItem(RecruitPanelMenuPath)]
        public static void AddRecruitPanel()
        {
            RunSetup("Add Recruit Panel", AddRecruitPanelToScene);
        }

        private static void AddRecruitPanelToScene(Scene target, List<string> report)
        {
            GameObject combatRoot = FindRoot(target, TargetCombatRootName);
            CombatBootstrapper bootstrapper = combatRoot != null ? combatRoot.GetComponent<CombatBootstrapper>() : null;
            if (bootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{TargetCombatRootName}' with a CombatBootstrapper.");
            }

            GameObject panelRoot = FindRoot(target, RecruitPanelRootName);
            if (panelRoot == null)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RecruitPanelPrefabPath);
                if (prefab == null)
                {
                    throw new InvalidOperationException($"Missing prefab {RecruitPanelPrefabPath}.");
                }

                panelRoot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, target);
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

        // Седьмой пункт: приводит боевую часть сцены к раскладке Alexey2 — враги и станции снаружи колец стен,
        // маркёров периметра и ворот нет (кольцевые ворота боёвка берёт из WallSystem), есть GameBootstrapper.
        [MenuItem(AlignMenuPath)]
        public static void AlignCombatWithAlexey2()
        {
            RunSetup("Align Combat With Alexey 2", AlignCombatWithAlexey2Scene);
        }

        private static void AlignCombatWithAlexey2Scene(Scene target, List<string> report)
        {
            GameObject combatRoot = FindRoot(target, TargetCombatRootName);
            CombatBootstrapper bootstrapper = combatRoot != null ? combatRoot.GetComponent<CombatBootstrapper>() : null;
            if (bootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{TargetCombatRootName}' with a CombatBootstrapper.");
            }

            RemoveGroup(combatRoot, ForbiddenZoneGroup, report);
            RemoveGroup(combatRoot, GateGroup, report);

            // точки врагов заменяются волнами: спавн идёт с краёв карты
            RemoveGroup(combatRoot, EnemySpawnGroup, report);

            EnsureGameBootstrapper(target, report);

            // точки союзников и станции — раскладка Alexey2 (AlexeyCombatSceneSetup.AllyPoints/AllyStations):
            // между кольцами стен и внешним краем, чтобы врагам приходилось ломать кольцевые ворота
            Transform allyGroup = FindOrCreateGroup(combatRoot.transform, AllySpawnGroup);
            Transform stationGroup = FindOrCreateGroup(combatRoot.transform, AllyStationGroup);

            GameObject gridView = FindRoot(target, GridViewName);
            GridBootstrapper gridBootstrapper = gridView != null ? gridView.GetComponent<GridBootstrapper>() : null;
            if (gridBootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{GridViewName}' with a GridBootstrapper.");
            }

            GridConfig gridConfig = LoadGridConfig(gridBootstrapper);
            float cellSize = gridConfig.CellSize;
            Vector2Int centerCell = new Vector2Int(gridConfig.Width / 2, gridConfig.Height / 2);

            ArmyPoint[] allies = PlaceArmyPoints(allyGroup, CreateAlexey2AllyPoints(), cellSize, centerCell, report);
            Transform[] stations = PlaceMarkers(stationGroup, CreateAlexey2Stations(), cellSize, centerCell);

            // временная сетка — та же, что GridBootstrapper создаст в Play: маркеры обязаны встать в её клетки
            ValidateAlexey2Markers(gridConfig, allies, stations, report);

            SetReference(bootstrapper, "_gridBootstrapper", gridBootstrapper);
            SetReference(bootstrapper, "_waveConfig", EnsureWaveConfig(report));
            SetArray(bootstrapper, "_forbiddenZones", Array.Empty<UnityEngine.Object>());
            SetArray(bootstrapper, "_gateMarkers", Array.Empty<UnityEngine.Object>());
            SetArray(bootstrapper, "_enemySpawnPoints", Array.Empty<UnityEngine.Object>());
            SetArray(bootstrapper, "_allySpawnPoints", allies);
            SetArray(bootstrapper, "_allyStationPoints", stations);
            report.Add("Боевая часть приведена к Alexey2: маркёры периметра и ворот и точки врагов убраны, враги приходят волнами с краёв карты.");
            report.Add("Пункт «Enclose Base With Gates» снова добавит маркёры периметра — после него повторите этот пункт.");
        }

        // Конфиг волн врагов. Существующий не меняется: времена и состав правятся в инспекторе.
        private static CombatWaveConfig EnsureWaveConfig(List<string> report)
        {
            CombatWaveConfig config = AssetDatabase.LoadAssetAtPath<CombatWaveConfig>(WaveConfigPath);
            if (config != null)
            {
                report.Add("Конфиг волн «" + config.name + "» уже есть: правьте времена и состав в инспекторе.");
                return config;
            }

            CombatUnitConfig enemy = LoadAsset<CombatUnitConfig>(EnemyConfigPath);
            config = ScriptableObject.CreateInstance<CombatWaveConfig>();
            AssetDatabase.CreateAsset(config, WaveConfigPath);

            SerializedObject serialized = new SerializedObject(config);
            SetNumber(serialized, "_timeToFirstWave", FirstWaveDelay);
            SetNumber(serialized, "_intervalBetweenWaves", WaveInterval);

            SerializedProperty waves = serialized.FindProperty("_waves");
            waves.arraySize = WaveSizes.Length;
            for (int i = 0; i < WaveSizes.Length; i++)
            {
                SerializedProperty enemies = waves.GetArrayElementAtIndex(i).FindPropertyRelative("_enemies");
                enemies.arraySize = 1;
                SerializedProperty enemyEntry = enemies.GetArrayElementAtIndex(0);
                enemyEntry.FindPropertyRelative("_unitConfig").objectReferenceValue = enemy;
                enemyEntry.FindPropertyRelative("_count").intValue = WaveSizes[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(config); // только этот ассет

            report.Add("Создан конфиг волн «" + config.name + "»: первая через " + FirstWaveDelay + " с, далее каждые "
                + WaveInterval + " с, врагов по волнам " + string.Join("/", WaveSizes) + " («" + enemy.name + "»).");
            return config;
        }

        // Удаляет папку маркёров целиком: у раскладки Alexey2 этих маркеров нет.
        private static void RemoveGroup(GameObject combatRoot, string groupName, List<string> report)
        {
            Transform group = combatRoot.transform.Find(groupName);
            if (group == null)
            {
                report.Add("Папки «" + groupName + "» нет.");
                return;
            }

            int count = group.childCount;
            Undo.DestroyObjectImmediate(group.gameObject);
            report.Add("Папка «" + groupName + "» удалена вместе с маркёрами: " + count + ".");
        }

        // GameBootstrapper настраивает GameLog и состояние игры — без него сцена рабочая не по-настоящему.
        private static void EnsureGameBootstrapper(Scene target, List<string> report)
        {
            GameObject root = FindRoot(target, GameBootstrapperRootName);
            if (root == null)
            {
                root = new GameObject(GameBootstrapperRootName, typeof(GameBootstrapper));
                SceneManager.MoveGameObjectToScene(root, target);
                Undo.RegisterCreatedObjectUndo(root, "Create GameBootstrapper");
                report.Add("Создан корень GameBootstrapper.");
            }
            else
            {
                report.Add("GameBootstrapper уже стоит в сцене.");
            }

            GameBootstrapper bootstrapper = root.GetComponent<GameBootstrapper>();
            if (bootstrapper == null)
            {
                bootstrapper = Undo.AddComponent<GameBootstrapper>(root);
            }

            SetReference(bootstrapper, "_logConfig", LoadAsset<DebugLogConfig>(DebugLogConfigPath));
            SetReference(bootstrapper, "_gameStateChangedEvent", LoadAsset<GameStateEvent>(GameStateChangedPath));
            report.Add("GameBootstrapper привязан к конфигу лога и каналу состояния игры.");
        }

        private static MarkerLayout[] CreateAlexey2AllyPoints()
        {
            return new[]
            {
                new MarkerLayout("Точка союзника 1", AllySpawnGroup, new Vector3(0f, 0.5f, 8f), Vector3.one),
                new MarkerLayout("Точка союзника 2", AllySpawnGroup, new Vector3(-8f, 0.5f, 0f), Vector3.one),
                new MarkerLayout("Точка союзника 3", AllySpawnGroup, new Vector3(8f, 0.5f, 0f), Vector3.one),
            };
        }

        private static MarkerLayout[] CreateAlexey2Stations()
        {
            return new[]
            {
                new MarkerLayout("Станция 1", AllyStationGroup, new Vector3(0f, 0.5f, 14f), Vector3.one),
                new MarkerLayout("Станция 2", AllyStationGroup, new Vector3(-14f, 0.5f, 0f), Vector3.one),
                new MarkerLayout("Станция 3", AllyStationGroup, new Vector3(14f, 0.5f, 0f), Vector3.one),
            };
        }

        // Маркёр на месте раскладки: существующий переставляется, недостающий создаётся. Куб без коллайдера.
        // Координаты раскладки — в клетках, поэтому и позиция, и размер умножаются на размер клетки.
        private static Transform PlaceMarker(Transform group, MarkerLayout layout, float cellSize, Vector2Int centerCell)
        {
            Transform marker = group.Find(layout.Name);
            if (marker == null)
            {
                GameObject created = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(created, "Align Combat With Alexey 2");
                SceneManager.MoveGameObjectToScene(created, group.gameObject.scene);
                created.name = layout.Name;
                marker = created.transform;
                marker.SetParent(group, false);
                Undo.DestroyObjectImmediate(created.GetComponent<Collider>()); // у маркёров коллайдера нет
            }

            Undo.RecordObject(marker, "Move Combat Marker");
            marker.position = layout.Position * cellSize;
            marker.localScale = layout.Scale * cellSize;
            SetMarkerCells(marker, layout, centerCell);
            return marker;
        }

        private static Transform[] PlaceMarkers(
            Transform group, MarkerLayout[] layouts, float cellSize, Vector2Int centerCell)
        {
            var markers = new Transform[layouts.Length];
            for (int i = 0; i < layouts.Length; i++)
            {
                markers[i] = PlaceMarker(group, layouts[i], cellSize, centerCell);
            }

            return markers;
        }

        // Маркер помнит клетки и высоту в клетках: при смене CellSize CombatBootstrapper пересчитает transform.
        private static void SetMarkerCells(Transform marker, MarkerLayout layout, Vector2Int centerCell)
        {
            Vector3Int size = new Vector3Int(
                Mathf.Max(1, Mathf.RoundToInt(layout.Scale.x)),
                Mathf.Max(1, Mathf.RoundToInt(layout.Scale.y)),
                Mathf.Max(1, Mathf.RoundToInt(layout.Scale.z)));
            Vector2Int min = centerCell + new Vector2Int(
                Mathf.RoundToInt(layout.Position.x - (size.x - 1) * 0.5f),
                Mathf.RoundToInt(layout.Position.z - (size.z - 1) * 0.5f));
            SetMarkerCells(marker, min, size);
        }

        private static void SetMarkerCells(Transform marker, RectInt cells, int heightCells)
        {
            SetMarkerCells(
                marker,
                new Vector2Int(cells.xMin, cells.yMin),
                new Vector3Int(cells.width, Mathf.Max(1, heightCells), cells.height));
        }

        private static void SetMarkerCells(Transform marker, Vector2Int minCell, Vector3Int sizeCells)
        {
            CombatGridMarker cells = marker.GetComponent<CombatGridMarker>();
            if (cells == null)
            {
                cells = Undo.AddComponent<CombatGridMarker>(marker.gameObject);
            }
            else
            {
                Undo.RecordObject(cells, "Set Marker Cells");
            }

            cells.SetCells(minCell, sizeCells);
        }

        // Точки армии: маркер + ArmyPoint с конфигом союзника. Все союзные точки одинаковые, число — максимум.
        private static ArmyPoint[] PlaceArmyPoints(
            Transform group, MarkerLayout[] layouts, float cellSize, Vector2Int centerCell, List<string> report)
        {
            CombatUnitConfig allyConfig = LoadAsset<CombatUnitConfig>(AllyConfigPath);

            var points = new ArmyPoint[layouts.Length];
            for (int i = 0; i < layouts.Length; i++)
            {
                Transform marker = PlaceMarker(group, layouts[i], cellSize, centerCell);
                ArmyPoint point = marker.GetComponent<ArmyPoint>();
                if (point == null)
                {
                    point = Undo.AddComponent<ArmyPoint>(marker.gameObject);
                }

                SetReference(point, "_unitConfig", allyConfig);
                SetInteger(point, "_unitCount", ArmyFormation.MaxUnits);
                points[i] = point;
            }

            UnitTagSync.EnsureTagsExist(new[] { allyConfig.UnitTag });
            report.Add("Точки армии союзников расставлены: " + layouts.Length + ".");
            return points;
        }

        // Проверка маркеров той же временной сеткой, что GridBootstrapper создаст в Play: клетки спавна
        // проходимы, клетки станций разрешают юнитов и не совпадают. Иначе сцена не сохраняется.
        private static void ValidateAlexey2Markers(
            GridConfig config, ArmyPoint[] allies, Transform[] stations, List<string> report)
        {
            using (GridSystem grid = new GridSystem(config))
            {
                CombatDeployment deployment = new CombatDeployment(grid);
                try
                {
                    for (int i = 0; i < allies.Length; i++)
                    {
                        ValidateSpawnCell(deployment, allies[i].transform, "Точка союзника", report);
                    }

                    var usedCells = new HashSet<Vector2Int>();
                    for (int i = 0; i < stations.Length; i++)
                    {
                        if (!deployment.TryGetCellPosition(stations[i].position, out Vector2Int cell, out _))
                        {
                            throw new InvalidOperationException($"Станция {stations[i].name} стоит за пределами карты.");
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

                        report.Add(stations[i].name + ": клетка " + cell + " (станция).");
                    }
                }
                finally
                {
                    deployment.Dispose();
                }
            }
        }

        private static void ValidateSpawnCell(CombatDeployment deployment, Transform marker, string role, List<string> report)
        {
            if (!deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out _))
            {
                throw new InvalidOperationException($"{role} {marker.name} стоит за пределами карты.");
            }

            if (!deployment.IsWalkable(cell))
            {
                throw new InvalidOperationException($"{role} {marker.name} в клетке {cell} непроходима (стена или зона).");
            }

            report.Add(marker.name + ": клетка " + cell + ".");
        }

        // Общая часть пунктов меню: открывает сцену, выполняет настройку одной группой Undo и сохраняет результат.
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

            // в файл уходит только сцена: несохранённые правки ассетов остаются в редакторе несохранёнными
            List<string> keptUnsaved = new List<string>();
            if (!SaveGuard.SaveScene(target, keptUnsaved))
            {
                Debug.LogError(LogPrefix + "The scene was not saved:\n" + string.Join("\n", report));
                return;
            }

            Debug.Log(LogPrefix + "Done, " + target.name + " is saved.");
            foreach (string path in keptUnsaved)
            {
                Debug.LogWarning(LogPrefix + "⚠ Unsaved changes of '" + path + "' are left unsaved in the editor.");
            }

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

        // ---------- Синхронизация привязки грида ----------

        // Ссылки на ассеты переносятся по имени поля; ссылки на объекты сцены — нет: в MaksimScene свои
        // GridView, BuildingsRoot, WallsRoot и камера. Пустая такая ссылка попадает в отчёт предупреждением.
        private static void SyncGridWiring(Scene target, List<string> report)
        {
            if (IsLoaded(SceneManager.GetSceneByPath(SourceScenePath)))
            {
                throw new InvalidOperationException("Alexey.unity is open in the editor. Close it and run the tool again.");
            }

            GameObject gridView = FindRoot(target, GridViewName);
            GridBootstrapper gridBootstrapper = gridView != null ? gridView.GetComponent<GridBootstrapper>() : null;
            if (gridBootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{GridViewName}' with a GridBootstrapper.");
            }

            int copied = 0;
            List<string> missing = new List<string>();
            Scene source = EditorSceneManager.OpenScene(SourceScenePath, OpenSceneMode.Additive);
            try
            {
                GameObject sourceView = FindRoot(source, GridViewName);
                GridBootstrapper sourceBootstrapper = sourceView != null ? sourceView.GetComponent<GridBootstrapper>() : null;
                if (sourceBootstrapper == null)
                {
                    throw new InvalidOperationException($"{SourceScenePath} has no '{GridViewName}' with a GridBootstrapper.");
                }

                SerializedObject serialized = new SerializedObject(gridBootstrapper);
                SerializedProperty sourceProperty = new SerializedObject(sourceBootstrapper).GetIterator();
                bool enterChildren = true;
                while (sourceProperty.NextVisible(enterChildren))
                {
                    enterChildren = false;
                    if (sourceProperty.propertyPath == "m_Script")
                    {
                        continue;
                    }

                    SerializedProperty targetProperty = serialized.FindProperty(sourceProperty.propertyPath);
                    if (targetProperty == null)
                    {
                        continue;
                    }

                    if (sourceProperty.propertyType == SerializedPropertyType.ObjectReference)
                    {
                        copied += CopyAssetReference(sourceProperty, targetProperty, missing);
                        continue;
                    }

                    // массив переносится по элементам; лишние элементы целевого массива не трогаются
                    if (!sourceProperty.isArray || sourceProperty.arraySize == 0
                        || sourceProperty.GetArrayElementAtIndex(0).propertyType != SerializedPropertyType.ObjectReference)
                    {
                        continue;
                    }

                    if (targetProperty.arraySize < sourceProperty.arraySize)
                    {
                        targetProperty.arraySize = sourceProperty.arraySize;
                    }

                    for (int i = 0; i < sourceProperty.arraySize; i++)
                    {
                        copied += CopyAssetReference(
                            sourceProperty.GetArrayElementAtIndex(i), targetProperty.GetArrayElementAtIndex(i), missing);
                    }
                }

                serialized.ApplyModifiedProperties();
            }
            finally
            {
                EditorSceneManager.CloseScene(source, true); // без сохранения: Alexey.unity остаётся нетронутой
            }

            report.Add("GridBootstrapper: перенесено ссылок на ассеты " + copied + ".");
            foreach (string field in missing)
            {
                report.Add("⚠ Поле «" + field + "» в Alexey.unity указывает на объект сцены, а здесь пусто — привяжите вручную.");
            }
        }

        // 1 — ссылка перенесена. Ассет переносится всегда; вместо объекта сцены-источника остаётся
        // значение целевой сцены, и оно же проверяется на пустоту.
        private static int CopyAssetReference(SerializedProperty source, SerializedProperty target, List<string> missing)
        {
            if (source.propertyType != SerializedPropertyType.ObjectReference)
            {
                return 0;
            }

            UnityEngine.Object value = source.objectReferenceValue;
            if (value == null)
            {
                return 0;
            }

            if (!EditorUtility.IsPersistent(value))
            {
                if (target.objectReferenceValue == null)
                {
                    missing.Add(source.propertyPath);
                }

                return 0;
            }

            target.objectReferenceValue = value;
            return 1;
        }

        // ---------- Лучники ----------

        private static void AddArchersToScene(Scene target, List<string> report)
        {
            CombatUnitConfig archer = EnsureArcherConfig(ArcherConfigName, ArcherTag, ArcherMaxHealth, wallOnly: true, report);
            CombatUnitConfig enemyArcher = EnsureArcherConfig(
                EnemyArcherConfigName, EnemyArcherTag, EnemyArcherMaxHealth, wallOnly: false, report);
            UnitActionSO archerAction = EnsureArcherAction(report);
            EnsureCatalogEntry(archer, report);
            EnsureBarracksUnlocks(ArcherRecruitUnitId, report);

            // объекты юнитов получают тег типа при спавне
            int tags = UnitTagSync.EnsureTagsExist(new[] { ArcherTag, EnemyArcherTag });
            report.Add("Теги юнитов «" + ArcherTag + "», «" + EnemyArcherTag + "»: добавлено в TagManager " + tags + ".");

            EnsureEnemyArcherPoint(target, enemyArcher, report);
            SnapCombatMarkers(target, report); // новая точка армии встаёт в клетку и попадает в привязку боёвки

            GameObject combatRoot = FindRoot(target, TargetCombatRootName);
            SetReference(combatRoot.GetComponent<CombatBootstrapper>(), "_archerAction", archerAction);
            report.Add("CombatBootstrapper: действие лучника привязано.");
        }

        // Конфиг юнита-лучника. Существующий конфиг не меняется: характеристики правятся в инспекторе.
        // wallOnly — союзный лучник: его точку армии можно поставить только на стену.
        private static CombatUnitConfig EnsureArcherConfig(
            string assetName, string tag, float maxHealth, bool wallOnly, List<string> report)
        {
            CombatUnitConfig config = AssetDatabase.LoadAssetAtPath<CombatUnitConfig>(CombatConfigFolder + "/" + assetName + ".asset");
            if (config != null)
            {
                report.Add("Конфиг «" + assetName + "» уже есть.");
                return config;
            }

            config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            AssetDatabase.CreateAsset(config, CombatConfigFolder + "/" + assetName + ".asset");

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_unitTag").stringValue = tag;
            SetNumber(serialized, "_maxHealth", maxHealth);
            SetNumber(serialized, "_damage", ArcherDamage);
            SetNumber(serialized, "_attackInterval", ArcherAttackInterval);
            SetNumber(serialized, "_moveSpeed", ArcherMoveSpeed);
            SetNumber(serialized, "_attackRadius", ArcherAttackRadius);
            SetNumber(serialized, "_detectionRadius", ArcherDetectionRadius);
            SetFlag(serialized, "_isRanged", true);
            SetFlag(serialized, "_wallOnly", wallOnly);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(config); // только этот конфиг

            report.Add("Создан конфиг «" + assetName + "»: тег " + tag + ", прочность " + maxHealth + ", урон " + ArcherDamage
                + " раз в " + ArcherAttackInterval + " с, радиус выстрела " + ArcherAttackRadius + "."
                + (wallOnly ? " Ставится только на стену." : string.Empty));
            return config;
        }

        private static UnitActionSO EnsureArcherAction(List<string> report)
        {
            string path = CombatConfigFolder + "/" + ArcherActionName + ".asset";
            UnitActionSO action = AssetDatabase.LoadAssetAtPath<UnitActionSO>(path);
            if (action != null)
            {
                report.Add("Действие лучника «" + ArcherActionName + "» уже есть.");
                return action;
            }

            action = ScriptableObject.CreateInstance<ShootFromStationActionSO>();
            AssetDatabase.CreateAsset(action, path);
            report.Add("Создано действие лучника «" + ArcherActionName + "».");
            return action;
        }

        // Запись лучника в каталоге найма (id казармы → имя в панели → конфиг юнита).
        private static void EnsureCatalogEntry(CombatUnitConfig archer, List<string> report)
        {
            UnitCatalog catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(UnitCatalogPath) ?? EnsureUnitCatalog(report);
            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty units = serialized.FindProperty("_units");
            for (int i = 0; i < units.arraySize; i++)
            {
                if (units.GetArrayElementAtIndex(i).FindPropertyRelative("_id").stringValue == ArcherRecruitUnitId)
                {
                    report.Add("Каталог юнитов: запись «" + ArcherRecruitUnitId + "» уже есть.");
                    return;
                }
            }

            units.arraySize++;
            SerializedProperty entry = units.GetArrayElementAtIndex(units.arraySize - 1);
            entry.FindPropertyRelative("_id").stringValue = ArcherRecruitUnitId;
            entry.FindPropertyRelative("_displayName").stringValue = ArcherRecruitUnitName;
            entry.FindPropertyRelative("_config").objectReferenceValue = archer;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(catalog); // только каталог

            report.Add("Каталог юнитов: добавлена запись " + ArcherRecruitUnitId + " («" + ArcherRecruitUnitName + "») → " + archer.name + ".");
        }

        // Казарма лучников открывает лучника: id дописывается в список юнитов RangedBarracksConfig.
        private static void EnsureBarracksUnlocks(string unitId, List<string> report)
        {
            BuildingConfigBase barracks = AssetDatabase.LoadAssetAtPath<BuildingConfigBase>(RangedBarracksConfigPath);
            if (barracks == null)
            {
                throw new InvalidOperationException($"Building config '{RangedBarracksConfigPath}' is missing.");
            }

            if (EditorUtility.IsDirty(barracks))
            {
                // сохраняли бы и чужие несохранённые правки конфига
                throw new InvalidOperationException($"'{RangedBarracksConfigPath}' has unsaved changes in the editor. Save or revert them first.");
            }

            SerializedObject serialized = new SerializedObject(barracks);
            SerializedProperty ids = serialized.FindProperty("_unlockedUnitIds");
            if (ids == null)
            {
                throw new InvalidOperationException($"'{RangedBarracksConfigPath}' has no serialized field '_unlockedUnitIds'.");
            }

            for (int i = 0; i < ids.arraySize; i++)
            {
                if (ids.GetArrayElementAtIndex(i).stringValue == unitId)
                {
                    report.Add("Казарма лучников уже открывает юнита «" + unitId + "».");
                    return;
                }
            }

            ids.arraySize++;
            ids.GetArrayElementAtIndex(ids.arraySize - 1).stringValue = unitId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(barracks); // только конфиг казармы лучников

            report.Add("Казарма лучников: добавлен юнит «" + unitId + "».");
        }

        // Точка армии вражеских лучников — маркёр с ArmyPoint в папке «Точки врагов», как «Точка врага 1–3».
        // Существующий маркёр не дублируется; число лучников на нём не меняется.
        private static void EnsureEnemyArcherPoint(Scene target, CombatUnitConfig enemyArcher, List<string> report)
        {
            GameObject combatRoot = FindRoot(target, TargetCombatRootName);
            if (combatRoot == null)
            {
                throw new InvalidOperationException($"The scene needs '{TargetCombatRootName}'.");
            }

            Transform group = FindOrCreateGroup(combatRoot.transform, EnemySpawnGroup);
            Transform existing = group.Find(EnemyArcherPointName);
            ArmyPoint point = existing != null ? existing.GetComponent<ArmyPoint>() : null;
            if (point != null)
            {
                report.Add("«" + EnemyArcherPointName + "» уже есть.");
            }
            else
            {
                GameObject marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(marker, "Add Archers");
                if (marker.scene != target)
                {
                    SceneManager.MoveGameObjectToScene(marker, target);
                }

                marker.name = EnemyArcherPointName;
                marker.transform.SetParent(group, false);
                marker.transform.position = EnemyArcherPointPosition;
                marker.transform.localScale = Vector3.one;
                Undo.DestroyObjectImmediate(marker.GetComponent<Collider>()); // у остальных маркёров коллайдера нет
                point = Undo.AddComponent<ArmyPoint>(marker);
                SerializedObject pointData = new SerializedObject(point);
                SerializedProperty count = pointData.FindProperty("_unitCount");
                if (count == null)
                {
                    throw new InvalidOperationException($"{nameof(ArmyPoint)} has no serialized field '_unitCount'.");
                }

                count.intValue = EnemyArcherCount;
                pointData.ApplyModifiedPropertiesWithoutUndo();
                report.Add("Создана «" + EnemyArcherPointName + "»: " + EnemyArcherCount + " вражеских лучника к северу от базы.");
            }

            SetReference(point, "_unitConfig", enemyArcher);
        }

        private static void SetNumber(SerializedObject serialized, string propertyName, float value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"{nameof(CombatUnitConfig)} has no serialized field '{propertyName}'.");
            }

            property.floatValue = value;
        }

        private static void SetFlag(SerializedObject serialized, string propertyName, bool value)
        {
            SerializedProperty property = serialized.FindProperty(propertyName);
            if (property == null)
            {
                throw new InvalidOperationException($"{nameof(CombatUnitConfig)} has no serialized field '{propertyName}'.");
            }

            property.boolValue = value;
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
            // точек врагов может не быть: с волнами сцена спавнит с краёв карты (AlignCombatWithAlexey2 их убирает)
            Transform[] enemySpawnMarkers = ReadMarkers(combatRoot, EnemySpawnGroup, optional: true);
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
            SetReference(combat, "_unitCatalog", EnsureUnitCatalog(report));
            Selection.activeGameObject = combatRoot;
            report.Add("CombatBootstrapper привязан к GridBootstrapper; массивы маркёров и точек армии заполнены по папкам сцены."
                + (gateMarkers.Length == 0 ? " Ворота не привязаны: нет папки «" + GateGroup + "»." : string.Empty));
        }

        // Каталог юнитов для найма. Создаётся с одной записью — id из казармы и конфиг союзника;
        // существующий каталог не меняется: состав юнитов в нём правится в инспекторе.
        private static UnitCatalog EnsureUnitCatalog(List<string> report)
        {
            UnitCatalog catalog = AssetDatabase.LoadAssetAtPath<UnitCatalog>(UnitCatalogPath);
            if (catalog != null)
            {
                report.Add("Каталог юнитов уже есть: «" + catalog.name + "», записей " + catalog.Count + ".");
                return catalog;
            }

            CombatUnitConfig allyConfig = AssetDatabase.LoadAssetAtPath<CombatUnitConfig>(AllyConfigPath);
            if (allyConfig == null)
            {
                throw new InvalidOperationException($"Unit config '{AllyConfigPath}' is missing.");
            }

            catalog = ScriptableObject.CreateInstance<UnitCatalog>();
            AssetDatabase.CreateAsset(catalog, UnitCatalogPath);

            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty units = serialized.FindProperty("_units");
            units.arraySize = 1;
            SerializedProperty entry = units.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("_id").stringValue = DefaultRecruitUnitId;
            entry.FindPropertyRelative("_displayName").stringValue = DefaultRecruitUnitName;
            entry.FindPropertyRelative("_config").objectReferenceValue = allyConfig;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssetIfDirty(catalog);

            report.Add("Создан каталог юнитов «" + catalog.name + "»: " + DefaultRecruitUnitId + " («" + DefaultRecruitUnitName + "») → " + allyConfig.name
                + ". Состав юнитов правится в инспекторе каталога.");
            return catalog;
        }

        // Замыкает базу: создаёт недостающие маркёры периметра — как «Стена 1–3», куб без коллайдера
        // в своей папке под CombatBootstrapper. Маркёры, уже существующие с таким именем, не трогает.
        private static void CreatePerimeterMarkers(Scene target, float cellSize, List<string> report)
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
                marker.transform.position = layout.Position * cellSize;
                marker.transform.localScale = layout.Scale * cellSize;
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

        private static GridBootstrapper FindGridBootstrapper(Scene target)
        {
            GameObject gridView = FindRoot(target, GridViewName);
            GridBootstrapper gridBootstrapper = gridView != null ? gridView.GetComponent<GridBootstrapper>() : null;
            if (gridBootstrapper == null)
            {
                throw new InvalidOperationException($"The scene needs '{GridViewName}' with a GridBootstrapper.");
            }

            return gridBootstrapper;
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
            SetMarkerCells(marker, cells, Mathf.Max(1, Mathf.RoundToInt(marker.localScale.y / grid.CellSize)));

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
            SetMarkerCells(marker, cells, Mathf.Max(1, Mathf.RoundToInt(marker.localScale.y / grid.CellSize)));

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
            SetMarkerCells(marker, cell, Vector3Int.one);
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
            SetMarkerCells(marker, cell, Vector3Int.one);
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
    }
}
