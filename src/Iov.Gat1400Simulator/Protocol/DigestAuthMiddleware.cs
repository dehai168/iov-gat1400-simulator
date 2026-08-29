using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;

namespace Iov.Gat1400Simulator.Protocol;

public sealed class DigestAuthMiddleware
{
    private readonly RequestDelegate _next;
    private readonly string _realm;
    private readonly string _userName;
    private readonly string _password;
    private readonly bool _enabled;
    private readonly string _nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));

    public DigestAuthMiddleware(
        RequestDelegate next,
        string realm,
        string userName,
        string password,
        bool enabled)
    {
        _next = next;
        _realm = realm;
        _userName = userName;
        _password = password;
        _enabled = enabled;
    }

    public async Task Invoke(HttpContext context)
    {
        if (!_enabled)
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var header = context.Request.Headers.Authorization.ToString();
        if (IsValid(header, context.Request.Method, context.Request.Path + context.Request.QueryString))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers.WWWAuthenticate =
            $"Digest realm=\"{_realm}\", qop=\"auth\", nonce=\"{_nonce}\", algorithm=MD5";
    }

    private bool IsValid(string header, string method, string uri)
    {
        if (string.IsNullOrWhiteSpace(header) ||
            !header.StartsWith("Digest ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var map = Parse(header["Digest ".Length..]);
        if (!map.TryGetValue("username", out var user) ||
            !string.Equals(user, _userName, StringComparison.Ordinal))
        {
            return false;
        }

        if (!map.TryGetValue("response", out var response) ||
            !map.TryGetValue("nonce", out var nonce) ||
            !map.TryGetValue("uri", out var digestUri))
        {
            return false;
        }

        var ha1 = Md5($"{_userName}:{_realm}:{_password}");
        var ha2 = Md5($"{method}:{digestUri}");
        string expected;
        if (map.TryGetValue("qop", out var qop) && qop.Contains("auth", StringComparison.OrdinalIgnoreCase))
        {
            map.TryGetValue("nc", out var nc);
            map.TryGetValue("cnonce", out var cnonce);
            expected = Md5($"{ha1}:{nonce}:{nc}:{cnonce}:{qop}:{ha2}");
        }
        else
        {
            expected = Md5($"{ha1}:{nonce}:{ha2}");
        }

        return string.Equals(expected, response, StringComparison.OrdinalIgnoreCase);
    }

    private static Dictionary<string, string> Parse(string header)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in Split(header))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0)
            {
                continue;
            }

            var key = part[..eq].Trim();
            var value = part[(eq + 1)..].Trim().Trim('"');
            map[key] = value;
        }

        return map;
    }

    private static IEnumerable<string> Split(string header)
    {
        var current = new StringBuilder();
        var quoted = false;
        foreach (var ch in header)
        {
            if (ch == '"')
            {
                quoted = !quoted;
                current.Append(ch);
            }
            else if (ch == ',' && !quoted)
            {
                if (current.Length > 0)
                {
                    yield return current.ToString().Trim();
                    current.Clear();
                }
            }
            else
            {
                current.Append(ch);
            }
        }

        if (current.Length > 0)
        {
            yield return current.ToString().Trim();
        }
    }

    [UnconditionalSuppressMessage("Security", "CA5351", Justification = "HTTP Digest (RFC 2617) requires MD5.")]
    private static string Md5(string text)
    {
        var hash = MD5.HashData(Encoding.UTF8.GetBytes(text));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
