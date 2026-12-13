using Hackathon.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Editor
{
    // Plan B: добавляет в GameplayHud.prefab ряд из трёх вкладок категорий и два недостающих слота
    // (всего 8), проводит ссылки в BuildPaletteHudView. Повторный запуск идемпотентен.
    public static class GameplayHudCategoriesSetup
    {
        private const string LogPrefix = "[GameplayHudCategoriesSetup] ";
        private const string PrefabPath = "Assets/_Project/UI/Prefabs/GameplayHud.prefab";
        private const string FontPath = "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset";
        private const int RequiredSlots = 8;

        private static readonly string[] CategoryNames = { "Economy", "Military", "Defense" };

        private static readonly Color ActiveTabColor = new Color(0.25f, 0.55f, 0.3f, 1f);
        private static readonly Color InactiveTabColor = new Color(0.22f, 0.25f, 0.3f, 0.95f);

        [MenuItem("Hackathon/UI - Add Build Categories To HUD")]
        public static void Setup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError(LogPrefix + "Exit Play mode first.");
                return;
            }

            GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
            if (root == null)
            {
                Debug.LogError(LogPrefix + "Missing " + PrefabPath);
                return;
            }

            try
            {
                BuildPaletteHudView view = root.GetComponentInChildren<BuildPaletteHudView>(true);
                if (view == null)
                {
                    Debug.LogError(LogPrefix + "No BuildPaletteHudView in " + PrefabPath);
                    return;
                }

                SerializedObject serialized = new SerializedObject(view);
                SerializedProperty slots = serialized.FindProperty("_buildSlots");
                EnsureSlots(slots, RequiredSlots);
                EnsureTabs(serialized, view);
                serialized.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log(LogPrefix + "GameplayHud.prefab now has " + slots.arraySize + " build slots and 3 category tabs.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void EnsureSlots(SerializedProperty slots, int required)
        {
            if (slots.arraySize >= required)
            {
                return;
            }

            SerializedProperty template = slots.GetArrayElementAtIndex(slots.arraySize - 1);
            Button templateButton = template.FindPropertyRelative("_button").objectReferenceValue as Button;
            if (templateButton == null)
            {
                Debug.LogError(LogPrefix + "The last build slot has no button to copy.");
                return;
            }

            Transform parent = templateButton.transform.parent;
            while (slots.arraySize < required)
            {
                int index = slots.arraySize;
                GameObject copy = Object.Instantiate(templateButton.gameObject, parent);
                copy.name = "BuildSlot_" + index;
                slots.arraySize++;
                SerializedProperty entry = slots.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("_button").objectReferenceValue = copy.GetComponent<Button>();
                entry.FindPropertyRelative("_background").objectReferenceValue = copy.GetComponent<Image>();
                entry.FindPropertyRelative("_nameText").objectReferenceValue = FindText(copy, "NameText");
                entry.FindPropertyRelative("_costText").objectReferenceValue = FindText(copy, "CostText");
            }
        }

        private static void EnsureTabs(SerializedObject serialized, BuildPaletteHudView view)
        {
            SerializedProperty tabs = serialized.FindProperty("_categoryTabs");
            if (tabs.arraySize == CategoryNames.Length
                && tabs.GetArrayElementAtIndex(0).objectReferenceValue != null
                && tabs.GetArrayElementAtIndex(1).objectReferenceValue != null
                && tabs.GetArrayElementAtIndex(2).objectReferenceValue != null)
            {
                return; // уже собрано
            }

            SerializedProperty slots = serialized.FindProperty("_buildSlots");
            Button firstSlot = slots.GetArrayElementAtIndex(0).FindPropertyRelative("_button").objectReferenceValue as Button;
            if (firstSlot == null)
            {
                Debug.LogError(LogPrefix + "No first build slot to anchor the tab row.");
                return;
            }

            Transform hudRoot = firstSlot.transform.parent.parent;
            var rowObject = new GameObject("CategoryTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
            rowObject.transform.SetParent(hudRoot, false);
            RectTransform row = (RectTransform)rowObject.transform;
            row.anchorMin = new Vector2(0.5f, 0f);
            row.anchorMax = new Vector2(0.5f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.anchoredPosition = new Vector2(0f, 88f);

            HorizontalLayoutGroup layout = rowObject.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 6f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;

            ContentSizeFitter fitter = rowObject.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            if (font == null)
            {
                Debug.LogError(LogPrefix + "Missing font " + FontPath);
                return;
            }

            tabs.arraySize = CategoryNames.Length;
            SerializedProperty backgrounds = serialized.FindProperty("_categoryTabBackgrounds");
            backgrounds.arraySize = CategoryNames.Length;
            SerializedProperty labels = serialized.FindProperty("_categoryTabLabels");
            labels.arraySize = CategoryNames.Length;

            for (int i = 0; i < CategoryNames.Length; i++)
            {
                var tabObject = new GameObject(CategoryNames[i] + "Tab", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                tabObject.transform.SetParent(row, false);

                Image background = tabObject.GetComponent<Image>();
                background.color = InactiveTabColor;
                background.raycastTarget = true;

                Button button = tabObject.GetComponent<Button>();
                button.targetGraphic = background;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.transition = Selectable.Transition.None;

                LayoutElement element = tabObject.GetComponent<LayoutElement>();
                element.minWidth = 100f;
                element.preferredWidth = 100f;
                element.minHeight = 30f;
                element.preferredHeight = 30f;

                TMP_Text label = CreateLabel(tabObject.transform, CategoryNames[i], font);
                tabs.GetArrayElementAtIndex(i).objectReferenceValue = button;
                backgrounds.GetArrayElementAtIndex(i).objectReferenceValue = background;
                labels.GetArrayElementAtIndex(i).objectReferenceValue = label;
            }

            serialized.FindProperty("_activeTabColor").colorValue = ActiveTabColor;
            serialized.FindProperty("_inactiveTabColor").colorValue = InactiveTabColor;
        }

        private static TMP_Text CreateLabel(Transform parent, string text, TMP_FontAsset font)
        {
            var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(parent, false);
            TextMeshProUGUI label = labelObject.GetComponent<TextMeshProUGUI>();
            label.font = font;
            label.fontSize = 15f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = Color.white;
            label.raycastTarget = false;
            label.text = text;

            RectTransform rect = (RectTransform)labelObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return label;
        }

        private static TMP_Text FindText(GameObject root, string name)
        {
            TMP_Text[] texts = root.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].name == name)
                {
                    return texts[i];
                }
            }

            return null;
        }
    }
}
