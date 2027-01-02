#nullable enable

using UnityEngine;

namespace HvGame.Game
{
    /// <summary>
    /// A flat panel in the room (T-550): a rectangle that shows its part of the <see cref="XrPicture"/>, over the world, so that it can also be read where it would
    /// stand inside a cabinet. Version 3's class of the same name. The pure code counts in the pool's axes, where z points the other way
    /// (<see cref="Pure(Vector3)"/>).
    /// </summary>
    internal sealed class XrBoard
    {
        private readonly MeshRenderer _face;
        private readonly Mesh _mesh; // both kept: at the end of the scene the face may be gone first
        private readonly Material? _paint;
        private readonly BoardPlan _plan;
        private readonly Rect _area;

        /// <summary>The hidden board for <paramref name="part"/>; <paramref name="layer"/>: what it lies over (<see cref="XrBoards.ShadeLayer"/>).</summary>
        public XrBoard(XrPart part, int layer, XrPicture picture, Transform? parent)
        {
            (_plan, _area) = (XrPicture.PlanOf(part), XrPicture.AreaOf(part));
            (_mesh, _paint) = (Shape(_area, (float)_plan.WidthM, (float)_plan.HeightM), XrLooks.Picture(picture.Picture, layer));
            _face = XrRoom.Part($"Board {part}", parent, _mesh, _paint);
            _face.enabled = false;
        }

        /// <summary>It is shown.</summary>
        public bool Visible => _face.enabled;

        /// <summary>Its place.</summary>
        public Transform Place => _face.transform;

        /// <summary>From Unity's axes to those of the pure code.</summary>
        public static System.Numerics.Vector3 Pure(Vector3 v) => new System.Numerics.Vector3(v.x, v.y, -v.z);

        /// <summary>The way back.</summary>
        public static Vector3 InScene(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, -v.Z);

        /// <summary>A rectangle of this size in metres that shows <paramref name="area"/> of the picture; its front looks along −z. The caller destroys it.</summary>
        internal static Mesh Shape(Rect area, float width, float height)
        {
            var (w, h) = (width / 2, height / 2);
            var (left, right) = (area.xMin / XrPicture.Units.x, area.xMax / XrPicture.Units.x);
            var (top, bottom) = (1 - area.yMin / XrPicture.Units.y, 1 - area.yMax / XrPicture.Units.y);
            var mesh = new Mesh
            {
                name = "Board",
                vertices = new[] { new Vector3(-w, -h), new Vector3(-w, h), new Vector3(w, h), new Vector3(w, -h) },
                uv = new[] { new Vector2(left, bottom), new Vector2(left, top), new Vector2(right, top), new Vector2(right, bottom) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 },
            };
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Shows or hides the board.</summary>
        public void Show(bool visible) => _face.enabled = visible;

        /// <summary>Stands at <paramref name="at"/> with its front to <paramref name="eyes"/>.</summary>
        public void Face(Vector3 at, Vector3 eyes)
        {
            var away = at - eyes;
            Place.position = at;
            if (away.sqrMagnitude > 1e-6f && Mathf.Abs(away.normalized.y) <= 0.99f) // else straight above or below the eyes: it keeps its direction
            {
                Place.rotation = Quaternion.LookRotation(away);
            }
        }

        /// <summary>
        /// Stands at <paramref name="distance"/> in front of <paramref name="head"/>, a little below the eyes: now if <paramref name="anew"/>, else only when the
        /// player has turned away from it.
        /// </summary>
        public void Stand(Transform head, double distance, bool anew)
        {
            var heading = -(float)XrRoom.YawOf(head.rotation) * Mathf.Rad2Deg; // Unity turns the other way
            var to = Place.position - head.position;
            if (anew || Mathf.Abs(Mathf.DeltaAngle(heading, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg)) > XrBoards.LostDeg)
            {
                Face(head.position + Quaternion.Euler(0, heading, 0) * new Vector3(0, -0.1f, (float)distance), head.position);
            }
        }

        /// <summary>Where it stands, for the pure code.</summary>
        public Pane Pane => new Pane(_plan, Pure(Place.position), Pure(Place.right), Pure(Place.up));

        /// <summary>The place in the room of a point of the layout, units.</summary>
        public Vector3 At(Vector2 unit) =>
            Place.TransformPoint((float)((unit.x / _plan.UnitsX - 0.5) * _plan.WidthM), (float)((0.5 - unit.y / _plan.UnitsY) * _plan.HeightM), 0);

        /// <summary>Where <paramref name="ray"/> meets the board, in the picture's units, and how far away, or null.</summary>
        public (Vector2 InPicture, float Distance)? On(Ray ray)
        {
            if (!Visible)
            {
                return null;
            }
            var (from, way) = (Pure(Place.InverseTransformPoint(ray.origin)), Pure(Place.InverseTransformDirection(ray.direction)));
            return PanelRay.Hit((from.X, from.Y, from.Z), (way.X, way.Y, way.Z), _plan.WidthM, _plan.HeightM, _plan.UnitsX, _plan.UnitsY) is { } h
                ? (new Vector2((float)h.X, (float)h.Y) + _area.position, (float)h.Distance)
                : ((Vector2, float)?)null;
        }

        /// <summary>Destroys what it made.</summary>
        public void Free()
        {
            SiteBuilder.DestroyNow(_mesh);
            SiteBuilder.DestroyNow(_paint);
            if (_face != null)
            {
                SiteBuilder.DestroyNow(_face.gameObject);
            }
        }
    }
}
