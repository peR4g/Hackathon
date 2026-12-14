using UnityEngine;

namespace Hackathon.Combat
{
    // Цвет полоски здоровья по доле оставшегося HP: красный → жёлтый → зелёный.
    // Считается в обычном (не линейном) пространстве цвета: полоска рисуется в UI.
    public static class HealthBarColor
    {
        private static readonly Color32 Low = new Color32(255, 59, 48, 255);   // #FF3B30
        private static readonly Color32 Mid = new Color32(255, 214, 10, 255);  // #FFD60A
        private static readonly Color32 High = new Color32(76, 217, 100, 255); // #4CD964

        // fraction — доля здоровья [0..1]; значения вне диапазона прижимаются к концам.
        // NaN — не число, а не «почти ноль»: считаем его нулём и отдаём красный.
        public static Color Evaluate(float fraction)
        {
            if (float.IsNaN(fraction))
            {
                return Low;
            }

            float t = Mathf.Clamp01(fraction);
            if (t <= 0f)
            {
                return Low;
            }

            if (t >= 1f)
            {
                return High;
            }

            return t < 0.5f
                ? Color.Lerp(Low, Mid, t * 2f)
                : Color.Lerp(Mid, High, (t - 0.5f) * 2f);
        }
    }
}
