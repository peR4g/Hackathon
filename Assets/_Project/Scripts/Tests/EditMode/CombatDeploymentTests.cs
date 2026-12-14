using System;
using System.Collections.Generic;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class CombatDeploymentTests
    {
        // карта 13x13: клетка (6,6) — мировой ноль; ратуша 1x1, внутренняя зона 3x3, стены, коридор 1, пояс спавна 1
        private static readonly Vector2Int TownHallCell = new Vector2Int(6, 6);
        private static readonly Vector2Int InnerZoneCell = new Vector2Int(5, 5);
        private static readonly Vector2Int AnotherInnerZoneCell = new Vector2Int(7, 7);
        private static readonly Vector2Int ThirdInnerZoneCell = new Vector2Int(6, 5);
        private static readonly Vector2Int InnerWallCell = new Vector2Int(4, 5);
        private static readonly Vector2Int OuterWallCell = new Vector2Int(2, 5);
        private static readonly Vector2Int CorridorCell = new Vector2Int(3, 5);
        private static readonly Vector2Int ExteriorCell = new Vector2Int(1, 5);
        private static readonly Vector2Int SpawnBorderCell = new Vector2Int(0, 5);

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

        // ---------- Запретные зоны: прямоугольник мира -> клетки ----------

        [Test]
        public void TryGetZoneCells_ReturnsCellsWhoseCentersLieInside()
        {
            GridSystem grid = CreateGrid();

            bool found = CombatDeployment.TryGetZoneCells(
                grid, new Vector3(0f, 0f, 0f), new Vector3(3f, 1f, 2f), out RectInt cells);

            Assert.That(found, Is.True);
            Assert.That(cells, Is.EqualTo(new RectInt(5, 5, 3, 2)),
                "X spans centers -1..1 (cells 5..7), Z spans centers -1..0 (cells 5..6).");
        }

        [Test]
        public void TryGetZoneCells_EdgeOnCellCenter_CountsStartEdgeOnly()
        {
            GridSystem grid = CreateGrid();

            // x от -1 до 2: центр -1 лежит на левой границе (входит), центр 2 — на правой (не входит)
            bool found = CombatDeployment.TryGetZoneCells(
                grid, new Vector3(0.5f, 0f, 0f), new Vector3(3f, 1f, 1f), out RectInt cells);

            Assert.That(found, Is.True);
            Assert.That(cells, Is.EqualTo(new RectInt(5, 6, 3, 1)));
        }

        [Test]
        public void TryGetZoneCells_PartlyOutsideMap_IsClippedToMap()
        {
            GridSystem grid = CreateGrid();

            bool found = CombatDeployment.TryGetZoneCells(
                grid, new Vector3(6.5f, 0f, 0f), new Vector3(2f, 1f, 1f), out RectInt cells);

            Assert.That(found, Is.True);
            Assert.That(cells, Is.EqualTo(new RectInt(12, 6, 1, 1)), "Only the cell inside the map stays.");
        }

        [Test]
        public void TryGetZoneCells_FullyOutsideMap_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();

            bool found = CombatDeployment.TryGetZoneCells(
                grid, new Vector3(20f, 0f, 0f), new Vector3(2f, 1f, 2f), out RectInt cells);

            Assert.That(found, Is.False);
            Assert.That(cells, Is.EqualTo(default(RectInt)));
        }

        [Test]
        public void TryGetZoneCells_NegativeScale_IsSameAsPositive()
        {
            GridSystem grid = CreateGrid();

            CombatDeployment.TryGetZoneCells(grid, Vector3.zero, new Vector3(2f, 1f, 2f), out RectInt positive);
            CombatDeployment.TryGetZoneCells(grid, Vector3.zero, new Vector3(-2f, 1f, -2f), out RectInt negative);

            Assert.That(negative, Is.EqualTo(positive));
        }

        [Test]
        public void TryGetZoneCells_NonFiniteInput_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();

            Assert.That(CombatDeployment.TryGetZoneCells(
                grid, new Vector3(float.NaN, 0f, 0f), Vector3.one, out _), Is.False, "NaN center is rejected.");
            Assert.That(CombatDeployment.TryGetZoneCells(
                grid, Vector3.zero, new Vector3(float.PositiveInfinity, 1f, 1f), out _), Is.False,
                "Infinite size is rejected instead of blocking the whole map.");
        }

        [Test]
        public void TryGetZoneCells_WorksWithNonUnitCellSize()
        {
            GridSystem grid = CreateGrid(cellSize: 2f); // центры клеток — чётные числа

            bool found = CombatDeployment.TryGetZoneCells(
                grid, Vector3.zero, new Vector3(4f, 1f, 2f), out RectInt cells);

            Assert.That(found, Is.True);
            Assert.That(cells, Is.EqualTo(new RectInt(5, 6, 2, 1)));
        }

        [Test]
        public void TryGetZoneCells_NullGrid_Throws()
        {
            Assert.Throws<ArgumentNullException>(
                () => CombatDeployment.TryGetZoneCells(null, Vector3.zero, Vector3.one, out _));
        }

        // ---------- Запретные зоны: препятствия в сетке ----------

        [Test]
        public void PlaceObstacles_FillsFreeCellsAndSkipsOccupied()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            int placed = deployment.PlaceObstacles(new RectInt(4, 5, 2, 1)); // клетка стены + клетка внутренней зоны

            Assert.That(placed, Is.EqualTo(1), "The wall cell is already occupied; only the inner zone cell gets an obstacle.");

            Assert.That(grid.TryGetCell(InnerZoneCell, out GridCell innerZone), Is.True);
            Assert.That(innerZone.Occupant, Is.EqualTo(CellOccupantType.Obstacle));

            Assert.That(grid.TryGetCell(InnerWallCell, out GridCell innerWall), Is.True);
            Assert.That(innerWall.Occupant, Is.EqualTo(CellOccupantType.InnerWall), "Existing statics keep their own occupant.");
        }

        [Test]
        public void PlaceObstacles_SameZoneTwice_SecondPassAddsNothing()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            deployment.PlaceObstacles(new RectInt(5, 5, 1, 1));
            int placedAgain = deployment.PlaceObstacles(new RectInt(5, 5, 1, 1));

            Assert.That(placedAgain, Is.Zero, "Overlapping forbidden zones do not double-report cells.");
        }

        [Test]
        public void PlaceObstacles_RemovesCellFromEnemySpawnList()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            Assert.That(HasCell(grid.EnemySpawnCells, SpawnBorderCell), Is.True);

            deployment.PlaceObstacles(new RectInt(SpawnBorderCell.x, SpawnBorderCell.y, 1, 1));

            Assert.That(HasCell(grid.EnemySpawnCells, SpawnBorderCell), Is.False,
                "An obstacle in the spawn belt leaves the enemy spawn list.");
        }

        [Test]
        public void Pathfinding_AvoidsObstaclesPlacedByDeployment()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            PathfindingGrid pathfinding = new PathfindingGrid(grid);
            Vector3 start = grid.CellToWorldCenter(new Vector2Int(1, 1));
            Vector3 end = grid.CellToWorldCenter(new Vector2Int(1, 7));

            List<Vector3> straight = pathfinding.FindPath(start, end);
            Assert.That(straight, Has.Count.EqualTo(6), "Along the exterior column the path is a straight line.");

            // стена поперёк маршрута: клетки (1,3) и (1,4)
            CombatDeployment.TryGetZoneCells(
                grid, new Vector3(-5f, 0f, -2.5f), new Vector3(1f, 1f, 2f), out RectInt wallCells);
            deployment.PlaceObstacles(wallCells);

            List<Vector3> detour = pathfinding.FindPath(start, end);
            Assert.That(detour, Is.Not.Null);
            Assert.That(detour, Has.Count.EqualTo(6), "The diagonal search goes around via the next exterior column.");
            foreach (Vector3 waypoint in detour)
            {
                Assert.That(grid.IsWalkable(pathfinding.WorldToCell(waypoint)), Is.True);
            }

            Assert.That(detour[0].x, Is.LessThan(start.x), "The detour leaves the walled column before the wall.");
            Assert.That(detour[detour.Count - 2].x, Is.LessThan(end.x), "And is still aside one step before it rejoins the target column.");
        }

        [Test]
        public void Pathfinding_OnGridSystem_WaitsForBreachedWallThenPassesThrough()
        {
            GridSystem grid = CreateGrid();
            PathfindingGrid pathfinding = new PathfindingGrid(grid);
            Vector3 start = grid.CellToWorldCenter(ExteriorCell);
            Vector3 end = grid.CellToWorldCenter(InnerZoneCell);

            Assert.That(pathfinding.FindPath(start, end), Is.Null, "Closed wall rings leave no way into the base.");

            grid.TryRelease(OuterWallCell);
            grid.TryRelease(InnerWallCell);

            List<Vector3> path = pathfinding.FindPath(start, end);
            Assert.That(path, Is.Not.Null, "Breached wall cells become walkable for the search immediately.");
            Assert.That(path, Has.Count.EqualTo(4));
            Assert.That(path[0], Is.EqualTo(grid.CellToWorldCenter(OuterWallCell)));
            Assert.That(path[2], Is.EqualTo(grid.CellToWorldCenter(InnerWallCell)));
        }

        // ---------- Ворота ----------

        [Test]
        public void TryPlaceGate_OccupiesItsCells()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryPlaceGate(new RectInt(5, 5, 2, 1), 200f, out Gate gate), Is.True);

            Assert.That(deployment.Gates, Is.EqualTo(new[] { gate }));
            Assert.That(gate.Health, Is.EqualTo(200f));
            Assert.That(grid.IsWalkable(InnerZoneCell), Is.False, "An intact gate blocks its cell.");
            Assert.That(grid.IsWalkable(new Vector2Int(6, 5)), Is.False, "A gate blocks every cell it covers.");
            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.False, "Nothing can be built on a gate.");
            Assert.That(grid.CanPlaceUnitAt(InnerZoneCell), Is.False, "No army can gather on a gate.");
            Assert.That(grid.TryGetCell(InnerZoneCell, out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.InnerWall), "A gate is held as part of the wall.");
        }

        [Test]
        public void TryPlaceGate_OverOccupiedCell_ReturnsFalseAndOccupiesNothing()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.PlaceObstacles(new RectInt(6, 5, 1, 1)); // стена во второй клетке будущих ворот

            Assert.That(deployment.TryPlaceGate(new RectInt(5, 5, 2, 1), 200f, out Gate gate), Is.False,
                "A gate may not overlap a wall, a building or another gate.");
            Assert.That(gate, Is.Null);
            Assert.That(deployment.Gates, Is.Empty);
            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.True, "The free half of the rejected gate stays free.");
        }

        [Test]
        public void TryPlaceGate_OutsideMap_ReturnsFalse()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryPlaceGate(new RectInt(-1, 5, 2, 1), 200f, out _), Is.False);
        }

        [Test]
        public void TryPlaceGate_InvalidHealth_ThrowsAndOccupiesNothing()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.Throws<ArgumentOutOfRangeException>(() => deployment.TryPlaceGate(new RectInt(5, 5, 1, 1), float.NaN, out _));
            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.True);
        }

        [Test]
        public void BreachedGate_ReleasesItsCells()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryPlaceGate(new RectInt(5, 5, 2, 1), 50f, out Gate gate);

            Assert.That(gate.TakeDamage(50f), Is.True);

            Assert.That(gate.IsBreached, Is.True);
            Assert.That(grid.IsWalkable(InnerZoneCell), Is.True, "A breached gate lets every army through.");
            Assert.That(grid.IsWalkable(new Vector2Int(6, 5)), Is.True);
            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.True, "The cells of a breached gate are ordinary free cells.");
        }

        [Test]
        public void Dispose_ReleasesGatesThatAreStillIntact()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryPlaceGate(new RectInt(5, 5, 1, 1), 50f, out Gate breached);
            deployment.TryPlaceGate(new RectInt(7, 7, 1, 1), 50f, out _);
            breached.TakeDamage(50f);

            deployment.Dispose();
            _disposables.Remove(deployment);

            Assert.That(grid.IsWalkable(AnotherInnerZoneCell), Is.True, "An intact gate gives its cell back on dispose.");
            Assert.That(grid.IsWalkable(InnerZoneCell), Is.True);
        }

        // ---------- Точки на сетке ----------

        [Test]
        public void TryGetCellPosition_SnapsToCellCenterAndKeepsHeight()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            bool found = deployment.TryGetCellPosition(new Vector3(0.4f, 0.5f, -0.3f), out Vector2Int cell, out Vector3 position);

            Assert.That(found, Is.True);
            Assert.That(cell, Is.EqualTo(TownHallCell));
            Assert.That(position, Is.EqualTo(new Vector3(0f, 0.5f, 0f)));
        }

        [Test]
        public void TryGetCellPosition_OutsideMap_ReturnsFalse()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryGetCellPosition(new Vector3(7f, 0.5f, 0f), out _, out _), Is.False);
        }

        [Test]
        public void IsWalkable_FollowsTheGrid()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.IsWalkable(CorridorCell), Is.True);
            Assert.That(deployment.IsWalkable(InnerWallCell), Is.False, "Walls block spawn points.");

            deployment.PlaceObstacles(new RectInt(CorridorCell.x, CorridorCell.y, 1, 1));

            Assert.That(deployment.IsWalkable(CorridorCell), Is.False, "A forbidden zone blocks the cell it covers.");
        }

        // ---------- Точки сбора (станции) армий ----------

        private const int Army = 0;
        private const int AnotherArmy = 1;

        [Test]
        public void TryReserveStation_OccupiesCellForItsArmy()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell), Is.True);

            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.False, "A station cell cannot be built on.");
            Assert.That(grid.CanPlaceUnitAt(InnerZoneCell), Is.False, "The station cell already holds the army's unit occupant.");
            Assert.That(grid.IsWalkable(InnerZoneCell), Is.True, "Units keep the cell walkable so it never acts as a wall.");
        }

        [Test]
        public void TryReserveStation_InCorridor_Succeeds()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), CorridorCell), Is.True,
                "The unit corridor is a legal place for a gathering point.");
        }

        [Test]
        public void TryReserveStation_UnitsOfSameArmy_ShareOneCell()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell), Is.True);
            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell), Is.True,
                "The second unit of the army joins the cell already reserved for it.");
            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell), Is.True);

            Assert.That(grid.IsWalkable(InnerZoneCell), Is.True, "A full army still does not act as a wall.");
        }

        [Test]
        public void TryReserveStation_AnotherArmyOnSameCell_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell);

            Assert.That(deployment.TryReserveStation(AnotherArmy, CreateUnit(), InnerZoneCell), Is.False,
                "Two armies cannot gather on one cell.");
        }

        [Test]
        public void TryReserveStation_SameArmyOnOtherCell_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell);

            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), AnotherInnerZoneCell), Is.False,
                "An army stands on one cell: its units cannot pick a different one.");
            Assert.That(grid.CanPlaceUnitAt(AnotherInnerZoneCell), Is.True, "The rejected cell stays free.");
        }

        [Test]
        public void TryReserveStation_WhereGridForbidsUnits_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            CombatUnit unit = CreateUnit();

            Assert.That(deployment.TryReserveStation(Army, unit, ExteriorCell), Is.False, "Outside the base units cannot be placed.");
            Assert.That(deployment.TryReserveStation(Army, unit, TownHallCell), Is.False, "The town hall cell is occupied.");
            Assert.That(deployment.TryReserveStation(Army, unit, InnerWallCell), Is.False, "A wall cell is occupied.");
        }

        [Test]
        public void TryReserveStation_SecondStationForSameUnit_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            CombatUnit unit = CreateUnit();
            deployment.TryReserveStation(Army, unit, InnerZoneCell);

            Assert.That(deployment.TryReserveStation(Army, unit, AnotherInnerZoneCell), Is.False);
            Assert.That(deployment.TryReserveStation(AnotherArmy, unit, AnotherInnerZoneCell), Is.False);
            Assert.That(grid.CanPlaceUnitAt(AnotherInnerZoneCell), Is.True, "The rejected second cell stays free.");
        }

        [Test]
        public void TryReserveStation_NullUnit_Throws()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.Throws<ArgumentNullException>(() => deployment.TryReserveStation(Army, null, InnerZoneCell));
        }

        [Test]
        public void TryReserveStation_NegativeArmyIndex_Throws()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.Throws<ArgumentOutOfRangeException>(() => deployment.TryReserveStation(-1, CreateUnit(), InnerZoneCell));
        }

        // ---------- Клетка под лучом (клик по сетке) ----------

        [Test]
        public void TryGetCellUnderRay_RayStraightDown_ReturnsTheCellItHits()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryGetCellUnderRay(new Ray(new Vector3(1.2f, 10f, -0.3f), Vector3.down), out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(new Vector2Int(7, 6)));
        }

        [Test]
        public void TryGetCellUnderRay_ObliqueRay_ReturnsWhereItCrossesTheFloor()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryGetCellUnderRay(new Ray(new Vector3(0f, 5f, 0f), new Vector3(1f, -1f, 0f)), out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(new Vector2Int(11, 6)), "The ray reaches the floor five cells east of the origin.");
        }

        [Test]
        public void TryGetCellUnderRay_PointingAwayFromTheFloor_IsRejected()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryGetCellUnderRay(new Ray(new Vector3(0f, 1f, 0f), Vector3.up), out Vector2Int cell), Is.False);
            Assert.That(cell, Is.EqualTo(default(Vector2Int)));
        }

        [Test]
        public void TryGetCellUnderRay_CrossingTheFloorOutsideTheMap_IsRejected()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryGetCellUnderRay(new Ray(new Vector3(30f, 10f, 0f), Vector3.down), out Vector2Int cell), Is.False);
            Assert.That(cell, Is.EqualTo(default(Vector2Int)));
        }

        // ---------- Станция армии без номера из сцены (найм в бою) ----------

        [Test]
        public void TryReserveNewStation_TwoArmiesGetDifferentIndices()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryReserveNewStation(out int first, CreateUnit(), InnerZoneCell), Is.True);
            Assert.That(deployment.TryReserveNewStation(out int second, CreateUnit(), AnotherInnerZoneCell), Is.True);

            Assert.That(first, Is.Not.EqualTo(second));
            Assert.That(deployment.HasStationAt(InnerZoneCell), Is.True);
            Assert.That(deployment.HasStationAt(AnotherInnerZoneCell), Is.True);
            Assert.That(deployment.HasStationAt(ThirdInnerZoneCell), Is.False);
        }

        [Test]
        public void TryReserveNewStation_FreshDeployment_StartsFromZero_AndUnitsJoinByThatIndex()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.TryReserveNewStation(out int index, CreateUnit(), InnerZoneCell), Is.True);

            Assert.That(index, Is.EqualTo(0));
            Assert.That(deployment.TryReserveStation(index, CreateUnit(), InnerZoneCell), Is.True, "The second unit joins the army by the index it got.");
        }

        [Test]
        public void TryReserveNewStation_DoesNotTakeIndexOfSceneArmies()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell);
            deployment.TryReserveStation(AnotherArmy, CreateUnit(), AnotherInnerZoneCell);

            Assert.That(deployment.TryReserveNewStation(out int index, CreateUnit(), ThirdInnerZoneCell), Is.True);

            Assert.That(index, Is.EqualTo(2), "Indices of the armies placed by the scene stay theirs.");
        }

        [Test]
        public void TryReserveNewStation_ReusesIndexOfArmyThatDiedOut()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            CombatUnit firstUnit = CreateUnit();
            Assert.That(deployment.TryReserveNewStation(out int first, firstUnit, InnerZoneCell), Is.True);
            Assert.That(deployment.TryReserveNewStation(out _, CreateUnit(), AnotherInnerZoneCell), Is.True);

            deployment.ReleaseStation(firstUnit);

            Assert.That(grid.CanPlaceUnitAt(InnerZoneCell), Is.True);
            Assert.That(deployment.TryReserveNewStation(out int reused, CreateUnit(), InnerZoneCell), Is.True);
            Assert.That(reused, Is.EqualTo(first), "The smallest free index goes to the next army.");
        }

        [Test]
        public void TryReserveNewStation_OnCellOfLivingArmy_IsRejected()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            Assert.That(deployment.TryReserveNewStation(out int living, CreateUnit(), InnerZoneCell), Is.True);

            Assert.That(deployment.TryReserveNewStation(out _, CreateUnit(), InnerZoneCell), Is.False, "Another army cannot share the station cell.");

            Assert.That(deployment.TryReserveStation(living, CreateUnit(), InnerZoneCell), Is.True, "The army itself still accepts its own units.");
        }

        [Test]
        public void TryReserveNewStation_OnWall_IsRejected_AndKeepsCellEmpty()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryReserveNewStation(out _, CreateUnit(), InnerWallCell), Is.False);

            Assert.That(grid.TryGetCell(InnerWallCell, out GridCell cell), Is.True);
            Assert.That(cell.Occupant, Is.EqualTo(CellOccupantType.InnerWall));
        }

        [Test]
        public void TryReserveNewStation_NullUnit_Throws()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.Throws<ArgumentNullException>(() => deployment.TryReserveNewStation(out _, null, InnerZoneCell));
        }

        [Test]
        public void ReleaseStation_FreesCellForBuildingAndNewArmy()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            CombatUnit unit = CreateUnit();
            deployment.TryReserveStation(Army, unit, InnerZoneCell);

            deployment.ReleaseStation(unit);

            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.True, "After the army is gone its station cell is free again.");
            Assert.That(deployment.TryReserveStation(AnotherArmy, CreateUnit(), InnerZoneCell), Is.True);
        }

        [Test]
        public void ReleaseStation_KeepsCellWhileArmyStillHasUnits()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            CombatUnit firstUnit = CreateUnit();
            CombatUnit secondUnit = CreateUnit();
            deployment.TryReserveStation(Army, firstUnit, InnerZoneCell);
            deployment.TryReserveStation(Army, secondUnit, InnerZoneCell);

            deployment.ReleaseStation(firstUnit);

            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.False, "One fallen unit does not free the cell of its army.");
            Assert.That(grid.IsWalkable(InnerZoneCell), Is.True);

            deployment.ReleaseStation(secondUnit);

            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.True, "The last unit of the army takes the reservation away.");
        }

        [Test]
        public void ReleaseStation_UnknownUnit_ChangesNothing()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell);

            deployment.ReleaseStation(CreateUnit());
            deployment.ReleaseStation(null);

            Assert.That(grid.CanPlaceUnitAt(InnerZoneCell), Is.False, "An unrelated release must not free someone else's station.");
        }

        [Test]
        public void Dispose_ReleasesAllStations()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell);
            deployment.TryReserveStation(AnotherArmy, CreateUnit(), AnotherInnerZoneCell);

            deployment.Dispose();
            _disposables.Remove(deployment);

            Assert.That(grid.CanBuildAt(InnerZoneCell), Is.True);
            Assert.That(grid.CanBuildAt(AnotherInnerZoneCell), Is.True);
        }

        [Test]
        public void Constructor_RejectsMissingGrid()
        {
            Assert.Throws<ArgumentNullException>(() => new CombatDeployment(null));
        }

        // ---------- Стены: на них можно поставить только лучников ----------

        private const int ArcherArmy = 2;

        [Test]
        public void IsWallCell_OnObstacle_IsTrue()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            Assert.That(grid.TryPlaceObstacle(InnerZoneCell), Is.True); // стена периметра базы — запретная зона

            Assert.That(deployment.IsWallCell(InnerZoneCell), Is.True);
        }

        [Test]
        public void IsWallCell_OnInnerRing_IsTrue()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.IsWallCell(InnerWallCell), Is.True);
        }

        // внешнее кольцо — барикада: лучники за ней стоят на земле и стреляют сквозь неё
        [Test]
        public void IsWallCell_OnOuterRing_IsFalse()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.IsWallCell(OuterWallCell), Is.False, "The outer ring is a barricade, not an archer post.");
            Assert.That(deployment.CanHostOnWall(OuterWallCell), Is.False);
        }

        [TestCase(5, 5)] // земля внутри базы
        [TestCase(3, 5)] // коридор
        [TestCase(6, 6)] // ратуша
        [TestCase(-1, 5)] // за краем карты
        public void IsWallCell_WhereThereIsNoWall_IsFalse(int x, int y)
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.IsWallCell(new Vector2Int(x, y)), Is.False);
        }

        [Test]
        public void IsWallCell_OnGate_IsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            Assert.That(deployment.TryPlaceGate(new RectInt(CorridorCell.x, CorridorCell.y, 1, 1), 100f, out _), Is.True,
                "Precondition: the gate stands on a free corridor cell.");
            grid.TryGetCell(CorridorCell, out GridCell gateCell);

            Assert.That(gateCell.Occupant, Is.EqualTo(CellOccupantType.InnerWall), "Precondition: in the grid a gate counts as wall.");
            Assert.That(deployment.IsWallCell(CorridorCell), Is.False, "Archers do not stand in a gateway.");
        }

        [Test]
        public void IsWallCell_WithoutAWalkableNeighbour_IsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            grid.TryPlaceObstacle(CorridorCell);  // запад
            grid.TryPlaceObstacle(InnerZoneCell); // восток; север и юг — клетки того же кольца стены

            Assert.That(deployment.IsWallCell(InnerWallCell), Is.False, "A wall cell that cannot be climbed onto is not offered.");
        }

        [Test]
        public void CanHostOnWall_FreeWallCell_IsTrue_UntilAnotherArmyTakesIt()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.CanHostOnWall(InnerWallCell), Is.True);
            Assert.That(deployment.CanHostOnWall(InnerZoneCell), Is.False, "Ground is not for wall units.");

            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), InnerWallCell, onWall: true), Is.True);

            Assert.That(deployment.CanHostOnWall(InnerWallCell), Is.False, "One wall cell hosts one army.");
        }

        [Test]
        public void TryReserveStation_OnWall_DoesNotOccupyTheCell_AndSquadUnitsJoin()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryReserveNewStation(out int index, CreateUnit(), InnerWallCell, onWall: true), Is.True);

            Assert.That(index, Is.Zero);
            Assert.That(deployment.HasStationAt(InnerWallCell), Is.True);
            grid.TryGetCell(InnerWallCell, out GridCell wallCell);
            Assert.That(wallCell.Occupant, Is.EqualTo(CellOccupantType.InnerWall), "The wall stays a wall: its cell is not taken as a unit station.");
            Assert.That(deployment.TryReserveStation(index, CreateUnit(), InnerWallCell, onWall: true), Is.True, "The second archer of the squad joins.");
        }

        [Test]
        public void TryReserveStation_OnWall_AnotherArmyOnTheSameCell_IsRejected()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            deployment.TryReserveStation(Army, CreateUnit(), InnerWallCell, onWall: true);

            Assert.That(deployment.TryReserveStation(ArcherArmy, CreateUnit(), InnerWallCell, onWall: true), Is.False);
            Assert.That(deployment.TryReserveNewStation(out _, CreateUnit(), InnerWallCell, onWall: true), Is.False);
        }

        [Test]
        public void TryReserveStation_OnWall_WhereThereIsNoWall_IsRejected_AndTakesNothing()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));

            Assert.That(deployment.TryReserveStation(Army, CreateUnit(), InnerZoneCell, onWall: true), Is.False);

            Assert.That(grid.CanPlaceUnitAt(InnerZoneCell), Is.True, "Nothing was occupied.");
            Assert.That(deployment.HasStationAt(InnerZoneCell), Is.False);
        }

        [Test]
        public void ReleaseStation_OnWall_LeavesTheWallStanding()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            CombatUnit archer = CreateUnit();
            deployment.TryReserveStation(Army, archer, InnerWallCell, onWall: true);

            deployment.ReleaseStation(archer);

            grid.TryGetCell(InnerWallCell, out GridCell wallCell);
            Assert.That(wallCell.Occupant, Is.EqualTo(CellOccupantType.InnerWall), "A fallen archer does not tear down the wall it stood on.");
            Assert.That(deployment.HasStationAt(InnerWallCell), Is.False);
            Assert.That(deployment.CanHostOnWall(InnerWallCell), Is.True, "The cell is free for the next squad.");
        }

        [Test]
        public void Dispose_KeepsWallCells()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.TryReserveStation(Army, CreateUnit(), InnerWallCell, onWall: true);

            deployment.Dispose();
            _disposables.Remove(deployment);

            grid.TryGetCell(InnerWallCell, out GridCell wallCell);
            Assert.That(wallCell.Occupant, Is.EqualTo(CellOccupantType.InnerWall));
        }

        // ---------- Габариты стен: клик по стене и верх стены ----------

        // куб стены над клеткой карты: от пола до высоты height
        private static Bounds WallCube(int x, int y, float height = 1f)
        {
            return new Bounds(new Vector3(x - 6f, height * 0.5f, y - 6f), new Vector3(1f, height, 1f));
        }

        [Test]
        public void TryGetCellUnderRay_ClickOnWallTop_SelectsTheWallCell_NotTheCellBehindIt()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            // луч сверху, с юга: пересекает верх стены в её клетке, а на пол ушёл бы в клетку за стеной
            Vector3 direction = new Vector3(0f, -1f, 1f).normalized;
            Ray ray = new Ray(new Vector3(-2f, 1f, -0.7f) - direction * 5f, direction);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int floorCell), Is.True);
            Assert.That(floorCell, Is.EqualTo(new Vector2Int(4, 6)), "Precondition: on the floor plane the ray lands behind the wall.");

            deployment.AddWallBounds(WallCube(4, 5));

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int wallCell), Is.True);
            Assert.That(wallCell, Is.EqualTo(InnerWallCell), "A click on the visible top of a wall picks the wall itself.");
        }

        [Test]
        public void TryGetCellUnderRay_ClickOnWallFace_SelectsTheWallCell()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            deployment.AddWallBounds(WallCube(4, 5));
            // пологий луч с юга упирается в южную грань стены — на границе её клетки и клетки перед ней
            Ray ray = new Ray(new Vector3(-2f, 2f, -8f), new Vector3(0f, -0.2f, 1f).normalized);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(InnerWallCell), "A click on the wall's front face picks the wall, not the ground behind it.");
        }

        [Test]
        public void TryGetCellUnderRay_WallOffTheRay_ChangesNothing()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            deployment.AddWallBounds(WallCube(4, 5));

            Assert.That(deployment.TryGetCellUnderRay(new Ray(new Vector3(1.2f, 10f, -0.3f), Vector3.down), out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(new Vector2Int(7, 6)));
        }

        // ---------- Клик по постройке: её куб стоит над полом ----------

        [Test]
        public void TryGetCellUnderRay_ClickOnBuildingRoof_SelectsTheBuildingCell_NotTheCellBehindIt()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            // луч сверху, с юга, как из камеры: над клеткой постройки он идёт ниже стены, а на пол ушёл бы за ней
            Vector3 direction = new Vector3(0f, -0.866f, 0.5f).normalized;
            Ray ray = new Ray(new Vector3(-1f, 0f, -0.1f) - direction * 5f, direction);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int floorCell), Is.True);
            Assert.That(floorCell, Is.EqualTo(new Vector2Int(5, 6)), "Precondition: on the floor the ray lands behind the building.");

            grid.TryOccupy(InnerZoneCell, CellOccupantType.Building);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int buildingCell), Is.True);
            Assert.That(buildingCell, Is.EqualTo(InnerZoneCell), "A click on the visible roof of a building picks the building.");
        }

        [Test]
        public void TryGetCellUnderRay_ColumnHeightScalesWithCellSize()
        {
            // пологий луч: на высоте 1 он уже выходит за клетку постройки, поэтому столб высотой 1 его не ловит
            Vector3 direction = new Vector3(0f, -0.5f, 0.866f).normalized;

            GridSystem oneCellGrid = CreateGrid();
            CombatDeployment oneCell = Track(new CombatDeployment(oneCellGrid));
            oneCellGrid.TryOccupy(InnerZoneCell, CellOccupantType.Building);
            Vector3 onePoint = oneCellGrid.CellToWorldCenter(InnerZoneCell) + Vector3.up * 1.5f;
            Ray oneRay = new Ray(onePoint - direction * 5f, direction);

            Assert.That(oneCell.TryGetCellUnderRay(oneRay, out Vector2Int oneCellHit), Is.True);
            Assert.That(oneCellHit, Is.Not.EqualTo(InnerZoneCell),
                "At cell size 1 the building column is one unit tall: a ray 1.5 units up misses it.");

            GridSystem twoCellGrid = CreateGrid(cellSize: 2f);
            CombatDeployment twoCell = Track(new CombatDeployment(twoCellGrid));
            twoCellGrid.TryOccupy(InnerZoneCell, CellOccupantType.Building);
            Vector3 twoPoint = twoCellGrid.CellToWorldCenter(InnerZoneCell) + Vector3.up * 1.5f;
            Ray twoRay = new Ray(twoPoint - direction * 5f, direction);

            Assert.That(twoCell.TryGetCellUnderRay(twoRay, out Vector2Int twoCellHit), Is.True);
            Assert.That(twoCellHit, Is.EqualTo(InnerZoneCell),
                "At cell size 2 the column doubles, so the same height still belongs to the building.");
        }

        [Test]
        public void TryGetCellUnderRay_ClickOnTownHallRoof_SelectsTheTownHallCell()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            Vector3 direction = new Vector3(0f, -0.866f, 0.5f).normalized;
            Ray ray = new Ray(new Vector3(0f, 0f, 0.9f) - direction * 5f, direction);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(TownHallCell), "The town hall is picked by its volume, like any building.");
        }

        [Test]
        public void TryGetCellUnderRay_ClickOnFloorBehindBuilding_StillSelectsTheFloor()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            grid.TryOccupy(InnerZoneCell, CellOccupantType.Building);
            Vector3 direction = new Vector3(0f, -0.866f, 0.5f).normalized;
            Ray ray = new Ray(new Vector3(-1f, 0f, 0.3f) - direction * 5f, direction);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(new Vector2Int(5, 6)), "Above the building's height the ray reaches the floor behind it: that cell is picked.");
        }

        [Test]
        public void TryGetCellUnderRay_ClickOnArmyPointCell_SelectsTheFloorCell()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            grid.TryOccupy(InnerZoneCell, CellOccupantType.Unit); // точка армии — не постройка, у неё нет куба
            Vector3 direction = new Vector3(0f, -0.866f, 0.5f).normalized;
            Ray ray = new Ray(new Vector3(-1f, 0f, -0.1f) - direction * 5f, direction);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(new Vector2Int(5, 6)));
        }

        [Test]
        public void TryGetCellUnderRay_BuildingInFrontOfWall_SelectsTheBuilding()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            deployment.AddWallBounds(WallCube(5, 6)); // стена сразу за клеткой постройки
            // пологий луч с юга входит в куб постройки через его южную грань и упирается в южную грань стены
            Vector3 direction = new Vector3(0f, -0.5f, 1f).normalized;
            Ray ray = new Ray(new Vector3(-1f, 0f, -0.2f) - direction * 8f, direction);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int wallCell), Is.True);
            Assert.That(wallCell, Is.EqualTo(new Vector2Int(5, 6)), "Precondition: without the building the ray hits the wall.");

            grid.TryOccupy(InnerZoneCell, CellOccupantType.Building);

            Assert.That(deployment.TryGetCellUnderRay(ray, out Vector2Int cell), Is.True);
            Assert.That(cell, Is.EqualTo(InnerZoneCell), "The ray reaches the building's cube before the wall behind it.");
        }

        [Test]
        public void GetWallTop_FollowsTheHighestWallOverTheCell()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.That(deployment.GetWallTop(InnerWallCell), Is.Zero, "No wall over the cell: floor level.");

            deployment.AddWallBounds(WallCube(4, 5, height: 0.5f));

            Assert.That(deployment.GetWallTop(InnerWallCell), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(deployment.GetWallTop(InnerZoneCell), Is.Zero, "A wall over another cell does not count.");

            deployment.AddWallBounds(WallCube(4, 5, height: 2f));

            Assert.That(deployment.GetWallTop(InnerWallCell), Is.EqualTo(2f).Within(0.001f), "Of overlapping walls the archer stands on the highest.");
        }

        // ---------- Клетка выхода из казармы ----------

        [Test]
        public void TryGetDeploymentCell_IsTheFreeNeighbourNearestToTheArmyPoint()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            Vector2Int[] barracks = { ThirdInnerZoneCell };
            Assert.That(grid.TryOccupy(ThirdInnerZoneCell, CellOccupantType.Building), Is.True);

            Assert.That(deployment.TryGetDeploymentCell(barracks, new Vector2Int(8, 5), out Vector2Int east), Is.True);
            Assert.That(east, Is.EqualTo(new Vector2Int(7, 5)), "North and south of the barracks stand the wall and the town hall; east is nearer.");

            Assert.That(deployment.TryGetDeploymentCell(barracks, new Vector2Int(4, 7), out Vector2Int west), Is.True);
            Assert.That(west, Is.EqualTo(InnerZoneCell), "For a target in the west the squad leaves on the west side.");
        }

        [Test]
        public void TryGetDeploymentCell_TwoCellBuilding_ChecksEverySide()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));
            Vector2Int[] barracks = { InnerZoneCell, new Vector2Int(5, 6) }; // казарма 1×2 к западу от ратуши
            Assert.That(deployment.PlaceObstacles(new RectInt(5, 5, 1, 2)), Is.EqualTo(2), "Precondition: both cells are taken.");

            Assert.That(deployment.TryGetDeploymentCell(barracks, new Vector2Int(6, 8), out Vector2Int cell), Is.True);

            Assert.That(cell, Is.EqualTo(new Vector2Int(5, 7)), "Only the north end of the building faces the target.");
        }

        [Test]
        public void TryGetDeploymentCell_BuildingSurrounded_ReturnsFalse()
        {
            GridSystem grid = CreateGrid();
            CombatDeployment deployment = Track(new CombatDeployment(grid));
            Vector2Int[] barracks = { ThirdInnerZoneCell };
            grid.TryOccupy(ThirdInnerZoneCell, CellOccupantType.Building);
            grid.TryOccupy(new Vector2Int(7, 5), CellOccupantType.Building);
            grid.TryOccupy(InnerZoneCell, CellOccupantType.Building);

            Assert.That(deployment.TryGetDeploymentCell(barracks, InnerZoneCell, out Vector2Int cell), Is.False);
            Assert.That(cell, Is.EqualTo(default(Vector2Int)));
        }

        [Test]
        public void TryGetDeploymentCell_WithoutCells_Throws()
        {
            CombatDeployment deployment = Track(new CombatDeployment(CreateGrid()));

            Assert.Throws<ArgumentNullException>(() => deployment.TryGetDeploymentCell(null, InnerZoneCell, out _));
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

        private static bool HasCell(IReadOnlyList<Vector2Int> cells, Vector2Int cell)
        {
            for (int i = 0; i < cells.Count; i++)
            {
                if (cells[i] == cell)
                {
                    return true;
                }
            }

            return false;
        }

        // союзник на маленькой фейковой сетке: для расстановки важна только его ссылка
        private CombatUnit CreateUnit()
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            GuardStationActionSO action = ScriptableObject.CreateInstance<GuardStationActionSO>();
            UnitDiedEvent diedEvent = ScriptableObject.CreateInstance<UnitDiedEvent>();
            _createdObjects.Add(config);
            _createdObjects.Add(action);
            _createdObjects.Add(diedEvent);

            CombatSystem system = new CombatSystem(diedEvent);
            return system.Spawn(
                config,
                UnitTeam.Ally,
                new Vector3(0.5f, 0f, 0.5f),
                new PathfindingGrid(new FakeWalkabilityGrid(3, 3)),
                action);
        }

        private T Track<T>(T disposable)
            where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }
    }
}
