using System.Text.Json;
using Iov.Gat1400Simulator.Models;

namespace Iov.Gat1400Simulator.Services;

public sealed class ConfigStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public string FilePath { get; }

    public ConfigStore()
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Iov.Gat1400Simulator");
        Directory.CreateDirectory(dir);
        FilePath = Path.Combine(dir, "config.json");
    }

    public AppConfig Load()
    {
        if (!File.Exists(FilePath))
        {
            var config = CreateDefault();
            Save(config);
            return config;
        }

        try
        {
            var json = File.ReadAllText(FilePath);
            var config = JsonSerializer.Deserialize<AppConfig>(json, JsonOptions);
            return config ?? CreateDefault();
        }
        catch
        {
            return CreateDefault();
        }
    }

    public void Save(AppConfig config)
    {
        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(FilePath, json);
    }

    public static AppConfig CreateDefault()
    {
        return new AppConfig
        {
            Peers =
            [
                new PeerConfig
                {
                    Name = "对端-1",
                    Host = "127.0.0.1",
                    Port = 8081,
                    DeviceID = "33010299011190000254"
                }
            ]
        };
    }
}
