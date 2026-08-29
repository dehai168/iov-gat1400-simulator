using Iov.Gat1400Simulator.Models;
using Iov.Gat1400Simulator.Protocol;
using Iov.Gat1400Simulator.Services;

namespace Iov.Gat1400Simulator;

internal static class SelfTest
{
    public static async Task<int> RunAsync()
    {
        var superiorConfig = new AppConfig
        {
            Role = PlatformRole.Superior,
            DeviceID = "33010299011190000253",
            ListenPort = 18080,
            ListenAddresses = ["127.0.0.1"],
            EnableDigest = true,
            RequireUserIdentify = true,
            KeepaliveSeconds = 30,
            UserName = "admin",
            Password = "admin"
        };
        var subordinateConfig = new AppConfig
        {
            Role = PlatformRole.Subordinate,
            DeviceID = "33010299011190000254",
            ListenPort = 18081,
            ListenAddresses = ["127.0.0.1"],
            EnableDigest = true,
            RequireUserIdentify = true,
            UserName = "admin",
            Password = "admin",
            Peers =
            [
                new PeerConfig
                {
                    Name = "上级",
                    Host = "127.0.0.1",
                    Port = 18080,
                    DeviceID = superiorConfig.DeviceID,
                    UserName = "admin",
                    Password = "admin"
                }
            ]
        };

        var logs = new List<string>();
        void Log(string line)
        {
            logs.Add(line);
            Console.WriteLine(line);
        }

        await using var superior = new SimulatorHost(superiorConfig, s => Log("[上级] " + s));
        await using var subordinate = new SimulatorHost(subordinateConfig, s => Log("[下级] " + s));
        await superior.StartAsync().ConfigureAwait(false);
        await subordinate.StartAsync().ConfigureAwait(false);
        await Task.Delay(800).ConfigureAwait(false);

        var peer = subordinateConfig.Peers[0];
        var register = await subordinate.SendAsync(peer, "Register").ConfigureAwait(false);
        if (register.StatusCode != 200 || !register.Body.Contains("\"StatusCode\": 0"))
        {
            Fail("注册失败", register, logs);
            return 1;
        }

        if (superior.Store.Sessions.All(x => x.DeviceID != subordinateConfig.DeviceID))
        {
            Console.WriteLine("FAIL: 上级未记录下级会话");
            return 1;
        }

        var alive = await subordinate.SendAsync(peer, "Keepalive").ConfigureAwait(false);
        if (alive.StatusCode != 200)
        {
            Fail("保活失败", alive, logs);
            return 1;
        }

        var vehicle = await subordinate.SendAsync(peer, "MotorVehicleAdd").ConfigureAwait(false);
        if (vehicle.StatusCode != 200)
        {
            Fail("上传机动车失败", vehicle, logs);
            return 1;
        }

        var listed = superior.Store.List(ViidCatalog.Find("/VIID/MotorVehicles")!);
        if (listed.Count == 0)
        {
            Console.WriteLine("FAIL: 上级未入库机动车");
            return 1;
        }

        var apes = await superior.SendAsync(new PeerConfig
        {
            Name = "下级",
            Host = "127.0.0.1",
            Port = 18081,
            DeviceID = subordinateConfig.DeviceID,
            UserName = "admin",
            Password = "admin"
        }, "APEQuery").ConfigureAwait(false);
        if (apes.StatusCode != 200 || !apes.Body.Contains("APEObject"))
        {
            Fail("查询采集设备失败", apes, logs);
            return 1;
        }

        Console.WriteLine("SELF-TEST OK");
        Console.WriteLine($"sessions={superior.Store.Sessions.Count} vehicles={listed.Count}");
        return 0;
    }

    private static void Fail(string title, ViidHttpResult result, List<string> logs)
    {
        Console.WriteLine("FAIL: " + title);
        Console.WriteLine($"HTTP {result.StatusCode}");
        Console.WriteLine(result.Body);
        foreach (var line in logs.TakeLast(20))
        {
            Console.WriteLine(line);
        }
    }
}
