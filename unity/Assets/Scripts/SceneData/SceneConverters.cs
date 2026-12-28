#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HvGame.Rules;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HvGame.SceneData
{
    /// <summary>
    /// Reads the single values of scene.json without Newtonsoft's conversions: a number written as text, true written as 1
    /// or an unknown name of an enum is an error. Lists of numbers with a fixed length become the classes of
    /// SceneValues.cs. Added by <see cref="SceneLoader"/> itself, so nothing depends on attributes that IL2CPP may strip.
    /// </summary>
    internal sealed class SceneValueConverter : JsonConverter
    {
        private static readonly Dictionary<Type, (int Count, Func<double[], object> Make)> Lists =
            new Dictionary<Type, (int Count, Func<double[], object> Make)>
            {
                [typeof(Point2)] = (2, v => new Point2(v[0], v[1])),
                [typeof(Point3)] = (3, v => new Point3(v[0], v[1], v[2])),
                [typeof(Turn)] = (4, v => new Turn(v[0], v[1], v[2], v[3])),
                [typeof(Plant)] = (4, v => new Plant(v[0], v[1], v[2], v[3])),
                [typeof(GroundStrip)] = (4, v => new GroundStrip(v[0], v[1], v[2], v[3])),
                [typeof(Extent)] = (6, v => new Extent(new Point3(v[0], v[1], v[2]), new Point3(v[3], v[4], v[5]))),
                [typeof(TowerMember)] = (7, v => new TowerMember(new Point3(v[0], v[1], v[2]), new Point3(v[3], v[4], v[5]), v[6])),
            };

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override bool CanConvert(Type objectType)
        {
            var type = Nullable.GetUnderlyingType(objectType) ?? objectType;
            return type == typeof(double) || type == typeof(int) || type == typeof(bool) || type == typeof(string) || type.IsEnum
                || Lists.ContainsKey(type);
        }

        /// <inheritdoc />
        public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            var type = Nullable.GetUnderlyingType(objectType) ?? objectType;
            if (Lists.TryGetValue(type, out var list))
            {
                return List(reader, type, list.Count, list.Make);
            }
            if (type == typeof(double))
            {
                return Number(reader);
            }
            if (type == typeof(int) && reader.TokenType == JsonToken.Integer)
            {
                var number = Number(reader);
                return number >= int.MinValue && number <= int.MaxValue ? (object)(int)number : throw Wrong(reader, "a smaller number");
            }
            if (type == typeof(bool) && reader.TokenType == JsonToken.Boolean
                || type == typeof(string) && reader.TokenType == JsonToken.String)
            {
                return reader.Value!;
            }
            if (type.IsEnum && reader.TokenType == JsonToken.String)
            {
                foreach (var name in Enum.GetNames(type))
                {
                    if (InFile(name) == (string)reader.Value!)
                    {
                        return Enum.Parse(type, name);
                    }
                }
            }
            throw Wrong(reader, type.IsEnum ? $"one of {string.Join(", ", Enum.GetNames(type).Select(InFile))}" : type.Name.ToLowerInvariant());
        }

        /// <inheritdoc />
        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => throw new NotSupportedException();

        private static object List(JsonReader reader, Type type, int count, Func<double[], object> make)
        {
            var what = $"{count} numbers ({type.Name})";
            if (reader.TokenType != JsonToken.StartArray)
            {
                throw Wrong(reader, what);
            }
            var path = reader.Path;
            var numbers = new List<double>(count);
            while (reader.Read() && reader.TokenType != JsonToken.EndArray)
            {
                numbers.Add(Number(reader));
            }
            if (numbers.Count != count)
            {
                throw new JsonSerializationException($"{what} expected, not {numbers.Count}", path, 0, 0, null);
            }
            if (type == typeof(Turn) && Math.Abs(numbers.Sum(n => n * n) - 1) > 1e-4)
            {
                throw new JsonSerializationException("a turn is a quaternion of length 1", path, 0, 0, null);
            }
            if (type == typeof(Extent) && Enumerable.Range(0, 3).Any(i => numbers[i] > numbers[i + 3]))
            {
                throw new JsonSerializationException("the lowest corner of a box comes first", path, 0, 0, null);
            }
            return make(numbers.ToArray());
        }

        private static double Number(JsonReader reader)
        {
            if (reader.TokenType != JsonToken.Integer && reader.TokenType != JsonToken.Float)
            {
                throw Wrong(reader, "a number");
            }
            // Newtonsoft gives an integer of more than 19 digits as a BigInteger, which Convert does not take.
            var number = reader.Value is System.Numerics.BigInteger big ? (double)big : Convert.ToDouble(reader.Value, CultureInfo.InvariantCulture);
            return double.IsNaN(number) || double.IsInfinity(number) ? throw Wrong(reader, "a finite number") : number;
        }

        private static JsonSerializationException Wrong(JsonReader reader, string expected) =>
            new JsonSerializationException($"{expected} expected, not {reader.Value ?? reader.TokenType}", reader.Path, 0, 0, null);

        /// <summary>The name of an enum's value in the file: <c>CameraOnly</c> is <c>camera_only</c>.</summary>
        private static string InFile(string name)
        {
            var text = new StringBuilder();
            foreach (var c in name)
            {
                if (char.IsUpper(c) && text.Length > 0)
                {
                    text.Append('_');
                }
                text.Append(char.ToLowerInvariant(c));
            }
            return text.ToString();
        }
    }

    /// <summary>Reads a shape as the class of its <c>type</c>, so that each type has only its own fields.</summary>
    internal sealed class SceneShapeConverter : JsonConverter
    {
        private static readonly Dictionary<string, Func<SceneShape>> Types = new Dictionary<string, Func<SceneShape>>
        {
            ["box"] = () => new BoxShape(),
            ["louvre"] = () => new LouvreShape(),
            ["rounded_box"] = () => new RoundedBoxShape(),
            ["panel"] = () => new PanelShape(),
            ["cylinder"] = () => new CylinderShape(),
            ["round"] = () => new RoundShape(),
            ["turned"] = () => new TurnedShape(),
            ["plane"] = () => new PlaneShape(),
            ["polygon"] = () => new PolygonShape(),
            ["puff"] = () => new PuffShape(),
        };

        /// <inheritdoc />
        public override bool CanWrite => false;

        /// <inheritdoc />
        public override bool CanConvert(Type objectType) => objectType == typeof(SceneShape);

        /// <inheritdoc />
        public override object ReadJson(JsonReader reader, Type objectType, object? existingValue, JsonSerializer serializer)
        {
            var path = reader.Path;
            if (reader.TokenType != JsonToken.StartObject)
            {
                throw new JsonSerializationException("a shape expected", path, 0, 0, null);
            }
            var json = JObject.Load(reader);
            var type = json["type"]?.Type == JTokenType.String ? (string)json["type"]! : "";
            if (!Types.TryGetValue(type, out var make))
            {
                throw new JsonSerializationException($"no shape of the type '{type}'", path, 0, 0, null);
            }
            var shape = make();
            using var own = json.CreateReader();
            try
            {
                // A serializer of its own: the outer one does not accept that its error is replaced below.
                SceneLoader.Serializer().Populate(own, shape);
            }
            catch (JsonSerializationException error)
            {
                // The shape was read on its own: its path starts at the shape.
                throw new JsonSerializationException(error.Message, string.IsNullOrEmpty(error.Path) ? path : $"{path}.{error.Path}", 0, 0, error);
            }
            return shape;
        }

        /// <inheritdoc />
        public override void WriteJson(JsonWriter writer, object? value, JsonSerializer serializer) => throw new NotSupportedException();
    }
}
