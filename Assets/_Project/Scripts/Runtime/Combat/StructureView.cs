using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Тонкая вьюха разрушаемой постройки (ворота): плавающая подпись с запасом прочности, а когда постройка
    // разрушена — осевший на пол тёмный куб вместо целого. Она же — подпись без куба (ратушу рисует
    // BuildingViewManager, а её прочность показывает эта вьюха на пустом объекте).
    // Состояние только читается через IDamageable; что делать дальше, вьюха не решает.
    public sealed class StructureView : MonoBehaviour
    {
        // каким становится куб постройки после разрушения
        private const float DestroyedHeightFraction = 0.15f;
        private const float LabelHeight = 0.9f; // над центром куба, в мировых единицах
        private const float LabelCharacterSize = 0.05f;

        private static readonly Color LabelColor = new Color(1f, 0.85f, 0.25f);
        private static readonly Color DestroyedColor = new Color(0.22f, 0.2f, 0.18f);
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit

        private IDamageable _structure;
        private string _name;            // «Главная точка», «Ворота 1»
        private string _destroyedName;   // «Главная точка разрушена», «Ворота 1 разрушены»
        private TextMesh _label;
        private Renderer _renderer;      // куб постройки; null — подпись без куба
        private Vector3 _intactScale;
        private bool _destroyedShown;

        public IDamageable Structure => _structure;

        // Привязывает вьюху к постройке. Объект вьюхи — куб постройки или пустой объект-подпись.
        // name — как постройка зовётся в подписи, пока цела; destroyedName — подпись после разрушения.
        // intactTint — цвет куба, пока постройка цела; null — оставить цвет, заданный в сцене.
        // labelHeight — на какой высоте над объектом висит подпись (куб бывает выше стандартного).
        public void Bind(IDamageable structure, string name, string destroyedName, Color? intactTint = null,
            float labelHeight = LabelHeight)
        {
            _structure = structure;
            _name = name;
            _destroyedName = destroyedName;
            _renderer = GetComponent<Renderer>();
            _intactScale = transform.localScale;

            if (intactTint.HasValue)
            {
                ApplyTint(intactTint.Value);
            }

            CreateLabel(labelHeight);
            Sync();
        }

        // Вызывается бустраппером каждый кадр, пока идёт бой.
        public void Sync()
        {
            if (_structure == null)
            {
                return;
            }

            if (_label != null)
            {
                _label.text = FormatLabel(_structure, _name, _destroyedName);
            }

            if (!_structure.IsAlive && !_destroyedShown)
            {
                ShowDestroyed();
            }
        }

        // Подпись над постройкой: здоровье, а после разрушения — результат.
        public static string FormatLabel(IDamageable structure, string name, string destroyedName)
        {
            return structure.IsAlive
                ? name + " " + structure.CurrentHp.ToString("0") + " / " + structure.MaxHp.ToString("0") + " HP"
                : destroyedName;
        }

        private void OnDestroy()
        {
            // подпись создана в рантайме и не принадлежит объекту сцены — убираем её вместе с вьюхой
            if (_label == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(_label.gameObject);
            }
            else
            {
                DestroyImmediate(_label.gameObject); // в EditMode Destroy запрещён
            }
        }

        // Куб оседает на пол и темнеет; подпись остаётся прежнего размера на прежней высоте.
        private void ShowDestroyed()
        {
            _destroyedShown = true;

            Vector3 labelPosition = _label != null ? _label.transform.position : Vector3.zero;
            // куб стоит основанием на полу (y = 0): во столько же раз сжимается его высота и высота центра
            Vector3 destroyedScale = new Vector3(_intactScale.x, _intactScale.y * DestroyedHeightFraction, _intactScale.z);
            transform.localScale = destroyedScale;
            transform.position = new Vector3(
                transform.position.x, transform.position.y * DestroyedHeightFraction, transform.position.z);

            ApplyTint(DestroyedColor);

            if (_label != null)
            {
                // родитель сплющился — подпись компенсирует его масштаб, чтобы не сплющиться вместе с ним
                _label.transform.position = labelPosition;
                _label.transform.localScale = InverseOf(destroyedScale);
            }
        }

        private void ApplyTint(Color color)
        {
            if (_renderer == null)
            {
                return; // подпись без куба: раскрашивать нечего
            }

            var tint = new MaterialPropertyBlock();
            tint.SetColor(ColorId, color);
            tint.SetColor(BaseColorId, color);
            _renderer.SetPropertyBlock(tint);
        }

        // подпись над кубом, тем же шрифтом и стилем, что и подписи юнитов
        private void CreateLabel(float labelHeight)
        {
            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(transform, false);

            // масштаб куба может быть любым (маркёр шириной в несколько клеток) — подпись в мире не растягивается
            Vector3 ownerScale = transform.lossyScale;
            labelObject.transform.localPosition = new Vector3(0f, labelHeight / ownerScale.y, 0f);
            labelObject.transform.localScale = InverseOf(ownerScale);

            _label = labelObject.AddComponent<TextMesh>();
            _label.fontSize = 48;
            _label.characterSize = LabelCharacterSize;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _label.color = LabelColor;

            // без назначения материала шрифта текст не отрисуется
            labelObject.GetComponent<MeshRenderer>().sharedMaterial = _label.font.material;
        }

        private static Vector3 InverseOf(Vector3 scale)
        {
            return new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        }
    }
}
