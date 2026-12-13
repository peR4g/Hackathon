using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Population;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Hackathon.Combat
{
    // Панель найма (UGUI): показывает состояние RecruitFlow и вызывает его методы с кнопок.
    // Весь UI авторингован в Assets/_Project/UI/Prefabs/RecruitPanel.prefab; скрипт только
    // заполняет готовые элементы и не создаёт ни одного объекта в рантайме (правило UI).
    public sealed class RecruitPanelView : MonoBehaviour
    {
        // сколько секунд панель объясняет, почему клетка не подошла
        private const float RejectionSeconds = 2.5f;

        private const string ChoosingHint = "Выберите юнита: отряд выйдет полного состава.";
        private const string PopulationBlockedHint = "Нет свободных мест населения: постройте дом.";
        private const string BarracksFullHint = "В казарме нет свободных мест.";
        private const string NoResourcesHint = "Не хватает ресурсов.";
        private const string PlacingHint = "Кликните по свободной клетке внутри базы.\nEsc или правый клик — отмена.";
        private const string WallPlacingHint = "Лучники встают только на стену: кликните по свободной клетке стены (не по воротам).\nEsc или правый клик — отмена.";
        private const string RejectionHint = "Здесь точке армии стоять нельзя: клетка занята или не для юнитов.\nВыберите другую клетку.";
        private const string WallRejectionHint = "Здесь лучникам стоять нельзя: нужна свободная клетка стены, не ворота.\nВыберите другую клетку.";

        // строка-кнопка одного типа юнитов; все ссылки живут в префабе
        [Serializable]
        public struct OptionSlot
        {
            [SerializeField] private Button _button;
            [SerializeField] private Image _background;
            [SerializeField] private TMP_Text _label;

            public OptionSlot(Button button, Image background, TMP_Text label)
            {
                _button = button;
                _background = background;
                _label = label;
            }

            public Button Button => _button;

            public Image Background => _background;

            public TMP_Text Label => _label;
        }

        [Header("Авторинг префаба")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private GameObject _choosing;
        [SerializeField] private OptionSlot[] _optionSlots;
        [SerializeField] private TMP_Text _count;
        [SerializeField] private Button _confirm;
        [SerializeField] private Button _cancel;
        [SerializeField] private TMP_Text _hint;
        [SerializeField] private TMP_Text _costText;
        [SerializeField] private TMP_Text _populationText;
        [SerializeField] private Color _normalColor = new Color(0.24f, 0.27f, 0.34f);
        [SerializeField] private Color _selectedColor = new Color(0.18f, 0.52f, 0.3f);
        [SerializeField] private Color _warningColor = new Color(1f, 0.72f, 0.3f);

        private RecruitFlow _flow;
        private PopulationSystem _population;
        private UnityAction[] _optionActions;
        private UnityAction _confirmAction;
        private UnityAction _cancelAction;
        private float _hintWarningUntil; // до какого Time.time держать причину отказа
        private bool _bound;

        // Курсор над панелью: клик по ней — не команда сетке. false, пока панель закрыта.
        public bool IsPointerOverPanel
        {
            get
            {
                return _bound
                    && _panel != null
                    && _panel.activeInHierarchy
                    && Mouse.current != null
                    && RectTransformUtility.RectangleContainsScreenPoint(
                        (RectTransform)_panel.transform, Mouse.current.position.ReadValue(), null);
            }
        }

        public void Bind(RecruitFlow flow, PopulationSystem population = null)
        {
            if (_bound)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(RecruitPanelView)} is already bound.");
                return;
            }

            if (flow == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(RecruitPanelView)}: recruit flow is null.");
                return;
            }

            _population = population;

            if (!ValidateWiring())
            {
                return;
            }

            _flow = flow;
            _optionActions = new UnityAction[_optionSlots.Length];
            for (int i = 0; i < _optionSlots.Length; i++)
            {
                int optionIndex = i; // строка всегда означает один и тот же порядковый номер варианта
                _optionActions[i] = delegate { _flow.TrySelect(optionIndex); };
                _optionSlots[i].Button.onClick.AddListener(_optionActions[i]);
            }

            _confirmAction = delegate { _flow.TryConfirm(); };
            _cancelAction = delegate { _flow.Cancel(); };
            _confirm.onClick.AddListener(_confirmAction);
            _cancel.onClick.AddListener(_cancelAction);

            _flow.Changed += HandleChanged;
            _flow.PlacementRejected += HandlePlacementRejected;
            _flow.PurchaseRejected += HandlePurchaseRejected;
            _bound = true;
            Refresh();
        }

        // false — в консоль ушла причина: префаб не проведён до конца.
        private bool ValidateWiring()
        {
            if (_panel == null || _title == null || _choosing == null || _count == null
                || _confirm == null || _cancel == null
                || _hint == null || _optionSlots == null || _optionSlots.Length == 0)
            {
                GameLog.Error(LogCategory.Gameplay,
                    $"{nameof(RecruitPanelView)}: prefab wiring is incomplete (panel, texts, buttons or option slots).");
                return false;
            }

            if (_costText == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    $"{nameof(RecruitPanelView)}: cost text (_costText) is missing.");
                return false;
            }

            if (_population != null && _populationText == null)
            {
                GameLog.Error(LogCategory.Gameplay,
                    $"{nameof(RecruitPanelView)}: population text (_populationText) is missing while a population system is bound.");
                return false;
            }

            for (int i = 0; i < _optionSlots.Length; i++)
            {
                if (_optionSlots[i].Button == null || _optionSlots[i].Background == null || _optionSlots[i].Label == null)
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"{nameof(RecruitPanelView)}: option slot {i} is missing UI references.");
                    return false;
                }
            }

            return true;
        }

        // Вызывается бустраппером каждый кадр.
        public void Tick()
        {
            if (!_bound)
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                _flow.CancelPlacement(); // Esc закрывает только постановку точки — открытый выбор юнита остаётся
            }

            if (_hintWarningUntil > 0f && Time.time >= _hintWarningUntil)
            {
                _hintWarningUntil = 0f;
                Refresh();
            }
        }

        public void Dispose()
        {
            if (!_bound)
            {
                return;
            }

            _bound = false; // сразу: если сорвётся дальше, повторный вызов из OnDestroy уже не зайдёт

            // выход из Play разбирает объекты сцены в произвольном порядке: поток найма и кнопки префаба
            // могут быть уже освобождены, поэтому каждая отписка под своей проверкой
            if (_flow != null)
            {
                _flow.Changed -= HandleChanged;
                _flow.PlacementRejected -= HandlePlacementRejected;
                _flow.PurchaseRejected -= HandlePurchaseRejected;
            }

            if (_optionActions != null && _optionSlots != null)
            {
                int count = Mathf.Min(_optionSlots.Length, _optionActions.Length);
                for (int i = 0; i < count; i++)
                {
                    if (_optionSlots[i].Button != null && _optionActions[i] != null)
                    {
                        _optionSlots[i].Button.onClick.RemoveListener(_optionActions[i]);
                    }
                }
            }

            RemoveClickListener(_confirm, _confirmAction);
            RemoveClickListener(_cancel, _cancelAction);

            _flow = null;
            _population = null;
            _optionActions = null;
            _confirmAction = null;
            _cancelAction = null;
            _hintWarningUntil = 0f;

            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private static void RemoveClickListener(Button button, UnityAction action)
        {
            if (button != null && action != null)
            {
                button.onClick.RemoveListener(action);
            }
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void HandleChanged()
        {
            _hintWarningUntil = 0f;
            Refresh();
        }

        private void HandlePlacementRejected()
        {
            _hintWarningUntil = Time.time + RejectionSeconds;
            _hint.text = IsWallOnly(_flow.Selected) ? WallRejectionHint : RejectionHint;
            _hint.color = _warningColor;
        }

        private void HandlePurchaseRejected(string reason)
        {
            _hintWarningUntil = Time.time + RejectionSeconds;
            _hint.text = reason;
            _hint.color = _warningColor;
        }

        private void Refresh()
        {
            bool idle = _flow.CurrentPhase == RecruitFlow.Phase.Idle;
            _panel.SetActive(!idle);
            if (idle)
            {
                return;
            }

            bool choosing = _flow.CurrentPhase == RecruitFlow.Phase.Choosing;
            _title.text = _flow.SourceName + " — найм";
            _choosing.SetActive(choosing);
            _confirm.gameObject.SetActive(choosing);

            if (_costText != null)
            {
                _costText.text = BuildCostText();
            }

            if (_populationText != null)
            {
                bool showPopulation = _population != null;
                _populationText.gameObject.SetActive(showPopulation);
                if (showPopulation)
                {
                    _populationText.text = "Население: " + _population.Current + "/"
                        + _population.HousingCapacity + " · свободно " + _population.Available
                        + " · прокорм: " + _population.FeedableCapacity;
                }
            }

            if (choosing)
            {
                _confirm.interactable = _flow.CanAffordSelected && _flow.CanAddPopulation && _flow.CanFitInBarracks;
            }

            int optionCount = _flow.Options.Count;
            for (int i = 0; i < _optionSlots.Length; i++)
            {
                bool visible = i < optionCount;
                _optionSlots[i].Button.gameObject.SetActive(visible);
                if (!visible)
                {
                    continue;
                }

                _optionSlots[i].Label.text = _flow.Options[i].DisplayName;
                _optionSlots[i].Background.color = i == _flow.SelectedIndex ? _selectedColor : _normalColor;
            }

            _count.text = "В отряде: " + _flow.Count;
            string hint = choosing ? ChoosingHintFor(_flow) : (IsWallOnly(_flow.Selected) ? WallPlacingHint : PlacingHint);
            _hint.color = hint == ChoosingHint || !choosing ? Color.white : _warningColor;
            _hint.text = hint;

            // панель включается в этом же кадре: ContentSizeFitter пересчитывает высоту только при
            // принудительном ребилде, иначе она остаётся нулевой до следующей раскладки
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_panel.transform);
        }

        // Стоимость отряда: цена юнита × число юнитов; пустая стоимость — бесплатный юнит.
        private string BuildCostText()
        {
            UnitCatalog.Unit? selected = _flow.Selected;
            if (!selected.HasValue)
            {
                return string.Empty;
            }

            IReadOnlyList<ResourceAmount> cost = RecruitPurchase.AggregateCost(selected.Value.Cost, _flow.Count);
            if (cost.Count == 0)
            {
                return "Цена: Бесплатно";
            }

            var builder = new StringBuilder("Цена: ");
            for (int i = 0; i < cost.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(ResourceDisplayNames.Get(cost[i].Type));
                builder.Append(' ');
                builder.Append(cost[i].Amount.ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        // Почему подтверждение недоступно: причина важнее общей подсказки, иначе игрок не понимает,
        // что казарма открылась, но нанять сейчас нельзя.
        private static string ChoosingHintFor(RecruitFlow flow)
        {
            if (!flow.CanAddPopulation)
            {
                return PopulationBlockedHint;
            }

            if (!flow.CanFitInBarracks)
            {
                return BarracksFullHint;
            }

            if (!flow.CanAffordSelected)
            {
                return NoResourcesHint;
            }

            return ChoosingHint;
        }

        // Подсказки постановки зависят от выбранного юнита: лучника можно поставить только на стену.
        private static bool IsWallOnly(UnitCatalog.Unit? unit)
        {
            return unit.HasValue && unit.Value.Config != null && unit.Value.Config.WallOnly;
        }
    }
}
