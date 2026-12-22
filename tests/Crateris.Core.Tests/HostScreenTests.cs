// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;

namespace Crateris.Core.Tests;

/// <summary>
/// The host screen's model (stage 6a item 6): the port, the addresses worth
/// sharing, what the router said to UPnP (taken only while asking), and a
/// port that couldn't be opened.
/// </summary>
[Trait("Topic", "world")]
public class HostScreenTests
{
    [Fact]
    public void TheAddressesSharedAreAHomeNetworksFirstThenIpv4ThenIpv6WithoutLoopbackOrLinkLocalAtMostThree()
    {
        Assert.Equal(new[] { "192.168.1.5", "10.0.0.7", "2001:db8::5" }, HostScreen.Shareable(new[]
        {
            "127.0.0.1", "::1", "fe80::1%eth0", "2001:db8::5", "169.254.3.4", "192.168.1.5", "0.0.0.0", "::", "not an address",
            "192.168.1.5", "10.0.0.7", "224.0.0.1", "ff02::1", "::ffff:10.0.0.9",
        }));
        Assert.Equal(new[] { "10.1.1.1", "1.2.3.4", "5.6.7.8" }, HostScreen.Shareable(new[] { "1.2.3.4", "5.6.7.8", "9.9.9.9", "10.1.1.1" }));
        // A home network's first, container bridges' (172.16/12) after the other IPv4 ones.
        Assert.Equal(new[] { "192.168.49.1", "172.15.0.1", "172.20.0.1" },
            HostScreen.Shareable(new[] { "172.20.0.1", "172.17.0.1", "192.168.49.1", "172.15.0.1" }));
        Assert.Equal(new[] { "2001:db8::5" }, HostScreen.Shareable(new[] { "2001:db8::5%3", "fe80::2" }));
        Assert.Empty(HostScreen.Shareable(new[] { "127.0.0.1", "::1" }));
    }

    [Fact]
    public void TheLinesSayThePortTheAddressesAndTheRoutersAnswerAsItComes()
    {
        var s = new HostScreen(24642, null, new[] { "::1", "192.168.1.5", "2001:db8::5" }, upnp: true);
        Assert.Equal(UpnpState.Asking, s.Upnp);
        Assert.Equal(new[]
        {
            "Hosting on port 24642.", "Friends on your network join with", "192.168.1.5:24642", "[2001:db8::5]:24642", "",
            "Asking the router to open the port...", "", HostScreen.PlayLine,
        }, s.Lines());
        s.UpnpAnswered(UpnpState.Opened, "203.0.113.9");
        Assert.Equal((UpnpState.Opened, "203.0.113.9"), (s.Upnp, s.ExternalAddress));
        Assert.Equal("Port 24642 opened on the router. Friends join with 203.0.113.9:24642", s.Lines()[5]);
        // Taken only while asking: a second answer changes nothing.
        s.UpnpAnswered(UpnpState.Refused);
        Assert.Equal(UpnpState.Opened, s.Upnp);
        Assert.Equal(string.Join("\n", s.Lines()), s.Text());
    }

    [Fact]
    public void EachAnswerOfTheRouterHasItsWords()
    {
        Assert.Equal("No UPnP router found; forward the port by hand if friends can't connect.", HostScreen.UpnpText(1, UpnpState.NoRouter, null));
        Assert.Equal("The router refused to open the port; forward it by hand.", HostScreen.UpnpText(1, UpnpState.Refused, null));
        Assert.Equal("Couldn't ask the router to open the port; forward it by hand.", HostScreen.UpnpText(1, UpnpState.Failed, null));
        Assert.Equal("Port 7 opened on the router.", HostScreen.UpnpText(7, UpnpState.Opened, ""));
        Assert.Equal("Port 7 opened on the router. Friends join with [2001:db8::1]:7", HostScreen.UpnpText(7, UpnpState.Opened, "2001:db8::1"));
        Assert.StartsWith("UPnP is off", HostScreen.UpnpText(7, UpnpState.Off, null));
        var off = new HostScreen(7, null, Array.Empty<string>(), upnp: false);
        Assert.Equal(UpnpState.Off, off.Upnp);
        off.UpnpAnswered(UpnpState.Opened, "1.2.3.4");   // not asked: nothing
        Assert.Equal(UpnpState.Off, off.Upnp);
        Assert.Equal(new[] { "Hosting on port 7.", "No network address to share.", "", HostScreen.UpnpText(7, UpnpState.Off, null), "",
            HostScreen.PlayLine }, off.Lines());
        var asking = new HostScreen(7, null, Array.Empty<string>(), upnp: true);
        asking.UpnpAnswered(UpnpState.Asking);   // not an answer
        asking.UpnpAnswered(UpnpState.Off);
        Assert.Equal(UpnpState.Asking, asking.Upnp);
        asking.UpnpAnswered(UpnpState.NoRouter);
        Assert.Equal((UpnpState.NoRouter, (string?)null), (asking.Upnp, asking.ExternalAddress));
    }

    [Fact]
    public void APortThatCouldntBeOpenedIsSaidAndTheRouterIsntAsked()
    {
        var s = new HostScreen(24642, "CantCreate", new[] { "192.168.1.5" }, upnp: true);
        Assert.Equal(UpnpState.Off, s.Upnp);
        Assert.Equal(new[] { "Could not open port 24642 (CantCreate).", "Playing solo: friends can't join.", "", HostScreen.PlayLine },
            s.Lines());
    }

    /// <summary>A melee's, until it can be joined (stage 6d item 8): its port, and that; one whose port wouldn't open says so as a game's.</summary>
    [Fact]
    public void AMeleesSaysItCantBeJoinedYet()
    {
        var s = new HostScreen(24642, null, new[] { "192.168.1.5" }, upnp: true, melee: true);
        Assert.True(s.Melee);
        Assert.Equal(new[] { "Hosting on port 24642.", HostScreen.MeleeLine, "", HostScreen.PlayLine }, s.Lines());
        s = new HostScreen(24642, "CantCreate", new[] { "192.168.1.5" }, upnp: true, melee: true);
        Assert.Equal(new[] { "Could not open port 24642 (CantCreate).", "Playing solo: friends can't join.", "", HostScreen.PlayLine }, s.Lines());
    }
}
