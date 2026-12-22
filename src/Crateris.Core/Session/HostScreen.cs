// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Net;
using System.Net.Sockets;
using Crateris.Core.Net;

namespace Crateris.Core.Session;

/// <summary>What came of asking the router to forward the game's port (UPnP).</summary>
public enum UpnpState
{
    /// <summary>Not asked (--no-upnp).</summary>
    Off,
    /// <summary>Asked; no answer yet.</summary>
    Asking,
    /// <summary>The router forwards the port (its address on the internet, if it said).</summary>
    Opened,
    /// <summary>No UPnP router answered.</summary>
    NoRouter,
    /// <summary>The router wouldn't forward the port.</summary>
    Refused,
    /// <summary>Asking failed.</summary>
    Failed,
}

/// <summary>
/// The host screen (stage 6a item 6): shown whenever the player hosts a
/// game from the main menu (New Game's Host, Load Game, Super Melee), over black before the game shows: the port the game listens
/// on, the addresses friends on the same network join with, and what the
/// router said to UPnP, which may come while it's up; Select or Cancel
/// closes it (a popup's keys) and the game goes on. The port's own: UQM
/// has no such screen (its netplay dialog's "Wait for incoming connection"
/// shows nothing of the kind); drawn as a popup (DoPopupWindow). A melee's
/// says that it can't be joined yet, in place of how to (until stage 6d item 8).
/// </summary>
public sealed class HostScreen
{
    /// <summary>The most addresses listed.</summary>
    public const int MostAddresses = 3;

    /// <summary>The screen's last line.</summary>
    public const string PlayLine = "Press Enter to play.";

    /// <summary>What a melee's says in place of the addresses and the router's answer, until it can be joined (stage 6d item 8).</summary>
    public const string MeleeLine = "Super Melee can't be joined yet.";

    /// <param name="port">The port the game listens on.</param>
    /// <param name="serverProblem">Why the game couldn't listen (it plays solo), or null.</param>
    /// <param name="localAddresses">This computer's addresses (all of them: those worth sharing are kept, <see cref="Shareable"/>).</param>
    /// <param name="upnp">Whether the router is being asked (not --no-upnp).</param>
    /// <param name="melee">Whether it's Super Melee that's hosted.</param>
    public HostScreen(int port, string? serverProblem, IEnumerable<string> localAddresses, bool upnp, bool melee = false)
    {
        Melee = melee;
        Port = port;
        ServerProblem = serverProblem;
        Addresses = Shareable(localAddresses);
        Upnp = serverProblem is null && upnp ? UpnpState.Asking : UpnpState.Off;
    }

    public int Port { get; }

    /// <summary>Whether it's Super Melee that's hosted.</summary>
    public bool Melee { get; }

    /// <summary>Why the game couldn't listen on its port (it plays solo), or null.</summary>
    public string? ServerProblem { get; }

    /// <summary>The addresses friends on this computer's networks join with (without the port).</summary>
    public IReadOnlyList<string> Addresses { get; }

    public UpnpState Upnp { get; private set; }

    /// <summary>The router's address on the internet, as it said once it forwarded the port (empty if it didn't say).</summary>
    public string? ExternalAddress { get; private set; }

    /// <summary>The router's answer (only while asking: a late answer of another game's isn't this one's).</summary>
    public void UpnpAnswered(UpnpState state, string? external = null)
    {
        if (Upnp != UpnpState.Asking || state is UpnpState.Off or UpnpState.Asking)
            return;
        Upnp = state;
        ExternalAddress = state == UpnpState.Opened ? external ?? "" : null;
    }

    /// <summary>
    /// The addresses worth sharing: IPv4 ones first (a home network's,
    /// 192.168/16 and 10/8, before the rest, and 172.16/12's, where
    /// container bridges usually are, last of them), then IPv6 ones (shown
    /// in brackets, as --join and the join screen take them with a port);
    /// not the loopback, link-local, unspecified or multicast ones; each
    /// once, at most <see cref="MostAddresses"/>.
    /// </summary>
    public static IReadOnlyList<string> Shareable(IEnumerable<string> addresses)
    {
        var kept = new List<IPAddress>();
        foreach (var text in addresses)
        {
            if (!IPAddress.TryParse(text, out var ip) || IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
                continue;
            if (ip.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] b = ip.GetAddressBytes();
                if ((b[0] == 169 && b[1] == 254) || b[0] >= 224)
                    continue;   // link-local, multicast and above
            }
            else if (ip.AddressFamily == AddressFamily.InterNetworkV6)
            {
                if (ip.IsIPv6LinkLocal || ip.IsIPv6Multicast || ip.IsIPv4MappedToIPv6)
                    continue;
                ip.ScopeId = 0;
            }
            else
                continue;
            if (!kept.Contains(ip))
                kept.Add(ip);
        }
        return kept.OrderBy(Rank).Take(MostAddresses).Select(ip => ip.ToString()).ToList();
    }

    // Home networks' addresses first (192.168/16, then 10/8), then other IPv4 ones, then 172.16/12's (where container
    // bridges usually are), then IPv6 ones; each kind in the order given.
    private static int Rank(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork)
            return 4;
        byte[] b = ip.GetAddressBytes();
        return b[0] == 192 && b[1] == 168 ? 0 : b[0] == 10 ? 1 : b[0] == 172 && b[1] is >= 16 and < 32 ? 3 : 2;
    }

    /// <summary>What the router said, in words (the status line's too).</summary>
    public static string UpnpText(int port, UpnpState state, string? external) => state switch
    {
        UpnpState.Off => "UPnP is off: forward the port by hand if friends on the internet can't connect.",
        UpnpState.Asking => "Asking the router to open the port...",
        UpnpState.Opened when string.IsNullOrEmpty(external) => $"Port {port} opened on the router.",
        UpnpState.Opened => $"Port {port} opened on the router. Friends join with {Protocol.AddressText(external)}:{port}",
        UpnpState.NoRouter => "No UPnP router found; forward the port by hand if friends can't connect.",
        UpnpState.Refused => "The router refused to open the port; forward it by hand.",
        _ => "Couldn't ask the router to open the port; forward it by hand.",
    };

    /// <summary>The screen's lines (a popup's: each wrapped as it's drawn).</summary>
    public IReadOnlyList<string> Lines()
    {
        var lines = new List<string>();
        if (ServerProblem is not null)
        {
            lines.Add($"Could not open port {Port} ({ServerProblem}).");
            lines.Add("Playing solo: friends can't join.");
        }
        else if (Melee)
        {
            lines.Add($"Hosting on port {Port}.");
            lines.Add(MeleeLine);
        }
        else
        {
            lines.Add($"Hosting on port {Port}.");
            if (Addresses.Count == 0)
                lines.Add("No network address to share.");
            else
            {
                lines.Add("Friends on your network join with");
                lines.AddRange(Addresses.Select(a => $"{Protocol.AddressText(a)}:{Port}"));
            }
            lines.Add("");
            lines.Add(UpnpText(Port, Upnp, ExternalAddress));
        }
        lines.Add("");
        lines.Add(PlayLine);
        return lines;
    }

    /// <summary>The screen as one message (the popup's, the log's), its lines apart.</summary>
    public string Text() => string.Join("\n", Lines());
}
