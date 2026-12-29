#nullable enable

using HvGame.Audio;
using NUnit.Framework;

namespace HvGame.GodotTests;

/// <summary>The second set of mumbles (T-470): the melody of English without a word in it.</summary>
public class MumblingTests
{
    private const int Rate = SoundSynth.SampleRate;

    private static IEnumerable<int> All => Enumerable.Range(0, Mumbling.Count);

    // Words as Mumbling.Plain spells them (every dull vowel is u), collected apart from the list in the code: everyday English, then rude
    // English, German and Spanish ones as far as such sounds could make them.
    private const string English = "run gun bun won:wun done:dun none:nun rum gum mum dumb:dum numb:num drum:drum bug mug rug dug rub mud good:gud would:wud wood:wud " +
        "number:numbur under:undur wonder:wundur burger:burgur murder:murdur burn learn:lurn girl:gurl word:wurd world:wurld bird:burd worm:wurm her:hur were:wur " +
        "on no go don gone:gon god dog log nod mom doll:dol long:lon wrong:ron moral:morul body:bodi bin win dinner:dinur winner:winur minor:minur middle:midul will:wil bill:bil mill:mil " +
        "big dig did lid rid limb:lim rim dim billy:bili really:rili woman:wumun wool:wul bull:bul pull:pul dull:dul lull:lul love:luv running:runin nothing:nothin";
    private const string Rude = "bugger:bugur bum bummer:bumur dumb:dum dummy:dumi goddamn:godum god nigger:nigur nigga:nigu bloody:blud bimbo:bimbo moron:moron gob dildo:dildo wog " +
        "dumm:dum dummkopf:dumkop depp hund:hund mull:mul blöd:blud drug wurm bulle:bulu muli:muli luder:ludur dreck lump:lump " +
        "mula:mulu burro:buru boludo:bolud gil negro:nigru mierda:mird bobo:bobo mono:mono guarro:guaro gilí:gili ladilla:ladil";

    private static IEnumerable<string> Words(string list) => list.Split(' ').Select(w => w.Split(':')[^1]);

    [TestCaseSource(nameof(All))]
    public void ItHasNoWordInIt(int index)
    {
        var plan = Mumbling.Plan(index);
        var groups = new List<List<Mumbling.Syllable>>();
        foreach (var s in plan)
        {
            if (s.AfterPause || groups.Count == 0)
            {
                groups.Add(new());
            }
            groups[^1].Add(s);
        }
        TestContext.Out.WriteLine(Mumbling.Spelling(index));
        Assert.Multiple(() =>
        {
            foreach (var text in groups.Select(Mumbling.Plain).Append(Mumbling.Plain(plan)))
            {
                Assert.That(Words(English).Concat(Words(Rude)).Where(text.Contains), Is.Empty, text);
            }
        });
    }

    [TestCaseSource(nameof(All))]
    public void ItHasTheMelodyOfEnglish(int index)
    {
        var plan = Mumbling.Plan(index);
        var clip = Mumbling.Render(index);
        Assert.Multiple(() =>
        {
            Assert.That((double)clip.Length / Rate, Is.InRange(1, 2.5), "seconds");
            Assert.That(plan.Zip(plan.Skip(1)).All(p => p.Second.AfterPause || p.First.Strong != p.Second.Strong), "strong and weak in turn");
            Assert.That(plan.All(s => s.Strong || s.Vowel == 'e'), "the weak ones are dull");
            Assert.That(plan.Count(s => s.AfterPause), Is.InRange(1, 2));
            Assert.That(clip.Chunk(Rate / 20).Where(c => c.Length == Rate / 20).Max(c => Math.Sqrt(c.Average(v => (double)v * v))), Is.EqualTo(MoodSounds.Loudest).Within(4e-4));
            Assert.That(clip.Zip(clip.Skip(1), (a, b) => Math.Abs(a - b)).Max(), Is.LessThan(0.02), "no click");
        });
    }

    [Test]
    public void EachIsDifferentAndSomeRise()
    {
        Assert.Multiple(() =>
        {
            Assert.That(All.Select(Mumbling.Spelling).Distinct().Count(), Is.EqualTo(Mumbling.Count).And.EqualTo(8));
            Assert.That(All.Count(Mumbling.Rises), Is.EqualTo(2));
            Assert.That(Mumbling.Render(2), Is.EqualTo(Mumbling.Render(2)));
        });
    }
}
