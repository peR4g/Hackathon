using System;
using Hackathon.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Hackathon.UI
{
    /// <summary>Passive end-screen view driven by game-state events and pre-authored UI references.</summary>
    public sealed class EndScreenView : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _resultText;
        [SerializeField] private Button _quitButton;

        private GameStateEvent _stateChanged;
        private Action _quit;
        private Button _boundQuitButton;
        private UnityAction _quitClickAction;
        private bool _isBound;

        public void Bind(GameStateEvent stateChanged, Action quit = null)
        {
            Dispose();

            if (stateChanged == null || _panel == null || _resultText == null || _quitButton == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(EndScreenView)}: missing event channel or UI reference.");
                HidePanel();
                return;
            }

            _stateChanged = stateChanged;
            _quit = quit;
            _boundQuitButton = _quitButton;
            _quitClickAction = OnQuitClicked;

            _stateChanged.Raised += OnStateChanged;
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

            if (_boundQuitButton != null && _quitClickAction != null)
            {
                _boundQuitButton.onClick.RemoveListener(_quitClickAction);
            }

            HidePanel();
            _stateChanged = null;
            _quit = null;
            _boundQuitButton = null;
            _quitClickAction = null;
            _isBound = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void OnStateChanged(GameState state)
        {
            if (!_isBound || _panel == null || _resultText == null)
            {
                return;
            }

            switch (state)
            {
                case GameState.Won:
                    _resultText.text = "Победа";
                    _panel.SetActive(true);
                    break;
                case GameState.Lost:
                    _resultText.text = "Поражение";
                    _panel.SetActive(true);
                    break;
                default:
                    _panel.SetActive(false);
                    break;
            }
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
