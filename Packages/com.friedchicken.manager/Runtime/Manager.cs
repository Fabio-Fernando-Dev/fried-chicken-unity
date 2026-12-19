using UnityEngine;

namespace FriedChicken.Managers
{
    /// <summary>Non-generic part of <see cref="Manager{T}"/>. Derive from that one instead.</summary>
    public abstract class ManagerBase : MonoBehaviour
    {
        internal ManagerBase() { }

        void Awake()
        {
            if (ManagerInitializer.Creating) return;
            Debug.LogWarning($"[Managers] {GetType().Name} is created automatically; destroying the copy '{name}' found in a scene.");
            Destroy(gameObject);
        }

        void OnDestroy() => ManagerInitializer.Remove(this);

        /// <summary>Use instead of Awake. The managers in DependsOn are ready by now.</summary>
        protected virtual void OnInitialize() { }

        /// <summary>The game is closing and every manager still works. Last chance to save.</summary>
        protected virtual void OnQuitting() { }

        /// <summary>Use instead of OnDestroy. The managers in DependsOn are still available.</summary>
        protected virtual void OnShutdown() { }

        internal void Initialize() => OnInitialize();
        internal void Quit() => OnQuitting();
        internal void Shutdown() => OnShutdown();
    }

    /// <summary>
    /// Base for global managers: <c>class GameManager : Manager&lt;GameManager&gt;</c>.
    /// Created before the first scene and kept until the game ends; nothing to place in a scene.
    /// Time-based managers choose between game time (stops on pause) and unscaled time themselves.
    /// </summary>
    /// <typeparam name="T">The manager class itself.</typeparam>
    public abstract class Manager<T> : ManagerBase where T : Manager<T>
    {
        /// <summary>The manager, or null (with one error per Play) if it is turned off.</summary>
        public static T Instance => ManagerInitializer.Get<T>();

        /// <summary>True if the manager exists. Never logs.</summary>
        public static bool IsEnabled => ManagerInitializer.Has(typeof(T));
    }
}
