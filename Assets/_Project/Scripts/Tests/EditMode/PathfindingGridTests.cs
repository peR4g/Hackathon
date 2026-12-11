using System;
using System.Collections.Generic;
using Hackathon.Combat;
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
        public void FindPath_OnEmptyGrid_ReturnsShortestPath()
        {
            PathfindingGrid grid = CreateGrid(5, out _);

            List<Vector3> path = grid.FindPath(new Vector3(0.5f, 0f, 0.5f), new Vector3(2.5f, 0f, 2.5f));

            Assert.That(path, Is.Not.Null);
            Assert.That(path, Has.Count.EqualTo(4),
                "The shortest 4-way path from (0,0) to (2,2) contains exactly the Manhattan distance in steps.");
            Assert.That(path[path.Count - 1], Is.EqualTo(new Vector3(2.5f, 0f, 2.5f)),
                "The path ends in the center of the destination cell.");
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
            int distanceToTarget = Mathf.Abs(lastCell.x - 2) + Mathf.Abs(lastCell.y - 2);
            Assert.That(distanceToTarget, Is.EqualTo(1), "The path ends on a cell adjacent to the occupied target.");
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
    }
}
