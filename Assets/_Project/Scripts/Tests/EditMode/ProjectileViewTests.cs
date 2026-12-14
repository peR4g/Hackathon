using Hackathon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Вид снаряда: летит к цели и сам себя убирает. Живёт на объекте, как в Play, но шаги
    // делаем руками — без кадров.
    public sealed class ProjectileViewTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Projectile");
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void Bind_PutsTheProjectileAtTheShooter_AndPointsItAtTheTarget()
        {
            ProjectileView view = _root.AddComponent<ProjectileView>();
            Vector3 from = new Vector3(1f, 0.35f, 1f);
            Vector3 to = new Vector3(9f, 0f, 1f);

            view.Bind(from, to);

            Assert.That(_root.transform.position, Is.EqualTo(from));
            Assert.That(Vector3.Dot(_root.transform.forward, Vector3.right), Is.EqualTo(1f).Within(0.001f),
                "The tracer is turned along the flight.");
            Assert.That(_root.transform.localScale.x, Is.LessThan(_root.transform.localScale.z), "It is longer along the flight than across.");
        }

        [Test]
        public void Bind_PreserveScale_KeepsThePrefabScale()
        {
            ProjectileView view = _root.AddComponent<ProjectileView>();
            Vector3 prefabScale = new Vector3(0.3f, 0.3f, 0.3f);
            _root.transform.localScale = prefabScale;

            view.Bind(new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f), preserveScale: true);

            Assert.That(_root.transform.localScale, Is.EqualTo(prefabScale),
                "A prefab projectile keeps its authored scale instead of the tracer proportions.");
        }

        [Test]
        public void Bind_WorldScaleTwo_DoublesTheTracer()
        {
            ProjectileView oneCell = _root.AddComponent<ProjectileView>();
            oneCell.Bind(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f));
            Vector3 oneScale = _root.transform.localScale;

            GameObject doubledObject = new GameObject("Projectile2");
            try
            {
                ProjectileView twoCells = doubledObject.AddComponent<ProjectileView>();
                twoCells.Bind(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), worldScale: 2f);

                Assert.That(doubledObject.transform.localScale, Is.EqualTo(oneScale * 2f),
                    "A bigger cell makes the tracer bigger with the world.");
            }
            finally
            {
                Object.DestroyImmediate(doubledObject);
            }
        }

        [Test]
        public void Tick_WorldScaleTwo_FliesTwiceAsFast()
        {
            ProjectileView oneCell = _root.AddComponent<ProjectileView>();
            oneCell.Bind(new Vector3(0f, 0f, 0f), new Vector3(100f, 0f, 0f));
            oneCell.Tick(0.1f);
            float oneStep = _root.transform.position.x;

            GameObject doubledObject = new GameObject("Projectile2");
            try
            {
                ProjectileView twoCells = doubledObject.AddComponent<ProjectileView>();
                twoCells.Bind(new Vector3(0f, 0f, 0f), new Vector3(100f, 0f, 0f), worldScale: 2f);
                twoCells.Tick(0.1f);

                Assert.That(doubledObject.transform.position.x, Is.EqualTo(oneStep * 2f).Within(1e-4f),
                    "Flight speed is measured in cells per second, so the world step doubles.");
            }
            finally
            {
                Object.DestroyImmediate(doubledObject);
            }
        }

        [Test]
        public void Tick_Arc_RisesAboveTheStraightLineAndComesBackDown()
        {
            ProjectileView view = _root.AddComponent<ProjectileView>();
            view.Bind(new Vector3(0f, 0f, 0f), new Vector3(10f, 0f, 0f), arcHeight: 2f);

            view.Tick(0.2f);
            Assert.That(_root.transform.position.y, Is.GreaterThan(1.5f),
                "The trebuchet ball flies up over the straight line.");

            view.Tick(0.2f);
            Assert.That(_root.transform.position.y, Is.LessThan(0.5f),
                "The ball comes back down near the target.");
        }

        [Test]
        public void Tick_FliesTowardsTheTarget_AndStaysBetweenShooterAndTarget()
        {
            ProjectileView view = _root.AddComponent<ProjectileView>();
            Vector3 from = new Vector3(0f, 0f, 0f);
            Vector3 to = new Vector3(10f, 0f, 0f);
            view.Bind(from, to);

            Assert.That(view.Tick(0.1f), Is.True);

            Vector3 position = _root.transform.position;
            Assert.That(position.x, Is.GreaterThan(0f));
            Assert.That(position.x, Is.LessThan(10f));
            Assert.That(position.z, Is.EqualTo(0f).Within(0.001f));

            Assert.That(view.Tick(0.1f), Is.True);
            Assert.That(_root.transform.position.x, Is.GreaterThan(position.x), "Every step moves it further.");
        }

        [Test]
        public void Tick_OnArrival_ReturnsFalseAndRemovesTheObject()
        {
            ProjectileView view = _root.AddComponent<ProjectileView>();
            view.Bind(new Vector3(0f, 0f, 0f), new Vector3(1f, 0f, 0f));

            Assert.That(view.Tick(1f), Is.False);

            Assert.That(_root == null, Is.True, "The arrived projectile destroys its own object.");
        }

        [Test]
        public void Tick_ZeroDistance_ArrivesOnTheFirstStep()
        {
            ProjectileView view = _root.AddComponent<ProjectileView>();
            Vector3 point = new Vector3(2f, 1f, 3f);
            view.Bind(point, point);

            Assert.That(view.Tick(0.016f), Is.False);

            Assert.That(_root == null, Is.True);
        }
    }
}
