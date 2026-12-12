using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Hackathon.UI
{
    /// <summary>Pre-authored UI references for a single build palette button slot.</summary>
    [Serializable]
    public struct BuildButtonSlot
    {
        [SerializeField] private Button _button;
        [SerializeField] private Image _background;
        [SerializeField] private TMP_Text _nameText;
        [SerializeField] private TMP_Text _costText;

        public Button Button => _button;

        public Image Background => _background;

        public TMP_Text NameText => _nameText;

        public TMP_Text CostText => _costText;
    }
}
