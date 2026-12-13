using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Population;

namespace Hackathon.Combat
{
    // Платная покупка отряда: ресурсы за юнита и место населения в обмен на юнитов, которые казарма
    // считает живыми. Единственное место, где найм тратит ресурсы.
    public sealed class RecruitPurchase
    {
        private readonly IResourceCostHandler _costHandler;
        private readonly PopulationSystem _population;
        private readonly RecruitBuilding _barracks;

        public RecruitPurchase(
            IResourceCostHandler costHandler,
            PopulationSystem population,
            RecruitBuilding barracks)
        {
            _costHandler = costHandler ?? throw new ArgumentNullException(nameof(costHandler));
            _population = population ?? throw new ArgumentNullException(nameof(population));
            _barracks = barracks ?? throw new ArgumentNullException(nameof(barracks));
        }

        // Транзакция найма: сначала все проверки, затем население и казарма, затем списание ресурсов.
        // Сбой после изменения состояния откатывает уже сделанные шаги.
        public bool TryPurchase(UnitCatalog.Unit unit, int count, out string error)
        {
            if (string.IsNullOrWhiteSpace(unit.Id))
            {
                error = "Не выбран юнит для найма.";
                return false;
            }

            if (count <= 0)
            {
                error = "Количество юнитов должно быть положительным.";
                return false;
            }

            if (_barracks.AvailableUnits < count)
            {
                error = "В казарме нет свободных мест.";
                return false;
            }

            if (!_population.CanAdd(count))
            {
                error = "Нет свободных мест населения.";
                return false;
            }

            IReadOnlyList<ResourceAmount> cost = AggregateCost(unit.Cost, count);
            if (!_costHandler.CanAfford(cost))
            {
                error = "Не хватает ресурсов.";
                return false;
            }

            if (!_population.TryAdd(count))
            {
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(RecruitPurchase)}: population could not take {count} resident(s).");
                error = "Не удалось добавить жителей.";
                return false;
            }

            if (!_barracks.TryRegisterRecruited(count))
            {
                _population.Remove(count);
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(RecruitPurchase)}: barracks could not register {count} recruit(s); population rolled back.");
                error = "В казарме нет свободных мест.";
                return false;
            }

            if (!_costHandler.TrySpend(cost))
            {
                _population.Remove(count);
                _barracks.UnregisterRecruited(count);
                GameLog.Error(
                    LogCategory.Gameplay,
                    $"{nameof(RecruitPurchase)}: resources could not be spent; population and barracks rolled back.");
                error = "Не удалось списать ресурсы.";
                return false;
            }

            error = null;
            return true;
        }

        // Стоимость отряда: стоимость юнита × count, одинаковые ресурсы складываются в порядке первого
        // появления. Пустой список — бесплатный юнит.
        public static IReadOnlyList<ResourceAmount> AggregateCost(
            IReadOnlyList<ResourceAmount> unitCost,
            int count)
        {
            if (unitCost == null || unitCost.Count == 0 || count <= 0)
            {
                return Array.Empty<ResourceAmount>();
            }

            var types = new List<ResourceType>();
            var totals = new List<int>();
            for (int i = 0; i < unitCost.Count; i++)
            {
                ResourceAmount entry = unitCost[i];
                int index = types.IndexOf(entry.Type);
                if (index >= 0)
                {
                    totals[index] += entry.Amount * count;
                }
                else
                {
                    types.Add(entry.Type);
                    totals.Add(entry.Amount * count);
                }
            }

            var cost = new ResourceAmount[types.Count];
            for (int i = 0; i < types.Count; i++)
            {
                cost[i] = new ResourceAmount(types[i], totals[i]);
            }

            return cost;
        }
    }
}
