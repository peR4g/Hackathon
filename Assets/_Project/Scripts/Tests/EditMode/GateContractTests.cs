using System;
using System.Collections.Generic;
using Hackathon.Combat;
using Hackathon.Grid;
using Hackathon.Walls;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class GateContractTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _disposables.Count - 1; i >= 0; i--)
            {
                if (_disposables[i] != null)
                {
                    _disposables[i].Dispose();
                }
            }

            _disposables.Clear();

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void WallGate_FulfillsGateContract()
        {
            GridSystem grid = CreateGrid(cellSize: 2f);
            WallConfig config = CreateWallConfig();
            Vector2Int cell = new Vector2Int(3, 4);
            Vector3 center = grid.CellToWorldCenter(cell);
            Vector3 min = new Vector3(center.x - 1f, 0f, center.z - 1f);
            Vector3 max = new Vector3(center.x + 1f, 0f, center.z + 1f);

            GateContract.AssertCoreContract(
                () => Track(new WallGate(cell, WallLayer.Inner, config, grid)),
                new RectInt(cell.x, cell.y, 1, 1),
                min,
                max);
        }

        [Test]
        public void Gate_FulfillsGateContract()
        {
            // те же клетки, что в GateTests: (3,4) и (4,4) при CellSize = 1
            RectInt cells = new RectInt(3, 4, 2, 1);
            FakeWalkabilityGrid grid = new FakeWalkabilityGrid(8, 8);

            GateContract.AssertCoreContract(
                () => new Gate(grid, cells, 200f),
                cells,
                new Vector3(3f, 0f, 4f),
                new Vector3(5f, 0f, 5f));
        }

        [Test]
        public void WallGate_Constructor_RejectsMissingConfig()
        {
            GridSystem grid = CreateGrid();

            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new WallGate(Vector2Int.zero, WallLayer.Inner, null, grid));

            Assert.That(exception.ParamName, Is.EqualTo("config"));
        }

        [Test]
        public void WallGate_Constructor_RejectsMissingGrid()
        {
            WallConfig config = CreateWallConfig();

            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new WallGate(Vector2Int.zero, WallLayer.Inner, config, null));

            Assert.That(exception.ParamName, Is.EqualTo("grid"));
        }

        [Test]
        public void WallGate_Constructor_RejectsNonPositiveGateMaxHp()
        {
            GridSystem grid = CreateGrid();
            int[] invalidGateMaxHps = { 0, -1 };

            foreach (int invalidGateMaxHp in invalidGateMaxHps)
            {
                WallConfig config = CreateWallConfig(gateMaxHp: invalidGateMaxHp);

                Assert.Throws<ArgumentOutOfRangeException>(
                    () => new WallGate(Vector2Int.zero, WallLayer.Inner, config, grid),
                    $"WallGate must reject GateMaxHp={invalidGateMaxHp}.");
            }
        }

        private GridSystem CreateGrid(float cellSize = 1f)
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 13;
            serialized.FindProperty("_height").intValue = 13;
            serialized.FindProperty("_cellSize").floatValue = cellSize;
            serialized.FindProperty("_townHallSize").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(3, 3);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return Track(new GridSystem(config));
        }

        private WallConfig CreateWallConfig(int gateMaxHp = 200)
        {
            WallConfig config = ScriptableObject.CreateInstance<WallConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_maxHp").intValue = 100;
            serialized.FindProperty("_gateMaxHp").intValue = gateMaxHp;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private T Track<T>(T disposable)
            where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }
    }
}
