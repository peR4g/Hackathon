using System.Collections.Generic;
using System.Reflection;
using Hackathon.Combat;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class StructureViewTests
    {
        // куб-плейсхолдер, как его создаёт CombatBootstrapper: центр на высоте 0.5
        private static readonly Vector3 CubePosition = new Vector3(0f, 0.5f, 0f);
        private static readonly Color GateTint = new Color(0.55f, 0.36f, 0.2f);
        private static readonly Color RuinColor = new Color(0.22f, 0.2f, 0.18f);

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
        public void Label_ShowsNameWithHealthOutOfMax()
        {
            StructureView view = CreatePointView(new PointTarget(Vector3.zero, 100f));

            Assert.That(LabelText(view), Is.EqualTo("Главная точка 100 / 100 HP"));
        }

        [Test]
        public void Sync_AfterDamage_UpdatesLabel()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            StructureView view = CreatePointView(point);

            point.TakeDamage(35f);
            view.Sync();

            Assert.That(LabelText(view), Is.EqualTo("Главная точка 65 / 100 HP"),
                "The label shows the damage the enemies deal to the structure.");
        }

        [Test]
        public void Label_ForGate_UsesItsOwnName()
        {
            StructureView view = CreateGateView(new Gate(new FakeWalkabilityGrid(8, 8), new RectInt(3, 3, 1, 1), 200f));

            Assert.That(LabelText(view), Is.EqualTo("Ворота 200 / 200 HP"));
        }

        // ---------- цвет ----------

        [Test]
        public void Sync_DamagedPoint_KeepsCubeIntact()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            StructureView view = CreatePointView(point);

            point.TakeDamage(99f);
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(Vector3.one), "Only a destroyed structure turns into a ruin.");
            Assert.That(view.GetComponent<Renderer>().HasPropertyBlock(), Is.False, "Without a tint the scene colour stays.");
        }

        [Test]
        public void Bind_WithTint_ColorsTheCube()
        {
            StructureView view = CreateGateView(new Gate(new FakeWalkabilityGrid(8, 8), new RectInt(3, 3, 1, 1), 200f));

            AssertColorNear(TintOf(view), GateTint, "The intact gate is tinted to tell it from the walls.");
        }

        // ---------- разрушение ----------

        [Test]
        public void Sync_Destroyed_LowersAndDarkensCube()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            StructureView view = CreatePointView(point);

            point.TakeDamage(100f);
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(new Vector3(1f, 0.15f, 1f)), "The cube settles into a flat ruin.");
            Assert.That(view.transform.position.y, Is.EqualTo(0.075f).Within(0.001f),
                "The ruin rests on the same floor as the intact cube did.");
            AssertColorNear(TintOf(view), RuinColor, "The ruin is dark.");
            Assert.That(LabelText(view), Is.EqualTo("Главная точка разрушена"));
        }

        [Test]
        public void Sync_DestroyedGate_LabelSaysBreached()
        {
            Gate gate = new Gate(new FakeWalkabilityGrid(8, 8), new RectInt(3, 3, 1, 1), 20f);
            StructureView view = CreateGateView(gate);

            gate.TakeDamage(20f);
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(new Vector3(1f, 0.15f, 1f)));
            Assert.That(LabelText(view), Is.EqualTo("Ворота разрушены"));
        }

        [Test]
        public void Sync_Destroyed_KeepsLabelSizeAndHeight()
        {
            PointTarget point = new PointTarget(Vector3.zero, 100f);
            StructureView view = CreatePointView(point);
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
            StructureView view = CreatePointView(point);
            point.TakeDamage(100f);
            view.Sync();
            Vector3 ruinPosition = view.transform.position;
            Vector3 ruinScale = view.transform.localScale;

            view.Sync();
            view.Sync();

            Assert.That(view.transform.localScale, Is.EqualTo(ruinScale), "The ruin is not flattened a second time.");
            Assert.That(view.transform.position, Is.EqualTo(ruinPosition), "The ruin does not sink a second time.");
        }

        // ---------- маркёр с масштабом ----------

        [Test]
        public void Bind_OnWideMarker_KeepsLabelWorldSizeAndHeight()
        {
            GameObject cube = CreateCube(scale: new Vector3(2f, 1f, 1f)); // маркёр шириной в 2 клетки
            StructureView view = cube.AddComponent<StructureView>();
            view.Bind(new PointTarget(Vector3.zero, 100f), "Ворота", "Ворота разрушены");
            Transform label = Label(view).transform;

            Assert.That(label.lossyScale.x, Is.EqualTo(1f).Within(FloatTolerance), "The label is not stretched by the wide marker.");
            Assert.That(label.lossyScale.y, Is.EqualTo(1f).Within(FloatTolerance), "The label is not stretched by the wide marker.");
            Assert.That(label.position.y, Is.EqualTo(CubePosition.y + 0.9f).Within(FloatTolerance),
                "The label floats 0.9 above the cube centre in world units.");
        }

        [Test]
        public void OnDestroy_RemovesItsLabel()
        {
            GameObject cube = CreateCube(scale: Vector3.one);
            StructureView view = cube.AddComponent<StructureView>();
            view.Bind(new PointTarget(Vector3.zero, 100f), "Главная точка", "Главная точка разрушена");
            Assert.That(cube.transform.Find("Label") != null, Is.True, "Precondition: the view created its label.");

            // в EditMode Unity не вызывает OnDestroy у обычного MonoBehaviour — вызываем сами,
            // чтобы проверить, что вьюха убирает за собой подпись, созданную в рантайме
            typeof(StructureView).GetMethod("OnDestroy", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, null);

            Assert.That(cube.transform.childCount, Is.Zero, "The label created at runtime does not outlive its view.");
        }

        // ---------- подпись без куба (ратушу рисует BuildingViewManager) ----------

        [Test]
        public void Bind_OnLabelOnlyObject_HangsTheLabelAtTheGivenHeight()
        {
            GameObject owner = new GameObject("Ратуша (подпись)");
            _createdObjects.Add(owner);
            StructureView view = owner.AddComponent<StructureView>();
            Assert.That(owner.GetComponent<Renderer>(), Is.Null, "Precondition: there is no cube to colour.");

            view.Bind(new PointTarget(Vector3.zero, 1000f), "Ратуша", "Ратуша разрушена", null, 2.2f);

            Assert.That(LabelText(view), Is.EqualTo("Ратуша 1000 / 1000 HP"));
            Assert.That(Label(view).transform.position.y, Is.EqualTo(2.2f).Within(FloatTolerance),
                "The label hangs above the town hall building, which is taller than a cube.");
        }

        [Test]
        public void Sync_DestroyedLabelOnlyObject_ShowsDestroyedName_AndKeepsItsPlace()
        {
            GameObject owner = new GameObject("Ратуша (подпись)");
            _createdObjects.Add(owner);
            StructureView view = owner.AddComponent<StructureView>();
            view.Bind(new PointTarget(Vector3.zero, 100f), "Ратуша", "Ратуша разрушена", null, 2.2f);
            Transform label = Label(view).transform;
            Vector3 labelPosition = label.position;

            ((PointTarget)view.Structure).TakeDamage(100f);
            Assert.DoesNotThrow(() => view.Sync()); // куба нет — раскрашивать нечего

            Assert.That(LabelText(view), Is.EqualTo("Ратуша разрушена"), "The label outlives the building and names its fall.");
            Assert.That(Vector3.Distance(label.position, labelPosition), Is.LessThan(FloatTolerance));
        }

        // куб стоит основанием на полу, а не центром на высоте 0.5: руина всё равно лежит на полу
        [Test]
        public void Sync_DestroyedTallCube_RuinRestsOnTheFloor()
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = new Vector3(0f, 0.9f, 0f);
            cube.transform.localScale = new Vector3(2.7f, 1.8f, 2.7f);
            _createdObjects.Add(cube);
            StructureView view = cube.AddComponent<StructureView>();
            view.Bind(new PointTarget(Vector3.zero, 100f), "Ратуша", "Ратуша разрушена");

            ((PointTarget)view.Structure).TakeDamage(100f);
            view.Sync();

            Assert.That(view.transform.position.y - view.transform.localScale.y * 0.5f, Is.EqualTo(0f).Within(0.001f),
                "The ruin's base is on the floor.");
        }

        private StructureView CreatePointView(PointTarget point)
        {
            GameObject cube = CreateCube(scale: Vector3.one);
            StructureView view = cube.AddComponent<StructureView>();
            view.Bind(point, "Главная точка", "Главная точка разрушена");
            return view;
        }

        private StructureView CreateGateView(Gate gate)
        {
            GameObject cube = CreateCube(scale: Vector3.one);
            StructureView view = cube.AddComponent<StructureView>();
            view.Bind(gate, "Ворота", "Ворота разрушены", GateTint);
            return view;
        }

        private GameObject CreateCube(Vector3 scale)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.transform.position = CubePosition;
            cube.transform.localScale = scale;
            _createdObjects.Add(cube);
            return cube;
        }

        private static TextMesh Label(StructureView view)
        {
            return view.GetComponentInChildren<TextMesh>();
        }

        private static string LabelText(StructureView view)
        {
            return Label(view).text;
        }

        private static Color TintOf(StructureView view)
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
