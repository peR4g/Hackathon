using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Combat
{
    // Найм отряда из казармы: выбор юнита и числа → постановка точки армии. Чистый C#: панель только
    // показывает состояние и вызывает методы, а армию по ArmyRequested спавнит CombatBootstrapper.
    // Отряд — один тип юнитов; юниты появляются сразу, без очереди и времени обучения.
    public sealed class RecruitFlow
    {
        public enum Phase
        {
            Idle,     // панель закрыта
            Choosing, // казарма выбрана: выбирается юнит и число
            Placing   // отряд выбран: ждёт клетку точки армии
        }

        private readonly UnitCatalog _catalog;
        private readonly Func<UnitCatalog.Unit, Vector2Int, bool> _canPlace;
        private readonly Func<UnitCatalog.Unit, int, bool> _canAfford;
        private readonly Func<int, bool> _canAddPopulation;
        private readonly Func<int, bool> _canFitInBarracks;
        private readonly List<UnitCatalog.Unit> _options = new List<UnitCatalog.Unit>();

        // размер отряда по типу юнита: воины идут полной пятёркой, лучники — четвёркой
        public const int WarriorSquadSize = ArmyFormation.MaxUnits;
        public const int ArcherSquadSize = 4;

        // canPlace — можно ли поставить точку армии этого юнита в клетку: правило зависит от типа юнита
        // (лучник — только на стену). canAfford, canAddPopulation и canFitInBarracks — необязательные гейты
        // покупки: null означает «без ограничения».
        public RecruitFlow(
            UnitCatalog catalog,
            Func<UnitCatalog.Unit, Vector2Int, bool> canPlace,
            Func<UnitCatalog.Unit, int, bool> canAfford = null,
            Func<int, bool> canAddPopulation = null,
            Func<int, bool> canFitInBarracks = null)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _canPlace = canPlace ?? throw new ArgumentNullException(nameof(canPlace));
            _canAfford = canAfford;
            _canAddPopulation = canAddPopulation;
            _canFitInBarracks = canFitInBarracks;
        }

        // Сколько юнитов в отряде: мечники и прочие идут по пятеро, лучники — по четыре.
        public static int SquadSizeFor(UnitCatalog.Unit unit)
        {
            return unit.Config != null && unit.Config.IsRanged ? ArcherSquadSize : WarriorSquadSize;
        }

        public Phase CurrentPhase { get; private set; }

        // Что открывает найм — попадает в заголовок панели (например, «Казарма (2, 3)»).
        public string SourceName { get; private set; } = string.Empty;

        // Юниты, которых открывают и казарма, и каталог, в порядке казармы.
        public IReadOnlyList<UnitCatalog.Unit> Options => _options;

        public int SelectedIndex { get; private set; } = -1;

        public UnitCatalog.Unit? Selected => SelectedIndex >= 0 ? _options[SelectedIndex] : (UnitCatalog.Unit?)null;

        // Отряд всегда полного состава за раз, число не выбирается: воинов 5, лучников 4.
        // Оба значения укладываются в клетку (ArmyFormation.MaxUnits).
        public int Count { get; private set; }

        public bool CanAffordSelected
        {
            get
            {
                if (!Selected.HasValue)
                {
                    return false;
                }

                return _canAfford == null || _canAfford(Selected.Value, Count);
            }
        }

        public bool CanAddPopulation => _canAddPopulation == null || _canAddPopulation(Count);

        // Хватает ли в казарме свободных мест на отряд полного состава.
        public bool CanFitInBarracks => _canFitInBarracks == null || _canFitInBarracks(Count);

        public event Action Changed;

        public event Action<UnitCatalog.Unit, int, Vector2Int> ArmyRequested;

        // Клик по клетке, где точке армии стоять нельзя; найм остаётся в режиме постановки.
        public event Action PlacementRejected;

        // Причина, по которой покупка невозможна: нет ресурсов или свободных мест населения.
        public event Action<string> PurchaseRejected;

        // Открывает найм. skippedIds — через запятую id казармы, которых нет в каталоге (пусто, если все нашлись).
        // false — казарма не открывает ни одного юнита из каталога; найм остаётся закрытым.
        public bool TryOpen(string sourceName, IReadOnlyList<string> unlockedUnitIds, out string skippedIds)
        {
            if (string.IsNullOrWhiteSpace(sourceName))
            {
                throw new ArgumentException("Source name must not be empty.", nameof(sourceName));
            }

            if (unlockedUnitIds == null)
            {
                throw new ArgumentNullException(nameof(unlockedUnitIds));
            }

            _options.Clear();
            var skipped = new List<string>();
            for (int i = 0; i < unlockedUnitIds.Count; i++)
            {
                string id = unlockedUnitIds[i];
                if (_catalog.TryGet(id, out UnitCatalog.Unit unit))
                {
                    _options.Add(unit);
                }
                else
                {
                    skipped.Add(id);
                }
            }

            skippedIds = string.Join(", ", skipped.ToArray());
            if (_options.Count == 0)
            {
                Cancel();
                return false;
            }

            SourceName = sourceName;
            SelectedIndex = 0;
            Count = 1; // отряд полного состава — выставится по выбору юнита
            CurrentPhase = Phase.Choosing;
            ApplySquadSize();
            Changed?.Invoke();
            return true;
        }

        // Отряд полного состава для выбранного юнита: воинов 5, лучников 4.
        private void ApplySquadSize()
        {
            Count = Selected.HasValue ? SquadSizeFor(Selected.Value) : 1;
        }

        public bool TrySelect(int optionIndex)
        {
            if (CurrentPhase != Phase.Choosing || optionIndex < 0 || optionIndex >= _options.Count)
            {
                return false;
            }

            if (SelectedIndex == optionIndex)
            {
                return true;
            }

            SelectedIndex = optionIndex;
            ApplySquadSize(); // сменился тип — сменился и размер отряда
            Changed?.Invoke();
            return true;
        }

        // Отряд выбран — дальше казарма ждёт клетку точки армии.
        public bool TryConfirm()
        {
            if (CurrentPhase != Phase.Choosing)
            {
                return false;
            }

            if (!CanAffordSelected)
            {
                PurchaseRejected?.Invoke("Не хватает ресурсов.");
                return false;
            }

            if (!CanAddPopulation)
            {
                PurchaseRejected?.Invoke("Нет свободных мест населения.");
                return false;
            }

            if (!CanFitInBarracks)
            {
                PurchaseRejected?.Invoke("В казарме нет свободных мест.");
                return false;
            }

            CurrentPhase = Phase.Placing;
            Changed?.Invoke();
            return true;
        }

        // Ставит точку армии в клетку. false — клетка не подошла выбранному юниту (canPlace): найм остаётся
        // в режиме постановки. Перед клеткой повторно проверяются оплата и население: они могли измениться
        // после подтверждения.
        public bool TryPlace(Vector2Int cell)
        {
            if (CurrentPhase != Phase.Placing)
            {
                return false;
            }

            if (!CanAffordSelected)
            {
                PurchaseRejected?.Invoke("Не хватает ресурсов.");
                return false;
            }

            if (!CanAddPopulation)
            {
                PurchaseRejected?.Invoke("Нет свободных мест населения.");
                return false;
            }

            if (!CanFitInBarracks)
            {
                PurchaseRejected?.Invoke("В казарме нет свободных мест.");
                return false;
            }

            UnitCatalog.Unit unit = Selected.Value;
            if (!_canPlace(unit, cell))
            {
                PlacementRejected?.Invoke();
                return false;
            }

            int count = Count;
            Reset();
            Changed?.Invoke(); // панель закрывается ещё до того, как появится армия
            // найм уже закрыт: обработчик ArmyRequested может открыть его заново
            ArmyRequested?.Invoke(unit, count, cell);
            return true;
        }

        // Esc и короткий правый клик: отменяют постановку точки и закрывают найм. Пока выбирается отряд, панель
        // открыта и жест остаётся другим системам — тем же Esc игрок выходит из режима стройки грида, и найм
        // не должен пропадать вместе с ним.
        public void CancelPlacement()
        {
            if (CurrentPhase != Phase.Placing)
            {
                return;
            }

            Cancel();
        }

        public void Cancel()
        {
            if (CurrentPhase == Phase.Idle)
            {
                return;
            }

            Reset();
            Changed?.Invoke();
        }

        private void Reset()
        {
            CurrentPhase = Phase.Idle;
            SourceName = string.Empty;
            _options.Clear();
            SelectedIndex = -1;
            Count = 1;
        }
    }
}
