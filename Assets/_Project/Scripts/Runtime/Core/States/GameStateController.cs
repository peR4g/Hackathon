using System;

namespace Hackathon.Core
{
    public sealed class GameStateController
    {
        private readonly GameStateEvent _stateChangedEvent;

        public GameState CurrentState { get; private set; }

        public bool IsGameplayActive => CurrentState == GameState.Playing;

        public bool IsPaused => CurrentState == GameState.Paused;

        public GameStateController(GameStateEvent stateChangedEvent)
        {
            _stateChangedEvent = stateChangedEvent ?? throw new ArgumentNullException(nameof(stateChangedEvent));
            CurrentState = GameState.Playing;
        }

        public bool TrySetState(GameState nextState)
        {
            if (nextState == CurrentState)
            {
                return false;
            }

            if (!IsValidTransition(CurrentState, nextState))
            {
                GameLog.Error(
                    LogCategory.Core,
                    $"Invalid game state transition from {CurrentState} to {nextState}.");
                return false;
            }

            CurrentState = nextState;
            _stateChangedEvent.Raise(nextState);
            return true;
        }

        private static bool IsValidTransition(GameState currentState, GameState nextState)
        {
            return currentState switch
            {
                GameState.Playing => nextState == GameState.Paused
                    || nextState == GameState.Won
                    || nextState == GameState.Lost,
                GameState.Paused => nextState == GameState.Playing,
                GameState.Won => nextState == GameState.Playing,
                GameState.Lost => nextState == GameState.Playing,
                _ => false
            };
        }
    }
}
