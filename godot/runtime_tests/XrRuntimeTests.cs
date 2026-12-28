#nullable enable

using System.Threading.Tasks;
using GdUnit4;
using Godot;
using HvGame.Player;
using HvGame.Run;
using HvGame.Ui;
using HvGame.World;
using HvGame.Xr;
using static GdUnit4.Assertions;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// T-304, T-305 in the Godot runtime without a headset: the tests move the head and the hands themselves. Whether OpenXR
    /// starts and the controllers' names are right shows only the headset.
    /// </summary>
    [TestSuite]
    [RequireGodotRuntime]
    public class XrRuntimeTests
    {
        private static async Task<(WorldRoot World, XrRig Rig)> Load()
        {
            var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, "v2.0"), headset: true))!;
            var rig = world.Headset!;
            rig.Input = () => default;
            rig.Camera.Position = new Vector3(0.3f, 1.65f, -0.2f);
            await RuntimeWorld.Add(world);
            return (world, rig);
        }

        private static double Off(XrRig rig, GameActions actions) =>
            new Vector2(rig.Camera.GlobalPosition.X - (float)actions.X, rig.Camera.GlobalPosition.Z - (float)actions.Z).Length();

        [TestCase]
        public async Task TheDesktopStaysWithoutAHeadset()
        {
            var main = AutoFree(await RuntimeWorld.LoadMain())!;
            AssertThat(main.World!.Headset == null).IsTrue();
            AssertThat(main.World.Rig == main.World.Player).IsTrue();
            AssertThat(main.GetViewport().UseXR).IsFalse();
            AssertThat(main.Ui.GetParent() is CanvasLayer).IsTrue();
        }

        [TestCase]
        public async Task TheFeetFollowTheHeadAndTheHeightStaysOut()
        {
            var (world, rig) = await Load();
            var actions = world.Actions;
            AssertThat(Off(rig, actions)).IsLess(0.01);
            var (x, z) = (actions.X, actions.Z);
            rig.Camera.Position += new Vector3(0, -0.5f, 0.05f); // sits down and moves a little
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(Off(rig, actions)).IsLess(0.01);
            AssertThat(System.Math.Abs(actions.X - x) + System.Math.Abs(actions.Z - z)).IsGreater(0.03);
            AssertThat(actions.Elevation).IsEqual(0.0);
        }

        [TestCase]
        public async Task ASnapTurnTurnsAboutTheHead()
        {
            var (world, rig) = await Load();
            var (at, yaw) = (rig.Camera.GlobalPosition, world.Actions.Yaw);
            rig.Input = () => new XrInput { RightStick = (1, 0) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat((double)rig.Camera.GlobalPosition.DistanceTo(at)).IsLess(0.01);
            AssertThat(System.Math.IEEERemainder(yaw - world.Actions.Yaw, 2 * System.Math.PI)).IsEqualApprox(System.Math.PI / 6, 1e-3);
        }

        [TestCase]
        public async Task TheLeftStickTeleportsToTheEndOfTheArc()
        {
            var (world, rig) = await Load();
            rig.Thrower.GlobalTransform = new Transform3D(Basis.Identity, new Vector3((float)world.Actions.X, 1.1f, (float)world.Actions.Z));
            rig.Input = () => new XrInput { LeftStick = (0, 1) };
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(rig.Spot != null).IsTrue();
            var spot = rig.Spot!.Value;
            AssertThat(world.Actions.Z - spot.Z).IsGreater(3.0); // ahead, along -z
            rig.Input = () => default;
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(System.Math.Abs(world.Actions.X - spot.X) + System.Math.Abs(world.Actions.Z - spot.Z)).IsLess(0.01);
            AssertThat(Off(rig, world.Actions)).IsLess(0.01);
        }

        [TestCase]
        public async Task TheHandsRayStartsTheGameOnTheBoard()
        {
            var (world, rig) = await Load();
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui, new XrSettings(new MemorySettingsStore(), XrHeadset.Of("Quest 2"))))!;
            await RuntimeWorld.Add(screen);
            ui.Attach(world.Run.Game, 42, "v2.0", new UserSettings(new XrSettings(new MemorySettingsStore(), XrHeadset.Of("Quest 2"))));
            world.Connect(ui);
            rig.Screen = screen;
            await RuntimeWorld.PhysicsFrames(5);
            AssertThat(ui.Flow!.Dialog).IsEqual(Dialog.Start);
            AssertThat(screen.Dialogs.Visible).IsTrue();
            AssertThat(screen.Hand.Visible || screen.View.Visible).IsFalse();
            Button? start = null;
            foreach (var button in RuntimeWorld.All<Button>(ui.PanelOf(Dialog.Start)))
            {
                start ??= button.Text.Contains("Start") && button.IsVisibleInTree() ? button : null;
            }
            AssertThat(start != null).IsTrue();
            var at = screen.Dialogs.At(start!.GetGlobalRect().GetCenter());
            rig.Pointer.GlobalTransform = new Transform3D(Basis.Identity, rig.Camera.GlobalPosition).LookingAt(at, Vector3.Up);
            await RuntimeWorld.PhysicsFrames(3);
            rig.Input = () => new XrInput { Trigger = 1 };
            await RuntimeWorld.PhysicsFrames(3);
            rig.Input = () => default;
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(ui.Flow.Dialog).IsEqual(Dialog.None);
            AssertThat(world.Actions.Running).IsTrue();
            await RuntimeWorld.PhysicsFrames(3);
            AssertThat(screen.Dialogs.Visible).IsFalse();
            AssertThat(screen.View.Visible).IsTrue(); // the opening message
            var to = screen.View.GlobalPosition - rig.Camera.GlobalPosition;
            AssertThat((double)to.Normalized().Dot(-rig.Camera.GlobalBasis.Z)).IsGreater(0.7);
        }

        [TestCase]
        public async Task ThePanelsStandOnTheirBoardsAndNameTheButtons()
        {
            var (world, ui, screen) = await Panels();
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            var hand = new Transform3D(Basis.Identity, new Vector3(-0.2f, 1.1f, -0.4f));
            foreach (var dialog in new[] { Dialog.Start, Dialog.Inventory, Dialog.Pause })
            {
                Open(ui, dialog);
                await RuntimeWorld.PhysicsFrames(3);
                screen.Place(0.01, head, hand, null, true);
                AssertThat(ui.PanelOf(dialog).IsVisibleInTree()).IsTrue();
                var card = ui.PanelOf(dialog).GetGlobalRect();
                AssertThat(new Rect2(0, 0, XrBoards.Dialog.UnitsX, XrBoards.Dialog.UnitsY).Encloses(card)).IsTrue();
                NoKeys(screen);
            }
            ui.Command(UiKey.Pause);
            await RuntimeWorld.PhysicsFrames(3);
            screen.Place(0.01, head, hand, null, false);
            AssertThat(screen.Hand.Visible).IsTrue();
            AssertThat(ui.Tasks.IsVisibleInTree()).IsTrue();
            AssertThat(ui.Tasks.GetGlobalRect().Intersects(ui.LayerOf(UiLayer.Hud).GetGlobalRect())).IsFalse();
            NoKeys(screen);
        }

        [TestCase]
        public async Task TheRightHandTakesAToolFromTheLeftHandsBoard()
        {
            var (world, ui, screen) = await Panels();
            var game = world.Run.Game;
            ui.Flow!.Start();
            foreach (var id in new[] { "hv_detector", "earthing_set", "lv_tester" })
            {
                game.ToggleItem(id);
            }
            var head = new Transform3D(Basis.Identity, new Vector3(0, 1.6f, 0));
            var hand = new Transform3D(Basis.Identity, new Vector3(-0.2f, 1.1f, -0.4f));
            screen.Place(0.01, head, hand, null, false);
            await RuntimeWorld.PhysicsFrames(4);
            AssertThat(game.ToolSlots.Count).IsEqual(3);
            AssertThat(screen.Belt.GetGlobalRect().Intersects(ui.LayerOf(UiLayer.Hud).GetGlobalRect())).IsFalse();
            for (var slot = 1; slot <= 3; slot++)
            {
                var picture = RuntimeWorld.All<PictogramView>(screen.Belt)[slot - 1];
                var ray = new Transform3D(Basis.Identity, new Vector3(0.2f, 1.2f, 0)).LookingAt(
                    screen.Hand.At(picture.GetGlobalRect().GetCenter()), Vector3.Up);
                AssertThat(screen.OnHand(ray)?.Slot ?? 0).IsEqual(slot);
            }
            AssertThat(screen.OnHand(head.LookingAt(new Vector3(5, 1.6f, -5), Vector3.Up)) == null).IsTrue();
        }

        [TestCase]
        public async Task TheStartScreenHasTheHeadsetsOptionsAndDigits()
        {
            var (_, ui, _) = await Panels();
            var start = ui.PanelOf(Dialog.Start);
            var boxes = RuntimeWorld.All<CheckBox>(start);
            AssertThat(boxes.Exists(b => b.Text == StartModel.FullScreenLabel || b.Text == StartModel.RemoteMouseLabel
                || b.Text == StartModel.FirstPersonLabel || b.Text == StartModel.ThirdPersonLabel)).IsFalse();
            AssertThat(RuntimeWorld.All<OptionButton>(start).Count).IsEqual(0);
            boxes.Find(b => b.Text.Contains("45°"))!.ButtonPressed = true;
            boxes.Find(b => b.Text == HeadsetText.DarkEdges)!.ButtonPressed = false;
            AssertThat(ui.Comfort!.SnapDegrees).IsEqual(45);
            AssertThat(ui.Comfort.Vignette).IsFalse();
            long? asked = null;
            ui.RunRequested += seed => asked = seed;
            void Press(string text) => RuntimeWorld.All<Button>(start).Find(b => b.Text == text)!.EmitSignal(BaseButton.SignalName.Pressed);
            foreach (var key in new[] { "3", "5", "7", HeadsetText.Delete, "Use this seed" })
            {
                Press(key);
            }
            AssertThat(asked ?? -1).IsEqual(35L);
        }

        [TestCase]
        public async Task AFailedLoadIsShownInFrontOfThePlayer()
        {
            var failure = AutoFree(XrFailure.Of("Could not load the case pool: test"))!;
            await RuntimeWorld.Add(failure);
            await RuntimeWorld.PhysicsFrames(3);
            var board = RuntimeWorld.All<XrBoard>(failure)[0];
            AssertThat(board.Visible).IsTrue();
            AssertThat((double)board.GlobalPosition.Z).IsLess(-1.0);
            AssertThat(RuntimeWorld.All<Label>(failure).Exists(l => l.Text == failure.Text && l.IsVisibleInTree())).IsTrue();
        }

        [TestCase]
        public async Task TheHandsWearTheGlovesAndHoldTheTool()
        {
            var (world, rig) = await Load();
            var game = world.Run.Game;
            AssertThat(rig.Hands.Tool == null).IsTrue();
            AssertThat(rig.Hands.Right.Look!.Gloves == WorkerGloves.Bare).IsTrue();
            game.ToggleItem("hv_detector");
            game.ToggleItem("gloves_class0");
            await RuntimeWorld.PhysicsFrames(3);
            var (left, right, tool) = rig.Hands;
            AssertThat(tool == ToolNodes.Tool("hv_detector").Mesh).IsTrue();
            AssertThat(left.Look!.Gloves == WorkerGloves.Insulating && right.Look!.Gloves == WorkerGloves.Insulating).IsTrue();
            AssertThat(left.Shape != null && right.Shape != null).IsTrue();
        }

        [AfterTest]
        public void TheOtherTestsAreOnTheDesktop() => Wording.InHeadset = false;

        private static async Task<(WorldRoot World, UiRoot Ui, XrScreen Screen)> Panels()
        {
            var world = AutoFree(WorldRoot.Build(RunPlan.ForSeed(RuntimeWorld.Pool(), 42, "v2.0"), headset: true))!;
            world.Headset!.Input = () => default;
            await RuntimeWorld.Add(world);
            var ui = new UiRoot();
            var screen = AutoFree(XrScreen.For(ui, new XrSettings(new MemorySettingsStore(), XrHeadset.Of("Quest 2"))))!; // the rig does not know it: the test places the boards
            await RuntimeWorld.Add(screen);
            ui.Attach(world.Run.Game, 42, "v2.0", new UserSettings(new XrSettings(new MemorySettingsStore(), XrHeadset.Of("Quest 2"))));
            world.Connect(ui);
            await RuntimeWorld.PhysicsFrames(3);
            return (world, ui, screen);
        }

        private static void Open(UiRoot ui, Dialog dialog)
        {
            if (dialog == Dialog.Inventory)
            {
                ui.Flow!.Start();
                ui.Command(UiKey.Inventory);
            }
            else if (dialog == Dialog.Pause)
            {
                ui.Command(UiKey.Pause); // closes the inventory
                ui.Command(UiKey.Pause);
            }
        }

        /// <summary>No label or button that can be seen names a key, the mouse or the window.</summary>
        private static void NoKeys(Node root)
        {
            var desktop = new System.Text.RegularExpressions.Regex(@"\bEsc\b|\bF11\b|[Mm]ouse|[Ww]heel|[Cc]lick|\([EIT]\)|\b1-9\b|[Ff]ull screen|^[EIQTVCM]$");
            foreach (var control in RuntimeWorld.All<Control>(root))
            {
                var text = control is Label label ? label.Text : control is Button button ? button.Text : "";
                if (control.IsVisibleInTree() && desktop.IsMatch(text))
                {
                    AssertThat(text).IsEqual("no desktop key");
                }
            }
        }
    }
}
