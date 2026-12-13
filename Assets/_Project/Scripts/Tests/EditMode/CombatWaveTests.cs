using System;
using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Волны врагов: проверка конфига, таймеры до первой волны и между волнами, раскладка по краям карты
    // (равномерно со всех сторон), конец списка волн. Спавнер чистый — юниты не создаются, клетки края
    // задаём списком.
    public sealed class CombatWaveTests
    {
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();
        private CombatUnitConfig _melee;
        private CombatUnitConfig _archer;

        [SetUp]
        public void SetUp()
        {
            _melee = MakeConfig("Enemy", ranged: false);
            _archer = MakeConfig("EnemyArcher", ranged: true);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (ScriptableObject asset in _created)
            {
                if (asset != null)
                {
                    UnityEngine.Object.DestroyImmediate(asset);
                }
            }

            _created.Clear();
        }

        // ---------- Конфиг: проверка ----------

        [Test]
        public void Validate_CorrectConfig_Passes()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, Wave(10, _melee), Wave(5, _archer, 20, _melee));

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.Waves[1].Count, Is.EqualTo(25), "The wave size is the sum over its types.");
        }

        [Test]
        public void Validate_NoWaves_Fails()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("At least one wave"));
        }

        [Test]
        public void Validate_EmptyWave_Fails()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, new WaveSpec(Array.Empty<int>(), Array.Empty<CombatUnitConfig>()));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("has no enemies"));
        }

        [Test]
        public void Validate_MissingUnitConfig_Fails()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, Wave(5, null));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("has no unit config"));
        }

        [Test]
        public void Validate_ZeroCount_Fails()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, Wave(0, _melee));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("at least one enemy"));
        }

        [Test]
        public void Validate_SameTypeTwiceInAWave_Fails()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, Wave(5, _melee, 5, _melee));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("twice"));
        }

        [Test]
        public void Validate_WaveTooBig_Fails()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, Wave(CombatWaveConfig.MaxEnemiesPerWave + 1, _melee));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("limit"));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Validate_BadTimeToFirstWave_Fails(float value)
        {
            CombatWaveConfig config = MakeConfig(value, 20f, Wave(5, _melee));

            Assert.That(config.TryValidate(out string error), Is.False, value.ToString());
            Assert.That(error, Does.Contain("_timeToFirstWave"));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void Validate_BadInterval_Fails(float value)
        {
            CombatWaveConfig config = MakeConfig(15f, value, Wave(5, _melee));

            Assert.That(config.TryValidate(out string error), Is.False, value.ToString());
            Assert.That(error, Does.Contain("_intervalBetweenWaves"));
        }

        [Test]
        public void Constructor_InvalidConfig_Throws()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f);

            Assert.Throws<ArgumentException>(() => new CombatWaveSpawner(config, _ => true));
        }

        [Test]
        public void Constructor_WithoutArguments_Throws()
        {
            CombatWaveConfig config = MakeConfig(15f, 20f, Wave(5, _melee));

            Assert.Throws<ArgumentNullException>(() => new CombatWaveSpawner(null, _ => true));
            Assert.Throws<ArgumentNullException>(() => new CombatWaveSpawner(config, null));
        }

        // ---------- Таймеры ----------

        [Test]
        public void Tick_BeforeTheFirstWave_FiresOnlyWhenTheDelayElapses()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(10f, 20f, Wave(5, _melee)));

            Assert.That(spawner.Tick(9f), Is.False);

            Assert.That(spawner.Tick(0.5f), Is.False);

            Assert.That(spawner.Tick(0.5f), Is.True, "The first wave comes after TimeToFirstWave.");
            Assert.That(spawner.SentWaves, Is.EqualTo(0), "The wave fires on a tick; releasing its units is the next step.");
        }

        [Test]
        public void Tick_AfterAWave_UsesTheIntervalBetweenWaves()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 30f, Wave(1, _melee), Wave(1, _melee)));
            Assert.That(spawner.Tick(0f), Is.True, "A zero first delay fires immediately.");
            FlushWave(spawner, Sides(4, 4, 1));

            Assert.That(spawner.SecondsToNextWave, Is.EqualTo(30f).Within(0.001f));

            Assert.That(spawner.Tick(29f), Is.False);

            Assert.That(spawner.Tick(1f), Is.True);
        }

        [TestCase(0f)]
        [TestCase(-5f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Tick_BadDelta_DoesNothing(float delta)
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(1f, 2f, Wave(1, _melee)));

            Assert.That(spawner.Tick(delta), Is.False);
            Assert.That(spawner.SecondsToNextWave, Is.EqualTo(1f));
        }

        [Test]
        public void TotalWaves_EqualsTheConfiguredWaveCount()
        {
            CombatWaveConfig config = MakeThreeWaveConfig();
            CombatWaveSpawner spawner = MakeSpawner(config);

            Assert.That(
                spawner.TotalWaves,
                Is.EqualTo(config.Waves.Count),
                "TotalWaves must report the number of waves authored in the config.");
        }

        [Test]
        public void CurrentWave_BeforeTheFirstWave_IsOne()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeThreeWaveConfig());

            Assert.That(
                spawner.CurrentWave,
                Is.EqualTo(1),
                "The HUD must display wave 1 before the first wave has been sent.");
        }

        [Test]
        public void CurrentWave_AfterTheFirstAndSecondWavesAreFlushed_TracksTheDisplayedWave()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeThreeWaveConfig(), sides);

            Assert.That(spawner.Tick(0f), Is.True, "The first wave must become due at its zero initial delay.");
            FlushWave(spawner, sides);
            Assert.That(
                spawner.CurrentWave,
                Is.EqualTo(1),
                "After wave 1 is flushed, the displayed wave remains wave 1 until wave 2 arrives.");

            Assert.That(spawner.Tick(5f), Is.True, "The inter-wave delay must make wave 2 due.");
            FlushWave(spawner, sides);
            Assert.That(
                spawner.CurrentWave,
                Is.EqualTo(2),
                "After wave 2 is flushed, the displayed wave must be wave 2.");
        }

        [Test]
        public void CurrentWave_AfterTheLastWaveIsFlushed_IsClampedToTotalWaves()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeThreeWaveConfig(), sides);

            Assert.That(spawner.Tick(0f), Is.True, "The first wave must become due at its zero initial delay.");
            FlushWave(spawner, sides);
            Assert.That(spawner.Tick(5f), Is.True, "The second wave must become due after its interval.");
            FlushWave(spawner, sides);
            Assert.That(spawner.Tick(5f), Is.True, "The last wave must become due after its interval.");
            FlushWave(spawner, sides);

            Assert.That(
                spawner.CurrentWave,
                Is.EqualTo(spawner.TotalWaves),
                "After the last wave, CurrentWave must stay on the last wave rather than advance to TotalWaves + 1.");
            Assert.That(
                spawner.CurrentWave,
                Is.LessThanOrEqualTo(spawner.TotalWaves),
                "CurrentWave must be clamped and never exceed TotalWaves after completion.");
        }

        [Test]
        public void CurrentWaveEnemyCount_EqualsTheCompositionOfTheDisplayedWave()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeThreeWaveConfig(), sides);

            Assert.That(
                spawner.CurrentWaveEnemyCount,
                Is.EqualTo(2),
                "Before the first wave, the displayed composition must be wave 1's total of 2 enemies.");

            Assert.That(spawner.Tick(0f), Is.True, "The first wave must become due at its zero initial delay.");
            List<Vector2Int> firstWave = FlushWave(spawner, sides);
            Assert.That(
                firstWave,
                Has.Count.EqualTo(2),
                "Flushing wave 1 must release its exact two-enemy composition.");
            Assert.That(
                spawner.CurrentWaveEnemyCount,
                Is.EqualTo(2),
                "Between waves, the displayed composition remains wave 1's total, not its survivor count.");

            Assert.That(spawner.Tick(5f), Is.True, "The inter-wave delay must make wave 2 due.");
            List<Vector2Int> secondWave = FlushWave(spawner, sides);
            Assert.That(
                secondWave,
                Has.Count.EqualTo(5),
                "Flushing wave 2 must release its exact five-enemy composition.");
            Assert.That(
                spawner.CurrentWaveEnemyCount,
                Is.EqualTo(5),
                "After wave 2 arrives, the displayed composition must be wave 2's total.");

            Assert.That(spawner.Tick(5f), Is.True, "The final inter-wave delay must make wave 3 due.");
            List<Vector2Int> lastWave = FlushWave(spawner, sides);
            Assert.That(
                lastWave,
                Has.Count.EqualTo(1),
                "Flushing wave 3 must release its exact one-enemy composition.");
            Assert.That(
                spawner.CurrentWaveEnemyCount,
                Is.EqualTo(1),
                "After the last wave, the displayed composition must remain wave 3's total.");
        }

        [Test]
        public void SecondsToNextWave_WhenTheDueTimerIsNegative_IsClampedToZero()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(2f, 5f, Wave(1, _melee)));

            Assert.That(spawner.Tick(3f), Is.True, "Ticking past the first-wave delay must make the wave due.");
            Assert.That(
                spawner.SecondsToNextWave,
                Is.EqualTo(0f),
                "The public countdown must never expose a negative timer while a wave is due.");
        }

        [Test]
        public void SecondsToNextWave_WhenTheLastWaveIsFlushed_IsZero()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 5f, Wave(1, _melee)), sides);

            Assert.That(spawner.Tick(0f), Is.True, "The only wave must become due at its zero initial delay.");
            FlushWave(spawner, sides);

            Assert.That(
                spawner.SecondsToNextWave,
                Is.EqualTo(0f),
                "A finished spawner must expose zero seconds instead of retaining the inter-wave interval.");
        }

        [Test]
        public void CanSkip_BeforeTheFirstWave_IsTrueWhileTheInitialTimerIsPositive()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(5f, 5f, Wave(1, _melee)));

            Assert.That(
                spawner.CanSkip,
                Is.True,
                "A pending first wave with a positive timer can be started early.");
        }

        [Test]
        public void CanSkip_BetweenWaves_IsTrueWhileTheInterWaveTimerIsPositive()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 5f, Wave(1, _melee), Wave(1, _melee)), sides);

            Assert.That(spawner.Tick(0f), Is.True, "The first wave must become due at its zero initial delay.");
            FlushWave(spawner, sides);

            Assert.That(
                spawner.CanSkip,
                Is.True,
                "Between waves, a positive inter-wave timer keeps skipping available.");
        }

        [Test]
        public void CanSkip_WhenTheTimerReachesExactlyZero_IsFalse()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(5f, 5f, Wave(1, _melee)));

            Assert.That(spawner.Tick(5f), Is.True, "The first wave must become due when its timer reaches zero.");
            Assert.That(
                spawner.CanSkip,
                Is.False,
                "Skipping must be disabled once the wave is already due at exactly zero seconds.");
        }

        [Test]
        public void CanSkip_AfterTheLastWaveIsFlushed_IsFalse()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 5f, Wave(1, _melee)), sides);

            Assert.That(spawner.Tick(0f), Is.True, "The only wave must become due at its zero initial delay.");
            FlushWave(spawner, sides);

            Assert.That(
                spawner.CanSkip,
                Is.False,
                "No skip is available after the final configured wave has been sent.");
        }

        [Test]
        public void CanSkip_WhenADueWaveIsBlocked_IsFalse()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(
                MakeConfig(2f, 5f, Wave(1, _melee)),
                sides,
                _ => false);

            Assert.That(spawner.Tick(3f), Is.True, "Ticking past the delay must make the blocked wave due without arming it.");
            Assert.That(
                spawner.CanSkip,
                Is.False,
                "Skipping must remain disabled while a due wave is blocked by unavailable edge cells.");
        }

        [Test]
        public void SkipDelay_BeforeTheFirstWave_ArmsTheSameCompositionOnTheNextZeroTick()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(10f, 5f, Wave(2, _melee)), sides);

            Assert.That(spawner.SkipDelay(), Is.True, "A positive initial timer must be skippable.");
            Assert.That(
                spawner.SecondsToNextWave,
                Is.EqualTo(0f),
                "Skipping the initial delay must set the public countdown to zero.");
            Assert.That(
                spawner.Tick(0f),
                Is.True,
                "The next zero-duration tick must report the skipped first wave as due.");

            List<Vector2Int> taken = FlushWave(spawner, sides);
            Assert.That(
                taken,
                Has.Count.EqualTo(2),
                "Skipping must preserve and flush the first wave's exact two-enemy composition.");
            Assert.That(
                spawner.SentWaves,
                Is.EqualTo(1),
                "Flushing the skipped first wave must advance SentWaves exactly once.");
        }

        [Test]
        public void SkipDelay_WhenFinished_ReturnsFalseAndLeavesThePublicTimerUnchanged()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 5f, Wave(1, _melee)), sides);

            Assert.That(spawner.Tick(0f), Is.True, "The only wave must become due at its zero initial delay.");
            FlushWave(spawner, sides);
            float secondsBeforeSkip = spawner.SecondsToNextWave;

            Assert.That(spawner.SkipDelay(), Is.False, "A finished spawner must reject a skip request.");
            Assert.That(
                spawner.SecondsToNextWave,
                Is.EqualTo(secondsBeforeSkip),
                "Rejecting a skip after completion must leave the exposed countdown unchanged.");
        }

        [Test]
        public void SkipDelay_WhenTheWaveIsAlreadyDue_ReturnsFalseAndLeavesThePublicTimerUnchanged()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(5f, 5f, Wave(1, _melee)));

            Assert.That(spawner.Tick(5f), Is.True, "Ticking to the delay boundary must make the wave due.");
            float secondsBeforeSkip = spawner.SecondsToNextWave;

            Assert.That(spawner.SkipDelay(), Is.False, "A wave that is already due must reject a skip request.");
            Assert.That(
                spawner.SecondsToNextWave,
                Is.EqualTo(secondsBeforeSkip),
                "Rejecting a skip for a due wave must leave the exposed countdown unchanged.");
        }

        // ---------- Раскладка по краям ----------

        [Test]
        public void PerimeterSides_CoverAllFourSides_OncePerCell()
        {
            List<Vector2Int>[] sides = Sides(9, 7, 1);

            Assert.That(TotalCells(sides), Is.EqualTo(2 * 9 + 2 * 7 - 4), "Every ring cell once, corners included.");
            Assert.That(sides[0][0], Is.EqualTo(new Vector2Int(0, 0)), "The top side starts at the top-left corner and runs right.");
            Assert.That(sides[1][0], Is.EqualTo(new Vector2Int(8, 1)), "The right side starts below the corner.");
            Assert.That(sides[2][0], Is.EqualTo(new Vector2Int(7, 6)), "The bottom side runs leftwards.");
            Assert.That(sides[3][0], Is.EqualTo(new Vector2Int(0, 5)), "The left side runs upwards.");
        }

        [Test]
        public void PerimeterCells_FlattenIsTheFourSidesInOrder()
        {
            var cells = new List<Vector2Int>();

            CombatWaveSpawner.BuildPerimeterCells(9, 7, 1, cells);

            Assert.That(cells[0], Is.EqualTo(new Vector2Int(0, 0)));
            Assert.That(cells[9], Is.EqualTo(new Vector2Int(8, 1)), "After the top row the ring continues down the right side.");
        }

        [Test]
        public void PerimeterSides_SpawnBorderWiderThanOne_RingGoesDeeper()
        {
            List<Vector2Int>[] sides = Sides(11, 11, 2);

            Assert.That(sides[0][0], Is.EqualTo(new Vector2Int(1, 1)), "The ring is the first spawn-border cell, counting from the edge.");
            Assert.That(TotalCells(sides), Is.EqualTo(2 * 9 + 2 * 9 - 4));
        }

        [Test]
        public void Wave_IsSpreadOverAllFourSides()
        {
            List<Vector2Int>[] sides = Sides(20, 20, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 10f, Wave(24, _melee)), sides);

            List<Vector2Int> taken = FlushWave(spawner, sides);

            Assert.That(taken, Has.Count.EqualTo(24));
            Assert.That(CountSides(taken, sides), Is.EqualTo(new SideCounts(top: 6, right: 6, bottom: 6, left: 6)),
                "24 enemies split evenly over the four sides.");
        }

        [Test]
        public void Wave_FewerEnemiesThanSideCells_AreSpreadOverTheWholePerimeter()
        {
            List<Vector2Int>[] sides = Sides(20, 20, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 10f, Wave(4, _melee)), sides);

            List<Vector2Int> taken = FlushWave(spawner, sides);

            Assert.That(CountSides(taken, sides), Is.EqualTo(new SideCounts(top: 1, right: 1, bottom: 1, left: 1)),
                "Four enemies go to the middle of each side, not into one corner.");
        }

        [Test]
        public void Wave_OneEnemy_GoesToTheMiddleOfEachSideInTurn()
        {
            List<Vector2Int>[] sides = Sides(20, 20, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 10f, Wave(1, _melee), Wave(1, _melee), Wave(1, _melee), Wave(1, _melee)), sides);

            var places = new List<Vector2Int>();
            for (int wave = 0; wave < 4; wave++)
            {
                Assert.That(spawner.Tick(wave == 0 ? 0f : 10f), Is.True);
                places.Add(FlushWave(spawner, sides)[0]);
            }

            Assert.That(CountSides(places, sides), Is.EqualTo(new SideCounts(top: 1, right: 1, bottom: 1, left: 1)),
                "Consecutive one-enemy waves start on different sides.");
        }

        [Test]
        public void Wave_OccupiedCells_SpawnSkipsThemAndMovesAlongTheRing()
        {
            List<Vector2Int>[] sides = Sides(10, 10, 1);
            // верхняя сторона занята — свободные клетки начнутся с правой
            HashSet<Vector2Int> blocked = new HashSet<Vector2Int>();
            for (int x = 0; x < 10; x++)
            {
                blocked.Add(new Vector2Int(x, 0));
            }

            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 10f, Wave(8, _melee)), sides, c => !blocked.Contains(c));
            List<Vector2Int> taken = FlushWave(spawner, sides);

            Assert.That(taken, Has.Count.EqualTo(8));
            for (int i = 0; i < taken.Count; i++)
            {
                Assert.That(blocked.Contains(taken[i]), Is.False, "No enemy lands on an occupied cell.");
            }

            Assert.That(CountSides(taken, sides), Is.EqualTo(new SideCounts(top: 0, right: 3, bottom: 3, left: 2)),
                "The blocked side gives its share to the other three.");
        }

        [Test]
        public void Arm_WithoutFreeEdgeCells_ReturnsFalse_AndKeepsTheWave()
        {
            List<Vector2Int>[] many = Sides(10, 10, 1);
            var empty = new List<Vector2Int>[] { new List<Vector2Int>(), new List<Vector2Int>(), new List<Vector2Int>(), new List<Vector2Int>() };
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 10f, Wave(3, _melee)), many);
            Assert.That(spawner.Tick(0f), Is.True);

            Assert.That(spawner.TryArmNextWave(empty), Is.False);
            Assert.That(spawner.SentWaves, Is.EqualTo(0), "The wave is not lost.");

            Assert.That(spawner.TryArmNextWave(many), Is.True, "Free cells found later release the same wave.");
        }

        // ---------- Состав и конец ----------

        [Test]
        public void Wave_TypesFollowTheConfiguredCounts()
        {
            List<Vector2Int>[] sides = Sides(8, 8, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 10f, Wave(2, _archer, 3, _melee)), sides);
            Assert.That(spawner.Tick(0f), Is.True);
            Assert.That(spawner.TryArmNextWave(sides), Is.True);

            List<CombatUnitConfig> types = new List<CombatUnitConfig>();
            while (spawner.TryTakeNextEnemy(out CombatUnitConfig config, out _))
            {
                types.Add(config);
            }

            Assert.That(Count(types, _archer), Is.EqualTo(2));
            Assert.That(Count(types, _melee), Is.EqualTo(3));
        }

        [Test]
        public void Spawner_StopsAfterTheLastWave()
        {
            List<Vector2Int>[] sides = Sides(6, 6, 1);
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 5f, Wave(1, _melee), Wave(2, _melee)), sides);

            Assert.That(spawner.Tick(0f), Is.True);
            FlushWave(spawner, sides);
            Assert.That(spawner.IsFinished, Is.False);

            Assert.That(spawner.Tick(5f), Is.True);
            FlushWave(spawner, sides);

            Assert.That(spawner.IsFinished, Is.True);
            Assert.That(spawner.Tick(100f), Is.False);
            Assert.That(spawner.TryArmNextWave(sides), Is.False);
        }

        [Test]
        public void TakeNextEnemy_BeforeArming_Fails()
        {
            CombatWaveSpawner spawner = MakeSpawner(MakeConfig(0f, 5f, Wave(1, _melee)));

            Assert.That(spawner.TryTakeNextEnemy(out _, out _), Is.False);

            Assert.That(spawner.Tick(0f), Is.True);
            Assert.That(spawner.TryTakeNextEnemy(out _, out _), Is.False, "A tick alone does not arm the wave.");
        }

        // ---------- Помощники ----------

        private CombatUnitConfig MakeConfig(string tag, bool ranged)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_unitTag").stringValue = tag;
            serialized.FindProperty("_isRanged").boolValue = ranged;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _created.Add(config);
            return config;
        }

        // Волна из пар (число, тип).
        private CombatWaveConfig MakeConfig(float timeToFirstWave, float interval, params WaveSpec[] waves)
        {
            CombatWaveConfig config = ScriptableObject.CreateInstance<CombatWaveConfig>();
            _created.Add(config);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_timeToFirstWave").floatValue = timeToFirstWave;
            serialized.FindProperty("_intervalBetweenWaves").floatValue = interval;

            SerializedProperty waveArray = serialized.FindProperty("_waves");
            waveArray.arraySize = waves.Length;
            for (int i = 0; i < waves.Length; i++)
            {
                SerializedProperty enemies = waveArray.GetArrayElementAtIndex(i).FindPropertyRelative("_enemies");
                enemies.arraySize = waves[i].Counts.Length;
                for (int e = 0; e < enemies.arraySize; e++)
                {
                    SerializedProperty enemy = enemies.GetArrayElementAtIndex(e);
                    enemy.FindPropertyRelative("_count").intValue = waves[i].Counts[e];
                    enemy.FindPropertyRelative("_unitConfig").objectReferenceValue = waves[i].Configs[e];
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        // Волна для конфига в тестах: пары «число — тип».
        private static WaveSpec Wave(params object[] entries)
        {
            var counts = new int[entries.Length / 2];
            var configs = new CombatUnitConfig[counts.Length];
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] = (int)entries[i * 2];
                configs[i] = (CombatUnitConfig)entries[i * 2 + 1];
            }

            return new WaveSpec(counts, configs);
        }

        private readonly struct WaveSpec
        {
            public WaveSpec(int[] counts, CombatUnitConfig[] configs)
            {
                Counts = counts;
                Configs = configs;
            }

            public int[] Counts { get; }
            public CombatUnitConfig[] Configs { get; }
        }

        private CombatWaveConfig MakeThreeWaveConfig()
        {
            return MakeConfig(
                0f,
                5f,
                Wave(2, _melee),
                Wave(5, _archer),
                Wave(1, _melee));
        }

        private static CombatWaveSpawner MakeSpawner(
            CombatWaveConfig config, List<Vector2Int>[] sides = null, Func<Vector2Int, bool> canSpawn = null)
        {
            List<Vector2Int>[] cells = sides ?? Sides(10, 10, 1);
            if (canSpawn != null)
            {
                return new CombatWaveSpawner(config, canSpawn);
            }

            return new CombatWaveSpawner(config, cell => IsOnSides(cells, cell));
        }

        private static bool IsOnSides(List<Vector2Int>[] sides, Vector2Int cell)
        {
            for (int i = 0; i < sides.Length; i++)
            {
                if (sides[i].Contains(cell))
                {
                    return true;
                }
            }

            return false;
        }

        // Четыре стороны кольца карты по кругу: верх, право, низ, лево.
        private static List<Vector2Int>[] Sides(int width, int height, int spawnBorderWidth)
        {
            var sides = new List<Vector2Int>[4];
            for (int i = 0; i < sides.Length; i++)
            {
                sides[i] = new List<Vector2Int>();
            }

            CombatWaveSpawner.BuildPerimeterSides(width, height, spawnBorderWidth, sides);
            return sides;
        }

        private static int TotalCells(List<Vector2Int>[] sides)
        {
            int count = 0;
            for (int i = 0; i < sides.Length; i++)
            {
                count += sides[i].Count;
            }

            return count;
        }

        private static List<Vector2Int> FlushWave(CombatWaveSpawner spawner, List<Vector2Int>[] sides)
        {
            Assert.That(spawner.TryArmNextWave(sides), Is.True);
            var taken = new List<Vector2Int>();
            while (spawner.TryTakeNextEnemy(out _, out Vector2Int cell))
            {
                taken.Add(cell);
            }

            return taken;
        }

        private static int Count(List<CombatUnitConfig> types, CombatUnitConfig config)
        {
            int count = 0;
            for (int i = 0; i < types.Count; i++)
            {
                if (types[i] == config)
                {
                    count++;
                }
            }

            return count;
        }

        // Сколько взятых клеток приходится на каждую сторону по тому, в каком списке стороны лежит клетка.
        private static SideCounts CountSides(List<Vector2Int> taken, List<Vector2Int>[] sides)
        {
            int top = 0;
            int right = 0;
            int bottom = 0;
            int left = 0;
            for (int i = 0; i < taken.Count; i++)
            {
                if (sides[0].Contains(taken[i]))
                {
                    top++;
                }
                else if (sides[1].Contains(taken[i]))
                {
                    right++;
                }
                else if (sides[2].Contains(taken[i]))
                {
                    bottom++;
                }
                else if (sides[3].Contains(taken[i]))
                {
                    left++;
                }
            }

            return new SideCounts(top, right, bottom, left);
        }

        private struct SideCounts : IEquatable<SideCounts>
        {
            public SideCounts(int top, int right, int bottom, int left)
            {
                Top = top;
                Right = right;
                Bottom = bottom;
                Left = left;
            }

            public int Top { get; }
            public int Right { get; }
            public int Bottom { get; }
            public int Left { get; }

            public bool Equals(SideCounts other)
            {
                return Top == other.Top && Right == other.Right && Bottom == other.Bottom && Left == other.Left;
            }

            public override bool Equals(object obj)
            {
                return obj is SideCounts other && Equals(other);
            }

            public override int GetHashCode()
            {
                return Top * 1000000 + Right * 10000 + Bottom * 100 + Left;
            }

            public override string ToString()
            {
                return $"top {Top}, right {Right}, bottom {Bottom}, left {Left}";
            }
        }
    }
}
