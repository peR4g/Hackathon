using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class BuildingSystemTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);
        private static readonly Vector2Int BuildableCell = new Vector2Int(5, 5);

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

        // ---------- Construction ----------

        [Test]
        public void Constructor_NullGrid_ThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new BuildingSystem(null, new FakeCostHandler()));

            Assert.That(exception.ParamName, Is.EqualTo("grid"));
        }

        [Test]
        public void Constructor_NullCostHandler_ThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new BuildingSystem(CreateGrid(), null));

            Assert.That(exception.ParamName, Is.EqualTo("costHandler"));
        }

        // ---------- Config validation ----------

        [Test]
        public void TryValidate_ValidConfig_ReturnsTrue()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 10) },
                demolishCost: new[] { new ResourceAmount(ResourceType.Wood, 2) });

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.BuildCost.Count, Is.EqualTo(1));
            Assert.That(config.DemolishCost.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryValidate_EmptyId_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(id: "");

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_id"));
        }

        [Test]
        public void TryValidate_NonPositiveMaxHp_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(maxHp: 0);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_maxHp"));
        }

        [Test]
        public void TryValidate_NullPrefab_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_prefab").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_prefab"));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(2, 1)]
        [TestCase(1, 2)]
        [TestCase(-1, 1)]
        public void TryValidate_InvalidFootprint_Fails(int x, int y)
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(x, y));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Footprint"));
        }

        [Test]
        public void TryValidate_InvalidCostAmount_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 0) });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_buildCost"));
        }

        [Test]
        public void TryValidate_DuplicateCostType_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[]
                {
                    new ResourceAmount(ResourceType.Wood, 1),
                    new ResourceAmount(ResourceType.Wood, 2)
                });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("duplicate"));
        }

        // ---------- Factory & footprint ----------

        [Test]
        public void CreateBuilding_ReturnsBasicBuildingWithConfigAndOrigin()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            BuildingBase building = config.CreateBuilding(BuildableCell);
            _disposables.Add(building);

            Assert.That(building, Is.InstanceOf<BasicBuilding>());
            Assert.That(building.Config, Is.SameAs(config));
            Assert.That(building.OriginCell, Is.EqualTo(BuildableCell));
            Assert.That(building.OccupiedCells.Count, Is.EqualTo(1));
            Assert.That(building.OccupiedCells[0], Is.EqualTo(BuildableCell));
            Assert.That(building.CurrentHp, Is.EqualTo(config.MaxHp));
        }

        [Test]
        public void CreateBuilding_ThreeByThreeFootprint_ReturnsNineCells()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(3, 3));
            BuildingBase building = config.CreateBuilding(new Vector2Int(6, 6));
            _disposables.Add(building);

            Assert.That(building.OccupiedCells.Count, Is.EqualTo(9));
            Assert.That(building.OccupiedCells, Does.Contain(new Vector2Int(5, 5)));
            Assert.That(building.OccupiedCells, Does.Contain(new Vector2Int(6, 6)));
            Assert.That(building.OccupiedCells, Does.Contain(new Vector2Int(7, 7)));
        }

        // ---------- Placement ----------

        [Test]
        public void TryPlace_OnBuildableCell_CreatesBuildingAndRaisesEvents()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingEvent placedEvent = ScriptableObject.CreateInstance<BuildingEvent>();
            _createdObjects.Add(placedEvent);
            int soPlacedCount = 0;
            placedEvent.Raised += _ => soPlacedCount++;
            BuildingSystem system = CreateSystem(grid, handler, placedEvent);
            int csharpPlacedCount = 0;
            system.BuildingPlaced += _ => csharpPlacedCount++;
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 10) });

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.True);
            Assert.That(building, Is.Not.Null);
            Assert.That(building, Is.InstanceOf<BasicBuilding>());
            Assert.That(building.OriginCell, Is.EqualTo(BuildableCell));
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(handler.TrySpendCalls, Is.EqualTo(1));
            Assert.That(csharpPlacedCount, Is.EqualTo(1));
            Assert.That(soPlacedCount, Is.EqualTo(1));
            Assert.That(system.TryGetBuilding(BuildableCell, out BuildingBase found), Is.True);
            Assert.That(found, Is.SameAs(building));
            Assert.That(system.Buildings, Does.Contain(building));
        }

        [TestCase(6, 6)] // town hall
        [TestCase(4, 5)] // inner wall
        [TestCase(3, 5)] // unit corridor
        [TestCase(2, 5)] // outer wall
        [TestCase(1, 5)] // exterior
        [TestCase(0, 0)] // enemy spawn border
        [TestCase(-1, 5)] // out of bounds
        public void TryPlace_OnUnbuildableCell_FailsSilently(int x, int y)
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();

            bool result = system.TryPlace(config, new Vector2Int(x, y), out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlace_OnOccupiedCell_FailsWithoutSecondEvent()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryPlace(config, BuildableCell, out BuildingBase second), Is.False);

            Assert.That(second, Is.Null);
            Assert.That(placedCount, Is.EqualTo(1));
            Assert.That(system.Buildings.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryPlace_NullConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            BuildingSystem system = CreateSystem(CreateGrid());

            bool result = system.TryPlace(null, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlace_InvalidConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            BuildingSystem system = CreateSystem(CreateGrid());
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(id: "");

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlace_MultiCellConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(3, 3));

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
        }

        [Test]
        public void TryPlace_CanAffordFalse_LeavesGridUntouchedAndFiresNoEvents()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler { CanAffordResult = false };
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(handler.TrySpendCalls, Is.EqualTo(0));
            Assert.That(placedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryPlace_TrySpendFalse_RollsBackGridAndLogs()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler { TrySpendResult = false };
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(placedCount, Is.EqualTo(0));
            Assert.That(system.Buildings, Is.Empty);
        }

        // ---------- Demolition ----------

        [Test]
        public void TryDemolish_ExistingBuilding_ReleasesCellAndRaisesRemoved()
        {
            GridSystem grid = CreateGrid();
            BuildingRemovedEvent removedEvent = ScriptableObject.CreateInstance<BuildingRemovedEvent>();
            _createdObjects.Add(removedEvent);
            int soRemovedCount = 0;
            removedEvent.Raised += _ => soRemovedCount++;
            BuildingSystem system = CreateSystem(grid, null, null, removedEvent);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int csharpRemovedCount = 0;
            BuildingRemovalReason reason = BuildingRemovalReason.Destroyed;
            system.BuildingRemoved += info =>
            {
                csharpRemovedCount++;
                reason = info.Reason;
            };

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            bool result = system.TryDemolish(BuildableCell);

            Assert.That(result, Is.True);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.False);
            Assert.That(csharpRemovedCount, Is.EqualTo(1));
            Assert.That(reason, Is.EqualTo(BuildingRemovalReason.Demolished));
            Assert.That(soRemovedCount, Is.EqualTo(1));
        }

        [Test]
        public void TryDemolish_ChargesDemolishCost()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 3) },
                demolishCost: new[] { new ResourceAmount(ResourceType.Iron, 7) });

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryDemolish(BuildableCell), Is.True);

            Assert.That(handler.LastSpentCosts, Is.Not.Null);
            Assert.That(handler.LastSpentCosts.Count, Is.EqualTo(1));
            Assert.That(handler.LastSpentCosts[0].Type, Is.EqualTo(ResourceType.Iron));
            Assert.That(handler.LastSpentCosts[0].Amount, Is.EqualTo(7));
        }

        [Test]
        public void TryDemolish_Unaffordable_FailsWithoutRelease()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                demolishCost: new[] { new ResourceAmount(ResourceType.Wood, 4) });

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            handler.CanAffordResult = false;
            int removedCount = 0;
            system.BuildingRemoved += _ => removedCount++;

            bool result = system.TryDemolish(BuildableCell);

            Assert.That(result, Is.False);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.True);
            Assert.That(removedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryDemolish_TrySpendFalse_RollsBackAndLogs()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                demolishCost: new[] { new ResourceAmount(ResourceType.Wood, 4) });

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            handler.TrySpendResult = false;
            int removedCount = 0;
            system.BuildingRemoved += _ => removedCount++;

            bool result = system.TryDemolish(BuildableCell);

            Assert.That(result, Is.False);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.True);
            Assert.That(removedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryDemolish_MissingBuilding_FailsSilently()
        {
            BuildingSystem system = CreateSystem(CreateGrid());

            Assert.That(system.TryDemolish(BuildableCell), Is.False);
        }

        [Test]
        public void TryDemolish_CanDemolishFalse_FailsSilently()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            NonDemolishableConfig config = CreateConfig<NonDemolishableConfig>();

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryDemolish(BuildableCell), Is.False);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.True);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
        }

        // ---------- Damage & destruction ----------

        [Test]
        public void TakeDamage_NonPositiveOrDead_IsIgnored()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(maxHp: 10);
            BuildingBase building = config.CreateBuilding(BuildableCell);
            _disposables.Add(building);

            Assert.That(building.TakeDamage(0), Is.False);
            Assert.That(building.TakeDamage(-5), Is.False);
            Assert.That(building.CurrentHp, Is.EqualTo(10));

            Assert.That(building.TakeDamage(10), Is.True);
            Assert.That(building.IsAlive, Is.False);
            Assert.That(building.TakeDamage(1), Is.False);
        }

        [Test]
        public void TakeDamage_ToZero_ReleasesCellAndRaisesDestroyed()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(maxHp: 10);
            BuildingRemovalReason reason = BuildingRemovalReason.Demolished;
            int removedCount = 0;
            system.BuildingRemoved += info =>
            {
                removedCount++;
                reason = info.Reason;
            };

            Assert.That(system.TryPlace(config, BuildableCell, out BuildingBase building), Is.True);
            Assert.That(building.TakeDamage(10), Is.True);

            Assert.That(building.IsAlive, Is.False);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.False);
            Assert.That(removedCount, Is.EqualTo(1));
            Assert.That(reason, Is.EqualTo(BuildingRemovalReason.Destroyed));
        }

        // ---------- Lifecycle ----------

        [Test]
        public void PostDispose_TryPlaceAndTryDemolish_ThrowObjectDisposedException()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            system.Dispose();

            Assert.Throws<ObjectDisposedException>(() => system.TryPlace(config, BuildableCell, out _));
            Assert.Throws<ObjectDisposedException>(() => system.TryDemolish(BuildableCell));
        }

        [Test]
        public void Dispose_IsIdempotentAndDoesNotReleaseGridCells()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            system.Dispose();
            system.Dispose();

            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(system.Buildings, Is.Empty);
        }

        // ---------- Helpers ----------

        private GridSystem CreateGrid()
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 13;
            serialized.FindProperty("_height").intValue = 13;
            serialized.FindProperty("_cellSize").floatValue = 1f;
            serialized.FindProperty("_townHallSize").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(3, 3);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GridSystem grid = new GridSystem(config);
            _disposables.Add(grid);
            return grid;
        }

        private BuildingSystem CreateSystem(
            GridSystem grid,
            FakeCostHandler handler = null,
            BuildingEvent placedEvent = null,
            BuildingRemovedEvent removedEvent = null)
        {
            BuildingSystem system = new BuildingSystem(
                grid,
                handler ?? new FakeCostHandler(),
                placedEvent,
                removedEvent);
            _systems.Add(system);
            return system;
        }

        private T CreateConfig<T>(
            string id = "basic",
            int maxHp = 100,
            Vector2Int? footprint = null,
            ResourceAmount[] buildCost = null,
            ResourceAmount[] demolishCost = null)
            where T : BuildingConfigBase
        {
            T config = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = "Test Building";
            serialized.FindProperty("_prefab").objectReferenceValue = CreatePrefabObject();
            serialized.FindProperty("_maxHp").intValue = maxHp;
            serialized.FindProperty("_footprint").vector2IntValue = footprint ?? Vector2Int.one;
            SetCosts(serialized.FindProperty("_buildCost"), buildCost);
            SetCosts(serialized.FindProperty("_demolishCost"), demolishCost);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return config;
        }

        private GameObject CreatePrefabObject()
        {
            GameObject prefab = new GameObject("TestBuildingPrefab");
            _createdObjects.Add(prefab);
            return prefab;
        }

        private static void SetCosts(SerializedProperty property, ResourceAmount[] costs)
        {
            property.arraySize = costs == null ? 0 : costs.Length;
            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_type").enumValueIndex = (int)costs[i].Type;
                element.FindPropertyRelative("_amount").intValue = costs[i].Amount;
            }
        }

        private sealed class FakeCostHandler : IResourceCostHandler
        {
            public bool CanAffordResult = true;
            public bool TrySpendResult = true;
            public int CanAffordCalls;
            public int TrySpendCalls;
            public IReadOnlyList<ResourceAmount> LastSpentCosts;

            public bool CanAfford(IReadOnlyList<ResourceAmount> costs)
            {
                CanAffordCalls++;
                return CanAffordResult;
            }

            public bool TrySpend(IReadOnlyList<ResourceAmount> costs)
            {
                TrySpendCalls++;
                LastSpentCosts = costs;
                return TrySpendResult;
            }
        }

        private sealed class NonDemolishableConfig : BuildingConfigBase
        {
            public override BuildingBase CreateBuilding(Vector2Int originCell)
            {
                return new NonDemolishableBuilding(this, originCell);
            }
        }

        private sealed class NonDemolishableBuilding : BuildingBase
        {
            public NonDemolishableBuilding(BuildingConfigBase config, Vector2Int originCell)
                : base(config, originCell)
            {
            }

            public override bool CanDemolish => false;
        }
    }
}
