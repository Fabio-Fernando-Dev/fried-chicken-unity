using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace FriedChicken.Managers.Editor
{
    /// <summary>Finds mistakes in manager classes that would only show up, or pass unnoticed, in Play mode.</summary>
    static class ManagerValidator
    {
        const string FriedChickenPrefix = "com.friedchicken.";

        internal static List<string> Validate(IReadOnlyList<Type> types) => Validate(types,
            type => UnityEditor.PackageManager.PackageInfo.FindForAssembly(type.Assembly)?.name,
            type => ManagerListGenerator.FindDefaultPrefabs(type).Count);

        internal static List<string> Validate(IReadOnlyList<Type> types, Func<Type, string> packageOf, Func<Type, int> defaultPrefabs)
        {
            var problems = new List<string>();

            foreach (var group in types.GroupBy(ManagerEntry.IdOf).Where(g => g.Count() > 1))
                problems.Add($"ID '{group.Key}' is used by {string.Join(" and ", group.Select(t => t.Name))}.");

            foreach (var type in types)
            {
                var package = packageOf(type);
                if (package != null && package.StartsWith(FriedChickenPrefix))
                {
                    if (type.GetCustomAttribute<ManagerAttribute>(false) == null)
                        problems.Add($"{type.Name} needs a [Manager] attribute, as every manager in a Fried Chicken package.");
                    else if (!ManagerEntry.IdOf(type).StartsWith(package + "/"))
                        problems.Add($"The ID of {type.Name} must start with '{package}/'.");
                }

                foreach (var (method, replacement) in new[] { ("Awake", "OnInitialize"), ("OnDestroy", "OnShutdown") })
                    if (Declares(type, method))
                        problems.Add($"{type.Name} declares {method}, which hides the one in Manager<T>. Use {replacement}.");

                if (defaultPrefabs(type) > 1)
                    problems.Add($"{type.Name} has more than one default prefab in its package.");
            }

            var reasons = new Dictionary<string, string>();
            ManagerInitializer.Order(types.Select(ManagerEntry.For).ToList(), reasons);
            foreach (var type in types)
                if (reasons.TryGetValue(ManagerEntry.IdOf(type), out var why))
                    problems.Add($"{type.Name} can't be created: it {why}.");

            return problems;
        }

        static bool Declares(Type type, string method)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            for (; type != null && type != typeof(ManagerBase); type = type.BaseType)
                if (type.GetMethod(method, flags, null, Type.EmptyTypes, null) != null) return true;
            return false;
        }
    }
}
