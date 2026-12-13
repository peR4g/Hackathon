using UnityEditor;
using UnityEngine;

namespace Hackathon.Editor
{
    // Отодвигает нижнюю панель строительства влево, чтобы она не заходила под короля в правом нижнем углу.
    // Панель шире своего содержимого не становится (ContentSizeFitter по ширине), поэтому достаточно
    // прибить её к левому нижнему углу: справа остаётся место под короля. Повторный запуск безопасен.
    public static class HudBarLayout
    {
        private const string MenuPath = "Hackathon/UI - Move Build Bar Clear Of The King";
        private const string HudPrefabPath = "Assets/_Project/UI/Prefabs/GameplayHud.prefab";
        private const string BarName = "BottomBuildBar";
        private const float BarInset = 20f;

        [MenuItem(MenuPath)]
        public static void Apply()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(HudPrefabPath);
            try
            {
                RectTransform bar = root.transform.Find(BarName) as RectTransform;
                if (bar == null)
                {
                    Debug.LogError($"[HudBarLayout] '{BarName}' not found in {HudPrefabPath}.");
                    return;
                }

                bar.anchorMin = Vector2.zero;
                bar.anchorMax = Vector2.zero;
                bar.pivot = Vector2.zero;
                bar.anchoredPosition = new Vector2(BarInset, BarInset);

                PrefabUtility.SaveAsPrefabAsset(root, HudPrefabPath);
                Debug.Log($"[HudBarLayout] '{BarName}' pinned to the bottom-left corner.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
