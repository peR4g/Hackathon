using Hackathon.Combat;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Editor
{
    // Собирает Assets/_Project/UI/Prefabs/RecruitPanel.prefab: весь UI панели найма авторингован здесь,
    // в рантайме не создаётся ни одного объекта (правило UI). Повторный запуск пересобирает префаб с нуля.
    public static class RecruitPanelPrefabBuilder
    {
        private const string MenuPath = "Hackathon/UI - Rebuild Recruit Panel Prefab";
        private const string PrefabPath = "Assets/_Project/UI/Prefabs/RecruitPanel.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";

        private static readonly Color PanelColor = new Color(0.09f, 0.1f, 0.13f, 0.94f);
        private static readonly Color ButtonColor = new Color(0.24f, 0.27f, 0.34f);
        private static readonly Color SelectedColor = new Color(0.18f, 0.52f, 0.3f);
        private static readonly Color WarningColor = new Color(1f, 0.72f, 0.3f);

        [MenuItem(MenuPath)]
        public static void Build()
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                Debug.LogError("[RecruitPanelPrefabBuilder] Missing font asset " + FontPath);
                return;
            }

            var root = new GameObject("RecruitPanel", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            CanvasScaler scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform panel = CreateRect("Panel", root.transform);
            panel.anchorMin = new Vector2(0f, 1f);
            panel.anchorMax = new Vector2(0f, 1f);
            panel.pivot = new Vector2(0f, 1f);
            panel.anchoredPosition = new Vector2(16f, -16f);
            panel.sizeDelta = new Vector2(340f, 0f);

            Image panelImage = panel.gameObject.AddComponent<Image>();
            panelImage.color = PanelColor;

            VerticalLayoutGroup panelLayout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            ConfigureColumn(panelLayout, 8f);
            panelLayout.padding = new RectOffset(12, 12, 10, 10);

            ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_Text title = CreateText(panel, "Title", font, 19f, FontStyles.Bold, TextAlignmentOptions.TopLeft);
            title.text = "Казарма — найм";

            RectTransform choosing = CreateRect("Choosing", panel);
            ConfigureColumn(choosing.gameObject.AddComponent<VerticalLayoutGroup>(), 6f);

            RectTransform options = CreateRect("Options", choosing);
            ConfigureColumn(options.gameObject.AddComponent<VerticalLayoutGroup>(), 4f);

            var optionButtons = new Button[4];
            var optionBackgrounds = new Image[4];
            var optionLabels = new TMP_Text[4];
            for (int i = 0; i < optionButtons.Length; i++)
            {
                CreateOptionRow(options, font, i, out optionButtons[i], out optionBackgrounds[i], out optionLabels[i]);
            }

            RectTransform countRow = CreateRect("Count", choosing);
            HorizontalLayoutGroup countLayout = countRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            countLayout.spacing = 8f;
            countLayout.childControlWidth = true;
            countLayout.childControlHeight = true;
            countLayout.childForceExpandWidth = false;
            countLayout.childForceExpandHeight = false;
            countLayout.childAlignment = TextAnchor.MiddleLeft;

            Button decrease = CreateButton(countRow, "−", font, 36f);
            TMP_Text count = CreateText(countRow, "CountText", font, 16f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            LayoutElement countElement = count.gameObject.AddComponent<LayoutElement>();
            countElement.flexibleWidth = 1f;
            countElement.minHeight = 32f;
            countElement.preferredHeight = 32f;
            Button increase = CreateButton(countRow, "+", font, 36f);

            TMP_Text cost = CreateText(panel, "Cost", font, 15f, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            cost.text = "Цена: —";
            TMP_Text population = CreateText(panel, "Population", font, 15f, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            population.text = "Население: 0/0 · прокорм: 0";

            Button confirm = CreateButton(panel, "Поставить точку армии", font, -1f);
            Button cancel = CreateButton(panel, "Отмена", font, -1f);
            TMP_Text hint = CreateText(panel, "Hint", font, 14f, FontStyles.Normal, TextAlignmentOptions.TopLeft);
            hint.text = "Выберите юнита и число юнитов в отряде.";

            RecruitPanelView view = root.AddComponent<RecruitPanelView>();
            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = panel.gameObject;
            serialized.FindProperty("_title").objectReferenceValue = title;
            serialized.FindProperty("_choosing").objectReferenceValue = choosing.gameObject;
            SerializedProperty slots = serialized.FindProperty("_optionSlots");
            slots.arraySize = optionButtons.Length;
            for (int i = 0; i < optionButtons.Length; i++)
            {
                SerializedProperty slot = slots.GetArrayElementAtIndex(i);
                slot.FindPropertyRelative("_button").objectReferenceValue = optionButtons[i];
                slot.FindPropertyRelative("_background").objectReferenceValue = optionBackgrounds[i];
                slot.FindPropertyRelative("_label").objectReferenceValue = optionLabels[i];
            }

            serialized.FindProperty("_count").objectReferenceValue = count;
            serialized.FindProperty("_decrease").objectReferenceValue = decrease;
            serialized.FindProperty("_increase").objectReferenceValue = increase;
            serialized.FindProperty("_confirm").objectReferenceValue = confirm;
            serialized.FindProperty("_cancel").objectReferenceValue = cancel;
            serialized.FindProperty("_hint").objectReferenceValue = hint;
            serialized.FindProperty("_costText").objectReferenceValue = cost;
            serialized.FindProperty("_populationText").objectReferenceValue = population;
            serialized.FindProperty("_normalColor").colorValue = ButtonColor;
            serialized.FindProperty("_selectedColor").colorValue = SelectedColor;
            serialized.FindProperty("_warningColor").colorValue = WarningColor;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            panel.gameObject.SetActive(false); // панель закрыта, пока найм не открыт

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.Refresh();
            Debug.Log("[RecruitPanelPrefabBuilder] Saved " + PrefabPath);
        }

        private static void CreateOptionRow(
            RectTransform parent,
            TMP_FontAsset font,
            int index,
            out Button button,
            out Image background,
            out TMP_Text label)
        {
            RectTransform rect = CreateRect("UnitOption " + index, parent);
            background = rect.gameObject.AddComponent<Image>();
            background.color = ButtonColor;
            button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;

            label = CreateText(rect, "Label", font, 16f, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            StretchToParent(label.rectTransform, 10f);

            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = 32f;
            element.preferredHeight = 32f;
        }

        private static Button CreateButton(RectTransform parent, string caption, TMP_FontAsset font, float preferredWidth)
        {
            RectTransform rect = CreateRect("Button " + caption, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.transition = Selectable.Transition.None;

            TMP_Text label = CreateText(rect, "Label", font, 16f, FontStyles.Normal, TextAlignmentOptions.Center);
            label.text = caption;
            StretchToParent(label.rectTransform, 0f);

            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = 32f;
            element.preferredHeight = 32f;
            if (preferredWidth >= 0f)
            {
                element.minWidth = preferredWidth;
                element.preferredWidth = preferredWidth;
                element.flexibleWidth = 0f;
            }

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
    }
}
