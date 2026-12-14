using System;
using Hackathon.Combat;
using NUnit.Framework;

namespace Hackathon.Tests.EditMode
{
    public sealed class BattleOutcomeTests
    {
        [Test]
        public void Evaluate_TownHallDestroyed_TakesPrecedenceOverEveryVictoryCondition()
        {
            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                hasWaves: true,
                wavesFinished: true,
                liveEnemies: 0,
                liveAllies: 1,
                townHallDestroyed: true);

            Assert.That(
                outcome,
                Is.EqualTo(BattleOutcome.Defeat),
                "Town hall destruction must produce Defeat even when every victory condition also holds.");
        }

        [Test]
        public void Evaluate_WithoutWaves_ReturnsNoneEvenWhenTheOtherVictoryConditionsHold()
        {
            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                hasWaves: false,
                wavesFinished: true,
                liveEnemies: 0,
                liveAllies: 1,
                townHallDestroyed: false);

            Assert.That(
                outcome,
                Is.EqualTo(BattleOutcome.None),
                "A sandbox without a wave config must never win, even after a finished-wave signal.");
        }

        [Test]
        public void Evaluate_UnfinishedWaves_ReturnsNoneBeforeTheBattleCanWin()
        {
            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                hasWaves: true,
                wavesFinished: false,
                liveEnemies: 0,
                liveAllies: 1,
                townHallDestroyed: false);

            Assert.That(
                outcome,
                Is.EqualTo(BattleOutcome.None),
                "Future waves prevent Victory while wavesFinished is false.");
        }

        [Test]
        public void Evaluate_LiveEnemiesRemain_ReturnsNoneEvenWhenWavesAreFinished()
        {
            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                hasWaves: true,
                wavesFinished: true,
                liveEnemies: 1,
                liveAllies: 1,
                townHallDestroyed: false);

            Assert.That(
                outcome,
                Is.EqualTo(BattleOutcome.None),
                "Victory requires zero live enemies after all waves have been sent.");
        }

        [Test]
        public void Evaluate_FinishedWavesWithNoLiveEnemiesAndAtLeastOneLiveAlly_ReturnsVictory()
        {
            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                hasWaves: true,
                wavesFinished: true,
                liveEnemies: 0,
                liveAllies: 1,
                townHallDestroyed: false);

            Assert.That(
                outcome,
                Is.EqualTo(BattleOutcome.Victory),
                "A configured battle wins only when waves are finished, enemies are gone, and an ally survives.");
        }

        [Test]
        public void Evaluate_FinishedWavesWithNoLiveEnemiesAndNoLiveAllies_ReturnsNoneRatherThanMutualAnnihilationDefeat()
        {
            BattleOutcome outcome = BattleOutcomeEvaluator.Evaluate(
                hasWaves: true,
                wavesFinished: true,
                liveEnemies: 0,
                liveAllies: 0,
                townHallDestroyed: false);

            Assert.That(
                outcome,
                Is.EqualTo(BattleOutcome.None),
                "Mutual annihilation is not Defeat; only town hall destruction can produce Defeat.");
        }

        [Test]
        public void Evaluate_NegativeLiveEnemies_ThrowsAndNamesTheLiveEnemiesParameter()
        {
            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
                () => BattleOutcomeEvaluator.Evaluate(
                    hasWaves: true,
                    wavesFinished: true,
                    liveEnemies: -1,
                    liveAllies: 1,
                    townHallDestroyed: false),
                "Negative liveEnemies must be rejected as an out-of-range count.");

            Assert.That(
                exception.ParamName,
                Is.EqualTo("liveEnemies"),
                "The exception must identify liveEnemies as the invalid parameter.");
        }

        [Test]
        public void Evaluate_NegativeLiveAllies_ThrowsAndNamesTheLiveAlliesParameter()
        {
            ArgumentOutOfRangeException exception = Assert.Throws<ArgumentOutOfRangeException>(
                () => BattleOutcomeEvaluator.Evaluate(
                    hasWaves: true,
                    wavesFinished: true,
                    liveEnemies: 0,
                    liveAllies: -1,
                    townHallDestroyed: false),
                "Negative liveAllies must be rejected as an out-of-range count.");

            Assert.That(
                exception.ParamName,
                Is.EqualTo("liveAllies"),
                "The exception must identify liveAllies as the invalid parameter.");
        }
    }
}
