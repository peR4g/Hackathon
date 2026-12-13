using Hackathon.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Editor
{
    // Собирает три боевых префаба: WaveHud (полоса волн), PauseMenu и EndScreen. Весь UI авторингован здесь,
    // в рантайме не создаётся ни одного объекта (правило UI). Повторный запуск пересобирает префабы с нуля.
    // Порядок слоёв: HUD ресурсов 0, волны 5, панель найма 10, пауза 100, экран исхода 110.
    public static class BattleUiPrefabBuilder
    {
        private const string MenuPath = "Hackathon/UI - Rebuild Battle UI Prefabs";
        private const string FolderPath = "Assets/_Project/UI/Prefabs";
        private const string WaveHudPath = FolderPath + "/WaveHud.prefab";
        private const string PauseMenuPath = FolderPath + "/PauseMenu.prefab";
        private const string EndScreenPath = FolderPath + "/EndScreen.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly Color PanelColor = new Color(0.09f, 0.1f, 0.13f, 0.94f);
        private static readonly Color ButtonColor = new Color(0.24f, 0.27f, 0.34f);
        private static readonly Color BlockerColor = new Color(0f, 0f, 0f, 0.65f);

        [MenuItem(MenuPath)]
        public static void Build()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                Debug.LogError("[BattleUiPrefabBuilder] Missing font asset " + FontPath);
                return;
            }

            BuildWaveHud(font);
            BuildPauseMenu(font);
            BuildEndScreen(font);
            AssetDatabase.Refresh();
            Debug.Log("[BattleUiPrefabBuilder] Saved " + WaveHudPath + ", " + PauseMenuPath + ", " + EndScreenPath);
        }

        // Полоса волн: верхний центр под строкой ресурсов (TopResourceBar занимает y -20..-60).
        private static void BuildWaveHud(TMP_FontAsset font)
        {
            GameObject root = CreateCanvas("WaveHud", 5);

            RectTransform panel = CreateRect("Panel", root.transform);
            panel.anchorMin = new Vector2(0.5f, 1f);
            panel.anchorMax = new Vector2(0.5f, 1f);
            panel.pivot = new Vector2(0.5f, 1f);
            panel.anchoredPosition = new Vector2(0f, -70f);
            panel.sizeDelta = new Vector2(380f, 0f);

            Image background = panel.gameObject.AddComponent<Image>();
            background.color = PanelColor;

            VerticalLayoutGroup layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            ConfigureColumn(layout, 4f);
            layout.padding = new RectOffset(12, 12, 8, 8);

            ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text waveText = CreateText(panel, "Wave", font, 20f, FontStyles.Bold, TextAlignmentOptions.Center);
            waveText.text = "Волна 1/3";
            TMP_Text enemiesText = CreateText(panel, "Enemies", font, 16f, FontStyles.Normal, TextAlignmentOptions.Center);
            enemiesText.text = "В волне: 0";
            TMP_Text aliveText = CreateText(panel, "Alive", font, 16f, FontStyles.Normal, TextAlignmentOptions.Center);
            aliveText.text = "Живых: 0";
            TMP_Text countdownText = CreateText(panel, "Countdown", font, 15f, FontStyles.Normal, TextAlignmentOptions.Center);
            countdownText.text = "До следующей: 20 с";
            Button skipButton = CreateButton(panel, "Пропустить", font, 30f);

            WaveHudView view = root.AddComponent<WaveHudView>();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = panel.gameObject;
            serialized.FindProperty("_waveText").objectReferenceValue = waveText;
            serialized.FindProperty("_enemiesText").objectReferenceValue = enemiesText;
            serialized.FindProperty("_aliveText").objectReferenceValue = aliveText;
            serialized.FindProperty("_countdownText").objectReferenceValue = countdownText;
            serialized.FindProperty("_skipButton").objectReferenceValue = skipButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Save(root, WaveHudPath);
        }

        // Пауза: полноэкранный затемняющий блок кликов и центральная панель с двумя кнопками.
        private static void BuildPauseMenu(TMP_FontAsset font)
        {
            GameObject root = CreateCanvas("PauseMenu", 100);
            AddBlocker(root);

            RectTransform panel = CreateCenteredPanel(root, 420f);
            TMP_Text title = CreateText(panel, "Title", font, 28f, FontStyles.Bold, TextAlignmentOptions.Center);
            title.text = "Пауза";
            Button continueButton = CreateButton(panel, "Продолжить", font, 44f);
            Button quitButton = CreateButton(panel, "Выйти из игры", font, 44f);

            PauseMenuView view = root.AddComponent<PauseMenuView>();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = root;
            serialized.FindProperty("_continueButton").objectReferenceValue = continueButton;
            serialized.FindProperty("_quitButton").objectReferenceValue = quitButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false); // панель закрыта, пока игра не на паузе
            Save(root, PauseMenuPath);
        }

        // Экран исхода: текст «Победа»/«Поражение» и единственная кнопка выхода.
        private static void BuildEndScreen(TMP_FontAsset font)
        {
            GameObject root = CreateCanvas("EndScreen", 110);
            AddBlocker(root);

            RectTransform panel = CreateCenteredPanel(root, 460f);
            TMP_Text resultText = CreateText(panel, "Result", font, 36f, FontStyles.Bold, TextAlignmentOptions.Center);
            resultText.text = "Победа";
            Button quitButton = CreateButton(panel, "Выйти из игры", font, 44f);

            EndScreenView view = root.AddComponent<EndScreenView>();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = root;
            serialized.FindProperty("_resultText").objectReferenceValue = resultText;
            serialized.FindProperty("_quitButton").objectReferenceValue = quitButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            root.SetActive(false); // экран появляется только на Won/Lost
            Save(root, EndScreenPath);
        }

        private static GameObject CreateCanvas(string name, int sortingOrder)
        {
            var root = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;

            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return root;
        }

        // Полноэкранный Image ловит клики: под паузой и экраном исхода ничего не нажимается.
        private static void AddBlocker(GameObject root)
        {
            Image blocker = root.AddComponent<Image>();
            blocker.color = BlockerColor;
            blocker.raycastTarget = true;
        }

        private static RectTransform CreateCenteredPanel(GameObject root, float width)
        {
            RectTransform panel = CreateRect("Panel", root.transform);
            panel.anchorMin = new Vector2(0.5f, 0.5f);
            panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(width, 0f);

            Image background = panel.gameObject.AddComponent<Image>();
            background.color = PanelColor;

            VerticalLayoutGroup layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            ConfigureColumn(layout, 10f);
            layout.padding = new RectOffset(20, 20, 20, 20);

            ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return panel;
        }

        private static Button CreateButton(RectTransform parent, string caption, TMP_FontAsset font, float height)
        {
            RectTransform rect = CreateRect("Button " + caption, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;

            TMP_Text label = CreateText(rect, "Label", font, 17f, FontStyles.Normal, TextAlignmentOptions.Center);
            label.text = caption;
            StretchToParent(label.rectTransform, 0f);

            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = height;
            element.preferredHeight = height;
            return button;
        }

        private static TMP_Text CreateText(
            RectTransform parent,
            string name,
            TMP_FontAsset font,
            float size,
            FontStyles style,
            TextAlignmentOptions alignment)
        {
            RectTransform rect = CreateRect(name, parent);
            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = Color.white;
            text.raycastTarget = false;

            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = size + 6f;
            element.preferredHeight = size + 6f;
            return text;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void ConfigureColumn(VerticalLayoutGroup column, float spacing)
        {
            column.spacing = spacing;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
        }

        private static void StretchToParent(RectTransform rect, float leftPadding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(leftPadding, 0f);
            rect.offsetMax = Vector2.zero;
        }

        private static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }
    }
}
