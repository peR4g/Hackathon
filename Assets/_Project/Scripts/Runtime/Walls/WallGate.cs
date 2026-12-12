using System;
using Hackathon.Core;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>A 1x1 passage in a wall ring: a wall segment that pathfinding and attackers can treat as a gate.</summary>
    public sealed class WallGate : WallSegment, IGate
    {
        private readonly Vector3 _min;
        private readonly Vector3 _max;

        public WallGate(Vector2Int cell, WallLayer layer, WallConfig config, IWalkabilityGrid grid)
            : base(cell, layer, config, GateMaxHpOf(config))
        {
            if (grid == null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            Center = grid.CellToWorldCenter(cell);
            float halfCell = grid.CellSize * 0.5f;
            _min = new Vector3(Center.x - halfCell, 0f, Center.z - halfCell);
            _max = new Vector3(Center.x + halfCell, 0f, Center.z + halfCell);
            Cells = new RectInt(cell.x, cell.y, 1, 1);
        }

        public override bool IsGate => true;

        public RectInt Cells { get; }

        public Vector3 Center { get; }

        /// <summary>XZ AABB distance, the same rule as Combat.Gate.DistanceTo.</summary>
        public float DistanceTo(Vector3 position)
        {
            float toX = Mathf.Max(_min.x - position.x, 0f, position.x - _max.x);
            float toZ = Mathf.Max(_min.z - position.z, 0f, position.z - _max.z);
            return Mathf.Sqrt(toX * toX + toZ * toZ);
        }

        private static int GateMaxHpOf(WallConfig config)
        {
            return (config ?? throw new ArgumentNullException(nameof(config))).GateMaxHp;
        }
    }
}
