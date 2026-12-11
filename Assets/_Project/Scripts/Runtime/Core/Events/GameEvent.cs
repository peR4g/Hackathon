using System;
using UnityEngine;

namespace Hackathon.Core
{
    [CreateAssetMenu(menuName = "Hackathon/Events/Game Event")]
    public class GameEvent : ScriptableObject
    {
        public event Action Raised;

        public void Raise()
        {
            Raised?.Invoke();
        }
    }
}
