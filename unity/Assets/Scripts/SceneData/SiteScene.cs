#nullable enable

using System.Collections.Generic;
using System.Linq;
using HvGame.Rules;

namespace HvGame.SceneData
{
    /// <summary>
    /// The site inside the fence from scene.json: its parts in the world, what the player cannot enter, and the live parts of
    /// the background for the rules. In the axes of the pool, as <see cref="StationScene"/>. It is the same in every run, except for
    /// the trench covers (docs/scene-data.md), which are not made here.
    /// </summary>
    public sealed class SiteScene
    {
        private readonly SceneSite _site;

        /// <summary>The site of a scene.</summary>
        public SiteScene(SceneFile scene)
        {
            _site = scene.Site;
            Parts = _site.Parts.Select(p => new PlacedPart(p, ScenePose.Origin)).ToList();
        }

        /// <summary>The parts; what is only drawn (details, signs, props, cables) is in the file as it is.</summary>
        public IReadOnlyList<PlacedPart> Parts { get; }

        /// <summary>What the player cannot enter, by part.</summary>
        public Dictionary<string, Extent> Obstacles() =>
            Parts.Where(p => p.Source.Obstacle).ToDictionary(p => p.Id, p => p.Body()!.Bounds());

        /// <summary>The solid parts that hide what is behind them: not the fence, whose mesh lets the view through.</summary>
        public IEnumerable<Extent> Opaque() => Parts
            .Where(p => p.Source is SceneSitePart { Kind: SceneSitePartKind.Structure }).Select(p => p.Body()!.Bounds());

        /// <summary>The always live parts of the background for the rules' <c>Game</c>.</summary>
        public List<LivePart> BackgroundLive() => _site.Live.Select(l => new LivePart
        {
            Label = l.Label,
            Voltage = _site.LiveVoltage,
            Box = l.Box.ToRules(),
        }).ToList();
    }
}
