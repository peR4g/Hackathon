using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hackathon.Buildings;
using Hackathon.Combat;
using Hackathon.Core;
using Hackathon.Economy;
using Hackathon.Population;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Hackathon.Tests.EditMode
{
    // Панель найма собирается программно, как в ResourceHudViewTests: Canvas + RecruitPanelView,
    // дочерние TMP-тексты и кнопки, а все ссылки префаба проставляются через SerializedObject.
    public sealed class RecruitPanelViewTests
    {
        private static readonly Regex AnyErrorMessage = new Regex(".", RegexOptions.Compiled);

        private const string Barracks = "Казарма";
        private const string UnitId = "melee";
        private const string UnitName = "Мечник";
        private const string ResourceRejection = "Не хватает ресурсов.";

        private BuildingTestWorld _world;
        private readonly List<EconomySystem> _economies = new List<EconomySystem>();
        private readonly List<PopulationSystem> _populations = new List<PopulationSystem>();
        private readonly List<RecruitPanelView> _views = new List<RecruitPanelView>();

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

            for (int i = _views.Count - 1; i >= 0; i--)
            {
                if (_views[i] != null)
                {
                    _views[i].Dispose();
                }
            }

            _views.Clear();

            for (int i = _populations.Count - 1; i >= 0; i--)
            {
                if (_populations[i] != null)
                {
                    _populations[i].Dispose();
                }
            }

            _populations.Clear();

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

        // ---------- Привязка ----------

        [Test]
        public void Bind_NullFlow_LogsErrorAndDoesNotBind()
        {
            ViewRefs refs = CreateView();
            refs.Count.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            refs.View.Bind(null);

            Assert.That(refs.View.IsPointerOverPanel, Is.False);
            Assert.That(refs.Count.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Bind_WithoutCostText_LogsError()
        {
            ViewRefs refs = CreateView(omitCostText: true);
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));
            refs.Count.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            refs.View.Bind(flow);

            Assert.That(refs.Count.text, Is.EqualTo("unset"));
        }

        [Test]
        public void Bind_WithPopulationButNoPopulationText_LogsError()
        {
            ViewRefs refs = CreateView(omitPopulationText: true);
            PopulationSystem population = CreatePopulationWithTwoHouses(6);
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));
            refs.Count.text = "unset";

            LogAssert.Expect(LogType.Error, AnyErrorMessage);
            refs.View.Bind(flow, population);

            Assert.That(refs.Count.text, Is.EqualTo("unset"));
        }

        // ---------- Стоимость ----------

        [Test]
        public void CostText_ShowsAggregatedCost()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(UnitCost()));

            refs.View.Bind(flow);

            Assert.That(refs.CostText.text, Is.EqualTo("Цена: Еда 25, Дерево 25, Железо 10"));
        }

        [Test]
        public void CostText_UsesArcherSquadSize()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(ArcherCost(), ranged: true));

            refs.View.Bind(flow);

            Assert.That(refs.CostText.text, Is.EqualTo("Цена: Еда 12, Дерево 32, Железо 12"));
        }

        [Test]
        public void CostText_FreeUnit_ShowsFree()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));

            refs.View.Bind(flow);

            Assert.That(refs.CostText.text, Is.EqualTo("Цена: Бесплатно"));
        }

        // ---------- Население ----------

        [Test]
        public void PopulationText_WithPopulation_ShowsAllIndicators()
        {
            PopulationSystem population = CreatePopulationWithTwoHouses(6);
            Assert.That(population.TryAdd(2), Is.True);
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));

            refs.View.Bind(flow, population);

            Assert.That(refs.PopulationText.text, Is.EqualTo("Население: 2/10 · свободно 4 · прокорм: 6"));
        }

        [Test]
        public void PopulationText_WithoutPopulation_IsHidden()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));

            refs.View.Bind(flow);

            Assert.That(refs.PopulationText.gameObject.activeSelf, Is.False);
        }

        // ---------- Кнопка подтверждения ----------

        [Test]
        public void Confirm_Unaffordable_IsNotInteractable()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canAfford: delegate { return false; });

            refs.View.Bind(flow);

            Assert.That(refs.Confirm.interactable, Is.False);
        }

        [Test]
        public void Confirm_NoPopulation_IsNotInteractable()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canAddPopulation: delegate { return false; });

            refs.View.Bind(flow);

            Assert.That(refs.Confirm.interactable, Is.False);
        }

        [Test]
        public void Confirm_NoBarracksRoom_IsNotInteractable()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canFitInBarracks: delegate { return false; });

            refs.View.Bind(flow);

            Assert.That(refs.Confirm.interactable, Is.False);
        }

        [Test]
        public void Hint_NoPopulation_ExplainsWhatIsMissing()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canAddPopulation: delegate { return false; });

            refs.View.Bind(flow);

            Assert.That(refs.Hint.text, Is.EqualTo("Нет свободных мест населения: постройте дом."));
        }

        [Test]
        public void Hint_NoBarracksRoom_ExplainsWhatIsMissing()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canFitInBarracks: delegate { return false; });

            refs.View.Bind(flow);

            Assert.That(refs.Hint.text, Is.EqualTo("В казарме нет свободных мест."));
        }

        [Test]
        public void Confirm_AffordableAndPopulation_IsInteractable()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(
                CreateCatalog(null),
                canAfford: delegate { return true; },
                canAddPopulation: delegate { return true; });

            refs.View.Bind(flow);

            Assert.That(refs.Confirm.interactable, Is.True);
        }

        // ---------- Отказ покупки ----------

        [Test]
        public void PurchaseRejected_ShowsReasonInHint()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canAfford: delegate { return false; });
            refs.View.Bind(flow);

            Assert.That(flow.TryConfirm(), Is.False);

            Assert.That(refs.Hint.text, Is.EqualTo(ResourceRejection));
        }

        // ---------- Dispose ----------

        [Test]
        public void Dispose_UnsubscribesFromPurchaseRejected()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null), canAfford: delegate { return false; });
            refs.View.Bind(flow);
            string hintBefore = refs.Hint.text;

            refs.View.Dispose();
            Assert.That(flow.TryConfirm(), Is.False);

            Assert.That(refs.Hint.text, Is.EqualTo(hintBefore));
        }

        [Test]
        public void Dispose_UnsubscribesFromPopulation()
        {
            PopulationSystem population = CreatePopulationWithTwoHouses(6);
            Assert.That(population.TryAdd(2), Is.True);
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));
            refs.View.Bind(flow, population);
            string populationBefore = refs.PopulationText.text;

            refs.View.Dispose();
            population.ForceAdd(1);

            Assert.That(refs.PopulationText.text, Is.EqualTo(populationBefore));
        }

        [Test]
        public void Dispose_UnsubscribesFromChanged()
        {
            ViewRefs refs = CreateView();
            RecruitFlow flow = CreateOpenFlow(CreateCatalog(null));
            refs.View.Bind(flow);
            string countBefore = refs.Count.text;

            refs.View.Dispose();
            Assert.DoesNotThrow(() => flow.Cancel());

            Assert.That(refs.Count.text, Is.EqualTo(countBefore));
        }

        // ---------- Helpers ----------

        private static ResourceAmount[] UnitCost()
        {
            return new[]
            {
                new ResourceAmount(ResourceType.Food, 5),
                new ResourceAmount(ResourceType.Wood, 5),
                new ResourceAmount(ResourceType.Iron, 2)
            };
        }

        private static ResourceAmount[] ArcherCost()
        {
            return new[]
            {
                new ResourceAmount(ResourceType.Food, 3),
                new ResourceAmount(ResourceType.Wood, 8),
                new ResourceAmount(ResourceType.Iron, 3)
            };
        }

        private static bool CanPlaceAnywhere(UnitCatalog.Unit unit, Vector2Int cell)
        {
            return true;
        }

        private RecruitFlow CreateOpenFlow(
            UnitCatalog catalog,
            Func<UnitCatalog.Unit, int, bool> canAfford = null,
            Func<int, bool> canAddPopulation = null,
            Func<int, bool> canFitInBarracks = null)
        {
            var flow = new RecruitFlow(catalog, CanPlaceAnywhere, canAfford, canAddPopulation, canFitInBarracks);
            Assert.That(flow.TryOpen(Barracks, new[] { UnitId }, out string skippedIds), Is.True, skippedIds);
            return flow;
        }

        // Каталог заполняется через SerializedObject — как в инспекторе; cost == null — юнит бесплатный.
        private UnitCatalog CreateCatalog(ResourceAmount[] cost, bool ranged = false)
        {
            CombatUnitConfig config = _world.Track(ScriptableObject.CreateInstance<CombatUnitConfig>());
            SerializedObject configSerialized = new SerializedObject(config);
            configSerialized.FindProperty("_unitTag").stringValue = "Ally";
            configSerialized.FindProperty("_wallOnly").boolValue = false;
            configSerialized.FindProperty("_isRanged").boolValue = ranged;
            configSerialized.ApplyModifiedPropertiesWithoutUndo();

            UnitCatalog catalog = _world.Track(ScriptableObject.CreateInstance<UnitCatalog>());
            SerializedObject serialized = new SerializedObject(catalog);
            SerializedProperty units = serialized.FindProperty("_units");
            units.arraySize = 1;
            SerializedProperty entry = units.GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("_id").stringValue = UnitId;
            entry.FindPropertyRelative("_displayName").stringValue = UnitName;
            entry.FindPropertyRelative("_config").objectReferenceValue = config;

            SerializedProperty costProperty = entry.FindPropertyRelative("_cost");
            costProperty.arraySize = cost == null ? 0 : cost.Length;
            if (cost != null)
            {
                for (int i = 0; i < cost.Length; i++)
                {
                    SerializedProperty element = costProperty.GetArrayElementAtIndex(i);
                    element.FindPropertyRelative("_type").enumValueIndex = (int)cost[i].Type;
                    element.FindPropertyRelative("_amount").intValue = cost[i].Amount;
                }
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        // Один дом даёт 5 мест, два — 10; еда задаёт прокорм при foodPerResidentPerCycle = 1.
        private PopulationSystem CreatePopulationWithTwoHouses(int food)
        {
            EconomySystem economy = CreateEconomy(new ResourceAmount(ResourceType.Food, food));
            BuildingSystem buildings = _world.CreateBuildingSystem(economy);
            economy.BindBuildings(buildings);
            HousingBuildingConfig house = CreateHousingConfig(5);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.BuildableCell, out _), Is.True);
            Assert.That(buildings.TryPlace(house, BuildingTestWorld.SecondBuildableCell, out _), Is.True);
            return CreatePopulation(economy, buildings);
        }

        private EconomySystem CreateEconomy(params ResourceAmount[] startingResources)
        {
            EconomyConfig config = _world.CreateEconomyConfig(5f, startingResources);
            var economy = new EconomySystem(config);
            _economies.Add(economy);
            return economy;
        }

        private PopulationSystem CreatePopulation(EconomySystem economy, BuildingSystem buildings)
        {
            PopulationConfig config = _world.Track(ScriptableObject.CreateInstance<PopulationConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_foodPerResidentPerCycle").intValue = 1;
            serialized.FindProperty("_countSceneArmies").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var population = new PopulationSystem(buildings, economy, config);
            _populations.Add(population);
            return population;
        }

        private HousingBuildingConfig CreateHousingConfig(int housingCapacity)
        {
            HousingBuildingConfig config = _world.Track(ScriptableObject.CreateInstance<HousingBuildingConfig>());
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_id").stringValue = "house";
            serialized.FindProperty("_displayName").stringValue = "House";
            serialized.FindProperty("_prefab").objectReferenceValue = _world.CreatePrefabStub("HousePrefab");
            serialized.FindProperty("_footprint").vector2IntValue = Vector2Int.one;
            serialized.FindProperty("_housingCapacity").intValue = housingCapacity;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }

        private ViewRefs CreateView(bool omitCostText = false, bool omitPopulationText = false)
        {
            GameObject canvasRoot = _world.Track(new GameObject("CanvasRoot", typeof(RectTransform), typeof(Canvas)));
            RecruitPanelView view = canvasRoot.AddComponent<RecruitPanelView>();
            _views.Add(view);

            var refs = new ViewRefs
            {
                View = view,
                Panel = CreateRectObject("Panel", canvasRoot.transform)
            };
            refs.Title = CreateText("Title", refs.Panel.transform);
            refs.Choosing = CreateRectObject("Choosing", refs.Panel.transform);
            refs.OptionButton = CreateButton("OptionButton", refs.Choosing.transform);
            refs.OptionBackground = CreateImage("OptionBackground", refs.OptionButton.transform);
            refs.OptionLabel = CreateText("OptionLabel", refs.OptionButton.transform);
            refs.Count = CreateText("Count", refs.Panel.transform);
            refs.Confirm = CreateButton("Confirm", refs.Panel.transform);
            refs.Cancel = CreateButton("Cancel", refs.Panel.transform);
            refs.Hint = CreateText("Hint", refs.Panel.transform);
            refs.CostText = omitCostText ? null : CreateText("CostText", refs.Panel.transform);
            refs.PopulationText = omitPopulationText ? null : CreateText("PopulationText", refs.Panel.transform);

            SerializedObject serialized = new SerializedObject(view);
            serialized.FindProperty("_panel").objectReferenceValue = refs.Panel;
            serialized.FindProperty("_title").objectReferenceValue = refs.Title;
            serialized.FindProperty("_choosing").objectReferenceValue = refs.Choosing;
            SerializedProperty slots = serialized.FindProperty("_optionSlots");
            slots.arraySize = 1;
            SerializedProperty slot = slots.GetArrayElementAtIndex(0);
            slot.FindPropertyRelative("_button").objectReferenceValue = refs.OptionButton;
            slot.FindPropertyRelative("_background").objectReferenceValue = refs.OptionBackground;
            slot.FindPropertyRelative("_label").objectReferenceValue = refs.OptionLabel;
            serialized.FindProperty("_count").objectReferenceValue = refs.Count;
            serialized.FindProperty("_confirm").objectReferenceValue = refs.Confirm;
            serialized.FindProperty("_cancel").objectReferenceValue = refs.Cancel;
            serialized.FindProperty("_hint").objectReferenceValue = refs.Hint;
            serialized.FindProperty("_costText").objectReferenceValue = refs.CostText;
            serialized.FindProperty("_populationText").objectReferenceValue = refs.PopulationText;
            serialized.FindProperty("_normalColor").colorValue = new Color(0.24f, 0.27f, 0.34f);
            serialized.FindProperty("_selectedColor").colorValue = new Color(0.18f, 0.52f, 0.3f);
            serialized.FindProperty("_warningColor").colorValue = new Color(1f, 0.72f, 0.3f);
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return refs;
        }

        private GameObject CreateRectObject(string name, Transform parent)
        {
            GameObject go = _world.Track(new GameObject(name, typeof(RectTransform)));
            go.transform.SetParent(parent, false);
            return go;
        }

        private TMP_Text CreateText(string name, Transform parent)
        {
            GameObject go = _world.Track(new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)));
            go.transform.SetParent(parent, false);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private Button CreateButton(string name, Transform parent)
        {
            GameObject go = _world.Track(new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button)));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Button>();
        }

        private Image CreateImage(string name, Transform parent)
        {
            GameObject go = _world.Track(new GameObject(name, typeof(RectTransform), typeof(Image)));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Image>();
        }

        private sealed class ViewRefs
        {
            public RecruitPanelView View;
            public GameObject Panel;
            public TMP_Text Title;
            public GameObject Choosing;
            public Button OptionButton;
            public Image OptionBackground;
            public TMP_Text OptionLabel;
            public TMP_Text Count;
            public Button Confirm;
            public Button Cancel;
            public TMP_Text Hint;
            public TMP_Text CostText;
            public TMP_Text PopulationText;
        }
    }
}
