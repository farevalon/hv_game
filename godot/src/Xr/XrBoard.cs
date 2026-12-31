#nullable enable

using Godot;

namespace HvGame.Xr
{
    /// <summary>
    /// A flat panel in the room (T-306): controls drawn by a viewport of its own onto a rectangle, which the hand's ray can use
    /// like a mouse. It is drawn over the world, so it can also be read where it would stand inside a cabinet.
    /// </summary>
    public partial class XrBoard : Node3D
    {
        private readonly SubViewport _view = new()
        {
            Name = "View", TransparentBg = true, Disable3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };

        private readonly InputEventMouseMotion _motion = new(); // Godot passes it on in the same call and keeps none
        private BoardPlan _plan;
        private Vector2 _pointer = new(-1, -1);
        private bool _held, _pressed; // the hand's button; the button the panel knows of
        private int _frame;

        /// <summary>The parent of the controls, as large as the board.</summary>
        public Control Host { get; } = new() { Name = "Host", MouseFilter = Control.MouseFilterEnum.Ignore };

        /// <summary>The empty board of <paramref name="plan"/>; <paramref name="layer"/>: what it lies over (<see cref="XrBoards.ShadeLayer"/>).</summary>
        public static XrBoard Of(string name, BoardPlan plan, int layer, Theme? theme)
        {
            var board = new XrBoard { Name = name, Visible = false, _plan = plan, _frame = layer };
            var view = board._view;
            view.Size = new Vector2I(Mathf.RoundToInt(plan.UnitsX * XrBoards.Sharpness), Mathf.RoundToInt(plan.UnitsY * XrBoards.Sharpness));
            view.Size2DOverride = new Vector2I(plan.UnitsX, plan.UnitsY);
            view.Size2DOverrideStretch = true;
            board.Host.SetAnchorsPreset(Control.LayoutPreset.FullRect);
            board.Host.Theme = theme;
            view.AddChild(board.Host);
            board.AddChild(view);
            board.AddChild(new MeshInstance3D
            {
                Name = "Face",
                Mesh = new QuadMesh { Size = new Vector2((float)plan.WidthM, (float)plan.HeightM) },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                MaterialOverride = new StandardMaterial3D
                {
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    AlbedoTexture = view.GetTexture(),
                    TextureFilter = BaseMaterial3D.TextureFilterEnum.Linear,
                    TextureRepeat = false, // else the lowest line of the picture shows at the upper edge as well
                    NoDepthTest = true,
                    RenderPriority = layer,
                    DisableFog = true,
                },
            });
            return board;
        }

        public override void _Ready() => _view.NotifyMouseEntered(); // no window moves a pointer over it

        /// <summary>Takes <paramref name="part"/> from where it is.</summary>
        public T Take<T>(T part) where T : Control
        {
            part.GetParent()?.RemoveChild(part);
            Host.AddChild(part);
            return part;
        }

        /// <summary>Shows or hides the board; a <paramref name="lively"/> one is drawn on every frame.</summary>
        public void Show(bool visible, bool lively = false)
        {
            Visible = visible;
            _view.RenderTargetUpdateMode = !visible ? SubViewport.UpdateMode.Disabled
                : lively ? SubViewport.UpdateMode.Always
                : _frame++ % XrBoards.PlayFrames == 0 ? SubViewport.UpdateMode.Once : _view.RenderTargetUpdateMode;
        }

        /// <summary>Stands at <paramref name="at"/> with its front to <paramref name="eyes"/>.</summary>
        public void Face(Vector3 at, Vector3 eyes)
        {
            var back = (eyes - at).Normalized();
            if (back.LengthSquared() < 0.5f || Mathf.Abs(back.Y) > 0.99f)
            {
                GlobalPosition = at; // straight above or below the eyes: it keeps its direction
                return;
            }
            var right = Vector3.Up.Cross(back).Normalized();
            GlobalTransform = new Transform3D(new Basis(right, back.Cross(right), back), at);
        }

        /// <summary>
        /// Stands at <paramref name="distance"/> in front of <paramref name="head"/>, a little below the eyes: now if
        /// <paramref name="anew"/>, else only when the player has turned away from it.
        /// </summary>
        public void Stand(Transform3D head, double distance, bool anew)
        {
            var yaw = (float)HeadPose.Yaw(-head.Basis.Z.X, -head.Basis.Z.Y, -head.Basis.Z.Z, head.Basis.Y.X, head.Basis.Y.Z);
            var to = GlobalPosition - head.Origin;
            if (anew || Mathf.Abs(Mathf.AngleDifference(yaw, Mathf.Atan2(-to.X, -to.Z))) > Mathf.DegToRad(XrBoards.LostDeg))
            {
                Face(head.Origin + new Basis(Vector3.Up, yaw) * new Vector3(0, -0.1f, -(float)distance), head.Origin);
            }
        }

        /// <summary>Where it stands, for the pure code.</summary>
        public Pane Pane
        {
            get
            {
                var (at, right, up) = (GlobalPosition, GlobalBasis.X, GlobalBasis.Y);
                return new(_plan, new(at.X, at.Y, at.Z), new(right.X, right.Y, right.Z), new(up.X, up.Y, up.Z));
            }
        }

        /// <summary>The place in the room of <paramref name="unit"/>, a point of the layout.</summary>
        public Vector3 At(Vector2 unit) => GlobalTransform * new Vector3((float)((unit.X / _plan.UnitsX - 0.5) * _plan.WidthM),
            (float)((0.5 - unit.Y / _plan.UnitsY) * _plan.HeightM), 0);

        /// <summary>Where <paramref name="ray"/> (along −z) meets the board, and how far away, or null.</summary>
        public (Vector2 Unit, float Distance)? On(Transform3D ray)
        {
            if (!Visible)
            {
                return null;
            }
            var into = GlobalTransform.AffineInverse();
            var (from, way) = (into * ray.Origin, into.Basis * -ray.Basis.Z.Normalized());
            return PanelRay.Hit((from.X, from.Y, from.Z), (way.X, way.Y, way.Z), _plan.WidthM, _plan.HeightM, _plan.UnitsX, _plan.UnitsY) is { } h
                ? (new Vector2((float)h.X, (float)h.Y), (float)h.Distance) : null;
        }

        /// <summary>
        /// The hand's ray as the mouse: it moves the pointer, <paramref name="press"/> is the button,
        /// <paramref name="scroll"/> the wheel. Returns the distance to the board, or null where the ray misses it.
        /// </summary>
        public float? Point(Transform3D ray, bool press, int scroll)
        {
            var hit = On(ray);
            if (hit is { } h)
            {
                if (h.Unit != _pointer)
                {
                    var moved = h.Unit - _pointer;
                    _pointer = h.Unit;
                    (_motion.Position, _motion.GlobalPosition, _motion.Relative) = (_pointer, _pointer, moved);
                    _motion.ButtonMask = _pressed ? MouseButtonMask.Left : 0;
                    _view.PushInput(_motion, true);
                }
                if (scroll != 0)
                {
                    var wheel = scroll > 0 ? MouseButton.WheelDown : MouseButton.WheelUp;
                    for (var i = 0; i < Mathf.Abs(scroll); i++)
                    {
                        Button(wheel, true);
                        Button(wheel, false);
                    }
                }
            }
            if (press != _held)
            {
                _held = press;
                if (press ? hit != null : _pressed) // a press must begin on the board; its release always counts
                {
                    _pressed = press;
                    Button(MouseButton.Left, press);
                }
            }
            return hit?.Distance;
        }

        private void Button(MouseButton button, bool down) => _view.PushInput(new InputEventMouseButton
        {
            Position = _pointer, GlobalPosition = _pointer, ButtonIndex = button, Pressed = down,
            ButtonMask = down && button == MouseButton.Left ? MouseButtonMask.Left : 0,
        }, true);
    }
}
