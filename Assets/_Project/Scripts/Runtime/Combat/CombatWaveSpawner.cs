using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Combat
{
    // Волны врагов (чистый C#): отсчитывает время до первой волны и между волнами и раскладывает врагов
    // каждой волны по клеткам края карты. Спавн самих юнитов — у вызывающего: спавнер отдаёт точки и тип,
    // поэтому таймеры и раскладка тестируются без сцены.
    //
    // Распределение: волна делится на четыре стороны края. Каждая сторона получает свою долю (поровну,
    // остаток — по кругу следующей стороне), враги идут по сторонам по очереди и разносятся по свободным
    // клеткам стороны через равные промежутки. Доля стороны, где свободных клеток нет, переходит остальным.
    // Поэтому волна всегда появляется со всех доступных сторон, а не одним углом.
    public sealed class CombatWaveSpawner
    {
        private const int SidesCount = 4;

        private readonly CombatWaveConfig _config;
        private readonly Func<Vector2Int, bool> _canSpawnAt;
        private readonly List<SpawningEnemy> _queue = new List<SpawningEnemy>();
        private readonly List<Vector2Int> _plan = new List<Vector2Int>(); // клетки волны по порядку выдачи
        private readonly List<Vector2Int>[] _sides = new List<Vector2Int>[SidesCount];
        private float _timer;
        private int _sentWaves;
        private int _taken; // сколько врагов текущей волны уже выдано
        private int _armedWave = -1; // волна, для которой уже набраны клетки (−1 — волна не подготовлена)

        // config — настройка волн; canSpawnAt — свободна ли клетка для спавна (клетку могут занять стена,
        // постройка или уже появившийся враг — ответ уточняется на каждой волне).
        public CombatWaveSpawner(CombatWaveConfig config, Func<Vector2Int, bool> canSpawnAt)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _canSpawnAt = canSpawnAt ?? throw new ArgumentNullException(nameof(canSpawnAt));

            if (!config.TryValidate(out string error))
            {
                throw new ArgumentException(error, nameof(config));
            }

            for (int i = 0; i < SidesCount; i++)
            {
                _sides[i] = new List<Vector2Int>();
            }

            _timer = config.TimeToFirstWave;
        }

        // Сколько волн уже выпущено.
        public int SentWaves => _sentWaves;

        // Общее количество волн в настройке.
        public int TotalWaves => _config.Waves.Count;

        // Номер отображаемой волны: до первой показывается первая, после последней — последняя.
        public int CurrentWave => TotalWaves <= 0 ? 0 : Mathf.Clamp(Mathf.Max(1, _sentWaves), 1, TotalWaves);

        // Сколько врагов входит в отображаемую волну.
        public int CurrentWaveEnemyCount => TotalWaves <= 0 ? 0 : _config.Waves[CurrentWave - 1].Count;

        // Все волны выпущены и отданы: больше ничего не произойдёт.
        public bool IsFinished => _config.IsFinished(_sentWaves);

        // Время до следующей волны в секундах: до первой — TimeToFirstWave, дальше — IntervalBetweenWaves.
        public float SecondsToNextWave => IsFinished ? 0f : Mathf.Max(0f, _timer);

        // Пропуск ожидания до следующей волны.
        public bool CanSkip => !IsFinished && _timer > 0f;

        public bool SkipDelay()
        {
            if (!CanSkip)
            {
                return false;
            }

            _timer = 0f;
            return true;
        }

        // Шаг таймера. true — в этом шаге пришла волна, и её врагов нужно выпустить. Нулевой шаг разрешён:
        // при TimeToFirstWave = 0 волна приходит сразу.
        public bool Tick(float deltaTime)
        {
            if (IsFinished || !(deltaTime >= 0f) || float.IsInfinity(deltaTime))
            {
                return false;
            }

            _timer -= deltaTime;
            return _timer <= 0f;
        }

        // Подготовка следующей волны: набирает свободные клетки края и раскладывает по ним состав волны.
        // sides — четыре списка клеток края (верх, право, низ, лево) по кругу. false — свободных клеток нет;
        // волна не теряется, вызывающий повторит попытку на следующем шаге.
        public bool TryArmNextWave(IReadOnlyList<Vector2Int>[] sides)
        {
            if (sides == null)
            {
                throw new ArgumentNullException(nameof(sides));
            }

            if (sides.Length != SidesCount)
            {
                throw new ArgumentException($"Exactly {SidesCount} sides are expected (got {sides.Length}).", nameof(sides));
            }

            if (IsFinished)
            {
                return false;
            }

            int waveIndex = _sentWaves;
            if (_armedWave != waveIndex)
            {
                BuildQueue(waveIndex);
                _armedWave = waveIndex;
                _taken = 0;
            }

            CollectCells(sides);
            BuildPlan();
            return _plan.Count > 0;
        }

        // Забирает следующего врага на следующей клетке раскладки. Волна заканчивается — она считается
        // выпущенной, таймер перезаряжается на перерыв между волнами. false — волна не подготовлена.
        public bool TryTakeNextEnemy(out CombatUnitConfig config, out Vector2Int cell)
        {
            config = null;
            cell = default;
            if (_armedWave != _sentWaves || _queue.Count == 0 || _taken >= _plan.Count)
            {
                return false;
            }

            SpawningEnemy enemy = _queue[_queue.Count - 1];
            _queue.RemoveAt(_queue.Count - 1);
            cell = _plan[_taken];
            config = enemy.Config;
            _taken++;

            if (_queue.Count == 0)
            {
                _sentWaves++;
                _armedWave = -1;
                _taken = 0;
                _timer = _config.IntervalBetweenWaves;
                _plan.Clear();
            }

            return true;
        }

        // Клетка внешнего кольца карты: кольцо начинается на глубине пояса спавна, но не глубже половины карты.
        // Верхний ряд идёт слева направо, правый столбец сверху вниз, нижний ряд справа налево, левый столбец
        // снизу вверх; углы входят один раз.
        public static void BuildPerimeterSides(int width, int height, int spawnBorderWidth, List<Vector2Int>[] sides)
        {
            if (sides == null)
            {
                throw new ArgumentNullException(nameof(sides));
            }

            if (sides.Length != SidesCount)
            {
                throw new ArgumentException($"Exactly {SidesCount} sides are expected (got {sides.Length}).", nameof(sides));
            }

            for (int i = 0; i < SidesCount; i++)
            {
                sides[i].Clear();
            }

            if (width < 3 || height < 3)
            {
                return;
            }

            int ring = Mathf.Max(1, spawnBorderWidth);
            int maxRing = (Mathf.Min(width, height) - 1) / 2;
            if (ring > maxRing)
            {
                ring = Mathf.Max(1, maxRing);
            }

            int left = ring - 1;
            int top = ring - 1;
            int right = width - ring;
            int bottom = height - ring;
            for (int x = left; x <= right; x++)
            {
                sides[0].Add(new Vector2Int(x, top)); // верх
            }

            for (int y = top + 1; y <= bottom; y++)
            {
                sides[1].Add(new Vector2Int(right, y)); // право
            }

            for (int x = right - 1; x >= left; x--)
            {
                sides[2].Add(new Vector2Int(x, bottom)); // низ
            }

            for (int y = bottom - 1; y > top; y--)
            {
                sides[3].Add(new Vector2Int(left, y)); // лево
            }
        }

        // То же кольцо одним списком по кругу: верх, право, низ, лево.
        public static void BuildPerimeterCells(int width, int height, int spawnBorderWidth, List<Vector2Int> cells)
        {
            if (cells == null)
            {
                throw new ArgumentNullException(nameof(cells));
            }

            var sides = new List<Vector2Int>[SidesCount];
            for (int i = 0; i < SidesCount; i++)
            {
                sides[i] = new List<Vector2Int>();
            }

            BuildPerimeterSides(width, height, spawnBorderWidth, sides);
            cells.Clear();
            for (int i = 0; i < SidesCount; i++)
            {
                cells.AddRange(sides[i]);
            }
        }

        // Очередь состава волны в обратном порядке (забираем с конца) — по типу подряд.
        private void BuildQueue(int waveIndex)
        {
            _queue.Clear();
            IReadOnlyList<CombatWaveConfig.WaveEnemy> enemies = _config.Waves[waveIndex].Enemies;
            for (int entry = enemies.Count - 1; entry >= 0; entry--)
            {
                CombatWaveConfig.WaveEnemy waveEnemy = enemies[entry];
                for (int i = 0; i < waveEnemy.Count; i++)
                {
                    _queue.Add(new SpawningEnemy(waveEnemy.UnitConfig));
                }
            }
        }

        // Свободные клетки по сторонам: занятые (стена, постройка, только что появившийся враг) выпадают.
        private void CollectCells(IReadOnlyList<Vector2Int>[] sides)
        {
            for (int i = 0; i < SidesCount; i++)
            {
                _sides[i].Clear();
                IReadOnlyList<Vector2Int> cells = sides[i] ?? Array.Empty<Vector2Int>();
                for (int c = 0; c < cells.Count; c++)
                {
                    if (_canSpawnAt(cells[c]))
                    {
                        _sides[i].Add(cells[c]);
                    }
                }
            }
        }

        // Раскладка врагов по клеткам: доля каждой стороны (поровну, остаток — по кругу со следующей стороны,
        // чтобы раз за разом стороны чередовались), внутри стороны — через равные промежутки. Стороны без
        // свободных клеток в дележе не участвуют. Порядок выдачи чередует стороны, поэтому волна появляется
        // со всех доступных сторон сразу.
        private void BuildPlan()
        {
            _plan.Clear();

            var active = new List<int>(SidesCount);
            for (int i = 0; i < SidesCount; i++)
            {
                if (_sides[i].Count > 0)
                {
                    active.Add(i);
                }
            }

            int enemies = _queue.Count;
            int activeCount = active.Count;
            if (activeCount == 0 || enemies == 0)
            {
                return;
            }

            var quota = new int[SidesCount];
            int baseQuota = enemies / activeCount;
            int remainder = enemies % activeCount;
            int offset = _sentWaves % activeCount; // остаток каждый раз начинается со следующей стороны
            for (int k = 0; k < activeCount; k++)
            {
                quota[active[k]] = baseQuota + (k >= offset && k < offset + remainder ? 1 : 0);
            }

            int longest = (enemies + activeCount - 1) / activeCount;
            for (int round = 0; round < longest; round++)
            {
                for (int k = 0; k < activeCount; k++)
                {
                    int side = active[k];
                    if (round >= quota[side])
                    {
                        continue;
                    }

                    // враг j из q по этой стороне — на клетку j · клеток / q: равные промежутки вдоль стороны
                    int cellIndex = round * _sides[side].Count / quota[side];
                    if (cellIndex >= _sides[side].Count)
                    {
                        cellIndex = _sides[side].Count - 1;
                    }

                    _plan.Add(_sides[side][cellIndex]);
                }
            }
        }

        private readonly struct SpawningEnemy
        {
            public SpawningEnemy(CombatUnitConfig config)
            {
                Config = config;
            }

            public CombatUnitConfig Config { get; }
        }
    }
}
