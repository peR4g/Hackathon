# ARCHITECTURE.md

> Minimal living architecture doc for the 4-developer hackathon team. Keep it concise and update only with team agreement.

## 1. Core Architectural Principles

1. **Single Entry Point (Composition Root):**
   - One `Bootstrapper` (`MonoBehaviour` in the startup/main scene) constructs, wires, and initializes systems in explicit order.
   - No scattered initialization across `Awake()` / `Start()` and no `ScriptExecutionOrder` hacks.

2. **Explicit Lifecycle & Centralized Updates:**
   - Pure C# systems follow explicit lifecycle phases (`Construct` -> `Initialize()` -> tick calls -> `Dispose()`).
   - `Update()`, `FixedUpdate()`, and `LateUpdate()` live in the entry point (`Bootstrapper`), which explicitly ticks systems in deterministic order (and controls pause cleanly) instead of scattering `Update()` across dozens of `MonoBehaviour`s.

3. **Minimal `MonoBehaviour` (Pure C# Logic + Thin Views):**
   - Gameplay logic, state machines, timers, and calculations live in plain C# classes (unit-testable in `Hackathon.Tests.EditMode`).
   - `MonoBehaviour` is used **only** for thin engine/UI adapters (`Bootstrapper`, physics/collision bridges, `Animator` wrappers, `Canvas` UI views).

4. **ScriptableObject-Driven Architecture:**
   - **SO as Data (`ScriptableObjects/Configs/`):** weapons, enemy configs, wave settings, player stats.
   - **SO as Event Channels (`ScriptableObjects/Events/`):** decoupled communication between systems (e.g., an enemy raises an SO event; HUD listens to that channel — neither knows about the other).
   - No direct cross-module controller references or static singletons. Always unsubscribe on `Dispose` / `OnDisable`.

## 2. Scene & Merge Safety
- **One owner per scene:** Never edit the shared main scene simultaneously on different branches.
- Developers test features in prefabs and personal scenes (`Assets/_Project/Scenes/TestScenes/`), then integrate sequentially.
- **No raw YAML edits:** Modify `.unity`, `.prefab`, `.asset`, `.meta` only via Unity Editor, Unity MCP, or Unity CLI/Editor scripts.

## 3. Folder & Assembly Layout

```text
Assets/
  _Project/
    Art/                          # Models/, Textures/, Materials/, Animations/
    Audio/                        # SFX/, Music/
    Prefabs/                      # Gameplay prefabs (player, enemies, props)
    Scenes/
      TestScenes/                 # Personal dev scenes (Alexey, Ivan, Dmitri, Maksim)
    ScriptableObjects/
      Events/                     # SO Event Channels
      Configs/                    # SO Data/Balance configs
    Scripts/
      Runtime/
        Hackathon.Runtime.asmdef  # Core + UI + feature gameplay scripts
        Core/                     # Bootstrapper, SO Event base types, GameState (protected)
        UI/                       # Canvas views, presenters, HUD/menus
        <Feature>/                # Domain modules (assigned in Docs/ROADMAP.md)
      Editor/
        Hackathon.Editor.asmdef   # All UnityEditor code & tools
      Tests/
        EditMode/
          Hackathon.Tests.EditMode.asmdef
    UI/
      Prefabs/                    # Canvas, HUD, popups, widgets
      Sprites/                    # UI icons, frames, backgrounds
      Fonts/                      # Custom/Cyrillic TMP fonts
    VFX/                          # Particle prefabs, ShaderGraphs
  Settings/                       # URP pipeline & renderer assets
  TextMesh Pro/                   # Imported TMP Essentials (generated once in main)
  ThirdParty/                     # External Asset Store / free packs
  InputSystem_Actions.inputactions
```

## 4. Shared Contracts
- **Entry Point & Boot Order:** one scene-local `GameBootstrapper` (`Scripts/Runtime/Core/GameBootstrapper.cs`) per gameplay scene, root scale `(1, 1, 1)`, no `DontDestroyOnLoad`. `Awake()` validates serialized refs (`null` -> `GameLog.Error` + `enabled = false`, no silent fallback), calls `GameLog.Configure(_logConfig)`, constructs `GameStateController(_gameStateChangedEvent)`. `Update()` gates future ticks on `IsGameplayActive`. `OnDestroy()` releases the controller and calls `GameLog.Configure(null)`.
- **Game State:** `GameState { Playing, Paused, Won, Lost }` (`Core/States/`). Transitions validated only by `GameStateController.TrySetState`: allowed are `Playing -> Paused|Won|Lost`, `Paused -> Playing`, `Won|Lost -> Playing` (restart); duplicates return `false` and raise nothing; every other pair (`Won <-> Lost`, `Won|Lost -> Paused`, `Paused -> Won|Lost`) logs `GameLog.Error` and returns `false`. `Paused` is a contract-only state for now: pause UX (Esc, panel, `Time.timeScale`) is deferred.
- **SO Event Channels:** `GameEvent` (parameterless) and `GameEvent<T>` (`Core/Events/`), concrete `GameStateEvent : GameEvent<GameState>`. Asset: `Assets/_Project/ScriptableObjects/Events/GameStateChanged.asset` (shared by all scenes). Systems subscribe to the SO asset — never look up the bootstrapper or state through it — and unsubscribe symmetrically in `OnDisable`/`OnDestroy`. Raising happens only in the system that owns the change.
- **Debug Utility:** `GameLog` (`Core/Logging/`) — static, configured once in `Bootstrapper.Awake()` from `DebugLogConfig`. `Info(LogCategory, string)` is gated by `UNITY_EDITOR`/`DEBUG` (stripped from release) and filtered by the config asset; `Warn`/`Error` are never filtered. Mutable static config resets under `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` (class is marked `NoAutoStaticsCleanup` because the reset is explicit — see `Docs/local/decisions.md`). Asset: `Assets/_Project/ScriptableObjects/Configs/DebugLogConfig.asset`.
- **Grid (`Scripts/Runtime/Grid/` — see `Docs/GRID_GUIDE.md`):** `GridConfig` (SO) validates odd symmetric sizes and map capacity; `GridLayout` is the single source of truth for the concentric zone rects (TownHall → InnerZone → InnerWall → UnitCorridor → OuterWall → empty strip → EnemySpawnBorder) and is shared by `GridSystem` and `GridDebugView`. `GridSystem` is a pure C# service implementing `IWalkabilityGrid` and `IDisposable`: it owns the flat `GridCell[]` state, keeps the `EnemySpawnCells` list in sync on occupy/release and flag edits, answers `IsWalkable` live from cell occupancy (`None` and `Unit` are walkable; static occupants and OOB return `false`), and raises `CellChanged` only on actual mutations. Occupancy is enforced per type (`Building` requires `Buildable`, `Unit` requires `UnitPlaceable`; walls and obstacles fit any unoccupied in-bounds cell; `TownHall` is init-only, `Obstacle` is release-protected). Thin views (`GridFloorView`, `GridDebugView`) are composed by the scene-local `GridBootstrapper` in `TestScenes/Alexey.unity`.
- **Grid Selection (`Scripts/Runtime/Grid/`):** `GridSelectionService` (pure C#, `IDisposable`) tracks nullable `HoveredCell`/`SelectedCell`, raises `HoveredCellChanged`/`SelectedCellChanged` only on real changes, normalizes out-of-bounds hover to `null`, clears selection on select-with-null, and answers `IsCellAvailable(cell)` as `CanBuildAt(cell) || CanPlaceUnitAt(cell)`. `GridSelectionView` is a thin `MonoBehaviour` with no `Awake`/`Start`/`Update`: `GridBootstrapper` initializes it with the grid, service, camera and `GridCellHighlight` ShaderGraph material; `GridBootstrapper.Update()` calls `Tick()` (mathematical `Y = 0` plane raycast, hover, LMB select, RMB clear) and `GridBootstrapper.OnDestroy()` disposes in reverse order (`GridSelectionView` → `GridSelectionService` → `GridSystem`). Highlight colors/alpha are applied through a cached `MaterialPropertyBlock`. Scene: `TestScenes/Alexey.unity`, camera at `(0, 105, -60.62178)` / `(60, 0, 0)` (raised from the 101-map value to keep the current 111×111 map fully in view).
- **Camera Control (`Scripts/Runtime/CameraControl/`):** `CameraController` is a thin `MonoBehaviour` on `MainCamera`, initialized by `GridBootstrapper` with the main `Camera` and ticked from `GridBootstrapper.Update()`. Controls: WASD moves along ground-projected camera axes, RMB drag pans the ground, Q/E yaw around world Y, R/F and the mouse wheel dolly along the view direction. Pitch stays 60° (the angle is intentionally not modified); zoom height is clamped to `[25, 200]`. `GridSelectionView` treats RMB as a short click (≤5 px) for clearing selection, so camera dragging does not clear it. Input is read from `Keyboard.current`/`Mouse.current`; the shared `InputSystem_Actions.inputactions` remains untouched.
- **Core Contracts (`Scripts/Runtime/Core/Contracts/` — see `Docs/CONTRACTS_GUIDE.md`):** `IDamageable` (`float CurrentHp`/`MaxHp`, `IsAlive`, `bool TakeDamage(float)`): returns `true` only when damage was applied; returns `false` without any state change for invalid amounts (`DamageAmount.IsValid`: zero, negative, NaN, infinity) or an already dead target; never throws. It is a thin HP capability — no position, team, AI or events — so death handling belongs to the owner (`BuildingSystem` → `Destroyed`, `WallSystem` → `Breached`, `CombatSystem` → `UnitDiedEvent`). Implemented by `BuildingBase`, `WallSegment` and explicitly by `CombatUnit`/`PointTarget` (`CurrentHp => Health`, `IsAlive => !IsDead`); every implementation is checked by the shared `DamageableContract` tests. `IWalkabilityGrid` (`Width`/`Height`/`CellSize`, `IsInBounds`, `IsWalkable`, `WorldToCell`, `CellToWorldCenter`): read-only walkability and coordinate contract implemented by `GridSystem` (`None` and `Unit` walkable; static occupants block) so pathfinding can consume the map grid without touching `Grid/` internals. `ResourceType`, `ResourceAmount` (serializable type/amount pair), and `IResourceCostHandler` (`CanAfford`/`TrySpend`): costs lists are never null; after `CanAfford == true`, `TrySpend` must succeed for the same list or the caller treats it as a broken contract (`GameLog.Error` + rollback). Shared by buildings, walls, combat and the future economy.
- **Buildings (`Scripts/Runtime/Buildings/`):** `BuildingConfigBase` (SO data, serialized `Footprint`, `TryValidate`, abstract `CreateBuilding` factory) and `BuildingBase` (pure C# `IDamageable` with `OccupiedCells` and `AdjacencyBonusMultiplier`), plus role pairs: `BoosterBuildingConfig`/`BoosterBuilding` (the only `IAdjacencyBooster` implementation), `TownHallBuildingConfig`/`TownHallBuilding` (a booster subclass that cannot be demolished), `ResourceBuildingConfig`/`ResourceBuilding` (`EffectiveOutput`), `RecruitBuildingConfig`/`RecruitBuilding` (unlocked unit ids, queue size) and `AttackBuildingConfig`/`AttackBuilding` (float damage/range/interval/AoE data, derived `IsAoe`); `BasicBuildingConfig`/`BasicBuilding` stay as the simplest pair used by tests. No role adds a second `IDamageable` implementation and the module does not depend on `Hackathon.Combat`. `BuildingSystem` is the pure C# `IDisposable` owner: validates configs, enforces `GridSystem.CanBuildAt`/`TryOccupy`, checks/spends `IResourceCostHandler` (grid occupancy is rolled back if `TrySpend` fails), keeps a cell → building lookup plus a list that enumerates every building once (`Buildings`), releases cells on destruction, and raises C# `BuildingPlaced`/`BuildingRemoved`/`BuildingBonusChanged` plus the SO channels `BuildingEvent`/`BuildingRemovedEvent`/`GameEvent`. Only 1×1 configs are player-placeable. Expected gameplay rejections return `false` silently; successful place/demolish/destroy operations log `GameLog.Info(LogCategory.Gameplay, ...)`; invalid configs, multi-cell placement attempts and broken cost-handler contracts log `GameLog.Error(LogCategory.Gameplay, ...)`. `BuildingViewManager` creates/destroys prefab views and first syncs from `BuildingSystem.Buildings`; `BuildingPlacementView` is the thin input adapter (digit hotkeys `1`–`9`/`0` and `Tab`/`Shift+Tab` pick a palette entry, LMB place, `X` demolish, `Esc`/short RMB exit build mode; every palette entry must be 1×1) ticked after `GridSelectionView`. Scene: `TestScenes/Alexey.unity`, `BuildingsRoot` at origin with both views; `GridBootstrapper` owns and disposes the system.
- **Town Hall & Adjacency (part of Buildings):** When `BuildingSystem` is constructed with a `TownHallBuildingConfig`, exactly one town hall is auto-spawned centred on `GridSystem.Layout.TownHallRect`: the config must validate, its footprint must equal the rect size and its cells must still hold `CellOccupantType.TownHall`, otherwise the constructor throws before anything is registered. The town hall cannot be demolished; when it is destroyed, its cells keep the `TownHall` occupant (the area stays closed and non-walkable) and the SO `TownHallDestroyed` channel is raised last. Adjacency is data-driven and reactive: a building implementing `IAdjacencyBooster` boosts every building within `Radius` (Chebyshev distance between any occupied cells) whose config asset is among its targets, and `AdjacencyBonusMultiplier = 1 + Σ(BonusPercent of each distinct booster config in range) / 100` — one config asset counts once however many of its buildings are in range, different configs sum. Multipliers are recalculated only when a building is placed, demolished or destroyed (never per frame, with reused buffers) and are final before `BuildingPlaced`/`BuildingRemoved` is delivered; every other building whose multiplier changed gets `BuildingBonusChanged` (C# + SO) with an Info log, never the building that was just placed.
- **Walls (`Scripts/Runtime/Walls/`):** `WallConfig` (SO per layer: `WallLayer.Inner`/`Outer`, `_maxHp`, prefab with a mesh) and pure C# `WallSegment` (`IDamageable`, `Breached` event, `IsBreached`). `WallSystem` (`IDisposable`) creates one segment per grid wall cell (every `InnerWall`/`OuterWall` occupant of `GridSystem.Layout.InnerWallRect`/`OuterWallRect`), releases the cell and raises `WallBreached` on breach, and restores through `TryRestoreOrBuildWall(layer, cell)` only for cells strictly inside that layer's ring (rect minus `InnerZoneRect`/`UnitCorridorRect`), re-occupying via `TryOccupy` and raising `WallRestored`. `WallViewManager` keeps one pooled prefab instance per segment, hides it on breach and re-shows it on restore. Breach/restore log `GameLog.Info(LogCategory.Gameplay, ...)`. Scene: `WallsRoot` at origin in `TestScenes/Alexey.unity`; `GridBootstrapper` owns/disposes the system. No repair cost, wall pushing or unit hosting yet.
- **Deferred (not part of this contract yet):** pause UX, Input Action Maps (`Assets/InputSystem_Actions.inputactions` — shared, coordinate edits), audio architecture, `MainMenu`/`SceneLoader`, UI screens, tower firing (attack buildings carry data only), the economy tick, recruiting from `RecruitBuilding`, win/lose handling of `TownHallDestroyed`, the 7 remaining design-doc building assets, wall pushing/unit hosting/repair cost, `ICombatTarget` (enemies attacking buildings/walls through `IDamageable`), wiring `Combat` pathfinding onto `IWalkabilityGrid` (A* / `PathfindingGrid` side), and grid/selection/camera/buildings integration into `SampleScene.unity` (all now live only in the personal test scene).
