using UnityEngine;

namespace Hackathon.Combat
{
    // Характеристики юнита (врага или союзного юнита). Настраиваются в ассете-конфиге.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Unit Config", fileName = "CombatUnitConfig")]
    public sealed class CombatUnitConfig : ScriptableObject
    {
        [SerializeField, Min(1f)] private float _maxHealth = 50f;       // запас здоровья
        [SerializeField, Min(0.1f)] private float _damage = 5f;         // урон за один удар
        [SerializeField, Min(0.1f)] private float _attackInterval = 1f; // сколько секунд между ударами
        [SerializeField, Min(0.1f)] private float _moveSpeed = 2f;      // скорость движения
        [SerializeField, Min(0.1f)] private float _contactDistance = 1.25f; // с какого расстояния начинается бой
        [SerializeField, Min(0.1f)] private float _detectionRadius = 6f;    // радиус поиска врага (для союзных юнитов)

        public float MaxHealth => _maxHealth;
        public float Damage => _damage;
        public float AttackInterval => _attackInterval;
        public float MoveSpeed => _moveSpeed;
        public float ContactDistance => _contactDistance;
        public float DetectionRadius => _detectionRadius;
    }
}
