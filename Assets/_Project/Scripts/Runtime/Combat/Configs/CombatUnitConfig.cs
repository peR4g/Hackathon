using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Характеристики юнита (врага или союзного юнита). Настраиваются в ассете-конфиге.
    // Один конфиг — один тип юнита: тег типа, размер и характеристики.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Unit Config", fileName = "CombatUnitConfig")]
    public sealed class CombatUnitConfig : ScriptableObject
    {
        [Header("Тип юнита")]
        [Tooltip("Тег юнита — его тип (например, «Мечник»). Должен существовать как Unity-тег: недостающие добавляет меню Hackathon/Combat/Sync Unit Tags")]
        [SerializeField] private string _unitTag = string.Empty;
        [Tooltip("Размер юнита в мире. 0.38 — при нём пять юнитов помещаются в одну клетку сетки")]
        [SerializeField, Min(0.05f)] private float _viewScale = ArmyFormation.FittingUnitScale;
        [Tooltip("Префаб модели юнита (Art/Models/Units, собранный Hackathon/Combat/Units - Build Unit Prefabs). Пусто — юнит остаётся кубом/сферой-плейсхолдером")]
        [SerializeField] private GameObject _modelPrefab;

        [Header("Характеристики")]
        [SerializeField, Min(1f)] private float _maxHealth = 50f;       // запас здоровья
        [SerializeField, Min(0.1f)] private float _damage = 5f;         // урон за один удар
        [SerializeField, Min(0.1f)] private float _attackInterval = 1f; // сколько секунд между ударами
        [SerializeField, Min(0.1f)] private float _moveSpeed = 2f;      // скорость движения
        [Tooltip("Радиус атаки: с какого расстояния юнит бьёт — и по вражеским юнитам, и по воротам")]
        [SerializeField, Min(0.1f)] private float _attackRadius = 2f;
        [Tooltip("Радиус охраны: как далеко от своей станции охранник атакует врагов")]
        [SerializeField, Min(0.1f)] private float _detectionRadius = 6f;

        [Header("Лучник")]
        [Tooltip("Лучник: бьёт издалека — в радиус атаки, а не вплотную. Между ним и целью не должно быть стены или закрытых ворот")]
        [SerializeField] private bool _isRanged = false;
        [Tooltip("Ставится только на стену: точку армии этому юниту можно поставить на клетку стены, где он стоит, не сходя с места")]
        [SerializeField] private bool _wallOnly = false;

        public string UnitTag => _unitTag;

        public bool IsRanged => _isRanged;

        public bool WallOnly => _wallOnly;

        public float ViewScale => _viewScale;

        public GameObject ModelPrefab => _modelPrefab;

        public float MaxHealth => _maxHealth;
        public float Damage => _damage;
        public float AttackInterval => _attackInterval;
        public float MoveSpeed => _moveSpeed;
        public float AttackRadius => _attackRadius;
        public float DetectionRadius => _detectionRadius;

        // Проверка конфига целиком: характеристики, размер и тег. false — в error причина.
        public bool TryValidate(out string error)
        {
            if (!TryValidateStats(out error))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(_unitTag))
            {
                error = $"{nameof(UnitTag)} must not be empty: it is the unit type and the Unity tag of its object.";
                return false;
            }

            // Модель без Animator не заведётся: UnitView ждёт аниматор, чтобы играть Idle/Walk/Attack/Death.
            // Пустое поле — не ошибка, это штатный путь примитива.
            if (_modelPrefab != null && _modelPrefab.GetComponentInChildren<Animator>(true) == null)
            {
                error = $"{nameof(ModelPrefab)} '{_modelPrefab.name}' has no Animator.";
                return false;
            }

            error = null;
            return true;
        }

        // Проверка характеристик и размера (без тега): по ним CombatUnit отказывается создаваться.
        public bool TryValidateStats(out string error)
        {
            if (!DamageAmount.IsValid(_maxHealth))
            {
                error = $"{nameof(MaxHealth)} must be a finite positive number (got {_maxHealth}).";
                return false;
            }

            if (!IsFinitePositive(_damage))
            {
                error = $"{nameof(Damage)} must be a finite positive number (got {_damage}).";
                return false;
            }

            if (!IsFinitePositive(_attackInterval))
            {
                error = $"{nameof(AttackInterval)} must be a finite positive number (got {_attackInterval}).";
                return false;
            }

            if (!IsFinitePositive(_moveSpeed))
            {
                error = $"{nameof(MoveSpeed)} must be a finite positive number (got {_moveSpeed}).";
                return false;
            }

            if (!IsFinitePositive(_detectionRadius))
            {
                error = $"{nameof(DetectionRadius)} must be a finite positive number (got {_detectionRadius}).";
                return false;
            }

            if (!IsFinitePositive(_attackRadius))
            {
                error = $"{nameof(AttackRadius)} must be a finite positive number (got {_attackRadius}).";
                return false;
            }

            if (!IsFinitePositive(_viewScale))
            {
                error = $"{nameof(ViewScale)} must be a finite positive number (got {_viewScale}).";
                return false;
            }

            error = null;
            return true;
        }

        private static bool IsFinitePositive(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
