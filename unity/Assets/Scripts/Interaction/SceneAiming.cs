#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.SceneData;

namespace HvGame.Game
{
    /// <summary>What a body of the scene data is for <see cref="Aiming"/> (T-416). Pure.</summary>
    public static class SceneAiming
    {
        /// <summary>
        /// The candidate for <paramref name="body"/>, without a point: of the station at <paramref name="station"/> in
        /// <c>Game.Cases</c>, or of the site (null).
        /// </summary>
        public static AimCandidate Of(SceneBody body, int? station)
        {
            if (body.IsShelter)
            {
                return new AimCandidate(AimKind.Shelter);
            }
            if (body.BallTarget != null)
            {
                return new AimCandidate(AimKind.Target, station, body.BallTarget);
            }
            return body.Aim?.Kind switch
            {
                SceneAimKind.Target => new AimCandidate(AimKind.Target, station, body.Aim.Target),
                SceneAimKind.Live => new AimCandidate(AimKind.Live, station, live: body.Aim.Index ?? -1),
                SceneAimKind.Screen => new AimCandidate(AimKind.Screen, station),
                SceneAimKind.Solid => new AimCandidate(station != null ? AimKind.Equipment : SiteKind(body.Part), station),
                _ => new AimCandidate(AimKind.Ignore, station), // the ground: the ray passes it
            };
        }

        /// <summary>Every body of a run with its candidate.</summary>
        public static IEnumerable<(SceneBody Body, AimCandidate What)> All(SceneRun run) =>
            SceneBody.Of(run.Site).Select(b => (b, Of(b, null)))
                .Concat(run.Stations.SelectMany((s, i) => SceneBody.Of(s).Select(b => (b, Of(b, i)))))
                .Concat(run.Game.Shelter is { } van ? new[] { SceneBody.Of(van) }.Select(b => (b, Of(b, null))) : Enumerable.Empty<(SceneBody, AimCandidate)>());

        private static AimKind SiteKind(ScenePart? part) => part switch
        {
            SceneSitePart { Kind: SceneSitePartKind.Fence or SceneSitePartKind.Gate } => AimKind.Fence,
            { Id: RunPlan.TankName } => AimKind.Tank,
            _ => AimKind.Mast,
        };
    }
}
