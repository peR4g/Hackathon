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
- **Grid (`Scripts/Runtime/Grid/` — see `Docs/GRID_GUIDE.md`):** `GridConfig` (SO) validates odd symmetric sizes and map capacity; `GridLayout` is the single source of truth for the concentric zone rects (TownHall → InnerZone → InnerWall → UnitCorridor → OuterWall → empty strip → EnemySpawnBorder) and is shared by `GridSystem` and `GridDebugView`. `GridSystem` is a pure C# service implementing `IDisposable`: it owns the flat `GridCell[]` state, keeps the `EnemySpawnCells` list in sync on occupy/release and flag edits, and raises `CellChanged` only on actual mutations. Occupancy is enforced per type (`Building` requires `Buildable`, `Unit` requires `UnitPlaceable`; walls and obstacles fit any unoccupied in-bounds cell; `TownHall` is init-only, `Obstacle` is release-protected). Thin views (`GridFloorView`, `GridDebugView`) are composed by the scene-local `GridBootstrapper` in `TestScenes/Alexey.unity`.
- **Grid Selection (`Scripts/Runtime/Grid/`):** `GridSelectionService` (pure C#, `IDisposable`) tracks nullable `HoveredCell`/`SelectedCell`, raises `HoveredCellChanged`/`SelectedCellChanged` only on real changes, normalizes out-of-bounds hover to `null`, clears selection on select-with-null, and answers `IsCellAvailable(cell)` as `CanBuildAt(cell) || CanPlaceUnitAt(cell)`. `GridSelectionView` is a thin `MonoBehaviour` with no `Awake`/`Start`/`Update`: `GridBootstrapper` initializes it with the grid, service, camera and `GridCellHighlight` ShaderGraph material; `GridBootstrapper.Update()` calls `Tick()` (mathematical `Y = 0` plane raycast, hover, LMB select, RMB clear) and `GridBootstrapper.OnDestroy()` disposes in reverse order (`GridSelectionView` → `GridSelectionService` → `GridSystem`). Highlight colors/alpha are applied through a cached `MaterialPropertyBlock`. Scene: `TestScenes/Alexey.unity`, camera at `(0, 105, -60.62178)` / `(60, 0, 0)` (raised from the 101-map value to keep the current 111×111 map fully in view).
- **Camera Control (`Scripts/Runtime/CameraControl/`):** `CameraController` is a thin `MonoBehaviour` on `MainCamera`, initialized by `GridBootstrapper` with the main `Camera` and ticked from `GridBootstrapper.Update()`. Controls: WASD moves along ground-projected camera axes, RMB drag pans the ground, Q/E yaw around world Y, R/F and the mouse wheel dolly along the view direction. Pitch stays 60° (the angle is intentionally not modified); zoom height is clamped to `[25, 200]`. `GridSelectionView` treats RMB as a short click (≤5 px) for clearing selection, so camera dragging does not clear it. Input is read from `Keyboard.current`/`Mouse.current`; the shared `InputSystem_Actions.inputactions` remains untouched.
- **Deferred (not part of this contract yet):** pause UX, Input Action Maps (`Assets/InputSystem_Actions.inputactions` — shared, coordinate edits), audio architecture, `MainMenu`/`SceneLoader`, UI screens, grid/selection/camera integration into `SampleScene.unity` (all now live only in the personal test scene).
