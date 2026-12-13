using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class HousingBuildingTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Config_ValidWithCapacity_Validates()
        {
            HousingBuildingConfig config = CreateHousingConfig(5);

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(error, Is.Null);
        }

        [Test]
        public void Config_ZeroCapacity_FailsValidation()
        {
            HousingBuildingConfig config = CreateHousingConfig(0);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain(nameof(BuildingConfigBase.HousingCapacity)));
        }

        [Test]
        public void Config_NegativeCapacity_FailsValidation()
        {
            HousingBuildingConfig config = CreateHousingConfig(-1);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_housingCapacity"));
        }

        [Test]
        public void CreateBuilding_ReturnsHousingBuilding()
        {
            HousingBuildingConfig config = CreateHousingConfig(5);

            BuildingBase building = config.CreateBuilding(Vector2Int.zero);
            try
            {
                Assert.That(building, Is.InstanceOf<HousingBuilding>());
            }
            finally
            {
                building.Dispose();
            }
        }

        [Test]
        public void HousingCapacity_NoAdjacency_IsFive()
        {
            HousingBuildingConfig config = CreateHousingConfig(5);
            HousingBuilding building = new HousingBuilding(config, Vector2Int.zero);
            try
            {
                Assert.That(building.AdjacencyBonusMultiplier, Is.EqualTo(1f));
                Assert.That(building.HousingCapacity, Is.EqualTo(5));
            }
            finally
            {
                building.Dispose();
            }
        }

        [Test]
        public void HousingCapacity_WithAdjacencyMultiplier_Floors()
        {
            BuildingTestWorld world = new BuildingTestWorld();
            try
            {
                HousingBuildingConfig house = CreateHousingConfig(5);
                BoosterBuildingConfig mill = world.CreateBoosterConfig("mill", "Mill", 1, 25f, null, house);
                BuildingSystem buildings = world.CreateBuildingSystem();
                Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out BuildingBase placed), Is.True);
                Assert.That(buildings.TryPlace(mill, BuildingTestWorld.SecondBuildableCell, out _), Is.True);

                Assert.That(placed.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(0.0001f));
                Assert.That(placed.HousingCapacity, Is.EqualTo(6));
            }
            finally
            {
                world.Dispose();
            }
        }

        [Test]
        public void BuildingConfigBase_DefaultHousingCapacity_IsZero()
        {
            BasicBuildingConfig config = Track(ScriptableObject.CreateInstance<BasicBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "basic";
            serialized.FindProperty("_displayName").stringValue = "Basic";
            serialized.FindProperty("_prefab").objectReferenceValue = Track(new GameObject("BasicPrefab"));
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.HousingCapacity, Is.Zero);
        }

        [Test]
        public void HousingBuilding_CanDemolish_True()
        {
            HousingBuildingConfig config = CreateHousingConfig(5);
            HousingBuilding building = new HousingBuilding(config, Vector2Int.zero);
            try
            {
                Assert.That(building.CanDemolish, Is.True);
            }
            finally
            {
                building.Dispose();
            }
        }

        // ---------- Helpers ----------

        private HousingBuildingConfig CreateHousingConfig(int housingCapacity)
        {
            HousingBuildingConfig config = Track(ScriptableObject.CreateInstance<HousingBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "house";
            serialized.FindProperty("_displayName").stringValue = "House";
            serialized.FindProperty("_prefab").objectReferenceValue = Track(new GameObject("HousePrefab"));
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_housingCapacity").intValue = housingCapacity;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private T Track<T>(T obj)
            where T : UnityEngine.Object
        {
            if (obj != null)
            {
                _createdObjects.Add(obj);
            }

            return obj;
        }
    }
}
