#nullable enable

using System;

namespace HvGame.Rules
{
    /// <summary>
    /// Keeps a type's default constructor, or a property with its getter and setter, through Unity's managed code
    /// stripping (IL2CPP, WebGL). Unity's linker honours an attribute named <c>PreserveAttribute</c> defined in any
    /// assembly and namespace, so the library needs no reference to the Unity engine. It replaces a link.xml, which Unity does
    /// not read inside a package. Newtonsoft fills the pool model's private setters by reflection, which the linker
    /// cannot see.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Class | AttributeTargets.Struct |
                    AttributeTargets.Constructor | AttributeTargets.Method | AttributeTargets.Property |
                    AttributeTargets.Field | AttributeTargets.Enum | AttributeTargets.Interface |
                    AttributeTargets.Event | AttributeTargets.Delegate, Inherited = false)]
    public sealed class PreserveAttribute : Attribute
    {
    }
}
