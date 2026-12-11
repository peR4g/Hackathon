using System;
using System.Collections.Generic;
using System.Globalization;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    /// <summary>
    /// Stage 3 contracts of BuildingSystem: town hall auto-spawn and the reactive adjacency bonus.
    /// Config validation and factories of the role classes are covered in BuildingSystemTests.
    /// </summary>
    public sealed class BuildingAdjacencyTests
    {
        private const float Tolerance = 0.0001f;

        // 17x17 grid, 3x3 town hall, 7x7 inner zone: town hall cells 7..9, buildable cells 5..11.
        private static readonly Vector2Int TownHallCentre = new Vector2Int(8, 8);

        // The same grid with a single reserved town hall cell leaves (6, 6) with eight buildable neighbours (5..7).
        private static readonly Vector2Int BoosterCell = new Vector2Int(6, 6);
        private static readonly Vector2Int[] DistanceTwoCells =
        {
            new Vector2Int(8, 6), new Vector2Int(6, 8), new Vector2Int(5, 8), new Vector2Int(8, 5)
        };
        private static readonly Vector2Int[] DistanceThreeCells =
        {
            new Vector2Int(9, 6), new Vector2Int(6, 9), new Vector2Int(5, 9), new Vector2Int(9, 5)
        };

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();
        private readonly List<BuildingSystem> _systems = new List<BuildingSystem>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            foreach (BuildingSystem system in _systems)
            {
                if (system != null)
                {
                    system.Dispose();
                }
            }

            _systems.Clear();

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

        // ---------- Town hall spawn ----------

        [Test]
        public void Constructor_TownHallConfig_SpawnsSingleTownHallOnTheReservedRect()
        {
            GridSystem grid = CreateTownHallGrid();
            IWalkabilityGrid walkability = grid;

            BuildingSystem system = CreateSystem(grid, CreateTownHallConfig(1, 25f, CreateHouseConfig()));

            Assert.That(system.Buildings.Count, Is.EqualTo(1));
            BuildingBase townHall = system.Buildings[0];
            Assert.That(townHall, Is.InstanceOf<TownHallBuilding>());
            Assert.That(townHall.OriginCell, Is.EqualTo(TownHallCentre));
            Assert.That(townHall.OccupiedCells.Count, Is.EqualTo(9));

            foreach (Vector2Int cell in townHall.OccupiedCells)
            {
                Assert.That(grid.Layout.TownHallRect.Contains(cell), Is.True, $"cell {cell} left the town hall rect");
                Assert.That(system.TryGetBuilding(cell, out BuildingBase at), Is.True, $"no building at {cell}");
                Assert.That(at, Is.SameAs(townHall));
                Assert.That(grid.TryGetCell(cell, out GridCell value) && value.Occupant == CellOccupantType.TownHall, Is.True, $"occupant at {cell}");
                Assert.That(grid.CanBuildAt(cell), Is.False, $"cell {cell} became buildable");
                Assert.That(walkability.IsWalkable(cell), Is.False, $"cell {cell} became walkable");
            }
        }

        [Test]
        public void Constructor_TownHallSpawn_RaisesNoBuildingPlaced()
        {
            BuildingEvent placedEvent = CreateEvent<BuildingEvent>();
            int soPlaced = 0;
            placedEvent.Raised += _ => soPlaced++;

            BuildingSystem system = CreateSystem(
                CreateTownHallGrid(),
                CreateTownHallConfig(1, 25f, CreateHouseConfig()),
                placedEvent: placedEvent);

            Assert.That(system.Buildings.Count, Is.EqualTo(1));
            Assert.That(soPlaced, Is.EqualTo(0));
        }

        [Test]
        public void Constructor_NullTownHallConfig_SpawnsNothing()
        {
            BuildingSystem system = CreateSystem(CreateTownHallGrid());

            Assert.That(system.Buildings, Is.Empty);
            Assert.That(system.TryGetBuilding(TownHallCentre, out _), Is.False);
        }

        [Test]
        public void Constructor_InvalidTownHallConfig_ThrowsArgumentExceptionNamingTheConfig()
        {
            TownHallBuildingConfig noTargets = CreateTownHallConfig(1, 25f, null);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => CreateSystem(CreateTownHallGrid(), noTargets));

            Assert.That(exception.ParamName, Is.EqualTo("townHallConfig"));
        }

        [TestCase(1, 1)]
        [TestCase(5, 5)]
        [TestCase(3, 1)]
        [TestCase(3, 5)]
        public void Constructor_TownHallFootprintDifferentFromRect_ThrowsArgumentException(int x, int y)
        {
            TownHallBuildingConfig config = CreateTownHallConfig(1, 25f, CreateHouseConfig(), footprint: new Vector2Int(x, y));

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => CreateSystem(CreateTownHallGrid(), config));

            Assert.That(exception.ParamName, Is.EqualTo("townHallConfig"));
        }

        // ---------- Town hall protection ----------

        [TestCase(8, 8)] // centre
        [TestCase(7, 8)] // edge
        [TestCase(9, 9)] // corner
        public void TryDemolish_TownHallCell_FailsSilentlyAndKeepsTheBuilding(int x, int y)
        {
            GridSystem grid = CreateTownHallGrid();
            BuildingSystem system = CreateSystem(grid, CreateTownHallConfig(1, 25f, CreateHouseConfig()));
            int removed = 0;
            system.BuildingRemoved += _ => removed++;

            bool result = system.TryDemolish(new Vector2Int(x, y));

            Assert.That(result, Is.False);
            Assert.That(system.Buildings.Count, Is.EqualTo(1));
            Assert.That(system.TryGetBuilding(TownHallCentre, out _), Is.True);
            Assert.That(grid.CanBuildAt(TownHallCentre), Is.False);
            Assert.That(removed, Is.EqualTo(0));
        }

        // ---------- Town hall death ----------

        [Test]
        public void TakeDamage_TownHallDestroyed_RaisesRemovedAndTownHallDestroyedOnce()
        {
            GridSystem grid = CreateTownHallGrid();
            IWalkabilityGrid walkability = grid;
            GameEvent destroyedEvent = CreateEvent<GameEvent>();
            int soDestroyed = 0;
            destroyedEvent.Raised += () => soDestroyed++;
            BuildingSystem system = CreateSystem(
                grid,
                CreateTownHallConfig(1, 25f, CreateHouseConfig()),
                destroyedEvent);
            List<BuildingRemovedInfo> removed = new List<BuildingRemovedInfo>();
            system.BuildingRemoved += removed.Add;
            Assert.That(system.TryGetBuilding(TownHallCentre, out BuildingBase townHall), Is.True);

            bool applied = townHall.TakeDamage(townHall.MaxHp);

            Assert.That(applied, Is.True);
            Assert.That(townHall.IsAlive, Is.False);
            Assert.That(removed.Count, Is.EqualTo(1));
            Assert.That(removed[0].Building, Is.SameAs(townHall));
            Assert.That(removed[0].Reason, Is.EqualTo(BuildingRemovalReason.Destroyed));
            Assert.That(soDestroyed, Is.EqualTo(1));
            Assert.That(system.Buildings, Is.Empty);

            foreach (Vector2Int cell in townHall.OccupiedCells)
            {
                Assert.That(grid.TryGetCell(cell, out GridCell value) && value.Occupant == CellOccupantType.TownHall, Is.True, $"occupant at {cell}");
                Assert.That(grid.CanBuildAt(cell), Is.False, $"cell {cell} became buildable");
                Assert.That(walkability.IsWalkable(cell), Is.False, $"cell {cell} became walkable");
            }

            Assert.That(townHall.TakeDamage(1f), Is.False);
            Assert.That(soDestroyed, Is.EqualTo(1));
        }

        [Test]
        public void TakeDamage_TownHallDestroyed_DropsAdjacentHouseBonusWithEvent()
        {
            GridSystem grid = CreateTownHallGrid();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            BuildingSystem system = CreateSystem(
                grid,
                CreateTownHallConfig(1, 25f, house),
                bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            ResourceBuilding houseBuilding = Place<ResourceBuilding>(system, house, new Vector2Int(6, 8));
            Assert.That(houseBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));
            log.Clear();
            Assert.That(system.TryGetBuilding(TownHallCentre, out BuildingBase townHall), Is.True);

            townHall.TakeDamage(townHall.MaxHp);

            Assert.That(houseBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(log.CSharp, Is.EqualTo(new BuildingBase[] { houseBuilding }));
            Assert.That(log.So, Is.EqualTo(new BuildingBase[] { houseBuilding }));
        }

        // ---------- Adjacency rules ----------

        [Test]
        public void Adjacency_OneByOneBoosterRadiusOne_BoostsItsEightNeighboursOnly()
        {
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid());
            ResourceBuildingConfig farm = CreateFarmConfig();
            Place<BoosterBuilding>(system, CreateBoosterConfig("mill", 1, 25f, farm), BoosterCell);

            for (int y = 5; y <= 7; y++)
            {
                for (int x = 5; x <= 7; x++)
                {
                    if (x == BoosterCell.x && y == BoosterCell.y)
                    {
                        continue;
                    }

                    ResourceBuilding neighbour = Place<ResourceBuilding>(system, farm, new Vector2Int(x, y));
                    Assert.That(neighbour.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance), $"neighbour ({x}, {y})");
                }
            }

            foreach (Vector2Int cell in DistanceTwoCells)
            {
                ResourceBuilding distant = Place<ResourceBuilding>(system, farm, cell);
                Assert.That(distant.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance), $"farm at {cell}");
            }
        }

        [Test]
        public void Adjacency_BoosterRadiusTwo_ReachesDistanceTwoOnly()
        {
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid());
            ResourceBuildingConfig farm = CreateFarmConfig();
            Place<BoosterBuilding>(system, CreateBoosterConfig("mill", 2, 25f, farm), BoosterCell);

            foreach (Vector2Int cell in DistanceTwoCells)
            {
                ResourceBuilding reached = Place<ResourceBuilding>(system, farm, cell);
                Assert.That(reached.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance), $"farm at {cell}");
            }

            foreach (Vector2Int cell in DistanceThreeCells)
            {
                ResourceBuilding tooFar = Place<ResourceBuilding>(system, farm, cell);
                Assert.That(tooFar.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance), $"farm at {cell}");
            }
        }

        [Test]
        public void Adjacency_TownHallRadiusOne_BoostsExactlyTheSixteenCellRing()
        {
            GridSystem grid = CreateTownHallGrid();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(grid, CreateTownHallConfig(1, 25f, house));

            // The town hall block (7..9) plus one cell on every side.
            RectInt ring = new RectInt(6, 6, 5, 5);
            int boosted = 0;
            int untouched = 0;
            for (int y = 5; y <= 11; y++)
            {
                for (int x = 5; x <= 11; x++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (grid.Layout.TownHallRect.Contains(cell))
                    {
                        continue;
                    }

                    ResourceBuilding placed = Place<ResourceBuilding>(system, house, cell);
                    bool expectBoost = ring.Contains(cell);
                    Assert.That(
                        placed.AdjacencyBonusMultiplier,
                        Is.EqualTo(expectBoost ? 1.25f : 1f).Within(Tolerance),
                        $"house at {cell}");
                    if (expectBoost)
                    {
                        boosted++;
                    }
                    else
                    {
                        untouched++;
                    }
                }
            }

            Assert.That(boosted, Is.EqualTo(16));
            Assert.That(untouched, Is.EqualTo(24));
        }

        [Test]
        public void Adjacency_NonTargetConfigInRange_StaysAtOne()
        {
            GridSystem grid = CreateTownHallGrid();
            ResourceBuildingConfig farm = CreateFarmConfig();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(grid, CreateTownHallConfig(1, 25f, house));
            Place<BoosterBuilding>(system, CreateBoosterConfig("mill", 1, 25f, farm), new Vector2Int(5, 5));

            // The farm touches the town hall, which boosts houses only.
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, new Vector2Int(6, 8));
            // The house touches the mill, which boosts farms only.
            ResourceBuilding houseBuilding = Place<ResourceBuilding>(system, house, new Vector2Int(5, 6));

            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(houseBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
        }

        [Test]
        public void Adjacency_TwoBoostersOfOneConfigAsset_GiveTheBonusOnce()
        {
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid());
            ResourceBuildingConfig farm = CreateFarmConfig();
            BoosterBuildingConfig mill = CreateBoosterConfig("mill", 1, 25f, farm);
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, BoosterCell);

            Place<BoosterBuilding>(system, mill, new Vector2Int(5, 6));
            Place<BoosterBuilding>(system, mill, new Vector2Int(6, 5));
            Place<BoosterBuilding>(system, mill, new Vector2Int(5, 5));

            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));
        }

        [Test]
        public void Adjacency_TwoDifferentBoosterConfigs_Sum()
        {
            GridSystem grid = CreateTownHallGrid();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(grid, CreateTownHallConfig(1, 25f, house));
            ResourceBuilding houseBuilding = Place<ResourceBuilding>(system, house, new Vector2Int(6, 8));

            Place<BoosterBuilding>(system, CreateBoosterConfig("church", 1, 20f, house), new Vector2Int(6, 7));

            Assert.That(houseBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.45f).Within(Tolerance));
        }

        [Test]
        public void Adjacency_RemovedBooster_TakesItsBonusAway()
        {
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid());
            ResourceBuildingConfig farm = CreateFarmConfig();
            BoosterBuildingConfig mill = CreateBoosterConfig("mill", 1, 25f, farm);
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, BoosterCell);
            Place<BoosterBuilding>(system, mill, new Vector2Int(5, 6));
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));

            Assert.That(system.TryDemolish(new Vector2Int(5, 6)), Is.True);
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));

            BoosterBuilding rebuilt = Place<BoosterBuilding>(system, mill, new Vector2Int(5, 6));
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));

            rebuilt.TakeDamage(rebuilt.MaxHp);
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
        }

        // ---------- Reactivity and events ----------

        [Test]
        public void TryPlace_BoosterNextToTarget_ChangesTargetOnceAndRaisesBonusChangedOnce()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid(), bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            ResourceBuildingConfig farm = CreateFarmConfig();
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, BoosterCell);
            BoosterBuildingConfig mill = CreateBoosterConfig("mill", 1, 25f, farm);

            BoosterBuilding millBuilding = Place<BoosterBuilding>(system, mill, new Vector2Int(5, 6));

            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));
            Assert.That(millBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(log.CSharp, Is.EqualTo(new BuildingBase[] { farmBuilding }));
            Assert.That(log.So, Is.EqualTo(new BuildingBase[] { farmBuilding }));
        }

        [Test]
        public void TryDemolish_Booster_RestoresTargetAndRaisesBonusChangedAgain()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid(), bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            ResourceBuildingConfig farm = CreateFarmConfig();
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, BoosterCell);
            Place<BoosterBuilding>(system, CreateBoosterConfig("mill", 1, 25f, farm), new Vector2Int(5, 6));
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));
            log.Clear();

            Assert.That(system.TryDemolish(new Vector2Int(5, 6)), Is.True);

            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(log.CSharp, Is.EqualTo(new BuildingBase[] { farmBuilding }));
            Assert.That(log.So, Is.EqualTo(new BuildingBase[] { farmBuilding }));
        }

        [Test]
        public void TakeDamage_BoosterDestroyed_RestoresTargetAndRaisesBonusChangedAgain()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid(), bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            ResourceBuildingConfig farm = CreateFarmConfig();
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, BoosterCell);
            BoosterBuilding millBuilding = Place<BoosterBuilding>(
                system,
                CreateBoosterConfig("mill", 1, 25f, farm),
                new Vector2Int(5, 6));
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));
            log.Clear();

            millBuilding.TakeDamage(millBuilding.MaxHp);

            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1f).Within(Tolerance));
            Assert.That(log.CSharp, Is.EqualTo(new BuildingBase[] { farmBuilding }));
            Assert.That(log.So, Is.EqualTo(new BuildingBase[] { farmBuilding }));
        }

        [Test]
        public void Mutations_AffectingNobody_RaiseNoBonusChanged()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid(), bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            ResourceBuildingConfig farm = CreateFarmConfig();
            BoosterBuildingConfig mill = CreateBoosterConfig("mill", 1, 25f, farm);
            Place<ResourceBuilding>(system, farm, BoosterCell);
            Place<ResourceBuilding>(system, farm, new Vector2Int(10, 10));
            Place<BoosterBuilding>(system, mill, new Vector2Int(5, 10));

            Assert.That(system.TryDemolish(new Vector2Int(5, 10)), Is.True);

            Assert.That(log.CSharp, Is.Empty);
            Assert.That(log.So, Is.Empty);
        }

        [Test]
        public void TryPlace_InsideBuildingPlacedHandler_NewMultiplierIsFinalAndItGetsNoBonusChanged()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid(), bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            ResourceBuildingConfig farm = CreateFarmConfig();
            Place<BoosterBuilding>(system, CreateBoosterConfig("mill", 1, 25f, farm), BoosterCell);
            float multiplierInsideHandler = 0f;
            system.BuildingPlaced += building => multiplierInsideHandler = building.AdjacencyBonusMultiplier;

            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, new Vector2Int(5, 6));

            Assert.That(multiplierInsideHandler, Is.EqualTo(1.25f).Within(Tolerance));
            Assert.That(farmBuilding.AdjacencyBonusMultiplier, Is.EqualTo(1.25f).Within(Tolerance));
            Assert.That(log.CSharp, Is.Empty);
            Assert.That(log.So, Is.Empty);
        }

        [Test]
        public void ResourceBuilding_EffectiveOutput_FollowsTheMultiplier()
        {
            BuildingSystem system = CreateSystem(CreateAdjacencyGrid());
            ResourceBuildingConfig farm = CreateFarmConfig();
            ResourceBuilding farmBuilding = Place<ResourceBuilding>(system, farm, BoosterCell);

            Assert.That(farmBuilding.EffectiveOutput, Is.EqualTo(8f).Within(Tolerance));

            Place<BoosterBuilding>(system, CreateBoosterConfig("mill", 1, 25f, farm), new Vector2Int(5, 6));
            Assert.That(farmBuilding.EffectiveOutput, Is.EqualTo(10f).Within(Tolerance));

            Assert.That(system.TryDemolish(new Vector2Int(5, 6)), Is.True);
            Assert.That(farmBuilding.EffectiveOutput, Is.EqualTo(8f).Within(Tolerance));
        }

        // ---------- Event order ----------

        [Test]
        public void TryPlace_RaisesPlacedBeforeBonusChanged_WithFinalMultipliers()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(
                CreateTownHallGrid(),
                CreateTownHallConfig(1, 25f, house),
                bonusChangedEvent: soBonus);
            List<string> sequence = new List<string>();
            system.BuildingPlaced += building => sequence.Add($"placed:{building.Config.Id}={FormatMultiplier(building.AdjacencyBonusMultiplier)}");
            system.BuildingBonusChanged += building => sequence.Add($"bonus:{building.Config.Id}={FormatMultiplier(building.AdjacencyBonusMultiplier)}");

            // The placed building reads its final multiplier inside the handler and gets no bonus event of its own.
            Place<ResourceBuilding>(system, house, new Vector2Int(6, 8));
            Assert.That(sequence, Is.EqualTo(new[] { "placed:house=1.25" }));

            float houseMultiplierInsideHandler = 0f;
            BuildingBase placedHouse = system.Buildings[1];
            system.BuildingPlaced += building =>
            {
                if (!ReferenceEquals(building, placedHouse))
                {
                    houseMultiplierInsideHandler = placedHouse.AdjacencyBonusMultiplier;
                }
            };
            sequence.Clear();

            Place<BoosterBuilding>(system, CreateBoosterConfig("church", 1, 20f, house), new Vector2Int(6, 7));

            Assert.That(houseMultiplierInsideHandler, Is.EqualTo(1.45f).Within(Tolerance));
            Assert.That(sequence, Is.EqualTo(new[] { "placed:church=1", "bonus:house=1.45" }));
        }

        [Test]
        public void TryDemolish_RaisesRemovedBeforeBonusChanged_WithFinalMultipliers()
        {
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(
                CreateTownHallGrid(),
                CreateTownHallConfig(1, 25f, house));
            ResourceBuilding houseBuilding = Place<ResourceBuilding>(system, house, new Vector2Int(6, 8));
            Place<BoosterBuilding>(system, CreateBoosterConfig("church", 1, 20f, house), new Vector2Int(6, 7));
            List<string> sequence = new List<string>();
            float houseMultiplierInsideHandler = 0f;
            system.BuildingRemoved += info =>
            {
                sequence.Add($"removed:{info.Building.Config.Id}:{info.Reason}");
                houseMultiplierInsideHandler = houseBuilding.AdjacencyBonusMultiplier;
            };
            system.BuildingBonusChanged += building => sequence.Add($"bonus:{building.Config.Id}={FormatMultiplier(building.AdjacencyBonusMultiplier)}");

            Assert.That(system.TryDemolish(new Vector2Int(6, 7)), Is.True);

            Assert.That(houseMultiplierInsideHandler, Is.EqualTo(1.25f).Within(Tolerance));
            Assert.That(sequence, Is.EqualTo(new[] { "removed:church:Demolished", "bonus:house=1.25" }));
        }

        [Test]
        public void TakeDamage_TownHallDestroyed_RaisesRemovedThenBonusChangedThenTownHallDestroyed()
        {
            GameEvent destroyedEvent = CreateEvent<GameEvent>();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(
                CreateTownHallGrid(),
                CreateTownHallConfig(1, 25f, house),
                destroyedEvent);
            Place<ResourceBuilding>(system, house, new Vector2Int(6, 8));
            List<string> sequence = new List<string>();
            system.BuildingRemoved += info => sequence.Add($"removed:{info.Building.Config.Id}:{info.Reason}");
            system.BuildingBonusChanged += building => sequence.Add($"bonus:{building.Config.Id}={FormatMultiplier(building.AdjacencyBonusMultiplier)}");
            destroyedEvent.Raised += () => sequence.Add("townHallDestroyed");
            Assert.That(system.TryGetBuilding(TownHallCentre, out BuildingBase townHall), Is.True);

            townHall.TakeDamage(townHall.MaxHp);

            Assert.That(
                sequence,
                Is.EqualTo(new[] { "removed:townHall:Destroyed", "bonus:house=1", "townHallDestroyed" }));
        }

        // ---------- Lifecycle ----------

        // Nulling the event field in Dispose is not observable from outside a field-like event, so it is not asserted.
        [Test]
        public void Dispose_RaisesNoBonusEvents()
        {
            BuildingEvent soBonus = CreateEvent<BuildingEvent>();
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(
                CreateTownHallGrid(),
                CreateTownHallConfig(1, 25f, house),
                bonusChangedEvent: soBonus);
            BonusLog log = TrackBonusChanged(system, soBonus);
            Place<ResourceBuilding>(system, house, new Vector2Int(6, 8));

            system.Dispose();

            Assert.That(log.CSharp, Is.Empty);
            Assert.That(log.So, Is.Empty);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void PostDispose_TryPlaceAndTryDemolish_ThrowObjectDisposedException()
        {
            ResourceBuildingConfig house = CreateHouseConfig();
            BuildingSystem system = CreateSystem(
                CreateTownHallGrid(),
                CreateTownHallConfig(1, 25f, house));
            system.Dispose();

            Assert.Throws<ObjectDisposedException>(() => system.TryPlace(house, new Vector2Int(5, 5), out _));
            Assert.Throws<ObjectDisposedException>(() => system.TryDemolish(TownHallCentre));
        }

        // ---------- Helpers ----------

        private GridSystem CreateGrid(Vector2Int townHallSize, Vector2Int innerZoneSize)
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 17;
            serialized.FindProperty("_height").intValue = 17;
            serialized.FindProperty("_cellSize").floatValue = 1f;
            serialized.FindProperty("_townHallSize").vector2IntValue = townHallSize;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = innerZoneSize;
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GridSystem grid = new GridSystem(config);
            _disposables.Add(grid);
            return grid;
        }

        /// <summary>The only 17x17 layout whose TownHallRect fits a 3x3 town hall config footprint.</summary>
        private GridSystem CreateTownHallGrid()
        {
            return CreateGrid(new Vector2Int(3, 3), new Vector2Int(7, 7));
        }

        /// <summary>17x17 with one reserved town hall cell: nothing but the placed buildings affects adjacency.</summary>
        private GridSystem CreateAdjacencyGrid()
        {
            return CreateGrid(Vector2Int.one, new Vector2Int(7, 7));
        }

        private BuildingSystem CreateSystem(
            GridSystem grid,
            TownHallBuildingConfig townHallConfig = null,
            GameEvent townHallDestroyedEvent = null,
            BuildingEvent bonusChangedEvent = null,
            BuildingEvent placedEvent = null)
        {
            BuildingSystem system = new BuildingSystem(
                grid,
                new FreeResourceCostHandler(),
                placedEvent,
                null,
                townHallConfig,
                townHallDestroyedEvent,
                bonusChangedEvent);
            _systems.Add(system);
            return system;
        }

        private T Place<T>(BuildingSystem system, BuildingConfigBase config, Vector2Int cell)
            where T : BuildingBase
        {
            bool placed = system.TryPlace(config, cell, out BuildingBase building);
            Assert.That(placed, Is.True, $"'{config.Id}' must be placeable at {cell}");
            Assert.That(building, Is.InstanceOf<T>());
            return (T)building;
        }

        private BonusLog TrackBonusChanged(BuildingSystem system, BuildingEvent soChannel)
        {
            BonusLog log = new BonusLog();
            system.BuildingBonusChanged += log.CSharp.Add;
            soChannel.Raised += log.So.Add;
            return log;
        }

        private ResourceBuildingConfig CreateHouseConfig()
        {
            return CreateResourceConfig("house", ResourceType.People, 5);
        }

        private ResourceBuildingConfig CreateFarmConfig()
        {
            return CreateResourceConfig("farm", ResourceType.Food, 8);
        }

        private ResourceBuildingConfig CreateResourceConfig(string id, ResourceType resource, int output)
        {
            ResourceBuildingConfig config = CreateBaseConfig<ResourceBuildingConfig>(id);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_producedResource").enumValueIndex = (int)resource;
            serialized.FindProperty("_baseOutputPerCycle").intValue = output;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private BoosterBuildingConfig CreateBoosterConfig(
            string id,
            int radius,
            float bonusPercent,
            params BuildingConfigBase[] targets)
        {
            BoosterBuildingConfig config = CreateBaseConfig<BoosterBuildingConfig>(id);
            SetBoosterData(config, radius, bonusPercent, targets);
            return config;
        }

        private TownHallBuildingConfig CreateTownHallConfig(
            int radius,
            float bonusPercent,
            BuildingConfigBase target,
            Vector2Int? footprint = null)
        {
            TownHallBuildingConfig config = CreateBaseConfig<TownHallBuildingConfig>(
                "townHall",
                footprint ?? new Vector2Int(3, 3));
            SetBoosterData(
                config,
                radius,
                bonusPercent,
                target == null ? new BuildingConfigBase[0] : new[] { target });
            return config;
        }

        private static void SetBoosterData(
            BuildingConfigBase config,
            int radius,
            float bonusPercent,
            BuildingConfigBase[] targets)
        {
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_radius").intValue = radius;
            serialized.FindProperty("_bonusPercent").floatValue = bonusPercent;
            SerializedProperty targetProperty = serialized.FindProperty("_targetConfigs");
            targetProperty.arraySize = targets.Length;
            for (int i = 0; i < targets.Length; i++)
            {
                targetProperty.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string FormatMultiplier(float multiplier)
        {
            return multiplier.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private T CreateBaseConfig<T>(string id, Vector2Int? footprint = null)
            where T : BuildingConfigBase
        {
            T config = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(config);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = "Test Building";
            serialized.FindProperty("_prefab").objectReferenceValue = CreatePrefabObject();
            serialized.FindProperty("_footprint").vector2IntValue = footprint ?? Vector2Int.one;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private T CreateEvent<T>()
            where T : ScriptableObject
        {
            T channel = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(channel);
            return channel;
        }

        private GameObject CreatePrefabObject()
        {
            GameObject prefab = new GameObject("TestBuildingPrefab");
            _createdObjects.Add(prefab);
            return prefab;
        }

        private sealed class BonusLog
        {
            public readonly List<BuildingBase> CSharp = new List<BuildingBase>();

            public readonly List<BuildingBase> So = new List<BuildingBase>();

            public void Clear()
            {
                CSharp.Clear();
                So.Clear();
            }
        }
    }
}
