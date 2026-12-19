using System;
using System.Collections.Generic;
using FriedChicken.Managers;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

namespace FriedChicken.Pause
{
    /// <summary>
    /// Pauses the game while at least one reason is active. The reason is the object that asked for the pause.
    /// Anything that uses game time stops; scripts that use unscaled time must check <see cref="IsPaused"/>.
    /// </summary>
    [Manager("com.friedchicken.pause/pause")]
    [DefaultExecutionOrder(10000)] // its LateUpdate sees what the other scripts did to timeScale
    public sealed class PauseManager : Manager<PauseManager>
    {
        [Tooltip("Pauses the sound of the game. Objects with Ignore Pause keep theirs.")]
        [SerializeField] internal bool pauseAudio = true;
        [Tooltip("Pauses while the window is not focused. Has no effect in the editor.")]
        [SerializeField] internal bool pauseOnFocusLossDesktop;
        [Tooltip("Pauses while the app is not focused or is in the background. Has no effect in the editor.")]
        [SerializeField] internal bool pauseOnFocusLossMobile = true;

        /// <summary>The game was running and is now paused.</summary>
        public UnityEvent OnPaused = new();

        /// <summary>The last reason is gone and the game is running again.</summary>
        public UnityEvent OnResumed = new();

        readonly Dictionary<Object, string> reasons = new(); // with the name, to report the destroyed ones
        readonly HashSet<Object> cleared = new(); // may still call Resume, which is not a mistake
        readonly List<Object> destroyed = new();
        float gameTimeScale;
        bool audioHeld, gameAudioPaused;

        /// <summary>True while at least one reason is active.</summary>
        public bool IsPaused => reasons.Count > 0;

        /// <summary>Who is pausing the game.</summary>
        public IReadOnlyCollection<Object> Reasons => reasons.Keys;

        /// <summary>Pauses until <see cref="Resume"/> is called with the same reason. Repeating it changes nothing.</summary>
        /// <param name="reason">Who is pausing, usually the script that calls this. Can't be null.</param>
        public void Pause(Object reason)
        {
            if (reason == null) throw new ArgumentNullException(nameof(reason));
            cleared.Remove(reason);
            if (!reasons.TryAdd(reason, $"{reason.name} ({reason.GetType().Name})") || reasons.Count > 1) return;

            gameTimeScale = Time.timeScale;
            Time.timeScale = 0;
            audioHeld = pauseAudio;
            if (audioHeld)
            {
                gameAudioPaused = AudioListener.pause;
                AudioListener.pause = true;
            }
            OnPaused.Invoke();
        }

        /// <summary>Removes the reason. The game only resumes when no other is left.</summary>
        /// <param name="reason">The same object given to <see cref="Pause"/>. Logs a warning if it is not pausing the game.</param>
        public void Resume(Object reason)
        {
            if (reason is null) throw new ArgumentNullException(nameof(reason)); // a destroyed one is fine
            if (reasons.Remove(reason))
            {
                if (!IsPaused) ResumeGame();
            }
            else if (!cleared.Remove(reason))
                Debug.LogWarning($"[Pause] Resume was ignored: '{(reason != null ? reason.name : "a destroyed object")}' is not pausing the game.", reason);
        }

        /// <summary>Removes every reason, such as when loading a saved game.</summary>
        public void Clear()
        {
            if (!IsPaused) return;
            cleared.RemoveWhere(reason => reason == null);
            cleared.UnionWith(reasons.Keys);
            reasons.Clear();
            ResumeGame();
        }

        void LateUpdate()
        {
            if (!IsPaused) return;
            HoldTime();

            foreach (var reason in reasons.Keys)
                if (reason == null) destroyed.Add(reason);
            if (destroyed.Count == 0) return;

            foreach (var reason in destroyed)
            {
                Debug.LogWarning($"[Pause] '{reasons[reason]}' was destroyed without calling Resume; it no longer pauses the game.");
                reasons.Remove(reason);
            }
            destroyed.Clear();
            if (!IsPaused) ResumeGame();
        }

        void OnApplicationFocus(bool focused)
        {
            // On Android the on-screen keyboard also takes the focus.
            if (!Application.isEditor && (focused || !TouchScreenKeyboard.visible)) SetFocus(focused, Application.isMobilePlatform);
        }

        // With the keyboard open, Android only sends this one when the app goes to the background.
        void OnApplicationPause(bool paused)
        {
            if (!Application.isEditor) SetFocus(!paused, Application.isMobilePlatform);
        }

        internal void SetFocus(bool focused, bool mobile)
        {
            if (!focused)
            {
                if (mobile ? pauseOnFocusLossMobile : pauseOnFocusLossDesktop) Pause(this);
            }
            else if (reasons.ContainsKey(this)) Resume(this);
        }

        protected override void OnShutdown()
        {
            if (IsPaused) RestoreTimeAndAudio();
        }

        void ResumeGame()
        {
            RestoreTimeAndAudio();
            OnResumed.Invoke();
        }

        void RestoreTimeAndAudio()
        {
            HoldTime(); // something may have changed it in this same frame
            Time.timeScale = gameTimeScale;
            if (audioHeld) AudioListener.pause = gameAudioPaused;
        }

        // Whoever changes timeScale during the pause gets the new value when the game resumes.
        void HoldTime()
        {
            if (Time.timeScale == 0) return;
            gameTimeScale = Time.timeScale;
            Time.timeScale = 0;
        }
    }
}
