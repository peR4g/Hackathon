using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hackathon.Tests.EditMode
{
    public sealed class BuildPaletteHudViewTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private BuildingTestWorld _world;
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();
        private BuildingPlacementView _placement;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            if (_placement != null)
            {
                _placement.Dispose();
                _placement = null;
            }

            for (int i = _economies.Count - 1; i >= 0; i--)
            {
                if (_economies[i] != null)
                {
                    _economies[i].Dispose();
                }
            }

            _economies.Clear();

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }
        }

        [Test]
        public void Initialize_LabelsSlotsWithKeyNameAndCostIncludingFree()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig(
                    "farm",
                    "Farm",
                    ResourceType.Food,
                    8,
                    new[] { new ResourceAmount(ResourceType.Wood, 10) }),
                _world.CreateResourceConfig(
                    "house",
                    "House",
                    ResourceType.People,
                    5,
                    new[] { new ResourceAmount(ResourceType.Wood, 15), new ResourceAmount(ResourceType.Food, 5) }),
                _world.CreateBasicConfig("basic", "Basic")
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement, new ResourceAmount(ResourceType.Wood, 50));
            BuildPaletteHudView view = CreateHudView(3, out SlotRefs[] slots, out _);

            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("[1] Farm"));
            Assert.That(slots[0].CostText.text, Is.EqualTo("Wood 10"));
            Assert.That(slots[1].NameText.text, Is.EqualTo("[2] House"));
            Assert.That(slots[1].CostText.text, Is.EqualTo("Wood 15, Food 5"));
            Assert.That(slots[2].NameText.text, Is.EqualTo("[3] Basic"));
            Assert.That(slots[2].CostText.text, Is.EqualTo("Free"));
        }

        [Test]
        public void Initialize_HidesSurplusSlots()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8),
                _world.CreateBasicConfig("basic", "Basic")
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(4, out SlotRefs[] slots, out _);

            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].Root.activeSelf, Is.True);
            Assert.That(slots[1].Root.activeSelf, Is.True);
            Assert.That(slots[2].Root.activeSelf, Is.False);
            Assert.That(slots[3].Root.activeSelf, Is.False);
        }

        [Test]
        public void Initialize_FewerSlotsThanPalette_LogsErrorAndStops()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8),
                _world.CreateBasicConfig("basic", "Basic")
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_NullEconomy_LogsError()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out _, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, null, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_NullPlacement_LogsError()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out _);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, null);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_MissingDemolishButton_LogsError()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _, omitDemolishButton: true);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_MissingSlotButton_LogsError()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _, omitSlotButtonAt: 0);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_MissingSlotCostText_LogsError()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _, omitSlotCostTextAt: 0);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void RefreshState_UnaffordableSlot_IsDisabledAndColored()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig(
                    "farm",
                    "Farm",
                    ResourceType.Food,
                    8,
                    new[] { new ResourceAmount(ResourceType.Wood, 10) })
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement, new ResourceAmount(ResourceType.Wood, 9));
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);

            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].Button.interactable, Is.False);
            Assert.That(slots[0].Background.color, Is.EqualTo(view.UnaffordableColor));
        }

        [Test]
        public void RefreshState_AffordableSlot_IsEnabledAndNormalColored()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig(
                    "farm",
                    "Farm",
                    ResourceType.Food,
                    8,
                    new[] { new ResourceAmount(ResourceType.Wood, 10) })
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement, new ResourceAmount(ResourceType.Wood, 10));
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);

            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].Button.interactable, Is.True);
            Assert.That(slots[0].Background.color, Is.EqualTo(view.NormalColor));
        }

        [Test]
        public void RefreshState_SelectedSlotTurnedUnaffordable_StaysInteractableWithSelectedColor()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig(
                    "farm",
                    "Farm",
                    ResourceType.Food,
                    8,
                    new[] { new ResourceAmount(ResourceType.Wood, 10) })
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement, new ResourceAmount(ResourceType.Wood, 15));
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);
            view.Initialize(palette, economy, placement);

            placement.SelectPaletteIndex(0);
            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Wood, 6) }), Is.True);

            Assert.That(slots[0].Button.interactable, Is.True);
            Assert.That(slots[0].Background.color, Is.EqualTo(view.SelectedColor));
        }

        [Test]
        public void RefreshState_DemolishMode_ColorsDemolishButtonSelected()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out _, out SlotRefs demolishSlot);
            view.Initialize(palette, economy, placement);

            Assert.That(demolishSlot.Button.interactable, Is.True);
            Assert.That(demolishSlot.Background.color, Is.EqualTo(view.NormalColor));

            placement.ToggleDemolishMode();

            Assert.That(demolishSlot.Button.interactable, Is.True);
            Assert.That(demolishSlot.Background.color, Is.EqualTo(view.SelectedColor));
        }

        [Test]
        public void SlotClick_CallsSelectPaletteIndex()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8),
                _world.CreateBasicConfig("basic", "Basic")
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(2, out SlotRefs[] slots, out _);
            view.Initialize(palette, economy, placement);

            slots[1].Button.onClick.Invoke();

            Assert.That(placement.SelectedIndex, Is.EqualTo(1));
        }

        [Test]
        public void DemolishClick_TogglesDemolishMode()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out _, out SlotRefs demolishSlot);
            view.Initialize(palette, economy, placement);

            demolishSlot.Button.onClick.Invoke();

            Assert.That(placement.IsDemolishMode, Is.True);
        }

        [Test]
        public void Dispose_RemovesClickListeners()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out SlotRefs demolishSlot);
            view.Initialize(palette, economy, placement);

            view.Dispose();
            slots[0].Button.onClick.Invoke();
            demolishSlot.Button.onClick.Invoke();

            Assert.That(placement.SelectedIndex, Is.EqualTo(-1));
            Assert.That(placement.IsDemolishMode, Is.False);
        }

        [Test]
        public void Dispose_UnsubscribesFromEconomyAndPlacementEvents()
        {
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig(
                    "farm",
                    "Farm",
                    ResourceType.Food,
                    8,
                    new[] { new ResourceAmount(ResourceType.Wood, 10) })
            };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement, new ResourceAmount(ResourceType.Wood, 15));
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _);
            view.Initialize(palette, economy, placement);

            view.Dispose();

            FieldInfo economyChangedField = typeof(EconomySystem).GetField(
                "Changed",
                BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo placementModeField = typeof(BuildingPlacementView).GetField(
                "ModeChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(economyChangedField.GetValue(economy), Is.Null);
            Assert.That(placementModeField.GetValue(placement), Is.Null);

            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Wood, 10) }), Is.True);
            placement.SelectPaletteIndex(0);
            Assert.That(slots[0].Background.color, Is.EqualTo(view.NormalColor));
        }

        [Test]
        public void Initialize_AfterDispose_LeavesSingleListenerPerButton()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out SlotRefs demolishSlot);
            view.Initialize(palette, economy, placement);
            view.Dispose();

            view.Initialize(palette, economy, placement);

            slots[0].Button.onClick.Invoke();
            Assert.That(placement.SelectedIndex, Is.EqualTo(0));

            demolishSlot.Button.onClick.Invoke();
            Assert.That(placement.IsDemolishMode, Is.True);
        }

        // ---------- Helpers ----------

        private void CreateServices(
            BuildingConfigBase[] palette,
            out EconomySystem economy,
            out BuildingPlacementView placement,
            params ResourceAmount[] startingResources)
        {
            EconomyConfig config = _world.CreateEconomyConfig(5f, startingResources);
            economy = new EconomySystem(config);
            _economies.Add(economy);
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);

            GameObject placementHost = _world.Track(new GameObject("BuildingPlacementViewHost"));
            placement = placementHost.AddComponent<BuildingPlacementView>();
            placement.Initialize(_world.Grid, _world.Selection, buildings, palette);
            _placement = placement;
        }

        private BuildPaletteHudView CreateHudView(
            int slotCount,
            out SlotRefs[] slots,
            out SlotRefs demolishSlot,
            bool omitDemolishButton = false,
            int omitSlotButtonAt = -1,
            int omitSlotCostTextAt = -1)
        {
            GameObject canvasRoot = _world.Track(new GameObject("CanvasRoot", typeof(RectTransform), typeof(Canvas)));
            BuildPaletteHudView view = canvasRoot.AddComponent<BuildPaletteHudView>();

            slots = new SlotRefs[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                slots[i] = CreateSlot($"BuildSlot_{i}", canvasRoot.transform);
            }

            demolishSlot = CreateSlot("DemolishButton", canvasRoot.transform);

            SerializedObject serialized = new SerializedObject(view);
            SerializedProperty buildSlotsProperty = serialized.FindProperty("_buildSlots");
            buildSlotsProperty.arraySize = slotCount;
            for (int i = 0; i < slotCount; i++)
            {
                SerializedProperty element = buildSlotsProperty.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_button").objectReferenceValue = i == omitSlotButtonAt ? null : slots[i].Button;
                element.FindPropertyRelative("_background").objectReferenceValue = slots[i].Background;
                element.FindPropertyRelative("_nameText").objectReferenceValue = slots[i].NameText;
                element.FindPropertyRelative("_costText").objectReferenceValue = i == omitSlotCostTextAt ? null : slots[i].CostText;
            }

            serialized.FindProperty("_demolishButton").objectReferenceValue = omitDemolishButton ? null : demolishSlot.Button;
            serialized.FindProperty("_demolishBackground").objectReferenceValue = demolishSlot.Background;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return view;
        }

        private SlotRefs CreateSlot(string name, Transform parent)
        {
            GameObject root = _world.Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
            root.transform.SetParent(parent, false);
            Image background = root.GetComponent<Image>();
            Button button = root.GetComponent<Button>();

            GameObject nameObj = _world.Track(new GameObject("NameText", typeof(RectTransform), typeof(TextMeshProUGUI)));
            nameObj.transform.SetParent(root.transform, false);
            TMP_Text nameText = nameObj.GetComponent<TextMeshProUGUI>();

            GameObject costObj = _world.Track(new GameObject("CostText", typeof(RectTransform), typeof(TextMeshProUGUI)));
            costObj.transform.SetParent(root.transform, false);
            TMP_Text costText = costObj.GetComponent<TextMeshProUGUI>();

            return new SlotRefs
            {
                Root = root,
                Button = button,
                Background = background,
                NameText = nameText,
                CostText = costText
            };
        }

        private struct SlotRefs
        {
            public GameObject Root;
            public Button Button;
            public Image Background;
            public TMP_Text NameText;
            public TMP_Text CostText;
        }
    }
}
