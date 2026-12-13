using System.Reflection;
using Hackathon.Buildings;
using Hackathon.Core;
using NUnit.Framework;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class BuildingPlacementViewTests
    {
        private BuildingTestWorld _world;
        private BuildingSystem _buildings;
        private BuildingPlacementView _view;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld();
            _buildings = _world.CreateBuildingSystem();
            GameObject host = _world.Track(new GameObject("BuildingPlacementViewHost"));
            _view = host.AddComponent<BuildingPlacementView>();
            BuildingConfigBase[] palette =
            {
                _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8),
                _world.CreateBasicConfig("wall_dummy", "Wall Dummy")
            };
            _view.Initialize(_world.Grid, _world.Selection, _buildings, palette);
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

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            _buildings = null;
        }

        // ---------- SelectPaletteIndex (5) ----------

        [Test]
        public void SelectPaletteIndex_ValidIndex_SelectsAndRaisesModeChangedOnce()
        {
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.SelectPaletteIndex(1);

            Assert.That(_view.SelectedIndex, Is.EqualTo(1));
            Assert.That(_view.IsDemolishMode, Is.False);
            Assert.That(modeChangedCount, Is.EqualTo(1));
        }

        [Test]
        public void SelectPaletteIndex_SameIndex_ExitsAndRaisesModeChangedOnce()
        {
            _view.SelectPaletteIndex(0);
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.SelectPaletteIndex(0);

            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
            Assert.That(_view.IsDemolishMode, Is.False);
            Assert.That(modeChangedCount, Is.EqualTo(1));
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void SelectPaletteIndex_OutOfRange_IgnoredWithoutEvent(int index)
        {
            _view.SelectPaletteIndex(0);
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.SelectPaletteIndex(index);

            Assert.That(_view.SelectedIndex, Is.EqualTo(0));
            Assert.That(modeChangedCount, Is.EqualTo(0));
        }

        [Test]
        public void SelectPaletteIndex_WhileDemolishing_ClearsDemolishMode()
        {
            _view.ToggleDemolishMode();
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.SelectPaletteIndex(0);

            Assert.That(_view.SelectedIndex, Is.EqualTo(0));
            Assert.That(_view.IsDemolishMode, Is.False);
            Assert.That(modeChangedCount, Is.EqualTo(1));
        }

        // ---------- StepPalette (4) ----------

        [Test]
        public void StepPalette_FromIdleForward_SelectsFirstEntry()
        {
            _view.StepPalette(1);

            Assert.That(_view.SelectedIndex, Is.EqualTo(0));
            Assert.That(_view.IsDemolishMode, Is.False);
        }

        [Test]
        public void StepPalette_FromIdleBackward_SelectsLastEntry()
        {
            _view.StepPalette(-1);

            Assert.That(_view.SelectedIndex, Is.EqualTo(1));
            Assert.That(_view.IsDemolishMode, Is.False);
        }

        [Test]
        public void StepPalette_FromLastForward_WrapsToFirstEntry()
        {
            _view.SelectPaletteIndex(1);

            _view.StepPalette(1);

            Assert.That(_view.SelectedIndex, Is.EqualTo(0));
        }

        [Test]
        public void StepPalette_WhileDemolishing_ClearsDemolishMode()
        {
            _view.ToggleDemolishMode();

            _view.StepPalette(1);

            Assert.That(_view.SelectedIndex, Is.EqualTo(0));
            Assert.That(_view.IsDemolishMode, Is.False);
        }

        // ---------- ToggleDemolishMode (2) ----------

        [Test]
        public void ToggleDemolishMode_FromBuildMode_ClearsSelectedIndex()
        {
            _view.SelectPaletteIndex(0);

            _view.ToggleDemolishMode();

            Assert.That(_view.IsDemolishMode, Is.True);
            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
        }

        [Test]
        public void ToggleDemolishMode_Twice_ReturnsToIdleAndRaisesTwice()
        {
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.ToggleDemolishMode();
            _view.ToggleDemolishMode();

            Assert.That(_view.IsDemolishMode, Is.False);
            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
            Assert.That(modeChangedCount, Is.EqualTo(2));
        }

        // ---------- ExitMode (3) ----------

        [Test]
        public void ExitMode_FromBuildMode_ClearsAndRaisesOnce()
        {
            _view.SelectPaletteIndex(0);
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.ExitMode();

            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
            Assert.That(_view.IsDemolishMode, Is.False);
            Assert.That(modeChangedCount, Is.EqualTo(1));
        }

        [Test]
        public void ExitMode_FromDemolishMode_ClearsAndRaisesOnce()
        {
            _view.ToggleDemolishMode();
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.ExitMode();

            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
            Assert.That(_view.IsDemolishMode, Is.False);
            Assert.That(modeChangedCount, Is.EqualTo(1));
        }

        [Test]
        public void ExitMode_WhenIdle_RaisesNothing()
        {
            int modeChangedCount = 0;
            _view.ModeChanged += () => modeChangedCount++;

            _view.ExitMode();

            Assert.That(modeChangedCount, Is.EqualTo(0));
        }

        // ---------- DemolishAtTarget (2) ----------

        [Test]
        public void DemolishAtTarget_SelectedCellWithBuilding_DemolishesIt()
        {
            BasicBuildingConfig config = _world.CreateBasicConfig();
            Assert.That(_buildings.TryPlace(config, BuildingTestWorld.BuildableCell, out _), Is.True);
            _world.Selection.SetHover(BuildingTestWorld.BuildableCell);
            _world.Selection.SelectHovered();
            _world.Selection.SetHover(null);

            _view.DemolishAtTarget();

            Assert.That(_buildings.TryGetBuilding(BuildingTestWorld.BuildableCell, out _), Is.False);
        }

        [Test]
        public void DemolishAtTarget_HoveredCellWithBuilding_DemolishesIt()
        {
            BasicBuildingConfig config = _world.CreateBasicConfig();
            Assert.That(_buildings.TryPlace(config, BuildingTestWorld.BuildableCell, out _), Is.True);
            _world.Selection.SetHover(BuildingTestWorld.BuildableCell);

            _view.DemolishAtTarget();

            Assert.That(_buildings.TryGetBuilding(BuildingTestWorld.BuildableCell, out _), Is.False);
        }

        // ---------- Dispose (1) ----------

        [Test]
        public void Dispose_ResetsModeAndClearsModeChanged()
        {
            _view.ToggleDemolishMode();
            _view.ModeChanged += () => { };

            _view.Dispose();

            Assert.That(_view.SelectedIndex, Is.EqualTo(-1));
            Assert.That(_view.IsDemolishMode, Is.False);
            FieldInfo modeChangedField = typeof(BuildingPlacementView).GetField(
                "ModeChanged",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(modeChangedField, Is.Not.Null);
            Assert.That(modeChangedField.GetValue(_view), Is.Null);
        }
    }
}
