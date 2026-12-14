using System;
using System.Reflection;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class EconomySystemTests
    {
        private const float Tolerance = 0.0001f;
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private BuildingTestWorld _world;
        private readonly System.Collections.Generic.List<EconomySystem> _economies =
            new System.Collections.Generic.List<EconomySystem>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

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
        }

        // ---------- EconomyConfig.TryValidate (11) ----------

        [TestCase(0f)]
        [TestCase(-1f)]
        public void TryValidate_NonPositiveCycleSeconds_Fails(float cycleSeconds)
        {
            EconomyConfig config = _world.CreateEconomyConfig(cycleSeconds);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_incomeCycleSeconds"));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_NonFiniteCycleSeconds_Fails(float cycleSeconds)
        {
            EconomyConfig config = _world.CreateEconomyConfig(cycleSeconds);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_incomeCycleSeconds"));
        }

        [TestCase(0)]
        [TestCase(-5)]
        public void TryValidate_NonPositiveStartingAmount_Fails(int amount)
        {
            EconomyConfig config = _world.CreateEconomyConfig(
                5f,
                new ResourceAmount(ResourceType.Wood, amount));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_startingResources"));
            Assert.That(error, Does.Contain("[0]"));
        }

        [Test]
        public void TryValidate_UndefinedStartingResourceType_Fails()
        {
            EconomyConfig config = _world.CreateEconomyConfig(5f, new ResourceAmount(ResourceType.Food, 10));
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_startingResources").GetArrayElementAtIndex(0).FindPropertyRelative("_type").intValue = 99;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_startingResources"));
            Assert.That(error, Does.Contain("[0]"));
        }

        [Test]
        public void TryValidate_DuplicateStartingResourceType_Fails()
        {
            EconomyConfig config = _world.CreateEconomyConfig(
                5f,
                new ResourceAmount(ResourceType.Food, 10),
                new ResourceAmount(ResourceType.Food, 20));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_startingResources"));
            Assert.That(error, Does.Contain("[1]"));
        }

        [Test]
        public void TryValidate_EmptyStartingResources_ReturnsTrue()
        {
            EconomyConfig config = _world.CreateEconomyConfig(5f);

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(config.StartingResources, Is.Empty);
        }

        [Test]
        public void TryValidate_ValidConfig_ReturnsTrue()
        {
            EconomyConfig config = _world.CreateEconomyConfig(
                4.5f,
                new ResourceAmount(ResourceType.Food, 50),
                new ResourceAmount(ResourceType.Wood, 200));

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(config.IncomeCycleSeconds, Is.EqualTo(4.5f));
            Assert.That(config.StartingResources.Count, Is.EqualTo(2));
        }

        // ---------- Balances and queries (4) ----------

        [Test]
        public void GetAmount_ReturnsStartingResourcesAndZeroForRest()
        {
            EconomySystem economy = CreateEconomy(
                5f,
                new ResourceAmount(ResourceType.Food, 50),
                new ResourceAmount(ResourceType.Iron, 100));

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(50));
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(0));
            Assert.That(economy.GetAmount(ResourceType.Iron), Is.EqualTo(100));
            Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(0));
            Assert.That(economy.GetAmount(ResourceType.Trophies), Is.EqualTo(0));
        }

        [Test]
        public void GetAmount_OutOfRangeType_ThrowsArgumentOutOfRangeException()
        {
            EconomySystem economy = CreateEconomy();

            Assert.Throws<ArgumentOutOfRangeException>(() => economy.GetAmount((ResourceType)(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => economy.GetAmount((ResourceType)99));
        }

        [Test]
        public void GetIncomePerCycle_OutOfRangeType_ThrowsArgumentOutOfRangeException()
        {
            EconomySystem economy = CreateEconomy();

            Assert.Throws<ArgumentOutOfRangeException>(() => economy.GetIncomePerCycle((ResourceType)(-1)));
            Assert.Throws<ArgumentOutOfRangeException>(() => economy.GetIncomePerCycle((ResourceType)99));
        }

        [Test]
        public void ResourceType_ValuesAreContiguousFromZero()
        {
            Array values = Enum.GetValues(typeof(ResourceType));
            EconomySystem economy = CreateEconomy();

            for (int i = 0; i < values.Length; i++)
            {
                Assert.That((int)values.GetValue(i), Is.EqualTo(i));
                Assert.That(economy.GetAmount((ResourceType)i), Is.EqualTo(0));
            }
        }

        // ---------- CanAfford / TrySpend (13) ----------

        [Test]
        public void CanAfford_EmptyCosts_ReturnsTrue()
        {
            EconomySystem economy = CreateEconomy();

            Assert.That(economy.CanAfford(Array.Empty<ResourceAmount>()), Is.True);
        }

        [Test]
        public void CanAfford_ExactBalance_ReturnsTrue()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 15));

            Assert.That(economy.CanAfford(new[] { new ResourceAmount(ResourceType.Wood, 15) }), Is.True);
        }

        [Test]
        public void CanAfford_ShortBalance_ReturnsFalse()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 14));

            Assert.That(economy.CanAfford(new[] { new ResourceAmount(ResourceType.Wood, 15) }), Is.False);
        }

        [Test]
        public void CanAfford_DuplicateTypesAggregated_ChecksSum()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 10));

            Assert.That(
                economy.CanAfford(new[]
                {
                    new ResourceAmount(ResourceType.Wood, 6),
                    new ResourceAmount(ResourceType.Wood, 4)
                }),
                Is.True);
            Assert.That(
                economy.CanAfford(new[]
                {
                    new ResourceAmount(ResourceType.Wood, 6),
                    new ResourceAmount(ResourceType.Wood, 5)
                }),
                Is.False);
        }

        [Test]
        public void CanAfford_NullCosts_LogsErrorAndReturnsFalse()
        {
            EconomySystem economy = CreateEconomy();

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.That(economy.CanAfford(null), Is.False);
        }

        [Test]
        public void TrySpend_NullCosts_LogsErrorReturnsFalseAndKeepsBalances()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 20));
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.That(economy.TrySpend(null), Is.False);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(20));
            Assert.That(changedCount, Is.EqualTo(0));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void TrySpend_NonPositiveEntryAmount_LogsErrorReturnsFalse(int amount)
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 20));

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Wood, amount) }), Is.False);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(20));
        }

        [Test]
        public void TrySpend_UndefinedEntryType_LogsErrorReturnsFalse()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 20));

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.That(economy.TrySpend(new[] { new ResourceAmount((ResourceType)99, 5) }), Is.False);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(20));
        }

        [Test]
        public void TrySpend_ExactBalance_DeductsToZeroAndRaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 15));
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Wood, 15) }), Is.True);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(0));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void TrySpend_MultiResource_DeductsAllAndRaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy(
                5f,
                new ResourceAmount(ResourceType.Wood, 30),
                new ResourceAmount(ResourceType.Food, 20));
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            bool spent = economy.TrySpend(new[]
            {
                new ResourceAmount(ResourceType.Wood, 15),
                new ResourceAmount(ResourceType.Food, 5)
            });

            Assert.That(spent, Is.True);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(15));
            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(15));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void TrySpend_ShortBalance_DeductsNothingAndRaisesNothing()
        {
            EconomySystem economy = CreateEconomy(
                5f,
                new ResourceAmount(ResourceType.Wood, 30),
                new ResourceAmount(ResourceType.Food, 4));
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            bool spent = economy.TrySpend(new[]
            {
                new ResourceAmount(ResourceType.Wood, 15),
                new ResourceAmount(ResourceType.Food, 5)
            });

            Assert.That(spent, Is.False);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(30));
            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(4));
            Assert.That(changedCount, Is.EqualTo(0));
        }

        [Test]
        public void TrySpend_EmptyCosts_ReturnsTrueAndRaisesNothing()
        {
            EconomySystem economy = CreateEconomy();
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            Assert.That(economy.TrySpend(Array.Empty<ResourceAmount>()), Is.True);
            Assert.That(changedCount, Is.EqualTo(0));
        }

        // ---------- SO channel (2) ----------

        [Test]
        public void TrySpend_ValidCosts_RaisesEconomyChangedEventOnce()
        {
            GameEvent changedEvent = _world.CreateGameEvent();
            int raisedCount = 0;
            changedEvent.Raised += () => raisedCount++;
            EconomySystem economy = CreateEconomy(
                5f,
                changedEvent,
                new ResourceAmount(ResourceType.Wood, 20));

            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Wood, 10) }), Is.True);
            Assert.That(raisedCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_GrantedIncome_RaisesEconomyChangedEventOnce()
        {
            GameEvent changedEvent = _world.CreateGameEvent();
            int raisedCount = 0;
            changedEvent.Raised += () => raisedCount++;
            EconomySystem economy = CreateEconomy(5f, changedEvent);
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);
            raisedCount = 0;

            economy.Tick(5f);

            Assert.That(raisedCount, Is.EqualTo(1));
            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(8));
        }

        // ---------- Reactive income (8) ----------

        [Test]
        public void BindBuildings_CountsExistingBuildingsImmediately()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem();
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);

            economy.BindBuildings(buildings);

            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(8f).Within(Tolerance));
        }

        [Test]
        public void BindBuildings_NullBuildings_ThrowsArgumentNullException()
        {
            EconomySystem economy = CreateEconomy();

            Assert.Throws<ArgumentNullException>(() => economy.BindBuildings(null));
        }

        [Test]
        public void BindBuildings_AlreadyBound_ThrowsInvalidOperationException()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);

            Assert.Throws<InvalidOperationException>(() => economy.BindBuildings(buildings));
        }

        [Test]
        public void BindBuildings_PlacedProducer_UpdatesIncomePerCycle()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);

            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(8f).Within(Tolerance));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void BindBuildings_BuildingBonusChanged_UpdatesIncomeImmediately()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            BoosterBuildingConfig mill = _world.CreateBoosterConfig("mill", "Mill", 1, 25f, null, farm);

            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);
            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(8f).Within(Tolerance));

            Assert.That(buildings.TryPlace(mill, BuildingTestWorld.SecondBuildableCell, out _), Is.True);
            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(10f).Within(Tolerance));
        }

        [Test]
        public void BindBuildings_DemolishedProducer_RevertsIncome()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);

            Assert.That(buildings.TryDemolish(BuildingTestWorld.BuildableCell), Is.True);

            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void BindBuildings_DestroyedProducer_RevertsIncome()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out BuildingBase building), Is.True);

            Assert.That(building.TakeDamage(building.MaxHp), Is.True);

            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(0f).Within(Tolerance));
        }

        // ---------- Возврат половины стоимости при сносе ----------

        [Test]
        public void Demolish_ReturnsHalfOfTheBuildCost()
        {
            ResourceAmount[] cost =
            {
                new ResourceAmount(ResourceType.Wood, 30),
                new ResourceAmount(ResourceType.Iron, 15),
                new ResourceAmount(ResourceType.People, 5)
            };
            EconomySystem economy = CreateEconomy(
                5f,
                new ResourceAmount(ResourceType.Wood, 100),
                new ResourceAmount(ResourceType.Iron, 100),
                new ResourceAmount(ResourceType.People, 20));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            BasicBuildingConfig barracks = _world.CreateBasicConfig("barracks", "Barracks", cost);
            Assert.That(buildings.TryPlace(barracks, BuildingTestWorld.BuildableCell, out _), Is.True);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(70));
            Assert.That(economy.GetAmount(ResourceType.Iron), Is.EqualTo(85));
            Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(15));

            Assert.That(buildings.TryDemolish(BuildingTestWorld.BuildableCell), Is.True);

            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(85), "Half of the wood comes back.");
            Assert.That(economy.GetAmount(ResourceType.Iron), Is.EqualTo(92), "Half of the iron comes back.");
            Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(17), "Half of the people comes back.");
        }

        [Test]
        public void Demolish_OddCost_RoundsTheRefundDown()
        {
            ResourceAmount[] cost = { new ResourceAmount(ResourceType.Wood, 7) };
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 20));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            BasicBuildingConfig basic = _world.CreateBasicConfig("basic", "Basic", cost);
            Assert.That(buildings.TryPlace(basic, BuildingTestWorld.BuildableCell, out _), Is.True);

            Assert.That(buildings.TryDemolish(BuildingTestWorld.BuildableCell), Is.True);

            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(16), "7 to spend, 3 back (7 / 2 rounded down).");
        }

        [Test]
        public void Demolish_BuildingWithoutBuildCost_ReturnsNothingAndKeepsRefundQuiet()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 20));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            BasicBuildingConfig basic = _world.CreateBasicConfig();
            Assert.That(buildings.TryPlace(basic, BuildingTestWorld.BuildableCell, out _), Is.True);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            Assert.That(buildings.TryDemolish(BuildingTestWorld.BuildableCell), Is.True);

            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(20));
            Assert.That(changedCount, Is.EqualTo(0), "A building with an empty cost is not a refund.");
        }

        [Test]
        public void DestroyedByDamage_ReturnsNoCost()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 100));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            BasicBuildingConfig basic = _world.CreateBasicConfig("basic", "Basic", new[] { new ResourceAmount(ResourceType.Wood, 20) });
            Assert.That(buildings.TryPlace(basic, BuildingTestWorld.BuildableCell, out BuildingBase building), Is.True);
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(80));

            Assert.That(building.TakeDamage(building.MaxHp), Is.True);

            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(80), "Only a manual demolition refunds.");
        }

        [Test]
        public void Demolish_RaisesChangedOncePerDemolition()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Wood, 100));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8,
                new[] { new ResourceAmount(ResourceType.Wood, 20) });
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            Assert.That(buildings.TryDemolish(BuildingTestWorld.BuildableCell), Is.True);

            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(0f).Within(Tolerance), "The income left with the building.");
            Assert.That(changedCount, Is.EqualTo(1), "The refund and the income drop are reported together, once.");
        }

        [Test]
        public void BindBuildings_PlacedNonProducerWithoutBonusChange_RaisesNoChanged()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            BasicBuildingConfig basic = _world.CreateBasicConfig();
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            Assert.That(buildings.TryPlace(basic, BuildingTestWorld.BuildableCell, out _), Is.True);

            Assert.That(changedCount, Is.EqualTo(0));
        }

        // ---------- Tick (9) ----------

        [Test]
        public void Tick_BelowOneCycle_DoesNothingAndRaisesNothing()
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(4.99f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(0));
            Assert.That(changedCount, Is.EqualTo(0));
        }

        [Test]
        public void Tick_ZeroDelta_DoesNothingAndRaisesNothing()
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(0f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(0));
            Assert.That(changedCount, Is.EqualTo(0));
        }

        [Test]
        public void Tick_ExactOneCycle_GrantsOneCycle()
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(5f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(8));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_LargeDelta_GrantsSpannedCyclesAndKeepsRemainder()
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(12f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(16));
            Assert.That(changedCount, Is.EqualTo(1));

            economy.Tick(3f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(24));
            Assert.That(changedCount, Is.EqualTo(2));
        }

        [Test]
        public void Tick_FractionalIncome_GrantsSixSixSixSevenAcrossFourCycles()
        {
            BuildingTestWorld townHallWorld = new BuildingTestWorld(useThreeByThreeTownHall: true);
            try
            {
                EconomyConfig config = townHallWorld.CreateEconomyConfig(5f);
                EconomySystem economy = new EconomySystem(config);
                _economies.Add(economy);
                ResourceBuildingConfig house = townHallWorld.CreateResourceConfig("house", "House", ResourceType.People, 5);
                TownHallBuildingConfig townHall = townHallWorld.CreateTownHallConfig(1, 25f, house);
                BuildingSystem buildings = townHallWorld.CreateBuildingSystem(economy, townHall);
                economy.BindBuildings(buildings);
                Assert.That(buildings.TryPlace(house, new Vector2Int(6, 8), out _), Is.True);
                Assert.That(economy.GetIncomePerCycle(ResourceType.People), Is.EqualTo(6.25f).Within(Tolerance));

                economy.Tick(5f);
                Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(6));

                economy.Tick(5f);
                Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(12));

                economy.Tick(5f);
                Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(18));

                economy.Tick(5f);
                Assert.That(economy.GetAmount(ResourceType.People), Is.EqualTo(25));
            }
            finally
            {
                townHallWorld.Dispose();
            }
        }

        [TestCase(-0.01f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Tick_InvalidDeltaTime_LogsErrorAndMakesNoProgress(float deltaTime)
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            economy.Tick(deltaTime);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(0));
            Assert.That(changedCount, Is.EqualTo(0));

            economy.Tick(4.99f);
            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(0));
        }

        [Test]
        public void Tick_ZeroIncome_RaisesNothing()
        {
            EconomySystem economy = CreateEconomy(5f);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(5f);

            Assert.That(changedCount, Is.EqualTo(0));
        }

        // ---------- Constructor and Dispose (9) ----------

        [Test]
        public void Constructor_NullConfig_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new EconomySystem(null));
        }

        [Test]
        public void Constructor_InvalidConfig_ThrowsArgumentException()
        {
            EconomyConfig invalid = _world.CreateEconomyConfig(0f);

            Assert.Throws<ArgumentException>(() => new EconomySystem(invalid));
        }

        [Test]
        public void Dispose_UnsubscribesFromBoundBuildings()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem();
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);

            economy.Dispose();
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);

            Assert.That(economy.GetIncomePerCycle(ResourceType.Food), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void Dispose_ClearsChangedSubscribers()
        {
            EconomySystem economy = CreateEconomy();
            economy.Changed += () => { };

            economy.Dispose();

            FieldInfo changedField = typeof(EconomySystem).GetField(
                "Changed",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(changedField, Is.Not.Null);
            Assert.That(changedField.GetValue(economy), Is.Null);
        }

        [Test]
        public void Dispose_CalledTwice_IsIdempotent()
        {
            EconomySystem economy = CreateEconomy();

            economy.Dispose();
            Assert.DoesNotThrow(() => economy.Dispose());
        }

        [Test]
        public void BindBuildings_AfterDispose_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy();
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.Dispose();

            Assert.Throws<ObjectDisposedException>(() => economy.BindBuildings(buildings));
        }

        [Test]
        public void Tick_AfterDispose_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy();
            economy.Dispose();

            Assert.Throws<ObjectDisposedException>(() => economy.Tick(5f));
        }

        [Test]
        public void CanAfford_AfterDispose_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy();
            economy.Dispose();

            Assert.Throws<ObjectDisposedException>(() => economy.CanAfford(Array.Empty<ResourceAmount>()));
        }

        [Test]
        public void TrySpend_AfterDispose_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy();
            economy.Dispose();

            Assert.Throws<ObjectDisposedException>(() => economy.TrySpend(Array.Empty<ResourceAmount>()));
        }

        // ---------- Upkeep and Grant (12) ----------

        [Test]
        public void SetUpkeep_ValidAmount_StoresUpkeep()
        {
            EconomySystem economy = CreateEconomy();

            economy.SetUpkeep(ResourceType.Food, 7);

            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(7));
        }

        [Test]
        public void SetUpkeep_InvalidAmount_LogsErrorAndKeepsValue()
        {
            EconomySystem economy = CreateEconomy();
            economy.SetUpkeep(ResourceType.Food, 5);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            economy.SetUpkeep(ResourceType.Food, -1);

            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(5));
            Assert.That(changedCount, Is.EqualTo(0));
        }

        [Test]
        public void SetUpkeep_UnchangedValue_DoesNotRaiseChanged()
        {
            EconomySystem economy = CreateEconomy();
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.SetUpkeep(ResourceType.Food, 5);
            economy.SetUpkeep(ResourceType.Food, 5);

            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void SetUpkeep_ChangedValue_RaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy();
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.SetUpkeep(ResourceType.Food, 5);

            Assert.That(changedCount, Is.EqualTo(1));

            economy.SetUpkeep(ResourceType.Food, 7);

            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(7));
            Assert.That(changedCount, Is.EqualTo(2));
        }

        [Test]
        public void Tick_DeductsUpkeepBeforeIncome()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Food, 20));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);
            economy.SetUpkeep(ResourceType.Food, 3);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(5f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(25));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_UpkeepExceedsStock_ClampsAtZero()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Food, 2));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            // Income on a different resource keeps the clamped Food balance observable in the same cycle.
            ResourceBuildingConfig sawmill = _world.CreateResourceConfig("sawmill", "Sawmill", ResourceType.Wood, 8);
            Assert.That(buildings.TryPlace(sawmill, BuildingTestWorld.BuildableCell, out _), Is.True);
            economy.SetUpkeep(ResourceType.Food, 5);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(5f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(0));
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(8));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Tick_ZeroUpkeep_DoesNotRaiseExtraChanged()
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            economy.SetUpkeep(ResourceType.Food, 0);
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Tick(5f);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(8));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void GetNetIncomePerCycle_ReturnsIncomeMinusUpkeep()
        {
            EconomySystem economy = CreateEconomyWithFarm(5f, 8);
            economy.SetUpkeep(ResourceType.Food, 3);

            Assert.That(economy.GetNetIncomePerCycle(ResourceType.Food), Is.EqualTo(5f).Within(Tolerance));

            economy.SetUpkeep(ResourceType.Food, 0);

            Assert.That(economy.GetNetIncomePerCycle(ResourceType.Food), Is.EqualTo(8f).Within(Tolerance));
            Assert.That(
                economy.GetNetIncomePerCycle(ResourceType.Food),
                Is.EqualTo(economy.GetIncomePerCycle(ResourceType.Food)).Within(Tolerance));
        }

        [Test]
        public void Grant_PositiveAmount_AddsAndRaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Food, 10));
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            economy.Grant(ResourceType.Food, 10);

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(20));
            Assert.That(changedCount, Is.EqualTo(1));
        }

        [Test]
        public void Grant_NonPositiveAmount_LogsErrorAndDoesNotChange()
        {
            EconomySystem economy = CreateEconomy(5f, new ResourceAmount(ResourceType.Food, 10));
            int changedCount = 0;
            economy.Changed += () => changedCount++;

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.DoesNotThrow(() => economy.Grant(ResourceType.Food, 0));

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.DoesNotThrow(() => economy.Grant(ResourceType.Food, -3));

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(10));
            Assert.That(changedCount, Is.EqualTo(0));
        }

        [Test]
        public void Grant_UndefinedResource_LogsErrorAndDoesNotThrow()
        {
            EconomySystem economy = CreateEconomy(
                5f,
                new ResourceAmount(ResourceType.Food, 10),
                new ResourceAmount(ResourceType.Wood, 20));

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            Assert.DoesNotThrow(() => economy.Grant((ResourceType)999, 1));

            Assert.That(economy.GetAmount(ResourceType.Food), Is.EqualTo(10));
            Assert.That(economy.GetAmount(ResourceType.Wood), Is.EqualTo(20));
        }

        [Test]
        public void Grant_AfterDispose_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy();
            economy.Dispose();

            Assert.Throws<ObjectDisposedException>(() => economy.Grant(ResourceType.Food, 1));
        }

        // ---------- Helpers ----------

        private EconomySystem CreateEconomy(float cycleSeconds = 5f, params ResourceAmount[] startingResources)
        {
            return CreateEconomy(cycleSeconds, null, startingResources);
        }

        private EconomySystem CreateEconomy(
            float cycleSeconds,
            GameEvent changedEvent,
            params ResourceAmount[] startingResources)
        {
            EconomyConfig config = _world.CreateEconomyConfig(cycleSeconds, startingResources);
            EconomySystem economy = new EconomySystem(config, changedEvent);
            _economies.Add(economy);
            return economy;
        }

        private EconomySystem CreateEconomyWithFarm(float cycleSeconds, int baseOutput)
        {
            EconomySystem economy = CreateEconomy(cycleSeconds);
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, baseOutput);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);
            return economy;
        }
    }
}
