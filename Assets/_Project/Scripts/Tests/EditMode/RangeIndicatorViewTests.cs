using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    // Вид кольца радиуса атаки на реальных зависимостях: сетка, постройки, выделение и режим стройки.
    // Объект вида, как в префабе, несёт MeshFilter и MeshRenderer; Tick вызывается руками, без кадров.
    public sealed class RangeIndicatorViewTests
    {
        private const int DefaultSegments = 64;
        private const int PreviewPaletteIndex = 2;
        private const int NonAttackPaletteIndex = 1;

        private static readonly Vector2Int TowerCell = BuildingTestWorld.BuildableCell;
        private static readonly Vector2Int EmptyCell = BuildingTestWorld.SecondBuildableCell;

        private BuildingTestWorld _world;
        private BuildingSystem _buildings;
        private BuildingPlacementView _placement;
        private RangeIndicatorView _view;
        private MeshFilter _meshFilter;
        private MeshRenderer _meshRenderer;
        private AttackBuildingConfig _attackConfig;
        private AttackBuildingConfig _previewConfig;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld(cellSize: 2f);
            _buildings = _world.CreateBuildingSystem();
            _attackConfig = CreateAttackConfig("watchtower", minRange: 1f, range: 5f);
            _previewConfig = CreateAttackConfig("trebuchet", minRange: 2f, range: 7f);
            BasicBuildingConfig basicConfig = _world.CreateBasicConfig("house", "House");

            GameObject placementHost = _world.Track(new GameObject("RangeIndicatorPlacementHost"));
            _placement = placementHost.AddComponent<BuildingPlacementView>();
            _placement.Initialize(
                _world.Grid,
                _world.Selection,
                _buildings,
                new BuildingConfigBase[] { _attackConfig, basicConfig, _previewConfig });

            GameObject indicatorHost = _world.Track(new GameObject("RangeIndicator"));
            _meshFilter = indicatorHost.AddComponent<MeshFilter>();
            _meshRenderer = indicatorHost.AddComponent<MeshRenderer>();
            _view = indicatorHost.AddComponent<RangeIndicatorView>();
            _view.Initialize(_world.Grid, _buildings, _world.Selection, _placement);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            if (_view != null)
            {
                _view.Dispose();
                _view = null;
            }

            if (_placement != null)
            {
                _placement.Dispose();
                _placement = null;
            }

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            _buildings = null;
            _meshFilter = null;
            _meshRenderer = null;
            _attackConfig = null;
            _previewConfig = null;
        }

        [Test]
        public void Tick_HoveredPlacedTower_ShowsRingAtTowerCellWithTowerRadii()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);

            _view.Tick();

            AssertRingVisible();
            AssertRingPosition(TowerCell);
            AssertRingRadii(
                _attackConfig.MinRange * _world.Grid.CellSize,
                _attackConfig.Range * _world.Grid.CellSize);
        }

        [Test]
        public void Tick_HoverMovedToNonTowerCell_HidesRing()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            AssertRingVisible();

            _world.Selection.SetHover(EmptyCell);
            _view.Tick();

            AssertRingHidden();
        }

        [Test]
        public void Tick_PlacementPreviewAttackConfig_WinsOverHoveredTower()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _placement.SelectPaletteIndex(PreviewPaletteIndex);

            _view.Tick();

            AssertRingVisible();
            AssertRingPosition(TowerCell);
            AssertRingRadii(
                _previewConfig.MinRange * _world.Grid.CellSize,
                _previewConfig.Range * _world.Grid.CellSize);

            _world.Selection.SetHover(EmptyCell);
            _view.Tick();

            AssertRingVisible();
            AssertRingPosition(EmptyCell);
            AssertRingRadii(
                _previewConfig.MinRange * _world.Grid.CellSize,
                _previewConfig.Range * _world.Grid.CellSize);
        }

        [Test]
        public void Tick_NonAttackPlacementConfigOverEmptyCell_HidesRing()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            AssertRingVisible();

            _world.Selection.SetHover(EmptyCell);
            _placement.SelectPaletteIndex(NonAttackPaletteIndex);
            _view.Tick();

            AssertRingHidden();
        }

        [Test]
        public void Tick_DemolishMode_HidesRing()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            AssertRingVisible();

            _placement.ToggleDemolishMode();
            _view.Tick();

            AssertRingHidden();
        }

        [Test]
        public void Tick_NoModeAndNoHover_HidesRing()
        {
            _view.Tick();
            AssertRingHidden();

            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            AssertRingVisible();

            _world.Selection.SetHover(null);
            _view.Tick();

            AssertRingHidden();
        }

        [Test]
        public void Hide_DisablesRendererAndKeepsTheBuiltMesh()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            Mesh mesh = _meshFilter.sharedMesh;
            Assert.That(mesh, Is.Not.Null);

            _view.Hide();

            Assert.That(_meshRenderer.enabled, Is.False);
            Assert.That(_meshFilter.sharedMesh, Is.SameAs(mesh));
        }

        [Test]
        public void Dispose_DestroysTheMeshAndIsIdempotent()
        {
            PlaceTower(_attackConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            Mesh mesh = _meshFilter.sharedMesh;
            Assert.That(mesh, Is.Not.Null);

            _view.Dispose();

            Assert.That(mesh == null, Is.True, "The cached mesh is destroyed.");
            Assert.That(_meshFilter.sharedMesh == null, Is.True);
            Assert.That(_meshRenderer.enabled, Is.False);
            Assert.DoesNotThrow(() => _view.Dispose());
        }

        [Test]
        public void Tick_MinRangeZero_ShowsFullDisk()
        {
            AttackBuildingConfig diskConfig = CreateAttackConfig("disk_tower", minRange: 0f, range: 4f);
            PlaceTower(diskConfig, TowerCell);
            _world.Selection.SetHover(TowerCell);

            _view.Tick();

            AssertRingVisible();
            AssertRingRadii(0f, 4f * _world.Grid.CellSize);

            Mesh mesh = _meshFilter.sharedMesh;
            Assert.That(mesh.vertices.Length, Is.EqualTo(1 + DefaultSegments),
                "A zero MinRange ring is a disk with one centre vertex.");
            int centreVertices = 0;
            foreach (Vector3 vertex in mesh.vertices)
            {
                if (vertex.x * vertex.x + vertex.z * vertex.z < 1e-10f)
                {
                    centreVertices++;
                }
            }

            Assert.That(centreVertices, Is.EqualTo(1));
        }

        [Test]
        public void Tick_MovingBetweenTowersWithSameRadii_ReusesTheMesh()
        {
            PlaceTower(_attackConfig, TowerCell);
            PlaceTower(_attackConfig, EmptyCell);
            _world.Selection.SetHover(TowerCell);
            _view.Tick();
            Mesh mesh = _meshFilter.sharedMesh;
            Assert.That(mesh, Is.Not.Null);

            _world.Selection.SetHover(EmptyCell);
            _view.Tick();

            AssertRingVisible();
            Assert.That(_meshFilter.sharedMesh, Is.SameAs(mesh), "A moved hover only moves the transform.");
            AssertRingPosition(EmptyCell);
        }

        private AttackBuildingConfig CreateAttackConfig(string id, float minRange, float range)
        {
            AttackBuildingConfig config = _world.Track(ScriptableObject.CreateInstance<AttackBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = id;
            serialized.FindProperty("_prefab").objectReferenceValue = _world.CreatePrefabStub(id + "Prefab");
            serialized.FindProperty("_maxHp").intValue = 100;
            serialized.FindProperty("_category").intValue = (int)BuildingCategory.Defense;
            serialized.FindProperty("_damage").floatValue = 10f;
            serialized.FindProperty("_range").floatValue = range;
            serialized.FindProperty("_minRange").floatValue = minRange;
            serialized.FindProperty("_attackInterval").floatValue = 1f;
            serialized.FindProperty("_aoeRadius").floatValue = 0f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private AttackBuilding PlaceTower(AttackBuildingConfig config, Vector2Int cell)
        {
            Assert.That(_buildings.TryPlace(config, cell, out BuildingBase building), Is.True);
            Assert.That(building, Is.InstanceOf<AttackBuilding>());
            return (AttackBuilding)building;
        }

        private void AssertRingVisible()
        {
            Assert.That(_meshRenderer.enabled, Is.True);
            Assert.That(_meshFilter.sharedMesh, Is.Not.Null);
        }

        private void AssertRingHidden()
        {
            Assert.That(_meshRenderer.enabled, Is.False);
        }

        private void AssertRingPosition(Vector2Int cell)
        {
            Vector3 center = _world.Grid.CellToWorldCenter(cell);
            Vector3 position = _view.transform.position;
            Assert.That(position.x, Is.EqualTo(center.x).Within(1e-4f));
            Assert.That(position.y, Is.EqualTo(0.03f).Within(1e-5f));
            Assert.That(position.z, Is.EqualTo(center.z).Within(1e-4f));
        }

        private void AssertRingRadii(float innerRadius, float outerRadius)
        {
            Mesh mesh = _meshFilter.sharedMesh;
            Assert.That(mesh, Is.Not.Null);

            float minRadius = float.MaxValue;
            float maxRadius = float.MinValue;
            foreach (Vector3 vertex in mesh.vertices)
            {
                float radius = Mathf.Sqrt(vertex.x * vertex.x + vertex.z * vertex.z);
                minRadius = Mathf.Min(minRadius, radius);
                maxRadius = Mathf.Max(maxRadius, radius);
            }

            Assert.That(minRadius, Is.EqualTo(innerRadius).Within(1e-4f));
            Assert.That(maxRadius, Is.EqualTo(outerRadius).Within(1e-4f));
        }
    }
}
