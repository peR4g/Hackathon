using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Полоска здоровья: доля и цвет заливки пишутся в MaterialPropertyBlock, полоска разворачивается
    // к камере и скрывается вместе с объектом. Кадров нет — все вызовы делаем руками.
    public sealed class UnitHealthBarViewTests
    {
        // стопы градиента: зелёный (100%), жёлтый (50%), красный (0%)
        private static readonly Color Green = new Color(76f / 255f, 217f / 255f, 100f / 255f);
        private static readonly Color Yellow = new Color(255f / 255f, 214f / 255f, 10f / 255f);
        private static readonly Color Red = new Color(255f / 255f, 59f / 255f, 48f / 255f);

        // цвет может прийти из Color32 — сверяем с запасом на округление
        private const float ColorTolerance = 0.01f;

        private readonly List<GameObject> _createdObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject created in _createdObjects)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void SetHealth_HalfHealth_WritesHalfFillAndYellow()
        {
            UnitHealthBarView view = CreateBar();

            view.SetHealth(50f, 100f);

            MaterialPropertyBlock block = ReadBlock(view);
            Assert.That(block.GetFloat("_Fill"), Is.EqualTo(0.5f).Within(1e-5f));
            AssertColor(block.GetColor("_FillColor"), Yellow);
        }

        [Test]
        public void SetHealth_FullHealth_WritesFullFillAndGreen()
        {
            UnitHealthBarView view = CreateBar();

            view.SetHealth(100f, 100f);

            MaterialPropertyBlock block = ReadBlock(view);
            Assert.That(block.GetFloat("_Fill"), Is.EqualTo(1f).Within(1e-5f));
            AssertColor(block.GetColor("_FillColor"), Green);
        }

        [Test]
        public void SetHealth_ZeroHealth_WritesEmptyFillAndRed()
        {
            UnitHealthBarView view = CreateBar();

            view.SetHealth(0f, 100f);

            MaterialPropertyBlock block = ReadBlock(view);
            Assert.That(block.GetFloat("_Fill"), Is.EqualTo(0f).Within(1e-5f));
            AssertColor(block.GetColor("_FillColor"), Red);
        }

        [Test]
        public void SetHealth_ZeroMax_WritesEmptyFillWithoutDivisionByZero()
        {
            UnitHealthBarView view = CreateBar();

            view.SetHealth(10f, 0f);

            Assert.That(ReadBlock(view).GetFloat("_Fill"), Is.EqualTo(0f).Within(1e-5f));
        }

        [Test]
        public void SetHealth_NaNHealth_WritesZeroFill()
        {
            UnitHealthBarView view = CreateBar();

            view.SetHealth(float.NaN, 100f);

            MaterialPropertyBlock block = ReadBlock(view);
            Assert.That(block.GetFloat("_Fill"), Is.EqualTo(0f).Within(1e-5f));
            AssertColor(block.GetColor("_FillColor"), Red);
        }

        [Test]
        public void SetHealth_OutOfRange_ClampsFillToZeroAndOne()
        {
            UnitHealthBarView view = CreateBar();

            view.SetHealth(-5f, 100f);
            Assert.That(ReadBlock(view).GetFloat("_Fill"), Is.EqualTo(0f).Within(1e-5f));

            view.SetHealth(150f, 100f);
            Assert.That(ReadBlock(view).GetFloat("_Fill"), Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void View_HasNoTextComponents()
        {
            UnitHealthBarView view = CreateBar();

            Assert.That(view.GetComponentsInChildren<TextMesh>(true), Is.Empty,
                "The bar shows only the fill — no numbers or names above the unit.");
        }

        [Test]
        public void SetVisible_HidesAndShowsTheBarObject()
        {
            UnitHealthBarView view = CreateBar();

            view.SetVisible(false);
            Assert.That(view.gameObject.activeSelf, Is.False, "A dead unit shows no bar.");

            view.SetVisible(true);
            Assert.That(view.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void FaceCamera_TurnsTheBarTowardsTheCamera()
        {
            UnitHealthBarView view = CreateBar();
            GameObject cameraObject = CreateObject("HealthBarCamera");
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.transform.rotation = Quaternion.LookRotation(Vector3.forward, Vector3.up);
            Camera camera = cameraObject.AddComponent<Camera>();

            view.FaceCamera(camera);

            Vector3 expectedForward = (view.transform.position - cameraObject.transform.position).normalized;
            Assert.That(Vector3.Dot(view.transform.forward, expectedForward), Is.EqualTo(1f).Within(1e-4f),
                "The quad looks away from the camera, so its face is visible.");
            Assert.That(Vector3.Dot(view.transform.up, Vector3.up), Is.EqualTo(1f).Within(1e-4f),
                "The bar stays upright.");
        }

        [Test]
        public void FaceCamera_NullCamera_DoesNothingAndDoesNotThrow()
        {
            UnitHealthBarView view = CreateBar();
            Quaternion before = view.transform.rotation;

            Assert.DoesNotThrow(() => view.FaceCamera(null));
            Assert.That(view.transform.rotation, Is.EqualTo(before));
        }

        private UnitHealthBarView CreateBar()
        {
            GameObject barObject = CreateObject("UnitHealthBar");
            return barObject.AddComponent<UnitHealthBarView>();
        }

        private GameObject CreateObject(string name)
        {
            GameObject created = new GameObject(name);
            _createdObjects.Add(created);
            return created;
        }

        private static MaterialPropertyBlock ReadBlock(UnitHealthBarView view)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            view.GetComponent<MeshRenderer>().GetPropertyBlock(block);
            return block;
        }

        private static void AssertColor(Color actual, Color expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(ColorTolerance));
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(ColorTolerance));
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(ColorTolerance));
        }
    }
}
