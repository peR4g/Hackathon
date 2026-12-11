# Buildings Guide — Краткий гид по постройкам и стенам

> **Статус:** Stage 1 и Stage 2 реализованы и проверены (компиляция 0/0, 212/212 EditMode-тестов зелёные, проводка в `Alexey.unity` и play-smoke пройдены; в сцене 224 wall-сегмента). План: `Docs/local/buildings-system-plan.md`. Общий контракт урона — `Docs/CONTRACTS_GUIDE.md`. Stage 3 (роли зданий/adjacency) ещё не реализован.

Краткая памятка для команды и агентов о том, как устроены постройки (`Hackathon.Buildings`) и как с ними работать из других модулей.

## 1. За что отвечает модуль (и за что нет)
- **Отвечает за:** данные зданий (`BuildingConfigBase`), runtime-состояние (`BuildingBase`), размещение/снос/разрушение 1×1 зданий, занятие клеток `GridSystem`, событие постановки/удаления и префабные view; плюс стены (`Hackathon.Walls`): сегменты `InnerWall`/`OuterWall`, breach/release клетки и restore.
- **Не отвечает за:** экономику и хранение ресурсов (только `IResourceCostHandler`-контракт), юнитов, TownHall/роли зданий и adjacency-бонусы (Stage 3), UI/HUD, wall pushing и стоимость ремонта стен.

## 2. Файлы и слои
```text
Assets/_Project/Scripts/Runtime/Core/Contracts/
├── IDamageable.cs              # float CurrentHp/MaxHp/IsAlive, bool TakeDamage(float)
├── DamageAmount.cs             # DamageAmount.IsValid(amount) — правило валидного урона
├── ResourceType.cs             # Food, Wood, Iron, People, Trophies
├── ResourceAmount.cs           # [Serializable] type + amount
└── IResourceCostHandler.cs     # CanAfford/TrySpend

Assets/_Project/Scripts/Runtime/Buildings/
├── BuildingConfigBase.cs       # SO-данные, Footprint, TryValidate, CreateBuilding
├── BasicBuildingConfig.cs      # [CreateAssetMenu] Stage 1-конфиг
├── BuildingBase.cs             # IDamageable, OccupiedCells, Destroyed
├── BasicBuilding.cs            # concrete Stage 1 building
├── BuildingSystem.cs           # pure C# сервис: place/demolish/destroy, словарь клеток
├── FreeResourceCostHandler.cs  # временный бесплатный handler до Economy
├── BuildingRemovalReason.cs
├── BuildingRemovedInfo.cs
├── BuildingEvent.cs            # SO-канал Action<BuildingBase>
├── BuildingRemovedEvent.cs     # SO-канал Action<BuildingRemovedInfo>
├── BuildingViewManager.cs      # thin MonoBehaviour: prefab views
└── BuildingPlacementView.cs    # thin MonoBehaviour: ввод build mode
```

## 3. Конфиг, footprint и фабрика
- `BuildingConfigBase` — `ScriptableObject` с `_id`, `_displayName`, `_prefab`, `_maxHp`, `_footprint`, `_buildCost`, `_demolishCost`.
- `Footprint` по умолчанию `1×1`; размеры должны быть положительными и нечётными (origin — центр footprint). `TryValidate` также проверяет непустой `_id`, `MaxHp > 0`, non-null prefab, положительные `ResourceAmount` и отсутствие дублей `ResourceType` в одном списке.
- `CreateBuilding(Vector2Int originCell)` — единственная фабрика: `BasicBuildingConfig` создаёт `BasicBuilding`, будущие роли — свои подклассы.
- **Stage 1:** `BuildingSystem.TryPlace` разрешает только `Footprint == 1×1`; multi-cell здания (будущий TownHall 3×3) создаются только на инициализации, а не игроком.

## 4. `BuildingSystem`: как пользоваться
`BuildingSystem` — pure C#, создаётся и тикается из `GridBootstrapper` (в будущем — `GameBootstrapper`), очищается через `Dispose()`.
- **Постановка:** `TryPlace(BuildingConfigBase config, Vector2Int cell, out BuildingBase building)`.
  - Проверяет `config.TryValidate`, `Footprint == 1×1`, `GridSystem.CanBuildAt(cell)`, `IResourceCostHandler.CanAfford(BuildCost)`.
  - Занимает клетку через `TryOccupy(cell, CellOccupantType.Building)` и списывает cost через `TrySpend`; если `TrySpend` вернул `false`, occupancy откатывается и пишется одна ошибка.
  - При успехе поднимает C# `BuildingPlaced` и SO `BuildingPlaced.asset`.
- **Снос:** `TryDemolish(cell)` — проверяет `CanDemolish`, `CanAfford(DemolishCost)`, освобождает клетку, списывает cost (с rollback при сбое), удаляет здание и поднимает `BuildingRemoved` (`Demolished`).
- **Чтение:** `TryGetBuilding(cell, out building)` и `Buildings` (`IReadOnlyCollection<BuildingBase>`); многоклеточные здания будут возвращаться по любой своей клетке.
- **Разрушение:** `BuildingBase.TakeDamage(float)` (из `IDamageable`) уменьшает HP; на нуле поднимается `Destroyed`, `BuildingSystem` освобождает клетки (кроме `CellOccupantType.TownHall`) и поднимает `BuildingRemoved` (`Destroyed`). Правила контракта (дробный урон, отказ для `NaN`/`<= 0`) — `Docs/CONTRACTS_GUIDE.md`.
- **События:** C# `BuildingPlaced`/`BuildingRemoved` — для `BuildingViewManager`; SO-каналы `BuildingPlaced.asset`/`BuildingRemoved.asset` — для Economy/UI и других внешних слушателей. Подписки симметричны через `Dispose`/`OnDestroy`.
- **Логирование:** успешные `TryPlace`/`TryDemolish`/destroy, breach/restore стен, переключение build mode и старт `GridBootstrapper` пишутся через `GameLog.Info(LogCategory.Gameplay, ...)` (фильтр — `DebugLogConfig.asset`, по умолчанию все категории включены). Ожидаемые игровые отказы в `BuildingSystem` возвращают `false` без Error-логов; `BuildingPlacementView` дополнительно пишет Info о причине отказа. Невалидный конфиг, multi-cell `TryPlace` и сломанный контракт `TrySpend` логируются как `GameLog.Error(LogCategory.Gameplay, ...)`.
- `Dispose()` идемпотентен, снимает подписки/освобождает здания и не мутирует `GridSystem` (грид очищается своим `Dispose` в bootstrapper).

## 5. View и управление в тестовой сцене
- `BuildingViewManager` (`BuildingsRoot`) при `Initialize` сначала создаёт view для уже существующих `BuildingSystem.Buildings`, затем подписывается на C# события; `Instantiate` префаба идёт в `GridSystem.CellToWorldCenter(building.OriginCell)`, prefab pivot — центр footprint. Удаление здания уничтожает view.
- `BuildingPlacementView` (`BuildingsRoot`) тикается из `GridBootstrapper.Update()` **после** `GridSelectionView.Tick()`:
  - `1` — toggle build mode для первого элемента палитры;
  - ЛКМ по клетке с `CanBuildAt` — `TryPlace`, build mode остаётся активным;
  - `X` — снести здание под `SelectedCell` (если есть) либо под `HoveredCell`;
  - `Esc` или короткий правый клик (≤ 5 px) — выйти из build mode (правый клик также снимает выбор в `GridSelectionView`).
- Ввод читается из `Keyboard.current`/`Mouse.current`; общий `InputSystem_Actions.inputactions` не меняется.
- Сцена `TestScenes/Alexey.unity`: `BuildingsRoot` в `(0,0,0)` со scale `(1,1,1)`, компоненты `BuildingViewManager` + `BuildingPlacementView`; `GridBootstrapper` хранит палитру, оба SO-события и обе view; `BuildingSystem` создаётся в `Awake` после `GridSelectionService`.

## 6. Стены (Stage 2)
Стены — отдельный namespace/папка `Hackathon.Walls` внутри `Hackathon.Runtime.asmdef`:
- `WallLayer` — `Inner`/`Outer`; `WallConfig` (SO) хранит `_layer`, `_maxHp`, `_prefab` (prefab обязан содержать `MeshFilter`/`MeshRenderer`); `TryValidate` проверяет всё это.
- `WallSegment` — pure C# `IDamageable`: `Cell`, `Layer`, `Config`, `CurrentHp`, `IsAlive`, `IsBreached`, событие `Breached` (один раз на переход alive → 0). `Dispose` чистит подписки.
- `WallSystem` — pure C# `IDisposable`, конструктор `WallSystem(GridSystem, WallConfig inner, WallConfig outer)`:
  - автоматически создаёт сегменты для всех клеток `InnerWallRect`/`OuterWallRect` с occupant `InnerWall`/`OuterWall` (224 сегмента на текущей карте `111×111`: 104 + 120);
  - на breach вызывает `GridSystem.TryRelease(cell)` и поднимает `WallBreached`;
  - `TryRestoreOrBuildWall(layer, cell)` принимает только клетки строго своего ring (`InnerWallRect` минус `InnerZoneRect`, `OuterWallRect` минус `UnitCorridorRect`), занимает клетку через `TryOccupy`, восстанавливает HP до `MaxHp` и поднимает `WallRestored`; живой сегмент повторно не «строится»;
  - `Segments`/`TryGetWall` — чтение; `Dispose` идемпотентен и не мутирует грид.
- `WallViewManager` — thin `MonoBehaviour`: `Initialize(GridSystem, WallSystem)`, один pooled prefab instance на сегмент в `CellToWorldCenter(cell)` со scale `_grid.CellSize`, initial sync из `Segments`; на `WallBreached` скрывает view, на `WallRestored` показывает. `Dispose`/`OnDestroy` уничтожают view.
- Сцена `Alexey.unity`: `WallsRoot` (origin, scale `1,1,1`) с `WallViewManager`; `GridBootstrapper` хранит `_innerWallConfig`, `_outerWallConfig`, `_wallViewManager`, создаёт `WallSystem` после `BuildingSystem` и диспозит в порядке `WallViewManager` → `WallSystem` до грида.
- Границы Stage 2: нет repair cost, wall pushing/`TryMoveWall`, юнитов на стенах и `IAttacker`.

## 7. Ассеты
| Ассет | Тип | Роль |
| :--- | :--- | :--- |
| `ScriptableObjects/Events/BuildingPlaced.asset` | `BuildingEvent` | SO-канал постановки |
| `ScriptableObjects/Events/BuildingRemoved.asset` | `BuildingRemovedEvent` | SO-канал удаления |
| `ScriptableObjects/Configs/Buildings/BasicBuildingConfig.asset` | `BasicBuildingConfig` | Stage 1 baseline |
| `Art/Materials/Building_Basic_Placeholder.mat` | URP Lit | плейсхолдер |
| `Prefabs/Buildings/BasicBuilding_Placeholder.prefab` | prefab | 1×1 cube-визуал |
| `ScriptableObjects/Configs/Walls/InnerWallConfig.asset` | `WallConfig` | inner ring |
| `ScriptableObjects/Configs/Walls/OuterWallConfig.asset` | `WallConfig` | outer ring |
| `Art/Materials/Wall_Inner_Placeholder.mat`, `Wall_Outer_Placeholder.mat` | URP Lit | плейсхолдеры стен |
| `Prefabs/Walls/InnerWall_Placeholder.prefab`, `OuterWall_Placeholder.prefab` | prefab | визуал стены |

## 8. Тесты и границы Stage 1–2
- `Assets/_Project/Scripts/Tests/EditMode/BuildingSystemTests.cs` — контрактные тесты: валидация конфига, фабрика/footprint, все запрещённые клетки, занятость, cost rollback (place/demolish), повреждение/разрушение, SO-события, post-dispose.
- `Assets/_Project/Scripts/Tests/EditMode/WallSystemTests.cs` — валидация `WallConfig`, точные counts 16+32, breach/release + `WallBreached`, ring-валидация restore, восстановление HP/клетки + `WallRestored`, dispose/post-dispose.
- Общие правила `IDamageable` для `BuildingBase` и `WallSegment` (невалидный урон, дробный урон, смерть) проверяются один раз на все реализации в `Assets/_Project/Scripts/Tests/EditMode/DamageableContractTests.cs` — см. `Docs/CONTRACTS_GUIDE.md`.
- **Отложено:** Stage 3 — `TownHall` 3×3, `Resource`/`Booster`/`Recruit`/`Attack` роли, `IAdjacencyBooster` и reactive adjacency; экономика, юниты на стенах, wall pushing, repair cost, `ICombatTarget` (удары врагов по зданиям и стенам).
