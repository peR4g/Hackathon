using System;
using System.Collections.Generic;
using System.Globalization;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Population;
using UnityEngine;

namespace Hackathon.UI
{
    /// <summary>Thin HUD view displaying current resource balances and income per cycle.</summary>
    public sealed class ResourceHudView : MonoBehaviour
    {
        [SerializeField] private ResourceSlotBinding[] _slots;
        [SerializeField] private Color _normalTextColor = Color.white;
        [SerializeField] private Color _warningTextColor = new Color(0.95f, 0.45f, 0.35f, 1f);

        private EconomySystem _economy;
        private PopulationSystem _population;
        private bool _initialized;

        public Color NormalTextColor => _normalTextColor;

        public Color WarningTextColor => _warningTextColor;

        public void Initialize(EconomySystem economy, PopulationSystem population = null)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(ResourceHudView)} is already initialized.");
                return;
            }

            if (economy == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(ResourceHudView)}: {nameof(economy)} is null.");
                return;
            }

            if (_slots == null || _slots.Length == 0)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(ResourceHudView)}: {nameof(_slots)} is empty.");
                return;
            }

            var seenTypes = new HashSet<ResourceType>();
            for (int i = 0; i < _slots.Length; i++)
            {
                ResourceSlotBinding slot = _slots[i];
                if (slot.ValueText == null)
                {
                    GameLog.Error(LogCategory.UI, $"{nameof(ResourceHudView)}: slot {i} is missing {nameof(ResourceSlotBinding.ValueText)}.");
                    return;
                }

                if (!Enum.IsDefined(typeof(ResourceType), slot.ResourceType))
                {
                    GameLog.Error(
                        LogCategory.UI,
                        $"{nameof(ResourceHudView)}: slot {i} has undefined {nameof(ResourceType)} value {(int)slot.ResourceType}.");
                    return;
                }

                if (!seenTypes.Add(slot.ResourceType))
                {
                    GameLog.Error(
                        LogCategory.UI,
                        $"{nameof(ResourceHudView)}: slot {i} duplicates {nameof(ResourceType)} {slot.ResourceType}.");
                    return;
                }
            }

            _economy = economy;
            _population = population;
            _economy.Changed += Refresh;
            if (_population != null)
            {
                _population.Changed += Refresh;
            }

            _initialized = true;
            Refresh();
        }

        public void Dispose()
        {
            if (_economy != null)
            {
                _economy.Changed -= Refresh;
                _economy = null;
            }

            if (_population != null)
            {
                _population.Changed -= Refresh;
                _population = null;
            }

            _initialized = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void Refresh()
        {
            if (!_initialized || _economy == null || _slots == null)
            {
                return;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                ResourceSlotBinding slot = _slots[i];
                int amount = _economy.GetAmount(slot.ResourceType);
                slot.ValueText.color = _normalTextColor;

                if (slot.ResourceType == ResourceType.People && _population != null)
                {
                    int housing = _population.HousingCapacity;
                    int feedable = _population.FeedableCapacity;
                    int foodUpkeep = _economy.GetUpkeepPerCycle(ResourceType.Food);
                    bool foodBlocksGrowth = _population.Available == 0
                        && housing > 0
                        && feedable <= housing;

                    slot.ValueText.text = string.Format(
                        CultureInfo.InvariantCulture,
                        "Люди: {0}/{1} · едят {2}",
                        _population.Current,
                        _population.Cap,
                        foodUpkeep);

                    if (foodBlocksGrowth)
                    {
                        slot.ValueText.color = _warningTextColor;
                    }

                    continue;
                }

                if (slot.ResourceType == ResourceType.Food)
                {
                    float net = _economy.GetNetIncomePerCycle(ResourceType.Food);
                    string amountText = amount.ToString(CultureInfo.InvariantCulture);
                    slot.ValueText.text = net > 0f
                        ? $"Еда: {amountText} (+{net.ToString("0.##", CultureInfo.InvariantCulture)})"
                        : net < 0f
                            ? $"Еда: {amountText} ({net.ToString("0.##", CultureInfo.InvariantCulture)})"
                            : $"Еда: {amountText}";
                    continue;
                }

                float income = _economy.GetIncomePerCycle(slot.ResourceType);
                string resourceName = ResourceDisplayNames.Get(slot.ResourceType);
                string resourceAmountText = amount.ToString(CultureInfo.InvariantCulture);
                slot.ValueText.text = income > 0f
                    ? $"{resourceName}: {resourceAmountText} (+{income.ToString("0.##", CultureInfo.InvariantCulture)})"
                    : $"{resourceName}: {resourceAmountText}";
            }
        }
    }
}
