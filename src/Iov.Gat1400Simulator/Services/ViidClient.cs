using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Iov.Gat1400Simulator.Models;

namespace Iov.Gat1400Simulator.Services;

public sealed class ViidClient : IDisposable
{
    public async Task<ViidHttpResult> SendAsync(
        AppConfig local,
        PeerConfig peer,
        string method,
        string path,
        string? jsonBody,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = $"http://{peer.Host}:{peer.Port}";
        using var handler = new HttpClientHandler
        {
            PreAuthenticate = false,
            AllowAutoRedirect = false
        };

        if (local.EnableDigest)
        {
            var cache = new CredentialCache
            {
                { new Uri(baseUrl), "Digest", new NetworkCredential(peer.UserName, peer.Password) }
            };
            handler.Credentials = cache;
        }

        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
        var uri = baseUrl.TrimEnd('/') + path;
        using var request = new HttpRequestMessage(new HttpMethod(method), uri);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json")
        {
            CharSet = "utf-8"
        });
        request.Headers.TryAddWithoutValidation("User-Identify", local.DeviceID);
        if (!string.IsNullOrWhiteSpace(jsonBody) &&
            !string.Equals(method, "GET", StringComparison.OrdinalIgnoreCase) &&
            jsonBody.Trim() != "{}")
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return new ViidHttpResult((int)response.StatusCode, text);
    }

    public void Dispose()
    {
    }
}

public sealed record ViidHttpResult(int StatusCode, string Body);
