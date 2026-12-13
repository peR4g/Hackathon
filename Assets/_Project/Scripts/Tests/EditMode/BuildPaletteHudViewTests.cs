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
        private static readonly Color ActiveTabTestColor = new Color(0.1f, 0.8f, 0.2f, 1f);
        private static readonly Color InactiveTabTestColor = new Color(0.3f, 0.3f, 0.3f, 1f);

        private BuildingTestWorld _world;
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();
        private BuildingPlacementView _placement;
        private TabRefs _backRefs;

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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);

            view.Initialize(palette, economy, placement);
            view.SelectCategory(BuildingCategory.Economy);

            Assert.That(slots[0].NameText.text, Is.EqualTo("[1] Farm"));
            Assert.That(slots[0].CostText.text, Is.EqualTo("Дерево 10"));
            Assert.That(slots[1].NameText.text, Is.EqualTo("[2] House"));
            Assert.That(slots[1].CostText.text, Is.EqualTo("Дерево 15, Еда 5"));
            Assert.That(slots[2].NameText.text, Is.EqualTo("[3] Basic"));
            Assert.That(slots[2].CostText.text, Is.EqualTo("Бесплатно"));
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);

            view.Initialize(palette, economy, placement);
            view.SelectCategory(BuildingCategory.Economy);

            Assert.That(slots[0].Root.activeSelf, Is.True);
            Assert.That(slots[1].Root.activeSelf, Is.True);
            for (int i = 2; i < slots.Length; i++)
            {
                Assert.That(slots[i].Root.activeSelf, Is.False, $"slot {i} should be hidden");
            }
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
            BuildPaletteHudView view = CreateHudView(1, out SlotRefs[] slots, out _, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _, omitDemolishButton: true);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _, omitSlotButtonAt: 0);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _, omitSlotCostTextAt: 0);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);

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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);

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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out _, out SlotRefs demolishSlot, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
            view.Initialize(palette, economy, placement);

            slots[1].Button.onClick.Invoke();

            Assert.That(placement.SelectedIndex, Is.EqualTo(1));
        }

        [Test]
        public void DemolishClick_TogglesDemolishMode()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out _, out SlotRefs demolishSlot, out _);
            view.Initialize(palette, economy, placement);

            demolishSlot.Button.onClick.Invoke();

            Assert.That(placement.IsDemolishMode, Is.True);
        }

        [Test]
        public void Dispose_RemovesClickListeners()
        {
            BuildingConfigBase[] palette = { _world.CreateBasicConfig("basic", "Basic") };
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out SlotRefs demolishSlot, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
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
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out SlotRefs demolishSlot, out _);
            view.Initialize(palette, economy, placement);
            view.Dispose();

            view.Initialize(palette, economy, placement);

            slots[0].Button.onClick.Invoke();
            Assert.That(placement.SelectedIndex, Is.EqualTo(0));

            demolishSlot.Button.onClick.Invoke();
            Assert.That(placement.IsDemolishMode, Is.True);
        }

        // ---------- Categories ----------

        [Test]
        public void Initialize_ShowsCategoryMenu()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out SlotRefs demolishSlot, out TabRefs[] tabs);

            view.Initialize(palette, economy, placement);

            Assert.That(view.IsCategoryMenu, Is.True);
            for (int i = 0; i < tabs.Length; i++)
            {
                Assert.That(tabs[i].Root.activeSelf, Is.True, $"tab {i} should be visible");
            }

            Assert.That(_backRefs.Root.activeSelf, Is.False);
            Assert.That(demolishSlot.Root.activeSelf, Is.True);
            for (int i = 0; i < slots.Length; i++)
            {
                Assert.That(slots[i].Root.activeSelf, Is.False, $"slot {i} should be hidden in the menu");
            }
        }

        [Test]
        public void SelectCategory_HidesTabsAndShowsBack()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out _, out SlotRefs demolishSlot, out TabRefs[] tabs);
            view.Initialize(palette, economy, placement);

            view.SelectCategory(BuildingCategory.Military);

            Assert.That(view.IsCategoryMenu, Is.False);
            for (int i = 0; i < tabs.Length; i++)
            {
                Assert.That(tabs[i].Root.activeSelf, Is.False, $"tab {i} should be hidden");
            }

            Assert.That(_backRefs.Root.activeSelf, Is.True);
            Assert.That(demolishSlot.Root.activeSelf, Is.True);
        }

        [Test]
        public void BackClick_ReturnsToMenuAndExitsMode()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out TabRefs[] tabs);
            view.Initialize(palette, economy, placement);
            view.SelectCategory(BuildingCategory.Military);
            slots[0].Button.onClick.Invoke();
            Assert.That(placement.SelectedIndex, Is.EqualTo(8));

            _backRefs.Button.onClick.Invoke();

            Assert.That(view.IsCategoryMenu, Is.True);
            Assert.That(placement.SelectedIndex, Is.EqualTo(-1));
            Assert.That(tabs[0].Root.activeSelf, Is.True);
            Assert.That(slots[0].Root.activeSelf, Is.False);
        }

        [Test]
        public void Initialize_MissingBackButton_LogsError()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _, omitBackButton: true);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_ShowsEconomySlotsOnly()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);

            view.Initialize(palette, economy, placement);
            view.SelectCategory(BuildingCategory.Economy);

            string[] expectedNames =
            {
                "Farm", "House", "Mill", "Church", "Mine", "LumberCamp", "Sawmill", "Smithy"
            };
            for (int i = 0; i < expectedNames.Length; i++)
            {
                Assert.That(slots[i].Root.activeSelf, Is.True, $"slot {i} should be visible");
                Assert.That(slots[i].NameText.text, Is.EqualTo($"[{i + 1}] {expectedNames[i]}"));
            }
        }

        [Test]
        public void SelectCategory_Military_RebindsThreeSlots()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
            view.Initialize(palette, economy, placement);

            view.SelectCategory(BuildingCategory.Military);

            Assert.That(placement.ActiveCategory, Is.EqualTo(BuildingCategory.Military));
            Assert.That(slots[0].Root.activeSelf, Is.True);
            Assert.That(slots[1].Root.activeSelf, Is.True);
            Assert.That(slots[2].Root.activeSelf, Is.True);
            Assert.That(slots[0].NameText.text, Is.EqualTo("[1] Barracks"));
            Assert.That(slots[1].NameText.text, Is.EqualTo("[2] RangedBarracks"));
            Assert.That(slots[2].NameText.text, Is.EqualTo("[3] Stable"));
            for (int i = 3; i < slots.Length; i++)
            {
                Assert.That(slots[i].Root.activeSelf, Is.False, $"slot {i} should be hidden");
            }
        }

        [Test]
        public void SelectCategory_Defense_RebindsThreeSlots()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
            view.Initialize(palette, economy, placement);

            view.SelectCategory(BuildingCategory.Defense);

            Assert.That(placement.ActiveCategory, Is.EqualTo(BuildingCategory.Defense));
            Assert.That(slots[0].Root.activeSelf, Is.True);
            Assert.That(slots[1].Root.activeSelf, Is.True);
            Assert.That(slots[2].Root.activeSelf, Is.True);
            Assert.That(slots[0].NameText.text, Is.EqualTo("[1] Watchtower"));
            Assert.That(slots[1].NameText.text, Is.EqualTo("[2] Trebuchet"));
            Assert.That(slots[2].NameText.text, Is.EqualTo("[3] Barricade"));
            for (int i = 3; i < slots.Length; i++)
            {
                Assert.That(slots[i].Root.activeSelf, Is.False, $"slot {i} should be hidden");
            }
        }

        [Test]
        public void SelectCategory_UpdatesTabColors()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out _, out _, out TabRefs[] tabs);
            view.Initialize(palette, economy, placement);

            view.SelectCategory(BuildingCategory.Military);

            Assert.That(tabs[0].Background.color, Is.EqualTo(view.InactiveTabColor));
            Assert.That(tabs[1].Background.color, Is.EqualTo(view.ActiveTabColor));
            Assert.That(tabs[2].Background.color, Is.EqualTo(view.InactiveTabColor));
        }

        [Test]
        public void SelectCategory_SameCategory_OpensListWithoutModeChange()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
            view.Initialize(palette, economy, placement);
            int modeChangedCount = 0;
            placement.ModeChanged += () => modeChangedCount++;

            view.SelectCategory(BuildingCategory.Economy);

            Assert.That(view.IsCategoryMenu, Is.False);
            Assert.That(placement.ActiveCategory, Is.EqualTo(BuildingCategory.Economy));
            Assert.That(slots[0].NameText.text, Is.EqualTo("[1] Farm"));
            Assert.That(modeChangedCount, Is.EqualTo(0));
        }

        [Test]
        public void SelectCategory_EmptyCategory_TabDisabled()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette(includeMilitary: false);
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out _, out _, out TabRefs[] tabs);

            view.Initialize(palette, economy, placement);

            Assert.That(tabs[0].Button.interactable, Is.True);
            Assert.That(tabs[1].Button.interactable, Is.False);
            Assert.That(tabs[2].Button.interactable, Is.True);
        }

        [Test]
        public void SlotClick_PassesGlobalIndex()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _);
            view.Initialize(palette, economy, placement);
            view.SelectCategory(BuildingCategory.Military);

            slots[0].Button.onClick.Invoke();

            Assert.That(placement.SelectedIndex, Is.EqualTo(8));
        }

        [Test]
        public void Dispose_RemovesTabAndSlotListeners()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out TabRefs[] tabs);
            view.Initialize(palette, economy, placement);

            view.Dispose();
            tabs[0].Button.onClick.Invoke();
            slots[0].Button.onClick.Invoke();

            Assert.That(placement.ActiveCategory, Is.EqualTo(BuildingCategory.Economy));
            Assert.That(placement.SelectedIndex, Is.EqualTo(-1));
        }

        [Test]
        public void Initialize_WithoutTabs_LogsErrorAndDoesNotBind()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(8, out SlotRefs[] slots, out _, out _, omitTabs: true);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_FewerThanEightSlots_LogsError()
        {
            BuildingConfigBase[] palette = CreateFullCategoryPalette();
            CreateServices(palette, out EconomySystem economy, out BuildingPlacementView placement);
            BuildPaletteHudView view = CreateHudView(7, out SlotRefs[] slots, out _, out _);
            slots[0].NameText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(palette, economy, placement);

            Assert.That(slots[0].NameText.text, Is.EqualTo("unset"));
        }

        // ---------- Helpers ----------

        private BuildingConfigBase[] CreateFullCategoryPalette(bool includeMilitary = true)
        {
            var palette = new List<BuildingConfigBase>
            {
                CreateCategorizedConfig("farm", "Farm", BuildingCategory.Economy),
                CreateCategorizedConfig("house", "House", BuildingCategory.Economy),
                CreateCategorizedConfig("mill", "Mill", BuildingCategory.Economy),
                CreateCategorizedConfig("church", "Church", BuildingCategory.Economy),
                CreateCategorizedConfig("mine", "Mine", BuildingCategory.Economy),
                CreateCategorizedConfig("lumber_camp", "LumberCamp", BuildingCategory.Economy),
                CreateCategorizedConfig("sawmill", "Sawmill", BuildingCategory.Economy),
                CreateCategorizedConfig("smithy", "Smithy", BuildingCategory.Economy)
            };

            if (includeMilitary)
            {
                palette.Add(CreateCategorizedConfig("barracks", "Barracks", BuildingCategory.Military));
                palette.Add(CreateCategorizedConfig("ranged_barracks", "RangedBarracks", BuildingCategory.Military));
                palette.Add(CreateCategorizedConfig("stable", "Stable", BuildingCategory.Military));
            }

            palette.Add(CreateCategorizedConfig("watchtower", "Watchtower", BuildingCategory.Defense));
            palette.Add(CreateCategorizedConfig("trebuchet", "Trebuchet", BuildingCategory.Defense));
            palette.Add(CreateCategorizedConfig("barricade", "Barricade", BuildingCategory.Defense));
            return palette.ToArray();
        }

        private BuildingConfigBase CreateCategorizedConfig(string id, string displayName, BuildingCategory category)
        {
            ResourceBuildingConfig config = _world.CreateResourceConfig(id, displayName, ResourceType.Food, 8);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_category").intValue = (int)category;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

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
            out TabRefs[] tabs,
            bool omitDemolishButton = false,
            int omitSlotButtonAt = -1,
            int omitSlotCostTextAt = -1,
            bool omitTabs = false,
            bool omitBackButton = false)
        {
            GameObject canvasRoot = _world.Track(new GameObject("CanvasRoot", typeof(RectTransform), typeof(Canvas)));
            BuildPaletteHudView view = canvasRoot.AddComponent<BuildPaletteHudView>();

            slots = new SlotRefs[slotCount];
            for (int i = 0; i < slotCount; i++)
            {
                slots[i] = CreateSlot($"BuildSlot_{i}", canvasRoot.transform);
            }

            demolishSlot = CreateSlot("DemolishButton", canvasRoot.transform);
            _backRefs = CreateTab("BackButton", canvasRoot.transform);

            int tabCount = omitTabs ? 0 : 3;
            tabs = new TabRefs[tabCount];
            for (int i = 0; i < tabCount; i++)
            {
                tabs[i] = CreateTab($"CategoryTab_{i}", canvasRoot.transform);
            }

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

            SerializedProperty tabsProperty = serialized.FindProperty("_categoryTabs");
            SerializedProperty tabBackgroundsProperty = serialized.FindProperty("_categoryTabBackgrounds");
            SerializedProperty tabLabelsProperty = serialized.FindProperty("_categoryTabLabels");
            tabsProperty.arraySize = tabCount;
            tabBackgroundsProperty.arraySize = tabCount;
            tabLabelsProperty.arraySize = tabCount;
            for (int i = 0; i < tabCount; i++)
            {
                tabsProperty.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i].Button;
                tabBackgroundsProperty.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i].Background;
                tabLabelsProperty.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i].Label;
            }

            serialized.FindProperty("_activeTabColor").colorValue = ActiveTabTestColor;
            serialized.FindProperty("_inactiveTabColor").colorValue = InactiveTabTestColor;
            serialized.FindProperty("_demolishButton").objectReferenceValue = omitDemolishButton ? null : demolishSlot.Button;
            serialized.FindProperty("_demolishBackground").objectReferenceValue = demolishSlot.Background;
            serialized.FindProperty("_backButton").objectReferenceValue = omitBackButton ? null : _backRefs.Button;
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

        private TabRefs CreateTab(string name, Transform parent)
        {
            GameObject root = _world.Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
            root.transform.SetParent(parent, false);
            Image background = root.GetComponent<Image>();
            Button button = root.GetComponent<Button>();

            GameObject labelObj = _world.Track(new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)));
            labelObj.transform.SetParent(root.transform, false);
            TMP_Text label = labelObj.GetComponent<TextMeshProUGUI>();

            return new TabRefs
            {
                Root = root,
                Button = button,
                Background = background,
                Label = label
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

        private struct TabRefs
        {
            public GameObject Root;
            public Button Button;
            public Image Background;
            public TMP_Text Label;
        }
    }
}
