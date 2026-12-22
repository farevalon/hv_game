#nullable enable

using System;
using System.IO;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HvGame.Rules
{
    /// <summary>The pool JSON is unreadable or does not match the schema; the message names the case and step.</summary>
    public sealed class PoolFormatException : Exception
    {
        /// <summary>Create the exception.</summary>
        public PoolFormatException(string message, Exception? inner = null) : base(message, inner) { }
    }

    /// <summary>Loads the pool as exported to <c>web/data/cases.json</c> (<c>uv run hv-game export</c>).</summary>
    public static class PoolLoader
    {
        private static readonly Regex Location = new Regex(@"^(cases|emergencies)\[(\d+)\](?:\.steps\[(\d+)\])?");

        private static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            // Strict like schema.py (extra="forbid"): a field C# does not know means the contract changed.
            MissingMemberHandling = MissingMemberHandling.Error,
            FloatParseHandling = FloatParseHandling.Double,
        };

        /// <summary>Read and parse a pool file.</summary>
        /// <exception cref="PoolFormatException">The file cannot be read or does not match the schema.</exception>
        public static Pool LoadFile(string path)
        {
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                throw new PoolFormatException($"cannot read pool file {path}: {error.Message}", error);
            }
            return Load(json);
        }

        /// <summary>Parse the pool JSON.</summary>
        /// <exception cref="PoolFormatException">The JSON is invalid or does not match the schema.</exception>
        public static Pool Load(string json)
        {
            JObject root;
            try
            {
                root = JObject.Parse(json);
            }
            catch (JsonReaderException error)
            {
                throw new PoolFormatException($"pool JSON is not a valid JSON object: {error.Message}", error);
            }
            try
            {
                var pool = root.ToObject<Pool>(JsonSerializer.Create(Settings));
                return pool ?? throw new PoolFormatException("pool JSON is empty");
            }
            catch (JsonException error)
            {
                var path = error is JsonSerializationException serialization ? serialization.Path : null;
                throw new PoolFormatException($"pool JSON is invalid at {Describe(root, path)}: {error.Message}", error);
            }
        }

        // "cases[1].steps[2].target" -> "case C02 step c02-earth (cases[1].steps[2].target)".
        private static string Describe(JObject root, string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "the top level";
            }
            var match = Location.Match(path);
            if (!match.Success)
            {
                return path!;
            }
            var list = match.Groups[1].Value;
            var caseToken = root[list]?[int.Parse(match.Groups[2].Value)];
            var where = $"{(list == "cases" ? "case" : "emergency")} {IdOf(caseToken, $"#{match.Groups[2].Value}")}";
            if (match.Groups[3].Success)
            {
                var stepToken = caseToken?["steps"]?[int.Parse(match.Groups[3].Value)];
                where += $" step {IdOf(stepToken, $"#{match.Groups[3].Value}")}";
            }
            return $"{where} ({path})";
        }

        private static string IdOf(JToken? token, string fallback) =>
            token is JObject obj && obj["id"]?.Type == JTokenType.String ? (string)obj["id"]! : fallback;
    }
}
