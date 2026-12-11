using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкая вьюха главной точки, которую атакуют враги: плавающая подпись с запасом прочности,
    // а когда точка разрушена — осевший на пол тёмный куб вместо целого.
    // Состояние только читается у PointTarget; что делать дальше, вьюха не решает.
    public sealed class PointTargetView : MonoBehaviour
    {
        // каким становится куб точки после разрушения
        private const float DestroyedHeightFraction = 0.15f;
        private const float LabelHeight = 0.9f; // над центром куба
        private const float LabelCharacterSize = 0.05f;

        private static readonly Color IntactLabelColor = new Color(1f, 0.85f, 0.25f);
        private static readonly Color DestroyedColor = new Color(0.22f, 0.2f, 0.18f);
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit

        private PointTarget _point;
        private TextMesh _label;
        private Renderer _renderer;
        private Vector3 _intactScale;
        private bool _destroyedShown;

        public PointTarget Point => _point;

        // Привязывает вьюху к точке. Объект вьюхи — куб-плейсхолдер самой точки.
        public void Bind(PointTarget point)
        {
            _point = point;
            _renderer = GetComponent<Renderer>();
            _intactScale = transform.localScale;
            CreateLabel();
            Sync();
        }

        // Вызывается бустраппером каждый кадр, пока идёт бой.
        public void Sync()
        {
            if (_point == null)
            {
                return;
            }

            if (_label != null)
            {
                _label.text = FormatLabel(_point);
            }

            if (_point.IsDestroyed && !_destroyedShown)
            {
                ShowDestroyed();
            }
        }

        // Подпись над точкой: здоровье, а после разрушения — результат.
        public static string FormatLabel(PointTarget point)
        {
            return point.IsDestroyed
                ? "Главная точка разрушена"
                : "Главная точка " + point.Health.ToString("0") + " / " + point.MaxHealth.ToString("0") + " HP";
        }

        // Куб оседает на пол и темнеет; подпись остаётся прежнего размера на прежней высоте.
        private void ShowDestroyed()
        {
            _destroyedShown = true;

            Vector3 labelPosition = _label != null ? _label.transform.position : Vector3.zero;
            Vector3 destroyedScale = new Vector3(_intactScale.x, _intactScale.y * DestroyedHeightFraction, _intactScale.z);
            transform.localScale = destroyedScale;
            transform.position -= Vector3.up * (_intactScale.y - destroyedScale.y) * 0.5f;

            var tint = new MaterialPropertyBlock();
            tint.SetColor(ColorId, DestroyedColor);
            tint.SetColor(BaseColorId, DestroyedColor);
            _renderer.SetPropertyBlock(tint);

            if (_label != null)
            {
                // родитель сплющился — подпись компенсирует его масштаб, чтобы не сплющиться вместе с ним
                _label.transform.position = labelPosition;
                _label.transform.localScale = new Vector3(
                    1f / destroyedScale.x, 1f / destroyedScale.y, 1f / destroyedScale.z);
            }
        }

        // подпись над кубом точки, тем же шрифтом и стилем, что и подписи юнитов
        private void CreateLabel()
        {
            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(transform, false);
            labelObject.transform.localPosition = new Vector3(0f, LabelHeight, 0f);

            _label = labelObject.AddComponent<TextMesh>();
            _label.fontSize = 48;
            _label.characterSize = LabelCharacterSize;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.color = IntactLabelColor;

            // без назначения материала шрифта текст не отрисуется
            labelObject.GetComponent<MeshRenderer>().sharedMaterial = _label.font.material;
        }
    }
}
