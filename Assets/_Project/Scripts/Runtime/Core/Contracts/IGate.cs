using UnityEngine;

namespace Hackathon.Core
{
    /// <summary>
    /// A passage through a wall: a damageable footprint that pathfinding routes allies through and
    /// attackers can break. A thin capability — it knows its cells and its footprint only; occupying,
    /// releasing, restoring and drawing the gate belong to its owner (<c>WallSystem</c>).
    /// </summary>
    public interface IGate : IDamageable
    {
        /// <summary>Grid cells the gate covers.</summary>
        RectInt Cells { get; }

        /// <summary>Middle of the footprint on the ground (y = 0).</summary>
        Vector3 Center { get; }

        /// <summary>True when the gate is broken — always the opposite of <see cref="IDamageable.IsAlive"/>.</summary>
        bool IsBreached { get; }

        /// <summary>XZ distance from a world point to the nearest point of the footprint:
        /// 0 inside or on its border, the gap to the footprint outside, height ignored.</summary>
        float DistanceTo(Vector3 position);
    }
}
