#nullable enable

using Godot;
using HvGame.Ui;

namespace HvGame.Xr
{
    /// <summary>
    /// Stopgap until the panels in the room (T-306): the whole desktop UI as one picture on one board. An open dialog
    /// stands in front of the player and the right hand's ray is its mouse; in play the board is small and rides on the
    /// left hand. It stays from run to run, under <c>Main</c>.
    /// </summary>
    public partial class XrScreen : Node3D
    {
        /// <summary>The picture, pixels: the desktop's layout.</summary>
        public const int PixelsX = 1280, PixelsY = 720;

        /// <summary>Width before the eyes and on the hand, and the distance before the eyes, metres.</summary>
        public const float WideM = 1.6f, HandM = 0.42f, DistanceM = 1.5f;

        /// <summary>In play the picture is drawn every so many frames only.</summary>
        private const int HandFrames = 4;

        private readonly SubViewport _view = new()
        {
            Name = "View",
            Size = new Vector2I(PixelsX, PixelsY),
            TransparentBg = true,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };

        private readonly MeshInstance3D _board = new()
        {
            Name = "Board",
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };

        private readonly QuadMesh _quad = new();
        private Vector2 _pointer = new(-1, -1);
        private bool _pressed, _open = true, _placed;
        private int _frame;

        /// <summary>The picture's viewport.</summary>
        public SubViewport View => _view;

        /// <summary>The board's size, metres.</summary>
        public Vector2 SizeM => _quad.Size;

        /// <summary>The screen showing <paramref name="ui"/>, which moves here from the flat window.</summary>
        public static XrScreen For(UiRoot ui)
        {
            var screen = new XrScreen { Name = "XrScreen", Visible = false };
            ui.UseHeadset();
            screen.AddChild(screen._view);
            screen.AddChild(screen._board);
            ui.GetParent()?.RemoveChild(ui);
            screen._view.AddChild(ui);
            screen._board.Mesh = screen._quad;
            screen._board.MaterialOverride = new StandardMaterial3D
            {
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                AlbedoTexture = screen._view.GetTexture(),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
                NoDepthTest = true, // readable also where it would stand inside a cabinet
                RenderPriority = 100,
                DisableFog = true,
            };
            screen.Resize(WideM);
            return screen;
        }

        public override void _Ready() => _view.NotifyMouseEntered(); // no window moves a pointer over it

        /// <summary>The next open dialog stands before the eyes anew (the player was put somewhere else).</summary>
        public void Replace() => _placed = false;

        /// <summary>
        /// Puts the board where it belongs: before <paramref name="head"/> while a dialog is <paramref name="open"/>, once per
        /// dialog, or on <paramref name="hand"/> (null = this hand is not tracked: hidden).
        /// </summary>
        public void Place(Transform3D head, Transform3D? hand, bool open)
        {
            if (open)
            {
                if (!_open || !_placed)
                {
                    var ahead = -head.Basis.Z;
                    var yaw = (float)HeadPose.Yaw(ahead.X, ahead.Y, ahead.Z, head.Basis.Y.X, head.Basis.Y.Z);
                    var basis = new Basis(Vector3.Up, yaw);
                    GlobalTransform = new Transform3D(basis, head.Origin + basis * new Vector3(0, -0.1f, -DistanceM));
                    Resize(WideM);
                    _placed = true;
                }
                Visible = true;
            }
            else
            {
                Visible = hand != null;
                if (hand is { } at)
                {
                    // Above the hand, leaning back towards the eyes.
                    GlobalTransform = at * new Transform3D(new Basis(Vector3.Right, -0.6f), new Vector3(0.05f, 0.16f, -0.08f));
                    Resize(HandM);
                }
            }
            _open = open;
            _view.RenderTargetUpdateMode = open ? SubViewport.UpdateMode.Always
                : _frame++ % HandFrames == 0 ? SubViewport.UpdateMode.Once : _view.RenderTargetUpdateMode;
        }

        private void Resize(float width) => _quad.Size = new Vector2(width, width * PixelsY / PixelsX);

        /// <summary>
        /// The hand's ray as the mouse of the open dialog: it moves the pointer, <paramref name="press"/> is the button,
        /// <paramref name="scroll"/> the wheel. Returns the distance to the board, or null where the ray misses it.
        /// </summary>
        public float? Point(Transform3D ray, bool press, int scroll)
        {
            var hit = _open && _placed ? On(ray) : null;
            if (hit is { } h)
            {
                var to = new Vector2((float)h.X, (float)h.Y);
                if (to != _pointer)
                {
                    var moved = to - _pointer;
                    _pointer = to;
                    _view.PushInput(new InputEventMouseMotion
                    {
                        Position = to, GlobalPosition = to, Relative = moved, ButtonMask = _pressed ? MouseButtonMask.Left : 0,
                    }, true);
                }
                if (scroll != 0)
                {
                    var wheel = scroll > 0 ? MouseButton.WheelDown : MouseButton.WheelUp;
                    Button(wheel, true);
                    Button(wheel, false);
                }
            }
            if (press != _pressed && (hit != null || !press)) // a press beside the board is none; a release always counts
            {
                _pressed = press;
                Button(MouseButton.Left, press);
            }
            return hit is { } d ? (float)d.Distance : null;
        }

        private (double X, double Y, double Distance)? On(Transform3D ray)
        {
            var into = GlobalTransform.AffineInverse();
            var (from, direction) = (into * ray.Origin, into.Basis * -ray.Basis.Z.Normalized());
            return PanelRay.Hit((from.X, from.Y, from.Z), (direction.X, direction.Y, direction.Z), _quad.Size.X, _quad.Size.Y, PixelsX, PixelsY);
        }

        private void Button(MouseButton button, bool down) => _view.PushInput(new InputEventMouseButton
        {
            Position = _pointer, GlobalPosition = _pointer, ButtonIndex = button, Pressed = down,
            ButtonMask = down && button == MouseButton.Left ? MouseButtonMask.Left : 0,
        }, true);
    }
}
