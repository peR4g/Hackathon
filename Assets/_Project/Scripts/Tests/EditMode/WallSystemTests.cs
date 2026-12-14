using System;
using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using Hackathon.Walls;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class WallSystemTests
    {
        private static readonly Vector2Int InnerWallCell = new Vector2Int(4, 4);
        private static readonly Vector2Int OuterWallCell = new Vector2Int(2, 2);

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();
        private readonly List<WallSystem> _wallSystems = new List<WallSystem>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            foreach (WallSystem wallSystem in _wallSystems)
            {
                if (wallSystem != null)
                {
                    wallSystem.Dispose();
                }
            }

            _wallSystems.Clear();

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
                () => new WallSystem(null, CreateWallConfig(WallLayer.Inner), CreateWallConfig(WallLayer.Outer)));

            Assert.That(exception.ParamName, Is.EqualTo("grid"));
        }

        [Test]
        public void Constructor_NullInnerConfig_ThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new WallSystem(CreateGrid(), null, CreateWallConfig(WallLayer.Outer)));

            Assert.That(exception.ParamName, Is.EqualTo("innerConfig"));
        }

        [Test]
        public void Constructor_InvalidConfig_ThrowsArgumentException()
        {
            WallConfig invalid = CreateWallConfig(WallLayer.Inner, maxHp: 0);

            Assert.Throws<ArgumentException>(
                () => new WallSystem(CreateGrid(), invalid, CreateWallConfig(WallLayer.Outer)));
        }

        [Test]
        public void Constructor_SwappedLayers_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(
                () => new WallSystem(
                    CreateGrid(),
                    CreateWallConfig(WallLayer.Outer),
                    CreateWallConfig(WallLayer.Inner)));
        }

        [Test]
        public void Constructor_InitializesExactSegmentCounts()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);
            Hackathon.Grid.GridLayout layout = grid.Layout;

            int innerExpected = 2 * (layout.InnerWallRect.width + layout.InnerWallRect.height) - 4;
            int outerExpected = 2 * (layout.OuterWallRect.width + layout.OuterWallRect.height) - 4;

            Assert.That(innerExpected, Is.EqualTo(16));
            Assert.That(outerExpected, Is.EqualTo(32));
            Assert.That(wallSystem.Segments.Count, Is.EqualTo(innerExpected + outerExpected));
            Assert.That(wallSystem.TryGetWall(InnerWallCell, out WallSegment inner), Is.True);
            Assert.That(inner.Layer, Is.EqualTo(WallLayer.Inner));
            Assert.That(wallSystem.TryGetWall(OuterWallCell, out WallSegment outer), Is.True);
            Assert.That(outer.Layer, Is.EqualTo(WallLayer.Outer));
        }

        // ---------- Config validation ----------

        [Test]
        public void TryValidate_ValidConfig_ReturnsTrue()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner);

            Assert.That(config.TryValidate(out string error), Is.True, error);
        }

        [Test]
        public void TryValidate_NonPositiveMaxHp_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner, maxHp: 0);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_maxHp"));
        }

        [Test]
        public void TryValidate_NullPrefab_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner, prefab: null, assignPrefab: false);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_prefab"));
        }

        [Test]
        public void TryValidate_PrefabWithoutMeshComponents_Fails()
        {
            GameObject empty = new GameObject("EmptyWallPrefab");
            _createdObjects.Add(empty);
            WallConfig config = CreateWallConfig(WallLayer.Inner, prefab: empty);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("MeshFilter"));
        }

        [Test]
        public void TryValidate_NullCornerPrefab_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner, cornerPrefab: null, assignCornerPrefab: false);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_cornerPrefab"));
        }

        [Test]
        public void TryValidate_CornerPrefabWithoutMeshComponents_Fails()
        {
            GameObject empty = new GameObject("EmptyCornerPrefab");
            _createdObjects.Add(empty);
            WallConfig config = CreateWallConfig(WallLayer.Inner, cornerPrefab: empty);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("MeshFilter"));
        }

        [Test]
        public void TryValidate_UndefinedLayer_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_layer").intValue = 99;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_layer"));
        }

        [Test]
        public void TryValidate_NullGatePrefab_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner, gatePrefab: null, assignGatePrefab: false);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_gatePrefab"));
        }

        [Test]
        public void TryValidate_GatePrefabWithoutMeshComponents_Fails()
        {
            GameObject empty = new GameObject("EmptyGatePrefab");
            _createdObjects.Add(empty);
            WallConfig config = CreateWallConfig(WallLayer.Inner, gatePrefab: empty);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("MeshFilter"));
        }

        [Test]
        public void TryValidate_NonPositiveGateMaxHp_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner, gateMaxHp: 0);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_gateMaxHp"));
        }

        [Test]
        public void TryValidate_UndefinedGateSides_Fails()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_gateSides").intValue = 16;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_gateSides"));
        }

        [Test]
        public void TryValidate_EverythingGateSides_IsTreatedAsAll()
        {
            WallConfig config = CreateWallConfig(WallLayer.Inner);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_gateSides").intValue = -1; // «Everything» из flags-дропдауна Unity
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.GateSides, Is.EqualTo(WallGateSides.All));
            Assert.That(config.TryValidate(out string error), Is.True, error);
        }

        // ---------- Damage & breach ----------
        // The IDamageable rules themselves (invalid amounts, fractional damage, death) are checked once for
        // every implementation in DamageableContractTests; here stays only what WallSystem does on breach.

        [Test]
        public void Breach_ReleasesCellAndRaisesWallBreached()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);
            wallSystem.TryGetWall(InnerWallCell, out WallSegment segment);
            int breachedCount = 0;
            wallSystem.WallBreached += _ => breachedCount++;

            Assert.That(segment.TakeDamage(segment.MaxHp), Is.True);

            Assert.That(segment.IsBreached, Is.True);
            Assert.That(grid.TryGetCell(InnerWallCell, out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.None));
            Assert.That(breachedCount, Is.EqualTo(1));
            Assert.That(wallSystem.Segments.Count, Is.EqualTo(48));
        }

        // ---------- Restore ----------

        [Test]
        public void TryRestoreOrBuildWall_OutsideLayerRing_Fails()
        {
            WallSystem wallSystem = CreateWallSystem(CreateGrid());

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, new Vector2Int(6, 6)), Is.False);
            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Outer, InnerWallCell), Is.False);
            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, OuterWallCell), Is.False);
        }

        [Test]
        public void TryRestoreOrBuildWall_AliveWall_Fails()
        {
            WallSystem wallSystem = CreateWallSystem(CreateGrid());

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, InnerWallCell), Is.False);
        }

        [Test]
        public void TryRestoreOrBuildWall_BreachedWall_RestoresAndRaisesWallRestored()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);
            wallSystem.TryGetWall(InnerWallCell, out WallSegment segment);
            int restoredCount = 0;
            wallSystem.WallRestored += _ => restoredCount++;
            segment.TakeDamage(segment.MaxHp);

            bool result = wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, InnerWallCell);

            Assert.That(result, Is.True);
            Assert.That(segment.IsAlive, Is.True);
            Assert.That(segment.CurrentHp, Is.EqualTo(segment.MaxHp));
            Assert.That(grid.TryGetCell(InnerWallCell, out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.InnerWall));
            Assert.That(restoredCount, Is.EqualTo(1));
            Assert.That(wallSystem.TryGetWall(InnerWallCell, out WallSegment restored), Is.True);
            Assert.That(restored, Is.SameAs(segment));
        }

        [Test]
        public void TryRestoreOrBuildWall_AfterBreach_WrongLayerFails()
        {
            WallSystem wallSystem = CreateWallSystem(CreateGrid());
            wallSystem.TryGetWall(InnerWallCell, out WallSegment segment);
            segment.TakeDamage(segment.MaxHp);

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Outer, InnerWallCell), Is.False);
            Assert.That(segment.IsBreached, Is.True);
        }

        // ---------- Lifecycle ----------

        [Test]
        public void Dispose_IsIdempotentAndClearsSegments()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);

            wallSystem.Dispose();
            wallSystem.Dispose();

            Assert.That(wallSystem.Segments.Count, Is.EqualTo(0));
            Assert.That(grid.TryGetCell(InnerWallCell, out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.InnerWall));
        }

        [Test]
        public void PostDispose_TryRestoreOrBuildWall_ThrowsObjectDisposedException()
        {
            WallSystem wallSystem = CreateWallSystem(CreateGrid());
            wallSystem.Dispose();

            Assert.Throws<ObjectDisposedException>(
                () => wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, InnerWallCell));
        }

        // ---------- Gates ----------

        [Test]
        public void Gates_DefaultSides_CreateFourInnerAndFourOuterGates()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);

            Vector2Int[] expectedGateCells =
            {
                new Vector2Int(6, 8),
                new Vector2Int(8, 6),
                new Vector2Int(6, 4),
                new Vector2Int(4, 6),
                new Vector2Int(6, 10),
                new Vector2Int(10, 6),
                new Vector2Int(6, 2),
                new Vector2Int(2, 6),
            };

            Assert.That(wallSystem.Segments.Count, Is.EqualTo(48));
            Assert.That(wallSystem.Gates.Count, Is.EqualTo(8));

            var actualGateCells = new List<Vector2Int>();
            foreach (IGate gate in wallSystem.Gates)
            {
                Assert.That(gate.Cells.width, Is.EqualTo(1));
                Assert.That(gate.Cells.height, Is.EqualTo(1));
                Vector2Int cell = new Vector2Int(gate.Cells.x, gate.Cells.y);
                actualGateCells.Add(cell);

                Assert.That(gate.MaxHp, Is.EqualTo(200f));
                Assert.That(gate.Center, Is.EqualTo(grid.CellToWorldCenter(cell)));
                Assert.That(wallSystem.TryGetWall(cell, out WallSegment segment), Is.True);
                Assert.That(segment, Is.SameAs(gate));
                Assert.That(segment.IsGate, Is.True);
            }

            Assert.That(actualGateCells, Is.EquivalentTo(expectedGateCells));

            Assert.That(wallSystem.TryGetWall(InnerWallCell, out WallSegment innerCorner), Is.True);
            Assert.That(innerCorner.IsGate, Is.False);
            Assert.That(wallSystem.TryGetWall(OuterWallCell, out WallSegment outerCorner), Is.True);
            Assert.That(outerCorner.IsGate, Is.False);
        }

        [Test]
        public void Gates_None_CreateNoGatesAndLeaveMidpointsAsStraightSegments()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid, WallGateSides.None, WallGateSides.None);

            Vector2Int[] midpointCells =
            {
                new Vector2Int(6, 8),
                new Vector2Int(8, 6),
                new Vector2Int(6, 4),
                new Vector2Int(4, 6),
                new Vector2Int(6, 10),
                new Vector2Int(10, 6),
                new Vector2Int(6, 2),
                new Vector2Int(2, 6),
            };

            Assert.That(wallSystem.Gates, Is.Empty);
            Assert.That(wallSystem.Segments.Count, Is.EqualTo(48));

            foreach (Vector2Int cell in midpointCells)
            {
                Assert.That(wallSystem.TryGetWall(cell, out WallSegment segment), Is.True);
                Assert.That(segment.IsGate, Is.False);
                Assert.That(segment, Is.Not.AssignableTo<IGate>());
                Assert.That(segment.MaxHp, Is.EqualTo(100f));
            }
        }

        [Test]
        public void Gates_CustomSides_CreateOnlyEnabledSides()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(
                grid,
                WallGateSides.North | WallGateSides.West,
                WallGateSides.None);

            Assert.That(wallSystem.Gates.Count, Is.EqualTo(2));

            var actualGateCells = new List<Vector2Int>();
            foreach (IGate gate in wallSystem.Gates)
            {
                actualGateCells.Add(new Vector2Int(gate.Cells.x, gate.Cells.y));
            }

            Assert.That(actualGateCells, Is.EquivalentTo(new[]
            {
                new Vector2Int(6, 8),
                new Vector2Int(4, 6),
            }));

            Vector2Int[] disabledMidpoints =
            {
                new Vector2Int(8, 6),
                new Vector2Int(6, 4),
                new Vector2Int(6, 10),
                new Vector2Int(10, 6),
                new Vector2Int(6, 2),
                new Vector2Int(2, 6),
            };

            foreach (Vector2Int cell in disabledMidpoints)
            {
                Assert.That(wallSystem.TryGetWall(cell, out WallSegment segment), Is.True);
                Assert.That(segment.IsGate, Is.False);
            }
        }

        [Test]
        public void Gate_Breach_ReleasesCellAndRaisesWallBreachedOnce()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);
            Vector2Int gateCell = new Vector2Int(6, 8);
            Assert.That(wallSystem.TryGetWall(gateCell, out WallSegment segment), Is.True);
            Assert.That(segment, Is.InstanceOf<IGate>());

            IGate gate = (IGate)segment;
            int breachedCount = 0;
            WallSegment breachedSegment = null;
            wallSystem.WallBreached += breached =>
            {
                breachedCount++;
                breachedSegment = breached;
            };

            Assert.That(gate.TakeDamage(gate.MaxHp), Is.True);
            Assert.That(gate.IsBreached, Is.True);
            Assert.That(gate.IsAlive, Is.False);
            Assert.That(grid.TryGetCell(gateCell, out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.None));
            Assert.That(breachedCount, Is.EqualTo(1));
            Assert.That(breachedSegment, Is.SameAs(segment));
            Assert.That(wallSystem.Gates.Count, Is.EqualTo(8));
        }

        [Test]
        public void Gate_Restore_RefillsGateHpAndKeepsGatesStable()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);
            Vector2Int gateCell = new Vector2Int(6, 8);
            Assert.That(wallSystem.TryGetWall(gateCell, out WallSegment segment), Is.True);
            Assert.That(segment, Is.InstanceOf<IGate>());

            IGate gate = (IGate)segment;
            Assert.That(gate.TakeDamage(gate.MaxHp), Is.True);

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, gateCell), Is.True);
            Assert.That(gate.IsBreached, Is.False);
            Assert.That(gate.IsAlive, Is.True);
            Assert.That(gate.CurrentHp, Is.EqualTo(200f));
            Assert.That(gate.MaxHp, Is.EqualTo(200f));
            Assert.That(wallSystem.Gates.Count, Is.EqualTo(8));
            Assert.That(wallSystem.TryGetWall(gateCell, out WallSegment restored), Is.True);
            Assert.That(restored, Is.SameAs(segment));
        }

        [Test]
        public void TryRestoreOrBuildWall_CellWithoutSegment_CreatesGateAndRegistersItOnce()
        {
            GridSystem grid = CreateGrid();
            Vector2Int gateCell = new Vector2Int(6, 8);
            Assert.That(grid.TryRelease(gateCell), Is.True);

            WallSystem wallSystem = CreateWallSystem(grid);
            Assert.That(wallSystem.TryGetWall(gateCell, out _), Is.False);
            Assert.That(wallSystem.Gates.Count, Is.EqualTo(7));

            Assert.That(wallSystem.TryRestoreOrBuildWall(WallLayer.Inner, gateCell), Is.True);
            Assert.That(wallSystem.TryGetWall(gateCell, out WallSegment built), Is.True);
            Assert.That(built, Is.InstanceOf<IGate>());
            Assert.That(built.IsGate, Is.True);
            Assert.That(wallSystem.Gates.Count, Is.EqualTo(8));
            Assert.That(wallSystem.Gates, Has.Exactly(1).SameAs(built));
        }

        [Test]
        public void Dispose_ClearsGates()
        {
            GridSystem grid = CreateGrid();
            WallSystem wallSystem = CreateWallSystem(grid);
            Assert.That(wallSystem.Gates.Count, Is.EqualTo(8));

            wallSystem.Dispose();

            Assert.That(wallSystem.Gates, Is.Empty);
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

        private WallSystem CreateWallSystem(
            GridSystem grid,
            WallGateSides innerSides = WallGateSides.All,
            WallGateSides outerSides = WallGateSides.All)
        {
            WallSystem wallSystem = new WallSystem(
                grid,
                CreateWallConfig(WallLayer.Inner, gateSides: innerSides),
                CreateWallConfig(WallLayer.Outer, gateSides: outerSides));
            _wallSystems.Add(wallSystem);
            return wallSystem;
        }

        private WallConfig CreateWallConfig(
            WallLayer layer,
            int maxHp = 100,
            GameObject prefab = null,
            bool assignPrefab = true,
            GameObject cornerPrefab = null,
            bool assignCornerPrefab = true,
            GameObject gatePrefab = null,
            bool assignGatePrefab = true,
            int gateMaxHp = 200,
            WallGateSides gateSides = WallGateSides.All)
        {
            WallConfig config = ScriptableObject.CreateInstance<WallConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_layer").enumValueIndex = (int)layer;
            serialized.FindProperty("_maxHp").intValue = maxHp;
            serialized.FindProperty("_gateMaxHp").intValue = gateMaxHp;
            serialized.FindProperty("_gateSides").intValue = (int)gateSides;
            if (assignPrefab)
            {
                serialized.FindProperty("_prefab").objectReferenceValue =
                    prefab != null ? prefab : CreateWallPrefab();
            }
            else
            {
                serialized.FindProperty("_prefab").objectReferenceValue = null;
            }

            if (assignCornerPrefab)
            {
                serialized.FindProperty("_cornerPrefab").objectReferenceValue =
                    cornerPrefab != null ? cornerPrefab : CreateWallPrefab();
            }
            else
            {
                serialized.FindProperty("_cornerPrefab").objectReferenceValue = null;
            }

            if (assignGatePrefab)
            {
                serialized.FindProperty("_gatePrefab").objectReferenceValue =
                    gatePrefab != null ? gatePrefab : CreateWallPrefab();
            }
            else
            {
                serialized.FindProperty("_gatePrefab").objectReferenceValue = null;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private GameObject CreateWallPrefab()
        {
            GameObject prefab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            prefab.name = "WallPrefab";
            _createdObjects.Add(prefab);
            return prefab;
        }
    }
}
