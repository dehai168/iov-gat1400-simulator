namespace Iov.Gat1400Simulator.Protocol;

public static class GatId
{
    public static string NewObjectId(string deviceId, string kind = "02")
    {
        var prefix = string.IsNullOrWhiteSpace(deviceId) ? "33010299011190000253" : deviceId;
        if (prefix.Length > 20)
        {
            prefix = prefix[..20];
        }

        var stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        var seq = Random.Shared.Next(0, 1_000_000).ToString("D6");
        return prefix + kind + stamp + seq;
    }

    public static string NewSubscribeId() =>
        "33010102000103" + DateTime.Now.ToString("yyyyMMddHHmmss") + Random.Shared.Next(0, 1000).ToString("D3");

    public static string NewDispositionId() =>
        "00330102000101" + DateTime.Now.ToString("yyyyMMddHHmmss") + Random.Shared.Next(0, 1000).ToString("D3");

    public static string NewNotificationId() =>
        "00330102000202" + DateTime.Now.ToString("yyyyMMddHHmmss") + Random.Shared.Next(0, 1000).ToString("D3");
}
