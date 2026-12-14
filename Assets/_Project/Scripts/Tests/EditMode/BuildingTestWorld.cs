using System;
using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Grid;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    internal sealed class BuildingTestWorld : IDisposable
    {
        public static readonly Vector2Int TownHallCentre = new Vector2Int(8, 8);
        public static readonly Vector2Int BuildableCell = new Vector2Int(5, 5);
        public static readonly Vector2Int SecondBuildableCell = new Vector2Int(5, 6);
        public static readonly Vector2Int ThirdBuildableCell = new Vector2Int(6, 5);

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();
        private readonly List<BuildingSystem> _buildingSystems = new List<BuildingSystem>();
        private bool _disposed;

        public BuildingTestWorld(bool useThreeByThreeTownHall = false, float cellSize = 1f)
        {
            GridConfig config = Track(ScriptableObject.CreateInstance<GridConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 17;
            serialized.FindProperty("_height").intValue = 17;
            serialized.FindProperty("_cellSize").floatValue = cellSize;
            serialized.FindProperty("_townHallSize").vector2IntValue = useThreeByThreeTownHall
                ? new Vector2Int(3, 3)
                : Vector2Int.one;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(7, 7);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Grid = TrackDisposable(new GridSystem(config));
            Selection = TrackDisposable(new GridSelectionService(Grid));
        }

        public GridSystem Grid { get; }

        public GridSelectionService Selection { get; }

        public BuildingSystem Buildings { get; private set; }

        public T Track<T>(T obj)
            where T : UnityEngine.Object
        {
            if (obj != null)
            {
                _createdObjects.Add(obj);
            }

            return obj;
        }

        public T TrackDisposable<T>(T disposable)
            where T : IDisposable
        {
            if (disposable != null)
            {
                _disposables.Add(disposable);
            }

            return disposable;
        }

        public BuildingSystem CreateBuildingSystem(
            IResourceCostHandler costHandler = null,
            TownHallBuildingConfig townHallConfig = null,
            BuildingEvent placedEvent = null,
            BuildingRemovedEvent removedEvent = null,
            GameEvent townHallDestroyedEvent = null,
            BuildingEvent bonusChangedEvent = null)
        {
            BuildingSystem system = new BuildingSystem(
                Grid,
                costHandler ?? new FreeResourceCostHandler(),
                placedEvent,
                removedEvent,
                townHallConfig,
                townHallDestroyedEvent,
                bonusChangedEvent);
            _buildingSystems.Add(system);
            Buildings = system;
            return system;
        }

        public GameObject CreatePrefabStub(string name = "TestBuildingPrefab")
        {
            return Track(new GameObject(name));
        }

        public GameEvent CreateGameEvent()
        {
            return Track(ScriptableObject.CreateInstance<GameEvent>());
        }

        public BasicBuildingConfig CreateBasicConfig(
            string id = "basic",
            string displayName = "Basic",
            ResourceAmount[] buildCost = null,
            ResourceAmount[] demolishCost = null)
        {
            return CreateBaseConfig<BasicBuildingConfig>(id, displayName, Vector2Int.one, buildCost, demolishCost);
        }

        public ResourceBuildingConfig CreateResourceConfig(
            string id = "farm",
            string displayName = "Farm",
            ResourceType producedResource = ResourceType.Food,
            int baseOutputPerCycle = 8,
            ResourceAmount[] buildCost = null,
            ResourceAmount[] demolishCost = null)
        {
            ResourceBuildingConfig config = CreateBaseConfig<ResourceBuildingConfig>(
                id,
                displayName,
                Vector2Int.one,
                buildCost,
                demolishCost);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_producedResource").intValue = (int)producedResource;
            serialized.FindProperty("_baseOutputPerCycle").intValue = baseOutputPerCycle;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        public BoosterBuildingConfig CreateBoosterConfig(
            string id = "mill",
            string displayName = "Mill",
            int radius = 1,
            float bonusPercent = 25f,
            ResourceAmount[] buildCost = null,
            params BuildingConfigBase[] targets)
        {
            BoosterBuildingConfig config = CreateBaseConfig<BoosterBuildingConfig>(
                id,
                displayName,
                Vector2Int.one,
                buildCost);
            SetBoosterData(config, radius, bonusPercent, targets);
            return config;
        }

        public TownHallBuildingConfig CreateTownHallConfig(
            int radius = 1,
            float bonusPercent = 25f,
            params BuildingConfigBase[] targets)
        {
            TownHallBuildingConfig config = CreateBaseConfig<TownHallBuildingConfig>(
                "townHall",
                "Town Hall",
                new Vector2Int(3, 3));
            SetBoosterData(config, radius, bonusPercent, targets);
            return config;
        }

        public EconomyConfig CreateEconomyConfig(float incomeCycleSeconds = 5f, params ResourceAmount[] startingResources)
        {
            EconomyConfig config = Track(ScriptableObject.CreateInstance<EconomyConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_incomeCycleSeconds").floatValue = incomeCycleSeconds;
            SetResourceAmounts(serialized.FindProperty("_startingResources"), startingResources);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        public static void SetResourceAmounts(SerializedProperty property, ResourceAmount[] amounts)
        {
            property.arraySize = amounts == null ? 0 : amounts.Length;
            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_type").intValue = (int)amounts[i].Type;
                element.FindPropertyRelative("_amount").intValue = amounts[i].Amount;
            }
        }

        private T CreateBaseConfig<T>(
            string id,
            string displayName,
            Vector2Int footprint,
            ResourceAmount[] buildCost = null,
            ResourceAmount[] demolishCost = null)
            where T : BuildingConfigBase
        {
            T config = Track(ScriptableObject.CreateInstance<T>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = displayName;
            serialized.FindProperty("_prefab").objectReferenceValue = CreatePrefabStub();
            serialized.FindProperty("_footprint").vector2IntValue = footprint;
            SetResourceAmounts(serialized.FindProperty("_buildCost"), buildCost);
            SetResourceAmounts(serialized.FindProperty("_demolishCost"), demolishCost);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private static void SetBoosterData(
            BuildingConfigBase config,
            int radius,
            float bonusPercent,
            BuildingConfigBase[] targets)
        {
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_radius").intValue = radius;
            serialized.FindProperty("_bonusPercent").floatValue = bonusPercent;
            SerializedProperty targetProperty = serialized.FindProperty("_targetConfigs");
            targetProperty.arraySize = targets == null ? 0 : targets.Length;
            if (targets != null)
            {
                for (int i = 0; i < targets.Length; i++)
                {
                    targetProperty.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            for (int i = _buildingSystems.Count - 1; i >= 0; i--)
            {
                if (_buildingSystems[i] != null)
                {
                    _buildingSystems[i].Dispose();
                }
            }

            _buildingSystems.Clear();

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
    }
}
