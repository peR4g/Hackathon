using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкая вьюха: только переносит позицию боевой единицы на Transform плейсхолдера.
    // Позиции обновляет CombatBootstrapper после общего тика системы.
    public sealed class UnitView : MonoBehaviour
    {
        private CombatUnit _unit;

        public CombatUnit Unit => _unit;

        public void Bind(CombatUnit unit)
        {
            _unit = unit;
            Sync();
        }

        public void Sync()
        {
            if (_unit != null)
            {
                transform.position = _unit.Position;
            }
        }
    }
}
