#nullable enable

using System.Text.RegularExpressions;
using HvGame.Player;
using HvGame.Rules.Tests;
using HvGame.World;
using NUnit.Framework;

namespace HvGame.GodotTests
{
    /// <summary>
    /// T-535: what the code loads against what <c>quest/preset.cfg</c> keeps out of the headset's package. <c>scripts/godot_quest.py check-apk</c>
    /// compares the same filter with the finished package.
    /// </summary>
    public class QuestPackageTests
    {
        private static readonly string Godot = Path.Combine(RepoData.Root, "godot"), Web = Path.Combine(RepoData.Root, "web", "assets");

        private static List<Regex> LeftOut() => File.ReadAllLines(Path.Combine(Godot, "quest", "preset.cfg"))
            .Single(l => l.StartsWith("exclude_filter=", StringComparison.Ordinal))["exclude_filter=".Length..].Trim('"').Split(',')
            .Select(p => new Regex("^" + Regex.Escape(p.Trim()).Replace("\\*", ".*") + "$", RegexOptions.IgnoreCase)).ToList();

        private static HashSet<string> Loaded()
        {
            var pool = HvGame.Rules.PoolLoader.LoadFile(RepoData.CasesJson);
            var props = SitePlan.For(pool.Layout, pool.Layout.Slots.Take(5)).Props.Select(p => p.File).Append(WorkerBlend.File);
            return Surfaces.Files.Concat(props.Select(f => "assets/" + f)).ToHashSet();
        }

        private static IEnumerable<string> InTheProject()
        {
            foreach (var (folder, name) in new[] { "models", "props", "textures" }.Select(f => (Path.Combine(Web, f), "assets/" + f)).Append((Path.Combine(Godot, "textures"), "textures")))
            {
                foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(f => Path.GetExtension(f) is ".glb" or ".jpg" or ".png"))
                {
                    yield return $"{name}/{Path.GetRelativePath(folder, file).Replace('\\', '/')}";
                }
            }
        }

        [Test]
        public void EverythingTheGameLoadsIsInThePackage()
        {
            var (filter, there) = (LeftOut(), InTheProject().ToHashSet());
            Assert.That(Loaded(), Has.Count.GreaterThan(20));
            foreach (var file in Loaded())
            {
                Assert.That(there, Does.Contain(file));
                Assert.That(filter.Any(f => f.IsMatch(file)), Is.False, $"{file} is loaded, but godot/quest/preset.cfg leaves it out");
            }
        }

        [Test]
        public void WhatIsNeverLoadedStaysOut()
        {
            var (filter, loaded) = (LeftOut(), Loaded());
            var idle = InTheProject().Where(f => !loaded.Contains(f)).ToList();
            Assert.That(idle.Where(f => !filter.Any(p => p.IsMatch(f))), Is.Empty, "never loaded: add to exclude_filter in godot/quest/preset.cfg");
            Assert.That(idle, Has.Count.EqualTo(17));
        }
    }
}
