#nullable enable

using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    /// <summary>
    /// The one trace serializer: turns the Game's C# outputs (events, return values, report) into the JSON shapes
    /// scripts/traces.mjs records from game.js, with game.js's names (<c>maxLives</c>, <c>common_mistake</c>, verdicts
    /// as <c>"violation_no_ppe"</c>). A case argument is <c>{case: id}</c> (game.js passes a copy of the emergency with
    /// <c>emergency: true</c>, so cases are compared by id), a step <c>{step: id}</c>, an action <c>{kind, prompt}</c>.
    /// </summary>
    internal static class TraceJson
    {
        /// <summary>Numbers may differ by this much (one-ulp differences of hypot and Sqrt, summed clocks).</summary>
        public const double Tolerance = 1e-9;

        /// <summary>A value as game.js's JSON.</summary>
        public static JToken Ser(object? value)
        {
            switch (value)
            {
                case null:
                    return JValue.CreateNull();
                case JToken token:
                    return token.DeepClone(); // already in trace shape (a frame's outputs)
                case string s:
                    return new JValue(s);
                case bool b:
                    return new JValue(b);
                case int i:
                    return new JValue(i);
                case long l:
                    return new JValue(l);
                case double d:
                    return new JValue(d);
                case Case kase:
                    return new JObject { ["case"] = kase.Id };
                case Step step:
                    return new JObject { ["step"] = step.Id };
                case GameAction action:
                    return new JObject { ["kind"] = action.Kind, ["prompt"] = action.Prompt };
                case AnswerResult answer:
                    return new JObject { ["correct"] = answer.Correct, ["explanation"] = answer.Explanation, ["answer"] = answer.Answer };
                case ResultEvent e:
                    return new JObject { ["kind"] = e.Kind, ["text"] = e.Text, ["penalty"] = e.Penalty };
                case CaseResult r:
                    return new JObject
                    {
                        ["id"] = r.Id, ["title"] = r.Title, ["emergency"] = r.Emergency, ["points"] = r.Points,
                        ["completed"] = r.Completed, ["events"] = new JArray(r.Events.Select(Ser)),
                    };
                case ReportCase c:
                    return new JObject
                    {
                        ["id"] = c.Id, ["title"] = c.Title, ["emergency"] = c.Emergency, ["points"] = c.Points,
                        ["completed"] = c.Completed, ["events"] = new JArray(c.Events.Select(Ser)),
                        ["recommendation"] = c.Recommendation, ["common_mistake"] = c.CommonMistake,
                    };
                case Report report:
                    return new JObject
                    {
                        ["seed"] = report.Seed, ["score"] = report.Score, ["max"] = report.Max, ["lives"] = report.Lives,
                        ["maxLives"] = report.MaxLives, ["gameOver"] = report.GameOver, ["timeUp"] = report.TimeUp,
                        ["outages"] = report.Outages, ["routeTimeLeft"] = report.RouteTimeLeft, ["completed"] = report.Completed,
                        ["cases"] = new JArray(report.Cases.Select(Ser)),
                    };
                case ElectrocutionInfo info:
                    return new JObject
                    {
                        ["name"] = info.Name, ["voltage"] = info.Voltage, ["text"] = info.Text, ["point"] = Ser(info.Point),
                        ["player"] = Ser(info.Player), ["lives"] = info.Lives, ["gameOver"] = info.GameOver,
                    };
                case ClimbInfo climb:
                    return new JObject
                    {
                        ["elevation"] = climb.Elevation, ["x"] = climb.X, ["z"] = climb.Z, ["station"] = climb.Station,
                        ["target"] = climb.Target,
                    };
                case UpdateResult update:
                    return new JObject { ["nearest"] = Ser(update.Nearest), ["verdict"] = Ser(update.Verdict) };
                case NearestPart nearest:
                    return new JObject
                    {
                        ["label"] = nearest.Label, ["distance"] = nearest.Distance, ["zone"] = Ser(nearest.Zone),
                        ["victim"] = nearest.Victim,
                    };
                case Verdict verdict:
                    return new JValue(VerdictName(verdict));
                case Zone zone:
                    return new JValue(ZoneName(zone));
                case Vec3 v:
                    return new JObject { ["x"] = v.X, ["y"] = v.Y, ["z"] = v.Z };
                case FloorPoint p:
                    return new JObject { ["x"] = p.X, ["z"] = p.Z };
                default:
                    throw new ArgumentException($"no trace JSON for {value.GetType().Name}", nameof(value));
            }
        }

        /// <summary>An event as the trace records it: <c>[name, ...args]</c>.</summary>
        public static JArray Event(GameEvent e) => new JArray(new JToken[] { e.Name }.Concat(e.Args.Select(Ser)));

        /// <summary>game.js's verdict string (zones.js <c>judge</c>).</summary>
        public static string VerdictName(Verdict verdict) => verdict switch
        {
            Verdict.Ok => "ok",
            Verdict.Warning => "warning",
            Verdict.ViolationNoPpe => "violation_no_ppe",
            Verdict.ViolationLiveZone => "violation_live_zone",
            _ => throw new ArgumentOutOfRangeException(nameof(verdict)),
        };

        /// <summary>game.js's zone string (zones.js <c>classify</c>).</summary>
        public static string ZoneName(Zone zone) => zone switch
        {
            Zone.Safe => "safe",
            Zone.Vicinity => "vicinity",
            Zone.Live => "live",
            _ => throw new ArgumentOutOfRangeException(nameof(zone)),
        };

        /// <summary>
        /// The first difference between <paramref name="expected"/> (game.js) and <paramref name="actual"/> (C#) as
        /// "path: expected ... but was ...", or null if they match. Numbers match within <see cref="Tolerance"/>;
        /// object keys may come in any order.
        /// </summary>
        public static string? Difference(JToken? expected, JToken? actual, string path = "$")
        {
            expected ??= JValue.CreateNull();
            actual ??= JValue.CreateNull();
            if (IsNull(expected) && IsNull(actual))
            {
                return null;
            }
            if (IsNumber(expected) && IsNumber(actual))
            {
                var e = expected.Value<double>();
                var a = actual.Value<double>();
                return e == a || Math.Abs(e - a) <= Tolerance ? null : $"{path}: expected {Show(expected)} but was {Show(actual)}";
            }
            if (expected.Type != actual.Type)
            {
                return $"{path}: expected {Show(expected)} but was {Show(actual)}";
            }
            switch (expected)
            {
                case JObject eo:
                    var ao = (JObject)actual;
                    foreach (var key in eo.Properties().Select(p => p.Name).Union(ao.Properties().Select(p => p.Name)))
                    {
                        if (!eo.ContainsKey(key) || !ao.ContainsKey(key))
                        {
                            return $"{path}.{key}: {(eo.ContainsKey(key) ? "missing in C#" : "only in C#")}: {Show(eo[key] ?? ao[key])}";
                        }
                        var d = Difference(eo[key], ao[key], $"{path}.{key}");
                        if (d != null)
                        {
                            return d;
                        }
                    }
                    return null;
                case JArray ea:
                    var aa = (JArray)actual;
                    for (var i = 0; i < Math.Min(ea.Count, aa.Count); i++)
                    {
                        var d = Difference(ea[i], aa[i], $"{path}[{i}]");
                        if (d != null)
                        {
                            return d;
                        }
                    }
                    return ea.Count == aa.Count
                        ? null
                        : $"{path}: {ea.Count} items expected, {aa.Count} in C#; first extra: {Show(ea.Count > aa.Count ? ea[aa.Count] : aa[ea.Count])}";
                default:
                    return JToken.DeepEquals(expected, actual) ? null : $"{path}: expected {Show(expected)} but was {Show(actual)}";
            }
        }

        /// <summary>Fail with the first difference, prefixed with <paramref name="where"/>.</summary>
        public static void AssertSame(JToken? expected, JToken? actual, string where)
        {
            var difference = Difference(expected, actual);
            if (difference != null)
            {
                Assert.Fail($"{where}: {difference}");
            }
        }

        private static bool IsNull(JToken token) => token.Type == JTokenType.Null || (token is JValue v && v.Value == null);

        private static bool IsNumber(JToken token) => token.Type == JTokenType.Integer || token.Type == JTokenType.Float;

        private static string Show(JToken? token) =>
            token == null ? "nothing" : token.ToString(Newtonsoft.Json.Formatting.None) is var s && s.Length > 300 ? s.Substring(0, 300) + "..." : token.ToString(Newtonsoft.Json.Formatting.None);
    }
}
