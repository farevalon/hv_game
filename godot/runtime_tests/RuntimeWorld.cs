#nullable enable

using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using HvGame.Rules;

namespace HvGame.RuntimeTests
{
    /// <summary>Helpers of the Godot-runtime tests (T-294): the exported pool, the scene tree, physics frames.</summary>
    internal static class RuntimeWorld
    {
        /// <summary>The pool the game loads (res://data/cases.json, written by <c>hv-game export --godot</c>).</summary>
        public static Pool Pool() => PoolLoader.Load(FileAccess.GetFileAsString(Main.CasesPath));

        /// <summary>The running scene tree.</summary>
        public static SceneTree Tree => (SceneTree)Engine.GetMainLoop();

        /// <summary>Adds <paramref name="node"/> to the root and waits until the physics server has its bodies.</summary>
        public static async Task Add(Node node)
        {
            Tree.Root.AddChild(node);
            await PhysicsFrames(2);
        }

        /// <summary>Waits <paramref name="n"/> physics frames (space queries are safe right after the signal).</summary>
        public static async Task PhysicsFrames(int n)
        {
            for (var i = 0; i < n; i++)
            {
                await Tree.ToSignal(Tree, SceneTree.SignalName.PhysicsFrame);
            }
        }

        /// <summary>Every node of type <typeparamref name="T"/> under <paramref name="root"/>, depth first.</summary>
        public static List<T> All<T>(Node root) where T : Node
        {
            var found = new List<T>();
            foreach (var child in root.GetChildren())
            {
                if (child is T t)
                {
                    found.Add(t);
                }
                found.AddRange(All<T>(child));
            }
            return found;
        }

        /// <summary>The first hit of a ray (areas included) on <paramref name="mask"/>, or an empty dictionary.</summary>
        public static Godot.Collections.Dictionary Ray(Node3D inTree, Vector3 from, Vector3 to, uint mask)
        {
            var query = PhysicsRayQueryParameters3D.Create(from, to, mask);
            query.CollideWithAreas = true;
            return inTree.GetWorld3D().DirectSpaceState.IntersectRay(query);
        }
    }
}
