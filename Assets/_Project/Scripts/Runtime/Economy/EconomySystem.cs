using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Economy
{
    /// <summary>
    /// Pure C# economy service: balances, cost spending, and periodic building income synced reactively
    /// to <see cref="BuildingSystem"/>.
    /// </summary>
    public sealed class EconomySystem : IResourceCostHandler, IDisposable
    {
        private readonly float _incomeCycleSeconds;
        private readonly GameEvent _economyChangedEvent;
        private readonly int[] _amounts;
        private readonly float[] _fractionalCarry;
        private readonly int[] _costSums;
        private readonly int[] _upkeepPerCycle;

        private float[] _incomePerCycle;
        private float[] _incomeSums;
        private BuildingSystem _buildings;
        private float _cycleTimer;
        private bool _disposed;

        public EconomySystem(EconomyConfig config, GameEvent economyChangedEvent = null)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(config));
            }

            int resourceCount = Enum.GetValues(typeof(ResourceType)).Length;
            _amounts = new int[resourceCount];
            _incomePerCycle = new float[resourceCount];
            _fractionalCarry = new float[resourceCount];
            _incomeSums = new float[resourceCount];
            _costSums = new int[resourceCount];
            _upkeepPerCycle = new int[resourceCount];
            _incomeCycleSeconds = config.IncomeCycleSeconds;
            _economyChangedEvent = economyChangedEvent;

            IReadOnlyList<ResourceAmount> starting = config.StartingResources;
            for (int i = 0; i < starting.Count; i++)
            {
                ResourceAmount entry = starting[i];
                _amounts[(int)entry.Type] = entry.Amount;
            }
        }

        public event Action Changed;

        public void BindBuildings(BuildingSystem buildings)
        {
            ThrowIfDisposed();

            if (buildings == null)
            {
                throw new ArgumentNullException(nameof(buildings));
            }

            if (_buildings != null)
            {
                throw new InvalidOperationException($"{nameof(EconomySystem)} is already bound to a {nameof(BuildingSystem)}.");
            }

            _buildings = buildings;
            _buildings.BuildingPlaced += OnBuildingPlaced;
            _buildings.BuildingRemoved += OnBuildingRemoved;
            _buildings.BuildingBonusChanged += OnBuildingBonusChanged;

            if (RecalculateIncome())
            {
                RaiseChanged();
            }
        }

        public void Tick(float deltaTime)
        {
            ThrowIfDisposed();

            if (!(deltaTime >= 0f) || float.IsInfinity(deltaTime))
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(EconomySystem)}.{nameof(Tick)}: invalid deltaTime {deltaTime}.");
                return;
            }

            _cycleTimer += deltaTime;
            bool anyAmountChanged = false;

            while (_cycleTimer >= _incomeCycleSeconds)
            {
                _cycleTimer -= _incomeCycleSeconds;

                for (int i = 0; i < _amounts.Length; i++)
                {
                    int paid = Mathf.Min(_amounts[i], _upkeepPerCycle[i]);
                    if (paid > 0)
                    {
                        _amounts[i] -= paid;
                        anyAmountChanged = true;
                    }
                }

                for (int i = 0; i < _amounts.Length; i++)
                {
                    float income = _incomePerCycle[i];
                    if (income <= 0f)
                    {
                        continue;
                    }

                    _fractionalCarry[i] += income;
                    int whole = Mathf.FloorToInt(_fractionalCarry[i]);
                    if (whole > 0)
                    {
                        _fractionalCarry[i] -= whole;
                        _amounts[i] += whole;
                        anyAmountChanged = true;
                    }
                }
            }

            if (anyAmountChanged)
            {
                RaiseChanged();
            }
        }

        public void SetUpkeep(ResourceType type, int amountPerCycle)
        {
            ThrowIfDisposed();

            int index = (int)type;
            if (index < 0 || index >= _upkeepPerCycle.Length)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(EconomySystem)}.{nameof(SetUpkeep)}: undefined {nameof(ResourceType)} value {index}.");
                return;
            }

            if (amountPerCycle < 0)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(EconomySystem)}.{nameof(SetUpkeep)}: upkeep for {type} must be non-negative (got {amountPerCycle}).");
                return;
            }

            if (_upkeepPerCycle[index] == amountPerCycle)
            {
                return;
            }

            _upkeepPerCycle[index] = amountPerCycle;
            RaiseChanged();
        }

        public bool CanAfford(IReadOnlyList<ResourceAmount> costs)
        {
            ThrowIfDisposed();

            if (!TryAggregateCosts(costs, out bool hasEntries))
            {
                return false;
            }

            return !hasEntries || CanAffordAggregated();
        }

        public bool TrySpend(IReadOnlyList<ResourceAmount> costs)
        {
            ThrowIfDisposed();

            if (!TryAggregateCosts(costs, out bool hasEntries))
            {
                return false;
            }

            if (!hasEntries)
            {
                return true;
            }

            if (!CanAffordAggregated())
            {
                return false;
            }

            for (int i = 0; i < _amounts.Length; i++)
            {
                _amounts[i] -= _costSums[i];
            }

            RaiseChanged();
            return true;
        }

        public void Grant(ResourceType type, int amount)
        {
            ThrowIfDisposed();

            int index = (int)type;
            if (index < 0 || index >= _amounts.Length)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(EconomySystem)}.{nameof(Grant)}: undefined {nameof(ResourceType)} value {index}.");
                return;
            }

            if (amount <= 0)
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(EconomySystem)}.{nameof(Grant)}: amount for {type} must be positive (got {amount}).");
                return;
            }

            _amounts[index] += amount;
            RaiseChanged();
        }

        public int GetAmount(ResourceType type)
        {
            return _amounts[ValidateResourceIndex(type)];
        }

        public float GetIncomePerCycle(ResourceType type)
        {
            return _incomePerCycle[ValidateResourceIndex(type)];
        }

        public int GetUpkeepPerCycle(ResourceType type)
        {
            return _upkeepPerCycle[ValidateResourceIndex(type)];
        }

        public float GetNetIncomePerCycle(ResourceType type)
        {
            int index = ValidateResourceIndex(type);
            return _incomePerCycle[index] - _upkeepPerCycle[index];
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            if (_buildings != null)
            {
                _buildings.BuildingPlaced -= OnBuildingPlaced;
                _buildings.BuildingRemoved -= OnBuildingRemoved;
                _buildings.BuildingBonusChanged -= OnBuildingBonusChanged;
                _buildings = null;
            }

            Changed = null;
            _disposed = true;
        }

        private void OnBuildingPlaced(BuildingBase building)
        {
            if (RecalculateIncome())
            {
                RaiseChanged();
            }
        }

        // Снос здания возвращает половину стоимости строительства (вниз, до целого) — за то, что игрок
        // разбирает свою же постройку. Разрушенное врагами здание возвращает только доход: за него уже
        // не отплатили сносом. Один снос даёт не больше одного Changed: возврат и пересчёт дохода
        // сообщаются вместе.
        private void OnBuildingRemoved(BuildingRemovedInfo info)
        {
            bool refunded = info.Reason == BuildingRemovalReason.Demolished && RefundHalfBuildCost(info.Building.Config.BuildCost);
            if (RecalculateIncome() || refunded)
            {
                RaiseChanged();
            }
        }

        private void OnBuildingBonusChanged(BuildingBase building)
        {
            if (RecalculateIncome())
            {
                RaiseChanged();
            }
        }

        // Возвращает половину каждой статьи стоимости строительства (нечётное — вниз, нулевые статьи
        // пропускаются). true — в баланс что-то вернулось.
        private bool RefundHalfBuildCost(IReadOnlyList<ResourceAmount> buildCost)
        {
            bool refunded = false;
            for (int i = 0; i < buildCost.Count; i++)
            {
                ResourceAmount entry = buildCost[i];
                int half = entry.Amount / 2;
                if (half <= 0)
                {
                    continue; // половина единицы и меньше — возвращать нечего
                }

                _amounts[(int)entry.Type] += half;
                refunded = true;
            }

            return refunded;
        }

        // Пересчитывает доход от построек. true — суммарный доход изменился.
        private bool RecalculateIncome()
        {
            Array.Clear(_incomeSums, 0, _incomeSums.Length);

            IReadOnlyList<BuildingBase> buildings = _buildings.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                if (buildings[i] is ResourceBuilding producer)
                {
                    int index = (int)producer.ProducedResource;
                    if (index >= 0 && index < _incomeSums.Length)
                    {
                        _incomeSums[index] += producer.EffectiveOutput;
                    }
                }
            }

            bool changed = false;
            for (int i = 0; i < _incomePerCycle.Length; i++)
            {
                if (_incomeSums[i] != _incomePerCycle[i])
                {
                    changed = true;
                    break;
                }
            }

            float[] previous = _incomePerCycle;
            _incomePerCycle = _incomeSums;
            _incomeSums = previous;

            return changed;
        }

        private bool TryAggregateCosts(IReadOnlyList<ResourceAmount> costs, out bool hasEntries)
        {
            if (costs == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(EconomySystem)}: cost list is null.");
                hasEntries = false;
                return false;
            }

            if (costs.Count == 0)
            {
                hasEntries = false;
                return true;
            }

            Array.Clear(_costSums, 0, _costSums.Length);

            for (int i = 0; i < costs.Count; i++)
            {
                ResourceAmount entry = costs[i];
                int typeIndex = (int)entry.Type;
                if (typeIndex < 0 || typeIndex >= _amounts.Length)
                {
                    GameLog.Error(
                        LogCategory.Gameplay,
                        $"{nameof(EconomySystem)}: cost entry {i} has out-of-range {nameof(ResourceType)} {typeIndex}.");
                    hasEntries = false;
                    return false;
                }

                if (entry.Amount <= 0)
                {
                    GameLog.Error(
                        LogCategory.Gameplay,
                        $"{nameof(EconomySystem)}: cost entry {i} for {entry.Type} must be positive (got {entry.Amount}).");
                    hasEntries = false;
                    return false;
                }

                _costSums[typeIndex] += entry.Amount;
            }

            hasEntries = true;
            return true;
        }

        private bool CanAffordAggregated()
        {
            for (int i = 0; i < _amounts.Length; i++)
            {
                if (_costSums[i] > _amounts[i])
                {
                    return false;
                }
            }

            return true;
        }

        private int ValidateResourceIndex(ResourceType type)
        {
            int index = (int)type;
            if (index < 0 || index >= _amounts.Length)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(type),
                    type,
                    $"Undefined {nameof(ResourceType)} value {index}.");
            }

            return index;
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
            if (_economyChangedEvent != null)
            {
                _economyChangedEvent.Raise();
            }
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(EconomySystem));
            }
        }
    }
}
