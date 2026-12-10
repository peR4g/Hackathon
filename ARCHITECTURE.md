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

## 4. Shared Contracts (`TODO`)
- **Entry Point & Boot Order:** `GameBootstrapper` -> `TODO` (Input -> Core State -> Gameplay -> UI)
- **SO Event Channels:** `GameEvent` / `GameEvent<T>` *(list agreed channels at kickoff)*
- **Debug Utility:** Dedicated debug/logging class in `Core/` (`TODO`)
- **Audio Architecture:** `TODO` (decide later)
- **Input Action Maps:** `Assets/InputSystem_Actions.inputactions` (shared — coordinate edits)
