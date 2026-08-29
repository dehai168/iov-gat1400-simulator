using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Iov.Gat1400Simulator.Protocol;

namespace Iov.Gat1400Simulator.Services;

public sealed class RegistrationSession
{
    public required string DeviceID { get; init; }

    public string RemoteIp { get; init; } = "";

    public DateTime RegisteredAt { get; init; } = DateTime.Now;

    public DateTime LastSeen { get; set; } = DateTime.Now;
}

public sealed class ViidStore
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, JsonObject>> _bags = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, RegistrationSession> _sessions = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, byte[]> _blobs = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<RegistrationSession> Sessions => _sessions.Values.ToList();

    public RegistrationSession Register(string deviceId, string remoteIp, TimeSpan _)
    {
        var session = new RegistrationSession
        {
            DeviceID = deviceId,
            RemoteIp = remoteIp,
            RegisteredAt = DateTime.Now,
            LastSeen = DateTime.Now
        };
        _sessions[deviceId] = session;
        return session;
    }

    public bool Keepalive(string deviceId)
    {
        if (!_sessions.TryGetValue(deviceId, out var session))
        {
            return false;
        }

        session.LastSeen = DateTime.Now;
        return true;
    }

    public bool Unregister(string deviceId) => _sessions.TryRemove(deviceId, out _);

    public bool HasSession(string deviceId, TimeSpan timeout)
    {
        if (!_sessions.TryGetValue(deviceId, out var session))
        {
            return false;
        }

        if (DateTime.Now - session.LastSeen > timeout)
        {
            _sessions.TryRemove(deviceId, out _);
            return false;
        }

        return true;
    }

    public void Sweep(TimeSpan timeout)
    {
        foreach (var kv in _sessions)
        {
            if (DateTime.Now - kv.Value.LastSeen > timeout)
            {
                _sessions.TryRemove(kv.Key, out _);
            }
        }
    }

    public IReadOnlyList<JsonObject> List(ViidResource resource) =>
        Bag(resource.Path).Values.Select(x => (JsonObject)x.DeepClone()).ToList();

    public JsonObject? Get(ViidResource resource, string id) =>
        Bag(resource.Path).TryGetValue(id, out var item) ? (JsonObject)item.DeepClone() : null;

    public void Upsert(ViidResource resource, JsonObject item)
    {
        var id = ReadId(item, resource.IdField);
        if (string.IsNullOrWhiteSpace(id))
        {
            id = GatId.NewObjectId("33010299011190000253");
            item[resource.IdField] = id;
        }

        Bag(resource.Path)[id] = (JsonObject)item.DeepClone();
    }

    public bool Delete(ViidResource resource, string id) => Bag(resource.Path).TryRemove(id, out _);

    public int DeleteWhere(ViidResource resource, Func<JsonObject, bool> predicate)
    {
        var bag = Bag(resource.Path);
        var keys = bag.Where(kv => predicate(kv.Value)).Select(kv => kv.Key).ToList();
        foreach (var key in keys)
        {
            bag.TryRemove(key, out _);
        }

        return keys.Count;
    }

    public void PutData(string id, byte[] data) => _blobs[id] = data;

    public byte[]? GetData(string id) => _blobs.TryGetValue(id, out var data) ? data : null;

    public bool DeleteData(string id) => _blobs.TryRemove(id, out _);

    public Dictionary<string, int> Counts()
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            ["Sessions"] = _sessions.Count
        };
        foreach (var resource in ViidCatalog.Resources)
        {
            map[resource.Path.Split('/').Last()] = Bag(resource.Path).Count;
        }

        return map;
    }

    public void SeedDemo(string deviceId)
    {
        var ape = ViidCatalog.Find("/VIID/APEs")!;
        Upsert(ape, new JsonObject
        {
            ["ApeID"] = deviceId,
            ["Name"] = "模拟采集设备",
            ["Model"] = "IOV-GAT1400-SIM",
            ["IPAddr"] = "127.0.0.1",
            ["Port"] = 8080,
            ["IsOnline"] = "1",
            ["Place"] = "模拟卡口",
            ["PlaceCode"] = "330102",
            ["OrgCode"] = "330102000000",
            ["CapDirection"] = 1,
            ["MonitorDirection"] = "1",
            ["UserId"] = "admin",
            ["Password"] = "admin",
            ["OwnerApsID"] = deviceId[..Math.Min(20, deviceId.Length)].Replace("119", "120")
        });

        var aps = ViidCatalog.Find("/VIID/APSs")!;
        Upsert(aps, new JsonObject
        {
            ["ApsID"] = deviceId,
            ["Name"] = "模拟采集系统",
            ["IPAddr"] = "127.0.0.1",
            ["Port"] = 8080,
            ["IsOnline"] = 1
        });

        var gate = ViidCatalog.Find("/VIID/Tollgates")!;
        Upsert(gate, new JsonObject
        {
            ["TollgateID"] = "33010200001210000001",
            ["Name"] = "模拟卡口",
            ["Place"] = "测试路段",
            ["Status"] = 1,
            ["LaneNum"] = 2,
            ["OrgCode"] = "330102000000"
        });

        var lane = ViidCatalog.Find("/VIID/Lanes")!;
        Upsert(lane, new JsonObject
        {
            ["TollgateID"] = "33010200001210000001",
            ["LaneId"] = 1,
            ["LaneNo"] = 1,
            ["Name"] = "1车道",
            ["Direction"] = 1,
            ["ApeID"] = deviceId
        });
    }

    public static string ReadId(JsonObject item, string idField)
    {
        if (item.TryGetPropertyValue(idField, out var node) && node is not null)
        {
            return node.ToString();
        }

        foreach (var kv in item)
        {
            if (kv.Key.EndsWith("ID", StringComparison.OrdinalIgnoreCase) && kv.Value is not null)
            {
                return kv.Value.ToString();
            }
        }

        return "";
    }

    private ConcurrentDictionary<string, JsonObject> Bag(string path) =>
        _bags.GetOrAdd(path, _ => new ConcurrentDictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase));
}
