using Hackathon.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hackathon.Tests.EditMode
{
    // Раскладка короля: квадрат вплотную к правому нижнему углу, король по центру нижней кромки
    // и не выходит за квадрат; размеры и отступ берутся из полей инспектора.
    public sealed class KingViewTests
    {
        private GameObject _root;
        private RectTransform _frame;
        private Image _portrait;
        private KingView _view;
        private Sprite _sprite;
        private Texture2D _texture;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("King", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var frameObject = new GameObject("Frame", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            _frame = (RectTransform)frameObject.transform;
            _frame.SetParent(_root.transform, false);

            var portraitObject = new GameObject("Portrait", typeof(RectTransform), typeof(Image));
            _portrait = portraitObject.GetComponent<Image>();
            _portrait.rectTransform.SetParent(_frame, false);

            _texture = new Texture2D(16, 9);
            _sprite = Sprite.Create(_texture, new Rect(0f, 0f, 16f, 9f), new Vector2(0.5f, 0.5f));

            _view = _root.AddComponent<KingView>();
            SetField("_frame", _frame);
            SetField("_portrait", _portrait);
            SetField("_idle", _sprite);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_sprite);
            Object.DestroyImmediate(_texture);
        }

        [Test]
        public void ApplyLayout_FlushesTheFrameIntoTheBottomRightCorner()
        {
            _view.ApplyLayout();

            Assert.That(_frame.anchorMin, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(_frame.anchorMax, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(_frame.pivot, Is.EqualTo(new Vector2(1f, 0f)));
            Assert.That(_frame.anchoredPosition, Is.EqualTo(Vector2.zero), "No inset means no gap to the corner.");
            Assert.That(_frame.sizeDelta.x, Is.EqualTo(_frame.sizeDelta.y), "The frame is a square.");
        }

        [Test]
        public void ApplyLayout_KeepsTheFrameSquareAtTheAuthoredSize()
        {
            _view.ApplyLayout();

            Assert.That(_frame.sizeDelta, Is.EqualTo(new Vector2(480f, 480f)));
        }

        [Test]
        public void ApplyLayout_PutsTheKingOnTheBottomEdgeCenteredAndClippedByTheFrame()
        {
            _view.ApplyLayout();

            Assert.That(_portrait.rectTransform.anchorMin, Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(_portrait.rectTransform.anchorMax, Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(_portrait.rectTransform.pivot, Is.EqualTo(new Vector2(0.5f, 0f)));
            Assert.That(_portrait.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));

            Rect portrait = _portrait.rectTransform.rect;
            Rect frame = _frame.rect;
            Assert.That(portrait.xMin, Is.EqualTo(-portrait.width * 0.5f), "The king is centered on the frame.");
            Assert.That(portrait.yMin, Is.Zero, "The king stands on the bottom edge.");
            Assert.That(portrait.width, Is.GreaterThan(frame.width), "The wide king sprite overflows and is cut by the mask.");
            Assert.That(_frame.GetComponent<RectMask2D>(), Is.Not.Null, "Without the mask the king would spill outside the square.");
        }

        [Test]
        public void ApplyLayout_ScalesTheKingTogetherWithTheFrame()
        {
            SetField("_frameSize", 600f);
            SetField("_portraitScale", 1.6f);

            _view.ApplyLayout();

            Assert.That(_frame.sizeDelta, Is.EqualTo(new Vector2(600f, 600f)));
            Assert.That(_portrait.rectTransform.rect.height, Is.EqualTo(960f).Within(0.01f));
            Assert.That(_portrait.rectTransform.rect.width, Is.EqualTo(1706.6667f).Within(0.01f));
        }

        [Test]
        public void ApplyLayout_WithInset_MovesTheFrameOffTheCorner()
        {
            SetField("_cornerInset", 12f);
            SetField("_bottomInset", 12f);

            _view.ApplyLayout();

            Assert.That(_frame.anchoredPosition, Is.EqualTo(new Vector2(-12f, 12f)));
        }

        [Test]
        public void ApplyLayout_WithBottomInset_LiftsTheFrameAboveTheBuildBar()
        {
            SetField("_bottomInset", 140f);

            _view.ApplyLayout();

            Assert.That(_frame.anchoredPosition, Is.EqualTo(new Vector2(0f, 140f)));
        }

        [Test]
        public void ApplyLayout_FrameIsOpaqueByDefault()
        {
            _view.ApplyLayout();

            Assert.That(_frame.GetComponent<Image>().color.a, Is.EqualTo(1f), "The game must not show through the square.");
        }

        [Test]
        public void ApplyLayout_FrameColorGoesToTheFrameImage()
        {
            var color = new Color(0.2f, 0.3f, 0.4f, 0.5f);
            SetField("_frameColor", color);

            _view.ApplyLayout();

            Assert.That(_frame.GetComponent<Image>().color, Is.EqualTo(color));
        }

        [Test]
        public void ApplyLayout_Twice_KeepsTheSameLayout()
        {
            SetField("_cornerInset", 8f);

            _view.ApplyLayout();
            Rect frame = _frame.rect;
            Vector2 position = _frame.anchoredPosition;
            Rect portrait = _portrait.rectTransform.rect;

            _view.ApplyLayout();

            Assert.That(_frame.rect, Is.EqualTo(frame));
            Assert.That(_frame.anchoredPosition, Is.EqualTo(position));
            Assert.That(_portrait.rectTransform.rect, Is.EqualTo(portrait));
        }

        [Test]
        public void ApplyLayout_WithZeroScale_KeepsTheKingVisible()
        {
            SetField("_portraitScale", 0f);

            _view.ApplyLayout();

            Assert.That(_portrait.rectTransform.rect.height, Is.GreaterThan(0f));
        }

        [Test]
        public void Bind_MissingReactionSprite_LogsErrorAndKeepsState()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(".+wiring is incomplete"));

            _view.Bind(new KingMood(1f));

            Assert.That(_view.Current, Is.EqualTo(KingMood.State.Idle));
            Assert.That(_portrait.sprite, Is.Null);
        }

        [Test]
        public void Bind_ShowsTheIdleSprite()
        {
            FillSprites();

            _view.Bind(new KingMood(1f));

            Assert.That(_portrait.sprite, Is.SameAs(_sprite));
        }

        [Test]
        public void Bind_AppliesTheAuthoredReactionTime()
        {
            FillSprites();
            SetField("_reactionSeconds", 0.4f);
            var mood = new KingMood(2.5f);

            _view.Bind(mood);

            Assert.That(mood.ReactionSeconds, Is.EqualTo(0.4f), "The inspector value wins over the bootstrapper default.");
        }

        [Test]
        public void ApplyReactionTime_OutOfRange_KeepsThePreviousValue()
        {
            FillSprites();
            var mood = new KingMood(2.5f);
            _view.Bind(mood);

            SetField("_reactionSeconds", 0f);
            _view.ApplyReactionTime();

            Assert.That(mood.ReactionSeconds, Is.EqualTo(2.5f));
        }

        [Test]
        public void ApplyReactionTime_ChangesHowLongTheReactionIsHeld()
        {
            FillSprites();
            SetField("_reactionSeconds", 0.3f);
            _view.Bind(new KingMood(2.5f));

            _view.React(KingMood.State.ArmySent);
            _view.Tick(0.35f);

            Assert.That(_view.Current, Is.EqualTo(KingMood.State.Idle));
        }

        [Test]
        public void React_SwitchesTheSprite_AndDisposeRestoresIdle()
        {
            Sprite reaction = FillSprites();
            _view.Bind(new KingMood(1f));

            _view.React(KingMood.State.ArmySent);
            Assert.That(_portrait.sprite, Is.SameAs(reaction));
            Assert.That(_view.Current, Is.EqualTo(KingMood.State.ArmySent));

            _view.Dispose();
            Assert.That(_portrait.sprite, Is.SameAs(_sprite));
        }

        [Test]
        public void Tick_AfterTheReactionTime_ReturnsTheIdleSprite()
        {
            FillSprites();
            SetField("_reactionSeconds", 1f);
            _view.Bind(new KingMood(1f));
            _view.React(KingMood.State.BuildingPlaced);

            _view.Tick(1.1f);

            Assert.That(_view.Current, Is.EqualTo(KingMood.State.Idle));
            Assert.That(_portrait.sprite, Is.SameAs(_sprite));
        }

        // Заполняет реакции тем же спрайтом и возвращает его: отдельной текстуры для реакций не нужно.
        private Sprite FillSprites()
        {
            SetField("_buildingPlaced", _sprite);
            SetField("_armySent", _sprite);
            SetField("_townHallDestroyed", _sprite);
            return _sprite;
        }

        private void SetField(string name, Object value)
        {
            var serialized = new SerializedObject(_view);
            serialized.FindProperty(name).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetField(string name, float value)
        {
            var serialized = new SerializedObject(_view);
            serialized.FindProperty(name).floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private void SetField(string name, Color value)
        {
            var serialized = new SerializedObject(_view);
            serialized.FindProperty(name).colorValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
