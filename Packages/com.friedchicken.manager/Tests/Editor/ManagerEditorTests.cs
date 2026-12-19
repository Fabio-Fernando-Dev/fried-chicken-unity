using System;
using System.Collections.Generic;
using System.Linq;
using FriedChicken.Managers.Tests;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace FriedChicken.Managers.Editor.Tests
{
    public class ManagerEditorTests
    {
        [Manager("com.friedchicken.test/base")] class Base : Manager<Base> { }
        [Manager("com.friedchicken.test/middle", DependsOn = new[] { typeof(Base) })] class Middle : Manager<Middle> { }
        [Manager("com.friedchicken.test/top", DependsOn = new[] { typeof(Middle) })] class Top : Manager<Top> { }
        [Manager("com.friedchicken.test/base")] class SameId : Manager<SameId> { }
        [Manager("other/id")] class WrongPrefix : Manager<WrongPrefix> { }
        [Manager("com.friedchicken.test/a", DependsOn = new[] { typeof(CycleB) })] class CycleA : Manager<CycleA> { }
        [Manager("com.friedchicken.test/b", DependsOn = new[] { typeof(CycleA) })] class CycleB : Manager<CycleB> { }
        class NoAttribute : Manager<NoAttribute> { }
        [Manager("com.friedchicken.test/hides")] class HidesMessages : Manager<HidesMessages>
        {
            void Awake() { }
            void OnDestroy() { }
        }

        static List<string> Validate(params Type[] types) => ManagerValidator.Validate(types, _ => "com.friedchicken.test", _ => 0);

        [Test]
        public void Validator_AcceptsCorrectManagers() => Assert.IsEmpty(Validate(typeof(Top), typeof(Middle), typeof(Base)));

        [Test]
        public void Validator_ReportsCycle() =>
            Assert.That(Validate(typeof(CycleA), typeof(CycleB)), Has.Some.Contains("circular dependency"));

        [Test]
        public void Validator_ReportsRepeatedId() =>
            Assert.That(Validate(typeof(Base), typeof(SameId)), Has.Some.Contains("Base and SameId"));

        [Test]
        public void Validator_ReportsMissingAttributeOnlyInOurPackages()
        {
            Assert.That(Validate(typeof(NoAttribute)), Has.Some.Contains("[Manager] attribute"));
            Assert.IsEmpty(ManagerValidator.Validate(new[] { typeof(NoAttribute) }, _ => null, _ => 0));
        }

        [Test]
        public void Validator_ReportsWrongPrefix() =>
            Assert.That(Validate(typeof(WrongPrefix)), Has.Some.Contains("must start with 'com.friedchicken.test/'"));

        [Test]
        public void Validator_ReportsHiddenMessages()
        {
            var problems = Validate(typeof(HidesMessages));
            Assert.That(problems, Has.Some.Contains("declares Awake"));
            Assert.That(problems, Has.Some.Contains("declares OnDestroy"));
        }

        [Test]
        public void Validator_ReportsMoreThanOneDefaultPrefab() =>
            Assert.That(ManagerValidator.Validate(new[] { typeof(Base) }, _ => null, _ => 2), Has.Some.Contains("more than one default prefab"));

        [Test]
        public void Order_PutsDependenciesFirst()
        {
            var order = ManagerInitializer.Order(Entries(typeof(Top), typeof(Middle), typeof(Base)), new());
            Assert.AreEqual(new[] { "com.friedchicken.test/base", "com.friedchicken.test/middle", "com.friedchicken.test/top" },
                order.Select(e => e.id));
        }

        [Test]
        public void Order_TurnsOffDependentsAndExplainsTheChain()
        {
            var entries = Entries(typeof(Top), typeof(Middle), typeof(Base));
            entries[2].enabled = false;
            var reasons = new Dictionary<string, string>();

            Assert.IsEmpty(ManagerInitializer.Order(entries, reasons));
            StringAssert.StartsWith(
                "needs 'com.friedchicken.test/middle', which needs 'com.friedchicken.test/base', which is turned off",
                reasons["com.friedchicken.test/top"]);
        }

        [Test]
        public void Sync_AddsNewRemovesOldAndKeepsChoices()
        {
            var list = ScriptableObject.CreateInstance<ManagerList>();
            var prefab = new GameObject();
            try
            {
                Assert.IsTrue(ManagerListGenerator.Sync(list, new[] { typeof(Base), typeof(NoAttribute) }));
                Assert.IsTrue(list.entries.All(e => e.enabled));

                var kept = list.entries.Single(e => e.id == "com.friedchicken.test/base");
                kept.enabled = false;
                kept.userPrefab = prefab;
                Assert.IsTrue(ManagerListGenerator.Sync(list, new[] { typeof(Middle), typeof(Base) }));

                Assert.AreEqual(new[] { "com.friedchicken.test/base", "com.friedchicken.test/middle" }, list.entries.Select(e => e.id));
                Assert.IsFalse(list.entries[0].enabled);
                Assert.AreEqual(prefab, list.entries[0].userPrefab);
                Assert.IsTrue(list.entries[1].enabled);
                Assert.IsFalse(ManagerListGenerator.Sync(list, new[] { typeof(Base), typeof(Middle) }), "nothing changed");
            }
            finally
            {
                Object.DestroyImmediate(list);
                Object.DestroyImmediate(prefab);
            }
        }

        [Test]
        public void Sync_PutsPackageManagersBeforeGameOnes()
        {
            var list = ScriptableObject.CreateInstance<ManagerList>();
            try
            {
                ManagerListGenerator.Sync(list, new[] { typeof(NoAttribute), typeof(Middle), typeof(Base) }, t => t != typeof(Base));
                Assert.AreEqual(new[] { typeof(NoAttribute).FullName, "com.friedchicken.test/middle", "com.friedchicken.test/base" },
                    list.entries.Select(e => e.id));
            }
            finally { Object.DestroyImmediate(list); }
        }

        [Test]
        public void LinkXml_PreservesEachManager()
        {
            var type = ManagerListGenerator.LinkXml(new[] { typeof(Base) }).Element("assembly").Element("type");
            Assert.AreEqual("FriedChicken.Managers.Editor.Tests", type.Parent.Attribute("fullname").Value);
            Assert.AreEqual("FriedChicken.Managers.Editor.Tests.ManagerEditorTests/Base", type.Attribute("fullname").Value);
            Assert.AreEqual("all", type.Attribute("preserve").Value);
        }

        [Test]
        public void FindManagers_IgnoresTestAssemblies() =>
            Assert.That(ManagerListGenerator.FindManagers(), Has.None.EqualTo(typeof(Base)));

        [Test]
        public void EnabledDependents_ListsWhatMustBeTurnedOffFirst()
        {
            var entries = Entries(typeof(Top), typeof(Middle), typeof(Base));
            Assert.AreEqual(new[] { "com.friedchicken.test/top", "com.friedchicken.test/middle" },
                ManagersWindow.EnabledDependents(entries, "com.friedchicken.test/base").Select(e => e.id));

            entries[1].enabled = false; // Top is already off because of Middle
            Assert.IsEmpty(ManagersWindow.EnabledDependents(entries, "com.friedchicken.test/base"));
        }

        [Test]
        public void CreatePrefab_IsNewOrVariantOfTheDefault_AndNeverOverwrites()
        {
            const string folder = "Assets/__ManagerEditorTests";
            Assert.IsFalse(AssetDatabase.IsValidFolder(folder), "left over from another run");
            var objectsBefore = SceneManager.GetActiveScene().rootCount;
            try
            {
                var original = ManagersWindow.CreatePrefab(typeof(PrefabTestManager), null, folder);
                Assert.IsTrue(original.TryGetComponent<PrefabTestManager>(out _));
                Assert.AreEqual(PrefabAssetType.Regular, PrefabUtility.GetPrefabAssetType(original));

                var variant = ManagersWindow.CreatePrefab(typeof(PrefabTestManager), original, folder);
                Assert.AreEqual(PrefabAssetType.Variant, PrefabUtility.GetPrefabAssetType(variant));
                Assert.AreEqual(original, PrefabUtility.GetCorrespondingObjectFromSource(variant));
                Assert.AreNotEqual(AssetDatabase.GetAssetPath(original), AssetDatabase.GetAssetPath(variant));
                Assert.AreEqual(objectsBefore, SceneManager.GetActiveScene().rootCount, "nothing left in the open scene");
            }
            finally { AssetDatabase.DeleteAsset(folder); }
        }

        static List<ManagerEntry> Entries(params Type[] types) => types.Select(ManagerEntry.For).ToList();
    }
}
