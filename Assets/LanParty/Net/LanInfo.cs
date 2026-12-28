using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using LanParty.Core;

namespace LanParty.Net
{
    /// <summary>Ermittelt die eigenen LAN-Adressen und die passenden Rundruf-Ziele aller Netzwerkkarten.</summary>
    public static class LanInfo
    {
        public struct Adapter
        {
            public string Name;
            public uint Ip, Mask;
            public int Score;

            public uint Broadcast => Ip | ~Mask;
        }

        private static List<Adapter> _cache;
        private static DateTime _cacheTime;

        public static List<Adapter> Adapters()
        {
            if (_cache != null && (DateTime.UtcNow - _cacheTime).TotalSeconds < 10) return _cache;
            var list = new List<Adapter>();
            uint route = RouteAddress();
            try
            {
                foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;
                    var props = n.GetIPProperties();
                    string d = (n.Description + " " + n.Name).ToLowerInvariant();
                    // Virtuelle Adapter (VirtualBox, Hyper-V, VPN ...) nur als letzte Wahl
                    bool virt = d.Contains("virtual") || d.Contains("vmware") || d.Contains("hyper-v") || d.Contains("vethernet") || d.Contains("tap")
                        || d.Contains("vpn") || d.Contains("docker") || d.Contains("wsl") || d.Contains("bluetooth") || d.Contains("tailscale")
                        || d.Contains("zerotier");
                    bool gateway = false;
                    try
                    {
                        foreach (var g in props.GatewayAddresses)
                            if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any))
                                gateway = true;
                    }
                    catch
                    { }
                    foreach (var a in props.UnicastAddresses)
                    {
                        if (a.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        uint ip = ToUInt(a.Address);
                        if (ip >> 24 == 127) continue;
                        uint mask = 0xFFFFFF00;

                        try
                        {
                            if (a.IPv4Mask != null)
                            {
                                uint m = ToUInt(a.IPv4Mask);
                                if (m != 0) mask = m;
                            }
                        }
                        catch
                        { }
                        int score = (gateway ? 40 : 0) + (virt ? -60 : 0) + (ip == route ? 30 : 0) + (IsPrivate(ip) ? 10 : 0)
                            + (ip >> 16 == 0xA9FE ? -30 : 0)
                            + (n.NetworkInterfaceType == NetworkInterfaceType.Ethernet
                                || n.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet
                                ? 5
                                : 0);
                        list.Add(new Adapter { Name = n.Name, Ip = ip, Mask = mask, Score = score });
                    }
                }
            }
            catch (Exception)
            { /* Rechte fehlen oder keine Netzwerkkarte – dann nur Loopback */
            }
            if (list.Count == 0 && route != 0)
                list.Add(new Adapter { Name = "Standard", Ip = route, Mask = 0xFFFFFF00 });
            list.Sort((a, b) => b.Score.CompareTo(a.Score));
            _cache = list;
            _cacheTime = DateTime.UtcNow;
            return list;
        }

        /// <summary>Beste Adresse für Raumcode und Anzeige.</summary>
        public static uint BestAddress()
        {
            var l = Adapters();
            return l.Count > 0 ? l[0].Ip : 0x7F000001;
        }

        /// <summary>Lokale Adresse der Standardroute (es werden keine Daten verschickt).</summary>
        private static uint RouteAddress()
        {
            try
            {
                using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect(new IPEndPoint(IPAddress.Parse("192.0.2.1"), 9));
                    return ToUInt(((IPEndPoint)s.LocalEndPoint).Address);
                }
            }
            catch (Exception)
            {
                return 0;
            }
        }

        public static bool IsPrivate(uint ip) => ip >> 24 == 10 || ip >> 16 == 0xC0A8 || ip >> 20 == 0xAC1;

        public static uint ToUInt(IPAddress a)
        {
            if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4();
            var b = a.GetAddressBytes();
            return b.Length != 4 ? 0 : ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3];
        }

        public static IPAddress ToAddress(uint ip) => new IPAddress(new[] { (byte)(ip >> 24), (byte)(ip >> 16), (byte)(ip >> 8), (byte)ip });

        /// <summary>Alle Ziele, an die eine LAN-Suche geschickt wird.</summary>
        public static List<IPAddress> SearchTargets()
        {
            var l = new List<IPAddress> { IPAddress.Broadcast, IPAddress.Loopback };
            foreach (var a in Adapters())
            {
                var b = ToAddress(a.Broadcast);
                if (!l.Contains(b)) l.Add(b);
            }
            return l;
        }
    }
}
