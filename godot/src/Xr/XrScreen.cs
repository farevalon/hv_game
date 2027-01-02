#nullable enable

using System;
using Godot;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>
    /// The game's panels in a headset (T-306): <see cref="UiRoot"/> and its <see cref="UiFlow"/> stay the one UI with the one
    /// pause state, but its parts stand on four boards. Dialogs are in front of the player with the right hand's ray as their
    /// mouse; the message line and the prompt float below the line of sight, glide after it and make room for the boards at the hands and
    /// for the step's target (<see cref="FreePlace"/>); the task panel, the status and
    /// the carried tools are above the left hand; the thermographic camera's picture is above the right hand. The flash and the
    /// death fade fill the whole view (<see cref="XrShade"/>). It stays from run to run, under <c>Main</c>.
    /// </summary>
    public partial class XrScreen : Node3D
    {
        private readonly LazyFollow _follow = new();
        private UiRoot _ui = null!;
        private Control _hud = null!;
        private Control[] _onHand = null!; // what the left hand's board shows, the most important first
        private bool _open, _placed;
        private int? _slot;
        private int _news;
        private Message? _message;

        /// <summary>The board with the dialogs.</summary>
        public XrBoard Dialogs { get; private set; } = null!;

        /// <summary>The board with the message line and the prompt.</summary>
        public XrBoard View { get; private set; } = null!;

        /// <summary>The board above the left hand.</summary>
        public XrBoard Hand { get; private set; } = null!;

        /// <summary>The thermographic camera's screen.</summary>
        public XrBoard Finder { get; private set; } = null!;

        /// <summary>The tools on the left hand's board.</summary>
        public ToolBelt Belt { get; } = new();

        /// <summary>Which board is drawn in which frame.</summary>
        public XrTurns Turns { get; } = new();

        /// <summary>The left hand throws the teleport's arc: its board makes way (<see cref="XrAside"/>).</summary>
        public bool Throwing { get; set; }

        /// <summary>What the hand is to aim at now, in the room: the message and the prompt stay beside it. Null: nothing.</summary>
        public Vector3? Target { get; set; }

        /// <summary>What of them is shown, and where (T-572).</summary>
        public SteadyBoards Steady { get; } = new();

        /// <summary>The message and the prompt are where they belong.</summary>
        public bool Settled => _follow.Resting && !Steady.Place.Changed;

        /// <summary>The status with the zone and the distance to live parts, on <see cref="Hand"/>.</summary>
        public Control Status => _hud;

        /// <summary>The message's box and the prompt's on <see cref="View"/>.</summary>
        public (Control Message, Control Prompt) Boxes => (_ui.Message.Box, _ui.AimHelp.Box);

        /// <summary>The flash and the fade, for the whole view.</summary>
        public FlashOverlay Flash => _ui.Flash;

        /// <summary>The boards of <paramref name="ui"/>, which moves here from the flat window; <paramref name="comfort"/>: its options.</summary>
        public static XrScreen For(UiRoot ui, XrSettings comfort)
        {
            ui.UseHeadset(comfort);
            var screen = new XrScreen { Name = "XrScreen", _ui = ui, _hud = ui.LayerOf(UiLayer.Hud) };
            XrBoard Board(string name, BoardPlan plan, int layer)
            {
                var board = XrBoard.Of(name, plan, layer, ui.Theme);
                screen.AddChild(board);
                return board;
            }
            screen.Dialogs = Board("Dialogs", XrBoards.Dialog, XrBoards.DialogLayer);
            screen.View = Board("Messages", XrBoards.View, XrBoards.MessageLayer);
            screen.Hand = Board("Hand", XrBoards.Hand, XrBoards.HandLayer);
            screen.Finder = Board("Finder", XrBoards.Finder, XrBoards.FinderLayer);
            screen.Dialogs.Take(ui);
            screen.View.Take(ui.Message).Alone();
            screen.View.Take(ui.AimHelp).Alone();
            screen.Hand.Take<Control>(ui.Tasks);
            screen.Hand.Take(screen._hud);
            screen.Hand.Take(screen.Belt);
            screen._onHand = new Control[] { screen._hud, ui.Tasks, screen.Belt };
            screen.Finder.Take(ui.Finder).Alone = true;
            foreach (var flat in new[] { UiLayer.Backdrop, UiLayer.ElectrocutionOverlay }) // they darken a window, not a board
            {
                ui.LayerOf(flat).Modulate = Colors.Transparent;
            }
            return screen;
        }

        /// <summary>
        /// The view has jumped (teleport, turning step, ladder, respawn): the message and the prompt stand before the new view at once, in the dark of the shade (T-567). If they
        /// glided after it, a bright board would pass the same places of the view once more, and with the shade that were more flashes than <see cref="XrComfort"/> counts.
        /// Their place beside the hands stays, and the left hand's board knows nothing of a jump: with quick jumps they would else go to and fro with every one (T-572).
        /// </summary>
        public void Jumped() => _follow.Reset();

        /// <summary>The boards stand before the eyes anew (the player was put somewhere else).</summary>
        public void Replace()
        {
            _placed = false;
            _follow.Reset();
        }

        /// <summary>
        /// Puts every board where it belongs for this frame; a hand that is not tracked is null. <paramref name="open"/>: a
        /// dialog is open; <paramref name="waits"/>, <paramref name="black"/>, <paramref name="fades"/>: as <see cref="SteadyBoards.Begin"/>.
        /// </summary>
        public void Place(double dt, Transform3D head, Transform3D? left, Transform3D? right, bool open, bool waits = false, bool black = false, bool fades = false)
        {
            var eyes = head.Origin;
            var ahead = -head.Basis.Z.Normalized();
            var yaw = HeadPose.Yaw(ahead.X, ahead.Y, ahead.Z, head.Basis.Y.X, head.Basis.Y.Z);
            _ui.ShowHands(left != null && right != null);
            Dialogs.Show(open, due: true);
            if (open)
            {
                Dialogs.Stand(head, XrBoards.Dialog.DistanceM, !_open || !_placed);
                _placed = true;
            }
            _open = open;

            _follow.Tick(dt, yaw, Mathf.Asin(Mathf.Clamp(ahead.Y, -1, 1)), (eyes.X, eyes.Y, eyes.Z));
            var at = new Vector3((float)_follow.At.X, (float)_follow.At.Y, (float)_follow.At.Z);
            var way = new Basis(Vector3.Up, (float)_follow.Yaw) * new Basis(Vector3.Right, (float)_follow.Pitch) * Vector3.Forward;
            View.Face(at + way * (float)XrBoards.View.DistanceM, at);
            var game = _ui.Flow?.Game;
            var (message, news) = (_ui.Flow?.MessageShown, _ui.HudNews);
            Steady.Begin(dt, waits, black, fades);
            Boxed(dt);
            var onFinder = right != null && _ui.Finder.Visible;
            // A board that comes into view is news too: its picture is as old as its last turn.
            var (onHand, onView) = (left != null && (_ui.Tasks.Visible || _hud.Visible), !open && (_ui.Message.Visible || Prompts));
            var (handShown, finderShown) = (Steady.Show(Steady.Hand, onHand), Steady.Show(Steady.Finder, onFinder));
            Steady.Throw(Throwing);
            Turns.Tick(news != _news || onHand && !Hand.Visible || Steady.Aside.Changed,
                message != _message || onView && (!View.Visible || Steady.Message.Changed || Steady.Prompt.Changed), false, game?.Held == ViewfinderModel.Tool);
            (_message, _news) = (message, news);
            View.Show(onView, Turns.Message);

            Belt.Visible = game is { Finished: false } && _hud.Visible;
            if (game != null && Belt.Visible)
            {
                Belt.Show(game, _slot);
            }
            _ui.Tasks.Modulate = Belt.Modulate = Steady.Aside.Aside ? Colors.Transparent : Colors.White;
            var outward = left is { } hand ? Steady.Aside.LeftOf(Pure(hand.Origin), Pure(eyes), Pure(head.Basis.X.Normalized()), Pure(ahead), Rect(_hud)) : 0;
            // While a board has to stay although it is empty, it keeps its last picture.
            Over(Hand, XrBoards.Hand, left, handShown, eyes, outward, Turns.Hand && onHand);
            Over(Finder, XrBoards.Finder, right, finderShown, eyes, -XrPlaces.RightOutM, (Turns.Finder || !Finder.Visible) && onFinder);
            MakeRoom(head, ahead);
        }

        /// <summary>What the open dialog shows (<see cref="UiFlow.Page"/>).</summary>
        public int Page => _ui.Flow?.Page ?? 0;

        private bool Prompts => _ui.AimHelp.Visible && _ui.AimHelp.Box.Visible;

        /// <summary>The message and the prompt never flicker, and their boxes do not grow and shrink to and fro (T-572). What they say is always the newest.</summary>
        private void Boxed(double dt)
        {
            static Vector2 Least(double dt, SteadySize size, SteadyShow box, Vector2 needs)
            {
                size.Tick(dt, needs.X, needs.Y, box);
                return new((float)size.Width, (float)size.Height);
            }
            var (message, prompt) = (_ui.Message, _ui.AimHelp);
            message.Steady(Steady.Show(Steady.Message, message.Wanted), Least(dt, Steady.MessageSize, Steady.Message, UiTheme.Needs(message.Box)));
            prompt.Steady(Steady.Show(Steady.Prompt, prompt.Current is { Shown: true, Active: true }), Least(dt, Steady.PromptSize, Steady.Prompt, UiTheme.Needs(prompt.Box)));
        }

        /// <summary>
        /// Moves the message and the prompt in the plane of their board to where no board at the hands is in front of them, and beside
        /// the target.
        /// </summary>
        private void MakeRoom(Transform3D head, Vector3 ahead)
        {
            Span<Area> boxes = stackalloc Area[2], blocked = stackalloc Area[5];
            var (shown, near) = (0, 0);
            if (View.Visible && _ui.Message.Visible)
            {
                boxes[shown++] = Rect(_ui.Message.Box);
            }
            if (View.Visible && Prompts)
            {
                boxes[shown++] = Rect(_ui.AimHelp.Box);
            }
            var view = View.Pane;
            var half = head.Basis.X.Normalized() * Pane.HalfEyesM;
            var (leftEye, rightEye) = (Pure(head.Origin - half), Pure(head.Origin + half));
            if (Hand.Visible)
            {
                foreach (var part in _onHand)
                {
                    if (Shown(part))
                    {
                        blocked[near++] = view.Hidden(leftEye, rightEye, Hand.Pane, Rect(part));
                    }
                }
            }
            if (Finder.Visible)
            {
                blocked[near++] = view.Hidden(leftEye, rightEye, Finder.Pane, new Area(0, 0, XrBoards.Finder.UnitsX, XrBoards.Finder.UnitsY));
            }
            if (Target is { } target)
            {
                var (x, y) = view.Behind(Pure(head.Origin), Pure(target));
                blocked[near++] = new Area(x, y, x, y).Grown(XrPlaces.AimFree);
            }
            Steady.Move(boxes[..shown], blocked[..near],
                new Sight(view, Pure(head.Origin), Pure(head.Basis.X.Normalized()), Pure(head.Basis.Y.Normalized()), Pure(ahead)));
            var (right, down) = Steady.Place.Goal;
            View.GlobalPosition += (View.GlobalBasis.X * (float)right - View.GlobalBasis.Y * (float)down) * (float)XrBoards.View.UnitM;
        }

        private static bool Shown(Control part) => part.Visible && part.Modulate.A > 0.5f;

        private static Area Rect(Control part)
        {
            var rect = part.GetGlobalRect();
            return new(rect.Position.X, rect.Position.Y, rect.End.X, rect.End.Y);
        }

        private static System.Numerics.Vector3 Pure(Vector3 v) => new(v.X, v.Y, v.Z);

        /// <summary>
        /// Above the hand, always with its front to the eyes, <paramref name="outward"/> metres to the left of it (<see cref="XrPlaces.OverHand"/>);
        /// <paramref name="due"/>: drawn in this frame. Of a hand that the headset has just lost it stays where it was.
        /// </summary>
        private static void Over(XrBoard board, BoardPlan plan, Transform3D? hand, bool shown, Vector3 eyes, double outward, bool due)
        {
            board.Show(shown, due);
            if (hand is { } h)
            {
                var at = XrPlaces.OverHand(plan, Pure(h.Origin), Pure(eyes), outward);
                board.Face(new Vector3(at.X, at.Y, at.Z), eyes);
            }
        }

        /// <summary>The right hand's ray as the mouse of the open dialog; the distance to its board, or null.</summary>
        public float? Point(Transform3D ray, bool press, int scroll) => Dialogs.Point(ray, press, scroll);

        /// <summary>
        /// The right hand points at the left hand's board: how far away it is, and the tool slot there, if any. Null beside the
        /// panels: the clear parts of the board are not in the way.
        /// </summary>
        public (float Distance, int? Slot)? OnHand(Transform3D ray)
        {
            var on = PartAt(ray);
            _slot = on is { } it && it.Part == Belt ? Belt.SlotAt(it.Unit) : null;
            return on is { } hit ? (hit.Distance, _slot) : null;
        }

        /// <summary>The panel of the left hand's board that <paramref name="ray"/> meets, where, and how far away, or null.</summary>
        public (Control Part, Vector2 Unit, float Distance)? PartAt(Transform3D ray)
        {
            if (Hand.On(ray) is not { } hit)
            {
                return null;
            }
            foreach (var part in _onHand)
            {
                if (Shown(part) && part.GetGlobalRect().HasPoint(hit.Unit))
                {
                    return (part, hit.Unit, hit.Distance);
                }
            }
            return null;
        }
    }
}
