#nullable enable

using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace HvGame.SceneData
{
    /// <summary>
    /// The text of the scene file: the same data always give the same text, numbers have at most five decimals (a hundredth of
    /// a millimetre) and turns seven, what fits on a line stays on one, and null is left out.
    /// </summary>
    public static class SceneJson
    {
        private const int LineLength = 200;

        /// <summary>The text of <paramref name="value"/>: dictionaries keep their order; tuples and vectors are written as lists by the caller.</summary>
        public static string Write(object value)
        {
            var text = new StringBuilder();
            Add(text, value, 0);
            return text.Append('\n').ToString();
        }

        private static void Add(StringBuilder text, object value, int depth)
        {
            var line = Line(value);
            if (depth > 1 && line.Length + depth <= LineLength || value is not (Dictionary<string, object?> or IEnumerable and not string))
            {
                text.Append(line);
                return;
            }
            var indent = "\n" + new string(' ', depth + 1);
            var end = "\n" + new string(' ', depth);
            var first = true;
            if (value is Dictionary<string, object?> map)
            {
                text.Append('{');
                foreach (var (key, item) in map)
                {
                    if (item == null)
                    {
                        continue;
                    }
                    text.Append(first ? "" : ",").Append(indent).Append(Quoted(key)).Append(": ");
                    Add(text, item, depth + 1);
                    first = false;
                }
                text.Append(first ? "}" : end + "}");
                return;
            }
            text.Append('[');
            var items = ((IEnumerable)value).Cast<object>().Select(Line).ToList();
            if (items.Count > 0 && items.Max(i => i.Length) < 60) // many short ones: as many on a line as fit
            {
                var length = LineLength;
                foreach (var item in items)
                {
                    var wrap = length + item.Length + 2 > LineLength;
                    text.Append(first ? "" : ",").Append(wrap ? indent : " ").Append(item);
                    length = wrap ? depth + 1 + item.Length : length + item.Length + 2;
                    first = false;
                }
                text.Append(end).Append(']');
                return;
            }
            foreach (var item in (IEnumerable)value)
            {
                text.Append(first ? "" : ",").Append(indent);
                Add(text, item!, depth + 1);
                first = false;
            }
            text.Append(first ? "]" : end + "]");
        }

        private static string Line(object value) => value switch
        {
            string s => Quoted(s),
            bool b => b ? "true" : "false",
            int or long or uint => Convert.ToString(value, CultureInfo.InvariantCulture)!,
            double or float => Number(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
            Vector3 v => Line(new[] { v.X, v.Y, v.Z }),
            Quaternion q => "[" + string.Join(", ", new[] { q.X, q.Y, q.Z, q.W }.Select(v => Number(v, 7))) + "]",
            Dictionary<string, object?> map => "{" + string.Join(", ", map.Where(p => p.Value != null).Select(p => Quoted(p.Key) + ": " + Line(p.Value!))) + "}",
            IEnumerable list => "[" + string.Join(", ", list.Cast<object>().Select(Line)) + "]",
            _ => throw new ArgumentException($"{value.GetType()} cannot be written"),
        };

        /// <summary>A number with at most <paramref name="decimals"/> decimals; never "-0".</summary>
        public static string Number(double value, int decimals = 5)
        {
            if (!double.IsFinite(value))
            {
                throw new ArgumentException($"{value} is not a number of the scene");
            }
            var rounded = Math.Round(value, decimals);
            return (rounded == 0 ? 0 : rounded).ToString("0.#######", CultureInfo.InvariantCulture);
        }

        private static string Quoted(string s) => Newtonsoft.Json.JsonConvert.ToString(s);
    }
}
