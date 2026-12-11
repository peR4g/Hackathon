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
        [Serializable]
        public struct ForbiddenZoneData
        {
            public Vector3 Center; // центр запретной зоны (стены, здания)
            public Vector3 Size;   // её размер по осям
        }

        [SerializeField] private CombatUnitConfig _enemyConfig;
        [SerializeField] private CombatUnitConfig _allyConfig;
        [SerializeField] private AttackPointActionSO _enemyAction;
        [SerializeField] private UnitActionSO _allyAction; // действие союзников (GuardStationAction)
        [SerializeField] private UnitDiedEvent _unitDiedEvent;

        [SerializeField] private Vector2Int _gridSize = new Vector2Int(20, 20);
        [SerializeField] private float _cellSize = 1f;
        [SerializeField] private Vector3 _gridOrigin = Vector3.zero;

        [SerializeField] private Vector3 _targetPointPosition = Vector3.zero; // точка, которую атакуют враги
        [SerializeField] private float _targetPointHealth = 100f;

        [SerializeField] private ForbiddenZoneData[] _forbiddenZones = Array.Empty<ForbiddenZoneData>();
        [SerializeField] private Vector3[] _enemySpawnPoints = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] _allySpawnPoints = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] _allyStationPoints = Array.Empty<Vector3>(); // станции союзников; пусто — станция = точка спавна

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
                ForbiddenZoneData zone = _forbiddenZones[i];
                _grid.ForbidArea(zone.Center, zone.Size);
                CreateZonePlaceholder(zone);
            }
        }

        private bool AreSpawnPointsWalkable()
        {
            bool valid = true;

            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                if (_grid.IsWalkable(_grid.WorldToCell(_enemySpawnPoints[i])))
                {
                    continue;
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Enemy spawn point {_enemySpawnPoints[i]} is inside a forbidden zone.");
                valid = false;
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                if (_grid.IsWalkable(_grid.WorldToCell(_allySpawnPoints[i])))
                {
                    continue;
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Ally spawn point {_allySpawnPoints[i]} is inside a forbidden zone.");
                valid = false;
            }

            for (int i = 0; i < _allyStationPoints.Length; i++)
            {
                if (_grid.IsWalkable(_grid.WorldToCell(_allyStationPoints[i])))
                {
                    continue;
                }

                GameLog.Error(LogCategory.Gameplay,
                    $"Ally station point {_allyStationPoints[i]} is inside a forbidden zone.");
                valid = false;
            }

            return valid;
        }

        private void SpawnUnits()
        {
            for (int i = 0; i < _enemySpawnPoints.Length; i++)
            {
                SpawnUnit(_enemyConfig, UnitTeam.Enemy, _enemySpawnPoints[i], _enemyAction, _pointTarget);
            }

            for (int i = 0; i < _allySpawnPoints.Length; i++)
            {
                CombatUnit unit = SpawnUnit(_allyConfig, UnitTeam.Ally, _allySpawnPoints[i], _allyAction, null);
                unit.StationPoint = i < _allyStationPoints.Length ? _allyStationPoints[i] : _allySpawnPoints[i];
            }
        }

        private CombatUnit SpawnUnit(CombatUnitConfig config, UnitTeam team, Vector3 position, UnitActionSO action,
            PointTarget pointTarget)
        {
            CombatUnit unit = _system.Spawn(config, team, position, _grid, action, pointTarget);

            GameObject placeholder = GameObject.CreatePrimitive(team == UnitTeam.Enemy
                ? PrimitiveType.Cube
                : PrimitiveType.Sphere);
            placeholder.name = team == UnitTeam.Enemy ? "Enemy (placeholder)" : "Ally (placeholder)";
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
                GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
                placeholder.name = "Ally station (placeholder)";
                placeholder.transform.position = _allyStationPoints[i];
                placeholder.transform.localScale = new Vector3(0.5f, 0.05f, 0.5f);
            }
        }

        private void CreateZonePlaceholder(ForbiddenZoneData zone)
        {
            GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.name = "Forbidden zone (placeholder)";
            placeholder.transform.position = zone.Center;
            placeholder.transform.localScale = zone.Size;
        }

        private void CreatePointPlaceholder()
        {
            GameObject placeholder = GameObject.CreatePrimitive(PrimitiveType.Cube);
            placeholder.name = "Target point (placeholder)";
            placeholder.transform.position = _targetPointPosition;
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
