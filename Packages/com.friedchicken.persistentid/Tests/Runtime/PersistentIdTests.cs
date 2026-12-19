using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using FriedChicken.Managers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FriedChicken.PersistentIds.Tests
{
    public class PersistentIdTests
    {
        class FindsItselfInAwake : MonoBehaviour
        {
            public bool found;
            void Awake() => found = PersistentIdManager.Instance.TryFind(GetComponent<PersistentId>().Id, out _);
        }

        GameObject root; // everything without a scene of its own goes here

        static PersistentIdManager Ids => PersistentIdManager.Instance;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("root");
            // The tests of the Manager package, in the same run, destroy every manager.
            if (!PersistentIdManager.IsEnabled)
                typeof(ManagerBase).Assembly.GetType("FriedChicken.Managers.ManagerInitializer")
                    .GetMethod("CreateFromList", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Object.Destroy(root);
            foreach (var item in Object.FindObjectsByType<PersistentId>(FindObjectsInactive.Include)) Object.Destroy(item.gameObject);
            yield return null;
        }

        PersistentId Make(string id, string name = "object")
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(root.transform);
            var item = go.AddComponent<PersistentId>();
            item.id = id;
            go.SetActive(true);
            return item;
        }

        // Like a prefab: no ID, and nothing wakes up.
        PersistentId Prefab(params string[] childKeys)
        {
            var holder = new GameObject("prefabs");
            holder.SetActive(false);
            holder.transform.SetParent(root.transform);
            var prefab = new GameObject("enemy").AddComponentUnder(holder);
            foreach (var key in childKeys) new GameObject("child " + key).AddComponentUnder(prefab.gameObject).localKey = key;
            return prefab;
        }

        [Test]
        public void IsFoundOnlyWhileActive()
        {
            var item = Make("a");
            Assert.IsTrue(Ids.TryFind("a", out var found));
            Assert.AreSame(item, found);

            item.gameObject.SetActive(false);
            Assert.IsFalse(Ids.TryFind("a", out found));
            Assert.IsNull(found);
            Assert.IsFalse(Ids.TryFind(null, out _));

            item.gameObject.SetActive(true);
            Assert.IsTrue(Ids.TryFind("a", out _));
        }

        [Test]
        public void RepeatedId_IgnoresTheSecond()
        {
            var first = Make("a", "first");
            LogAssert.Expect(LogType.Error, new Regex("'second' was ignored: 'first' already has the ID 'a'"));
            var second = Make("a", "second");
            second.gameObject.SetActive(false); // must not take the first one out

            Assert.IsTrue(Ids.TryFind("a", out var found));
            Assert.AreSame(first, found);
        }

        [Test]
        public void WithoutId_WarnsAndIsNotRegistered()
        {
            LogAssert.Expect(LogType.Warning, new Regex("'object' has no ID"));
            Make("");
            Assert.IsFalse(Ids.TryFind("", out _));
        }

        [Test]
        public void Spawn_NumbersInSequence_AndIsRegisteredInAwake()
        {
            var spawner = Make("s");
            var prefab = Prefab();
            prefab.gameObject.AddComponent<FindsItselfInAwake>();

            var first = spawner.Spawn(prefab, Vector3.one, Quaternion.identity);
            var second = spawner.Spawn(prefab, Vector3.zero, Quaternion.identity);

            Assert.AreEqual("s/1", first.Id);
            Assert.AreEqual("s/2", second.Id);
            Assert.AreEqual(2, spawner.SpawnCounter);
            Assert.IsTrue(first.GetComponent<FindsItselfInAwake>().found);
            Assert.AreEqual(Vector3.one, first.transform.position);
            Assert.IsNull(first.transform.parent);
            Assert.AreEqual("", prefab.Id);
        }

        [UnityTest]
        public IEnumerator Spawn_UsesTheSceneOfTheSpawner()
        {
            var scene = SceneManager.CreateScene("PersistentIdTests other");
            var spawner = Make("s");
            spawner.transform.SetParent(null);
            SceneManager.MoveGameObjectToScene(spawner.gameObject, scene);
            Assert.AreEqual(scene, spawner.Spawn(Prefab(), Vector3.zero, Quaternion.identity).gameObject.scene);

            Object.DontDestroyOnLoad(spawner.gameObject);
            Assert.AreEqual("DontDestroyOnLoad", spawner.Spawn(Prefab(), Vector3.zero, Quaternion.identity).gameObject.scene.name);
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [Test]
        public void Spawn_ChildrenGetTheIdOfTheRootPlusTheirKey()
        {
            var enemy = Make("s").Spawn(Prefab("k1", "k2"), Vector3.zero, Quaternion.identity);
            Assert.AreEqual("s/1/k1", enemy.transform.GetChild(0).GetComponent<PersistentId>().Id);
            Assert.IsTrue(Ids.TryFind("s/1/k2", out _));
        }

        [Test]
        public void Spawn_ByASpawnedObject()
        {
            var enemy = Make("s").Spawn(Prefab(), Vector3.zero, Quaternion.identity);
            Assert.AreEqual("s/1/1", enemy.Spawn(Prefab(), Vector3.zero, Quaternion.identity).Id);
        }

        [Test]
        public void Spawn_WithoutOwnId_IsAnError()
        {
            LogAssert.Expect(LogType.Warning, new Regex("has no ID"));
            var spawner = Make("");
            LogAssert.Expect(LogType.Error, new Regex("can't spawn 'enemy'"));
            Assert.IsNull(spawner.Spawn(Prefab(), Vector3.zero, Quaternion.identity));
        }

        [Test]
        public void Respawn_KeepsTheSavedId_AndSpawnDoesNotRepeatIt()
        {
            var spawner = Make("s");
            Assert.AreEqual("s/5/k1", spawner.Respawn(Prefab("k1"), "s/5", Vector3.zero, Quaternion.identity)
                .transform.GetChild(0).GetComponent<PersistentId>().Id);
            spawner.Respawn(Prefab(), "s/2", Vector3.zero, Quaternion.identity);
            Assert.AreEqual("s/6", spawner.Spawn(Prefab(), Vector3.zero, Quaternion.identity).Id);
        }

        [TestCase(null)]
        [TestCase("other/1")]
        [TestCase("s/1/k1")]
        [TestCase("s/")]
        public void Respawn_OfSomeoneElsesObject_IsAnError(string savedId)
        {
            LogAssert.Expect(LogType.Error, new Regex("was not spawned by this object"));
            Assert.IsNull(Make("s").Respawn(Prefab(), savedId, Vector3.zero, Quaternion.identity));
        }

        [Test]
        public void Watch_TellsTheCurrentStateAndEachChange_UntilUnwatch()
        {
            var seen = new List<PersistentId>();
            Ids.Watch("a", seen.Add);
            var item = Make("a");
            item.gameObject.SetActive(false);
            Assert.AreEqual(new PersistentId[] { null, item, null }, seen);

            Ids.Unwatch("a", seen.Add);
            item.gameObject.SetActive(true);
            Assert.AreEqual(3, seen.Count);

            Ids.Watch("a", seen.Add);
            Ids.Unwatch("a", seen.Add);
            Assert.AreSame(item, seen[3]);
        }
    }

    static class TestExtensions
    {
        public static PersistentId AddComponentUnder(this GameObject go, GameObject parent)
        {
            go.transform.SetParent(parent.transform);
            return go.AddComponent<PersistentId>();
        }
    }
}
