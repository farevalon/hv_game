#nullable enable

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Godot;
using HvGame.Rules;
using HvGame.Ui;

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
        public static async Task Add(Node node, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            Watchdog.Seen(member, file, line);
            Tree.Root.AddChild(node);
            await PhysicsFrames(2);
        }

        /// <summary>
        /// The main scene (seed 42) in the tree, with its options in <paramref name="settings"/> (new ones in memory by
        /// default): the tests never touch the player's user://settings.cfg.
        /// </summary>
        public static async Task<Main> LoadMain(UserSettings? settings = null, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            Watchdog.Seen(member, file, line);
            var main = GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate<Main>();
            main.Settings = settings ?? new UserSettings(new MemorySettingsStore());
            await Add(main, member, file, line);
            return main;
        }

        /// <summary>Presses and releases <paramref name="action"/> as the InputMap would report a key.</summary>
        public static async Task Press(string action)
        {
            Tree.Root.PushInput(new InputEventAction { Action = action, Pressed = true });
            Tree.Root.PushInput(new InputEventAction { Action = action, Pressed = false });
            await PhysicsFrames(2);
        }

        /// <summary>Waits until a pull counts again after a dialog has opened or closed in the headset (T-546).</summary>
        public static Task QuietTime() => PhysicsFrames((int)System.Math.Ceiling(HvGame.Xr.XrControls.QuietSeconds * Engine.PhysicsTicksPerSecond) + 1);

        /// <summary>Waits <paramref name="n"/> physics frames (space queries are safe right after the signal).</summary>
        public static async Task PhysicsFrames(int n, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            Watchdog.Seen(member, file, line);
            for (var i = 0; i < n; i++)
            {
                await Tree.ToSignal(Tree, SceneTree.SignalName.PhysicsFrame);
            }
        }

        /// <summary>Waits <paramref name="n"/> drawn frames: the containers lay out, the labels wrap.</summary>
        public static async Task Drawn(int n, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            Watchdog.Seen(member, file, line);
            for (var i = 0; i < n; i++)
            {
                await Tree.ToSignal(Tree, SceneTree.SignalName.ProcessFrame);
            }
        }

        /// <summary>Waits until the frame is drawn. Only with a renderer: a headless Godot never says so.</summary>
        public static async Task PostDraw([CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            Watchdog.Seen(member, file, line);
            if (DisplayServer.GetName() == "headless")
            {
                throw new System.InvalidOperationException("nothing is drawn without a renderer: this wait would have no end");
            }
            await Tree.ToSignal(RenderingServer.Singleton, RenderingServerInstance.SignalName.FramePostDraw);
        }

        /// <summary>
        /// Waits <paramref name="n"/> drawn and at least as many physics frames: what a panel shows follows the drawn ones, and on a
        /// slow machine many physics frames run between two of them.
        /// </summary>
        public static async Task Frames(int n, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            for (var i = 0; i < n; i++)
            {
                await Drawn(1, member, file, line);
                await PhysicsFrames(1, member, file, line);
            }
        }

        /// <summary>Waits until <paramref name="done"/>, at most <paramref name="limit"/> drawn frames; false: it did not come.</summary>
        public static async Task<bool> Until(System.Func<bool> done, int limit = 300, [CallerMemberName] string member = "", [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        {
            for (var i = 0; i < limit && !done(); i++)
            {
                await Frames(1, member, file, line);
            }
            return done();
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
