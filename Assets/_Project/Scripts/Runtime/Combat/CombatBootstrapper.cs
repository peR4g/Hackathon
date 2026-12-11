using System;
using System.Collections.Generic;
using UnityEngine;
using Hackathon.Core;
using Hackathon.Grid;

namespace Hackathon.Combat
{
    // Минимальный бустрап боевого модуля для личной тестовой сцены (сцена-локальный вход,
    // отдельный от GameBootstrapper — см. Docs/BOOTSTRAP_GUIDE.md).
    // Берёт готовую сетку карты у GridBootstrapper, расставляет по ней запретные зоны, ворота и точки армии,
    // строит точку атаки и юнитов, затем каждый кадр тикает систему боёв.
    public sealed class CombatBootstrapper : MonoBehaviour
    {
        // толщина таблички-плейсхолдера станции
        private const float StationPlateThickness = 0.02f;

        // цвет ворот: деревянный куб в Play и рамка того же цвета в Scene
        private static readonly Color GateTint = new Color(0.55f, 0.36f, 0.2f);
        private static readonly Color GateGizmoColor = new Color(0.85f, 0.5f, 0.15f, 0.9f);

        [Header("Ассеты боёвки")]
        [Tooltip("Действие врага: идти к точке и атаковать её")]
        [SerializeField] private AttackPointActionSO _enemyAction;
        [Tooltip("Действие союзника: охранять свою станцию и атаковать врагов в радиусе")]
        [SerializeField] private UnitActionSO _allyAction;
        [Tooltip("Событие, которое срабатывает при смерти любого юнита")]
        [SerializeField] private UnitDiedEvent _unitDiedEvent;

        [Header("Сетка карты")]
        [Tooltip("Бустраппер грида сцены: создаёт GridSystem в своём Awake. Оттуда боёвка берёт карту, стены и постройки")]
        [SerializeField] private GridBootstrapper _gridBootstrapper;

        [Header("Точка, которую атакуют враги (жёлтая рамка в Scene)")]
        [SerializeField] private Vector3 _targetPointPosition = Vector3.zero;
        [Tooltip("Сколько урона выдержит точка")]
        [SerializeField] private float _targetPointHealth = 100f;

        [Header("Расстановка на сцене")]
        [Tooltip("Маркеры запретных зон: позиция = центр, масштаб = размер. Клетки сетки под маркером становятся препятствиями — юниты их обходят")]
        [SerializeField] private Transform[] _forbiddenZones = Array.Empty<Transform>();
        [Tooltip("Точки армии врагов (красные рамки в Scene): в каждой свой тип юнитов и своё число юнитов. Армия появляется в одной клетке сетки")]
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
        private CombatDeployment _deployment;
        private PathfindingGrid _pathfinding;
        private CombatSystem _system;
        private PointTarget _pointTarget;
        private StructureView _pointView;
        private readonly List<UnitView> _views = new List<UnitView>();
        private readonly List<Gate> _gates = new List<Gate>();
        private readonly List<Transform> _gateMarkersOfGates = new List<Transform>(); // маркёр i — ворота из _gates[i]
        private readonly List<StructureView> _gateViews = new List<StructureView>();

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

            _deployment = new CombatDeployment(_grid);
            ApplyForbiddenZones();

            if (!PlaceGates() || !ArePointsOnGrid())
            {
                enabled = false;
                return;
            }

            _pathfinding = new PathfindingGrid(_grid, _intactGatePathCost);
            for (int i = 0; i < _gates.Count; i++)
            {
                _pathfinding.RegisterGate(_gates[i]);
            }

            _pointTarget = new PointTarget(_targetPointPosition, _targetPointHealth);
            _pointTarget.Destroyed += HandlePointDestroyed;
            _system = new CombatSystem(_unitDiedEvent);
            _unitDiedEvent.Raised += HandleUnitDied;

            int enemyCount = SpawnEnemies();
            int allyCount = SpawnAllies();
            CreateStationPlaceholders();
            CreateGateViews();
            CreatePointPlaceholder();

            GameLog.Info(LogCategory.Gameplay,
                $"Combat demo started on a {_grid.Width}x{_grid.Height} grid: {enemyCount} enemies in {_enemySpawnPoints.Length} army point(s), {allyCount} allies in {_allySpawnPoints.Length}, {_gates.Count} gate(s).");
        }

        private bool ValidateRefs()
        {
            bool valid = true;

            if (_enemyAction == null || _allyAction == null || _unitDiedEvent == null || _gridBootstrapper == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper requires both actions, a UnitDiedEvent and a GridBootstrapper.");
                valid = false;
            }

            if (_targetPointHealth <= 0f)
            {
                GameLog.Error(LogCategory.Gameplay, "CombatBootstrapper requires positive target point health.");
                valid = false;
            }

            if (_enemySpawnPoints.Length == 0 || _allySpawnPoints.Length == 0)
            {
                GameLog.Warn(LogCategory.Gameplay, "CombatBootstrapper has no army points: nothing will spawn.");
            }

            return valid;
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
        // ставить юнитов, и все на разных.
        private bool ArePointsOnGrid()
        {
            // без сокращения: в лог попадают все проблемные точки сразу
            return AreArmyPointsValid(_enemySpawnPoints, "Enemy army point")
                & AreArmyPointsValid(_allySpawnPoints, "Ally army point")
                & AreSpawnCellsWalkable(_enemySpawnPoints, "Enemy army point")
                & AreSpawnCellsWalkable(_allySpawnPoints, "Ally army point")
                & AreStationsFree();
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
                if (!TryGetCell(marker, "Ally station point", out Vector2Int cell))
                {
                    valid = false;
                }
                else if (!_deployment.CanPlaceStation(cell))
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

        // Армии врагов: юниты точки появляются в одной клетке — каждый в своём слоте.
        private int SpawnEnemies()
        {
            int spawned = 0;
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                ArmyPoint point = _enemySpawnPoints[i];
                if (point == null)
                {
                    continue;
                }

                Vector3 cellCenter = CellCenter(point.transform, point.UnitConfig);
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

        // Армии союзников: юнит слота j появляется в слоте j клетки точки и возвращается
        // в тот же слот клетки станции.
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

                Vector3 spawnCenter = CellCenter(point.transform, point.UnitConfig);
                Transform stationMarker = GetStationMarker(i);
                Vector3 stationCenter = CellCenter(stationMarker, point.UnitConfig);
                int count = point.UnitCount;
                for (int slot = 0; slot < count; slot++)
                {
                    Vector3 position = ArmyFormation.GetPosition(spawnCenter, slot, count, _grid.CellSize);
                    CombatUnit ally = SpawnUnit(
                        point.UnitConfig, UnitTeam.Ally, position, _allyAction, null, (i + 1) + "." + (slot + 1));
                    ally.StationPoint = ReserveStation(
                        i, ally, stationMarker, ArmyFormation.GetPosition(stationCenter, slot, count, _grid.CellSize));
                    spawned++;
                }
            }

            return spawned;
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
            placeholder.tag = config.UnitTag; // тег проверен до спавна (AreArmyPointsValid)

            UnitView view = placeholder.AddComponent<UnitView>();
            view.Bind(unit, config.ViewScale);
            _views.Add(view);
            return unit;
        }

        // Центр клетки маркера на полу сетки. Юнит — шар или куб единичного размера, уменьшенный
        // до ViewScale, поэтому его центр стоит на высоте половины размера.
        private Vector3 CellCenter(Transform marker, CombatUnitConfig config)
        {
            _deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out _);
            Vector3 center = _grid.CellToWorldCenter(cell);
            center.y += 0.5f * config.ViewScale;
            return center;
        }

        // Точка сбора армии: её союзники делят одну клетку станции, занятую за армию на время её жизни.
        private Vector3 ReserveStation(int armyIndex, CombatUnit unit, Transform marker, Vector3 slotPosition)
        {
            _deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out _);
            if (!_deployment.TryReserveStation(armyIndex, unit, cell))
            {
                // после AreStationsFree сюда попасть нельзя — значит, сетку поменяли между проверкой и спавном
                GameLog.Error(LogCategory.Gameplay,
                    $"Ally station point {marker.name} {marker.position} could not reserve cell {cell}.");
            }

            return slotPosition;
        }

        // Табличка на полу под армией: показывает клетку станции.
        private void CreateStationPlaceholders()
        {
            int count = Mathf.Min(_allyStationPoints.Length, _allySpawnPoints.Length);
            for (int i = 0; i < count; i++)
            {
                Transform marker = _allyStationPoints[i];
                if (marker == null || !_deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out _))
                {
                    continue;
                }

                Vector3 center = _grid.CellToWorldCenter(cell);
                GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                placeholder.name = "Станция армии " + (i + 1) + " (плейсхолдер)";
                placeholder.transform.position = new Vector3(center.x, center.y + StationPlateThickness * 0.5f, center.z);
                placeholder.transform.localScale = new Vector3(
                    _grid.CellSize * 0.9f, StationPlateThickness, _grid.CellSize * 0.9f);
            }
        }

        // Куб-плейсхолдер главной точки с подписью здоровья — по нему видно, как враги её рушат.
        private void CreatePointPlaceholder()
        {
            GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.name = "Точка атаки врагов (placeholder)";
            placeholder.transform.position = _targetPointPosition;

            _pointView = placeholder.AddComponent<StructureView>();
            _pointView.Bind(_pointTarget, "Главная точка", "Главная точка разрушена");
        }

        // Куб-маркёр ворот получает подпись с прочностью и деревянный цвет — так ворота отличить от стен.
        // Компонент добавляется в рантайме; после выхода из Play маркёр снова обычный объект сцены.
        private void CreateGateViews()
        {
            for (int i = 0; i < _gates.Count; i++)
            {
                Transform marker = _gateMarkersOfGates[i];
                StructureView view = marker.gameObject.AddComponent<StructureView>();
                view.Bind(_gates[i], marker.name, marker.name + " разрушены", GateTint);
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

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(_targetPointPosition, Vector3.one * 0.6f);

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

            _system.Tick(Time.deltaTime);

            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].Sync();
            }

            if (_pointView != null)
            {
                _pointView.Sync();
            }

            for (int i = 0; i < _gateViews.Count; i++)
            {
                _gateViews[i].Sync();
            }
        }

        private void HandleUnitDied(CombatUnit unit)
        {
            _deployment.ReleaseStation(unit); // клетка станции освобождается, когда армия погибла целиком

            for (int i = _views.Count - 1; i >= 0; i--)
            {
                if (_views[i].Unit != unit)
                {
                    continue;
                }

                Destroy(_views[i].gameObject);
                _views.RemoveAt(i);
            }
        }

        // Главная цель врагов достигнута. Враги после этого точку не атакуют (AttackPointActionSO).
        private void HandlePointDestroyed()
        {
            GameLog.Info(LogCategory.Gameplay, $"Target point {_targetPointPosition} is destroyed.");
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

        private void OnDestroy()
        {
            if (_unitDiedEvent != null)
            {
                _unitDiedEvent.Raised -= HandleUnitDied;
            }

            if (_pointTarget != null)
            {
                _pointTarget.Destroyed -= HandlePointDestroyed;
            }

            for (int i = 0; i < _gates.Count; i++)
            {
                _gates[i].Breached -= HandleGateBreached;
            }

            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i] != null)
                {
                    Destroy(_views[i].gameObject);
                }
            }

            _views.Clear();
            if (_pointView != null)
            {
                Destroy(_pointView.gameObject);
            }

            // маркёры ворот — объекты сцены, убираются только вьюха и её подпись
            for (int i = 0; i < _gateViews.Count; i++)
            {
                if (_gateViews[i] != null)
                {
                    Destroy(_gateViews[i]);
                }
            }

            _gateViews.Clear();
            _gates.Clear();
            _gateMarkersOfGates.Clear();
            _deployment?.Dispose();
            _deployment = null;
            _system = null;
            _pathfinding = null;
            _grid = null;
            _pointView = null;
            _pointTarget = null;
        }
    }
}
