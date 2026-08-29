using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Iov.Gat1400Simulator.Models;
using Iov.Gat1400Simulator.Protocol;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Iov.Gat1400Simulator.Services;

public sealed class ViidHttpServer : IAsyncDisposable
{
    private readonly AppConfig _config;
    private readonly ViidStore _store;
    private readonly Action<string> _log;
    private WebApplication? _app;

    public ViidHttpServer(AppConfig config, ViidStore store, Action<string> log)
    {
        _config = config;
        _store = store;
        _log = log;
    }

    public IReadOnlyList<string> ListenUrls { get; private set; } = [];

    public async Task StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ViidHttpServer).Assembly.FullName,
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = "Production"
        });

        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(options =>
        {
            options.Limits.MaxRequestBodySize = 32 * 1024 * 1024;
            var addresses = _config.ListenAddresses.Count == 0
                ? [NetworkDefaults.AllInterfaces]
                : _config.ListenAddresses.Distinct(StringComparer.Ordinal).ToList();

            if (addresses.Contains(NetworkDefaults.AllInterfaces, StringComparer.Ordinal))
            {
                options.ListenAnyIP(_config.ListenPort);
            }
            else
            {
                var boundLoopback = false;
                foreach (var address in addresses)
                {
                    if (!IPAddress.TryParse(address, out var ip))
                    {
                        continue;
                    }

                    options.Listen(ip, _config.ListenPort);
                    boundLoopback |= IPAddress.IsLoopback(ip);
                }

                if (!boundLoopback)
                {
                    options.Listen(IPAddress.Loopback, _config.ListenPort);
                }
            }
        });

        _app = builder.Build();
        _app.UseMiddleware<DigestAuthMiddleware>(
            "viid",
            _config.UserName,
            _config.Password,
            _config.EnableDigest);

        _app.Map("/{**path}", HandleAsync);

        await _app.StartAsync().ConfigureAwait(false);
        ListenUrls = BuildUrls();
        foreach (var url in ListenUrls)
        {
            _log("监听 " + url);
        }
    }

    public async Task StopAsync()
    {
        if (_app is null)
        {
            return;
        }

        await _app.StopAsync().ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
        _app = null;
    }

    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);

    private List<string> BuildUrls()
    {
        IEnumerable<string> ips;
        if (_config.ListenAddresses.Contains(NetworkDefaults.AllInterfaces, StringComparer.Ordinal) ||
            _config.ListenAddresses.Count == 0)
        {
            ips = NetworkDefaults.GetAllIPv4().Append("127.0.0.1").Distinct();
        }
        else
        {
            ips = _config.ListenAddresses.Append("127.0.0.1").Distinct();
        }

        return ips.Select(ip => $"http://{ip}:{_config.ListenPort}/VIID").ToList();
    }

    private async Task HandleAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? "";
        if (!path.StartsWith("/VIID", StringComparison.OrdinalIgnoreCase))
        {
            path = "/VIID" + (path.StartsWith('/') ? path : "/" + path);
        }

        var method = context.Request.Method.ToUpperInvariant();
        var isBinaryData = path.Contains("/Data", StringComparison.OrdinalIgnoreCase) &&
                           method is "POST" or "PUT";
        var bodyText = "";
        if (!isBinaryData &&
            (context.Request.ContentLength > 0 ||
             (context.Request.ContentType?.Contains("json", StringComparison.OrdinalIgnoreCase) ?? false)))
        {
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8);
            bodyText = await reader.ReadToEndAsync().ConfigureAwait(false);
        }

        JsonNode? body = null;
        if (!string.IsNullOrWhiteSpace(bodyText))
        {
            try
            {
                body = ViidJson.Parse(bodyText);
            }
            catch (Exception ex)
            {
                await WriteJson(context, 400, ViidJson.StatusObject(
                    ViidJson.Status(FullUrl(context), "", 1, "JSON解析失败: " + ex.Message))).ConfigureAwait(false);
                return;
            }
        }

        var identify = context.Request.Headers["User-Identify"].ToString();
        _log($"{method} {path} from {context.Connection.RemoteIpAddress} identify={identify}");

        if (!IsAnonymous(path) && _config.RequireUserIdentify && string.IsNullOrWhiteSpace(identify))
        {
            await WriteJson(context, 400, ViidJson.StatusObject(
                ViidJson.Status(FullUrl(context), "", 1, "缺少 User-Identify"))).ConfigureAwait(false);
            return;
        }

        try
        {
            var timeout = TimeSpan.FromSeconds(Math.Max(30, _config.SessionTimeoutSeconds));
            _store.Sweep(timeout);

            if (path.Equals("/VIID/System/Register", StringComparison.OrdinalIgnoreCase) && method == "POST")
            {
                await Register(context, body).ConfigureAwait(false);
                return;
            }

            if (path.Equals("/VIID/System/UnRegister", StringComparison.OrdinalIgnoreCase) && method == "POST")
            {
                await Unregister(context, body, identify).ConfigureAwait(false);
                return;
            }

            if (path.Equals("/VIID/System/Keepalive", StringComparison.OrdinalIgnoreCase) && method == "POST")
            {
                await Keepalive(context, body, identify).ConfigureAwait(false);
                return;
            }

            if (path.Equals("/VIID/System/Time", StringComparison.OrdinalIgnoreCase) && method == "GET")
            {
                await Time(context).ConfigureAwait(false);
                return;
            }

            var resource = ViidCatalog.Find(path);
            if (resource is not null)
            {
                await HandleResource(context, method, path, body, resource).ConfigureAwait(false);
                return;
            }

            await WriteJson(context, 404, ViidJson.StatusObject(
                ViidJson.Status(FullUrl(context), "", 1, "未知URI"))).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _log("处理失败: " + ex.Message);
            await WriteJson(context, 500, ViidJson.StatusObject(
                ViidJson.Status(FullUrl(context), "", 1, ex.Message))).ConfigureAwait(false);
        }
    }

    private static bool IsAnonymous(string path) =>
        path.Equals("/VIID/System/Register", StringComparison.OrdinalIgnoreCase) ||
        path.Equals("/VIID/System/Time", StringComparison.OrdinalIgnoreCase);

    private async Task Register(HttpContext context, JsonNode? body)
    {
        var deviceId = ReadDeviceId(body) ?? context.Request.Headers["User-Identify"].ToString();
        if (string.IsNullOrWhiteSpace(deviceId))
        {
            await WriteJson(context, 400, ViidJson.StatusObject(
                ViidJson.Status(FullUrl(context), "", 1, "缺少 DeviceID"))).ConfigureAwait(false);
            return;
        }

        _store.Register(deviceId, context.Connection.RemoteIpAddress?.ToString() ?? "", TimeSpan.Zero);
        _log("注册成功: " + deviceId);
        await WriteJson(context, 200, ViidJson.StatusObject(
            ViidJson.Status(FullUrl(context), deviceId))).ConfigureAwait(false);
    }

    private async Task Unregister(HttpContext context, JsonNode? body, string identify)
    {
        var deviceId = ReadDeviceId(body) ?? identify;
        _store.Unregister(deviceId);
        _log("注销: " + deviceId);
        await WriteJson(context, 200, ViidJson.StatusObject(
            ViidJson.Status(FullUrl(context), deviceId))).ConfigureAwait(false);
    }

    private async Task Keepalive(HttpContext context, JsonNode? body, string identify)
    {
        var deviceId = ReadDeviceId(body) ?? identify;
        if (string.IsNullOrWhiteSpace(deviceId) || !_store.Keepalive(deviceId))
        {
            await WriteJson(context, 401, ViidJson.StatusListOrBareArray(
                FullUrl(context), [deviceId ?? ""])).ConfigureAwait(false);
            return;
        }

        await WriteJson(context, 200, ViidJson.StatusListOrBareArray(
            FullUrl(context), [deviceId])).ConfigureAwait(false);
    }

    private async Task Time(HttpContext context)
    {
        var json = new JsonObject
        {
            ["SystemTimeObject"] = new JsonObject
            {
                ["VIIDServerID"] = _config.DeviceID,
                ["TimeMode"] = "1",
                ["LocalTime"] = ViidTime.Now(),
                ["TimeZone"] = "UTC+8"
            }
        };
        await WriteJson(context, 200, json).ConfigureAwait(false);
    }

    private async Task HandleResource(
        HttpContext context,
        string method,
        string path,
        JsonNode? body,
        ViidResource resource)
    {
        var rest = path[resource.Path.Length..].Trim('/');
        var parts = string.IsNullOrEmpty(rest)
            ? []
            : rest.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 0)
        {
            if (method == "GET")
            {
                var items = Filter(_store.List(resource), context.Request.Query);
                await WriteJson(context, 200, ViidJson.WrapList(resource.ListWrapper, resource.ItemWrapper, items))
                    .ConfigureAwait(false);
                return;
            }

            if (method is "POST" or "PUT")
            {
                var items = ViidJson.ExtractItems(body, resource.ListWrapper, resource.ItemWrapper);
                if (items.Count == 0 && body is JsonObject obj)
                {
                    items.Add(obj);
                }

                FillIds(resource, items);
                foreach (var item in items)
                {
                    _store.Upsert(resource, item);
                }

                var statuses = items.Select(x =>
                    ViidJson.Status(FullUrl(context), ViidStore.ReadId(x, resource.IdField))).ToArray();
                await WriteJson(context, 200, ViidJson.StatusList(statuses)).ConfigureAwait(false);
                return;
            }

            if (method == "DELETE")
            {
                var query = context.Request.Query;
                var removed = _store.DeleteWhere(resource, item => Matches(item, query));
                await WriteJson(context, 200, ViidJson.StatusList(
                    ViidJson.Status(FullUrl(context), "", 0, $"删除{removed}条"))).ConfigureAwait(false);
                return;
            }
        }

        if (parts.Length >= 1)
        {
            var id = Uri.UnescapeDataString(parts[0]);
            var sub = parts.Length > 1 ? parts[1] : "";

            if (sub.Equals("Data", StringComparison.OrdinalIgnoreCase))
            {
                if (method == "GET")
                {
                    var data = _store.GetData(id);
                    if (data is null)
                    {
                        context.Response.StatusCode = 404;
                        return;
                    }

                    context.Response.ContentType = "application/octet-stream";
                    await context.Response.Body.WriteAsync(data).ConfigureAwait(false);
                    return;
                }

                if (method == "POST" || method == "PUT")
                {
                    using var ms = new MemoryStream();
                    await context.Request.Body.CopyToAsync(ms).ConfigureAwait(false);
                    _store.PutData(id, ms.ToArray());
                    await WriteJson(context, 200, ViidJson.StatusObject(
                        ViidJson.Status(FullUrl(context), id))).ConfigureAwait(false);
                    return;
                }

                if (method == "DELETE")
                {
                    _store.DeleteData(id);
                    await WriteJson(context, 200, ViidJson.StatusObject(
                        ViidJson.Status(FullUrl(context), id))).ConfigureAwait(false);
                    return;
                }
            }

            if (method == "GET")
            {
                var item = _store.Get(resource, id);
                if (item is null)
                {
                    await WriteJson(context, 404, ViidJson.StatusObject(
                        ViidJson.Status(FullUrl(context), id, 1, "对象不存在"))).ConfigureAwait(false);
                    return;
                }

                await WriteJson(context, 200, new JsonObject { [resource.ItemWrapper] = item }).ConfigureAwait(false);
                return;
            }

            if (method == "PUT")
            {
                var items = ViidJson.ExtractItems(body, resource.ListWrapper, resource.ItemWrapper);
                var item = items.FirstOrDefault() ?? body as JsonObject ?? new JsonObject();
                item[resource.IdField] = id;
                _store.Upsert(resource, item);
                await WriteJson(context, 200, ViidJson.StatusObject(
                    ViidJson.Status(FullUrl(context), id))).ConfigureAwait(false);
                return;
            }

            if (method == "DELETE")
            {
                _store.Delete(resource, id);
                await WriteJson(context, 200, ViidJson.StatusObject(
                    ViidJson.Status(FullUrl(context), id))).ConfigureAwait(false);
                return;
            }
        }

        await WriteJson(context, 405, ViidJson.StatusObject(
            ViidJson.Status(FullUrl(context), "", 1, "方法不支持"))).ConfigureAwait(false);
    }

    private void FillIds(ViidResource resource, List<JsonObject> items)
    {
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(ViidStore.ReadId(item, resource.IdField)))
            {
                item[resource.IdField] = resource.IdField switch
                {
                    "SubscribeID" => GatId.NewSubscribeId(),
                    "DispositionID" => GatId.NewDispositionId(),
                    "NotificationID" => GatId.NewNotificationId(),
                    _ => GatId.NewObjectId(_config.DeviceID)
                };
            }

            TouchTimeFields(item);
        }
    }

    private static void TouchTimeFields(JsonObject item)
    {
        foreach (var key in new[] { "PassTime", "TriggerTime", "LocationMarkTime", "CancelTime", "DispositionRemoveTime" })
        {
            if (item.TryGetPropertyValue(key, out var node) &&
                (node is null || string.IsNullOrWhiteSpace(node.ToString())))
            {
                item[key] = ViidTime.Now();
            }
        }
    }

    private static List<JsonObject> Filter(IReadOnlyList<JsonObject> items, IQueryCollection query)
    {
        var filtered = items.Where(item => Matches(item, query)).ToList();
        var start = ParseInt(query, "RecordStartNo", 1);
        var page = ParseInt(query, "PageRecordNum", 0);
        if (start > 1)
        {
            filtered = filtered.Skip(start - 1).ToList();
        }

        if (page > 0)
        {
            filtered = filtered.Take(page).ToList();
        }

        return filtered;
    }

    private static bool Matches(JsonObject item, IQueryCollection query)
    {
        foreach (var kv in query)
        {
            if (kv.Key is "RecordStartNo" or "PageRecordNum")
            {
                continue;
            }

            if (!item.TryGetPropertyValue(kv.Key, out var node) || node is null)
            {
                return false;
            }

            var actual = node.ToString();
            var expected = kv.Value.ToString();
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase) &&
                !expected.Split(',').Contains(actual, StringComparer.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }

    private static int ParseInt(IQueryCollection query, string key, int fallback) =>
        int.TryParse(query[key], out var value) ? value : fallback;

    private static string? ReadDeviceId(JsonNode? body) =>
        ViidJson.FindString(body, "DeviceID");

    private static string FullUrl(HttpContext context)
    {
        var host = context.Request.Host.Value;
        return $"{context.Request.Scheme}://{host}{context.Request.Path}";
    }

    private static async Task WriteJson(HttpContext context, int status, JsonNode json)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json;charset=utf-8";
        await context.Response.WriteAsync(json.ToJsonString(ViidJson.Options)).ConfigureAwait(false);
    }
}
