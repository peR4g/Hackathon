using System;
using System.Collections.Generic;
using UnityEngine;
using Hackathon.Core;
using Hackathon.Grid;

namespace Hackathon.Combat
{
    // Минимальный бустрап боевого модуля для личной тестовой сцены (сцена-локальный вход,
    // отдельный от GameBootstrapper — см. Docs/BOOTSTRAP_GUIDE.md).
    // Берёт готовую сетку карты у GridBootstrapper, расставляет по ней запретные зоны, точки появления
    // и точки сбора, строит точку атаки и юнитов, затем каждый кадр тикает систему боёв.
    public sealed class CombatBootstrapper : MonoBehaviour
    {
        [Header("Ассеты боёвки")]
        [Tooltip("Характеристики врагов: здоровье, урон, скорость, радиусы")]
        [SerializeField] private CombatUnitConfig _enemyConfig;
        [Tooltip("Характеристики союзников")]
        [SerializeField] private CombatUnitConfig _allyConfig;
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
        [Tooltip("Маркеры точек появления врагов (красные рамки в Scene) — просто перетаскивай их в сцене. Юнит появляется в центре клетки сетки")]
        [SerializeField] private Transform[] _enemySpawnPoints = Array.Empty<Transform>();
        [Tooltip("Маркеры точек появления союзников (зелёные рамки в Scene) — перетаскивай их в сцене")]
        [SerializeField] private Transform[] _allySpawnPoints = Array.Empty<Transform>();
        [Tooltip("Маркеры точек сбора (станций) союзников — куда они возвращаются (бирюзовые плоские рамки). Клетка станции занимается за союзником: строить на ней нельзя. Пусто — станция = точка появления")]
        [SerializeField] private Transform[] _allyStationPoints = Array.Empty<Transform>();

        private GridSystem _grid;
        private CombatDeployment _deployment;
        private PathfindingGrid _pathfinding;
        private CombatSystem _system;
        private PointTarget _pointTarget;
        private readonly List<UnitView> _views = new List<UnitView>();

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

            if (!ArePointsOnGrid())
            {
                enabled = false;
                return;
            }

            _pathfinding = new PathfindingGrid(_grid);
            _pointTarget = new PointTarget(_targetPointPosition, _targetPointHealth);
            _system = new CombatSystem(_unitDiedEvent);
            _unitDiedEvent.Raised += HandleUnitDied;

            SpawnUnits();
            CreateStationPlaceholders();
            CreatePointPlaceholder();

            GameLog.Info(LogCategory.Gameplay,
                $"Combat demo started on a {_grid.Width}x{_grid.Height} grid: {_enemySpawnPoints.Length} enemies, {_allySpawnPoints.Length} allies.");
        }

        private bool ValidateRefs()
        {
            bool valid = true;

            if (_enemyConfig == null || _allyConfig == null || _enemyAction == null || _allyAction == null
                || _unitDiedEvent == null || _gridBootstrapper == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper requires two unit configs, both actions, a UnitDiedEvent and a GridBootstrapper.");
                valid = false;
            }

            if (_targetPointHealth <= 0f)
            {
                GameLog.Error(LogCategory.Gameplay, "CombatBootstrapper requires positive target point health.");
                valid = false;
            }

            if (_enemySpawnPoints.Length == 0 || _allySpawnPoints.Length == 0)
            {
                GameLog.Warn(LogCategory.Gameplay, "CombatBootstrapper has no spawn points: nothing will spawn.");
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

        // Точки появления должны стоять на проходимых клетках (не внутри запретной зоны, стены или ратуши),
        // точки сбора — на клетках, где сетка разрешает ставить юнитов, и все на разных.
        private bool ArePointsOnGrid()
        {
            // без сокращения: в лог попадают все проблемные маркеры сразу
            return AreSpawnCellsWalkable(_enemySpawnPoints, "Enemy spawn point")
                & AreSpawnCellsWalkable(_allySpawnPoints, "Ally spawn point")
                & AreStationsFree();
        }

        private bool AreSpawnCellsWalkable(Transform[] markers, string role)
        {
            bool valid = true;
            for (int i = 0; i < markers.Length; i++)
            {
                Transform marker = markers[i];
                if (marker == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"{role} marker {i + 1} is not assigned.");
                    valid = false;
                    continue;
                }

                if (!TryGetCell(marker, role, out Vector2Int cell))
                {
                    valid = false;
                }
                else if (!_deployment.IsWalkable(cell))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"{role} {marker.name} {marker.position} is on cell {cell} inside a forbidden zone or a wall.");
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

            // станции двух союзников не могут делить одну клетку
            var usedCells = new HashSet<Vector2Int>();
            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] == null)
                {
                    continue; // уже отмечено в проверке точек появления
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

        // Станция союзника — маркер с тем же номером; если его нет, станция = точка появления.
        private Transform GetStationMarker(int allyIndex)
        {
            return allyIndex < _allyStationPoints.Length && _allyStationPoints[allyIndex] != null
                ? _allyStationPoints[allyIndex]
                : _allySpawnPoints[allyIndex];
        }

        private void SpawnUnits()
        {
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                if (_enemySpawnPoints[i] == null)
                {
                    continue;
                }

                SpawnUnit(_enemyConfig, UnitTeam.Enemy, CellPosition(_enemySpawnPoints[i]), _enemyAction, _pointTarget, i);
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] == null)
                {
                    continue;
                }

                CombatUnit unit = SpawnUnit(_allyConfig, UnitTeam.Ally, CellPosition(_allySpawnPoints[i]), _allyAction, null, i);
                unit.StationPoint = ReserveStation(unit, GetStationMarker(i));
            }
        }

        private CombatUnit SpawnUnit(CombatUnitConfig config, UnitTeam team, Vector3 position, UnitActionSO action,
            PointTarget pointTarget, int index)
        {
            CombatUnit unit = _system.Spawn(config, team, position, _pathfinding, action, pointTarget);

            GameObject placeholder = GameObject.CreatePrimitive(team == UnitTeam.Enemy
                ? PrimitiveType.Cube
                : PrimitiveType.Sphere);
            // понятные имена в иерархии: Враг 1, Союзник 2 и т.д.
            placeholder.name = team == UnitTeam.Enemy ? "Враг " + (index + 1) : "Союзник " + (index + 1);
            placeholder.transform.position = position;

            UnitView view = placeholder.AddComponent<UnitView>();
            view.Bind(unit);
            _views.Add(view);
            return unit;
        }

        // Позиция на сетке: центр клетки по XZ, высота маркера сохраняется.
        private Vector3 CellPosition(Transform marker)
        {
            _deployment.TryGetCellPosition(marker.position, out _, out Vector3 position);
            return position;
        }

        // Точка сбора союзника: клетка станции занимается за ним на всю его жизнь.
        private Vector3 ReserveStation(CombatUnit unit, Transform marker)
        {
            _deployment.TryGetCellPosition(marker.position, out Vector2Int cell, out Vector3 position);
            if (!_deployment.TryReserveStation(unit, cell))
            {
                // после AreStationsFree сюда попасть нельзя — значит, сетку поменяли между проверкой и спавном
                GameLog.Error(LogCategory.Gameplay,
                    $"Ally station point {marker.name} {marker.position} could not reserve cell {cell}.");
            }

            return position;
        }

        // плоский маркер под ногами юнита, чтобы видеть его точку-станцию
        private void CreateStationPlaceholders()
        {
            int count = Mathf.Min(_allyStationPoints.Length, _allySpawnPoints.Length);
            for (int i = 0; i < count; i++)
            {
                Transform marker = _allyStationPoints[i];
                if (marker == null)
                {
                    continue;
                }

                GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                placeholder.name = "Станция союзника " + (i + 1) + " (плейсхолдер)";
                placeholder.transform.position = marker.position;
                placeholder.transform.localScale = new Vector3(0.5f, 0.05f, 0.5f);
            }
        }

        private void CreatePointPlaceholder()
        {
            GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.name = "Точка атаки врагов (placeholder)";
            placeholder.transform.position = _targetPointPosition;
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

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(_targetPointPosition, Vector3.one * 0.6f);

            Gizmos.color = Color.red;
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                if (_enemySpawnPoints[i] != null)
                {
                    Gizmos.DrawWireCube(_enemySpawnPoints[i].position, Vector3.one * 0.8f);
                }
            }

            Gizmos.color = Color.green;
            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_allySpawnPoints[i] != null)
                {
                    Gizmos.DrawWireCube(_allySpawnPoints[i].position, Vector3.one * 0.8f);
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
        }

        private void HandleUnitDied(CombatUnit unit)
        {
            _deployment.ReleaseStation(unit); // клетка точки сбора освобождается — на ней снова можно строить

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

        private void OnDestroy()
        {
            if (_unitDiedEvent != null)
            {
                _unitDiedEvent.Raised -= HandleUnitDied;
            }

            for (int i = 0; i < _views.Count; i++)
            {
                if (_views[i] != null)
                {
                    Destroy(_views[i].gameObject);
                }
            }

            _views.Clear();
            _deployment?.Dispose();
            _deployment = null;
            _system = null;
            _pathfinding = null;
            _grid = null;
            _pointTarget = null;
        }
    }
}
