#nullable enable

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

        private static AimKind SiteKind(ScenePart? part) => part switch
        {
            SceneSitePart { Kind: SceneSitePartKind.Fence or SceneSitePartKind.Gate } => AimKind.Fence,
            { Id: RunPlan.TankName } => AimKind.Tank,
            _ => AimKind.Mast,
        };
    }
}
