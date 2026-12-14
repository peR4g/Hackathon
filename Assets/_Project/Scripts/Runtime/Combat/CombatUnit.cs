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
        private float _pathRetryIn;            // > 0 — пути до цели охоты нет, ждём перед новой попыткой
        private Vector2Int _pursuedCell;       // клетка, где стояла цель охоты, когда строился маршрут
        private bool _wallStation;             // станция марша на стене: маршрут ведёт к соседней клетке, дальше — напрямую

        // расстояние по XZ, меньше которого юнит считается уже стоящим в точке
        private const float ArrivalTolerance = 0.001f;

        // сколько секунд ждать перед новой попыткой построить маршрут до цели, если пути нет
        private const float PathRetryDelay = 0.5f;

        // остаток от вычитания дробных тиков не должен продлевать паузу: 0,5 − 5 × 0,1 даёт не ноль, а ~10⁻⁸
        private const float PathRetryTolerance = 0.0001f;

        // меньше скольких тел у точки маршрута юнит считается уже дошедшим до неё и её пропускает
        private const float BodyClearance = 0.05f;

        // насколько по высоте можно недобрать до станции: подъём на стену считается по высоте,
        // игроку разница в сантиметры не видна, а касание на полу не должно засчитываться
        private const float WallHeightTolerance = 0.02f;

        // Юнит нанёс удар (сработал ритм атаки). Событие для вида: показать замах/выстрел.
        // Поднимается в TryAttack — общий ритм и для боя, и для атаки построек.
        public event Action Attacked;

        // Здоровье изменилось (текущее, максимум). Поднимается в TakeDamage ровно один раз
        // за прошедший урон — после того, как обновлены Health и IsDead.
        public event Action<float, float> HealthChanged;

        public UnitTeam Team { get; }
        public Vector3 Position { get; private set; }
        public float Health { get; private set; }
        public bool IsDead { get; private set; }

        // Радиус тела — половина размера юнита в мире: размер из конфига в клетках × CellSize.
        public float Radius => _config.ViewScale * _grid.CellSize * 0.5f;

        // Юнит сдвинулся в этом кадре сам (шёл). Расталкивание трогает только идущих: стоящие
        // держат своё место, поэтому стоящие рядом не дрожат, а идущий обходит стоящего.
        // Ставит CombatSystem перед тиком; сам юнит выставляет его при движении, переносе и сдвиге.
        public bool MovedThisTick { get; set; }

        // Точка для атаки есть только у врагов; у союзников её нет.
        public PointTarget PointTarget { get; }

        public UnitActionSO DefaultAction { get; }              // действие после победы в бою
        public UnitActionSO CurrentAction { get; private set; } // что юнит делает сейчас
        public CombatUnit FightTarget { get; private set; }     // противник, которого юнит бьёт (null — боя нет)
        public CombatUnit HuntTarget { get; set; }              // враг, к которому союзный юнит идёт, чтобы вступить в бой

        // Своя точка-станция юнита: куда он возвращается, когда врагов в радиусе нет.
        // В будущем её будет выбирать игрок; по умолчанию совпадает с точкой спавна.
        public Vector3 StationPoint { get; set; }
        public List<Vector3> Path { get; } = new List<Vector3>(); // остаток маршрута
        public bool PathRequested { get; private set; }         // маршрут уже построен для текущей цели

        public CombatSystem System => _system;
        public float Damage => _config.Damage;
        public float MaxHealth => _config.MaxHealth;
        public float DetectionRadius => _config.DetectionRadius * _grid.CellSize;
        public float AttackRadius => _config.AttackRadius * _grid.CellSize;

        // Лучник: бьёт издалека, по прямой.
        public bool IsRanged => _config.IsRanged;

        // Юнит идёт на станцию (нанят в казарме): в пути он не выбирает целей и не отбивается —
        // дерётся, когда дойдёт. Снимается в MarchToStation.
        public bool IsMarching { get; private set; }

        // Тип юнита из конфига — тот же тег стоит на его объекте в сцене.
        public string Tag => _config.UnitTag;

        // Смещение слота юнита внутри клетки (XZ): в нём он встаёт рядом с целью, которую нельзя занять.
        public Vector3 FormationOffset { get; set; }

        // Целые ворота на маршруте, которые враг сейчас ломает (null — таких нет; у союзников всегда null).
        public IGate GateTarget { get; set; }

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

            if (!config.TryValidateStats(out string configError))
            {
                throw new ArgumentOutOfRangeException(nameof(config), configError);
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
            if (FightTarget.IsDead || !CanReach(FightTarget))
            {
                EndFight(); // цель погибла, её перенесли прочь или между бойцами встала стена
                return;
            }

            if (TryAttack(deltaTime))
            {
                FightTarget.TakeDamage(_config.Damage);
                ReportShot(FightTarget.Position);
                if (FightTarget.IsDead)
                {
                    EndFight(); // победа: действие продолжается
                }
            }
        }

        // Сообщает системе, что лучник выстрелил: та отдаёт выстрел виду снаряда. Урон уже нанесён —
        // для боя и тестов выстрел ничего не меняет. Мечник снаряда не пускает.
        internal void ReportShot(Vector3 target)
        {
            if (_config.IsRanged)
            {
                _system.NotifyShot(this, target);
            }
        }

        // Достаёт ли юнит ударов до противника: тот в радиусе атаки, и между ними нет стены
        // или закрытых для юнита ворот (та же проверка отрезка, что при движении).
        // Лучник бьёт по прямой, и клетка цели не считается: так он стреляет со стены и сам становится
        // целью других лучников, а мечнику стоящий на стене недосягаем — клетка стены непроходима.
        public bool CanReach(CombatUnit target)
        {
            if (SqrDistanceXZ(Position, target.Position) > AttackRadius * AttackRadius)
            {
                return false;
            }

            return _config.IsRanged
                ? !_grid.SightBlocked(Position, target.Position, Team)
                : !_grid.SegmentBlocked(Position, target.Position, Team);
        }

        // Выстрел по постройке (ратуша, ворота): расстояние до её ближайшей точки в радиусе атаки,
        // и на прямой до неё нет стены или закрытых ворот. Клетки самой постройки не считаются.
        public bool CanReach(CellFootprint target)
        {
            return target.DistanceTo(Position) <= AttackRadius
                && !_grid.SightBlocked(Position, target.NearestPointTo(Position), Team, target.Cells);
        }

        // Выстрел по воротам (любой реализатор IGate): расстояние до ближайшей точки футпринта
        // в радиусе атаки, и на прямой до центра ворот нет стены или закрытых ворот.
        // Клетки самих ворот не считаются — по ним стреляют сквозь собственный проём.
        public bool CanReach(IGate gate)
        {
            return gate.DistanceTo(Position) <= AttackRadius
                && !_grid.SightBlocked(Position, gate.Center, Team, gate.Cells);
        }

        // Юнит отправляется на свою станцию пешком (вышел из казармы) — см. IsMarching.
        public void StartMarch()
        {
            IsMarching = true;
        }

        // Юнит больше не идёт: вышел из казармы и дошёл до станции или враг дошёл до цели.
        // Маршрут сбрасывается — дальше поведение задаёт действие.
        public void StopMarch()
        {
            if (!IsMarching)
            {
                return;
            }

            FinishMarch();
        }

        // Шаг марша на станцию: по маршруту, а на стену — с соседней клетки напрямую. true — ещё идёт.
        // Вызывается действием юнита; CombatSystem идущему целей не даёт.
        public bool MarchToStation(float deltaTime)
        {
            if (!IsMarching)
            {
                return false;
            }

            if (ArrivedAtStation())
            {
                FinishMarch();
                return false;
            }

            if (!PathRequested)
            {
                // пути нет — новая попытка не раньше чем через PathRetryDelay (как в погоне)
                if (_pathRetryIn > 0f)
                {
                    _pathRetryIn -= deltaTime;
                    if (_pathRetryIn > PathRetryTolerance)
                    {
                        return true;
                    }
                }

                // станция на стене: по сетке до неё не дойти, последние метры — напрямую
                _wallStation = !_grid.IsWalkable(_grid.WorldToCell(StationPoint));
                bool found = _wallStation ? RequestPathToAdjacent(StationPoint) : RequestPath(StationPoint);
                if (!found)
                {
                    _pathRetryIn = PathRetryDelay;
                    return true;
                }
            }

            if (Path.Count > 0)
            {
                MoveAlongPath(deltaTime);
                if (Path.Count > 0)
                {
                    return true;
                }

                // маршрут к стене кончается у подножия: наверх идём прямо, поэтому приход
                // по пути засчитываем только для пола — иначе лучник бросит подъём на полпути
                if (!_wallStation && ArrivedAtStation())
                {
                    FinishMarch(); // маршрут довёл точно до слота станции
                    return false;
                }
            }

            if (!_wallStation)
            {
                return true; // маршрут кончился не у станции (путь сброшен) — новый построит следующий тик
            }

            Position = Vector3.MoveTowards(Position, StationPoint, _config.MoveSpeed * _grid.CellSize * deltaTime);
            if (ArrivedAtStation())
            {
                FinishMarch();
                return false;
            }

            return true;
        }

        private bool ArrivedAtStation()
        {
            if (SqrDistanceXZ(Position, StationPoint) <= ArrivalTolerance * ArrivalTolerance)
            {
                return true;
            }

            // станцию занял сосед (слот в клетке общий на всю армию): до своей точки не встать,
            // поэтому приход считается по касанию — иначе юнит шагал бы в соседа и его отбрасывало.
            // Высоту проверяем отдельно и строже: подходя по горизонтали, юнит ещё на полу, и
            // касание соседа по горизонтали засчитало бы приход раньше, чем он поднялся на стену.
            float reach = Radius + Radius + CombatSystem.SeparationPad * _grid.CellSize;
            if (Mathf.Abs(Position.y - StationPoint.y) > WallHeightTolerance)
            {
                return false;
            }

            return _system.IsBodyOn(StationPoint, this)
                && (Position - StationPoint).sqrMagnitude <= reach * reach;
        }

        private void FinishMarch()
        {
            IsMarching = false;
            InvalidatePath();
        }

        // Расстояние между точками по XZ: высота, на которой юнита оставили в окне Scene, на бой не влияет.
        public static float SqrDistanceXZ(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x;
            float z = a.z - b.z;
            return x * x + z * z;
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

        // CombatSystem вызывает, когда противник оказался в радиусе удара. Юнит, который уже с кем-то дерётся,
        // свою цель не меняет — занятого противника при этом может бить кто угодно ещё.
        // Цель охоты (HuntTarget) не трогает: её выбирает и отпускает действие юнита.
        public void EnterFight(CombatUnit opponent)
        {
            if (IsDead || opponent == null || opponent.IsDead || FightTarget != null)
            {
                return;
            }

            FightTarget = opponent;
            _attackTimer = 0f;
            InvalidatePath(); // в бою юнит стоит на месте
        }

        // Смена цели в бою: CombatSystem нашёл рядом врага поважнее (например, такого, кого никто не атакует,
        // пока нынешнюю цель бьют и товарищи). Ритм ударов сохраняется.
        public void Retarget(CombatUnit opponent)
        {
            if (IsDead || opponent == null || opponent.IsDead || opponent == FightTarget)
            {
                return;
            }

            FightTarget = opponent;
        }

        // Телепорт в новую точку: юнитов можно перетаскивать мышью в окне Scene.
        // Бой разрывается, маршрут сбрасывается — логика продолжается с нового места
        // (союзник вернётся на станцию, враг пойдёт к точке). Тех, кто бил перенесённого,
        // бой с ним отпускает на их следующем тике: цель вышла из радиуса удара.
        public void TeleportTo(Vector3 position)
        {
            if (IsDead)
            {
                return;
            }

            Position = position;
            MovedThisTick = true;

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

            HealthChanged?.Invoke(Health, MaxHealth);
            return true;
        }

        // Возвращает true, когда с прошлого удара прошло AttackInterval секунд.
        // Успешный удар — единственное место, где поднимается Attacked.
        public bool TryAttack(float deltaTime)
        {
            _attackTimer += deltaTime;
            if (_attackTimer < _config.AttackInterval)
            {
                return false;
            }

            _attackTimer -= _config.AttackInterval;
            Attacked?.Invoke();
            return true;
        }

        // Строит маршрут по сетке до точки назначения. При arriveExactly последний шаг ведёт
        // в саму точку, даже если она не в центре клетки (слот армии). false — пути нет (юнит ждёт).
        public bool RequestPath(Vector3 destination, bool arriveExactly = true)
        {
            List<Vector3> path = _grid.FindPath(Position, destination, Team);
            if (path == null)
            {
                return false;
            }

            Path.Clear();
            Path.AddRange(path);
            if (arriveExactly)
            {
                AppendArrival(destination);
            }

            PathRequested = true;
            GateTarget = FindGateOnPath();
            return true;
        }

        // Путь к свободной клетке вплотную к цели (ближайшей к юниту по маршруту) — так враги
        // подходят к точке, которая сама стоит на запретных клетках (здание). В этой клетке
        // юнит встаёт в свой слот (FormationOffset), а не в одну точку со всеми остальными.
        public bool RequestPathToAdjacent(Vector3 destination)
        {
            List<Vector3> path = _grid.FindPathToAdjacent(Position, destination, Team);
            if (path == null)
            {
                return false;
            }

            Path.Clear();
            Path.AddRange(path);
            Vector3 cellCenter = path.Count > 0
                ? path[path.Count - 1]
                : _grid.CellToWorldCenter(_grid.WorldToCell(Position));
            bool standsOnGoal = _grid.IsWalkable(_grid.WorldToCell(destination));
            AppendArrival(standsOnGoal ? cellCenter : cellCenter + FormationOffset);
            PathRequested = true;
            GateTarget = FindGateOnPath();
            return true;
        }

        // Первые целые ворота на построенном маршруте — их враг ломает, прежде чем идти дальше.
        private IGate FindGateOnPath()
        {
            return Team == UnitTeam.Enemy ? _grid.FindIntactGateOnPath(Position, Path) : null;
        }

        // Добавляет точку назначения последним шагом маршрута, если юнит к ней ещё не пришёл:
        // маршрут проходит по центрам клеток, а место юнита может быть не в центре.
        private void AppendArrival(Vector3 destination)
        {
            Vector3 last = Path.Count > 0 ? Path[Path.Count - 1] : Position;
            if (Mathf.Abs(last.x - destination.x) <= ArrivalTolerance
                && Mathf.Abs(last.z - destination.z) <= ArrivalTolerance)
            {
                return;
            }

            Path.Add(new Vector3(destination.x, Position.y, destination.z));
        }

        public void InvalidatePath()
        {
            Path.Clear();
            PathRequested = false;
            GateTarget = null;
            _pathRetryIn = 0f;
        }

        // Враги входят в зону по одному: цель могла достаться юниту тогда, когда других врагов рядом ещё не было.
        // Если моего врага уже бьют или ведут товарищи, а в круге radius вокруг center есть враг, которого никто
        // не занял, — перехожу на него: у каждого врага свой противник. Вызывать только с ненулевой HuntTarget.
        public void PreferUnclaimedHuntTarget(Vector3 center, float radius)
        {
            if (!_system.IsClaimedByOthers(this, HuntTarget))
            {
                return; // мой враг — только мой, вести его не кому больше
            }

            CombatUnit unclaimed = _system.FindHuntTarget(this, center, radius);
            if (unclaimed != HuntTarget && !_system.IsClaimedByOthers(this, unclaimed))
            {
                InvalidatePath();
                HuntTarget = unclaimed;
            }
        }

        // Идёт к цели охоты (HuntTarget), пока она не окажется в радиусе удара — там бой начинает CombatSystem.
        // Вызывать только с ненулевой HuntTarget. Маршрут строится заново, лишь когда цель сменила клетку;
        // если пути до неё нет, новая попытка — не чаще чем через PathRetryDelay секунд.
        public void PursueHuntTarget(float deltaTime)
        {
            if (PathRequested && _grid.WorldToCell(HuntTarget.Position) != _pursuedCell)
            {
                InvalidatePath(); // цель ушла в другую клетку — маршрут ведёт не туда
            }

            if (!PathRequested)
            {
                if (_pathRetryIn > 0f)
                {
                    _pathRetryIn -= deltaTime;
                    if (_pathRetryIn > PathRetryTolerance)
                    {
                        return;
                    }
                }

                if (!RequestPath(HuntTarget.Position, arriveExactly: false))
                {
                    _pathRetryIn = PathRetryDelay;
                    return; // пути нет — юнит ждёт и не ищет его заново каждый тик
                }

                _pursuedCell = _grid.WorldToCell(HuntTarget.Position);
            }

            MoveAlongPath(deltaTime);
        }

        // Движение по маршруту со своей скоростью.
        public void MoveAlongPath(float deltaTime)
        {
            Vector3 before = Position;
            float step = _config.MoveSpeed * _grid.CellSize * deltaTime;
            while (Path.Count > 0 && step > 0f)
            {
                Vector3 waypoint = Path[0];
                waypoint.y = Position.y;

                // прямой отрезок упёрся в препятствие: в целые ворота — запоминаем их
                // (действие врага их сломает), в запретную зону — сбрасываем маршрут,
                // на следующем тике действие построит новый
                if (_grid.SegmentBlocked(Position, waypoint, Team, out IGate gate))
                {
                    if (gate != null)
                    {
                        GateTarget = gate;
                    }
                    else
                    {
                        InvalidatePath();
                    }

                    return;
                }

                // точку маршрута занял сосед: дальше не толкаемся в него, а сразу берём следующую.
                // Дойти до занятой точки нельзя — расталкивание возвращает юнита назад, — поэтому
                // проверка стоит до шага, а не после.
                if (Path.Count > 1 && _system.IsBodyNear(waypoint, BodyClearance, this))
                {
                    Path.RemoveAt(0);
                    continue;
                }

                // последняя точка тоже бывает занята (несколько армий в одну клетку): тогда юнит,
                // который уже стоит от неё на касание, до неё дошёл. Без этого он вечно ходил бы
                // в занятую точку, а расталкивание отыгрывало бы шаг назад — то самое дёргание
                float lastReach = Radius + Radius + CombatSystem.SeparationPad * _grid.CellSize;
                if (Path.Count == 1 && _system.IsBodyNear(waypoint, Radius, this)
                    && SqrDistanceXZ(Position, waypoint) <= lastReach * lastReach)
                {
                    Path.RemoveAt(0);
                    continue;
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

            MovedThisTick = SqrDistanceXZ(before, Position) > 0f;
        }

        // Куда юнит идёт сейчас: к первому шагу маршрута или к своей станции, если маршрута нет.
        // Нулевой вектор — юнит стоит. По нему расталкивание решает, куда сдвигать идущего.
        public Vector3 Heading
        {
            get
            {
                Vector3 target = Path.Count > 0 ? Path[0] : StationPoint;
                Vector3 delta = new Vector3(target.x - Position.x, 0f, target.z - Position.z);
                float length = delta.magnitude;
                return length > 0.0001f ? delta / length : Vector3.zero;
            }
        }

        // Сдвиг расталкивания: юнита отодвигают от того, в кого он встал. Высота не меняется,
        // маршрут не сбрасывается — тела разъезжаются в стороны, а цели остаются.
        // MovedThisTick не трогаем: сдвиг — не свой шаг юнита. Иначе толкнутый один раз юнит
        // навсегда считался бы идущим, и его толкали бы каждый кадр — пара качалась бы без конца.
        public void PushBy(Vector3 shift)
        {
            if (shift.x == 0f && shift.z == 0f)
            {
                return;
            }

            Position = new Vector3(Position.x + shift.x, Position.y, Position.z + shift.z);
        }
    }
}
