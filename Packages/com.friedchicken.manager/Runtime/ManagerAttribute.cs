using System;

namespace FriedChicken.Managers
{
    /// <summary>
    /// Gives a manager a stable ID and the managers that must exist before it.
    /// Optional in game code: without it, the ID is the full class name and there are no dependencies.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ManagerAttribute : Attribute
    {
        /// <summary>The stable ID of the manager.</summary>
        public string Id { get; }

        /// <summary>Managers that must exist before this one. If one is not available, this one is not created.</summary>
        public Type[] DependsOn { get; set; } = Type.EmptyTypes;

        /// <summary>Sets the stable ID of the manager.</summary>
        /// <param name="id">Never change it once released: the on/off choice is stored under this ID.</param>
        public ManagerAttribute(string id) => Id = id;
    }
}
