using System;
using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Hackathon.Buildings
{
    /// <summary>Thin input adapter for build mode, placement and demolition in the test scene.</summary>
    public sealed class BuildingPlacementView : MonoBehaviour
    {
        public const float ClearClickMaxPixels = 5f;

        private const int CategoryValueCount = 3;
        private const int DigitKeyCount = 8;

        private GridSystem _grid;
        private GridSelectionService _selection;
        private BuildingSystem _buildingSystem;
        private BuildingConfigBase[] _palette;
        private BuildingCategory _activeCategory = BuildingCategory.Economy;
        private int[] _categoryIndices;
        private int _categoryCount;
        private int _selectedIndex = -1;
        private bool _isDemolishMode;
        private bool _initialized;
        private Vector2 _rightPressPosition;
        private bool _rightPressActive;

        public event Action ModeChanged;

        public int SelectedIndex => _selectedIndex;

        public BuildingCategory ActiveCategory => _activeCategory;

        public bool IsDemolishMode => _isDemolishMode;

        public void Initialize(
            GridSystem grid,
            GridSelectionService selection,
            BuildingSystem buildingSystem,
            BuildingConfigBase[] palette)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(BuildingPlacementView)} is already initialized.");
                return;
            }

            if (grid == null || selection == null || buildingSystem == null)
            {
                FailInitialize($"{nameof(BuildingPlacementView)}: missing grid, selection or building system.");
                return;
            }

            if (palette == null || palette.Length == 0)
            {
                FailInitialize($"{nameof(BuildingPlacementView)}: building palette is empty.");
                return;
            }

            var uniqueIds = new HashSet<string>();
            for (int i = 0; i < palette.Length; i++)
            {
                BuildingConfigBase config = palette[i];
                if (config == null)
                {
                    FailInitialize($"{nameof(BuildingPlacementView)}: palette entry {i} is null.");
                    return;
                }

                if (!config.TryValidate(out string error))
                {
                    FailInitialize($"{nameof(BuildingPlacementView)}: palette entry {i} is invalid: {error}");
                    return;
                }

                if (config.Footprint != Vector2Int.one)
                {
                    FailInitialize(
                        $"{nameof(BuildingPlacementView)}: palette entry {i} '{config.Id}' has footprint {config.Footprint}; only 1x1 buildings are placeable.");
                    return;
                }

                if (!uniqueIds.Add(config.Id))
                {
                    FailInitialize($"{nameof(BuildingPlacementView)}: duplicate palette id '{config.Id}'.");
                    return;
                }
            }

            _grid = grid;
            _selection = selection;
            _buildingSystem = buildingSystem;
            _palette = palette;
            _categoryIndices = new int[palette.Length];
            RebuildCategoryIndices();
            _initialized = true;
        }

        public void Tick()
        {
            if (!_initialized)
            {
                return;
            }

            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Keyboard keyboard = Keyboard.current;
            Mouse mouse = Mouse.current;
            if (keyboard == null && mouse == null)
            {
                _rightPressActive = false;
                return;
            }

            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                {
                    ExitMode();
                }

                for (int i = 0; i < DigitKeyCount; i++)
                {
                    if (IsDigitPressed(keyboard, i))
                    {
                        SelectCategoryEntry(i);
                    }
                }

                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    StepCategory(keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? -1 : 1);
                }

                if (keyboard.xKey.wasPressedThisFrame)
                {
                    DemolishAtTarget();
                }
            }

            if (mouse == null || overUi)
            {
                _rightPressActive = false;
                return;
            }

            if (mouse.rightButton.wasPressedThisFrame)
            {
                _rightPressPosition = mouse.position.ReadValue();
                _rightPressActive = true;
            }

            if (_rightPressActive && mouse.rightButton.wasReleasedThisFrame)
            {
                if ((mouse.position.ReadValue() - _rightPressPosition).sqrMagnitude <=
                    ClearClickMaxPixels * ClearClickMaxPixels)
                {
                    ExitMode();
                }

                _rightPressActive = false;
            }

            if (!mouse.leftButton.wasPressedThisFrame || !_selection.HoveredCell.HasValue)
            {
                return;
            }

            Vector2Int cell = _selection.HoveredCell.Value;
            if (_isDemolishMode)
            {
                if (!_buildingSystem.TryDemolish(cell))
                {
                    GameLog.Info(
                        LogCategory.Gameplay,
                        $"{nameof(BuildingPlacementView)}: demolition at {cell} was rejected.");
                }

                return;
            }

            if (_selectedIndex < 0)
            {
                return;
            }

            BuildingConfigBase config = _palette[_selectedIndex];
            if (!_grid.CanBuildAt(cell))
            {
                GameLog.Info(
                    LogCategory.Gameplay,
                    $"{nameof(BuildingPlacementView)}: cell {cell} is not buildable for '{config.Id}'.");
                return;
            }

            if (!_buildingSystem.TryPlace(config, cell, out _))
            {
                GameLog.Info(
                    LogCategory.Gameplay,
                    $"{nameof(BuildingPlacementView)}: placement of '{config.Id}' at {cell} was rejected.");
            }
        }

        public void SelectPaletteIndex(int index)
        {
            if (!_initialized || _palette == null || index < 0 || index >= _palette.Length)
            {
                return;
            }

            if (_selectedIndex == index && !_isDemolishMode)
            {
                SetMode(-1, false);
                return;
            }

            SetMode(index, false);
        }

        /// <summary>
        /// Selects the entry at <paramref name="index"/> inside the active category. Digit hotkeys use this;
        /// global palette indices stay available through <see cref="SelectPaletteIndex"/>.
        /// </summary>
        public void SelectCategoryEntry(int index)
        {
            if (!_initialized || index < 0 || index >= _categoryCount)
            {
                return;
            }

            SelectPaletteIndex(_categoryIndices[index]);
        }

        /// <summary>
        /// Switches the active category, exits any active build/demolish mode and raises <see cref="ModeChanged"/> once.
        /// Undefined categories are rejected with an error log.
        /// </summary>
        public void SetActiveCategory(BuildingCategory category)
        {
            if (!_initialized)
            {
                return;
            }

            if (!Enum.IsDefined(typeof(BuildingCategory), category))
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(BuildingPlacementView)}: undefined category value {(int)category}.");
                return;
            }

            if (_activeCategory == category)
            {
                return;
            }

            _activeCategory = category;
            RebuildCategoryIndices();
            _selectedIndex = -1;
            _isDemolishMode = false;
            ModeChanged?.Invoke();
        }

        /// <summary>
        /// Cycles the active category with wrap-around, skipping empty categories. Tab and Shift+Tab use this.
        /// </summary>
        public void StepCategory(int step)
        {
            if (!_initialized || step == 0)
            {
                return;
            }

            int direction = step > 0 ? 1 : -1;
            int start = (int)_activeCategory;
            for (int offset = 1; offset <= CategoryValueCount; offset++)
            {
                int value = ((start + direction * offset) % CategoryValueCount + CategoryValueCount) % CategoryValueCount;
                var candidate = (BuildingCategory)value;
                if (!HasCategoryEntries(candidate))
                {
                    continue;
                }

                SetActiveCategory(candidate);
                return;
            }
        }

        /// <summary>
        /// Steps forward or backward through the active category with wrap-around. From idle (or when the
        /// selection belongs to another category) it starts at the first (forward) or last (backward) entry.
        /// </summary>
        public void StepPalette(int step)
        {
            if (!_initialized || _categoryCount == 0)
            {
                return;
            }

            int localIndex = IndexOfCategoryEntry(_selectedIndex);
            int next;
            if (localIndex < 0)
            {
                next = step > 0 ? _categoryIndices[0] : _categoryIndices[_categoryCount - 1];
            }
            else
            {
                int nextLocal = ((localIndex + step) % _categoryCount + _categoryCount) % _categoryCount;
                next = _categoryIndices[nextLocal];
            }

            SetMode(next, false);
        }

        public void ToggleDemolishMode()
        {
            if (!_initialized)
            {
                return;
            }

            SetMode(-1, !_isDemolishMode);
        }

        public void ExitMode()
        {
            if (!_initialized)
            {
                return;
            }

            SetMode(-1, false);
        }

        public void DemolishAtTarget()
        {
            if (!_initialized)
            {
                return;
            }

            if (_selection.SelectedCell.HasValue &&
                _buildingSystem.TryGetBuilding(_selection.SelectedCell.Value, out _))
            {
                if (!_buildingSystem.TryDemolish(_selection.SelectedCell.Value))
                {
                    GameLog.Info(
                        LogCategory.Gameplay,
                        $"{nameof(BuildingPlacementView)}: demolition at {_selection.SelectedCell.Value} was rejected.");
                }

                return;
            }

            if (_selection.HoveredCell.HasValue)
            {
                if (!_buildingSystem.TryDemolish(_selection.HoveredCell.Value))
                {
                    GameLog.Info(
                        LogCategory.Gameplay,
                        $"{nameof(BuildingPlacementView)}: no building to demolish at {_selection.HoveredCell.Value}.");
                }
            }
        }

        public void Dispose()
        {
            _grid = null;
            _selection = null;
            _buildingSystem = null;
            _palette = null;
            _activeCategory = BuildingCategory.Economy;
            _categoryIndices = null;
            _categoryCount = 0;
            _selectedIndex = -1;
            _isDemolishMode = false;
            _rightPressActive = false;
            _initialized = false;
            ModeChanged = null;
        }

        private void SetMode(int index, bool demolish)
        {
            if (_selectedIndex == index && _isDemolishMode == demolish)
            {
                return;
            }

            _selectedIndex = index;
            _isDemolishMode = demolish;

            if (demolish)
            {
                GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingPlacementView)}: demolish mode.");
            }
            else if (index >= 0)
            {
                GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingPlacementView)}: build mode '{_palette[index].Id}'.");
            }
            else
            {
                GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingPlacementView)}: mode off.");
            }

            ModeChanged?.Invoke();
        }

        /// <summary>Fills the reusable buffer with the global palette indices of the active category.</summary>
        private void RebuildCategoryIndices()
        {
            _categoryCount = 0;
            if (_palette == null)
            {
                return;
            }

            if (_categoryIndices == null || _categoryIndices.Length < _palette.Length)
            {
                _categoryIndices = new int[_palette.Length];
            }

            for (int i = 0; i < _palette.Length; i++)
            {
                if (_palette[i].Category != _activeCategory)
                {
                    continue;
                }

                _categoryIndices[_categoryCount] = i;
                _categoryCount++;
            }
        }

        private int IndexOfCategoryEntry(int globalIndex)
        {
            for (int i = 0; i < _categoryCount; i++)
            {
                if (_categoryIndices[i] == globalIndex)
                {
                    return i;
                }
            }

            return -1;
        }

        private bool HasCategoryEntries(BuildingCategory category)
        {
            if (_palette == null)
            {
                return false;
            }

            for (int i = 0; i < _palette.Length; i++)
            {
                if (_palette[i].Category == category)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Digits 1..8 map to the first eight category-local entries; Digit9 and Digit0 are unused.</summary>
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

        private static void FailInitialize(string message)
        {
            GameLog.Error(LogCategory.Gameplay, message);
        }
    }
}
