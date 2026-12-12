using System;
using System.Collections.Generic;
using System.Globalization;
using Hackathon.Core;
using Hackathon.Economy;
using UnityEngine;

namespace Hackathon.UI
{
    /// <summary>Thin HUD view displaying current resource balances and income per cycle.</summary>
    public sealed class ResourceHudView : MonoBehaviour
    {
        [SerializeField] private ResourceSlotBinding[] _slots;

        private EconomySystem _economy;
        private bool _initialized;

        public void Initialize(EconomySystem economy)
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
            _economy.Changed += Refresh;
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
                float income = _economy.GetIncomePerCycle(slot.ResourceType);
                string amountText = amount.ToString(CultureInfo.InvariantCulture);

                slot.ValueText.text = income > 0f
                    ? $"{slot.ResourceType}: {amountText} (+{income.ToString("0.##", CultureInfo.InvariantCulture)})"
                    : $"{slot.ResourceType}: {amountText}";
            }
        }
    }
}
