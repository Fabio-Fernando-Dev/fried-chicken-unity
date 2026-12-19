using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FriedChicken.PersistentIds.Editor
{
    /// <summary>
    /// Fills in IDs (objects in scenes) and local keys (children in prefabs). Remembers who had which one, so that
    /// a copy gets a new value, and the original keeps its own even after reverting or applying a prefab.
    /// </summary>
    sealed class PersistentIdGenerator : AssetPostprocessor
    {
        const string ScriptPath = "Packages/com.friedchicken.persistentid/Runtime/PersistentId.cs";

        static readonly Dictionary<PersistentId, string> sceneIds = new();
        static readonly Dictionary<PersistentId, string> stageKeys = new();
        static readonly HashSet<string> importedPrefabs = new();

        internal static bool HasPendingPrefabs => importedPrefabs.Count > 0;

        [InitializeOnLoadMethod]
        static void OnLoad()
        {
            ObjectChangeEvents.changesPublished += OnChanges;
            EditorSceneManager.sceneOpened += (scene, _) => OnOpened(scene);
            EditorSceneManager.sceneSaving += (_, _) => SettleScenes();
            PrefabUtility.prefabInstanceReverted += _ => SettleScenes(); // not published as a change when done by script
            PrefabStage.prefabStageOpened += _ => SettleStage();
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode) SettleScenes();
                if (state == PlayModeStateChange.EnteredEditMode) OnAllOpened(); // the scenes were loaded again
            };
            EditorApplication.delayCall += OnAllOpened;
        }

        static void OnAllOpened()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) Remember(SceneManager.GetSceneAt(i));
            SettleScenes();
        }

        static void OnOpened(Scene scene)
        {
            Remember(scene);
            SettleScenes();
        }

        // IDs read from disk are never changed, even if repeated: saves may use them. PersistentIdChecker reports them.
        static void Remember(Scene scene)
        {
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) return;
            foreach (var item in In(scene))
                if (item.id.Length > 0) sceneIds[item] = item.id;
        }

        static void OnChanges(ref ObjectChangeEventStream stream)
        {
            if (Application.isPlaying) return;
            for (int i = 0; i < stream.length; i++)
            {
                if (!Matters(ref stream, i)) continue;
                SettleScenes();
                SettleStage();
                return;
            }
        }

        static bool Matters(ref ObjectChangeEventStream stream, int index)
        {
            switch (stream.GetEventType(index))
            {
                case ObjectChangeKind.ChangeGameObjectOrComponentProperties: // very frequent, e.g. while moving objects
                    stream.GetChangeGameObjectOrComponentPropertiesEvent(index, out var change);
                    return EditorUtility.EntityIdToObject(change.entityId) is PersistentId;
                case ObjectChangeKind.ChangeScene:
                case ObjectChangeKind.CreateGameObjectHierarchy:
                case ObjectChangeKind.ChangeGameObjectStructure:
                case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                case ObjectChangeKind.UpdatePrefabInstances:
                    return true;
                default:
                    return false;
            }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
                if (path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase)) importedPrefabs.Add(path);
            if (importedPrefabs.Count == 0) return;
            EditorApplication.delayCall -= FixImportedPrefabs;
            EditorApplication.delayCall += FixImportedPrefabs; // prefabs can't be saved during an import
        }

        static void FixImportedPrefabs()
        {
            if (Application.isPlaying) return; // the checker still reports them
            var paths = importedPrefabs.ToArray();
            importedPrefabs.Clear();
            foreach (var path in paths)
            {
                if (!UsesPersistentId(path) || !AssetDatabase.IsOpenForEdit(path)) continue;
                if (!ProblemsIn(AssetDatabase.LoadAssetAtPath<GameObject>(path)).Any()) continue;
                using var contents = new PrefabUtility.EditPrefabContentsScope(path);
                SettlePrefab(contents.prefabContentsRoot, new Dictionary<PersistentId, string>());
            }
            SettleScenes(); // instances may have lost an ID that was applied to the prefab, or have new children
        }

        /// <summary>Cheap test that avoids loading every prefab in the project.</summary>
        internal static bool UsesPersistentId(string path) => Array.IndexOf(AssetDatabase.GetDependencies(path), ScriptPath) >= 0;

        internal static IEnumerable<string> ProblemsIn(GameObject prefab)
        {
            var keys = new Dictionary<string, PersistentId>();
            foreach (var item in prefab.GetComponentsInChildren<PersistentId>(true))
            {
                if (item.id.Length > 0) yield return $"'{item.name}' has an ID, but prefabs can't have one";
                if (item.gameObject == prefab) continue;
                if (item.localKey.Length == 0) yield return $"'{item.name}' has no local key";
                else if (!keys.TryAdd(item.localKey, item))
                    yield return $"'{item.name}' and '{keys[item.localKey].name}' have the same local key '{item.localKey}'";
            }
        }

        internal static void SettleScenes()
        {
            if (Application.isPlaying) return;
            var all = new List<PersistentId>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isLoaded) all.AddRange(In(SceneManager.GetSceneAt(i)));
            Settle(all, nameof(PersistentId.id), item => item.id, NewId, sceneIds);
        }

        static void SettleStage()
        {
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null) SettlePrefab(stage.prefabContentsRoot, stageKeys);
        }

        static void SettlePrefab(GameObject root, Dictionary<PersistentId, string> known)
        {
            var all = root.GetComponentsInChildren<PersistentId>(true);
            foreach (var item in all)
                if (item.id.Length > 0) Set(item, nameof(PersistentId.id), "");
            Settle(all.Where(item => item.gameObject != root).ToList(), nameof(PersistentId.localKey), item => item.localKey, NewKey, known);
        }

        /// <summary>Gives a value to whoever has none or took someone else's, preferring the one it had before.</summary>
        static void Settle(List<PersistentId> all, string field, Func<PersistentId, string> get, Func<string> create, Dictionary<PersistentId, string> known)
        {
            var taken = new HashSet<string>();
            foreach (var item in all)
                if (known.TryGetValue(item, out var value) && get(item) == value) taken.Add(value);

            var settled = new Dictionary<PersistentId, string>();
            foreach (var item in all)
            {
                var value = get(item);
                known.TryGetValue(item, out var before);
                if (value.Length == 0 || (value != before && taken.Contains(value)))
                {
                    value = before != null && !taken.Contains(before) ? before : create();
                    Set(item, field, value);
                }
                taken.Add(value);
                settled[item] = value;
            }

            known.Clear();
            foreach (var pair in settled) known.Add(pair.Key, pair.Value);
        }

        static void Set(PersistentId item, string field, string value)
        {
            using var serialized = new SerializedObject(item); // also records the prefab override
            serialized.FindProperty(field).stringValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var scene = item.gameObject.scene;
            if (!EditorSceneManager.IsPreviewScene(scene) || PrefabStageUtility.GetPrefabStage(item.gameObject) != null)
                EditorSceneManager.MarkSceneDirty(scene);
        }

        internal static IEnumerable<PersistentId> In(Scene scene) =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PersistentId>(true));

        internal static string NewId() => Guid.NewGuid().ToString("N");

        // The 'k' keeps it from looking like a spawn counter.
        static string NewKey()
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";
            return "k" + string.Concat(Enumerable.Range(0, 8).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]));
        }
    }
}
