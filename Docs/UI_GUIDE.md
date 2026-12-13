# UI Guide — Краткий гид по HUD

> **Статус:** Реализовано; компиляция 0/0, EditMode 1010/1010, из них HUD — `ResourceHudViewTests` 18 и `BuildPaletteHudViewTests` 31. HUD подключён в `TestScenes/Alexey.unity`, `TestScenes/MaksimScene.unity` и `TestScenes/Alexey2.unity`; палитра — двухуровневое меню категорий с русскими подписями. Play-смоук 2026-12-13: меню, список, «Назад», `1/2/3`, `B` и снос проверены. Решение: `Docs/local/decisions.md` (D-025). Сетка — `Docs/GRID_GUIDE.md`, экономика — `Docs/ECONOMY_GUIDE.md`.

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
└── BuildButtonSlot.cs — ссылки на элементы UI слота постройки

Assets/_Project/Scripts/Tests/EditMode/
├── ResourceHudViewTests.cs — EditMode-тесты HUD ресурсов
└── BuildPaletteHudViewTests.cs — EditMode-тесты палитры строительства

Assets/_Project/UI/Prefabs/GameplayHud.prefab — префаб HUD
Assets/_Project/UI/Prefabs/RecruitPanel.prefab — префаб панели найма
Assets/_Project/Scripts/Runtime/Grid/GridBootstrapper.cs — проводка HUD
Assets/_Project/Scripts/Runtime/Combat/RecruitPanelView.cs — вью панели найма (ссылки в префабе)
Assets/_Project/Scripts/Editor/RecruitPanelPrefabBuilder.cs — пересборка префаба панели
```
Отдельного чистого C#-сервиса в этих четырёх файлах нет: отображение и обработчики находятся во вью `MonoBehaviour` `ResourceHudView` и `BuildPaletteHudView`, а `ResourceSlotBinding` и `BuildButtonSlot` задают сериализуемые привязки. Префаб HUD находится в `Assets/_Project/UI/Prefabs/GameplayHud.prefab`; точкой проводки указан `GridBootstrapper.cs`.

## 3. `ResourceHudView` и `ResourceSlotBinding`

`ResourceSlotBinding` — сериализуемая структура, связывающая тип ресурса с текстовой меткой HUD.

| Поле | Тип | Значение |
| :--- | :--- | :--- |
| `_resourceType` | `ResourceType` | Тип ресурса, который отображает слот. |
| `_valueText` | `TMP_Text` | Текстовый элемент для баланса и дохода ресурса. |

`ResourceHudView` — `MonoBehaviour` с сериализуемым массивом `_slots` привязок слотов. `Initialize(EconomySystem economy)` проверяет, что представление ещё не инициализировано, экономика задана, массив слотов не пуст, у каждого слота есть `ValueText`, значения `ResourceType` определены и не повторяются. При ошибке метод записывает ошибку и прекращает инициализацию. При успехе сохраняет экономику, подписывается на `_economy.Changed`, отмечает представление инициализированным и сразу обновляет слоты.

При обновлении для каждого слота запрашиваются баланс через `GetAmount` и доход за цикл через `GetIncomePerCycle`. Названия ресурсов берутся из `Hackathon.Economy.ResourceDisplayNames` («Еда», «Дерево», «Железо», «Люди», «Трофеи»). Обычный формат — `{название}: {amount}`; если доход больше нуля, добавляется ` (+{income})`. Для еды показывается только нетто: `GetNetIncomePerCycle` (производство минус прокорм жителей), поэтому при производстве 30 и прокорме 30 будет `+0`. Для людей при привязанной `PopulationSystem` выводится `Люди: {current}/{Cap} · едят {upkeep}`, где `Cap = min(дом, еда)`, а `upkeep = GetUpkeepPerCycle(Food)` — сколько еды жители хотят съесть за цикл. Если свободных мест нет (`Available == 0`) и еда не больше домов (`feedable <= housing`), текст окрашивается в `_warningTextColor`: это сигнал, что рост жителей упёрся в еду. Баланс форматируется с `InvariantCulture`, доход — с форматом `0.##` и `InvariantCulture`.

Повторный вызов `Initialize` до `Dispose` записывает ошибку и ничего не меняет. `Dispose` отписывается от `Changed`, если экономика была сохранена, очищает ссылку и сбрасывает состояние инициализации; после этого представление можно инициализировать снова. `OnDestroy` вызывает `Dispose`.

| Набор тестов | Количество |
| :--- | :--- |
| `ResourceHudViewTests` | 18 EditMode-тестов. |

## 4. `BuildPaletteHudView` и `BuildButtonSlot`

`BuildButtonSlot` — сериализуемая структура со ссылками на заранее созданные элементы слота палитры.

| Поле | Тип | Значение |
| :--- | :--- | :--- |
| `_button` | `Button` | Кнопка выбора постройки. |
| `_background` | `Image` | Фон кнопки, цвет которого показывает её состояние. |
| `_nameText` | `TMP_Text` | Текст названия постройки. |
| `_costText` | `TMP_Text` | Текст стоимости постройки. |

`BuildPaletteHudView` — `MonoBehaviour` с сериализуемыми полями для слотов палитры, кнопки и фона сноса, трёх кнопок категорий, кнопки «Назад» и цветов состояний.

| Поле | Тип | Значение |
| :--- | :--- | :--- |
| `_buildSlots` | `BuildButtonSlot[]` | Заранее созданные слоты кнопок строительства (не меньше 8). |
| `_demolishButton` | `Button` | Кнопка «Снос»; видна и в меню категорий, и в списке зданий. |
| `_demolishBackground` | `Image` | Фон кнопки сноса. |
| `_categoryTabs` | `Button[]` | Три крупные кнопки категорий: «Экономика», «Военные», «Оборона». |
| `_categoryTabBackgrounds` | `Image[]` | Фоны кнопок категорий. |
| `_categoryTabLabels` | `TMP_Text[]` | Подписи категорий с клавишами `1`–`3`. |
| `_backButton` | `Button` | Кнопка «← Назад» из списка зданий в меню категорий. |
| `_normalColor` | `Color` | Цвет обычного состояния. |
| `_selectedColor` | `Color` | Цвет выбранного состояния. |
| `_unaffordableColor` | `Color` | Цвет состояния, когда постройка недоступна по стоимости. |
| `_activeTabColor` | `Color` | Цвет активной категории. |
| `_inactiveTabColor` | `Color` | Цвет неактивной категории. |

`Initialize(BuildingConfigBase[] palette, EconomySystem economy, BuildingPlacementView placement)` проверяет входные ссылки и палитру, наличие кнопки и фона сноса, кнопки «Назад», трёх вкладок и их фонов, достаточное число слотов, непустые конфиги и UI-ссылки каждого используемого слота. При ошибке метод записывает ошибку и прекращает инициализацию. При успехе HUD стартует в меню категорий: видны три категории и «Снос», слоты зданий скрыты. Для каждого конфига активной категории слот получает метку клавиши и `DisplayName`, а `BuildCost` форматируется по-русски: пустая стоимость — «Бесплатно», иначе названия ресурсов («Дерево 15, Еда 5»). Нажатие на слот вызывает `SelectPaletteIndex` с глобальным индексом палитры. Неиспользуемые слоты скрываются.

`SelectCategory(category)` выходит из текущего режима, переключает категорию через `BuildingPlacementView.SetActiveCategory`, показывает список зданий и скрывает вкладки; `ShowCategoryMenu()` возвращает меню и вызывает `ExitMode`. Кнопка сноса вызывает `ToggleDemolishMode` и остаётся на обеих панелях. Представление подписывается на `_economy.Changed` и `_placement.ModeChanged`; оба события обновляют состояние кнопок. Выбранный слот (`SelectedIndex`) остаётся доступным независимо от стоимости. Для остальных доступность задаёт `CanAfford(BuildCost)`. Фон слота получает `_selectedColor`, `_normalColor` или `_unaffordableColor` соответственно. Кнопка сноса остаётся доступной; её фон показывает режим через `IsDemolishMode`.

`Tick()` читает горячие клавиши: в меню `1`–`3` открывают категорию, в списке `1`–`8` выбирают здание активной категории; `B` в обоих режимах переключает снос; `Tab`/`Shift+Tab` листают категории в меню и здания в списке. `GridBootstrapper.Update()` вызывает `Tick()` до `BuildingPlacementView.Tick()`.

Повторный вызов `Initialize` до `Dispose` записывает ошибку и ничего не меняет. `Dispose` удаляет обработчики кнопок, отписывается от событий экономики и размещения, очищает ссылки и сбрасывает состояние инициализации. После этого представление можно инициализировать снова. `OnDestroy` вызывает `Dispose`.

| Набор тестов | Количество |
| :--- | :--- |
| `BuildPaletteHudViewTests` | 31 тест. |

## 5. `GameplayHud.prefab` и проводка в сцене

Префаб HUD находится в `Assets/_Project/UI/Prefabs/GameplayHud.prefab`; его корневой инстанс `GameplayHud` лежит в `TestScenes/Alexey.unity`. HUD — заранее созданный префаб, а не UI, который создаётся кодом в рантайме. Слоты и ссылки вью заданы заранее. Нижняя панель `BottomBuildBar` — одна строка: в меню видны «1 Экономика», «2 Военные», «3 Оборона» и «Снос [B]»; после выбора категории панель заменяется на «← Назад», слоты зданий этой категории и тот же «Снос [B]». Пересборка панели — пункт меню `Hackathon/UI - Rebuild Build Menu (Categories)` (`Editor/GameplayHudCategoriesSetup.cs`), повторный запуск идемпотентен.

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

### Боевой UI (`WaveHud.prefab`, `PauseMenu.prefab`, `EndScreen.prefab`)

`Assets/_Project/UI/Prefabs/WaveHud.prefab` — верхняя полоса волн: Canvas `sortingOrder = 5`, панель по центру сверху (`anchoredPosition.y = -70`, ниже `TopResourceBar`), строки `Волна {N}/{M}`, `В волне: {состав}`, `Живых: {живые}` и `До следующей: {секунды} с` / `Волны закончились`, кнопка `Пропустить`. `WaveHudView.Bind(Func<WaveStatus>, Action)` получает снимок от `CombatBootstrapper.GetWaveStatus()` и вызывает `SkipWave()`; без конфига волн (`TotalWaves == 0`) панель скрыта.

`PauseMenu.prefab` (`sortingOrder = 100`) и `EndScreen.prefab` (`sortingOrder = 110`) — полноэкранные оверлеи с затемняющим `Image`, который ловит клики; корни обоих префабов выключены и включаются только по состоянию. `PauseMenuView` пассивна: показывает себя только на `Paused`, `Продолжить` поднимает `GameState.Playing` через `GameStateRequestEvent`, `Выйти из игры` вызывает `Application.Quit` (в Editor игнорируется). `EndScreenView` показывает `Победа` на `Won` и `Поражение` на `Lost`. ESC, пауза и исход живут в `CombatBootstrapper`/`GameBootstrapper`, а не во вью.

| Поле | Тип | Где |
| :--- | :--- | :--- |
| `_waveHud` | `WaveHudView` | `CombatBootstrapper` |
| `_pauseMenu` | `PauseMenuView` | `CombatBootstrapper` |
| `_gameStateChangedEvent` | `GameStateEvent` | `CombatBootstrapper`, `GridBootstrapper`, `GameBootstrapper` |
| `_gameStateRequestEvent` | `GameStateRequestEvent` | `CombatBootstrapper`, `GameBootstrapper` |
| `_endScreen` | `EndScreenView` | `GameBootstrapper` |

Префабы пересобираются пунктом `Hackathon/UI - Rebuild Battle UI Prefabs` (`Editor/BattleUiPrefabBuilder.cs`); проводка в `Alexey2` — пунктом `Hackathon/Scenes/Alexey 2 - Wire Battle UI` (`Editor/BattleUiSceneSetup.cs`), он же создаёт `Assets/_Project/ScriptableObjects/Events/GameStateRequest.asset`. Оба пункта идемпотентны.

## 6. Передача другим сценам

`MaksimScene.unity` уже проведена (2026-12-13): `GameplayHud.prefab` стоит корневым объектом, `EventSystem` с `InputSystemUIInputModule` добавлен, все пять полей `GridBootstrapper` заполнены. Там же стоит `RecruitPanel.prefab`, привязанный к `CombatBootstrapper`; `Alexey2.unity` получает оба префаба пунктом `Hackathon/Scenes/Alexey 2 - Build Combat Test Scene`. Ссылки на ассеты переносит пункт меню `Hackathon/Scenes/Maksim Scene - Sync Grid Wiring From Alexey`, `GameplayHud` и `EventSystem` ставит `Hackathon/Scenes/Maksim Scene - Add Gameplay HUD`, панель найма — `Hackathon/Scenes/Maksim Scene - Add Recruit Panel`.

`Ivan.unity` ещё не проведена: добавьте `EventSystem` с `InputSystemUIInputModule` и пустым `actionsAsset`, разместите `GameplayHud.prefab` и `RecruitPanel.prefab` корневыми объектами сцены и подключите пять полей `GridBootstrapper`: `_cameraConfig` → `DefaultCameraConfig`, `_economyConfig` → `DefaultEconomyConfig`, `_economyChangedEvent` → `EconomyChanged`, `_resourceHudView` и `_buildPaletteHudView`; у `CombatBootstrapper` заполните `_recruitPanel`. Если поля не подключены, бустрапперы останавливают инициализацию на fail-fast-валидации в `Awake`. Постройки списывают ресурсы из конфигов.

## 7. Отложено на потом

- Главное меню, настройки, рестарт и загрузка сцен.
- Реакции Насти/Короля на победу и поражение.
- Создание UI в рантайме.
- Проводка в `SampleScene.unity`.

