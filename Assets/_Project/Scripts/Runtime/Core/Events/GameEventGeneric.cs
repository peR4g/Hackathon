using System;
using UnityEngine;

namespace Hackathon.Core
{
    public abstract class GameEvent<T> : ScriptableObject
    {
        public event Action<T> Raised;

        public void Raise(T value)
        {
            Raised?.Invoke(value);
        }
    }
}
