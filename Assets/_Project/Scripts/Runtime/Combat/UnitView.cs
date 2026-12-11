using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкая вьюха боевой единицы: держит плавающую подпись с именем и здоровьем,
    // синхронизирует позицию и ловит перетаскивание юнита мышью в окне Scene:
    // если Transform сдвинулся снаружи — юнит телепортируется в новое место.
    public sealed class UnitView : MonoBehaviour
    {
        private CombatUnit _unit;
        private TextMesh _label;
        private Vector3 _lastSyncedPosition; // куда мы сами выставили transform в прошлый Sync

        public CombatUnit Unit => _unit;

        // Привязывает вьюху к юниту. viewScale — размер юнита из конфига (CombatUnitConfig.ViewScale).
        public void Bind(CombatUnit unit, float viewScale)
        {
            _unit = unit;
            transform.localScale = Vector3.one * viewScale;
            _lastSyncedPosition = transform.position;
            CreateLabel();
            Sync();
        }

        public void Sync()
        {
            if (_unit == null)
            {
                return;
            }

            // transform изменился СНАРУЖИ — кто-то перетащил юнита в окне Scene.
            // Сравниваем с тем, что выставили сами в прошлый кадр: обычное движение юнита
            // так не считается, иначе каждый кадр телепортировал бы юнита назад и он «замер» бы.
            if (transform.position != _lastSyncedPosition)
            {
                _unit.TeleportTo(transform.position);
            }

            transform.position = _unit.Position;
            _lastSyncedPosition = _unit.Position;

            if (_label != null)
            {
                _label.text = (_unit.Team == UnitTeam.Enemy ? "Враг " : "Союзник ")
                    + _unit.Tag + " " + _unit.Health.ToString("0") + " HP";
            }
        }

        // маленькая подпись над юнитом, чтобы в Scene было видно, кто перед вами
        private void CreateLabel()
        {
            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 1.2f, 0f);

            _label = labelObject.AddComponent<TextMesh>();
            _label.fontSize = 48;
            _label.characterSize = 0.1f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.color = _unit.Team == UnitTeam.Enemy
                ? new Color(1f, 0.45f, 0.45f)
                : new Color(0.55f, 1f, 0.55f);

            // без назначения материала шрифта текст не отрисуется
            labelObject.GetComponent<MeshRenderer>().sharedMaterial = _label.font.material;
        }
    }
}
