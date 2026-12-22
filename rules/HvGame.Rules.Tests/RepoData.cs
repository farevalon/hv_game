using System.Diagnostics;
using System.Text;
using NUnit.Framework;

namespace HvGame.Rules.Tests
{
    /// <summary>The exported pool for the tests: a fresh export of cases/pool.yaml, made once per test run.</summary>
    internal static class RepoData
    {
        // A failed export is cached too (Lazy keeps the exception): later tests fail at once with the same error
        // instead of exporting (and maybe waiting for the timeout) again.
        private static readonly Lazy<string> _casesJson = Cached(FindOrExport);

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
        public static string CasesJson => _casesJson.Value;

        /// <summary>A value made once by <paramref name="make"/>; an exception it throws is cached and rethrown.</summary>
        internal static Lazy<string> Cached(Func<string> make) =>
            new Lazy<string>(make, System.Threading.LazyThreadSafetyMode.ExecutionAndPublication);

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
            if (TryExport(output, Environment.GetEnvironmentVariable(TimeoutVariable)))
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

        /// <summary>
        /// Export the pool to <paramref name="output"/> with <c>uv run hv-game export</c>; false only if
        /// <paramref name="fileName"/> (uv) cannot be started. A bad timeout value is an error before anything starts.
        /// </summary>
        internal static bool TryExport(string output, string? timeoutValue, string fileName = "uv")
        {
            var timeout = ExportTimeout(timeoutValue);
            var start = new ProcessStartInfo(fileName, $"run hv-game export --out \"{output}\"")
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
            try
            {
                process.Start();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false; // uv is not installed (only a failed start means that)
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (!process.WaitForExit((int)timeout.TotalMilliseconds))
            {
                throw StopAfterTimeout(() => process.Kill(entireProcessTree: true), timeout);
            }
            process.WaitForExit(); // the timed wait does not wait for the output events; this one does
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"uv run hv-game export failed: {errors}");
            }
            return true;
        }

        /// <summary>
        /// Stop a timed-out export with <paramref name="kill"/> and return the timeout error to throw. A failing kill
        /// never hides the timeout: its exception is named in the message and kept as the inner exception.
        /// </summary>
        internal static InvalidOperationException StopAfterTimeout(Action kill, TimeSpan timeout)
        {
            var message =
                $"uv run hv-game export did not finish within {timeout.TotalSeconds:0} s and was stopped. " +
                $"Run `uv sync` and `uv run hv-game export` by hand to see why, set {TimeoutVariable} " +
                "(seconds) for a slower machine, or set HVGAME_CASES_JSON to a pool exported beforehand.";
            try
            {
                kill();
            }
            catch (InvalidOperationException)
            {
                // it exited between the timed wait and the kill
            }
            catch (Exception e)
            {
                return new InvalidOperationException(
                    message.Replace("and was stopped.", $"and could not be stopped ({e.GetType().Name}: {e.Message})."), e);
            }
            return new InvalidOperationException(message);
        }
    }
}
