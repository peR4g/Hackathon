using System;
using Hackathon.Combat;
using Hackathon.Core;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Hackathon.UI
{
    /// <summary>Thin HUD view displaying wave status and the early-start action.</summary>
    public sealed class WaveHudView : MonoBehaviour
    {
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _waveText;
        [SerializeField] private TMP_Text _enemiesText;
        [SerializeField] private TMP_Text _aliveText;
        [SerializeField] private TMP_Text _countdownText;
        [SerializeField] private Button _skipButton;

        private Func<WaveStatus> _status;
        private Action _skip;
        private UnityAction _skipClickAction;
        private Button _boundSkipButton;

        public void Bind(Func<WaveStatus> status, Action skip)
        {
            RemoveSkipListener();
            _status = null;
            _skip = null;
            HidePanel();

            if (!ValidateReferences() || status == null || skip == null)
            {
                GameLog.Error(LogCategory.UI, $"{nameof(WaveHudView)}: missing UI reference or callback.");
                return;
            }

            _status = status;
            _skip = skip;
            _skipClickAction = HandleSkipClicked;
            _boundSkipButton = _skipButton;
            _boundSkipButton.onClick.AddListener(_skipClickAction);
            Refresh();
        }

        public void Tick()
        {
            Refresh();
        }

        public void Dispose()
        {
            RemoveSkipListener();
            _status = null;
            _skip = null;
            HidePanel();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void Refresh()
        {
            if (_status == null)
            {
                return;
            }

            if (!ValidateReferences())
            {
                HidePanel();
                return;
            }

            WaveStatus status = _status();
            if (status.TotalWaves <= 0)
            {
                _panel.SetActive(false);
                return;
            }

            _panel.SetActive(true);
            _waveText.text = $"Волна {status.CurrentWave}/{status.TotalWaves}";
            _enemiesText.text = $"В волне: {status.EnemiesInWave}";
            _aliveText.text = $"Живых: {status.LiveEnemies}";
            _countdownText.text = status.IsFinished
                ? "Волны закончились"
                : $"До следующей: {Mathf.CeilToInt(status.SecondsToNextWave)} с";
            _skipButton.interactable = status.CanSkip;
        }

        private bool ValidateReferences()
        {
            return _panel != null
                && _waveText != null
                && _enemiesText != null
                && _aliveText != null
                && _countdownText != null
                && _skipButton != null;
        }

        private void HandleSkipClicked()
        {
            _skip?.Invoke();
        }

        private void RemoveSkipListener()
        {
            if (_boundSkipButton != null && _skipClickAction != null)
            {
                _boundSkipButton.onClick.RemoveListener(_skipClickAction);
            }

            _boundSkipButton = null;
            _skipClickAction = null;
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
