using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace MembershipManager.Services;

public sealed class NetworkSettings
{
    public const string WebUiEnabledKey = "WebUiEnabled";
    public const string ApiEnabledKey = "ApiEnabled";
    public const string AccessModeKey = "WebAccessMode";
    public const string PortKey = "WebPort";
    public const int DefaultPort = 5080;
    public const string LocalhostMode = "localhost";
    public const string NetworkMode = "network";

    public bool WebUiEnabled { get; init; }
    public bool ApiEnabled { get; init; }
    public bool LocalNetwork { get; init; }
    public int Port { get; init; } = DefaultPort;

    public bool ShouldListen => WebUiEnabled || ApiEnabled;

    public string AccessMode => LocalNetwork ? NetworkMode : LocalhostMode;

    public void Validate()
    {
        if (Port is < 1 or > 65535)
        {
            throw new InvalidOperationException("Enter a port from 1 to 65535.");
        }
    }

    public IReadOnlyList<string> AccessUrls()
    {
        if (!ShouldListen)
        {
            return Array.Empty<string>();
        }

        var urls = new List<string> { $"https://127.0.0.1:{Port}" };
        if (!LocalNetwork)
        {
            return urls;
        }

        foreach (var address in LanAddresses())
        {
            var url = $"https://{address}:{Port}";
            if (!urls.Contains(url, StringComparer.OrdinalIgnoreCase))
            {
                urls.Add(url);
            }
        }

        return urls;
    }

    public static IReadOnlyList<string> LanAddresses()
    {
        var addresses = new List<string>();
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up ||
                nic.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
            {
                continue;
            }

            foreach (var info in nic.GetIPProperties().UnicastAddresses)
            {
                if (info.Address.AddressFamily != AddressFamily.InterNetwork)
                {
                    continue;
                }

                if (IPAddress.IsLoopback(info.Address) || info.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                {
                    continue;
                }

                addresses.Add(info.Address.ToString());
            }
        }

        return addresses.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a).ToList();
    }
}
