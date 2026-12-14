using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Combat
{
    // Каталог юнитов для найма: связывает строковый id, под которым казарма открывает юнита
    // (`RecruitBuildingConfig.UnlockedUnitIds`), с его конфигом и именем в панели найма.
    // Так Buildings знает о юнитах только строки и не зависит от Combat.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Unit Catalog")]
    public sealed class UnitCatalog : ScriptableObject
    {
        // Юнит, которого можно нанять: одна запись каталога.
        public readonly struct Unit
        {
            public Unit(
                string id,
                string displayName,
                CombatUnitConfig config,
                IReadOnlyList<ResourceAmount> cost)
            {
                Id = id;
                DisplayName = displayName;
                Config = config;
                Cost = cost ?? Array.Empty<ResourceAmount>();
            }

            public string Id { get; }

            public string DisplayName { get; }

            public CombatUnitConfig Config { get; }

            public IReadOnlyList<ResourceAmount> Cost { get; }
        }

        [Serializable]
        private sealed class UnitEntry
        {
            [Tooltip("Id, под которым казарма открывает этого юнита (например, melee)")]
            [SerializeField] private string _id = string.Empty;
            [Tooltip("Как юнит называется в панели найма")]
            [SerializeField] private string _displayName = string.Empty;
            [Tooltip("Тип юнита: тег, размер и характеристики")]
            [SerializeField] private CombatUnitConfig _config;
            [Tooltip("Стоимость найма: ресурсы за одного юнита")]
            [SerializeField] private ResourceAmount[] _cost;

            public string Id => _id;

            public string DisplayName => _displayName;

            public CombatUnitConfig Config => _config;

            public IReadOnlyList<ResourceAmount> Cost => _cost ?? Array.Empty<ResourceAmount>();
        }

        [Tooltip("Юниты, которых можно нанять: id казармы, имя для панели и конфиг юнита")]
        [SerializeField] private UnitEntry[] _units = Array.Empty<UnitEntry>();

        public int Count => _units.Length;

        // false — юнита с таким id в каталоге нет.
        public bool TryGet(string id, out Unit unit)
        {
            unit = default;
            for (int i = 0; i < _units.Length; i++)
            {
                if (_units[i].Id == id)
                {
                    unit = GetAt(i);
                    return true;
                }
            }

            return false;
        }

        public Unit GetAt(int index)
        {
            if (index < 0 || index >= _units.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            UnitEntry entry = _units[index];
            return new Unit(entry.Id, entry.DisplayName, entry.Config, entry.Cost);
        }

        // false и error — причина: нет записей, пустой id или имя, повтор id, не задан или неверен конфиг,
        // неверная или повторная стоимость. Пустая стоимость разрешена: юнит бесплатный.
        public bool TryValidate(out string error)
        {
            if (_units == null || _units.Length == 0)
            {
                error = "the catalog has no units.";
                return false;
            }

            var ids = new HashSet<string>();
            for (int i = 0; i < _units.Length; i++)
            {
                UnitEntry entry = _units[i];
                if (string.IsNullOrWhiteSpace(entry.Id))
                {
                    error = $"unit {i} has an empty id.";
                    return false;
                }

                if (string.IsNullOrWhiteSpace(entry.DisplayName))
                {
                    error = $"unit '{entry.Id}' has an empty display name.";
                    return false;
                }

                if (!ids.Add(entry.Id))
                {
                    error = $"unit id '{entry.Id}' is listed twice.";
                    return false;
                }

                if (entry.Config == null)
                {
                    error = $"unit '{entry.Id}' has no config.";
                    return false;
                }

                if (!entry.Config.TryValidate(out string configError))
                {
                    error = $"unit '{entry.Id}' has an invalid config '{entry.Config.name}': {configError}";
                    return false;
                }

                IReadOnlyList<ResourceAmount> cost = entry.Cost;
                for (int j = 0; j < cost.Count; j++)
                {
                    if (!cost[j].IsValid)
                    {
                        error = $"unit '{entry.Id}' has an invalid cost entry {j}: {cost[j].Type} must have a positive amount (got {cost[j].Amount}).";
                        return false;
                    }

                    for (int k = 0; k < j; k++)
                    {
                        if (cost[k].Type == cost[j].Type)
                        {
                            error = $"unit '{entry.Id}' has duplicate cost type {cost[j].Type}.";
                            return false;
                        }
                    }
                }
            }

            error = null;
            return true;
        }
    }
}
