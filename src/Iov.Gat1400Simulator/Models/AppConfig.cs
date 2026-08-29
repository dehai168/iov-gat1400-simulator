namespace Iov.Gat1400Simulator.Models;

public enum PlatformRole
{
    Subordinate = 0,
    Superior = 1
}

public sealed class PeerConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    public string Name { get; set; } = "对端-1";

    public string Host { get; set; } = "127.0.0.1";

    public int Port { get; set; } = 8080;

    public string DeviceID { get; set; } = "33010299011190000254";

    public string UserName { get; set; } = "admin";

    public string Password { get; set; } = "admin";

    public bool Enabled { get; set; } = true;
}

public sealed class AppConfig
{
    public PlatformRole Role { get; set; } = PlatformRole.Subordinate;

    public string DeviceID { get; set; } = "33010299011190000253";

    public string Name { get; set; } = "IOV-VIID-1";

    public string UserName { get; set; } = "admin";

    public string Password { get; set; } = "admin";

    public int ListenPort { get; set; } = 8080;

    public List<string> ListenAddresses { get; set; } = [NetworkDefaults.AllInterfaces];

    public bool EnableDigest { get; set; } = true;

    public bool RequireUserIdentify { get; set; } = true;

    public int KeepaliveSeconds { get; set; } = 30;

    public int SessionTimeoutSeconds { get; set; } = 300;

    public List<PeerConfig> Peers { get; set; } = [];

    public Dictionary<string, string> CommandJson { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
