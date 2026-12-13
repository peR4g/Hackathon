using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Hackathon.Combat
{
    // Панель найма (UGUI): показывает состояние RecruitFlow и вызывает его методы с кнопок.
    // Собирается в коде и ничего не решает сама: какую казарму открыть и куда поставить отряд, узнаёт
    // CombatBootstrapper. Текст обычный Text — TMP Essentials в проект ещё не импортированы.
    public sealed class RecruitPanelView : MonoBehaviour
    {
        // сколько секунд панель объясняет, почему клетка не подошла
        private const float RejectionSeconds = 2.5f;
        private const float PanelWidth = 320f;
        private const float PanelOffset = 16f;
        private const float RowHeight = 32f;
        private const float StepButtonWidth = 36f;
        private const float OptionLabelPadding = 10f;

        private const string ChoosingHint = "Выберите юнита и число юнитов в отряде.";
        private const string PlacingHint = "Кликните по свободной клетке внутри базы.\nEsc или правый клик — отмена.";
        private const string WallPlacingHint = "Лучники встают только на стену: кликните по свободной клетке стены (не по воротам).\nEsc или правый клик — отмена.";
        private const string RejectionHint = "Здесь точке армии стоять нельзя: клетка занята или не для юнитов.\nВыберите другую клетку.";
        private const string WallRejectionHint = "Здесь лучникам стоять нельзя: нужна свободная клетка стены, не ворота.\nВыберите другую клетку.";

        private static readonly Color PanelColor = new Color(0.09f, 0.1f, 0.13f, 0.94f);
        private static readonly Color ButtonColor = new Color(0.24f, 0.27f, 0.34f);
        private static readonly Color SelectedColor = new Color(0.18f, 0.52f, 0.3f);
        private static readonly Color WarningColor = new Color(1f, 0.72f, 0.3f);

        // строка-кнопка одного типа юнитов
        private sealed class OptionRow
        {
            public Button Button;
            public Image Image;
            public Text Label;
        }

        private readonly List<OptionRow> _optionRows = new List<OptionRow>();

        private RecruitFlow _flow;
        private Canvas _canvas;
        private EventSystem _eventSystem;
        private bool _ownsEventSystem;
        private Font _font;
        private RectTransform _panel;
        private Text _title;
        private GameObject _choosing;
        private RectTransform _optionsRoot;
        private Text _count;
        private Button _confirm;
        private Text _hint;
        private float _hintWarningUntil; // до какого Time.time держать причину отказа
        private bool _bound;

        // Курсор над панелью: клик по ней — не команда сетке. false, пока панель закрыта.
        public bool IsPointerOverPanel
        {
            get
            {
                return _bound
                    && _panel.gameObject.activeInHierarchy
                    && Mouse.current != null
                    && RectTransformUtility.RectangleContainsScreenPoint(_panel, Mouse.current.position.ReadValue(), null);
            }
        }

        public void Bind(RecruitFlow flow)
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

            _flow = flow;
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildUI();
            _flow.Changed += HandleChanged;
            _flow.PlacementRejected += HandlePlacementRejected;
            _bound = true;
            Refresh();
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

            _flow.Changed -= HandleChanged;
            _flow.PlacementRejected -= HandlePlacementRejected;
            _flow = null;
            _bound = false;
            _hintWarningUntil = 0f;
            _optionRows.Clear();
            _optionsRoot = null;
            _panel = null;

            // При выходе из Play объекты сцены разбираются в любом порядке: панель и её EventSystem могут
            // быть уже уничтожены к моменту OnDestroy владельца.
            if (_canvas != null)
            {
                DestroyOwnedObject(_canvas.gameObject);
            }

            _canvas = null;

            if (_ownsEventSystem && _eventSystem != null)
            {
                DestroyOwnedObject(_eventSystem.gameObject);
            }

            _ownsEventSystem = false;
            _eventSystem = null;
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
            _hint.color = WarningColor;
        }

        private void Refresh()
        {
            bool idle = _flow.CurrentPhase == RecruitFlow.Phase.Idle;
            _canvas.gameObject.SetActive(!idle);
            if (idle)
            {
                return;
            }

            bool choosing = _flow.CurrentPhase == RecruitFlow.Phase.Choosing;
            _title.text = _flow.SourceName + " — найм";
            _choosing.SetActive(choosing);
            _confirm.gameObject.SetActive(choosing);

            int optionCount = _flow.Options.Count;
            for (int i = 0; i < optionCount; i++)
            {
                // строки создаются по мере необходимости и дальше используются повторно
                OptionRow row = i < _optionRows.Count ? _optionRows[i] : CreateOptionRow();
                row.Button.gameObject.SetActive(true);
                row.Label.text = _flow.Options[i].DisplayName;
                row.Image.color = i == _flow.SelectedIndex ? SelectedColor : ButtonColor;
            }

            for (int i = optionCount; i < _optionRows.Count; i++)
            {
                _optionRows[i].Button.gameObject.SetActive(false);
            }

            _count.text = "Юнитов в отряде: " + _flow.Count + "  (до " + _flow.MaxCount + ")";
            _hint.color = Color.white;
            _hint.text = choosing ? ChoosingHint : (IsWallOnly(_flow.Selected) ? WallPlacingHint : PlacingHint);
        }

        // Подсказки постановки зависят от выбранного юнита: лучника можно поставить только на стену.
        private static bool IsWallOnly(UnitCatalog.Unit? unit)
        {
            return unit.HasValue && unit.Value.Config != null && unit.Value.Config.WallOnly;
        }

        // В тестовой сцене EventSystem нет — без него кнопки не получают клики. Проект на новой системе
        // ввода, поэтому модуль — InputSystemUIInputModule (действия он берёт свои по умолчанию).
        private void EnsureEventSystem()
        {
            _eventSystem = EventSystem.current;
            if (_eventSystem != null)
            {
                return;
            }

            _eventSystem = new GameObject("EventSystem").AddComponent<EventSystem>();
            _eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
            _ownsEventSystem = true;
        }

        private void BuildUI()
        {
            _canvas = new GameObject("RecruitCanvas").AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.gameObject.AddComponent<GraphicRaycaster>();

            // панель в левом верхнем углу; высоту подбирает содержимое
            _panel = CreateRect("RecruitPanel", _canvas.transform);
            _panel.anchorMin = new Vector2(0f, 1f);
            _panel.anchorMax = new Vector2(0f, 1f);
            _panel.pivot = new Vector2(0f, 1f);
            _panel.anchoredPosition = new Vector2(PanelOffset, -PanelOffset);
            _panel.sizeDelta = new Vector2(PanelWidth, 0f);
            _panel.gameObject.AddComponent<Image>().color = PanelColor;

            VerticalLayoutGroup column = _panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(12, 12, 10, 10);
            ConfigureColumn(column, 8f);
            ContentSizeFitter fitter = _panel.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _title = CreateText(_panel, 19, TextAnchor.UpperLeft, FontStyle.Bold);

            // блок выбора: строки юнитов и счётчик — виден, только пока выбирается отряд
            _choosing = CreateRect("Choosing", _panel).gameObject;
            ConfigureColumn(_choosing.AddComponent<VerticalLayoutGroup>(), 6f);
            _optionsRoot = CreateRect("UnitOptions", _choosing.transform);
            ConfigureColumn(_optionsRoot.gameObject.AddComponent<VerticalLayoutGroup>(), 4f);

            RectTransform countRow = CreateRect("Count", _choosing.transform);
            HorizontalLayoutGroup countLayout = countRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            countLayout.spacing = 8f;
            countLayout.childControlWidth = true;
            countLayout.childControlHeight = true;
            countLayout.childForceExpandWidth = false;
            countLayout.childForceExpandHeight = false;
            countLayout.childAlignment = TextAnchor.MiddleLeft;
            CreateButton(countRow, "−", delegate { _flow.ChangeCount(-1); }, StepButtonWidth);
            _count = CreateText(countRow, 16, TextAnchor.MiddleLeft);
            LayoutElement countSpace = _count.gameObject.AddComponent<LayoutElement>();
            countSpace.flexibleWidth = 1f; // «+» у правого края строки
            countSpace.minHeight = RowHeight;
            countSpace.preferredHeight = RowHeight;
            CreateButton(countRow, "+", delegate { _flow.ChangeCount(1); }, StepButtonWidth);

            _confirm = CreateButton(_panel, "Поставить точку армии", delegate { _flow.TryConfirm(); });
            CreateButton(_panel, "Отмена", delegate { _flow.Cancel(); });
            _hint = CreateText(_panel, 14, TextAnchor.UpperLeft);
        }

        private OptionRow CreateOptionRow()
        {
            RectTransform rect = CreateRect("UnitOption", _optionsRoot);
            Image image = rect.gameObject.AddComponent<Image>();
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            // строка всегда означает один и тот же порядковый номер варианта, сколько бы раз панель ни открывалась
            int optionIndex = _optionRows.Count;
            button.onClick.AddListener(delegate { _flow.TrySelect(optionIndex); });

            Text label = CreateText(rect, 16, TextAnchor.MiddleLeft);
            StretchToParent(label.rectTransform, OptionLabelPadding);

            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = RowHeight;
            element.preferredHeight = RowHeight;

            var row = new OptionRow { Button = button, Image = image, Label = label };
            _optionRows.Add(row);
            return row;
        }

        // Кнопка с подписью; preferredWidth >= 0 фиксирует ширину (иначе кнопку растягивает разметка).
        private Button CreateButton(Transform parent, string caption, UnityAction onClick, float preferredWidth = -1f)
        {
            RectTransform rect = CreateRect("Button " + caption, parent);
            Image image = rect.gameObject.AddComponent<Image>();
            image.color = ButtonColor;
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            Text label = CreateText(rect, 16, TextAnchor.MiddleCenter);
            label.text = caption;
            StretchToParent(label.rectTransform, 0f);

            LayoutElement element = rect.gameObject.AddComponent<LayoutElement>();
            element.minHeight = RowHeight;
            element.preferredHeight = RowHeight;
            if (preferredWidth >= 0f)
            {
                element.minWidth = preferredWidth;
                element.preferredWidth = preferredWidth;
                element.flexibleWidth = 0f;
            }

            return button;
        }

        private Text CreateText(Transform parent, int fontSize, TextAnchor alignment, FontStyle style = FontStyle.Normal)
        {
            RectTransform rect = CreateRect("Text", parent);
            Text text = rect.gameObject.AddComponent<Text>();
            text.font = _font;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.color = Color.white;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static RectTransform CreateRect(string objectName, Transform parent)
        {
            RectTransform rect = new GameObject(objectName).AddComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void ConfigureColumn(VerticalLayoutGroup column, float spacing)
        {
            column.spacing = spacing;
            column.childControlWidth = true;
            column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
        }

        // Растянуть на родителя, оставив слева отступ под текст.
        private static void StretchToParent(RectTransform rect, float leftPadding)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(leftPadding, 0f);
            rect.offsetMax = Vector2.zero;
        }

        private static void DestroyOwnedObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
