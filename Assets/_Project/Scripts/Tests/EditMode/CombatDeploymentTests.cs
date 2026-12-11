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
            Assert.That(detour, Has.Count.EqualTo(8), "The search goes around through the next exterior column.");
            foreach (Vector3 waypoint in detour)
            {
                Assert.That(grid.IsWalkable(pathfinding.WorldToCell(waypoint)), Is.True);
            }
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
