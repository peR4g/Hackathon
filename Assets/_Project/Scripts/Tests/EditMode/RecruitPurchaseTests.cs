using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Population;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class RecruitPurchaseTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private const int FoodStock = 100;
        private const int BarracksCapacity = 5;

        private readonly List<PopulationSystem> _populations = new List<PopulationSystem>();
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();
        private readonly List<RecruitBuilding> _barracks = new List<RecruitBuilding>();

        private BuildingTestWorld _world;
        private EconomySystem _economy;
        private BuildingSystem _buildings;
        private PopulationSystem _population;
        private RecruitBuilding _recruitBuilding;
        private CombatUnitConfig _unitConfig;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);

            _world = new BuildingTestWorld();
            _economy = CreateEconomy(FoodStock);
            _buildings = _world.CreateBuildingSystem(_economy);
            _economy.BindBuildings(_buildings);

            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(_buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);

            _population = new PopulationSystem(_buildings, _economy, CreatePopulationConfig());
            _populations.Add(_population);

            _recruitBuilding = new RecruitBuilding(
                CreateRecruitConfig(BarracksCapacity),
                new Vector2Int(10, 10));
            _barracks.Add(_recruitBuilding);

            _unitConfig = _world.Track(ScriptableObject.CreateInstance<CombatUnitConfig>());
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            for (int i = _populations.Count - 1; i >= 0; i--)
            {
                if (_populations[i] != null)
                {
                    _populations[i].Dispose();
                }
            }

            _populations.Clear();

            for (int i = _barracks.Count - 1; i >= 0; i--)
            {
                if (_barracks[i] != null)
                {
                    _barracks[i].Dispose();
                }
            }

            _barracks.Clear();

            for (int i = _economies.Count - 1; i >= 0; i--)
            {
                if (_economies[i] != null)
                {
                    _economies[i].Dispose();
                }
            }

            _economies.Clear();

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            _economy = null;
            _buildings = null;
            _population = null;
            _recruitBuilding = null;
            _unitConfig = null;
        }

        // ---------- Constructor ----------

        [Test]
        public void Constructor_NullArguments_ThrowArgumentNullException()
        {
            ArgumentNullException costHandler = Assert.Throws<ArgumentNullException>(
                () => new RecruitPurchase(null, _population, _recruitBuilding));
            ArgumentNullException population = Assert.Throws<ArgumentNullException>(
                () => new RecruitPurchase(_economy, null, _recruitBuilding));
            ArgumentNullException barracks = Assert.Throws<ArgumentNullException>(
                () => new RecruitPurchase(_economy, _population, null));

            Assert.That(costHandler.ParamName, Is.EqualTo("costHandler"));
            Assert.That(population.ParamName, Is.EqualTo("population"));
            Assert.That(barracks.ParamName, Is.EqualTo("barracks"));
        }

        // ---------- Purchase ----------

        [Test]
        public void TryPurchase_Success_SpendsResourcesAddsPopulationAndRegistersBarracks()
        {
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit(new ResourceAmount(ResourceType.Food, 10));

            bool result = purchase.TryPurchase(unit, 2, out string error);

            Assert.That(result, Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock - 20));
            Assert.That(_population.Current, Is.EqualTo(2));
            Assert.That(_recruitBuilding.AliveRecruited, Is.EqualTo(2));
        }

        [Test]
        public void TryPurchase_InsufficientResources_FailsWithoutChanges()
        {
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit(new ResourceAmount(ResourceType.Food, FoodStock + 1));

            bool result = purchase.TryPurchase(unit, 1, out string error);

            Assert.That(result, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock));
            Assert.That(_population.Current, Is.Zero);
            Assert.That(_recruitBuilding.AliveRecruited, Is.Zero);
        }

        [Test]
        public void TryPurchase_NoPopulation_FailsWithoutChanges()
        {
            _population.ForceAdd(BarracksCapacity);
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit(new ResourceAmount(ResourceType.Food, 1));

            bool result = purchase.TryPurchase(unit, 1, out string error);

            Assert.That(result, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock));
            Assert.That(_population.Current, Is.EqualTo(BarracksCapacity));
            Assert.That(_recruitBuilding.AliveRecruited, Is.Zero);
        }

        [Test]
        public void TryPurchase_BarracksFull_FailsWithoutChanges()
        {
            Assert.That(_recruitBuilding.TryRegisterRecruited(BarracksCapacity), Is.True);
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit(new ResourceAmount(ResourceType.Food, 1));

            bool result = purchase.TryPurchase(unit, 1, out string error);

            Assert.That(result, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock));
            Assert.That(_population.Current, Is.Zero);
            Assert.That(_recruitBuilding.AliveRecruited, Is.EqualTo(BarracksCapacity));
        }

        [Test]
        public void TryPurchase_SpendFailsAfterAffordable_RollsBackPopulationAndBarracks()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            FakeCostHandler handler = new FakeCostHandler { CanAffordResult = true, TrySpendResult = false };
            RecruitPurchase purchase = new RecruitPurchase(handler, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit(new ResourceAmount(ResourceType.Food, 10));

            bool result = purchase.TryPurchase(unit, 2, out string error);

            Assert.That(result, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(handler.CanAffordCalls, Is.EqualTo(1));
            Assert.That(handler.TrySpendCalls, Is.EqualTo(1));
            Assert.That(_population.Current, Is.Zero);
            Assert.That(_recruitBuilding.AliveRecruited, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void TryPurchase_InvalidCount_Fails(int count)
        {
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit(new ResourceAmount(ResourceType.Food, 1));

            bool result = purchase.TryPurchase(unit, count, out string error);

            Assert.That(result, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock));
            Assert.That(_population.Current, Is.Zero);
            Assert.That(_recruitBuilding.AliveRecruited, Is.Zero);
        }

        [Test]
        public void TryPurchase_EmptyUnitId_Fails()
        {
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = new UnitCatalog.Unit(
                string.Empty,
                "Мечник",
                _unitConfig,
                new[] { new ResourceAmount(ResourceType.Food, 1) });

            bool result = purchase.TryPurchase(unit, 1, out string error);

            Assert.That(result, Is.False);
            Assert.That(error, Is.Not.Empty);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock));
            Assert.That(_population.Current, Is.Zero);
            Assert.That(_recruitBuilding.AliveRecruited, Is.Zero);
        }

        [Test]
        public void TryPurchase_FreeUnit_SucceedsWithoutSpending()
        {
            RecruitPurchase purchase = new RecruitPurchase(_economy, _population, _recruitBuilding);
            UnitCatalog.Unit unit = CreateUnit();

            bool result = purchase.TryPurchase(unit, 2, out string error);

            Assert.That(result, Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(_economy.GetAmount(ResourceType.Food), Is.EqualTo(FoodStock));
            Assert.That(_population.Current, Is.EqualTo(2));
            Assert.That(_recruitBuilding.AliveRecruited, Is.EqualTo(2));
        }

        // ---------- AggregateCost ----------

        [Test]
        public void AggregateCost_MultipliesAndSumsDuplicateTypes()
        {
            var unitCost = new[]
            {
                new ResourceAmount(ResourceType.Food, 5),
                new ResourceAmount(ResourceType.Wood, 2),
                new ResourceAmount(ResourceType.Food, 3)
            };

            IReadOnlyList<ResourceAmount> cost = RecruitPurchase.AggregateCost(unitCost, 2);

            Assert.That(cost.Count, Is.EqualTo(2));
            Assert.That(cost[0].Type, Is.EqualTo(ResourceType.Food));
            Assert.That(cost[0].Amount, Is.EqualTo(16));
            Assert.That(cost[1].Type, Is.EqualTo(ResourceType.Wood));
            Assert.That(cost[1].Amount, Is.EqualTo(4));
        }

        [Test]
        public void AggregateCost_EmptyOrInvalidCount_ReturnsEmpty()
        {
            var unitCost = new[] { new ResourceAmount(ResourceType.Food, 5) };

            Assert.That(RecruitPurchase.AggregateCost(null, 1), Is.Empty);
            Assert.That(RecruitPurchase.AggregateCost(Array.Empty<ResourceAmount>(), 1), Is.Empty);
            Assert.That(RecruitPurchase.AggregateCost(unitCost, 0), Is.Empty);
            Assert.That(RecruitPurchase.AggregateCost(unitCost, -1), Is.Empty);
        }

        [Test]
        public void AggregateCost_PreservesFirstSeenOrder()
        {
            var unitCost = new[]
            {
                new ResourceAmount(ResourceType.Wood, 1),
                new ResourceAmount(ResourceType.Food, 2),
                new ResourceAmount(ResourceType.Iron, 3),
                new ResourceAmount(ResourceType.Wood, 4)
            };

            IReadOnlyList<ResourceAmount> cost = RecruitPurchase.AggregateCost(unitCost, 1);

            Assert.That(cost.Count, Is.EqualTo(3));
            Assert.That(cost[0].Type, Is.EqualTo(ResourceType.Wood));
            Assert.That(cost[0].Amount, Is.EqualTo(5));
            Assert.That(cost[1].Type, Is.EqualTo(ResourceType.Food));
            Assert.That(cost[1].Amount, Is.EqualTo(2));
            Assert.That(cost[2].Type, Is.EqualTo(ResourceType.Iron));
            Assert.That(cost[2].Amount, Is.EqualTo(3));
        }

        // ---------- Helpers ----------

        private EconomySystem CreateEconomy(int food)
        {
            EconomyConfig config = _world.CreateEconomyConfig(
                5f,
                new ResourceAmount(ResourceType.Food, food));
            EconomySystem economy = new EconomySystem(config);
            _economies.Add(economy);
            return economy;
        }

        private PopulationConfig CreatePopulationConfig()
        {
            PopulationConfig config = _world.Track(ScriptableObject.CreateInstance<PopulationConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_foodPerResidentPerCycle").intValue = 1;
            serialized.FindProperty("_countSceneArmies").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private HousingBuildingConfig CreateHousingConfig(int housingCapacity)
        {
            HousingBuildingConfig config = _world.Track(ScriptableObject.CreateInstance<HousingBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "house";
            serialized.FindProperty("_displayName").stringValue = "House";
            serialized.FindProperty("_prefab").objectReferenceValue = _world.CreatePrefabStub();
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_housingCapacity").intValue = housingCapacity;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private RecruitBuildingConfig CreateRecruitConfig(int maxUnits)
        {
            RecruitBuildingConfig config = _world.Track(ScriptableObject.CreateInstance<RecruitBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "barracks";
            serialized.FindProperty("_displayName").stringValue = "Barracks";
            serialized.FindProperty("_prefab").objectReferenceValue = _world.CreatePrefabStub();
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            SerializedProperty ids = serialized.FindProperty("_unlockedUnitIds");
            ids.arraySize = 1;
            ids.GetArrayElementAtIndex(0).stringValue = "melee";
            serialized.FindProperty("_maxUnits").intValue = maxUnits;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private UnitCatalog.Unit CreateUnit(params ResourceAmount[] cost)
        {
            return new UnitCatalog.Unit("melee", "Мечник", _unitConfig, cost);
        }

        private sealed class FakeCostHandler : IResourceCostHandler
        {
            public bool CanAffordResult = true;
            public bool TrySpendResult = true;
            public int CanAffordCalls;
            public int TrySpendCalls;

            public bool CanAfford(IReadOnlyList<ResourceAmount> costs)
            {
                CanAffordCalls++;
                return CanAffordResult;
            }

            public bool TrySpend(IReadOnlyList<ResourceAmount> costs)
            {
                TrySpendCalls++;
                return TrySpendResult;
            }
        }
    }
}
