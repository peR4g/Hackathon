using System;
using System.Collections.Generic;
using Hackathon.Combat;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class PathfindingGridTests
    {
        [Test]
        public void Constructor_RejectsMissingGrid()
        {
            Assert.Throws<ArgumentNullException>(() => new PathfindingGrid(null));
        }

        [Test]
        public void FindPath_OnEmptyGrid_GoesDiagonally()
        {
            PathfindingGrid grid = CreateGrid(5, out _);

            List<Vector3> path = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 2.5f));

            Assert.That(path, Is.Not.Null);
            Assert.That(path, Has.Count.EqualTo(2), "A diagonal route needs one step per axis, not the Manhattan sum.");
            Assert.That(path[0], Is.EqualTo(new Vector3(1.5f, 0f, 1.5f)), "The first step is the diagonal neighbour.");
            Assert.That(path[path.Count - 1], Is.EqualTo(new Vector3(2.5f, 0f, 2.5f)),
                "The path ends in the center of the destination cell.");
        }

        [Test]
        public void FindPath_Diagonal_IsTakenOnlyWhenBothStraightNeighboursAreFree()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(1, 0), false); // угол перекрыт

            List<Vector3> path = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(1.5f, 0f, 1.5f));

            Assert.That(path, Is.Not.Null);
            Assert.That(path, Has.Count.EqualTo(2), "Around the blocked corner there are two straight steps.");
            Assert.That(path[0], Is.EqualTo(new Vector3(0.5f, 0f, 1.5f)),
                "The first step goes around the blocked corner instead of cutting it.");
        }

        [Test]
        public void FindPath_AroundWall_UsesOnlyWalkableCells()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            BlockColumn(cells, x: 2, zFrom: 0, zTo: 2); // стена: колонка x=2, ряды z=0..2

            List<Vector3> path = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f));

            Assert.That(path, Is.Not.Null);
            Assert.That(path, Has.Count.GreaterThan(4), "The detour around the wall is longer than the straight path.");
            foreach (Vector3 waypoint in path)
            {
                Assert.That(grid.IsWalkable(grid.WorldToCell(waypoint)), Is.True,
                    $"Waypoint {waypoint} must stay outside forbidden zones.");
            }
        }

        [Test]
        public void FindPath_WhenColumnFullyBlocked_ReturnsNull()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            BlockColumn(cells, x: 2, zFrom: 0, zTo: 4);

            List<Vector3> path = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 0.5f));

            Assert.That(path, Is.Null, "A fully blocked column leaves no path to the other side.");
        }

        [Test]
        public void FindPath_WhenStartEqualsEnd_ReturnsEmptyList()
        {
            PathfindingGrid grid = CreateGrid(5, out _);

            List<Vector3> path = grid.FindPath(new Vector3(1.5f, 0f, 1.5f), new Vector3(1.5f, 0f, 1.5f));

            Assert.That(path, Is.Not.Null);
            Assert.That(path, Is.Empty, "Being already at the destination is an empty path, not a missing one.");
        }

        [Test]
        public void FindPath_WhenGridChangesLater_ReflectsItWithoutRebuilding()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);

            List<Vector3> straight = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 0.5f));
            Assert.That(straight, Has.Count.EqualTo(2), "Without obstacles the path is a straight line.");

            cells.SetWalkable(new Vector2Int(1, 0), false); // на маршруте поставили стену

            List<Vector3> detour = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 0.5f));
            Assert.That(detour, Is.Not.Null);
            Assert.That(detour, Has.Count.EqualTo(4), "The search reads walkability live: the next path goes around the new wall.");
            foreach (Vector3 waypoint in detour)
            {
                Assert.That(grid.IsWalkable(grid.WorldToCell(waypoint)), Is.True);
            }
        }

        [Test]
        public void FindPathToAdjacent_WhenTargetCellForbidden_EndsOnNearestWalkableCell()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 2), false); // здание занимает клетку (2,2)

            List<Vector3> path = grid.FindPathToAdjacent(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 2.5f));

            Assert.That(path, Is.Not.Null);
            Vector2Int lastCell = grid.WorldToCell(path[path.Count - 1]);
            Assert.That(grid.IsWalkable(lastCell), Is.True, "The path ends on a walkable cell next to the building.");
            int distanceToTarget = Mathf.Max(Mathf.Abs(lastCell.x - 2), Mathf.Abs(lastCell.y - 2));
            Assert.That(distanceToTarget, Is.EqualTo(1), "The path ends on a cell adjacent to the occupied target (a diagonal one counts).");
        }

        [TestCase(0, 3, 1, 3, TestName = "FindPathToAdjacent_BuildingTarget_FromWest_EndsOnWestSide")]
        [TestCase(6, 3, 5, 3, TestName = "FindPathToAdjacent_BuildingTarget_FromEast_EndsOnEastSide")]
        [TestCase(3, 0, 3, 1, TestName = "FindPathToAdjacent_BuildingTarget_FromSouth_EndsOnSouthSide")]
        [TestCase(3, 6, 3, 5, TestName = "FindPathToAdjacent_BuildingTarget_FromNorth_EndsOnNorthSide")]
        public void FindPathToAdjacent_BuildingTarget_EndsOnTheUnitSide(int startX, int startZ, int endX, int endZ)
        {
            PathfindingGrid grid = CreateGrid(7, out FakeWalkabilityGrid cells);
            BlockSquare(cells, xFrom: 2, zFrom: 2, size: 3); // здание 3×3 в центре

            List<Vector3> path = grid.FindPathToAdjacent(CellCenter(startX, startZ), CellCenter(3, 3));

            Assert.That(path, Is.Not.Null);
            Assert.That(grid.WorldToCell(path[path.Count - 1]), Is.EqualTo(new Vector2Int(endX, endZ)),
                "The unit approaches the building from its own side instead of walking around to the far one.");
        }

        [Test]
        public void FindPathToAdjacent_NearestSideWalledOff_RoutesToAReachableCell()
        {
            PathfindingGrid grid = CreateGrid(7, out FakeWalkabilityGrid cells);
            BlockSquare(cells, xFrom: 2, zFrom: 2, size: 3);
            BlockColumn(cells, x: 1, zFrom: 2, zTo: 4); // стена вплотную к западной стороне здания

            List<Vector3> path = grid.FindPathToAdjacent(new Vector3(0.5f, 0f, 3.5f), new Vector3(3.5f, 0f, 3.5f));

            Assert.That(path, Is.Not.Null);
            Vector2Int lastCell = grid.WorldToCell(path[path.Count - 1]);
            Assert.That(grid.IsWalkable(lastCell), Is.True);
            Assert.That(lastCell, Is.EqualTo(new Vector2Int(3, 5)),
                "The walled-off west side is skipped: the unit goes around to a cell next to the building it can reach.");
        }

        [Test]
        public void FindPathToAdjacent_WhenNoCellNearTargetIsReachable_ReturnsNull()
        {
            PathfindingGrid grid = CreateGrid(7, out FakeWalkabilityGrid cells);
            BlockAroundCell(cells, 3, 3); // юнит замурован в клетке (3,3)
            cells.SetWalkable(new Vector2Int(6, 6), false); // цель — здание в дальнем углу

            List<Vector3> path = grid.FindPathToAdjacent(new Vector3(3.5f, 0f, 3.5f), new Vector3(6.5f, 0f, 6.5f));

            Assert.That(path, Is.Null, "The unit cannot leave its enclosure, so no cell next to the target is reachable.");
        }

        [Test]
        public void FindPathToAdjacent_StartOutsideGrid_ReturnsNull()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 2), false);

            Assert.That(grid.FindPathToAdjacent(new Vector3(-0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 2.5f)), Is.Null);
        }

        // ---------- Ворота ----------
        //
        // Сетка 9×9 со стеной-колонкой x = 4. Клетка ворот в самой сетке занята (не проходима),
        // как в игре; для поиска пути её открывает RegisterGate.

        private const int WallX = 4;
        private static readonly Vector2Int GateCell = new Vector2Int(WallX, 4);    // прямо по курсу
        private static readonly Vector2Int FarGateCell = new Vector2Int(WallX, 0); // в дальнем конце стены

        [Test]
        public void FindPath_Enemy_WithoutGateBehindSolidWall_ReturnsNull()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);

            Assert.That(grid.FindPath(CellCenter(0, 4), CellCenter(8, 4), UnitTeam.Enemy), Is.Null,
                "A solid wall without gates leaves the enemy no route.");
        }

        [Test]
        public void FindPath_Enemy_GoesThroughGateWhenItIsTheOnlyWay()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            Gate gate = PlaceGate(grid, cells, GateCell);

            List<Vector3> path = grid.FindPath(CellCenter(0, 4), CellCenter(8, 4), UnitTeam.Enemy);

            Assert.That(path, Is.Not.Null);
            Assert.That(path[3], Is.EqualTo(CellCenter(GateCell)), "The only way through the wall is the gate.");
            Assert.That(gate.IsBreached, Is.False, "Planning a route through a gate does not open it.");
        }

        [Test]
        public void FindPath_Ally_PassesIntactGateLikeFreeGround()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            PlaceGate(grid, cells, GateCell);

            List<Vector3> path = grid.FindPath(CellCenter(0, 4), CellCenter(8, 4), UnitTeam.Ally);

            Assert.That(path, Has.Count.EqualTo(8), "For allies an intact gate costs the same as any other cell.");
            Assert.That(path[3], Is.EqualTo(CellCenter(GateCell)));
        }

        [Test]
        public void FindPath_Enemy_PrefersBrokenGateOverIntactOne()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            PlaceGate(grid, cells, GateCell);
            Gate broken = PlaceGate(grid, cells, FarGateCell);
            broken.TakeDamage(broken.MaxHealth);

            List<Vector3> path = grid.FindPath(CellCenter(0, 4), CellCenter(8, 4), UnitTeam.Enemy);

            Assert.That(PassesThrough(grid, path, FarGateCell), Is.True, "The broken gate is cheaper than breaking another.");
            Assert.That(PassesThrough(grid, path, GateCell), Is.False);
        }

        [Test]
        public void FindPath_Enemy_TwoIntactGates_TheNearerOnRouteWins()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            PlaceGate(grid, cells, GateCell);
            PlaceGate(grid, cells, FarGateCell);

            List<Vector3> path = grid.FindPath(CellCenter(0, 4), CellCenter(8, 4), UnitTeam.Enemy);

            Assert.That(PassesThrough(grid, path, GateCell), Is.True, "With equal break costs the shorter route wins.");
            Assert.That(PassesThrough(grid, path, FarGateCell), Is.False);
        }

        // прямой путь через ворота — 8 шагов + цена ломки; обход по диагоналям через открытый проход — 4 + 4
        // диагональных шага (112 десятых). Ломка дешевле обхода, пока цена меньше ~3.2 клетки.
        [TestCase(3, true, TestName = "FindPath_Enemy_BreaksGate_WhenDetourIsLongerThanBreakCost")]
        [TestCase(12, false, TestName = "FindPath_Enemy_GoesAround_WhenDetourIsNotLongerThanBreakCost")]
        public void FindPath_Enemy_WeighsDetourAgainstBreaking(int intactGateCost, bool goesThroughGate)
        {
            var cells = new FakeWalkabilityGrid(9, 9);
            PathfindingGrid grid = new PathfindingGrid(cells, intactGateCost);
            BlockColumn(cells, WallX, 0, 8);
            PlaceGate(grid, cells, GateCell);
            cells.SetWalkable(FarGateCell, true); // открытый проход в конце стены

            List<Vector3> path = grid.FindPath(CellCenter(0, 4), CellCenter(8, 4), UnitTeam.Enemy);

            Assert.That(PassesThrough(grid, path, GateCell), Is.EqualTo(goesThroughGate));
            Assert.That(PassesThrough(grid, path, FarGateCell), Is.EqualTo(!goesThroughGate));
        }

        [Test]
        public void SegmentBlocked_AllyIntactGate_LetsThrough()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            PlaceGate(grid, cells, GateCell);

            Assert.That(grid.SegmentBlocked(CellCenter(3, 4), CellCenter(5, 4), UnitTeam.Ally), Is.False,
                "An intact gate does not stop allies.");
        }

        [Test]
        public void SegmentBlocked_EnemyIntactGate_BlocksAndReportsTheGate()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            Gate gate = PlaceGate(grid, cells, GateCell);

            Assert.That(grid.SegmentBlocked(CellCenter(3, 4), CellCenter(5, 4), UnitTeam.Enemy, out IGate blocking), Is.True,
                "An intact gate stops the enemy army.");
            Assert.That(blocking, Is.SameAs(gate));
        }

        [Test]
        public void SegmentBlocked_EnemyBreachedGate_LetsThrough()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            Gate gate = PlaceGate(grid, cells, GateCell);
            gate.TakeDamage(gate.MaxHealth);

            Assert.That(grid.SegmentBlocked(CellCenter(3, 4), CellCenter(5, 4), UnitTeam.Enemy), Is.False,
                "A breached gate is an open passage for everyone.");
        }

        [Test]
        public void FindIntactGateOnPath_ReturnsTheGateTheRouteLeadsThrough()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            Gate straight = PlaceGate(grid, cells, GateCell);
            PlaceGate(grid, cells, FarGateCell);
            Vector3 start = CellCenter(0, 4);

            List<Vector3> route = grid.FindPath(start, CellCenter(8, 4), UnitTeam.Enemy);
            Assert.That(grid.FindIntactGateOnPath(start, route), Is.SameAs(straight));

            straight.TakeDamage(straight.MaxHealth);
            route = grid.FindPath(start, CellCenter(8, 4), UnitTeam.Enemy);
            Assert.That(grid.FindIntactGateOnPath(start, route), Is.Null, "A breached gate on the route is not reported.");
        }

        [Test]
        public void FindIntactGateOnPath_StandingInsideIntactGate_ReturnsIt()
        {
            PathfindingGrid grid = CreateGrid(9, out FakeWalkabilityGrid cells);
            BlockColumn(cells, WallX, 0, 8);
            Gate gate = PlaceGate(grid, cells, GateCell);

            var ahead = new List<Vector3> { CellCenter(5, 4) };

            Assert.That(grid.FindIntactGateOnPath(CellCenter(GateCell), ahead), Is.SameAs(gate),
                "An enemy dragged into a gate must not slip through it.");
        }

        [Test]
        public void Constructor_RejectsNonPositiveGateCost()
        {
            var cells = new FakeWalkabilityGrid(3, 3);

            Assert.Throws<ArgumentOutOfRangeException>(() => new PathfindingGrid(cells, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new PathfindingGrid(cells, -5));
        }

        [Test]
        public void RegisterGate_NullGate_Throws()
        {
            PathfindingGrid grid = CreateGrid(5, out _);

            Assert.Throws<ArgumentNullException>(() => grid.RegisterGate(null));
        }

        [Test]
        public void FindIntactGateOnPath_NullPath_Throws()
        {
            PathfindingGrid grid = CreateGrid(5, out _);

            Assert.Throws<ArgumentNullException>(() => grid.FindIntactGateOnPath(Vector3.zero, null));
        }

        [Test]
        public void SegmentBlocked_ClearSegment_ReturnsFalse()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(2, 2), false);

            Assert.That(grid.SegmentBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(1.5f, 0f, 0.5f)), Is.False);
        }

        [Test]
        public void SegmentBlocked_CrossingWall_ReturnsTrue()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(1, 0), false); // стена в клетке (1,0)

            Assert.That(grid.SegmentBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(1.5f, 0f, 0.5f)), Is.True,
                "The segment ends inside a forbidden cell.");
            Assert.That(grid.SegmentBlocked(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 0.5f)), Is.True,
                "The segment passes through the forbidden cell.");
        }

        [Test]
        public void SegmentBlocked_AllowsEscapingCurrentForbiddenCell()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(1, 0), false); // клетка (1,0)

            // юнит стоит внутри стены и двигается наружу — своя клетка не считается препятствием
            Assert.That(grid.SegmentBlocked(new Vector3(1.5f, 0f, 0.5f), new Vector3(1.5f, 0f, 1.5f)), Is.False,
                "A unit inside a wall must be able to walk out of it.");
        }

        [Test]
        public void FindPath_WhenStartInsideWall_CanEscape()
        {
            PathfindingGrid grid = CreateGrid(5, out FakeWalkabilityGrid cells);
            cells.SetWalkable(new Vector2Int(1, 0), false); // клетка (1,0)

            List<Vector3> path = grid.FindPath(new Vector3(1.5f, 0f, 0.5f), new Vector3(4.5f, 0f, 4.5f));

            Assert.That(path, Is.Not.Null, "A unit inside a wall can still find a way out.");
            Assert.That(grid.IsWalkable(grid.WorldToCell(path[path.Count - 1])), Is.True);
        }

        [Test]
        public void WorldToCell_AfterCellToWorldCenter_RoundTrips()
        {
            PathfindingGrid grid = CreateGrid(5, out _);
            Vector2Int cell = new Vector2Int(3, 2);

            Assert.That(grid.WorldToCell(grid.CellToWorldCenter(cell)), Is.EqualTo(cell));
        }

        [Test]
        public void IsWalkable_OutsideGrid_ReturnsFalse()
        {
            PathfindingGrid grid = CreateGrid(5, out _);

            Assert.That(grid.IsWalkable(new Vector2Int(-1, 0)), Is.False);
            Assert.That(grid.IsWalkable(new Vector2Int(5, 0)), Is.False);
        }

        private static PathfindingGrid CreateGrid(int size, out FakeWalkabilityGrid cells)
        {
            cells = new FakeWalkabilityGrid(size, size);
            return new PathfindingGrid(cells);
        }

        private static void BlockColumn(FakeWalkabilityGrid cells, int x, int zFrom, int zTo)
        {
            for (int z = zFrom; z <= zTo; z++)
            {
                cells.SetWalkable(new Vector2Int(x, z), false);
            }
        }

        private static void BlockSquare(FakeWalkabilityGrid cells, int xFrom, int zFrom, int size)
        {
            for (int x = xFrom; x < xFrom + size; x++)
            {
                BlockColumn(cells, x, zFrom, zFrom + size - 1);
            }
        }

        // стена вокруг одной клетки: блокируются все 8 соседних
        private static void BlockAroundCell(FakeWalkabilityGrid cells, int x, int z)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx != 0 || dz != 0)
                    {
                        cells.SetWalkable(new Vector2Int(x + dx, z + dz), false);
                    }
                }
            }
        }

        private static Vector3 CellCenter(int x, int z)
        {
            return new Vector3(x + 0.5f, 0f, z + 0.5f);
        }

        private static Vector3 CellCenter(Vector2Int cell)
        {
            return CellCenter(cell.x, cell.y);
        }

        // Ворота в занятой клетке стены: для поиска пути их открывает RegisterGate.
        private static Gate PlaceGate(PathfindingGrid grid, FakeWalkabilityGrid cells, Vector2Int cell)
        {
            Gate gate = new Gate(cells, new RectInt(cell.x, cell.y, 1, 1), 100f);
            grid.RegisterGate(gate);
            return gate;
        }

        private static bool PassesThrough(PathfindingGrid grid, List<Vector3> path, Vector2Int cell)
        {
            foreach (Vector3 waypoint in path)
            {
                if (grid.WorldToCell(waypoint) == cell)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
