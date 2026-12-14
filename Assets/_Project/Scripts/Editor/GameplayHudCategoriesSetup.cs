using Hackathon.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Editor
{
    // Собирает нижнюю панель GameplayHud как двухуровневое меню: категории (Экономика / Военные /
    // Оборона) + Снос, а внутри категории — кнопка «Назад», слоты зданий и тот же Снос.
    // Повторный запуск идемпотентен: существующие вкладки переиспользуются.
    public static class GameplayHudCategoriesSetup
    {
        private const string LogPrefix = "[GameplayHudCategoriesSetup] ";
        private const string PrefabPath = "Assets/_Project/UI/Prefabs/GameplayHud.prefab";
        private const int RequiredSlots = 8;

        private const float CategoryWidth = 185f;
        private const float BackWidth = 120f;
        private const float ButtonHeight = 72f;
        private const float BarSpacing = 8f;

        private static readonly string[] CategoryNames = { "EconomyTab", "MilitaryTab", "DefenseTab" };
        private static readonly string[] CategoryLabels = { "1  Экономика", "2  Военные", "3  Оборона" };

        private static readonly Color ActiveTabColor = new Color(0.25f, 0.55f, 0.3f, 1f);
        private static readonly Color InactiveTabColor = new Color(0.22f, 0.25f, 0.3f, 0.95f);

        [MenuItem("Hackathon/UI - Rebuild Build Menu (Categories)")]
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
                if (slots == null || slots.arraySize < RequiredSlots)
                {
                    Debug.LogError(LogPrefix + "Expected at least " + RequiredSlots + " build slots.");
                    return;
                }

                Button firstSlot = slots.GetArrayElementAtIndex(0).FindPropertyRelative("_button").objectReferenceValue as Button;
                if (firstSlot == null)
                {
                    Debug.LogError(LogPrefix + "The first build slot has no button.");
                    return;
                }

                Transform bar = firstSlot.transform.parent;
                Button[] tabs = EnsureTabs(serialized, root, bar);
                Button back = EnsureBackButton(serialized, bar, firstSlot);
                if (tabs == null || back == null)
                {
                    return;
                }

                HorizontalLayoutGroup layout = bar.GetComponent<HorizontalLayoutGroup>();
                if (layout != null)
                {
                    layout.spacing = BarSpacing;
                }

                LabelDemolish(serialized);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                OrderChildren(bar, tabs, back, slots);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log(LogPrefix + "GameplayHud.prefab: category menu + back button + " + slots.arraySize + " slots.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Button[] EnsureTabs(SerializedObject serialized, GameObject root, Transform bar)
        {
            SerializedProperty tabsProperty = serialized.FindProperty("_categoryTabs");
            if (tabsProperty.arraySize != CategoryNames.Length)
            {
                Debug.LogError(LogPrefix + "Expected exactly " + CategoryNames.Length + " category tabs.");
                return null;
            }

            Transform row = root.transform.Find("CategoryTabs");
            var tabs = new Button[CategoryNames.Length];
            for (int i = 0; i < CategoryNames.Length; i++)
            {
                Button button = tabsProperty.GetArrayElementAtIndex(i).objectReferenceValue as Button;
                if (button == null && row != null)
                {
                    Transform tabTransform = row.Find(CategoryNames[i]);
                    if (tabTransform != null)
                    {
                        button = tabTransform.GetComponent<Button>();
                    }
                }

                if (button == null)
                {
                    Debug.LogError(LogPrefix + "Missing category tab " + CategoryNames[i] + ".");
                    return null;
                }

                if (button.transform.parent != bar)
                {
                    button.transform.SetParent(bar, false);
                }

                var rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(CategoryWidth, ButtonHeight);
                LayoutElement element = button.GetComponent<LayoutElement>();
                if (element != null)
                {
                    Object.DestroyImmediate(element);
                }

                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label == null)
                {
                    Debug.LogError(LogPrefix + "Category tab " + CategoryNames[i] + " has no label.");
                    return null;
                }

                label.text = CategoryLabels[i];
                label.fontSize = 20f;
                label.alignment = TextAlignmentOptions.Center;
                tabs[i] = button;
            }

            if (row != null)
            {
                Object.DestroyImmediate(row.gameObject);
            }

            return tabs;
        }

        private static Button EnsureBackButton(SerializedObject serialized, Transform bar, Button firstSlot)
        {
            Transform existing = bar.Find("BackButton");
            Button back;
            if (existing != null)
            {
                back = existing.GetComponent<Button>();
            }
            else
            {
                GameObject copy = Object.Instantiate(firstSlot.gameObject, bar);
                copy.name = "BackButton";
                back = copy.GetComponent<Button>();
            }

            if (back == null)
            {
                Debug.LogError(LogPrefix + "Back button is missing a Button component.");
                return null;
            }

            var rect = (RectTransform)back.transform;
            rect.sizeDelta = new Vector2(BackWidth, ButtonHeight);

            TMP_Text[] texts = back.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].name == "NameText")
                {
                    texts[i].text = "← Назад";
                    texts[i].fontSize = 20f;
                }
                else if (texts[i].name == "CostText")
                {
                    texts[i].text = string.Empty;
                }
            }

            serialized.FindProperty("_backButton").objectReferenceValue = back;
            return back;
        }

        private static void LabelDemolish(SerializedObject serialized)
        {
            Button demolish = serialized.FindProperty("_demolishButton").objectReferenceValue as Button;
            if (demolish == null)
            {
                Debug.LogError(LogPrefix + "No demolish button wired.");
                return;
            }

            TMP_Text label = demolish.GetComponentInChildren<TMP_Text>(true);
            if (label == null)
            {
                Debug.LogError(LogPrefix + "Demolish button has no label.");
                return;
            }

            label.text = "Снос  [B]";
            label.fontSize = 20f;
        }

        private static void OrderChildren(Transform bar, Button[] tabs, Button back, SerializedProperty slots)
        {
            int index = 0;
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].transform.SetSiblingIndex(index++);
            }

            back.transform.SetSiblingIndex(index++);

            for (int i = 0; i < slots.arraySize; i++)
            {
                Button slot = slots.GetArrayElementAtIndex(i).FindPropertyRelative("_button").objectReferenceValue as Button;
                if (slot != null)
                {
                    slot.transform.SetSiblingIndex(index++);
                }
            }

            Button demolish = bar.Find("DemolishButton") != null
                ? bar.Find("DemolishButton").GetComponent<Button>()
                : null;
            if (demolish != null)
            {
                demolish.transform.SetSiblingIndex(index);
            }
        }
    }
}
