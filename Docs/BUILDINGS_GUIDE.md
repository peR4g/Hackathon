# Buildings Guide — Краткий гид по постройкам и стенам

> **Статус:** Stage 1–3, ворота, экономика и HUD реализованы и проверены (компиляция 0/0, 1008/1008 EditMode-тестов зелёные; в сцене 224 wall-сегмента на 3D FBX-моделях, 8 ворот на кольцах, автоспавн ратуши). Play-смоук 2026-12-13: категории палитры, «Назад», `1/2/3`, `B` и снос проверены. Контракты (`IDamageable`, `IGate`, `IWalkabilityGrid`) — `Docs/CONTRACTS_GUIDE.md`, сетка — `Docs/GRID_GUIDE.md`, экономика — `Docs/ECONOMY_GUIDE.md`, HUD — `Docs/UI_GUIDE.md`. Решения — `Docs/local/decisions.md` (D-017…D-026).

Краткая памятка для команды и агентов о том, как устроены постройки (`Hackathon.Buildings`) и как с ними работать из других модулей.

## 1. За что отвечает модуль (и за что нет)
- **Отвечает за:** данные зданий (`BuildingConfigBase` и роли), runtime-состояние (`BuildingBase`), автоспавн ратуши 3×3, размещение/снос/разрушение 1×1 зданий, занятие клеток `GridSystem`, adjacency-бонусы, события постановки/удаления/изменения бонуса и префабные view; плюс стены (`Hackathon.Walls`): сегменты `InnerWall`/`OuterWall`, breach/release клетки и restore, а также ворота `WallGate : WallSegment, IGate` на серединах сторон колец по `WallGateSides`, доступные через `WallSystem.Gates`.
- **Не отвечает за:** экономику (хранение ресурсов, тик производства — только `IResourceCostHandler`-контракт и готовый `EffectiveOutput`), найм юнитов из `RecruitBuilding` (его делает `Hackathon.Combat` через свой `UnitCatalog`), стрельбу башен (`AttackBuilding` хранит только данные), победу/поражение при гибели ратуши (только событие `TownHallDestroyed`), UI/HUD, wall pushing и стоимость ремонта стен.

## 2. Файлы и слои
```text
Assets/_Project/Scripts/Runtime/Core/Contracts/
├── IDamageable.cs              # float CurrentHp/MaxHp/IsAlive, bool TakeDamage(float)
├── IGate.cs                    # контракт ворот поверх IDamageable
├── IWalkabilityGrid.cs         # границы, размер клетки, проходимость и преобразование координат
├── DamageAmount.cs             # DamageAmount.IsValid(amount) — правило валидного урона
├── ResourceType.cs             # Food, Wood, Iron, People, Trophies
├── ResourceAmount.cs           # [Serializable] type + amount
└── IResourceCostHandler.cs     # CanAfford/TrySpend

Assets/_Project/Scripts/Runtime/Buildings/
├── BuildingConfigBase.cs       # SO-данные, сериализуемый Footprint, TryValidate, CreateBuilding
├── BasicBuildingConfig.cs      # [CreateAssetMenu] простейший конкретный конфиг (тесты)
├── IAdjacencyBooster.cs        # роль «бустер»: SourceConfig, Radius, BonusPercent, TargetConfigs, CanBoost
├── BoosterBuildingConfig.cs    # [CreateAssetMenu] бустер; не sealed — от него наследуется ратуша
├── BoosterBuilding.cs          # IAdjacencyBooster, данные только делегирует конфигу
├── TownHallBuildingConfig.cs   # [CreateAssetMenu] : BoosterBuildingConfig
├── TownHallBuilding.cs         # : BoosterBuilding, CanDemolish == false
├── ResourceBuildingConfig.cs   # [CreateAssetMenu] производимый ресурс, выход за цикл
├── ResourceBuilding.cs         # EffectiveOutput = BaseOutputPerCycle × AdjacencyBonusMultiplier
├── RecruitBuildingConfig.cs    # [CreateAssetMenu] id юнитов, размер очереди
├── RecruitBuilding.cs          # только читает UnlockedUnitIds/MaxQueueSize
├── AttackBuildingConfig.cs     # [CreateAssetMenu] damage/range/minRange/interval/aoeRadius, производный IsAoe
├── AttackBuilding.cs           # данных достаточно, логики стрельбы нет
├── BuildingBase.cs             # IDamageable, OccupiedCells, AdjacencyBonusMultiplier, Destroyed
├── BasicBuilding.cs            # простейшее конкретное здание (тесты)
├── BuildingSystem.cs           # pure C# сервис: ратуша, place/demolish/destroy, adjacency, события
├── FreeResourceCostHandler.cs  # временный бесплатный handler до Economy
├── BuildingRemovalReason.cs
├── BuildingRemovedInfo.cs
├── BuildingEvent.cs            # SO-канал Action<BuildingBase>
├── BuildingRemovedEvent.cs     # SO-канал Action<BuildingRemovedInfo>
├── BuildingViewManager.cs      # thin MonoBehaviour: prefab views
└── BuildingPlacementView.cs    # thin MonoBehaviour: ввод build mode
```

## 3. Конфиг, footprint, фабрика и роли
- `BuildingConfigBase` — `ScriptableObject` с `_id`, `_displayName`, `_prefab`, `_maxHp`, `_footprint`, `_buildCost`, `_demolishCost`.
- `Footprint` — сериализуемое поле конфига (по умолчанию `1×1`); размеры должны быть положительными и нечётными (origin — центр footprint). `TryValidate` также проверяет непустой `_id`, `MaxHp > 0`, non-null prefab и стоимости. `TryValidateCosts` для `_buildCost` и `_demolishCost` отклоняет неположительные количества и повторяющиеся типы ресурсов; `null` допустим. Если массив стоимости равен `null`, свойства `BuildCost` и `DemolishCost` возвращают пустой список. Для `float`-полей ролей служат `IsPositiveFinite`/`IsNonNegativeFinite`: голая проверка `<= 0` пропускает `NaN`.
- Стоимости конфигов палитры:

| Конфиг | `_buildCost` | `_demolishCost` |
| :--- | :--- | :--- |
| `FarmConfig` | `Wood`: 10 | пусто |
| `HouseConfig` | `Wood`: 15, `Food`: 5 | пусто |
| `MillConfig` | `Wood`: 20, `Iron`: 5 | пусто |
| `ChurchConfig` | `Wood`: 25, `Iron`: 10 | пусто |
| `MineConfig` | `Wood`: 20, `Food`: 10 | пусто |
| `LumberCampConfig` | `Wood`: 10, `Food`: 10 | пусто |
| `SawmillConfig` | `Wood`: 25, `Iron`: 5 | пусто |
| `SmithyConfig` | `Wood`: 20, `Iron`: 10 | пусто |
| `BarracksConfig` | `Wood`: 30, `Iron`: 15 | пусто |
| `RangedBarracksConfig` | `Wood`: 35, `Iron`: 20 | пусто |
| `StableConfig` | `Wood`: 40, `Iron`: 25, `Food`: 10 | пусто |
| `WatchtowerConfig` | `Wood`: 20, `Iron`: 20, `Trophies`: 5 | пусто |
| `TrebuchetConfig` | `Wood`: 30, `Iron`: 30, `Trophies`: 15 | пусто |
| `BarricadeConfig` | `Wood`: 10, `Trophies`: 2 | пусто |
| `TownHallConfig` | пусто | пусто |
- Трофеи для Defense-зданий начисляет `TrophySystem` (`Runtime/Combat/`): +1 за каждого убитого врага; союзники трофеев не дают, а убийца не важен (меч, башня или AoE).
- `CreateBuilding(Vector2Int originCell)` — единственная фабрика: каждый конфиг создаёт свой подкласс здания.
- `TryPlace` разрешает только `Footprint == 1×1`; единственное многоклеточное здание (ратуша 3×3) создаётся автоспавном на инициализации, а не игроком.

| Роль | Конфиг → здание | Данные и валидация | Что умеет здание |
| :--- | :--- | :--- | :--- |
| Booster | `BoosterBuildingConfig` → `BoosterBuilding` | `_radius >= 1`; `_bonusPercent` конечное `> 0`; `_targetConfigs` непустой, без `null`, дублей и ссылки на себя | реализует `IAdjacencyBooster`, всё делегирует конфигу |
| TownHall | `TownHallBuildingConfig` → `TownHallBuilding` | наследует валидацию бустера; футпринт сверяется с сеткой (см. §9) | `CanDemolish == false`, остальное — как у бустера |
| Resource | `ResourceBuildingConfig` → `ResourceBuilding` | `_baseOutputPerCycle > 0` | `EffectiveOutput = BaseOutputPerCycle × AdjacencyBonusMultiplier` (без тика) |
| Recruit | `RecruitBuildingConfig` → `RecruitBuilding` | `_unlockedUnitIds` непустой, без пустых строк и дублей; `_maxQueueSize > 0` | читает `UnlockedUnitIds`/`MaxQueueSize`; найм делает Combat (`RecruitFlow` в `Runtime/Combat/`) — см. ниже |
| Attack | `AttackBuildingConfig` → `AttackBuilding` | `_damage`/`_range`/`_attackInterval` конечные `> 0`; `_minRange` конечный `>= 0` и строго `< _range`; `_aoeRadius` конечное `>= 0` | только данные; `IsAoe => AoeRadius > 0` |

- `CanBoost(target)` сравнивает **ассет** (ссылку на конфиг), а не класс: бустер с целью `FarmConfig` не действует на другой `ResourceBuildingConfig`.
- Стрельбу Attack-зданий ведёт `TowerDefenseSystem` (Combat): раз в `AttackInterval` оно бьёт ближайшего врага в кольце `MinRange <= d <= Range`, при `IsAoe` — ещё и врагов в `AoeRadius` вокруг основной цели. Враг внутри `MinRange` (мёртвая зона) пропускается, даже если он ближе; граница включительна; `MinRange = 0` — прежнее поведение. AoE-сплэш по мёртвой зоне не фильтруется. Требушет бросает шар `Assets/_Project/Prefabs/Combat/TrebuchetProjectile.prefab` по дуге вверх; сторожевая башня стреляет тем же снарядом, что и лучник (`_projectilePrefab`, по умолчанию кубик-трассер). Урон при этом наносится мгновенно.
- Радиусы `Range`/`MinRange`/`AoeRadius` заданы в **клетках** и умножаются на `Grid.CellSize` и в таргетинге, и в кольце подсветки; `Damage` — `float` за удар, `AttackInterval` — секунды. Кольцо (`RangeIndicatorView` на `RangeIndicator.prefab`, зелёный аннулус на `y = 0.03`) показывается при наведении на поставленную башню и в режиме постройки (preview приоритетнее), скрывается над UI, в сносе и вне `Playing`; меш пересобирается только при смене пары радиусов. Материал/префаб собирает `Hackathon/Combat/Build Range Indicator Prefab`.
- Id юнитов в `RecruitBuildingConfig` — свободные строки: `Hackathon.Buildings` не зависит от `Hackathon.Combat`. Связь «id → конфиг юнита» держит каталог `UnitCatalog` боёвки (`Runtime/Combat/Configs/UnitCatalog.cs`, ассет `Configs/Combat/UnitCatalog.asset`): клик по казарме открывает панель найма; отряд выходит из казармы в соседнюю свободную клетку и идёт к выбранной точке армии, без очереди и стоимости; отряд всегда полного состава — воинов 5, лучников 4, число не выбирается (`_maxQueueSize` сейчас ни на что не влияет). В каталоге две записи: `melee` → `AllyConfig` и `archer` → `ArcherConfig` (лучник: его точка армии ставится только на клетку стены). Id казармы, которого нет в каталоге, боёвка пишет в лог как предупреждение.

## 4. `BuildingSystem`: как пользоваться
`BuildingSystem` — pure C#, создаётся и тикается из `GridBootstrapper` (в будущем — `GameBootstrapper`), очищается через `Dispose()`.
- **Конструктор:**
  ```csharp
  BuildingSystem(GridSystem grid, IResourceCostHandler costHandler,
      BuildingEvent buildingPlacedEvent = null, BuildingRemovedEvent buildingRemovedEvent = null,
      TownHallBuildingConfig townHallConfig = null, GameEvent townHallDestroyedEvent = null,
      BuildingEvent buildingBonusChangedEvent = null)
  ```
  Последние три параметра — Stage 3; `townHallConfig == null` означает «без ратуши» (тесты), сцена требует конфиг (см. §9).
- **Обработчик стоимости:** в production используется `EconomySystem`, в EditMode-тестах — `FreeResourceCostHandler` (всё бесплатно). `BuildingSystem` получает обработчик в конструкторе и при постановке и сносе делает `CanAfford` → `TrySpend`.
- **Постановка:** `TryPlace(BuildingConfigBase config, Vector2Int cell, out BuildingBase building)`.
  - Проверяет `config.TryValidate`, `Footprint == 1×1`, `GridSystem.CanBuildAt(cell)`, `IResourceCostHandler.CanAfford(BuildCost)`.
  - Занимает клетку через `TryOccupy(cell, CellOccupantType.Building)` и списывает cost через `TrySpend`; если `TrySpend` вернул `false`, occupancy откатывается и пишется одна ошибка.
  - При успехе пересчитывает adjacency и поднимает C# `BuildingPlaced` и SO `BuildingPlaced.asset`.
- **Стартовые постройки сцены:** `TryPlacePreplaced(config, cell, out building)` — тот же `TryPlaceInternal`, но с `chargeCost: false`: валидация, occupancy, регистрация, adjacency и события совпадают, а `CanAfford`/`TrySpend` не вызываются. `GridBootstrapper._startingBuildings` (`StartingBuilding[]`: конфиг + клетка) ставит их в `Awake` до `BindBuildings`/создания населения; отказ логируется `GameLog.Error`.
- **Снос:** `TryDemolish(cell)` — проверяет `CanDemolish`, `CanAfford(DemolishCost)`, освобождает клетку, списывает cost (с rollback при сбое), удаляет здание и поднимает `BuildingRemoved` (`Demolished`). `EconomySystem` на этот же `BuildingRemoved` возвращает половину `BuildCost` (вниз, до целого); разрушение врагами (`Destroyed`) стоимости не возвращает.
- **Чтение:** `TryGetBuilding(cell, out building)` (любая клетка здания) и `Buildings` (`IReadOnlyList<BuildingBase>`) — каждое здание ровно один раз, в порядке постановки.
- **Разрушение:** `BuildingBase.TakeDamage(float)` (из `IDamageable`) уменьшает HP; на нуле поднимается `Destroyed`, `BuildingSystem` освобождает клетки (кроме `CellOccupantType.TownHall`) и поднимает `BuildingRemoved` (`Destroyed`). Правила контракта (дробный урон, отказ для `NaN`/`<= 0`) — `Docs/CONTRACTS_GUIDE.md`; роли не добавляют своих реализаций `IDamageable`.
- **События:** C# `BuildingPlaced`/`BuildingRemoved`/`BuildingBonusChanged` — для `BuildingViewManager` и других доменных слушателей; SO-каналы `BuildingPlaced.asset`/`BuildingRemoved.asset`/`BuildingBonusChanged.asset`/`TownHallDestroyed.asset` — для Economy/UI и остальных внешних слушателей. Подписки симметричны через `Dispose`/`OnDestroy`.
- **Логирование:** успешные `TryPlace`/`TryDemolish`/destroy, изменение adjacency-множителя, breach/restore стен, переключение build mode и старт `GridBootstrapper` пишутся через `GameLog.Info(LogCategory.Gameplay, ...)` (фильтр — `DebugLogConfig.asset`, по умолчанию все категории включены). Ожидаемые игровые отказы в `BuildingSystem` возвращают `false` без Error-логов; `BuildingPlacementView` дополнительно пишет Info о причине отказа. Невалидный конфиг, multi-cell `TryPlace` и сломанный контракт `TrySpend` логируются как `GameLog.Error(LogCategory.Gameplay, ...)`.
- `Dispose()` идемпотентен, снимает подписки/освобождает здания и не мутирует `GridSystem` (грид очищается своим `Dispose` в bootstrapper).

## 5. View и управление в тестовой сцене
- `BuildingViewManager` (`BuildingsRoot`) при `Initialize` сначала создаёт view для уже существующих `BuildingSystem.Buildings` (включая автоспавненную ратушу), затем подписывается на C# события; `Instantiate` префаба идёт в `GridSystem.CellToWorldCenter(building.OriginCell)`, prefab pivot — центр footprint. Удаление здания уничтожает view.
- `BuildingPlacementView` (`BuildingsRoot`) получает в `GridBootstrapper.Awake()` вызов `Initialize(_grid, _selection, _buildingSystem, _buildingPalette)` и тикается из `GridBootstrapper.Update()` **после** `GridSelectionView.Tick()`.
- Публичное API режима: свойства `SelectedIndex`, `ActiveCategory` и `IsDemolishMode`, событие `ModeChanged`, методы `Initialize(GridSystem grid, GridSelectionService selection, BuildingSystem buildingSystem, BuildingConfigBase[] palette)`, `Tick()`, `SelectPaletteIndex(int)`, `SelectCategoryEntry(int)`, `SetActiveCategory(BuildingCategory)`, `StepCategory(int)`, `StepPalette(int)`, `ToggleDemolishMode()`, `ExitMode()`, `DemolishAtTarget()` и `Dispose()`. Горячие клавиши палитры (`1`–`8`, `Tab`, `B`) обрабатывает `BuildPaletteHudView.Tick()`, а `BuildingPlacementView.Tick()` отвечает за `Esc`, `X` и мышь.
- Управление:

  | Ввод | Действие |
  | :--- | :--- |
  | `1`–`3` в меню HUD | Открыть категорию: «Экономика», «Военные» или «Оборона». |
  | `1`–`8` в списке зданий | Выбрать соответствующий слот активной категории; повторный выбор текущего слота выключает build mode. |
  | `B` | Включить/выключить режим сноса; кнопка «Снос [B]» видна и в меню, и в списке зданий. |
  | `Tab` / `Shift+Tab` | В меню — листать категории; в списке — листать здания активной категории с зацикливанием. |
  | `X` | Снести здание в `SelectedCell`, если там есть здание; иначе — в `HoveredCell`. |
  | ЛКМ | Поставить выбранное здание или, в режиме сноса, снести здание в наведённой клетке. |
  | `Esc` | Выйти из режима. |
  | Короткий клик ПКМ | Выйти из режима, если перемещение указателя не превышает `ClearClickMaxPixels = 5f`. |

- Защита UI-pointer: `Tick()` проверяет `overUi` до обработки жестов мыши. Если указатель над UI, мышиная обработка завершается до постановки или сноса; клики по кнопкам HUD не проходят на сетку. Клавиатурные команды обрабатываются до этой проверки.
- Палитра должна состоять только из 1×1 конфигов: `Initialize` view и `GridBootstrapper` отвергают элемент с другим футпринтом и пишут ошибку.
- Ввод читается из `Keyboard.current`/`Mouse.current`; общий `InputSystem_Actions.inputactions` не меняется.
- Сцена `TestScenes/Alexey.unity`: `BuildingsRoot` в `(0,0,0)` со scale `(1,1,1)`, компоненты `BuildingViewManager` + `BuildingPlacementView`; `GridBootstrapper` хранит палитру из 6 конфигов, `_townHallConfig`, все SO-события и обе view; `BuildingSystem` создаётся в `Awake` после `GridSelectionService`.

## 6. Стены (Stage 2)
Стены — отдельный namespace/папка `Hackathon.Walls` внутри `Hackathon.Runtime.asmdef`:
- `WallLayer` — `Inner`/`Outer`; `WallConfig` (SO) хранит `_layer`, `_maxHp`, `_prefab` (прямой сегмент) и `_cornerPrefab` (угловой сегмент); `TryValidate` проверяет оба префаба через `TryValidatePrefab` (каждый обязан содержать `MeshFilter`/`MeshRenderer`).
- `WallPiecePlacement` и `WallRingGeometry.Resolve` — pure C# резолвер ориентации для клеток `InnerWallRect`/`OuterWallRect`: определяет прямые и угловые сегменты и дискретный поворот наружу (`0°`/`90°`/`180°`/`270°`).
- `WallSegment` — pure C# `IDamageable`: `Cell`, `Layer`, `Config`, `CurrentHp`, `IsAlive`, `IsBreached`, событие `Breached` (один раз на переход alive → 0). `Dispose` чистит подписки.
- `WallSystem` — pure C# `IDisposable`, конструктор `WallSystem(GridSystem, WallConfig inner, WallConfig outer)`:
  - автоматически создаёт сегменты для всех клеток `InnerWallRect`/`OuterWallRect` с occupant `InnerWall`/`OuterWall` (224 сегмента на текущей карте `111×111`: 104 + 120);
  - на breach вызывает `GridSystem.TryRelease(cell)` и поднимает `WallBreached`;
  - `TryRestoreOrBuildWall(layer, cell)` принимает только клетки строго своего ring (`InnerWallRect` минус `InnerZoneRect`, `OuterWallRect` минус `UnitCorridorRect`), занимает клетку через `TryOccupy`, восстанавливает HP до `MaxHp` и поднимает `WallRestored`; живой сегмент повторно не «строится»;
  - `Segments`/`TryGetWall` — чтение; `Dispose` идемпотентен и не мутирует грид.
- `WallViewManager` — thin `MonoBehaviour`: `Initialize(GridSystem, WallSystem)`, на каждый сегмент выбирает прямой `_prefab` или угловой `_cornerPrefab` и поворот через `WallRingGeometry.Resolve`, создаёт один pooled instance в `CellToWorldCenter(cell)` со scale `_grid.CellSize` и initial sync из `Segments`; на `WallBreached` скрывает view через `SetActive(false)`, на `WallRestored` показывает через `SetActive(true)`. `Dispose`/`OnDestroy` уничтожают view.
- **Ворота:**
  - `WallGateSides` — `[Flags]`: `None`, `North`, `East`, `South`, `West`, `All`.
  - `WallRingGeometry.IsGateCell(ringRect, cell, sides)` выбирает середину каждой включённой стороны. При `All` на карте 111×111 получается 8 ворот: 4 внутренних и 4 внешних.
  - `WallConfig` хранит `_gatePrefab`, `_gateMaxHp = 200` и `_gateSides = WallGateSides.All`; свойства — `GatePrefab`, `GateMaxHp` и `GateSides`. `TryValidate` проверяет `_gatePrefab` на наличие `MeshFilter` и `MeshRenderer`.
  - `WallGate : WallSegment, IGate`; `IsGate => true`, `Cells` — прямоугольник 1×1, `Center` берётся из `grid.CellToWorldCenter`, HP — из `config.GateMaxHp`.
  - `WallSystem.Gates` — `IReadOnlyList<IGate>`. При бреши клетка освобождается и `WallBreached` поднимается один раз. Восстановление возвращает HP и поднимает `WallRestored`; на клетке ворот без сегмента `TryRestoreOrBuildWall` создаёт ворота один раз. `Dispose` очищает список ворот.
  - `WallViewManager` выбирает для ворот `GatePrefab`. Имя view-экземпляра формируется по шаблону `{segment.Layer}_Gate_{segment.Cell.x}_{segment.Cell.y}`; при бреши view скрывается, при восстановлении показывается.
- Сцена `Alexey.unity`: `WallsRoot` (origin, scale `1,1,1`) с `WallViewManager`; `GridBootstrapper` хранит `_innerWallConfig`, `_outerWallConfig`, `_wallViewManager`, создаёт `WallSystem` после `BuildingSystem` и диспозит в порядке `WallViewManager` → `WallSystem` до грида.
- Границы Stage 2: нет repair cost, wall pushing/`TryMoveWall` и `IAttacker`. Юнитов на стенах держит боёвка: лучника можно поставить на клетку стены (`Runtime/Combat/CombatDeployment.IsWallCell` — `Obstacle` периметра и оба кольца `WallSystem`, кроме ворот); клетку он не занимает и стену не ломает — после пролома лучник остаётся стоять на месте и становится уязвим для мечников.

## 7. Ассеты
| Ассет | Тип | Роль |
| :--- | :--- | :--- |
| `ScriptableObjects/Events/BuildingPlaced.asset` | `BuildingEvent` | SO-канал постановки |
| `ScriptableObjects/Events/BuildingRemoved.asset` | `BuildingRemovedEvent` | SO-канал удаления |
| `ScriptableObjects/Events/BuildingBonusChanged.asset` | `BuildingEvent` | SO-канал изменения adjacency-множителя |
| `ScriptableObjects/Events/TownHallDestroyed.asset` | `GameEvent` | SO-канал гибели ратуши |
| `ScriptableObjects/Configs/Buildings/TownHallConfig.asset` | `TownHallBuildingConfig` | «Ратуша»: футпринт 3×3, `_maxHp` 1000, radius 1, +25 % → `HouseConfig`; автоспавн, категория Economy |
| `ScriptableObjects/Configs/Buildings/FarmConfig.asset` | `ResourceBuildingConfig` | «Ферма»: `Food`, выход 8; Economy, клавиша `1` |
| `ScriptableObjects/Configs/Buildings/HouseConfig.asset` | `ResourceBuildingConfig` | «Дом»: `People`, выход 5; Economy, клавиша `2` |
| `ScriptableObjects/Configs/Buildings/MillConfig.asset` | `BoosterBuildingConfig` | «Мельница»: radius 1, +25 % → `FarmConfig`; Economy, клавиша `3` |
| `ScriptableObjects/Configs/Buildings/ChurchConfig.asset` | `BoosterBuildingConfig` | «Церковь»: radius 1, +20 % → `HouseConfig`; Economy, клавиша `4` |
| `ScriptableObjects/Configs/Buildings/MineConfig.asset` | `ResourceBuildingConfig` | «Шахта»: `Iron`; Economy, клавиша `5` |
| `ScriptableObjects/Configs/Buildings/LumberCampConfig.asset` | `ResourceBuildingConfig` | «Лесопилка»: `Wood`; Economy, клавиша `6` |
| `ScriptableObjects/Configs/Buildings/SawmillConfig.asset` | `BoosterBuildingConfig` | «Пилорама»: буст лесопилки; Economy, клавиша `7` |
| `ScriptableObjects/Configs/Buildings/SmithyConfig.asset` | `BoosterBuildingConfig` | «Кузница»: буст шахты; Economy, клавиша `8` |
| `ScriptableObjects/Configs/Buildings/BarracksConfig.asset` | `RecruitBuildingConfig` | «Казарма»: id `melee`, очередь 5; Military, клавиша `1` |
| `ScriptableObjects/Configs/Buildings/RangedBarracksConfig.asset` | `RecruitBuildingConfig` | «Казарма лучников»: id `archer`, очередь 5; Military, клавиша `2` |
| `ScriptableObjects/Configs/Buildings/StableConfig.asset` | `RecruitBuildingConfig` | «Конюшня»: id `knight`, очередь 5; Military, клавиша `3` |
| `ScriptableObjects/Configs/Buildings/WatchtowerConfig.asset` | `AttackBuildingConfig` | «Сторожевая башня»: урон 8, радиус 6, мёртвая зона 1, интервал 1.0, AoE 0; Defense, клавиша `1` |
| `ScriptableObjects/Configs/Buildings/TrebuchetConfig.asset` | `AttackBuildingConfig` | «Требушет»: урон 25, радиус 10, мёртвая зона 3, интервал 3, AoE 1.5; Defense, клавиша `2` |
| `ScriptableObjects/Configs/Buildings/BarricadeConfig.asset` | `BarrierBuildingConfig` | «Баррикада»: `_maxHp` 300, блокирует клетку; Defense, клавиша `3` |
| `Art/Materials/Building_<Name>_Placeholder.mat` (7 шт.) | URP Lit | цвет по роли: ратуша белая, resource зелёный, booster жёлтый, recruit синий, attack красный |
| `Prefabs/Buildings/<Name>_Placeholder.prefab` (7 шт.) | prefab | 1×1 cube без коллайдеров; ратуша — 3×3, pivot в центре футпринта |
| `ScriptableObjects/Configs/Walls/InnerWallConfig.asset` | `WallConfig` | inner ring (`InnerWall` + `InnerCorner`); `_gatePrefab` = `InnerGate.prefab`; `_gateMaxHp = 200`; `_gateSides = WallGateSides.All` |
| `ScriptableObjects/Configs/Walls/OuterWallConfig.asset` | `WallConfig` | outer ring (`OuterWall` + `OuterCorner`); `_gatePrefab` = `OuterGate.prefab`; `_gateMaxHp = 200`; `_gateSides = WallGateSides.All` |
| `Art/Models/walls/` (`Wall`, `Tower`, `Gates`, `OuterWall`, `OuterCorner`, `OuterGates`) | FBX | 3D-модели стен со встроенными URP Lit материалами (дополнительные `.mat` не создавались) |
| `Prefabs/Walls/InnerWall.prefab`, `InnerCorner.prefab`, `OuterWall.prefab`, `OuterCorner.prefab`, `InnerGate.prefab`, `OuterGate.prefab` | prefab | откалиброванные 3D-префабы прямых, углов и ворот |

- Старые плейсхолдеры стен (`InnerWall_Placeholder.prefab`, `OuterWall_Placeholder.prefab`, `Wall_Inner_Placeholder.mat`, `Wall_Outer_Placeholder.mat`) удалены после перепроводки конфигов и проверки GUID (никем не использовались).
- `_id` каждого конфига — имя ассета без `Config` в lower camel case (`townHall`, `farm`, `watchtower`).
- Ассеты Stage 1 `BasicBuildingConfig.asset`, `BasicBuilding_Placeholder.prefab` и `Building_Basic_Placeholder.mat` удалены после перепроводки палитры. Классы `BasicBuildingConfig`/`BasicBuilding` остались как простейшая конкретная пара для тестов и ассетов не имеют.
- Все числа 7 конфигов — плейсхолдеры: они лежат только в ассетах, в коде не захардкожены и заменяются значениями ДизДока правкой данных.
- Все ассеты создаются только через Unity Editor / Unity MCP; YAML вручную не правится.

## 8. Тесты и границы Stage 1–3
| Набор EditMode-тестов | Количество |
| :--- | ---: |
| `BuildingSystemTests` | 90 |
| `BuildingAdjacencyTests` | 31 |
| `BuildingPlacementViewTests` | 17 |
| `WallSystemTests` | 30 |
| `WallRingGeometryTests` | 12 |
| `GateContractTests` | 4 |
| `DamageableContractTests` | 11 |
| `EconomySystemTests` | 56 |
| `ResourceHudViewTests` | 18 |
| `BuildPaletteHudViewTests` | 31 |

- Весь набор `Hackathon.Tests.EditMode` — 1010/1010 (базовая линия до Stage 3 — 218; после влития ветки Максима добавлены боевые наборы — армия, лучники, ворота, найм; Plan A/B — жители, категории и новые здания).
- **Отложено:** очередь найма — время и стоимость (сам найм делает `Hackathon.Combat`); победа/поражение по `TownHallDestroyed`; хостинг юнитов в `WallSystem` (лучников на стенах ставит Combat), wall pushing, repair cost.

## 9. Ратуша и adjacency (Stage 3)
- **Автоспавн.** Если `BuildingSystem` получил `townHallConfig`, он создаёт ровно одну ратушу в конструкторе: валидирует конфиг, требует `Footprint == размер Layout.TownHallRect` (источник истины — сетка) и проверяет, что все клетки всё ещё держат `CellOccupantType.TownHall`. Иначе конструктор бросает `ArgumentException` с `ParamName == "townHallConfig"` (невалидный конфиг, не тот футпринт, `null` от фабрики) или `InvalidOperationException` (грид не в стартовом состоянии). Клетки уже заняты сеткой, поэтому нет `TryOccupy`, cost, `BuildingPlaced` и adjacency-прохода.
- **Защита.** `TownHallBuilding.CanDemolish == false`: `TryDemolish` по любой клетке ратуши возвращает `false` без ошибки.
- **Гибель.** `TakeDamage` до нуля поднимает `BuildingRemoved` (`Destroyed`), клетки ратуши **сохраняют** occupant `TownHall` (зона остаётся закрытой и непроходимой), множители пересчитываются, и последним поднимается SO `TownHallDestroyed.asset`. Что с этим делает игра (поражение) — вне модуля.
- **Правило.** Бустер (`IAdjacencyBooster`) действует на здание, если его конфиг-ассет есть в `TargetConfigs` бустера и расстояние Чебышёва от любой клетки цели до любой клетки футпринта бустера `<= Radius` (1×1 бустер с `Radius = 1` покрывает 8 соседей; ратуша 3×3 с `Radius = 1` — кольцо из 16 клеток).
- **Формула.** `AdjacencyBonusMultiplier = 1 + Σ BonusPercent / 100` по **различным ассетам** бустеров в радиусе: две мельницы дают ферме +25 %, а не +50 %; ратуша (+25 %) и церковь (+20 %) дают дому `1.45`.
- **Когда пересчитывается.** Только при постановке, сносе и разрушении здания — никогда не покадрово; буферы переиспользуются, LINQ нет.
- **Порядок событий.** Множители финальны до доставки `BuildingPlaced`/`BuildingRemoved`:
  - `TryPlace`: занять/зарегистрировать → пересчитать → C# `BuildingPlaced` → SO → Info-лог → `BuildingBonusChanged` остальных;
  - `TryDemolish`: освободить/удалить → пересчитать → C# `BuildingRemoved` → SO → Info → `BuildingBonusChanged`;
  - разрушение: удалить → освободить клетки → пересчитать → C# `BuildingRemoved` → SO → Info → `BuildingBonusChanged` → SO `TownHallDestroyed` (только ратуша).
- **Кто получает `BuildingBonusChanged`** (C# + SO, с Info-логом): только здания с реально изменившимся множителем. Здание, поставленное только что, событие не получает — его множитель уже финален внутри `BuildingPlaced` (и попадает в лог `placed '…' at (x, y) (multiplier 1.25).`).
- **Проводка сцены.** `GridBootstrapper` до создания чего-либо проверяет, что `_townHallConfig`, `_townHallDestroyedEvent`, `_buildingBonusChangedEvent` назначены, конфиг валиден, его футпринт равен `GridConfig.TownHallSize`, а каждый элемент палитры — 1×1; при провале — `GameLog.Error` и `enabled = false`.
