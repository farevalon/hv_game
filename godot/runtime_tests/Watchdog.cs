#nullable enable

using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using GdUnit4;

namespace HvGame.RuntimeTests
{
    /// <summary>
    /// Notes which test runs, until when it may run and where its last wait began, in the file <c>HVGAME_RUNNING_TEST</c>. <c>scripts/runtime_tests.py</c> reads it from outside,
    /// ends a test that runs too long and names it: a blocked main thread stops gdUnit4's own limits, and it can stop every other thread of .NET as well (T-545).
    /// </summary>
    internal static class Watchdog
    {
        /// <summary>A test without a time limit of its own, and what every test gets on top, seconds.</summary>
        public const int UsualS = 90, SpareS = 30;

        private static readonly string File = Environment.GetEnvironmentVariable("HVGAME_RUNNING_TEST") ?? "";
        private static MethodBase? _test;
        private static long _until;
        private static string _noted = "";

        /// <summary>A test does something at <paramref name="file"/>: which one it is comes from the call stack, as far as it is there (after a wait only the innermost method is).</summary>
        public static void Seen(string member, string file, int line)
        {
            if (File.Length == 0)
            {
                return;
            }
            var test = new StackTrace().GetFrames().Select(f => Original(f.GetMethod())).FirstOrDefault(m => m?.IsDefined(typeof(TestCaseAttribute), false) == true);
            if (test != null && test != _test)
            {
                (_test, _until) = (test, DateTimeOffset.UtcNow.ToUnixTimeSeconds() + (long)LimitOf(test));
            }
            var note = $"{_until}\n{_test?.DeclaringType?.Name}.{_test?.Name}\n{System.IO.Path.GetFileName(file)}:{line} ({member})\n";
            if (_test != null && note != _noted)
            {
                System.IO.File.WriteAllText(File, _noted = note);
            }
        }

        /// <summary>All cases of a test together.</summary>
        public static double LimitOf(MethodBase test) =>
            SpareS + test.GetCustomAttributes<TestCaseAttribute>(false).Sum(c => c.Timeout > 0 ? c.Timeout / 1000.0 : UsualS);

        // An async method runs as MoveNext of a nested type that the method's attribute names.
        private static MethodBase? Original(MethodBase? method) =>
            method?.Name == "MoveNext" && method.DeclaringType is { DeclaringType: { } owner } machine
                ? owner.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                    .FirstOrDefault(m => m.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType is { } type && (type == machine || machine.IsGenericType && type == machine.GetGenericTypeDefinition()))
                : method;
    }
}
