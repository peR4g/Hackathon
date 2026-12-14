using UnityEngine;

namespace Hackathon.Combat
{
    // Клеточная привязка маркера боя: позиция и размер заданы в клетках, а не в мировых единицах.
    // CombatBootstrapper при старте пересчитывает transform маркера под текущий GridConfig.CellSize,
    // поэтому смену размера клетки не нужно сопровождать пересохранением сцены.
    // Без этого компонента маркер остаётся мировым (старое поведение).
    public sealed class CombatGridMarker : MonoBehaviour
    {
        [SerializeField] private bool _hasCells;
        [SerializeField] private Vector2Int _minCell;
        [SerializeField] private Vector3Int _sizeCells = Vector3Int.one; // x/z — клетки, y — высота в клетках

        public bool HasCells => _hasCells;

        public Vector2Int MinCell => _minCell;

        public Vector3Int SizeCells => _sizeCells;

        public RectInt Cells => new RectInt(_minCell.x, _minCell.y, _sizeCells.x, _sizeCells.z);

        // Задаёт прямоугольник клеток и высоту маркера в клетках. Вызывают редакторные раскладки сцен.
        public void SetCells(Vector2Int minCell, Vector3Int sizeCells)
        {
            _hasCells = true;
            _minCell = minCell;
            _sizeCells = new Vector3Int(
                Mathf.Max(1, sizeCells.x),
                Mathf.Max(1, sizeCells.y),
                Mathf.Max(1, sizeCells.z));
        }
    }
}
