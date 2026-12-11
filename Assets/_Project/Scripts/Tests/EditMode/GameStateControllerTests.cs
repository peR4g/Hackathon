using System;
using System.Collections.Generic;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class GameStateControllerTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Constructor_StartsInPlayingAndReportsGameplayActive()
        {
            GameStateController controller = CreateController(out _);

            Assert.That(
                controller.CurrentState,
                Is.EqualTo(GameState.Playing),
                "A new controller always starts in the Playing state.");
            Assert.That(
                controller.IsGameplayActive,
                Is.True,
                "The initial Playing state is gameplay-active.");
            Assert.That(
                controller.IsPaused,
                Is.False,
                "The initial Playing state is not paused.");
        }

        [TestCase(GameState.Paused)]
        [TestCase(GameState.Won)]
        [TestCase(GameState.Lost)]
        public void TrySetState_FromPlaying_AllowsConfiguredDestination(GameState nextState)
        {
            GameStateController controller = CreateController(out GameStateEvent stateChangedEvent);
            int eventCount = 0;
            GameState receivedState = GameState.Playing;
            stateChangedEvent.Raised += state =>
            {
                eventCount++;
                receivedState = state;
            };

            bool changed = controller.TrySetState(nextState);

            Assert.That(
                changed,
                Is.True,
                $"Playing permits the configured transition to {nextState}.");
            Assert.That(
                controller.CurrentState,
                Is.EqualTo(nextState),
                $"A valid transition stores the destination state {nextState}.");
            Assert.That(
                eventCount,
                Is.EqualTo(1),
                "Each valid state change raises the state-changed event exactly once.");
            Assert.That(
                receivedState,
                Is.EqualTo(nextState),
                "The state-changed event carries the destination state.");
        }

        [Test]
        public void TrySetState_FromPausedToPlayingRestoresGameplay()
        {
            GameStateController controller = CreateController(out GameStateEvent stateChangedEvent);
            controller.TrySetState(GameState.Paused);
            int eventCount = 0;
            stateChangedEvent.Raised += _ => eventCount++;

            bool changed = controller.TrySetState(GameState.Playing);

            Assert.That(
                changed,
                Is.True,
                "Paused permits returning to Playing.");
            Assert.That(
                controller.CurrentState,
                Is.EqualTo(GameState.Playing),
                "Paused-to-Playing restores the active game state.");
            Assert.That(
                controller.IsGameplayActive,
                Is.True,
                "Returning to Playing re-enables gameplay activity.");
            Assert.That(
                controller.IsPaused,
                Is.False,
                "Returning to Playing clears the paused state.");
            Assert.That(
                eventCount,
                Is.EqualTo(1),
                "Paused-to-Playing raises one state-changed event.");
        }

        [Test]
        public void TrySetState_FromWonToPlayingRestartsGameplay()
        {
            GameStateController controller = CreateController(out GameStateEvent stateChangedEvent);
            controller.TrySetState(GameState.Won);
            int eventCount = 0;
            stateChangedEvent.Raised += _ => eventCount++;

            bool changed = controller.TrySetState(GameState.Playing);

            Assert.That(
                changed,
                Is.True,
                "Won permits returning to Playing for a new run.");
            Assert.That(
                controller.CurrentState,
                Is.EqualTo(GameState.Playing),
                "Won-to-Playing stores the active game state.");
            Assert.That(
                eventCount,
                Is.EqualTo(1),
                "Won-to-Playing raises one state-changed event.");
        }

        [Test]
        public void TrySetState_FromLostToPlayingRestartsGameplay()
        {
            GameStateController controller = CreateController(out GameStateEvent stateChangedEvent);
            controller.TrySetState(GameState.Lost);
            int eventCount = 0;
            stateChangedEvent.Raised += _ => eventCount++;

            bool changed = controller.TrySetState(GameState.Playing);

            Assert.That(
                changed,
                Is.True,
                "Lost permits returning to Playing for a new run.");
            Assert.That(
                controller.CurrentState,
                Is.EqualTo(GameState.Playing),
                "Lost-to-Playing stores the active game state.");
            Assert.That(
                eventCount,
                Is.EqualTo(1),
                "Lost-to-Playing raises one state-changed event.");
        }

        [TestCase(GameState.Won, GameState.Lost)]
        [TestCase(GameState.Lost, GameState.Won)]
        [TestCase(GameState.Won, GameState.Paused)]
        [TestCase(GameState.Lost, GameState.Paused)]
        [TestCase(GameState.Paused, GameState.Won)]
        [TestCase(GameState.Paused, GameState.Lost)]
        public void TrySetState_InvalidTransitionReturnsFalseAndLogsError(
            GameState currentState,
            GameState nextState)
        {
            GameStateController controller = CreateController(out _);
            controller.TrySetState(currentState);
            LogAssert.Expect(
                LogType.Error,
                $"Invalid game state transition from {currentState} to {nextState}.");

            bool changed = controller.TrySetState(nextState);

            Assert.That(
                changed,
                Is.False,
                $"The invalid transition {currentState} -> {nextState} is rejected.");
            Assert.That(
                controller.CurrentState,
                Is.EqualTo(currentState),
                "Rejecting an invalid transition preserves the current state.");
        }

        [TestCase(GameState.Playing)]
        [TestCase(GameState.Paused)]
        [TestCase(GameState.Won)]
        [TestCase(GameState.Lost)]
        public void TrySetState_DuplicateStateReturnsFalseWithoutEventOrLog(GameState state)
        {
            GameStateController controller = CreateController(out GameStateEvent stateChangedEvent);
            if (state != GameState.Playing)
            {
                controller.TrySetState(state);
            }

            int eventCount = 0;
            stateChangedEvent.Raised += _ => eventCount++;

            bool changed = controller.TrySetState(state);

            Assert.That(
                changed,
                Is.False,
                $"Requesting the current state {state} is a no-op.");
            Assert.That(
                controller.CurrentState,
                Is.EqualTo(state),
                "A duplicate state request preserves the current state.");
            Assert.That(
                eventCount,
                Is.EqualTo(0),
                "A duplicate state request raises no state-changed event.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Constructor_NullEventThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new GameStateController(null),
                "A controller cannot be constructed without its state event channel.");

            Assert.That(
                exception.ParamName,
                Is.EqualTo("stateChangedEvent"),
                "The null-event failure identifies the missing state event parameter.");
        }

        private GameStateController CreateController(out GameStateEvent stateChangedEvent)
        {
            stateChangedEvent = ScriptableObject.CreateInstance<GameStateEvent>();
            _createdObjects.Add(stateChangedEvent);
            return new GameStateController(stateChangedEvent);
        }
    }
}
