using System;
using Hackathon.Combat;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class GateTests
    {
        // ворота шириной 2 клетки: клетки (3,4) и (4,4) — в мире X от 3 до 5, Z от 4 до 5
        private static readonly RectInt GateCells = new RectInt(3, 4, 2, 1);

        private static Gate CreateGate(float maxHealth = 200f, RectInt? cells = null)
        {
            return new Gate(new FakeWalkabilityGrid(8, 8), cells ?? GateCells, maxHealth);
        }

        // ---------- Устройство ----------

        [Test]
        public void Constructor_SetsHealthAndFootprint()
        {
            Gate gate = CreateGate();

            Assert.That(gate.Health, Is.EqualTo(200f));
            Assert.That(gate.MaxHealth, Is.EqualTo(200f));
            Assert.That(gate.IsBreached, Is.False);
            Assert.That(gate.Min, Is.EqualTo(new Vector3(3f, 0f, 4f)));
            Assert.That(gate.Max, Is.EqualTo(new Vector3(5f, 0f, 5f)));
            Assert.That(gate.Center, Is.EqualTo(new Vector3(4f, 0f, 4.5f)));
        }

        [Test]
        public void Contains_TrueOnlyForOwnCells()
        {
            Gate gate = CreateGate();

            Assert.That(gate.Contains(new Vector2Int(3, 4)), Is.True);
            Assert.That(gate.Contains(new Vector2Int(4, 4)), Is.True);
            Assert.That(gate.Contains(new Vector2Int(2, 4)), Is.False);
            Assert.That(gate.Contains(new Vector2Int(3, 3)), Is.False);
        }

        [Test]
        public void Constructor_RejectsMissingGrid()
        {
            Assert.Throws<ArgumentNullException>(() => new Gate(null, GateCells, 100f));
        }

        [Test]
        public void Constructor_RejectsEmptyCells()
        {
            Assert.Throws<ArgumentException>(() => CreateGate(cells: new RectInt(3, 4, 0, 1)));
            Assert.Throws<ArgumentException>(() => CreateGate(cells: new RectInt(3, 4, 2, 0)));
        }

        [Test]
        public void Constructor_RejectsCellsOutsideGrid()
        {
            Assert.Throws<ArgumentException>(() => CreateGate(cells: new RectInt(7, 4, 2, 1)));
            Assert.Throws<ArgumentException>(() => CreateGate(cells: new RectInt(-1, 4, 2, 1)));
        }

        [Test]
        public void Constructor_RejectsInvalidHealth()
        {
            float[] invalidHealths = { 0f, -1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity };
            foreach (float invalid in invalidHealths)
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => CreateGate(maxHealth: invalid),
                    $"Gate must reject maxHealth={invalid}.");
            }
        }

        // ---------- Расстояние: от него считается радиус удара ----------

        [Test]
        public void DistanceTo_InsideFootprint_IsZero()
        {
            Gate gate = CreateGate();

            Assert.That(gate.DistanceTo(new Vector3(4f, 0.19f, 4.5f)), Is.Zero);
            Assert.That(gate.DistanceTo(new Vector3(3f, 0f, 4f)), Is.Zero, "The border belongs to the gate.");
        }

        [Test]
        public void DistanceTo_OutsideFootprint_IsDistanceToNearestPoint()
        {
            Gate gate = CreateGate();

            Assert.That(gate.DistanceTo(new Vector3(0f, 0f, 4.5f)), Is.EqualTo(3f).Within(0.001f), "To the west edge.");
            Assert.That(gate.DistanceTo(new Vector3(4.5f, 0f, 8f)), Is.EqualTo(3f).Within(0.001f), "To the south edge.");
            Assert.That(gate.DistanceTo(new Vector3(6f, 0f, 7f)), Is.EqualTo(Mathf.Sqrt(5f)).Within(0.001f), "To the corner.");
        }

        [Test]
        public void DistanceTo_AllFiveArmySlotsInNeighbouringCell_FitDefaultAttackRadius()
        {
            Gate gate = CreateGate(cells: new RectInt(4, 4, 1, 1));
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            try
            {
                Vector3 armyCellCenter = new Vector3(3.5f, 0f, 4.5f); // клетка вплотную к воротам

                for (int slot = 0; slot < ArmyFormation.MaxUnits; slot++)
                {
                    Vector2 offset = ArmyFormation.GetOffset(slot, ArmyFormation.MaxUnits, 1f);
                    Vector3 position = armyCellCenter + new Vector3(offset.x, 0f, offset.y);
                    Assert.That(gate.DistanceTo(position), Is.LessThanOrEqualTo(config.AttackRadius),
                        $"Slot {slot} of the army standing next to the gate must reach it.");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(config);
            }
        }

        // ---------- Урон и разрушение ----------

        [Test]
        public void TakeDamage_ReducesHealth()
        {
            Gate gate = CreateGate();

            Assert.That(gate.TakeDamage(60f), Is.True);

            Assert.That(gate.Health, Is.EqualTo(140f));
            Assert.That(gate.IsBreached, Is.False);
        }

        [Test]
        public void TakeDamage_InvalidAmount_ReturnsFalseWithoutChangingHealth()
        {
            Gate gate = CreateGate();

            Assert.That(gate.TakeDamage(0f), Is.False);
            Assert.That(gate.TakeDamage(-5f), Is.False);
            Assert.That(gate.TakeDamage(float.NaN), Is.False);
            Assert.That(gate.Health, Is.EqualTo(200f));
        }

        [Test]
        public void Breached_RaisedOnceOnTheKillingHit()
        {
            Gate gate = CreateGate(maxHealth: 30f);
            int raised = 0;
            Action<Gate> onBreached = breached => raised++;
            gate.Breached += onBreached;

            gate.TakeDamage(10f);
            Assert.That(raised, Is.Zero, "A damaged gate is not a breached one.");

            gate.TakeDamage(20f);
            Assert.That(gate.IsBreached, Is.True);
            Assert.That(gate.Health, Is.Zero);

            Assert.That(gate.TakeDamage(5f), Is.False, "A breached gate takes no further damage.");

            gate.Breached -= onBreached;

            Assert.That(raised, Is.EqualTo(1), "Breached fires exactly once — on the hit that brought the health to zero.");
        }
    }
}
