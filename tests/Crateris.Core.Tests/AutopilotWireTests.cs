// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The autopilot on the wire (stage 6b item 2, protocol 53): the star map's
/// messages as bytes, bad ones refused; each ship's autopilot in the
/// snapshot; the script's steps that send the messages until the map is
/// made; the client's AUTO-PILOT and OUT OF FUEL words (sis.c's
/// DrawAutoPilotMessage: the report's; drawn in the message box, 6b item 6's
/// <see cref="SisBoxesTests"/>). The host's checks are <see cref="AutopilotOrderTests"/>'.
/// </summary>
[Trait("Topic", "net")]
public class AutopilotWireTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);

    // ------------------------------------------------------------ the messages

    [Fact]
    public void EachMessageSurvivesItsBytes()
    {
        foreach (var message in new[]
                 {
                     StarMapMessage.Opened, StarMapMessage.Closed, StarMapMessage.Clear, StarMapMessage.Set(0, 0),
                     StarMapMessage.Set(9999, 9999), StarMapMessage.Set(1752, 1500), StarMapMessage.Set(0, 9999),
                 })
            Assert.Equal(message, StarMapMessage.Decode(message.Encode()));
        Assert.Equal(new byte[] { 1 }, StarMapMessage.Opened.Encode());
        Assert.Equal(new byte[] { 2 }, StarMapMessage.Closed.Encode());
        Assert.Equal(new byte[] { 4 }, StarMapMessage.Clear.Encode());
        var set = StarMapMessage.Decode(StarMapMessage.Set(1752, 1500).Encode());
        Assert.Equal((StarMapMessageKind.Set, (short)1752, (short)1500), (set.Kind, set.X, set.Y));
    }

    [Fact]
    public void ABadMessageIsRefused()
    {
        static byte[] Bytes(params ulong[] numbers)
        {
            var w = new WireWriter();
            foreach (ulong n in numbers)
                w.UInt(n);
            return w.Written.ToArray();
        }
        foreach (var bad in new[]
                 {
                     Array.Empty<byte>(),       // nothing
                     new byte[] { 0 },          // no such kind
                     new byte[] { 5 },
                     new byte[] { 255 },
                     new byte[] { 1, 0 },       // bytes after an opening
                     new byte[] { 4, 1 },       // after a clear
                     new byte[] { 3 },          // a set without its point
                     Bytes(3, 100),             // half a point
                     Bytes(3, 10000, 0),        // outside the universe
                     Bytes(3, 0, 10000),
                     Bytes(3, ulong.MaxValue, 0),
                     Bytes(3, 5, 5, 0),         // a set with more after it
                     new byte[] { 3, 0x80 },    // a number that ends early
                 })
            Assert.Throws<InvalidDataException>(() => StarMapMessage.Decode(bad));
        Assert.Throws<ArgumentOutOfRangeException>(() => StarMapMessage.Set(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => StarMapMessage.Set(0, 10000));
        Assert.Throws<ArgumentOutOfRangeException>(() => StarMapMessage.Set(10000, 5));
    }

    // ------------------------------------------------------------ the snapshot

    private static ShipSnapshot Ship(string id, bool host, Activity activity = Activity.Hyperspace, uint fuel = 100) =>
        new(id, id, host, host ? ShipKind.Flagship : ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, fuel, 100, false, false, activity);

    private static byte[] Encode(WorldSnapshot s, WorldSnapshot? b = null)
    {
        var w = new WireWriter(16);
        SnapshotCodec.Encode(w, s, b);
        return w.Written.ToArray();
    }

    [Fact]
    public void EachShipsAutopilotGoesInTheSnapshotAndItsChanges()
    {
        var none = new WorldSnapshot(1, 2155, 2, 17, new[] { Ship("h", true), Ship("g", false) });
        var set = new WorldSnapshot(2, 2155, 2, 17, new[] { Ship("h", true), Ship("g", false) with { Autopilot = (2058, 475) } });
        var corner = new WorldSnapshot(3, 2155, 2, 17, new[] { Ship("h", true) with { Autopilot = (0, 9999) }, Ship("g", false) });
        Assert.Null(SnapshotCodec.Decode(Encode(none)).Ships[1].Autopilot);
        Assert.Equal(((short)2058, (short)475), SnapshotCodec.Decode(Encode(set)).Ships[1].Autopilot);
        // As deltas: set, then cleared, while another's is set.
        var got = SnapshotCodec.Decode(Encode(set, none), none);
        Assert.Equal(set.Ships, got.Ships);
        got = SnapshotCodec.Decode(Encode(corner, set), set);
        Assert.Equal(corner.Ships, got.Ships);
        Assert.Null(got.Ships[1].Autopilot);
        Assert.Equal(((short)0, (short)9999), got.Ships[0].Autopilot);
    }

    [Fact]
    public void AnAutopilotOutsideTheUniverseIsABadSnapshot()
    {
        foreach (var point in new (short, short)[] { (10000, 0), (0, 10000), (-1, 5), (5, -1), (short.MinValue, 0) })
        {
            var bad = new WorldSnapshot(1, 2155, 2, 17, new[] { Ship("g", false) with { Autopilot = point } });
            Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(Encode(bad)));
        }
    }

    // ------------------------------------------------------------ the script

    [Fact]
    public void TheScriptsStepsSendTheMessagesAFrameEach()
    {
        var script = InputScript.Parse("starmap:open,autopilot:2058:475,autopilot:clear,starmap:close,thrust:2");
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Set(2058, 475), StarMapMessage.Clear, StarMapMessage.Closed, null },
            script.Steps.Select(s => s.Map));
        Assert.All(script.Steps.Take(4), s => Assert.Equal((1, ShipInput.None), (s.Frames, s.Input)));
        var sent = new List<StarMapMessage?>();
        for (int i = 0; i < 6; ++i)
        {
            script.Next(out _, out _, out _, out _, out _, out var map);
            sent.Add(map);
        }
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Set(2058, 475), StarMapMessage.Clear, StarMapMessage.Closed, null, null },
            sent);
        foreach (var bad in new[] { "starmap:shut", "starmap:2", "autopilot:1", "autopilot:10000:5", "autopilot:5:-1", "autopilot:a:b",
                     "autopilot:1:2:3", "autopilot:" })
            Assert.Throws<ArgumentException>(() => InputScript.Parse(bad));
    }

    private static long _frame;

    private static PlayerSession At(ShipSnapshot ship, InputScript? script = null)
    {
        var s = new PlayerSession(Systems, null, ship.Id, 32, script);
        s.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, new[] { ship }));
        return s;
    }

    private static void Observe(PlayerSession s, params ShipSnapshot[] ships) =>
        s.Observe(new WorldSnapshot(++_frame, 2155, 2, 17, ships));

    [Fact]
    public void TheClientSendsItsScriptsMessagesInOrderEachOnceAndLogsThem()
    {
        var me = At(Ship("g", false), InputScript.Parse("none:2,starmap:open,autopilot:100:200,starmap:close,none:1"));
        var log = new List<string>();
        me.Logged += log.Add;
        var sent = new List<StarMapMessage>();
        for (int i = 0; i < 6; ++i)
        {
            me.NextInput(ShipInput.None);
            sent.AddRange(me.TakeStarMapMessages());
        }
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Set(100, 200), StarMapMessage.Closed }, sent);
        Assert.Empty(me.TakeStarMapMessages());
        Assert.Contains("Star map: the autopilot set to 100:200", log);
        // And the calls the map will make (6b items 3 and 7).
        me.OpenStarMap();
        me.SetAutopilot(9999, 0);
        me.ClearAutopilot();
        me.CloseStarMap();
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Set(9999, 0), StarMapMessage.Clear, StarMapMessage.Closed },
            me.TakeStarMapMessages());
    }

    // ------------------------------------------------------------ the words

    [Fact]
    public void AutoPilotOrOutOfFuelIsSaidInFlightAsUqmsMessageBoxHasIt()
    {
        var me = At(Ship("g", false));
        Assert.Null(me.AutopilotWords());
        Assert.DoesNotContain("AUTO-PILOT", me.StatusLines());
        foreach (var activity in new[] { Activity.Hyperspace, Activity.OuterSystem, Activity.InnerSystem })
        {
            Observe(me, Ship("g", false, activity) with { Autopilot = (100, 200) });
            Assert.Equal("AUTO-PILOT", me.AutopilotWords());
            // Drawn blinking in the message box since 6b item 6 (SisBoxesView), not in the status panel.
            Assert.DoesNotContain("AUTO-PILOT", me.StatusLines());
            // No fuel: OUT OF FUEL, with or without an autopilot (DrawAutoPilotMessage's OnAutoPilot).
            Observe(me, Ship("g", false, activity, fuel: 0) with { Autopilot = (100, 200) });
            Assert.Equal("OUT OF FUEL", me.AutopilotWords());
            Observe(me, Ship("g", false, activity, fuel: 0));
            Assert.Equal("OUT OF FUEL", me.AutopilotWords());
            Assert.DoesNotContain("OUT OF FUEL", me.StatusLines());
        }
        // Not in orbit (no flight frame draws it there), nor for a wreck; another's autopilot isn't this player's.
        Observe(me, Ship("g", false, Activity.Orbit) with { Autopilot = (100, 200), SystemStar = 82, OrbitPlanet = 2 });
        Assert.Null(me.AutopilotWords());
        Observe(me, Ship("g", false, fuel: 0) with { Wrecked = true });
        Assert.Null(me.AutopilotWords());
        Observe(me, Ship("g", false), Ship("h", true) with { Autopilot = (100, 200) });
        Assert.Null(me.AutopilotWords());
    }

    [Fact]
    public void TheClientLogsEachShipsAutopilotAsItChanges()
    {
        var me = At(Ship("g", false));
        var log = new List<string>();
        me.Logged += log.Add;
        Observe(me, Ship("g", false), Ship("h", true));
        Assert.DoesNotContain(log, l => l.Contains("autopilot"));
        Observe(me, Ship("g", false) with { Autopilot = (1, 2) }, Ship("h", true));
        Observe(me, Ship("g", false) with { Autopilot = (1, 2) }, Ship("h", true) with { Autopilot = (3, 4) });
        Observe(me, Ship("g", false), Ship("h", true) with { Autopilot = (3, 4) });
        Assert.Equal(new[] { "Saw g's autopilot set to 1:2", "Saw h's autopilot set to 3:4", "Saw g's autopilot off" },
            log.Where(l => l.Contains("autopilot")).Select(l => l[..l.IndexOf(" at frame")]));
    }
}
