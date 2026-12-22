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
        /// The export is stopped after HVGAME_EXPORT_TIMEOUT_S seconds (default 300) with an error that says so.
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

        /// <summary>Environment variable with the export timeout in seconds.</summary>
        internal const string TimeoutVariable = "HVGAME_EXPORT_TIMEOUT_S";

        /// <summary>Default export timeout: generous, as the first <c>uv run</c> may create the environment.</summary>
        internal static readonly TimeSpan DefaultExportTimeout = TimeSpan.FromSeconds(300);

        /// <summary>The export timeout from the value of <see cref="TimeoutVariable"/>; empty means the default.</summary>
        /// <exception cref="InvalidOperationException">The value is not a positive whole number of seconds.</exception>
        internal static TimeSpan ExportTimeout(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return DefaultExportTimeout;
            }
            if (int.TryParse(value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var seconds)
                && seconds > 0 && seconds <= int.MaxValue / 1000)
            {
                return TimeSpan.FromSeconds(seconds);
            }
            throw new InvalidOperationException($"{TimeoutVariable} must be a positive whole number of seconds, not '{value}'");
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
                var timeout = ExportTimeout(Environment.GetEnvironmentVariable(TimeoutVariable));
                if (!process.WaitForExit((int)timeout.TotalMilliseconds))
                {
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch (InvalidOperationException)
                    {
                        // it exited between the timed wait and the kill
                    }
                    throw new InvalidOperationException(
                        $"uv run hv-game export did not finish within {timeout.TotalSeconds:0} s and was stopped. " +
                        $"Run `uv sync` and `uv run hv-game export` by hand to see why, set {TimeoutVariable} " +
                        "(seconds) for a slower machine, or set HVGAME_CASES_JSON to a pool exported beforehand.");
                }
                process.WaitForExit(); // the timed wait does not wait for the output events; this one does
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
