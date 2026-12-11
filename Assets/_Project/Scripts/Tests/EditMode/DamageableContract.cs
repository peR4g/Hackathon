using System;
using Hackathon.Core;
using NUnit.Framework;

namespace Hackathon.Tests.EditMode
{
    /// <summary>
    /// Shared checks of the <see cref="IDamageable"/> contract. Every implementation runs them once —
    /// see <c>DamageableContractTests</c> and <c>Docs/CONTRACTS_GUIDE.md</c>.
    /// </summary>
    public static class DamageableContract
    {
        private const float Tolerance = 0.0001f;

        /// <summary>
        /// Asserts the whole contract. <paramref name="create"/> must return a fresh, fully healthy target
        /// on every call; <paramref name="maxHp"/> is its maximum health.
        /// </summary>
        public static void AssertCoreContract(Func<IDamageable> create, float maxHp)
        {
            // A fresh target is alive and starts at full health.
            IDamageable fresh = create();
            Assert.That(fresh.MaxHp, Is.EqualTo(maxHp), "MaxHp matches the target's configuration.");
            Assert.That(fresh.CurrentHp, Is.EqualTo(maxHp), "A fresh target starts at full health.");
            Assert.That(fresh.IsAlive, Is.True, "A fresh target is alive.");

            // Invalid amounts are rejected and change nothing — no exception, not even for NaN.
            IDamageable guarded = create();
            Assert.That(guarded.TakeDamage(0f), Is.False, "Zero damage is rejected.");
            Assert.That(guarded.TakeDamage(-1f), Is.False, "Negative damage is rejected.");
            Assert.That(guarded.TakeDamage(float.NaN), Is.False, "NaN damage is rejected.");
            Assert.That(guarded.TakeDamage(float.PositiveInfinity), Is.False, "Infinite damage is rejected.");
            Assert.That(guarded.TakeDamage(float.NegativeInfinity), Is.False, "Negative infinite damage is rejected.");
            Assert.That(guarded.CurrentHp, Is.EqualTo(maxHp), "Rejected damage leaves health untouched.");
            Assert.That(guarded.IsAlive, Is.True, "Rejected damage leaves the target alive.");

            // Valid damage is applied and reported; HP is a float, so fractional damage is not rounded.
            IDamageable damaged = create();
            Assert.That(damaged.TakeDamage(maxHp * 0.25f), Is.True, "Valid damage is applied.");
            Assert.That(damaged.CurrentHp, Is.EqualTo(maxHp * 0.75f).Within(Tolerance), "Damage reduces HP.");
            Assert.That(damaged.TakeDamage(0.25f), Is.True, "Fractional damage is applied.");
            Assert.That(damaged.CurrentHp, Is.EqualTo(maxHp * 0.75f - 0.25f).Within(Tolerance),
                "Fractional damage is not rounded.");
            Assert.That(damaged.IsAlive, Is.True, "A damaged target stays alive above zero.");

            // Lethal damage reports success, clamps HP at zero and kills the target.
            IDamageable killed = create();
            Assert.That(killed.TakeDamage(maxHp * 2f), Is.True, "Overkill damage is applied.");
            Assert.That(killed.CurrentHp, Is.Zero, "HP never goes below zero.");
            Assert.That(killed.IsAlive, Is.False, "A target at zero HP is dead.");

            // A dead target rejects any further damage.
            Assert.That(killed.TakeDamage(1f), Is.False, "A dead target takes no damage.");
            Assert.That(killed.TakeDamage(maxHp), Is.False, "A dead target takes no lethal damage again.");
            Assert.That(killed.CurrentHp, Is.Zero, "Damage on a dead target leaves HP at zero.");
            Assert.That(killed.IsAlive, Is.False, "A dead target stays dead.");
        }
    }
}
