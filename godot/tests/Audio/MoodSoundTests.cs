#nullable enable

using NUnit.Framework;
using System.Text;
using HvGame.Audio;
using HvGame.Player;
using HvGame.Rules;
using HvGame.Run;
using HvGame.Ui;

namespace HvGame.GodotTests;

/// <summary>The worker's mumbling and humming (T-470): level, length, rhythm, and that no two are the same.</summary>
public class MoodSoundTests
{
    private const int Rate = SoundSynth.SampleRate;

    private static IEnumerable<int> Mumbles => Enumerable.Range(0, Mumbling.Count);

    private static IEnumerable<int> Tunes => Enumerable.Range(0, MoodSounds.Tunes.Count);

    private static double Rms(IEnumerable<float> data) => Math.Sqrt(data.Average(v => (double)v * v));

    private static double Db(double a, double b) => 20 * Math.Log10(a / b);

    private static readonly double Beep = SoundBank.Names.Where(n => n is "warning" or "violation" or "siren" or "zap").Min(n => EarLevel.Loudest(SoundBank.Render(n)));

    [Test]
    public void EveryVoiceIsEquallyLoudToTheEarAndBelowEveryWarning([Values] bool mask)
    {
        var clips = Mumbles.Select(i => Mumbling.Render(i, mask: mask)).Concat(Tunes.Select(i => MoodSounds.Hum(i, mask: mask))).ToList();
        TestContext.Out.WriteLine("factors to Ear: " + string.Join(" ", clips.Select(c => (MoodSounds.Ear / EarLevel.Loudest(c)).ToString("F4", System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Multiple(() =>
        {
            Assert.That(clips.Select(EarLevel.Loudest), Is.All.EqualTo(MoodSounds.Ear).Within(3).Percent);
            Assert.That(Db(Beep, MoodSounds.Ear), Is.GreaterThan(3), "a warning wins because he breaks off, see below; it is louder all the same");
            Assert.That(Db(MoodSounds.Ear, WeatherAmbience.StepLevel), Is.GreaterThan(3), "louder than his own steps");
            Assert.That(clips.All(c => Math.Abs(c[0]) < 1e-4 && Math.Abs(c[^1]) < 1e-4), "no click at the ends");
        });
    }

    [Test]
    public void TheWeatherMakesRoomForTheVoice([Values("heavy_rain", "thunderstorm", "snow", "extreme_heat", "volcanic_ash")] string weather, [Values(30, 60, 144)] int fps, [Values(0.0, 1.0)] double roof)
    {
        var dt = 1.0 / fps;
        var (voice, air) = (new MoodVoice(WorkerMood.Grumpy, weather, new Random(4)), new WeatherAmbience(weather));
        var full = weather switch
        {
            "heavy_rain" => roof > 0 ? WeatherAmbience.RoofLevel : WeatherAmbience.RainLevel,
            _ => air.Level,
        };
        var (heard, last, steepest, from, back) = (0, 1.0, 0.0, -1.0, -1.0);
        for (var t = 0.0; t < 60; t += dt)
        {
            air.Tick(dt, false, roof, false, false, Array.Empty<(string, double)>(), voice.Coming, weather == "thunderstorm" ? 1 : 0); // as UiRoot: before the voice's own frame; the storm's loops are silent in all other weather
            voice.Tick(dt, Hush.None);
            steepest = Math.Max(steepest, Math.Abs(Db(last, air.Share)));
            (from, back) = (from < 0 && air.Share < 1 ? t : from, voice.Playing != null ? -1 : heard > 0 && back < 0 ? t : back); // back: the end of the last sound
            if (voice.Playing != null)
            {
                heard++;
                Assert.That(Db(MoodSounds.Ear, full * air.Share), Is.GreaterThan(9), "9 dB above the weather from his first sound on");
                var together = Math.Sqrt(Math.Pow(MoodSounds.Ear, 2) + Math.Pow(1.12 * full * air.Share, 2) + Math.Pow(WeatherAmbience.StepLevel, 2)); // rain is 1 dB louder in its loudest moment
                Assert.That(Db(Beep, together), Is.GreaterThan(1.5), "with a step below every warning, even before he breaks off");
            }
            else if (back >= 0 && t > back + WeatherAmbience.BackS + 3 * dt && !voice.Coming)
            {
                Assert.That(air.Share, Is.EqualTo(1).Within(1e-6), "all of it is back");
            }
            last = air.Share;
        }
        Assert.That(heard, Is.GreaterThan(fps), "he is heard");
        Assert.That(steepest * fps, Is.LessThan(110), "softly, dB a second");
        TestContext.Out.WriteLine($"{weather}, roof {roof}: dips at {from:0.00} s, {steepest * fps:0} dB a second");
    }

    /// <summary>
    /// The beep of a warning lasts 0.1 s and fades from its first sample, so giving way comes too late for it: what counts is its first 20 ms, against
    /// everything at its loudest at the same time, before anything gives way. The weather has already dipped for the voice. The limit is 2.5 dB(A), because
    /// the worst case was measured as 2.99: mumble 2 through the mask, with a step on paving. The levels were accepted by ear. Rungs of a ladder are left
    /// out: he is silent on a ladder.
    /// </summary>
    [Test]
    public void TheShortBeepIsLouderThanVoiceWeatherAndStepTogether([Values] bool mask)
    {
        var beep = EarLevel.Moment(SoundBank.Render("warning"));
        var voice = Mumbles.Select(i => Mumbling.Render(i, mask: mask)).Concat(Tunes.Select(i => MoodSounds.Hum(i, mask: mask))).Max(EarLevel.LoudestMoment);
        var step = StepSounds.Grounds.Where(g => g != StepSounds.Ladder).Max(g => Enumerable.Range(0, StepSounds.Variants).Max(v => StepSounds.Gain(g) * EarLevel.LoudestMoment(StepSounds.Render(g, v))));
        var skies = mask ? new[] { AshSounds.Air() } : new[] { WeatherSounds.Rain, WeatherSounds.Roof, WeatherSounds.SnowWind, WeatherSounds.DryWind }
            .Select(l => WeatherSounds.Render(l)).Append(StormSounds.Wind()).Append(StormSounds.Rain()).ToArray();
        foreach (var sky in skies)
        {
            var weather = WeatherAmbience.VoiceShare * MoodSounds.Ear * EarLevel.LoudestMoment(sky) / EarLevel.Steady(sky);
            var over = Db(beep, Math.Sqrt(voice * voice + weather * weather + step * step));
            TestContext.Out.WriteLine($"beep {beep:0.0000}, voice {voice:0.0000}, weather {weather:0.0000}, step {step:0.0000}: {over:0.0} dB(A) over them");
            Assert.That(over, Is.GreaterThan(2.5));
        }
    }

    [Test]
    public void AWarningWinsBecauseHeBreaksOffInItsFirstFrame([Values("heavy_rain", "volcanic_ash")] string weather, [Values(30, 60, 144)] int fps)
    {
        var game = RunPlan.ForSeed(TestRuns.Pool, 1, "v2.0", Selection.RunWeather(TestRuns.Pool, 1, weather)).Game;
        using var run = new MoodRun(game, WorkerMood.Grumpy, new Random(4));
        var (voice, air, dt) = (run.Voice, new WeatherAmbience(weather), 1.0 / fps);
        void Frame() // as UiRoot
        {
            air.Tick(dt, false, 0, false, false, Array.Empty<(string, double)>(), voice.Coming);
            run.Speak(game.Start.X, game.Start.Z, false, dt);
        }
        for (var i = 0; i < 20 * fps && voice.Playing == null; i++)
        {
            Frame();
        }
        Assert.That(voice.Level, Is.EqualTo(1), "he speaks");
        var part = game.LiveParts().First();
        var sounds = new List<string>();
        game.On("sound", e => sounds.Add((string)e.Args[0]!));
        game.NoPpe(part, game.Pool.Voltages[part.Voltage]);
        Assert.That(sounds, Is.EqualTo(new[] { "violation" }), "two tones of 0.35 s, the second from 0.18 s on: long enough for giving way to help");
        air.Heard("violation");
        var tones = SoundBank.Render("violation");
        for (var t = 0.0; t < MoodCalm.AfterWarningS - dt; t += dt) // t: since the sound's first sample
        {
            Frame();
            var (said, sky) = (MoodSounds.Ear * voice.Level, 1.12 * air.Level * air.Share);
            var step = WeatherAmbience.StepLevel * air.StepShare;
            Assert.That(voice.Level, Is.LessThan(1), $"{t:0.000} s: he breaks off in the warning's own frame");
            if (t >= MoodVoice.BreakS)
            {
                Assert.That((voice.Playing, voice.Coming), Is.EqualTo(((int?)null, false)), $"silent at {t:0.000} s");
            }
            if (t is < 0.08 or (>= 0.18 and < 0.26)) // the first 0.08 s of each tone: after that it has faded by 15 dB itself
            {
                Assert.That(Db(EarLevel.Moment(tones, t), Math.Sqrt(said * said + sky * sky + step * step)), Is.GreaterThan(6), $"the warning wins at {t:0.000} s");
            }
        }
    }

    [Test]
    public void ATuneIsTheSameEveryTime() => Assert.That(MoodSounds.Hum(1), Is.EqualTo(MoodSounds.Hum(1)));

    [Test]
    public void TheMaskTakesTheHighPartAwayAndNothingElse([Values(WorkerMood.Grumpy, WorkerMood.Cheerful)] WorkerMood mood)
    {
        double High(float[] clip) // steep, or the loud deep notes leak in
        {
            var steep = new[] { 0.51, 0.6, 0.9, 2.56 }.Select(q => SoundSynth.Biquad.HighPass(1000, q, Rate)).ToArray();
            return Rms(clip.Select(v => (float)steep.Aggregate((double)v, (x, f) => f.Process(x))));
        }
        foreach (var i in mood == WorkerMood.Grumpy ? Mumbles : Tunes)
        {
            var (plain, masked) = (MoodVoice.Render(mood, i), MoodVoice.Render(mood, i, mask: true));
            Assert.That(masked, Has.Length.EqualTo(plain.Length), "the same melody and rhythm");
            Assert.That(Db(High(plain), High(masked)), Is.GreaterThan(8), $"{mood} {i + 1}: dB less above 1 kHz");
            double Slow(int from) => Rms(plain.Skip(from).Take(Rate / 10)) - Rms(masked.Skip(from).Take(Rate / 10));
            Assert.That(Enumerable.Range(0, plain.Length / (Rate / 10)).Max(k => Math.Abs(Slow(k * Rate / 10))), Is.LessThan(0.25 * plain.Max()), $"{mood} {i + 1}: rises and falls alike");
        }
    }

    [Test]
    public void ATuneIsHummedAtItsPitch([ValueSource(nameof(Tunes))] int index, [Values] bool mask)
    {
        var tune = MoodSounds.Tunes[index];
        var clip = MoodSounds.Hum(index, mask: mask);
        var last = tune[^1];
        var end = tune.Sum(n => n.Beats) * MoodSounds.BeatS;
        var tail = clip.Skip((int)((end - last.Beats * MoodSounds.BeatS + 0.1) * Rate)).Take((int)(0.4 * Rate)).ToArray();
        double Power(double hertz)
        {
            double re = 0, im = 0;
            for (var i = 0; i < tail.Length; i++)
            {
                re += tail[i] * Math.Cos(2 * Math.PI * hertz * i / Rate);
                im += tail[i] * Math.Sin(2 * Math.PI * hertz * i / Rate);
            }
            return re * re + im * im;
        }
        Assert.Multiple(() =>
        {
            Assert.That((double)clip.Length / Rate, Is.InRange(2, 3.5), "seconds");
            Assert.That(Enumerable.Range(0, 13).MaxBy(s => Power(MoodSounds.Hertz(s))), Is.EqualTo(last.Step));
        });
    }

    /// <summary>Writes the sounds as WAV files into the folder HVGAME_MOOD_WAV, to be judged by ear; not a test.</summary>
    [Test]
    public void WriteWavFiles()
    {
        if (Environment.GetEnvironmentVariable("HVGAME_MOOD_WAV") is not { Length: > 0 } folder)
        {
            Assert.Ignore("only with HVGAME_MOOD_WAV");
            return;
        }
        Directory.CreateDirectory(folder);
        void Save(string name, float[] data, double gain) => Wav(Path.Combine(folder, name + ".wav"), data, gain);
        const double ear = 10; // the game's level is very low on its own: these are for judging the voice
        var rain = StormSounds.Rain();
        var level = WeatherAmbience.RainLevel / EarLevel.Steady(rain); // how loud the weather "heavy rain" is
        rain = rain.Select(v => (float)(v * level)).ToArray();
        float[] Mixed(float[] voice)
        {
            var (air, ducked) = (new WeatherAmbience("heavy_rain"), new float[8 * Rate]);
            for (var i = 0; i < ducked.Length; i++)
            {
                if (i % (Rate / 100) == 0)
                {
                    var t = (double)i / Rate;
                    if (t is >= 5.5 and < 5.51)
                    {
                        air.Heard("warning");
                    }
                    air.Tick(0.01, false, 0, false, false, Array.Empty<(string, double)>(), t > 1 - MoodVoice.LeadS && t < 1 + (double)voice.Length / Rate);
                }
                ducked[i] = (float)(rain[i % rain.Length] * air.Share);
            }
            return SoundSynth.Mix(8, Rate, (ducked, 0), (voice, 1), (SoundBank.Render("warning"), 5.5));
        }
        foreach (var i in Mumbles)
        {
            Save($"mumble-{i + 1}", Mumbling.Render(i), ear);
            Save($"mix-mumble-{i + 1}-rain-warning-game-level", Mixed(Mumbling.Render(i)), 1);
        }
        foreach (var i in Tunes)
        {
            Save($"tune-{i + 1}", MoodSounds.Hum(i), ear);
            Save($"mix-tune-{i + 1}-rain-warning-game-level", Mixed(MoodSounds.Hum(i)), 1);
        }
    }

    private static void Wav(string file, float[] data, double gain)
    {
        using var w = new BinaryWriter(File.Create(file));
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + 2 * data.Length);
        w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(Rate);
        w.Write(2 * Rate);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(2 * data.Length);
        foreach (var v in data)
        {
            w.Write((short)(Math.Clamp(v * gain, -1, 1) * short.MaxValue));
        }
    }
}
