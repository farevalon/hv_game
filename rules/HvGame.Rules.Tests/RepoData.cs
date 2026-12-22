using System.Diagnostics;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    /// <summary>The exported pool for the tests: a fresh export of cases/pool.yaml, made once per test run.</summary>
    internal static class RepoData
    {
        private static string? _casesJson;

        /// <summary>Repository root: the first parent folder that holds cases/pool.yaml.</summary>
        public static string Root
        {
            get
            {
                var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "cases", "pool.yaml")))
                {
                    dir = dir.Parent;
                }
                return dir?.FullName ?? throw new InvalidOperationException("repository root (cases/pool.yaml) not found");
            }
        }

        /// <summary>Path of the exported pool JSON.</summary>
        /// <remarks>
        /// HVGAME_CASES_JSON names a file exported beforehand (CI). Otherwise the pool is exported with
        /// <c>uv run hv-game export</c> into rules/.build/cases.json; without uv, web/data/cases.json is used if present.
        /// </remarks>
        public static string CasesJson => _casesJson ??= FindOrExport();

        /// <summary>The loaded pool.</summary>
        public static Pool Pool => PoolLoader.LoadFile(CasesJson);

        private static string FindOrExport()
        {
            var given = Environment.GetEnvironmentVariable("HVGAME_CASES_JSON");
            if (!string.IsNullOrEmpty(given))
            {
                return given;
            }
            var output = Path.Combine(Root, "rules", ".build", "cases.json");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            if (TryExport(output))
            {
                return output;
            }
            var web = Path.Combine(Root, "web", "data", "cases.json");
            if (File.Exists(web))
            {
                return web;
            }
            throw new InvalidOperationException(
                "no exported pool: install uv, or run `uv run hv-game export`, or set HVGAME_CASES_JSON");
        }

        private static bool TryExport(string output)
        {
            try
            {
                var start = new ProcessStartInfo("uv", $"run hv-game export --out \"{output}\"")
                {
                    WorkingDirectory = Root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                };
                using var process = Process.Start(start)!;
                process.StandardOutput.ReadToEnd();
                var error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"uv run hv-game export failed: {error}");
                }
                return true;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false; // uv is not installed
            }
        }
    }
}
