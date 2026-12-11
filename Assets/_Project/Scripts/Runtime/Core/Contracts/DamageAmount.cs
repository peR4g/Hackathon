namespace Hackathon.Core
{
    /// <summary>Single rule for what <see cref="IDamageable.TakeDamage"/> accepts as a damage amount.</summary>
    public static class DamageAmount
    {
        /// <summary>
        /// True when <paramref name="amount"/> can be applied: greater than zero and finite.
        /// NaN fails the comparison and infinity fails the explicit check, so neither can poison HP.
        /// </summary>
        public static bool IsValid(float amount)
        {
            return amount > 0f && !float.IsInfinity(amount);
        }
    }
}
