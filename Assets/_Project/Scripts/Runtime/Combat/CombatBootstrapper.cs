using System;
using System.Collections.Generic;
using UnityEngine;
using Hackathon.Core;

namespace Hackathon.Combat
{
    // Минимальный бустрап боевого модуля для личной тестовой сцены (сцена-локальный вход,
    // отдельный от GameBootstrapper — см. Docs/BOOTSTRAP_GUIDE.md).
    // Строит сетку проходимости, точку атаки и юнитов, затем каждый кадр тикает систему боёв.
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

        [Header("Сетка проходимости (A*)")]
        [Tooltip("Размер сетки в клетках")]
        [SerializeField] private Vector2Int _gridSize = new Vector2Int(20, 20);
        [Tooltip("Размер одной клетки в метрах")]
        [SerializeField] private float _cellSize = 1f;
        [Tooltip("Левый нижний угол сетки в мире")]
        [SerializeField] private Vector3 _gridOrigin = Vector3.zero;

        [Header("Точка, которую атакуют враги (жёлтая рамка в Scene)")]
        [SerializeField] private Vector3 _targetPointPosition = Vector3.zero;
        [Tooltip("Сколько урона выдержит точка")]
        [SerializeField] private float _targetPointHealth = 100f;

        [Header("Расстановка на сцене")]
        [Tooltip("Маркеры стен (запретные зоны): позиция = центр стены, масштаб = размер. Юниты их обходят")]
        [SerializeField] private Transform[] _forbiddenZones = Array.Empty<Transform>();
        [Tooltip("Маркеры точек появления врагов (красные рамки в Scene) — просто перетаскивай их в сцене")]
        [SerializeField] private Transform[] _enemySpawnPoints = Array.Empty<Transform>();
        [Tooltip("Маркеры точек появления союзников (зелёные рамки в Scene) — перетаскивай их в сцене")]
        [SerializeField] private Transform[] _allySpawnPoints = Array.Empty<Transform>();
        [Tooltip("Маркеры станций союзников — куда они возвращаются (бирюзовые плоские рамки). Пусто — станция = точка спавна")]
        [SerializeField] private Transform[] _allyStationPoints = Array.Empty<Transform>();

        private PathfindingGrid _grid;
        private CombatSystem _system;
        private PointTarget _pointTarget;
        private readonly List<UnitView> _views = new List<UnitView>();

        private void Awake()
        {
            if (!ValidateRefs())
            {
                enabled = false;
                return;
            }

            _grid = new PathfindingGrid(_gridSize.x, _gridSize.y, _cellSize, _gridOrigin);
            ApplyForbiddenZones();

            if (!AreSpawnPointsWalkable())
            {
                enabled = false;
                return;
            }

            _pointTarget = new PointTarget(_targetPointPosition, _targetPointHealth);
            _system = new CombatSystem(_unitDiedEvent);
            _unitDiedEvent.Raised += HandleUnitDied;

            SpawnUnits();
            CreateStationPlaceholders();
            CreatePointPlaceholder();

            GameLog.Info(LogCategory.Gameplay,
                $"Combat demo started: {_enemySpawnPoints.Length} enemies, {_allySpawnPoints.Length} allies.");
        }

        private bool ValidateRefs()
        {
            bool valid = true;

            if (_enemyConfig == null || _allyConfig == null || _enemyAction == null || _allyAction == null
                || _unitDiedEvent == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    "CombatBootstrapper requires two unit configs, both actions and a UnitDiedEvent.");
                valid = false;
            }

            if (_gridSize.x <= 0 || _gridSize.y <= 0 || _cellSize <= 0f)
            {
                GameLog.Error(LogCategory.Gameplay, "CombatBootstrapper requires a positive grid size and cell size.");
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

                _grid.ForbidArea(marker.position, marker.localScale);
            }
        }

        private bool AreSpawnPointsWalkable()
        {
            bool valid = true;

            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                Transform marker = _enemySpawnPoints[i];
                if (marker == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"Enemy spawn marker {i + 1} is not assigned.");
                    valid = false;
                    continue;
                }

                if (_grid.IsWalkable(_grid.WorldToCell(marker.position)))
                {
                    continue;
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Enemy spawn point {marker.name} {marker.position} is inside a forbidden zone.");
                valid = false;
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                Transform marker = _allySpawnPoints[i];
                if (marker == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"Ally spawn marker {i + 1} is not assigned.");
                    valid = false;
                    continue;
                }

                if (_grid.IsWalkable(_grid.WorldToCell(marker.position)))
                {
                    continue;
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Ally spawn point {marker.name} {marker.position} is inside a forbidden zone.");
                valid = false;
            }

            for (int i = 0; i < _allyStationPoints.Length; i++)
            {
                Transform marker = _allyStationPoints[i];
                if (marker == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"Ally station marker {i + 1} is not assigned.");
                    valid = false;
                    continue;
                }

                if (_grid.IsWalkable(_grid.WorldToCell(marker.position)))
                {
                    continue;
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Ally station point {marker.name} {marker.position} is inside a forbidden zone.");
                valid = false;
            }

            return valid;
        }

        private void SpawnUnits()
        {
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                if (_enemySpawnPoints[i] == null)
                {
                    continue;
                }

                SpawnUnit(_enemyConfig, UnitTeam.Enemy, _enemySpawnPoints[i].position, _enemyAction, _pointTarget, i);
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                Transform marker = _allySpawnPoints[i];
                if (marker == null)
                {
                    continue;
                }

                CombatUnit unit = SpawnUnit(_allyConfig, UnitTeam.Ally, marker.position, _allyAction, null, i);
                unit.StationPoint = i < _allyStationPoints.Length && _allyStationPoints[i] != null
                    ? _allyStationPoints[i].position
                    : marker.position;
            }
        }

        private CombatUnit SpawnUnit(CombatUnitConfig config, UnitTeam team, Vector3 position, UnitActionSO action,
            PointTarget pointTarget, int index)
        {
            CombatUnit unit = _system.Spawn(config, team, position, _grid, action, pointTarget);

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
        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 1f, 1f, 0.35f);
            Vector3 gridCenter = _gridOrigin + new Vector3(_gridSize.x * _cellSize * 0.5f, 0f, _gridSize.y * _cellSize * 0.5f);
            Gizmos.DrawWireCube(gridCenter, new Vector3(_gridSize.x * _cellSize, 0.02f, _gridSize.y * _cellSize));

            Gizmos.color = new Color(1f, 0.3f, 0.3f, 0.9f);
            for (int i = 0; i < _forbiddenZones.Length; i++)
            {
                if (_forbiddenZones[i] != null)
                {
                    Gizmos.DrawWireCube(_forbiddenZones[i].position, _forbiddenZones[i].localScale);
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
            _system = null;
            _grid = null;
            _pointTarget = null;
        }
    }
}
