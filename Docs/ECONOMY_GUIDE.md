# Economy Guide — Краткий гид по экономике

> **Статус:** Реализовано; компиляция 0/0, EditMode 1021/1021, включая `TrophySystemTests` (10 тестов) и возврат 50% стоимости при сносе. Экономика подключена в `TestScenes/Alexey.unity`, `TestScenes/MaksimScene.unity` и `TestScenes/Alexey2.unity`; Play-смоук трофеев пройден 2026-12-13. Решения: `Docs/local/decisions.md` (D-025, D-031). Сетка — `Docs/GRID_GUIDE.md`, HUD — `Docs/UI_GUIDE.md`.

Краткая памятка для команды и агентов о чистом сервисе экономики (`Hackathon.Economy`), контракте стоимости и конфигурации.

## 1. За что отвечает экономика (и за что нет)
- **Отвечает за:** начальные балансы ресурсов, периодический тик дохода с дробным переносом, проверку и списание стоимости (`CanAfford`, `TrySpend`), пересчёт дохода построек через `BuildingSystem`, реализацию `IResourceCostHandler`, событие `Changed` и начисление трофеев через `Grant` (его вызывает `TrophySystem` за убитых врагов).
- **Не отвечает за:** производство Wood/Iron, People как лимит, горячую клавишу сноса, траты на найм, стоимость стен/ворот, паузу, проводку в `SampleScene.unity` и сценах участников, HUD (см. `Docs/UI_GUIDE.md`). Возврат 50% стоимости строительства при сносе — её: игрок разбирает своё здание, ресурсы возвращаются в тот же снос.

## 2. Файлы и слои
```text
Assets/_Project/Scripts/Runtime/Economy/
├── EconomyConfig.cs — начальные балансы и длительность цикла дохода
└── EconomySystem.cs — балансы, траты и периодический доход

Assets/_Project/Scripts/Runtime/Core/Contracts/
└── IResourceCostHandler.cs — контракт проверки и списания стоимости ресурсов

Assets/_Project/Scripts/Runtime/Buildings/
└── FreeResourceCostHandler.cs — всегда доступная тестовая реализация контракта

Assets/_Project/Scripts/Tests/EditMode/
└── EconomySystemTests.cs — EditMode-тесты экономики

Assets/_Project/ScriptableObjects/Configs/DefaultEconomyConfig.asset — конфиг экономики по умолчанию
Assets/_Project/Scripts/Runtime/Grid/GridBootstrapper.cs — проводка экономики
```
Чистая логика балансов, трат и периодического дохода находится в `EconomySystem`; `IResourceCostHandler` задаёт контракт. `EconomyConfig` хранит настройки как `ScriptableObject`, включая начальные балансы и длительность цикла дохода.

## 3. `EconomyConfig` и стоимости
- **`EconomyConfig`:** `_incomeCycleSeconds` задаёт длительность цикла дохода, `_startingResources` — стартовые балансы ресурсов. `TryValidate(out string error)` проверяет, что длительность цикла положительная и конечная, а каждый стартовый ресурс имеет допустимый тип, положительное количество и не дублирует другой тип.
- **`DefaultEconomyConfig.asset`:** цикл дохода — 5 секунд. Стартовые балансы:

| Ресурс | Количество |
| :--- | ---: |
| Food | 200 |
| Wood | 200 |
| Iron | 100 |
| Trophies | 10 |

- **`BuildingConfigBase`:** `_buildCost` и `_demolishCost` — массивы `ResourceAmount[]`; свойства `BuildCost` и `DemolishCost` возвращают пустой список, если массив равен `null`. Проверка `TryValidateCosts` отклоняет записи с неположительным количеством и повторяющиеся типы ресурсов; `null` допустим.

| Здание | Стоимость строительства | Стоимость сноса |
| :--- | :--- | :--- |
| Farm | Wood 10 | Пусто |
| House | Wood 15, Food 5 | Пусто |
| Mill | Wood 20, Iron 5 | Пусто |
| Church | Wood 25, Iron 10 | Пусто |
| Barracks | Wood 30, Iron 15 | Пусто |
| Watchtower | Wood 20, Iron 20, Trophies 5 | Пусто |
| Trebuchet | Wood 30, Iron 30, Trophies 15 | Пусто |
| Barricade | Wood 10, Trophies 2 | Пусто |

У ратуши обе стоимости пусты: она автоспавнится в конструкторе `BuildingSystem` без затрат (см. `Docs/BUILDINGS_GUIDE.md`).

`FreeResourceCostHandler` всегда разрешает проверку и списание стоимости; это реализация для EditMode-тестов, а в проде используется `EconomySystem`.

## 4. `EconomySystem`: как пользоваться
- **Создание:** `EconomySystem(EconomyConfig config, GameEvent economyChangedEvent = null)` проверяет, что `config` не равен `null`, затем вызывает `config.TryValidate`. Для `null` выбрасывается `ArgumentNullException`, для невалидного конфига — `ArgumentException` с текстом ошибки. Стартовые балансы копируются из `StartingResources`. Необязательный `GameEvent` сохраняется как ссылка; без него сервис работает без SO-сигнала.
- **Подключение построек:** `BindBuildings(BuildingSystem buildings)` подписывается на `BuildingPlaced`, `BuildingRemoved` и `BuildingBonusChanged`, затем сразу пересчитывает доход. Пересчёт суммирует `EffectiveOutput` всех `ResourceBuilding` по их `ProducedResource`; при последующих событиях построек он выполняется снова. Сервис допускает только одно подключение: повторный вызов выбрасывает `InvalidOperationException`; `null` также приводит к исключению.
- **Доход (`Tick(float deltaTime)`):** неотрицательное конечное время добавляется к таймеру; за каждый полный `_incomeCycleSeconds` начисляется доход. Дробные части накапливаются отдельно по типам ресурсов, а в баланс добавляются только целые единицы, остаток сохраняется. `RaiseChanged` вызывается, только если баланс реально увеличился. Отрицательный, `NaN` или бесконечный `deltaTime` записывается в `GameLog` и пропускается.
- **Проверка и списание (`CanAfford` / `TrySpend`):** повторяющиеся типы ресурсов сначала суммируются. `CanAfford` только проверяет достаточность; нехватка возвращает `false`. `TrySpend` при нехватке также возвращает `false` без списания, а при достаточном балансе вычитает суммы и возвращает `true`. Для `null`-списка или пустого списка оба метода возвращают `false` и `true` соответственно; пустая стоимость ничего не меняет и не вызывает `Changed`. Элементы с недопустимым типом или неположительным количеством отклоняются.
- **Возврат при сносе:** при `BuildingRemoved` с причиной `Demolished` сервис возвращает половину `BuildCost` снесённого здания — по каждой статье, целочисленно вниз (7 Wood → 3; половина единицы и меньше не возвращается). Разрушенное врагами здание (`Destroyed`) стоимости не возвращает. Возврат и пересчёт дохода уходят одним `Changed`; `DemolishCost` не трогается, `IResourceCostHandler` не менялся.
- **Чтение:** `GetAmount(ResourceType type)` возвращает текущий баланс, а `GetIncomePerCycle(ResourceType type)` — суммарный доход этого ресурса за цикл. Для значения `ResourceType` вне диапазона оба метода выбрасывают `ArgumentOutOfRangeException`.
- **События:** `Changed` вызывается через `RaiseChanged` после реального начисления, успешного списания непустой стоимости или изменения суммарного дохода при пересчёте. Метод сначала вызывает подписчиков `Changed`, затем, если передан канал, вызывает `GameEvent.Raise()`. Класс не регистрирует подписчиков канала сам; конкретные подписчики `Changed` и канала в этом коде не перечислены.
- **Логирование и ошибки:** `GameLog.Error(LogCategory.Gameplay, ...)` используется для невалидного `deltaTime`, `null`-списка стоимости, типа ресурса вне диапазона и неположительного количества в стоимости. Для этих ошибок `Tick` возвращается без обработки, а методы проверки/списания возвращают `false`, не выбрасывая исключение. Это не общее правило для всех ошибок: невалидный конфиг, некорректный вызов `BindBuildings`, обращение после `Dispose` в методах с `ThrowIfDisposed`, а также неизвестный тип ресурса в геттерах приводят к исключениям.
- **Очистка (`Dispose`):** отписывается от трёх событий `BuildingSystem`, обнуляет `Changed` и помечает сервис освобождённым. Повторный вызов безопасно завершается без действий. Переданный `GameEvent` не отписывается: сервис вызывает его `Raise()`, но не подписывается на канал.

## 5. Сцена и проводка
Экономика подключена в `TestScenes/Alexey.unity`, `TestScenes/Alexey2.unity` и `TestScenes/MaksimScene.unity`. В `GridBootstrapper` за неё и HUD отвечают поля:
- `_economyConfig` ссылается на `DefaultEconomyConfig.asset`, а `_economyChangedEvent` — на SO-канал `EconomyChanged`.
- `_resourceHudView` и `_buildPaletteHudView` задают HUD-вью; `_buildingPalette` содержит 15 конфигов построек.

В `Awake` `GridBootstrapper` проверяет назначения полей и содержимое палитры через `FailValidation`; `EconomyConfig.TryValidate` также выполняется до создания сервиса. После валидации создаётся `_economySystem = new EconomySystem(_economyConfig, _economyChangedEvent)`. Затем создаётся `_buildingSystem`, выполняется `_economySystem.BindBuildings(_buildingSystem)`, а вью инициализируются вызовами `_resourceHudView.Initialize(_economySystem)` и `_buildPaletteHudView.Initialize(_buildingPalette, _economySystem, _buildingPlacementView)`.

`GridBootstrapper.Update` вызывает `_economySystem.Tick(Time.deltaTime)`. `OnDestroy` вызывает `_economySystem.Dispose()`.

`MaksimScene.unity` проведена 2026-12-13; `Ivan.unity` без проводки этих полей падает через fail-fast — владелец подключает поля по hand-off в `Docs/UI_GUIDE.md`.

| Набор тестов | Количество |
| :--- | ---: |
| `EconomySystemTests` | 73 |
| `TrophySystemTests` | 10 |
| `BuildingPlacementViewTests` | 32 |
| `ResourceHudViewTests` | 18 |
| `BuildPaletteHudViewTests` | 31 |
| Полный прогон EditMode | **1021/1021** |

## 6. Отложено на потом
За пределами экономики: производство Wood/Iron, People как лимит, траты на найм, стоимость стен и ворот, пауза, проводка в `SampleScene.unity` и сцены участников. Трофеи начисляются `TrophySystem` за убитых врагов и тратятся на Defense-здания; магазина трофеев и других трат пока нет.
