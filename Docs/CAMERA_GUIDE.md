# Camera Guide — Краткий гид по камере

> **Статус:** Реализовано; компиляция 0/0, EditMode 793/793, из них 88 — камера (`CameraConfigTests` 29, `CameraRigTests` 53, `CameraDragGestureTests` 6). Камера подключена в `TestScenes/Alexey.unity`, `TestScenes/MaksimScene.unity` и `TestScenes/Alexey2.unity`; Play-смоук не входил в приёмку (решение Алексея, 2026-12-13). Решение: `Docs/local/decisions.md` (D-024). Сетка — `Docs/GRID_GUIDE.md`, постройки — `Docs/BUILDINGS_GUIDE.md`.

Краткая памятка для команды и агентов о том, как устроена орбитальная RTS-камера (`Hackathon.CameraControl`) и где она подключается.

## 1. За что отвечает камера (и за что нет)
- **Отвечает за:** модель орбитальной RTS-камеры — сглаживание фокуса, yaw и дистанции; наклон, зависящий от дистанции; ограничение фокуса границами мира; классификацию нажатия ПКМ как короткого клика или перетаскивания по земле; валидируемый конфиг `CameraConfig` на базе `ScriptableObject`.
- **Не отвечает за:** UI (чистые C#-классы не ссылаются на `EventSystem`; проверка наведения указателя на UI есть только в `CameraController`); столкновения со стенами и постройками; зум в точку под курсором; экран настроек чувствительности; кинематографические эффекты; редактирование общего `Assets/InputSystem_Actions.inputactions`; подключение в `SampleScene.unity` и личные сцены участников — владельцы подключают `_cameraConfig` самостоятельно.

## 2. Файлы и слои
```text
Assets/_Project/Scripts/Runtime/CameraControl/
├── CameraPose.cs — позиция и поворот камеры в мировых координатах
├── CameraDragGesture.cs — классификация нажатия ПКМ как клика или перетаскивания
├── CameraRig.cs — чистая модель орбитальной камеры и её сглаженной позы
├── CameraConfig.cs — настройки камеры и их валидация в ScriptableObject
└── CameraController.cs — адаптер ввода и применение позы к камере

Assets/_Project/Scripts/Tests/EditMode/
├── CameraConfigTests.cs — EditMode-тесты конфигурации камеры
├── CameraRigTests.cs — EditMode-тесты модели камеры
└── CameraDragGestureTests.cs — EditMode-тесты классификации жеста

Assets/_Project/ScriptableObjects/Configs/DefaultCameraConfig.asset — конфиг камеры по умолчанию
Assets/_Project/Scripts/Runtime/Grid/GridBootstrapper.cs — подключение камеры в сетке
```
Чистая C#-логика модели и жеста находится в `CameraPose`, `CameraDragGesture` и `CameraRig`; `CameraConfig` хранит настройки как `ScriptableObject`, а единственный `MonoBehaviour`-адаптер — `CameraController`.

## 3. `CameraConfig` — настройки и валидация

`CameraConfig` хранит параметры движения, поворота, зума и наклона камеры.

| Поле | Смысл |
| :--- | :--- |
| `_minMoveSpeed` | Минимальная скорость движения камеры |
| `_maxMoveSpeed` | Максимальная скорость движения камеры |
| `_moveSmoothSharpness` | Резкость сглаживания перемещения |
| `_dragDeadzonePixels` | Порог в пикселях для различения клика и перетаскивания ПКМ |
| `_boundsMargin` | Отступ границ движения камеры |
| `_edgeScrollEnabled` | Включает или выключает прокрутку у края экрана |
| `_edgeScrollBorderPixels` | Ширина краевой полосы прокрутки в пикселях |
| `_edgeScrollSpeedMultiplier` | Множитель скорости прокрутки у края |
| `_yawKeySpeed` | Скорость поворота yaw с клавиатуры |
| `_mouseYawSensitivity` | Чувствительность поворота yaw мышью |
| `_yawSmoothSharpness` | Резкость сглаживания yaw |
| `_minDistance` | Минимальная дистанция камеры |
| `_maxDistance` | Максимальная дистанция камеры |
| `_zoomKeySpeedFraction` | Доля дистанции для скорости зума с клавиатуры |
| `_wheelZoomStepFraction` | Доля дистанции для шага зума колёсиком |
| `_zoomSmoothSharpness` | Резкость сглаживания зума |
| `_minPitchDegrees` | Минимальный наклон камеры в градусах |
| `_maxPitchDegrees` | Максимальный наклон камеры в градусах |

`TryValidate(out string error)` проверяет конечность всех числовых полей, затем диапазоны: `_minMoveSpeed`, `_moveSmoothSharpness`, `_edgeScrollBorderPixels`, `_yawSmoothSharpness`, `_minDistance`, `_zoomSmoothSharpness` и `_minPitchDegrees` должны быть положительными; `_maxMoveSpeed` не меньше `_minMoveSpeed`, `_maxDistance` не меньше `_minDistance`, `_maxPitchDegrees` не меньше `_minPitchDegrees` и меньше 89; `_dragDeadzonePixels`, `_edgeScrollSpeedMultiplier`, `_yawKeySpeed`, `_mouseYawSensitivity` и `_zoomKeySpeedFraction` неотрицательны; `_wheelZoomStepFraction` в диапазоне `[0, 1)`. Для `_boundsMargin` проверяется только конечность. При первой ошибке метод возвращает `false` с описанием в `error`; при успехе — `true` и `error = null`. `TryValidateDragDeadzoneMatches(float consumerThreshold, string consumerName, out string error)` сравнивает `_dragDeadzonePixels` с переданным порогом на точное равенство: совпадение даёт `true` и `error = null`, несовпадение — `false` и текст ошибки. Вызывает их `GridBootstrapper.Awake`: `TryValidate` — при сборке систем, до создания зависимых объектов, с fail-fast по тексту ошибки.

`GridSelectionView` и `BuildingPlacementView` объявляют `public const float ClearClickMaxPixels = 5f`. Обе вью считают ПКМ коротким кликом, если квадрат перемещения указателя не больше квадрата этого порога: первая снимает выбор, вторая выходит из режима постройки. Это значение должно совпадать с `_dragDeadzonePixels`: комментарий `CameraConfig` описывает клик камеры до порога и перетаскивание после него. `TryValidateDragDeadzoneMatches` позволяет проверить совпадение переданного порога с камерным и возвращает результат проверки вместе с ошибкой. Вызывает его `GridBootstrapper.Awake` — по разу на каждую вью, передавая её константу и имя; при расхождении сцена падает до запуска.

Значения `Assets/_Project/ScriptableObjects/Configs/DefaultCameraConfig.asset`:

| Поле | Значение |
| :--- | :--- |
| `_minMoveSpeed` | 18 |
| `_maxMoveSpeed` | 85 |
| `_moveSmoothSharpness` | 14 |
| `_dragDeadzonePixels` | 5 |
| `_boundsMargin` | 0 |
| `_edgeScrollEnabled` | 1 |
| `_edgeScrollBorderPixels` | 16 |
| `_edgeScrollSpeedMultiplier` | 1 |
| `_yawKeySpeed` | 100 |
| `_mouseYawSensitivity` | 0.25 |
| `_yawSmoothSharpness` | 16 |
| `_minDistance` | 9 |
| `_maxDistance` | 220 |
| `_zoomKeySpeedFraction` | 1.2 |
| `_wheelZoomStepFraction` | 0.15 |
| `_zoomSmoothSharpness` | 12 |
| `_minPitchDegrees` | 42 |
| `_maxPitchDegrees` | 62 |

`CameraConfigTests` — 29 тестов.

## 4. `CameraRig` — модель и управление

### Модель

`CameraRig` хранит текущие и целевые значения состояния:

| Свойство | Смысл |
| :--- | :--- |
| `Focus` / `TargetFocus` | Текущий и целевой фокус в плоскости XZ (`Vector2`: X и Z). |
| `Yaw` / `TargetYaw` | Текущий и целевой угол поворота в градусах. Значения не заворачиваются в диапазон 0–360°: `Tick` напрямую сглаживает их через `Mathf.Lerp`, без скачка на границе полного оборота. |
| `Distance` / `TargetDistance` | Текущая и целевая дистанция камеры до фокуса. |
| `CurrentPose` | Вычисленная текущая поза: мировая позиция камеры и поворот. |
| `CameraPose` | Неизменяемая структура с `Position` (`Vector3`) и `Rotation` (`Quaternion`). |

`CurrentPose` строит позицию от фокуса на плоскости Y = 0, направления взгляда, `Yaw`, `PitchDegrees` и `Distance`; поворот задаётся углами pitch и yaw. `Tick(float deltaTime)` сглаживает `Focus`, `Yaw` и `Distance` к их целевым значениям с `Mathf.Lerp`. Коэффициенты сглаживания рассчитываются из соответствующих `MoveSmoothSharpness`, `YawSmoothSharpness` и `ZoomSmoothSharpness` конфига и `deltaTime`; для шага используется не более `0.1` секунды. Метод возвращает обновлённый `CurrentPose` (при некорректном или неположительном `deltaTime` — текущую позу без обновления).

`PitchDegrees` вычисляется линейной интерполяцией от `_minPitchDegrees` к `_maxPitchDegrees` с коэффициентом `Mathf.InverseLerp(_minDistance, _maxDistance, Distance)`: наклон зависит от текущей дистанции, а не от целевой.

В конструктор передаётся `Rect worldBounds`. Фокус клампится относительно центра прямоугольника; его половинный размер увеличивается на `_boundsMargin` по X и Z, поэтому положительный отступ расширяет допустимую область фокуса. Если хотя бы одна полученная полуось не положительна, обе полуоси клампа становятся нулевыми.

| Метод | Действие |
| :--- | :--- |
| `AddPanInput(Vector2 localInput, float deltaTime)` | Переводит локальный ввод в движение по XZ относительно текущего yaw и сдвигает `TargetFocus` с учётом скорости движения и времени. |
| `AddWorldPanDelta(Vector2 worldDeltaXZ)` | Применяет мировой сдвиг XZ к `TargetFocus` и сразу к `Focus`. |
| `AddYawInput(float direction, float deltaTime)` | Добавляет к `TargetYaw` поворот по направлению ввода за время шага. |
| `AddYawDeltaDegrees(float deltaDegrees)` | Добавляет заданный угол в градусах к `TargetYaw`. |
| `AddZoomKeyInput(float direction, float deltaTime)` | Экспоненциально меняет `TargetDistance` по направлению и времени ввода, затем ограничивает её диапазоном дистанции конфига. |
| `AddZoomWheelSteps(float steps)` | Меняет `TargetDistance` по числу шагов колёсика и ограничивает её диапазоном конфига. |

`ComputeEdgeScrollInput(mousePosition, screenSize, borderPixels)` возвращает вектор направления прокрутки по близости указателя к краям экрана; недопустимые параметры или указатель вне экрана дают нулевой вектор, а длина результата свыше единицы нормализуется. Помощник преобразует положение мыши у границы в ввод для краевой прокрутки.

`TryExtractInitialRigState(position, rotation, out focus, out yaw, out distance)` восстанавливает начальный фокус, yaw и дистанцию из позы камеры в сцене: луч вперёд пересекается с плоскостью Y = 0, точка пересечения даёт XZ-фокус, направление — yaw, а параметр пересечения — дистанцию. Метод возвращает `false`, если поза недопустима или луч не даёт допустимого пересечения.

| Набор тестов | Количество |
| :--- | :--- |
| `CameraRigTests` | 53 теста |

### Управление

| Ввод | Метод `CameraRig` и направление |
| :--- | :--- |
| `WASD` | `AddPanInput`: X — `D − A`, Y — `W − S`. |
| `Q` / `E` | `AddYawInput`: `Q` задаёт −1, `E` — +1. |
| `R` / `F` | `AddZoomKeyInput`: `R` задаёт +1, `F` — −1. |
| ПКМ-драг | `AddWorldPanDelta`: экранный сегмент проецируется на землю, применяется разность `fromHit − toHit` по XZ. |
| СКМ | `AddYawDeltaDegrees`: горизонтальный сдвиг мыши, умноженный на `_config.MouseYawSensitivity`. |
| Колесо | `AddZoomWheelSteps`: знак шага задаётся `mouse.scroll.ReadValue().y`. |
| Краевая прокрутка | `ComputeEdgeScrollInput` с множителем скорости добавляется к `pan`, который передаётся в `AddPanInput`. |

`CameraController` передаёт порог `_config.DragDeadzonePixels` в `CameraDragGesture.TryGetDragSegment` (поле конфига — `_dragDeadzonePixels`). Пока указатель не вышел за порог от точки нажатия ПКМ, метод возвращает `false`. При выходе он возвращает `true` и экранные позиции `previous`/`current`; первый сегмент имеет одинаковые концы, а дальнейшие сегменты описывают перемещение. Камера проецирует сегмент на плоскость земли и сдвигает фокус только после начала драг-жеста.

В `CameraController.Tick()` указатель над UI проверяется выражением `EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()`. Над UI не начинаются новые жесты: нажатия ПКМ и СКМ не запускают драг или орбиту, колесо игнорируется. Уже запущенные драг и орбита продолжают обрабатываться над UI. Проверка находится в `CameraController`; `CameraDragGesture` не ссылается на `EventSystem`. `IsPointerOverGameObject()` обновляется в `EventSystem` и в кадре нажатия может отставать на кадр — известное поведение Unity (см. `Docs/UI_GUIDE.md`).

`CameraDragGestureTests` — 6 тестов.

## 5. Сцена и проводка

В `Assets/_Project/Scenes/TestScenes/Alexey.unity` корневой `GridView` содержит `GridBootstrapper`, а корневой `MainCamera` — компоненты `Camera` и `CameraController`. За подключение камеры в `GridBootstrapper` отвечают сериализованные поля `_camera` (`Camera`), `_cameraController` (`CameraController`) и `_cameraConfig` (`CameraConfig`, назначен `DefaultCameraConfig.asset`). Камера подключена только в этой тестовой сцене; `SampleScene.unity` и сцены участников не менялись.

В `GridBootstrapper.Awake` проверяются ссылки `_camera`, `_cameraController` и `_cameraConfig`, затем вызываются `_cameraConfig.TryValidate` и две проверки `TryValidateDragDeadzoneMatches` — для `GridSelectionView` и `BuildingPlacementView`. При ошибке валидации вызывается `FailValidation`. После проверок камера инициализируется с границами мира сетки:

```csharp
_cameraController.Initialize(
    _camera,
    _cameraConfig,
    new Rect(-_grid.WorldWidth * 0.5f, -_grid.WorldHeight * 0.5f, _grid.WorldWidth, _grid.WorldHeight));
```

`GridBootstrapper.Update` вызывает `_cameraController.Tick()`, а `GridBootstrapper.OnDestroy` — `_cameraController.Dispose()`.

При запуске со штатным `DefaultCameraConfig.asset` стартовая поза: позиция `(0, 96.368, -73.5745)`, наклон `52.6392°`, фокус `(0, 0)`, дистанция `121.2436`. Поза получена прогоном настоящего `CameraRig` с этим конфигом в edit-mode через Unity MCP 2026-12-13.

| Набор тестов | Количество |
| :--- | :--- |
| `CameraConfigTests` | 29 |
| `CameraRigTests` | 53 |
| `CameraDragGestureTests` | 6 |
| **Всего** | **88** |

## 6. Отложено на потом
Подключение камеры в `SampleScene.unity` и `Ivan.unity` (владельцы подключают `_cameraConfig` сами), зум в точку под курсором, столкновения камеры со стенами и постройками, экран настроек чувствительности, кинематографические эффекты, горячая клавиша полёта к фокусу и правки общего `Assets/InputSystem_Actions.inputactions`.
