using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Population;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class PopulationSystemTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private BuildingTestWorld _world;
        private readonly List<PopulationSystem> _populations = new List<PopulationSystem>();
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();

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

            for (int i = _populations.Count - 1; i >= 0; i--)
            {
                if (_populations[i] != null)
                {
                    _populations[i].Dispose();
                }
            }

            _populations.Clear();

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

        // ---------- Constructor (4) ----------

        [Test]
        public void Constructor_NullBuildings_ThrowsArgumentNullException()
        {
            EconomySystem economy = CreateEconomy(10);

            Assert.Throws<ArgumentNullException>(() => new PopulationSystem(null, economy, CreatePopulationConfig()));
        }

        [Test]
        public void Constructor_NullEconomy_ThrowsArgumentNullException()
        {
            BuildingSystem buildings = _world.CreateBuildingSystem();

            Assert.Throws<ArgumentNullException>(() => new PopulationSystem(buildings, null, CreatePopulationConfig()));
        }

        [Test]
        public void Constructor_NullConfig_ThrowsArgumentNullException()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);

            Assert.Throws<ArgumentNullException>(() => new PopulationSystem(buildings, economy, null));
        }

        [Test]
        public void Constructor_InvalidConfig_ThrowsArgumentException()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            PopulationConfig config = CreatePopulationConfig(0);

            Assert.Throws<ArgumentException>(() => new PopulationSystem(buildings, economy, config));
        }

        // ---------- Indicators (5) ----------

        [Test]
        public void Initial_HousingCapacity_SumsOnlyHouses()
        {
            BuildingTestWorld townHallWorld = new BuildingTestWorld(useThreeByThreeTownHall: true);
            try
            {
                EconomySystem economy = CreateEconomy(100, townHallWorld);
                HousingBuildingConfig house = CreateHousingConfig(5, townHallWorld);
                TownHallBuildingConfig townHall = townHallWorld.CreateTownHallConfig(1, 25f, house);
                BuildingSystem buildings = townHallWorld.CreateBuildingSystem(economy, townHall);
                economy.BindBuildings(buildings);
                Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
                Assert.That(buildings.TryPlace(house, BuildingTestWorld.SecondBuildableCell, out _), Is.True);

                PopulationSystem population = CreatePopulation(
                    economy,
                    buildings,
                    CreatePopulationConfig(1, townHallWorld));

                Assert.That(population.HousingCapacity, Is.EqualTo(10));
            }
            finally
            {
                townHallWorld.Dispose();
            }
        }

        [Test]
        public void Initial_FeedableCapacity_FromFoodStock()
        {
            EconomySystem economy = CreateEconomy(46);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);

            Assert.That(population.FeedableCapacity, Is.EqualTo(46));
        }

        [Test]
        public void Cap_IsMinOfHousingAndFeedable()
        {
            EconomySystem economy = CreateEconomy(6);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceTwoHouses(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);

            Assert.That(population.HousingCapacity, Is.EqualTo(10));
            Assert.That(population.FeedableCapacity, Is.EqualTo(6));
            Assert.That(population.Cap, Is.EqualTo(6));
        }

        [Test]
        public void Available_IsCapMinusCurrent()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);

            Assert.That(population.TryAdd(3), Is.True);

            Assert.That(population.Current, Is.EqualTo(3));
            Assert.That(population.Cap, Is.EqualTo(5));
            Assert.That(population.Available, Is.EqualTo(2));
        }

        [Test]
        public void ThreeIndicators_TrackedSeparately()
        {
            EconomySystem economy = CreateEconomy(6);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceTwoHouses(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);

            Assert.That(population.TryAdd(2), Is.True);

            Assert.That(population.Current, Is.EqualTo(2));
            Assert.That(population.HousingCapacity, Is.EqualTo(10));
            Assert.That(population.FeedableCapacity, Is.EqualTo(6));
            Assert.That(population.Cap, Is.EqualTo(6));
            Assert.That(population.Available, Is.EqualTo(4));
        }

        // ---------- Mutations (6) ----------

        [Test]
        public void TryAdd_WithinCap_AddsAndRaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceTwoHouses(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            int changed = 0;
            population.Changed += () => changed++;

            Assert.That(population.TryAdd(2), Is.True);

            Assert.That(population.Current, Is.EqualTo(2));
            Assert.That(changed, Is.EqualTo(1));
        }

        [Test]
        public void TryAdd_BeyondCap_ReturnsFalseWithoutChange()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            int changed = 0;
            population.Changed += () => changed++;

            Assert.That(population.TryAdd(6), Is.False);

            Assert.That(population.Current, Is.Zero);
            Assert.That(changed, Is.Zero);
            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.Zero);
        }

        [Test]
        public void ForceAdd_AboveCap_AddsAndRaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            int changed = 0;
            population.Changed += () => changed++;

            population.ForceAdd(7);

            Assert.That(population.Current, Is.EqualTo(7));
            Assert.That(changed, Is.EqualTo(1));
        }

        [Test]
        public void Remove_DecreasesAndRaisesChangedOnce()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.TryAdd(4), Is.True);
            int changed = 0;
            population.Changed += () => changed++;

            population.Remove(2);

            Assert.That(population.Current, Is.EqualTo(2));
            Assert.That(changed, Is.EqualTo(1));
        }

        [Test]
        public void Remove_BelowZero_ClampsAtZero()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.TryAdd(2), Is.True);

            population.Remove(5);

            Assert.That(population.Current, Is.Zero);
        }

        [Test]
        public void Remove_NonPositive_DoesNothing()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.TryAdd(2), Is.True);
            int changed = 0;
            population.Changed += () => changed++;

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            population.Remove(0);
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            population.Remove(-3);

            Assert.That(population.Current, Is.EqualTo(2));
            Assert.That(changed, Is.Zero);
        }

        // ---------- Upkeep (2) ----------

        [Test]
        public void Upkeep_SetOnTryAdd()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);

            Assert.That(population.TryAdd(3), Is.True);

            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(population.Current));
            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(3));
        }

        [Test]
        public void Upkeep_RecalculatedOnRemove()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PlaceHouse(buildings);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.TryAdd(4), Is.True);

            population.Remove(2);

            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(2));
        }

        // ---------- Reactivity (4) ----------

        [Test]
        public void HousingCapacity_RecalculatedOnBuildingPlaced()
        {
            EconomySystem economy = CreateEconomy(100);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.HousingCapacity, Is.Zero);

            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);

            Assert.That(population.HousingCapacity, Is.EqualTo(5));
        }

        [Test]
        public void HousingCapacity_RecalculatedOnBuildingRemoved()
        {
            EconomySystem economy = CreateEconomy(100);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.HousingCapacity, Is.EqualTo(5));

            Assert.That(buildings.TryDemolish(BuildingTestWorld.BuildableCell), Is.True);

            Assert.That(population.HousingCapacity, Is.Zero);
        }

        [Test]
        public void HousingCapacity_RecalculatedOnBonusChanged()
        {
            EconomySystem economy = CreateEconomy(100);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            HousingBuildingConfig house = CreateHousingConfig(5);
            BoosterBuildingConfig mill = _world.CreateBoosterConfig("mill", "Mill", 1, 25f, null, house);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.HousingCapacity, Is.EqualTo(5));

            Assert.That(buildings.TryPlace(mill, BuildingTestWorld.SecondBuildableCell, out _), Is.True);

            Assert.That(population.HousingCapacity, Is.EqualTo(6));
        }

        [Test]
        public void FeedableCapacity_RecalculatedOnEconomyChanged()
        {
            EconomySystem economy = CreateEconomy(6);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.FeedableCapacity, Is.EqualTo(6));

            economy.Grant(ResourceType.Food, 4);

            Assert.That(population.FeedableCapacity, Is.EqualTo(10));
        }

        // ---------- Change notification (1) ----------

        [Test]
        public void Changed_RaisedOncePerRealChange()
        {
            EconomySystem economy = CreateEconomy(100);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);
            int changed = 0;
            population.Changed += () => changed++;

            BasicBuildingConfig well = _world.CreateBasicConfig("well", "Well");
            Assert.That(buildings.TryPlace(well, BuildingTestWorld.BuildableCell, out _), Is.True);
            Assert.That(changed, Is.Zero);

            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.SecondBuildableCell, out _), Is.True);
            Assert.That(changed, Is.EqualTo(1));
        }

        // ---------- Dispose (4) ----------

        [Test]
        public void Dispose_UnsubscribesAndClearsUpkeep()
        {
            EconomySystem economy = CreateEconomy(100);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
            PopulationSystem population = CreatePopulation(economy, buildings);
            Assert.That(population.TryAdd(2), Is.True);
            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.EqualTo(2));

            population.Dispose();

            Assert.That(buildings.TryPlace(house, BuildingTestWorld.SecondBuildableCell, out _), Is.True);
            Assert.That(population.HousingCapacity, Is.EqualTo(5));
            Assert.That(economy.GetUpkeepPerCycle(ResourceType.Food), Is.Zero);
            Assert.DoesNotThrow(() => population.Dispose());
        }

        [Test]
        public void PostDispose_TryAdd_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);
            population.Dispose();

            Assert.Throws<ObjectDisposedException>(() => population.TryAdd(1));
        }

        [Test]
        public void PostDispose_ForceAdd_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);
            population.Dispose();

            Assert.Throws<ObjectDisposedException>(() => population.ForceAdd(1));
        }

        [Test]
        public void PostDispose_Remove_ThrowsObjectDisposedException()
        {
            EconomySystem economy = CreateEconomy(10);
            BuildingSystem buildings = CreateBoundBuildings(economy);
            PopulationSystem population = CreatePopulation(economy, buildings);
            population.Dispose();

            Assert.Throws<ObjectDisposedException>(() => population.Remove(1));
        }

        // ---------- Helpers ----------

        private EconomySystem CreateEconomy(int food, BuildingTestWorld world = null)
        {
            BuildingTestWorld target = world ?? _world;
            EconomyConfig config = target.CreateEconomyConfig(5f, new ResourceAmount(ResourceType.Food, food));
            EconomySystem economy = new EconomySystem(config);
            _economies.Add(economy);
            return economy;
        }

        private BuildingSystem CreateBoundBuildings(EconomySystem economy)
        {
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            return buildings;
        }

        private PopulationConfig CreatePopulationConfig(int foodPerResidentPerCycle = 1, BuildingTestWorld world = null)
        {
            BuildingTestWorld target = world ?? _world;
            PopulationConfig config = target.Track(ScriptableObject.CreateInstance<PopulationConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_foodPerResidentPerCycle").intValue = foodPerResidentPerCycle;
            serialized.FindProperty("_countSceneArmies").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private HousingBuildingConfig CreateHousingConfig(
            int housingCapacity = 5,
            BuildingTestWorld world = null,
            string id = "house")
        {
            BuildingTestWorld target = world ?? _world;
            HousingBuildingConfig config = target.Track(ScriptableObject.CreateInstance<HousingBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = "House";
            serialized.FindProperty("_prefab").objectReferenceValue = target.CreatePrefabStub();
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_housingCapacity").intValue = housingCapacity;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private PopulationSystem CreatePopulation(
            EconomySystem economy,
            BuildingSystem buildings,
            PopulationConfig config = null)
        {
            PopulationSystem population = new PopulationSystem(buildings, economy, config ?? CreatePopulationConfig());
            _populations.Add(population);
            return population;
        }

        private void PlaceHouse(BuildingSystem buildings)
        {
            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
        }

        private void PlaceTwoHouses(BuildingSystem buildings)
        {
            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.SecondBuildableCell, out _), Is.True);
        }
    }
}
