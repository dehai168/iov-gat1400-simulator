using System.Text.Json.Nodes;
using Iov.Gat1400Simulator.Models;
using Iov.Gat1400Simulator.Protocol;

namespace Iov.Gat1400Simulator.Services;

public sealed class SimulatorHost : IAsyncDisposable
{
    private readonly Action<string> _log;
    private readonly ViidClient _client = new();
    private CancellationTokenSource? _cts;
    private ViidHttpServer? _server;

    public SimulatorHost(AppConfig config, Action<string> log)
    {
        Config = config;
        Store = new ViidStore();
        Store.SeedDemo(config.DeviceID);
        _log = log;
    }

    public AppConfig Config { get; }

    public ViidStore Store { get; }

    public bool IsRunning => _server is not null;

    public IReadOnlyList<string> ListenUrls => _server?.ListenUrls ?? [];

    public async Task StartAsync()
    {
        if (IsRunning)
        {
            return;
        }

        _cts = new CancellationTokenSource();
        _server = new ViidHttpServer(Config, Store, _log);
        await _server.StartAsync().ConfigureAwait(false);
        _ = Task.Run(() => KeepaliveLoop(_cts.Token));
        _log(Config.Role == PlatformRole.Superior
            ? "已以上级平台启动，等待下级注册。"
            : "已以下级平台启动，开始向上级注册。");

        if (Config.Role == PlatformRole.Subordinate)
        {
            foreach (var peer in Config.Peers.Where(x => x.Enabled))
            {
                await SafeRegister(peer, _cts.Token).ConfigureAwait(false);
            }
        }
    }

    public async Task StopAsync()
    {
        if (_cts is not null)
        {
            await _cts.CancelAsync().ConfigureAwait(false);
        }

        if (Config.Role == PlatformRole.Subordinate)
        {
            foreach (var peer in Config.Peers.Where(x => x.Enabled))
            {
                try
                {
                    await SendAsync(peer, "UnRegister", CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _log($"注销 {peer.Name} 失败: {ex.Message}");
                }
            }
        }

        if (_server is not null)
        {
            await _server.StopAsync().ConfigureAwait(false);
            _server = null;
        }

        _cts?.Dispose();
        _cts = null;
        _log("已停止");
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    public async Task<ViidHttpResult> SendAsync(PeerConfig peer, string commandKey, CancellationToken cancellationToken = default)
    {
        var command = ViidCatalog.Commands.First(x => x.Key == commandKey);
        var json = PrepareBody(command, peer);
        var path = ResolvePath(command, json);
        _log($"→ {peer.Name} {command.Method} {path}");
        var result = await _client.SendAsync(Config, peer, command.Method, path, json, cancellationToken).ConfigureAwait(false);
        _log($"← {peer.Name} HTTP {result.StatusCode} {Trim(result.Body)}");
        return result;
    }

    public async Task<ViidHttpResult> SendRawAsync(
        PeerConfig peer,
        string method,
        string path,
        string json,
        CancellationToken cancellationToken = default)
    {
        _log($"→ {peer.Name} {method} {path}");
        var result = await _client.SendAsync(Config, peer, method, path, json, cancellationToken).ConfigureAwait(false);
        _log($"← {peer.Name} HTTP {result.StatusCode} {Trim(result.Body)}");
        return result;
    }

    public string PrepareBody(ViidCommand command, PeerConfig? peer)
    {
        var json = Config.CommandJson.TryGetValue(command.Key, out var custom)
            ? custom
            : command.DefaultJson;

        var node = ViidJson.Parse(json) ?? new JsonObject();
        FillCommon(node, command, peer);
        return node.ToJsonString(ViidJson.Options);
    }

    private async Task SafeRegister(PeerConfig peer, CancellationToken token)
    {
        try
        {
            await SendAsync(peer, "Register", token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log($"注册 {peer.Name} ({peer.Host}:{peer.Port}) 失败: {ex.Message}");
        }
    }

    private async Task KeepaliveLoop(CancellationToken token)
    {
        var seconds = Math.Max(5, Config.KeepaliveSeconds);
        while (!token.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false);
                if (Config.Role != PlatformRole.Subordinate)
                {
                    continue;
                }

                foreach (var peer in Config.Peers.Where(x => x.Enabled))
                {
                    try
                    {
                        var result = await SendAsync(peer, "Keepalive", token).ConfigureAwait(false);
                        if (result.StatusCode is 401 or 403)
                        {
                            _log($"会话失效，重新注册 {peer.Name}");
                            await SendAsync(peer, "Register", token).ConfigureAwait(false);
                        }
                    }
                    catch (Exception ex)
                    {
                        _log($"保活 {peer.Name} 失败: {ex.Message}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    private void FillCommon(JsonNode node, ViidCommand command, PeerConfig? peer)
    {
        if (command.Key is "Register" or "UnRegister" or "Keepalive")
        {
            Replace(node, "DeviceID", Config.DeviceID, always: true);
        }
        else
        {
            Replace(node, "DeviceID", Config.DeviceID, always: false);
        }

        if (command.Key is "Subscribe")
        {
            Replace(node, "SubscribeID", GatId.NewSubscribeId(), always: false);
            Replace(node, "ReceiveAddr", NotificationUrl("SubscribeNotifications"), always: false);
            Replace(node, "ResourceURI", peer?.DeviceID ?? Config.DeviceID, always: false);
            Replace(node, "BeginTime", "20200101000000", always: false);
        }

        if (command.Key is "Disposition")
        {
            Replace(node, "DispositionID", GatId.NewDispositionId(), always: false);
            Replace(node, "ReceiveAddr", NotificationUrl("DispositionNotifications"), always: false);
        }

        if (command.Key is "Unsubscribe")
        {
            Replace(node, "CancelTime", ViidTime.Now(), always: false);
        }

        if (command.Key is "DispositionRemove")
        {
            Replace(node, "DispositionRemoveTime", ViidTime.Now(), always: false);
        }

        if (command.Key is "MotorVehicleAdd" or "FaceAdd" or "PersonAdd" or "NonMotorAdd")
        {
            Replace(node, "DeviceID", Config.DeviceID, always: false);
            Replace(node, "SourceID", Config.DeviceID, always: false);
            Replace(node, "PassTime", ViidTime.Now(), always: false);
            Replace(node, "LocationMarkTime", ViidTime.Now(), always: false);
            Replace(node, "MotorVehicleID", GatId.NewObjectId(Config.DeviceID), always: false);
            Replace(node, "FaceID", GatId.NewObjectId(Config.DeviceID), always: false);
            Replace(node, "PersonID", GatId.NewObjectId(Config.DeviceID), always: false);
            Replace(node, "NonMotorVehicleID", GatId.NewObjectId(Config.DeviceID), always: false);
        }

        if (command.Key is "SubscribeNotify")
        {
            Replace(node, "NotificationID", GatId.NewNotificationId(), always: false);
            Replace(node, "TriggerTime", ViidTime.Now(), always: false);
        }
    }

    private string NotificationUrl(string leaf)
    {
        var ip = Config.ListenAddresses.FirstOrDefault(x => x != NetworkDefaults.AllInterfaces)
                 ?? NetworkDefaults.GetPrimaryIPv4();
        if (ip == NetworkDefaults.AllInterfaces)
        {
            ip = NetworkDefaults.GetPrimaryIPv4();
        }

        return $"http://{ip}:{Config.ListenPort}/VIID/{leaf}";
    }

    private static string ResolvePath(ViidCommand command, string json)
    {
        if (!command.Path.Contains("{id}", StringComparison.OrdinalIgnoreCase))
        {
            return command.Path;
        }

        var node = ViidJson.Parse(json);
        var id = ViidJson.FindString(node, "SubscribeID", "DispositionID", "Id") ?? "";
        return command.Path.Replace("{id}", string.IsNullOrWhiteSpace(id) ? "unknown" : id, StringComparison.OrdinalIgnoreCase);
    }

    private static void Replace(JsonNode node, string name, string value, bool always)
    {
        if (node is JsonObject obj)
        {
            if (obj.TryGetPropertyValue(name, out var current))
            {
                if (always || current is null || string.IsNullOrWhiteSpace(current.ToString()))
                {
                    obj[name] = value;
                }
            }

            foreach (var kv in obj.ToList())
            {
                if (kv.Value is not null)
                {
                    Replace(kv.Value, name, value, always);
                }
            }
        }
        else if (node is JsonArray arr)
        {
            foreach (var item in arr)
            {
                if (item is not null)
                {
                    Replace(item, name, value, always);
                }
            }
        }
    }

    private static string Trim(string text)
    {
        var one = text.ReplaceLineEndings(" ");
        return one.Length <= 240 ? one : one[..240] + "...";
    }
}
