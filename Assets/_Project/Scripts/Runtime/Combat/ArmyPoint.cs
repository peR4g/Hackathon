using UnityEngine;

namespace Hackathon.Combat
{
    // Точка армии на сцене: маркер появления юнитов. Хранит только данные для CombatBootstrapper —
    // какой тип юнитов здесь стоит и сколько их. Вся логика в чистом C#.
    public sealed class ArmyPoint : MonoBehaviour
    {
        [Tooltip("Тип юнитов этой точки: тег, размер и характеристики")]
        [SerializeField] private CombatUnitConfig _unitConfig;

        [Tooltip("Сколько юнитов в точке: все встают в одну клетку сетки")]
        [SerializeField, Range(1, ArmyFormation.MaxUnits)] private int _unitCount = ArmyFormation.MaxUnits;

        public CombatUnitConfig UnitConfig => _unitConfig;

        public int UnitCount => _unitCount;

        // false — в error причина: нет конфига, конфиг неверен или число юнитов вне 1..MaxUnits.
        public bool TryValidate(out string error)
        {
            if (_unitConfig == null)
            {
                error = "unit config is not assigned.";
                return false;
            }

            if (!_unitConfig.TryValidate(out error))
            {
                error = $"unit config '{_unitConfig.name}' is invalid: {error}";
                return false;
            }

            if (_unitCount < 1 || _unitCount > ArmyFormation.MaxUnits)
            {
                error = $"unit count must be inside 1..{ArmyFormation.MaxUnits} (got {_unitCount}).";
                return false;
            }

            error = null;
            return true;
        }
    }
}
