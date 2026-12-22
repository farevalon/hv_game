using System.Diagnostics;
using System.Text;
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
                // Both pipes are drained by events at the same time: reading one to the end first can deadlock when
                // the other fills its buffer (e.g. a long uv error on stderr).
                var errors = new StringBuilder();
                using var process = new Process { StartInfo = start };
                process.OutputDataReceived += (_, _) => { };
                process.ErrorDataReceived += (_, e) =>
                {
                    if (e.Data != null)
                    {
                        lock (errors)
                        {
                            errors.AppendLine(e.Data);
                        }
                    }
                };
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                process.WaitForExit(); // without a timeout it also waits until both pipes are drained
                if (process.ExitCode != 0)
                {
                    throw new InvalidOperationException($"uv run hv-game export failed: {errors}");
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
