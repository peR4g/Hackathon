using System;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    /// <summary>
    /// Shared checks of the <see cref="IGate"/> contract. Every implementation runs them once —
    /// see <c>GateContractTests</c> and <c>Docs/CONTRACTS_GUIDE.md</c>.
    /// </summary>
    public static class GateContract
    {
        private const float Tolerance = 0.0001f;

        /// <summary>
        /// Asserts the whole contract. <paramref name="create"/> must return a fresh, intact gate
        /// on every call; <paramref name="min"/> and <paramref name="max"/> define its XZ footprint.
        /// </summary>
        public static void AssertCoreContract(Func<IGate> create, RectInt cells, Vector3 min, Vector3 max)
        {
            IGate fresh = create();
            Assert.That(fresh.Cells, Is.EqualTo(cells), "Cells must match the gate footprint.");
            Assert.That(fresh.IsBreached, Is.False, "A fresh gate is not breached.");
            Assert.That(fresh.IsAlive, Is.True, "A fresh gate is alive.");

            Vector3 expectedCenter = new Vector3((min.x + max.x) * 0.5f, 0f, (min.z + max.z) * 0.5f);
            Assert.That(fresh.Center.x, Is.EqualTo(expectedCenter.x).Within(Tolerance), "Center X matches footprint midpoint.");
            Assert.That(fresh.Center.y, Is.Zero, "Center Y lies on the ground plane.");
            Assert.That(fresh.Center.z, Is.EqualTo(expectedCenter.z).Within(Tolerance), "Center Z matches footprint midpoint.");

            Assert.That(fresh.DistanceTo(expectedCenter), Is.EqualTo(0f).Within(Tolerance),
                "Distance at center is zero.");
            Assert.That(fresh.DistanceTo(new Vector3(expectedCenter.x, 12f, expectedCenter.z)),
                Is.EqualTo(0f).Within(Tolerance),
                "Distance ignores height inside footprint.");
            Assert.That(fresh.DistanceTo(new Vector3(min.x, 0f, expectedCenter.z)),
                Is.EqualTo(0f).Within(Tolerance),
                "Distance on west border is zero.");
            Assert.That(fresh.DistanceTo(new Vector3(max.x, 5f, max.z)),
                Is.EqualTo(0f).Within(Tolerance),
                "Distance on corner border is zero regardless of height.");

            Assert.That(fresh.DistanceTo(new Vector3(max.x + 2.5f, 0f, expectedCenter.z)),
                Is.EqualTo(2.5f).Within(Tolerance),
                "Distance along +X equals the gap outside the footprint.");
            Assert.That(fresh.DistanceTo(new Vector3(min.x - 1.5f, 3f, expectedCenter.z)),
                Is.EqualTo(1.5f).Within(Tolerance),
                "Distance along -X equals the gap outside the footprint.");
            Assert.That(fresh.DistanceTo(new Vector3(expectedCenter.x, 0f, max.z + 3.25f)),
                Is.EqualTo(3.25f).Within(Tolerance),
                "Distance along +Z equals the gap outside the footprint.");
            Assert.That(fresh.DistanceTo(new Vector3(expectedCenter.x, 7f, min.z - 2f)),
                Is.EqualTo(2f).Within(Tolerance),
                "Distance along -Z equals the gap outside the footprint.");

            Assert.That(fresh.DistanceTo(new Vector3(max.x + 3f, 0f, min.z - 4f)),
                Is.EqualTo(5f).Within(Tolerance),
                "Diagonal distance follows XZ Euclidean distance to the nearest corner.");
            Assert.That(fresh.DistanceTo(new Vector3(max.x + 3f, 9f, min.z - 4f)),
                Is.EqualTo(5f).Within(Tolerance),
                "Diagonal distance ignores height.");

            IGate breached = create();
            Assert.That(breached.TakeDamage(breached.MaxHp), Is.True, "Lethal damage breaches the gate.");
            Assert.That(breached.IsBreached, Is.True, "Gate reports breached after lethal damage.");
            Assert.That(breached.IsAlive, Is.False, "Breached gate is no longer alive.");
            Assert.That(breached.IsBreached, Is.EqualTo(!breached.IsAlive), "IsBreached is the opposite of IsAlive.");
        }
    }
}
