using UnityEngine;

namespace Hackathon.Combat
{
    // Мир-пространственная полоска здоровья над юнитом: квад с общим материалом префаба.
    // Доля заливки и её цвет пишутся в MaterialPropertyBlock, поэтому свой экземпляр материала
    // каждой полоске не нужен. Логика боя о полоске не знает: UnitView создаёт её, обновляет
    // по событию урона и прячет при смерти.
    [RequireComponent(typeof(MeshRenderer))]
    public sealed class UnitHealthBarView : MonoBehaviour
    {
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");

        // кэш ленивый: в EditMode тесты дёргают API сразу после AddComponent, без Awake
        private MeshRenderer _renderer;
        private MaterialPropertyBlock _block;

        // Доля здоровья [0..1] и цвет заливки. max <= 0 — пустая полоска без деления на ноль,
        // NaN-здоровье тоже читается как ноль (красная полоска), а не протекает в шейдер.
        public void SetHealth(float current, float max)
        {
            float fraction = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            if (float.IsNaN(fraction))
            {
                fraction = 0f;
            }

            MaterialPropertyBlock block = GetBlock();
            block.SetFloat(FillId, fraction);
            block.SetColor(FillColorId, HealthBarColor.Evaluate(fraction));
            GetRenderer().SetPropertyBlock(block);
        }

        // Разворот к камере только поворотом: у квада нормаль смотрит в −Z, поэтому forward уводим
        // от камеры — лицевая сторона остаётся ей видна. Без аллокаций, вызывается из Sync.
        public void FaceCamera(Camera camera)
        {
            if (camera == null)
            {
                return;
            }

            transform.rotation = Quaternion.LookRotation(transform.position - camera.transform.position, Vector3.up);
        }

        // Скрытие мёртвого юнита: гасим весь объект полоски, а не отдельный рендерер.
        public void SetVisible(bool visible)
        {
            gameObject.SetActive(visible);
        }

        private MeshRenderer GetRenderer()
        {
            if (_renderer == null)
            {
                _renderer = GetComponent<MeshRenderer>();
            }

            return _renderer;
        }

        private MaterialPropertyBlock GetBlock()
        {
            return _block ??= new MaterialPropertyBlock();
        }
    }
}
