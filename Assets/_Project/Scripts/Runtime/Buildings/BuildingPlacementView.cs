using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Hackathon.Buildings
{
    /// <summary>Thin input adapter for build mode, placement and demolition in the test scene.</summary>
    public sealed class BuildingPlacementView : MonoBehaviour
    {
        private const float ClearClickMaxPixels = 5f;

        private GridSystem _grid;
        private GridSelectionService _selection;
        private BuildingSystem _buildingSystem;
        private BuildingConfigBase[] _palette;
        private Key[] _paletteKeys;
        private int _selectedIndex = -1;
        private bool _initialized;
        private Vector2 _rightPressPosition;
        private bool _rightPressActive;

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
            _paletteKeys = BuildPaletteKeys(palette.Length);
            _initialized = true;
        }

        public void Tick()
        {
            if (!_initialized)
            {
                return;
            }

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
                    ClearBuildMode();
                }

                for (int i = 0; i < _paletteKeys.Length; i++)
                {
                    if (keyboard[_paletteKeys[i]].wasPressedThisFrame)
                    {
                        ToggleBuildMode(i);
                    }
                }

                if (keyboard.tabKey.wasPressedThisFrame)
                {
                    StepBuildMode(keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed ? -1 : 1);
                }

                if (keyboard.xKey.wasPressedThisFrame)
                {
                    DemolishAtTarget();
                }
            }

            if (mouse == null)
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
                    ClearBuildMode();
                }

                _rightPressActive = false;
            }

            if (_selectedIndex < 0 || !mouse.leftButton.wasPressedThisFrame)
            {
                return;
            }

            if (!_selection.HoveredCell.HasValue)
            {
                return;
            }

            Vector2Int cell = _selection.HoveredCell.Value;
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

        public void Dispose()
        {
            _grid = null;
            _selection = null;
            _buildingSystem = null;
            _palette = null;
            _paletteKeys = null;
            _selectedIndex = -1;
            _rightPressActive = false;
            _initialized = false;
        }

        private void ToggleBuildMode(int index)
        {
            if (index < 0 || index >= _palette.Length)
            {
                return;
            }

            if (_selectedIndex == index)
            {
                ClearBuildMode();
                return;
            }

            _selectedIndex = index;
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingPlacementView)}: build mode '{_palette[index].Id}'.");
        }

        private void ClearBuildMode()
        {
            if (_selectedIndex < 0)
            {
                return;
            }

            _selectedIndex = -1;
            GameLog.Info(LogCategory.Gameplay, $"{nameof(BuildingPlacementView)}: build mode off.");
        }

        /// <summary>
        /// Steps forward or backward through the whole palette with wrap-around. From build mode off it starts at
        /// the first (forward) or last (backward) entry; a palette too small to step in is left untouched.
        /// </summary>
        private void StepBuildMode(int step)
        {
            int next = _selectedIndex < 0
                ? (step > 0 ? 0 : _palette.Length - 1)
                : (_selectedIndex + step + _palette.Length) % _palette.Length;
            if (next == _selectedIndex)
            {
                return;
            }

            ToggleBuildMode(next);
        }

        /// <summary>Digit hotkeys in palette order: Digit1..Digit9 for entries 0..8 and Digit0 for entry 9.</summary>
        private static Key[] BuildPaletteKeys(int paletteLength)
        {
            var digitKeys = new[]
            {
                Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5,
                Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0
            };

            var paletteKeys = new Key[Mathf.Min(paletteLength, digitKeys.Length)];
            for (int i = 0; i < paletteKeys.Length; i++)
            {
                paletteKeys[i] = digitKeys[i];
            }

            return paletteKeys;
        }

        private void DemolishAtTarget()
        {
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

        private static void FailInitialize(string message)
        {
            GameLog.Error(LogCategory.Gameplay, message);
        }
    }
}
