using System;
using Hackathon.Core;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Hackathon.UI
{
    /// <summary>Passive pause menu view driven by game-state events and pre-authored UI references.</summary>
    public sealed class PauseMenuView : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private Button _continueButton;
        [SerializeField] private Button _quitButton;

        private GameStateEvent _stateChanged;
        private GameStateRequestEvent _stateRequested;
        private Action _quit;
        private Button _boundContinueButton;
        private Button _boundQuitButton;
        private UnityAction _continueClickAction;
        private UnityAction _quitClickAction;
        private bool _isBound;

        public void Bind(GameStateEvent stateChanged, GameStateRequestEvent stateRequested, Action quit = null)
        {
            Dispose();

            if (stateChanged == null ||
                stateRequested == null ||
                _panel == null ||
                _continueButton == null ||
                _quitButton == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(PauseMenuView)}: missing event channel or UI reference.");
                HidePanel();
                return;
            }

            _stateChanged = stateChanged;
            _stateRequested = stateRequested;
            _quit = quit;
            _boundContinueButton = _continueButton;
            _boundQuitButton = _quitButton;
            _continueClickAction = OnContinueClicked;
            _quitClickAction = OnQuitClicked;

            _stateChanged.Raised += OnStateChanged;
            _boundContinueButton.onClick.AddListener(_continueClickAction);
            _boundQuitButton.onClick.AddListener(_quitClickAction);
            _isBound = true;
            HidePanel();
        }

        public void Dispose()
        {
            if (_stateChanged != null)
            {
                _stateChanged.Raised -= OnStateChanged;
            }

            if (_boundContinueButton != null && _continueClickAction != null)
            {
                _boundContinueButton.onClick.RemoveListener(_continueClickAction);
            }

            if (_boundQuitButton != null && _quitClickAction != null)
            {
                _boundQuitButton.onClick.RemoveListener(_quitClickAction);
            }

            HidePanel();
            _stateChanged = null;
            _stateRequested = null;
            _quit = null;
            _boundContinueButton = null;
            _boundQuitButton = null;
            _continueClickAction = null;
            _quitClickAction = null;
            _isBound = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void OnStateChanged(GameState state)
        {
            if (!_isBound || _panel == null)
            {
                return;
            }

            _panel.SetActive(state == GameState.Paused);
        }

        private void OnContinueClicked()
        {
            if (!_isBound || _stateRequested == null)
            {
                return;
            }

            _stateRequested.Raise(GameState.Playing);
        }

        private void OnQuitClicked()
        {
            if (!_isBound)
            {
                return;
            }

            if (_quit != null)
            {
                _quit.Invoke();
                return;
            }

            Application.Quit();
        }

        private void HidePanel()
        {
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }
    }
}
