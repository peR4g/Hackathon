using System;
using System.Collections.Generic;
using UnityEngine;
using Hackathon.Core;

namespace Hackathon.Combat
{
    // Боевая единица (враг или союзник). Хранит своё состояние: здоровье, маршрут, бой.
    // Что именно делать — определяет действие (UnitActionSO), заданное при спавне.
    public sealed class CombatUnit : IDamageable
    {
        private readonly CombatUnitConfig _config;
        private readonly PathfindingGrid _grid;
        private readonly CombatSystem _system;
        private float _attackTimer;

        public UnitTeam Team { get; }
        public Vector3 Position { get; private set; }
        public float Health { get; private set; }
        public bool IsDead { get; private set; }

        // Точка для атаки есть только у врагов; у союзников её нет.
        public PointTarget PointTarget { get; }

        public UnitActionSO DefaultAction { get; }              // действие после победы в бою
        public UnitActionSO CurrentAction { get; private set; } // что юнит делает сейчас
        public CombatUnit FightTarget { get; private set; }     // противник в бою (null — боя нет)
        public CombatUnit HuntTarget { get; set; }              // кого преследует союзный юнит

        // Своя точка-станция юнита: куда он возвращается, когда врагов в радиусе нет.
        // В будущем её будет выбирать игрок; по умолчанию совпадает с точкой спавна.
        public Vector3 StationPoint { get; set; }
        public List<Vector3> Path { get; } = new List<Vector3>(); // остаток маршрута
        public bool PathRequested { get; private set; }         // маршрут уже построен для текущей цели

        public CombatSystem System => _system;
        public float Damage => _config.Damage;
        public float MaxHealth => _config.MaxHealth;
        public float ContactDistance => _config.ContactDistance;
        public float DetectionRadius => _config.DetectionRadius;

        public CombatUnit(CombatUnitConfig config, UnitTeam team, Vector3 spawnPosition, PathfindingGrid grid,
            CombatSystem system, UnitActionSO defaultAction, PointTarget pointTarget)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            if (system == null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (defaultAction == null)
            {
                throw new ArgumentNullException(nameof(defaultAction));
            }

            if (team == UnitTeam.Enemy && pointTarget == null)
            {
                throw new ArgumentNullException(nameof(pointTarget), "An enemy always needs a point to attack.");
            }

            if (!DamageAmount.IsValid(config.MaxHealth))
            {
                throw new ArgumentOutOfRangeException(nameof(config), "MaxHealth must be positive and finite.");
            }

            if (config.Damage <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "Damage must be positive.");
            }

            if (config.AttackInterval <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "AttackInterval must be positive.");
            }

            if (config.MoveSpeed <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "MoveSpeed must be positive.");
            }

            if (config.ContactDistance <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "ContactDistance must be positive.");
            }

            if (config.DetectionRadius <= 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(config), "DetectionRadius must be positive.");
            }

            _config = config;
            Team = team;
            Position = spawnPosition;
            StationPoint = spawnPosition;
            _grid = grid;
            _system = system;
            PointTarget = pointTarget;
            DefaultAction = defaultAction;
            CurrentAction = defaultAction;
            Health = config.MaxHealth;
        }

        // Один шаг поведения. Вызывается CombatSystem'ом раз за тик.
        public void Tick(float deltaTime)
        {
            if (IsDead)
            {
                return;
            }

            if (FightTarget != null)
            {
                FightTick(deltaTime);
                return;
            }

            CurrentAction.Execute(this, deltaTime);
        }

        private void FightTick(float deltaTime)
        {
            if (FightTarget.IsDead)
            {
                EndFight();
                return;
            }

            if (TryAttack(deltaTime))
            {
                FightTarget.TakeDamage(_config.Damage);
                if (FightTarget.IsDead)
                {
                    EndFight(); // победа: действие продолжается
                }
            }
        }

        // Выходит из боя: после победы юнит возвращается к своему действию.
        // Публичный, потому что вызывается и при телепорте противника (см. TeleportTo).
        public void EndFight()
        {
            FightTarget = null;
            _attackTimer = 0f;
            InvalidatePath();
            CurrentAction = DefaultAction;
        }

        // CombatSystem вызывает при столкновении врага и союзника.
        public void EnterFight(CombatUnit opponent)
        {
            if (IsDead || opponent == null || opponent.IsDead || FightTarget != null)
            {
                return;
            }

            FightTarget = opponent;
            HuntTarget = opponent;
            _attackTimer = 0f;
            InvalidatePath(); // в бою юнит стоит на месте
        }

        // Телепорт в новую точку: юнитов можно перетаскивать мышью в окне Scene.
        // Бой разрывается у обоих участников, маршрут сбрасывается —
        // логика продолжается с нового места (союзник вернётся на станцию, враг пойдёт к точке).
        public void TeleportTo(Vector3 position)
        {
            if (IsDead)
            {
                return;
            }

            Position = position;

            if (FightTarget != null)
            {
                CombatUnit opponent = FightTarget;
                FightTarget = null;
                _attackTimer = 0f;
                if (opponent.FightTarget == this)
                {
                    opponent.EndFight(); // противник тоже выходит из боя
                }
            }

            InvalidatePath();
            HuntTarget = null; // новую цель выберет действие на следующем тике
        }

        // Общий контракт урона (Hackathon.Core.IDamageable): по нему любой атакующий бьёт по чему угодно.
        // Реализован явно, чтобы не переименовывать Health/MaxHealth/IsDead — на них опираются
        // действия, вьюхи и тесты. Как подключать новые классы — Docs/CONTRACTS_GUIDE.md.
        float IDamageable.CurrentHp => Health;
        float IDamageable.MaxHp => MaxHealth;
        bool IDamageable.IsAlive => !IsDead;

        // Возвращает true, когда урон прошёл. Невалидный урон (0, отрицательный, NaN, бесконечность)
        // не бросает исключение и не меняет здоровье: NaN прошёл бы через сравнение «<= 0» и отравил бы Health.
        public bool TakeDamage(float amount)
        {
            if (IsDead || !DamageAmount.IsValid(amount))
            {
                return false;
            }

            Health = Mathf.Max(0f, Health - amount);
            if (Health <= 0f)
            {
                IsDead = true;
            }

            return true;
        }

        // Возвращает true, когда с прошлого удара прошло AttackInterval секунд.
        public bool TryAttack(float deltaTime)
        {
            _attackTimer += deltaTime;
            if (_attackTimer < _config.AttackInterval)
            {
                return false;
            }

            _attackTimer -= _config.AttackInterval;
            return true;
        }

        // Строит маршрут по сетке. false — пути нет (юнит ждёт).
        public bool RequestPath(Vector3 destination)
        {
            List<Vector3> path = _grid.FindPath(Position, destination);
            if (path == null)
            {
                return false;
            }

            Path.Clear();
            Path.AddRange(path);
            PathRequested = true;
            return true;
        }

        public bool RequestPathToAdjacent(Vector3 destination)
        {
            List<Vector3> path = _grid.FindPathToAdjacent(Position, destination);
            if (path == null)
            {
                return false;
            }

            Path.Clear();
            Path.AddRange(path);
            PathRequested = true;
            return true;
        }

        public void InvalidatePath()
        {
            Path.Clear();
            PathRequested = false;
        }

        // Движение по маршруту со своей скоростью.
        public void MoveAlongPath(float deltaTime)
        {
            float step = _config.MoveSpeed * deltaTime;
            while (Path.Count > 0 && step > 0f)
            {
                Vector3 waypoint = Path[0];
                waypoint.y = Position.y;

                // динамический путь: если прямой отрезок упёрся в запретную зону —
                // сбрасываем маршрут, на следующем тике действие построит новый
                if (_grid.SegmentBlocked(Position, waypoint))
                {
                    InvalidatePath();
                    return;
                }

                float distance = Vector3.Distance(Position, waypoint);
                if (distance <= step)
                {
                    Position = waypoint;
                    step -= distance;
                    Path.RemoveAt(0);
                }
                else
                {
                    Position = Vector3.MoveTowards(Position, waypoint, step);
                    step = 0f;
                }
            }
        }
    }
}
