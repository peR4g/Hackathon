# Bootstrap Guide — Краткий гид по бустрапу

> **Статус:** Реализовано и проверено (компиляция + проводка сцен + play-smoke). План внедрения: `Docs/local/core-architecture-plan.md`.

Краткая памятка для команды и агентов о том, как устроен вход в игру (`Hackathon.Core`) и как им пользоваться из других модулей.

## 1. За что отвечает бустрап (и за что нет)
- **Отвечает за:** единственную точку входа в сцену, порядок инициализации, хранение текущего состояния игры (`GameState`), валидацию переходов между состояниями и общий доступ к логированию с фильтром по категориям.
- **Не отвечает за:** паузу как фичу (`Esc`, панель паузы, `Time.timeScale`), ввод, звук, сетку, загрузку сцен и UI-экраны. Геймплейные системы он пока не создаёт и не тикает — это место подготовлено, но пусто.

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
│   └── GameStateEvent.cs        #   конкретный канал GameEvent<GameState>
└── Logging/
    ├── LogCategory.cs           #   [Flags] категории
    ├── DebugLogConfig.cs        #   SO с галочками категорий
    └── GameLog.cs               #   статический логгер
```

Порядок вызовов в сцене — только через `GameBootstrapper`, никакой рассыпанной инициализации:

```text
GameBootstrapper.Awake()
  ├─ ссылки пустые? → GameLog.Error + enabled = false   (сцена живёт без Core, молчаливого дефолта нет)
  ├─ GameLog.Configure(_logConfig)
  └─ new GameStateController(_gameStateChangedEvent)     → CurrentState = Playing
        │
GameBootstrapper.Update()   → гейт по IsGameplayActive  (сейчас пустой, место под будущие тики)
        │
GameBootstrapper.OnDestroy()
  ├─ _gameState = null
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
- **Смена состояния (`Won` / `Lost`):** на сегодня контроллер создаётся внутри `GameBootstrapper` и наружу не отдаётся — это задел под следующий этап. Когда появятся условия победы/поражения, добавьте в `GameBootstrapper` тонкий публичный метод-намерение (`TrySetState`) либо read-only свойство, и вызывайте его из своей системы. Не создавайте второй `GameStateController` и не подменяйте событие вручную.

## 5. SO-ассеты и подключение в сцене
| Ассет | Тип | Роль |
| :--- | :--- | :--- |
| `ScriptableObjects/Events/GameStateChanged.asset` | `GameStateEvent` | канал смены состояния, на него подписываются UI и геймплей |
| `ScriptableObjects/Configs/DebugLogConfig.asset` | `DebugLogConfig` | галочки категорий логирования |

Оба ассета — **общие** для всех сцен, дубликаты не создавайте: ссылайтесь на них же.

В `Scenes/SampleScene.unity` и `Scenes/TestScenes/Alexey.unity` лежит корневой объект `GameBootstrapper` (scale `1,1,1`), в котором оба поля заполнены этими ассетами. Если поле пустое — в консоли будет `GameLog.Error`, а компонент сам выключится; это ожидаемое поведение, а не повод искать обходной путь.

Личные тестовые сцены: **не наследуйтесь от `GameBootstrapper`**. Когда в него начнут вписывать фичевые системы, добавьте в свою сцену отдельный минимальный бустрап, иначе потащите в тест чужие зависимости.

## 6. Отложено на потом
Реальная пауза (`Esc`, UI-панель, `Time.timeScale` — сейчас есть только состояние `Paused` и правила переходов, гейт тиков в `Update` пуст), геймплейные тики внутри бустрапа, `InputReader` и action maps, загрузка сцен и `MainMenu`, UI-экраны (`Hud`, пауза, конец игры), звук, сетка (`Grid/` — отдельный план), а также публичный доступ к `TrySetState` для фич победы/поражения.
