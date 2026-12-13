using System;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.Tests.EditMode
{
    public sealed class WaveHudViewTests
    {
        private ViewFixture _fixture;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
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
        }

        [Test]
        public void Bind_ActiveWaveStatus_ShowsLocalizedMetricsAndEnablesSkip()
        {
            WaveStatus status = new WaveStatus(2, 3, 14, 5, 4.2f, true, false);

            _fixture.View.Bind(() => status, () => { });

            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "An authored wave status must make the wave panel visible.");
            Assert.That(_fixture.WaveText.text, Is.EqualTo("Волна 2/3"),
                "The wave label must identify the current wave and total wave count.");
            Assert.That(_fixture.EnemiesText.text, Is.EqualTo("В волне: 14"),
                "The wave label must show the authored enemy composition count.");
            Assert.That(_fixture.AliveText.text, Is.EqualTo("Живых: 5"),
                "The wave HUD must show the current number of live enemies.");
            Assert.That(_fixture.CountdownText.text, Is.EqualTo("До следующей: 5 с"),
                "The countdown must round fractional seconds upward for player-facing timing.");
            Assert.That(_fixture.SkipButton.interactable, Is.True,
                "The skip control must be enabled when the status permits an early start.");
        }

        [Test]
        public void Bind_FinishedWaveStatus_ShowsFinishedLabelAndDisablesSkip()
        {
            WaveStatus status = new WaveStatus(3, 3, 20, 0, 0f, false, true);

            _fixture.View.Bind(() => status, () => { });

            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "A finished configured battle still has a visible wave panel for its outcome state.");
            Assert.That(_fixture.CountdownText.text, Is.EqualTo("Волны закончились"),
                "A finished wave sequence must replace the countdown with the finished label.");
            Assert.That(_fixture.SkipButton.interactable, Is.False,
                "The skip control must be disabled after the final wave has finished.");
        }

        [Test]
        public void Bind_ZeroTotalWaves_HidesPanelEvenWhenOtherMetricsArePopulated()
        {
            WaveStatus status = new WaveStatus(2, 0, 14, 5, 4.2f, true, false);

            _fixture.View.Bind(() => status, () => { });

            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "A zero-wave status must hide the HUD instead of presenting meaningless metrics.");
        }

        [Test]
        public void Bind_DefaultWaveStatus_HidesPanel()
        {
            WaveStatus status = default(WaveStatus);

            _fixture.View.Bind(() => status, () => { });

            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "The default wave status must keep the HUD hidden when no wave configuration exists.");
        }

        [Test]
        public void Bind_CannotSkip_DisablesSkipButton()
        {
            WaveStatus status = new WaveStatus(2, 3, 14, 5, 4.2f, false, false);

            _fixture.View.Bind(() => status, () => { });

            Assert.That(_fixture.SkipButton.interactable, Is.False,
                "The skip control must mirror a status that forbids skipping.");
        }

        [Test]
        public void SkipButton_InvokesBoundCallbackOnceAndDoesNothingAfterDispose()
        {
            int skipCalls = 0;
            WaveStatus status = new WaveStatus(1, 3, 8, 0, 10f, true, false);

            _fixture.View.Bind(() => status, () => skipCalls++);
            _fixture.SkipButton.onClick.Invoke();

            Assert.That(skipCalls, Is.EqualTo(1),
                "One skip click must invoke the bound skip action exactly once.");

            _fixture.View.Dispose();
            _fixture.SkipButton.onClick.Invoke();

            Assert.That(skipCalls, Is.EqualTo(1),
                "A skip click after disposal must not invoke a stale callback.");
        }

        [Test]
        public void Tick_RefreshesCountdownAndLiveEnemyTextFromChangedStatus()
        {
            WaveStatus status = new WaveStatus(2, 3, 14, 5, 4.2f, true, false);
            _fixture.View.Bind(() => status, () => { });

            status = new WaveStatus(2, 3, 14, 2, 3.1f, true, false);
            _fixture.View.Tick();

            Assert.That(_fixture.CountdownText.text, Is.EqualTo("До следующей: 4 с"),
                "Tick must refresh the countdown from the latest status and ceil it for display.");
            Assert.That(_fixture.AliveText.text, Is.EqualTo("Живых: 2"),
                "Tick must refresh the live-enemy label from the latest status.");
        }

        [Test]
        public void DoubleBind_ReplacesOldSkipListenerWithOnlyTheLatestCallback()
        {
            int oldSkipCalls = 0;
            int latestSkipCalls = 0;
            WaveStatus firstStatus = new WaveStatus(1, 3, 8, 0, 10f, true, false);
            WaveStatus latestStatus = new WaveStatus(2, 3, 14, 5, 4f, true, false);

            _fixture.View.Bind(() => firstStatus, () => oldSkipCalls++);
            _fixture.View.Bind(() => latestStatus, () => latestSkipCalls++);
            _fixture.SkipButton.onClick.Invoke();

            Assert.That(oldSkipCalls, Is.EqualTo(0),
                "A second bind must remove the old skip listener instead of leaking it.");
            Assert.That(latestSkipCalls, Is.EqualTo(1),
                "A skip click after rebinding must invoke only the latest callback once.");
        }

        [Test]
        public void BindAfterDispose_RebindsAndUsesTheNewSkipCallback()
        {
            int oldSkipCalls = 0;
            int newSkipCalls = 0;
            WaveStatus status = new WaveStatus(1, 3, 8, 0, 10f, true, false);

            _fixture.View.Bind(() => status, () => oldSkipCalls++);
            _fixture.View.Dispose();
            _fixture.View.Bind(() => status, () => newSkipCalls++);
            _fixture.SkipButton.onClick.Invoke();

            Assert.That(oldSkipCalls, Is.EqualTo(0),
                "Disposing before rebinding must leave no old callback reachable.");
            Assert.That(newSkipCalls, Is.EqualTo(1),
                "Binding after disposal must restore one functioning skip callback.");
            Assert.That(_fixture.Panel.activeSelf, Is.True,
                "A successful bind after disposal must restore the configured panel visibility.");
        }

        [Test]
        public void DoubleDisposeAndTickAfterDispose_AreSafeAndLeavePanelHidden()
        {
            WaveStatus status = new WaveStatus(1, 3, 8, 0, 10f, true, false);
            _fixture.View.Bind(() => status, () => { });

            Assert.DoesNotThrow(
                () =>
                {
                    _fixture.View.Dispose();
                    _fixture.View.Dispose();
                    _fixture.View.Tick();
                },
                "Dispose must be idempotent and Tick after disposal must not throw.");
            Assert.That(_fixture.Panel.activeSelf, Is.False,
                "Disposal must leave the wave panel hidden even after a subsequent Tick.");
        }

        private static ViewFixture CreateFixture()
        {
            GameObject root = new GameObject(
                "WaveHudViewTests Root",
                typeof(RectTransform),
                typeof(Canvas));
            WaveHudView view = root.AddComponent<WaveHudView>();

            GameObject panel = new GameObject("Panel", typeof(RectTransform));
            panel.transform.SetParent(root.transform, false);
            TMP_Text waveText = CreateText("WaveText", panel.transform);
            TMP_Text enemiesText = CreateText("EnemiesText", panel.transform);
            TMP_Text aliveText = CreateText("AliveText", panel.transform);
            TMP_Text countdownText = CreateText("CountdownText", panel.transform);
            Button skipButton = CreateButton("SkipButton", panel.transform);

            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = panel;
            serialized.FindProperty("_waveText").objectReferenceValue = waveText;
            serialized.FindProperty("_enemiesText").objectReferenceValue = enemiesText;
            serialized.FindProperty("_aliveText").objectReferenceValue = aliveText;
            serialized.FindProperty("_countdownText").objectReferenceValue = countdownText;
            serialized.FindProperty("_skipButton").objectReferenceValue = skipButton;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return new ViewFixture
            {
                Root = root,
                View = view,
                Panel = panel,
                WaveText = waveText,
                EnemiesText = enemiesText,
                AliveText = aliveText,
                CountdownText = countdownText,
                SkipButton = skipButton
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
            public WaveHudView View;
            public GameObject Panel;
            public TMP_Text WaveText;
            public TMP_Text EnemiesText;
            public TMP_Text AliveText;
            public TMP_Text CountdownText;
            public Button SkipButton;
        }
    }
}
