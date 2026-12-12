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

        private WallSystem CreateWallSystem(GridSystem grid)
        {
            WallSystem wallSystem = new WallSystem(
                grid,
                CreateWallConfig(WallLayer.Inner),
                CreateWallConfig(WallLayer.Outer));
            _wallSystems.Add(wallSystem);
            return wallSystem;
        }

        private WallConfig CreateWallConfig(
            WallLayer layer,
            int maxHp = 100,
            GameObject prefab = null,
            bool assignPrefab = true,
            GameObject cornerPrefab = null,
            bool assignCornerPrefab = true)
        {
            WallConfig config = ScriptableObject.CreateInstance<WallConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_layer").enumValueIndex = (int)layer;
            serialized.FindProperty("_maxHp").intValue = maxHp;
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
