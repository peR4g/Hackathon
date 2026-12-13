using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Economy;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    // TrophySystem: the real UnitDiedEvent channel, a real EconomySystem and CombatUnit instances spawned
    // exactly as in TowerDefenseSystemTests. The system only listens to the death event, so most tests raise
    // it directly; one test kills a unit through CombatSystem to cover the real event path.
    public sealed class TrophySystemTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private readonly List<TrophySystem> _trophySystems = new List<TrophySystem>();
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();

        private BuildingTestWorld _world;
        private CombatSystem _combat;
        private PathfindingGrid _pathfinding;
        private UnitDiedEvent _unitDiedEvent;
        private EconomySystem _economy;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld();
            _unitDiedEvent = _world.Track(ScriptableObject.CreateInstance<UnitDiedEvent>());
            _combat = new CombatSystem(_unitDiedEvent);
            _pathfinding = new PathfindingGrid(_world.Grid);
            _economy = CreateEconomy(new ResourceAmount(ResourceType.Trophies, 10));
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            for (int i = _trophySystems.Count - 1; i >= 0; i--)
            {
                _trophySystems[i].Dispose();
            }

            _trophySystems.Clear();

            for (int i = _economies.Count - 1; i >= 0; i--)
            {
                _economies[i].Dispose();
            }

            _economies.Clear();
            _world.Dispose();
            _world = null;
            _combat = null;
            _pathfinding = null;
            _unitDiedEvent = null;
            _economy = null;
        }

        [Test]
        public void EnemyDeath_GrantsOneTrophy()
        {
            CreateTrophySystem();

            _unitDiedEvent.Raise(SpawnEnemy());

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(11));
        }

        [Test]
        public void EnemyDeath_RaisesEconomyChangedOnce()
        {
            CreateTrophySystem();
            int changed = 0;
            _economy.Changed += delegate { changed++; };

            _unitDiedEvent.Raise(SpawnEnemy());

            Assert.That(changed, Is.EqualTo(1), "One grant raises exactly one Changed event.");
        }

        [Test]
        public void SeveralEnemyDeaths_Accumulate()
        {
            CreateTrophySystem();

            _unitDiedEvent.Raise(SpawnEnemy());
            _unitDiedEvent.Raise(SpawnEnemy());
            _unitDiedEvent.Raise(SpawnEnemy());

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(13));
        }

        [Test]
        public void AllyDeath_GrantsNothing()
        {
            CreateTrophySystem();

            _unitDiedEvent.Raise(SpawnAlly());

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(10), "Allies never award trophies.");
        }

        [Test]
        public void NullUnit_LogsErrorAndGrantsNothing()
        {
            CreateTrophySystem();
            LogAssert.Expect(LogType.Error, AnyErrorMessage);

            _unitDiedEvent.Raise(null);

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(10));
        }

        [Test]
        public void CustomTrophiesPerEnemy_GrantsThatAmount()
        {
            CreateTrophySystem(trophiesPerEnemy: 3);

            _unitDiedEvent.Raise(SpawnEnemy());

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(13));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void NonPositiveTrophiesPerEnemy_Throws(int trophiesPerEnemy)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => new TrophySystem(_economy, _unitDiedEvent, trophiesPerEnemy));
        }

        [Test]
        public void Dispose_Unsubscribes()
        {
            TrophySystem system = CreateTrophySystem();
            system.Dispose();
            Assert.DoesNotThrow(() => system.Dispose(), "A second Dispose is safe.");

            _unitDiedEvent.Raise(SpawnEnemy());

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(10), "A death after Dispose grants nothing.");
        }

        [Test]
        public void RealEnemyDeath_ThroughCombatSystem_GrantsTrophy()
        {
            CreateTrophySystem();
            CombatUnit enemy = SpawnEnemy();
            Assert.That(enemy.TakeDamage(1000f), Is.True);
            Assert.That(enemy.IsDead, Is.True);

            _combat.Tick(0.1f);

            Assert.That(_economy.GetAmount(ResourceType.Trophies), Is.EqualTo(11),
                "CombatSystem.RemoveDead raises UnitDiedEvent, and the trophy system grants for the enemy.");
        }

        private TrophySystem CreateTrophySystem(int trophiesPerEnemy = 1)
        {
            var system = new TrophySystem(_economy, _unitDiedEvent, trophiesPerEnemy);
            _trophySystems.Add(system);
            return system;
        }

        private EconomySystem CreateEconomy(params ResourceAmount[] startingResources)
        {
            EconomyConfig config = _world.CreateEconomyConfig(5f, startingResources);
            var economy = new EconomySystem(config);
            _economies.Add(economy);
            return economy;
        }

        private CombatUnit SpawnEnemy(float maxHealth = 100f)
        {
            PointTarget point = new PointTarget(new Vector3(100f, 0f, 100f), 1000f);
            return _combat.Spawn(
                CreateUnitConfig(maxHealth),
                UnitTeam.Enemy,
                Vector3.zero,
                _pathfinding,
                _world.Track(ScriptableObject.CreateInstance<AttackPointActionSO>()),
                point);
        }

        private CombatUnit SpawnAlly(float maxHealth = 100f)
        {
            return _combat.Spawn(
                CreateUnitConfig(maxHealth),
                UnitTeam.Ally,
                Vector3.zero,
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
    }
}
