using System;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Starting building placed for free by the scene bootstrapper.</summary>
    [Serializable]
    public struct StartingBuilding
    {
        [SerializeField] private BuildingConfigBase _config;
        [SerializeField] private Vector2Int _cell;

        public BuildingConfigBase Config => _config;

        public Vector2Int Cell => _cell;
    }
}
