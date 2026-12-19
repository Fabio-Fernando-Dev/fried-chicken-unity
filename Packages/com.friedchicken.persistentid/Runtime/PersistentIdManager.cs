using System;
using System.Collections.Generic;
using FriedChicken.Managers;
using UnityEngine;
using UnityEngine.Events;

namespace FriedChicken.PersistentIds
{
    /// <summary>Finds active objects by their <see cref="PersistentId"/>. Disabled objects count as not loaded.</summary>
    [Manager("com.friedchicken.persistentid/registry")]
    public sealed class PersistentIdManager : Manager<PersistentIdManager>
    {
        readonly Dictionary<string, PersistentId> loaded = new();
        readonly Dictionary<string, UnityAction<PersistentId>> watchers = new();

        /// <summary>False, without an error, if no active object has this ID.</summary>
        public bool TryFind(string id, out PersistentId found)
        {
            found = null;
            return id != null && loaded.TryGetValue(id, out found);
        }

        /// <summary>
        /// Calls <paramref name="onChanged"/> now and each time the object with this ID appears or goes away,
        /// with null when it is not loaded. Call <see cref="Unwatch"/> when done.
        /// </summary>
        public void Watch(string id, UnityAction<PersistentId> onChanged)
        {
            watchers[id] = watchers.GetValueOrDefault(id) + onChanged;
            onChanged(loaded.GetValueOrDefault(id));
        }

        public void Unwatch(string id, UnityAction<PersistentId> onChanged)
        {
            if (!watchers.TryGetValue(id, out var current)) return;
            current -= onChanged;
            if (current == null) watchers.Remove(id);
            else watchers[id] = current;
        }

        internal void Add(PersistentId item)
        {
            if (loaded.TryAdd(item.Id, item)) Notify(item.Id, item);
            else if (loaded[item.Id] != item)
                Debug.LogError($"[PersistentIds] '{item.name}' was ignored: '{loaded[item.Id].name}' already has the ID '{item.Id}'.", item);
        }

        internal void Remove(PersistentId item)
        {
            if (!loaded.TryGetValue(item.Id, out var current) || current != item) return;
            loaded.Remove(item.Id);
            Notify(item.Id, null);
        }

        void Notify(string id, PersistentId item)
        {
            if (!watchers.TryGetValue(id, out var current)) return;
            foreach (UnityAction<PersistentId> onChanged in current.GetInvocationList())
                try { onChanged(item); }
                catch (Exception e) { Debug.LogException(e); } // one bad listener must not silence the others
        }
    }
}
