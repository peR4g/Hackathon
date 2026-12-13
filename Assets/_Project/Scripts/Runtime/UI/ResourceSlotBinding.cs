using System;
using Hackathon.Core;
using TMPro;
using UnityEngine;

namespace Hackathon.UI
{
    /// <summary>Binds one resource type to its HUD text label.</summary>
    [Serializable]
    public struct ResourceSlotBinding
    {
        [SerializeField] private ResourceType _resourceType;
        [SerializeField] private TMP_Text _valueText;

        public ResourceType ResourceType => _resourceType;

        public TMP_Text ValueText => _valueText;
    }
}
