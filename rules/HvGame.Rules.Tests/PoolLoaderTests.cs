using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    public class PoolLoaderTests
    {
        private static Pool Pool => RepoData.Pool;

        [Test]
        public void LoadsTheExportedPool()
        {
            Assert.That(Pool.Cases, Has.Count.EqualTo(12));
            Assert.That(Pool.Emergencies, Has.Count.EqualTo(4));
            Assert.That(Pool.Layout.Slots, Has.Count.EqualTo(5));
            Assert.That(Pool.Voltages.Keys, Is.SupersetOf(new[] { "hv24" }));
            Assert.That(Pool.Items, Is.Not.Empty);
            Assert.That(Pool.Thermography, Is.Not.Null);
            Assert.That(Pool.Thermography!.Bands[^1].BelowK, Is.Null);
        }

        [Test]
        public void HasEveryStepType()
        {
            var steps = Pool.Cases.Concat(Pool.Emergencies).SelectMany(c => c.Steps).ToList();
            Assert.That(steps.OfType<ChooseStep>(), Is.Not.Empty);
            Assert.That(steps.OfType<EquipStep>(), Is.Not.Empty);
            Assert.That(steps.OfType<InteractStep>(), Is.Not.Empty);
            Assert.That(steps.OfType<UseStep>(), Is.Not.Empty);
            Assert.That(steps.OfType<InteractStep>().Where(s => s.ClimbToM.HasValue), Is.Not.Empty);
            Assert.That(steps.Select(s => s.Type).Distinct(), Is.EquivalentTo(StepConverter.Types));
            foreach (var step in steps)
            {
                Assert.That(step.Type, Is.EqualTo(step switch
                {
                    ChooseStep _ => "choose",
                    EquipStep _ => "equip",
                    InteractStep _ => "interact",
                    _ => "use",
                }));
            }
        }

        [Test]
        public void ReadsFieldsVerbatimFromTheExport()
        {
            // Compare with the raw JSON rather than restating values: the pool is the only source.
            var raw = JObject.Parse(File.ReadAllText(RepoData.CasesJson));
            var hv = raw["voltages"]!["hv24"]!;
            Assert.That(Pool.Voltages["hv24"].DlM, Is.EqualTo((double)hv["dl_m"]!));
            Assert.That(Pool.Voltages["hv24"].DvM, Is.EqualTo((double)hv["dv_m"]!));
            Assert.That(Pool.Voltages["hv24"].RequiredPpe, Is.EqualTo(hv["required_ppe"]!.ToObject<string[]>()));
            Assert.That(Pool.Timing.RouteBaseS, Is.EqualTo((double)raw["timing"]!["route_base_s"]!));
            Assert.That(Pool.PassPercent, Is.EqualTo((int)raw["pass_percent"]!));
            Assert.That(Pool.Layout.EmergencySlot.FacingDeg, Is.EqualTo((double)raw["layout"]!["emergency_slot"]!["facing_deg"]!));
            Assert.That(Pool.Cases.Select(c => c.Id), Is.EqualTo(raw["cases"]!.Select(c => (string)c["id"]!)));
            Assert.That(Pool.Emergencies.Select(e => e.Effect), Is.EqualTo(raw["emergencies"]!.Select(e => (string?)e["effect"])));
            var use = Pool.Cases.SelectMany(c => c.Steps).OfType<UseStep>().First();
            Assert.That(use.Tool, Is.Not.Empty);
            Assert.That(Pool.Cases.First(c => c.Thermal != null).Thermal!.Phases, Has.Count.GreaterThanOrEqualTo(2));
        }

        [Test]
        public void ReadsTheReleases()
        {
            var raw = JObject.Parse(File.ReadAllText(RepoData.CasesJson));
            var release = Pool.Releases["v2.0"];
            Assert.That(release.Cases, Is.EqualTo(raw["releases"]!["v2.0"]!["cases"]!.ToObject<string[]>()));
            Assert.That(release.Emergencies, Is.EqualTo(raw["releases"]!["v2.0"]!["emergencies"]!.ToObject<string[]>()));
        }

        [Test]
        public void ReadsTheWeatherAndRejectsUnknownFieldsInIt()
        {
            var raw = Raw();
            Assert.That(Pool.Weather.Select(w => w.Id), Is.EqualTo(raw["weather"]!.Select(w => (string?)w["id"])));
            var rain = Pool.Weather.Single(w => w.Id == "heavy_rain");
            var json = raw["weather"]!.Single(w => (string?)w["id"] == "heavy_rain");
            Assert.That(rain.StopText, Is.EqualTo((string?)json["stop_text"]));
            Assert.That(rain.Questions.Select(q => q.Step.Explanation), Is.EqualTo(json["questions"]!.Select(q => (string?)q["step"]!["explanation"])));
            Assert.That(Pool.Weather.Single(w => w.Id == "extreme_heat").QuestionsPerRun, Is.EqualTo(1));
            foreach (var path in new[] { "weather[2]", "weather[2].cases.C04", "weather[2].questions[0]", "weather[2].questions[0].step" })
            {
                var bad = Raw();
                ((JObject)bad.SelectToken(path)!)["wind_ms"] = 3;
                Assert.That(Fails(bad).Message, Does.Contain("wind_ms"), path);
            }
            raw.Remove("weather");
            Assert.That(PoolLoader.Load(raw.ToString()).Weather, Is.Empty);
        }

        [Test]
        public void ReleasesAreOptional()
        {
            var raw = JObject.Parse(File.ReadAllText(RepoData.CasesJson));
            raw.Remove("releases");
            Assert.That(PoolLoader.Load(raw.ToString()).Releases, Is.Empty);
        }

        [Test]
        public void NullReleasesIsAFormatError()
        {
            // Optional means absent, not null (schema.py rejects null too): no NullReferenceException later.
            var raw = Raw();
            raw["releases"] = JValue.CreateNull();
            Assert.That(Fails(raw).Message, Does.Contain("releases"));
        }

        [TestCase("interact", "requires")]
        [TestCase("use", "requires")]
        [TestCase("use", "outside_zones")]
        public void NullOptionalStepFieldIsAFormatError(string type, string field)
        {
            var raw = Raw();
            var (_, caseToken, _, step) = FirstStep(raw, type);
            step[field] = JValue.CreateNull();
            Assert.That(Fails(raw).Message, Does.Contain($"case {caseToken["id"]} step {step["id"]}").And.Contain(field));
        }

        private static JObject Raw() => JObject.Parse(File.ReadAllText(RepoData.CasesJson));

        private static PoolFormatException Fails(JObject raw) =>
            Assert.Throws<PoolFormatException>(() => PoolLoader.Load(raw.ToString()))!;

        [Test]
        public void UnknownStepTypeNamesCaseAndStep()
        {
            var raw = Raw();
            var step = (JObject)raw["cases"]![1]!["steps"]![2]!;
            step["type"] = "jump";
            var error = Fails(raw);
            Assert.That(error.Message, Does.Contain($"case {raw["cases"]![1]!["id"]} step {step["id"]}"));
            Assert.That(error.Message, Does.Contain("unknown step type 'jump'"));
            Assert.That(error.Message, Does.Contain("cases[1].steps[2]"));
        }

        [Test]
        public void MissingStepTypeFails()
        {
            var raw = Raw();
            ((JObject)raw["cases"]![0]!["steps"]![0]!).Remove("type");
            Assert.That(Fails(raw).Message, Does.Contain("missing step type"));
        }

        [TestCase("interact", "target")]
        [TestCase("interact", "done_text")]
        [TestCase("choose", "answer")]
        [TestCase("equip", "items")]
        [TestCase("use", "tool")]
        public void MissingRequiredStepFieldNamesCaseStepAndField(string type, string field)
        {
            var raw = Raw();
            var (caseIndex, caseToken, stepIndex, step) = FirstStep(raw, type);
            step.Remove(field);
            var error = Fails(raw);
            Assert.That(error.Message, Does.Contain($"case {caseToken["id"]} step {step["id"]} (cases[{caseIndex}].steps[{stepIndex}]"));
            Assert.That(error.Message, Does.Contain($"'{field}'"));
        }

        [Test]
        public void NullRequiredFieldFails()
        {
            var raw = Raw();
            var (_, _, _, step) = FirstStep(raw, "interact");
            step["target"] = null;
            Assert.That(Fails(raw).Message, Does.Contain("'target'").And.Contain("null"));
        }

        [Test]
        public void MissingRequiredCaseFieldNamesTheCase()
        {
            var raw = Raw();
            ((JObject)raw["emergencies"]![1]!).Remove("alarm");
            var error = Fails(raw);
            Assert.That(error.Message, Does.Contain($"emergency {raw["emergencies"]![1]!["id"]} (emergencies[1]"));
            Assert.That(error.Message, Does.Contain("'alarm'"));
        }

        [Test]
        public void UnknownFieldFailsLikeTheSchema()
        {
            var raw = Raw();
            var (_, caseToken, _, step) = FirstStep(raw, "equip");
            step["colour"] = "red";
            var error = Fails(raw);
            Assert.That(error.Message, Does.Contain($"case {caseToken["id"]} step {step["id"]}").And.Contain("colour"));
        }

        [Test]
        public void MissingTopLevelFieldFails()
        {
            var raw = Raw();
            raw.Remove("layout");
            Assert.That(Fails(raw).Message, Does.Contain("'layout'"));
        }

        [Test]
        public void MissingPassPercentFails()
        {
            // The export always writes the schema's default, so C# keeps no second copy of the pass mark.
            var raw = Raw();
            raw.Remove("pass_percent");
            Assert.That(Fails(raw).Message, Does.Contain("'pass_percent'"));
        }

        [Test]
        public void InvalidJsonAndMissingFileFail()
        {
            Assert.That(Assert.Throws<PoolFormatException>(() => PoolLoader.Load("{ not json"))!.Message,
                Does.Contain("not a valid JSON object"));
            Assert.That(Assert.Throws<PoolFormatException>(() => PoolLoader.LoadFile("no/such/cases.json"))!.Message,
                Does.Contain("cannot read pool file"));
        }

        private static (int, JObject, int, JObject) FirstStep(JObject raw, string type)
        {
            var cases = (JArray)raw["cases"]!;
            for (var c = 0; c < cases.Count; c++)
            {
                var steps = (JArray)cases[c]["steps"]!;
                for (var s = 0; s < steps.Count; s++)
                {
                    if ((string?)steps[s]["type"] == type)
                    {
                        return (c, (JObject)cases[c], s, (JObject)steps[s]);
                    }
                }
            }
            throw new InvalidOperationException($"no {type} step in the pool");
        }
    }
}
