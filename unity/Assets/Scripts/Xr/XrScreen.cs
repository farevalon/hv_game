#nullable enable

using System;
using UnityEngine;
using UnityEngine.UIElements;
using RulesGame = HvGame.Rules.Game;

namespace HvGame.Game
{
    /// <summary>
    /// The game's panels in a headset (T-550): <see cref="DesktopUi"/> and its <see cref="UiFlow"/> stay the one UI with the one pause state, but its parts stand on
    /// four boards. Dialogs are in front of the player with the right hand's ray as their mouse; the message and the prompt float below the line of sight,
    /// glide after it and make room for the boards at the hands and for the step's target (<see cref="FreePlace"/>); the task, the status and the carried
    /// tools are above the left hand; the thermographic camera's picture is above the right hand. Version 3's class of the same name.
    /// </summary>
    internal sealed class XrScreen : IDisposable
    {
        /// <summary>So long after a jump they do not glide, seconds: what the hand aims at may be one frame old.</summary>
        public const double AtOnceS = 0.1;

        private readonly LazyFollow _follow = new LazyFollow();
        private readonly XrAside _aside = new XrAside();
        private readonly FreePlace _place = new FreePlace();
        private readonly XrPointer _pointer = new XrPointer();
        private readonly XrPicture _picture;
        private readonly VisualElement _root;
        private readonly DesktopUi? _ui;
        private readonly VisualElement[] _onHand = Array.Empty<VisualElement>(); // the most important first
        private readonly XrPictureTurns _turns = new XrPictureTurns();
        private (int Parts, bool Hand, bool View, bool Finder, int? Slot) _news;
        private bool _open, _placed;
        private double _atOnce = AtOnceS;
        private int? _slot;

        /// <summary>The boards for <paramref name="panel"/>, whose tree is <paramref name="root"/>. Without <paramref name="ui"/> (the start screen) only the one for dialogs is used.</summary>
        public XrScreen(PanelRenderer? panel, VisualElement root, DesktopUi? ui, Transform? parent)
        {
            (_root, _ui, _picture) = (root, ui, XrPicture.Of(panel));
            Dialogs = new XrBoard(XrPart.Dialog, XrBoards.DialogLayer, _picture, parent);
            View = new XrBoard(XrPart.View, XrBoards.MessageLayer, _picture, parent);
            Hand = new XrBoard(XrPart.Hand, XrBoards.HandLayer, _picture, parent);
            Finder = new XrBoard(XrPart.Finder, XrBoards.FinderLayer, _picture, parent);
            if (ui?.Root != null)
            {
                Belt.In(XrPicture.HostOf(ui.Root, XrPart.Hand));
                _onHand = new VisualElement[] { ui.Hud!, ui.Tasks!, Belt };
            }
        }

        /// <summary>The board with the dialogs.</summary>
        public XrBoard Dialogs { get; }

        /// <summary>The board with the message and the prompt.</summary>
        public XrBoard View { get; }

        /// <summary>The board above the left hand.</summary>
        public XrBoard Hand { get; }

        /// <summary>The thermographic camera's screen.</summary>
        public XrBoard Finder { get; }

        /// <summary>The tools on the left hand's board.</summary>
        public XrToolBelt Belt { get; } = new XrToolBelt();

        /// <summary>The panels' picture.</summary>
        public RenderTexture Picture => _picture.Picture;

        /// <summary>The left hand throws the teleport's arc: its board makes way (<see cref="XrAside"/>).</summary>
        public bool Throwing { get; set; }

        /// <summary>What the hand is to aim at now, in the scene: the message and the prompt stay beside it. Null: nothing.</summary>
        public Vector3? Target { get; set; }

        /// <summary>The message and the prompt are where they belong, and the left hand's board does not move.</summary>
        public bool Settled => _place.Settled && _follow.Resting && !_aside.Moving;

        /// <summary>The boards stand before the eyes anew (the player was put somewhere else).</summary>
        public void Replace()
        {
            _placed = false;
            Jumped();
        }

        /// <summary>
        /// The view jumped or turned by a step: the message and the prompt stand at their new place at once, while the view is dark. Gliding after it, their bright board would
        /// change the light of the view once more (T-566). So does the left hand's board when the arc of a jump ends. They glide only after a head that turns.
        /// </summary>
        public void Jumped()
        {
            _atOnce = AtOnceS;
            _place.Reset(); // once: looked for anew in every frame, the place would hop with the smallest move of a hand
        }

        /// <summary>Puts every board where it belongs for this frame. <paramref name="open"/>: a dialog, or the start screen, is open.</summary>
        public void Place(double dt, XrRoom room, bool open)
        {
            var head = room.Head.transform;
            var (eyes, ahead) = (head.position, head.forward);
            Dialogs.Show(open);
            if (open)
            {
                Dialogs.Stand(head, XrBoards.Dialog.DistanceM, !_open || !_placed);
                _placed = true;
            }
            _open = open;
            if (_ui is not { Flow: { } flow } ui)
            {
                return;
            }

            var atOnce = _atOnce > 0;
            if (atOnce)
            {
                _atOnce -= dt;
                _follow.Reset();
            }
            _follow.Tick(dt, XrRoom.YawOf(head.rotation), Math.Asin(Mathf.Clamp(ahead.y, -1, 1)), (eyes.x, eyes.y, -eyes.z));
            var at = new Vector3((float)_follow.At.X, (float)_follow.At.Y, -(float)_follow.At.Z);
            var way = Quaternion.Euler(-(float)_follow.Pitch * Mathf.Rad2Deg, -(float)_follow.Yaw * Mathf.Rad2Deg, 0) * Vector3.forward;
            View.Face(at + way * (float)XrBoards.View.DistanceM, at);
            View.Show(!open && (Shown(ui.Message!) || Shown(ui.Prompt!)));
            _aside.Tick(dt, Throwing, atOnce);

            var belt = !flow.Game.Finished && Shown(ui.Hud!);
            Dt.Show(Belt, belt);
            if (belt)
            {
                Belt.Show(flow.Game, _slot);
            }
            ui.Tasks!.style.opacity = Belt.style.opacity = (float)_aside.Rest;
            var outward = room.Left.Tracked
                ? _aside.LeftOf(XrBoard.Pure(room.Left.Grip.position), XrBoard.Pure(eyes), XrBoard.Pure(head.right), XrBoard.Pure(ahead), Rect(ui.Hud!, XrPart.Hand)) : 0;
            Over(Hand, XrBoards.Hand, room.Left, Shown(ui.Tasks!) || Shown(ui.Hud!), eyes, outward);
            Over(Finder, XrBoards.Finder, room.Right, ui.FinderShown, eyes, -XrPlaces.RightOutM);
            MakeRoom(dt, ui, head, atOnce);

            var news = (ui.News, Hand.Visible, View.Visible, Finder.Visible, _slot); // a board that appears is new too
            _turns.Tick(news != _news, _aside.Moving || atOnce, ui.FinderShown, open);
            _news = news;
            if (_turns.Camera)
            {
                ui.DrawHeat();
            }
            _picture.Draw(_turns.Panels);
        }

        /// <summary>The panels were drawn in this frame (tests).</summary>
        internal bool Drawn => _turns.Panels;

        // Above the hand, always with its front to the eyes.
        private static void Over(XrBoard board, BoardPlan plan, XrRoom.HandPlace hand, bool shown, Vector3 eyes, double outward)
        {
            board.Show(shown && hand.Tracked);
            if (hand.Tracked)
            {
                board.Face(XrBoard.InScene(XrPlaces.OverHand(plan, XrBoard.Pure(hand.Grip.position), XrBoard.Pure(eyes), outward)), eyes);
            }
        }

        // Moves the message and the prompt in the plane of their board to where no board at the hands is in front of them, and beside the target.
        private void MakeRoom(double dt, DesktopUi ui, Transform head, bool atOnce)
        {
            Span<Area> boxes = stackalloc Area[2], blocked = stackalloc Area[5];
            var (shown, near) = (0, 0);
            if (View.Visible && Shown(ui.Message!))
            {
                boxes[shown++] = Rect(ui.Message!.Box, XrPart.View);
            }
            if (View.Visible && Shown(ui.Prompt!))
            {
                boxes[shown++] = Rect(ui.Prompt!, XrPart.View);
            }
            var (view, eye, right) = (View.Pane, XrBoard.Pure(head.position), XrBoard.Pure(head.right));
            var (leftEye, rightEye) = (eye - right * Pane.HalfEyesM, eye + right * Pane.HalfEyesM);
            if (Hand.Visible)
            {
                foreach (var part in _onHand)
                {
                    if (Seen(part))
                    {
                        blocked[near++] = view.Hidden(leftEye, rightEye, Hand.Pane, Rect(part, XrPart.Hand));
                    }
                }
            }
            if (Finder.Visible)
            {
                blocked[near++] = view.Hidden(leftEye, rightEye, Finder.Pane, new Area(0, 0, XrBoards.Finder.UnitsX, XrBoards.Finder.UnitsY));
            }
            if (Target is { } target)
            {
                var (x, y) = view.Behind(eye, XrBoard.Pure(target));
                blocked[near++] = new Area(x, y, x, y).Grown(XrPlaces.AimFree);
            }
            _place.Tick(dt, boxes[..shown], blocked[..near], new Sight(view, eye, right, XrBoard.Pure(head.up), XrBoard.Pure(head.forward)), atOnce);
            var (aside, down) = _place.Offset;
            View.Place.position += (View.Place.right * (float)aside - View.Place.up * (float)down) * (float)XrBoards.View.UnitM;
        }

        private static bool Shown(VisualElement part) => part.style.display != DisplayStyle.None;

        private static bool Seen(VisualElement part) => Shown(part) && !(part.style.opacity.keyword == StyleKeyword.Undefined && part.style.opacity.value < 0.5f);

        // Where a part is on its board, units. Before its first layout it has no size.
        private static Area Rect(VisualElement part, XrPart board)
        {
            var (r, o) = (part.worldBound, XrPicture.AreaOf(board).position);
            return float.IsNaN(r.width) || float.IsNaN(r.x) ? default : new Area(r.xMin - o.x, r.yMin - o.y, r.xMax - o.x, r.yMax - o.y);
        }

        /// <summary>The right hand's ray as the mouse of the open dialog; the distance to its board, or null.</summary>
        public float? Point(Ray? ray, bool press, int scroll)
        {
            var hit = ray is { } r ? Dialogs.On(r) : null;
            _pointer.Tick(_root, hit?.InPicture, press, scroll);
            return hit?.Distance;
        }

        /// <summary>
        /// The right hand points at the left hand's board: how far away it is, and the tool slot there, if any. Null beside the panels: the clear parts of the
        /// board are not in the way.
        /// </summary>
        public (float Distance, int? Slot)? OnHand(Ray ray)
        {
            _slot = null;
            if (Hand.On(ray) is not { } hit)
            {
                return null;
            }
            foreach (var part in _onHand)
            {
                if (Seen(part) && part.worldBound.Contains(hit.InPicture))
                {
                    _slot = part == Belt ? Belt.SlotAt(hit.InPicture) : null;
                    return (hit.Distance, _slot);
                }
            }
            return null;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            foreach (var board in new[] { Dialogs, View, Hand, Finder })
            {
                board.Free();
            }
            _picture.Dispose();
        }
    }
}
