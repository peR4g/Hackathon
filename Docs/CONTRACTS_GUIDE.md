# Contracts Guide — Краткий гид по общим контрактам

> **Статус:** Реализовано и проверено (компиляция 0/0, 793/793 EditMode-тестов зелёные после влития ветки Максима; `IDamageable` переведён на `float` и реализован зданиями, стенами, `CombatUnit`, `PointTarget` и воротами `Gate`; `IWalkabilityGrid` реализован `GridSystem`; `IGate` реализован `WallGate` и `Combat/Gate`). Решения: `Docs/local/decisions.md` (D-019, D-020, D-023..D-026). Постройки и стены — `Docs/BUILDINGS_GUIDE.md`, сетка — `Docs/GRID_GUIDE.md`, камера — `Docs/CAMERA_GUIDE.md`, экономика — `Docs/ECONOMY_GUIDE.md`, HUD — `Docs/UI_GUIDE.md`.

Краткая памятка для команды и агентов о том, как устроены общие контракты (`Hackathon.Core`, папка `Core/Contracts/`) и как подключать к ним новые классы.

## 1. За что отвечают контракты (и за что нет)
- **Отвечают за:** общий язык между модулями. Сейчас четыре: `IDamageable` — «по чему можно бить», `IWalkabilityGrid` — «где можно ходить и как перевести `World ↔ Cell`», `IResourceCostHandler` — «кто списывает ресурсы» (раздел ниже), и `IGate` — «проход в стене».
- **Не отвечают за:** симуляцию. Контракт — это тонкая «способность», а не сущность: у `IDamageable` нет позиции, команды, ИИ, стоимости и событий. Движением, выбором цели, освобождением клеток и удалением объектов владеют хозяева — `CombatSystem`, `BuildingSystem`, `WallSystem`.

## 2. Файлы и слои
```text
Assets/_Project/Scripts/Runtime/Core/Contracts/
├── IDamageable.cs              # float CurrentHp/MaxHp, IsAlive, bool TakeDamage(float)
├── DamageAmount.cs             # DamageAmount.IsValid(amount) — единственное правило валидного урона
├── IWalkabilityGrid.cs         # Width/Height/CellSize, IsInBounds, IsWalkable, WorldToCell, CellToWorldCenter
├── IGate.cs                    # Cells, Center, IsBreached, DistanceTo
├── ResourceType.cs             # Food, Wood, Iron, People, Trophies
├── ResourceAmount.cs           # [Serializable] type + amount
└── IResourceCostHandler.cs     # CanAfford/TrySpend

Assets/_Project/Scripts/Tests/EditMode/
├── DamageableContract.cs            # общий набор проверок контракта (хелпер)
├── DamageableContractTests.cs       # по одному тесту на каждую реализацию + NaN/Infinity в конструкторах
├── WalkabilityGridContractTests.cs  # границы, World<->Cell, правило проходимости и центрированный origin
├── GateContract.cs                  # общий набор проверок контракта IGate
└── GateContractTests.cs             # контракт на WallGate + защита конструктора
```
Контракты лежат в той же сборке `Hackathon.Runtime`, отдельная папка нужна, чтобы модули (`Buildings`, `Walls`, `Combat`) не ссылались друг на друга напрямую — только на `Hackathon.Core`.

## 3. `IDamageable`: правила контракта
```csharp
public interface IDamageable
{
    float CurrentHp { get; }
    float MaxHp { get; }
    bool IsAlive { get; }
    bool TakeDamage(float amount);
}
```
1. **HP — всегда `float`.** Новый объект стартует с `CurrentHp == MaxHp`, `MaxHp > 0`, `IsAlive` значит `CurrentHp > 0`. `_maxHp` в конфигах зданий и стен остаётся `int` — это просто удобство для дизайнера, контракт всё равно отдаёт `float`.
2. **`TakeDamage` возвращает `true`, только если урон применён.** Возвращает `false` и ничего не меняет, если сумма невалидна или цель уже мертва. Никогда не бросает исключений.
3. **Валидный урон** — `DamageAmount.IsValid(amount)`: больше нуля и конечный. Ноль, отрицательное, `NaN` и `±Infinity` отклоняются.
4. **HP не уходит ниже нуля:** на нуле цель мертва, повторные удары по ней возвращают `false`.
5. **Почему не `amount <= 0f` в лоб:** для `NaN` это сравнение даёт `false`, `NaN` проходит проверку и делает HP равным `NaN` — юнит перестаёт умирать. Поэтому проверка одна на всех — `DamageAmount.IsValid`.

## 4. Кто реализует и как
| Класс | Модуль | Как реализовано | Своя терминология класса |
| :--- | :--- | :--- | :--- |
| `BuildingBase` | `Hackathon.Buildings` | неявно — имена совпадают | — |
| `WallSegment` | `Hackathon.Walls` | неявно — имена совпадают | `IsBreached` = `!IsAlive` |
| `WallGate` | `Hackathon.Walls` | неявно через `WallSegment` | `IsGate`, `IsBreached` |
| `CombatUnit` | `Hackathon.Combat` | явно | `Health` / `MaxHealth` / `IsDead` |
| `PointTarget` | `Hackathon.Combat` | явно | `Health` / `MaxHealth` / `IsDestroyed` |
| `Gate` | `Hackathon.Combat` | явно | `Health` / `MaxHealth` / `IsBreached` |

**Шаблон А — новый класс** (имена контракта и так подходят):
```csharp
public sealed class Tower : IDamageable
{
    public float CurrentHp { get; private set; }
    public float MaxHp { get; }
    public bool IsAlive => CurrentHp > 0f;

    public Tower(float maxHp) { MaxHp = maxHp; CurrentHp = maxHp; }

    public bool TakeDamage(float amount)
    {
        if (!IsAlive || !DamageAmount.IsValid(amount))
        {
            return false;
        }

        float nextHp = CurrentHp - amount;
        CurrentHp = nextHp < 0f ? 0f : nextHp;
        if (!IsAlive)
        {
            Died?.Invoke(this); // своя реакция на смерть — см. §5
        }

        return true;
    }
}
```
**Шаблон Б — у класса уже есть свои имена** (`Health`/`IsDead`): не переименовывать их, а реализовать контракт явно — так сделано в `CombatUnit` и `PointTarget`, чей публичный API, действия и тесты не изменились:
```csharp
public sealed class MyUnit : IDamageable
{
    public float Health { get; private set; }
    public float MaxHealth { get; }
    public bool IsDead { get; private set; }

    float IDamageable.CurrentHp => Health;
    float IDamageable.MaxHp => MaxHealth;
    bool IDamageable.IsAlive => !IsDead;

    public bool TakeDamage(float amount)
    {
        if (IsDead || !DamageAmount.IsValid(amount))
        {
            return false;
        }

        Health = Mathf.Max(0f, Health - amount);
        if (Health <= 0f)
        {
            IsDead = true;
        }

        return true;
    }
}
```

## 5. Кто владеет смертью
`IDamageable` меняет только HP. Остальное делает владелец:
| Кто умер | Кто замечает | Что делает владелец |
| :--- | :--- | :--- |
| Здание | `BuildingBase` → событие `Destroyed` | `BuildingSystem` освобождает клетки (кроме ратуши), убирает здание и поднимает `BuildingRemoved(Destroyed)` |
| Стена | `WallSegment` → событие `Breached` (один раз) | `WallSystem` освобождает клетку и поднимает `WallBreached` |
| Ворота кольца | `WallSegment.Breached` (один раз) | `WallSystem` освобождает клетку и поднимает `WallBreached` |
| Юнит | `CombatUnit.TakeDamage` ставит `IsDead` | `CombatSystem` на следующем `Tick` убирает юнита (`RemoveDead`) и поднимает SO-событие `UnitDiedEvent` |
| Ратуша — главная цель врагов | `BuildingBase` → событие `Destroyed`; `PointTarget`, обёрнутый над ратушей, повторяет его своим `Destroyed` (один раз) | `BuildingSystem` убирает здание и поднимает `TownHallDestroyed`; `CombatBootstrapper` пишет в лог, подпись ратуши (`StructureView`) остаётся со словами «Ратуша разрушена» |
| Ворота | `Gate` → событие `Breached` (один раз) | `CombatDeployment` освобождает клетки ворот (`TryRelease`), `CombatBootstrapper` перестраивает маршруты врагов |

Код, написанный на `IDamageable`, не должен рассчитывать ни на какое событие: у зданий, стен, точки и ворот свои события (`Destroyed`/`Breached`) поднимаются прямо внутри `TakeDamage`, у юнитов событие приходит позже, от системы. После смертельного удара ориентируйтесь на `IsAlive`.

## 6. Как пользоваться из других модулей
Один и тот же код бьёт по чему угодно, не зная конкретного класса:
```csharp
using Hackathon.Core;

public static void ApplyHit(IDamageable target, float amount)
{
    if (!target.TakeDamage(amount))
    {
        return; // невалидный урон или цель уже мертва — состояние не изменилось
    }

    float healthRatio = target.CurrentHp / target.MaxHp; // например, для HP-бара
}
```
- Передавать цели можно как `IDamageable`: `ApplyHit(building)`, `ApplyHit(wallSegment)`, `ApplyHit(combatUnit)`, `ApplyHit(pointTarget)`.
- Возвращаемое значение проверяйте только тогда, когда от него что-то зависит (серийный удар, перезарядка). `CombatUnit` и `AttackPointActionSO` его игнорируют — это нормально.
- **Пока не работает:** враги не бьют по зданиям и обычным стенам. У `CombatUnit` цель боя — только другой `CombatUnit`; у `AttackPointActionSO` — `PointTarget` и ворота на маршруте (`CombatUnit.GateTarget`, удар — прямой вызов `Gate.TakeDamage`, без абстракции цели). Чтобы появилось остальное, нужна отдельная абстракция цели (см. §8), а не расширение `IDamageable`.

## 7. Тесты
- `DamageableContract.AssertCoreContract(create, maxHp)` — весь контракт за один вызов: старт с полным HP, отказ для `0`/`-1`/`NaN`/`±Infinity` без изменения состояния, дробный урон без округления, летальный урон с клампом в ноль, отказ мёртвой цели.
- `DamageableContractTests` — по одному тесту на реализацию (`Building_FulfillsDamageableContract` и т.п.) плюс поведение владельца: юнит, убитый через контракт, покидает `CombatSystem` и даёт `UnitDiedEvent` ровно один раз.
- `GateContract.AssertCoreContract(create, cells, min, max)` — общий набор проверок `IGate`; `GateContractTests` — 4 теста: контракт на `WallGate` и три проверки конструктора.
- Новая реализация = один тест в этом файле:
```csharp
[Test]
public void Tower_FulfillsDamageableContract()
{
    DamageableContract.AssertCoreContract(() => new Tower(100f), 100f);
}
```

## 8. Как расширять
- **Атака зданий и стен из боя** → отдельный `ICombatTarget { IDamageable Damageable; Vector3 Position; }` (или адаптер), который `CombatUnit` сможет выбрать целью. Не добавлять позицию, команду и выбор цели в `IDamageable`. Ворота — единственный частный случай, который пока бьётся напрямую (`AttackPointActionSO` → `Gate`); при появлении `ICombatTarget` их стоит перевести на него.
- **Лечение** → отдельный `IHealable`.
- **Типы урона** (огонь/физический) → только когда появится реальный потребитель; сигнатура `TakeDamage(float)` остаётся.
- **Изменение контракта** — одним изменением: интерфейс + все реализации + контрактные тесты + этот гайд + `ARCHITECTURE.md` §4.
- **Никогда:** второй `IDamageable` внутри `Combat/` или `Buildings/`, урон через `int`/`bool`-параметр, `throw` внутри `TakeDamage`.

## 9. Что изменилось для боевого модуля
Единственное поведенческое изменение в коде Максима: `TakeDamage` больше не бросает `ArgumentOutOfRangeException` на `amount <= 0` — возвращает `false`. Его вызовы (`CombatUnit.FightTick`, `AttackPointActionSO`) возвращаемое значение не использовали и не используют, все 22 его теста проходят без правок.

## 10. `IWalkabilityGrid`: контракт проходимости для боя и поиска пути
```csharp
public interface IWalkabilityGrid
{
    int Width { get; }
    int Height { get; }
    float CellSize { get; }
    bool IsInBounds(Vector2Int cell);
    bool IsWalkable(Vector2Int cell);
    Vector2Int WorldToCell(Vector3 worldPosition);
    Vector3 CellToWorldCenter(Vector2Int cell);
}
```
1. **Кто реализует:** `GridSystem` (`Hackathon.Grid`). `IsWalkable(cell)` читает живое состояние клетки без кэширования: `true` только для клеток в границах с типом занятости `CellOccupantType.None` или `CellOccupantType.Unit`. Статика (`TownHall`, `Building`, `InnerWall`, `OuterWall`, `Obstacle`) и выход за границы карты возвращают `false` без исключений.
2. **Почему `Unit` проходим:** юнит игрока не должен наглухо запирать 1-клеточный `UnitCorridor` как стена — враги должны подходить к нему на дистанцию ближнего боя, а сам юнит возвращаться на `StationPoint`.
3. **Реакция на постройку и пролом стены:** так как `IsWalkable` смотрит напрямую в `_cells`, возведение/снос здания и пролом/восстановление стены видны поиску пути мгновенно.
4. **Координаты `PathfindingGrid`:** боевая сетка (`Hackathon.Combat.PathfindingGrid`) больше не хранит ни размера, ни начала координат — её конструктор принимает `IWalkabilityGrid`, и перевод `World ↔ Cell` идёт напрямую в него. Совпадение координат гарантируется самой конструкцией (проверено тестом `GridSystem_And_PathfindingGrid_AgreeOnCells` в `WalkabilityGridContractTests`).
5. **Боевой модуль на контракте:** `PathfindingGrid(IWalkabilityGrid)` — A* читает проходимость вживую; `CombatBootstrapper` берёт `GridSystem` у `GridBootstrapper.Grid` (в `Start`, после всех `Awake`). Запретные зоны и точки сбора боёвки расставляет `CombatDeployment` (`Scripts/Runtime/Combat/`): клетки под маркёром зоны становятся `Obstacle`, а станция армии союзников занимает одну клетку как `Unit` — сразу за всю армию (`TryReserveStation(armyIndex, unit, cell)`): юниты одной армии (до 5, стоят в слотах внутри клетки) делят её, другая армия на ту же клетку не проходит, клетка освобождается, когда погибает последний юнит армии. Строить на ней нельзя, ходить — можно (п. 2). Клетки ворот (`Gate`, `CombatDeployment.TryPlaceGate`) занимаются как `InnerWall` — единственный блокирующий тип, который освобождает `TryRelease` (`Obstacle` он не отпускает): строить и ставить станции там нельзя, после разрушения ворот клетки освобождаются. Для поиска пути клетки ворот проходимы всегда, но с ценой по команде: `FindPath`/`FindPathToAdjacent`/`SegmentBlocked` принимают `UnitTeam` — для союзника ворота стоят как обычный шаг, для врага вход в целые ворота стоит `1 + цена ломки` (по умолчанию `PathfindingGrid.DefaultIntactGatePathCost` = 10 клеток), в сломанные — 1. `IsWalkable` при этом для клеток ворот возвращает `false` — это состояние сетки, а не правило прохода. Для армии, нанятой в бою (у неё нет номера из сцены), станцию занимает `TryReserveNewStation(out stationIndex, unit, cell)` — номер подбирает развёртка (наименьший свободный), а `HasStationAt(cell)` отвечает, держит ли клетку какая-нибудь армия. Клетка под лучом из камеры (клик по сетке) находится через `TryGetCellUnderRay(ray, out cell)` — пересечение луча с полом сетки; стена или ворота, встреченные лучом раньше пола, дают свою клетку (габариты вносит `AddWallBounds`), а `GetWallTop(cell)` — верх стены над клеткой, на нём стоят лучники. Станция лучников — на клетке стены (`IsWallCell`/`CanHostOnWall`, резерв `TryReserveStation(..., onWall: true)`): клетку она не занимает и не освобождает, но другую армию на неё не пускает. `TryGetDeploymentCell(cells, toward, out cell)` — свободная клетка рядом с казармой, из которой выходит нанятый отряд. Тела юнитов в сетке не участвуют и `IsWalkable` не меняют: `UnitView.Bind` вешает на юнита сферический `SphereCollider`-триггер радиусом `CombatUnit.Radius`, а расходятся юниты логикой (`CombatSystem.SeparateUnits` после каждого тика — идущий скользит вбок стороной, заданной индексами пары, стоящий держит место, совпавшие точки делятся по устойчивой оси; `SeparationPad` держит личное пространство, перекрытие меньше `SeparationTolerance` считается касанием и не толкается; сдвиг расталкивания не помечает юнита идущим). Поэтому поиск пути может вести в занятую клетку, и `MoveAlongPath` пропускает точку маршрута, занятую телом (`IsBodyNear`), включая последнюю, а станцию, занятую соседом по армии, юнит считает достигнутой (`IsBodyOn`, расстояние в 3D — станция на стене выше пола).
6. **Производительность A* на `111×111` (замер порта алгоритма вне Unity):** путь внутри внутренней зоны — сотые доли миллисекунды; длинный путь снаружи или через пролом — единицы миллисекунд; недостижимая цель (юнит снаружи замкнутых стен) — разворачивается вся внешняя область, ~11 000 клеток. Пока кольца стен замкнуты, точки появления врагов внутри базы — не проблема; перед спавном снаружи нужна оптимизация A* и отказ от повтора поиска каждый кадр (отложено, §13).

## 11. `IGate`: контракт ворот
`IGate : IDamageable` — тонкая способность для прохода через стену. Контракт описывает клетки ворот, их центр, состояние бреши и расстояние до футпринта. Занятием и освобождением клеток, восстановлением и отрисовкой владеет `WallSystem`.

1. **`Cells` — футпринт ворот** в клетках сетки.
2. **`Center` — центр футпринта на земле:** координата `y` равна `0`.
3. **`IsBreached == !IsAlive`.** Брешью считаются сломанные ворота.
4. **`DistanceTo(position)` измеряет расстояние в XZ до футпринта.** Внутри и на границе оно равно нулю; снаружи — XZ-зазору до ближайшей точки футпринта. Высота игнорируется.

| Реализатор | Статус |
| :--- | :--- |
| `WallGate` (`Hackathon.Walls`) | Ворота на кольцах стен: `WallGate : WallSegment, IGate`. |
| `Gate` (`Hackathon.Combat`) | Ворота боевых маркеров: `Gate : IGate`; клетки занимает `CombatDeployment`, ломает `AttackPointActionSO`. |

`GateContract.AssertCoreContract(create, cells, min, max)` — общий набор проверок контракта. Он проверяет футпринт, центр, состояние целых и проломленных ворот, а также расстояние внутри, на границе и снаружи футпринта, включая игнорирование высоты.

В `GateContractTests` нет тестовой заглушки-реализатора. В наборе пять тестов:

| Тест | Проверка |
| :--- | :--- |
| `WallGate_FulfillsGateContract` | Запускает `GateContract.AssertCoreContract` на настоящем `WallGate`. |
| `Gate_FulfillsGateContract` | Запускает `GateContract.AssertCoreContract` на настоящем `Gate` (футпринт 2×1). |
| `WallGate_Constructor_RejectsMissingConfig` | Конструктор отклоняет отсутствующий конфиг. |
| `WallGate_Constructor_RejectsMissingGrid` | Конструктор отклоняет отсутствующую сетку. |
| `WallGate_Constructor_RejectsNonPositiveGateMaxHp` | Конструктор отклоняет неположительный `GateMaxHp`. |

**Как контракт живёт в бою:**
- `Gate : IGate`; `Cells`, `Center`, `IsBreached`, `DistanceTo` совпадают с контрактом, явные члены `IDamageable` оставлены.
- `PathfindingGrid` хранит `Dictionary<Vector2Int, IGate>`, принимает `RegisterGate(IGate)`, возвращает `IGate` из `FindIntactGateOnPath` и отдаёт его через `SegmentBlocked(..., out IGate intactGate)`.
- `CombatUnit.GateTarget` и `AttackPointActionSO.BreakGate` работают с `IGate`; дальность выстрела лучника по воротам проверяет `CombatUnit.CanReach(IGate)` — расстояние до футпринта плюс прямая видимость до `Center` (клетки самих ворот не считаются).
- `CombatBootstrapper` регистрирует и свои маркеры, и кольцевые ворота `_gridBootstrapper.Walls?.Gates`. Отрисовка кольцевых ворот — `WallViewManager`, сообщение о проломе — `WallSystem.WallBreached`.
- `Gate_FulfillsGateContract` добавлен в `GateContractTests`; `Gate_FulfillsDamageableContract` остаётся в `DamageableContractTests`.

## 12. `IResourceCostHandler`: кто списывает ресурсы
`IResourceCostHandler` — контракт «кто проверяет и списывает стоимость». Благодаря ему `BuildingSystem` работает с обработчиком стоимости, не завися от конкретной системы экономики.

```csharp
public interface IResourceCostHandler
{
    bool CanAfford(IReadOnlyList<ResourceAmount> costs);
    bool TrySpend(IReadOnlyList<ResourceAmount> costs);
}
```

1. `EconomySystem` суммирует стоимости повторяющихся типов ресурсов перед проверкой и списанием. При этом `BuildingConfigBase.TryValidateCosts` отклоняет неположительные количества и повторяющиеся типы; `null`-массив допустим.
2. `null`-список в `EconomySystem` приводит к `GameLog.Error` и `false` в обоих методах. Пустой список даёт `true` в обоих методах; `TrySpend` при этом не поднимает `Changed`.
3. Если ресурсов не хватает, `CanAfford` и `TrySpend` возвращают `false`, списания не происходит. Нехватка ресурсов не приводит к исключению.
4. Успешный `TrySpend` списывает суммарную стоимость и поднимает `Changed`.
5. `EconomySystem` — production-реализатор. `FreeResourceCostHandler` всегда возвращает `true` и используется как EditMode-дубль в тестах; в production его нет.

`BuildingSystem` принимает `IResourceCostHandler` в конструкторе; передача `null` приводит к `ArgumentNullException`. В `TryPlace` и `TryDemolish` сначала вызывается `CanAfford`; при `false` операция отказывает. После успешной проверки система меняет занятость клетки, затем вызывает `TrySpend`. Если `TrySpend` возвращает `false`, `BuildingSystem` откатывает занятость клетки, возвращает `false` и пишет `GameLog.Error`; исключение не бросается.

Тесты экономики: `EconomySystemTests` — 56 тестов.

## 13. Отложено на потом
`ICombatTarget` и адаптер «враг бьёт по зданию/стене» (сейчас враг бьёт по ратуше через обёртку `PointTarget` и по воротам напрямую), `IHealable`, типы урона, замена `PointTarget` на настоящие постройки, оптимизация A* на большой карте (бинарная куча вместо перебора открытого списка; повтор поиска при недостижимой цели не каждый кадр).
