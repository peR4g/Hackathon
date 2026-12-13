using System.Collections.Generic;
using Hackathon.Combat;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hackathon.Tests.EditMode
{
    public sealed class UnitCatalogTests
    {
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

        // ---------- Валидный каталог и поиск ----------

        [Test]
        public void Catalog_WithIdNameAndConfig_IsValid_AndFindsUnitsById()
        {
            CombatUnitConfig melee = CreateConfig("Ally");
            CombatUnitConfig archer = CreateConfig("Ally");
            UnitCatalog catalog = CreateCatalog(
                new[] { "melee", "archer" },
                new[] { "Мечник", "Лучник" },
                new CombatUnitConfig[] { melee, archer });

            Assert.That(catalog.TryValidate(out string error), Is.True, error);
            Assert.That(error, Is.Null);
            Assert.That(catalog.Count, Is.EqualTo(2));

            Assert.That(catalog.TryGet("archer", out UnitCatalog.Unit unit), Is.True);
            Assert.That(unit.Id, Is.EqualTo("archer"));
            Assert.That(unit.DisplayName, Is.EqualTo("Лучник"));
            Assert.That(unit.Config, Is.SameAs(archer));

            Assert.That(catalog.GetAt(0).Id, Is.EqualTo("melee"));
            Assert.That(catalog.GetAt(0).Config, Is.SameAs(melee));
        }

        [Test]
        public void Catalog_TryGet_UnknownId_ReturnsFalse()
        {
            UnitCatalog catalog = CreateCatalog(new[] { "melee" }, new[] { "Мечник" }, new CombatUnitConfig[] { CreateConfig("Ally") });

            Assert.That(catalog.TryGet("Melee", out _), Is.False, "Ids are compared as written: a different case is a different id.");
            Assert.That(catalog.TryGet("archer", out _), Is.False);
        }

        [Test]
        public void Catalog_GetAt_OutsideRange_Throws()
        {
            UnitCatalog catalog = CreateCatalog(new[] { "melee" }, new[] { "Мечник" }, new CombatUnitConfig[] { CreateConfig("Ally") });

            Assert.Throws<System.ArgumentOutOfRangeException>(() => catalog.GetAt(1));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => catalog.GetAt(-1));
        }

        // ---------- Невалидный каталог ----------

        [Test]
        public void Catalog_Empty_IsRejected()
        {
            UnitCatalog catalog = CreateCatalog(new string[0], new string[0], new CombatUnitConfig[0]);

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("no units"));
        }

        [Test]
        public void Catalog_BlankId_IsRejected()
        {
            UnitCatalog catalog = CreateCatalog(new[] { " " }, new[] { "Мечник" }, new CombatUnitConfig[] { CreateConfig("Ally") });

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("id"));
        }

        [Test]
        public void Catalog_BlankDisplayName_IsRejected()
        {
            UnitCatalog catalog = CreateCatalog(new[] { "melee" }, new[] { "" }, new CombatUnitConfig[] { CreateConfig("Ally") });

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("display name"));
        }

        [Test]
        public void Catalog_DuplicateId_IsRejected()
        {
            UnitCatalog catalog = CreateCatalog(
                new[] { "melee", "melee" },
                new[] { "Мечник", "Мечник второй" },
                new CombatUnitConfig[] { CreateConfig("Ally"), CreateConfig("Ally") });

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("twice"));
        }

        [Test]
        public void Catalog_MissingConfig_IsRejected()
        {
            UnitCatalog catalog = CreateCatalog(new[] { "melee" }, new[] { "Мечник" }, new CombatUnitConfig[] { null });

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("no config"));
        }

        [Test]
        public void Catalog_InvalidConfig_IsRejected()
        {
            UnitCatalog catalog = CreateCatalog(new[] { "melee" }, new[] { "Мечник" }, new CombatUnitConfig[] { CreateConfig(string.Empty) });

            Assert.That(catalog.TryValidate(out string error), Is.False);
            Assert.That(error, Does.Contain("invalid config").And.Contain("melee"));
        }

        // ---------- Helpers ----------

        // записи каталога задаются через SerializedObject — как их заполняют в инспекторе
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

        private CombatUnitConfig CreateConfig(string tag)
        {
            CombatUnitConfig config = ScriptableObject.CreateInstance<CombatUnitConfig>();
            _createdObjects.Add(config);

            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("_unitTag").stringValue = tag;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return config;
        }
    }
}
