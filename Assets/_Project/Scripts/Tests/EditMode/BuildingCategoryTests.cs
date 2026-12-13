using System.Collections.Generic;
using Hackathon.Buildings;
using Hackathon.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class BuildingCategoryTests
    {
        private BuildingTestWorld _world;
        private BuildingPlacementView _placement;

        [SetUp]
        public void SetUp()
        {
            GameLog.Configure(null);
            _world = new BuildingTestWorld();
        }

        [TearDown]
        public void TearDown()
        {
            GameLog.Configure(null);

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
        }

        [Test]
        public void Category_DefaultsToEconomy()
        {
            BasicBuildingConfig config = _world.CreateBasicConfig();

            Assert.That(config.Category, Is.EqualTo(BuildingCategory.Economy));
        }

        [TestCase(BuildingCategory.Economy)]
        [TestCase(BuildingCategory.Military)]
        [TestCase(BuildingCategory.Defense)]
        public void Category_AllDefinedValues_PassValidation(BuildingCategory category)
        {
            BasicBuildingConfig config = _world.CreateBasicConfig();
            SetCategory(config, category);

            Assert.That(config.Category, Is.EqualTo(category));
            Assert.That(config.TryValidate(out string error), Is.True, error);
            Assert.That(error, Is.Null);
        }

        [Test]
        public void Category_UndefinedValue_FailsValidation()
        {
            BasicBuildingConfig config = _world.CreateBasicConfig();
            SetCategory(config, (BuildingCategory)99);

            Assert.That(config.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("_category"));
            Assert.That(error, Does.Contain("99"));
        }

        [Test]
        public void Palette_AllThreeCategoriesWithoutDuplicateIds_IsValid()
        {
            BuildingConfigBase[] palette =
            {
                CreateCategorizedConfig("farm", "Farm", BuildingCategory.Economy),
                CreateCategorizedConfig("barracks", "Barracks", BuildingCategory.Military),
                CreateCategorizedConfig("watchtower", "Watchtower", BuildingCategory.Defense)
            };

            var uniqueIds = new HashSet<string>();
            for (int i = 0; i < palette.Length; i++)
            {
                Assert.That(palette[i].TryValidate(out string error), Is.True, error);
                Assert.That(uniqueIds.Add(palette[i].Id), Is.True, $"duplicate id '{palette[i].Id}'");
            }

            GameObject host = _world.Track(new GameObject("BuildingPlacementViewHost"));
            _placement = host.AddComponent<BuildingPlacementView>();
            _placement.Initialize(_world.Grid, _world.Selection, _world.CreateBuildingSystem(), palette);

            Assert.That(_placement.ActiveCategory, Is.EqualTo(BuildingCategory.Economy));
            Assert.That(_placement.SelectedIndex, Is.EqualTo(-1));
        }

        private static void SetCategory(BuildingConfigBase config, BuildingCategory category)
        {
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_category").intValue = (int)category;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private BuildingConfigBase CreateCategorizedConfig(string id, string displayName, BuildingCategory category)
        {
            ResourceBuildingConfig config = _world.CreateResourceConfig(id, displayName, ResourceType.Food, 8);
            SetCategory(config, category);
            return config;
        }
    }
}
