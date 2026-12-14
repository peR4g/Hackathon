using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.UI
{
    // Тонкая вьюха короля в правом нижнем углу: показывает спрайт текущего настроения. Картинки
    // авторингованы в префабе (по одной на состояние), логика — в KingMood, которую вьюха только тикает.
    // Смена настроения задерживается KingMood.ReactionSeconds, поэтому кадры не мелькают.
    // Квадрат-подложка, отступ, масштаб короля и сам спрайт настраиваются в инспекторе: правка поля
    // пересобирает раскладку на следующем кадре (OnValidate копит флаг, раскладку применяет Update —
    // в OnValidate RectTransform'ы шлют SendMessage, и Unity ругается предупреждением).
    [ExecuteAlways]
    public sealed class KingView : MonoBehaviour
    {
        private const float PortraitBaseHeight = 320f;
        private const float PortraitBaseAspect = 16f / 9f;

        [Header("Король")]
        [Tooltip("Квадрат-подложка в правом нижнем углу")]
        [SerializeField] private RectTransform _frame;

        [Tooltip("Картинка короля внутри квадрата")]
        [SerializeField] private Image _portrait;

        [Header("Картинки состояний")]
        [Tooltip("Покой. Файл в Art/Anastasia: KingIdle.png")]
        [SerializeField] private Sprite _idle;

        [Tooltip("Поставлено здание. Файл в Art/Anastasia: KingBuilding.png")]
        [SerializeField] private Sprite _buildingPlaced;

        [Tooltip("Отправлен отряд из казармы. Файл в Art/Anastasia: KingArmy.png")]
        [SerializeField] private Sprite _armySent;

        [Tooltip("Ратуша уничтожена. Файл в Art/Anastasia: KingTownHallDestroyed.png")]
        [SerializeField] private Sprite _townHallDestroyed;

        [Header("Раскладка")]
        [Tooltip("Сторона квадрата в пикселях при 1080p")]
        [SerializeField] private float _frameSize = PortraitBaseHeight * 1.5f;

        [Tooltip("Отступ квадрата от правого края; 0 — вплотную к краю")]
        [SerializeField] private float _cornerInset;

        [Tooltip("Отступ снизу: поднимает короля над нижней панелью постройки")]
        [SerializeField] private float _bottomInset;

        [Tooltip("Цвет квадрата; альфа 1 — непрозрачный, ниже 1 — видно игру сквозь него")]
        [SerializeField] private Color _frameColor = new Color(0.09f, 0.09f, 0.12f, 1f);

        [Tooltip("Масштаб короля по высоте квадрата; 1 — во всю высоту квадрата, 1.5 — на 50% крупнее")]
        [SerializeField] private float _portraitScale = 1f;

        [Tooltip("Сколько секунд держится эмоция. Меняет длительность следующих реакций, идущую не укорачивает")]
        [Range(0.1f, 10f)]
        [SerializeField] private float _reactionSeconds = 2.5f;

        private KingMood _mood;
        private bool _bound;
        private bool _layoutQueued;
        private bool _reactionTimeQueued;

        public KingMood.State Current => _mood != null ? _mood.Current : KingMood.State.Idle;

        // Раскладка по значениям полей: квадрат вплотную к правому нижнему углу, король — на его
        // нижней кромке по центру. Правка полей в инспекторе ставит флаг, Update применяет.
        // Значения пишутся только при расхождении, чтобы перекомпиляция не помечала сцену изменённой.
        [ContextMenu("Разложить короля по полям")]
        public void ApplyLayout()
        {
            _layoutQueued = false;

            if (_frame != null)
            {
                Write(_frame, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
                    new Vector2(-_cornerInset, _bottomInset), new Vector2(_frameSize, _frameSize));

                Image frameImage = _frame.GetComponent<Image>();
                if (frameImage != null && frameImage.color != _frameColor)
                {
                    frameImage.color = _frameColor;
                }
            }

            if (_portrait == null)
            {
                return;
            }

            float height = _frameSize * Mathf.Max(_portraitScale, 0.01f);
            Write(_portrait.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                Vector2.zero, new Vector2(height * PortraitBaseAspect, height));
        }

        private static void Write(RectTransform target, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 position, Vector2 size)
        {
            if (target.anchorMin != anchorMin) target.anchorMin = anchorMin;
            if (target.anchorMax != anchorMax) target.anchorMax = anchorMax;
            if (target.pivot != pivot) target.pivot = pivot;
            if (target.anchoredPosition != position) target.anchoredPosition = position;
            if (target.sizeDelta != size) target.sizeDelta = size;
        }

        private void OnValidate()
        {
            _layoutQueued = true;
            _reactionTimeQueued = true;
        }

        // Update есть только ради раскладки и таймера в режиме редактирования: Unity не даёт трогать
        // RectTransform прямо из OnValidate. В Play кадр и так идёт — флаги обрабатываются сразу.
        private void Update()
        {
            if (_layoutQueued)
            {
                ApplyLayout();
            }

            if (_reactionTimeQueued)
            {
                ApplyReactionTime();
            }
        }

        // Переносит поле _reactionSeconds в живое настроение. Значение вне диапазона отбрасывается,
        // чтобы недописанное число в инспекторе не ломало реакции.
        public void ApplyReactionTime()
        {
            _reactionTimeQueued = false;

            if (_mood == null || !(_reactionSeconds > 0f) || float.IsInfinity(_reactionSeconds))
            {
                return;
            }

            _mood.SetReactionSeconds(_reactionSeconds);
        }

        public void Bind(KingMood mood)
        {
            if (_bound)
            {
                return;
            }

            if (_portrait == null || _idle == null || _buildingPlaced == null || _armySent == null
                || _townHallDestroyed == null)
            {
                Debug.LogError($"{nameof(KingView)}: prefab wiring is incomplete (portrait or sprites).");
                return;
            }

            _mood = mood;
            _bound = true;
            ApplyReactionTime(); // значение из инспектора важнее умолчания бустраппера
            Apply(KingMood.State.Idle);
        }

        // Вызывается бустраппером каждый кадр: возврат в покой по таймеру.
        public void Tick(float deltaTime)
        {
            if (_mood != null && _mood.Tick(deltaTime))
            {
                Apply(KingMood.State.Idle);
            }
        }

        public void React(KingMood.State reaction)
        {
            if (_mood == null)
            {
                return;
            }

            if (_mood.React(reaction))
            {
                Apply(reaction);
            }
        }

        public void Dispose()
        {
            _mood = null;
            _bound = false;
            _portrait.sprite = _idle;
        }

        private void Apply(KingMood.State state)
        {
            _portrait.sprite = state switch
            {
                KingMood.State.BuildingPlaced => _buildingPlaced,
                KingMood.State.ArmySent => _armySent,
                KingMood.State.TownHallDestroyed => _townHallDestroyed,
                _ => _idle
            };
        }
    }
}
