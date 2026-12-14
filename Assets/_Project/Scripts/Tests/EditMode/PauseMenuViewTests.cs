using System;
using Hackathon.Core;
using Hackathon.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Tests.EditMode
{
    public sealed class PauseMenuViewTests
    {
        private ViewFixture _fixture;
        private GameStateEvent _stateChanged;
        private GameStateRequestEvent _stateRequested;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _stateChanged = ScriptableObject.CreateInstance<GameStateEvent>();
            _stateRequested = ScriptableObject.CreateInstance<GameStateRequestEvent>();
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

            if (_stateRequested != null)
            {
                UnityEngine.Object.DestroyImmediate(_stateRequested);
            }

            _stateChanged = null;
            _stateRequested = null;
        }

        [Test]
        public void Bind_HidesPanelUntilPausedAndHidesItForEveryOtherGameState()
        {
            _fixture.View.Bind(_stateChanged, _stateRequested);

            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "Binding must start the passive pause panel hidden.");

            _stateChanged.Raise(GameState.Paused);
            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "The pause panel must become visible when the game enters Paused.");

            _stateChanged.Raise(GameState.Playing);
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "The pause panel must hide when the game resumes Playing.");

            _stateChanged.Raise(GameState.Won);
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "The pause panel must remain hidden for the Won state.");

            _stateChanged.Raise(GameState.Lost);
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "The pause panel must remain hidden for the Lost state.");
        }

        [Test]
        public void ContinueButton_RaisesPlayingRequestExactlyOnce()
        {
            int requestCount = 0;
            GameState requestedState = GameState.Paused;
            Action<GameState> observer = state =>
            {
                requestCount++;
                requestedState = state;
            };
            _stateRequested.Raised += observer;

            _fixture.View.Bind(_stateChanged, _stateRequested);
            _fixture.ContinueButton.onClick.Invoke();

            _stateRequested.Raised -= observer;

            Assert.That(requestCount, Is.EqualTo(1),
                "One Continue click must produce exactly one game-state request.");
            Assert.That(requestedState, Is.EqualTo(GameState.Playing),
                "Continue must request the Playing state rather than changing state locally.");
        }

        [Test]
        public void QuitButton_InvokesProvidedQuitCallbackExactlyOnce()
        {
            int quitCalls = 0;

            _fixture.View.Bind(_stateChanged, _stateRequested, () => quitCalls++);
            _fixture.QuitButton.onClick.Invoke();

            Assert.That(quitCalls, Is.EqualTo(1),
                "One Quit click must invoke the supplied quit callback exactly once.");
        }

        [Test]
        public void DoubleBind_KeepsOneSubscriptionAndUsesLatestCallbacks()
        {
            int requestCount = 0;
            int oldQuitCount = 0;
            int latestQuitCount = 0;
            Action<GameState> requestObserver = state => requestCount++;

            _stateRequested.Raised += requestObserver;
            _fixture.View.Bind(_stateChanged, _stateRequested, () => oldQuitCount++);
            _fixture.View.Bind(_stateChanged, _stateRequested, () => latestQuitCount++);
            _stateChanged.Raise(GameState.Paused);
            _fixture.ContinueButton.onClick.Invoke();
            _fixture.QuitButton.onClick.Invoke();
            _stateRequested.Raised -= requestObserver;

            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "One Paused event after double bind must show the panel through one state subscription.");
            Assert.That(requestCount, Is.EqualTo(1),
                "One Continue click after double bind must raise one request.");
            Assert.That(oldQuitCount, Is.EqualTo(0),
                "A second bind must remove the old Quit callback.");
            Assert.That(latestQuitCount, Is.EqualTo(1),
                "One Quit click after double bind must invoke only the latest callback once.");
        }

        [Test]
        public void Dispose_UnsubscribesStateAndButtonListeners()
        {
            int requestCount = 0;
            int quitCount = 0;
            Action<GameState> observer = state => requestCount++;
            _stateRequested.Raised += observer;

            _fixture.View.Bind(_stateChanged, _stateRequested, () => quitCount++);
            _fixture.View.Dispose();
            _stateChanged.Raise(GameState.Paused);
            _fixture.ContinueButton.onClick.Invoke();
            _fixture.QuitButton.onClick.Invoke();
            _stateRequested.Raised -= observer;

            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "A disposed pause view must stay hidden when a later Paused event is raised.");
            Assert.That(requestCount, Is.EqualTo(0),
                "A Continue click after disposal must not raise a state request.");
            Assert.That(quitCount, Is.EqualTo(0),
                "A Quit click after disposal must not invoke the stale callback.");
        }

        [Test]
        public void DoubleDisposeAndBindAfterDispose_AreSafe()
        {
            _fixture.View.Bind(_stateChanged, _stateRequested);

            Assert.DoesNotThrow(
                () =>
                {
                    _fixture.View.Dispose();
                    _fixture.View.Dispose();
                    _fixture.View.Bind(_stateChanged, _stateRequested);
                },
                "Dispose must be idempotent and rebinding after disposal must not throw.");
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "A rebind must begin with the pause panel hidden until Paused is raised.");
        }

        private static ViewFixture CreateFixture()
        {
            GameObject root = new GameObject(
                "PauseMenuViewTests Root",
                typeof(RectTransform),
                typeof(Canvas));
            PauseMenuView view = root.AddComponent<PauseMenuView>();

            GameObject panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(root.transform, false);
            Button continueButton = CreateButton("ContinueButton", panel.transform);
            Button quitButton = CreateButton("QuitButton", panel.transform);

            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = panel;
            serialized.FindProperty("_continueButton").objectReferenceValue = continueButton;
            serialized.FindProperty("_quitButton").objectReferenceValue = quitButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return new ViewFixture
            {
                Root = root,
                View = view,
                Panel = panel,
                ContinueButton = continueButton,
                QuitButton = quitButton
            };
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
            public PauseMenuView View;
            public GameObject Panel;
            public Button ContinueButton;
            public Button QuitButton;
        }
    }
}
