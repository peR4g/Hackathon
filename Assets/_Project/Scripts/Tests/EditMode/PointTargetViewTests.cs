using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class PointTargetViewTests
    {
        // куб-плейсхолдер точки, как его создаёт CombatBootstrapper: центр на высоте 0.5
        private static readonly Vector3 CubePosition = new Vector3(0f, 0.5f, 0f);

        // Unity хранит цвет в блоке свойств и позицию под масштабированным родителем с потерей последних знаков
        private const float FloatTolerance = 0.0005f;

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        // ---------- подпись ----------

        [Test]
        public void Label_ShowsHealthOutOfMax()
        {
            PointTargetView view = CreateView(new PointTarget(Vector3.zero, 100f));

            Assert.That(LabelText(view), Is.EqualTo("Главная точка 100 / 100 HP"));
        }

        [Test]
        public void Sync_AfterDamage_UpdatesLabel()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            PointTargetView view = CreateView(point);

            point.TakeDamage(35f);
            view.Sync();

            Assert.That(LabelText(view), Is.EqualTo("Главная точка 65 / 100 HP"),
                "The label shows the damage the enemies deal to the point.");
        }

        // ---------- разрушение ----------

        [Test]
        public void Sync_DamagedPoint_KeepsCubeIntact()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            PointTargetView view = CreateView(point);

            point.TakeDamage(99f);
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one), "Only the destroyed point turns into a ruin.");
            Assert.That(view.GetComponent<Renderer>().HasPropertyBlock(), Is.False);
        }

        [Test]
        public void Sync_DestroyedPoint_LowersAndDarkensCube()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            PointTargetView view = CreateView(point);

            point.TakeDamage(100f);
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(new Vector3(1f, 0.15f, 1f)), "The cube settles into a flat ruin.");
            Assert.That(view.transform.position.y, Is.EqualTo(0.075f).Within(0.001f),
                "The ruin rests on the same floor as the intact cube did.");
            AssertColorNear(TintOf(view), new Color(0.22f, 0.2f, 0.18f), "The ruin is dark instead of white.");
            Assert.That(LabelText(view), Is.EqualTo("Главная точка разрушена"));
        }

        [Test]
        public void Sync_DestroyedPoint_KeepsLabelSizeAndHeight()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            PointTargetView view = CreateView(point);
            Transform label = Label(view).transform;
            Vector3 labelPosition = label.position;
            Vector3 labelScale = label.lossyScale;

            point.TakeDamage(100f);
            view.Sync();

            // с допуском: позиция под сплющенным родителем проходит через деление и теряет последние знаки
            Assert.That(Vector3.Distance(label.position, labelPosition), Is.LessThan(FloatTolerance),
                "The label does not sink together with the cube.");
            Assert.That(Vector3.Distance(label.lossyScale, labelScale), Is.LessThan(FloatTolerance),
                "The flattened parent must not squash the label.");
        }

        [Test]
        public void Sync_RepeatedAfterDestruction_AppliesRuinOnce()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            PointTargetView view = CreateView(point);
            point.TakeDamage(100f);
            view.Sync();
            Vector3 ruinPosition = view.transform.position;
            Vector3 ruinScale = view.transform.localScale;

            view.Sync();
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(ruinScale), "The ruin is not flattened a second time.");
            Assert.That(view.transform.position, Is.EqualTo(ruinPosition), "The ruin does not sink a second time.");
        }

        private PointTargetView CreateView(PointTarget point)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = CubePosition;
            _createdObjects.Add(cube);

            PointTargetView view = cube.AddComponent<PointTargetView>();
            view.Bind(point);
            return view;
        }

        private static TextMesh Label(PointTargetView view)
        {
            return view.GetComponentInChildren<TextMesh>();
        }

        private static string LabelText(PointTargetView view)
        {
            return Label(view).text;
        }

        private static Color TintOf(PointTargetView view)
        {
            var tint = new MaterialPropertyBlock();
            view.GetComponent<Renderer>().GetPropertyBlock(tint);
            return tint.GetColor(Shader.PropertyToID("_BaseColor"));
        }

        private static void AssertColorNear(Color actual, Color expected, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(FloatTolerance), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(FloatTolerance), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(FloatTolerance), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(FloatTolerance), message + " (a)");
        }
    }
}
