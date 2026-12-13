using System;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class ArmyFormationTests
    {
        [Test]
        public void GetPosition_AllLayouts_KeepUnitsInsideTheCell()
        {
            for (int unitCount = 1; unitCount <= ArmyFormation.MaxUnits; unitCount++)
            {
                for (int unitIndex = 0; unitIndex < unitCount; unitIndex++)
                {
                    Vector3 position = ArmyFormation.GetPosition(Vector3.zero, unitIndex, unitCount, 1f);

                    Assert.That(Mathf.Abs(position.x) + ArmyFormation.FittingUnitScale * 0.5f, Is.LessThanOrEqualTo(0.5f),
                        $"Unit {unitIndex} of {unitCount} stays inside the cell by X.");
                    Assert.That(Mathf.Abs(position.z) + ArmyFormation.FittingUnitScale * 0.5f, Is.LessThanOrEqualTo(0.5f),
                        $"Unit {unitIndex} of {unitCount} stays inside the cell by Z.");
                    Assert.That(position.y, Is.EqualTo(0f), "The slot keeps the height of the cell center.");
                }
            }
        }

        [Test]
        public void GetPosition_AllLayouts_DoNotOverlapAtFittingUnitScale()
        {
            for (int unitCount = 1; unitCount <= ArmyFormation.MaxUnits; unitCount++)
            {
                for (int first = 0; first < unitCount; first++)
                {
                    for (int second = first + 1; second < unitCount; second++)
                    {
                        Vector2 a = ArmyFormation.GetOffset(first, unitCount, 1f);
                        Vector2 b = ArmyFormation.GetOffset(second, unitCount, 1f);

                        Assert.That(Vector2.Distance(a, b), Is.GreaterThanOrEqualTo(ArmyFormation.FittingUnitScale),
                            $"Units {first} and {second} of {unitCount} do not overlap.");
                    }
                }
            }
        }

        [Test]
        public void GetPosition_FiveUnits_UsesCenterAndFourCorners()
        {
            Assert.That(ArmyFormation.GetOffset(0, 5, 1f), Is.EqualTo(Vector2.zero));

            Vector2[] corners =
            {
                ArmyFormation.GetOffset(1, 5, 1f),
                ArmyFormation.GetOffset(2, 5, 1f),
                ArmyFormation.GetOffset(3, 5, 1f),
                ArmyFormation.GetOffset(4, 5, 1f),
            };

            Assert.That(corners, Is.EquivalentTo(new[]
            {
                new Vector2(-0.28f, -0.28f), new Vector2(0.28f, -0.28f),
                new Vector2(-0.28f, 0.28f), new Vector2(0.28f, 0.28f),
            }));
        }

        [Test]
        public void GetPosition_IsRelativeToCellCenter()
        {
            Vector3 cellCenter = new Vector3(3f, 0.19f, -2f);

            Vector3 position = ArmyFormation.GetPosition(cellCenter, 0, 1, 1f);

            Assert.That(position, Is.EqualTo(cellCenter), "A single unit stands in the center of the cell.");
        }

        [Test]
        public void GetPosition_ScalesWithCellSize()
        {
            Vector2 single = ArmyFormation.GetOffset(1, 2, 1f);
            Vector2 doubled = ArmyFormation.GetOffset(1, 2, 2f);

            Assert.That(doubled, Is.EqualTo(single * 2f), "Slots are measured in fractions of the grid cell.");
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(6)]
        public void GetPosition_RejectsWrongUnitCount(int unitCount)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ArmyFormation.GetPosition(Vector3.zero, 0, unitCount, 1f));
        }

        [Test]
        public void GetPosition_RejectsWrongUnitIndex()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => ArmyFormation.GetPosition(Vector3.zero, -1, 3, 1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => ArmyFormation.GetPosition(Vector3.zero, 3, 3, 1f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void GetPosition_RejectsInvalidCellSize(float cellSize)
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => ArmyFormation.GetPosition(Vector3.zero, 0, 1, cellSize));
        }
    }
}
