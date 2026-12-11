using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class ArmyPointTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        // ---------- ArmyPoint ----------

        [Test]
        public void ArmyPoint_WithValidConfig_IsAccepted()
        {
            ArmyPoint point = CreatePoint(CreateConfig(tag: "TestUnit"));

            Assert.That(point.TryValidate(out string error), Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(point.UnitCount, Is.EqualTo(ArmyFormation.MaxUnits), "A new army point holds the maximum size.");
        }

        [Test]
        public void ArmyPoint_WithoutConfig_IsRejected()
        {
            ArmyPoint point = CreatePoint(null);

            Assert.That(point.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("config"));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(ArmyFormation.MaxUnits + 1)]
        public void ArmyPoint_CountOutsideRange_IsRejected(int unitCount)
        {
            ArmyPoint point = CreatePoint(CreateConfig(tag: "TestUnit"));
            SerializedObject serialized = new SerializedObject(point);
            serialized.FindProperty("_unitCount").intValue = unitCount;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(point.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("unit count"));
        }

        [Test]
        public void ArmyPoint_InvalidConfig_IsRejectedWithItsName()
        {
            CombatUnitConfig config = CreateConfig(tag: " ");
            ArmyPoint point = CreatePoint(config);

            Assert.That(point.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(config.name));
        }

        // ---------- CombatUnitConfig ----------

        [Test]
        public void Config_Defaults_FitAnArmyInOneCell()
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            _createdObjects.Add(config);

            Assert.That(config.ViewScale, Is.EqualTo(ArmyFormation.FittingUnitScale));
        }

        [Test]
        public void Config_EmptyTag_IsRejectedButStatsStayValid()
        {
            CombatUnitConfig config = CreateConfig(tag: string.Empty);

            Assert.That(config.TryValidateStats(out string statsError), Is.True, statsError);
            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(nameof(CombatUnitConfig.UnitTag)));
        }

        [Test]
        public void Config_WhitespaceTag_IsRejected()
        {
            CombatUnitConfig config = CreateConfig(tag: "   ");

            Assert.That(config.TryValidate(out _), Is.False);
        }

        [TestCase("_moveSpeed")]
        [TestCase("_damage")]
        [TestCase("_attackInterval")]
        [TestCase("_contactDistance")]
        [TestCase("_detectionRadius")]
        [TestCase("_attackRadius")]
        [TestCase("_viewScale")]
        public void Config_NonFiniteStat_IsRejected(string propertyName)
        {
            CombatUnitConfig config = CreateConfig(tag: "TestUnit");
            SetProperty(config, propertyName, float.NaN);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("finite positive"));
        }

        [Test]
        public void Config_NonPositiveViewScale_IsRejected()
        {
            CombatUnitConfig config = CreateConfig(tag: "TestUnit");
            SetProperty(config, "_viewScale", 0f);

            Assert.That(config.TryValidateStats(out string error), Is.False);
            Assert.That(error, Does.Contain(nameof(CombatUnitConfig.ViewScale)));
        }

        [Test]
        public void Config_NonPositiveAttackRadius_IsRejected()
        {
            CombatUnitConfig config = CreateConfig(tag: "TestUnit");
            SetProperty(config, "_attackRadius", 0f);

            Assert.That(config.TryValidateStats(out string error), Is.False);
            Assert.That(error, Does.Contain(nameof(CombatUnitConfig.AttackRadius)));
        }

        [Test]
        public void Config_InfiniteMaxHealth_IsRejected()
        {
            CombatUnitConfig config = CreateConfig(tag: "TestUnit");
            SetProperty(config, "_maxHealth", float.PositiveInfinity);

            Assert.That(config.TryValidateStats(out string error), Is.False);
            Assert.That(error, Does.Contain(nameof(CombatUnitConfig.MaxHealth)));
        }

        private CombatUnitConfig CreateConfig(string tag)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            _createdObjects.Add(config);
            SetProperty(config, "_unitTag", tag);
            return config;
        }

        private ArmyPoint CreatePoint(CombatUnitConfig config)
        {
            GameObject host = new GameObject("ArmyPointUnderTest");
            _createdObjects.Add(host);
            ArmyPoint point = host.AddComponent<ArmyPoint>();
            if (config != null)
            {
                SerializedObject serialized = new SerializedObject(point);
                serialized.FindProperty("_unitConfig").objectReferenceValue = config;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return point;
        }

        private static void SetProperty(ScriptableObject asset, string propertyName, float value)
        {
            SerializedObject serialized = new SerializedObject(asset);
            serialized.FindProperty(propertyName).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetProperty(ScriptableObject asset, string propertyName, string value)
        {
            SerializedObject serialized = new SerializedObject(asset);
            serialized.FindProperty(propertyName).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
