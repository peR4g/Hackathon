using System;
using System.Collections.Generic;
using Hackathon.Grid;
using Hackathon.Walls;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class WallRingGeometryTests
    {
        private const float VectorTolerance = 0.0001f;

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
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
        public void Resolve_AllFourCorners_ReturnsCornerWithOutwardYaw()
        {
            RectInt ringRect = new RectInt(2, 3, 5, 5);

            var corners = new[]
            {
                (Cell: new Vector2Int(ringRect.xMax - 1, ringRect.yMax - 1), Yaw: 0f, AxisA: Vector3.forward, AxisB: Vector3.right),
                (Cell: new Vector2Int(ringRect.xMax - 1, ringRect.yMin), Yaw: 90f, AxisA: Vector3.right, AxisB: Vector3.back),
                (Cell: new Vector2Int(ringRect.xMin, ringRect.yMin), Yaw: 180f, AxisA: Vector3.back, AxisB: Vector3.left),
                (Cell: new Vector2Int(ringRect.xMin, ringRect.yMax - 1), Yaw: 270f, AxisA: Vector3.left, AxisB: Vector3.forward),
            };

            foreach (var corner in corners)
            {
                var placement = WallRingGeometry.Resolve(ringRect, corner.Cell);

                Assert.That(placement.IsCorner, Is.True, $"Expected corner at {corner.Cell}.");
                Assert.That(placement.YawDegrees, Is.EqualTo(corner.Yaw), $"Unexpected yaw at {corner.Cell}.");

                Quaternion rotation = Quaternion.Euler(0f, placement.YawDegrees, 0f);
                Vector3 rotatedForward = rotation * Vector3.forward;
                Vector3 rotatedRight = rotation * Vector3.right;

                bool matchesDirect = AreVectorsEqual(rotatedForward, corner.AxisA) && AreVectorsEqual(rotatedRight, corner.AxisB);
                bool matchesSwapped = AreVectorsEqual(rotatedForward, corner.AxisB) && AreVectorsEqual(rotatedRight, corner.AxisA);
                Assert.That(matchesDirect || matchesSwapped, Is.True,
                    $"Corner {corner.Cell} axes ({rotatedForward}, {rotatedRight}) did not match ({corner.AxisA}, {corner.AxisB}).");
            }
        }

        [Test]
        public void Resolve_AllFourEdges_ReturnsStraightWithOutwardYaw()
        {
            RectInt ringRect = new RectInt(2, 3, 5, 5);

            var edges = new[]
            {
                (Cell: new Vector2Int(3, ringRect.yMax - 1), Yaw: 0f, Outward: Vector3.forward),
                (Cell: new Vector2Int(4, ringRect.yMax - 1), Yaw: 0f, Outward: Vector3.forward),
                (Cell: new Vector2Int(5, ringRect.yMax - 1), Yaw: 0f, Outward: Vector3.forward),
                (Cell: new Vector2Int(ringRect.xMax - 1, 4), Yaw: 90f, Outward: Vector3.right),
                (Cell: new Vector2Int(ringRect.xMax - 1, 5), Yaw: 90f, Outward: Vector3.right),
                (Cell: new Vector2Int(ringRect.xMax - 1, 6), Yaw: 90f, Outward: Vector3.right),
                (Cell: new Vector2Int(3, ringRect.yMin), Yaw: 180f, Outward: Vector3.back),
                (Cell: new Vector2Int(4, ringRect.yMin), Yaw: 180f, Outward: Vector3.back),
                (Cell: new Vector2Int(5, ringRect.yMin), Yaw: 180f, Outward: Vector3.back),
                (Cell: new Vector2Int(ringRect.xMin, 4), Yaw: 270f, Outward: Vector3.left),
                (Cell: new Vector2Int(ringRect.xMin, 5), Yaw: 270f, Outward: Vector3.left),
                (Cell: new Vector2Int(ringRect.xMin, 6), Yaw: 270f, Outward: Vector3.left),
            };

            foreach (var edge in edges)
            {
                var placement = WallRingGeometry.Resolve(ringRect, edge.Cell);

                Assert.That(placement.IsCorner, Is.False, $"Expected straight segment at {edge.Cell}.");
                Assert.That(placement.YawDegrees, Is.EqualTo(edge.Yaw), $"Unexpected yaw at {edge.Cell}.");

                Quaternion rotation = Quaternion.Euler(0f, placement.YawDegrees, 0f);
                Vector3 rotatedForward = rotation * Vector3.forward;
                Vector3 rotatedRight = rotation * Vector3.right;

                AssertVectorEqual(rotatedForward, edge.Outward);
                Assert.That(Vector3.Dot(rotatedRight, edge.Outward), Is.EqualTo(0f).Within(VectorTolerance));
            }
        }

        [Test]
        public void Resolve_InvalidRingRect_ThrowsArgumentException()
        {
            RectInt[] invalidRects =
            {
                new RectInt(0, 0, 1, 1),
                new RectInt(0, 0, 2, 2),
                new RectInt(0, 0, 2, 5),
                new RectInt(0, 0, 5, 2),
                new RectInt(0, 0, 0, 0),
            };

            foreach (RectInt invalidRect in invalidRects)
            {
                ArgumentException exception = Assert.Throws<ArgumentException>(
                    () => WallRingGeometry.Resolve(invalidRect, new Vector2Int(invalidRect.xMin, invalidRect.yMin)));

                Assert.That(exception.ParamName, Is.EqualTo("ringRect"));
            }
        }

        [Test]
        public void Resolve_InteriorOrExteriorCell_ThrowsArgumentOutOfRangeException()
        {
            RectInt ringRect = new RectInt(10, 20, 5, 5);

            Vector2Int[] nonPerimeterCells =
            {
                new Vector2Int(12, 22),
                new Vector2Int(11, 21),
                new Vector2Int(13, 23),
                new Vector2Int(12, 25),
                new Vector2Int(12, 19),
                new Vector2Int(15, 22),
                new Vector2Int(9, 22),
                new Vector2Int(15, 25),
                new Vector2Int(15, 19),
                new Vector2Int(9, 19),
                new Vector2Int(9, 25),
            };

            foreach (Vector2Int cell in nonPerimeterCells)
            {
                ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
                    () => WallRingGeometry.Resolve(ringRect, cell));

                Assert.That(exception.ParamName, Is.EqualTo("cell"));
            }
        }

        [Test]
        public void Resolve_DefaultGridRings_MatchesExpectedCornerAndStraightCounts()
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);

            Hackathon.Grid.GridLayout layout = Hackathon.Grid.GridLayout.FromConfig(config);

            (int totalInner, int innerCorners, int innerStraights) = CountPerimeterPlacements(layout.InnerWallRect);
            (int totalOuter, int outerCorners, int outerStraights) = CountPerimeterPlacements(layout.OuterWallRect);

            Assert.That(totalInner, Is.EqualTo(104));
            Assert.That(innerCorners, Is.EqualTo(4));
            Assert.That(innerStraights, Is.EqualTo(100));

            Assert.That(totalOuter, Is.EqualTo(120));
            Assert.That(outerCorners, Is.EqualTo(4));
            Assert.That(outerStraights, Is.EqualTo(116));
        }

        [Test]
        public void Resolve_NonSquareRing_CornersAndEdges()
        {
            RectInt ringRect = new RectInt(3, 4, 5, 3);

            int totalCount = 0;
            int cornerCount = 0;
            int northCount = 0;
            int southCount = 0;
            int eastCount = 0;
            int westCount = 0;

            for (int x = ringRect.xMin; x < ringRect.xMax; x++)
            {
                for (int y = ringRect.yMin; y < ringRect.yMax; y++)
                {
                    bool isLeft = x == ringRect.xMin;
                    bool isRight = x == ringRect.xMax - 1;
                    bool isBottom = y == ringRect.yMin;
                    bool isTop = y == ringRect.yMax - 1;

                    if (!isLeft && !isRight && !isBottom && !isTop)
                    {
                        continue;
                    }

                    Vector2Int cell = new Vector2Int(x, y);
                    var placement = WallRingGeometry.Resolve(ringRect, cell);
                    totalCount++;

                    if (isTop && isRight)
                    {
                        Assert.That(placement.IsCorner, Is.True);
                        Assert.That(placement.YawDegrees, Is.EqualTo(0f));
                        cornerCount++;
                    }
                    else if (isBottom && isRight)
                    {
                        Assert.That(placement.IsCorner, Is.True);
                        Assert.That(placement.YawDegrees, Is.EqualTo(90f));
                        cornerCount++;
                    }
                    else if (isBottom && isLeft)
                    {
                        Assert.That(placement.IsCorner, Is.True);
                        Assert.That(placement.YawDegrees, Is.EqualTo(180f));
                        cornerCount++;
                    }
                    else if (isTop && isLeft)
                    {
                        Assert.That(placement.IsCorner, Is.True);
                        Assert.That(placement.YawDegrees, Is.EqualTo(270f));
                        cornerCount++;
                    }
                    else if (isTop)
                    {
                        Assert.That(placement.IsCorner, Is.False);
                        Assert.That(placement.YawDegrees, Is.EqualTo(0f));
                        northCount++;
                    }
                    else if (isRight)
                    {
                        Assert.That(placement.IsCorner, Is.False);
                        Assert.That(placement.YawDegrees, Is.EqualTo(90f));
                        eastCount++;
                    }
                    else if (isBottom)
                    {
                        Assert.That(placement.IsCorner, Is.False);
                        Assert.That(placement.YawDegrees, Is.EqualTo(180f));
                        southCount++;
                    }
                    else
                    {
                        Assert.That(placement.IsCorner, Is.False);
                        Assert.That(placement.YawDegrees, Is.EqualTo(270f));
                        westCount++;
                    }
                }
            }

            Assert.That(totalCount, Is.EqualTo(12));
            Assert.That(cornerCount, Is.EqualTo(4));
            Assert.That(northCount, Is.EqualTo(3));
            Assert.That(southCount, Is.EqualTo(3));
            Assert.That(eastCount, Is.EqualTo(1));
            Assert.That(westCount, Is.EqualTo(1));
        }

        [Test]
        public void IsGateCell_AllFourSideMidpoints_MatchTheirFlag()
        {
            RectInt ringRect = new RectInt(2, 3, 5, 5);
            var midpoints = new[]
            {
                (Cell: new Vector2Int(4, 7), Flag: WallGateSides.North),
                (Cell: new Vector2Int(6, 5), Flag: WallGateSides.East),
                (Cell: new Vector2Int(4, 3), Flag: WallGateSides.South),
                (Cell: new Vector2Int(2, 5), Flag: WallGateSides.West),
            };
            WallGateSides[] singleFlags =
            {
                WallGateSides.North,
                WallGateSides.East,
                WallGateSides.South,
                WallGateSides.West,
            };

            foreach (var midpoint in midpoints)
            {
                Assert.That(WallRingGeometry.IsGateCell(ringRect, midpoint.Cell, WallGateSides.All), Is.True,
                    $"Midpoint {midpoint.Cell} must be a gate cell for All.");

                foreach (WallGateSides flag in singleFlags)
                {
                    bool expected = flag == midpoint.Flag;
                    Assert.That(WallRingGeometry.IsGateCell(ringRect, midpoint.Cell, flag), Is.EqualTo(expected),
                        $"Midpoint {midpoint.Cell} with flag {flag} expected {expected}.");
                }
            }
        }

        [Test]
        public void IsGateCell_CornersAndOtherStraightCells_ReturnFalse()
        {
            RectInt ringRect = new RectInt(2, 3, 5, 5);
            Vector2Int[] nonGatePerimeterCells =
            {
                new Vector2Int(2, 3),
                new Vector2Int(6, 3),
                new Vector2Int(6, 7),
                new Vector2Int(2, 7),
                new Vector2Int(3, 7),
                new Vector2Int(5, 7),
                new Vector2Int(6, 4),
                new Vector2Int(6, 6),
                new Vector2Int(3, 3),
                new Vector2Int(5, 3),
                new Vector2Int(2, 4),
                new Vector2Int(2, 6),
            };

            foreach (Vector2Int cell in nonGatePerimeterCells)
            {
                Assert.That(WallRingGeometry.IsGateCell(ringRect, cell, WallGateSides.All), Is.False,
                    $"Cell {cell} must not be a gate cell.");
            }
        }

        [Test]
        public void IsGateCell_DisabledSides_ReturnFalse()
        {
            RectInt ringRect = new RectInt(2, 3, 5, 5);
            Vector2Int north = new Vector2Int(4, 7);
            Vector2Int east = new Vector2Int(6, 5);
            Vector2Int south = new Vector2Int(4, 3);
            Vector2Int west = new Vector2Int(2, 5);

            Assert.That(WallRingGeometry.IsGateCell(ringRect, north, WallGateSides.None), Is.False);
            Assert.That(WallRingGeometry.IsGateCell(ringRect, east, WallGateSides.None), Is.False);
            Assert.That(WallRingGeometry.IsGateCell(ringRect, south, WallGateSides.None), Is.False);
            Assert.That(WallRingGeometry.IsGateCell(ringRect, west, WallGateSides.None), Is.False);

            WallGateSides northAndWest = WallGateSides.North | WallGateSides.West;
            Assert.That(WallRingGeometry.IsGateCell(ringRect, north, northAndWest), Is.True);
            Assert.That(WallRingGeometry.IsGateCell(ringRect, west, northAndWest), Is.True);
            Assert.That(WallRingGeometry.IsGateCell(ringRect, east, northAndWest), Is.False);
            Assert.That(WallRingGeometry.IsGateCell(ringRect, south, northAndWest), Is.False);
        }

        [Test]
        public void IsGateCell_InteriorExteriorAndSmallRings_ReturnFalseWithoutThrowing()
        {
            RectInt ringRect = new RectInt(10, 20, 5, 5);
            Vector2Int[] nonPerimeterCells =
            {
                new Vector2Int(12, 22),
                new Vector2Int(11, 21),
                new Vector2Int(13, 23),
                new Vector2Int(12, 25),
                new Vector2Int(12, 19),
                new Vector2Int(15, 22),
                new Vector2Int(9, 22),
                new Vector2Int(15, 25),
                new Vector2Int(15, 19),
                new Vector2Int(9, 19),
                new Vector2Int(9, 25),
            };

            foreach (Vector2Int cell in nonPerimeterCells)
            {
                Assert.That(WallRingGeometry.IsGateCell(ringRect, cell, WallGateSides.All), Is.False,
                    $"Non-perimeter cell {cell} must return false.");
            }

            RectInt[] smallRects =
            {
                new RectInt(0, 0, 1, 1),
                new RectInt(0, 0, 2, 2),
                new RectInt(0, 0, 2, 5),
                new RectInt(0, 0, 5, 2),
                new RectInt(0, 0, 0, 0),
            };

            foreach (RectInt smallRect in smallRects)
            {
                Assert.That(WallRingGeometry.IsGateCell(smallRect, new Vector2Int(smallRect.xMin, smallRect.yMin), WallGateSides.All), Is.False);

                for (int x = smallRect.xMin; x < smallRect.xMax; x++)
                {
                    for (int y = smallRect.yMin; y < smallRect.yMax; y++)
                    {
                        Assert.That(WallRingGeometry.IsGateCell(smallRect, new Vector2Int(x, y), WallGateSides.All), Is.False);
                    }
                }
            }
        }

        [Test]
        public void IsGateCell_DefaultGridRings_HaveExactlyFourGatesEach()
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);

            Hackathon.Grid.GridLayout layout = Hackathon.Grid.GridLayout.FromConfig(config);

            List<Vector2Int> innerGates = CollectGateCells(layout.InnerWallRect, WallGateSides.All);
            List<Vector2Int> outerGates = CollectGateCells(layout.OuterWallRect, WallGateSides.All);

            Assert.That(innerGates, Is.EquivalentTo(new[]
            {
                new Vector2Int(50, 63),
                new Vector2Int(63, 50),
                new Vector2Int(50, 37),
                new Vector2Int(37, 50),
            }));
            Assert.That(outerGates, Is.EquivalentTo(new[]
            {
                new Vector2Int(50, 65),
                new Vector2Int(65, 50),
                new Vector2Int(50, 35),
                new Vector2Int(35, 50),
            }));
        }

        [Test]
        public void IsGateCell_EvenAndNonSquareRings_UseUpperMiddleCell()
        {
            RectInt evenRing = new RectInt(0, 0, 4, 4);
            List<Vector2Int> evenGates = CollectGateCells(evenRing, WallGateSides.All);
            Assert.That(evenGates, Is.EquivalentTo(new[]
            {
                new Vector2Int(2, 3),
                new Vector2Int(3, 2),
                new Vector2Int(2, 0),
                new Vector2Int(0, 2),
            }));

            RectInt nonSquareRing = new RectInt(3, 4, 5, 3);
            List<Vector2Int> nonSquareGates = CollectGateCells(nonSquareRing, WallGateSides.All);
            Assert.That(nonSquareGates, Is.EquivalentTo(new[]
            {
                new Vector2Int(5, 6),
                new Vector2Int(7, 5),
                new Vector2Int(5, 4),
                new Vector2Int(3, 5),
            }));
        }

        private static List<Vector2Int> CollectGateCells(RectInt rect, WallGateSides sides)
        {
            var gates = new List<Vector2Int>();
            for (int x = rect.xMin; x < rect.xMax; x++)
            {
                for (int y = rect.yMin; y < rect.yMax; y++)
                {
                    Vector2Int cell = new Vector2Int(x, y);
                    if (WallRingGeometry.IsGateCell(rect, cell, sides))
                    {
                        gates.Add(cell);
                    }
                }
            }

            return gates;
        }

        private static (int Total, int Corners, int Straights) CountPerimeterPlacements(RectInt rect)
        {
            int total = 0;
            int corners = 0;
            int straights = 0;

            for (int x = rect.xMin; x < rect.xMax; x++)
            {
                for (int y = rect.yMin; y < rect.yMax; y++)
                {
                    if (x != rect.xMin && x != rect.xMax - 1 && y != rect.yMin && y != rect.yMax - 1)
                    {
                        continue;
                    }

                    var placement = WallRingGeometry.Resolve(rect, new Vector2Int(x, y));
                    total++;
                    if (placement.IsCorner)
                    {
                        corners++;
                    }
                    else
                    {
                        straights++;
                    }
                }
            }

            return (total, corners, straights);
        }

        private static bool AreVectorsEqual(Vector3 actual, Vector3 expected)
        {
            return Mathf.Abs(actual.x - expected.x) <= VectorTolerance
                && Mathf.Abs(actual.y - expected.y) <= VectorTolerance
                && Mathf.Abs(actual.z - expected.z) <= VectorTolerance;
        }

        private static void AssertVectorEqual(Vector3 actual, Vector3 expected)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(VectorTolerance));
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(VectorTolerance));
            Assert.That(actual.z, Is.EqualTo(expected.z).Within(VectorTolerance));
        }
    }
}
