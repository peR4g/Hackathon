namespace Hackathon.Core
{
    /// <summary>Damage contract shared by buildings, walls and future combat targets.</summary>
    public interface IDamageable
    {
        int CurrentHp { get; }

        int MaxHp { get; }

        bool IsAlive { get; }

        bool TakeDamage(int amount);
    }
}
