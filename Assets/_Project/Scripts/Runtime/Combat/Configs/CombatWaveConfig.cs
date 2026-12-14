using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hackathon.Combat
{
    // Настройка волн врагов: сколько ждать до первой волны, сколько между волнами и из кого состоит каждая
    // волна. Волны конечны: после последней спавн заканчивается. Враги появляются на краях карты
    // (пояс спавна сетки) равномерно со всех четырёх сторон и идут к ратуше.
    [CreateAssetMenu(menuName = "Hackathon/Combat/Wave Config", fileName = "EnemyWavesConfig")]
    public sealed class CombatWaveConfig : ScriptableObject
    {
        // сколько врагов считается разумным пределом на волну: защита от опечатки в числе
        public const int MaxEnemiesPerWave = 200;

        [Tooltip("Сколько секунд ждать до первой волны после старта")]
        [SerializeField, Min(0f)] private float _timeToFirstWave = 20f;

        [Tooltip("Сколько секунд ждать между волнами")]
        [SerializeField, Min(0.1f)] private float _intervalBetweenWaves = 30f;

        [Tooltip("Волны по порядку: номер волны и состав — сколько врагов каждого типа")]
        [SerializeField] private Wave[] _waves = Array.Empty<Wave>();

        public float TimeToFirstWave => _timeToFirstWave;

        public float IntervalBetweenWaves => _intervalBetweenWaves;

        public IReadOnlyList<Wave> Waves => _waves ?? Array.Empty<Wave>();

        // true — все волны уже выпущены: спавнер больше ничего не делает.
        public bool IsFinished(int sentWaves) => sentWaves >= Waves.Count;

        // Один вид врагов в волне: конфиг типа и сколько их.
        [Serializable]
        public struct WaveEnemy
        {
            [Tooltip("Тип врага")]
            [SerializeField] private CombatUnitConfig _unitConfig;

            [Tooltip("Сколько врагов этого типа в волне")]
            [SerializeField, Min(1)] private int _count;

            public WaveEnemy(CombatUnitConfig unitConfig, int count)
            {
                _unitConfig = unitConfig;
                _count = count;
            }

            public CombatUnitConfig UnitConfig => _unitConfig;

            public int Count => _count;
        }

        // Одна волна: состав по типам. Число врагов волны — сумма по составу.
        [Serializable]
        public struct Wave
        {
            [Tooltip("Кто и сколько идёт в этой волне")]
            [SerializeField] private WaveEnemy[] _enemies;

            public Wave(WaveEnemy[] enemies)
            {
                _enemies = enemies;
            }

            public IReadOnlyList<WaveEnemy> Enemies => _enemies ?? Array.Empty<WaveEnemy>();

            // Сколько всего врагов в волне.
            public int Count
            {
                get
                {
                    int count = 0;
                    IReadOnlyList<WaveEnemy> enemies = Enemies;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        count += enemies[i].Count;
                    }

                    return count;
                }
            }
        }

        // Проверка конфига целиком: времена, непустой список волн, состав каждой волны.
        // false — в error причина.
        public bool TryValidate(out string error)
        {
            if (!IsNonNegativeFinite(_timeToFirstWave))
            {
                error = $"{nameof(_timeToFirstWave)} must be finite and not negative (got {_timeToFirstWave}).";
                return false;
            }

            if (!IsPositiveFinite(_intervalBetweenWaves))
            {
                error = $"{nameof(_intervalBetweenWaves)} must be finite and positive (got {_intervalBetweenWaves}).";
                return false;
            }

            if (Waves.Count == 0)
            {
                error = "At least one wave is required.";
                return false;
            }

            for (int waveIndex = 0; waveIndex < Waves.Count; waveIndex++)
            {
                Wave wave = Waves[waveIndex];
                IReadOnlyList<WaveEnemy> enemies = wave.Enemies;
                if (enemies.Count == 0)
                {
                    error = $"Wave {waveIndex + 1} has no enemies.";
                    return false;
                }

                var seenTypes = new HashSet<CombatUnitConfig>();
                for (int enemyIndex = 0; enemyIndex < enemies.Count; enemyIndex++)
                {
                    WaveEnemy entry = enemies[enemyIndex];
                    if (entry.UnitConfig == null)
                    {
                        error = $"Wave {waveIndex + 1} entry {enemyIndex + 1} has no unit config.";
                        return false;
                    }

                    if (!entry.UnitConfig.TryValidate(out string configError))
                    {
                        error = $"Wave {waveIndex + 1} entry {enemyIndex + 1}: unit config '{entry.UnitConfig.name}' is invalid: {configError}";
                        return false;
                    }

                    if (entry.Count < 1)
                    {
                        error = $"Wave {waveIndex + 1} entry {enemyIndex + 1} needs at least one enemy (got {entry.Count}).";
                        return false;
                    }

                    if (!seenTypes.Add(entry.UnitConfig))
                    {
                        error = $"Wave {waveIndex + 1} lists '{entry.UnitConfig.name}' twice; add the counts together.";
                        return false;
                    }
                }

                if (wave.Count > MaxEnemiesPerWave)
                {
                    error = $"Wave {waveIndex + 1} has {wave.Count} enemies; the limit is {MaxEnemiesPerWave}.";
                    return false;
                }
            }

            error = null;
            return true;
        }

        private static bool IsPositiveFinite(float value)
        {
            return value > 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsNonNegativeFinite(float value)
        {
            return value >= 0f && !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
