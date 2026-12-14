using System;
using Hackathon.Core;
using Hackathon.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Tests.EditMode
{
    public sealed class EndScreenViewTests
    {
        private ViewFixture _fixture;
        private GameStateEvent _stateChanged;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _stateChanged = ScriptableObject.CreateInstance<GameStateEvent>();
            _fixture = CreateFixture();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            if (_fixture != null && _fixture.Root != null)
            {
                UnityEngine.Object.DestroyImmediate(_fixture.Root);
            }

            _fixture = null;

            if (_stateChanged != null)
            {
                UnityEngine.Object.DestroyImmediate(_stateChanged);
            }

            _stateChanged = null;
        }

        [Test]
        public void Bind_HidesPanelUntilOutcomeAndShowsLocalizedResultForWonOrLost()
        {
            _fixture.View.Bind(_stateChanged);

            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "Binding must start the passive end-screen panel hidden.");

            _stateChanged.Raise(GameState.Won);
            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "The end screen must become visible when the game is won.");
            Assert.That(_fixture.ResultText.text, Is.EqualTo("Победа"),
                "The Won state must display the localized victory result.");

            _stateChanged.Raise(GameState.Lost);
            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "The end screen must remain visible when the game is lost.");
            Assert.That(_fixture.ResultText.text, Is.EqualTo("Поражение"),
                "The Lost state must display the localized defeat result.");
        }

        [Test]
        public void Bind_PlayingOrPausedState_HidesPanel()
        {
            _fixture.View.Bind(_stateChanged);
            _stateChanged.Raise(GameState.Won);
            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "A preceding outcome provides a visible state to verify subsequent hiding.");

            _stateChanged.Raise(GameState.Playing);
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "The end screen must hide while the game is Playing.");

            _stateChanged.Raise(GameState.Won);
            _stateChanged.Raise(GameState.Paused);
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "The end screen must hide while the game is Paused.");
        }

        [Test]
        public void QuitButton_InvokesProvidedQuitCallbackExactlyOnce()
        {
            int quitCalls = 0;

            _fixture.View.Bind(_stateChanged, () => quitCalls++);
            _fixture.QuitButton.onClick.Invoke();

            Assert.That(quitCalls, Is.EqualTo(1),
                "One Quit click must invoke the supplied quit callback exactly once.");
        }

        [Test]
        public void DoubleBind_UsesLatestQuitCallbackAndKeepsOneStateSubscription()
        {
            int oldQuitCalls = 0;
            int latestQuitCalls = 0;

            _fixture.View.Bind(_stateChanged, () => oldQuitCalls++);
            _fixture.View.Bind(_stateChanged, () => latestQuitCalls++);
            _stateChanged.Raise(GameState.Won);
            _fixture.QuitButton.onClick.Invoke();

            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "One Won event after double bind must still show the end screen.");
            Assert.That(oldQuitCalls, Is.EqualTo(0),
                "A second bind must remove the old Quit callback.");
            Assert.That(latestQuitCalls, Is.EqualTo(1),
                "One Quit click after double bind must invoke only the latest callback once.");
        }

        [Test]
        public void Dispose_UnsubscribesStateAndQuitListeners()
        {
            int quitCalls = 0;

            _fixture.View.Bind(_stateChanged, () => quitCalls++);
            _fixture.View.Dispose();
            _stateChanged.Raise(GameState.Won);
            _fixture.QuitButton.onClick.Invoke();

            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "A disposed end screen must stay hidden when a later Won event is raised.");
            Assert.That(quitCalls, Is.EqualTo(0),
                "A Quit click after disposal must not invoke the stale callback.");
        }

        [Test]
        public void DoubleDisposeAndBindAfterDispose_AreSafe()
        {
            _fixture.View.Bind(_stateChanged);

            Assert.DoesNotThrow(
                () =>
                {
                    _fixture.View.Dispose();
                    _fixture.View.Dispose();
                    _fixture.View.Bind(_stateChanged);
                },
                "Dispose must be idempotent and rebinding after disposal must not throw.");
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "A rebind must begin with the end screen hidden until an outcome is raised.");
        }

        private static ViewFixture CreateFixture()
        {
            GameObject root = new GameObject(
                "EndScreenViewTests Root",
                typeof(RectTransform),
                typeof(Canvas));
            EndScreenView view = root.AddComponent<EndScreenView>();

            GameObject panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(root.transform, false);
            TMP_Text resultText = CreateText("ResultText", panel.transform);
            Button quitButton = CreateButton("QuitButton", panel.transform);

            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = panel;
            serialized.FindProperty("_resultText").objectReferenceValue = resultText;
            serialized.FindProperty("_quitButton").objectReferenceValue = quitButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return new ViewFixture
            {
                Root = root,
                View = view,
                Panel = panel,
                ResultText = resultText,
                QuitButton = quitButton
            };
        }

        private static TMP_Text CreateText(string name, Transform parent)
        {
            GameObject textObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);
            return textObject.GetComponent<TextMeshProUGUI>();
        }

        private static Button CreateButton(string name, Transform parent)
        {
            GameObject buttonObject = new GameObject(
                name,
                typeof(RectTransform),
                typeof(Image),
                typeof(Button));
            buttonObject.transform.SetParent(parent, false);

            Image image = buttonObject.GetComponent<Image>();
            Button button = buttonObject.GetComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private sealed class ViewFixture
        {
            public GameObject Root;
            public EndScreenView View;
            public GameObject Panel;
            public TMP_Text ResultText;
            public Button QuitButton;
        }
    }
}
