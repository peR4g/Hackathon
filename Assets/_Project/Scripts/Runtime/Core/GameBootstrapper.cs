using Hackathon.UI;
using UnityEngine;

namespace Hackathon.Core
{
    // Единственный владелец состояния игры и Time.timeScale: применяет запросы UI через GameStateController,
    // останавливает время в Paused/Won/Lost и сбрасывает его при старте и уничтожении, чтобы выход из Play
    // Mode на паузе не оставлял Editor с timeScale = 0.
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private DebugLogConfig _logConfig;
        [SerializeField] private GameStateEvent _gameStateChangedEvent;
        [SerializeField] private GameStateRequestEvent _gameStateRequestEvent;
        [SerializeField] private EndScreenView _endScreen;

        private GameStateController _gameState;

        private void Awake()
        {
            Time.timeScale = 1f;

            if (_logConfig == null || _gameStateChangedEvent == null)
            {
                if (_logConfig == null)
                {
                    GameLog.Error(LogCategory.Core, "GameBootstrapper requires a DebugLogConfig reference.");
                }

                if (_gameStateChangedEvent == null)
                {
                    GameLog.Error(LogCategory.Core, "GameBootstrapper requires a GameStateEvent reference.");
                }

                enabled = false;
                return;
            }

            GameLog.Configure(_logConfig);
            _gameState = new GameStateController(_gameStateChangedEvent);
            _gameStateChangedEvent.Raised += OnGameStateChanged;

            if (_gameStateRequestEvent != null)
            {
                _gameStateRequestEvent.Raised += OnGameStateRequested;
            }

            if (_endScreen != null)
            {
                _endScreen.Bind(_gameStateChangedEvent);
            }
        }

        private void OnGameStateRequested(GameState state)
        {
            _gameState?.TrySetState(state);
        }

        private void OnGameStateChanged(GameState state)
        {
            Time.timeScale = state == GameState.Playing ? 1f : 0f;
        }

        private void OnDestroy()
        {
            if (_gameStateChangedEvent != null)
            {
                _gameStateChangedEvent.Raised -= OnGameStateChanged;
            }

            if (_gameStateRequestEvent != null)
            {
                _gameStateRequestEvent.Raised -= OnGameStateRequested;
            }

            if (_endScreen != null)
            {
                _endScreen.Dispose();
            }

            _gameState = null;
            Time.timeScale = 1f;
            GameLog.Configure(null);
        }
    }
}
