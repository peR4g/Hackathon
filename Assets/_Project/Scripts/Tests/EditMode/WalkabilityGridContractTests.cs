using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Grid;
using Hackathon.Walls;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class WalkabilityGridContractTests
    {
        private static readonly Vector2Int TownHallCell = new Vector2Int(6, 6);
        private static readonly Vector2Int InnerZoneCell = new Vector2Int(5, 5);
        private static readonly Vector2Int InnerWallCell = new Vector2Int(4, 4);
        private static readonly Vector2Int UnitCorridorCell = new Vector2Int(3, 5);
        private static readonly Vector2Int OuterWallCell = new Vector2Int(2, 2);
        private static readonly Vector2Int ExteriorCell = new Vector2Int(1, 5);
        private static readonly Vector2Int EnemySpawnCell = new Vector2Int(0, 0);

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            for (int i = _disposables.Count - 1; i >= 0; i--)
            {
                if (_disposables[i] != null)
                {
                    _disposables[i].Dispose();
                }
            }

            _disposables.Clear();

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
        public void GridSystem_FulfillsWalkabilityGridBoundsAndCoordinateContract()
        {
            GridSystem gridSystem = CreateGrid(cellSize: 2.5f);
            IWalkabilityGrid walkability = gridSystem;

            Assert.That(walkability.Width, Is.EqualTo(13));
            Assert.That(walkability.Height, Is.EqualTo(13));
            Assert.That(walkability.CellSize, Is.EqualTo(2.5f));

            Assert.That(walkability.IsInBounds(Vector2Int.zero), Is.True);
            Assert.That(walkability.IsInBounds(new Vector2Int(12, 12)), Is.True);
            Assert.That(walkability.IsInBounds(new Vector2Int(-1, 0)), Is.False);
            Assert.That(walkability.IsInBounds(new Vector2Int(13, 0)), Is.False);
            Assert.That(walkability.IsInBounds(new Vector2Int(0, 13)), Is.False);

            Assert.That(walkability.IsWalkable(new Vector2Int(-1, -1)), Is.False);
            Assert.That(walkability.IsWalkable(new Vector2Int(13, 13)), Is.False);

            Vector2Int[] sampleCells =
            {
                new Vector2Int(0, 0),
                new Vector2Int(6, 6),
                new Vector2Int(12, 12),
                new Vector2Int(3, 9),
            };

            foreach (Vector2Int cell in sampleCells)
            {
                Vector3 center = walkability.CellToWorldCenter(cell);
                Assert.That(walkability.WorldToCell(center), Is.EqualTo(cell));
            }
        }

        [Test]
        public void GridSystem_IsWalkable_BlocksStaticOccupantsAndAllowsNoneAndUnit()
        {
            GridSystem gridSystem = CreateGrid();
            IWalkabilityGrid walkability = gridSystem;

            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.True, "Empty InnerZone cell is walkable.");
            Assert.That(walkability.IsWalkable(UnitCorridorCell), Is.True, "Empty UnitCorridor cell is walkable.");
            Assert.That(walkability.IsWalkable(ExteriorCell), Is.True, "Empty exterior cell is walkable.");
            Assert.That(walkability.IsWalkable(EnemySpawnCell), Is.True, "Empty enemy spawn cell is walkable.");

            Assert.That(walkability.IsWalkable(TownHallCell), Is.False, "TownHall blocks walkability.");
            Assert.That(walkability.IsWalkable(InnerWallCell), Is.False, "InnerWall blocks walkability.");
            Assert.That(walkability.IsWalkable(OuterWallCell), Is.False, "OuterWall blocks walkability.");

            Assert.That(gridSystem.TryOccupy(UnitCorridorCell, CellOccupantType.Unit), Is.True);
            Assert.That(walkability.IsWalkable(UnitCorridorCell), Is.True,
                "A unit occupant keeps the cell walkable so corridors do not act as walls.");

            Assert.That(gridSystem.TryOccupy(InnerZoneCell, CellOccupantType.Building), Is.True);
            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.False, "Building occupant blocks walkability.");

            Assert.That(gridSystem.TryPlaceObstacle(ExteriorCell), Is.True);
            Assert.That(walkability.IsWalkable(ExteriorCell), Is.False, "Obstacle occupant blocks walkability.");
        }

        [Test]
        public void GridSystem_IsWalkable_ReflectsBuildingAndWallLifecycleImmediately()
        {
            GridSystem gridSystem = CreateGrid();
            IWalkabilityGrid walkability = gridSystem;
            BuildingSystem buildingSystem = Track(new BuildingSystem(gridSystem, new FreeResourceCostHandler()));
            WallSystem wallSystem = Track(new WallSystem(
                gridSystem,
                CreateWallConfig(WallLayer.Inner),
                CreateWallConfig(WallLayer.Outer)));
            BasicBuildingConfig buildingConfig = CreateBuildingConfig();

            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.True);
            Assert.That(buildingSystem.TryPlace(buildingConfig, InnerZoneCell, out BuildingBase building), Is.True);
            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.False);

            Assert.That(buildingSystem.TryDemolish(InnerZoneCell), Is.True);
            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.True);

            Assert.That(buildingSystem.TryPlace(buildingConfig, InnerZoneCell, out building), Is.True);
            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.False);
            Assert.That(building.TakeDamage(building.MaxHp), Is.True);
            Assert.That(walkability.IsWalkable(InnerZoneCell), Is.True);

            Assert.That(walkability.IsWalkable(InnerWallCell), Is.False);
            Assert.That(wallSystem.TryGetWall(InnerWallCell, out WallSegment wall), Is.True);
            Assert.That(wall.TakeDamage(wall.MaxHp), Is.True);
            Assert.That(walkability.IsWalkable(InnerWallCell), Is.True,
                "Breached wall cell becomes walkable immediately.");

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, InnerWallCell), Is.True);
            Assert.That(walkability.IsWalkable(InnerWallCell), Is.False,
                "Restored wall cell blocks walkability immediately.");
        }

        [Test]
        public void GridSystem_And_PathfindingGrid_AgreeOnCells()
        {
            GridSystem gridSystem = CreateGrid(cellSize: 2f);
            IWalkabilityGrid walkability = gridSystem;
            // PathfindingGrid не хранит свою сетку: он читает ту же реализацию IWalkabilityGrid
            PathfindingGrid pathfindingGrid = new PathfindingGrid(walkability);

            Vector2Int[] cells =
            {
                new Vector2Int(0, 0),
                new Vector2Int(6, 6),
                new Vector2Int(12, 12),
                new Vector2Int(2, 9),
                new Vector2Int(10, 4),
            };

            foreach (Vector2Int cell in cells)
            {
                Vector3 expectedCenter = walkability.CellToWorldCenter(cell);
                Vector3 pathfindingCenter = pathfindingGrid.CellToWorldCenter(cell);

                Assert.That(pathfindingCenter.x, Is.EqualTo(expectedCenter.x).Within(0.0001f));
                Assert.That(pathfindingCenter.z, Is.EqualTo(expectedCenter.z).Within(0.0001f));
                Assert.That(pathfindingGrid.WorldToCell(expectedCenter), Is.EqualTo(cell));
                Assert.That(walkability.WorldToCell(pathfindingCenter), Is.EqualTo(cell));
                Assert.That(pathfindingGrid.IsWalkable(cell), Is.EqualTo(walkability.IsWalkable(cell)),
                    "The pathfinder must see the live walkability of the grid.");
            }
        }

        [Test]
        public void GridSystem_IsWalkable_ReflectsGateLifecycleImmediately()
        {
            GridSystem gridSystem = CreateGrid();
            IWalkabilityGrid walkability = gridSystem;
            WallSystem wallSystem = Track(new WallSystem(
                gridSystem,
                CreateWallConfig(WallLayer.Inner),
                CreateWallConfig(WallLayer.Outer)));

            Vector2Int gateCell = new Vector2Int(6, 8);
            Assert.That(wallSystem.TryGetWall(gateCell, out WallSegment segment), Is.True);
            Assert.That(segment, Is.InstanceOf<IGate>());
            IGate gate = (IGate)segment;

            Assert.That(walkability.IsWalkable(gateCell), Is.False,
                "Intact gate cell blocks walkability.");

            Assert.That(gate.TakeDamage(gate.MaxHp), Is.True);
            Assert.That(walkability.IsWalkable(gateCell), Is.True,
                "Breached gate cell becomes walkable immediately.");

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, gateCell), Is.True);
            Assert.That(walkability.IsWalkable(gateCell), Is.False,
                "Restored gate cell blocks walkability immediately.");
        }

        private GridSystem CreateGrid(float cellSize = 1f)
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 13;
            serialized.FindProperty("_height").intValue = 13;
            serialized.FindProperty("_cellSize").floatValue = cellSize;
            serialized.FindProperty("_townHallSize").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(3, 3);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return Track(new GridSystem(config));
        }

        private BasicBuildingConfig CreateBuildingConfig()
        {
            BasicBuildingConfig config = ScriptableObject.CreateInstance<BasicBuildingConfig>();
            _createdObjects.Add(config);

            GameObject prefab = new GameObject("WalkabilityTestBuildingPrefab");
            _createdObjects.Add(prefab);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "basic";
            serialized.FindProperty("_displayName").stringValue = "Basic";
            serialized.FindProperty("_prefab").objectReferenceValue = prefab;
            serialized.FindProperty("_maxHp").intValue = 50;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private WallConfig CreateWallConfig(WallLayer layer)
        {
            WallConfig config = ScriptableObject.CreateInstance<WallConfig>();
            _createdObjects.Add(config);

            GameObject prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.name = "WalkabilityTestWallPrefab";
            _createdObjects.Add(prefab);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_layer").enumValueIndex = (int)layer;
            serialized.FindProperty("_maxHp").intValue = 100;
            serialized.FindProperty("_prefab").objectReferenceValue = prefab;
            serialized.FindProperty("_cornerPrefab").objectReferenceValue = prefab;
            serialized.FindProperty("_gatePrefab").objectReferenceValue = prefab;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private T Track<T>(T disposable)
            where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }
    }
}
