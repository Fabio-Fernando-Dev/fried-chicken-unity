using UnityEngine;
using UnityEngine.Events;

namespace FriedChicken.Pause
{
    /// <summary>
    /// Events for when the game pauses and resumes while this object is active.
    /// Activating it with the game already paused does not raise <see cref="OnPaused"/>.
    /// </summary>
    [AddComponentMenu("Fried Chicken/Pause Events")]
    public sealed class PauseEvents : MonoBehaviour
    {
        /// <summary>The game was running and is now paused.</summary>
        public UnityEvent OnPaused = new();

        /// <summary>The last reason is gone and the game is running again.</summary>
        public UnityEvent OnResumed = new();

        void OnEnable()
        {
            var pause = PauseManager.Instance;
            if (pause == null) return;
            pause.OnPaused.AddListener(RaisePaused);
            pause.OnResumed.AddListener(RaiseResumed);
        }

        void OnDisable()
        {
            if (!PauseManager.IsEnabled) return;
            PauseManager.Instance.OnPaused.RemoveListener(RaisePaused);
            PauseManager.Instance.OnResumed.RemoveListener(RaiseResumed);
        }

        void RaisePaused() => OnPaused.Invoke();
        void RaiseResumed() => OnResumed.Invoke();
    }
}
