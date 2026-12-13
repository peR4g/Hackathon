using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hackathon.UI
{
    /// <summary>
    /// Thin HUD view driving the pre-authored build palette: a category menu (Economy / Military /
    /// Defense / Demolish) and the building list of the selected category with a Back button.
    /// </summary>
    public sealed class BuildPaletteHudView : MonoBehaviour
    {
        private const int CategoryCount = 3;
        private const int MinBuildSlots = 8;
        private const int DigitKeyCount = 8;

        private static readonly string[] CategoryLabels = { "1  Экономика", "2  Военные", "3  Оборона" };

        [SerializeField] private BuildButtonSlot[] _buildSlots;
        [SerializeField] private Button _demolishButton;
        [SerializeField] private Image _demolishBackground;
        [SerializeField] private Button[] _categoryTabs;
        [SerializeField] private Image[] _categoryTabBackgrounds;
        [SerializeField] private TMP_Text[] _categoryTabLabels;
        [SerializeField] private Button _backButton;
        [SerializeField] private Color _activeTabColor = new Color(0.25f, 0.55f, 0.30f, 1f);
        [SerializeField] private Color _inactiveTabColor = new Color(0.22f, 0.25f, 0.30f, 0.95f);
        [SerializeField] private Color _normalColor = new Color(0.22f, 0.25f, 0.30f, 0.95f);
        [SerializeField] private Color _selectedColor = new Color(0.25f, 0.55f, 0.30f, 1f);
        [SerializeField] private Color _unaffordableColor = new Color(0.35f, 0.20f, 0.20f, 0.75f);

        private BuildingConfigBase[] _palette;
        private EconomySystem _economy;
        private BuildingPlacementView _placement;
        private BuildingCategory _activeCategory = BuildingCategory.Economy;
        private List<int>[] _categoryPaletteIndices;
        private UnityAction[] _slotClickActions;
        private UnityAction[] _tabClickActions;
        private UnityAction _backClickAction;
        private UnityAction _demolishClickAction;
        private bool _isCategoryMenu = true;
        private int _boundSlotCount;
        private bool _initialized;

        public Color NormalColor => _normalColor;

        public Color SelectedColor => _selectedColor;

        public Color UnaffordableColor => _unaffordableColor;

        public Color ActiveTabColor => _activeTabColor;

        public Color InactiveTabColor => _inactiveTabColor;

        public bool IsCategoryMenu => _isCategoryMenu;

        public void Initialize(BuildingConfigBase[] palette, EconomySystem economy, BuildingPlacementView placement)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)} is already initialized.");
                return;
            }

            if (palette == null || palette.Length == 0 || economy == null || placement == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: missing palette, economy or placement view.");
                return;
            }

            if (_demolishButton == null || _demolishBackground == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: missing demolish button or background.");
                return;
            }

            if (_backButton == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: missing back button.");
                return;
            }

            if (!TryValidateTabs(out string tabError))
            {
                GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: {tabError}");
                return;
            }

            if (_buildSlots == null || _buildSlots.Length < MinBuildSlots)
            {
                int slotCount = _buildSlots == null ? 0 : _buildSlots.Length;
                GameLog.Error(
                    LogCategory.UI,
                    $"{nameof(BuildPaletteHudView)}: pre-authored slot count ({slotCount}) is smaller than the required {MinBuildSlots}.");
                return;
            }

            for (int i = 0; i < palette.Length; i++)
            {
                if (palette[i] == null)
                {
                    GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: palette entry {i} is null.");
                    return;
                }
            }

            for (int i = 0; i < _buildSlots.Length; i++)
            {
                BuildButtonSlot slot = _buildSlots[i];
                if (slot.Button == null || slot.Background == null || slot.NameText == null || slot.CostText == null)
                {
                    GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: build slot {i} is missing UI references.");
                    return;
                }
            }

            var categoryPaletteIndices = new List<int>[CategoryCount];
            for (int i = 0; i < categoryPaletteIndices.Length; i++)
            {
                categoryPaletteIndices[i] = new List<int>();
            }

            for (int i = 0; i < palette.Length; i++)
            {
                BuildingCategory category = palette[i].Category;
                int categoryIndex = (int)category;
                if (!Enum.IsDefined(typeof(BuildingCategory), category) ||
                    categoryIndex < 0 ||
                    categoryIndex >= CategoryCount)
                {
                    GameLog.Error(
                        LogCategory.UI,
                        $"{nameof(BuildPaletteHudView)}: palette entry {i} has undefined category value {categoryIndex}.");
                    return;
                }

                categoryPaletteIndices[categoryIndex].Add(i);
            }

            if (!TryFindFirstNonEmptyCategory(categoryPaletteIndices, out BuildingCategory initialCategory))
            {
                GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: every building category is empty.");
                return;
            }

            _palette = palette;
            _economy = economy;
            _placement = placement;
            _categoryPaletteIndices = categoryPaletteIndices;
            _slotClickActions = new UnityAction[_buildSlots.Length];
            _tabClickActions = new UnityAction[CategoryCount];
            _activeCategory = initialCategory;
            _isCategoryMenu = true;
            _boundSlotCount = 0;

            SetCategoryLabels();
            BindVisibleSlots();
            ApplyMenuVisibility();
            UpdateTabVisuals();
            _placement.SetActiveCategory(initialCategory);

            _tabClickActions[0] = () => SelectCategory(BuildingCategory.Economy);
            _tabClickActions[1] = () => SelectCategory(BuildingCategory.Military);
            _tabClickActions[2] = () => SelectCategory(BuildingCategory.Defense);
            for (int i = 0; i < _categoryTabs.Length; i++)
            {
                _categoryTabs[i].onClick.AddListener(_tabClickActions[i]);
            }

            _backClickAction = ShowCategoryMenu;
            _backButton.onClick.AddListener(_backClickAction);

            _demolishClickAction = _placement.ToggleDemolishMode;
            _demolishButton.onClick.AddListener(_demolishClickAction);

            _economy.Changed += RefreshState;
            _placement.ModeChanged += RefreshState;
            _initialized = true;
            RefreshState();
        }

        /// <summary>Opens the building list of <paramref name="category"/>; the category menu stays one Back click away.</summary>
        public void SelectCategory(BuildingCategory category)
        {
            if (!_initialized)
            {
                return;
            }

            if (!Enum.IsDefined(typeof(BuildingCategory), category) ||
                (int)category < 0 ||
                (int)category >= CategoryCount)
            {
                GameLog.Error(
                    LogCategory.UI,
                    $"{nameof(BuildPaletteHudView)}: undefined category value {(int)category}.");
                return;
            }

            if (_activeCategory != category)
            {
                _activeCategory = category;
                _placement.SetActiveCategory(category);
            }
            else
            {
                _placement.ExitMode();
            }

            _isCategoryMenu = false;
            BindVisibleSlots();
            ApplyMenuVisibility();
            RefreshState();
        }

        /// <summary>Returns from the building list to the category menu and clears the placement mode.</summary>
        public void ShowCategoryMenu()
        {
            if (!_initialized)
            {
                return;
            }

            _placement.ExitMode();
            _isCategoryMenu = true;
            ApplyMenuVisibility();
            RefreshState();
        }

        /// <summary>Reads the palette hotkeys: 1..3 open a category in the menu, 1..8 pick a building, B toggles demolish.</summary>
        public void Tick()
        {
            if (!_initialized)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (keyboard.bKey.wasPressedThisFrame)
            {
                _placement.ToggleDemolishMode();
            }

            if (_isCategoryMenu)
            {
                for (int i = 0; i < CategoryCount; i++)
                {
                    if (IsCategoryDigitPressed(keyboard, i) && _categoryPaletteIndices[i].Count > 0)
                    {
                        SelectCategory((BuildingCategory)i);
                        break;
                    }
                }

                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                    _placement.StepCategory(shift ? -1 : 1);
                    _activeCategory = _placement.ActiveCategory;
                    BindVisibleSlots();
                    RefreshState();
                }

                return;
            }

            for (int i = 0; i < DigitKeyCount; i++)
            {
                if (IsDigitPressed(keyboard, i))
                {
                    _placement.SelectCategoryEntry(i);
                    break;
                }
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                bool shift = keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
                _placement.StepPalette(shift ? -1 : 1);
            }
        }

        public void Dispose()
        {
            if (_buildSlots != null && _slotClickActions != null)
            {
                int count = Mathf.Min(_buildSlots.Length, _slotClickActions.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_buildSlots[i].Button != null && _slotClickActions[i] != null)
                    {
                        _buildSlots[i].Button.onClick.RemoveListener(_slotClickActions[i]);
                    }
                }
            }

            if (_categoryTabs != null && _tabClickActions != null)
            {
                int count = Mathf.Min(_categoryTabs.Length, _tabClickActions.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_categoryTabs[i] != null && _tabClickActions[i] != null)
                    {
                        _categoryTabs[i].onClick.RemoveListener(_tabClickActions[i]);
                    }
                }
            }

            if (_backButton != null && _backClickAction != null)
            {
                _backButton.onClick.RemoveListener(_backClickAction);
            }

            if (_demolishButton != null && _demolishClickAction != null)
            {
                _demolishButton.onClick.RemoveListener(_demolishClickAction);
            }

            if (_economy != null)
            {
                _economy.Changed -= RefreshState;
                _economy = null;
            }

            if (_placement != null)
            {
                _placement.ModeChanged -= RefreshState;
                _placement = null;
            }

            _palette = null;
            _slotClickActions = null;
            _tabClickActions = null;
            _activeCategory = BuildingCategory.Economy;
            _isCategoryMenu = true;
            _boundSlotCount = 0;
            ClearCategoryPaletteIndices();
            _backClickAction = null;
            _demolishClickAction = null;
            _initialized = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void RefreshState()
        {
            if (!_initialized || _palette == null || _economy == null || _placement == null || _categoryPaletteIndices == null)
            {
                return;
            }

            UpdateTabVisuals();

            List<int> visibleIndices = _categoryPaletteIndices[(int)_activeCategory];
            int boundCount = Mathf.Min(visibleIndices.Count, _buildSlots.Length);
            for (int i = 0; i < boundCount; i++)
            {
                int globalIndex = visibleIndices[i];
                BuildButtonSlot slot = _buildSlots[i];
                bool selected = _placement.SelectedIndex == globalIndex;
                bool affordable = _economy.CanAfford(_palette[globalIndex].BuildCost);

                slot.Button.interactable = selected || affordable;
                slot.Background.color = selected
                    ? _selectedColor
                    : (affordable ? _normalColor : _unaffordableColor);
            }

            _demolishButton.interactable = true;
            _demolishBackground.color = _placement.IsDemolishMode ? _selectedColor : _normalColor;
        }

        /// <summary>Rebinds the slots to the active category and hides the slots it does not need.</summary>
        private void BindVisibleSlots()
        {
            if (_palette == null || _categoryPaletteIndices == null || _buildSlots == null || _slotClickActions == null)
            {
                return;
            }

            for (int i = 0; i < _buildSlots.Length; i++)
            {
                if (_buildSlots[i].Button != null && _slotClickActions[i] != null)
                {
                    _buildSlots[i].Button.onClick.RemoveListener(_slotClickActions[i]);
                    _slotClickActions[i] = null;
                }
            }

            List<int> visibleIndices = _categoryPaletteIndices[(int)_activeCategory];
            _boundSlotCount = Mathf.Min(visibleIndices.Count, _buildSlots.Length);
            for (int i = 0; i < _boundSlotCount; i++)
            {
                int globalIndex = visibleIndices[i];
                BuildButtonSlot slot = _buildSlots[i];
                BuildingConfigBase config = _palette[globalIndex];

                slot.NameText.text = $"[{GetKeyLabel(i)}] {config.DisplayName}";
                slot.CostText.text = FormatCost(config.BuildCost);

                int capturedIndex = globalIndex;
                UnityAction action = () => _placement.SelectPaletteIndex(capturedIndex);
                _slotClickActions[i] = action;
                slot.Button.onClick.AddListener(action);
            }
        }

        /// <summary>Shows the category menu or the building list; Demolish stays visible on both.</summary>
        private void ApplyMenuVisibility()
        {
            for (int i = 0; i < CategoryCount; i++)
            {
                if (_categoryTabs != null && i < _categoryTabs.Length && _categoryTabs[i] != null)
                {
                    _categoryTabs[i].gameObject.SetActive(_isCategoryMenu);
                }
            }

            if (_backButton != null)
            {
                _backButton.gameObject.SetActive(!_isCategoryMenu);
            }

            if (_buildSlots == null)
            {
                return;
            }

            for (int i = 0; i < _buildSlots.Length; i++)
            {
                _buildSlots[i].Button.gameObject.SetActive(!_isCategoryMenu && i < _boundSlotCount);
            }
        }

        private void UpdateTabVisuals()
        {
            if (_categoryTabs == null || _categoryTabBackgrounds == null || _categoryPaletteIndices == null)
            {
                return;
            }

            for (int i = 0; i < CategoryCount; i++)
            {
                _categoryTabs[i].interactable = _categoryPaletteIndices[i].Count > 0;
                _categoryTabBackgrounds[i].color = (BuildingCategory)i == _activeCategory
                    ? _activeTabColor
                    : _inactiveTabColor;
            }
        }

        private void SetCategoryLabels()
        {
            if (_categoryTabLabels == null || _categoryTabLabels.Length != CategoryCount)
            {
                return;
            }

            for (int i = 0; i < CategoryCount; i++)
            {
                if (_categoryTabLabels[i] != null)
                {
                    _categoryTabLabels[i].text = CategoryLabels[i];
                }
            }
        }

        private static bool TryFindFirstNonEmptyCategory(List<int>[] categoryPaletteIndices, out BuildingCategory category)
        {
            for (int i = 0; i < categoryPaletteIndices.Length; i++)
            {
                if (categoryPaletteIndices[i].Count > 0)
                {
                    category = (BuildingCategory)i;
                    return true;
                }
            }

            category = BuildingCategory.Economy;
            return false;
        }

        private void ClearCategoryPaletteIndices()
        {
            if (_categoryPaletteIndices == null)
            {
                return;
            }

            for (int i = 0; i < _categoryPaletteIndices.Length; i++)
            {
                _categoryPaletteIndices[i].Clear();
            }

            _categoryPaletteIndices = null;
        }

        private bool TryValidateTabs(out string error)
        {
            if (_categoryTabs == null || _categoryTabs.Length != CategoryCount)
            {
                int tabCount = _categoryTabs == null ? 0 : _categoryTabs.Length;
                error = $"expected exactly {CategoryCount} category tabs (got {tabCount}).";
                return false;
            }

            if (_categoryTabBackgrounds == null || _categoryTabBackgrounds.Length != CategoryCount)
            {
                int backgroundCount = _categoryTabBackgrounds == null ? 0 : _categoryTabBackgrounds.Length;
                error = $"expected exactly {CategoryCount} category tab backgrounds (got {backgroundCount}).";
                return false;
            }

            if (_categoryTabLabels != null && _categoryTabLabels.Length != 0 && _categoryTabLabels.Length != CategoryCount)
            {
                error = $"category tab labels must be empty or have exactly {CategoryCount} entries (got {_categoryTabLabels.Length}).";
                return false;
            }

            for (int i = 0; i < CategoryCount; i++)
            {
                if (_categoryTabs[i] == null)
                {
                    error = $"category tab {i} is null.";
                    return false;
                }

                if (_categoryTabBackgrounds[i] == null)
                {
                    error = $"category tab background {i} is null.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static bool IsCategoryDigitPressed(Keyboard keyboard, int index)
        {
            switch (index)
            {
                case 0:
                    return keyboard.digit1Key.wasPressedThisFrame;
                case 1:
                    return keyboard.digit2Key.wasPressedThisFrame;
                case 2:
                    return keyboard.digit3Key.wasPressedThisFrame;
                default:
                    return false;
            }
        }

        private static bool IsDigitPressed(Keyboard keyboard, int localIndex)
        {
            switch (localIndex)
            {
                case 0:
                    return keyboard.digit1Key.wasPressedThisFrame;
                case 1:
                    return keyboard.digit2Key.wasPressedThisFrame;
                case 2:
                    return keyboard.digit3Key.wasPressedThisFrame;
                case 3:
                    return keyboard.digit4Key.wasPressedThisFrame;
                case 4:
                    return keyboard.digit5Key.wasPressedThisFrame;
                case 5:
                    return keyboard.digit6Key.wasPressedThisFrame;
                case 6:
                    return keyboard.digit7Key.wasPressedThisFrame;
                case 7:
                    return keyboard.digit8Key.wasPressedThisFrame;
                default:
                    return false;
            }
        }

        private static string GetKeyLabel(int index)
        {
            return index == 9 ? "0" : (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatCost(IReadOnlyList<ResourceAmount> costs)
        {
            if (costs == null || costs.Count == 0)
            {
                return "Бесплатно";
            }

            var builder = new StringBuilder();
            for (int i = 0; i < costs.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(ResourceDisplayNames.Get(costs[i].Type));
                builder.Append(' ');
                builder.Append(costs[i].Amount.ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }
    }
}
