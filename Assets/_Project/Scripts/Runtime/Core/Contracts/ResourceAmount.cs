using System;
using UnityEngine;

namespace Hackathon.Core
{
    [Serializable]
    public struct ResourceAmount
    {
        [SerializeField] private ResourceType _type;
        [SerializeField] private int _amount;

        public ResourceAmount(ResourceType type, int amount)
        {
            _type = type;
            _amount = amount;
        }

        public ResourceType Type => _type;

        public int Amount => _amount;

        public bool IsValid => _amount > 0;
    }
}
