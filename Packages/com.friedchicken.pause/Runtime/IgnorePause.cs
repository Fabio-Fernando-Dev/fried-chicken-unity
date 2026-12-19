using UnityEngine;

namespace FriedChicken.Pause
{
    /// <summary>
    /// Keeps the animations, particles and sounds of this object and its children running during the pause.
    /// Disabling it does not undo the change.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Fried Chicken/Ignore Pause")]
    public sealed class IgnorePause : MonoBehaviour
    {
        void OnEnable() => Refresh();

        /// <summary>Call after adding children, to include them.</summary>
        public void Refresh()
        {
            foreach (var animator in GetComponentsInChildren<Animator>(true)) animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            foreach (var source in GetComponentsInChildren<AudioSource>(true)) source.ignoreListenerPause = true;
            foreach (var particles in GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = particles.main;
                main.useUnscaledTime = true;
            }
        }
    }
}
