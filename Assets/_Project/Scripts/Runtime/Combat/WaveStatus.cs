namespace Hackathon.Combat
{
    public readonly struct WaveStatus
    {
        public WaveStatus(
            int currentWave,
            int totalWaves,
            int enemiesInWave,
            int liveEnemies,
            float secondsToNextWave,
            bool canSkip,
            bool isFinished)
        {
            CurrentWave = currentWave;
            TotalWaves = totalWaves;
            EnemiesInWave = enemiesInWave;
            LiveEnemies = liveEnemies;
            SecondsToNextWave = secondsToNextWave;
            CanSkip = canSkip;
            IsFinished = isFinished;
        }

        public int CurrentWave { get; }

        public int TotalWaves { get; }

        public int EnemiesInWave { get; }

        public int LiveEnemies { get; }

        public float SecondsToNextWave { get; }

        public bool CanSkip { get; }

        public bool IsFinished { get; }
    }
}
