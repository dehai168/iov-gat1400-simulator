using System.Text.Json;
using System.Text.Json.Nodes;

namespace Iov.Gat1400Simulator.Protocol;

public static class ViidTime
{
    public static string Now() => DateTime.Now.ToString("yyyyMMddHHmmss");
}

public static class ViidJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static JsonObject Status(
        string requestUrl,
        string id,
        int code = 0,
        string text = "正常")
    {
        return new JsonObject
        {
            ["RequestURL"] = requestUrl,
            ["StatusCode"] = code,
            ["StatusString"] = text,
            ["Id"] = id,
            ["LocalTime"] = ViidTime.Now()
        };
    }

    public static JsonObject StatusObject(JsonObject status) =>
        new() { ["ResponseStatusObject"] = status };

    public static JsonObject StatusList(params JsonObject[] items)
    {
        var arr = new JsonArray();
        foreach (var item in items)
        {
            arr.Add(item);
        }

        return new JsonObject
        {
            ["ResponseStatusListObject"] = new JsonObject
            {
                ["ResponseStatusObject"] = arr
            }
        };
    }

    public static JsonObject StatusListOrBareArray(string requestUrl, IEnumerable<string> ids)
    {
        var arr = new JsonArray();
        foreach (var id in ids)
        {
            arr.Add(Status(requestUrl, id));
        }

        return new JsonObject { ["ResponseStatusObject"] = arr };
    }

    public static string? FindString(JsonNode? node, params string[] names)
    {
        switch (node)
        {
            case JsonValue value:
                return null;
            case JsonObject obj:
                foreach (var name in names)
                {
                    if (obj.TryGetPropertyValue(name, out var child) && child is JsonValue jsonValue)
                    {
                        var text = jsonValue.ToString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            return text;
                        }
                    }
                }

                foreach (var kv in obj)
                {
                    var found = FindString(kv.Value, names);
                    if (!string.IsNullOrWhiteSpace(found))
                    {
                        return found;
                    }
                }

                return null;
            case JsonArray arr:
                foreach (var item in arr)
                {
                    var found = FindString(item, names);
                    if (!string.IsNullOrWhiteSpace(found))
                    {
                        return found;
                    }
                }

                return null;
            default:
                return null;
        }
    }

    public static List<JsonObject> ExtractItems(JsonNode? body, string listWrapper, string itemWrapper)
    {
        var result = new List<JsonObject>();
        if (body is null)
        {
            return result;
        }

        JsonNode? cursor = body;
        if (body is JsonObject root && root.TryGetPropertyValue(listWrapper, out var listNode) && listNode is not null)
        {
            cursor = listNode;
        }

        if (cursor is JsonObject listObj && listObj.TryGetPropertyValue(itemWrapper, out var itemNode) && itemNode is not null)
        {
            cursor = itemNode;
        }
        else if (cursor is JsonObject maybeItem && maybeItem.ContainsKey(itemWrapper) == false)
        {
            result.Add(maybeItem);
            return result;
        }

        if (cursor is JsonArray array)
        {
            foreach (var item in array)
            {
                if (item is JsonObject obj)
                {
                    result.Add(obj);
                }
            }
        }
        else if (cursor is JsonObject single)
        {
            result.Add(single);
        }

        return result;
    }

    public static JsonObject WrapList(string listWrapper, string itemWrapper, IEnumerable<JsonObject> items)
    {
        var arr = new JsonArray();
        foreach (var item in items)
        {
            arr.Add(item.DeepClone());
        }

        return new JsonObject
        {
            [listWrapper] = new JsonObject
            {
                [itemWrapper] = arr
            }
        };
    }

    public static JsonNode? Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        return JsonNode.Parse(json);
    }
}
