#nullable enable

using Godot;
using HvGame.Rules;

namespace HvGame.World
{
    /// <summary>
    /// Something E or X can act on (main.js <c>register</c>): a step target, a live part or the SCADA screen, as an
    /// <see cref="Area3D"/> on <see cref="SiteBuilder.AimLayer"/> that carries the rules' <see cref="Hit"/>. The aim
    /// ray of the rig finds it; the rules decide what happens (<c>Game.ActionFor</c>/<c>InteractWith</c>).
    /// Non-monitorable on purpose: ray queries with <c>CollideWithAreas</c> find it anyway under Godot 4.8's default
    /// physics engine (T-347, proved by the Godot-runtime <c>SiteRuntimeTests</c> and <c>StationRuntimeTests</c>).
    /// </summary>
    public partial class AimArea : Area3D, IAimTarget
    {
        /// <summary>What the rules get when the player aims here.</summary>
        public Hit? Hit { get; set; }

        /// <summary>True for the kiosk's SCADA screen (E opens the SCADA view in PR 3; not a step target).</summary>
        public bool Screen { get; set; }

        /// <summary>A box area (w, h, d) with its bottom centre at the node origin.</summary>
        public static AimArea Box(double w, double h, double d)
        {
            var area = new AimArea
            {
                Name = "Aim",
                CollisionLayer = SiteBuilder.AimLayer,
                CollisionMask = 0,
                Monitoring = false,
                Monitorable = false,
            };
            area.AddChild(new CollisionShape3D
            {
                Shape = new BoxShape3D { Size = new Vector3((float)w, (float)h, (float)d) },
                Position = new Vector3(0, (float)h / 2, 0),
            });
            return area;
        }

        /// <summary>A sphere area of radius r centred at the node origin (main.js's 0.18 m proxy of a point target).</summary>
        public static AimArea Sphere(double r)
        {
            var area = new AimArea
            {
                Name = "Aim",
                CollisionLayer = SiteBuilder.AimLayer,
                CollisionMask = 0,
                Monitoring = false,
                Monitorable = false,
            };
            area.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = (float)r } });
            return area;
        }
    }
}
