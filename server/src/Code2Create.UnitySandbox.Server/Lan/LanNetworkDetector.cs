using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Code2Create.UnitySandbox.Server.Lan
{
    public sealed record LanIpCandidate(string Ip, string InterfaceName, bool IsVirtual);

    public static class LanNetworkDetector
    {
        private static readonly string[] VirtualPrefixes =
        {
            "docker", "br-", "veth", "virbr", "wsl", "vboxnet", "vmnet",
            "tailscale", "tun", "tap", "utun", "wg", "zt", "ham", "lo"
        };

        private static readonly string[] VirtualKeywords =
        {
            "vethernet", "virtualbox", "vmware", "hyper-v", "wsl", "loopback",
            "tailscale", "zerotier", "wireguard", "npcap"
        };

        public static IReadOnlyList<LanIpCandidate> DetectLanIpv4Candidates()
        {
            var all = new List<LanIpCandidate>();
            var seenIps = new HashSet<string>(StringComparer.Ordinal);

            NetworkInterface[] interfaces;
            try
            {
                interfaces = NetworkInterface.GetAllNetworkInterfaces();
            }
            catch
            {
                return Array.Empty<LanIpCandidate>();
            }

            foreach (var ni in interfaces)
            {
                if (ni.OperationalStatus != OperationalStatus.Up) continue;
                if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                bool isVirtual = IsLikelyVirtualInterface(ni.Name, ni.Description);

                IPInterfaceProperties props;
                try
                {
                    props = ni.GetIPProperties();
                }
                catch
                {
                    continue;
                }

                foreach (var uni in props.UnicastAddresses)
                {
                    IPAddress addr = uni.Address;
                    if (addr.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (IPAddress.IsLoopback(addr)) continue;

                    byte[] bytes = addr.GetAddressBytes();
                    if (bytes.Length != 4) continue;
                    if (bytes[0] == 127) continue;
                    if (bytes[0] == 169 && bytes[1] == 254) continue; // Link-local APIPA

                    string ip = addr.ToString();
                    if (seenIps.Add(ip))
                    {
                        all.Add(new LanIpCandidate(ip, ni.Name, isVirtual));
                    }
                }
            }

            bool hasNonVirtual = all.Any(c => !c.IsVirtual);
            IEnumerable<LanIpCandidate> filtered = hasNonVirtual
                ? all.Where(c => !c.IsVirtual)
                : all;

            return filtered
                .OrderBy(c => c.IsVirtual ? 1 : 0)
                .ThenBy(c => AddressPriority(c.Ip))
                .ThenBy(c => c.InterfaceName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Ip, StringComparer.Ordinal)
                .ToArray();
        }

        internal static bool IsLikelyVirtualInterface(string? name, string? description)
        {
            string n = (name ?? string.Empty).Trim().ToLowerInvariant();
            string d = (description ?? string.Empty).Trim().ToLowerInvariant();

            for (int i = 0; i < VirtualPrefixes.Length; i++)
            {
                if (n.StartsWith(VirtualPrefixes[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            for (int i = 0; i < VirtualKeywords.Length; i++)
            {
                if (n.Contains(VirtualKeywords[i], StringComparison.Ordinal) ||
                    d.Contains(VirtualKeywords[i], StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        private static int AddressPriority(string ip)
        {
            if (!IPAddress.TryParse(ip, out var addr)) return 9;
            byte[] b = addr.GetAddressBytes();
            if (b[0] == 192 && b[1] == 168) return 0;
            if (b[0] == 10) return 1;
            if (b[0] == 172 && b[1] >= 16 && b[1] <= 31) return 2;
            return 3;
        }
    }
}
