using System;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Starting building placed for free by the scene bootstrapper.</summary>
    [Serializable]
    public struct StartingBuilding
    {
        [SerializeField] private BuildingConfigBase _config;
        [Tooltip("Смещение от центра сетки: клетка = CenterCell + Offset, поэтому размер карты можно менять")]
        [SerializeField] private Vector2Int _offset;

        public BuildingConfigBase Config => _config;

        public Vector2Int Offset => _offset;
    }
}
