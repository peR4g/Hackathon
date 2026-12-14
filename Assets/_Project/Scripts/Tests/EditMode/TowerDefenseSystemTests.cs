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
    // Tower fire: AttackBuilding stats, live CombatSystem units and the grid cell centers combined by
    // TowerDefenseSystem. Units are spawned exactly as in ArcherCombatTests; only the tower system ticks.
    public sealed class TowerDefenseSystemTests
    {
        private static readonly Vector2Int TowerCell = BuildingTestWorld.BuildableCell;

        private readonly List<TowerDefenseSystem> _towerSystems = new List<TowerDefenseSystem>();

        private BuildingTestWorld _world;
        private CombatSystem _combat;
        private PathfindingGrid _pathfinding;
        private Vector3 _towerCenter;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld();
            _world.CreateBuildingSystem();
            _combat = new CombatSystem(_world.Track(ScriptableObject.CreateInstance<UnitDiedEvent>()));
            _pathfinding = new PathfindingGrid(_world.Grid);
            _towerCenter = _world.Grid.CellToWorldCenter(TowerCell);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            for (int i = _towerSystems.Count - 1; i >= 0; i--)
            {
                _towerSystems[i].Dispose();
            }

            _towerSystems.Clear();
            _world.Dispose();
            _world = null;
            _combat = null;
            _pathfinding = null;
        }

        [Test]
        public void Tick_EnemyInRange_TakesDamageAfterInterval()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(0.5f);
            Assert.That(enemy.Health, Is.EqualTo(100f), "No shot before the attack interval elapses.");

            system.Tick(0.5f);
            Assert.That(enemy.Health, Is.EqualTo(90f), "The shot lands when the interval is reached.");
        }

        [Test]
        public void Tick_EnemyOutOfRange_TakesNoDamage()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            CombatUnit enemy = SpawnEnemy(FromTower(8f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);
            system.Tick(1f);

            Assert.That(enemy.Health, Is.EqualTo(100f), "A target outside the range is never shot.");
        }

        [Test]
        public void Range_ScalesWithCellSize()
        {
            AttackBuildingConfig config = CreateAttackConfig(damage: 10f, range: 2f, attackInterval: 1f);

            PlaceTower(config);
            CombatUnit nearCellEnemy = SpawnEnemy(FromTower(3f, 0f));
            TowerDefenseSystem oneCell = CreateTowerDefense();
            oneCell.Tick(1.05f);
            Assert.That(nearCellEnemy.Health, Is.EqualTo(100f), "Range 2 at cell size 1 does not reach 3 world units.");

            using BuildingTestWorld doubled = new BuildingTestWorld(cellSize: 2f);
            doubled.CreateBuildingSystem();
            CombatSystem combat = new CombatSystem(doubled.Track(ScriptableObject.CreateInstance<UnitDiedEvent>()));
            PathfindingGrid pathfinding = new PathfindingGrid(doubled.Grid);
            Assert.That(doubled.Buildings.TryPlace(config, BuildingTestWorld.BuildableCell, out BuildingBase tower), Is.True);
            TowerDefenseSystem twoCells = new TowerDefenseSystem(doubled.Grid, doubled.Buildings, combat);
            _towerSystems.Add(twoCells);
            CombatUnit enemy = combat.Spawn(
                CreateUnitConfig(100f),
                UnitTeam.Enemy,
                doubled.Grid.CellToWorldCenter(BuildingTestWorld.BuildableCell) + new Vector3(3f, 0f, 0f),
                pathfinding,
                _world.Track(ScriptableObject.CreateInstance<AttackPointActionSO>()),
                new PointTarget(new Vector3(100f, 0f, 100f), 1000f));

            twoCells.Tick(1.05f);

            Assert.That(tower, Is.Not.Null);
            Assert.That(enemy.Health, Is.EqualTo(90f), "The same Range covers twice the world distance on a double cell.");
        }

        [Test]
        public void Tick_AllyInRange_IsIgnored()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            CombatUnit ally = SpawnAlly(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);
            system.Tick(1f);

            Assert.That(ally.Health, Is.EqualTo(100f), "Towers never damage allies.");
        }

        [Test]
        public void Tick_DeadEnemy_IsIgnored()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            CombatUnit deadEnemy = SpawnEnemy(FromTower(1f, 0f));
            CombatUnit liveEnemy = SpawnEnemy(FromTower(2f, 0f));
            Assert.That(deadEnemy.TakeDamage(1000f), Is.True);
            Assert.That(deadEnemy.IsDead, Is.True);
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(deadEnemy.Health, Is.Zero);
            Assert.That(liveEnemy.Health, Is.EqualTo(90f), "The live enemy is targeted; the nearer dead one is skipped.");
        }

        [Test]
        public void Tick_Aoe_HitsEveryEnemyInRadiusOnce()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, aoeRadius: 1.5f));
            CombatUnit primary = SpawnEnemy(FromTower(0.5f, 0f));
            CombatUnit nearby = SpawnEnemy(FromTower(1f, 0f));
            CombatUnit outsideAoe = SpawnEnemy(FromTower(-1.5f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(primary.Health, Is.EqualTo(90f), "The primary target is hit exactly once.");
            Assert.That(nearby.Health, Is.EqualTo(90f), "A second enemy inside the primary target's AoE radius is hit too.");
            Assert.That(outsideAoe.Health, Is.EqualTo(100f),
                "An enemy in tower range but outside the primary target's AoE radius is untouched.");
        }

        [Test]
        public void Tick_Aoe_DoesNotHitAllies()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, aoeRadius: 2f));
            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            CombatUnit ally = SpawnAlly(FromTower(1.5f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(enemy.Health, Is.EqualTo(90f));
            Assert.That(ally.Health, Is.EqualTo(100f), "The AoE splashes enemies only.");
        }

        [Test]
        public void Tick_CooldownResetsAfterShot()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);
            Assert.That(enemy.Health, Is.EqualTo(90f), "The first shot after the initial interval.");

            system.Tick(0.5f);
            Assert.That(enemy.Health, Is.EqualTo(90f), "The next shot waits for a full interval.");

            system.Tick(0.5f);
            Assert.That(enemy.Health, Is.EqualTo(80f), "The second shot lands after another interval.");
        }

        [Test]
        public void Tick_NoTarget_ThenTargetEntersRange_FiresOnFirstTick()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            TowerDefenseSystem system = CreateTowerDefense();
            system.Tick(1f); // no units: the tower must not bank a pending shot as a cooldown

            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            system.Tick(0.01f);

            Assert.That(enemy.Health, Is.EqualTo(90f), "A tower that never fired shoots as soon as a target appears.");
        }

        [Test]
        public void Tick_RemovedTower_StopsFiring()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            TowerDefenseSystem system = CreateTowerDefense();
            Assert.That(_world.Buildings.TryDemolish(TowerCell), Is.True);

            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            system.Tick(1f);
            system.Tick(1f);

            Assert.That(enemy.Health, Is.EqualTo(100f), "A demolished tower is dropped from the firing list.");
        }

        [Test]
        public void Tick_NonAttackBuilding_IsIgnored()
        {
            Assert.That(
                _world.Buildings.TryPlace(_world.CreateBasicConfig(id: "house"), TowerCell, out _),
                Is.True);
            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);
            system.Tick(1f);

            Assert.That(enemy.Health, Is.EqualTo(100f), "Only AttackBuilding instances fire.");
        }

        [Test]
        public void Dispose_StopsAllFire()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            TowerDefenseSystem system = CreateTowerDefense();
            system.Dispose();
            system.Dispose();

            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            system.Tick(1f);
            system.Tick(1f);

            Assert.That(enemy.Health, Is.EqualTo(100f), "A disposed system has no live towers.");
        }

        [Test]
        public void Tick_Shot_RaisedOnceAfterDamage()
        {
            AttackBuilding tower = PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            CombatUnit enemy = SpawnEnemy(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();
            int shots = 0;
            AttackBuilding shotTower = null;
            CombatUnit shotTarget = null;
            float healthInHandler = -1f;
            system.Shot += delegate(AttackBuilding building, CombatUnit target)
            {
                shots++;
                shotTower = building;
                shotTarget = target;
                healthInHandler = target.Health;
            };

            system.Tick(1f);

            Assert.That(shots, Is.EqualTo(1));
            Assert.That(shotTower, Is.SameAs(tower));
            Assert.That(shotTarget, Is.SameAs(enemy));
            Assert.That(healthInHandler, Is.EqualTo(90f), "The shot event is raised after the damage lands.");
        }

        [Test]
        public void Tick_NoTarget_ShotNotRaised()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f));
            TowerDefenseSystem system = CreateTowerDefense();
            int shots = 0;
            system.Shot += delegate { shots++; };

            system.Tick(1f);
            system.Tick(1f);

            Assert.That(shots, Is.Zero, "A tower without a target does not report a shot.");
        }

        [Test]
        public void Tick_Aoe_ShotRaisedOnceForThePrimaryTarget()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, aoeRadius: 1.5f));
            SpawnEnemy(FromTower(0.5f, 0f));
            CombatUnit nearby = SpawnEnemy(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();
            int shots = 0;
            CombatUnit shotTarget = null;
            system.Shot += delegate(AttackBuilding building, CombatUnit target)
            {
                shots++;
                shotTarget = target;
            };

            system.Tick(1f);

            Assert.That(shots, Is.EqualTo(1), "AoE still reports one shot.");
            Assert.That(shotTarget, Is.Not.Null);
            Assert.That(nearby.Health, Is.EqualTo(90f), "The splash itself is already applied.");
        }

        // ---------- Dead zone ----------

        [Test]
        public void Tick_EnemyInsideDeadZone_IsSkippedEvenWhenNearest()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, minRange: 2f));
            CombatUnit insideDeadZone = SpawnEnemy(FromTower(1f, 0f));
            CombatUnit inRange = SpawnEnemy(FromTower(3f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(insideDeadZone.Health, Is.EqualTo(100f), "An enemy inside the dead zone is never targeted.");
            Assert.That(inRange.Health, Is.EqualTo(90f), "The nearest enemy outside the dead zone is hit instead.");
        }

        [Test]
        public void Tick_EnemyOnMinRangeBoundary_IsTargeted()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, minRange: 2f));
            CombatUnit onBoundary = SpawnEnemy(FromTower(2f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(onBoundary.Health, Is.EqualTo(90f), "The dead zone accepts an enemy exactly on its boundary.");
        }

        [Test]
        public void Tick_CloserEnemyInsideDeadZone_NearestValidEnemyIsChosen()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, minRange: 2f));
            CombatUnit insideDeadZone = SpawnEnemy(FromTower(1.5f, 0f));
            CombatUnit nearestValid = SpawnEnemy(FromTower(3f, 0f));
            CombatUnit fartherValid = SpawnEnemy(FromTower(4f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(insideDeadZone.Health, Is.EqualTo(100f), "The closest enemy is invalid and is skipped.");
            Assert.That(nearestValid.Health, Is.EqualTo(90f), "Among valid targets the nearest one wins.");
            Assert.That(fartherValid.Health, Is.EqualTo(100f), "A farther valid enemy is not shot while a nearer one is available.");
        }

        [Test]
        public void Tick_MinRangeZero_TargetsNearestEnemy()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, minRange: 0f));
            CombatUnit nearest = SpawnEnemy(FromTower(1f, 0f));
            CombatUnit farther = SpawnEnemy(FromTower(2f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(nearest.Health, Is.EqualTo(90f), "Without a dead zone the nearest enemy is targeted.");
            Assert.That(farther.Health, Is.EqualTo(100f));
        }

        [Test]
        public void Tick_Aoe_SplashesEnemyInsideDeadZone()
        {
            PlaceTower(CreateAttackConfig(damage: 10f, range: 5f, attackInterval: 1f, minRange: 2f, aoeRadius: 2f));
            CombatUnit primary = SpawnEnemy(FromTower(3f, 0f));
            CombatUnit insideDeadZone = SpawnEnemy(FromTower(1f, 0f));
            TowerDefenseSystem system = CreateTowerDefense();

            system.Tick(1f);

            Assert.That(primary.Health, Is.EqualTo(90f), "The primary target is the nearest enemy outside the dead zone.");
            Assert.That(insideDeadZone.Health, Is.EqualTo(90f),
                "AoE splash ignores the tower's dead zone; it only measures distance from the primary target.");
        }

        // ---------- Config validation ----------

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_MinRangeInvalid_Fails(float minRange)
        {
            AttackBuildingConfig config = CreateAttackConfig(range: 6f, minRange: minRange);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_minRange"));
        }

        [TestCase(6f)]
        [TestCase(7f)]
        public void TryValidate_MinRangeNotBelowRange_Fails(float minRange)
        {
            AttackBuildingConfig config = CreateAttackConfig(range: 6f, minRange: minRange);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_minRange"));
        }

        [TestCase(0f)]
        [TestCase(1f)]
        public void TryValidate_MinRangeBelowRange_ReturnsTrue(float minRange)
        {
            AttackBuildingConfig config = CreateAttackConfig(range: 6f, minRange: minRange);

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.MinRange, Is.EqualTo(minRange));
        }

        [Test]
        public void Tick_InvalidDeltaTime_ThrowsArgumentOutOfRangeException()
        {
            TowerDefenseSystem system = CreateTowerDefense();

            Assert.Throws<ArgumentOutOfRangeException>(() => system.Tick(-1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => system.Tick(float.NaN));
            Assert.Throws<ArgumentOutOfRangeException>(() => system.Tick(float.PositiveInfinity));
            Assert.Throws<ArgumentOutOfRangeException>(() => system.Tick(float.NegativeInfinity));
        }

        private AttackBuildingConfig CreateAttackConfig(
            float damage = 10f,
            float range = 5f,
            float attackInterval = 1f,
            float aoeRadius = 0f,
            float minRange = 0f)
        {
            AttackBuildingConfig config = _world.Track(ScriptableObject.CreateInstance<AttackBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "watchtower";
            serialized.FindProperty("_displayName").stringValue = "Watchtower";
            serialized.FindProperty("_prefab").objectReferenceValue = _world.CreatePrefabStub("TowerPrefab");
            serialized.FindProperty("_maxHp").intValue = 100;
            serialized.FindProperty("_damage").floatValue = damage;
            serialized.FindProperty("_range").floatValue = range;
            serialized.FindProperty("_minRange").floatValue = minRange;
            serialized.FindProperty("_attackInterval").floatValue = attackInterval;
            serialized.FindProperty("_aoeRadius").floatValue = aoeRadius;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private AttackBuilding PlaceTower(AttackBuildingConfig config)
        {
            Assert.That(_world.Buildings.TryPlace(config, TowerCell, out BuildingBase building), Is.True);
            Assert.That(building, Is.InstanceOf<AttackBuilding>());
            return (AttackBuilding)building;
        }

        private TowerDefenseSystem CreateTowerDefense()
        {
            TowerDefenseSystem system = new TowerDefenseSystem(_world.Grid, _world.Buildings, _combat);
            _towerSystems.Add(system);
            return system;
        }

        private CombatUnit SpawnEnemy(Vector3 position, float maxHealth = 100f)
        {
            PointTarget point = new PointTarget(new Vector3(100f, 0f, 100f), 1000f);
            return _combat.Spawn(
                CreateUnitConfig(maxHealth),
                UnitTeam.Enemy,
                position,
                _pathfinding,
                _world.Track(ScriptableObject.CreateInstance<AttackPointActionSO>()),
                point);
        }

        private CombatUnit SpawnAlly(Vector3 position, float maxHealth = 100f)
        {
            return _combat.Spawn(
                CreateUnitConfig(maxHealth),
                UnitTeam.Ally,
                position,
                _pathfinding,
                _world.Track(ScriptableObject.CreateInstance<GuardStationActionSO>()));
        }

        private CombatUnitConfig CreateUnitConfig(float maxHealth)
        {
            CombatUnitConfig config = _world.Track(ScriptableObject.CreateInstance<CombatUnitConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHealth").floatValue = maxHealth;
            serialized.FindProperty("_damage").floatValue = 5f;
            serialized.FindProperty("_attackInterval").floatValue = 1f;
            serialized.FindProperty("_moveSpeed").floatValue = 1f;
            serialized.FindProperty("_attackRadius").floatValue = 1f;
            serialized.FindProperty("_detectionRadius").floatValue = 2f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private Vector3 FromTower(float x, float z)
        {
            return _towerCenter + new Vector3(x, 0f, z);
        }
    }
}
