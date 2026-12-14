# Bootstrap Guide — Краткий гид по бустрапу

> **Статус:** Реализовано и проверено (компиляция + проводка сцен + play-smoke). План внедрения: `Docs/local/core-architecture-plan.md`.

Краткая памятка для команды и агентов о том, как устроен вход в игру (`Hackathon.Core`) и как им пользоваться из других модулей.

## 1. За что отвечает бустрап (и за что нет)
- **Отвечает за:** единственную точку входа в сцену, порядок инициализации, хранение текущего состояния игры (`GameState`), валидацию переходов между состояниями и общий доступ к логированию с фильтром по категориям.
- **Не отвечает за:** ESC-жест и панель паузы (это `CombatBootstrapper` и `PauseMenuView`), ввод, звук, сетку, загрузку сцен и игровые экраны. Он применяет запросы состояния и владеет `Time.timeScale`; геймплейные системы он не создаёт и не тикает.

## 2. Раскладка файлов и порядок загрузки
Все типы лежат в namespace `Hackathon.Core` (внутри сборки `Hackathon.Runtime`), папки — только организация:

```text
Assets/_Project/Scripts/Runtime/Core/
├── GameBootstrapper.cs          # точка входа сцены
├── Events/                      # SO-каналы
│   ├── GameEvent.cs             #   без параметра
│   └── GameEventGeneric.cs      #   GameEvent<T>
├── States/                      # состояние игры
│   ├── GameState.cs             #   enum
│   ├── GameStateController.cs   #   логика переходов
│   ├── GameStateEvent.cs        #   конкретный канал GameEvent<GameState>
│   └── GameStateRequestEvent.cs #   запрос смены состояния от UI
└── Logging/
    ├── LogCategory.cs           #   [Flags] категории
    ├── DebugLogConfig.cs        #   SO с галочками категорий
    └── GameLog.cs               #   статический логгер
```

Порядок вызовов в сцене — только через `GameBootstrapper`, никакой рассыпанной инициализации:

```text
GameBootstrapper.Awake()
  ├─ Time.timeScale = 1f                                  (выход из прошлой паузы не оставляет 0)
  ├─ ссылки пустые? → GameLog.Error + enabled = false   (сцена живёт без Core, молчаливого дефолта нет)
  ├─ GameLog.Configure(_logConfig)
  ├─ new GameStateController(_gameStateChangedEvent)     → CurrentState = Playing
  ├─ подписка на GameStateEvent и опциональный GameStateRequestEvent
  ├─ EndScreenView.Bind(_gameStateChangedEvent)          (опционально)
  └─ OnGameStateChanged → Time.timeScale = Playing ? 1 : 0
        │
GameBootstrapper.OnDestroy()
  ├─ отписки от обоих каналов, EndScreenView.Dispose()
  ├─ _gameState = null
  ├─ Time.timeScale = 1f
  └─ GameLog.Configure(null)
```

`DontDestroyOnLoad` нет: бустрап сцен-локальный, в каждой сцене свой. Между сценами состояние передаётся через SO-ассеты, а не через сохранение объекта.

## 3. Состояния и правила переходов
`GameStateController` — обычный C#-класс (не `MonoBehaviour`), поэтому тестируется в EditMode. Все переходы идут через один метод `TrySetState(nextState)`, который возвращает `bool`.

| Из | В | Результат |
| :--- | :--- | :--- |
| `Playing` | `Paused` / `Won` / `Lost` | разрешено, событие поднимается |
| `Paused` | `Playing` | разрешено, событие поднимается |
| `Won` / `Lost` | `Playing` | разрешено (рестарт), событие поднимается |
| любое | то же самое | `false`, событие **не** поднимается |
| `Won` ↔ `Lost` | — | `false` + `GameLog.Error` |
| `Won` / `Lost` | `Paused` | `false` + `GameLog.Error` |
| `Paused` | `Won` / `Lost` | `false` + `GameLog.Error` |

Свойства для чтения: `CurrentState`, `IsGameplayActive` (только `Playing`), `IsPaused`. Передав `null` вместо `GameStateEvent` в конструктор, получите `ArgumentNullException` — это осознанный fail-fast, а не баг.

## 4. Как пользоваться из других модулей
- **Логирование:** `GameLog.Info(LogCategory.Grid, "...")`, `GameLog.Warn(...)`, `GameLog.Error(...)`.
  - `Info` **фильтруется** `DebugLogConfig` и вырезается из релизной сборки целиком (компилируется только в Editor и development-билде).
  - `Warn` и `Error` не глушатся фильтром никогда. Параметр категории у них принимается для единообразия сигнатур, но фильтр к нему не применяется.
  - Отключить шум модуля — снять галочку категории в `DebugLogConfig.asset`, код менять не нужно.
- **Реакция на смену состояния:** подписаться на SO-ассет `GameStateChanged.asset` (`GameStateEvent`, событие `Raised` с аргументом `GameState`), а не искать бустрап по сцене. Подписка обязана иметь симметричную отписку (`OnDisable` / `OnDestroy`).
- **Свои SO-события:** наследуйтесь от `GameEvent` или `GameEvent<T>`; конкретные каналы заводите только тогда, когда фича реально их требует, а не заранее.
- **Смена состояния (`Paused` / `Won` / `Lost`):** не трогайте `GameStateEvent` напрямую — поднимите `GameStateRequestEvent` (`ScriptableObjects/Events/GameStateRequest.asset`) с нужным `GameState`. `GameBootstrapper` применяет запрос через единственный `GameStateController.TrySetState`, поэтому недопустимые переходы (`Won → Paused` и т. п.) отклоняются с `GameLog.Error`. Не создавайте второй `GameStateController` и не подменяйте событие вручную.

## 5. SO-ассеты и подключение в сцене
| Ассет | Тип | Роль |
| :--- | :--- | :--- |
| `ScriptableObjects/Events/GameStateChanged.asset` | `GameStateEvent` | канал смены состояния, на него подписываются UI и геймплей |
| `ScriptableObjects/Events/GameStateRequest.asset` | `GameStateRequestEvent` | запрос смены состояния от UI (пауза/продолжить) |
| `ScriptableObjects/Configs/DebugLogConfig.asset` | `DebugLogConfig` | галочки категорий логирования |

Все три ассета — **общие** для всех сцен, дубликаты не создавайте: ссылайтесь на них же.

В `Scenes/SampleScene.unity` и `Scenes/TestScenes/Alexey.unity` лежит корневой объект `GameBootstrapper` (scale `1,1,1`), в котором оба поля заполнены этими ассетами. Если поле пустое — в консоли будет `GameLog.Error`, а компонент сам выключится; это ожидаемое поведение, а не повод искать обходной путь.

Личные тестовые сцены: **не наследуйтесь от `GameBootstrapper`**. Когда в него начнут вписывать фичевые системы, добавьте в свою сцену отдельный минимальный бустрап, иначе потащите в тест чужие зависимости.

Главная сцена `Scenes/Main.unity` собирается из `Alexey2` пунктом `Hackathon/Scenes/Main - Build Main Scene` (`Editor/MainSceneSetup.cs`): он копирует сцену, применяет `MainGridConfig` к `GridBootstrapper` и `GridDebugView`, заполняет `_startingBuildings`, маркеры армии и `MainWavesConfig` и ставит сцену индексом 0 в Build Settings. Повторный запуск идемпотентен.

## 6. Отложено на потом
Геймплейные тики внутри бустрапа (их ведут scene-local бустрапперы), `InputReader` и action maps, загрузка сцен и `MainMenu`, главное меню и настройки, звук, сетка (`Grid/` — отдельный план). Пауза, HUD волн и экран победы/поражения реализованы: см. `Docs/UI_GUIDE.md`.
