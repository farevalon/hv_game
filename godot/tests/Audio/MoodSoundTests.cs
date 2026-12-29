#nullable enable

using NUnit.Framework;
using System.Text;
using HvGame.Audio;

namespace HvGame.GodotTests;

/// <summary>The worker's mumbling and humming (T-470): level, length, rhythm, and that no two are the same.</summary>
public class MoodSoundTests
{
    private const int Rate = SoundSynth.SampleRate;

    private static IEnumerable<int> Mumbles => Enumerable.Range(0, MoodSounds.Mumbles);

    private static IEnumerable<int> Tunes => Enumerable.Range(0, MoodSounds.Tunes.Count);

    private static double Rms(IEnumerable<float> data) => Math.Sqrt(data.Average(v => (double)v * v));

    /// <summary>The loudest twentieth of a second.</summary>
    private static double Loud(float[] data) => data.Chunk(Rate / 20).Where(c => c.Length == Rate / 20).Max(Rms);

    [Test]
    public void EveryVoiceIsQuieterThanEveryWarning()
    {
        var clips = Mumbles.Select(i => MoodSounds.Mumble(i)).Concat(Tunes.Select(i => MoodSounds.Hum(i))).ToList();
        var warnings = new[] { "warning", "violation", "siren", "zap" }.Select(n => SoundBank.Render(n)).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(clips.Select(Loud), Is.All.EqualTo(MoodSounds.Loudest).Within(3e-4));
            const double beep = 0.031; // the quietest warning, see WeatherAmbience.RainLevel
            var withRain = Math.Sqrt(MoodSounds.Loudest * MoodSounds.Loudest + WeatherAmbience.RainLevel * WeatherAmbience.RainLevel);
            Assert.That(20 * Math.Log10(beep / withRain), Is.GreaterThan(4), "voice and steady rain together stay below it");
            Assert.That(MoodSounds.Loudest, Is.GreaterThan(WeatherAmbience.RainLevel), "and he is heard in the rain");
            Assert.That(clips.Max(Loud), Is.LessThan(warnings.Min(Loud) / 2), "6 dB");
            Assert.That(clips.Max(SoundSynth.Peak), Is.LessThan(warnings.Min(SoundSynth.Peak)));
            Assert.That(clips.All(c => Math.Abs(c[0]) < 1e-4 && Math.Abs(c[^1]) < 1e-4), "no click at the ends");
        });
    }

    [TestCaseSource(nameof(Mumbles))]
    public void AMumbleHasTheRhythmOfSpeech(int index)
    {
        var plan = MoodSounds.Plan(index);
        var clip = MoodSounds.Mumble(index);
        var rests = plan.Zip(plan.Skip(1), (a, b) => b.At - a.End).ToList();
        Assert.Multiple(() =>
        {
            Assert.That((double)clip.Length / Rate, Is.InRange(1, 2.5), "seconds");
            Assert.That(plan.Count(s => s.Strength >= 1), Is.EqualTo(rests.Count(r => r > 0.1) + 1), "one strong syllable in each burst");
            Assert.That(plan[^1].Length, Is.EqualTo(plan.Max(s => s.Length)), "the end trails off");
            Assert.That(plan[^1].To, Is.EqualTo(plan.Min(s => s.To)), "and falls");
            Assert.That(plan.Count / (plan[^1].End - plan[0].At), Is.InRange(3, 8), "syllables a second");
            var strong = plan.First(s => s.Strength >= 1);
            var rest = plan[rests.FindIndex(r => r > 0.1)].End;
            double At(double t, double s) => Rms(clip.Skip((int)(t * Rate)).Take((int)(s * Rate)));
            Assert.That(At(strong.At + 0.05, 0.08), Is.GreaterThan(5 * At(rest + 0.05, 0.05)), "a rest is heard as one");
        });
    }

    [Test]
    public void NoTwoAreTheSameAndEachIsTheSameEveryTime()
    {
        Assert.Multiple(() =>
        {
            Assert.That(Mumbles.Select(i => string.Join(' ', MoodSounds.Plan(i).Select(s => $"{s.From:F1}"))).Distinct().Count(), Is.EqualTo(MoodSounds.Mumbles).And.AtLeast(6));
            Assert.That(MoodSounds.Mumble(3), Is.EqualTo(MoodSounds.Mumble(3)));
            Assert.That(MoodSounds.Hum(1), Is.EqualTo(MoodSounds.Hum(1)));
        });
    }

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
        Directory.CreateDirectory(Path.Combine(folder, "..", "wav-b"));
        void Save(string name, float[] data, double gain) => Wav(Path.Combine(folder, name + ".wav"), data, gain);
        const double ear = 10; // the game's level is very low on its own: these are for judging the voice
        var rain = StormSounds.Rain();
        var level = 0.012 / Rms(rain); // how loud the weather "heavy rain" is
        rain = rain.Select(v => (float)(v * level)).ToArray();
        float[] Mixed(float[] voice) => SoundSynth.Mix(8, Rate, (rain, 0), (rain, StormSounds.RainS), (voice, 1), (SoundBank.Render("warning"), 5.5));
        foreach (var i in Mumbles)
        {
            Save($"mumble-{i + 1}", MoodSounds.Mumble(i), ear);
            Save($"mix-mumble-{i + 1}-rain-warning-game-level", Mixed(MoodSounds.Mumble(i)), 1);
        }
        foreach (var i in Tunes)
        {
            Save($"tune-{i + 1}", MoodSounds.Hum(i), ear);
            Save($"mix-tune-{i + 1}-rain-warning-game-level", Mixed(MoodSounds.Hum(i)), 1);
        }
        for (var i = 0; i < Mumbling.Count; i++)
        {
            var second = Path.Combine("..", "wav-b", $"mumble-b-{i + 1}");
            Save(second, Mumbling.Render(i), ear);
            Save(Path.Combine("..", "wav-b", $"mix-mumble-b-{i + 1}-rain-warning-game-level"), Mixed(Mumbling.Render(i)), 1);
        }
        Save("mumble-1-through-mask", MoodSounds.Mumble(0, mask: true), ear);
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
