using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Hackathon.UI
{
    /// <summary>Thin HUD view driving the pre-authored build palette buttons and demolish toggle.</summary>
    public sealed class BuildPaletteHudView : MonoBehaviour
    {
        [SerializeField] private BuildButtonSlot[] _buildSlots;
        [SerializeField] private Button _demolishButton;
        [SerializeField] private Image _demolishBackground;
        [SerializeField] private Color _normalColor = new Color(0.22f, 0.25f, 0.30f, 0.95f);
        [SerializeField] private Color _selectedColor = new Color(0.25f, 0.55f, 0.30f, 1f);
        [SerializeField] private Color _unaffordableColor = new Color(0.35f, 0.20f, 0.20f, 0.75f);

        private BuildingConfigBase[] _palette;
        private EconomySystem _economy;
        private BuildingPlacementView _placement;
        private UnityAction[] _slotClickActions;
        private UnityAction _demolishClickAction;
        private bool _initialized;

        public Color NormalColor => _normalColor;

        public Color SelectedColor => _selectedColor;

        public Color UnaffordableColor => _unaffordableColor;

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

            if (_buildSlots == null || _buildSlots.Length < palette.Length)
            {
                int slotCount = _buildSlots == null ? 0 : _buildSlots.Length;
                GameLog.Error(
                    LogCategory.UI,
                    $"{nameof(BuildPaletteHudView)}: pre-authored slot count ({slotCount}) is smaller than palette length ({palette.Length}).");
                return;
            }

            for (int i = 0; i < palette.Length; i++)
            {
                if (palette[i] == null)
                {
                    GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: palette entry {i} is null.");
                    return;
                }

                BuildButtonSlot slot = _buildSlots[i];
                if (slot.Button == null || slot.Background == null || slot.NameText == null || slot.CostText == null)
                {
                    GameLog.Error(LogCategory.UI, $"{nameof(BuildPaletteHudView)}: build slot {i} is missing UI references.");
                    return;
                }
            }

            _palette = palette;
            _economy = economy;
            _placement = placement;
            _slotClickActions = new UnityAction[palette.Length];

            for (int i = 0; i < palette.Length; i++)
            {
                BuildButtonSlot slot = _buildSlots[i];
                BuildingConfigBase config = palette[i];

                slot.Button.gameObject.SetActive(true);
                slot.NameText.text = $"[{GetKeyLabel(i)}] {config.DisplayName}";
                slot.CostText.text = FormatCost(config.BuildCost);

                int capturedIndex = i;
                UnityAction action = () => _placement.SelectPaletteIndex(capturedIndex);
                _slotClickActions[i] = action;
                slot.Button.onClick.AddListener(action);
            }

            for (int i = palette.Length; i < _buildSlots.Length; i++)
            {
                if (_buildSlots[i].Button != null)
                {
                    _buildSlots[i].Button.gameObject.SetActive(false);
                }
            }

            _demolishClickAction = _placement.ToggleDemolishMode;
            _demolishButton.onClick.AddListener(_demolishClickAction);

            _economy.Changed += RefreshState;
            _placement.ModeChanged += RefreshState;
            _initialized = true;
            RefreshState();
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
            _demolishClickAction = null;
            _initialized = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void RefreshState()
        {
            if (!_initialized || _palette == null || _economy == null || _placement == null)
            {
                return;
            }

            for (int i = 0; i < _palette.Length; i++)
            {
                BuildButtonSlot slot = _buildSlots[i];
                bool selected = _placement.SelectedIndex == i;
                bool affordable = _economy.CanAfford(_palette[i].BuildCost);

                slot.Button.interactable = selected || affordable;
                slot.Background.color = selected
                    ? _selectedColor
                    : (affordable ? _normalColor : _unaffordableColor);
            }

            _demolishButton.interactable = true;
            _demolishBackground.color = _placement.IsDemolishMode ? _selectedColor : _normalColor;
        }

        private static string GetKeyLabel(int index)
        {
            return index == 9 ? "0" : (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatCost(IReadOnlyList<ResourceAmount> costs)
        {
            if (costs == null || costs.Count == 0)
            {
                return "Free";
            }

            var builder = new StringBuilder();
            for (int i = 0; i < costs.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(costs[i].Type);
                builder.Append(' ');
                builder.Append(costs[i].Amount.ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }
    }
}
