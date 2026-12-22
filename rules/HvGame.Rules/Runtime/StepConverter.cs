#nullable enable

using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HvGame.Rules
{
    /// <summary>Reads a <see cref="Step"/> as the class its <c>type</c> field names; an unknown type fails.</summary>
    [Preserve]
    public sealed class StepConverter : JsonConverter
    {
        /// <summary>The step types of schema.py, by their <c>type</c> value.</summary>
        public static readonly string[] Types = { "choose", "equip", "interact", "use" };

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override bool CanConvert(Type objectType) => objectType == typeof(Step);

        /// <inheritdoc />
        public override object? ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            var path = reader.Path;
            if (reader.TokenType != JsonToken.StartObject)
            {
                throw Error($"a step must be an object, got {reader.TokenType}", path);
            }
            var json = JObject.Load(reader);
            var type = json["type"]?.Type == JTokenType.String ? (string?)json["type"] : null;
            Step step = type switch
            {
                "choose" => new ChooseStep(),
                "equip" => new EquipStep(),
                "interact" => new InteractStep(),
                "use" => new UseStep(),
                null => throw Error($"missing step type (expected one of {string.Join(", ", Types)})", path),
                _ => throw Error($"unknown step type '{type}' (expected one of {string.Join(", ", Types)})", path),
            };
            try
            {
                // A serializer of its own: rethrowing an error of the outer one from inside its own read corrupts its
                // error state. Steps hold no nested steps, so the converter is not needed below this level.
                var own = JsonSerializer.Create(new JsonSerializerSettings
                {
                    MissingMemberHandling = serializer.MissingMemberHandling,
                    FloatParseHandling = serializer.FloatParseHandling,
                });
                using var inner = json.CreateReader();
                own.Populate(inner, step);
            }
            catch (JsonSerializationException error)
            {
                // The loaded object has no parent, so its paths are relative: put the step's own path in front.
                var full = string.IsNullOrEmpty(error.Path) ? path : $"{path}.{error.Path}";
                throw new JsonSerializationException(StripPath(error.Message), full, 0, 0, error);
            }
            CheckRequired(step, json, path);
            return step;
        }

        /// <inheritdoc />
        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) =>
            throw new NotSupportedException("steps are only read");

        // Populate does not enforce Required.Always, so check it here, naming the field like Newtonsoft does.
        private static void CheckRequired(Step step, JObject json, string path)
        {
            foreach (var property in step.GetType().GetProperties())
            {
                var attribute = (JsonPropertyAttribute?)Attribute.GetCustomAttribute(property, typeof(JsonPropertyAttribute));
                if (attribute?.Required != Required.Always || attribute.PropertyName == null)
                {
                    continue;
                }
                var token = json[attribute.PropertyName];
                if (token == null)
                {
                    throw Error($"Required property '{attribute.PropertyName}' not found in JSON.", path);
                }
                if (token.Type == JTokenType.Null)
                {
                    throw Error($"Required property '{attribute.PropertyName}' expects a value but got null.", path);
                }
            }
        }

        // Newtonsoft appends " Path '...', line 1, position 2." with the relative path; the caller reports the full one.
        private static string StripPath(string message)
        {
            var at = message.IndexOf(" Path '", StringComparison.Ordinal);
            return at < 0 ? message : message.Substring(0, at);
        }

        private static JsonSerializationException Error(string message, string path) =>
            new JsonSerializationException(message, path, 0, 0, null);
    }
}
