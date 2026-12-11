using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Core;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using GridLayout = Hackathon.Grid.GridLayout;

namespace Hackathon.Tests.EditMode
{
    public sealed class GridSystemTests
    {
        // Minimal valid config: 13x13 cells, 1x1 town hall, 3x3 inner zone, 1-wide corridor, 1-wide spawn border.
        // Its zone ring layout is:
        //   town hall (6,6); inner zone x/y 5..7; inner wall ring on the 5x5 rect 4..8;
        //   corridor ring on the 7x7 rect 3..9 minus the wall; outer wall ring on the 9x9 rect 2..10;
        //   one-cell empty exterior strip on 1/11; spawn border on 0/12.
        private const int SmallMapSize = 13;

        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();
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

            foreach (IDisposable disposable in _disposables)
            {
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            _disposables.Clear();

            foreach (ScriptableObject createdObject in _createdObjects)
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
        public void Constructor_NullConfigThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new GridSystem(null),
                "The grid cannot be constructed without its config.");
            Assert.That(
                exception.ParamName,
                Is.EqualTo("config"),
                "The null-config failure identifies the missing config parameter.");
        }

        [Test]
        public void Constructor_InvalidConfigThrowsArgumentException()
        {
            GridConfig config = CreateConfig(13, 13, 0f, Vector2Int.one, new Vector2Int(3, 3), 1, 1);

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => CreateGrid(config),
                "The grid refuses to start on an invalid config instead of silently defaulting.");

            Assert.That(
                exception.Message,
                Does.Contain(nameof(GridConfig)),
                "The invalid-config failure names the config in its message.");
        }

        // ---------- Config validation ----------

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(-1f)]
        [TestCase(0f)]
        public void TryValidate_NonPositiveCellSizeReturnsFalseWithMessage(float cellSize)
        {
            GridConfig config = CreateConfig(13, 13, cellSize, Vector2Int.one, new Vector2Int(3, 3), 1, 1);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, $"Cell size {cellSize} must not pass validation.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [TestCase(0, 101)]
        [TestCase(101, 0)]
        [TestCase(-1, 101)]
        [TestCase(100, 101)]
        [TestCase(101, 100)]
        public void TryValidate_InvalidMapDimensionsReturnsFalse(int width, int height)
        {
            GridConfig config = CreateConfig(width, height, 1f, new Vector2Int(3, 3), new Vector2Int(25, 25), 1, 3);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, $"Map size {width}x{height} must not pass validation.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [TestCase(0, 0)]
        [TestCase(2, 2)]
        [TestCase(1, 2)]
        public void TryValidate_InvalidTownHallSizeReturnsFalse(int townHallX, int townHallY)
        {
            GridConfig config = CreateConfig(13, 13, 1f, new Vector2Int(townHallX, townHallY), new Vector2Int(5, 5), 1, 1);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, $"Town hall size ({townHallX},{townHallY}) must not pass validation.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [Test]
        public void TryValidate_InnerZoneSmallerThanTownHallRingReturnsFalse()
        {
            GridConfig config = CreateConfig(13, 13, 1f, new Vector2Int(3, 3), new Vector2Int(3, 3), 1, 1);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, "The inner zone must leave a 1-cell buildable ring around the town hall.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [TestCase(24, 25)]
        [TestCase(25, 24)]
        public void TryValidate_EvenInnerZoneReturnsFalse(int innerX, int innerY)
        {
            GridConfig config = CreateConfig(31, 31, 1f, new Vector2Int(3, 3), new Vector2Int(innerX, innerY), 1, 1);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, $"Inner zone size ({innerX},{innerY}) must be odd on both axes.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [TestCase(0, 3, "unit corridor")]
        [TestCase(3, 0, "enemy spawn border")]
        public void TryValidate_NonPositiveRingWidthsReturnFalse(int corridorWidth, int spawnBorderWidth, string label)
        {
            GridConfig config = CreateConfig(13, 13, 1f, Vector2Int.one, new Vector2Int(3, 3), corridorWidth, spawnBorderWidth);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, $"The {label} width must be at least 1.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [Test]
        public void TryValidate_MissingExteriorGapReturnsFalse()
        {
            // Outer wall needs 3 + 2 * 3 = 9 cells; border 3 needs 3 + 2 * (3 + 1) = 17 columns total, exceeding 13.
            GridConfig config = CreateConfig(13, 13, 1f, Vector2Int.one, new Vector2Int(3, 3), 1, 3);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.False, "A config with no 1-cell empty exterior gap between the outer wall and the spawn border must be rejected.");
            Assert.That(error, Is.Not.Null.And.Not.Empty, "A failed config must report its reason.");
        }

        [Test]
        public void TryValidate_DefaultConfigIsValid()
        {
            GridConfig config = CreateDefaultConfig();

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.True, "The 101x101 default config must always pass validation.");
            Assert.That(error, Is.Null, "A valid config reports no error.");
        }

        [Test]
        public void TryValidate_MinimalConfigIsValid()
        {
            GridConfig config = CreateConfig(13, 13, 1f, Vector2Int.one, new Vector2Int(3, 3), 1, 1);

            bool isValid = config.TryValidate(out string error);

            Assert.That(isValid, Is.True, "The smallest legal layout (13x13, 1x1 hall, 3x3 inner zone, 1-wide corridor, 1-wide border) must pass validation.");
            Assert.That(error, Is.Null, "A valid config reports no error.");
        }

        // ---------- GridLayout ----------

        [Test]
        public void FromConfig_NullConfigThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => GridLayout.FromConfig(null),
                "The layout cannot be built without its config.");
            Assert.That(
                exception.ParamName,
                Is.EqualTo("config"),
                "The null-config failure identifies the missing config parameter.");
        }

        [Test]
        public void FromConfig_InvalidConfigThrowsArgumentException()
        {
            GridConfig config = CreateConfig(13, 13, -1f, Vector2Int.one, new Vector2Int(3, 3), 1, 1);

            Assert.Throws<ArgumentException>(
                () => GridLayout.FromConfig(config),
                "The layout refuses invalid configs instead of silently approximating.");
        }

        [Test]
        public void FromConfig_MinimalLayoutMatchesConfig()
        {
            GridConfig config = CreateConfig(13, 13, 1f, Vector2Int.one, new Vector2Int(3, 3), 1, 1);

            GridLayout layout = GridLayout.FromConfig(config);

            Assert.That(layout.Width, Is.EqualTo(13), "The layout stores the configured width.");
            Assert.That(layout.Height, Is.EqualTo(13), "The layout stores the configured height.");
            Assert.That(layout.CellSize, Is.EqualTo(1f), "The layout stores the configured cell size.");
            Assert.That(layout.WorldWidth, Is.EqualTo(13f), "World width equals cells times cell size.");
            Assert.That(layout.WorldHeight, Is.EqualTo(13f), "World height equals cells times cell size.");
            Assert.That(layout.CenterCell, Is.EqualTo(new Vector2Int(6, 6)), "The center cell of an odd map is the exact middle.");
            Assert.That(layout.EnemySpawnBorderWidth, Is.EqualTo(1), "The layout stores the configured spawn border width.");
        }

        [Test]
        public void FromConfig_DefaultLayoutRectsAreSymmetric()
        {
            GridConfig config = CreateDefaultConfig();

            GridLayout layout = GridLayout.FromConfig(config);

            Assert.That(layout.TownHallRect, Is.EqualTo(new RectInt(49, 49, 3, 3)), "The town hall sits centered on the center cell.");
            Assert.That(layout.InnerZoneRect, Is.EqualTo(new RectInt(38, 38, 25, 25)), "The inner zone is centered and covers the buildable ring.");
            Assert.That(layout.InnerWallRect, Is.EqualTo(new RectInt(37, 37, 27, 27)), "The inner wall ring is one cell outside the inner zone.");
            Assert.That(layout.UnitCorridorRect, Is.EqualTo(new RectInt(36, 36, 29, 29)), "The unit corridor ring follows the wall at the configured width.");
            Assert.That(layout.OuterWallRect, Is.EqualTo(new RectInt(35, 35, 31, 31)), "The outer wall ring is one cell outside the corridor.");
        }

        // ---------- Zone layout ----------

        [Test]
        public void Zone_TownHallIsOccupiedAndHasNoFlags()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            Assert.That(TryGetCell(grid, new Vector2Int(6, 6), out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.TownHall), "The town hall cell is occupied by the town hall.");
            Assert.That(cell.Flags, Is.EqualTo(CellFlags.None), "The town hall cell carries no zone flags.");
            Assert.That(cell.IsOccupied, Is.True, "The town hall cell is occupied.");
        }

        [Test]
        public void Zone_InnerZoneIsBuildableAndUnitPlaceable()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            foreach (Vector2Int cell in new[] { new Vector2Int(5, 5), new Vector2Int(6, 5), new Vector2Int(7, 7) })
            {
                Assert.That(TryGetCell(grid, cell, out GridCell value), Is.True);
                Assert.That(
                    value.Flags,
                    Is.EqualTo(CellFlags.Buildable | CellFlags.UnitPlaceable),
                    $"Inner zone cell {cell} allows buildings and units.");
                Assert.That(value.IsOccupied, Is.False, $"Inner zone cell {cell} starts empty.");
            }
        }

        [Test]
        public void Zone_InnerWallRingIsOccupied()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            foreach (Vector2Int cell in new[] { new Vector2Int(6, 4), new Vector2Int(4, 6), new Vector2Int(8, 6), new Vector2Int(4, 4) })
            {
                Assert.That(TryGetCell(grid, cell, out GridCell value), Is.True);
                Assert.That(value.Occupant, Is.EqualTo(CellOccupantType.InnerWall), $"Inner wall cell {cell} is occupied by the wall.");
                Assert.That(value.Flags, Is.EqualTo(CellFlags.None), $"Inner wall cell {cell} carries no zone flags.");
            }
        }

        [Test]
        public void Zone_UnitCorridorIsUnitPlaceableOnly()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            foreach (Vector2Int cell in new[] { new Vector2Int(6, 3), new Vector2Int(3, 6), new Vector2Int(9, 6), new Vector2Int(3, 3) })
            {
                Assert.That(TryGetCell(grid, cell, out GridCell value), Is.True);
                Assert.That(
                    value.Flags,
                    Is.EqualTo(CellFlags.UnitPlaceable),
                    $"Corridor cell {cell} allows units but not buildings.");
                Assert.That(value.IsOccupied, Is.False, $"Corridor cell {cell} starts empty.");
            }
        }

        [Test]
        public void Zone_OuterWallRingIsOccupied()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            foreach (Vector2Int cell in new[] { new Vector2Int(6, 2), new Vector2Int(2, 6), new Vector2Int(10, 6), new Vector2Int(2, 2) })
            {
                Assert.That(TryGetCell(grid, cell, out GridCell value), Is.True);
                Assert.That(value.Occupant, Is.EqualTo(CellOccupantType.OuterWall), $"Outer wall cell {cell} is occupied by the wall.");
                Assert.That(value.Flags, Is.EqualTo(CellFlags.None), $"Outer wall cell {cell} carries no zone flags.");
            }
        }

        [Test]
        public void Zone_ExteriorStripIsEmpty()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            foreach (Vector2Int cell in new[] { new Vector2Int(1, 6), new Vector2Int(11, 6), new Vector2Int(1, 1) })
            {
                Assert.That(TryGetCell(grid, cell, out GridCell value), Is.True);
                Assert.That(
                    value.Flags,
                    Is.EqualTo(CellFlags.None),
                    $"Exterior strip cell {cell} stays walkable and unbuilt.");
                Assert.That(value.IsOccupied, Is.False, $"Exterior strip cell {cell} starts empty.");
            }
        }

        [Test]
        public void Zone_EnemySpawnBorderIsSpawnableOnly()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            foreach (Vector2Int cell in new[] { new Vector2Int(0, 6), new Vector2Int(12, 6), new Vector2Int(6, 0), new Vector2Int(0, 0), new Vector2Int(12, 12), new Vector2Int(3, 12) })
            {
                Assert.That(TryGetCell(grid, cell, out GridCell value), Is.True);
                Assert.That(value.Flags, Is.EqualTo(CellFlags.EnemySpawnable), $"Spawn border cell {cell} is reserved for enemy spawning.");
                Assert.That(value.IsOccupied, Is.False, $"Spawn border cell {cell} starts empty.");
            }
        }

        // ---------- World <-> cell mapping ----------

        [Test]
        public void CenterCell_MapsTo_WorldOrigin()
        {
            Assert.That(CreateGrid(CreateMinimalConfig()).CellToWorldCenter(new Vector2Int(6, 6)), Is.EqualTo(Vector3.zero));
            Assert.That(
                CreateGrid(CreateMinimalConfig(0.5f)).CellToWorldCenter(new Vector2Int(6, 6)),
                Is.EqualTo(Vector3.zero),
                "The center cell maps to the origin for any cell size.");
        }

        [Test]
        public void CellToWorldCenter_FollowsCellDistance()
        {
            Assert.That(
                CreateGrid(CreateMinimalConfig()).CellToWorldCenter(new Vector2Int(8, 3)),
                Is.EqualTo(new Vector3(2f, 0f, -3f)),
                "Cell centers are spaced by the cell size on the XZ plane.");
        }

        [Test]
        public void CellToWorldCenter_RoundTripsThroughWorldToCell()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            GridSystem halfCellGrid = CreateGrid(CreateMinimalConfig(0.5f));

            foreach (Vector2Int cell in new[] { new Vector2Int(0, 0), new Vector2Int(6, 6), new Vector2Int(12, 12), new Vector2Int(7, 6), new Vector2Int(0, 12) })
            {
                Assert.That(grid.WorldToCell(grid.CellToWorldCenter(cell)), Is.EqualTo(cell), $"Cell {cell} survives the world round trip.");
                Assert.That(
                    halfCellGrid.WorldToCell(halfCellGrid.CellToWorldCenter(cell)),
                    Is.EqualTo(cell),
                    $"Cell {cell} survives the world round trip for a half-unit cell size.");
            }
        }

        [Test]
        public void WorldToCell_CellBoundariesBelongToPositiveNeighbor()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            Assert.That(grid.WorldToCell(new Vector3(0.5f, 0f, 0f)), Is.EqualTo(new Vector2Int(7, 6)), "The shared right edge of the center cell belongs to the +X neighbor.");
            Assert.That(grid.WorldToCell(new Vector3(-0.5f, 0f, 0f)), Is.EqualTo(new Vector2Int(6, 6)), "The shared left edge of the center cell belongs to the +X neighbor.");
            Assert.That(grid.WorldToCell(new Vector3(0f, 0f, 0.5f)), Is.EqualTo(new Vector2Int(6, 7)), "The shared top edge of the center cell belongs to the +Z neighbor.");
            Assert.That(grid.WorldToCell(new Vector3(0f, 0f, -0.5f)), Is.EqualTo(new Vector2Int(6, 6)), "The shared bottom edge of the center cell belongs to the +Z neighbor.");
        }

        [Test]
        public void WorldToCell_NegativeCoordinatesStayInBounds()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            Assert.That(grid.WorldToCell(new Vector3(-6f, 0f, -6f)), Is.EqualTo(Vector2Int.zero), "World (-6, -6) is the lower-left corner cell.");
            Assert.That(grid.WorldToCell(new Vector3(-6.5f, 0f, 6.4f)), Is.EqualTo(new Vector2Int(0, 12)), "The leftmost map edge belongs to column 0.");
        }

        [Test]
        public void TryWorldToCell_OutOfBoundsReturnsFalse()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            Assert.That(grid.TryWorldToCell(new Vector3(6.6f, 0f, 0f), out _), Is.False, "Beyond the right edge there is no cell.");
            Assert.That(grid.TryWorldToCell(new Vector3(-6.6f, 0f, 0f), out _), Is.False, "Beyond the left edge there is no cell.");
            Assert.That(grid.TryWorldToCell(new Vector3(0f, 0f, 100.5f), out _), Is.False, "Beyond the top edge there is no cell.");
            Assert.That(TryWorldToCell(grid, new Vector3(-6.5f, 0f, -6.5f), out Vector2Int corner), Is.True, "The map corner cell is exactly in bounds.");
            Assert.That(corner, Is.EqualTo(Vector2Int.zero));
        }

        // ---------- Occupancy ----------

        [Test]
        public void TryOccupy_BuildingInInnerZoneSucceeds()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            bool occupied = grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building);

            Assert.That(occupied, Is.True, "A buildable cell accepts a building.");
            Assert.That(TryGetCell(grid, new Vector2Int(5, 5), out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.Building), "The occupant is stored on the cell.");
            Assert.That(cell.CanBuild, Is.False, "An occupied cell cannot be built on again.");
        }

        [Test]
        public void TryOccupy_UnitInCorridorSucceeds()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            bool occupied = grid.TryOccupy(new Vector2Int(6, 3), CellOccupantType.Unit);

            Assert.That(occupied, Is.True, "A unit-placeable cell accepts a unit.");
            Assert.That(TryGetCell(grid, new Vector2Int(6, 3), out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.Unit), "The unit is stored on the cell.");
        }

        [Test]
        public void TryOccupy_BuildingOutsideBuildableZoneFails()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            bool occupied = grid.TryOccupy(new Vector2Int(6, 3), CellOccupantType.Building);

            Assert.That(occupied, Is.False, "Corridor cells forbid buildings.");
            Assert.That(TryGetCell(grid, new Vector2Int(6, 3), out GridCell cell), Is.True);
            Assert.That(cell.IsOccupied, Is.False, "A rejected occupation leaves the cell empty.");
        }

        [Test]
        public void TryOccupy_UnitOutsideUnitPlaceableZoneFails()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            bool occupied = grid.TryOccupy(new Vector2Int(0, 6), CellOccupantType.Unit);

            Assert.That(occupied, Is.False, "Enemy spawn border cells forbid player units.");
            Assert.That(TryGetCell(grid, new Vector2Int(0, 6), out GridCell cell), Is.True);
            Assert.That(cell.IsOccupied, Is.False, "A rejected occupation leaves the cell empty.");
        }

        [Test]
        public void TryOccupy_TownHallIsRejectedEverywhere()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            bool onEmptyCell = grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.TownHall);
            ExpectGridError();

            bool onHallCell = grid.TryOccupy(new Vector2Int(6, 6), CellOccupantType.TownHall);

            Assert.That(onEmptyCell, Is.False, "The town hall occupant type is reserved for the initial layout.");
            Assert.That(onHallCell, Is.False, "The town hall cannot be re-occupied.");
        }

        [Test]
        public void TryOccupy_NoneOccupantIsRejected()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            Assert.That(grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.None), Is.False, "An occupant type of None is not a placeable occupant.");
        }

        [Test]
        public void TryOccupy_OutOfBoundsIsRejected()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            bool left = grid.TryOccupy(new Vector2Int(-1, 6), CellOccupantType.Building);
            ExpectGridError();

            bool right = grid.TryOccupy(new Vector2Int(13, 6), CellOccupantType.Building);

            Assert.That(left, Is.False, "Cells outside the map reject occupation.");
            Assert.That(right, Is.False, "Cells outside the map reject occupation.");
        }

        [Test]
        public void TryOccupy_AlreadyOccupiedCellIsRejected()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            Assert.That(grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building), Is.True);
            ExpectGridError();

            bool secondBuilding = grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building);
            ExpectGridError();

            bool secondUnit = grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Unit);
            ExpectGridError();

            bool onWall = grid.TryOccupy(new Vector2Int(6, 4), CellOccupantType.Building);

            Assert.That(secondBuilding, Is.False, "An occupied cell rejects another occupant.");
            Assert.That(secondUnit, Is.False, "An occupied cell rejects another occupant.");
            Assert.That(onWall, Is.False, "The inner wall occupies its cell and rejects a building.");
        }

        [Test]
        public void TryOccupy_WallTypesAllowedOnAnyUnoccupiedCell()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            bool innerWallOnStrip = grid.TryOccupy(new Vector2Int(1, 6), CellOccupantType.InnerWall);
            bool outerWallOnBorder = grid.TryOccupy(new Vector2Int(0, 6), CellOccupantType.OuterWall);
            bool obstacleOnStrip = grid.TryOccupy(new Vector2Int(1, 1), CellOccupantType.Obstacle);

            Assert.That(innerWallOnStrip, Is.True, "Walls may be pushed onto the exterior strip to make room.");
            Assert.That(outerWallOnBorder, Is.True, "Walls may be pushed onto the enemy spawn border.");
            Assert.That(TryGetCell(grid, new Vector2Int(0, 6), out GridCell borderCell), Is.True);
            Assert.That(borderCell.Occupant, Is.EqualTo(CellOccupantType.OuterWall), "The wall occupies its new cell.");
            Assert.That(borderCell.Flags, Is.EqualTo(CellFlags.EnemySpawnable), "Occupation never mutates zone flags.");
        }

        [Test]
        public void TryRelease_TownHallIsProtected()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            bool released = grid.TryRelease(new Vector2Int(6, 6));

            Assert.That(released, Is.False, "The town hall cannot be destroyed through the grid API.");
            Assert.That(TryGetCell(grid, new Vector2Int(6, 6), out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.TownHall), "The town hall keeps its cell.");
        }

        [Test]
        public void TryRelease_ObstacleIsProtected()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            Assert.That(grid.TryPlaceObstacle(new Vector2Int(1, 6)), Is.True);
            ExpectGridError();

            bool released = grid.TryRelease(new Vector2Int(1, 6));

            Assert.That(released, Is.False, "Obstacles are indestructible through the grid API.");
            Assert.That(TryGetCell(grid, new Vector2Int(1, 6), out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.Obstacle), "The obstacle keeps its cell.");
        }

        [Test]
        public void TryRelease_EmptyCellFails()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            Assert.That(grid.TryRelease(new Vector2Int(5, 5)), Is.False, "Releasing an empty cell is a caller error.");
        }

        [Test]
        public void TryRelease_OutOfBoundsFails()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            ExpectGridError();

            Assert.That(grid.TryRelease(new Vector2Int(-1, 0)), Is.False, "Cells outside the map cannot be released.");
        }

        [Test]
        public void TryRelease_FreesOccupiedCell()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            Assert.That(grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building), Is.True);

            bool released = grid.TryRelease(new Vector2Int(5, 5));

            Assert.That(released, Is.True, "A building releases its cell.");
            Assert.That(TryGetCell(grid, new Vector2Int(5, 5), out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.None), "The freed cell is empty again.");
            Assert.That(cell.CanBuild, Is.True, "The freed buildable cell accepts buildings again.");
        }

        // ---------- Dynamic flags ----------

        [Test]
        public void TrySetFlags_ReplacesFlags()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            bool set = grid.TrySetFlags(new Vector2Int(1, 6), CellFlags.Buildable);

            Assert.That(set, Is.True, "Flag replacement is a supported editing operation.");
            Assert.That(TryGetCell(grid, new Vector2Int(1, 6), out GridCell cell), Is.True);
            Assert.That(cell.Flags, Is.EqualTo(CellFlags.Buildable), "The flags are replaced, not merged.");
            Assert.That(grid.CanBuildAt(new Vector2Int(1, 6)), Is.True, "The edited strip cell is now buildable.");
        }

        [Test]
        public void TrySetFlags_SameValueIsNoOp()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            int changedCount = 0;
            grid.CellChanged += _ => changedCount++;

            bool set = grid.TrySetFlags(new Vector2Int(0, 6), CellFlags.EnemySpawnable);

            Assert.That(set, Is.False, "Writing identical flags changes nothing.");
            Assert.That(changedCount, Is.EqualTo(0), "A no-op flag edit raises no cell-changed event.");
        }

        [Test]
        public void TryAddFlags_AddsBits()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            bool added = grid.TryAddFlags(new Vector2Int(6, 3), CellFlags.Buildable);

            Assert.That(added, Is.True, "Flag addition is a supported editing operation.");
            Assert.That(TryGetCell(grid, new Vector2Int(6, 3), out GridCell cell), Is.True);
            Assert.That(
                cell.Flags,
                Is.EqualTo(CellFlags.UnitPlaceable | CellFlags.Buildable),
                "The added flag is merged into the existing flags.");
            Assert.That(grid.TryOccupy(new Vector2Int(6, 3), CellOccupantType.Building), Is.True, "The corridor cell now accepts a building.");
        }

        [Test]
        public void TryRemoveFlags_RemovesBits()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            bool removed = grid.TryRemoveFlags(new Vector2Int(5, 5), CellFlags.Buildable);

            Assert.That(removed, Is.True, "Flag removal is a supported editing operation.");
            Assert.That(TryGetCell(grid, new Vector2Int(5, 5), out GridCell value), Is.True);
            Assert.That(value.Flags, Is.EqualTo(CellFlags.UnitPlaceable), "Only the removed bit disappears.");
            Assert.That(grid.CanBuildAt(new Vector2Int(5, 5)), Is.False, "A cell without the buildable flag rejects buildings.");
        }

        // ---------- Enemy spawn cells ----------

        [Test]
        public void EnemySpawnCells_MatchSpawnBorder()
        {
            Assert.That(CreateGrid(CreateMinimalConfig()).EnemySpawnCells.Count, Is.EqualTo(48), "The 1-wide border of the 13x13 map has 48 cells.");
            Assert.That(CreateGrid(CreateDefaultConfig()).EnemySpawnCells.Count, Is.EqualTo(1176), "The 3-wide border of the 101x101 map has 1176 cells.");
        }

        [Test]
        public void EnemySpawnCells_SyncOnFlagEdits()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            Vector2Int edited = new Vector2Int(1, 6);
            Assert.That(ContainsSpawnCell(grid, edited), Is.False, "Strip cells are not spawn cells initially.");

            Assert.That(grid.TryAddFlags(edited, CellFlags.EnemySpawnable), Is.True);
            Assert.That(ContainsSpawnCell(grid, edited), Is.True, "A newly spawnable cell enters the spawn list.");
            Assert.That(grid.TryRemoveFlags(edited, CellFlags.EnemySpawnable), Is.True);
            Assert.That(ContainsSpawnCell(grid, edited), Is.False, "A cell losing the spawn flag leaves the spawn list.");
        }

        [Test]
        public void EnemySpawnCells_SyncOnOccupyAndRelease()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            Vector2Int spawnCell = new Vector2Int(0, 6);
            Assert.That(ContainsSpawnCell(grid, spawnCell), Is.True, "The spawn list starts with all border cells.");

            Assert.That(grid.TryOccupy(spawnCell, CellOccupantType.OuterWall), Is.True);
            Assert.That(ContainsSpawnCell(grid, spawnCell), Is.False, "An occupied cell is no longer a valid spawn point.");
            Assert.That(grid.TryRelease(spawnCell), Is.True, "A wall releases its cell.");

            Assert.That(ContainsSpawnCell(grid, spawnCell), Is.True, "Releasing the wall restores the spawn point.");
            int occurrences = 0;
            foreach (Vector2Int cell in grid.EnemySpawnCells)
            {
                if (cell == spawnCell)
                {
                    occurrences++;
                }
            }
            Assert.That(occurrences, Is.EqualTo(1), "A cell appears at most once in the spawn list.");
        }

        [Test]
        public void EnemySpawnCells_SwapRemoveKeepsNoDuplicates()
        {
            GridSystem grid = CreateGrid(CreateDefaultConfig());
            List<Vector2Int> before = new List<Vector2Int>(grid.EnemySpawnCells);
            Vector2Int middleCell = before[before.Count / 2];
            List<Vector2Int> withoutMiddle = new List<Vector2Int>(before);
            withoutMiddle.Remove(middleCell);

            Assert.That(grid.TryOccupy(middleCell, CellOccupantType.OuterWall), Is.True);
            List<Vector2Int> afterRemoval = new List<Vector2Int>(grid.EnemySpawnCells);
            Assert.That(grid.EnemySpawnCells.Count, Is.EqualTo(withoutMiddle.Count), "The removed cell leaves the spawn list.");
            Assert.That(SameCellSet(afterRemoval, withoutMiddle), Is.True, "Removing a middle entry leaves the other entries untouched.");

            Assert.That(grid.TryRelease(middleCell), Is.True, "A wall releases its cell.");
            List<Vector2Int> afterRestore = new List<Vector2Int>(grid.EnemySpawnCells);
            Assert.That(SameCellSet(afterRestore, before), Is.True, "Re-adding a released cell restores the original set without duplicates.");
            Assert.That(grid.EnemySpawnCells.Count, Is.EqualTo(before.Count), "The spawn list never grows beyond the border size.");
        }

        // ---------- CellChanged & disposal ----------

        [Test]
        public void CellChanged_FiresOncePerMutation()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            Vector2Int cell = new Vector2Int(5, 5);
            List<Vector2Int> changed = new List<Vector2Int>();
            grid.CellChanged += c => changed.Add(c);

            Assert.That(grid.TryOccupy(cell, CellOccupantType.Building), Is.True);
            Assert.That(grid.TryRelease(cell), Is.True);
            Assert.That(grid.TryAddFlags(cell, CellFlags.Buildable), Is.False, "The flags already contain the bit.");
            Assert.That(grid.TrySetFlags(cell, CellFlags.UnitPlaceable), Is.True);

            Assert.That(changed, Is.EqualTo(new List<Vector2Int> { cell, cell, cell }), "Each actual mutation fires the event once with the cell coordinate.");
        }

        [Test]
        public void CellChanged_UnsubscribeStopsCallback()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            int count = 0;
            Action<Vector2Int> listener = _ => count++;
            grid.CellChanged += listener;
            grid.CellChanged -= listener;

            grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building);

            Assert.That(count, Is.EqualTo(0), "An unsubscribed listener receives no events.");
        }

        [Test]
        public void MutationsAfterDisposeThrowObjectDisposedException()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());
            grid.Dispose();

            Assert.Throws<ObjectDisposedException>(() => grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building), "The disposed grid must not be mutated.");
            Assert.Throws<ObjectDisposedException>(() => grid.TryRelease(new Vector2Int(5, 5)), "The disposed grid must not be mutated.");
            Assert.Throws<ObjectDisposedException>(() => grid.TrySetFlags(new Vector2Int(5, 5), CellFlags.Buildable), "The disposed grid must not be mutated.");
            Assert.Throws<ObjectDisposedException>(() => grid.TryAddFlags(new Vector2Int(5, 5), CellFlags.Buildable), "The disposed grid must not be mutated.");
            Assert.Throws<ObjectDisposedException>(() => grid.TryRemoveFlags(new Vector2Int(5, 5), CellFlags.Buildable), "The disposed grid must not be mutated.");
            Assert.Throws<ObjectDisposedException>(() => grid.TryPlaceObstacle(new Vector2Int(5, 5)), "The disposed grid must not be mutated.");
        }

        [Test]
        public void DisposeIsIdempotent()
        {
            GridSystem grid = CreateGrid(CreateMinimalConfig());

            Assert.DoesNotThrow(grid.Dispose, "A second Dispose must be harmless.");
            Assert.DoesNotThrow(grid.Dispose, "A second Dispose must be harmless.");
        }

        // ---------- Helpers ----------

        private static bool SameCellSet(IReadOnlyList<Vector2Int> actual, IReadOnlyList<Vector2Int> expected)
        {
            if (actual == null || expected == null || actual.Count != expected.Count)
            {
                return false;
            }

            Dictionary<Vector2Int, int> counts = new Dictionary<Vector2Int, int>();
            foreach (Vector2Int cell in actual)
            {
                counts.TryGetValue(cell, out int count);
                counts[cell] = count + 1;
            }

            foreach (Vector2Int cell in expected)
            {
                if (!counts.TryGetValue(cell, out int count) || count == 0)
                {
                    return false;
                }

                counts[cell] = count - 1;
            }

            return true;
        }

        private static bool ContainsSpawnCell(GridSystem grid, Vector2Int cell)
        {
            for (int i = 0; i < grid.EnemySpawnCells.Count; i++)
            {
                if (grid.EnemySpawnCells[i] == cell)
                {
                    return true;
                }
            }

            return false;
        }

        private static void ExpectGridError()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
        }

        private static bool TryGetCell(GridSystem grid, Vector2Int cell, out GridCell value)
        {
            return grid.TryGetCell(cell, out value);
        }

        private static bool TryWorldToCell(GridSystem grid, Vector3 world, out Vector2Int cell)
        {
            return grid.TryWorldToCell(world, out cell);
        }

        private GridConfig CreateDefaultConfig()
        {
            return CreateConfig(101, 101, 1f, new Vector2Int(3, 3), new Vector2Int(25, 25), 1, 3);
        }

        private GridConfig CreateMinimalConfig(float cellSize = 1f)
        {
            return CreateConfig(SmallMapSize, SmallMapSize, cellSize, Vector2Int.one, new Vector2Int(3, 3), 1, 1);
        }

        private GridConfig CreateConfig(
            int width,
            int height,
            float cellSize,
            Vector2Int townHallSize,
            Vector2Int innerZoneSize,
            int unitCorridorWidth,
            int enemySpawnBorderWidth)
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = width;
            serialized.FindProperty("_height").intValue = height;
            serialized.FindProperty("_cellSize").floatValue = cellSize;
            serialized.FindProperty("_townHallSize").vector2IntValue = townHallSize;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = innerZoneSize;
            serialized.FindProperty("_unitCorridorWidth").intValue = unitCorridorWidth;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = enemySpawnBorderWidth;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return config;
        }

        private GridSystem CreateGrid(GridConfig config)
        {
            GridSystem grid = new GridSystem(config);
            _disposables.Add(grid);
            return grid;
        }
    }
}
