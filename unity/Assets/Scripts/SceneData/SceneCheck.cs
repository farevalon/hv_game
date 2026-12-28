#nullable enable

using System.Collections.Generic;
using System.Linq;

namespace HvGame.SceneData
{
    /// <summary>The names in a scene that point to nothing, as <c>Scene._problems</c> in <c>src/hv_game/scene_data.py</c> finds them.</summary>
    internal static class SceneCheck
    {
        /// <summary>What is wrong, one line each.</summary>
        public static IEnumerable<string> Problems(SceneFile scene)
        {
            foreach (var (where, drawn) in AllDrawn(scene))
            {
                if (!scene.Shapes.ContainsKey(drawn.Shape))
                {
                    yield return $"{where}: no shape '{drawn.Shape}'";
                }
                if (!scene.Looks.ContainsKey(drawn.Look))
                {
                    yield return $"{where}: no look '{drawn.Look}'";
                }
            }
            var looks = new[]
                {
                    scene.Cables.Trench.Look, scene.Cables.Trench.JointLook, scene.Surroundings.Building.WallsLook,
                    scene.Casualty.Head.FaceLook, scene.Casualty.Head.HatLook,
                }
                .Concat(scene.Casualty.Boxes.Select(b => b.Look))
                .Concat(scene.Stations.Values.SelectMany(s => s.Effects).SelectMany(e => e.Changes).Select(c => c.Look).OfType<string>());
            foreach (var problem in Unknown("the scene", "look", looks, scene.Looks.Keys)
                .Concat(Site(scene.Site))
                .Concat(scene.Stations.SelectMany(s => Station(s.Key, s.Value, scene.Casualty.Poses.Keys))))
            {
                yield return problem;
            }
            foreach (var (id, kase) in scene.Cases.Select(c => (c.Key, c.Value)))
            {
                if (!scene.Stations.TryGetValue(kase.Station, out var station))
                {
                    yield return $"{id}: no station '{kase.Station}'";
                    continue;
                }
                foreach (var step in kase.Steps)
                {
                    var targets = new[] { step.Target }.Concat(step.Targets?.Keys ?? Enumerable.Empty<string>());
                    foreach (var problem in Unknown($"{id} {step.Step}", "target", targets, station.Targets.Keys)
                        .Concat(Unknown($"{id} {step.Step}", "obstacle", step.Obstacles?.Keys ?? Enumerable.Empty<string>(), station.Obstacles.Keys)))
                    {
                        yield return problem;
                    }
                }
            }
        }

        private static IEnumerable<string> Site(SceneSite site) => Twice("site", site.Parts.Select(p => p.Id))
            .Concat(Unknown("site", "part", new[] { site.Overheat.Part }, site.Parts.Select(p => p.Id)))
            .Concat(Live("site", site.Parts.Where(p => p.Kind == SceneSitePartKind.Live), site.Live));

        private static IEnumerable<string> Station(string name, SceneStation station, IEnumerable<string> poses)
        {
            var changes = station.Effects.SelectMany(e => e.Changes).ToList();
            var parts = station.Parts.Select(p => p.Id).ToList();
            var groups = station.Groups.Select(g => g.Id).ToList();
            var ofParts = changes.Select(c => c.Part).Concat(new[] { station.Hum?.Part, station.AlarmLamp?.Part }).OfType<string>();
            var ofGroups = station.Parts.Select(p => p.Group).Concat(changes.Select(c => c.Group)).Concat(new[] { station.EmergencySmoke }).OfType<string>();
            var ofTargets = station.Effects.Select(e => e.Target)
                .Concat(station.Ladders.Select(l => l.Target))
                .Concat(station.Parts.Select(p => p.Aim?.Target).OfType<string>())
                .Concat(station.Connections.SelectMany(c => new[] { c.Until, c.After }).OfType<string>())
                .Concat(station.Live.SelectMany(l => new[] { l.CoveredBy, l.Target }).OfType<string>());
            var problems = Twice(name, parts).Concat(Twice($"{name} groups", groups))
                .Concat(Unknown(name, "part", ofParts, parts))
                .Concat(Unknown(name, "group", ofGroups, groups))
                .Concat(Unknown(name, "target", ofTargets, station.Targets.Keys))
                .Concat(Unknown(name, "pose", changes.Select(c => c.Pose).OfType<string>(), poses))
                .Concat(changes.Where(c => c.Part == null == (c.Group == null)).Select(_ => $"{name}: a change names a part or a group"))
                .Concat(Live(name, station.Parts.Where(p => p.Kind == SceneStationPartKind.Live), station.Live));
            return station.Obstacles.Keys.OrderBy(k => k).SequenceEqual(station.Parts.Where(p => p.Obstacle).Select(p => p.Id).OrderBy(k => k))
                ? problems : problems.Append($"{name}: obstacles and the parts that are one differ");
        }

        /// <summary>The rules count live parts by their place in the list, so the parts, their aim and the list must agree.</summary>
        private static IEnumerable<string> Live(string name, IEnumerable<ScenePart> parts, IReadOnlyList<SceneLive> live)
        {
            var own = parts.ToList();
            if (!own.Select(p => p.Id).SequenceEqual(live.Select(l => l.Part)))
            {
                return new[] { $"{name}: live parts and the parts that are one differ" };
            }
            return own.Where((p, i) => p.Aim?.Kind != SceneAimKind.Live || p.Aim.Index != i)
                .Select(p => $"{name} {p.Id}: its aim does not have its place in the list of live parts");
        }

        private static IEnumerable<string> Unknown(string where, string kind, IEnumerable<string> names, IEnumerable<string> known) =>
            names.Except(known).Select(n => $"{where}: no {kind} '{n}'");

        private static IEnumerable<string> Twice(string where, IEnumerable<string> ids) =>
            ids.GroupBy(i => i).Where(g => g.Count() > 1).Select(g => $"{where}: two are called '{g.Key}'");

        private static IEnumerable<(string Where, Drawn Drawn)> AllDrawn(SceneFile scene)
        {
            static IEnumerable<(string, Drawn)> Each(string where, IEnumerable<Drawn>? drawn) =>
                (drawn ?? Enumerable.Empty<Drawn>()).Select(d => (where, d));
            return scene.Site.Parts.SelectMany(p => Each($"site {p.Id}", p.Draw))
                .Concat(Each("site details", scene.Site.Details))
                .Concat(scene.Site.Signs.SelectMany(s => Each("site signs", s.Draw)))
                .Concat(scene.Cables.Pieces.SelectMany(p => Each($"cables {p.Name}", p.Draw)))
                .Concat(scene.Stations.SelectMany(s => s.Value.Parts.SelectMany(p => Each($"{s.Key} {p.Id}", p.Draw))
                    .Concat(Each($"{s.Key} details", s.Value.Details))
                    .Concat(s.Value.Connections.SelectMany(c => Each($"{s.Key} {c.Name}", c.Draw)))
                    .Concat(s.Value.Cables.Pieces.SelectMany(c => Each($"{s.Key} {c.Name}", c.Draw)))
                    .Concat(s.Value.Ladders.SelectMany(l => Each($"{s.Key} ladder", l.Draw)))));
        }
    }
}
