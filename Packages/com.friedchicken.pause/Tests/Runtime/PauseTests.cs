using System;
using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using FriedChicken.Managers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace FriedChicken.Pause.Tests
{
    public class PauseTests
    {
        GameObject root, menu, dialogue;
        int paused, resumed, warnings;

        static PauseManager Pause => PauseManager.Instance;

        [SetUp]
        public void SetUp()
        {
            // The tests of the Manager package, in the same run, destroy every manager.
            if (!PauseManager.IsEnabled)
                typeof(ManagerBase).Assembly.GetType("FriedChicken.Managers.ManagerInitializer")
                    .GetMethod("CreateFromList", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);

            root = new GameObject("root");
            menu = Make("menu");
            dialogue = Make("dialogue");
            paused = resumed = warnings = 0;
            Pause.OnPaused.AddListener(CountPaused);
            Pause.OnResumed.AddListener(CountResumed);
            Application.logMessageReceived += CountWarnings;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Application.logMessageReceived -= CountWarnings;
            Pause.OnPaused.RemoveListener(CountPaused);
            Pause.OnResumed.RemoveListener(CountResumed);
            Pause.Clear();
            Pause.pauseAudio = true;
            Pause.pauseOnFocusLossDesktop = false;
            Pause.pauseOnFocusLossMobile = true;
            Time.timeScale = 1;
            AudioListener.pause = false;
            Object.Destroy(root);
            yield return null;
        }

        void CountPaused() => paused++;
        void CountResumed() => resumed++;

        void CountWarnings(string message, string stackTrace, LogType type)
        {
            if (type == LogType.Warning) warnings++;
        }

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform);
            return go;
        }

        [Test]
        public void TwoReasons_ResumesOnlyWhenTheLastOneLeaves()
        {
            Pause.Pause(menu);
            Pause.Pause(dialogue);
            CollectionAssert.AreEquivalent(new[] { menu, dialogue }, Pause.Reasons);

            Pause.Resume(menu);
            Assert.IsTrue(Pause.IsPaused);
            Assert.AreEqual(0, Time.timeScale);

            Pause.Resume(dialogue);
            Assert.IsFalse(Pause.IsPaused);
            Assert.AreEqual(1, Time.timeScale);
            Assert.AreEqual((1, 1), (paused, resumed));
        }

        [Test]
        public void SameReasonTwice_CountsOnce()
        {
            Pause.Pause(menu);
            Pause.Pause(menu);
            Pause.Resume(menu);
            Assert.IsFalse(Pause.IsPaused);
            Assert.AreEqual((1, 1), (paused, resumed));
        }

        [Test]
        public void UnknownReason_Warns_AndNullIsAnError()
        {
            LogAssert.Expect(LogType.Warning, new Regex("'menu' is not pausing"));
            Pause.Resume(menu);
            Assert.Throws<ArgumentNullException>(() => Pause.Pause(null));
            Assert.Throws<ArgumentNullException>(() => Pause.Resume(null));
            Assert.AreEqual((0, 0), (paused, resumed));
        }

        [Test]
        public void Clear_RemovesEveryReason_WithoutWarnings()
        {
            Pause.Pause(menu);
            Pause.Pause(dialogue);
            Pause.Clear();
            Assert.IsFalse(Pause.IsPaused);
            Assert.AreEqual(1, Time.timeScale);

            Pause.Resume(menu);
            Pause.Clear();
            Assert.AreEqual((1, 1), (paused, resumed));
            Assert.AreEqual(0, warnings);

            Pause.Pause(dialogue); // a cleared reason can pause again
            Assert.IsTrue(Pause.IsPaused);
        }

        [Test]
        public void Resume_RestoresTheTimeScaleFromBeforeThePause()
        {
            Time.timeScale = 0.5f;
            Pause.Pause(menu);
            Pause.Resume(menu);
            Assert.AreEqual(0.5f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator TimeScaleChangedDuringThePause_IsUsedOnlyOnResume()
        {
            Pause.Pause(menu);
            Time.timeScale = 0.25f;
            yield return null;
            Assert.AreEqual(0, Time.timeScale);
            Pause.Resume(menu);
            Assert.AreEqual(0.25f, Time.timeScale);

            Pause.Pause(menu);
            Time.timeScale = 0.75f;
            Pause.Resume(menu); // in the same frame
            Assert.AreEqual(0.75f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator DestroyedReason_LeavesWithAWarning()
        {
            Pause.Pause(menu);
            Pause.Pause(dialogue);
            LogAssert.Expect(LogType.Warning, new Regex(@"'menu \(GameObject\)' was destroyed"));
            Object.DestroyImmediate(menu);
            yield return null;
            Assert.IsTrue(Pause.IsPaused);

            LogAssert.Expect(LogType.Warning, new Regex("'dialogue .* was destroyed"));
            Object.DestroyImmediate(dialogue);
            yield return null;
            Assert.IsFalse(Pause.IsPaused);
            Assert.AreEqual(1, Time.timeScale);
            Assert.AreEqual((1, 1), (paused, resumed));
        }

        [UnityTest]
        public IEnumerator UnloadedScene_TakesItsReasonsAway()
        {
            var scene = SceneManager.CreateScene("PauseTests other");
            menu.transform.SetParent(null);
            SceneManager.MoveGameObjectToScene(menu, scene);
            Pause.Pause(menu);

            LogAssert.Expect(LogType.Warning, new Regex("'menu .* was destroyed"));
            yield return SceneManager.UnloadSceneAsync(scene);
            yield return null;
            yield return null;
            Assert.IsFalse(Pause.IsPaused);
        }

        [Test]
        public void PauseWhileActive_FollowsTheObject()
        {
            menu.AddComponent<PauseWhileActive>();
            Assert.IsTrue(Pause.IsPaused);
            menu.SetActive(false);
            Assert.IsFalse(Pause.IsPaused);
            menu.SetActive(true);
            Assert.IsTrue(Pause.IsPaused);
            Object.DestroyImmediate(menu);
            Assert.IsFalse(Pause.IsPaused);
            Assert.AreEqual(0, warnings);
        }

        [Test]
        public void PauseEvents_RaisesOnlyWhileActive()
        {
            var events = menu.AddComponent<PauseEvents>();
            int pausedHere = 0, resumedHere = 0;
            events.OnPaused.AddListener(() => pausedHere++);
            events.OnResumed.AddListener(() => resumedHere++);

            Pause.Pause(dialogue);
            Pause.Resume(dialogue);
            Assert.AreEqual((1, 1), (pausedHere, resumedHere));

            menu.SetActive(false);
            Pause.Pause(dialogue);
            menu.SetActive(true); // already paused: no OnPaused
            Assert.AreEqual((1, 1), (pausedHere, resumedHere));
            Pause.Resume(dialogue);
            Assert.AreEqual((1, 2), (pausedHere, resumedHere));
        }

        [Test]
        public void IgnorePause_IncludesChildren_AndNewOnesAfterRefresh()
        {
            GameObject Child()
            {
                var child = new GameObject("child", typeof(Animator), typeof(ParticleSystem), typeof(AudioSource));
                child.transform.SetParent(menu.transform);
                return child;
            }

            void AssertIgnores(GameObject child, bool expected)
            {
                Assert.AreEqual(expected, child.GetComponent<Animator>().updateMode == AnimatorUpdateMode.UnscaledTime);
                Assert.AreEqual(expected, child.GetComponent<ParticleSystem>().main.useUnscaledTime);
                Assert.AreEqual(expected, child.GetComponent<AudioSource>().ignoreListenerPause);
            }

            var first = Child();
            var ignore = menu.AddComponent<IgnorePause>();
            AssertIgnores(first, true);

            var second = Child();
            AssertIgnores(second, false);
            ignore.Refresh();
            AssertIgnores(second, true);
        }

        [Test]
        public void Audio_FollowsTheOption_AndReturnsToItsState()
        {
            Pause.Pause(menu);
            Assert.IsTrue(AudioListener.pause);
            Pause.Resume(menu);
            Assert.IsFalse(AudioListener.pause);

            Pause.pauseAudio = false;
            Pause.Pause(menu);
            Assert.IsFalse(AudioListener.pause);
            Pause.Resume(menu);

            Pause.pauseAudio = true;
            AudioListener.pause = true; // paused by the game itself
            Pause.Pause(menu);
            Pause.Resume(menu);
            Assert.IsTrue(AudioListener.pause);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void FocusLoss_FollowsTheOptionOfThePlatform(bool mobile)
        {
            Pause.pauseOnFocusLossMobile = mobile;
            Pause.pauseOnFocusLossDesktop = !mobile;

            Pause.SetFocus(false, !mobile);
            Assert.IsFalse(Pause.IsPaused);

            Pause.SetFocus(false, mobile);
            Assert.IsTrue(Pause.IsPaused);
            Pause.SetFocus(true, mobile);
            Assert.IsFalse(Pause.IsPaused);

            Pause.SetFocus(true, mobile); // sent when the app starts
            Assert.AreEqual(0, warnings);
        }

        [Test]
        public void Shutdown_RestoresTimeAndAudio()
        {
            Pause.Pause(menu);
            typeof(ManagerBase).GetMethod("Shutdown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(Pause, null);
            Assert.AreEqual(1, Time.timeScale);
            Assert.IsFalse(AudioListener.pause);
        }
    }
}
