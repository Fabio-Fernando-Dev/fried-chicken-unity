using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FriedChicken.Managers.Tests
{
    public class ManagerTests
    {
        static readonly List<string> calls = new();

        class First : Manager<First>
        {
            public int value = 1;
            protected override void OnInitialize() => calls.Add("First on");
            protected override void OnQuitting() => calls.Add("First quitting");
            protected override void OnShutdown() => calls.Add("First off");
        }

        [Manager("test/second", DependsOn = new[] { typeof(First) })]
        class Second : Manager<Second>
        {
            protected override void OnInitialize() => calls.Add(First.IsEnabled ? "Second on" : "Second on too early");
            protected override void OnQuitting() => calls.Add("Second quitting");
            protected override void OnShutdown() => calls.Add(First.IsEnabled ? "Second off" : "Second off too late");
        }

        class Broken : Manager<Broken>
        {
            protected override void OnInitialize() => throw new InvalidOperationException("broken on purpose");
            protected override void OnShutdown() => calls.Add("Broken off");
        }

        [Manager("test/needsbroken", DependsOn = new[] { typeof(Broken) })]
        class NeedsBroken : Manager<NeedsBroken> { }

        class ForgotDependsOn : Manager<ForgotDependsOn>
        {
            protected override void OnInitialize() => calls.Add(First.Instance == null ? "no First" : "First");
        }

        class ReadsInAwake : MonoBehaviour
        {
            public bool found;
            void Awake() => found = First.Instance != null;
        }

        readonly List<GameObject> objects = new();

        [SetUp]
        public void SetUp() => calls.Clear();

        [TearDown]
        public void TearDown()
        {
            ManagerInitializer.ResetForTests();
            foreach (var go in objects) Object.Destroy(go);
            objects.Clear();
        }

        // Inactive, so its own Awake doesn't run and take it for a copy in the scene.
        GameObject Prefab(int value)
        {
            var go = new GameObject("prefab");
            go.SetActive(false);
            go.AddComponent<First>().value = value;
            objects.Add(go);
            return go;
        }

        [Test]
        public void CreatesInDependencyOrder_OutsideTheScene()
        {
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(Second)), ManagerEntry.For(typeof(First)));

            Assert.AreEqual(new[] { "First on", "Second on" }, calls);
            Assert.AreEqual("DontDestroyOnLoad", First.Instance.gameObject.scene.name);
        }

        [Test]
        public void IsAvailableInAwake()
        {
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(First)));
            var go = new GameObject();
            objects.Add(go);
            Assert.IsTrue(go.AddComponent<ReadsInAwake>().found);
        }

        [Test]
        public void PrefersUserPrefab_ThenDefault_ThenCodeValues()
        {
            var entry = ManagerEntry.For(typeof(First));
            ManagerInitializer.ResetForTests(entry);
            Assert.AreEqual(1, First.Instance.value);

            entry.defaultPrefab = Prefab(2);
            ManagerInitializer.ResetForTests(entry);
            Assert.AreEqual(2, First.Instance.value);

            entry.userPrefab = Prefab(3);
            ManagerInitializer.ResetForTests(entry);
            Assert.AreEqual(3, First.Instance.value);
        }

        [UnityTest]
        public IEnumerator CopyInScene_IsDestroyedWithWarning()
        {
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(First)));
            var original = First.Instance;

            LogAssert.Expect(LogType.Warning, new Regex("destroying the copy 'copy'"));
            var copy = new GameObject("copy");
            copy.AddComponent<First>();
            yield return null;

            Assert.IsTrue(copy == null);
            Assert.AreSame(original, First.Instance);
            Assert.AreEqual(new[] { "First on" }, calls);
        }

        [Test]
        public void TurnedOff_ReturnsNullAndLogsOnce()
        {
            var entry = ManagerEntry.For(typeof(First));
            entry.enabled = false;
            ManagerInitializer.ResetForTests(entry);

            Assert.IsFalse(First.IsEnabled);
            LogAssert.Expect(LogType.Error, new Regex("First is not available: it is turned off"));
            Assert.IsNull(First.Instance);
            Assert.IsNull(First.Instance);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator TurnedOff_CopyInSceneDoesNotTakeItsPlace()
        {
            var entry = ManagerEntry.For(typeof(First));
            entry.enabled = false;
            ManagerInitializer.ResetForTests(entry);

            LogAssert.Expect(LogType.Warning, new Regex("destroying the copy 'copy'"));
            var copy = new GameObject("copy");
            copy.AddComponent<First>();
            Assert.IsFalse(First.IsEnabled);
            yield return null;
            Assert.IsTrue(copy == null);
        }

        [Test]
        public void FailedInitialize_CountsAsOffForItAndItsDependents()
        {
            LogAssert.Expect(LogType.Exception, new Regex("broken on purpose"));
            LogAssert.Expect(LogType.Error, new Regex("Broken' was not created: it failed to initialize"));
            LogAssert.Expect(LogType.Error, new Regex("'test/needsbroken' was not created: it needs '.*Broken', which failed to initialize"));
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(Broken)), ManagerEntry.For(typeof(NeedsBroken)), ManagerEntry.For(typeof(First)));

            Assert.IsFalse(Broken.IsEnabled);
            Assert.IsFalse(NeedsBroken.IsEnabled);
            Assert.IsTrue(First.IsEnabled);
            Assert.AreEqual(new[] { "First on" }, calls);
        }

        [Test]
        public void UndeclaredDependency_SuggestsDependsOn()
        {
            LogAssert.Expect(LogType.Error, new Regex("First is not available: it has not been created yet.*DependsOn"));
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(ForgotDependsOn)), ManagerEntry.For(typeof(First)));
            Assert.AreEqual(new[] { "no First", "First on" }, calls);
        }

        [Test]
        public void DependencyTurnedOff_TurnsOffDependentsWithTheChain()
        {
            var first = ManagerEntry.For(typeof(First));
            first.enabled = false;

            LogAssert.Expect(LogType.Error, new Regex("'test/second' was not created: it needs '.*First', which is turned off"));
            ManagerInitializer.ResetForTests(first, ManagerEntry.For(typeof(Second)));
            Assert.IsFalse(Second.IsEnabled);
        }

        [Test]
        public void Quitting_TellsEveryoneThenShutsDownInReverse_AndCreatesNothing()
        {
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(First)), ManagerEntry.For(typeof(Second)));
            var first = First.Instance;
            var second = Second.Instance;
            calls.Clear();

            ManagerInitializer.Quit();
            Assert.IsNull(First.Instance);
            Object.DestroyImmediate(first.gameObject); // Unity does this right after; must not shut down twice
            Object.DestroyImmediate(second.gameObject);

            Assert.AreEqual(new[] { "First quitting", "Second quitting", "Second off", "First off" }, calls);
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator SurvivesSceneChange()
        {
            ManagerInitializer.ResetForTests(ManagerEntry.For(typeof(First)));
            var original = First.Instance;
            var previous = SceneManager.GetActiveScene();
            var next = SceneManager.CreateScene("ManagerTests next");
            SceneManager.SetActiveScene(next);
            yield return null;
            SceneManager.SetActiveScene(previous);
            yield return SceneManager.UnloadSceneAsync(next);

            Assert.AreSame(original, First.Instance);
            Assert.IsTrue(original != null);
        }
    }
}
