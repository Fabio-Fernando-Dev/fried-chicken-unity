using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.Compilation;
using UnityEditor.UnityLinker;
using UnityEngine;

namespace FriedChicken.Managers.Editor
{
    /// <summary>Keeps the manager list in sync with the code, after each compilation and before each build.</summary>
    sealed class ManagerListGenerator : IPreprocessBuildWithReport, IUnityLinkerProcessor
    {
        const string Folder = "Assets/FriedChicken/Resources";
        internal const string ListPath = Folder + "/" + ManagerList.ResourceName + ".asset";

        public int callbackOrder => 0;
        public void OnPreprocessBuild(BuildReport report) => Refresh();

        // The list only has class names, so without this the linker could strip managers that have no prefab.
        public string GenerateAdditionalLinkXmlFile(BuildReport report, UnityLinkerBuildPipelineData data)
        {
            var path = Path.GetFullPath("Temp/FriedChicken.Managers.link.xml");
            LinkXml(FindManagers()).Save(path);
            return path;
        }

        internal static XElement LinkXml(IEnumerable<Type> types) => new("linker",
            types.GroupBy(t => t.Assembly.GetName().Name).Select(assembly =>
                new XElement("assembly", new XAttribute("fullname", assembly.Key), assembly.Select(type =>
                    new XElement("type", new XAttribute("fullname", type.FullName.Replace('+', '/')), new XAttribute("preserve", "all"))))));

        [InitializeOnLoadMethod]
        static void OnLoad() => EditorApplication.delayCall += () => // the AssetDatabase isn't ready during load
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) Refresh();
        };

        internal static void Refresh()
        {
            var types = FindManagers();
            foreach (var problem in ManagerValidator.Validate(types)) Debug.LogError($"[Managers] {problem}");

            var list = AssetDatabase.LoadAssetAtPath<ManagerList>(ListPath);
            if (list == null)
            {
                if (File.Exists(ListPath))
                {
                    // Recreating it would lose which managers are off and their prefabs.
                    Debug.LogError($"[Managers] Could not read '{ListPath}'; the list was not updated.");
                    return;
                }
                EnsureFolder(Folder);
                list = ScriptableObject.CreateInstance<ManagerList>();
                AssetDatabase.CreateAsset(list, ListPath);
            }

            if (Sync(list, types)) Save(list);
        }

        internal static void Save(ManagerList list)
        {
            EditorUtility.SetDirty(list);
            AssetDatabase.SaveAssetIfDirty(list);
        }

        internal static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = path[..path.LastIndexOf('/')];
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path[(path.LastIndexOf('/') + 1)..]);
        }

        /// <summary>Managers that go into a build; leaves out test and editor assemblies.</summary>
        // shortcut: managers inside precompiled DLLs are not seen, include them if someone ships one.
        internal static List<Type> FindManagers()
        {
            var assemblies = CompilationPipeline.GetAssemblies(AssembliesType.PlayerWithoutTestAssemblies)
                .Select(a => a.name).ToHashSet();
            return TypeCache.GetTypesDerivedFrom<ManagerBase>()
                .Where(t => !t.IsAbstract && !t.IsGenericTypeDefinition && assemblies.Contains(t.Assembly.GetName().Name))
                .ToList();
        }

        /// <summary>Adds new managers (on), drops removed ones and keeps the user's choices. False if nothing changed.</summary>
        internal static bool Sync(ManagerList list, IEnumerable<Type> types, Func<Type, bool> inPackage = null)
        {
            inPackage ??= type => UnityEditor.PackageManager.PackageInfo.FindForAssembly(type.Assembly) != null;
            var before = JsonUtility.ToJson(list);
            var old = new Dictionary<string, ManagerEntry>();
            foreach (var entry in list.entries) old.TryAdd(entry.id, entry);

            // Packages first, so game managers can use them without declaring it; by ID to keep git diffs small.
            list.entries = types.OrderByDescending(inPackage).ThenBy(ManagerEntry.IdOf, StringComparer.Ordinal).Select(type =>
            {
                var entry = ManagerEntry.For(type);
                entry.defaultPrefab = FindDefaultPrefabs(type).FirstOrDefault();
                if (old.TryGetValue(entry.id, out var previous))
                {
                    entry.enabled = previous.enabled;
                    entry.userPrefab = previous.userPrefab;
                }
                return entry;
            }).ToList();
            return JsonUtility.ToJson(list) != before;
        }

        /// <summary>Prefabs in the manager's own package with the component on their root.</summary>
        internal static List<GameObject> FindDefaultPrefabs(Type type)
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(type.Assembly);
            if (package == null) return new List<GameObject>();
            return AssetDatabase.FindAssets("t:Prefab", new[] { package.assetPath })
                .Select(guid => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(prefab => prefab != null && prefab.TryGetComponent(type, out _))
                .ToList();
        }
    }
}
