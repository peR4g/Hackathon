using UnityEngine;

namespace Hackathon.Core
{
    /// <summary>
    /// Read-only walkability and world-cell coordinate contract shared by the map grid and pathfinding.
    /// A thin capability: knows only bounds, cell size, coordinate conversion and whether a cell can be walked.
    /// See <c>Docs/CONTRACTS_GUIDE.md</c>.
    /// </summary>
    public interface IWalkabilityGrid
    {
        int Width { get; }

        int Height { get; }

        float CellSize { get; }

        bool IsInBounds(Vector2Int cell);

        bool IsWalkable(Vector2Int cell);

        Vector2Int WorldToCell(Vector3 worldPosition);

        Vector3 CellToWorldCenter(Vector2Int cell);
    }
}
