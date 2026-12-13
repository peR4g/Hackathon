using System.Reflection;
using Hackathon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // GameBootstrapper — единственный владелец Time.timeScale: запросы UI проходят через
    // GameStateController, пауза/победа/поражение останавливают время, Playing возвращает 1,
    // а уничтожение объекта и выход из Play не оставляют Editor с timeScale = 0.
    public sealed class GameBootstrapperTests
    {
        private GameObject _root;
        private GameStateEvent _stateChanged;
        private GameStateRequestEvent _stateRequested;
        private DebugLogConfig _logConfig;

        [SetUp]
        public void SetUp()
        {
            Time.timeScale = 1f;
            _stateChanged = ScriptableObject.CreateInstance<GameStateEvent>();
            _stateRequested = ScriptableObject.CreateInstance<GameStateRequestEvent>();
            _logConfig = ScriptableObject.CreateInstance<DebugLogConfig>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }

            if (_stateChanged != null)
            {
                Object.DestroyImmediate(_stateChanged);
            }

            if (_stateRequested != null)
            {
                Object.DestroyImmediate(_stateRequested);
            }

            if (_logConfig != null)
            {
                Object.DestroyImmediate(_logConfig);
            }
        }

        [Test]
        public void RequestPaused_StopsTime_AndPlayingRestoresIt()
        {
            CreateBootstrapper(_stateRequested);

            _stateRequested.Raise(GameState.Paused);

            Assert.That(Time.timeScale, Is.EqualTo(0f), "Paused must freeze the game.");

            _stateRequested.Raise(GameState.Playing);

            Assert.That(Time.timeScale, Is.EqualTo(1f), "Continue must resume the game.");
        }

        [Test]
        public void RequestWonAndLost_StopTime_AndPlayingRestoresIt()
        {
            CreateBootstrapper(_stateRequested);

            _stateRequested.Raise(GameState.Won);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "Won must freeze the game.");

            _stateRequested.Raise(GameState.Playing);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Playing after Won must resume the game.");

            _stateRequested.Raise(GameState.Lost);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "Lost must freeze the game.");
        }

        [Test]
        public void Destroy_WhilePaused_RestoresTimeScale()
        {
            GameBootstrapper bootstrapper = CreateBootstrapper(_stateRequested);
            _stateRequested.Raise(GameState.Paused);
            Assert.That(Time.timeScale, Is.EqualTo(0f));

            // EditMode не присылает OnDestroy при DestroyImmediate: точка выхода вызывается явно.
            Invoke(bootstrapper, "OnDestroy");

            Assert.That(Time.timeScale, Is.EqualTo(1f), "Leaving Play Mode while paused must not leave timeScale at zero.");
        }

        [Test]
        public void WithoutRequestChannel_BootsSilently_AndStillTracksStateChanges()
        {
            CreateBootstrapper(null);

            Assert.That(Time.timeScale, Is.EqualTo(1f), "A scene without pause UI boots with normal time.");

            _stateChanged.Raise(GameState.Paused);

            Assert.That(Time.timeScale, Is.EqualTo(0f), "Direct state changes still freeze the game.");
        }

        [Test]
        public void Awake_WhileTimeWasStopped_RestoresTimeScale()
        {
            Time.timeScale = 0f;

            CreateBootstrapper(_stateRequested);

            Assert.That(Time.timeScale, Is.EqualTo(1f), "Awake must reset a stale zero timeScale from a previous session.");
        }

        private GameBootstrapper CreateBootstrapper(GameStateRequestEvent request)
        {
            _root = new GameObject("GameBootstrapper (test)");
            _root.SetActive(false);
            GameBootstrapper bootstrapper = _root.AddComponent<GameBootstrapper>();

            SerializedObject serialized = new SerializedObject(bootstrapper);
            serialized.FindProperty("_logConfig").objectReferenceValue = _logConfig;
            serialized.FindProperty("_gameStateChangedEvent").objectReferenceValue = _stateChanged;
            serialized.FindProperty("_gameStateRequestEvent").objectReferenceValue = request;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // EditMode не вызывает Awake у обычных MonoBehaviour: точка входа вызывается явно,
            // иначе тест проверял бы пустой объект, а не реальную инициализацию бустраппера.
            Invoke(bootstrapper, "Awake");
            return bootstrapper;
        }

        private static void Invoke(GameBootstrapper bootstrapper, string methodName)
        {
            MethodInfo method = typeof(GameBootstrapper).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, $"GameBootstrapper must keep its private {methodName} entry point.");
            method.Invoke(bootstrapper, null);
        }
    }
}
