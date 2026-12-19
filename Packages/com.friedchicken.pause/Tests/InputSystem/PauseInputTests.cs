using System.Collections;
using System.Linq;
using System.Reflection;
using FriedChicken.Managers;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace FriedChicken.Pause.Tests
{
    public class PauseInputTests
    {
        GameObject root;
        InputActionAsset asset;
        InputActionMap player, vehicle, ui;

        static PauseManager Pause => PauseManager.Instance;

        [SetUp]
        public void SetUp()
        {
            // The tests of the Manager package, in the same run, destroy every manager.
            if (!PauseManager.IsEnabled)
                typeof(ManagerBase).Assembly.GetType("FriedChicken.Managers.ManagerInitializer")
                    .GetMethod("CreateFromList", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);

            root = new GameObject("root");
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            player = AddMap("Player");
            vehicle = AddMap("Vehicle");
            ui = AddMap("UI");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Pause.Clear();
            Object.Destroy(root);
            yield return null;
            Object.Destroy(asset);
        }

        InputActionMap AddMap(string name)
        {
            var map = asset.AddActionMap(name);
            map.AddAction("Act", binding: "<Keyboard>/space");
            return map;
        }

        GameObject Make(bool withPlayerInput, params InputActionMap[] chosen)
        {
            var go = new GameObject("input");
            go.SetActive(false);
            go.transform.SetParent(root.transform);
            var input = go.AddComponent<PauseInput>();
            input.mapIds = chosen.Select(map => map.id.ToString()).ToList();
            if (withPlayerInput)
            {
                var playerInput = go.AddComponent<PlayerInput>();
                playerInput.actions = asset;
                playerInput.defaultActionMap = "Player";
            }
            else input.actions = asset;
            go.SetActive(true);
            return go;
        }

        [Test]
        public void TurnsOffOnlyTheChosenMaps_AndBackOnOnlyTheOnesThatWereOn()
        {
            Make(false, player, vehicle);
            player.Enable();
            ui.Enable();

            Pause.Pause(root);
            Assert.AreEqual((false, false, true), (player.enabled, vehicle.enabled, ui.enabled));
            Pause.Resume(root);
            Assert.AreEqual((true, false, true), (player.enabled, vehicle.enabled, ui.enabled));
        }

        [Test]
        public void ActivatedDuringThePause_TurnsOffAtOnce_AndDeactivatedTurnsBackOn()
        {
            player.Enable();
            Pause.Pause(root);
            var go = Make(false, player);
            Assert.IsFalse(player.enabled);
            go.SetActive(false);
            Assert.IsTrue(player.enabled);
        }

        [Test]
        public void PlayerInput_UsesItsOwnCopyOfTheActions()
        {
            var first = Make(true, player).GetComponent<PlayerInput>().actions;
            var second = Make(true, player).GetComponent<PlayerInput>().actions;
            Assert.AreNotSame(first, second);
            Assert.IsTrue(first.FindActionMap("Player").enabled);
            Assert.IsTrue(second.FindActionMap("Player").enabled);

            Pause.Pause(root);
            Assert.IsFalse(first.FindActionMap("Player").enabled);
            Assert.IsFalse(second.FindActionMap("Player").enabled);
            Pause.Resume(root);
            Assert.IsTrue(first.FindActionMap("Player").enabled);
            Assert.IsTrue(second.FindActionMap("Player").enabled);
        }

        [Test]
        public void PlayerInput_DeactivatedDuringThePause_StaysOffUntilResume()
        {
            var go = Make(true, player);
            var map = go.GetComponent<PlayerInput>().actions.FindActionMap("Player");

            Pause.Pause(root);
            go.SetActive(false);
            Assert.IsFalse(map.enabled);
            go.SetActive(true);
            Assert.IsFalse(map.enabled);
            Pause.Resume(root);
            Assert.IsTrue(map.enabled);
        }
    }
}
