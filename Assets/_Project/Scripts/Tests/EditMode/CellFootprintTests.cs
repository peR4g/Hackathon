using System;
using Hackathon.Combat;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class CellFootprintTests
    {
        // фейковая сетка: клетка (x, z) занимает [x, x+1] × [z, z+1]
        private readonly FakeWalkabilityGrid _grid = new FakeWalkabilityGrid(8, 8);

        [Test]
        public void FromCells_SpansTheOuterEdgesOfItsCells()
        {
            CellFootprint footprint = CellFootprint.FromCells(_grid, new RectInt(3, 4, 2, 1));

            Assert.That(footprint.Min, Is.EqualTo(new Vector3(3f, 0f, 4f)));
            Assert.That(footprint.Max, Is.EqualTo(new Vector3(5f, 0f, 5f)));
            Assert.That(footprint.Center, Is.EqualTo(new Vector3(4f, 0f, 4.5f)));
            Assert.That(footprint.Cells, Is.EqualTo(new RectInt(3, 4, 2, 1)));
        }

        // как BuildingBase строит клетки постройки: нечётный футпринт вокруг клетки-центра
        [Test]
        public void FromCells_AroundOrigin_CentresTheFootprint()
        {
            CellFootprint footprint = CellFootprint.FromCells(_grid, new Vector2Int(4, 4), new Vector2Int(3, 3));

            Assert.That(footprint.Cells, Is.EqualTo(new RectInt(3, 3, 3, 3)));
            Assert.That(footprint.Contains(new Vector2Int(3, 5)), Is.True);
            Assert.That(footprint.Contains(new Vector2Int(2, 5)), Is.False);
        }

        [Test]
        public void DistanceTo_IsZeroInside_AndTheGapOutside()
        {
            CellFootprint footprint = CellFootprint.FromCells(_grid, new RectInt(3, 4, 2, 1)); // x 3..5, z 4..5

            Assert.That(footprint.DistanceTo(new Vector3(4f, 0f, 4.5f)), Is.Zero, "Inside the footprint.");
            Assert.That(footprint.DistanceTo(new Vector3(0.5f, 0f, 4.5f)), Is.EqualTo(2.5f).Within(0.001f), "Straight to its near edge.");
            Assert.That(footprint.DistanceTo(new Vector3(0.5f, 0f, 0.5f)), Is.EqualTo(Mathf.Sqrt(2.5f * 2.5f + 3.5f * 3.5f)).Within(0.001f), "To its corner.");
            Assert.That(footprint.DistanceTo(new Vector3(4f, 7f, 4.5f)), Is.Zero, "Height is ignored: the fight is on the floor.");
        }

        [Test]
        public void NearestPointTo_ClampsToTheFootprint()
        {
            CellFootprint footprint = CellFootprint.FromCells(_grid, new RectInt(3, 4, 2, 1));

            Assert.That(footprint.NearestPointTo(new Vector3(0.5f, 0f, 4.5f)), Is.EqualTo(new Vector3(3f, 0f, 4.5f)), "The near edge.");
            Assert.That(footprint.NearestPointTo(new Vector3(6f, 0f, 7f)), Is.EqualTo(new Vector3(5f, 0f, 5f)), "The near corner.");
            Assert.That(footprint.NearestPointTo(new Vector3(3.5f, 0f, 4.2f)), Is.EqualTo(new Vector3(3.5f, 0f, 4.2f)), "Inside: the point itself.");
        }

        // «голая» точка владеет габаритами, но не клетками карты
        [Test]
        public void FromBounds_HoldsNoCells()
        {
            CellFootprint footprint = CellFootprint.FromBounds(new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f));

            Assert.That(footprint.Cells.width, Is.Zero);
            Assert.That(footprint.Contains(Vector2Int.zero), Is.False);
            Assert.That(footprint.DistanceTo(Vector3.zero), Is.Zero);
        }

        [Test]
        public void FromCells_WithEmptyRect_OutsideTheGrid_OrNullGrid_Throws()
        {
            Assert.Throws<ArgumentException>(() => CellFootprint.FromCells(_grid, new RectInt(3, 3, 0, 1)));
            Assert.Throws<ArgumentException>(() => CellFootprint.FromCells(_grid, new RectInt(7, 7, 2, 1)));
            Assert.Throws<ArgumentNullException>(() => CellFootprint.FromCells(null, new RectInt(1, 1, 1, 1)));
        }
    }
}
