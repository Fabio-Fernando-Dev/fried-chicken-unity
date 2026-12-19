using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace FriedChicken.Managers
{
    /// <summary>Creates the managers in dependency order before the first scene, and holds the live ones.</summary>
    static class ManagerInitializer
    {
        static readonly Dictionary<Type, ManagerBase> live = new();
        static readonly List<ManagerBase> created = new(); // the live ones, in creation order
        static readonly Dictionary<string, string> off = new(); // id -> why it was not created
        static readonly HashSet<Type> reported = new();
        static bool starting, quitting;

        internal static bool Creating { get; private set; }

        internal static bool Has(Type type) => live.ContainsKey(type);
        internal static ManagerBase Find(Type type) => live.GetValueOrDefault(type);

        internal static T Get<T>() where T : ManagerBase
        {
            if (live.TryGetValue(typeof(T), out var manager)) return (T)manager;
            if (quitting || !Application.isPlaying || !reported.Add(typeof(T))) return null;

            var why = off.TryGetValue(ManagerEntry.IdOf(typeof(T)), out var reason) ? reason
                : starting ? "has not been created yet. If this manager needs it, declare it in [Manager(DependsOn = ...)]"
                : "has not been created";
            Debug.LogError($"[Managers] {typeof(T).Name} is not available: it {why}.");
            return null;
        }

        internal static void Remove(ManagerBase manager)
        {
            if (!live.TryGetValue(manager.GetType(), out var current) || current != manager) return;
            try { manager.Shutdown(); }
            catch (Exception e) { Debug.LogException(e, manager); }
            live.Remove(manager.GetType());
            created.Remove(manager);
        }

        // Statics survive entering Play mode when domain reload is off.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear()
        {
            live.Clear();
            created.Clear();
            off.Clear();
            reported.Clear();
            starting = quitting = false;
            Application.quitting -= Quit;
            Application.quitting += Quit;
        }

        // Unity destroys objects in any order, so shut down here, while everything is still alive.
        internal static void Quit()
        {
            quitting = true;
            foreach (var manager in created.ToArray())
                try { manager.Quit(); }
                catch (Exception e) { Debug.LogException(e, manager); }
            for (int i = created.Count - 1; i >= 0; i--) Remove(created[i]);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CreateFromList()
        {
            var list = Resources.Load<ManagerList>(ManagerList.ResourceName);
            if (list != null) CreateAll(list.entries);
            else Debug.LogError($"[Managers] '{ManagerList.ResourceName}' was not found in Resources; no manager was created.");
        }

        /// <summary>Replaces every live manager with only these ones.</summary>
        internal static void ResetForTests(params ManagerEntry[] entries)
        {
            for (int i = created.Count - 1; i >= 0; i--) Object.DestroyImmediate(created[i].gameObject);
            Clear();
            CreateAll(entries);
        }

        static void CreateAll(IReadOnlyList<ManagerEntry> entries)
        {
            starting = true;
            foreach (var entry in Order(entries, off))
            {
                var failed = Array.Find(entry.dependsOn, off.ContainsKey); // a dependency failed just now
                if (failed == null) Create(entry);
                else off[entry.id] = Needs(failed, off[failed]);
            }
            starting = false;
            foreach (var entry in entries)
                if (entry.enabled && off.TryGetValue(entry.id, out var why))
                    Debug.LogError($"[Managers] '{entry.id}' was not created: it {why}.");
        }

        static void Create(ManagerEntry entry)
        {
            var type = Type.GetType(entry.type);
            if (type == null)
            {
                off[entry.id] = $"has no class '{entry.type}' in this build"; // logged by CreateAll
                return;
            }

            var prefab = entry.userPrefab != null ? entry.userPrefab : entry.defaultPrefab;
            ManagerBase manager;
            Creating = true;
            try
            {
                var go = prefab != null ? Object.Instantiate(prefab) : new GameObject();
                go.name = type.Name;
                Object.DontDestroyOnLoad(go);
                if (!go.TryGetComponent(type, out var component))
                {
                    if (prefab != null) Debug.LogError($"[Managers] Prefab '{prefab.name}' has no {type.Name}; using default values.", prefab);
                    component = go.AddComponent(type);
                }
                manager = (ManagerBase)component;
            }
            finally { Creating = false; }

            live[type] = manager;
            created.Add(manager);
            try { manager.Initialize(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                off[entry.id] = "failed to initialize (see the exception above)";
                live.Remove(type); // before destroying, so it doesn't shut down what never started
                created.Remove(manager);
                Object.DestroyImmediate(manager.gameObject);
            }
        }

        static string Needs(string id, string why) => $"needs '{id}', which {why}";

        /// <summary>
        /// Enabled entries, dependencies first. Whatever can't be created goes to <paramref name="reasons"/>
        /// with the whole chain: "needs 'a', which needs 'b', which is turned off".
        /// </summary>
        internal static List<ManagerEntry> Order(IReadOnlyList<ManagerEntry> entries, Dictionary<string, string> reasons)
        {
            var byId = new Dictionary<string, ManagerEntry>();
            foreach (var entry in entries) byId.TryAdd(entry.id, entry);

            var result = new List<ManagerEntry>();
            var visited = new Dictionary<string, bool>(); // false while its dependencies are being visited
            foreach (var entry in byId.Values) Visit(entry);
            return result;

            void Visit(ManagerEntry entry)
            {
                if (visited.TryGetValue(entry.id, out var done))
                {
                    if (!done) reasons[entry.id] = "is part of a circular dependency";
                    return;
                }
                visited[entry.id] = false;

                if (!entry.enabled) reasons[entry.id] = "is turned off in Fried Chicken > Managers";
                else
                    foreach (var id in entry.dependsOn)
                    {
                        if (byId.TryGetValue(id, out var dependency)) Visit(dependency);
                        else reasons[id] = "is not installed";
                        if (!reasons.TryGetValue(id, out var why)) continue;
                        reasons[entry.id] = Needs(id, why);
                        break;
                    }

                visited[entry.id] = true;
                if (!reasons.ContainsKey(entry.id)) result.Add(entry);
            }
        }
    }
}
