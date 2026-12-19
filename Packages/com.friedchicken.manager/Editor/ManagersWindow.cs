using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FriedChicken.Managers.Editor
{
    /// <summary>Lists every manager: turn on or off, customize its prefab, and see the live one in Play mode.</summary>
    sealed class ManagersWindow : EditorWindow
    {
        const string PrefabFolder = "Assets/FriedChicken/Managers";
        Vector2 scroll;

        [MenuItem("Fried Chicken/Managers")]
        static void Open() => GetWindow<ManagersWindow>("Managers");

        void OnInspectorUpdate()
        {
            if (Application.isPlaying) Repaint(); // managers come and go without any window event
        }

        void OnGUI()
        {
            var list = AssetDatabase.LoadAssetAtPath<ManagerList>(ManagerListGenerator.ListPath);
            if (list == null)
            {
                EditorGUILayout.HelpBox("The manager list does not exist yet.", MessageType.Info);
                if (GUILayout.Button("Create")) ManagerListGenerator.Refresh();
                return;
            }
            if (list.entries.Count == 0)
                EditorGUILayout.HelpBox("No managers yet. Create a class that derives from Manager<T>.", MessageType.Info);
            if (Application.isPlaying)
                EditorGUILayout.HelpBox("Changes are only possible outside Play mode.", MessageType.Info);

            var reasons = new Dictionary<string, string>();
            ManagerInitializer.Order(list.entries, reasons);

            using var view = new EditorGUILayout.ScrollViewScope(scroll);
            scroll = view.scrollPosition;
            foreach (var entry in list.entries)
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                    DrawEntry(list, entry, reasons.GetValueOrDefault(entry.id));
        }

        void DrawEntry(ManagerList list, ManagerEntry entry, string reason)
        {
            var type = Type.GetType(entry.type);
            var label = new GUIContent(type?.Name ?? entry.type, entry.id);

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            {
                var enabled = EditorGUILayout.ToggleLeft(label, entry.enabled, EditorStyles.boldLabel);
                if (enabled != entry.enabled) SetEnabled(list, entry, enabled);
            }
            if (entry.enabled && reason != null) EditorGUILayout.HelpBox($"Off: it {reason}.", MessageType.Warning);
            if (type == null) return;

            using (new EditorGUI.DisabledScope(Application.isPlaying))
            using (new EditorGUILayout.HorizontalScope())
            {
                var prefab = (GameObject)EditorGUILayout.ObjectField("Your prefab", entry.userPrefab, typeof(GameObject), false);
                if (prefab != entry.userPrefab)
                {
                    if (prefab == null || prefab.TryGetComponent(type, out _)) SetPrefab(list, entry, prefab);
                    else ShowNotification(new GUIContent($"'{prefab.name}' has no {type.Name} on its root"));
                }
                if (entry.userPrefab == null && GUILayout.Button("Customize", GUILayout.Width(80)))
                {
                    SetPrefab(list, entry, CreatePrefab(type, entry.defaultPrefab, PrefabFolder));
                    Selection.activeObject = entry.userPrefab;
                }
            }
            if (entry.userPrefab == null)
                EditorGUILayout.LabelField(" ", entry.defaultPrefab != null ? "Using the package prefab" : "Using the values in code");

            var live = Application.isPlaying ? ManagerInitializer.Find(type) : null;
            if (live != null && GUILayout.Button("Select live manager")) Selection.activeObject = live;
        }

        void SetEnabled(ManagerList list, ManagerEntry entry, bool enabled)
        {
            var dependents = enabled ? new List<ManagerEntry>() : EnabledDependents(list.entries, entry.id);
            if (dependents.Count > 0)
            {
                EditorUtility.DisplayDialog("Managers",
                    $"Turn these off first, in this order:\n\n{string.Join("\n", dependents.Select(e => e.id))}", "OK");
                return;
            }
            entry.enabled = enabled;
            ManagerListGenerator.Save(list);
        }

        static void SetPrefab(ManagerList list, ManagerEntry entry, GameObject prefab)
        {
            entry.userPrefab = prefab;
            ManagerListGenerator.Save(list);
        }

        /// <summary>Managers that are on and need this one, directly or not, in the order they can be turned off.</summary>
        internal static List<ManagerEntry> EnabledDependents(IReadOnlyList<ManagerEntry> entries, string id)
        {
            var reasons = new Dictionary<string, string>();
            var order = ManagerInitializer.Order(entries, reasons); // only what really gets created
            var needed = new HashSet<string> { id };
            var result = new List<ManagerEntry>();
            foreach (var entry in order) // dependencies come first, so one pass reaches the indirect ones
                if (entry.dependsOn.Any(needed.Contains))
                {
                    needed.Add(entry.id);
                    result.Insert(0, entry);
                }
            return result;
        }

        /// <summary>A variant of the default prefab or, without one, a new prefab with just the component.</summary>
        internal static GameObject CreatePrefab(Type type, GameObject defaultPrefab, string folder)
        {
            ManagerListGenerator.EnsureFolder(folder);
            var path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{type.Name}.prefab");
            var scene = EditorSceneManager.NewPreviewScene(); // keeps the user's open scene untouched
            try
            {
                GameObject go;
                if (defaultPrefab != null) go = (GameObject)PrefabUtility.InstantiatePrefab(defaultPrefab, scene);
                else
                {
                    go = EditorUtility.CreateGameObjectWithHideFlags(type.Name, HideFlags.None, type);
                    SceneManager.MoveGameObjectToScene(go, scene);
                }
                return PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
