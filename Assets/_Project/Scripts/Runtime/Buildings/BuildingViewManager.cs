using System.Collections.Generic;
using Hackathon.Core;
using Hackathon.Grid;
using UnityEngine;

namespace Hackathon.Buildings
{
    /// <summary>Thin view adapter: instantiates and destroys building prefabs for placed/removed buildings.</summary>
    public sealed class BuildingViewManager : MonoBehaviour
    {
        private readonly Dictionary<BuildingBase, GameObject> _views = new Dictionary<BuildingBase, GameObject>();
        private GridSystem _grid;
        private BuildingSystem _buildingSystem;
        private bool _initialized;

        public void Initialize(GridSystem grid, BuildingSystem buildingSystem)
        {
            if (_initialized)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(BuildingViewManager)} is already initialized.");
                return;
            }

            if (grid == null || buildingSystem == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(BuildingViewManager)}: missing grid or building system.");
                return;
            }

            _grid = grid;
            _buildingSystem = buildingSystem;

            foreach (BuildingBase building in _buildingSystem.Buildings)
            {
                CreateView(building);
            }

            _buildingSystem.BuildingPlaced += OnBuildingPlaced;
            _buildingSystem.BuildingRemoved += OnBuildingRemoved;
            _initialized = true;
        }

        public void Dispose()
        {
            if (_buildingSystem != null)
            {
                _buildingSystem.BuildingPlaced -= OnBuildingPlaced;
                _buildingSystem.BuildingRemoved -= OnBuildingRemoved;
                _buildingSystem = null;
            }

            foreach (GameObject view in _views.Values)
            {
                DestroyOwnedObject(view);
            }

            _views.Clear();
            _grid = null;
            _initialized = false;
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private void OnBuildingPlaced(BuildingBase building)
        {
            if (!_initialized)
            {
                return;
            }

            CreateView(building);
        }

        private void OnBuildingRemoved(BuildingRemovedInfo info)
        {
            if (_views.TryGetValue(info.Building, out GameObject view))
            {
                _views.Remove(info.Building);
                DestroyOwnedObject(view);
            }
        }

        private void CreateView(BuildingBase building)
        {
            if (building == null || building.Config == null || building.Config.Prefab == null)
            {
                GameLog.Error(LogCategory.Gameplay, $"{nameof(BuildingViewManager)}: building or its prefab is missing, view skipped.");
                return;
            }

            if (_views.ContainsKey(building))
            {
                return;
            }

            GameObject view = Instantiate(
                building.Config.Prefab,
                _grid.CellToWorldCenter(building.OriginCell),
                Quaternion.identity,
                transform);
            view.name = $"{building.Config.Id}_View";
            view.transform.localScale = Vector3.one * _grid.CellSize;
            _views.Add(building, view);
        }

        private static void DestroyOwnedObject(Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
