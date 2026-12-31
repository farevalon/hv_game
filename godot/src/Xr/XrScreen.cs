#nullable enable

using Godot;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>
    /// The game's panels in a headset (T-306): <see cref="UiRoot"/> and its <see cref="UiFlow"/> stay the one UI with the one
    /// pause state, but its parts stand on four boards. Dialogs are in front of the player with the right hand's ray as their
    /// mouse; the message line and the prompt float below the line of sight and glide after it; the task panel, the status and
    /// the carried tools are above the left hand; the thermographic camera's picture is above the right hand. The flash and the
    /// death fade fill the whole view (<see cref="XrShade"/>). It stays from run to run, under <c>Main</c>.
    /// </summary>
    public partial class XrScreen : Node3D
    {
        private readonly LazyFollow _follow = new();
        private readonly XrAside _aside = new();
        private UiRoot _ui = null!;
        private Control _hud = null!;
        private Control[] _onHand = null!; // what the left hand's board shows, the belt first
        private bool _open, _placed;
        private int? _slot;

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

        /// <summary>The left hand throws the teleport's arc: its board makes way (<see cref="XrAside"/>).</summary>
        public bool Throwing { get; set; }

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
            screen._onHand = new Control[] { screen.Belt, ui.Tasks, screen._hud };
            screen.Finder.Take(ui.Finder).Alone = true;
            foreach (var flat in new[] { UiLayer.Backdrop, UiLayer.ElectrocutionOverlay }) // they darken a window, not a board
            {
                ui.LayerOf(flat).Modulate = Colors.Transparent;
            }
            return screen;
        }

        /// <summary>The boards stand before the eyes anew (the player was put somewhere else).</summary>
        public void Replace()
        {
            _placed = false;
            _follow.Reset();
        }

        /// <summary>
        /// Puts every board where it belongs for this frame; a hand that is not tracked is null. <paramref name="open"/>: a
        /// dialog is open.
        /// </summary>
        public void Place(double dt, Transform3D head, Transform3D? left, Transform3D? right, bool open)
        {
            var eyes = head.Origin;
            var ahead = -head.Basis.Z.Normalized();
            var yaw = HeadPose.Yaw(ahead.X, ahead.Y, ahead.Z, head.Basis.Y.X, head.Basis.Y.Z);
            Dialogs.Show(open, lively: true);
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
            View.Show(!open && (_ui.Message.Visible || _ui.AimHelp.Visible && _ui.AimHelp.Box.Visible));

            var game = _ui.Flow?.Game;
            Belt.Visible = game is { Finished: false } && _hud.Visible;
            if (game != null && Belt.Visible)
            {
                Belt.Show(game, _slot);
            }
            _aside.Tick(dt, Throwing);
            _ui.Tasks.Modulate = Belt.Modulate = Colors.White with { A = (float)_aside.Rest };
            Over(Hand, XrBoards.Hand, left, _ui.Tasks.Visible || _hud.Visible, eyes, _aside.Moving, (float)(_aside.Share * XrAside.AsideM));
            Over(Finder, XrBoards.Finder, right, _ui.Finder.Visible, eyes);
        }

        /// <summary>
        /// Above the hand by half the board and a little air, always with its front to the eyes; <paramref name="aside"/>: metres to
        /// the left of there, <paramref name="lively"/>: drawn on every frame.
        /// </summary>
        private static void Over(XrBoard board, BoardPlan plan, Transform3D? hand, bool shown, Vector3 eyes, bool lively = false, float aside = 0)
        {
            board.Show(shown && hand != null, lively);
            if (hand is { } h)
            {
                var at = h.Origin + Vector3.Up * (float)(plan.HeightM / 2 + 0.07);
                var left = Vector3.Up.Cross(at - eyes);
                board.Face(aside > 0 && left.LengthSquared() > 1e-4f ? at + left.Normalized() * aside : at, eyes);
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
            _slot = null;
            if (Hand.On(ray) is not { } hit)
            {
                return null;
            }
            foreach (var part in _onHand)
            {
                if (part.Visible && part.Modulate.A > 0.5f && part.GetGlobalRect().HasPoint(hit.Unit))
                {
                    _slot = part == Belt ? Belt.SlotAt(hit.Unit) : null;
                    return (hit.Distance, _slot);
                }
            }
            return null;
        }
    }
}
