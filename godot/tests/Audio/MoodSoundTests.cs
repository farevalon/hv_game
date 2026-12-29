#nullable enable

using NUnit.Framework;
using System.Text;
using HvGame.Audio;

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
    public void EveryVoiceIsEquallyLoudToTheEarAndTenDecibelsBelowEveryWarning()
    {
        var clips = Mumbles.Select(i => Mumbling.Render(i)).Concat(Tunes.Select(i => MoodSounds.Hum(i))).ToList();
        TestContext.Out.WriteLine("factors to Ear: " + string.Join(" ", clips.Select(c => (MoodSounds.Ear / EarLevel.Loudest(c)).ToString("F4", System.Globalization.CultureInfo.InvariantCulture))));
        Assert.Multiple(() =>
        {
            Assert.That(clips.Select(EarLevel.Loudest), Is.All.EqualTo(MoodSounds.Ear).Within(3).Percent);
            Assert.That(Db(Beep, MoodSounds.Ear), Is.GreaterThan(9.5));
            Assert.That(clips.All(c => Math.Abs(c[0]) < 1e-4 && Math.Abs(c[^1]) < 1e-4), "no click at the ends");
        });
    }

    [Test]
    public void TheWeatherMakesRoomForTheVoice([Values("heavy_rain", "thunderstorm", "snow", "extreme_heat")] string weather, [Values(30, 60, 144)] int fps, [Values(0.0, 1.0)] double roof)
    {
        var dt = 1.0 / fps;
        var (voice, air) = (new MoodVoice(HvGame.Ui.WorkerMood.Grumpy, weather, new Random(4)), new WeatherAmbience(weather));
        var full = weather switch
        {
            "heavy_rain" => roof > 0 ? WeatherAmbience.RoofLevel : WeatherAmbience.RainLevel,
            _ => air.Level,
        };
        var (heard, last, steepest, from, back) = (0, 1.0, 0.0, -1.0, -1.0);
        for (var t = 0.0; t < 60; t += dt)
        {
            air.Tick(dt, false, roof, false, false, Array.Empty<(string, double)>(), voice.Coming); // as UiRoot: before the voice's own frame
            voice.Tick(dt, HvGame.Player.Hush.None);
            steepest = Math.Max(steepest, Math.Abs(Db(last, air.Share)));
            (from, back) = (from < 0 && air.Share < 1 ? t : from, heard > 0 && back < 0 && voice.Playing == null ? t : back);
            if (voice.Playing != null)
            {
                heard++;
                Assert.That(Db(MoodSounds.Ear, full * air.Share), Is.GreaterThan(2.9), "3 dB above the weather from his first sound on");
                if (weather != "thunderstorm" || full * air.Share < 0.01)
                {
                    var together = Math.Sqrt(Math.Pow(MoodSounds.Ear, 2) + Math.Pow(1.12 * full * air.Share, 2) + Math.Pow(WeatherAmbience.StepLevel, 2)); // rain is 1 dB louder in its loudest moment
                    Assert.That(Db(Beep, together), Is.GreaterThan(6), "with a step below every warning");
                }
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

    [Test]
    public void AWarningSilencesBothAtOnce()
    {
        var (voice, air) = (new MoodVoice(HvGame.Ui.WorkerMood.Grumpy, "heavy_rain", new Random(4)), new WeatherAmbience("heavy_rain"));
        void Frame(HvGame.Player.Hush hush)
        {
            air.Tick(1 / 60.0, false, 0, false, false, Array.Empty<(string, double)>(), voice.Coming);
            voice.Tick(1 / 60.0, hush);
        }
        while (voice.Playing == null)
        {
            Frame(HvGame.Player.Hush.None);
        }
        air.Heard("warning");
        for (var i = 0; i < 6; i++)
        {
            Frame(HvGame.Player.Hush.Warning);
        }
        Assert.That((voice.Playing, voice.Coming), Is.EqualTo(((int?)null, false)));
        for (var i = 0; i < 30; i++) // the weather's own way back from the dip adds nothing beside the warning
        {
            Frame(HvGame.Player.Hush.Warning);
            Assert.That(Db(Beep, WeatherAmbience.RainLevel * air.Share), Is.GreaterThan(15));
        }
    }

    [Test]
    public void ATuneIsTheSameEveryTime() => Assert.That(MoodSounds.Hum(1), Is.EqualTo(MoodSounds.Hum(1)));

    [TestCaseSource(nameof(Tunes))]
    public void ATuneIsHummedAtItsPitch(int index)
    {
        var tune = MoodSounds.Tunes[index];
        var clip = MoodSounds.Hum(index);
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
