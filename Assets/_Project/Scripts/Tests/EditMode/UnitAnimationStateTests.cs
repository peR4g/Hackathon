using Hackathon.Combat;
using NUnit.Framework;

namespace Hackathon.Tests.EditMode
{
    // Правило выбора позы юнита: смерть > атака > ходьба > покой.
    public sealed class UnitAnimationStateTests
    {
        [Test]
        public void Resolve_DeadWinsOverAttackAndMovement()
        {
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: true, isMoving: true, attackPoseLeft: 1f),
                Is.EqualTo(UnitAnimationState.Dead));
        }

        [Test]
        public void Resolve_AttackWhilePoseIsStillPlaying()
        {
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: false, isMoving: false, attackPoseLeft: 0.1f),
                Is.EqualTo(UnitAnimationState.Attack));
        }

        [Test]
        public void Resolve_AttackWinsOverWalk()
        {
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: false, isMoving: true, attackPoseLeft: 0.1f),
                Is.EqualTo(UnitAnimationState.Attack));
        }

        [Test]
        public void Resolve_WalkWhileMovingWithoutAttack()
        {
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: false, isMoving: true, attackPoseLeft: 0f),
                Is.EqualTo(UnitAnimationState.Walk));
        }

        [Test]
        public void Resolve_IdleWhenStandingStill()
        {
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: false, isMoving: false, attackPoseLeft: 0f),
                Is.EqualTo(UnitAnimationState.Idle));
        }

        [Test]
        public void Resolve_ZeroOrNegativePoseLeft_IsNotAttack()
        {
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: false, isMoving: false, attackPoseLeft: 0f),
                Is.EqualTo(UnitAnimationState.Idle), "An expired attack pose returns to Idle.");
            Assert.That(UnitAnimationStateResolver.Resolve(isDead: false, isMoving: false, attackPoseLeft: -1f),
                Is.EqualTo(UnitAnimationState.Idle), "A negative pose timer is not an attack either.");
        }
    }
}
