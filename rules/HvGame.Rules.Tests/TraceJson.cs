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
                    var reportJson = new JObject
                    {
                        ["seed"] = report.Seed, ["score"] = report.Score, ["max"] = report.Max, ["percent"] = report.Percent,
                        ["passPercent"] = report.PassPercent, ["passed"] = report.Passed, ["lives"] = report.Lives,
                        ["maxLives"] = report.MaxLives, ["gameOver"] = report.GameOver, ["timeUp"] = report.TimeUp,
                        ["outages"] = report.Outages, ["electrocutions"] = report.Electrocutions, ["burns"] = report.Burns,
                        ["routeTimeLeft"] = report.RouteTimeLeft, ["completed"] = report.Completed,
                        ["cases"] = new JArray(report.Cases.Select(Ser)),
                    };
                    if (report.Weather != null)
                    {
                        reportJson["weather"] = report.Weather;
                    }
                    return reportJson;
                case ElectrocutionInfo info:
                    return new JObject
                    {
                        ["name"] = info.Name, ["voltage"] = info.Voltage, ["text"] = info.Text, ["point"] = Ser(info.Point),
                        ["player"] = Ser(info.Player), ["lives"] = info.Lives, ["gameOver"] = info.GameOver,
                    };
                case BurnInfo burn:
                    return new JObject
                    {
                        ["name"] = burn.Name, ["text"] = burn.Text, ["advice"] = burn.Advice, ["point"] = Ser(burn.Point),
                        ["player"] = Ser(burn.Player), ["lives"] = burn.Lives, ["gameOver"] = burn.GameOver,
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
                // ---- view models (T-191): taskpanel.js, scada.js, thermal.js shapes ----
                case TaskPanelModel m:
                    var panel = new JObject
                    {
                        ["lives"] = m.Lives, ["maxLives"] = m.MaxLives, ["score"] = m.Score, ["routeSeconds"] = m.RouteSeconds,
                        ["routeTotal"] = m.RouteTotal, ["emergencySeconds"] = m.EmergencySeconds,
                        ["emergencyTotal"] = m.EmergencyTotal, ["finished"] = m.Finished,
                        ["route"] = new JArray(m.Route.Select(Ser)), ["current"] = Ser(m.Current),
                    };
                    if (m.Weather is { } w)
                    {
                        panel["weather"] = new JObject { ["id"] = w.Id, ["label"] = w.Label, ["advice"] = w.Advice, ["short"] = w.Short, ["stopped"] = w.Stopped };
                    }
                    if (m.Storm is { } storm)
                    {
                        panel["storm"] = new JObject
                        {
                            ["phase"] = storm.Phase,
                            ["goal"] = storm.Goal is { } goal
                                ? new JObject
                                {
                                    ["x"] = goal.X, ["z"] = goal.Z, ["label"] = goal.Label, ["text"] = goal.Text, ["path"] = new JArray(goal.Path.Select(Ser)),
                                    ["guide"] = new JObject { ["state"] = storm.Guide!.State, ["text"] = storm.Guide.Text },
                                }
                                : null,
                        };
                    }
                    if (m.Free is { } f)
                    {
                        panel["free"] = new JObject { ["started"] = f.Started, ["locked"] = f.Locked, ["number"] = f.Number, ["open"] = new JArray(f.Open), ["text"] = f.Text };
                    }
                    return panel;
                case RouteEntry r:
                    return new JObject
                    {
                        ["index"] = r.Index, ["number"] = r.Number, ["guide"] = r.Guide, ["title"] = r.Title, ["voltage"] = r.Voltage,
                        ["emergency"] = r.Emergency, ["status"] = r.Status, ["points"] = r.Points,
                    };
                case CurrentCase c:
                    return new JObject
                    {
                        ["title"] = c.Title, ["voltage"] = c.Voltage, ["emergency"] = c.Emergency, ["briefing"] = c.Briefing,
                        ["stepIndex"] = c.StepIndex,
                        ["steps"] = new JArray(c.Steps.Select(s => new JObject { ["text"] = s.Text, ["status"] = s.Status })),
                        ["needs"] = new JArray(c.Needs.Select(n => new JObject { ["id"] = n.Id, ["label"] = n.Label })),
                        ["hint"] = c.Hint,
                    };
                case GuideLabel g:
                    return new JObject { ["index"] = g.Index, ["number"] = g.Number, ["state"] = g.State, ["text"] = g.Text };
                case GuideProgress g:
                    return new JObject { ["number"] = g.Number, ["total"] = g.Total };
                case ScadaModel s:
                    return new JObject
                    {
                        ["title"] = s.Title,
                        ["status"] = new JObject
                        {
                            ["station"] = s.Status.Station, ["total"] = s.Status.Total, ["emergency"] = s.Status.Emergency,
                            ["clockSeconds"] = s.Status.ClockSeconds, ["finished"] = s.Status.Finished,
                        },
                        ["devices"] = new JObject(s.Devices.Select(d => new JProperty(d.Id, Ser(d)))),
                        ["bay"] = Ser(s.Bay),
                        ["alarms"] = new JArray(s.Alarms.Select(a => new JObject { ["severity"] = a.Severity, ["state"] = a.State, ["text"] = a.Text })),
                        ["activeAlarms"] = s.ActiveAlarms, ["more"] = s.More, ["blinking"] = s.Blinking,
                    };
                case ScadaDevice d:
                    var device = new JObject
                    {
                        ["id"] = d.Id, ["kind"] = d.Kind, ["label"] = d.Label, ["voltage"] = d.Voltage, ["voltageLabel"] = d.VoltageLabel,
                        ["state"] = d.State, ["energised"] = d.Energised, ["unproven"] = d.Unproven, ["unprovenBelow"] = d.UnprovenBelow,
                        ["flags"] = new JArray(d.Flags), ["parent"] = d.Parent,
                    };
                    if (d.Kind == "bay")
                    {
                        device["caseId"] = d.CaseId;
                        device["earthed"] = d.Earthed;
                        device["isolated"] = d.Isolated;
                    }
                    return device;
                case Terminal t:
                    return new JObject { ["label"] = t.Label, ["u"] = t.U, ["v"] = t.V, ["c"] = t.C };
                case Thermogram t:
                    return new JObject
                    {
                        ["minC"] = t.MinC, ["maxC"] = t.MaxC, ["ambientC"] = t.AmbientC, ["terminals"] = new JArray(t.Terminals.Select(Ser)),
                    };
                case HotSpotReading h:
                    return new JObject
                    {
                        ["label"] = h.Hot.Label, ["u"] = h.Hot.U, ["v"] = h.Hot.V, ["c"] = h.Hot.C, ["deltaK"] = h.DeltaK,
                        ["neighbour"] = Ser(h.Neighbour),
                    };
                case PhaseReading ph:
                    return new JObject { ["label"] = ph.Label, ["c"] = ph.C };
                case JointReadingInfo j:
                    return new JObject
                    {
                        ["hot"] = Ser(j.Hot), ["reference"] = Ser(j.Reference), ["deltaK"] = j.DeltaK, ["aboveAmbientK"] = j.AboveAmbientK,
                        ["ambientC"] = j.AmbientC, ["loadPct"] = j.LoadPct,
                    };
                case int[] rgb:
                    return new JArray(rgb);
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
