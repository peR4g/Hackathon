using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Grid;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class BuildingSystemTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);
        private static readonly Vector2Int BuildableCell = new Vector2Int(5, 5);

        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();
        private readonly List<IDisposable> _disposables = new List<IDisposable>();
        private readonly List<BuildingSystem> _systems = new List<BuildingSystem>();

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

            foreach (BuildingSystem system in _systems)
            {
                if (system != null)
                {
                    system.Dispose();
                }
            }

            _systems.Clear();

            foreach (IDisposable disposable in _disposables)
            {
                if (disposable != null)
                {
                    disposable.Dispose();
                }
            }

            _disposables.Clear();

            foreach (UnityEngine.Object createdObject in _createdObjects)
            {
                if (createdObject != null)
                {
                    UnityEngine.Object.DestroyImmediate(createdObject);
                }
            }

            _createdObjects.Clear();
        }

        // ---------- Construction ----------

        [Test]
        public void Constructor_NullGrid_ThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new BuildingSystem(null, new FakeCostHandler()));

            Assert.That(exception.ParamName, Is.EqualTo("grid"));
        }

        [Test]
        public void Constructor_NullCostHandler_ThrowsArgumentNullException()
        {
            ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
                () => new BuildingSystem(CreateGrid(), null));

            Assert.That(exception.ParamName, Is.EqualTo("costHandler"));
        }

        // ---------- Config validation ----------

        [Test]
        public void TryValidate_ValidConfig_ReturnsTrue()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 10) },
                demolishCost: new[] { new ResourceAmount(ResourceType.Wood, 2) });

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.BuildCost.Count, Is.EqualTo(1));
            Assert.That(config.DemolishCost.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryValidate_EmptyId_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(id: "");

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_id"));
        }

        [Test]
        public void TryValidate_NonPositiveMaxHp_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(maxHp: 0);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_maxHp"));
        }

        [Test]
        public void TryValidate_NullPrefab_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_prefab").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_prefab"));
        }

        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(2, 1)]
        [TestCase(1, 2)]
        [TestCase(-1, 1)]
        public void TryValidate_InvalidFootprint_Fails(int x, int y)
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(x, y));

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("Footprint"));
        }

        [Test]
        public void TryValidate_InvalidCostAmount_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 0) });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_buildCost"));
        }

        [Test]
        public void TryValidate_DuplicateCostType_Fails()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[]
                {
                    new ResourceAmount(ResourceType.Wood, 1),
                    new ResourceAmount(ResourceType.Wood, 2)
                });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("duplicate"));
        }

        // ---------- Factory & footprint ----------

        [Test]
        public void CreateBuilding_ReturnsBasicBuildingWithConfigAndOrigin()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            BuildingBase building = config.CreateBuilding(BuildableCell);
            _disposables.Add(building);

            Assert.That(building, Is.InstanceOf<BasicBuilding>());
            Assert.That(building.Config, Is.SameAs(config));
            Assert.That(building.OriginCell, Is.EqualTo(BuildableCell));
            Assert.That(building.OccupiedCells.Count, Is.EqualTo(1));
            Assert.That(building.OccupiedCells[0], Is.EqualTo(BuildableCell));
            Assert.That(building.CurrentHp, Is.EqualTo(config.MaxHp));
        }

        [Test]
        public void CreateBuilding_ThreeByThreeFootprint_ReturnsNineCells()
        {
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(3, 3));
            BuildingBase building = config.CreateBuilding(new Vector2Int(6, 6));
            _disposables.Add(building);

            Assert.That(building.OccupiedCells.Count, Is.EqualTo(9));
            Assert.That(building.OccupiedCells, Does.Contain(new Vector2Int(5, 5)));
            Assert.That(building.OccupiedCells, Does.Contain(new Vector2Int(6, 6)));
            Assert.That(building.OccupiedCells, Does.Contain(new Vector2Int(7, 7)));
        }

        // ---------- Role configs (Stage 3) ----------
        // IDamageable is not re-tested for roles: every role class inherits BuildingBase.TakeDamage unchanged.

        [Test]
        public void TryValidate_ValidBoosterConfig_ReturnsTrue()
        {
            ResourceBuildingConfig target = CreateConfig<ResourceBuildingConfig>(id: "farm");
            BoosterBuildingConfig config = CreateBoosterConfig(radius: 2, bonusPercent: 20f, targets: new[] { target });

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.Radius, Is.EqualTo(2));
            Assert.That(config.BonusPercent, Is.EqualTo(20f));
            Assert.That(config.TargetConfigs, Is.EqualTo(new BuildingConfigBase[] { target }));
            Assert.That(config.CanBoost(target), Is.True);
        }

        [Test]
        public void TryValidate_BoosterZeroRadius_Fails()
        {
            BoosterBuildingConfig config = CreateBoosterConfig();
            Modify(config, serialized => serialized.FindProperty("_radius").intValue = 0);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_radius"));
        }

        [TestCase(0f)]
        [TestCase(-5f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_BoosterInvalidBonus_Fails(float bonusPercent)
        {
            BoosterBuildingConfig config = CreateBoosterConfig();
            Modify(config, serialized => serialized.FindProperty("_bonusPercent").floatValue = bonusPercent);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_bonusPercent"));
        }

        [Test]
        public void TryValidate_BoosterEmptyTargets_Fails()
        {
            BoosterBuildingConfig config = CreateBoosterConfig(targets: new BuildingConfigBase[0]);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_targetConfigs"));
        }

        [Test]
        public void TryValidate_BoosterUnsetTargets_Fails()
        {
            BoosterBuildingConfig config = CreateConfig<BoosterBuildingConfig>(id: "booster");

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_targetConfigs"));
        }

        [Test]
        public void TryValidate_BoosterNullTarget_Fails()
        {
            BoosterBuildingConfig config = CreateBoosterConfig(
                targets: new BuildingConfigBase[] { CreateConfig<ResourceBuildingConfig>(id: "farm"), null });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_targetConfigs"));
        }

        [Test]
        public void TryValidate_BoosterDuplicateTarget_Fails()
        {
            ResourceBuildingConfig farm = CreateConfig<ResourceBuildingConfig>(id: "farm");
            BoosterBuildingConfig config = CreateBoosterConfig(targets: new BuildingConfigBase[] { farm, farm });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_targetConfigs"));
        }

        [Test]
        public void TryValidate_BoosterSelfTarget_Fails()
        {
            BoosterBuildingConfig config = CreateConfig<BoosterBuildingConfig>(id: "mill");
            SetBoosterData(config, radius: 1, bonusPercent: 25f, targets: new BuildingConfigBase[] { config });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_targetConfigs"));
        }

        [Test]
        public void TryValidate_ValidTownHallConfig_ReturnsTrue()
        {
            ResourceBuildingConfig house = CreateConfig<ResourceBuildingConfig>(id: "house");
            TownHallBuildingConfig config = CreateConfig<TownHallBuildingConfig>(
                id: "townHall",
                footprint: new Vector2Int(3, 3));
            SetBoosterData(config, radius: 1, bonusPercent: 25f, targets: new BuildingConfigBase[] { house });

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.Footprint, Is.EqualTo(new Vector2Int(3, 3)));
        }

        [Test]
        public void TryValidate_TownHallConfig_UsesBoosterValidation()
        {
            TownHallBuildingConfig config = CreateConfig<TownHallBuildingConfig>(
                id: "townHall",
                footprint: new Vector2Int(3, 3));
            SetBoosterData(
                config,
                radius: 1,
                bonusPercent: float.NaN,
                targets: new BuildingConfigBase[] { CreateConfig<ResourceBuildingConfig>(id: "house") });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_bonusPercent"));
        }

        [Test]
        public void TryValidate_ValidResourceConfig_ReturnsTrue()
        {
            ResourceBuildingConfig config = CreateResourceConfig(output: 8);

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.ProducedResource, Is.EqualTo(ResourceType.Food));
            Assert.That(config.BaseOutputPerCycle, Is.EqualTo(8));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void TryValidate_ResourceNonPositiveOutput_Fails(int output)
        {
            ResourceBuildingConfig config = CreateResourceConfig(output: output);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_baseOutputPerCycle"));
        }

        [Test]
        public void TryValidate_ResourceUndefinedProducedResource_Fails()
        {
            ResourceBuildingConfig config = CreateResourceConfig();
            Modify(config, serialized => serialized.FindProperty("_producedResource").intValue = 99);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_producedResource"));
        }

        [Test]
        public void TryValidate_ValidRecruitConfig_ReturnsTrue()
        {
            RecruitBuildingConfig config = CreateRecruitConfig(unitIds: new[] { "melee", "ranged" }, maxUnits: 3);

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.UnlockedUnitIds, Is.EqualTo(new[] { "melee", "ranged" }));
            Assert.That(config.MaxUnits, Is.EqualTo(3));
        }

        [Test]
        public void TryValidate_RecruitEmptyIds_Fails()
        {
            RecruitBuildingConfig unset = CreateConfig<RecruitBuildingConfig>(id: "barracks");
            RecruitBuildingConfig empty = CreateRecruitConfig(unitIds: new string[0]);

            Assert.That(unset.TryValidate(out string unsetError), Is.False);
            Assert.That(unsetError, Does.Contain("_unlockedUnitIds"));
            Assert.That(empty.TryValidate(out string emptyError), Is.False);
            Assert.That(emptyError, Does.Contain("_unlockedUnitIds"));
        }

        [Test]
        public void TryValidate_RecruitBlankId_Fails()
        {
            RecruitBuildingConfig config = CreateRecruitConfig(unitIds: new[] { "melee", " " });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_unlockedUnitIds"));
        }

        [Test]
        public void TryValidate_RecruitDuplicateIds_Fails()
        {
            RecruitBuildingConfig config = CreateRecruitConfig(unitIds: new[] { "melee", "melee" });

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_unlockedUnitIds"));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void TryValidate_RecruitNonPositiveQueue_Fails(int maxUnits)
        {
            RecruitBuildingConfig config = CreateRecruitConfig(unitIds: new[] { "melee" }, maxUnits: maxUnits);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_maxUnits"));
        }

        [Test]
        public void TryValidate_ValidAttackConfig_ReturnsTrue()
        {
            AttackBuildingConfig config = CreateAttackConfig();

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.Damage, Is.EqualTo(8f));
            Assert.That(config.Range, Is.EqualTo(6f));
            Assert.That(config.AttackInterval, Is.EqualTo(1f));
            Assert.That(config.AoeRadius, Is.EqualTo(0f));
            Assert.That(config.IsAoe, Is.False);
        }

        [Test]
        public void TryValidate_ValidAoeAttackConfig_ReturnsTrue()
        {
            AttackBuildingConfig config = CreateAttackConfig(aoeRadius: 2f);

            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(config.IsAoe, Is.True);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_AttackInvalidDamage_Fails(float damage)
        {
            AttackBuildingConfig config = CreateAttackConfig(damage: damage);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_damage"));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_AttackInvalidRange_Fails(float range)
        {
            AttackBuildingConfig config = CreateAttackConfig(range: range);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_range"));
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_AttackInvalidInterval_Fails(float attackInterval)
        {
            AttackBuildingConfig config = CreateAttackConfig(attackInterval: attackInterval);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_attackInterval"));
        }

        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void TryValidate_AttackInvalidAoeRadius_Fails(float aoeRadius)
        {
            AttackBuildingConfig config = CreateAttackConfig(aoeRadius: aoeRadius);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_aoeRadius"));
        }

        // ---------- Role factories ----------

        [Test]
        public void CreateBuilding_BoosterConfig_ReturnsBoosterBuildingDelegatingToConfig()
        {
            ResourceBuildingConfig farm = CreateResourceConfig();
            BoosterBuildingConfig config = CreateBoosterConfig(radius: 2, bonusPercent: 20f, targets: new[] { farm });
            BoosterBuilding building = CreateBuildingAs<BoosterBuilding>(config);

            Assert.That(building.SourceConfig, Is.SameAs(config));
            Assert.That(building.Radius, Is.EqualTo(2));
            Assert.That(building.BonusPercent, Is.EqualTo(20f));
            Assert.That(building.TargetConfigs, Is.EqualTo(new BuildingConfigBase[] { farm }));
            Assert.That(building.CanBoost(farm), Is.True);
        }

        [Test]
        public void CreateBuilding_BoosterCanBoost_MatchesByAssetNotByClass()
        {
            ResourceBuildingConfig farm = CreateResourceConfig();
            ResourceBuildingConfig house = CreateConfig<ResourceBuildingConfig>(id: "house");
            BoosterBuilding booster = CreateBuildingAs<BoosterBuilding>(CreateBoosterConfig(targets: new[] { farm }));

            Assert.That(booster.CanBoost(farm), Is.True);
            Assert.That(booster.CanBoost(house), Is.False, "A different asset of the same class is not a target.");
            Assert.That(booster.CanBoost(null), Is.False);
        }

        [Test]
        public void CreateBuilding_TownHallConfig_ReturnsNonDemolishableTownHallBuilding()
        {
            ResourceBuildingConfig house = CreateConfig<ResourceBuildingConfig>(id: "house");
            TownHallBuildingConfig config = CreateConfig<TownHallBuildingConfig>(
                id: "townHall",
                footprint: new Vector2Int(3, 3));
            SetBoosterData(config, radius: 1, bonusPercent: 25f, targets: new BuildingConfigBase[] { house });

            TownHallBuilding building = CreateBuildingAs<TownHallBuilding>(config);

            Assert.That(building, Is.InstanceOf<IAdjacencyBooster>());
            Assert.That(building.CanDemolish, Is.False);
            Assert.That(building.OccupiedCells.Count, Is.EqualTo(9));
            Assert.That(building.SourceConfig, Is.SameAs(config));
            Assert.That(building.Radius, Is.EqualTo(1));
            Assert.That(building.BonusPercent, Is.EqualTo(25f));
            Assert.That(building.TargetConfigs, Is.EqualTo(new BuildingConfigBase[] { house }));
            Assert.That(building.CanBoost(house), Is.True);
        }

        [Test]
        public void CreateBuilding_PlaceableRoles_CanBeDemolished()
        {
            BoosterBuilding booster = CreateBuildingAs<BoosterBuilding>(CreateBoosterConfig());
            ResourceBuilding resource = CreateBuildingAs<ResourceBuilding>(CreateResourceConfig());
            RecruitBuilding recruit = CreateBuildingAs<RecruitBuilding>(CreateRecruitConfig());
            AttackBuilding attack = CreateBuildingAs<AttackBuilding>(CreateAttackConfig());

            Assert.That(booster.CanDemolish, Is.True);
            Assert.That(resource.CanDemolish, Is.True);
            Assert.That(recruit.CanDemolish, Is.True);
            Assert.That(attack.CanDemolish, Is.True);
        }

        [Test]
        public void CreateBuilding_ResourceConfig_ReturnsResourceBuildingWithEffectiveOutput()
        {
            ResourceBuilding building = CreateBuildingAs<ResourceBuilding>(CreateResourceConfig(output: 8));

            Assert.That(building.EffectiveOutput, Is.EqualTo(8f));
        }

        [Test]
        public void CreateBuilding_RecruitConfig_ReturnsRecruitBuildingExposingIdsAndCapacity()
        {
            RecruitBuilding building = CreateBuildingAs<RecruitBuilding>(
                CreateRecruitConfig(unitIds: new[] { "melee", "ranged" }, maxUnits: 3));

            Assert.That(building.UnlockedUnitIds, Is.EqualTo(new[] { "melee", "ranged" }));
            Assert.That(building.MaxUnits, Is.EqualTo(3));
        }

        [Test]
        public void RecruitBuilding_MaxUnits_FromConfig()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 4);

            Assert.That(building.MaxUnits, Is.EqualTo(4));
        }

        [Test]
        public void RecruitBuilding_AvailableUnits_StartsAtMax()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);

            Assert.That(building.AvailableUnits, Is.EqualTo(5));
        }

        [Test]
        public void TryRegisterRecruited_WithinMax_IncrementsAndReturnsTrue()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);

            Assert.That(building.TryRegisterRecruited(2), Is.True);

            Assert.That(building.AliveRecruited, Is.EqualTo(2));
            Assert.That(building.AvailableUnits, Is.EqualTo(3));
        }

        [Test]
        public void TryRegisterRecruited_OverMax_ReturnsFalseWithoutChange()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);
            Assert.That(building.TryRegisterRecruited(4), Is.True);

            Assert.That(building.TryRegisterRecruited(2), Is.False);

            Assert.That(building.AliveRecruited, Is.EqualTo(4));
            Assert.That(building.AvailableUnits, Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void TryRegisterRecruited_NonPositive_ReturnsFalse(int count)
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);

            Assert.That(building.TryRegisterRecruited(count), Is.False);

            Assert.That(building.AliveRecruited, Is.Zero);
            Assert.That(building.AvailableUnits, Is.EqualTo(5));
        }

        [Test]
        public void UnregisterRecruited_Decrements()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);
            Assert.That(building.TryRegisterRecruited(3), Is.True);

            building.UnregisterRecruited(2);

            Assert.That(building.AliveRecruited, Is.EqualTo(1));
            Assert.That(building.AvailableUnits, Is.EqualTo(4));
        }

        [Test]
        public void UnregisterRecruited_BelowZero_Clamps()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);
            Assert.That(building.TryRegisterRecruited(2), Is.True);

            building.UnregisterRecruited(5);

            Assert.That(building.AliveRecruited, Is.Zero);
            Assert.That(building.AvailableUnits, Is.EqualTo(5));
        }

        [Test]
        public void UnregisterRecruited_NonPositive_DoesNothing()
        {
            RecruitBuilding building = CreateRecruitBuilding(maxUnits: 5);
            Assert.That(building.TryRegisterRecruited(2), Is.True);

            building.UnregisterRecruited(0);
            building.UnregisterRecruited(-1);

            Assert.That(building.AliveRecruited, Is.EqualTo(2));
        }

        [Test]
        public void CreateBuilding_AttackConfig_ReturnsAttackBuilding()
        {
            AttackBuildingConfig config = CreateAttackConfig(aoeRadius: 1.5f);
            AttackBuilding building = CreateBuildingAs<AttackBuilding>(config);

            Assert.That(building.Config, Is.SameAs(config));
            Assert.That(config.IsAoe, Is.True);
        }

        // ---------- Barrier role ----------

        [Test]
        public void CreateBuilding_BarrierConfig_ReturnsBarrierBuilding()
        {
            BarrierBuildingConfig config = CreateBarrierConfig();
            BarrierBuilding building = CreateBuildingAs<BarrierBuilding>(config);

            Assert.That(building.Config, Is.SameAs(config));
            Assert.That(building.CanDemolish, Is.True);
            Assert.That(building.OccupiedCells.Count, Is.EqualTo(1));
        }

        [Test]
        public void BarrierConfig_ValidatesWithBaseData()
        {
            BarrierBuildingConfig config = CreateBarrierConfig();
            Assert.That(config.TryValidate(out string error), Is.True, error);

            BarrierBuildingConfig invalid = CreateBarrierConfig(id: "");
            Assert.That(invalid.TryValidate(out string invalidError), Is.False);
            Assert.That(invalidError, Does.Contain("_id"));
        }

        [Test]
        public void TryPlace_Barrier_OccupiesCellAndBlocksWalkability()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BarrierBuildingConfig config = CreateBarrierConfig();

            Assert.That(system.TryPlace(config, BuildableCell, out BuildingBase building), Is.True);

            Assert.That(building, Is.InstanceOf<BarrierBuilding>());
            Assert.That(system.Buildings, Does.Contain(building));
            Assert.That(system.TryGetBuilding(BuildableCell, out BuildingBase found), Is.True);
            Assert.That(found, Is.SameAs(building));
            Assert.That(grid.IsWalkable(BuildableCell), Is.False, "The occupied building cell blocks walking.");
        }

        [Test]
        public void TryDemolish_Barrier_ReleasesCell()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BarrierBuildingConfig config = CreateBarrierConfig();
            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);

            Assert.That(system.TryDemolish(BuildableCell), Is.True);

            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.False);
            Assert.That(grid.IsWalkable(BuildableCell), Is.True);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
        }

        // ---------- Placement ----------

        [Test]
        public void TryPlace_OnBuildableCell_CreatesBuildingAndRaisesEvents()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingEvent placedEvent = ScriptableObject.CreateInstance<BuildingEvent>();
            _createdObjects.Add(placedEvent);
            int soPlacedCount = 0;
            placedEvent.Raised += _ => soPlacedCount++;
            BuildingSystem system = CreateSystem(grid, handler, placedEvent);
            int csharpPlacedCount = 0;
            system.BuildingPlaced += _ => csharpPlacedCount++;
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 10) });

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.True);
            Assert.That(building, Is.Not.Null);
            Assert.That(building, Is.InstanceOf<BasicBuilding>());
            Assert.That(building.OriginCell, Is.EqualTo(BuildableCell));
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(handler.TrySpendCalls, Is.EqualTo(1));
            Assert.That(csharpPlacedCount, Is.EqualTo(1));
            Assert.That(soPlacedCount, Is.EqualTo(1));
            Assert.That(system.TryGetBuilding(BuildableCell, out BuildingBase found), Is.True);
            Assert.That(found, Is.SameAs(building));
            Assert.That(system.Buildings, Does.Contain(building));
        }

        [TestCase(6, 6)] // town hall
        [TestCase(4, 5)] // inner wall
        [TestCase(3, 5)] // unit corridor
        [TestCase(2, 5)] // outer wall
        [TestCase(1, 5)] // exterior
        [TestCase(0, 0)] // enemy spawn border
        [TestCase(-1, 5)] // out of bounds
        public void TryPlace_OnUnbuildableCell_FailsSilently(int x, int y)
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();

            bool result = system.TryPlace(config, new Vector2Int(x, y), out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlace_OnOccupiedCell_FailsWithoutSecondEvent()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryPlace(config, BuildableCell, out BuildingBase second), Is.False);

            Assert.That(second, Is.Null);
            Assert.That(placedCount, Is.EqualTo(1));
            Assert.That(system.Buildings.Count, Is.EqualTo(1));
        }

        [Test]
        public void TryPlace_NullConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            BuildingSystem system = CreateSystem(CreateGrid());

            bool result = system.TryPlace(null, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlace_InvalidConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            BuildingSystem system = CreateSystem(CreateGrid());
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(id: "");

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlace_MultiCellConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(3, 3));

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
        }

        [Test]
        public void TryPlace_CanAffordFalse_LeavesGridUntouchedAndFiresNoEvents()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler { CanAffordResult = false };
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(handler.TrySpendCalls, Is.EqualTo(0));
            Assert.That(placedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryPlace_TrySpendFalse_RollsBackGridAndLogs()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler { TrySpendResult = false };
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            bool result = system.TryPlace(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(placedCount, Is.EqualTo(0));
            Assert.That(system.Buildings, Is.Empty);
        }

        // ---------- Preplaced placement ----------

        [Test]
        public void TryPlacePreplaced_PlacesBuildingWithoutSpending()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingEvent placedEvent = ScriptableObject.CreateInstance<BuildingEvent>();
            _createdObjects.Add(placedEvent);
            int soPlacedCount = 0;
            placedEvent.Raised += _ => soPlacedCount++;
            BuildingSystem system = CreateSystem(grid, handler, placedEvent);
            int csharpPlacedCount = 0;
            system.BuildingPlaced += _ => csharpPlacedCount++;
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 10) });

            bool result = system.TryPlacePreplaced(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.True);
            Assert.That(building, Is.Not.Null);
            Assert.That(building, Is.InstanceOf<BasicBuilding>());
            Assert.That(building.OriginCell, Is.EqualTo(BuildableCell));
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(handler.CanAffordCalls, Is.EqualTo(0));
            Assert.That(handler.TrySpendCalls, Is.EqualTo(0));
            Assert.That(handler.LastSpentCosts, Is.Null);
            Assert.That(csharpPlacedCount, Is.EqualTo(1));
            Assert.That(soPlacedCount, Is.EqualTo(1));
            Assert.That(system.TryGetBuilding(BuildableCell, out BuildingBase found), Is.True);
            Assert.That(found, Is.SameAs(building));
            Assert.That(system.Buildings, Does.Contain(building));
        }

        [Test]
        public void TryPlacePreplaced_OnOccupiedCell_FailsWithoutSecondEvent()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int placedCount = 0;
            system.BuildingPlaced += _ => placedCount++;

            Assert.That(system.TryPlacePreplaced(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryPlacePreplaced(config, BuildableCell, out BuildingBase second), Is.False);

            Assert.That(second, Is.Null);
            Assert.That(placedCount, Is.EqualTo(1));
            Assert.That(system.Buildings.Count, Is.EqualTo(1));
            Assert.That(handler.CanAffordCalls, Is.EqualTo(0));
            Assert.That(handler.TrySpendCalls, Is.EqualTo(0));
        }

        [TestCase(6, 6)] // town hall
        [TestCase(4, 5)] // inner wall
        [TestCase(3, 5)] // unit corridor
        [TestCase(2, 5)] // outer wall
        [TestCase(1, 5)] // exterior
        [TestCase(0, 0)] // enemy spawn border
        [TestCase(-1, 5)] // out of bounds
        public void TryPlacePreplaced_OnUnbuildableCell_FailsSilently(int x, int y)
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();

            bool result = system.TryPlacePreplaced(config, new Vector2Int(x, y), out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlacePreplaced_NullConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            BuildingSystem system = CreateSystem(CreateGrid());

            bool result = system.TryPlacePreplaced(null, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlacePreplaced_InvalidConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            BuildingSystem system = CreateSystem(CreateGrid());
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(id: "");

            bool result = system.TryPlacePreplaced(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(system.Buildings, Is.Empty);
        }

        [Test]
        public void TryPlacePreplaced_MultiCellConfig_LogsAndFails()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(footprint: new Vector2Int(3, 3));

            bool result = system.TryPlacePreplaced(config, BuildableCell, out BuildingBase building);

            Assert.That(result, Is.False);
            Assert.That(building, Is.Null);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
        }

        // ---------- Demolition ----------

        [Test]
        public void TryDemolish_ExistingBuilding_ReleasesCellAndRaisesRemoved()
        {
            GridSystem grid = CreateGrid();
            BuildingRemovedEvent removedEvent = ScriptableObject.CreateInstance<BuildingRemovedEvent>();
            _createdObjects.Add(removedEvent);
            int soRemovedCount = 0;
            removedEvent.Raised += _ => soRemovedCount++;
            BuildingSystem system = CreateSystem(grid, null, null, removedEvent);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            int csharpRemovedCount = 0;
            BuildingRemovalReason reason = BuildingRemovalReason.Destroyed;
            system.BuildingRemoved += info =>
            {
                csharpRemovedCount++;
                reason = info.Reason;
            };

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            bool result = system.TryDemolish(BuildableCell);

            Assert.That(result, Is.True);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.False);
            Assert.That(csharpRemovedCount, Is.EqualTo(1));
            Assert.That(reason, Is.EqualTo(BuildingRemovalReason.Demolished));
            Assert.That(soRemovedCount, Is.EqualTo(1));
        }

        [Test]
        public void TryDemolish_ChargesDemolishCost()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                buildCost: new[] { new ResourceAmount(ResourceType.Wood, 3) },
                demolishCost: new[] { new ResourceAmount(ResourceType.Iron, 7) });

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryDemolish(BuildableCell), Is.True);

            Assert.That(handler.LastSpentCosts, Is.Not.Null);
            Assert.That(handler.LastSpentCosts.Count, Is.EqualTo(1));
            Assert.That(handler.LastSpentCosts[0].Type, Is.EqualTo(ResourceType.Iron));
            Assert.That(handler.LastSpentCosts[0].Amount, Is.EqualTo(7));
        }

        [Test]
        public void TryDemolish_Unaffordable_FailsWithoutRelease()
        {
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                demolishCost: new[] { new ResourceAmount(ResourceType.Wood, 4) });

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            handler.CanAffordResult = false;
            int removedCount = 0;
            system.BuildingRemoved += _ => removedCount++;

            bool result = system.TryDemolish(BuildableCell);

            Assert.That(result, Is.False);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.True);
            Assert.That(removedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryDemolish_TrySpendFalse_RollsBackAndLogs()
        {
            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            GridSystem grid = CreateGrid();
            FakeCostHandler handler = new FakeCostHandler();
            BuildingSystem system = CreateSystem(grid, handler);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(
                demolishCost: new[] { new ResourceAmount(ResourceType.Wood, 4) });

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            handler.TrySpendResult = false;
            int removedCount = 0;
            system.BuildingRemoved += _ => removedCount++;

            bool result = system.TryDemolish(BuildableCell);

            Assert.That(result, Is.False);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.True);
            Assert.That(removedCount, Is.EqualTo(0));
        }

        [Test]
        public void TryDemolish_MissingBuilding_FailsSilently()
        {
            BuildingSystem system = CreateSystem(CreateGrid());

            Assert.That(system.TryDemolish(BuildableCell), Is.False);
        }

        [Test]
        public void TryDemolish_CanDemolishFalse_FailsSilently()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            NonDemolishableConfig config = CreateConfig<NonDemolishableConfig>();

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            Assert.That(system.TryDemolish(BuildableCell), Is.False);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.True);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
        }

        // ---------- Damage & destruction ----------
        // The IDamageable rules themselves (invalid amounts, fractional damage, death) are checked once for
        // every implementation in DamageableContractTests; here stays only what BuildingSystem does on death.

        [Test]
        public void TakeDamage_ToZero_ReleasesCellAndRaisesDestroyed()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>(maxHp: 10);
            BuildingRemovalReason reason = BuildingRemovalReason.Demolished;
            int removedCount = 0;
            system.BuildingRemoved += info =>
            {
                removedCount++;
                reason = info.Reason;
            };

            Assert.That(system.TryPlace(config, BuildableCell, out BuildingBase building), Is.True);
            Assert.That(building.TakeDamage(10), Is.True);

            Assert.That(building.IsAlive, Is.False);
            Assert.That(grid.CanBuildAt(BuildableCell), Is.True);
            Assert.That(system.TryGetBuilding(BuildableCell, out _), Is.False);
            Assert.That(removedCount, Is.EqualTo(1));
            Assert.That(reason, Is.EqualTo(BuildingRemovalReason.Destroyed));
        }

        // ---------- Lifecycle ----------

        [Test]
        public void PostDispose_TryPlaceAndTryDemolish_ThrowObjectDisposedException()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();
            system.Dispose();

            Assert.Throws<ObjectDisposedException>(() => system.TryPlace(config, BuildableCell, out _));
            Assert.Throws<ObjectDisposedException>(() => system.TryDemolish(BuildableCell));
        }

        [Test]
        public void Dispose_IsIdempotentAndDoesNotReleaseGridCells()
        {
            GridSystem grid = CreateGrid();
            BuildingSystem system = CreateSystem(grid);
            BasicBuildingConfig config = CreateConfig<BasicBuildingConfig>();

            Assert.That(system.TryPlace(config, BuildableCell, out _), Is.True);
            system.Dispose();
            system.Dispose();

            Assert.That(grid.CanBuildAt(BuildableCell), Is.False);
            Assert.That(system.Buildings, Is.Empty);
        }

        // ---------- Helpers ----------

        private GridSystem CreateGrid()
        {
            GridConfig config = ScriptableObject.CreateInstance<GridConfig>();
            _createdObjects.Add(config);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_width").intValue = 13;
            serialized.FindProperty("_height").intValue = 13;
            serialized.FindProperty("_cellSize").floatValue = 1f;
            serialized.FindProperty("_townHallSize").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_innerZoneSize").vector2IntValue = new Vector2Int(3, 3);
            serialized.FindProperty("_unitCorridorWidth").intValue = 1;
            serialized.FindProperty("_enemySpawnBorderWidth").intValue = 1;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GridSystem grid = new GridSystem(config);
            _disposables.Add(grid);
            return grid;
        }

        private BuildingSystem CreateSystem(
            GridSystem grid,
            FakeCostHandler handler = null,
            BuildingEvent placedEvent = null,
            BuildingRemovedEvent removedEvent = null)
        {
            BuildingSystem system = new BuildingSystem(
                grid,
                handler ?? new FakeCostHandler(),
                placedEvent,
                removedEvent);
            _systems.Add(system);
            return system;
        }

        private T CreateConfig<T>(
            string id = "basic",
            int maxHp = 100,
            Vector2Int? footprint = null,
            ResourceAmount[] buildCost = null,
            ResourceAmount[] demolishCost = null)
            where T : BuildingConfigBase
        {
            T config = ScriptableObject.CreateInstance<T>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = id;
            serialized.FindProperty("_displayName").stringValue = "Test Building";
            serialized.FindProperty("_prefab").objectReferenceValue = CreatePrefabObject();
            serialized.FindProperty("_maxHp").intValue = maxHp;
            serialized.FindProperty("_footprint").vector2IntValue = footprint ?? Vector2Int.one;
            SetCosts(serialized.FindProperty("_buildCost"), buildCost);
            SetCosts(serialized.FindProperty("_demolishCost"), demolishCost);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return config;
        }

        private GameObject CreatePrefabObject()
        {
            GameObject prefab = new GameObject("TestBuildingPrefab");
            _createdObjects.Add(prefab);
            return prefab;
        }

        private static void SetCosts(SerializedProperty property, ResourceAmount[] costs)
        {
            property.arraySize = costs == null ? 0 : costs.Length;
            for (int i = 0; i < property.arraySize; i++)
            {
                SerializedProperty element = property.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_type").enumValueIndex = (int)costs[i].Type;
                element.FindPropertyRelative("_amount").intValue = costs[i].Amount;
            }
        }

        private T CreateBuildingAs<T>(BuildingConfigBase config)
            where T : BuildingBase
        {
            BuildingBase building = config.CreateBuilding(BuildableCell);
            _disposables.Add(building);

            Assert.That(building, Is.InstanceOf<T>());
            Assert.That(building.Config, Is.SameAs(config));
            Assert.That(building.OriginCell, Is.EqualTo(BuildableCell));
            return (T)building;
        }

        private BoosterBuildingConfig CreateBoosterConfig(
            int radius = 1,
            float bonusPercent = 25f,
            BuildingConfigBase[] targets = null)
        {
            BoosterBuildingConfig config = CreateConfig<BoosterBuildingConfig>(id: "booster");
            SetBoosterData(
                config,
                radius,
                bonusPercent,
                targets ?? new BuildingConfigBase[] { CreateConfig<ResourceBuildingConfig>(id: "farm") });
            return config;
        }

        private ResourceBuildingConfig CreateResourceConfig(int output = 8)
        {
            ResourceBuildingConfig config = CreateConfig<ResourceBuildingConfig>(id: "farm");
            Modify(config, serialized =>
            {
                serialized.FindProperty("_producedResource").enumValueIndex = (int)ResourceType.Food;
                serialized.FindProperty("_baseOutputPerCycle").intValue = output;
            });
            return config;
        }

        private RecruitBuildingConfig CreateRecruitConfig(string[] unitIds = null, int maxUnits = 5)
        {
            RecruitBuildingConfig config = CreateConfig<RecruitBuildingConfig>(id: "barracks");
            Modify(config, serialized =>
            {
                SerializedProperty ids = serialized.FindProperty("_unlockedUnitIds");
                ids.arraySize = unitIds == null ? 1 : unitIds.Length;
                if (unitIds == null)
                {
                    ids.GetArrayElementAtIndex(0).stringValue = "melee";
                }
                else
                {
                    for (int i = 0; i < unitIds.Length; i++)
                    {
                        ids.GetArrayElementAtIndex(i).stringValue = unitIds[i];
                    }
                }

                serialized.FindProperty("_maxUnits").intValue = maxUnits;
            });
            return config;
        }

        private RecruitBuilding CreateRecruitBuilding(int maxUnits = 5)
        {
            RecruitBuilding building = new RecruitBuilding(
                CreateRecruitConfig(unitIds: new[] { "melee" }, maxUnits: maxUnits),
                BuildableCell);
            _disposables.Add(building);
            return building;
        }

        private AttackBuildingConfig CreateAttackConfig(
            float damage = 8f,
            float range = 6f,
            float attackInterval = 1f,
            float aoeRadius = 0f)
        {
            AttackBuildingConfig config = CreateConfig<AttackBuildingConfig>(id: "watchtower");
            Modify(config, serialized =>
            {
                serialized.FindProperty("_damage").floatValue = damage;
                serialized.FindProperty("_range").floatValue = range;
                serialized.FindProperty("_attackInterval").floatValue = attackInterval;
                serialized.FindProperty("_aoeRadius").floatValue = aoeRadius;
            });
            return config;
        }

        private BarrierBuildingConfig CreateBarrierConfig(string id = "barricade")
        {
            return CreateConfig<BarrierBuildingConfig>(id: id);
        }

        private static void SetBoosterData(
            BuildingConfigBase config,
            int radius,
            float bonusPercent,
            BuildingConfigBase[] targets)
        {
            Modify(config, serialized =>
            {
                serialized.FindProperty("_radius").intValue = radius;
                serialized.FindProperty("_bonusPercent").floatValue = bonusPercent;
                SerializedProperty targetProperty = serialized.FindProperty("_targetConfigs");
                targetProperty.arraySize = targets.Length;
                for (int i = 0; i < targets.Length; i++)
                {
                    targetProperty.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
                }
            });
        }

        private static void Modify(BuildingConfigBase config, Action<SerializedObject> modify)
        {
            SerializedObject serialized = new SerializedObject(config);
            modify(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class FakeCostHandler : IResourceCostHandler
        {
            public bool CanAffordResult = true;
            public bool TrySpendResult = true;
            public int CanAffordCalls;
            public int TrySpendCalls;
            public IReadOnlyList<ResourceAmount> LastSpentCosts;

            public bool CanAfford(IReadOnlyList<ResourceAmount> costs)
            {
                CanAffordCalls++;
                return CanAffordResult;
            }

            public bool TrySpend(IReadOnlyList<ResourceAmount> costs)
            {
                TrySpendCalls++;
                LastSpentCosts = costs;
                return TrySpendResult;
            }
        }

        private sealed class NonDemolishableConfig : BuildingConfigBase
        {
            public override BuildingBase CreateBuilding(Vector2Int originCell)
            {
                return new NonDemolishableBuilding(this, originCell);
            }
        }

        private sealed class NonDemolishableBuilding : BuildingBase
        {
            public NonDemolishableBuilding(BuildingConfigBase config, Vector2Int originCell)
                : base(config, originCell)
            {
            }

            public override bool CanDemolish => false;
        }
    }
}
