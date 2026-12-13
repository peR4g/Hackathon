# UI Guide — Краткий гид по HUD

> **Статус:** Реализовано; компиляция 0/0, EditMode 881/881, из них 27 — HUD (`ResourceHudViewTests` 10, `BuildPaletteHudViewTests` 17) и 35 — король (`KingMoodTests` 21, `KingViewTests` 14, из них 9 — раскладка). HUD подключён в `TestScenes/Alexey.unity`, `TestScenes/MaksimScene.unity` и `TestScenes/Alexey2.unity`; Play-смоук не входил в приёмку HUD (решение Алексея, 2026-12-13). Решение: `Docs/local/decisions.md` (D-025). Сетка — `Docs/GRID_GUIDE.md`, экономика — `Docs/ECONOMY_GUIDE.md`.

Краткая памятка для команды и агентов о HUD ресурсов и палитре строительства.

## 1. За что отвечает HUD (и за что нет)
- **Отвечает за:** показ баланса ресурсов и дохода за цикл по слотам, привязанным к `EconomySystem`; отображение кнопок строительства с названиями и стоимостью из конфигов; переключение режима сноса кнопкой HUD.
- **Не отвечает за:** экраны за пределами HUD; создание UI в рантайме — вью используют заранее заданные слоты и ссылки; проводку в `SampleScene.unity` и сценах участников; экономическую логику — HUD запрашивает данные у `EconomySystem`; ввод камеры.

## 2. Файлы и слои
```text
Assets/_Project/Scripts/Runtime/UI/
├── ResourceHudView.cs — отображение баланса и дохода ресурсов
├── ResourceSlotBinding.cs — привязка типа ресурса к текстовой метке
├── BuildPaletteHudView.cs — кнопки палитры строительства и режима сноса
├── BuildButtonSlot.cs — ссылки на элементы UI слота постройки
├── KingMood.cs — настроение короля (чистый C#: реакция и её таймер)
└── KingView.cs — вью короля: спрайты состояний и раскладка квадрата

Assets/_Project/Scripts/Tests/EditMode/
├── ResourceHudViewTests.cs — EditMode-тесты HUD ресурсов
├── BuildPaletteHudViewTests.cs — EditMode-тесты палитры строительства
├── KingMoodTests.cs — EditMode-тесты настроения короля
└── KingViewTests.cs — EditMode-тесты раскладки и смены спрайтов короля

Assets/_Project/UI/Prefabs/GameplayHud.prefab — префаб HUD
Assets/_Project/UI/Prefabs/RecruitPanel.prefab — префаб панели найма
Assets/_Project/UI/Prefabs/King.prefab — префаб короля в углу
Assets/_Project/Art/Anastasia/ — PNG короля по состояниям
Assets/_Project/Scripts/Runtime/Grid/GridBootstrapper.cs — проводка HUD
Assets/_Project/Scripts/Runtime/Combat/RecruitPanelView.cs — вью панели найма (ссылки в префабе)
Assets/_Project/Scripts/Editor/RecruitPanelPrefabBuilder.cs — пересборка префаба панели
Assets/_Project/Scripts/Editor/KingPrefabBuilder.cs — пересборка префаба короля
Assets/_Project/Scripts/Editor/KingArtImporter.cs — перевод PNG короля в режим Sprite
```
Отдельного чистого C#-сервиса в этих четырёх файлах нет: отображение и обработчики находятся во вью `MonoBehaviour` `ResourceHudView` и `BuildPaletteHudView`, а `ResourceSlotBinding` и `BuildButtonSlot` задают сериализуемые привязки. Префаб HUD находится в `Assets/_Project/UI/Prefabs/GameplayHud.prefab`; точкой проводки указан `GridBootstrapper.cs`.

## 3. `ResourceHudView` и `ResourceSlotBinding`

`ResourceSlotBinding` — сериализуемая структура, связывающая тип ресурса с текстовой меткой HUD.

| Поле | Тип | Значение |
| :--- | :--- | :--- |
| `_resourceType` | `ResourceType` | Тип ресурса, который отображает слот. |
| `_valueText` | `TMP_Text` | Текстовый элемент для баланса и дохода ресурса. |

`ResourceHudView` — `MonoBehaviour` с сериализуемым массивом `_slots` привязок слотов. `Initialize(EconomySystem economy)` проверяет, что представление ещё не инициализировано, экономика задана, массив слотов не пуст, у каждого слота есть `ValueText`, значения `ResourceType` определены и не повторяются. При ошибке метод записывает ошибку и прекращает инициализацию. При успехе сохраняет экономику, подписывается на `_economy.Changed`, отмечает представление инициализированным и сразу обновляет слоты.

При обновлении для каждого слота запрашиваются баланс через `GetAmount` и доход за цикл через `GetIncomePerCycle`. Баланс выводится в формате `{ResourceType}: {amount}`; если доход больше нуля, добавляется ` (+{income})`. Баланс форматируется с `InvariantCulture`, доход — с форматом `0.##` и `InvariantCulture`.

Повторный вызов `Initialize` до `Dispose` записывает ошибку и ничего не меняет. `Dispose` отписывается от `Changed`, если экономика была сохранена, очищает ссылку и сбрасывает состояние инициализации; после этого представление можно инициализировать снова. `OnDestroy` вызывает `Dispose`.

| Набор тестов | Количество |
| :--- | :--- |
| `ResourceHudViewTests` | 10 EditMode-тестов. |

## 4. `BuildPaletteHudView` и `BuildButtonSlot`

`BuildButtonSlot` — сериализуемая структура со ссылками на заранее созданные элементы слота палитры.

| Поле | Тип | Значение |
| :--- | :--- | :--- |
| `_button` | `Button` | Кнопка выбора постройки. |
| `_background` | `Image` | Фон кнопки, цвет которого показывает её состояние. |
| `_nameText` | `TMP_Text` | Текст названия постройки. |
| `_costText` | `TMP_Text` | Текст стоимости постройки. |

`BuildPaletteHudView` — `MonoBehaviour` с сериализуемыми полями для слотов палитры, кнопки и фона сноса, а также цветов состояний.

| Поле | Тип | Значение |
| :--- | :--- | :--- |
| `_buildSlots` | `BuildButtonSlot[]` | Заранее созданные слоты кнопок строительства. |
| `_demolishButton` | `Button` | Кнопка переключения режима сноса. |
| `_demolishBackground` | `Image` | Фон кнопки сноса. |
| `_normalColor` | `Color` | Цвет обычного состояния. |
| `_selectedColor` | `Color` | Цвет выбранного состояния. |
| `_unaffordableColor` | `Color` | Цвет состояния, когда постройка недоступна по стоимости. |

`Initialize(BuildingConfigBase[] palette, EconomySystem economy, BuildingPlacementView placement)` проверяет входные ссылки и палитру, наличие кнопки и фона сноса, достаточное число слотов, непустые конфиги и UI-ссылки каждого используемого слота. При ошибке метод записывает ошибку и прекращает инициализацию. При успехе для каждого конфига включает кнопку, записывает в неё метку клавиши и `DisplayName`, а также форматирует `BuildCost`: пустая стоимость отображается как `Free`, иначе выводятся тип и количество ресурсов через запятую. Нажатие на слот вызывает `SelectPaletteIndex` с его индексом. Неиспользуемые слоты палитры скрываются.

Кнопка сноса вызывает `ToggleDemolishMode`. Представление подписывается на `_economy.Changed` и `_placement.ModeChanged`; оба события обновляют состояние кнопок. Выбранный слот (`SelectedIndex`) остаётся доступным независимо от стоимости. Для остальных доступность задаёт `CanAfford(BuildCost)`. Фон слота получает `_selectedColor`, `_normalColor` или `_unaffordableColor` соответственно. Кнопка сноса остаётся доступной; её фон показывает режим через `IsDemolishMode`.

Повторный вызов `Initialize` до `Dispose` записывает ошибку и ничего не меняет. `Dispose` удаляет обработчики кнопок, отписывается от событий экономики и размещения, очищает ссылки и сбрасывает состояние инициализации. После этого представление можно инициализировать снова. `OnDestroy` вызывает `Dispose`.

| Набор тестов | Количество |
| :--- | :--- |
| `BuildPaletteHudViewTests` | 17 тестов. |

## 5. `GameplayHud.prefab` и проводка в сцене

Префаб HUD находится в `Assets/_Project/UI/Prefabs/GameplayHud.prefab`; его корневой инстанс `GameplayHud` лежит в `TestScenes/Alexey.unity`. HUD — заранее созданный префаб, а не UI, который создаётся кодом в рантайме. Слоты и ссылки вью заданы заранее.

- **Кнопки:** задайте `Navigation = None`, иначе после клика клавиши WASD/Enter начинают перемещать UI. Установите `Transition = None`.
- **Графика:** у не-кнопочной графики выключите `Raycast Target`, чтобы клики проходили на сетку.
- **Слоты:** создайте их и назначьте ссылки заранее; в рантайме UI не создаётся.
- **Ввод UI:** в сцене используйте `EventSystem` с `InputSystemUIInputModule` и пустым `actionsAsset`. Проект использует новый Input System; общий `InputSystem_Actions.inputactions` не меняйте.
- **TMP:** TMP Essentials уже импортированы в репозиторий (коммит 2026-12-13); шрифт TMP по умолчанию покрывает кириллицу.

`GridBootstrapper` проверяет эти пять ссылок в `Awake`; если любая не задана, вызывает `FailValidation` и прекращает инициализацию.

### Панель найма (`RecruitPanel.prefab`)

`Assets/_Project/UI/Prefabs/RecruitPanel.prefab` — единственный источник UI найма: Canvas, панель, строки юнитов, кнопки `−`/`+`/«Поставить точку армии»/«Отмена» и подсказка. `RecruitPanelView` (`Runtime/Combat/`) — тонкая вью: все ссылки сериализованы в префабе, `Bind(RecruitFlow)` только подписывается на поток и заполняет готовые элементы; в рантайме не создаётся ни одного объекта UI. `CombatBootstrapper` получает панель сериализованным полем `_recruitPanel` и падает fail-fast без неё.

Префаб пересобирается пунктом меню `Hackathon/UI - Rebuild Recruit Panel Prefab` (`Editor/RecruitPanelPrefabBuilder.cs`); инстанс ставится в сцену пунктом `Hackathon/Scenes/Maksim Scene - Add Recruit Panel` или `Alexey 2 - Build Combat Test Scene` и привязывается к `CombatBootstrapper`. Кнопки — `Navigation = None`, `Transition = None`; текст — TMP. После активации панели `Refresh` принудительно пересобирает layout (`Canvas.ForceUpdateCanvases` + `LayoutRebuilder.ForceRebuildLayoutImmediate`), иначе `ContentSizeFitter` оставляет высоту нулевой.

| Поле | Тип |
| :--- | :--- |
| `_cameraConfig` | `CameraConfig` |
| `_economyConfig` | `EconomyConfig` |
| `_economyChangedEvent` | `GameEvent` |
| `_resourceHudView` | `ResourceHudView` |
| `_buildPaletteHudView` | `BuildPaletteHudView` |

После инициализации экономики `GridBootstrapper` вызывает `_resourceHudView.Initialize(_economySystem)` и `_buildPaletteHudView.Initialize(_buildingPalette, _economySystem, _buildingPlacementView)`.

`EventSystem.IsPointerOverGameObject()` обновляется в `EventSystem` и может отставать на кадр. Эта особенность учтена в `CameraController`.

## 6. Передача другим сценам

`MaksimScene.unity` уже проведена (2026-12-13): `GameplayHud.prefab` стоит корневым объектом, `EventSystem` с `InputSystemUIInputModule` добавлен, все шесть полей `GridBootstrapper` заполнены. Там же стоят `RecruitPanel.prefab` (привязан к `CombatBootstrapper`) и `King.prefab` (привязан к `GridBootstrapper`: король в правом нижнем углу, реагирует на постройку, отправку отряда и падение ратуши и возвращается в покой через 2,5 с); `Alexey2.unity` получает эти префабы пунктом `Hackathon/Scenes/Alexey 2 - Build Combat Test Scene`. Ссылки на ассеты переносит пункт меню `Hackathon/Scenes/Maksim Scene - Sync Grid Wiring From Alexey`, `GameplayHud`, `EventSystem` и короля ставит `Hackathon/Scenes/Maksim Scene - Add Gameplay HUD`, панель найма — `Hackathon/Scenes/Maksim Scene - Add Recruit Panel`.

### Король: где менять картинки

Картинки состояний лежат в `Assets/_Project/Art/Anastasia/`. Имена файлов — по соглашению, пункт `Hackathon/UI - Rebuild King Prefab` подставляет их сам:

| Файл | Состояние |
| :--- | :--- |
| `KingIdle.png` | покой |
| `KingBuilding.png` | поставлено здание |
| `KingArmy.png` | отправлен отряд |
| `KingTownHallDestroyed.png` | ратуша уничтожена |

Пока файла нет, берётся заглушка: покой — `Anastasia.png`, реакции — `Anastasia2.png`. Достаточно положить PNG с нужным именем и пересобрать префаб.

Готовые спрайты можно назначить и напрямую: выберите объект `King` в сцене и перетащите их в поля `_idle` / `_buildingPlaced` / `_armySent` / `_townHallDestroyed`. Правка инстанса в сцене не переживёт повторной пересборки префаба — тогда правьте префаб `Assets/_Project/UI/Prefabs/King.prefab`.

### Король: раскладка в инспекторе

`KingView` (`Runtime/UI/`) держит квадрат-подложку `Frame` с `RectMask2D` (широкий 16:9-спрайт обрезается по квадрату, чтобы король не вылезал за его границы) и картинку `Portrait` внутри. Раскладку задают поля в инспекторе, правка применяется на следующем кадре через `OnValidate` → `Update` (в `OnValidate` нельзя трогать `RectTransform` — Unity ругается `SendMessage cannot be called during OnValidate`):

| Поле | Значение по умолчанию | Что делает |
| :--- | :--- | :--- |
| `_frameSize` | 480 | Сторона квадрата в пикселях при 1080p. |
| `_cornerInset` | 0 | Отступ от правого нижнего угла; 0 — вплотную. |
| `_frameColor` | тёмно-серый, альфа 1 | Цвет квадрата; альфа 1 — непрозрачный фон, ниже 1 — сквозь него видно игру. |
| `_portraitScale` | 1 | Масштаб короля по высоте квадрата; 1.5 — на 50% крупнее базовых 320 px. |
| `_reactionSeconds` | 2,5 | Сколько секунд держится эмоция. Меняет длительность следующих реакций, в том числе на ходу; уже идущую не укорачивает. |

Пункт контекстного меню `Разложить короля по полям` применяет раскладку сразу.

Квадрат по умолчанию непрозрачный (альфа 1): игра сквозь него не просвечивает, король читается на фоне. Квадрат занимает 480×480 в правом нижнем углу, поэтому нижняя панель строительства прижата к левому нижнему углу и не заходит под короля. Панель стоит так в `GameplayHud.prefab`; выровнять её заново (или после ручного сдвига) можно пунктом `Hackathon/UI - Move Build Bar Clear Of The King` (`Editor/HudBarLayout.cs`).


`Ivan.unity` ещё не проведена: добавьте `EventSystem` с `InputSystemUIInputModule` и пустым `actionsAsset`, разместите `GameplayHud.prefab`, `RecruitPanel.prefab` и `King.prefab` корневыми объектами сцены и подключите шесть полей `GridBootstrapper`: `_cameraConfig` → `DefaultCameraConfig`, `_economyConfig` → `DefaultEconomyConfig`, `_economyChangedEvent` → `EconomyChanged`, `_resourceHudView`, `_buildPaletteHudView` и `_kingView`; у `CombatBootstrapper` заполните `_recruitPanel`. Если поля не подключены, бустрапперы останавливают инициализацию на fail-fast-валидации в `Awake`. Постройки списывают ресурсы из конфигов.

## 7. Отложено на потом

- Экраны за пределами HUD: меню, настройки и экран поражения.
- Создание UI в рантайме.
- Проводка в `SampleScene.unity`.

