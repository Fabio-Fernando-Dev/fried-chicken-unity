using UnityEngine;

namespace FriedChicken.Pause
{
    /// <summary>Pauses the game while this object is active, such as a menu or inventory screen.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Fried Chicken/Pause While Active")]
    public sealed class PauseWhileActive : MonoBehaviour
    {
        void OnEnable()
        {
            var pause = PauseManager.Instance;
            if (pause != null) pause.Pause(this);
        }

        void OnDisable()
        {
            if (PauseManager.IsEnabled) PauseManager.Instance.Resume(this);
        }
    }
}
