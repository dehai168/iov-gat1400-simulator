using System.Globalization;
using System.Text.Json.Nodes;

namespace Iov.Gat1400Simulator.UI;

internal static class JsonFields
{
    public static List<(string Path, string Value)> Flatten(JsonNode? node, string prefix = "")
    {
        var result = new List<(string, string)>();
        Walk(node, prefix, result);
        return result;
    }

    public static void Set(JsonNode root, string path, string value)
    {
        var parts = path.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return;
        }

        JsonNode current = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            current = Step(current, parts[i]) ?? throw new InvalidOperationException(path);
        }

        var leaf = parts[^1];
        if (current is JsonArray arr && int.TryParse(leaf.Trim('[', ']'), out var index))
        {
            arr[index] = ParseValue(value);
            return;
        }

        if (current is JsonObject obj)
        {
            obj[leaf] = ParseValue(value);
        }
    }

    private static void Walk(JsonNode? node, string prefix, List<(string, string)> result)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var kv in obj)
                {
                    var next = string.IsNullOrEmpty(prefix) ? kv.Key : prefix + "." + kv.Key;
                    Walk(kv.Value, next, result);
                }

                break;
            case JsonArray arr:
                for (var i = 0; i < arr.Count; i++)
                {
                    Walk(arr[i], $"{prefix}[{i}]", result);
                }

                break;
            case JsonValue value:
                result.Add((prefix, value.ToString()));
                break;
        }
    }

    private static JsonNode? Step(JsonNode node, string part)
    {
        if (part.Contains('[') && part.EndsWith(']'))
        {
            var name = part[..part.IndexOf('[')];
            var indexText = part[(part.IndexOf('[') + 1)..^1];
            JsonNode? child = node;
            if (!string.IsNullOrEmpty(name) && node is JsonObject obj)
            {
                child = obj[name];
            }

            if (child is JsonArray arr && int.TryParse(indexText, out var index))
            {
                return arr[index];
            }

            return child;
        }

        return node is JsonObject map ? map[part] : node;
    }

    private static JsonNode ParseValue(string value)
    {
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l) &&
            l.ToString(CultureInfo.InvariantCulture) == value)
        {
            return JsonValue.Create(l)!;
        }

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) &&
            value.Contains('.'))
        {
            return JsonValue.Create(d)!;
        }

        if (bool.TryParse(value, out var b))
        {
            return JsonValue.Create(b);
        }

        return JsonValue.Create(value)!;
    }
}
