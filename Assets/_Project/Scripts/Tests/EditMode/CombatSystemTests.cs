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
        public void PushBy_DoesNotMarkTheUnitAsWalking()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            PointTarget point = new PointTarget(new Vector3(4f, 0f, 0f), 100f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            enemy.MovedThisTick = false;

            enemy.PushBy(new Vector3(0.1f, 0f, 0f));

            Assert.That(enemy.Position.x, Is.EqualTo(0.6f).Within(0.0001f));
            Assert.That(enemy.MovedThisTick, Is.False,
                "A separation push must not switch the unit to the Walk animation.");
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
                view.Bind(ally, allyConfig.ViewScale);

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
        public void UnitView_Bind_GivesTheUnitASphereBodyMatchingItsRadius()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig allyConfig = MakeConfig(50f, 5f, 1f, 3f);
            CombatUnit ally = system.Spawn(allyConfig, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = new GameObject("AllyView");
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(ally, allyConfig.ViewScale);

                SphereCollider body = viewGo.GetComponent<SphereCollider>();
                Assert.That(body, Is.Not.Null, "The unit gets a body.");
                Assert.That(body.isTrigger, Is.True, "Logic moves the unit: physics must not shove it around.");
                Assert.That(body.radius * viewGo.transform.localScale.x, Is.EqualTo(ally.Radius).Within(0.0001f),
                    "The body is exactly as big as the unit's pushing radius.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
            }
        }

        [Test]
        public void UnitView_Bind_ReplacesThePlaceholderBoxWithASphere()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            // так юнит и появляется в бою: на кубе-плейсхолдере с BoxCollider
            GameObject viewGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                viewGo.AddComponent<UnitView>().Bind(unit, config.ViewScale);

                Assert.That(viewGo.GetComponents<SphereCollider>(), Has.Length.EqualTo(1));
                Assert.That(viewGo.GetComponents<BoxCollider>(), Is.Empty,
                    "Angular corners would catch neighbours before the round bodies touch.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
            }
        }

        [Test]
        public void UnitView_AttachModel_PutsTheModelAtTheFootOffset_AndHidesThePrimitive()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            GameObject modelPrefab = new GameObject("ModelPrefab");
            modelPrefab.AddComponent<Animator>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(unit, config.ViewScale);
                view.AttachModel(modelPrefab);

                Transform model = viewGo.transform.Find("Model");
                Assert.That(model, Is.Not.Null, "The model is attached as a child named Model.");
                Assert.That(model.localPosition, Is.EqualTo(new Vector3(0f, -0.5f, 0f)),
                    "The prefab pivot is at the feet, so the model is lowered to the collider bottom.");
                Assert.That(viewGo.GetComponent<MeshRenderer>().enabled, Is.False,
                    "The primitive body is hidden, but its collider stays.");
                Assert.That(viewGo.GetComponent<SphereCollider>(), Is.Not.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(modelPrefab);
            }
        }

        [Test]
        public void UnitView_Sync_TurnsTheModelTowardsItsHeading()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 0.1f);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = new Vector3(4.5f, 0f, 0.5f); // станция на востоке

            GameObject viewGo = new GameObject("AllyView");
            GameObject modelPrefab = new GameObject("ModelPrefab");
            modelPrefab.AddComponent<Animator>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(ally, config.ViewScale);
                view.AttachModel(modelPrefab);
                ally.MovedThisTick = true; // юнит шагает в этот тик
                view.Sync();

                Transform model = viewGo.transform.Find("Model");
                Assert.That(Vector3.Dot(model.forward, Vector3.right), Is.GreaterThan(0.99f),
                    "The model turns towards the direction the unit is heading.");
                Assert.That(Vector3.Dot(viewGo.transform.forward, Vector3.forward), Is.EqualTo(1f).Within(0.001f),
                    "The view root never rotates: the health bar stays upright and the collider stays round.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(modelPrefab);
            }
        }

        [Test]
        public void UnitView_Sync_KeepsTheYaw_WhenTheUnitOnlyHasAHeading()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 0.1f);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = new Vector3(4.5f, 0f, 0.5f);
            ally.MovedThisTick = false;

            GameObject viewGo = new GameObject("AllyView");
            GameObject modelPrefab = new GameObject("ModelPrefab");
            modelPrefab.AddComponent<Animator>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(ally, config.ViewScale);
                view.AttachModel(modelPrefab);
                Transform model = viewGo.transform.Find("Model");
                model.localRotation = Quaternion.Euler(0f, 45f, 0f);

                view.Sync();

                Assert.That(model.localEulerAngles.y, Is.EqualTo(45f).Within(0.1f),
                    "An idle unit keeps its yaw instead of snapping to the station direction.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(modelPrefab);
            }
        }

        [Test]
        public void UnitView_Sync_TurnsTheModelTowardsTheFightTarget()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 0.1f);
            PointTarget point = new PointTarget(new Vector3(7f, 0f, 0.5f), 100f);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(1.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            ally.EnterFight(enemy);

            GameObject viewGo = new GameObject("AllyView");
            GameObject modelPrefab = new GameObject("ModelPrefab");
            modelPrefab.AddComponent<Animator>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(ally, config.ViewScale);
                view.AttachModel(modelPrefab);
                view.Sync();

                Transform model = viewGo.transform.Find("Model");
                Assert.That(Vector3.Dot(model.forward, Vector3.right), Is.GreaterThan(0.99f),
                    "While fighting, the model looks at the opponent instead of its station.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(modelPrefab);
            }
        }

        [Test]
        public void UnitView_BeginDeath_HidesTheHealthBar_AndHoldsTheBodyUntilThePoseEnds()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = new GameObject("AllyView");
            GameObject modelPrefab = new GameObject("ModelPrefab");
            modelPrefab.AddComponent<Animator>();
            GameObject barPrefabGo = new GameObject("HealthBarPrefab");
            barPrefabGo.AddComponent<MeshRenderer>();
            UnitHealthBarView barPrefab = barPrefabGo.AddComponent<UnitHealthBarView>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(unit, config.ViewScale, null, barPrefab);
                view.AttachModel(modelPrefab);
                Vector3 restingSpot = viewGo.transform.position;
                UnitHealthBarView bar = viewGo.GetComponentInChildren<UnitHealthBarView>(true);
                Assert.That(bar.gameObject.activeSelf, Is.True, "A living unit shows its bar.");

                view.BeginDeath();

                Assert.That(bar.gameObject.activeSelf, Is.False,
                    "The bar disappears at once; only the body plays the death pose.");
                Assert.That(view.IsDying, Is.True);

                unit.TeleportTo(new Vector3(5.5f, 0f, 0.5f)); // логика юнита уже не должна двигать тело
                view.Sync();

                Assert.That(viewGo.transform.position, Is.EqualTo(restingSpot),
                    "A dying view stops following the logic.");
                Assert.That(view.TickDeath(0.5f), Is.False, "The death pose is still playing.");
                Assert.That(view.TickDeath(0.8f), Is.True, "After the pose the view can be removed.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(modelPrefab);
                UnityEngine.Object.DestroyImmediate(barPrefabGo);
            }
        }

        [Test]
        public void UnitView_Bind_CreatesNoTextMesh_AndAddsTheHealthBar()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = new GameObject("AllyView");
            GameObject barPrefabGo = new GameObject("HealthBarPrefab");
            barPrefabGo.AddComponent<MeshRenderer>();
            UnitHealthBarView barPrefab = barPrefabGo.AddComponent<UnitHealthBarView>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(unit, config.ViewScale, null, barPrefab);

                Assert.That(viewGo.GetComponentsInChildren<TextMesh>(true), Is.Empty,
                    "Units show a bar, never text.");
                UnitHealthBarView bar = viewGo.GetComponentInChildren<UnitHealthBarView>(true);
                Assert.That(bar, Is.Not.Null, "The bar is instantiated under the view root.");
                Assert.That(bar.transform.localPosition, Is.EqualTo(new Vector3(0f, 0.715f, 0f)));
                Assert.That(bar.transform.localScale, Is.EqualTo(new Vector3(1.5f, 0.19f, 1f)));
                Assert.That(bar.transform.lossyScale.x, Is.EqualTo(1.5f * config.ViewScale).Within(1e-4f),
                    "The bar inherits the unit scale, so its world size stays proportional.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(barPrefabGo);
            }
        }

        [Test]
        public void UnitView_Bind_HealthBarWorldSizeScalesWithTheBindScale()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = new GameObject("AllyView");
            GameObject barPrefabGo = new GameObject("HealthBarPrefab");
            barPrefabGo.AddComponent<MeshRenderer>();
            UnitHealthBarView barPrefab = barPrefabGo.AddComponent<UnitHealthBarView>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(unit, 0.38f, null, barPrefab);
                UnitHealthBarView bar = viewGo.GetComponentInChildren<UnitHealthBarView>(true);
                Assert.That(bar.transform.lossyScale.x, Is.EqualTo(1.5f * 0.38f).Within(1e-4f));
                Assert.That(bar.transform.lossyScale.y, Is.EqualTo(0.19f * 0.38f).Within(1e-4f));

                view.Bind(unit, 1f, null, barPrefab);
                bar = viewGo.GetComponentInChildren<UnitHealthBarView>(true);
                Assert.That(bar.transform.lossyScale.x, Is.EqualTo(1.5f).Within(1e-4f),
                    "Rebinding at a different scale replaces the bar instead of stacking another one.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(barPrefabGo);
            }
        }

        [Test]
        public void UnitView_HealthChanged_UpdatesTheBarImmediately()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = new GameObject("AllyView");
            GameObject barPrefabGo = new GameObject("HealthBarPrefab");
            barPrefabGo.AddComponent<MeshRenderer>();
            UnitHealthBarView barPrefab = barPrefabGo.AddComponent<UnitHealthBarView>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(unit, config.ViewScale, null, barPrefab);

                unit.TakeDamage(10f);

                UnitHealthBarView bar = viewGo.GetComponentInChildren<UnitHealthBarView>(true);
                MaterialPropertyBlock block = new MaterialPropertyBlock();
                bar.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                Assert.That(block.GetFloat("_Fill"), Is.EqualTo(0.8f).Within(1e-4f),
                    "The event updates the bar in the same frame as the hit.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(barPrefabGo);
            }
        }

        [Test]
        public void UnitView_OnDestroy_UnsubscribesFromHealthChanged()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());

            GameObject viewGo = new GameObject("AllyView");
            GameObject barPrefabGo = new GameObject("HealthBarPrefab");
            barPrefabGo.AddComponent<MeshRenderer>();
            UnitHealthBarView barPrefab = barPrefabGo.AddComponent<UnitHealthBarView>();
            try
            {
                UnitView view = viewGo.AddComponent<UnitView>();
                view.Bind(unit, config.ViewScale, null, barPrefab);

                System.Reflection.FieldInfo field = typeof(CombatUnit).GetField(
                    "HealthChanged", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                Assert.That(field, Is.Not.Null);
                Assert.That(field.GetValue(unit), Is.Not.Null, "The view subscribes while it is alive.");

                // в EditMode Unity не вызывает OnDestroy у обычного MonoBehaviour — вызываем сами,
                // как StructureViewTests/GameBootstrapperTests
                typeof(UnitView).GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.NonPublic).Invoke(view, null);

                Assert.That(field.GetValue(unit), Is.Null,
                    "The view unsubscribes in OnDestroy, so a dead view is never called.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(viewGo);
                UnityEngine.Object.DestroyImmediate(barPrefabGo);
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
        public void Guard_AfterVictoryNearStation_WalksExactlyToStationPoint()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            Vector3 stationPoint = new Vector3(3.5f, 0f, 0.5f);

            // союзник в клетке рядом со станцией: бой закончится внутри радиуса боя (1.25), но не на самой станции
            CombatUnit ally = system.Spawn(MakeConfig(50f, 10f, 1f), UnitTeam.Ally, new Vector3(2.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = stationPoint;
            CombatUnit enemy = system.Spawn(MakeConfig(10f, 5f, 1f), UnitTeam.Enemy, stationPoint, grid,
                MakeAsset<AttackPointActionSO>(), new PointTarget(new Vector3(7.5f, 0f, 7.5f), 100f));

            system.Tick(1f); // союзник бьёт первым и побеждает с одного удара

            Assert.That(enemy.IsDead, Is.True);
            Assert.That(ally.FightTarget, Is.Null);
            Assert.That(Vector3.Distance(ally.Position, stationPoint), Is.EqualTo(1f).Within(0.001f),
                "The fight left the ally inside contact distance of the station.");

            for (int tick = 0; tick < 10; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(ally.Position, Is.EqualTo(stationPoint),
                "The ally walks exactly to its station point instead of staying nearby.");
        }

        [Test]
        public void Guard_OffCenterInStationCell_WalksToExactStationPoint()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            Vector3 stationPoint = new Vector3(3.5f, 0f, 0.5f);

            // юнит в клетке станции, но не в её центре: маршрут по клеткам пуст, а до точки ещё идти
            CombatUnit ally = system.Spawn(MakeConfig(50f, 5f, 1f), UnitTeam.Ally, new Vector3(3.2f, 0f, 0.7f), grid,
                MakeAsset<GuardStationActionSO>());
            ally.StationPoint = stationPoint;

            system.Tick(0.25f);

            Assert.That(ally.Position, Is.EqualTo(stationPoint),
                "Inside the station cell the ally takes the direct step to the exact point.");
        }

        [Test]
        public void RequestPath_ToCellCenter_AddsNoRedundantStep()
        {
            CombatUnit unit = SpawnPathfinderUnit(out PathfindingGrid grid);

            Assert.That(unit.RequestPath(new Vector3(2.5f, 0f, 0.5f)), Is.True);

            Assert.That(unit.Path, Is.EqualTo(new[]
            {
                new Vector3(1.5f, 0f, 0.5f),
                new Vector3(2.5f, 0f, 0.5f),
            }));
            Assert.That(grid.IsWalkable(grid.WorldToCell(unit.Path[1])), Is.True);
        }

        [Test]
        public void RequestPath_ToSlotInsideTargetCell_EndsAtTheSlot()
        {
            CombatUnit unit = SpawnPathfinderUnit(out _);
            Vector3 slot = new Vector3(2.78f, 0f, 0.78f);

            Assert.That(unit.RequestPath(slot), Is.True);

            Assert.That(unit.Path, Has.Count.EqualTo(3));
            Assert.That(unit.Path[2], Is.EqualTo(slot), "The last step leads from the cell center to the slot itself.");
        }

        [Test]
        public void RequestPath_WithoutExactArrival_EndsAtCellCenter()
        {
            CombatUnit unit = SpawnPathfinderUnit(out _);

            Assert.That(unit.RequestPath(new Vector3(2.78f, 0f, 0.78f), arriveExactly: false), Is.True);

            Assert.That(unit.Path[unit.Path.Count - 1], Is.EqualTo(new Vector3(2.5f, 0f, 0.5f)));
        }

        [Test]
        public void RequestPathToAdjacent_WithFormationOffset_EndsAtSlotNearGoal()
        {
            FakeWalkabilityGrid cells = new FakeWalkabilityGrid(8, 8);
            cells.SetWalkable(new Vector2Int(2, 0), false); // цель стоит на занятой клетке (здание)
            CombatUnit enemy = SpawnPathfinderUnit(out PathfindingGrid grid, cells);
            enemy.FormationOffset = new Vector3(0.2f, 0f, 0.2f);

            Assert.That(enemy.RequestPathToAdjacent(new Vector3(2.5f, 0f, 0.5f)), Is.True);

            Assert.That(enemy.Path[enemy.Path.Count - 1], Is.EqualTo(new Vector3(1.7f, 0f, 0.7f)),
                "The unit takes its own slot inside the cell next to the goal — the one nearest to it.");
            Assert.That(grid.IsWalkable(grid.WorldToCell(enemy.Path[enemy.Path.Count - 1])), Is.True);
        }

        [Test]
        public void RequestPathToAdjacent_WithoutFormationOffset_EndsAtCellCenterNextToGoal()
        {
            FakeWalkabilityGrid cells = new FakeWalkabilityGrid(8, 8);
            cells.SetWalkable(new Vector2Int(2, 0), false);
            CombatUnit enemy = SpawnPathfinderUnit(out _, cells);

            Assert.That(enemy.RequestPathToAdjacent(new Vector3(2.5f, 0f, 0.5f)), Is.True);

            Assert.That(enemy.Path, Has.Count.EqualTo(1));
            Assert.That(enemy.Path[0], Is.EqualTo(new Vector3(1.5f, 0f, 0.5f)),
                "The cell between the unit and the goal is the one nearest to the unit.");
        }

        [Test]
        public void EnemyAction_BuildingTarget_AttacksFromItsOwnSide()
        {
            FakeWalkabilityGrid cells = new FakeWalkabilityGrid(7, 7);
            for (int x = 2; x <= 4; x++)
            {
                for (int z = 2; z <= 4; z++)
                {
                    cells.SetWalkable(new Vector2Int(x, z), false); // здание 3×3 — точка внутри него
                }
            }
            PathfindingGrid grid = new PathfindingGrid(cells);
            CombatSystem system = CreateSystem();
            PointTarget point = new PointTarget(new Vector3(3.5f, 0f, 3.5f), 100f);
            CombatUnit enemy = system.Spawn(MakeConfig(50f, 10f, 1f), UnitTeam.Enemy, new Vector3(0.5f, 0f, 3.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);

            system.Tick(0.5f); // доходит до клетки у западной стены здания
            system.Tick(0.5f); // первый удар

            Assert.That(point.Health, Is.EqualTo(90f), "The enemy hits the point once the first interval elapses.");
            Assert.That(enemy.Position, Is.EqualTo(new Vector3(1.5f, 0f, 3.5f)),
                "The enemy attacks from its own side of the building instead of walking around to the far one.");
        }

        [Test]
        public void Enemy_AfterWinningFight_ContinuesToThePointAndDestroysIt()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            PointTarget point = new PointTarget(new Vector3(5.5f, 0f, 0.5f), 20f);
            CombatUnit enemy = system.Spawn(MakeConfig(50f, 10f, 1f), UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            system.Spawn(MakeConfig(10f, 5f, 1f), UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid,
                MakeAsset<AttackNearestEnemyActionSO>()); // союзник слабее: бой враг выигрывает

            for (int tick = 0; tick < 20 && !point.IsDestroyed; tick++)
            {
                system.Tick(0.5f);
            }

            Assert.That(point.IsDestroyed, Is.True,
                "The enemy has no station to return to: after the fight it goes straight on to the point.");
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(enemy.Position, Is.EqualTo(new Vector3(5.5f, 0f, 0.5f)), "The enemy finished at the point itself.");
        }

        // ---------- Ворота на маршруте врага ----------

        private const float GateHealth = 30f; // три удара врага по 10

        // Сетка 10×10 со стеной-колонкой x = 4 и воротами в клетке (4,4) — прямо по курсу врага.
        // Враг (урон 10, удар раз в секунду, скорость 2, радиус атаки 2 по умолчанию) стоит в клетке (0,4)
        // западнее стены, главная точка (100 HP) — в клетке (8,4) восточнее.
        // withFarGate — вторые ворота в клетке (4,0), в дальнем конце стены.
        private CombatUnit SpawnEnemyBehindGate(out PathfindingGrid grid, out PointTarget point, out Gate gate,
            out Gate farGate, bool withFarGate = false)
        {
            var cells = new FakeWalkabilityGrid(10, 10);
            grid = new PathfindingGrid(cells);
            BlockColumn(cells, x: 4, zFrom: 0, zTo: 9);
            gate = new Gate(cells, new RectInt(4, 4, 1, 1), GateHealth);
            grid.RegisterGate(gate);
            farGate = withFarGate ? new Gate(cells, new RectInt(4, 0, 1, 1), GateHealth) : null;
            if (farGate != null)
            {
                grid.RegisterGate(farGate);
            }

            CombatSystem system = CreateSystem();
            point = new PointTarget(new Vector3(8.5f, 0f, 4.5f), 100f);
            return system.Spawn(MakeConfig(50f, 10f, 1f), UnitTeam.Enemy, new Vector3(0.5f, 0f, 4.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
        }

        [Test]
        public void Enemy_BehindIntactGate_StopsInAttackRadius_BreaksIt_ThenDestroysThePoint()
        {
            CombatUnit enemy = SpawnEnemyBehindGate(out _, out PointTarget point, out Gate gate, out _);
            float healthBeforeTick = gate.Health;
            float furthestXWhileGateIntact = float.MinValue;

            for (int tick = 0; tick < 60 && !point.IsDestroyed; tick++)
            {
                enemy.Tick(0.5f);

                if (gate.IsBreached)
                {
                    break;
                }

                Assert.That(point.Health, Is.EqualTo(100f), "The enemy does not reach the point through an intact gate.");
                Assert.That(enemy.Position.x, Is.LessThan(gate.Min.x), "The enemy never steps into an intact gate.");
                if (gate.Health < healthBeforeTick)
                {
                    Assert.That(gate.DistanceTo(enemy.Position), Is.LessThanOrEqualTo(enemy.AttackRadius),
                        "The enemy hits the gate only from inside its attack radius.");
                }

                furthestXWhileGateIntact = Mathf.Max(furthestXWhileGateIntact, enemy.Position.x);
                healthBeforeTick = gate.Health;
            }

            Assert.That(gate.IsBreached, Is.True, "The gate on the route is broken.");
            Assert.That(furthestXWhileGateIntact, Is.EqualTo(2.5f).Within(0.001f),
                "The army stops where its attack radius reaches the gate, instead of walking right up to it.");

            for (int tick = 0; tick < 40 && !point.IsDestroyed; tick++)
            {
                enemy.Tick(0.5f);
            }

            Assert.That(point.IsDestroyed, Is.True, "Once the gate is down the enemy goes on to the main point.");
        }

        [Test]
        public void Enemy_DraggedIntoIntactGate_BreaksItInsteadOfSlippingThrough()
        {
            CombatUnit enemy = SpawnEnemyBehindGate(out _, out PointTarget point, out Gate gate, out _);
            enemy.TeleportTo(new Vector3(4.5f, 0f, 4.5f)); // юнита перенесли внутрь целых ворот

            for (int tick = 0; tick < 10 && !gate.IsBreached; tick++)
            {
                enemy.Tick(0.5f);
            }

            Assert.That(gate.IsBreached, Is.True);
            Assert.That(point.Health, Is.EqualTo(100f), "The enemy did not slip through to the point.");
            Assert.That(enemy.Position, Is.EqualTo(new Vector3(4.5f, 0f, 4.5f)), "The enemy stayed where it was put and hit the gate around it.");
        }

        [Test]
        public void Enemy_AfterAnotherGateBreaks_ReplansToTheBrokenGate()
        {
            CombatUnit enemy = SpawnEnemyBehindGate(out PathfindingGrid grid, out _, out Gate straight, out Gate farGate, withFarGate: true);
            enemy.Tick(0.5f);
            Assert.That(enemy.GateTarget, Is.SameAs(straight), "Both gates are intact: the nearer one on the route is broken first.");

            farGate.TakeDamage(farGate.MaxHealth); // чужая армия сломала дальние ворота
            enemy.InvalidatePath(); // CombatBootstrapper перестраивает маршруты врагов, когда ворота падают
            Assert.That(enemy.GateTarget, Is.Null);

            enemy.Tick(0f);

            Assert.That(enemy.GateTarget, Is.Null, "The new route leads through the broken gate: nothing is left to break.");
            Assert.That(PathPassesThrough(grid, enemy.Path, new Vector2Int(4, 0)), Is.True,
                "The broken gate is cheaper than breaking the intact one right in front.");
        }

        [Test]
        public void Ally_CrossesIntactGateAsIfItWereOpen()
        {
            CombatUnit enemy = SpawnEnemyBehindGate(out PathfindingGrid grid, out _, out Gate gate, out _);
            CombatUnit ally = enemy.System.Spawn(MakeConfig(50f, 5f, 1f), UnitTeam.Ally, new Vector3(0.5f, 0f, 4.5f), grid,
                MakeAsset<GuardStationActionSO>());

            Assert.That(ally.RequestPath(new Vector3(8.5f, 0f, 4.5f)), Is.True);
            Assert.That(ally.GateTarget, Is.Null, "Gates are no business of allies.");

            for (int tick = 0; tick < 8; tick++)
            {
                ally.MoveAlongPath(0.5f);
            }

            Assert.That(ally.Position, Is.EqualTo(new Vector3(8.5f, 0f, 4.5f)), "The ally walks through the intact gate.");
            Assert.That(gate.Health, Is.EqualTo(GateHealth), "An ally never damages a gate.");
        }

        private static bool PathPassesThrough(PathfindingGrid grid, List<Vector3> path, Vector2Int cell)
        {
            foreach (Vector3 waypoint in path)
            {
                if (grid.WorldToCell(waypoint) == cell)
                {
                    return true;
                }
            }

            return false;
        }

        [Test]
        public void PointTarget_DestroyedByTheKillingHit_RaisesDestroyedOnce()
        {
            PointTarget point = new PointTarget(Vector3.zero, 30f);
            int raised = 0;
            Action onDestroyed = () => raised++;
            point.Destroyed += onDestroyed;

            Assert.That(point.TakeDamage(10f), Is.True);
            Assert.That(raised, Is.Zero, "A damaged point is not a destroyed one.");
            Assert.That(point.TakeDamage(20f), Is.True);
            Assert.That(point.TakeDamage(5f), Is.False, "A destroyed point takes no further damage.");

            point.Destroyed -= onDestroyed;

            Assert.That(raised, Is.EqualTo(1), "Destroyed fires exactly once — on the hit that brought the health to zero.");
        }

        [Test]
        public void Tick_WhenNegativeDelta_Throws()
        {
            CombatSystem system = CreateSystem();

            Assert.Throws<ArgumentOutOfRangeException>(() => system.Tick(-1f));
        }

        // ---------- Все дерутся: присоединиться можно к любому бою ----------

        private const float StationArrivalSqr = 0.0001f;

        // Враг, который никуда не идёт: его цель лежит за пределами карты, путь до неё не строится.
        private CombatUnit SpawnStandingEnemy(CombatSystem system, PathfindingGrid grid, Vector3 position,
            CombatUnitConfig config)
        {
            return system.Spawn(config, UnitTeam.Enemy, position, grid,
                MakeAsset<AttackPointActionSO>(), new PointTarget(new Vector3(20f, 0f, 20f), 100f));
        }

        // Охранник: его пост (станция) — точка появления, если не задано другое.
        private CombatUnit SpawnGuard(CombatSystem system, PathfindingGrid grid, Vector3 position, CombatUnitConfig config,
            Vector3? station = null)
        {
            CombatUnit guard = system.Spawn(config, UnitTeam.Ally, position, grid, MakeAsset<GuardStationActionSO>());
            guard.StationPoint = station ?? position;
            return guard;
        }

        [Test]
        public void Fight_ThreeAgainstOne_EveryoneAttacks_AndOnlyOneTakesHitsBack()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit first = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit second = SpawnGuard(system, grid, new Vector3(3.5f, 0f, 2.5f), config);
            CombatUnit third = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 2.5f), config);

            system.Tick(1f);

            Assert.That(first.FightTarget, Is.EqualTo(enemy));
            Assert.That(second.FightTarget, Is.EqualTo(enemy), "Nobody waits beside a fight it can join.");
            Assert.That(third.FightTarget, Is.EqualTo(enemy));
            Assert.That(enemy.Health, Is.EqualTo(70f), "Three attackers land three hits per interval.");
            Assert.That(first.Health + second.Health + third.Health, Is.EqualTo(290f),
                "The outnumbered enemy hits back at exactly one of its attackers.");

            for (int tick = 0; tick < 5; tick++)
            {
                system.Tick(1f);
            }

            Assert.That(enemy.IsDead, Is.True, "Superior numbers win: the enemy falls to focused attacks.");
            Assert.That(system.Units, Is.EqualTo(new[] { first, second, third }), "Nobody on the winning side is lost.");
        }

        [Test]
        public void Fight_FreeEnemyBesideFightingAlly_JoinsInsteadOfWalkingPast()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit duelist = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit ally = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit passerBy = SpawnStandingEnemy(system, grid, new Vector3(2.5f, 0f, 2.5f), config);

            system.Tick(1f);

            Assert.That(duelist.FightTarget, Is.EqualTo(ally));
            Assert.That(ally.FightTarget, Is.EqualTo(duelist), "The busy ally keeps its own opponent.");
            Assert.That(passerBy.FightTarget, Is.EqualTo(ally),
                "An enemy standing within reach of a fighting ally attacks it instead of ignoring it.");
            Assert.That(passerBy.Position, Is.EqualTo(new Vector3(2.5f, 0f, 2.5f)),
                "It does not walk on while an enemy is within reach.");
            Assert.That(ally.Health, Is.EqualTo(80f), "The ally takes hits from both enemies.");
            Assert.That(passerBy.Health, Is.EqualTo(100f), "An ally already fighting does not switch to the newcomer.");
        }

        [TestCase(2.0f, true)]
        [TestCase(2.1f, false)]
        public void Fight_StartsExactlyAtAttackRadius(float gap, bool fightStarts)
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(0.5f + gap, 0f, 0.5f), config);
            CombatUnit ally = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.5f), config);

            system.Tick(0f);

            Assert.That(ally.FightTarget == enemy, Is.EqualTo(fightStarts), "The attack radius is the distance a unit fights from.");
            Assert.That(enemy.FightTarget == ally, Is.EqualTo(fightStarts));
            if (!fightStarts)
            {
                Assert.That(ally.HuntTarget, Is.EqualTo(enemy), "Out of reach the guard walks up to the enemy instead.");
            }
        }

        [Test]
        public void Fight_WithinReachButWallBetween_DoNotFight_UntilTheWallIsGone()
        {
            var cells = new FakeWalkabilityGrid(8, 8);
            PathfindingGrid grid = new PathfindingGrid(cells);
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            cells.SetWalkable(new Vector2Int(2, 3), false); // стена ровно между бойцами, в двух клетках друг от друга
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit ally = SpawnGuard(system, grid, new Vector3(1.5f, 0f, 3.5f), config);

            system.Tick(0f);

            Assert.That(ally.FightTarget, Is.Null, "Units do not hit each other through a wall.");
            Assert.That(enemy.FightTarget, Is.Null);

            cells.SetWalkable(new Vector2Int(2, 3), true); // стену сломали

            system.Tick(0f);

            Assert.That(ally.FightTarget, Is.EqualTo(enemy), "Once nothing separates them, the fight starts.");
        }

        [Test]
        public void Fight_FreeUnit_TakesFreeEnemy_EvenWhenAnEngagedOneIsCloser()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnitConfig enemyConfig = MakeConfig(100f, 10f, 1f, attackRadius: 0.5f); // враги не достают союзников: цель выбирают только союзники
            CombatUnit first = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit second = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 4.3f), config);
            CombatUnit engagedEnemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.7f), enemyConfig);
            CombatUnit freeEnemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 5.5f), enemyConfig);

            system.Tick(0f);

            Assert.That(first.FightTarget, Is.EqualTo(engagedEnemy));
            Assert.That(second.FightTarget, Is.EqualTo(freeEnemy),
                "Every enemy gets an attacker first; a fight already under way is reinforced only when no free enemy is left.");
        }

        [Test]
        public void Fight_UnitWalkingToItsOwnTarget_DoesNotStopToReinforceAnotherFight()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit mate = SpawnGuard(system, grid, new Vector3(2.0f, 0f, 2.5f), config);
            CombatUnit guard = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 3.5f), config);
            CombatUnit nearbyEnemy = SpawnStandingEnemy(system, grid, new Vector3(2.0f, 0f, 3.5f), config);
            CombatUnit ownTarget = SpawnStandingEnemy(system, grid, new Vector3(5.5f, 0f, 3.5f), config);
            guard.HuntTarget = ownTarget; // каждый уже выбрал себе врага — так делает действие охраны
            mate.HuntTarget = nearbyEnemy;

            system.Tick(0f);

            Assert.That(mate.FightTarget, Is.EqualTo(nearbyEnemy), "Precondition: the mate fights the enemy beside the guard.");
            Assert.That(guard.FightTarget, Is.Null,
                "A fight within reach is not an excuse to drop your own enemy: the guard keeps walking to it.");
            Assert.That(guard.HuntTarget, Is.EqualTo(ownTarget));

            for (int tick = 0; tick < 10 && guard.FightTarget == null; tick++)
            {
                system.Tick(0.5f);
            }

            Assert.That(guard.FightTarget, Is.EqualTo(ownTarget), "The guard fights the enemy it was walking to.");
            Assert.That(nearbyEnemy.FightTarget, Is.EqualTo(mate), "The mate's own opponent never changed.");
        }

        [Test]
        public void Fight_AlliesPiledOnOneEnemy_OneOfThemTakesTheEnemyNobodyAttacks()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit first = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit second = SpawnGuard(system, grid, new Vector3(3.5f, 0f, 2.5f), config);
            CombatUnit third = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 2.5f), config);
            CombatUnit newcomer = SpawnStandingEnemy(system, grid, new Vector3(6.5f, 0f, 6.5f), config);
            system.Tick(1f);
            Assert.That(first.FightTarget == enemy && second.FightTarget == enemy && third.FightTarget == enemy,
                Is.True, "Precondition: all three allies hit the only enemy within reach.");

            newcomer.TeleportTo(new Vector3(3.5f, 0f, 4.5f)); // в бой вошёл ещё один враг

            system.Tick(1f);

            Assert.That(first.FightTarget, Is.EqualTo(enemy), "The ally the enemy itself is fighting keeps its duel.");
            Assert.That(second.FightTarget, Is.EqualTo(newcomer),
                "One of the allies that merely joined the pile takes the enemy nobody attacks.");
            Assert.That(third.FightTarget, Is.EqualTo(enemy), "The shared enemy is not abandoned.");
            Assert.That(newcomer.FightTarget, Is.EqualTo(second), "The newcomer fights back against its new opponent.");
        }

        [Test]
        public void Fight_EnemyHuntedByAUnitAlreadyFighting_IsFreeForOthers()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit busyHunter = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit joiner = SpawnGuard(system, grid, new Vector3(3.5f, 0f, 4.4f), config);
            CombatUnit huntedEnemy = SpawnStandingEnemy(system, grid, new Vector3(6.5f, 0f, 6.5f), config);
            system.Tick(0f);
            Assert.That(busyHunter.FightTarget, Is.EqualTo(enemy), "Precondition: the first ally fights the enemy.");
            Assert.That(joiner.FightTarget, Is.EqualTo(enemy), "Precondition: the second ally joined that fight.");

            busyHunter.HuntTarget = huntedEnemy; // его цель охоты — другой враг, но сам он втянулся в бой
            huntedEnemy.TeleportTo(new Vector3(2.5f, 0f, 4.5f));

            system.Tick(0f);

            Assert.That(joiner.FightTarget, Is.EqualTo(huntedEnemy),
                "An enemy that a busy unit merely has as its hunt target is not taken: the free ally goes to it.");
            Assert.That(huntedEnemy.FightTarget, Is.EqualTo(joiner), "It fights back.");
            Assert.That(busyHunter.FightTarget, Is.EqualTo(enemy), "The ally in a mutual duel keeps its opponent.");
        }

        [Test]
        public void Fight_EnemiesPiledOnOneAlly_RedistributeWhenAnotherAllyArrives()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit ally = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit first = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit second = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 2.5f), config);
            CombatUnit third = SpawnStandingEnemy(system, grid, new Vector3(2.5f, 0f, 2.5f), config);
            CombatUnit reinforcement = SpawnGuard(system, grid, new Vector3(6.5f, 0f, 6.5f), config);
            system.Tick(1f);
            Assert.That(first.FightTarget == ally && second.FightTarget == ally && third.FightTarget == ally,
                Is.True, "Precondition: the only ally within reach takes all three enemies.");

            reinforcement.TeleportTo(new Vector3(3.5f, 0f, 4.5f)); // подоспел второй союзник

            system.Tick(1f);

            Assert.That(first.FightTarget, Is.EqualTo(ally), "The enemy the ally itself is fighting keeps its duel.");
            Assert.That(second.FightTarget, Is.EqualTo(reinforcement),
                "One of the enemies that merely joined the pile turns to the ally nobody is fighting.");
            Assert.That(third.FightTarget, Is.EqualTo(ally));
            Assert.That(reinforcement.FightTarget, Is.EqualTo(second), "The reinforcement fights back.");
        }

        [Test]
        public void Fight_UnitFreedFromItsTarget_CounterAttacksTheEnemyStillHittingIt()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnitConfig victimConfig = MakeConfig(10f, 10f, 1f); // падает с одного удара
            CombatUnitConfig bystanderConfig = MakeConfig(100f, 10f, 1f, attackRadius: 0.7f, detectionRadius: 0.5f);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit victim = SpawnGuard(system, grid, new Vector3(3.0f, 0f, 3.5f), victimConfig);
            CombatUnit striker = SpawnGuard(system, grid, new Vector3(4.5f, 0f, 3.5f), config);
            CombatUnit bystander = SpawnGuard(system, grid, new Vector3(3.5f, 0f, 2.7f), bystanderConfig);

            system.Tick(1f); // враг убивает свою первую цель; второй союзник его уже бьёт

            Assert.That(victim.IsDead, Is.True, "Precondition: the enemy's first target fell.");
            Assert.That(striker.FightTarget, Is.EqualTo(enemy), "Precondition: the second ally joined the fight.");

            system.Tick(1f);

            Assert.That(enemy.FightTarget, Is.EqualTo(striker),
                "Freed from its first target, the enemy turns on the one still hitting it, not on the bystander.");
            Assert.That(striker.Health, Is.EqualTo(90f));
            Assert.That(bystander.Health, Is.EqualTo(100f));
            Assert.That(enemy.Health, Is.EqualTo(80f));
        }

        [Test]
        public void Fight_TargetTeleportedAway_EveryoneFightingItLetsGo()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 3.5f), config);
            CombatUnit first = SpawnGuard(system, grid, new Vector3(2.5f, 0f, 3.5f), config);
            CombatUnit second = SpawnGuard(system, grid, new Vector3(3.5f, 0f, 2.5f), config);
            system.Tick(1f);
            Assert.That(first.FightTarget, Is.EqualTo(enemy), "Precondition: both allies fight the enemy.");
            Assert.That(second.FightTarget, Is.EqualTo(enemy));

            enemy.TeleportTo(new Vector3(7.5f, 0f, 7.5f)); // пользователь перенёс врага прочь от обоих

            system.Tick(1f);

            Assert.That(first.FightTarget, Is.Null, "The enemy was dragged out of reach: the fight is over for its target.");
            Assert.That(second.FightTarget, Is.Null, "…and for everyone else who was hitting it.");
            Assert.That(enemy.Health, Is.EqualTo(80f), "Nobody keeps hitting a target that was dragged away.");
        }

        // ---------- Охрана держит зону своей станции ----------

        [Test]
        public void Guard_HuntsByTheStationZone_NotByWhereItStands()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit guard = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.5f), config);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(6.5f, 0f, 4.0f), config);
            guard.TeleportTo(new Vector3(6.5f, 0f, 6.5f)); // юнита унесло на другой край карты: враг в 2,5 клетки от него
            float sqrDistanceBefore = CombatUnit.SqrDistanceXZ(guard.Position, guard.StationPoint);

            guard.Tick(0.1f);

            Assert.That(guard.HuntTarget, Is.Null,
                "An enemy beside the guard but outside the station zone is not hunted: the guard does not drift across the map.");
            Assert.That(CombatUnit.SqrDistanceXZ(guard.Position, guard.StationPoint), Is.LessThan(sqrDistanceBefore),
                "With no enemy in its zone the guard walks back to its station.");

            enemy.TeleportTo(new Vector3(2.5f, 0f, 0.5f)); // враг у станции — в 5,7 клетки от охранника

            guard.Tick(0.1f);

            Assert.That(guard.HuntTarget, Is.EqualTo(enemy),
                "An enemy inside the station zone is hunted from wherever the guard happens to stand.");
        }

        [Test]
        public void Guard_ReleasesTargetThatLeftTheStationZone()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit guard = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.5f), config);
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 0.5f), config);
            system.Tick(0f);
            Assert.That(guard.HuntTarget, Is.EqualTo(enemy), "Precondition: the enemy inside the zone is hunted.");

            enemy.TeleportTo(new Vector3(7.5f, 0f, 0.5f)); // вышел из зоны охраны: 7 клеток от станции

            system.Tick(0f);

            Assert.That(guard.HuntTarget, Is.Null, "A target that left the zone is let go.");
        }

        [Test]
        public void Guard_AfterVictory_ReturnsToStation_InsteadOfChasingTheNextEnemy()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig guardConfig = MakeConfig(50f, 10f, 1f);
            CombatUnitConfig enemyConfig = MakeConfig(10f, 5f, 1f);
            CombatUnit guard = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.5f), guardConfig);
            CombatUnit weakEnemy = SpawnStandingEnemy(system, grid, new Vector3(4.5f, 0f, 0.5f), enemyConfig);
            CombatUnit nextEnemy = SpawnStandingEnemy(system, grid, new Vector3(6.5f, 0f, 1.5f), enemyConfig);

            for (int tick = 0; tick < 60 && !weakEnemy.IsDead; tick++)
            {
                system.Tick(0.25f);
                Assert.That(nextEnemy.Health, Is.EqualTo(10f), "The enemy outside the station zone is left alone.");
            }

            Assert.That(weakEnemy.IsDead, Is.True, "The enemy inside the zone is engaged and killed.");
            Assert.That(guard.Health, Is.EqualTo(50f), "The guard strikes first, and the enemy falls to that one hit.");

            for (int tick = 0; tick < 100
                && CombatUnit.SqrDistanceXZ(guard.Position, guard.StationPoint) > StationArrivalSqr; tick++)
            {
                system.Tick(0.25f);
            }

            Assert.That(CombatUnit.SqrDistanceXZ(guard.Position, guard.StationPoint), Is.LessThan(StationArrivalSqr),
                "After the victory the guard goes back to its post instead of chaining onto the next enemy.");
            Assert.That(guard.HuntTarget, Is.Null);
            Assert.That(nextEnemy.Health, Is.EqualTo(10f));
        }

        [Test]
        public void Guards_ShareOutUnclaimedEnemies()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            Vector3 station = new Vector3(0.5f, 0f, 0.5f);
            CombatUnit first = SpawnGuard(system, grid, station, config);
            CombatUnit second = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.9f), config, station);
            CombatUnit claimedEnemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 0.5f), config);
            CombatUnit freeEnemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 2.3f), config);

            system.Tick(0f);

            Assert.That(first.HuntTarget, Is.EqualTo(claimedEnemy), "The first guard takes the enemy nearest to it.");
            Assert.That(second.HuntTarget, Is.EqualTo(freeEnemy),
                "The second guard takes the enemy nobody has claimed, although the claimed one is closer to it.");
        }

        [Test]
        public void Guards_ThatSharedOneEnemy_TakeDifferentOnesWhenAnotherArrives()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            Vector3 station = new Vector3(0.5f, 0f, 0.5f);
            CombatUnit first = SpawnGuard(system, grid, station, config);
            CombatUnit second = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.9f), config, station);
            CombatUnit firstEnemy = SpawnStandingEnemy(system, grid, new Vector3(3.5f, 0f, 0.5f), config);
            CombatUnit lateEnemy = SpawnStandingEnemy(system, grid, new Vector3(7.5f, 0f, 1.5f), config); // вне зоны
            system.Tick(0f);
            Assert.That(first.HuntTarget, Is.EqualTo(firstEnemy), "Precondition: with one enemy in the zone both guards take it.");
            Assert.That(second.HuntTarget, Is.EqualTo(firstEnemy));

            lateEnemy.TeleportTo(new Vector3(3.5f, 0f, 1.5f)); // в зону вошёл второй враг

            system.Tick(0f);

            Assert.That(first.HuntTarget, Is.EqualTo(lateEnemy), "A guard whose enemy is already taken by a mate takes the newcomer.");
            Assert.That(second.HuntTarget, Is.EqualTo(firstEnemy), "The other guard keeps its enemy.");
        }

        [Test]
        public void Guard_FarFromItsStation_StillFightsEnemyWithinReach()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit guard = SpawnGuard(system, grid, new Vector3(6.5f, 0f, 6.5f), config,
                station: new Vector3(0.5f, 0f, 0.5f));
            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(6.5f, 0f, 5.5f), config);

            system.Tick(1f);

            Assert.That(guard.FightTarget, Is.EqualTo(enemy),
                "The zone only decides whom to hunt: an enemy within reach is fought wherever the guard is.");
            Assert.That(enemy.Health, Is.EqualTo(90f));
        }

        // ---------- Погоня ----------

        [Test]
        public void Pursue_UnreachableTarget_RetriesThePathNotEveryTick()
        {
            var cells = new FakeWalkabilityGrid(8, 8);
            PathfindingGrid grid = new PathfindingGrid(cells);
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(100f, 10f, 1f);
            CombatUnit guard = SpawnGuard(system, grid, new Vector3(0.5f, 0f, 0.5f), config);
            foreach (Vector2Int step in new[] { new Vector2Int(-1, 0), new Vector2Int(1, 0), new Vector2Int(0, 1) })
            {
                cells.SetWalkable(new Vector2Int(4, 0) + step, false); // враг на островке: до него не дойти
            }

            CombatUnit enemy = SpawnStandingEnemy(system, grid, new Vector3(4.5f, 0f, 0.5f), config);

            system.Tick(0.1f);
            Assert.That(guard.HuntTarget, Is.EqualTo(enemy), "An unreachable enemy inside the zone is still hunted.");
            Assert.That(cells.WalkableQueries, Is.GreaterThan(0), "Precondition: the first path search did run.");

            for (int tick = 0; tick < 4; tick++) // 0,4 с — меньше паузы перед повтором
            {
                cells.WalkableQueries = 0;
                system.Tick(0.1f);
                Assert.That(cells.WalkableQueries, Is.Zero, "No path search while the retry pause lasts.");
            }

            cells.WalkableQueries = 0;
            system.Tick(0.1f); // с прошлого поиска прошло 0,5 с
            Assert.That(cells.WalkableQueries, Is.GreaterThan(0), "The search repeats once the pause is over.");
        }

        private CombatSystem CreateSystem()
        {
            return new CombatSystem(MakeAsset<UnitDiedEvent>());
        }

        // ---------- Масштаб от размера клетки ----------

        [Test]
        public void Radius_ScalesWithCellSize()
        {
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, viewScale: 0.4f);
            CombatUnit oneCell = SpawnGuard(
                system, new PathfindingGrid(new FakeWalkabilityGrid(8, 8)), new Vector3(0.5f, 0f, 0.5f), config);
            CombatUnit twoCells = SpawnGuard(
                system, new PathfindingGrid(new FakeWalkabilityGrid(8, 8, 2f)), new Vector3(0.5f, 0f, 0.5f), config);

            Assert.That(oneCell.Radius, Is.EqualTo(0.2f).Within(1e-5f), "A cell of 1 keeps the unit at its configured size.");
            Assert.That(twoCells.Radius, Is.EqualTo(0.4f).Within(1e-5f), "The body doubles with the cell.");
        }

        [Test]
        public void AttackRadius_And_DetectionRadius_ScaleWithCellSize()
        {
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, attackRadius: 1.5f, detectionRadius: 3f);
            CombatUnit oneCell = SpawnGuard(
                system, new PathfindingGrid(new FakeWalkabilityGrid(8, 8)), new Vector3(0.5f, 0f, 0.5f), config);
            CombatUnit twoCells = SpawnGuard(
                system, new PathfindingGrid(new FakeWalkabilityGrid(8, 8, 2f)), new Vector3(0.5f, 0f, 0.5f), config);

            Assert.That(oneCell.AttackRadius, Is.EqualTo(1.5f).Within(1e-5f));
            Assert.That(twoCells.AttackRadius, Is.EqualTo(3f).Within(1e-5f), "Reach grows with the cell, not in world units.");
            Assert.That(oneCell.DetectionRadius, Is.EqualTo(3f).Within(1e-5f));
            Assert.That(twoCells.DetectionRadius, Is.EqualTo(6f).Within(1e-5f), "Detection grows with the cell too.");
        }

        [Test]
        public void MoveAlongPath_StepScalesWithCellSize()
        {
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 2f);
            Vector3 start = new Vector3(0.5f, 0f, 0.5f);
            Vector3 target = new Vector3(50f, 0f, 0.5f);
            CombatUnit oneCell = SpawnGuard(
                system, new PathfindingGrid(new FakeWalkabilityGrid(100, 100)), start, config);
            CombatUnit twoCells = SpawnGuard(
                system, new PathfindingGrid(new FakeWalkabilityGrid(100, 100, 2f)), start, config);
            oneCell.Path.Add(target);
            twoCells.Path.Add(target);

            oneCell.MoveAlongPath(1f);
            twoCells.MoveAlongPath(1f);

            float oneStep = oneCell.Position.x - start.x;
            float twoStep = twoCells.Position.x - start.x;
            Assert.That(oneStep, Is.EqualTo(2f).Within(1e-4f), "Speed is cells per second at cell size 1.");
            Assert.That(twoStep, Is.EqualTo(oneStep * 2f).Within(1e-4f), "A double cell doubles the world distance per tick.");
        }

        // ---------- Расталкивание юнитов ----------

        [Test]
        public void Tick_SeparatesTwoUnitsStandingInTheSameSpot()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 0.1f);
            Vector3 spot = new Vector3(2.5f, 0f, 2.5f);
            CombatUnit first = SpawnGuard(system, grid, spot, config);
            CombatUnit second = SpawnGuard(system, grid, spot, config);
            second.StationPoint = spot;

            system.Tick(0.016f);

            float gap = Vector3.Distance(first.Position, second.Position);
            Assert.That(gap, Is.GreaterThan(0f), "Two units cannot stay in one point.");
            Assert.That(gap, Is.GreaterThanOrEqualTo(first.Radius + second.Radius),
                "They are pushed at least to a touching distance, personal space apart.");
            Assert.That(gap, Is.LessThan(first.Radius + second.Radius + 0.2f), "But not flung far apart.");
            Assert.That(first.Position.y, Is.EqualTo(spot.y), "Pushing keeps the height.");
        }

        [Test]
        public void Tick_LeavesUnitsThatAreFarEnoughApartAlone()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 0.1f);
            CombatUnit first = SpawnGuard(system, grid, new Vector3(1.5f, 0f, 0.5f), config);
            SpawnGuard(system, grid, new Vector3(2.5f, 0f, 0.5f), config);
            Vector3 before = first.Position;

            system.Tick(0.016f);

            Assert.That(first.Position, Is.EqualTo(before),
                "A whole cell apart: nothing to push, the standing guard is not moved.");
        }

        [Test]
        public void Tick_WalkingUnitGivesWayToAStandingOne()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig walkerConfig = MakeConfig(50f, 5f, 1f, moveSpeed: 3f);
            CombatUnitConfig standingConfig = MakeConfig(50f, 5f, 1f, moveSpeed: 0.1f);
            Vector3 standingSpot = new Vector3(3.5f, 0f, 3.5f);
            CombatUnit standing = SpawnGuard(system, grid, standingSpot, standingConfig);
            standing.StationPoint = standingSpot; // уже на станции: стоит
            CombatUnit walker = system.Spawn(walkerConfig, UnitTeam.Ally, new Vector3(1.5f, 0f, 3.5f), grid,
                MakeAsset<GuardStationActionSO>());
            walker.StationPoint = new Vector3(6.5f, 0f, 3.5f); // идёт сквозь стоящего

            for (int tick = 0; tick < 200 && walker.Position.x < standing.Position.x; tick++)
            {
                system.Tick(0.02f);
            }

            for (int tick = 0; tick < 100; tick++)
            {
                system.Tick(0.02f);
            }

            Assert.That(standing.Position.x, Is.GreaterThan(standingSpot.x - 0.02f),
                "The standing guard barely moves.");
            Assert.That(walker.Position.x, Is.GreaterThan(standing.Position.x),
                "The walker slipped past instead of standing inside the guard.");
            Assert.That(Vector3.Distance(walker.Position, standing.Position),
                Is.GreaterThanOrEqualTo(walker.Radius + standing.Radius - 0.001f));
        }

        // Станция на стене стоит выше пола, а соседи по отряду — тоже на стене. Проверки прихода
        // по одной горизонтали видели их «далеко» и бросали юнита на полпути вниз, под стену.
        [Test]
        public void Tick_SquadOnWallStation_ReachesTheWallTopNotHalfway()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(16, 16));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(999f, 1f, 99f, moveSpeed: 2f, attackRadius: 1, detectionRadius: 0.5f);
            const float wallTop = 1.5f;
            Vector3 station = new Vector3(8f, wallTop, 8f);
            FakeWalkabilityGrid cells = (FakeWalkabilityGrid)grid.Source;
            cells.SetWalkable(new Vector2Int(8, 8), false); // клетка стены под станцией непроходима, как настоящая

            for (int i = 0; i < 3; i++)
            {
                CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(12.5f + i, 0f, 12.5f), grid,
                    MakeAsset<ShootFromStationActionSO>());
                unit.StationPoint = station; // один слот на всех: до своей точки не встать
                unit.StartMarch();
            }

            for (int tick = 0; tick < 2000; tick++)
            {
                system.Tick(0.016f);
            }

            Assert.That(system.Units, Has.All.Matches<CombatUnit>(unit => !unit.IsMarching), "The squad stops.");
            foreach (CombatUnit unit in system.Units)
            {
                Assert.That(unit.Position.y, Is.EqualTo(wallTop).Within(0.001f),
                    "Everyone ends up on the wall top, not stuck halfway above the floor.");
            }
        }

        // После прихода никто не должен ёрзать — это главный случай дрожания в игре.
        [Test]
        public void Tick_SquadSharingOneStation_SettlesAndStopsMoving()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(24, 24));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(999f, 1f, 99f, moveSpeed: 2f, attackRadius: 1f, detectionRadius: 0.5f);
            Vector3 station = new Vector3(4.5f, 0f, 4.5f);
            for (int i = 0; i < ArmyFormation.MaxUnits; i++)
            {
                CombatUnit unit = system.Spawn(config, UnitTeam.Ally, new Vector3(18.5f, 0f, 18.5f), grid,
                    MakeAsset<ShootFromStationActionSO>());
                unit.StationPoint = station;
                unit.StartMarch();
            }

            for (int tick = 0; tick < 2500; tick++)
            {
                system.Tick(0.016f);
            }

            Assert.That(system.Units, Has.All.Matches<CombatUnit>(unit => !unit.IsMarching), "The whole squad arrives.");
            Assert.That(system.Units, Has.All.Matches<CombatUnit>(
                    unit => Vector3.Distance(unit.Position, station) < 0.5f),
                "They stop around their station instead of standing inside their neighbours.");

            Vector3[] before = new Vector3[system.Units.Count];
            for (int i = 0; i < before.Length; i++)
            {
                before[i] = system.Units[i].Position;
            }

            for (int tick = 0; tick < 200; tick++)
            {
                system.Tick(0.016f);
            }

            for (int i = 0; i < before.Length; i++)
            {
                Assert.That(Vector3.Distance(system.Units[i].Position, before[i]), Is.LessThan(0.01f),
                    $"Unit {i} settled for good: the squad does not shake.");
            }
        }

        // на месте пары качаются из стороны в сторону каждый кадр.
        [Test]
        public void Tick_UnitPressedAgainstANeighbour_StopsShaking()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f, moveSpeed: 2f);
            Vector3 obstacleSpot = new Vector3(3.5f, 0f, 3.5f);
            CombatUnit obstacle = SpawnGuard(system, grid, obstacleSpot, config);
            obstacle.StationPoint = obstacleSpot;
            CombatUnit walker = system.Spawn(config, UnitTeam.Ally, new Vector3(1.5f, 0f, 3.5f), grid,
                MakeAsset<GuardStationActionSO>());
            walker.StationPoint = new Vector3(6.5f, 0f, 3.5f);

            // даём упереться и стоять вплотную оставшееся время
            for (int tick = 0; tick < 400; tick++)
            {
                system.Tick(0.02f);
            }

            float settled = Vector3.Distance(walker.Position, obstacle.Position);
            Vector3 walkerSpot = walker.Position;
            Vector3 obstacleStays = obstacle.Position;

            for (int tick = 0; tick < 50; tick++)
            {
                system.Tick(0.02f);
            }

            Assert.That(Vector3.Distance(walker.Position, walkerSpot), Is.LessThan(0.01f),
                "A unit pressed against a neighbour stops shaking: its position barely moves.");
            Assert.That(Vector3.Distance(obstacle.Position, obstacleStays), Is.LessThan(0.01f),
                "The standing neighbour is not shoved frame after frame either.");
            Assert.That(Vector3.Distance(walker.Position, obstacle.Position),
                Is.EqualTo(settled).Within(0.01f), "The gap is stable.");
        }

        // ---------- Событие атаки и модель юнита ----------

        [Test]
        public void TryAttack_RaisesAttackedOnlyWhenTheIntervalElapses()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
            int attacks = 0;
            ally.Attacked += () => attacks++;

            Assert.That(ally.TryAttack(0.5f), Is.False);
            Assert.That(attacks, Is.Zero, "A half interval is not an attack.");

            Assert.That(ally.TryAttack(0.5f), Is.True);
            Assert.That(attacks, Is.EqualTo(1), "The attack that elapsed the interval raises Attacked once.");

            Assert.That(ally.TryAttack(0.5f), Is.False);
            Assert.That(attacks, Is.EqualTo(1), "No extra event between attacks.");
        }

        [Test]
        public void Fight_Tick_RaisesAttackedForEveryLandedHit()
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(5, 5));
            CombatSystem system = CreateSystem();
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            PointTarget point = new PointTarget(new Vector3(4f, 0f, 0f), 100f);
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), point);
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid,
                MakeAsset<AttackNearestEnemyActionSO>());
            int enemyAttacks = 0;
            int allyAttacks = 0;
            enemy.Attacked += () => enemyAttacks++;
            ally.Attacked += () => allyAttacks++;

            system.Tick(1f);

            Assert.That(enemyAttacks, Is.EqualTo(1), "A landed hit raises Attacked.");
            Assert.That(allyAttacks, Is.EqualTo(1), "Both sides of the fight animate their hits.");
        }

        [Test]
        public void CombatUnitConfig_TryValidate_RejectsModelPrefabWithoutAnimator()
        {
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            SetTag(config, "Мечник");
            GameObject model = new GameObject("ModelWithoutAnimator");
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("_modelPrefab").objectReferenceValue = model;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(config.TryValidate(out string error), Is.False);
                Assert.That(error, Does.Contain("Animator"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(model);
            }
        }

        [Test]
        public void CombatUnitConfig_TryValidate_AcceptsModelPrefabWithAnimator()
        {
            CombatUnitConfig config = MakeConfig(50f, 5f, 1f);
            SetTag(config, "Мечник");
            GameObject model = new GameObject("ModelWithAnimator");
            model.AddComponent<Animator>();
            try
            {
                SerializedObject serialized = new SerializedObject(config);
                serialized.FindProperty("_modelPrefab").objectReferenceValue = model;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                Assert.That(config.TryValidate(out string error), Is.True, error);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(model);
            }
        }

        // юнит для проверки построения маршрута: стоит в клетке (0,0) фейковой сетки
        private CombatUnit SpawnPathfinderUnit(out PathfindingGrid grid, FakeWalkabilityGrid cells = null)
        {
            cells = cells ?? new FakeWalkabilityGrid(8, 8);
            grid = new PathfindingGrid(cells);
            CombatSystem system = new CombatSystem(MakeAsset<UnitDiedEvent>());
            return system.Spawn(MakeConfig(50f, 5f, 1f), UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<AttackPointActionSO>(), new PointTarget(new Vector3(2.5f, 0f, 0.5f), 100f));
        }

        private static void BlockColumn(FakeWalkabilityGrid cells, int x, int zFrom, int zTo)
        {
            for (int z = zFrom; z <= zTo; z++)
            {
                cells.SetWalkable(new Vector2Int(x, z), false);
            }
        }

        private static void SetTag(CombatUnitConfig config, string tag)
        {
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_unitTag").stringValue = tag;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private CombatUnitConfig MakeConfig(float maxHealth, float damage, float attackInterval,
            float moveSpeed = 2f, float attackRadius = 2f, float detectionRadius = 6f,
            float viewScale = ArmyFormation.FittingUnitScale)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHealth").floatValue = maxHealth;
            serialized.FindProperty("_damage").floatValue = damage;
            serialized.FindProperty("_attackInterval").floatValue = attackInterval;
            serialized.FindProperty("_moveSpeed").floatValue = moveSpeed;
            serialized.FindProperty("_attackRadius").floatValue = attackRadius;
            serialized.FindProperty("_detectionRadius").floatValue = detectionRadius;
            serialized.FindProperty("_viewScale").floatValue = viewScale;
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
