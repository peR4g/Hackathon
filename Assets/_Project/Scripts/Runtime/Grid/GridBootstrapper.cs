using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.CameraControl;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Population;
using Hackathon.UI;
using Hackathon.Walls;
using UnityEngine;

namespace Hackathon.Grid
{
    /// <summary>Scene-local composition root for the grid feature. Kept out of protected Core while the grid is developed in the personal test scene.</summary>
    public sealed class GridBootstrapper : MonoBehaviour
    {
        [SerializeField] private GridConfig _config;
        [SerializeField] private GridFloorView _floorView;
        [SerializeField] private GridDebugView _debugView;
        [SerializeField] private Camera _camera;
        [SerializeField] private CameraController _cameraController;
        [SerializeField] private CameraConfig _cameraConfig;
        [SerializeField] private GridSelectionView _selectionView;
        [SerializeField] private EconomyConfig _economyConfig;
        [SerializeField] private GameEvent _economyChangedEvent;
        [SerializeField] private PopulationConfig _populationConfig;
        [SerializeField] private GameEvent _populationChangedEvent;
        [SerializeField] private ResourceHudView _resourceHudView;
        [SerializeField] private BuildPaletteHudView _buildPaletteHudView;
        [SerializeField] private KingView _kingView;
        [SerializeField] private BuildingConfigBase[] _buildingPalette;
        [SerializeField] private BuildingEvent _buildingPlacedEvent;
        [SerializeField] private BuildingRemovedEvent _buildingRemovedEvent;
        [SerializeField] private TownHallBuildingConfig _townHallConfig;
        [SerializeField] private GameEvent _townHallDestroyedEvent;
        [SerializeField] private BuildingEvent _buildingBonusChangedEvent;
        [SerializeField] private BuildingViewManager _buildingViewManager;
        [SerializeField] private BuildingPlacementView _buildingPlacementView;
        [SerializeField] private WallConfig _innerWallConfig;
        [SerializeField] private WallConfig _outerWallConfig;
        [SerializeField] private WallViewManager _wallViewManager;
        [SerializeField] private GameStateEvent _gameStateChangedEvent;
        [Tooltip("Стартовые постройки сцены: ставятся бесплатно до привязки экономики и населения")]
        [SerializeField] private StartingBuilding[] _startingBuildings = System.Array.Empty<StartingBuilding>();

        private GridSystem _grid;
        private GridSelectionService _selection;
        private EconomySystem _economySystem;
        private BuildingSystem _buildingSystem;
        private PopulationSystem _populationSystem;
        private WallSystem _wallSystem;
        private GameState _gameState = GameState.Playing;
        private KingMood _kingMood;

        /// <summary>Read-only access to the wall system for other scene-local bootstrappers; null until Awake succeeds.</summary>
        public WallSystem Walls => _wallSystem;

        /// <summary>Grid created in <c>Awake</c>; null until then or when validation failed. Read-only access for other scene-local bootstrappers.</summary>
        public GridSystem Grid => _grid;

        /// <summary>Placed buildings lookup (<c>TryGetBuilding</c>); null before <c>Awake</c>. Read-only access for other scene-local bootstrappers.</summary>
        public BuildingSystem Buildings => _buildingSystem;

        /// <summary>Economy created in <c>Awake</c>; null until then or when validation failed. Read-only access for other scene-local bootstrappers.</summary>
        public EconomySystem Economy => _economySystem;

        /// <summary>Population created in <c>Awake</c>; null until then or when validation failed. Read-only access for other scene-local bootstrappers.</summary>
        public PopulationSystem Population => _populationSystem;

        /// <summary>Hover/selection service of the grid view; null before <c>Awake</c>. Other modules set placement rules on it.</summary>
        public GridSelectionService Selection => _selection;

        /// <summary>Build/demolish mode input view; null before <c>Awake</c>. Other modules cancel the mode through it.</summary>
        public BuildingPlacementView Placement => _buildingPlacementView;

        private void Awake()
        {
            if (_config == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_config)} is not assigned.");
                return;
            }

            if (_floorView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_floorView)} is not assigned.");
                return;
            }

            if (_debugView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_debugView)} is not assigned.");
                return;
            }

            if (_camera == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_camera)} is not assigned.");
                return;
            }

            if (_cameraController == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_cameraController)} is not assigned.");
                return;
            }

            if (_cameraConfig == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_cameraConfig)} is not assigned.");
                return;
            }

            if (_selectionView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_selectionView)} is not assigned.");
                return;
            }

            if (_economyConfig == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_economyConfig)} is not assigned.");
                return;
            }

            if (_economyChangedEvent == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_economyChangedEvent)} is not assigned.");
                return;
            }

            if (_populationConfig == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_populationConfig)} is not assigned.");
                return;
            }

            if (_populationChangedEvent == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_populationChangedEvent)} is not assigned.");
                return;
            }

            if (_resourceHudView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_resourceHudView)} is not assigned.");
                return;
            }

            if (_buildPaletteHudView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_buildPaletteHudView)} is not assigned.");
                return;
            }

            if (_kingView == null)
            {
                GameLog.Info(
                    LogCategory.Grid,
                    $"{nameof(GridBootstrapper)}: {nameof(_kingView)} is not assigned; the King portrait is optional and stays hidden.");
            }

            if (_buildingPlacedEvent == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_buildingPlacedEvent)} is not assigned.");
                return;
            }

            if (_buildingRemovedEvent == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_buildingRemovedEvent)} is not assigned.");
                return;
            }

            if (_townHallConfig == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_townHallConfig)} is not assigned.");
                return;
            }

            if (_townHallDestroyedEvent == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_townHallDestroyedEvent)} is not assigned.");
                return;
            }

            if (_buildingBonusChangedEvent == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_buildingBonusChangedEvent)} is not assigned.");
                return;
            }

            if (_buildingViewManager == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_buildingViewManager)} is not assigned.");
                return;
            }

            if (_buildingPlacementView == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_buildingPlacementView)} is not assigned.");
                return;
            }

            if (_innerWallConfig == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_innerWallConfig)} is not assigned.");
                return;
            }

            if (_outerWallConfig == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_outerWallConfig)} is not assigned.");
                return;
            }

            if (_wallViewManager == null)
            {
                FailValidation($"{nameof(GridBootstrapper)}: {nameof(_wallViewManager)} is not assigned.");
                return;
            }

            if (!_config.TryValidate(out string error))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(GridConfig)}. {error}");
                return;
            }

            if (!TryValidateBuildingPalette(out string paletteError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: {paletteError}");
                return;
            }

            if (!_townHallConfig.TryValidate(out string townHallError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(_townHallConfig)}. {townHallError}");
                return;
            }

            // GridLayout builds TownHallRect from GridConfig.TownHallSize; the footprint is the data that must match it.
            if (_townHallConfig.Footprint != _config.TownHallSize)
            {
                FailValidation(
                    $"{nameof(GridBootstrapper)}: {nameof(_townHallConfig)} footprint {_townHallConfig.Footprint} must equal {nameof(GridConfig.TownHallSize)} {_config.TownHallSize}.");
                return;
            }

            if (!_innerWallConfig.TryValidate(out string innerWallError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(_innerWallConfig)}. {innerWallError}");
                return;
            }

            if (!_outerWallConfig.TryValidate(out string outerWallError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(_outerWallConfig)}. {outerWallError}");
                return;
            }

            if (_innerWallConfig.Layer != WallLayer.Inner || _outerWallConfig.Layer != WallLayer.Outer)
            {
                FailValidation($"{nameof(GridBootstrapper)}: wall config layers must be Inner/Outer respectively.");
                return;
            }

            if (!_cameraConfig.TryValidate(out string cameraError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(CameraConfig)}. {cameraError}");
                return;
            }

            // One RMB gesture: the camera turns a press into a drag past its deadzone, the views clear selection
            // and build mode below their own threshold. Different numbers would move the camera on a short click.
            if (!_cameraConfig.TryValidateDragDeadzoneMatches(GridSelectionView.ClearClickMaxPixels, nameof(GridSelectionView), out string selectionDeadzoneError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: {selectionDeadzoneError}");
                return;
            }

            if (!_cameraConfig.TryValidateDragDeadzoneMatches(BuildingPlacementView.ClearClickMaxPixels, nameof(BuildingPlacementView), out string placementDeadzoneError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: {placementDeadzoneError}");
                return;
            }

            if (!_economyConfig.TryValidate(out string economyError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(EconomyConfig)}. {economyError}");
                return;
            }

            if (!_populationConfig.TryValidate(out string populationError))
            {
                FailValidation($"{nameof(GridBootstrapper)}: invalid {nameof(PopulationConfig)}. {populationError}");
                return;
            }

            _grid = new GridSystem(_config);
            _floorView.Initialize(_grid.WorldWidth, _grid.WorldHeight, _grid.CellSize);
            _debugView.Initialize(_grid);
            _selection = new GridSelectionService(_grid);
            _cameraController.Initialize(
                _camera,
                _cameraConfig,
                new Rect(-_grid.WorldWidth * 0.5f, -_grid.WorldHeight * 0.5f, _grid.WorldWidth, _grid.WorldHeight),
                _grid.CellSize);
            _selectionView.Initialize(_grid, _selection, _camera);
            _economySystem = new EconomySystem(_economyConfig, _economyChangedEvent);
            _buildingSystem = new BuildingSystem(
                _grid,
                _economySystem,
                _buildingPlacedEvent,
                _buildingRemovedEvent,
                _townHallConfig,
                _townHallDestroyedEvent,
                _buildingBonusChangedEvent);
            PlaceStartingBuildings();
            _economySystem.BindBuildings(_buildingSystem);
            _populationSystem = new PopulationSystem(
                _buildingSystem,
                _economySystem,
                _populationConfig,
                _populationChangedEvent);
            _buildingViewManager.Initialize(_grid, _buildingSystem);
            _buildingPlacementView.Initialize(_grid, _selection, _buildingSystem, _buildingPalette);
            _wallSystem = new WallSystem(_grid, _innerWallConfig, _outerWallConfig);
            _wallViewManager.Initialize(_grid, _wallSystem);
            _resourceHudView.Initialize(_economySystem, _populationSystem);
            _buildPaletteHudView.Initialize(_buildingPalette, _economySystem, _buildingPlacementView);

            if (_gameStateChangedEvent != null)
            {
                _gameStateChangedEvent.Raised += OnGameStateChanged;
            }

            // король в углу: необязательный HUD-портрет (MaksimScene); в остальных сценах его нет
            if (_kingView != null)
            {
                _kingMood = new KingMood();
                _kingView.Bind(_kingMood);
                _buildingPlacedEvent.Raised += HandleKingBuildingPlaced;
                _townHallDestroyedEvent.Raised += HandleKingTownHallDestroyed;
            }

            GameLog.Info(
                LogCategory.Grid,
                $"{nameof(GridBootstrapper)}: initialized {_grid.Width}x{_grid.Height} grid, town hall '{_townHallConfig.Id}', {_buildingPalette.Length} building config(s), {_wallSystem.Segments.Count} wall segment(s), {_wallSystem.Gates.Count} gate(s).");
        }

        // Стартовые постройки главной сцены: те же проверки и события, что у TryPlace, но без списания
        // ресурсов. Ставятся до BindBuildings и создания населения, чтобы доход, жильё и HUD сразу их видели.
        private void PlaceStartingBuildings()
        {
            for (int i = 0; i < _startingBuildings.Length; i++)
            {
                StartingBuilding start = _startingBuildings[i];
                if (start.Config == null)
                {
                    GameLog.Error(LogCategory.Gameplay, $"{nameof(GridBootstrapper)}: starting building {i + 1} has no config.");
                    continue;
                }

                // Смещение от центра, а не абсолютная клетка: карта и inner могут меняться.
                // При маленьком inner прижимаем здание к краю, чтобы оно осталось внутри базы.
                int innerHalfX = (_grid.Layout.InnerZoneRect.width - 1) / 2;
                int innerHalfY = (_grid.Layout.InnerZoneRect.height - 1) / 2;
                Vector2Int offset = new Vector2Int(
                    Mathf.Clamp(start.Offset.x, -innerHalfX, innerHalfX),
                    Mathf.Clamp(start.Offset.y, -innerHalfY, innerHalfY));
                Vector2Int cell = _grid.CenterCell + offset;
                if (!_buildingSystem.TryPlacePreplaced(start.Config, cell, out BuildingBase placed))
                {
                    GameLog.Error(LogCategory.Gameplay,
                        $"{nameof(GridBootstrapper)}: starting building '{start.Config.Id}' at {cell} was rejected.");
                    continue;
                }

                GameLog.Info(LogCategory.Gameplay,
                    $"{nameof(GridBootstrapper)}: placed starting building '{placed.Config.Id}' at {placed.OriginCell}.");
            }
        }

        private void Update()
        {
            if (_gameState != GameState.Playing)
            {
                return;
            }

            if (_cameraController != null)
            {
                _cameraController.Tick();
            }

            if (_selectionView != null)
            {
                _selectionView.Tick();
            }

            if (_buildPaletteHudView != null)
            {
                _buildPaletteHudView.Tick();
            }

            if (_buildingPlacementView != null)
            {
                _buildingPlacementView.Tick();
            }

            if (_economySystem != null)
            {
                _economySystem.Tick(Time.deltaTime);
            }

            if (_kingView != null)
            {
                _kingView.Tick(Time.deltaTime);
            }
        }

        // отряд вышел из казармы — король реагирует (боёвка вызывает это напрямую: своего канала у найма нет)
        public void ReactToArmySent()
        {
            _kingView?.React(KingMood.State.ArmySent);
        }

        private void HandleKingBuildingPlaced(BuildingBase building)
        {
            _kingView?.React(KingMood.State.BuildingPlaced);
        }

        private void HandleKingTownHallDestroyed()
        {
            _kingView?.React(KingMood.State.TownHallDestroyed);
        }

        private void OnDestroy()
        {
            if (_gameStateChangedEvent != null)
            {
                _gameStateChangedEvent.Raised -= OnGameStateChanged;
            }

            if (_buildingPlacedEvent != null)
            {
                _buildingPlacedEvent.Raised -= HandleKingBuildingPlaced;
            }

            if (_townHallDestroyedEvent != null)
            {
                _townHallDestroyedEvent.Raised -= HandleKingTownHallDestroyed;
            }

            if (_kingView != null)
            {
                _kingView.Dispose();
            }

            _kingMood = null;

            if (_buildPaletteHudView != null)
            {
                _buildPaletteHudView.Dispose();
            }

            if (_resourceHudView != null)
            {
                _resourceHudView.Dispose();
            }

            if (_populationSystem != null)
            {
                _populationSystem.Dispose();
                _populationSystem = null;
            }

            if (_buildingPlacementView != null)
            {
                _buildingPlacementView.Dispose();
            }

            if (_wallViewManager != null)
            {
                _wallViewManager.Dispose();
            }

            if (_wallSystem != null)
            {
                _wallSystem.Dispose();
                _wallSystem = null;
            }

            if (_buildingViewManager != null)
            {
                _buildingViewManager.Dispose();
            }

            if (_buildingSystem != null)
            {
                _buildingSystem.Dispose();
                _buildingSystem = null;
            }

            if (_economySystem != null)
            {
                _economySystem.Dispose();
                _economySystem = null;
            }

            if (_selectionView != null)
            {
                _selectionView.Dispose();
            }

            if (_cameraController != null)
            {
                _cameraController.Dispose();
            }

            if (_selection != null)
            {
                _selection.Dispose();
                _selection = null;
            }

            if (_grid != null)
            {
                _grid.Dispose();
                _grid = null;
            }
        }

        private void OnGameStateChanged(GameState state)
        {
            _gameState = state;
        }

        private bool TryValidateBuildingPalette(out string error)
        {
            if (_buildingPalette == null || _buildingPalette.Length == 0)
            {
                error = $"{nameof(_buildingPalette)} is not assigned or empty.";
                return false;
            }

            var ids = new HashSet<string>();
            for (int i = 0; i < _buildingPalette.Length; i++)
            {
                BuildingConfigBase config = _buildingPalette[i];
                if (config == null)
                {
                    error = $"{nameof(_buildingPalette)}[{i}] is null.";
                    return false;
                }

                if (!config.TryValidate(out string configError))
                {
                    error = $"{nameof(_buildingPalette)}[{i}] is invalid: {configError}";
                    return false;
                }

                if (config.Footprint != Vector2Int.one)
                {
                    error = $"{nameof(_buildingPalette)}[{i}] '{config.Id}' has footprint {config.Footprint}; only 1x1 buildings are placeable.";
                    return false;
                }

                if (!ids.Add(config.Id))
                {
                    error = $"{nameof(_buildingPalette)} contains duplicate id '{config.Id}'.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private void FailValidation(string message)
        {
            GameLog.Error(LogCategory.Grid, message);
            enabled = false;
        }
    }
}
