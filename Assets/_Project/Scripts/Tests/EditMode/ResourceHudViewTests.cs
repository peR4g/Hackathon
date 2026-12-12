using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.UI;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hackathon.Tests.EditMode
{
    public sealed class ResourceHudViewTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private BuildingTestWorld _world;
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();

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

            for (int i = _economies.Count - 1; i >= 0; i--)
            {
                if (_economies[i] != null)
                {
                    _economies[i].Dispose();
                }
            }

            _economies.Clear();

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }
        }

        [Test]
        public void Initialize_RefreshesAllSlotsFromStartingResources()
        {
            EconomySystem economy = CreateEconomy(
                new ResourceAmount(ResourceType.Food, 50),
                new ResourceAmount(ResourceType.Wood, 200),
                new ResourceAmount(ResourceType.Iron, 100),
                new ResourceAmount(ResourceType.People, 20));
            ResourceHudView view = CreateViewWithAllSlots(out TMP_Text[] texts);

            view.Initialize(economy);

            Assert.That(texts[0].text, Is.EqualTo("Food: 50"));
            Assert.That(texts[1].text, Is.EqualTo("Wood: 200"));
            Assert.That(texts[2].text, Is.EqualTo("Iron: 100"));
            Assert.That(texts[3].text, Is.EqualTo("People: 20"));
            Assert.That(texts[4].text, Is.EqualTo("Trophies: 0"));
        }

        [Test]
        public void EconomyChanged_RefreshesAmountsAndIncome()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            ResourceHudView view = CreateViewWithSingleSlot(ResourceType.Food, out TMP_Text foodText);
            view.Initialize(economy);

            ResourceBuildingConfig farm = _world.CreateResourceConfig("farm", "Farm", ResourceType.Food, 8);
            Assert.That(buildings.TryPlace(farm, BuildingTestWorld.BuildableCell, out _), Is.True);
            Assert.That(foodText.text, Is.EqualTo("Food: 50 (+8)"));

            economy.Tick(5f);
            Assert.That(foodText.text, Is.EqualTo("Food: 58 (+8)"));
        }

        [Test]
        public void Initialize_FractionalIncome_UsesInvariantDecimalPoint()
        {
            BuildingTestWorld townHallWorld = new BuildingTestWorld(useThreeByThreeTownHall: true);
            try
            {
                EconomyConfig config = townHallWorld.CreateEconomyConfig(
                    5f,
                    new ResourceAmount(ResourceType.People, 20));
                EconomySystem economy = new EconomySystem(config);
                _economies.Add(economy);
                ResourceBuildingConfig house = townHallWorld.CreateResourceConfig(
                    "house",
                    "House",
                    ResourceType.People,
                    5);
                TownHallBuildingConfig townHall = townHallWorld.CreateTownHallConfig(1, 25f, house);
                BuildingSystem buildings = townHallWorld.CreateBuildingSystem(economy, townHall);
                economy.BindBuildings(buildings);
                Assert.That(buildings.TryPlace(house, new Vector2Int(6, 8), out _), Is.True);

                ResourceHudView view = CreateViewWithSingleSlot(ResourceType.People, out TMP_Text peopleText);
                view.Initialize(economy);

                Assert.That(peopleText.text, Is.EqualTo("People: 20 (+6.25)"));
            }
            finally
            {
                townHallWorld.Dispose();
            }
        }

        [Test]
        public void Initialize_NullEconomy_LogsErrorAndDoesNotSubscribe()
        {
            ResourceHudView view = CreateViewWithSingleSlot(ResourceType.Food, out TMP_Text foodText);
            foodText.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(null);

            Assert.That(foodText.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Initialize_EmptySlots_LogsErrorAndDoesNotSubscribe()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            GameObject canvasRoot = _world.Track(new GameObject("CanvasRoot", typeof(RectTransform), typeof(Canvas)));
            ResourceHudView view = canvasRoot.AddComponent<ResourceHudView>();

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(economy);

            AssertNoEconomySubscribers(economy);
        }

        [Test]
        public void Initialize_MissingValueText_LogsErrorAndDoesNotSubscribe()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            ResourceHudView view = CreateView(new[] { ResourceType.Food }, new TMP_Text[] { null });

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(economy);

            AssertNoEconomySubscribers(economy);
        }

        [Test]
        public void Initialize_UndefinedResourceType_LogsErrorAndDoesNotSubscribe()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            TMP_Text text = CreateText("InvalidText");
            text.text = "unset";
            ResourceHudView view = CreateView(new[] { (ResourceType)99 }, new[] { text });

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(economy);

            Assert.That(text.text, Is.EqualTo("unset"));
            AssertNoEconomySubscribers(economy);
        }

        [Test]
        public void Initialize_DuplicateResourceType_LogsErrorAndDoesNotSubscribe()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            TMP_Text first = CreateText("FoodA");
            TMP_Text second = CreateText("FoodB");
            first.text = "unset";
            second.text = "unset";
            ResourceHudView view = CreateView(
                new[] { ResourceType.Food, ResourceType.Food },
                new[] { first, second });

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            view.Initialize(economy);

            Assert.That(first.text, Is.EqualTo("unset"));
            AssertNoEconomySubscribers(economy);
        }

        [Test]
        public void Dispose_UnsubscribesFromEconomyChanged()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            ResourceHudView view = CreateViewWithSingleSlot(ResourceType.Food, out TMP_Text foodText);
            view.Initialize(economy);

            view.Dispose();
            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Food, 10) }), Is.True);

            Assert.That(foodText.text, Is.EqualTo("Food: 50"));
        }

        [Test]
        public void Initialize_AfterDispose_SubscribesAgain()
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, 50));
            ResourceHudView view = CreateViewWithSingleSlot(ResourceType.Food, out TMP_Text foodText);
            view.Initialize(economy);
            view.Dispose();

            view.Initialize(economy);
            Assert.That(economy.TrySpend(new[] { new ResourceAmount(ResourceType.Food, 15) }), Is.True);

            Assert.That(foodText.text, Is.EqualTo("Food: 35"));
        }

        // ---------- Helpers ----------

        private EconomySystem CreateEconomy(params ResourceAmount[] startingResources)
        {
            EconomyConfig config = _world.CreateEconomyConfig(5f, startingResources);
            EconomySystem economy = new EconomySystem(config);
            _economies.Add(economy);
            return economy;
        }

        private ResourceHudView CreateViewWithAllSlots(out TMP_Text[] texts)
        {
            var types = new[]
            {
                ResourceType.Food,
                ResourceType.Wood,
                ResourceType.Iron,
                ResourceType.People,
                ResourceType.Trophies
            };
            texts = new TMP_Text[types.Length];
            for (int i = 0; i < types.Length; i++)
            {
                texts[i] = CreateText($"{types[i]}Text");
            }

            return CreateView(types, texts);
        }

        private ResourceHudView CreateViewWithSingleSlot(ResourceType type, out TMP_Text text)
        {
            text = CreateText($"{type}Text");
            return CreateView(new[] { type }, new[] { text });
        }

        private TMP_Text CreateText(string name)
        {
            GameObject go = _world.Track(new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)));
            return go.GetComponent<TextMeshProUGUI>();
        }

        private ResourceHudView CreateView(ResourceType[] types, TMP_Text[] texts)
        {
            GameObject canvasRoot = _world.Track(new GameObject("CanvasRoot", typeof(RectTransform), typeof(Canvas)));
            ResourceHudView view = canvasRoot.AddComponent<ResourceHudView>();
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i] != null)
                {
                    texts[i].transform.SetParent(canvasRoot.transform, false);
                }
            }

            SerializedObject serialized = new SerializedObject(view);
            SerializedProperty slots = serialized.FindProperty("_slots");
            slots.arraySize = types.Length;
            for (int i = 0; i < types.Length; i++)
            {
                SerializedProperty element = slots.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("_resourceType").intValue = (int)types[i];
                element.FindPropertyRelative("_valueText").objectReferenceValue = texts[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static void AssertNoEconomySubscribers(EconomySystem economy)
        {
            FieldInfo changedField = typeof(EconomySystem).GetField(
                "Changed",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(changedField, Is.Not.Null);
            Assert.That(changedField.GetValue(economy), Is.Null);
        }
    }
}
