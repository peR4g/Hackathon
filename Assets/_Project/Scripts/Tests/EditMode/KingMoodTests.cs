using System;
using Hackathon.UI;
using NUnit.Framework;

namespace Hackathon.Tests.EditMode
{
    // Настроение короля: реакция включается событием, держится заданное время и сама гаснет.
    public sealed class KingMoodTests
    {
        private KingMood _mood;

        [SetUp]
        public void SetUp()
        {
            _mood = new KingMood(2f);
        }

        [Test]
        public void NewMood_IsIdle_AndNotReacting()
        {
            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.Idle));
            Assert.That(_mood.IsReacting, Is.False);
            Assert.That(_mood.ReactionLeft, Is.Zero);
        }

        [Test]
        public void React_SwitchesState_AndReportsTheChange()
        {
            Assert.That(_mood.React(KingMood.State.BuildingPlaced), Is.True);

            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.BuildingPlaced));
            Assert.That(_mood.IsReacting, Is.True);
            Assert.That(_mood.ReactionLeft, Is.EqualTo(2f));
        }

        [Test]
        public void React_SameReactionAgain_RestartsTheTimerWithoutRepaint()
        {
            _mood.React(KingMood.State.ArmySent);
            _mood.Tick(1.5f);

            Assert.That(_mood.React(KingMood.State.ArmySent), Is.False, "The picture is already right.");
            Assert.That(_mood.ReactionLeft, Is.EqualTo(2f), "But the reaction is held from now on.");
        }

        [Test]
        public void React_AnotherReaction_SwitchesImmediately()
        {
            _mood.React(KingMood.State.ArmySent);

            Assert.That(_mood.React(KingMood.State.TownHallDestroyed), Is.True);
            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.TownHallDestroyed));
        }

        [Test]
        public void Tick_HoldsForTheReactionTime_ThenFallsBackToIdle()
        {
            _mood.React(KingMood.State.BuildingPlaced);

            Assert.That(_mood.Tick(1.9f), Is.False);
            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.BuildingPlaced));

            Assert.That(_mood.Tick(0.2f), Is.True, "The reaction is over.");
            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.Idle));
            Assert.That(_mood.ReactionLeft, Is.Zero);
        }

        [Test]
        public void Tick_WhileIdle_DoesNothing()
        {
            Assert.That(_mood.Tick(5f), Is.False);
            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.Idle));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void Tick_BadDelta_KeepsTheReaction(float delta)
        {
            _mood.React(KingMood.State.ArmySent);
            _mood.Tick(1f);
            float left = _mood.ReactionLeft;

            Assert.That(_mood.Tick(delta), Is.False);
            Assert.That(_mood.ReactionLeft, Is.EqualTo(left));
        }

        [Test]
        public void React_Idle_Throws()
        {
            Assert.Throws<ArgumentException>(() => _mood.React(KingMood.State.Idle));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.PositiveInfinity)]
        public void Constructor_BadReactionTime_Throws(float seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new KingMood(seconds));
        }

        [Test]
        public void SetReactionSeconds_ChangesTheNextReactionOnly()
        {
            _mood.React(KingMood.State.ArmySent);

            _mood.SetReactionSeconds(0.5f);
            Assert.That(_mood.ReactionLeft, Is.EqualTo(2f), "The running reaction is not shortened.");

            _mood.React(KingMood.State.BuildingPlaced);
            Assert.That(_mood.ReactionLeft, Is.EqualTo(0.5f));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.PositiveInfinity)]
        public void SetReactionSeconds_BadValue_ThrowsAndKeepsTheOldOne(float seconds)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => _mood.SetReactionSeconds(seconds));

            Assert.That(_mood.ReactionSeconds, Is.EqualTo(2f));
        }

        [Test]
        public void Reset_ReturnsToIdle()
        {
            _mood.React(KingMood.State.TownHallDestroyed);

            _mood.Reset();

            Assert.That(_mood.Current, Is.EqualTo(KingMood.State.Idle));
            Assert.That(_mood.IsReacting, Is.False);
        }
    }
}
