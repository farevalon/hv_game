#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
using HvGame.World;
using HvGame.Xr;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// What hides the message or the prompt in a headset (T-530), found with rays from both eyes through points all over their boxes:
    /// a second way next to <see cref="FreePlace"/>'s projections.
    /// </summary>
    public static class BoardCovers
    {
        private const int Across = 16, Down = 6;

        /// <summary>
        /// One line for each board in front of or behind the message or the prompt, for both on each other, and for the target and
        /// <paramref name="kiosk"/>, the point of the SCADA screen that the hand aims at, behind them (T-559).
        /// </summary>
        public static IReadOnlyList<string> Of(XrScreen screen, Transform3D head, Vector3? kiosk = null)
        {
            var found = new SortedSet<string>();
            var boxes = Shown(screen);
            foreach (var (name, box) in boxes)
            {
                var rect = box.GetGlobalRect();
                foreach (var side in new[] { -1, 1 })
                {
                    var eye = head.Origin + head.Basis.X.Normalized() * (side * Pane.HalfEyesM);
                    for (var i = 0; i < Across * Down; i++)
                    {
                        var share = new Vector2((i % Across + 0.5f) / Across, (i / Across + 0.5f) / Down);
                        var ray = Ray(eye, screen.View.At(rect.Position + rect.Size * share));
                        if (screen.PartAt(ray) is { } part)
                        {
                            found.Add($"{name} and {part.Part.Name} of the left hand");
                        }
                        if (screen.Finder.On(ray) != null)
                        {
                            found.Add($"{name} and the camera's picture");
                        }
                    }
                }
                foreach (var (what, point) in new[] { ("the target", screen.Target), ("the aimed screen of the kiosk", kiosk) })
                {
                    if (point is { } at && screen.View.On(Ray(head.Origin, at)) is { } on && rect.HasPoint(on.Unit))
                    {
                        found.Add($"{name} and {what}");
                    }
                }
            }
            if (boxes.Count == 2 && boxes[0].Box.GetGlobalRect().Intersects(boxes[1].Box.GetGlobalRect()))
            {
                found.Add("message and prompt");
            }
            return found.ToList();
        }

        /// <summary>The point of the <paramref name="kiosk"/>'s screen that <paramref name="eye"/> has behind the middle of the message, or the nearest one to it.</summary>
        public static Vector3 BehindTheMessage(XrScreen screen, AimArea kiosk, Vector3 eye)
        {
            var shape = kiosk.GetChildren().OfType<CollisionShape3D>().First();
            var half = ((BoxShape3D)shape.Shape).Size * 0.45f;
            var into = shape.GlobalTransform.AffineInverse();
            var from = into * eye;
            var way = into * screen.View.At(screen.Boxes.Message.GetGlobalRect().GetCenter()) - from;
            var at = from - way * (from.Z / way.Z);
            return shape.GlobalTransform * new Vector3(Mathf.Clamp(at.X, -half.X, half.X), Mathf.Clamp(at.Y, -half.Y, half.Y), 0);
        }

        /// <summary>The message and the prompt, as far as they are shown now.</summary>
        public static IReadOnlyList<(string Name, Control Box)> Shown(XrScreen screen)
        {
            var (message, prompt) = screen.Boxes;
            return new[] { ("message", message), ("prompt", prompt) }.Where(b => screen.View.Visible && b.Item2.IsVisibleInTree()).ToList();
        }

        /// <summary>Degrees from the gaze to the farthest edge that the player must still see: less than where the view of a Quest 3 ends to the side (about 55), just where it ends above and below, and more than FreePlace.LostDeg, from where on a place is left.</summary>
        public const double MostBeside = 48, MostAbove = 48;

        /// <summary>The farthest corner of <paramref name="box"/> from the gaze: beside, and above or below it, degrees.</summary>
        public static (double Beside, double Above) Farthest(XrBoard board, Control box, Transform3D head)
        {
            var (rect, into) = (box.GetGlobalRect(), head.AffineInverse());
            var (beside, above) = (0.0, 0.0);
            foreach (var corner in new[] { rect.Position, rect.End, new Vector2(rect.Position.X, rect.End.Y), new Vector2(rect.End.X, rect.Position.Y) })
            {
                var at = into * board.At(corner);
                beside = Mathf.Max(beside, Mathf.RadToDeg(Mathf.Abs(Mathf.Atan2(at.X, -at.Z))));
                above = Mathf.Max(above, Mathf.RadToDeg(Mathf.Abs(Mathf.Atan2(at.Y, -at.Z))));
            }
            return (beside, above);
        }

        private static Transform3D Ray(Vector3 from, Vector3 to) => new(Basis.LookingAt(to - from, Vector3.Up), from);
    }
}
