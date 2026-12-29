#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HvGame.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HvGame.SceneData
{
    /// <summary>scene.json is unreadable or not as <see cref="SceneFile"/> describes it; the message names the place.</summary>
    public sealed class SceneFormatException : Exception
    {
        /// <summary>Create the exception.</summary>
        public SceneFormatException(string message, Exception? inner = null) : base(message, inner) { }
    }

    /// <summary>
    /// Reads scene.json. An unknown, missing, doubled or empty (null) field, a value of another kind or out of its range, or a name that
    /// points to nothing is an error that names its place. The export has checked the file with <c>src/hv_game/scene_data.py</c> before, which
    /// also checks what only that file's reader needs (looks, casualty, building).
    /// </summary>
    public static class SceneLoader
    {
        /// <summary>The structure this code reads (<c>SceneExport.Format</c>).</summary>
        public const int Format = 1;

        private static readonly JsonLoadSettings Reading = new JsonLoadSettings
        {
            DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error,
        };

        /// <summary>Read the text of scene.json.</summary>
        /// <exception cref="SceneFormatException">The text is not a scene this code can use.</exception>
        public static SceneFile Load(string json)
        {
            JObject root;
            try
            {
                root = JObject.Parse(json, Reading);
            }
            catch (JsonException error)
            {
                throw new SceneFormatException($"scene.json is not a JSON object: {error.Message}", error);
            }
            if (root["format"] is JValue { Type: JTokenType.Integer } format && format.ToString(CultureInfo.InvariantCulture) != Format.ToString(CultureInfo.InvariantCulture))
            {
                throw new SceneFormatException($"scene.json has the format {format}, this program reads {Format}");
            }
            if (root.Descendants().FirstOrDefault(t => t.Type == JTokenType.Null) is { } empty)
            {
                throw new SceneFormatException($"scene.json at {Place(root, empty.Path)}: null is not allowed");
            }
            if (SceneCheck.Value(root) is { } value)
            {
                throw new SceneFormatException($"scene.json at {Place(root, value.Path)}: {value.Problem}");
            }
            SceneFile scene;
            try
            {
                scene = root.ToObject<SceneFile>(Serializer())!;
            }
            catch (JsonException error)
            {
                var path = (error as JsonSerializationException)?.Path;
                throw new SceneFormatException($"scene.json at {Place(root, path)}: {error.Message}", error);
            }
            var problems = SceneCheck.Problems(scene).Take(10).ToList();
            return problems.Count == 0 ? scene : throw new SceneFormatException($"scene.json: {string.Join("; ", problems)}");
        }

        internal static JsonSerializer Serializer() => JsonSerializer.Create(new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Error,
            Converters = new List<JsonConverter> { new SceneValueConverter(), new SceneShapeConverter() },
        });

        /// <summary>The path with the names of what it goes through: <c>stations.victim.parts[3].size (Side #2)</c>.</summary>
        private static string Place(JObject root, string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "the top level";
            }
            var names = new List<string>();
            // The path of a missing or unknown field may name nothing in the file: start at the closest thing that exists.
            var token = Closest(root, path!);
            for (; token != null; token = token.Parent)
            {
                if (token is JObject thing && (thing["id"] ?? thing["name"] ?? thing["step"]) is JValue { Type: JTokenType.String } name)
                {
                    names.Insert(0, (string)name!);
                }
            }
            return names.Count == 0 ? path! : $"{path} ({string.Join(", ", names)})";
        }

        private static JToken? Closest(JObject root, string path)
        {
            for (var end = path.Length; end > 0; end = path.LastIndexOfAny(new[] { '.', '[' }, end - 1))
            {
                try
                {
                    if (root.SelectToken(path.Substring(0, end)) is { } token)
                    {
                        return token;
                    }
                }
                catch (JsonException)
                {
                    // half a bracket: go on with the shorter path
                }
            }
            return null;
        }
    }
}
