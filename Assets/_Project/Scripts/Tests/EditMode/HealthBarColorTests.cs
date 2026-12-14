using Hackathon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class HealthBarColorTests
    {
        private const float Tolerance = 1e-3f;

        private static readonly Color Red = new Color32(255, 59, 48, 255);
        private static readonly Color Yellow = new Color32(255, 214, 10, 255);
        private static readonly Color Green = new Color32(76, 217, 100, 255);

        [Test]
        public void Evaluate_AtFullHealth_ReturnsGreenStop()
        {
            AssertColor(HealthBarColor.Evaluate(1f), Green);
        }

        [Test]
        public void Evaluate_AtHalfHealth_ReturnsYellowStop()
        {
            AssertColor(HealthBarColor.Evaluate(0.5f), Yellow);
        }

        [Test]
        public void Evaluate_AtZeroHealth_ReturnsRedStop()
        {
            AssertColor(HealthBarColor.Evaluate(0f), Red);
        }

        [Test]
        public void Evaluate_BelowZero_ReturnsRedStop()
        {
            AssertColor(HealthBarColor.Evaluate(-0.5f), Red);
        }

        [Test]
        public void Evaluate_AboveOne_ReturnsGreenStop()
        {
            AssertColor(HealthBarColor.Evaluate(1.5f), Green);
        }

        [Test]
        public void Evaluate_NaN_ReturnsRedStop()
        {
            AssertColor(HealthBarColor.Evaluate(float.NaN), Red);
        }

        [Test]
        public void Evaluate_AtQuarterHealth_IsHalfwayBetweenRedAndYellow()
        {
            Color halfway = new Color(
                (Red.r + Yellow.r) * 0.5f,
                (Red.g + Yellow.g) * 0.5f,
                (Red.b + Yellow.b) * 0.5f,
                (Red.a + Yellow.a) * 0.5f);

            AssertColor(HealthBarColor.Evaluate(0.25f), halfway);
        }

        private static void AssertColor(Color actual, Color expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(Tolerance), "Red component.");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(Tolerance), "Green component.");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(Tolerance), "Blue component.");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(Tolerance), "Alpha component.");
        }
    }
}
