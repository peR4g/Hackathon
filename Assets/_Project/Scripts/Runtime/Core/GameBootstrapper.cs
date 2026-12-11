using UnityEngine;

namespace Hackathon.Core
{
    public sealed class GameBootstrapper : MonoBehaviour
    {
        [SerializeField] private DebugLogConfig _logConfig;
        [SerializeField] private GameStateEvent _gameStateChangedEvent;

        private GameStateController _gameState;

        private void Awake()
        {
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
        }

        private void Update()
        {
            if (_gameState == null || !_gameState.IsGameplayActive)
            {
                return;
            }
        }

        private void OnDestroy()
        {
            _gameState = null;
            GameLog.Configure(null);
        }
    }
}
