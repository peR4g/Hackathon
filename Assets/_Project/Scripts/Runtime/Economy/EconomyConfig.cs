using System;
using System.Collections.Generic;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Economy
{
    /// <summary>Starting resource balances and income cycle duration for the economy system.</summary>
    [CreateAssetMenu(menuName = "Hackathon/Configs/Economy Config")]
    public sealed class EconomyConfig : ScriptableObject
    {
        [SerializeField] private float _incomeCycleSeconds = 5f;
        [SerializeField] private ResourceAmount[] _startingResources;

        public float IncomeCycleSeconds => _incomeCycleSeconds;

        public IReadOnlyList<ResourceAmount> StartingResources => _startingResources ?? Array.Empty<ResourceAmount>();

        public bool TryValidate(out string error)
        {
            if (!(_incomeCycleSeconds > 0f) || float.IsNaN(_incomeCycleSeconds) || float.IsInfinity(_incomeCycleSeconds))
            {
                error = $"{nameof(_incomeCycleSeconds)} must be finite and positive (got {_incomeCycleSeconds}).";
                return false;
            }

            if (_startingResources != null)
            {
                int resourceCount = Enum.GetValues(typeof(ResourceType)).Length;
                bool[] seen = new bool[resourceCount];

                for (int i = 0; i < _startingResources.Length; i++)
                {
                    ResourceAmount entry = _startingResources[i];
                    int typeIndex = (int)entry.Type;
                    if (typeIndex < 0 || typeIndex >= resourceCount)
                    {
                        error = $"{nameof(_startingResources)}[{i}] has undefined {nameof(ResourceType)} value {typeIndex}.";
                        return false;
                    }

                    if (!entry.IsValid)
                    {
                        error = $"{nameof(_startingResources)}[{i}] must have a positive {nameof(ResourceAmount.Amount)} (got {entry.Amount}).";
                        return false;
                    }

                    if (seen[typeIndex])
                    {
                        error = $"{nameof(_startingResources)}[{i}] contains duplicate {nameof(ResourceType)} {entry.Type}.";
                        return false;
                    }

                    seen[typeIndex] = true;
                }
            }

            error = null;
            return true;
        }
    }
}
