using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FriedChicken.PersistentIds
{
    /// <summary>
    /// Gives its GameObject an ID that stays the same between sessions. The editor fills it in for objects in scenes;
    /// objects created during the game get theirs from <see cref="Spawn"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-10000)] // registered before other scripts on the object wake up
    [AddComponentMenu("Fried Chicken/Persistent ID")]
    public sealed class PersistentId : MonoBehaviour
    {
        [SerializeField] internal string id = ""; // always empty in prefab assets
        [SerializeField] internal string localKey = ""; // tells apart the children of a spawned prefab

        /// <summary>The ID, or empty for a prefab and for copies not made by <see cref="Spawn"/>.</summary>
        public string Id => id;

        /// <summary>Number given to the last object spawned by this one. Save and restore it, so old IDs are not reused.</summary>
        public int SpawnCounter { get; set; }

        void OnEnable()
        {
            if (id.Length == 0)
                Debug.LogWarning($"[PersistentIds] '{name}' has no ID and can't be found. Create it with PersistentId.Spawn.", this);
            else if (PersistentIdManager.IsEnabled) PersistentIdManager.Instance.Add(this);
        }

        void OnDisable()
        {
            if (PersistentIdManager.IsEnabled) PersistentIdManager.Instance.Remove(this);
        }

        /// <summary>
        /// Creates a copy with the next ID of this object ("its ID/3"), in the same scene.
        /// Spawning in the same order gives the same IDs.
        /// </summary>
        /// <param name="prefab">A prefab with a Persistent ID on its root, not an object from a scene.</param>
        /// <param name="position">World position of the new object.</param>
        /// <param name="rotation">World rotation of the new object.</param>
        /// <returns>The new object, or null, with an error, if this object has no ID.</returns>
        public PersistentId Spawn(PersistentId prefab, Vector3 position, Quaternion rotation)
        {
            if (!CanSpawn(prefab)) return null;
            SpawnCounter++;
            return Create(prefab, $"{id}/{SpawnCounter.ToString(CultureInfo.InvariantCulture)}", position, rotation);
        }

        /// <summary>Creates again, when loading, an object that <see cref="Spawn"/> created. Its ID won't be given to another one.</summary>
        /// <param name="prefab">A prefab with a Persistent ID on its root, not an object from a scene.</param>
        /// <param name="savedId">The ID the object had when it was saved.</param>
        /// <param name="position">World position of the new object.</param>
        /// <param name="rotation">World rotation of the new object.</param>
        /// <returns>The new object, or null, with an error, if this object has no ID or did not spawn the saved one.</returns>
        public PersistentId Respawn(PersistentId prefab, string savedId, Vector3 position, Quaternion rotation)
        {
            if (!CanSpawn(prefab)) return null;
            if (savedId == null || !savedId.StartsWith(id + "/", StringComparison.Ordinal)
                || !int.TryParse(savedId[(id.Length + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                Debug.LogError($"[PersistentIds] '{name}' can't respawn '{savedId}': it was not spawned by this object.", this);
                return null;
            }
            SpawnCounter = Math.Max(SpawnCounter, number);
            return Create(prefab, savedId, position, rotation);
        }

        bool CanSpawn(PersistentId prefab)
        {
            if (prefab == null) throw new ArgumentNullException(nameof(prefab));
            if (id.Length > 0) return true;
            Debug.LogError($"[PersistentIds] '{name}' can't spawn '{prefab.name}': it has no ID itself.", this);
            return false;
        }

        PersistentId Create(PersistentId prefab, string newId, Vector3 position, Quaternion rotation)
        {
            // Under an inactive parent nothing wakes up until the IDs are set.
            var holder = new GameObject("PersistentId.Spawn");
            holder.SetActive(false);
            SceneManager.MoveGameObjectToScene(holder, gameObject.scene);

            var copy = Instantiate(prefab, position, rotation, holder.transform);
            copy.name = prefab.name;
            copy.id = newId;
            foreach (var child in copy.GetComponentsInChildren<PersistentId>(true))
            {
                if (child == copy) continue;
                if (child.localKey.Length == 0)
                    Debug.LogError($"[PersistentIds] '{child.name}' in '{prefab.name}' has no local key, so it gets no ID. Spawn a prefab, not an object from a scene.", prefab);
                child.id = child.localKey.Length == 0 ? "" : $"{newId}/{child.localKey}";
            }

            copy.transform.SetParent(null, true);
            Destroy(holder);
            return copy;
        }
    }
}
