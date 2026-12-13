using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Walls;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    /// <summary>
    /// Every <see cref="IDamageable"/> implementation in the project against the shared contract,
    /// plus the owner-specific death handling that the contract deliberately leaves out.
    /// </summary>
    public sealed class DamageableContractTests
    {
        private const float MaxHp = 100f;

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();

        [TearDown]
        public void TearDown()
        {
            foreach (IDisposable disposable in _disposables)
            {
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            _disposables.Clear();

            foreach (UnityEngine.Object createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        // ---------- The shared contract, one implementation per test ----------

        [Test]
        public void Building_FulfillsDamageableContract()
        {
            BasicBuildingConfig config = CreateAsset<BasicBuildingConfig>();
            SetInt(config, "_maxHp", 100);

            DamageableContract.AssertCoreContract(
                () => Track(config.CreateBuilding(Vector2Int.zero)),
                MaxHp);
        }

        [Test]
        public void WallSegment_FulfillsDamageableContract()
        {
            WallConfig config = CreateAsset<WallConfig>();
            SetInt(config, "_maxHp", 100);

            DamageableContract.AssertCoreContract(
                () => Track(new WallSegment(Vector2Int.zero, WallLayer.Inner, config)),
                MaxHp);
        }

        [Test]
        public void WallGate_FulfillsDamageableContract()
        {
            const int gateMaxHp = 200;
            WallConfig config = CreateAsset<WallConfig>();
            SetInt(config, "_gateMaxHp", gateMaxHp);

            Hackathon.Grid.GridConfig gridConfig = CreateAsset<Hackathon.Grid.GridConfig>();
            SerializedObject serialized = new SerializedObject(gridConfig);
            serialized.FindProperty("_width").intValue = 13;
            serialized.FindProperty("_height").intValue = 13;
            serialized.FindProperty("_cellSize").floatValue = 1f;
            serialized.FindProperty("_townHallSize").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(3, 3);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Hackathon.Grid.GridSystem grid = Track(new Hackathon.Grid.GridSystem(gridConfig));

            DamageableContract.AssertCoreContract(
                () => Track(new WallGate(Vector2Int.zero, WallLayer.Inner, config, grid)),
                gateMaxHp);
        }

        [Test]
        public void WallSegment_Constructor_RejectsMissingConfigAndNonPositiveMaxHp()
        {
            ArgumentNullException nullException = Assert.Throws<ArgumentNullException>(
                () => new WallSegment(Vector2Int.zero, WallLayer.Inner, null));
            Assert.That(nullException.ParamName, Is.EqualTo("config"));

            int[] invalidMaxHps = { 0, -1 };
            foreach (int invalidMaxHp in invalidMaxHps)
            {
                WallConfig config = CreateAsset<WallConfig>();
                SetInt(config, "_maxHp", invalidMaxHp);

                Assert.Throws<ArgumentOutOfRangeException>(
                    () => new WallSegment(Vector2Int.zero, WallLayer.Inner, config),
                    $"WallSegment must reject MaxHp={invalidMaxHp}.");
            }
        }

        [Test]
        public void CombatUnit_FulfillsDamageableContract()
        {
            CombatSystem system = new CombatSystem(CreateAsset<UnitDiedEvent>());
            CombatUnitConfig config = CreateUnitConfig(maxHealth: MaxHp, damage: 5f);

            DamageableContract.AssertCoreContract(() => SpawnAlly(system, config), MaxHp);
        }

        [Test]
        public void PointTarget_FulfillsDamageableContract()
        {
            DamageableContract.AssertCoreContract(() => new PointTarget(Vector3.zero, MaxHp), MaxHp);
        }

        [Test]
        public void Gate_FulfillsDamageableContract()
        {
            DamageableContract.AssertCoreContract(
                () => new Gate(new FakeWalkabilityGrid(4, 4), new RectInt(1, 1, 1, 1), MaxHp), MaxHp);
        }

        [Test]
        public void PointTarget_Constructor_RejectsNaNAndInfinityMaxHealth()
        {
            float[] invalidMaxHealths = { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float invalid in invalidMaxHealths)
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => new PointTarget(Vector3.zero, invalid),
                    $"PointTarget must reject MaxHealth={invalid}.");
            }
        }

        [Test]
        public void CombatUnit_Constructor_RejectsNaNAndInfinityMaxHealth()
        {
            CombatSystem system = new CombatSystem(CreateAsset<UnitDiedEvent>());
            float[] invalidMaxHealths = { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float invalid in invalidMaxHealths)
            {
                CombatUnitConfig config = CreateUnitConfig(maxHealth: invalid, damage: 5f);
                Assert.Throws<ArgumentOutOfRangeException>(() => SpawnAlly(system, config),
                    $"CombatUnit must reject MaxHealth={invalid}.");
            }
        }

        // ---------- Death handling stays with the owner ----------

        [Test]
        public void CombatUnit_KilledThroughContract_IsRemovedAndReportedByCombatSystemOnNextTick()
        {
            UnitDiedEvent deathEvent = CreateAsset<UnitDiedEvent>();
            CombatSystem system = new CombatSystem(deathEvent);
            CombatUnit ally = SpawnAlly(system, CreateUnitConfig(maxHealth: MaxHp, damage: 5f));
            int diedCount = 0;
            deathEvent.Raised += _ => diedCount++;
            IDamageable damageable = ally;

            Assert.That(damageable.TakeDamage(2.5f), Is.True);
            Assert.That(ally.Health, Is.EqualTo(97.5f),
                "Damage applied through the contract reaches the unit's own health.");

            Assert.That(damageable.TakeDamage(MaxHp), Is.True);

            Assert.That(ally.IsDead, Is.True, "The contract and the unit agree on death.");
            Assert.That(damageable.IsAlive, Is.False);
            Assert.That(system.Units, Has.Count.EqualTo(1),
                "IDamageable removes nothing: the dead unit waits for its owner.");
            Assert.That(diedCount, Is.Zero, "IDamageable raises nothing: the owner reports the death.");

            system.Tick(0f);

            Assert.That(system.Units, Is.Empty, "CombatSystem removes the dead unit on its next tick.");
            Assert.That(diedCount, Is.EqualTo(1), "CombatSystem raises UnitDiedEvent exactly once.");
        }

        [Test]
        public void PointTarget_DestroyedThroughContract_StopsTakingDamage()
        {
            PointTarget point = new PointTarget(Vector3.zero, MaxHp);
            IDamageable damageable = point;

            Assert.That(damageable.TakeDamage(2.5f), Is.True);
            Assert.That(point.Health, Is.EqualTo(97.5f),
                "Damage applied through the contract reaches the point's own health.");
            Assert.That(point.IsDestroyed, Is.False);

            Assert.That(damageable.TakeDamage(MaxHp), Is.True);

            Assert.That(point.IsDestroyed, Is.True, "The contract and the point agree on destruction.");
            Assert.That(damageable.IsAlive, Is.False);
            Assert.That(point.Health, Is.Zero);
        }

        [Test]
        public void Gate_BreachedThroughContract_RaisesBreachedOnce()
        {
            Gate gate = new Gate(new FakeWalkabilityGrid(4, 4), new RectInt(1, 1, 1, 1), MaxHp);
            IDamageable damageable = gate;
            int breachedCount = 0;
            gate.Breached += _ => breachedCount++;

            Assert.That(damageable.TakeDamage(2.5f), Is.True);
            Assert.That(gate.Health, Is.EqualTo(97.5f),
                "Damage applied through the contract reaches the gate's own health.");
            Assert.That(gate.IsBreached, Is.False);

            Assert.That(damageable.TakeDamage(MaxHp), Is.True);

            Assert.That(gate.IsBreached, Is.True, "The contract and the gate agree on breaching.");
            Assert.That(damageable.IsAlive, Is.False);
            Assert.That(gate.Health, Is.Zero);
            Assert.That(breachedCount, Is.EqualTo(1), "The gate reports its own breach: that is what frees its cells.");
        }

        // ---------- Fractional damage in a real fight ----------

        [Test]
        public void Fight_FractionalDamage_KillsExactlyWhenHitsAddUpToMaxHealth()
        {
            CombatSystem system = new CombatSystem(CreateAsset<UnitDiedEvent>());
            CombatUnitConfig config = CreateUnitConfig(maxHealth: 10f, damage: 2.5f);
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(4, 4));
            CombatUnit enemy = system.Spawn(config, UnitTeam.Enemy, new Vector3(0.5f, 0f, 0.5f), grid,
                CreateAsset<AttackPointActionSO>(), new PointTarget(new Vector3(3.5f, 0f, 0.5f), MaxHp));
            CombatUnit ally = system.Spawn(config, UnitTeam.Ally, new Vector3(1.5f, 0f, 0.5f), grid,
                CreateAsset<AttackNearestEnemyActionSO>());

            for (int tick = 0; tick < 4; tick++)
            {
                system.Tick(1f);
            }

            Assert.That(ally.IsDead, Is.True, "4 hits x 2.5 damage is exactly the 10 HP pool: no rounding residue.");
            Assert.That(ally.Health, Is.Zero);
            Assert.That(enemy.Health, Is.EqualTo(2.5f), "The enemy that attacks first took only three hits.");
            Assert.That(enemy.IsDead, Is.False);
            Assert.That(enemy.FightTarget, Is.Null, "The winner leaves the fight on the killing hit.");
            Assert.That(system.Units, Is.EqualTo(new[] { enemy }), "Only the dead unit leaves the system.");
        }

        // ---------- Helpers ----------

        private T Track<T>(T target)
            where T : IDisposable
        {
            _disposables.Add(target);
            return target;
        }

        private T CreateAsset<T>()
            where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(asset);
            return asset;
        }

        private static void SetInt(ScriptableObject asset, string propertyName, int value)
        {
            SerializedObject serialized = new SerializedObject(asset);
            serialized.FindProperty(propertyName).intValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private CombatUnitConfig CreateUnitConfig(float maxHealth, float damage)
        {
            CombatUnitConfig config = CreateAsset<CombatUnitConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHealth").floatValue = maxHealth;
            serialized.FindProperty("_damage").floatValue = damage;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private CombatUnit SpawnAlly(CombatSystem system, CombatUnitConfig config)
        {
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(4, 4));
            return system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                CreateAsset<GuardStationActionSO>());
        }
    }
}
