#nullable enable

using System.Collections.Generic;
using System.Linq;
using Godot;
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

        /// <summary>One line for each board in front of or behind the message or the prompt, for both on each other, and for the target behind them.</summary>
        public static IReadOnlyList<string> Of(XrScreen screen, Transform3D head)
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
                if (screen.Target is { } target && screen.View.On(Ray(head.Origin, target)) is { } on && rect.HasPoint(on.Unit))
                {
                    found.Add($"{name} and the target");
                }
            }
            if (boxes.Count == 2 && boxes[0].Box.GetGlobalRect().Intersects(boxes[1].Box.GetGlobalRect()))
            {
                found.Add("message and prompt");
            }
            return found.ToList();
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
