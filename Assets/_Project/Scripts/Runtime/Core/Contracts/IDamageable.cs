namespace Hackathon.Core
{
    /// <summary>
    /// Something that has health and can take damage: a building, a wall segment, a combat unit, a target point.
    /// A thin capability, not an entity: it knows only HP. It has no position, team, cost or AI, and it never
    /// frees grid cells or removes its owner — death handling belongs to the owner (<c>BuildingSystem</c>,
    /// <c>WallSystem</c>, <c>CombatSystem</c>). See <c>Docs/CONTRACTS_GUIDE.md</c>.
    /// </summary>
    public interface IDamageable
    {
        /// <summary>Current health: from <see cref="MaxHp"/> down to zero.</summary>
        float CurrentHp { get; }

        /// <summary>Maximum health; a freshly created target starts with <see cref="CurrentHp"/> equal to it.</summary>
        float MaxHp { get; }

        /// <summary>True while <see cref="CurrentHp"/> is greater than zero.</summary>
        bool IsAlive { get; }

        /// <summary>
        /// Applies <paramref name="amount"/> damage. Returns true only when the damage was applied.
        /// Returns false and changes nothing when the amount is not valid (zero, negative, NaN or infinity —
        /// see <see cref="DamageAmount.IsValid"/>) or when the target is already dead. Never throws.
        /// </summary>
        bool TakeDamage(float amount);
    }
}
