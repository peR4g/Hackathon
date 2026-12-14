using System;
using System.Collections.Generic;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class RecruitFlowTests
    {
        private const string Barracks = "Казарма (2, 3)";
        private const string OtherBarracks = "Казарма (-4, 0)";

        // карта 13x13 (клетка (6,6) — мировой ноль): ратуша 1x1, внутренняя зона 3x3, кольцо стены, коридор в одну клетку
        private static readonly Vector2Int ZoneCell = new Vector2Int(5, 5);
        private static readonly Vector2Int WallCell = new Vector2Int(4, 5);
        private static readonly Vector2Int CorridorCell = new Vector2Int(3, 5);
        private static readonly Vector2Int TownHallCell = new Vector2Int(6, 6);
        private static readonly Vector2Int ExteriorCell = new Vector2Int(1, 5);

        private const int AnotherArmy = 0;

        // клетки, где точке армии стоять нельзя
        public enum Blocked
        {
            Wall,
            TownHall,
            Exterior
        }

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();

        private GridSystem _grid;
        private CombatDeployment _deployment;
        private UnitCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);

            GridConfig gridConfig = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(gridConfig);
            SerializedObject gridSerialized = new SerializedObject(gridConfig);
            gridSerialized.FindProperty("_width").intValue = 13;
            gridSerialized.FindProperty("_height").intValue = 13;
            gridSerialized.FindProperty("_cellSize").floatValue = 1f;
            gridSerialized.FindProperty("_townHallSize").vector2IntValue = Vector2Int.one;
            gridSerialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(3, 3);
            gridSerialized.FindProperty("_unitCorridorWidth").intValue = 1;
            gridSerialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            gridSerialized.ApplyModifiedPropertiesWithoutUndo();

            _grid = Track(new GridSystem(gridConfig));
            _deployment = Track(new CombatDeployment(_grid));
            _catalog = CreateCatalog(
                new[] { "melee", "archer" },
                new[] { "Мечник", "Лучник" },
                new CombatUnitConfig[] { CreateUnitConfig("Ally", wallOnly: false), CreateUnitConfig("Archer", wallOnly: true) });
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            for (int i = _disposables.Count - 1; i >= 0; i--)
            {
                if (_disposables[i] != null)
                {
                    _disposables[i].Dispose();
                }
            }

            _disposables.Clear();
            _grid = null;
            _deployment = null;
            _catalog = null;

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        // ---------- Открытие ----------

        [Test]
        public void Open_OffersUnitsOfBarracksAndCatalog_InBarracksOrder_SkippingUnknownIds()
        {
            RecruitFlow flow = CreateFlow();
            int changed = 0;
            flow.Changed += delegate { changed++; };

            Assert.That(flow.TryOpen(Barracks, new[] { "bowman", "archer", "melee" }, out string skippedIds), Is.True);

            Assert.That(skippedIds, Is.EqualTo("bowman"));
            Assert.That(flow.Options, Has.Count.EqualTo(2));
            Assert.That(flow.Options[0].Id, Is.EqualTo("archer"));
            Assert.That(flow.Options[1].Id, Is.EqualTo("melee"));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
            Assert.That(flow.SourceName, Is.EqualTo(Barracks));
            Assert.That(changed, Is.EqualTo(1));
        }

        [Test]
        public void Open_SelectsTheFirstUnit_WithAFullWarriorSquad()
        {
            RecruitFlow flow = CreateFlow();

            Assert.That(flow.TryOpen(Barracks, new[] { "melee", "archer" }, out _), Is.True);

            Assert.That(flow.SelectedIndex, Is.EqualTo(0));
            Assert.That(flow.Selected.Value.Id, Is.EqualTo("melee"));
            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.WarriorSquadSize), "Warriors always come in full squads of five.");
        }

        // отряд полного состава зависит от типа: лучники идут по четыре
        [Test]
        public void Select_ArcherSwitchesToTheArcherSquadSize_WarriorBackToFive()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee", "archer" }, out _), Is.True);

            Assert.That(flow.TrySelect(1), Is.True);
            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.ArcherSquadSize), "Archers always come in squads of four.");

            Assert.That(flow.TrySelect(0), Is.True);
            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.WarriorSquadSize), "Back to the warrior squad.");
        }

        [Test]
        public void Open_IgnoresTheBarracksQueueSize()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.WarriorSquadSize));
        }

        [Test]
        public void Open_WhenBarracksUnlocksNothingKnown_Fails_AndStaysIdle()
        {
            RecruitFlow flow = CreateFlow();

            Assert.That(flow.TryOpen(Barracks, new[] { "bowman", "knight" }, out string skippedIds), Is.False);

            Assert.That(skippedIds, Is.EqualTo("bowman, knight"));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle));
            Assert.That(flow.Options, Is.Empty);
        }

        [Test]
        public void Open_WhenNothingIsKnown_ClosesThePreviousRecruit()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.TryOpen(OtherBarracks, new[] { "bowman" }, out _), Is.False);

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle));
            Assert.That(flow.SourceName, Is.Empty);
        }

        [Test]
        public void Open_WhileOpen_ReplacesTheOrder()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee", "archer" }, out _), Is.True);
            flow.TrySelect(1);

            Assert.That(flow.TryOpen(OtherBarracks, new[] { "archer" }, out _), Is.True);

            Assert.That(flow.SourceName, Is.EqualTo(OtherBarracks));
            Assert.That(flow.Options, Has.Count.EqualTo(1));
            Assert.That(flow.SelectedIndex, Is.EqualTo(0));
            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.ArcherSquadSize), "A new order takes the squad size of its own unit.");
        }

        [Test]
        public void Open_WithInvalidArguments_Throws()
        {
            RecruitFlow flow = CreateFlow();

            Assert.Throws<ArgumentException>(() => flow.TryOpen(" ", new[] { "melee" }, out _));
            Assert.Throws<ArgumentNullException>(() => flow.TryOpen(Barracks, null, out _));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle), "A rejected open changes nothing.");
        }

        [Test]
        public void Constructor_WithoutCatalogOrCellCheck_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new RecruitFlow(null, CanPlaceArmyPoint));
            Assert.Throws<ArgumentNullException>(() => new RecruitFlow(_catalog, null));
        }

        // ---------- Выбор юнита ----------

        [Test]
        public void TrySelect_PicksAnotherUnit_AndTakesItsSquadSize()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee", "archer" }, out _), Is.True);
            Assert.That(flow.TrySelect(1), Is.True);

            Assert.That(flow.Selected.Value.Id, Is.EqualTo("archer"));
            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.ArcherSquadSize), "Choosing the archer switches to the archer squad.");
        }

        [Test]
        public void TrySelect_WithIndexOutsideOptions_ChangesNothing(
            [Values(-1, 2)] int optionIndex)
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee", "archer" }, out _), Is.True);

            Assert.That(flow.TrySelect(optionIndex), Is.False);
            Assert.That(flow.SelectedIndex, Is.EqualTo(0));
        }

        // ---------- Постановка точки армии ----------

        [Test]
        public void TryPlace_BeforeConfirm_IsIgnored()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            int requested = 0;
            flow.ArmyRequested += delegate { requested++; };

            Assert.That(flow.TryPlace(ZoneCell), Is.False);
            Assert.That(requested, Is.EqualTo(0));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
        }

        [Test]
        public void TryPlace_OnFreeCell_RequestsTheChosenArmyOnce_AndCloses()
        {
            RecruitFlow flow = CreateFlow();
            // выбран не первый юнит списка: мечник, а не лучник (лучнику нужна стена)
            Assert.That(flow.TryOpen(Barracks, new[] { "archer", "melee" }, out _), Is.True);
            flow.TrySelect(1);
            Assert.That(flow.Count, Is.EqualTo(RecruitFlow.WarriorSquadSize));
            Assert.That(flow.TryConfirm(), Is.True);

            int requested = 0;
            UnitCatalog.Unit requestedUnit = default;
            int requestedCount = 0;
            Vector2Int requestedCell = default;
            flow.ArmyRequested += delegate(UnitCatalog.Unit unit, int count, Vector2Int cell)
            {
                requested++;
                requestedUnit = unit;
                requestedCount = count;
                requestedCell = cell;
            };

            Assert.That(flow.TryPlace(ZoneCell), Is.True);

            Assert.That(requested, Is.EqualTo(1));
            Assert.That(requestedUnit.Id, Is.EqualTo("melee"));
            Assert.That(requestedCount, Is.EqualTo(RecruitFlow.WarriorSquadSize), "The whole warrior squad is requested.");
            Assert.That(requestedCell, Is.EqualTo(ZoneCell));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle));
            Assert.That(flow.Options, Is.Empty);
            Assert.That(flow.SelectedIndex, Is.EqualTo(-1));
        }

        [Test]
        public void TryPlace_InCorridor_IsAccepted()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();

            Assert.That(flow.TryPlace(CorridorCell), Is.True, "The corridor is where the grid allows units to stand.");
        }

        [Test]
        public void TryPlace_WhereUnitsCannotStand_IsRejected_AndStaysPlacing(
            [Values(Blocked.Wall, Blocked.TownHall, Blocked.Exterior)] Blocked where)
        {
            Vector2Int cell = CellOf(where);
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();
            int rejected = 0;
            int requested = 0;
            flow.PlacementRejected += delegate { rejected++; };
            flow.ArmyRequested += delegate { requested++; };

            Assert.That(flow.TryPlace(cell), Is.False);

            Assert.That(rejected, Is.EqualTo(1));
            Assert.That(requested, Is.EqualTo(0));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing), "The player can pick another cell.");
            Assert.That(flow.TryPlace(ZoneCell), Is.True, "A good cell still finishes the order.");
        }

        [Test]
        public void TryPlace_OnAnotherArmyStation_IsRejected()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(_deployment.TryReserveStation(AnotherArmy, CreateUnit(), ZoneCell), Is.True);
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();

            Assert.That(flow.TryPlace(ZoneCell), Is.False, "A station cell belongs to the army standing on it.");
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        // ---------- Куда какого юнита можно поставить ----------

        [Test]
        public void TryPlace_Archer_OnWallCell_RequestsTheArcherArmy()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "archer" }, out _), Is.True);
            flow.TryConfirm();
            string requestedId = null;
            flow.ArmyRequested += delegate(UnitCatalog.Unit unit, int count, Vector2Int cell) { requestedId = unit.Id; };

            Assert.That(flow.TryPlace(WallCell), Is.True, "An archer is placed on a wall cell.");

            Assert.That(requestedId, Is.EqualTo("archer"));
        }

        [Test]
        public void TryPlace_Archer_OnGroundCell_IsRejected()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "archer" }, out _), Is.True);
            flow.TryConfirm();
            int requested = 0;
            flow.ArmyRequested += delegate { requested++; };

            Assert.That(flow.TryPlace(ZoneCell), Is.False, "An archer cannot stand on the ground inside the base.");
            Assert.That(requested, Is.Zero);
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void TryPlace_Melee_OnWallCell_IsRejected()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();

            Assert.That(flow.TryPlace(WallCell), Is.False, "Only archers are placed on walls.");
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void TryPlace_Archer_OnWallCellOfAnotherArmy_IsRejected()
        {
            Assert.That(_deployment.TryReserveStation(AnotherArmy, CreateUnit(), WallCell, onWall: true), Is.True);
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "archer" }, out _), Is.True);
            flow.TryConfirm();

            Assert.That(flow.TryPlace(WallCell), Is.False, "One wall cell hosts one army.");
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void TryPlace_OnCellFreedByBuilding_IsAccepted()
        {
            Assert.That(_grid.TryOccupy(ZoneCell, CellOccupantType.Building), Is.True);
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();
            Assert.That(flow.TryPlace(ZoneCell), Is.False, "A building stands in the way.");

            Assert.That(_grid.TryRelease(ZoneCell), Is.True);

            Assert.That(flow.TryPlace(ZoneCell), Is.True, "Once the building is gone the cell is free again.");
        }

        [Test]
        public void TryPlace_ArmyHandlerSeesClosedRecruit_AndMayReopenIt()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();
            flow.ArmyRequested += delegate
            {
                Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle), "The recruit closes before the army appears.");
                flow.TryOpen(OtherBarracks, new[] { "archer" }, out _);
            };

            Assert.That(flow.TryPlace(ZoneCell), Is.True);

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
            Assert.That(flow.Options[0].Id, Is.EqualTo("archer"));
        }

        // ---------- Отмена ----------

        [Test]
        public void Cancel_ClosesTheRecruitFromEitherPhase(
            [Values(RecruitFlow.Phase.Choosing, RecruitFlow.Phase.Placing)] RecruitFlow.Phase phase)
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            if (phase == RecruitFlow.Phase.Placing)
            {
                flow.TryConfirm();
            }

            int changed = 0;
            int requested = 0;
            flow.Changed += delegate { changed++; };
            flow.ArmyRequested += delegate { requested++; };
            flow.Cancel();

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle));
            Assert.That(flow.SourceName, Is.Empty);
            Assert.That(flow.Options, Is.Empty);
            Assert.That(changed, Is.EqualTo(1), "The panel is told to close.");
            Assert.That(flow.TryPlace(ZoneCell), Is.False, "A cancelled order spawns nothing.");
            Assert.That(requested, Is.EqualTo(0));
        }

        [Test]
        public void Cancel_WhenIdle_RaisesNoChanged()
        {
            RecruitFlow flow = CreateFlow();
            int changed = 0;
            flow.Changed += delegate { changed++; };

            flow.Cancel();

            Assert.That(changed, Is.EqualTo(0));
        }

        [Test]
        public void CancelPlacement_WhilePlacing_ClosesTheRecruit()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            flow.TryConfirm();

            int changed = 0;
            flow.Changed += delegate { changed++; };
            flow.CancelPlacement();

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Idle));
            Assert.That(changed, Is.EqualTo(1), "The panel is told to close.");
            Assert.That(flow.TryPlace(ZoneCell), Is.False, "A cancelled order spawns nothing.");
        }

        // Esc и короткий правый клик — общие жесты с гридом (выход из режима стройки, снятие выделения):
        // пока отряд выбирается, они не должны закрывать найм.
        [Test]
        public void CancelPlacement_WhileChoosing_KeepsTheRecruitOpen()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            int changed = 0;
            flow.Changed += delegate { changed++; };
            flow.CancelPlacement();

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
            Assert.That(flow.SourceName, Is.EqualTo(Barracks));
            Assert.That(flow.Options, Has.Count.EqualTo(1));
            Assert.That(changed, Is.EqualTo(0), "The open panel is left as it is.");
        }

        // ---------- Оплата и население ----------

        [Test]
        public void TryConfirm_Unaffordable_RaisesPurchaseRejectedAndStaysChoosing()
        {
            RecruitFlow flow = CreateFlow(canAfford: delegate { return false; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            string rejection = null;
            flow.PurchaseRejected += delegate(string reason) { rejection = reason; };

            Assert.That(flow.TryConfirm(), Is.False);

            Assert.That(rejection, Is.EqualTo("Не хватает ресурсов."));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
        }

        [Test]
        public void TryConfirm_NoPopulation_RaisesPurchaseRejectedAndStaysChoosing()
        {
            RecruitFlow flow = CreateFlow(canAddPopulation: delegate { return false; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            string rejection = null;
            flow.PurchaseRejected += delegate(string reason) { rejection = reason; };

            Assert.That(flow.TryConfirm(), Is.False);

            Assert.That(rejection, Is.EqualTo("Нет свободных мест населения."));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
        }

        [Test]
        public void TryConfirm_BothGatesPass_MovesToPlacing()
        {
            RecruitFlow flow = CreateFlow(
                canAfford: delegate { return true; },
                canAddPopulation: delegate { return true; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            int rejected = 0;
            flow.PurchaseRejected += delegate { rejected++; };

            Assert.That(flow.TryConfirm(), Is.True);

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
            Assert.That(rejected, Is.Zero);
        }

        [Test]
        public void TryConfirm_WithoutPredicates_AlwaysPasses()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.TryConfirm(), Is.True);

            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void TryPlace_UnaffordableAfterConfirm_RaisesPurchaseRejectedAndStaysPlacing()
        {
            bool affordable = true;
            RecruitFlow flow = CreateFlow(canAfford: delegate { return affordable; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            Assert.That(flow.TryConfirm(), Is.True);
            affordable = false;
            string rejection = null;
            int requested = 0;
            flow.PurchaseRejected += delegate(string reason) { rejection = reason; };
            flow.ArmyRequested += delegate { requested++; };

            Assert.That(flow.TryPlace(ZoneCell), Is.False);

            Assert.That(rejection, Is.EqualTo("Не хватает ресурсов."));
            Assert.That(requested, Is.Zero);
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void TryPlace_NoPopulationAfterConfirm_RaisesPurchaseRejectedAndStaysPlacing()
        {
            bool hasPopulation = true;
            RecruitFlow flow = CreateFlow(canAddPopulation: delegate { return hasPopulation; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            Assert.That(flow.TryConfirm(), Is.True);
            hasPopulation = false;
            string rejection = null;
            int requested = 0;
            flow.PurchaseRejected += delegate(string reason) { rejection = reason; };
            flow.ArmyRequested += delegate { requested++; };

            Assert.That(flow.TryPlace(ZoneCell), Is.False);

            Assert.That(rejection, Is.EqualTo("Нет свободных мест населения."));
            Assert.That(requested, Is.Zero);
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void TryConfirm_NoBarracksRoom_RaisesPurchaseRejectedAndStaysChoosing()
        {
            RecruitFlow flow = CreateFlow(canFitInBarracks: delegate { return false; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            string rejection = null;
            flow.PurchaseRejected += delegate(string reason) { rejection = reason; };

            Assert.That(flow.TryConfirm(), Is.False);

            Assert.That(rejection, Is.EqualTo("В казарме нет свободных мест."));
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Choosing));
        }

        [Test]
        public void TryPlace_NoBarracksRoomAfterConfirm_RaisesPurchaseRejectedAndStaysPlacing()
        {
            bool hasRoom = true;
            RecruitFlow flow = CreateFlow(canFitInBarracks: delegate { return hasRoom; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);
            Assert.That(flow.TryConfirm(), Is.True);
            hasRoom = false;
            string rejection = null;
            int requested = 0;
            flow.PurchaseRejected += delegate(string reason) { rejection = reason; };
            flow.ArmyRequested += delegate { requested++; };

            Assert.That(flow.TryPlace(ZoneCell), Is.False);

            Assert.That(rejection, Is.EqualTo("В казарме нет свободных мест."));
            Assert.That(requested, Is.Zero);
            Assert.That(flow.CurrentPhase, Is.EqualTo(RecruitFlow.Phase.Placing));
        }

        [Test]
        public void CanFitInBarracks_PredicateSeesSquadSize()
        {
            int seen = 0;
            RecruitFlow flow = CreateFlow(canFitInBarracks: delegate(int count) { seen = count; return true; });
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.CanFitInBarracks, Is.True);
            Assert.That(seen, Is.EqualTo(RecruitFlow.WarriorSquadSize));
        }

        [Test]
        public void CanFitInBarracks_NullPredicate_IsTrue()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.CanFitInBarracks, Is.True);
        }

        [Test]
        public void CanAffordSelected_NullPredicate_IsTrue()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.CanAffordSelected, Is.True);
        }

        [Test]
        public void CanAffordSelected_WithoutSelection_IsFalse()
        {
            RecruitFlow flow = CreateFlow();

            Assert.That(flow.CanAffordSelected, Is.False);
        }

        [Test]
        public void CanAddPopulation_NullPredicate_IsTrue()
        {
            RecruitFlow flow = CreateFlow();
            Assert.That(flow.TryOpen(Barracks, new[] { "melee" }, out _), Is.True);

            Assert.That(flow.CanAddPopulation, Is.True);
        }

        [Test]
        public void CanAddPopulation_NoSelection_IsTrue()
        {
            RecruitFlow flow = CreateFlow();

            Assert.That(flow.CanAddPopulation, Is.True);
        }

        // ---------- Helpers ----------

        private static Vector2Int CellOf(Blocked where)
        {
            switch (where)
            {
                case Blocked.TownHall:
                    return TownHallCell;
                case Blocked.Exterior:
                    return ExteriorCell;
                default:
                    return WallCell;
            }
        }

        private RecruitFlow CreateFlow(
            Func<UnitCatalog.Unit, int, bool> canAfford = null,
            Func<int, bool> canAddPopulation = null,
            Func<int, bool> canFitInBarracks = null)
        {
            return new RecruitFlow(_catalog, CanPlaceArmyPoint, canAfford, canAddPopulation, canFitInBarracks);
        }

        // то же правило, что в CombatBootstrapper.CanPlaceArmyPoint: лучник — только на стену, остальные —
        // туда, где сетка разрешает юнитов
        private bool CanPlaceArmyPoint(UnitCatalog.Unit unit, Vector2Int cell)
        {
            return unit.Config.WallOnly ? _deployment.CanHostOnWall(cell) : _deployment.CanPlaceStation(cell);
        }

        private T Track<T>(T disposable)
            where T : IDisposable
        {
            _disposables.Add(disposable);
            return disposable;
        }

        // союзник на маленькой фейковой сетке: для резерва станции важна только его ссылка
        private CombatUnit CreateUnit()
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            GuardStationActionSO action = ScriptableObject.CreateInstance<GuardStationActionSO>();
            UnitDiedEvent diedEvent = ScriptableObject.CreateInstance<UnitDiedEvent>();
            _createdObjects.Add(config);
            _createdObjects.Add(action);
            _createdObjects.Add(diedEvent);

            CombatSystem system = new CombatSystem(diedEvent);
            return system.Spawn(
                config,
                UnitTeam.Ally,
                new Vector3(0.5f, 0f, 0.5f),
                new PathfindingGrid(new FakeWalkabilityGrid(3, 3)),
                action);
        }

        private UnitCatalog CreateCatalog(string[] ids, string[] displayNames, CombatUnitConfig[] configs)
        {
            UnitCatalog catalog = ScriptableObject.CreateInstance<UnitCatalog>();
            _createdObjects.Add(catalog);

            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty units = serialized.FindProperty("_units");
            units.arraySize = ids.Length;
            for (int i = 0; i < ids.Length; i++)
            {
                SerializedProperty entry = units.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("_id").stringValue = ids[i];
                entry.FindPropertyRelative("_displayName").stringValue = displayNames[i];
                entry.FindPropertyRelative("_config").objectReferenceValue = configs[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private CombatUnitConfig CreateUnitConfig(string tag, bool wallOnly)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_unitTag").stringValue = tag;
            serialized.FindProperty("_isRanged").boolValue = wallOnly;
            serialized.FindProperty("_wallOnly").boolValue = wallOnly;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }
    }
}
