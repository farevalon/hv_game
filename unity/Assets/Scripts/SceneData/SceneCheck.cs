#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// What is wrong in a scene although every field has the right kind: values out of their range, and names that point to nothing
    /// (<c>Scene._problems</c> in <c>src/hv_game/scene_data.py</c>).
    /// </summary>
    internal static class SceneCheck
    {
        // The file has five decimals.
        private const double Same = 1e-4;

        private static readonly HashSet<string> Colours = new HashSet<string>
            { "colour", "emission", "ink", "lit", "colours", "steel", "live", "earth", "insulator", "sun", "haze" };

        private static readonly HashSet<string> AboveZero = new HashSet<string>
            { "size", "diameter", "radius", "height", "height_m", "tile_m", "font_m", "line_m", "area_m" };

        /// <summary>The first value out of its range, or null.</summary>
        public static (string Path, string Problem)? Value(JObject root)
        {
            foreach (var field in root.Descendants().OfType<JProperty>())
            {
                var values = field.Value is JArray list ? list.OfType<JValue>() : new[] { field.Value }.OfType<JValue>();
                foreach (var value in values)
                {
                    var problem = value.Type switch
                    {
                        JTokenType.String when Colours.Contains(field.Name) && !Regex.IsMatch((string)value!, @"\A#[0-9a-f]{6}\z") => "a colour is #rrggbb",
                        JTokenType.String when field.Name == "effect" && (string?)value is not ("smoke" or "overheat") => "the effect of an emergency is smoke or overheat",
                        JTokenType.String when field.Name == "handedness" && (string?)value != "right" => "the axes are right-handed",
                        JTokenType.Integer or JTokenType.Float when AboveZero.Contains(field.Name) && !(Number(value) > 0) => "a size is above 0",
                        JTokenType.Integer when field.Name == "nth" && Number(value) < 1 => "nth counts from 1",
                        JTokenType.Integer when field.Name == "sides" && Number(value) < 3 => "at least 3 sides",
                        _ => null,
                    };
                    if (problem != null)
                    {
                        return (value.Path, $"{problem}, not {value}");
                    }
                }
            }
            return null;
        }

        private static double Number(JValue value) =>
            value.Value is System.Numerics.BigInteger big ? (double)big : Convert.ToDouble(value.Value, CultureInfo.InvariantCulture);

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
                if (drawn.Heat != null && !scene.Heat.ContainsKey(drawn.Heat))
                {
                    yield return $"{where}: no heat '{drawn.Heat}'";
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
                .Concat(Aims("site", scene.Site.Parts))
                .Concat(scene.Stations.SelectMany(s => Aims(s.Key, s.Value.Parts)))
                .Concat(scene.Samples.Where(s => s.Normals.Count != s.Points.Count || s.Triangles.Count % 3 != 0
                    || s.Triangles.Any(t => t < 0 || t >= s.Points.Count)).Select(s => $"sample {s.Shape.Type}: its triangles or normals do not fit its points"))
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
            .Concat(Live("site", site.Parts.Where(p => p.Kind == SceneSitePartKind.Live), site.Live, _ => Point3.Zero));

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
                .Concat(Live(name, station.Parts.Where(p => p.Kind == SceneStationPartKind.Live), station.Live,
                    p => station.Groups.FirstOrDefault(g => g.Id == ((SceneStationPart)p).Group)?.At ?? Point3.Zero));
            return station.Obstacles.Keys.OrderBy(k => k).SequenceEqual(station.Parts.Where(p => p.Obstacle).Select(p => p.Id).OrderBy(k => k))
                ? problems : problems.Append($"{name}: obstacles and the parts that are one differ");
        }

        /// <summary>The rules count live parts by their place in the list, so the parts, their aim and the list must agree.</summary>
        private static IEnumerable<string> Live(string name, IEnumerable<ScenePart> parts, IReadOnlyList<SceneLive> live, Func<ScenePart, Point3> group)
        {
            var own = parts.ToList();
            if (!own.Select(p => p.Id).SequenceEqual(live.Select(l => l.Part)))
            {
                return new[] { $"{name}: live parts and the parts that are one differ" };
            }
            return own.Where((p, i) => p.Aim?.Kind != SceneAimKind.Live || p.Aim.Index != i)
                .Select(p => $"{name} {p.Id}: its aim does not have its place in the list of live parts")
                .Concat(own.Where((p, i) => !Lies(p, group(p), live[i].Box)).Select(p => $"{name} {p.Id}: its live box is not where the part is"));
        }

        private static bool Lies(ScenePart part, Point3 group, Extent box)
        {
            if (part.Size is not { } size || part.Turn != null)
            {
                return false;
            }
            var (at, half) = (part.At + group, new Point3(size.X / 2, 0, size.Z / 2));
            return Close(box.Low, new Point3(at.X - half.X, at.Y, at.Z - half.Z)) && Close(box.High, new Point3(at.X + half.X, at.Y + size.Y, at.Z + half.Z));
        }

        private static bool Close(Point3 a, Point3 b) =>
            Math.Abs(a.X - b.X) <= Same && Math.Abs(a.Y - b.Y) <= Same && Math.Abs(a.Z - b.Z) <= Same;

        /// <summary>What a collider, an obstacle or an aim needs to be found: a box, and whose it is.</summary>
        private static IEnumerable<string> Aims(string where, IEnumerable<ScenePart> parts)
        {
            foreach (var part in parts)
            {
                if (part.Size == null && (part.Obstacle || part.Collider != null || (part.Aim != null && part.Aim.Size == null)))
                {
                    yield return $"{where} {part.Id}: an obstacle, a collider and an aim need a size";
                }
                if (part.Aim is not { } aim)
                {
                    continue;
                }
                if (aim.Kind == SceneAimKind.Target && aim.Target == null)
                {
                    yield return $"{where} {part.Id}: the aim of a target names it";
                }
                if ((aim.At == null) != (aim.Size == null))
                {
                    yield return $"{where} {part.Id}: an aim box has a place and a size";
                }
            }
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
