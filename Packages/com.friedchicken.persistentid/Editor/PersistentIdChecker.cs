using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace FriedChicken.PersistentIds.Editor
{
    /// <summary>Looks for missing and repeated IDs in the scenes of the build, open or not, and in prefabs. Changes nothing.</summary>
    sealed class PersistentIdChecker : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        // shortcut: checks the scenes in the Build Profile, not a custom list given to BuildPipeline.BuildPlayer.
        public void OnPreprocessBuild(BuildReport report) => ThrowIfAny(Check(BuildScenes()));

        internal static void ThrowIfAny(List<(string message, string path)> problems)
        {
            if (problems.Count == 0) return;
            Log(problems);
            throw new BuildFailedException($"[PersistentIds] {problems.Count} problem(s) with persistent IDs; see the errors above.");
        }

        [MenuItem("Fried Chicken/Check Persistent IDs")]
        static void CheckFromMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return; // the check reads the saved files
            var scenes = BuildScenes();
            var problems = Check(scenes);
            Log(problems);
            if (problems.Count == 0) Debug.Log($"[PersistentIds] No problems in the prefabs and in the {scenes.Count} scene(s) of the Build Profile.");
        }

        [MenuItem("Fried Chicken/Check Persistent IDs", true)]
        static bool CanCheckFromMenu() => !Application.isPlaying;

        static void Log(List<(string message, string path)> problems)
        {
            foreach (var (message, path) in problems)
                Debug.LogError($"[PersistentIds] {message}", AssetDatabase.LoadMainAssetAtPath(path));
        }

        static List<string> BuildScenes() =>
            EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToList();

        internal static List<(string message, string path)> Check(IEnumerable<string> scenePaths)
        {
            var problems = new List<(string, string)>();
            var owners = new Dictionary<string, string>();
            foreach (var path in scenePaths)
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    foreach (var item in PersistentIdGenerator.In(scene))
                    {
                        var where = $"'{PathOf(item.transform)}' in {path}";
                        if (item.id.Length == 0) problems.Add(($"{where} has no ID. Open the scene and save it.", path));
                        else if (!owners.TryAdd(item.id, where))
                            problems.Add(($"{where} has the same ID as {owners[item.id]}. Generate a new ID for one of them.", path));
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }

            foreach (var path in AssetDatabase.FindAssets("t:Prefab").Select(AssetDatabase.GUIDToAssetPath))
                if (PersistentIdGenerator.UsesPersistentId(path))
                    foreach (var problem in PersistentIdGenerator.ProblemsIn(AssetDatabase.LoadAssetAtPath<GameObject>(path)))
                        problems.Add(($"In {path}, {problem}. Reimport the prefab.", path));
            return problems;
        }

        static string PathOf(Transform item) => item.parent == null ? item.name : $"{PathOf(item.parent)}/{item.name}";
    }
}
