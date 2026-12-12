using System;
using UnityEngine;

namespace Hackathon.Walls
{
    /// <summary>Resolves wall piece kind and yaw rotation for cells on a ring perimeter.</summary>
    public static class WallRingGeometry
    {
        public static WallPiecePlacement Resolve(RectInt ringRect, Vector2Int cell)
        {
            if (ringRect.width < 3 || ringRect.height < 3)
            {
                throw new ArgumentException(
                    $"A wall ring needs at least 3x3 cells (got {ringRect.width}x{ringRect.height}).",
                    nameof(ringRect));
            }

            bool onX = cell.x == ringRect.xMin || cell.x == ringRect.xMax - 1;
            bool onY = cell.y == ringRect.yMin || cell.y == ringRect.yMax - 1;
            if (!ringRect.Contains(cell) || (!onX && !onY))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(cell),
                    cell,
                    $"Cell {cell} is not on the perimeter of ring {ringRect}.");
            }

            if (onX && onY)
            {
                float cornerYaw;
                if (cell.y == ringRect.yMax - 1)
                {
                    cornerYaw = cell.x == ringRect.xMax - 1 ? 0f : 270f;
                }
                else
                {
                    cornerYaw = cell.x == ringRect.xMax - 1 ? 90f : 180f;
                }

                return new WallPiecePlacement(true, cornerYaw);
            }

            float sideYaw;
            if (cell.y == ringRect.yMax - 1)
            {
                sideYaw = 0f;
            }
            else if (cell.x == ringRect.xMax - 1)
            {
                sideYaw = 90f;
            }
            else if (cell.y == ringRect.yMin)
            {
                sideYaw = 180f;
            }
            else
            {
                sideYaw = 270f;
            }

            return new WallPiecePlacement(false, sideYaw);
        }
    }
}
