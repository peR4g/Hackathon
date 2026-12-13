using System;
using System.Collections.Generic;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class GridSelectionServiceTests
    {
        // Same minimal 13x13 layout as GridSystemTests: town hall (6,6), inner zone 5..7,
        // inner wall 4..8, corridor 3..9, outer wall 2..10, empty strip 1/11, spawn 0/12.
        private readonly List<ScriptableObject> _createdObjects = new List<ScriptableObject>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();

        [TearDown]
        public void TearDown()
        {
            foreach (IDisposable disposable in _disposables)
            {
                disposable.Dispose();
            }

            _disposables.Clear();

            foreach (ScriptableObject createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void Constructor_NullGridThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new GridSelectionService(null),
                "Selection cannot work without a grid.");

            Assert.That(exception.ParamName, Is.EqualTo("grid"));
        }

        [Test]
        public void SetHover_ChangesOnlyOnRealChangeAndNormalizesOutOfBoundsToNull()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);
            int hoverEvents = 0;
            selection.HoveredCellChanged += _ => hoverEvents++;

            Assert.That(selection.SetHover(new Vector2Int(5, 5)), Is.True);
            Assert.That(selection.HoveredCell, Is.EqualTo(new Vector2Int(5, 5)));
            Assert.That(hoverEvents, Is.EqualTo(1));

            Assert.That(selection.SetHover(new Vector2Int(5, 5)), Is.False, "Same hover must be a no-op.");
            Assert.That(hoverEvents, Is.EqualTo(1));

            Assert.That(selection.SetHover(new Vector2Int(-1, 6)), Is.True, "Out-of-bounds hover normalizes to null.");
            Assert.That(selection.HoveredCell, Is.Null);
            Assert.That(hoverEvents, Is.EqualTo(2));

            Assert.That(selection.SetHover(null), Is.False, "Null hover after normalization is a no-op.");
            Assert.That(hoverEvents, Is.EqualTo(2));
        }

        [Test]
        public void SelectHovered_SelectsCurrentCellAndSuppressesNoOps()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);
            int selectionEvents = 0;
            selection.SelectedCellChanged += _ => selectionEvents++;

            selection.SetHover(new Vector2Int(5, 5));
            Assert.That(selection.SelectHovered(), Is.True);
            Assert.That(selection.SelectedCell, Is.EqualTo(new Vector2Int(5, 5)));
            Assert.That(selectionEvents, Is.EqualTo(1));

            Assert.That(selection.SelectHovered(), Is.False, "Selecting the same cell again is a no-op.");
            Assert.That(selectionEvents, Is.EqualTo(1));
        }

        [Test]
        public void SelectHovered_WithNullHoverClearsExistingSelection()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);
            int selectionEvents = 0;
            selection.SelectedCellChanged += _ => selectionEvents++;

            selection.SetHover(new Vector2Int(5, 5));
            selection.SelectHovered();
            selection.SetHover(new Vector2Int(-1, -1));
            Assert.That(selection.SelectHovered(), Is.True, "Clicking outside the grid clears the selection.");
            Assert.That(selection.SelectedCell, Is.Null);
            Assert.That(selectionEvents, Is.EqualTo(2));
        }

        [Test]
        public void ClearSelection_ClearsOnceAndSuppressesNoOps()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);
            int selectionEvents = 0;
            selection.SelectedCellChanged += _ => selectionEvents++;

            Assert.That(selection.ClearSelection(), Is.False, "Clearing an empty selection is a no-op.");

            selection.SetHover(new Vector2Int(5, 5));
            selection.SelectHovered();
            Assert.That(selection.ClearSelection(), Is.True);
            Assert.That(selection.SelectedCell, Is.Null);
            Assert.That(selectionEvents, Is.EqualTo(2));

            Assert.That(selection.ClearSelection(), Is.False);
            Assert.That(selectionEvents, Is.EqualTo(2));
        }

        [Test]
        public void SetPlacementRule_OverridesAvailability_AndClearingRestoresIt()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);
            Vector2Int wall = new Vector2Int(6, 4);
            Vector2Int ground = new Vector2Int(5, 5);
            int changed = 0;
            selection.AvailabilityChanged += () => changed++;
            Func<Vector2Int, bool> rule = cell => cell == wall;

            selection.SetPlacementRule(rule);

            Assert.That(selection.IsCellAvailable(wall), Is.True, "The rule offers the wall even though the cell is occupied.");
            Assert.That(selection.IsCellAvailable(ground), Is.False, "Ground is rejected while the rule says walls only.");
            Assert.That(changed, Is.EqualTo(1), "The view is told to repaint.");

            selection.SetPlacementRule(rule);
            Assert.That(changed, Is.EqualTo(1), "The same rule does not repaint again.");

            selection.SetPlacementRule(null);
            Assert.That(selection.IsCellAvailable(ground), Is.True, "Without a rule the default answer is back.");
            Assert.That(selection.IsCellAvailable(wall), Is.False);
            Assert.That(changed, Is.EqualTo(2));
        }

        [Test]
        public void IsCellAvailable_ReflectsZonesOccupancyAndBounds()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);

            Assert.That(selection.IsCellAvailable(new Vector2Int(5, 5)), Is.True, "Empty inner-zone cell is available.");
            Assert.That(selection.IsCellAvailable(new Vector2Int(6, 3)), Is.True, "Empty unit-corridor cell is available.");
            Assert.That(grid.TryOccupy(new Vector2Int(5, 5), CellOccupantType.Building), Is.True);
            Assert.That(selection.IsCellAvailable(new Vector2Int(5, 5)), Is.False, "Occupied cell is unavailable.");

            Assert.That(selection.IsCellAvailable(new Vector2Int(6, 6)), Is.False, "Town hall is unavailable.");
            Assert.That(selection.IsCellAvailable(new Vector2Int(6, 4)), Is.False, "Inner wall is unavailable.");
            Assert.That(selection.IsCellAvailable(new Vector2Int(2, 6)), Is.False, "Outer wall is unavailable.");
            Assert.That(selection.IsCellAvailable(new Vector2Int(1, 6)), Is.False, "Exterior strip is unavailable.");
            Assert.That(selection.IsCellAvailable(new Vector2Int(0, 6)), Is.False, "Spawn border is unavailable.");
            Assert.That(selection.IsCellAvailable(new Vector2Int(-1, -1)), Is.False, "Out-of-bounds cell is unavailable.");
        }

        [Test]
        public void Dispose_IsIdempotentAndMutationsThrowAfterwards()
        {
            GridSystem grid = CreateGrid();
            GridSelectionService selection = CreateSelection(grid);
            int hoverEvents = 0;
            int selectionEvents = 0;
            selection.HoveredCellChanged += _ => hoverEvents++;
            selection.SelectedCellChanged += _ => selectionEvents++;

            selection.SetHover(new Vector2Int(5, 5));
            selection.SelectHovered();
            int hoverBeforeDispose = hoverEvents;
            int selectionBeforeDispose = selectionEvents;

            selection.Dispose();
            selection.Dispose();

            Assert.That(hoverEvents, Is.EqualTo(hoverBeforeDispose), "Dispose must not raise hover events.");
            Assert.That(selectionEvents, Is.EqualTo(selectionBeforeDispose), "Dispose must not raise selection events.");
            Assert.Throws<ObjectDisposedException>(() => selection.SetHover(new Vector2Int(5, 5)));
            Assert.Throws<ObjectDisposedException>(() => selection.SelectHovered());
            Assert.Throws<ObjectDisposedException>(() => selection.ClearSelection());
        }

        private GridSelectionService CreateSelection(GridSystem grid)
        {
            var selection = new GridSelectionService(grid);
            _disposables.Add(selection);
            return selection;
        }

        private GridSystem CreateGrid()
        {
            GridConfig config = CreateConfig(
                13,
                13,
                1f,
                Vector2Int.one,
                new Vector2Int(3, 3),
                1,
                1);
            var grid = new GridSystem(config);
            _disposables.Add(grid);
            return grid;
        }

        private GridConfig CreateConfig(
            int width,
            int height,
            float cellSize,
            Vector2Int townHallSize,
            Vector2Int innerZoneSize,
            int unitCorridorWidth,
            int enemySpawnBorderWidth)
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = width;
            serialized.FindProperty("_height").intValue = height;
            serialized.FindProperty("_cellSize").floatValue = cellSize;
            serialized.FindProperty("_townHallSize").vector2IntValue = townHallSize;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = innerZoneSize;
            serialized.FindProperty("_unitCorridorWidth").intValue = unitCorridorWidth;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = enemySpawnBorderWidth;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return config;
        }
    }
}
