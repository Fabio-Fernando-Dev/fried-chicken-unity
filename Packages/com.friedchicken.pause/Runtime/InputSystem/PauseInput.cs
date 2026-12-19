using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FriedChicken.Pause
{
    /// <summary>
    /// Turns off the chosen action maps during the pause, and back on only those that were on.
    /// Uses the actions of the PlayerInput on the same object, if there is one.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)] // after PlayerInput, which turns its maps on when enabled
    [AddComponentMenu("Fried Chicken/Pause Input")]
    public sealed class PauseInput : MonoBehaviour
    {
        [SerializeField] internal InputActionAsset actions;
        [SerializeField] internal List<string> mapIds = new(); // IDs, so renaming a map keeps the choice

        readonly List<InputActionMap> turnedOff = new();

        void OnEnable()
        {
            var pause = PauseManager.Instance;
            if (pause == null) return;
            pause.OnPaused.AddListener(TurnOff);
            pause.OnResumed.AddListener(TurnOn);
            if (pause.IsPaused) TurnOff();
        }

        void OnDisable()
        {
            if (PauseManager.IsEnabled)
            {
                PauseManager.Instance.OnPaused.RemoveListener(TurnOff);
                PauseManager.Instance.OnResumed.RemoveListener(TurnOn);
            }
            TurnOn();
        }

        void TurnOff()
        {
            // PlayerInput may use its own copy of the asset.
            var source = TryGetComponent<PlayerInput>(out var player) ? player.actions : actions;
            if (source == null)
            {
                Debug.LogWarning($"[Pause] Pause Input on '{name}' has no actions.", this);
                return;
            }
            foreach (var id in mapIds)
            {
                var map = source.FindActionMap(id);
                if (map == null || !map.enabled) continue;
                map.Disable();
                turnedOff.Add(map);
            }
        }

        void TurnOn()
        {
            // A PlayerInput that is off keeps its maps off, and turns them on by itself later.
            if (!TryGetComponent<PlayerInput>(out var player) || player.isActiveAndEnabled)
                foreach (var map in turnedOff) map.Enable();
            turnedOff.Clear();
        }
    }
}
