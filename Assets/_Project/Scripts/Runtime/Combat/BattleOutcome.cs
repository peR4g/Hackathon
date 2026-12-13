using System;

namespace Hackathon.Combat
{
    public enum BattleOutcome
    {
        None,
        Victory,
        Defeat
    }

    public static class BattleOutcomeEvaluator
    {
        public static BattleOutcome Evaluate(
            bool hasWaves,
            bool wavesFinished,
            int liveEnemies,
            int liveAllies,
            bool townHallDestroyed)
        {
            if (liveEnemies < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(liveEnemies));
            }

            if (liveAllies < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(liveAllies));
            }

            if (townHallDestroyed)
            {
                return BattleOutcome.Defeat;
            }

            if (!hasWaves || !wavesFinished)
            {
                return BattleOutcome.None;
            }

            if (liveEnemies > 0)
            {
                return BattleOutcome.None;
            }

            return liveAllies > 0 ? BattleOutcome.Victory : BattleOutcome.None;
        }
    }
}
