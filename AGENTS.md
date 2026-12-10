# AGENTS.md

## 0. Session Start (Mandatory)
Check `git branch --show-current` and read:
1. `Docs/local/` — developer's local rules/notes (gitignored; ask who is working if unclear).
2. `ARCHITECTURE.md` — entry point, SO-driven architecture, scene rules, folder layout.
3. `Docs/ROADMAP.md` — milestones and ownership.

## 1. Confirm Before Doing
- `git merge`, `git rebase`, `git cherry-pick`, or opening a PR.
- Changes outside current branch's scope.
- Editing shared scenes (`SampleScene.unity`, `Main.unity`), `ARCHITECTURE.md`, `Packages/manifest.json`, `ProjectSettings/`, or `Runtime/Core/`.
- Deleting scripts/assets; adding binaries > 5 MB or external packs.

**Never:**
- Hand-edit Unity YAML (`.unity`, `.prefab`, `.asset`, `.mat`, `.anim`, `.controller`, `.meta`, `ProjectSettings/*.asset`) — use Unity Editor, Unity MCP, or Unity CLI/Editor scripts.
- Move/rename files inside `Assets/` via filesystem (breaks `.meta` GUIDs).
- `git push --force` or commit directly to `main`.
- Commit files > 10 MB, raw sources (`.psd`, `.blend`, `.mp4`), or Asset Store demos. External packs go only in `Assets/ThirdParty/`.

## 2. Git
- Show `git status` and get confirmation before every commit.
- Format: `<type>(<scope>): <summary>` (e.g. `feat(player): add dash cooldown`).

## 3. Stack
- Unity `6000.7.0f1` | URP 3D (`PC_RPAsset`) | PC (Windows) | Canvas (UGUI + TMP) | New Input System only (`activeInputHandler: 1`).
- Assemblies under `Assets/_Project/Scripts/`: `Runtime/` (`Hackathon.Runtime`), `Editor/` (`Hackathon.Editor`), `Tests/EditMode/` (`Hackathon.Tests.EditMode`).
- Never use `UnityEditor` in `Runtime/` (not even under `#if UNITY_EDITOR`) — put editor code in `Editor/`.

## 4. Code & Architecture
- **Keep it simple:** Hackathon pace, no heavy DI or unneeded abstractions.
- **Single entry point & explicit lifecycle:** One `Bootstrapper` constructs/initializes systems in explicit order, drives `Update`/`FixedUpdate`/`LateUpdate` directly, and cleans up via `Dispose`. No scattered `Awake`/`Start`/`Update` across `MonoBehaviour`s.
- **Minimal `MonoBehaviour`:** Put logic in plain C# classes (EditMode-testable); use `MonoBehaviour` only for thin engine/UI views and `Bootstrapper`.
- **ScriptableObject-Driven:** Use SO for data/configs (`ScriptableObjects/Configs/`) and Event Channels (`ScriptableObjects/Events/`) to decouple systems. No direct cross-module refs or static singletons; always unsubscribe cleanly.
- **Cleanliness:** `[SerializeField] private` over `public`; no dead code or per-frame `Debug.Log`.
