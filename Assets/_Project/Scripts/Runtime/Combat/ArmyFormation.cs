using System;
using UnityEngine;

namespace Hackathon.Combat
{
    // Расстановка юнитов одной точки-армии внутри одной клетки сетки. При размере юнита
    // FittingUnitScale все MaxUnits юнитов помещаются в клетку и не пересекаются.
    public static class ArmyFormation
    {
        public const int MaxUnits = 5;

        // размер юнита (диаметр), при котором расстановка ниже помещает пять юнитов в одну клетку
        public const float FittingUnitScale = 0.38f;

        // смещения слотов от центра клетки в долях клетки — для каждого числа юнитов
        private static readonly Vector2[][] Slots =
        {
            Array.Empty<Vector2>(),
            new[] { new Vector2(0f, 0f) },
            new[] { new Vector2(-0.2f, 0f), new Vector2(0.2f, 0f) },
            new[] { new Vector2(-0.2f, -0.15f), new Vector2(0.2f, -0.15f), new Vector2(0f, 0.2f) },
            new[]
            {
                new Vector2(-0.2f, -0.2f), new Vector2(0.2f, -0.2f),
                new Vector2(-0.2f, 0.2f), new Vector2(0.2f, 0.2f),
            },
            new[]
            {
                new Vector2(0f, 0f),
                new Vector2(-0.28f, -0.28f), new Vector2(0.28f, -0.28f),
                new Vector2(-0.28f, 0.28f), new Vector2(0.28f, 0.28f),
            },
        };

        // Смещение слота от центра клетки по XZ в мировых единицах.
        public static Vector2 GetOffset(int unitIndex, int unitCount, float cellSize)
        {
            ValidateSlot(unitIndex, unitCount);
            if (IsInvalidCellSize(cellSize))
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize));
            }

            return Slots[unitCount][unitIndex] * cellSize;
        }

        // Мировая позиция слота: центр клетки плюс смещение, высота центра сохраняется.
        public static Vector3 GetPosition(Vector3 cellCenter, int unitIndex, int unitCount, float cellSize)
        {
            Vector2 offset = GetOffset(unitIndex, unitCount, cellSize);
            return new Vector3(cellCenter.x + offset.x, cellCenter.y, cellCenter.z + offset.y);
        }

        private static void ValidateSlot(int unitIndex, int unitCount)
        {
            if (unitCount < 1 || unitCount > MaxUnits)
            {
                throw new ArgumentOutOfRangeException(nameof(unitCount), $"An army holds 1..{MaxUnits} units (got {unitCount}).");
            }

            if (unitIndex < 0 || unitIndex >= unitCount)
            {
                throw new ArgumentOutOfRangeException(nameof(unitIndex), $"Slot {unitIndex} does not exist in an army of {unitCount}.");
            }
        }

        private static bool IsInvalidCellSize(float cellSize)
        {
            return cellSize <= 0f || float.IsNaN(cellSize) || float.IsInfinity(cellSize);
        }
    }
}
