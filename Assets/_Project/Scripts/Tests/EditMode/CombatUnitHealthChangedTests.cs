using System;
using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Событие HealthChanged у CombatUnit: когда поднимается, с какими аргументами и когда молчит.
    public sealed class CombatUnitHealthChangedTests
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
        public void TakeDamage_ValidHit_RaisesHealthChangedWithCurrentAndMax()
        {
            CombatUnit unit = SpawnAlly(50f);
            var currents = new List<float>();
            var maxes = new List<float>();
            unit.HealthChanged += (current, max) =>
            {
                currents.Add(current);
                maxes.Add(max);
            };

            Assert.That(unit.TakeDamage(10f), Is.True);
            Assert.That(currents, Has.Count.EqualTo(1), "One hit raises the event exactly once.");
            Assert.That(currents[0], Is.EqualTo(40f));
            Assert.That(maxes[0], Is.EqualTo(50f));

            Assert.That(unit.TakeDamage(10f), Is.True);
            Assert.That(currents, Has.Count.EqualTo(2));
            Assert.That(currents[1], Is.EqualTo(30f));
            Assert.That(maxes[1], Is.EqualTo(50f), "The maximum never changes with damage.");
        }

        [Test]
        public void TakeDamage_LethalHit_RaisesOnceWithZero_AndTheCorpseIgnoresFurtherDamage()
        {
            CombatUnit unit = SpawnAlly(50f);
            var currents = new List<float>();
            var maxes = new List<float>();
            unit.HealthChanged += (current, max) =>
            {
                currents.Add(current);
                maxes.Add(max);
            };

            Assert.That(unit.TakeDamage(50f), Is.True);
            Assert.That(unit.IsDead, Is.True);
            Assert.That(currents, Has.Count.EqualTo(1), "The killing hit reports the new health.");
            Assert.That(currents[0], Is.EqualTo(0f));
            Assert.That(maxes[0], Is.EqualTo(50f));

            Assert.That(unit.TakeDamage(5f), Is.False);
            Assert.That(currents, Has.Count.EqualTo(1), "A dead unit does not report health changes.");
        }

        [Test]
        public void TakeDamage_InvalidAmount_ReturnsFalseAndRaisesNothing()
        {
            CombatUnit unit = SpawnAlly(50f);
            int raised = 0;
            unit.HealthChanged += (current, max) => raised++;

            foreach (float amount in new[] { 0f, -5f, float.NaN, float.PositiveInfinity })
            {
                Assert.That(unit.TakeDamage(amount), Is.False, $"Amount {amount} must be rejected.");
                Assert.That(unit.Health, Is.EqualTo(50f), $"Amount {amount} must not change health.");
            }

            Assert.That(raised, Is.Zero);
        }

        [Test]
        public void TakeDamage_AfterDeath_ReturnsFalseAndRaisesNothing()
        {
            CombatUnit unit = SpawnAlly(50f);
            Assert.That(unit.TakeDamage(50f), Is.True, "Precondition: the unit is killed.");

            int raised = 0;
            unit.HealthChanged += (current, max) => raised++;

            Assert.That(unit.TakeDamage(5f), Is.False);
            Assert.That(raised, Is.Zero);
            Assert.That(unit.Health, Is.EqualTo(0f));
        }

        [Test]
        public void HealthChanged_AfterUnsubscribe_IsNotRaised()
        {
            CombatUnit unit = SpawnAlly(50f);
            int raised = 0;
            Action<float, float> onHealthChanged = (current, max) => raised++;
            unit.HealthChanged += onHealthChanged;

            unit.TakeDamage(10f);
            Assert.That(raised, Is.EqualTo(1), "Precondition: the subscriber hears the hit.");

            unit.HealthChanged -= onHealthChanged;
            unit.TakeDamage(10f);

            Assert.That(raised, Is.EqualTo(1), "An unsubscribed listener is not called again.");
        }

        [Test]
        public void TakeDamage_WithoutSubscribers_DoesNotThrow()
        {
            CombatUnit unit = SpawnAlly(50f);

            Assert.DoesNotThrow(() => unit.TakeDamage(10f));
            Assert.That(unit.Health, Is.EqualTo(40f));
        }

        private CombatUnit SpawnAlly(float maxHealth)
        {
            CombatSystem system = CreateSystem();
            PathfindingGrid grid = new PathfindingGrid(new FakeWalkabilityGrid(8, 8));
            CombatUnitConfig config = MakeConfig(maxHealth, 5f, 1f);
            return system.Spawn(config, UnitTeam.Ally, new Vector3(0.5f, 0f, 0.5f), grid,
                MakeAsset<GuardStationActionSO>());
        }

        private CombatSystem CreateSystem()
        {
            return new CombatSystem(MakeAsset<UnitDiedEvent>());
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
