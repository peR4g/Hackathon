using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Лучники и марш: обзор по прямой, кто кого может бить, наёмник идёт к точке армии,
    // враг-лучник держит дистанцию. Фейковая сетка: клетка (x, z) занимает [x, x+1] × [z, z+1].
    public sealed class ArcherCombatTests
    {
        private readonly List<ScriptableObject> _createdAssets = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject createdAsset in _createdAssets)
            {
                if (createdAsset != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdAsset);
                }
            }

            _createdAssets.Clear();
        }

        // ---------- Обзор: прямая до цели ----------

        [Test]
        public void Sight_OverClearGround_IsOpen()
        {
            PathfindingGrid grid = CreateGrid(8, out _);

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Ally), Is.False);
        }

        [Test]
        public void Sight_ThroughAWall_IsBlocked()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false); // стена между стрелком и целью

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Ally), Is.True);
        }

        // барикада (внешнее кольцо) низкая: сквозь неё видно и стреляют, хотя ходить нельзя
        [Test]
        public void Sight_ThroughABarricade_IsOpen()
        {
            var cells = new FakeWalkabilityGrid(8, 8);
            var blocked = new Vector2Int(2, 0);
            cells.SetWalkable(blocked, false);
            var grid = new PathfindingGrid(cells, PathfindingGrid.DefaultIntactGatePathCost,
                cell => cell == blocked);

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Ally), Is.False,
                "A barricade does not block the line of sight.");
            Assert.That(grid.SegmentBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Ally), Is.True,
                "But walking through it is still blocked.");
        }

        // иначе лучник, стоящий на стене, не был бы целью: его собственная клетка закрывала бы обзор
        // враг-лучник за барикадой и цель внутри: барикада не мешает ни ему, ни обзору до постройки
        [Test]
        public void SightFromOutside_ThroughABarricade_ReachesInsideUnitsAndBuildings()
        {
            var cells = new FakeWalkabilityGrid(10, 10);
            var barricade = new Vector2Int(4, 0);
            cells.SetWalkable(barricade, false);
            var grid = new PathfindingGrid(cells, PathfindingGrid.DefaultIntactGatePathCost, cell => cell == barricade);
            Vector3 outside = new Vector3(1.5f, 0f, 0.5f);
            Vector3 inside = new Vector3(7.5f, 0f, 0.5f);

            Assert.That(grid.SightBlocked(outside, inside, UnitTeam.Enemy), Is.False, "The barricade does not hide units behind it.");
            Assert.That(grid.SightBlocked(outside, inside, UnitTeam.Enemy, new RectInt(7, 0, 2, 1)), Is.False,
                "Nor does it hide a building behind it.");
        }

        // кольцевые ворота стоят в самом внешнем кольце: для врага целые ворота блокируют выстрел,
        // но барикада-ворота — нет, иначе снаружи не простреливалась бы вся база по середине стороны
        [Test]
        public void SightFromOutside_ThroughAnIntactRingGate_ReachesInside()
        {
            var cells = new FakeWalkabilityGrid(10, 10);
            var barricadeGate = new Vector2Int(4, 0);
            cells.SetWalkable(barricadeGate, false);
            var grid = new PathfindingGrid(cells, PathfindingGrid.DefaultIntactGatePathCost, cell => cell == barricadeGate);
            Gate gate = new Gate(cells, new RectInt(4, 0, 1, 1), 200f);
            grid.RegisterGate(gate);

            Assert.That(grid.SightBlocked(new Vector3(1.5f, 0f, 0.5f), new Vector3(7.5f, 0f, 0.5f), UnitTeam.Enemy), Is.False,
                "An intact ring gate inside the barricade does not stop the shot.");
        }

        [Test]
        public void Sight_ToTargetStandingOnTheWall_IsOpen()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false);

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 0.5f), UnitTeam.Ally), Is.False,
                "The wall cell the target stands on is not an obstacle to it.");
        }

        [Test]
        public void Sight_FromShooterStandingOnTheWall_IsOpen()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false);

            Assert.That(grid.SightBlocked(new Vector3(2.2f, 0f, 0.2f), new Vector3(5.5f, 0f, 0.5f), UnitTeam.Ally), Is.False,
                "The shooter shoots over its own wall cell.");
        }

        // стена цели не мешает только вплотную к цели: за просветом начинается чужая стена
        [Test]
        public void Sight_ThroughAnotherWallToTargetOnAWall_IsBlocked()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(1, 0), false); // стена перед целью
            cells.SetWalkable(new Vector2Int(3, 0), false); // стена, на которой стоит цель; (2,0) — просвет

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(3.5f, 0f, 0.5f), UnitTeam.Ally), Is.True,
                "The wall the target stands on is skipped only up to the first gap.");
        }

        // иначе лучник со стены не достал бы врага, идущего вдоль стены к воротам
        [Test]
        public void Sight_FromShooterOnTheWall_AlongItsOwnWall_IsOpen()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false); // стена лучника
            cells.SetWalkable(new Vector2Int(3, 0), false);
            Vector3 shooter = new Vector3(2.5f, 0f, 0.2f);
            Vector3 target = new Vector3(6.5f, 0f, 1.5f); // на земле, за краем стены — прямая идёт над соседней клеткой стены

            Assert.That(grid.SightBlocked(shooter, target, UnitTeam.Ally), Is.False,
                "The shooter's own wall does not block its shots, even along the wall.");
        }

        [Test]
        public void Sight_FromShooterOnTheWall_ThroughAnotherWall_IsBlocked()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false); // стена лучника
            cells.SetWalkable(new Vector2Int(3, 0), false);
            cells.SetWalkable(new Vector2Int(5, 1), false); // другая стена, не касающаяся первой

            Assert.That(grid.SightBlocked(new Vector3(2.5f, 0f, 0.2f), new Vector3(6.5f, 0f, 1.5f), UnitTeam.Ally), Is.True,
                "A wall that is not the shooter's own still blocks the shot.");
        }

        [Test]
        public void Sight_FromGround_ToTargetOnTheWall_AlongItsWall_IsOpen()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false); // стена цели
            cells.SetWalkable(new Vector2Int(3, 0), false);

            Assert.That(grid.SightBlocked(new Vector3(6.5f, 0f, 1.5f), new Vector3(2.5f, 0f, 0.2f), UnitTeam.Ally), Is.False,
                "The wall the target stands on does not hide it, seen at a low angle along that wall.");
        }

        [Test]
        public void Sight_InsideOneCell_IsOpen()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 0), false);

            Assert.That(grid.SightBlocked(new Vector3(2.2f, 0f, 0.2f), new Vector3(2.8f, 0f, 0.8f), UnitTeam.Ally), Is.False);
        }

        [Test]
        public void Sight_Enemy_DoesNotSeeThroughIntactGate_AllyDoes()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            grid.RegisterGate(new Gate(cells, new RectInt(2, 0, 1, 1), 100f));

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Enemy), Is.True,
                "An intact gate is closed to the enemy.");
            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Ally), Is.False,
                "Allies pass through their gates — and shoot through them.");
        }

        [Test]
        public void Sight_Enemy_SeesThroughBreachedGate()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            Gate gate = new Gate(cells, new RectInt(2, 0, 1, 1), 100f);
            grid.RegisterGate(gate);
            gate.TakeDamage(100f);

            Assert.That(grid.SightBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f), UnitTeam.Enemy), Is.False);
        }

        // постройке (ратуша, ворота) клетки не мешают: иначе лучник не мог бы выстрелить по её краю
        [Test]
        public void Sight_ToBuilding_IsOpenToItsEdge_ButNotThroughAWall()
        {
            PathfindingGrid grid = CreateGrid(8, out FakeWalkabilityGrid cells);
            RectInt building = new RectInt(3, 0, 2, 1);
            cells.SetWalkable(new Vector2Int(3, 0), false);
            cells.SetWalkable(new Vector2Int(4, 0), false);
            Vector3 shooter = new Vector3(0.5f, 0f, 0.5f);
            Vector3 buildingEdge = new Vector3(3f, 0f, 0.5f);

            Assert.That(grid.SightBlocked(shooter, buildingEdge, UnitTeam.Enemy, building), Is.False);

            cells.SetWalkable(new Vector2Int(1, 0), false); // стена перед постройкой

            Assert.That(grid.SightBlocked(shooter, buildingEdge, UnitTeam.Enemy, building), Is.True);
        }

        // ---------- Кто кого достаёт ----------

        [Test]
        public void CanReach_Melee_DoesNotReachUnitOnWall()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            cells.SetWalkable(new Vector2Int(2, 0), false);
            CombatUnitConfig melee = MakeConfig(attackRadius: 3f);
            CombatUnit attacker = SpawnMelee(system, grid, melee, new Vector3(0.5f, 0f, 0.5f));
            CombatUnit target = SpawnMelee(system, grid, melee, new Vector3(2.5f, 0f, 0.5f)); // стоит на стене

            Assert.That(attacker.CanReach(target), Is.False, "A wall cell cannot be crossed by a melee blow.");
        }

        [Test]
        public void CanReach_Melee_ReachUnitOnOpenGround()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            CombatUnitConfig melee = MakeConfig(attackRadius: 3f);
            CombatUnit attacker = SpawnMelee(system, grid, melee, new Vector3(0.5f, 0f, 0.5f));

            Assert.That(attacker.CanReach(SpawnMelee(system, grid, melee, new Vector3(2.5f, 0f, 0.5f))), Is.True);
        }

        [Test]
        public void CanReach_Ranged_ReachUnitOnWall_AndNotBehindAWall()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            cells.SetWalkable(new Vector2Int(3, 0), false); // стена, на которой стоит цель
            CombatUnitConfig archer = MakeConfig(attackRadius: 3.5f, ranged: true);
            CombatUnit shooter = SpawnArcher(system, grid, archer, new Vector3(0.5f, 0f, 0.5f));
            CombatUnit target = SpawnArcher(system, grid, archer, new Vector3(3.5f, 0f, 0.5f)); // на стене

            Assert.That(shooter.CanReach(target), Is.True, "An archer reaches a unit standing on a wall.");

            cells.SetWalkable(new Vector2Int(1, 0), false); // чужая стена между ними; (2,0) — просвет

            Assert.That(shooter.CanReach(target), Is.False, "An archer does not shoot through a wall.");
        }

        [Test]
        public void CanReach_Ranged_OutsideAttackRadius_IsFalse()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            CombatUnitConfig archer = MakeConfig(attackRadius: 1.5f, ranged: true);
            CombatUnit shooter = SpawnArcher(system, grid, archer, new Vector3(0.5f, 0f, 0.5f));

            Assert.That(shooter.CanReach(SpawnArcher(system, grid, archer, new Vector3(2.5f, 0f, 0.5f))), Is.False,
                "Line of sight alone is not enough: the target must be inside the attack radius.");
        }

        [Test]
        public void CanReach_Building_IsReachedFromItsEdge_AndNotThroughAWall()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            CellFootprint gate = new Gate(cells, new RectInt(3, 0, 2, 1), 100f).Footprint;
            CombatUnitConfig archer = MakeConfig(attackRadius: 3f, ranged: true);
            CombatUnit shooter = SpawnArcher(system, grid, archer, new Vector3(0.5f, 0f, 0.5f));

            Assert.That(gate.DistanceTo(shooter.Position), Is.EqualTo(2.5f).Within(0.001f), "To the near edge of the wide gate.");
            Assert.That(shooter.CanReach(gate), Is.True);

            CombatUnit shortArcher = SpawnArcher(system, grid, MakeConfig(attackRadius: 2f, ranged: true), shooter.Position);
            Assert.That(shortArcher.CanReach(gate), Is.False, "Two cells short of the gate's edge is out of reach.");

            cells.SetWalkable(new Vector2Int(1, 0), false); // стена перед воротами

            Assert.That(shooter.CanReach(gate), Is.False, "The gate's own cells are skipped, a wall in front of it is not.");
        }

        [Test]
        public void Tick_Melee_CannotFightArcherOnWall_ButTheArcherShootsHim()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            cells.SetWalkable(new Vector2Int(2, 0), false);
            PointTarget point = new PointTarget(new Vector3(0.5f, 0f, 6.5f), 100f);
            CombatUnit enemy = system.Spawn(MakeConfig(50f, 5f, moveSpeed: 0.1f), UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f),
                grid, MakeAsset<AttackPointActionSO>(), point);
            CombatUnitConfig archerConfig = MakeConfig(50f, 4f, attackRadius: 3f, ranged: true);
            CombatUnit archer = SpawnArcher(system, grid, archerConfig, new Vector3(2.5f, 0f, 0.5f)); // на стене

            system.Tick(1f);

            Assert.That(enemy.FightTarget, Is.Null, "Only archers can hit an archer standing on a wall.");
            Assert.That(archer.FightTarget, Is.EqualTo(enemy), "The archer on the wall shoots the enemy below.");
            Assert.That(enemy.Health, Is.EqualTo(46f), "One arrow of 4 damage landed.");
            Assert.That(archer.Health, Is.EqualTo(50f), "The enemy could not strike back.");
        }

        [Test]
        public void Tick_Melee_FightsArcherOnOpenGround()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(0.5f, 0f, 6.5f), 100f);
            CombatUnit enemy = system.Spawn(MakeConfig(50f, 5f, moveSpeed: 0.1f), UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f),
                grid, MakeAsset<AttackPointActionSO>(), point);
            CombatUnit archer = SpawnArcher(system, grid, MakeConfig(50f, 4f, attackRadius: 3f, ranged: true),
                new Vector3(2.5f, 0f, 0.5f));

            system.Tick(1f);

            Assert.That(enemy.FightTarget, Is.EqualTo(archer), "On open ground an archer is fought like anyone else.");
            Assert.That(archer.FightTarget, Is.EqualTo(enemy));
        }

        [Test]
        public void Tick_EnemyArcher_FightsAllyArcherOnWall()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            cells.SetWalkable(new Vector2Int(2, 0), false);
            PointTarget point = new PointTarget(new Vector3(0.5f, 0f, 6.5f), 100f);
            CombatUnitConfig archerConfig = MakeConfig(50f, 4f, attackRadius: 3f, ranged: true);
            CombatUnit enemyArcher = system.Spawn(archerConfig, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f),
                grid, MakeAsset<AttackPointActionSO>(), point);
            CombatUnit allyArcher = SpawnArcher(system, grid, archerConfig, new Vector3(2.5f, 0f, 0.5f)); // на стене

            system.Tick(1f);

            Assert.That(enemyArcher.FightTarget, Is.EqualTo(allyArcher), "Enemy archers reach archers on walls.");
            Assert.That(allyArcher.FightTarget, Is.EqualTo(enemyArcher));
            Assert.That(allyArcher.Health, Is.EqualTo(46f));
            Assert.That(enemyArcher.Health, Is.EqualTo(46f));
        }

        // ---------- Марш на станцию ----------

        [Test]
        public void March_WhenNotMarching_LeavesTheUnitAlone()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            CombatUnit recruit = SpawnMelee(system, grid, MakeConfig(), new Vector3(0.5f, 0f, 0.5f));
            recruit.StationPoint = new Vector3(3.5f, 0f, 0.5f);

            Assert.That(recruit.MarchToStation(0.5f), Is.False);
            Assert.That(recruit.Position, Is.EqualTo(new Vector3(0.5f, 0f, 0.5f)));
        }

        [Test]
        public void March_ReachesTheStationSlot_AndStopsMarchingThere()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            CombatUnit recruit = SpawnMelee(system, grid, MakeConfig(), new Vector3(0.5f, 0f, 0.5f));
            recruit.StationPoint = new Vector3(3.5f, 0f, 0.5f);
            recruit.StartMarch();

            Assert.That(recruit.IsMarching, Is.True);
            Assert.That(recruit.MarchToStation(0.25f), Is.True, "Still on the way.");
            Assert.That(recruit.Position, Is.Not.EqualTo(new Vector3(0.5f, 0f, 0.5f)), "The recruit has left the barracks cell.");

            int ticks = 0;
            while (recruit.IsMarching && ticks < 20)
            {
                recruit.Tick(0.25f); // через действие охраны, как в бою
                ticks++;
            }

            Assert.That(recruit.IsMarching, Is.False);
            Assert.That(recruit.Position, Is.EqualTo(recruit.StationPoint), "The recruit stands exactly in its slot.");
            Assert.That(ticks, Is.EqualTo(5), "3 cells at speed 2: six half-cell moves, the first one made by the call above.");
        }

        [Test]
        public void March_OnWall_ClimbsToItsSlotOnTheWall()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            cells.SetWalkable(new Vector2Int(3, 0), false); // стена
            CombatUnit archer = SpawnArcher(system, grid, MakeConfig(attackRadius: 3f, ranged: true), new Vector3(0.5f, 0.19f, 0.5f));
            archer.StationPoint = new Vector3(3.5f, 1.19f, 0.5f); // слот на верху стены (стена высотой 1)
            archer.StartMarch();

            int ticks = 0;
            while (archer.IsMarching && ticks < 100)
            {
                archer.Tick(0.1f);
                ticks++;
            }

            Assert.That(archer.IsMarching, Is.False);
            Assert.That(Vector3.Distance(archer.Position, archer.StationPoint), Is.LessThan(0.001f),
                "The grid path ends at the wall's foot; the last stretch to the slot on top is walked directly.");
        }

        [Test]
        public void March_NoPath_Waits_AndRetriesThePathNotEveryTick()
        {
            CreateBattle(8, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            cells.SetWalkable(new Vector2Int(1, 0), false); // выход из казармы заложен: пути нет
            cells.SetWalkable(new Vector2Int(0, 1), false);
            CombatUnit recruit = SpawnMelee(system, grid, MakeConfig(), new Vector3(0.5f, 0f, 0.5f));
            recruit.StationPoint = new Vector3(5.5f, 0f, 0.5f);
            recruit.StartMarch();
            Vector3 start = recruit.Position;

            recruit.Tick(0.1f);
            Assert.That(recruit.IsMarching, Is.True);
            Assert.That(recruit.Position, Is.EqualTo(start), "With no way out the recruit waits where it is.");
            Assert.That(cells.WalkableQueries, Is.GreaterThan(0), "Precondition: the first path search did run.");

            for (int tick = 0; tick < 4; tick++) // 0,4 с — меньше паузы перед повтором
            {
                cells.WalkableQueries = 0;
                recruit.Tick(0.1f);
                Assert.That(cells.WalkableQueries, Is.Zero, "No path search while the retry pause lasts.");
            }

            cells.WalkableQueries = 0;
            recruit.Tick(0.1f); // с прошлого поиска прошло 0,5 с
            Assert.That(cells.WalkableQueries, Is.GreaterThan(0), "The search repeats once the pause is over.");
        }

        // ---------- Ответ марширующего врага ----------

        // враг волны идёт к ратуше; союзник бьёт его на пути — враг отвечает, а не идёт дальше под ударами
        [Test]
        public void MarchingEnemy_StruckOnTheWay_StrikesBack()
        {
            CreateBattle(12, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(10.5f, 0f, 6.5f), 1000f);
            CombatUnit enemy = system.Spawn(MakeConfig(100f, 7f, attackRadius: 2f), UnitTeam.Enemy,
                new Vector3(2.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            enemy.StartMarch();
            CombatUnit ally = SpawnMelee(system, grid, MakeConfig(100f, 5f, attackRadius: 2f), new Vector3(2.5f, 0f, 1.5f));

            system.Tick(1f);

            Assert.That(enemy.IsMarching, Is.True, "A struck enemy stays on the march — it still owes the town hall a visit.");
            Assert.That(enemy.FightTarget, Is.EqualTo(ally), "And answers the attacker.");
            Assert.That(ally.Health, Is.EqualTo(93f), "The enemy hit back for 7.");
        }

        // мечник врага сам цель не берёт: пока его не ударят, он идёт мимо союзника
        [Test]
        public void MarchingEnemyMelee_PassesAllyWithoutEngaging_UntilStruck()
        {
            CreateBattle(12, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(0.5f, 0f, 10.5f), 1000f);
            CombatUnit enemy = system.Spawn(MakeConfig(100f, 7f, attackRadius: 2f), UnitTeam.Enemy,
                new Vector3(0.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            enemy.StartMarch();
            SpawnMelee(system, grid, MakeConfig(100f, 5f, attackRadius: 1f), new Vector3(2.5f, 0f, 0.5f));

            system.Tick(0.6f);

            Assert.That(enemy.Position.z, Is.GreaterThan(0.5f), "Precondition: the enemy walks past the ally toward the point.");
            Assert.That(enemy.FightTarget, Is.Null, "A marching melee picks no targets on its own — it goes to the point.");
        }

        // враг-лучник на марше — стрелок: берёт юнита в радиусе выстрела сам, не дожидаясь удара
        [Test]
        public void MarchingEnemyArcher_EngagesAllyInRange_WithoutBeingStruck()
        {
            CreateBattle(12, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(0.5f, 0f, 10.5f), 1000f);
            CombatUnit archer = system.Spawn(MakeConfig(100f, 4f, attackRadius: 5f, ranged: true), UnitTeam.Enemy,
                new Vector3(0.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            archer.StartMarch();
            CombatUnit ally = SpawnMelee(system, grid, MakeConfig(100f, 1f, attackRadius: 1f), new Vector3(4.5f, 0f, 0.5f));

            system.Tick(1f);

            Assert.That(archer.FightTarget, Is.EqualTo(ally), "The archer takes the ally in its shot range by itself.");
            Assert.That(ally.Health, Is.EqualTo(96f), "And shoots it for 4.");
            Assert.That(archer.IsMarching, Is.True, "It keeps the march goal; the fight stops the walking, not the goal.");
        }

        // марширующий союзник (наёмник) сам цель не берёт — он идёт к своей точке армии
        [Test]
        public void MarchingAlly_DoesNotEngageEnemyInRange_UntilArrival()
        {
            CreateBattle(12, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(0.5f, 0f, 10.5f), 1000f);
            CombatUnit enemy = system.Spawn(MakeConfig(100f, 1f, moveSpeed: 0.1f), UnitTeam.Enemy,
                new Vector3(3.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            CombatUnit recruit = SpawnMelee(system, grid, MakeConfig(100f, 5f, attackRadius: 2f), new Vector3(0.5f, 0f, 0.5f));
            recruit.StationPoint = new Vector3(10.5f, 0f, 0.5f);
            recruit.StartMarch();

            system.Tick(1f);

            Assert.That(recruit.FightTarget, Is.Null, "A hired squad does not stop for fights on the way.");
            Assert.That(enemy.Health, Is.EqualTo(100f));
        }

        // ---------- Враг-лучник ----------

        [Test]
        public void EnemyArcher_StopsWhenThePointIsInShotRange_AndShootsFromThere()
        {
            CreateBattle(16, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(10.5f, 0f, 0.5f), 100f);
            CombatUnit archer = system.Spawn(MakeConfig(50f, 4f, attackRadius: 4f, ranged: true), UnitTeam.Enemy,
                new Vector3(0.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);

            for (int tick = 0; tick < 20; tick++)
            {
                archer.Tick(0.25f);
            }

            Assert.That(archer.Position.x, Is.EqualTo(6f).Within(0.001f),
                "The archer stops as soon as the point is 4 cells away, instead of walking up to it.");
            Assert.That(point.Health, Is.EqualTo(92f).Within(0.001f), "Two arrows in the 2.25 seconds after stopping.");
        }

        [Test]
        public void EnemyArcher_DoesNotShootThroughAWall_WalksAround_AndShootsOnceHeSeesThePoint()
        {
            CreateBattle(16, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            BlockColumn(cells, x: 8, zFrom: 0, zTo: 12); // стена-колонка между лучником и точкой
            PointTarget point = new PointTarget(new Vector3(10.5f, 0f, 0.5f), 100f);
            CombatUnit archer = system.Spawn(MakeConfig(50f, 4f, attackRadius: 4f, ranged: true), UnitTeam.Enemy,
                new Vector3(6.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            Assert.That(point.Footprint.DistanceTo(archer.Position), Is.LessThanOrEqualTo(4f), "Precondition: the point is within shot range.");

            for (int tick = 0; tick < 4; tick++)
            {
                archer.Tick(0.25f);
            }

            Assert.That(point.Health, Is.EqualTo(100f), "The wall closes the shot, range or not.");
            Assert.That(archer.Position, Is.Not.EqualTo(new Vector3(6.5f, 0f, 0.5f)), "So the archer keeps walking.");

            int walked = 0;
            while (point.Health >= 100f && walked < 200)
            {
                archer.Tick(0.5f);
                walked++;
            }

            Assert.That(point.Health, Is.LessThan(100f), "Around the wall the archer finally sees the point and shoots.");
            Assert.That(point.Footprint.DistanceTo(archer.Position), Is.LessThanOrEqualTo(4.001f), "Still from shot range, not closer.");
        }

        [Test]
        public void EnemyArcher_BehindIntactGate_ShootsTheGateFromRange_ThenThePointThroughIt()
        {
            var cells = new FakeWalkabilityGrid(10, 10);
            PathfindingGrid grid = new PathfindingGrid(cells);
            BlockColumn(cells, x: 4, zFrom: 0, zTo: 9);
            Gate gate = new Gate(cells, new RectInt(4, 4, 1, 1), 30f);
            grid.RegisterGate(gate);
            CombatSystem system = CreateSystem();
            PointTarget point = new PointTarget(new Vector3(8.5f, 0f, 4.5f), 100f);
            // радиус 8: точка за воротами в радиусе выстрела, но целые ворота закрывают обзор
            CombatUnit archer = system.Spawn(MakeConfig(50f, 10f, attackRadius: 8f, ranged: true), UnitTeam.Enemy,
                new Vector3(0.5f, 0f, 4.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            Vector3 start = archer.Position;

            int ticks = 0;
            while (!gate.IsBreached && ticks < 10)
            {
                archer.Tick(0.5f);
                ticks++;
                Assert.That(point.Health, Is.EqualTo(100f), "An intact gate closes the shot at the point behind it.");
                Assert.That(archer.Position, Is.EqualTo(start), "The archer breaks the gate from where it stands.");
            }

            Assert.That(gate.IsBreached, Is.True, "Three arrows of 10 damage break the 30 HP gate.");
            Assert.That(ticks, Is.EqualTo(6), "One arrow per second from the first tick.");

            archer.Tick(0.5f);
            archer.Tick(0.5f);

            Assert.That(archer.Position, Is.EqualTo(start), "The point is already within shot range: no step forward.");
            Assert.That(point.Health, Is.EqualTo(90f).Within(0.001f), "Through the broken gate the archer now reaches the point.");
        }

        [Test]
        public void EnemyArcher_ShootsUnitsInRange_WithoutApproaching()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f);
            CombatUnit enemyArcher = system.Spawn(MakeConfig(50f, 4f, attackRadius: 4f, ranged: true), UnitTeam.Enemy,
                new Vector3(0.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), point);
            // мечник почти неподвижен (скорость 0.1) и переживает залп
            SpawnMelee(system, grid, MakeConfig(1000f, 10f, moveSpeed: 0.1f), new Vector3(3.5f, 0f, 0.5f));
            Vector3 start = enemyArcher.Position;

            system.Tick(1f);
            system.Tick(1f);

            Assert.That(enemyArcher.FightTarget, Is.Not.Null, "A unit within shot range is shot, not walked up to.");
            Assert.That(system.Units[1].Health, Is.EqualTo(992f), "Two arrows of 4 damage.");
            Assert.That(enemyArcher.Position, Is.EqualTo(start), "The archer stands where it started.");
        }

        // ---------- Марш: идущий не дерётся, пока не дойдёт ----------

        [Test]
        public void March_ThroughEnemy_DoesNotFightBack_ButIsHit_AndFightsAfterArrival()
        {
            CreateBattle(12, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget point = new PointTarget(new Vector3(3.5f, 0f, 10.5f), 100f);
            CombatUnitConfig melee = MakeConfig(100f, 10f, moveSpeed: 2f, attackRadius: 2f);
            CombatUnitConfig standingEnemy = MakeConfig(1000f, 1f, moveSpeed: 0.1f, attackRadius: 2f);

            CombatUnit enemy = system.Spawn(standingEnemy, UnitTeam.Enemy, new Vector3(3.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            CombatUnit recruit = SpawnMelee(system, grid, melee, new Vector3(0.5f, 0f, 0.5f));
            recruit.StationPoint = new Vector3(10.5f, 0f, 0.5f); // дальше радиуса охраны (6) от врага
            recruit.StartMarch();

            system.Tick(1f);
            Assert.That(recruit.Position.x, Is.EqualTo(2.5f).Within(0.001f), "Precondition: the recruit is still one cell from the enemy.");

            system.Tick(1f);

            Assert.That(recruit.IsMarching, Is.True);
            Assert.That(recruit.FightTarget, Is.Null, "A recruit on the march picks no fights.");
            Assert.That(enemy.FightTarget, Is.EqualTo(recruit), "The enemy strikes the marching recruit.");
            Assert.That(recruit.Health, Is.EqualTo(99f), "And the recruit takes the hit.");
            Assert.That(enemy.Health, Is.EqualTo(1000f), "Without striking back.");
            Assert.That(recruit.Position.x, Is.EqualTo(4.5f).Within(0.001f), "The recruit walks on.");

            int ticks = 0;
            while (recruit.IsMarching && ticks < 10)
            {
                system.Tick(1f);
                ticks++;
            }

            Assert.That(recruit.IsMarching, Is.False);
            Assert.That(recruit.Position, Is.EqualTo(recruit.StationPoint), "The recruit reached its army point and holds it.");
            Assert.That(ticks, Is.EqualTo(3), "Three more seconds from x = 4.5 to x = 10.5.");

            // враг подошёл к точке армии (переносим его туда же, чем ждать его шаг 0.1): дошедший мечник дерётся
            enemy.TeleportTo(new Vector3(11.5f, 0f, 0.5f));
            system.Tick(1f);

            Assert.That(recruit.FightTarget, Is.EqualTo(enemy), "Once arrived, the recruit fights.");
            Assert.That(enemy.Health, Is.EqualTo(990f), "The recruit strikes back for 10.");
        }

        // ---------- Конфиг: флаги лучника ----------

        [Test]
        public void CombatUnitConfig_Flags_AreOffByDefault_AndReadTheSerializedValues()
        {
            CombatUnitConfig melee = MakeConfig();
            CombatUnitConfig archer = MakeConfig(ranged: true);
            SerializedObject serialized = new SerializedObject(archer);
            serialized.FindProperty("_wallOnly").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(melee.IsRanged, Is.False);
            Assert.That(melee.WallOnly, Is.False);
            Assert.That(archer.IsRanged, Is.True);
            Assert.That(archer.WallOnly, Is.True);
        }

        // ---------- Точка поверх постройки (ратуша) ----------

        [Test]
        public void PointTarget_OverBuilding_ShowsItsHealth_AndPassesDamageToIt()
        {
            TownHallBuilding townHall = CreateTownHall(1000);
            PointTarget point = new PointTarget(townHall, new FakeWalkabilityGrid(8, 8));

            Assert.That(point.MaxHealth, Is.EqualTo(1000f));
            Assert.That(point.Health, Is.EqualTo(1000f));

            Assert.That(point.TakeDamage(250f), Is.True);

            Assert.That(townHall.CurrentHp, Is.EqualTo(750f), "Damage to the point lands on the town hall.");
            Assert.That(point.Health, Is.EqualTo(750f));
            Assert.That(point.IsDestroyed, Is.False);
        }

        [Test]
        public void PointTarget_OverBuilding_RaisesDestroyedOnce_WhenTheBuildingFalls()
        {
            TownHallBuilding townHall = CreateTownHall(100);
            PointTarget point = new PointTarget(townHall, new FakeWalkabilityGrid(8, 8));
            int raised = 0;
            point.Destroyed += delegate { raised++; };

            point.TakeDamage(100f);

            Assert.That(point.IsDestroyed, Is.True);
            Assert.That(raised, Is.EqualTo(1));
            Assert.That(point.TakeDamage(10f), Is.False, "A destroyed town hall takes no more damage.");
            Assert.That(raised, Is.EqualTo(1), "And does not announce its fall twice.");
        }

        [Test]
        public void PointTarget_OverBuilding_TakesPositionAndCellsFromTheGrid()
        {
            TownHallBuilding townHall = CreateTownHall(1000, originCell: new Vector2Int(3, 3));
            PointTarget point = new PointTarget(townHall, new FakeWalkabilityGrid(8, 8));

            Assert.That(point.Position, Is.EqualTo(new Vector3(3.5f, 0f, 3.5f)));
            Assert.That(point.Footprint.Min, Is.EqualTo(new Vector3(2f, 0f, 2f)));
            Assert.That(point.Footprint.Max, Is.EqualTo(new Vector3(5f, 0f, 5f)));
        }

        [Test]
        public void PointTarget_OverBuilding_Dispose_UnsubscribesFromTheBuilding()
        {
            TownHallBuilding townHall = CreateTownHall(100);
            PointTarget point = new PointTarget(townHall, new FakeWalkabilityGrid(8, 8));
            int raised = 0;
            point.Destroyed += delegate { raised++; };

            point.Dispose();
            townHall.TakeDamage(100f);

            Assert.That(raised, Is.Zero, "A disposed point no longer listens to the town hall.");
        }

        [Test]
        public void PointTarget_OverBuilding_Constructor_RejectsMissingArguments()
        {
            TownHallBuilding townHall = CreateTownHall(1000);

            Assert.Throws<ArgumentNullException>(() => new PointTarget((BuildingBase)null, new FakeWalkabilityGrid(4, 4)));
            Assert.Throws<ArgumentNullException>(() => new PointTarget(townHall, null));
        }

        // ---------- Снаряд: событие выстрела --------------

        // бой лучника: бьёт цель на дистанции и сообщает выстрел с её позицией
        [Test]
        public void Tick_RangedShot_RaisesShotAtTheTarget_AfterDamage()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget farPoint = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 1000f); // врагу нужна точка атаки
            CombatUnit shooter = SpawnArcher(system, grid, MakeConfig(attackInterval: 0.5f, attackRadius: 4f, ranged: true),
                new Vector3(0.5f, 0f, 0.5f));
            CombatUnit target = system.Spawn(MakeConfig(maxHealth: 100f, moveSpeed: 0.01f), UnitTeam.Enemy,
                new Vector3(3.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), farPoint);
            Vector3 targetPosition = target.Position;

            Vector3 shotAt = Vector3.zero;
            int shots = 0;
            system.Shot += delegate(CombatUnit from, Vector3 to)
            {
                shots++;
                Assert.That(from, Is.SameAs(shooter));
                Assert.That(target.Health, Is.LessThan(100f), "The shot is reported after the damage is applied.");
                shotAt = to;
            };

            system.Tick(0.6f);

            Assert.That(shots, Is.EqualTo(1));
            Assert.That(shotAt, Is.EqualTo(targetPosition));
        }

        [Test]
        public void Tick_MeleeHit_RaisesNoShot()
        {
            CreateBattle(8, out _, out PathfindingGrid grid, out CombatSystem system);
            PointTarget farPoint = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 1000f);
            SpawnMelee(system, grid, MakeConfig(attackInterval: 0.5f, attackRadius: 2f), new Vector3(0.5f, 0f, 0.5f));
            CombatUnit target = system.Spawn(MakeConfig(maxHealth: 100f, moveSpeed: 0.01f), UnitTeam.Enemy,
                new Vector3(1.5f, 0f, 0.5f), grid, MakeAsset<AttackPointActionSO>(), farPoint);

            int shots = 0;
            system.Shot += delegate { shots++; };

            system.Tick(0.6f);

            Assert.That(target.Health, Is.LessThan(100f), "Precondition: the melee fighter hit its target.");
            Assert.That(shots, Is.Zero, "A melee unit flies no projectile.");
        }

        // враг-лучник стреляет по ратуше: снаряд летит к ближайшей к стрелку точке её футпринта
        [Test]
        public void AttackPoint_RangedShot_ReportsTheNearestPointOfTheBuilding()
        {
            CombatUnitConfig archer = MakeConfig(attackInterval: 0.5f, attackRadius: 6f, ranged: true);
            CreateBattle(10, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            TownHallBuilding townHall = CreateTownHall(1000, originCell: new Vector2Int(5, 3));
            PointTarget point = new PointTarget(townHall, cells);
            CombatUnit shooter = system.Spawn(archer, UnitTeam.Enemy, new Vector3(0.5f, 0f, 3.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            Vector3 shotAt = Vector3.zero;
            int shots = 0;
            system.Shot += delegate(CombatUnit from, Vector3 to)
            {
                shots++;
                Assert.That(from, Is.SameAs(shooter));
                shotAt = to;
            };

            system.Tick(0.6f);

            Assert.That(shots, Is.EqualTo(1));
            Assert.That(shotAt, Is.EqualTo(new Vector3(4f, 0f, 3.5f)), "The arrow ends on the edge of the town hall nearest the archer.");
            Assert.That(townHall.CurrentHp, Is.EqualTo(995f));
        }

        // враг-лучник бьёт целые ворота издалека: снаряд летит в их центр
        [Test]
        public void AttackPoint_GateShot_ReportsTheGateCenter()
        {
            CombatUnitConfig archer = MakeConfig(attackInterval: 0.5f, attackRadius: 4f, ranged: true);
            CreateBattle(10, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system);
            BlockRow(cells, 0, 0, 9); // коридор в один ряд: обойти ворота нельзя (x — шириной 10)
            BlockRow(cells, 2, 0, 9);
            Gate gate = new Gate(cells, new RectInt(4, 1, 1, 1), 200f);
            grid.RegisterGate(gate);
            PointTarget point = new PointTarget(new Vector3(9.5f, 0f, 1.5f), 1000f);
            CombatUnit shooter = system.Spawn(archer, UnitTeam.Enemy, new Vector3(0.5f, 0f, 1.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            Vector3 shotAt = Vector3.zero;
            system.Shot += delegate(CombatUnit from, Vector3 to) { shotAt = to; };

            system.Tick(0.6f);

            Assert.That(shooter.GateTarget, Is.SameAs(gate), "Precondition: the gate is the only way to the point.");
            Assert.That(gate.Health, Is.LessThan(200f), "Precondition: the gate took the hit.");
            Assert.That(shotAt, Is.EqualTo(gate.Center));
        }

        // ---------- Helpers ----------

        private static PathfindingGrid CreateGrid(int size, out FakeWalkabilityGrid cells)
        {
            cells = new FakeWalkabilityGrid(size, size);
            return new PathfindingGrid(cells);
        }

        // пустая сетка size×size, поиск пути по ней и боевая система
        private void CreateBattle(int size, out FakeWalkabilityGrid cells, out PathfindingGrid grid, out CombatSystem system)
        {
            grid = CreateGrid(size, out cells);
            system = CreateSystem();
        }

        private CombatSystem CreateSystem()
        {
            return new CombatSystem(MakeAsset<UnitDiedEvent>());
        }

        private static void BlockColumn(FakeWalkabilityGrid cells, int x, int zFrom, int zTo)
        {
            for (int z = zFrom; z <= zTo; z++)
            {
                cells.SetWalkable(new Vector2Int(x, z), false);
            }
        }

        private static void BlockRow(FakeWalkabilityGrid cells, int z, int xFrom, int xTo)
        {
            for (int x = xFrom; x <= xTo; x++)
            {
                cells.SetWalkable(new Vector2Int(x, z), false);
            }
        }

        private CombatUnit SpawnMelee(CombatSystem system, PathfindingGrid grid, CombatUnitConfig config, Vector3 position)
        {
            return system.Spawn(config, UnitTeam.Ally, position, grid, MakeAsset<GuardStationActionSO>());
        }

        private CombatUnit SpawnArcher(CombatSystem system, PathfindingGrid grid, CombatUnitConfig config, Vector3 position)
        {
            return system.Spawn(config, UnitTeam.Ally, position, grid, MakeAsset<ShootFromStationActionSO>());
        }

        private CombatUnitConfig MakeConfig(
            float maxHealth = 50f, float damage = 5f, float attackInterval = 1f, float moveSpeed = 2f,
            float attackRadius = 2f, bool ranged = false)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHealth").floatValue = maxHealth;
            serialized.FindProperty("_damage").floatValue = damage;
            serialized.FindProperty("_attackInterval").floatValue = attackInterval;
            serialized.FindProperty("_moveSpeed").floatValue = moveSpeed;
            serialized.FindProperty("_attackRadius").floatValue = attackRadius;
            serialized.FindProperty("_isRanged").boolValue = ranged;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(config);
            return config;
        }

        // ратуша 3×3 вокруг клетки-центра (по умолчанию — в середине сетки 8×8)
        private TownHallBuilding CreateTownHall(int maxHp, Vector2Int originCell = default)
        {
            if (originCell == default)
            {
                originCell = new Vector2Int(3, 3);
            }

            TownHallBuildingConfig config = MakeAsset<TownHallBuildingConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHp").intValue = maxHp;
            serialized.FindProperty("_footprint").vector2IntValue = new Vector2Int(3, 3);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return (TownHallBuilding)config.CreateBuilding(originCell);
        }

        private T MakeAsset<T>()
            where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            _createdAssets.Add(asset);
            return asset;
        }
    }
}
