using System;
using System.Collections.Generic;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class GameEventTests
    {
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();

        [TearDown]
        public void TearDown()
        {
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
        public void GameEvent_RaiseDeliversToCurrentSubscriber()
        {
            GameEvent gameEvent = CreateGameEvent();
            int invocationCount = 0;

            gameEvent.Raised += () => invocationCount++;
            gameEvent.Raise();

            Assert.That(
                invocationCount,
                Is.EqualTo(1),
                "Raising a GameEvent invokes each current subscriber exactly once.");
        }

        [Test]
        public void GameEvent_UnsubscribeStopsFurtherDelivery()
        {
            GameEvent gameEvent = CreateGameEvent();
            int invocationCount = 0;
            Action subscriber = () => invocationCount++;

            gameEvent.Raised += subscriber;
            gameEvent.Raise();
            gameEvent.Raised -= subscriber;
            gameEvent.Raise();

            Assert.That(
                invocationCount,
                Is.EqualTo(1),
                "A GameEvent does not deliver raises after its subscriber unsubscribes.");
        }

        [Test]
        public void GameStateEvent_RaiseDeliversTheRaisedState()
        {
            GameStateEvent stateEvent = CreateGameStateEvent();
            GameState receivedState = GameState.Playing;
            Action<GameState> subscriber = state => receivedState = state;

            stateEvent.Raised += subscriber;
            stateEvent.Raise(GameState.Won);
            stateEvent.Raised -= subscriber;

            Assert.That(
                receivedState,
                Is.EqualTo(GameState.Won),
                "A GameStateEvent delivers the exact state supplied to Raise.");
        }

        [Test]
        public void GameStateEvent_UnsubscribeStopsFurtherDelivery()
        {
            GameStateEvent stateEvent = CreateGameStateEvent();
            int invocationCount = 0;
            GameState receivedState = GameState.Playing;
            Action<GameState> subscriber = state =>
            {
                invocationCount++;
                receivedState = state;
            };

            stateEvent.Raised += subscriber;
            stateEvent.Raise(GameState.Paused);
            stateEvent.Raised -= subscriber;
            stateEvent.Raise(GameState.Lost);

            Assert.That(
                invocationCount,
                Is.EqualTo(1),
                "A GameStateEvent does not invoke an unsubscribed listener.");
            Assert.That(
                receivedState,
                Is.EqualTo(GameState.Paused),
                "An unsubscribed GameStateEvent listener retains only the state it received while subscribed.");
        }

        [Test]
        public void GameEvent_RepeatedSubscribeUnsubscribeDoesNotDuplicateOrLeakDelivery()
        {
            GameEvent gameEvent = CreateGameEvent();
            int invocationCount = 0;
            Action subscriber = () => invocationCount++;
            const int subscriptionCycles = 8;

            for (int cycle = 0; cycle < subscriptionCycles; cycle++)
            {
                gameEvent.Raised += subscriber;
                gameEvent.Raise();
                gameEvent.Raised -= subscriber;
            }

            Assert.That(
                invocationCount,
                Is.EqualTo(subscriptionCycles),
                "Repeated subscribe/unsubscribe cycles invoke the listener once per raise without duplicate handlers.");

            gameEvent.Raise();

            Assert.That(
                invocationCount,
                Is.EqualTo(subscriptionCycles),
                "After the final unsubscribe, later raises do not reach the listener.");
        }

        private GameEvent CreateGameEvent()
        {
            GameEvent gameEvent = ScriptableObject.CreateInstance<GameEvent>();
            _createdObjects.Add(gameEvent);
            return gameEvent;
        }

        private GameStateEvent CreateGameStateEvent()
        {
            GameStateEvent stateEvent = ScriptableObject.CreateInstance<GameStateEvent>();
            _createdObjects.Add(stateEvent);
            return stateEvent;
        }
    }
}
