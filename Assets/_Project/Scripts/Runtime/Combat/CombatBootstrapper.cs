using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Grid;
using Hackathon.UI;
using Hackathon.Walls;

namespace Hackathon.Combat
{
    // Минимальный бустрап боевого модуля для личной тестовой сцены (сцена-локальный вход,
    // отдельный от GameBootstrapper — см. Docs/BOOTSTRAP_GUIDE.md).
    // Берёт готовую сетку карты у GridBootstrapper, расставляет по ней запретные зоны, ворота и точки армии,
    // делает главной целью врагов ратушу, строит юнитов, затем каждый кадр тикает систему боёв. Он же проводит
    // найм из казарм: клик по казарме открывает панель; выбранный отряд выходит из казармы и идёт к поставленной
    // точке армии.
    //
    // Раньше GridBootstrapper: клик по казарме должен открыть найм и снять режим стройки/сноса до того,
    // как BuildingPlacementView обработает тот же клик (иначе он успеет снести казарму).
    [DefaultExecutionOrder(-100)]
    public sealed class CombatBootstrapper : MonoBehaviour
    {
        // толщина таблички-плейсхолдера станции
        private const float StationPlateThickness = 0.02f;

        // подпись ратуши висит над её зданием (высота 1.8 у TownHall_Placeholder), в клетках
        private const float TownHallLabelHeight = 2.2f;

        // подпись ворот висит над их кубом, в клетках
        private const float GateLabelHeight = 0.9f;

        // правый клик считается коротким (отменяет найм), если кнопка отпущена не дальше этого от нажатия
        private const float CancelClickMaxPixels = 5f;

        // насколько выше центра юнита начинается снаряд: виден вылет из-за головы, а не из пола; в клетках
        private const float ProjectileHeight = 0.35f;

        // цвет ворот: деревянный куб в Play и рамка того же цвета в Scene
        private static readonly Color GateTint = new Color(0.55f, 0.36f, 0.2f);
        private static readonly Color GateGizmoColor = new Color(0.85f, 0.5f, 0.15f, 0.9f);

        [Header("Ассеты боёвки")]
        [Tooltip("Действие врага: идти к точке и атаковать её")]
        [SerializeField] private AttackPointActionSO _enemyAction;
        [Tooltip("Действие союзника: охранять свою станцию и атаковать врагов в радиусе")]
        [SerializeField] private UnitActionSO _allyAction;
        [Tooltip("Действие лучника союзников: дойти до точки армии на стене и стрелять с места")]
        [SerializeField] private UnitActionSO _archerAction;
        [Tooltip("Событие, которое срабатывает при смерти любого юнита")]
        [SerializeField] private UnitDiedEvent _unitDiedEvent;
        [Tooltip("Каталог юнитов для найма: связывает id юнита из казармы с конфигом юнита")]
        [SerializeField] private UnitCatalog _unitCatalog;
        [Tooltip("Панель найма в сцене (префаб RecruitPanel): весь UI авторингован, скрипт только заполняет его")]
        [SerializeField] private RecruitPanelView _recruitPanel;
        [Tooltip("Префаб снаряда лучника (модель стрелы). Пусто — снаряд рисуется тонким кубиком-трассером")]
        [SerializeField] private GameObject _projectilePrefab;
        [Tooltip("Префаб снаряда башен (шар требушета). Пусто — снаряд башни рисуется кубиком-трассером")]
        [SerializeField] private GameObject _towerProjectilePrefab;
        [Tooltip("Префаб полосы здоровья юнита. Пусто — юниты остаются без полосы (headless-тесты)")]
        [SerializeField] private UnitHealthBarView _healthBarPrefab;
        [Tooltip("Материал табличек клеток на полу (станции и точки армии). Пусто — в билде кубик CreatePrimitive фиолетовый: встроенный материал вырезается")]
        [SerializeField] private Material _armyPointPlateMaterial;

        [Header("Сетка карты")]
        [Tooltip("Бустраппер грида сцены: создаёт GridSystem в своём Awake. Оттуда боёвка берёт карту, стены и постройки")]
        [SerializeField] private GridBootstrapper _gridBootstrapper;

        [Header("Стены сцены")]
        [Tooltip("Маркеры запретных зон: позиция = центр, масштаб = размер. Клетки сетки под маркером становятся препятствиями — юниты их обходят")]
        [SerializeField] private Transform[] _forbiddenZones = Array.Empty<Transform>();

        [Header("Волны врагов")]
        [Tooltip("Настройка волн: сколько ждать до первой, перерыв между волнами и состав каждой волны. Пусто — точки армии врагов из сцены спавнят свои армии при старте")]
        [SerializeField] private CombatWaveConfig _waveConfig;

        [Header("Состояние игры и UI")]
        [Tooltip("Канал состояния игры: ESC ставит/снимает паузу, победа и поражение уходят в GameBootstrapper. Пусто — пауза и исход боя выключены")]
        [SerializeField] private GameStateEvent _gameStateChangedEvent;
        [Tooltip("Канал запросов состояния: ESC просит Paused/Playing, а применяет их GameBootstrapper")]
        [SerializeField] private GameStateRequestEvent _gameStateRequestEvent;
        [Tooltip("HUD волн (префаб WaveHud): номер волны, состав, живые враги, отсчёт и кнопка пропуска")]
        [SerializeField] private WaveHudView _waveHud;
        [Tooltip("Префаб кольца радиуса атаки башен. Пусто — кольца не показываются (visual-only, не ошибка запуска)")]
        [SerializeField] private RangeIndicatorView _rangeIndicator;
        [Tooltip("Меню паузы (префаб PauseMenu): ESC открывает, «Продолжить» возвращает в игру")]
        [SerializeField] private PauseMenuView _pauseMenu;

        [Header("Точки армии")]
        [Tooltip("Точки армии врагов (красные рамки в Scene): работают, только когда конфиг волн пуст")]
        [SerializeField] private ArmyPoint[] _enemySpawnPoints = Array.Empty<ArmyPoint>();
        [Tooltip("Точки армии союзников (зелёные рамки в Scene) — армия появляется в одной клетке сетки")]
        [SerializeField] private ArmyPoint[] _allySpawnPoints = Array.Empty<ArmyPoint>();
        [Tooltip("Маркеры точек сбора (станций) армий союзников — куда они возвращаются (бирюзовые плоские рамки). Клетка станции занимается за армию: строить на ней нельзя. Пусто — станция = точка появления")]
        [SerializeField] private Transform[] _allyStationPoints = Array.Empty<Transform>();

        [Header("Ворота")]
        [Tooltip("Маркёры ворот: позиция = центр, масштаб = размер. Союзники проходят через них всегда; врагам они мешают, пока ворота не разрушены")]
        [SerializeField] private Transform[] _gateMarkers = Array.Empty<Transform>();
        [Tooltip("Запас прочности каждых ворот")]
        [SerializeField, Min(1f)] private float _gateHealth = 200f;
        [Tooltip("Во сколько клеток условно обходится врагу ломка целых ворот: враг идёт в обход, пока обход не длиннее")]
        [SerializeField, Min(1)] private int _intactGatePathCost = PathfindingGrid.DefaultIntactGatePathCost;

        private GridSystem _grid;
        private BuildingSystem _buildings;
        private Camera _camera;
        private CombatDeployment _deployment;
        private PathfindingGrid _pathfinding;
        private CombatSystem _system;
        private TowerDefenseSystem _towerDefense;
        private TrophySystem _trophySystem;
        private PointTarget _pointTarget;
        private TownHallBuilding _townHall;
        private StructureView _townHallView;
        private readonly List<UnitView> _views = new List<UnitView>();
        private readonly List<Gate> _gates = new List<Gate>();
        private readonly List<Transform> _gateMarkersOfGates = new List<Transform>(); // маркёр i — ворота из _gates[i]
        private readonly List<StructureView> _gateViews = new List<StructureView>();
        private readonly List<ProjectileView> _projectiles = new List<ProjectileView>(); // летящие снаряды лучников

        // волны врагов: спавнер (чистая логика) и четыре стороны края карты, по которым он раскладывает врагов
        private CombatWaveSpawner _waves;
        private readonly List<Vector2Int>[] _edgeSides = new List<Vector2Int>[4];

        // найм из казарм
        private RecruitFlow _recruitFlow;
        private RecruitPurchase _recruitPurchase;
        private RecruitBuilding _recruitSource;
        private readonly Dictionary<CombatUnit, RecruitBuilding> _unitBarracks = new Dictionary<CombatUnit, RecruitBuilding>();
        private int _recruitedArmies;
        private IReadOnlyList<Vector2Int> _recruitSourceCells = Array.Empty<Vector2Int>(); // клетки казармы, из которой идёт найм
        private Vector2 _rightPressPosition;
        private bool _rightPressActive;
        private readonly Dictionary<Vector2Int, GameObject> _armyPointPlates = new Dictionary<Vector2Int, GameObject>(); // клетка → табличка нанятой точки армии
        private bool _tornDown; // TearDown уже выполнен: при выходе из Play он приходит и в OnApplicationQuit, и в OnDestroy
        private GameState _gameState = GameState.Playing;
        private bool _townHallDestroyed;
        private bool _outcomeRaised;

        // Start, а не Awake: сетку создаёт GridBootstrapper в своём Awake, а Start гарантированно
        // выполняется после всех Awake сцены — порядок задан без ScriptExecutionOrder.
        private void Start()
        {
            if (!ValidateRefs())
            {
                enabled = false;
                return;
            }

            _grid = _gridBootstrapper.Grid;
            if (_grid == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper: GridBootstrapper has no grid (see its errors above).");
                enabled = false;
                return;
            }

            // постройки грида нужны найму (клик по казарме), камера — чтобы узнать клетку под курсором
            _buildings = _gridBootstrapper.Buildings;
            _camera = Camera.main;
            if (_buildings == null || _camera == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper: GridBootstrapper exposes no buildings or the scene has no MainCamera; recruiting is impossible.");
                enabled = false;
                return;
            }

            if (_gridBootstrapper.Economy == null || _gridBootstrapper.Population == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper: GridBootstrapper exposes no economy or population; paid recruiting is impossible.");
                enabled = false;
                return;
            }

            if (!ValidateUnitCatalog())
            {
                enabled = false;
                return;
            }

            _deployment = new CombatDeployment(_grid);
            FitAllyLayoutToGrid();
            RefreshMarkerTransforms();
            ApplyForbiddenZones();
            CollectWallBounds();

            if (!PlaceGates() || !ArePointsOnGrid())
            {
                enabled = false;
                return;
            }

            _pathfinding = new PathfindingGrid(_grid, _intactGatePathCost, IsBarricadeCell);
            for (int i = 0; i < _gates.Count; i++)
            {
                _pathfinding.RegisterGate(_gates[i]);
            }

            // Ворота на кольцах стен строит WallSystem (GridBootstrapper.Walls); боёвка их не создаёт,
            // только регистрирует в поиске пути — пролом и ремонт видны ей вживую через IsBreached.
            IReadOnlyList<IGate> ringGates = _gridBootstrapper.Walls?.Gates;
            if (ringGates != null)
            {
                for (int i = 0; i < ringGates.Count; i++)
                {
                    _pathfinding.RegisterGate(ringGates[i]);
                }
            }

            if (!TryCreatePointTarget())
            {
                enabled = false;
                return;
            }

            _pointTarget.Destroyed += HandlePointDestroyed;
            _system = new CombatSystem(_unitDiedEvent);
            _system.Shot += HandleShot;
            _unitDiedEvent.Raised += HandleUnitDied;
            _towerDefense = new TowerDefenseSystem(_gridBootstrapper.Grid, _gridBootstrapper.Buildings, _system);
            _towerDefense.Shot += HandleTowerShot;
            if (_rangeIndicator != null)
            {
                _rangeIndicator.Initialize(_gridBootstrapper.Grid, _gridBootstrapper.Buildings,
                    _gridBootstrapper.Selection, _gridBootstrapper.Placement);
            }
            else
            {
                GameLog.Info(LogCategory.Gameplay,
                    $"{nameof(CombatBootstrapper)}: {nameof(_rangeIndicator)} is not assigned; tower range rings stay hidden.");
            }
            _trophySystem = new TrophySystem(_gridBootstrapper.Economy, _unitDiedEvent);

            if (_waveConfig != null)
            {
                _waves = new CombatWaveSpawner(_waveConfig, CanSpawnEnemyAt);
                for (int i = 0; i < _edgeSides.Length; i++)
                {
                    _edgeSides[i] = new List<Vector2Int>();
                }

                CombatWaveSpawner.BuildPerimeterSides(
                    _grid.Width, _grid.Height, _grid.Layout.EnemySpawnBorderWidth, _edgeSides);
            }

            int enemyCount = SpawnEnemies();
            int allyCount = SpawnAllies();
            if (allyCount > 0 && _gridBootstrapper.Population.CountSceneArmies)
            {
                _gridBootstrapper.Population.ForceAdd(allyCount); // гарнизон сцены занимает места населения, но не кап казармы
            }
            CreateRecruitFlow();
            CreateStationPlaceholders();
            CreateGateViews();
            CreateTownHallLabel();

            if (_gameStateChangedEvent != null)
            {
                _gameStateChangedEvent.Raised += OnGameStateChanged;
            }

            if (_waveHud != null)
            {
                _waveHud.Bind(GetWaveStatus, SkipWave);
            }

            if (_pauseMenu != null)
            {
                _pauseMenu.Bind(_gameStateChangedEvent, _gameStateRequestEvent);
            }

            if (_waves != null)
            {
                GameLog.Info(LogCategory.Gameplay,
                    $"Combat started on a {_grid.Width}x{_grid.Height} grid: {_waveConfig.Waves.Count} wave(s) of enemies from the map edges, "
                    + $"first in {_waveConfig.TimeToFirstWave}s, then every {_waveConfig.IntervalBetweenWaves}s; "
                    + $"{allyCount} allies in {_allySpawnPoints.Length} army point(s), {_gates.Count} gate(s).");
            }
            else
            {
                GameLog.Info(LogCategory.Gameplay,
                    $"Combat started on a {_grid.Width}x{_grid.Height} grid: {enemyCount} enemies in {_enemySpawnPoints.Length} army point(s), {allyCount} allies in {_allySpawnPoints.Length}, {_gates.Count} gate(s).");
            }
        }

        private bool ValidateRefs()
        {
            bool valid = true;

            if (_enemyAction == null || _allyAction == null || _unitDiedEvent == null || _unitCatalog == null
                || _gridBootstrapper == null || _recruitPanel == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper requires both actions, a UnitDiedEvent, a UnitCatalog, a GridBootstrapper and a RecruitPanelView.");
                valid = false;
            }

            if (_unitCatalog != null && UsesAlliedArchers() && _archerAction == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper: allied archers (a ranged unit in the UnitCatalog or at an ally army point) need their own action.");
                valid = false;
            }

            if (_waveConfig != null && !_waveConfig.TryValidate(out string waveError))
            {
                GameLog.Error(LogCategory.Gameplay, $"CombatBootstrapper: invalid wave config '{_waveConfig.name}': {waveError}");
                valid = false;
            }

            if (_waveConfig == null && _enemySpawnPoints.Length == 0)
            {
                GameLog.Warn(LogCategory.Gameplay, "CombatBootstrapper has neither a wave config nor enemy army points: no enemies will spawn.");
            }

            if (_allySpawnPoints.Length == 0)
            {
                GameLog.Warn(LogCategory.Gameplay, "CombatBootstrapper has no ally army points: no allies will spawn.");
            }

            return valid;
        }

        // Есть ли лучники союзников в каталоге найма или среди точек армии — им нужно действие лучника.
        private bool UsesAlliedArchers()
        {
            for (int i = 0; i < _unitCatalog.Count; i++)
            {
                if (IsArcher(_unitCatalog.GetAt(i).Config))
                {
                    return true;
                }
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] != null && IsArcher(_allySpawnPoints[i].UnitConfig))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsArcher(CombatUnitConfig config)
        {
            return config != null && config.IsRanged;
        }

        // Маркеры с клеточной привязкой (CombatGridMarker) переставляются под текущий размер клетки:
        // смена CellSize в конфиге не требует пересохранения сцены. Маркеры без компонента остаются мировыми.
        private void RefreshMarkerTransforms()
        {
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                if (_enemySpawnPoints[i] != null)
                {
                    RefreshMarker(_enemySpawnPoints[i].transform);
                }
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] != null)
                {
                    RefreshMarker(_allySpawnPoints[i].transform);
                }
            }

            for (int i = 0; i < _allyStationPoints.Length; i++)
            {
                RefreshMarker(_allyStationPoints[i]);
            }

            for (int i = 0; i < _forbiddenZones.Length; i++)
            {
                RefreshMarker(_forbiddenZones[i]);
            }

            for (int i = 0; i < _gateMarkers.Length; i++)
            {
                RefreshMarker(_gateMarkers[i]);
            }
        }

        // Подгоняет точки армии союзников под текущий inner: авторские смещения по оси атаки
        // сохраняются, а глубина (край базы или стена) считается от InnerZoneRect. Поэтому
        // размер карты и inner можно менять без правки сцены.
        private void FitAllyLayoutToGrid()
        {
            Hackathon.Grid.GridLayout layout = _grid.Layout;
            Vector2Int center = layout.CenterCell;
            int innerHalfX = (layout.InnerZoneRect.width - 1) / 2;
            int innerHalfY = (layout.InnerZoneRect.height - 1) / 2;

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                ArmyPoint point = _allySpawnPoints[i];
                if (point == null || point.UnitConfig == null)
                {
                    continue;
                }

                Vector2Int spawnCell;
                if (!_deployment.TryGetCellPosition(point.transform.position, out spawnCell, out _))
                {
                    continue; // вне карты — дальше валидация напишет понятную ошибку
                }

                Transform station = GetStationMarker(i);
                Vector2Int stationCell = spawnCell;
                if (station != null)
                {
                    _deployment.TryGetCellPosition(station.position, out stationCell, out _);
                }

                Vector2Int spawnOffset = spawnCell - center;
                Vector2Int stationOffset = stationCell - center;
                bool wall = point.UnitConfig.WallOnly;
                FitAllyOffset(ref spawnOffset, innerHalfX, innerHalfY, wall, false);
                FitAllyOffset(ref stationOffset, innerHalfX, innerHalfY, wall, true);

                Vector2Int fittedSpawn = center + spawnOffset;
                Vector2Int fittedStation = center + stationOffset;
                point.transform.position = _grid.CellToWorldCenter(fittedSpawn);
                if (station != null)
                {
                    station.position = _grid.CellToWorldCenter(fittedStation);
                }

                ApplyMarkerCells(point.transform, fittedSpawn);
                if (station != null)
                {
                    ApplyMarkerCells(station, fittedStation);
                }
            }
        }

        private static void FitAllyOffset(ref Vector2Int offset, int innerHalfX, int innerHalfY, bool wall, bool station)
        {
            bool vertical = Mathf.Abs(offset.y) >= Mathf.Abs(offset.x);
            int sign = vertical ? (offset.y < 0 ? -1 : 1) : (offset.x < 0 ? -1 : 1);
            int half = vertical ? innerHalfY : innerHalfX;
            int acrossHalf = vertical ? innerHalfX : innerHalfY;

            if (wall)
            {
                int depth = station ? half + 1 : half;
                if (vertical)
                {
                    offset.y = sign * depth;
                    offset.x = Mathf.Clamp(offset.x, -acrossHalf, acrossHalf);
                }
                else
                {
                    offset.x = sign * depth;
                    offset.y = Mathf.Clamp(offset.y, -acrossHalf, acrossHalf);
                }

                return;
            }

            int limit = station ? Mathf.Max(0, half - 1) : half;
            int magnitude = Mathf.Min(Mathf.Abs(vertical ? offset.y : offset.x), limit);
            if (vertical)
            {
                offset.y = sign * magnitude;
            }
            else
            {
                offset.x = sign * magnitude;
            }
        }

        private static void ApplyMarkerCells(Transform marker, Vector2Int cell)
        {
            CombatGridMarker cells = marker.GetComponent<CombatGridMarker>();
            if (cells == null || !cells.HasCells)
            {
                return;
            }

            Vector3Int size = cells.SizeCells;
            Vector2Int min = new Vector2Int(cell.x - size.x / 2, cell.y - size.z / 2);
            cells.SetCells(min, size);
        }

        private void RefreshMarker(Transform marker)
        {
            if (marker == null)
            {
                return;
            }

            CombatGridMarker cells = marker.GetComponent<CombatGridMarker>();
            if (cells == null || !cells.HasCells)
            {
                return;
            }

            RectInt rect = cells.Cells;
            Vector3 min = _grid.CellToWorldCenter(new Vector2Int(rect.xMin, rect.yMin));
            Vector3 max = _grid.CellToWorldCenter(new Vector2Int(rect.xMax - 1, rect.yMax - 1));
            Vector3Int size = cells.SizeCells;
            marker.position = new Vector3(
                (min.x + max.x) * 0.5f,
                0.5f * size.y * _grid.CellSize,
                (min.z + max.z) * 0.5f);
            marker.localScale = new Vector3(
                size.x * _grid.CellSize,
                size.y * _grid.CellSize,
                size.z * _grid.CellSize);
        }

        // Клетки под каждым маркером становятся препятствиями сетки: их видно в выделении клетки,
        // они выпадают из точек спавна врагов, а поиск пути их обходит.
        private void ApplyForbiddenZones()
        {
            for (int i = 0; i < _forbiddenZones.Length; i++)
            {
                Transform marker = _forbiddenZones[i];
                if (marker == null)
                {
                    GameLog.Warn(LogCategory.Gameplay, $"Wall marker {i + 1} is not assigned and was skipped.");
                    continue;
                }

                if (!CombatDeployment.TryGetZoneCells(_grid, marker.position, marker.lossyScale, out RectInt cells))
                {
                    GameLog.Warn(LogCategory.Gameplay,
                        $"Forbidden zone {marker.name} {marker.position} covers no grid cell and was skipped.");
                    continue;
                }

                int placed = _deployment.PlaceObstacles(cells);
                GameLog.Info(LogCategory.Gameplay, $"Forbidden zone {marker.name}: {placed} obstacle cell(s) at {cells}.");
            }
        }

        // Габариты стен сцены: свои стены — маркёры запретных зон, кольца стен — их виды (WallViewManager);
        // ворота — их маркёры. По ним клик по стене выбирает её клетку, а лучник встаёт на верх стены
        // (CombatDeployment).
        private void CollectWallBounds()
        {
            for (int i = 0; i < _forbiddenZones.Length; i++)
            {
                Transform marker = _forbiddenZones[i];
                if (marker != null)
                {
                    _deployment.AddWallBounds(new Bounds(marker.position, marker.lossyScale));
                }
            }

            for (int i = 0; i < _gateMarkers.Length; i++)
            {
                Transform marker = _gateMarkers[i];
                if (marker != null)
                {
                    _deployment.AddWallBounds(new Bounds(marker.position, marker.lossyScale)); // клик по воротам выбирает ворота, а не стену за ними
                }
            }

            WallViewManager wallViews = FindAnyObjectByType<WallViewManager>();
            if (wallViews == null)
            {
                return; // кольца стен в сцене нет
            }

            Renderer[] renderers = wallViews.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length; i++)
            {
                _deployment.AddWallBounds(renderers[i].bounds);
            }
        }

        // Ворота ставятся на свободные клетки — стены к этому моменту уже расставлены.
        // Маркёр, накрывающий занятую клетку или выходящий за карту, — ошибка: боёвка не стартует.
        private bool PlaceGates()
        {
            // без сокращения: в лог попадают все проблемные маркёры сразу
            bool valid = true;
            for (int i = 0; i < _gateMarkers.Length; i++)
            {
                Transform marker = _gateMarkers[i];
                if (marker == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"Gate marker {i + 1} is not assigned.");
                    valid = false;
                    continue;
                }

                if (!CombatDeployment.TryGetZoneCells(_grid, marker.position, marker.lossyScale, out RectInt cells))
                {
                    GameLog.Error(LogCategory.Gameplay, $"Gate {marker.name} {marker.position} covers no grid cell.");
                    valid = false;
                    continue;
                }

                if (!_deployment.TryPlaceGate(cells, _gateHealth, out Gate gate))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"Gate {marker.name} {marker.position} overlaps a wall, a building, another gate or the map border at {cells}.");
                    valid = false;
                    continue;
                }

                gate.Breached += HandleGateBreached;
                _gates.Add(gate);
                _gateMarkersOfGates.Add(marker);
                GameLog.Info(LogCategory.Gameplay, $"Gate {marker.name}: {gate.MaxHealth} HP at {cells}.");
            }

            return valid;
        }

        // Точки армии должны иметь верный конфиг и существующий Unity-тег и стоять на проходимых клетках
        // (не внутри запретной зоны, стены или ратуши); станции — на клетках, где сетка разрешает
        // ставить юнитов, и все на разных. Без конфига волн проверяются и точки врагов: с волнами они
        // могут оставаться в сцене, но не спавнят.
        private bool ArePointsOnGrid()
        {
            // без сокращения: в лог попадают все проблемные точки сразу
            bool valid = AreArmyPointsValid(_allySpawnPoints, "Ally army point")
                & AreSpawnCellsWalkable(_allySpawnPoints, "Ally army point")
                & AreStationsFree();

            if (_waves == null)
            {
                valid &= AreArmyPointsValid(_enemySpawnPoints, "Enemy army point")
                    & AreSpawnCellsWalkable(_enemySpawnPoints, "Enemy army point");
            }

            return valid;
        }

        // Конфиг юнитов точки должен быть верным, а его тег — существовать как Unity-тег:
        // тег типа ставится на объект юнита, а Unity бросает исключение для несуществующего тега.
        private static bool AreArmyPointsValid(ArmyPoint[] points, string role)
        {
            bool valid = true;
            var checkedTags = new HashSet<string>();
            for (int i = 0; i < points.Length; i++)
            {
                ArmyPoint point = points[i];
                if (point == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"{role} marker {i + 1} is not assigned.");
                    valid = false;
                    continue;
                }

                if (!point.TryValidate(out string configError))
                {
                    GameLog.Error(LogCategory.Gameplay, $"{role} {point.name} is invalid: {configError}");
                    valid = false;
                    continue;
                }

                string tag = point.UnitConfig.UnitTag;
                if (checkedTags.Add(tag) && !IsUnityTagDefined(tag))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"Unit tag '{tag}' (config '{point.UnitConfig.name}') is not defined in Project Settings > Tags and Layers. Run Hackathon/Combat/Sync Unit Tags.");
                    valid = false;
                }
            }

            return valid;
        }

        // Единственный способ узнать в рантайме, что Unity-тег существует — попробовать его поставить.
        private static bool IsUnityTagDefined(string tag)
        {
            GameObject probe = new GameObject();
            try
            {
                probe.tag = tag;
                return true;
            }
            catch (UnityException)
            {
                return false;
            }
            finally
            {
                Destroy(probe);
            }
        }

        // Каталог найма должен быть верным, а тег каждого его юнита — существовать как Unity-тег:
        // нанятый юнит получает тег типа при спавне (то же, что проверяется у точек армии).
        private bool ValidateUnitCatalog()
        {
            bool valid = true;
            if (!_unitCatalog.TryValidate(out string error))
            {
                GameLog.Error(LogCategory.Gameplay, $"Unit catalog '{_unitCatalog.name}' is invalid: {error}");
                valid = false;
            }

            var checkedTags = new HashSet<string>();
            for (int i = 0; i < _unitCatalog.Count; i++)
            {
                UnitCatalog.Unit unit = _unitCatalog.GetAt(i);
                if (unit.Config == null || !checkedTags.Add(unit.Config.UnitTag) || IsUnityTagDefined(unit.Config.UnitTag))
                {
                    continue; // неверный конфиг уже отмечён TryValidate
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Unit tag '{unit.Config.UnitTag}' (unit '{unit.Id}' in '{_unitCatalog.name}') is not defined in Project Settings > Tags and Layers. Run Hackathon/Combat/Sync Unit Tags.");
                valid = false;
            }

            return valid;
        }

        private bool AreSpawnCellsWalkable(ArmyPoint[] points, string role)
        {
            bool valid = true;
            for (int i = 0; i < points.Length; i++)
            {
                ArmyPoint point = points[i];
                if (point == null)
                {
                    continue; // уже отмечено в проверке точек армии
                }

                if (!TryGetCell(point.transform, role, out Vector2Int cell))
                {
                    valid = false;
                }
                else if (!_deployment.IsWalkable(cell))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"{role} {point.name} {point.transform.position} is on cell {cell} inside a forbidden zone or a wall.");
                    valid = false;
                }
            }

            return valid;
        }

        private bool AreStationsFree()
        {
            bool valid = true;
            for (int i = 0; i < _allyStationPoints.Length; i++)
            {
                if (_allyStationPoints[i] == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"Ally station marker {i + 1} is not assigned.");
                    valid = false;
                }
            }

            // станции двух армий не могут делить одну клетку
            var usedCells = new HashSet<Vector2Int>();
            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] == null)
                {
                    continue; // уже отмечено в проверке точек армии
                }

                Transform marker = GetStationMarker(i);
                bool wallStation = _allySpawnPoints[i].UnitConfig != null && _allySpawnPoints[i].UnitConfig.WallOnly;
                if (!TryGetCell(marker, "Ally station point", out Vector2Int cell))
                {
                    valid = false;
                }
                else if (wallStation && !_deployment.CanHostOnWall(cell))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"Ally wall station {marker.name} {marker.position} is on cell {cell} that cannot host an archer station (not a free wall cell).");
                    valid = false;
                }
                else if (!wallStation && !_deployment.CanPlaceStation(cell))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"Ally station point {marker.name} {marker.position} is on cell {cell} where the grid does not allow units (wall, building, forbidden zone or outside the base).");
                    valid = false;
                }
                else if (!usedCells.Add(cell))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"Ally station point {marker.name} {marker.position} shares cell {cell} with another ally station.");
                    valid = false;
                }
            }

            return valid;
        }

        // Клетка под маркером. false и ошибка в лог — маркер за пределами карты.
        private bool TryGetCell(Transform marker, string role, out Vector2Int cell)
        {
            if (_deployment.TryGetCellPosition(marker.position, out cell, out _))
            {
                return true;
            }

            GameLog.Error(LogCategory.Gameplay, $"{role} {marker.name} {marker.position} is outside the grid.");
            return false;
        }

        // Станция армии союзников — маркер с тем же номером; если его нет, станция = точка появления.
        private Transform GetStationMarker(int armyIndex)
        {
            return armyIndex < _allyStationPoints.Length && _allyStationPoints[armyIndex] != null
                ? _allyStationPoints[armyIndex]
                : _allySpawnPoints[armyIndex].transform;
        }

        // Враги: с конфигом волн армии не появляются при старте — они приходят волнами (TickWaves).
        // Без конфига работают точки армии врагов из сцены: юниты точки появляются в одной клетке, каждый
        // в своём слоте — так остаются рабочими тестовые раскладки.
        private int SpawnEnemies()
        {
            if (_waves != null)
            {
                return 0;
            }

            int spawned = 0;
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                ArmyPoint point = _enemySpawnPoints[i];
                if (point == null)
                {
                    continue;
                }

                // клетка точки проверена в ArePointsOnGrid — здесь она точно на карте
                _deployment.TryGetCellPosition(point.transform.position, out Vector2Int spawnCell, out _);
                Vector3 cellCenter = CellCenter(spawnCell, point.UnitConfig);
                int count = point.UnitCount;
                for (int slot = 0; slot < count; slot++)
                {
                    Vector3 position = ArmyFormation.GetPosition(cellCenter, slot, count, _grid.CellSize);
                    CombatUnit enemy = SpawnUnit(
                        point.UnitConfig, UnitTeam.Enemy, position, _enemyAction, _pointTarget, (i + 1) + "." + (slot + 1));

                    // у точки атаки враг встаёт в тот же слот клетки, что занимал в своей армии
                    Vector2 offset = ArmyFormation.GetOffset(slot, count, _grid.CellSize);
                    enemy.FormationOffset = new Vector3(offset.x, 0f, offset.y);
                    spawned++;
                }
            }

            return spawned;
        }

        // Армии союзников сцены: юниты точки появляются в клетке точки, а станция у них — маркер с тем же номером.
        private int SpawnAllies()
        {
            int spawned = 0;
            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                ArmyPoint point = _allySpawnPoints[i];
                if (point == null)
                {
                    continue;
                }

                // клетки точек проверены в ArePointsOnGrid — здесь они точно на карте
                _deployment.TryGetCellPosition(point.transform.position, out Vector2Int spawnCell, out _);
                _deployment.TryGetCellPosition(GetStationMarker(i).position, out Vector2Int stationCell, out _);
                // стена — станция лучника: он появляется сразу на стене, а не идёт к ней с пола
                spawned += SpawnAllyArmy(point.UnitConfig, point.UnitCount, spawnCell, stationCell, i, (i + 1) + ".",
                    onWall: point.UnitConfig.WallOnly);
            }

            return spawned;
        }

        // Армия союзников: юнит слота j появляется в слоте j клетки появления и возвращается в тот же слот
        // клетки станции. Станция занимается за армию: armyIndex — номер армии сцены, а для армии без номера
        // (нанята в бою) передаётся −1, и развёртка подбирает свободный. onWall — станция на клетке стены
        // (лучники): юниты встают на верх стены. march — отряд вышел из казармы: до станции он идёт пешком
        // и в пути не дерётся. Возвращает число появившихся юнитов.
        private int SpawnAllyArmy(
            CombatUnitConfig config, int count, Vector2Int spawnCell, Vector2Int stationCell, int armyIndex, string numberPrefix,
            bool onWall = false, bool march = false, List<CombatUnit> spawnedUnits = null)
        {
            Vector3 spawnCenter = CellCenter(spawnCell, config);
            Vector3 stationCenter = CellCenter(stationCell, config);
            if (onWall)
            {
                stationCenter.y += _deployment.GetWallTop(stationCell); // на стену лучник поднимается с пола
                if (!march)
                {
                    // стартовая армия уже стоит на посту: MarchToStation не сработает (IsMarching == false),
                    // поэтому на стену её ставим сразу, а не оставляем на полу навсегда
                    spawnCenter = stationCenter;
                }
            }

            int stationIndex = armyIndex;
            for (int slot = 0; slot < count; slot++)
            {
                CombatUnit ally = SpawnUnit(
                    config, UnitTeam.Ally, ArmyFormation.GetPosition(spawnCenter, slot, count, _grid.CellSize),
                    config.IsRanged ? _archerAction : _allyAction, null, numberPrefix + (slot + 1));
                spawnedUnits?.Add(ally);
                ally.StationPoint = ArmyFormation.GetPosition(stationCenter, slot, count, _grid.CellSize);
                if (march)
                {
                    ally.StartMarch(); // нанят в казарме: сначала идёт к точке армии, дерётся — когда дойдёт
                }

                stationIndex = ReserveStation(stationIndex, ally, stationCell, onWall);
            }

            return count;
        }

        // Точка сбора армии: её союзники делят одну клетку станции, занятую за армию на время её жизни.
        // armyIndex < 0 — у армии ещё нет номера, развёртка выделяет свободный. Возвращает номер армии.
        private int ReserveStation(int armyIndex, CombatUnit unit, Vector2Int cell, bool onWall)
        {
            int stationIndex = armyIndex;
            bool reserved = stationIndex >= 0
                ? _deployment.TryReserveStation(stationIndex, unit, cell, onWall)
                : _deployment.TryReserveNewStation(out stationIndex, unit, cell, onWall);
            if (!reserved)
            {
                // после AreStationsFree и проверки клетки найма сюда попасть нельзя — значит, сетку поменяли между проверкой и спавном
                GameLog.Error(LogCategory.Gameplay, $"Ally army could not reserve station cell {cell}.");
                return armyIndex;
            }

            return stationIndex;
        }

        // ---------- Найм из казарм ----------

        private void CreateRecruitFlow()
        {
            _recruitFlow = new RecruitFlow(_unitCatalog, CanPlaceArmyPoint, CanAffordRecruit, CanAddPopulation, CanFitInBarracks);
            _recruitFlow.ArmyRequested += HandleArmyRequested;
            _recruitFlow.Changed += ApplyPlacementHighlight; // подсветка клеток следует за режимом и выбранным юнитом

            // панель — префаб в сцене; рантайм-UI не создаём (правило UI)
            _recruitPanel.Bind(_recruitFlow, _gridBootstrapper.Population);
            ApplyPlacementHighlight();
        }

        // Найм платный: цена отряда = цена юнита × число, плюс одно место населения на юнита.
        private bool CanAffordRecruit(UnitCatalog.Unit unit, int count)
        {
            return _gridBootstrapper.Economy.CanAfford(RecruitPurchase.AggregateCost(unit.Cost, count));
        }

        private bool CanAddPopulation(int count)
        {
            return _gridBootstrapper.Population.CanAdd(count);
        }

        // В казарме должно хватить мест на весь отряд: воинов 5, лучников 4.
        private bool CanFitInBarracks(int count)
        {
            return _recruitSource != null && _recruitSource.AvailableUnits >= count;
        }

        // Пока выбирается, куда поставить отряд, красим клетки по правилу этого отряда: лучнику — только
        // свободные клетки стен, остальным — обычные клетки для юнитов. Вне постановки правило снимается
        // и подсветка снова общая.
        private void ApplyPlacementHighlight()
        {
            GridSelectionService selection = _gridBootstrapper.Selection;
            if (selection == null)
            {
                return;
            }

            if (_recruitFlow.CurrentPhase != RecruitFlow.Phase.Placing)
            {
                selection.SetPlacementRule(null);
                return;
            }

            UnitCatalog.Unit? unit = _recruitFlow.Selected;
            if (unit.HasValue && unit.Value.Config.WallOnly)
            {
                selection.SetPlacementRule(_deployment.CanHostOnWall);
                return;
            }

            selection.SetPlacementRule(_deployment.CanPlaceStation);
        }

        // Где можно поставить точку армии: лучник — только на свободную клетку стены, остальные юниты —
        // там, где сетка разрешает юнитов. И отряд должен суметь выйти из казармы: рядом с ней нужна
        // свободная клетка.
        private bool CanPlaceArmyPoint(UnitCatalog.Unit unit, Vector2Int cell)
        {
            bool cellFree = unit.Config.WallOnly ? _deployment.CanHostOnWall(cell) : _deployment.CanPlaceStation(cell);
            return cellFree && _deployment.TryGetDeploymentCell(_recruitSourceCells, cell, out _);
        }

        // Ввод найма. Клик левой кнопкой по сетке: казарма открывает найм, клик мимо — закрывает, в режиме
        // постановки клетка становится точкой армии. Короткий правый клик (длинный ведёт камеру) отменяет
        // постановку точки; на открытом выборе юнита он остаётся за гридом (снятие выделения, выход из стройки).
        // Клетка считается здесь, а не берётся из выделения грида: повторный клик по уже выделенной клетке
        // событие не вызывает, а клетку казармы только что выделили, когда её строили.
        private void HandleRecruitInput()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                _rightPressActive = false;
                return;
            }

            Vector2 position = mouse.position.ReadValue();
            if (mouse.rightButton.wasPressedThisFrame)
            {
                _rightPressPosition = position;
                _rightPressActive = true;
            }

            if (_rightPressActive && mouse.rightButton.wasReleasedThisFrame)
            {
                _rightPressActive = false;
                if ((position - _rightPressPosition).sqrMagnitude <= CancelClickMaxPixels * CancelClickMaxPixels)
                {
                    _recruitFlow.CancelPlacement();
                }
            }

            if (!mouse.leftButton.wasPressedThisFrame || _recruitPanel.IsPointerOverPanel)
            {
                return; // клик по панели найма — не команда сетке
            }

            Ray ray = _camera.ScreenPointToRay(position);
            HandleCellClick(_deployment.TryGetCellUnderRay(ray, out Vector2Int hit) ? hit : (Vector2Int?)null);
        }

        private void HandleCellClick(Vector2Int? cell)
        {
            if (!cell.HasValue)
            {
                _recruitFlow.Cancel(); // мимо карты
                return;
            }

            // В режиме сноса клик — команда сноса, а не выбор казармы. CombatBootstrapper обновляется
            // раньше BuildingPlacementView, поэтому без этой проверки найм перехватывал бы клик и
            // казарму нельзя было бы снести.
            if (_gridBootstrapper.Placement != null && _gridBootstrapper.Placement.IsDemolishMode)
            {
                _recruitFlow.Cancel();
                return;
            }

            if (_recruitFlow.CurrentPhase == RecruitFlow.Phase.Placing)
            {
                _recruitFlow.TryPlace(cell.Value);
                return;
            }

            if (_buildings.TryGetBuilding(cell.Value, out BuildingBase building) && building is RecruitBuilding barracks)
            {
                OpenRecruit(barracks);
            }
            else
            {
                _recruitFlow.Cancel();
            }
        }

        // Панель открывается всегда, когда казарма что-то предлагает: если не хватает населения, мест
        // в казарме или ресурсов, она сама покажет причину и выключит подтверждение. Тихо игнорировать
        // клик нельзя — игрок не понимает, почему найм не работает.
        private void OpenRecruit(RecruitBuilding barracks)
        {
            // Клик по казарме — это выбор найма, а не стройка: режим стройки/сноса снимаем до открытия
            // панели, иначе он остаётся висеть и следующий клик по карте строит или сносит.
            _gridBootstrapper.Placement?.ExitMode();

            Vector2Int cell = barracks.OriginCell;
            Vector3 center = _grid.CellToWorldCenter(cell);
            string source = "Казарма (" + center.x.ToString("0") + ", " + center.z.ToString("0") + ")";
            _recruitSource = barracks;
            if (!_recruitFlow.TryOpen(source, barracks.UnlockedUnitIds, out string skippedIds))
            {
                _recruitSource = null;
                GameLog.Error(LogCategory.Gameplay,
                    $"Barracks at {cell} unlocks no unit from '{_unitCatalog.name}': '{string.Join("', '", ToArray(barracks.UnlockedUnitIds))}'.");
                return;
            }

            _recruitSourceCells = barracks.OccupiedCells; // отряд выйдет из этой казармы
            if (skippedIds.Length > 0)
            {
                GameLog.Warn(LogCategory.Gameplay,
                    $"Barracks at {cell} unlocks units missing from '{_unitCatalog.name}': '{skippedIds}'. They are not offered.");
            }
        }

        private static string[] ToArray(IReadOnlyList<string> values)
        {
            var array = new string[values.Count];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = values[i];
            }

            return array;
        }

        // Отряд нанят: покупка (ресурсы + места населения + места казармы) уже прошла, отряд выходит
        // из казармы в соседнюю клетку и идёт к поставленной точке армии.
        private void HandleArmyRequested(UnitCatalog.Unit unit, int count, Vector2Int cell)
        {
            _recruitPurchase = new RecruitPurchase(
                _gridBootstrapper.Economy,
                _gridBootstrapper.Population,
                _recruitSource);
            if (!_recruitPurchase.TryPurchase(unit, count, out string error))
            {
                GameLog.Warn(LogCategory.Gameplay, $"Recruit rejected: {error}");
                return;
            }

            // клетка выхода проверена, когда точку ставили (CanPlaceArmyPoint)
            if (!_deployment.TryGetDeploymentCell(_recruitSourceCells, cell, out Vector2Int exitCell))
            {
                RefundPurchase(unit, count);
                GameLog.Error(LogCategory.Gameplay,
                    $"Recruited army cannot leave the barracks: no free cell next to it (army point {cell}); the purchase was refunded.");
                return;
            }

            bool onWall = unit.Config.WallOnly;
            _recruitedArmies++;
            var spawnedUnits = new List<CombatUnit>(count);
            SpawnAllyArmy(unit.Config, count, exitCell, cell, -1, "найм " + _recruitedArmies + ".", onWall, march: true, spawnedUnits);
            for (int i = 0; i < spawnedUnits.Count; i++)
            {
                _unitBarracks[spawnedUnits[i]] = _recruitSource;
            }

            _gridBootstrapper.ReactToArmySent(); // король в углу: отряд ушёл из казармы
            if (onWall)
            {
                GameLog.Info(LogCategory.Gameplay,
                    $"Recruited {count} x '{unit.Id}': the squad leaves the barracks at {exitCell} and marches to the wall at {cell}.");
                return; // на стене табличка не нужна: точку армии видно по самим лучникам
            }

            // табличка на полу, как у станций сцены: видно, куда поставлена точка армии
            Vector3 center = _grid.CellToWorldCenter(cell);
            GameObject plate = CreatePlate("Точка армии (найм " + _recruitedArmies + ")", center);
            _armyPointPlates.Add(cell, plate);

            GameLog.Info(LogCategory.Gameplay,
                $"Recruited {count} x '{unit.Id}': the squad leaves the barracks at {exitCell} and marches to the army point at {cell}.");
        }

        // Покупка прошла, но отряд не смог выйти из казармы: возвращаем ресурсы, места и кап казармы.
        private void RefundPurchase(UnitCatalog.Unit unit, int count)
        {
            IReadOnlyList<ResourceAmount> cost = RecruitPurchase.AggregateCost(unit.Cost, count);
            for (int i = 0; i < cost.Count; i++)
            {
                _gridBootstrapper.Economy.Grant(cost[i].Type, cost[i].Amount);
            }

            _gridBootstrapper.Population.Remove(count);
            _recruitSource.UnregisterRecruited(count);
        }

        // Табличка нанятой точки армии уходит вместе с погибшей армией; станции сцены она не касается.
        private void RemoveArmyPointPlate(CombatUnit unit)
        {
            if (!_deployment.TryGetCellPosition(unit.StationPoint, out Vector2Int cell, out _)
                || !_armyPointPlates.TryGetValue(cell, out GameObject plate)
                || _deployment.HasStationAt(cell))
            {
                return;
            }

            Destroy(plate);
            _armyPointPlates.Remove(cell);
        }

        private CombatUnit SpawnUnit(CombatUnitConfig config, UnitTeam team, Vector3 position, UnitActionSO action,
            PointTarget pointTarget, string number)
        {
            CombatUnit unit = _system.Spawn(config, team, position, _pathfinding, action, pointTarget);

            GameObject placeholder = GameObject.CreatePrimitive(team == UnitTeam.Enemy
                ? PrimitiveType.Cube
                : PrimitiveType.Sphere);
            // понятные имена в иерархии: Враг 2.3 — третий юнит второй точки армии
            placeholder.name = (team == UnitTeam.Enemy ? "Враг " : "Союзник ") + number;
            placeholder.transform.position = position;
            placeholder.tag = config.UnitTag; // тег проверен до спавна (AreArmyPointsValid, ValidateUnitCatalog)

            UnitView view = placeholder.AddComponent<UnitView>();
            view.Bind(unit, config.ViewScale * _grid.CellSize, _camera, _healthBarPrefab);
            view.AttachModel(config.ModelPrefab); // пусто в конфиге — юнит остаётся примитивом
            _views.Add(view);
            return unit;
        }

        // Центр клетки на полу сетки. Юнит — шар или куб единичного размера, уменьшенный
        // до ViewScale, поэтому его центр стоит на высоте половины размера.
        private Vector3 CellCenter(Vector2Int cell, CombatUnitConfig config)
        {
            Vector3 center = _grid.CellToWorldCenter(cell);
            center.y += 0.5f * config.ViewScale * _grid.CellSize;
            return center;
        }

        // Табличка на полу под армией: показывает клетку станции.
        private void CreateStationPlaceholders()
        {
            int count = Mathf.Min(_allyStationPoints.Length, _allySpawnPoints.Length);
            for (int i = 0; i < count; i++)
            {
                // стена — не пол: под лучником на стене куба-плейсхолдера быть не должно
                if (_allySpawnPoints[i] == null || _allySpawnPoints[i].UnitConfig == null
                    || _allySpawnPoints[i].UnitConfig.WallOnly)
                {
                    continue;
                }

                Transform marker = _allyStationPoints[i];
                if (marker == null || !_deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out _))
                {
                    continue;
                }

                Vector3 center = _grid.CellToWorldCenter(cell);
                CreatePlate("Станция армии " + (i + 1) + " (плейсхолдер)", center);
            }
        }

        // Табличка клетки на полу: кубик 0.9 клетки толщиной StationPlateThickness. Материал — ассет из сцены:
        // у кубика CreatePrimitive в билде нет материала (встроенный вырезается), и он рисуется фиолетовым.
        private GameObject CreatePlate(string name, Vector3 center)
        {
            GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = name;
            plate.transform.position = new Vector3(center.x, center.y + StationPlateThickness * 0.5f, center.z);
            plate.transform.localScale = new Vector3(_grid.CellSize * 0.9f, StationPlateThickness, _grid.CellSize * 0.9f);

            MeshRenderer meshRenderer = plate.GetComponent<MeshRenderer>();
            if (meshRenderer != null && _armyPointPlateMaterial != null)
            {
                meshRenderer.sharedMaterial = _armyPointPlateMaterial;
            }

            return plate;
        }

        // Главная цель врагов — ратуша: BuildingSystem создаёт её первой. false — ратуши в постройках нет.
        private bool TryCreatePointTarget()
        {
            IReadOnlyList<BuildingBase> buildings = _buildings.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i] is TownHallBuilding townHall)
                {
                    _townHall = townHall;
                    _pointTarget = new PointTarget(townHall, _grid);
                    return true;
                }
            }

            GameLog.Error(LogCategory.Gameplay,
                "CombatBootstrapper: the grid has no town hall, so the enemies would have nothing to attack.");
            return false;
        }

        // Подпись ратуши с её прочностью — по ней видно, как враги её рушат. Здание рисует BuildingViewManager,
        // поэтому подпись висит на собственном пустом объекте в центре ратуши и переживает его: после
        // разрушения она остаётся со словами «Ратуша разрушена».
        private void CreateTownHallLabel()
        {
            GameObject labelObject = new GameObject("Ратуша (подпись)");
            labelObject.transform.position = _grid.CellToWorldCenter(_townHall.OriginCell);
            _townHallView = labelObject.AddComponent<StructureView>();
            _townHallView.Bind(_townHall, "Ратуша", "Ратуша разрушена", null, TownHallLabelHeight * _grid.CellSize);
        }

        // Куб-маркёр ворот получает подпись с прочностью и деревянный цвет — так ворота отличить от стен.
        // Компонент добавляется в рантайме; после выхода из Play маркёр снова обычный объект сцены.
        private void CreateGateViews()
        {
            for (int i = 0; i < _gates.Count; i++)
            {
                Transform marker = _gateMarkersOfGates[i];
                StructureView view = marker.gameObject.AddComponent<StructureView>();
                view.Bind(_gates[i], marker.name, marker.name + " разрушены", GateTint, GateLabelHeight * _grid.CellSize);
                _gateViews.Add(view);
            }
        }

        // Рамки в окне Scene: видно, где кто появится и что где находится.
        // Саму сетку рисует GridDebugView.
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
            for (int i = 0; i < _forbiddenZones.Length; i++)
            {
                if (_forbiddenZones[i] != null)
                {
                    Gizmos.DrawWireCube(_forbiddenZones[i].position, _forbiddenZones[i].lossyScale);
                }
            }

            Gizmos.color = GateGizmoColor;
            for (int i = 0; i < _gateMarkers.Length; i++)
            {
                if (_gateMarkers[i] != null)
                {
                    Gizmos.DrawWireCube(_gateMarkers[i].position, _gateMarkers[i].lossyScale);
                }
            }

            Gizmos.color = Color.red;
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                if (_enemySpawnPoints[i] != null)
                {
                    Gizmos.DrawWireCube(_enemySpawnPoints[i].transform.position, Vector3.one * 0.8f);
                }
            }

            Gizmos.color = Color.green;
            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] != null)
                {
                    Gizmos.DrawWireCube(_allySpawnPoints[i].transform.position, Vector3.one * 0.8f);
                }
            }

            Gizmos.color = new Color(0.2f, 1f, 0.6f, 1f);
            int stationCount = Mathf.Min(_allyStationPoints.Length, _allySpawnPoints.Length);
            for (int i = 0; i < stationCount; i++)
            {
                if (_allyStationPoints[i] != null)
                {
                    Gizmos.DrawWireCube(_allyStationPoints[i].position, new Vector3(0.7f, 0.1f, 0.7f));
                }
            }
        }

        private void Update()
        {
            if (_system == null)
            {
                return;
            }

            HandleEscape();

            if (_gameState != GameState.Playing)
            {
                _rangeIndicator?.Hide(); // пауза/победа/поражение не должны оставлять кольцо на экране
                return;
            }

            _system.Tick(Time.deltaTime);
            _towerDefense?.Tick(Time.deltaTime);
            _rangeIndicator?.Tick();
            TickWaves(Time.deltaTime);

            // Погибшие сначала доигрывают позу смерти и только потом удаляются вместе с вьюхой.
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                UnitView view = _views[i];
                if (view.TickDeath(Time.deltaTime))
                {
                    Destroy(view.gameObject);
                    _views.RemoveAt(i);
                    continue;
                }

                view.Sync();
            }

            if (_townHallView != null)
            {
                _townHallView.Sync();
            }

            for (int i = 0; i < _gateViews.Count; i++)
            {
                _gateViews[i].Sync();
            }

            for (int i = _projectiles.Count - 1; i >= 0; i--)
            {
                if (!_projectiles[i].Tick(Time.deltaTime))
                {
                    _projectiles.RemoveAt(i); // прилетевший снаряд удалил себя сам
                }
            }

            _recruitPanel.Tick();
            HandleRecruitInput();
            _waveHud?.Tick();
            EvaluateOutcome();
        }

        // ESC в одном месте: сначала снимает режим стройки/сноса, затем закрывает поток найма и только потом
        // ставит или снимает паузу. Won/Lost ESC игнорируют — иначе GameStateController получил бы
        // недопустимый переход Won/Lost -> Paused. Режим стройки снимает сам BuildingPlacementView в этом же
        // кадре, поэтому здесь ESC не потребляется.
        private void HandleEscape()
        {
            if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                return;
            }

            if (_gameState != GameState.Playing && _gameState != GameState.Paused)
            {
                return;
            }

            if (_gameState == GameState.Playing)
            {
                BuildingPlacementView placement = _gridBootstrapper.Placement;
                if (placement != null && placement.IsModeActive)
                {
                    return;
                }

                if (_recruitFlow != null)
                {
                    if (_recruitFlow.CurrentPhase == RecruitFlow.Phase.Placing)
                    {
                        _recruitFlow.CancelPlacement(); // панель остаётся на выборе отряда
                        return;
                    }

                    if (_recruitFlow.CurrentPhase == RecruitFlow.Phase.Choosing)
                    {
                        _recruitFlow.Cancel(); // открытый выбор закрывается
                        return;
                    }
                }
            }

            RequestState(_gameState == GameState.Playing ? GameState.Paused : GameState.Playing);
        }

        private void RequestState(GameState state)
        {
            _gameStateRequestEvent?.Raise(state);
        }

        private void OnGameStateChanged(GameState state)
        {
            _gameState = state;
            if (state != GameState.Playing)
            {
                _rangeIndicator?.Hide();
            }
        }

        // Волны врагов: таймер спавнера, затем выпуск всей подготовленной волны за кадр (враги на разных
        // краях, в пути они не дерутся). Идёт после Tick системы: свежая волна встаёт в пустые клетки,
        // освободившиеся за прошлые кадры. Ограничения на «за кадр» нет — волна небольшая (до 200).
        private void TickWaves(float deltaTime)
        {
            if (_waves == null || _waves.IsFinished || !_waves.Tick(deltaTime))
            {
                return;
            }

            if (!_waves.TryArmNextWave(_edgeSides))
            {
                return; // край застроен: попробуем снова, таймер стоит на нуле
            }

            int spawned = 0;
            while (_waves.TryTakeNextEnemy(out CombatUnitConfig config, out Vector2Int cell))
            {
                SpawnWaveEnemy(config, cell);
                spawned++;
            }

            if (spawned > 0)
            {
                GameLog.Info(LogCategory.Gameplay,
                    $"Wave {_waves.SentWaves} spawned: {spawned} enemies on the map edges, all marching to the town hall.");
            }
        }

        // Враг волны: появляется в центре свободной клетки края и идёт к ратуше (AttackPointActionSO).
        // В пути он ни с кем не дерётся, но его можно бить.
        private void SpawnWaveEnemy(CombatUnitConfig config, Vector2Int cell)
        {
            Vector3 position = CellCenter(cell, config);
            CombatUnit enemy = SpawnUnit(config, UnitTeam.Enemy, position, _enemyAction, _pointTarget,
                _waves.SentWaves + "." + (CountEnemies() + 1));
            enemy.StartMarch();
        }

        // Снимок волн для HUD. Без конфига волн возвращается default: HUD скрыт, сцена-песочница не «побеждает».
        public WaveStatus GetWaveStatus()
        {
            if (_waves == null)
            {
                return default;
            }

            return new WaveStatus(
                _waves.CurrentWave,
                _waves.TotalWaves,
                _waves.CurrentWaveEnemyCount,
                CountEnemies(),
                _waves.SecondsToNextWave,
                _waves.CanSkip,
                _waves.IsFinished);
        }

        // Пропуск перерыва: следующая волна придёт на ближайшем тике. Во время паузы и после последней волны
        // кнопка не работает.
        public void SkipWave()
        {
            if (_gameState != GameState.Playing || _waves == null)
            {
                return;
            }

            _waves.SkipDelay();
        }

        private int CountEnemies()
        {
            int count = 0;
            IReadOnlyList<CombatUnit> units = _system.Units;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].Team == UnitTeam.Enemy && !units[i].IsDead)
                {
                    count++;
                }
            }

            return count;
        }

        // Живые союзники: мёртвые остаются в Units до следующего RemoveDead, поэтому IsDead обязателен.
        private int CountAllies()
        {
            int count = 0;
            IReadOnlyList<CombatUnit> units = _system.Units;
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].Team == UnitTeam.Ally && !units[i].IsDead)
                {
                    count++;
                }
            }

            return count;
        }

        // Исход проверяется после всех тиков кадра: убитые башней уже помечены IsDead и не считаются живыми.
        // Запрос уходит один раз — повторные Won/Lost не нужны.
        private void EvaluateOutcome()
        {
            if (_outcomeRaised)
            {
                return;
            }

            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                _waves != null,
                _waves != null && _waves.IsFinished,
                CountEnemies(),
                CountAllies(),
                _townHallDestroyed);

            if (outcome == BattleOutcome.None)
            {
                return;
            }

            _outcomeRaised = true;
            RequestState(outcome == BattleOutcome.Victory ? GameState.Won : GameState.Lost);
        }

        // Клетка края свободна для спавна: на карте, проходима и еще никем не занята (стеной, постройкой
        // или уже появившимся врагом).
        private bool CanSpawnEnemyAt(Vector2Int cell)
        {
            return _deployment.IsWalkable(cell);
        }

        // Внешнее кольцо стен — низкая барикада: сквозь неё стреляют, поэтому она не блокирует обзор
        // (ходить сквозь неё по-прежнему нельзя — MeshCollider не нужен, решает занятость клетки).
        private bool IsBarricadeCell(Vector2Int cell)
        {
            if (!_grid.TryGetCell(cell, out GridCell value))
            {
                return false;
            }

            if (value.Occupant == CellOccupantType.OuterWall)
            {
                return true; // внешнее кольцо — низкая баррикада: сквозь неё стреляют, но не ходят
            }

            BuildingBase building;
            return _buildings.TryGetBuilding(cell, out building) && building is BarrierBuilding;
        }

        // Выстрел лучника: снаряд летит от стрелка (чуть выше центра) к цели. Урон к этому моменту уже нанесён.
        private void HandleShot(CombatUnit shooter, Vector3 target)
        {
            float projectileHeight = ProjectileHeight * _grid.CellSize;
            SpawnProjectile(
                _projectilePrefab,
                shooter.Position + Vector3.up * projectileHeight,
                target,
                "Снаряд");
        }

        // Выстрел башни: снаряд летит из центра её клетки к цели. Урон к этому моменту уже нанесён.
        // Требушет (AoE) бросает шар по дуге вверх; сторожевая башня стреляет тем же снарядом, что и лучник.
        private void HandleTowerShot(AttackBuilding tower, CombatUnit target)
        {
            float projectileHeight = ProjectileHeight * _grid.CellSize;
            Vector3 from = _grid.CellToWorldCenter(tower.OriginCell) + Vector3.up * projectileHeight;
            Vector3 to = target.Position + Vector3.up * projectileHeight;
            if (tower.IsAoe)
            {
                float arcHeight = Mathf.Clamp(Vector3.Distance(from, to) * 0.3f, _grid.CellSize, 3f * _grid.CellSize);
                SpawnProjectile(_towerProjectilePrefab, from, to, "Снаряд требушета", arcHeight);
                return;
            }

            SpawnProjectile(_projectilePrefab, from, to, "Снаряд башни");
        }

        private void SpawnProjectile(GameObject prefab, Vector3 from, Vector3 to, string projectileName, float arcHeight = 0f)
        {
            GameObject projectile = prefab != null
                ? Instantiate(prefab)
                : GameObject.CreatePrimitive(PrimitiveType.Cube);

            // у кубика-плейсхолдера убираем коллайдер: он не должен ловить клики по сетке
            if (prefab == null)
            {
                Collider body = projectile.GetComponent<Collider>();
                if (body != null)
                {
                    Destroy(body);
                }
            }

            projectile.name = projectileName;
            projectile.transform.localScale *= _grid.CellSize;
            ProjectileView view = projectile.GetComponent<ProjectileView>();
            if (view == null)
            {
                view = projectile.AddComponent<ProjectileView>();
            }

            view.Bind(from, to, prefab != null, arcHeight, _grid.CellSize);
            _projectiles.Add(view);
        }

        private void HandleUnitDied(CombatUnit unit)
        {
            _deployment.ReleaseStation(unit); // клетка станции освобождается, когда армия погибла целиком
            RemoveArmyPointPlate(unit);

            if (unit.Team == UnitTeam.Ally)
            {
                _gridBootstrapper.Population.Remove(1); // смерть освобождает место населения
                if (_unitBarracks.TryGetValue(unit, out RecruitBuilding barracks))
                {
                    barracks.UnregisterRecruited(1); // и место в казарме, из которой юнит нанят
                    _unitBarracks.Remove(unit);
                }
            }

            // Вьюха не удаляется сразу: юнит ложится и доигрывает смерть, а Update уберёт его
            // через TickDeath. Логика юнита к этому моменту уже удалена из CombatSystem.
            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i].Unit == unit)
                {
                    _views[i].BeginDeath();
                }
            }
        }

        // Ратуша разрушена — главная цель врагов достигнута. Враги после этого точку не атакуют
        // (AttackPointActionSO). Исход поднимает EvaluateOutcome в этом же кадре; здесь только флаг.
        private void HandlePointDestroyed()
        {
            _townHallDestroyed = true;
            GameLog.Info(LogCategory.Gameplay, "Town hall is destroyed: the enemies reached their goal.");
        }

        // Ворота разрушены: проход открыт, и для поиска пути он дешевле целых ворот —
        // враги строят маршруты заново.
        private void HandleGateBreached(Gate gate)
        {
            GameLog.Info(LogCategory.Gameplay, $"Gate at {gate.Center} is breached.");

            for (int i = 0; i < _system.Units.Count; i++)
            {
                CombatUnit unit = _system.Units[i];
                if (unit.Team == UnitTeam.Enemy)
                {
                    unit.InvalidatePath();
                }
            }
        }

        // Разбор боёвки заявлен и на выходе из приложения, и на OnDestroy. При выходе из Play порядок OnDestroy
        // между объектами сцены не гарантирован: если сначала разобран GridBootstrapper, освобождать клетки его
        // сетки уже не в чем (ObjectDisposedException). OnApplicationQuit приходит раньше всех OnDestroy —
        // пока сетка и панель найма ещё живы.
        private void OnApplicationQuit()
        {
            TearDown();
        }

        private void OnDestroy()
        {
            TearDown();
        }

        private void TearDown()
        {
            if (_tornDown)
            {
                return;
            }

            _tornDown = true;

            if (_gameStateChangedEvent != null)
            {
                _gameStateChangedEvent.Raised -= OnGameStateChanged;
            }

            if (_waveHud != null)
            {
                _waveHud.Dispose();
                _waveHud = null;
            }

            if (_rangeIndicator != null)
            {
                _rangeIndicator.Dispose();
                _rangeIndicator = null;
            }

            if (_pauseMenu != null)
            {
                _pauseMenu.Dispose();
                _pauseMenu = null;
            }

            if (_unitDiedEvent != null)
            {
                _unitDiedEvent.Raised -= HandleUnitDied;
            }

            if (_system != null)
            {
                _system.Shot -= HandleShot;
            }

            if (_pointTarget != null)
            {
                _pointTarget.Destroyed -= HandlePointDestroyed;
                _pointTarget.Dispose(); // отписывает точку от событий ратуши
            }

            for (int i = 0; i < _gates.Count; i++)
            {
                _gates[i].Breached -= HandleGateBreached;
            }

            if (_recruitFlow != null)
            {
                _recruitFlow.ArmyRequested -= HandleArmyRequested;
                _recruitFlow.Changed -= ApplyPlacementHighlight;
                _recruitFlow = null;
            }

            _recruitPurchase = null;
            _recruitSource = null;
            _unitBarracks.Clear();

            // подсветка снова общая: правила постановки отряда больше нет
            if (_gridBootstrapper != null && _gridBootstrapper.Selection != null)
            {
                _gridBootstrapper.Selection.SetPlacementRule(null);
            }

            // панель найма — отдельный объект сцены; отписываемся от потока найма, сам объект не удаляем
            if (_recruitPanel != null)
            {
                _recruitPanel.Dispose();
                _recruitPanel = null;
            }

            foreach (KeyValuePair<Vector2Int, GameObject> plate in _armyPointPlates)
            {
                if (plate.Value != null)
                {
                    Destroy(plate.Value);
                }
            }

            _armyPointPlates.Clear();

            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i] != null)
                {
                    Destroy(_views[i].gameObject);
                }
            }

            _views.Clear();
            if (_townHallView != null)
            {
                Destroy(_townHallView.gameObject); // подпись ратуши — вместе с её объектом
            }

            _townHallView = null;
            _townHall = null;

            // маркёры ворот — объекты сцены, убираются только вьюха и её подпись
            for (int i = 0; i < _gateViews.Count; i++)
            {
                if (_gateViews[i] != null)
                {
                    Destroy(_gateViews[i]);
                }
            }

            _gateViews.Clear();

            for (int i = 0; i < _projectiles.Count; i++)
            {
                if (_projectiles[i] != null)
                {
                    Destroy(_projectiles[i].gameObject);
                }
            }

            _projectiles.Clear();
            _waves = null;
            for (int i = 0; i < _edgeSides.Length; i++)
            {
                _edgeSides[i]?.Clear();
            }

            _gates.Clear();
            _gateMarkersOfGates.Clear();
            if (_towerDefense != null)
            {
                _towerDefense.Shot -= HandleTowerShot;
                _towerDefense.Dispose();
            }

            _towerDefense = null;
            _trophySystem?.Dispose();
            _trophySystem = null;
            _deployment?.Dispose();
            _deployment = null;
            _system = null;
            _pathfinding = null;
            _grid = null;
            _pointTarget = null;
        }
    }
}
