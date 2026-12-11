using System;
using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class CombatSystemTests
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

        [Test]
        public void Constructor_RejectsMissingDeathEvent()
        {
            Assert.Throws<ArgumentNullException>(() => new CombatSystem(null));
        }

        [Test]
        public void CombatUnit_ConstructorRejectsMissingDependencies()
        {
            CombatSystem system = CreateSystem();
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            AttackPointActionSO action = MakeAsset<AttackPointActionSO>();
            PointTarget point = new PointTarget(new Vector3(2f, 0f, 0f), 100f);

            Assert.Throws<ArgumentNullException>(
                () => new CombatUnit(null, UnitTeam.Enemy, Vector3.zero, grid, system, action, point));
            Assert.Throws<ArgumentNullException>(
                () => new CombatUnit(config, UnitTeam.Enemy, Vector3.zero, null, system, action, point));
            Assert.Throws<ArgumentNullException>(
                () => new CombatUnit(config, UnitTeam.Enemy, Vector3.zero, grid, null, action, point));
            Assert.Throws<ArgumentNullException>(
                () => new CombatUnit(config, UnitTeam.Enemy, Vector3.zero, grid, system, null, point));
            Assert.Throws<ArgumentNullException>(
                () => new CombatUnit(config, UnitTeam.Enemy, Vector3.zero, grid, system, action, null),
                "An enemy always needs a point to attack.");
        }

        [Test]
        public void CombatUnit_ConstructorRejectsNonPositiveStats()
        {
            CombatSystem system = CreateSystem();
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            CombatUnitConfig config = MakeConfig(0f, 5f, 1f);
            AttackPointActionSO action = MakeAsset<AttackPointActionSO>();
            PointTarget point = new PointTarget(new Vector3(2f, 0f, 0f), 100f);

            Assert.Throws<ArgumentOutOfRangeException>(
                () => new CombatUnit(config, UnitTeam.Enemy, Vector3.zero, grid, system, action, point));
        }

        [Test]
        public void Tick_WhenEnemyMeetsAlly_BothStartFighting()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            PointTarget point = new PointTarget(new Vector3(4f, 0f, 0f), 100f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid,
                MakeAsset<AttackNearestEnemyActionSO>());

            system.Tick(0.016f);

            Assert.That(enemy.FightTarget, Is.EqualTo(ally),
                "An enemy and an ally within contact distance start a fight.");
            Assert.That(ally.FightTarget, Is.EqualTo(enemy),
                "Both sides of the collision enter the fight.");
        }

        [Test]
        public void Fight_UnitsExchangeDamageOncePerInterval()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 10f, 1f);
            PointTarget point = new PointTarget(new Vector3(4f, 0f, 0f), 100f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid,
                MakeAsset<AttackNearestEnemyActionSO>());

            system.Tick(1f);

            Assert.That(enemy.Health, Is.EqualTo(40f), "Each unit lands one hit per attack interval.");
            Assert.That(ally.Health, Is.EqualTo(40f), "Each unit lands one hit per attack interval.");

            system.Tick(0.5f);

            Assert.That(enemy.Health, Is.EqualTo(40f), "No hit happens before the full interval elapses.");
            Assert.That(ally.Health, Is.EqualTo(40f), "No hit happens before the full interval elapses.");

            system.Tick(0.5f);

            Assert.That(enemy.Health, Is.EqualTo(30f), "The second hit lands after the next full interval.");
            Assert.That(ally.Health, Is.EqualTo(30f), "The second hit lands after the next full interval.");
        }

        [Test]
        public void Fight_WhenLoserDies_WinnerResumesDefaultAction()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            UnitDiedEvent deathEvent = MakeAsset<UnitDiedEvent>();
            CombatSystem system = new CombatSystem(deathEvent);
            CombatUnitConfig enemyConfig = MakeConfig(10f, 10f, 1f);
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f);
            PointTarget point = new PointTarget(new Vector3(4f, 0f, 0f), 100f);
            AttackNearestEnemyActionSO allyAction = MakeAsset<AttackNearestEnemyActionSO>();
            CombatUnit enemy = system.Spawn(enemyConfig, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid, allyAction);

            CombatUnit diedUnit = null;
            Action<CombatUnit> onUnitDied = unit => diedUnit = unit;
            deathEvent.Raised += onUnitDied;

            system.Tick(1f);

            deathEvent.Raised -= onUnitDied;

            Assert.That(diedUnit, Is.EqualTo(enemy), "The unit whose health ran out first lost the fight.");
            Assert.That(system.Units, Has.Count.EqualTo(1), "The dead unit leaves the combat system.");
            Assert.That(system.Units[0], Is.EqualTo(ally));
            Assert.That(ally.Health, Is.EqualTo(40f));
            Assert.That(ally.FightTarget, Is.Null, "The winner leaves the fight.");
            Assert.That(ally.CurrentAction, Is.EqualTo(allyAction),
                "After the victory the winner resumes its default action.");
            Assert.That(ally.PathRequested, Is.False, "The winner rebuilds its path from the current position.");
        }

        [Test]
        public void AllyAction_SeeksNearestEnemyWithinDetectionRadius()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            PointTarget farPoint = new PointTarget(new Vector3(20f, 0f, 0f), 100f); // вне сетки — враги стоят
            CombatUnit enemyNear = system.Spawn(config, UnitTeam.Enemy, new Vector3(2.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), farPoint);
            CombatUnit enemyFar = system.Spawn(config, UnitTeam.Enemy, new Vector3(4.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), farPoint);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackNearestEnemyActionSO>());

            ally.Tick(0.016f);

            Assert.That(ally.HuntTarget, Is.EqualTo(enemyNear),
                "The ally hunts the nearest enemy inside its detection radius.");
        }

        [Test]
        public void AllyAction_WhenNoEnemyInRadius_StaysInPlace()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            PointTarget farPoint = new PointTarget(new Vector3(20f, 0f, 0f), 100f);
            CombatUnit enemyFar = system.Spawn(config, UnitTeam.Enemy, new Vector3(7.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), farPoint); // дистанция 7 больше радиуса 6
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackNearestEnemyActionSO>());

            ally.Tick(0.016f);

            Assert.That(ally.HuntTarget, Is.Null, "Enemies outside the detection radius are not hunted.");
            Assert.That(ally.Position, Is.EqualTo(new Vector3(0.5f, 0f, 0.5f)),
                "The ally does not chase enemies outside its detection radius.");
        }

        [Test]
        public void EnemyAction_AttacksPointOncePerIntervalAfterArriving()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(4, 4));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 10f, 1f);
            PointTarget point = new PointTarget(new Vector3(1.5f, 0f, 0.5f), 100f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            enemy.Tick(1f); // доходит до соседней с точкой клетки и сразу бьёт

            Assert.That(point.Health, Is.EqualTo(90f), "The enemy hits the point once the first interval elapses.");
            Assert.That(enemy.Position, Is.EqualTo(new Vector3(1.5f, 0f, 0.5f)),
                "The enemy stands next to the point when attacking.");

            enemy.Tick(1f);

            Assert.That(point.Health, Is.EqualTo(80f), "The enemy keeps hitting the point once per interval.");

            enemy.Tick(0.5f);

            Assert.That(point.Health, Is.EqualTo(80f), "No hit happens before the full interval elapses.");
        }

        [Test]
        public void EnemyAction_WhenPointDestroyed_StopsAttacking()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(4, 4));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 10f, 1f);
            PointTarget point = new PointTarget(new Vector3(1.5f, 0f, 0.5f), 20f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            enemy.Tick(1f);
            enemy.Tick(1f); // точка разрушена
            enemy.Tick(1f);

            Assert.That(point.IsDestroyed, Is.True);
            Assert.That(point.Health, Is.EqualTo(0f), "A destroyed point takes no further damage.");
        }

        [Test]
        public void EnemyAction_GoesAroundForbiddenZoneAndNeverEntersIt()
        {
            FakeWalkabilityGrid cells = new FakeWalkabilityGrid(6, 6);
            PathfindingGrid grid = new PathfindingGrid(cells);
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 10f, 1f);
            BlockColumn(cells, x: 2, zFrom: 0, zTo: 3); // стена: колонка x=2, ряды z=0..3
            PointTarget point = new PointTarget(new Vector3(5.5f, 0f, 0.5f), 100f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            bool attacked = false;
            for (int tick = 0; tick < 60 && !attacked; tick++)
            {
                system.Tick(0.5f);
                Assert.That(grid.IsWalkable(grid.WorldToCell(enemy.Position)), Is.True,
                    $"The enemy stepped into a forbidden zone at position {enemy.Position}.");
                attacked = point.Health < 100f;
            }

            Assert.That(attacked, Is.True, "The enemy reached the point around the wall and hit it.");
        }

        [Test]
        public void Ally_ChasesEnemyOverGridAndWins()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            UnitDiedEvent deathEvent = MakeAsset<UnitDiedEvent>();
            CombatSystem system = new CombatSystem(deathEvent);
            CombatUnitConfig enemyConfig = MakeConfig(20f, 5f, 1f);
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f, 3f);
            PointTarget point = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f);
            AttackNearestEnemyActionSO allyAction = MakeAsset<AttackNearestEnemyActionSO>();
            CombatUnit enemy = system.Spawn(enemyConfig, UnitTeam.Enemy, new Vector3(6.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            // Спавним союзника в 5 клетках от врага: враг тикает первым и успевает отойти,
            // поэтому дистанция спавна должна быть заметно меньше DetectionRadius (6).
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid, allyAction);

            CombatUnit diedUnit = null;
            Action<CombatUnit> onUnitDied = unit => diedUnit = unit;
            deathEvent.Raised += onUnitDied;

            for (int tick = 0; tick < 200 && system.Units.Count > 1; tick++)
            {
                system.Tick(0.25f);
            }

            deathEvent.Raised -= onUnitDied;

            Assert.That(diedUnit, Is.EqualTo(enemy), "The faster ally catches the enemy and wins the fight.");
            Assert.That(system.Units, Has.Count.EqualTo(1));
            Assert.That(system.Units[0], Is.EqualTo(ally));
            Assert.That(ally.IsDead, Is.False);
            Assert.That(ally.Health, Is.EqualTo(40f), "The winner keeps the health it had after the exchanged hits.");
            Assert.That(ally.FightTarget, Is.Null);
            Assert.That(ally.CurrentAction, Is.EqualTo(allyAction),
                "After the victory the ally resumes hunting the nearest enemy.");
        }

        [Test]
        public void Guard_GoesToStationOnSpawn()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f, 3f);
            GuardStationActionSO guardAction = MakeAsset<GuardStationActionSO>();
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid, guardAction);
            ally.StationPoint = new Vector3(3.5f, 0f, 0.5f);

            for (int tick = 0; tick < 100 && Vector3.Distance(ally.Position, ally.StationPoint) > 0.01f; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(Vector3.Distance(ally.Position, ally.StationPoint), Is.EqualTo(0f).Within(0.001f),
                "With no enemies around the ally walks to its station and stays there.");
            Assert.That(ally.HuntTarget, Is.Null);
            Assert.That(ally.FightTarget, Is.Null);
        }

        [Test]
        public void Guard_WinsFightAndReturnsToStation()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            UnitDiedEvent deathEvent = MakeAsset<UnitDiedEvent>();
            CombatSystem system = new CombatSystem(deathEvent);
            CombatUnitConfig enemyConfig = MakeConfig(20f, 5f, 1f);
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f, 3f);
            PointTarget point = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f);
            GuardStationActionSO guardAction = MakeAsset<GuardStationActionSO>();
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid, guardAction);
            ally.StationPoint = new Vector3(0.5f, 0f, 0.5f);
            CombatUnit enemy = system.Spawn(enemyConfig, UnitTeam.Enemy, new Vector3(3.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            CombatUnit diedUnit = null;
            Action<CombatUnit> onUnitDied = unit => diedUnit = unit;
            deathEvent.Raised += onUnitDied;

            for (int tick = 0; tick < 200 && system.Units.Count > 1; tick++)
            {
                system.Tick(0.25f);
            }

            deathEvent.Raised -= onUnitDied;

            Assert.That(diedUnit, Is.EqualTo(enemy),
                "The ally engages the enemy that entered its detection radius and wins.");
            Assert.That(ally.FightTarget, Is.Null);

            for (int tick = 0; tick < 100 && Vector3.Distance(ally.Position, ally.StationPoint) > 0.01f; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(Vector3.Distance(ally.Position, ally.StationPoint), Is.EqualTo(0f).Within(0.001f),
                "After the victory the ally returns to its station.");
            Assert.That(ally.Health, Is.EqualTo(45f),
                "The ally was spawned first, so it attacks first and lands the killing blow "
                + "before the enemy's second hit - the ally takes exactly one hit.");
            Assert.That(ally.CurrentAction, Is.EqualTo(guardAction));
        }

        [Test]
        public void Guard_IgnoresEnemyOutsideDetectionRadius()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            CombatUnitConfig enemyConfig = MakeConfig(20f, 5f, 1f);
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f, 3f);
            PointTarget point = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f);
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = new Vector3(0.5f, 0f, 0.5f);
            CombatUnit enemy = system.Spawn(enemyConfig, UnitTeam.Enemy, new Vector3(7.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            for (int tick = 0; tick < 30; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(ally.HuntTarget, Is.Null, "An enemy beyond the detection radius is not engaged.");
            Assert.That(ally.Position, Is.EqualTo(ally.StationPoint), "The ally stays at its station.");
        }

        [Test]
        public void Teleport_BreaksFightForBothUnits()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            CombatUnitConfig enemyConfig = MakeConfig(20f, 5f, 1f);
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f, 3f);
            PointTarget point = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f);
            AttackPointActionSO enemyAction = MakeAsset<AttackPointActionSO>();
            GuardStationActionSO guardAction = MakeAsset<GuardStationActionSO>();
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid, guardAction);
            CombatUnit enemy = system.Spawn(enemyConfig, UnitTeam.Enemy, new Vector3(1.5f, 0f, 0.5f), grid,
                enemyAction, point);

            system.Tick(0.25f); // стоят в клетку друг от друга — бой начинается сразу

            Assert.That(ally.FightTarget, Is.EqualTo(enemy), "The adjacent units start a fight.");
            Assert.That(enemy.FightTarget, Is.EqualTo(ally));

            ally.TeleportTo(new Vector3(6.5f, 0f, 0.5f)); // пользователь перетащил союзника прочь

            Assert.That(ally.FightTarget, Is.Null, "Teleporting breaks the fight.");
            Assert.That(enemy.FightTarget, Is.Null, "The opponent also leaves the fight.");
            Assert.That(enemy.CurrentAction, Is.EqualTo(enemyAction),
                "After the fight breaks the enemy resumes its own action.");

            ally.StationPoint = new Vector3(0.5f, 0f, 0.5f);
            for (int tick = 0; tick < 100 && Vector3.Distance(ally.Position, ally.StationPoint) > 0.01f; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(Vector3.Distance(ally.Position, ally.StationPoint), Is.EqualTo(0f).Within(0.001f),
                "After a teleport the ally walks back to its station.");
        }

        [Test]
        public void Teleport_EnemyIntoAllyRadius_StartsFight()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            CombatUnitConfig enemyConfig = MakeConfig(20f, 5f, 1f);
            CombatUnitConfig allyConfig = MakeConfig(50f, 10f, 1f, 3f);
            PointTarget point = new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f);
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = new Vector3(0.5f, 0f, 0.5f);
            CombatUnit enemy = system.Spawn(enemyConfig, UnitTeam.Enemy, new Vector3(7.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            for (int tick = 0; tick < 10; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(ally.HuntTarget, Is.Null, "The enemy spawned beyond the radius is ignored.");

            enemy.TeleportTo(new Vector3(3.5f, 0f, 0.5f)); // пользователь перетащил врага ближе

            for (int tick = 0; tick < 40 && ally.FightTarget == null; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(ally.FightTarget, Is.EqualTo(enemy),
                "The dragged enemy entered the detection radius and the ally engaged it.");
        }

        [Test]
        public void UnitView_Sync_FollowsLogic_AndTeleportsOnDrag()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            CombatUnitConfig allyConfig = MakeConfig(50f, 5f, 1f, 3f);
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = new Vector3(3.5f, 0f, 0.5f);

            GameObject viewGo = new GameObject("AllyView");
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(ally);

                system.Tick(0.25f); // логика сдвинула юнита, вьюха ещё не синхронизировалась
                Vector3 logicPosition = ally.Position;

                view.Sync();

                Assert.That(viewGo.transform.position, Is.EqualTo(logicPosition),
                    "After a normal tick the view follows the unit's logical position.");
                Assert.That(ally.Position, Is.EqualTo(logicPosition),
                    "Normal movement must not be treated as a drag: the unit keeps walking.");

                viewGo.transform.position = new Vector3(5.5f, 0f, 0.5f); // пользователь перетащил юнита
                view.Sync();

                Assert.That(ally.Position, Is.EqualTo(new Vector3(5.5f, 0f, 0.5f)),
                    "An external transform change is a drag: the unit teleports to the new spot.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
            }
        }

        [Test]
        public void MoveAlongPath_StopsWhenSegmentHitsWall()
        {
            FakeWalkabilityGrid cells = new FakeWalkabilityGrid(8, 8);
            PathfindingGrid grid = new PathfindingGrid(cells);
            cells.SetWalkable(new Vector2Int(1, 0), false); // стены в клетках (1,0) и (2,0)
            cells.SetWalkable(new Vector2Int(2, 0), false);
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            CombatUnitConfig allyConfig = MakeConfig(50f, 5f, 1f, 3f);
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            // «протухший» маршрут, который насквозь пересекает стену
            ally.Path.Add(new Vector3(1.5f, 0f, 0.5f));
            ally.Path.Add(new Vector3(2.5f, 0f, 0.5f));
            ally.Path.Add(new Vector3(3.5f, 0f, 0.5f));

            ally.MoveAlongPath(0.25f);

            Assert.That(ally.Path, Is.Empty, "The stale segment crossing the wall is dropped for a re-path.");
            Assert.That(ally.PathRequested, Is.False, "The path is invalidated so the action rebuilds it.");
            Assert.That(ally.Position, Is.EqualTo(new Vector3(0.5f, 0f, 0.5f)),
                "The unit does not walk through the wall.");
        }

        [Test]
        public void Tick_WhenNegativeDelta_Throws()
        {
            CombatSystem system = CreateSystem();

            Assert.Throws<ArgumentOutOfRangeException>(() => system.Tick(-1f));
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

        private CombatUnitConfig MakeConfig(float maxHealth, float damage, float attackInterval,
            float moveSpeed = 2f, float contactDistance = 1.25f, float detectionRadius = 6f)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHealth").floatValue = maxHealth;
            serialized.FindProperty("_damage").floatValue = damage;
            serialized.FindProperty("_attackInterval").floatValue = attackInterval;
            serialized.FindProperty("_moveSpeed").floatValue = moveSpeed;
            serialized.FindProperty("_contactDistance").floatValue = contactDistance;
            serialized.FindProperty("_detectionRadius").floatValue = detectionRadius;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _createdAssets.Add(config);
            return config;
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
