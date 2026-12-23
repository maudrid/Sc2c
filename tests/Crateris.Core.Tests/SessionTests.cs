// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The session logic the Godot node used to hold: scripted input, the host's
/// side (guests, input, start options) and the local player's (keys, orbit
/// menus, the screen, the status), run here without Godot; and the intro
/// (the endgame plan's item 9): a new game's on the host's screen, a first
/// join's on the joiner's (with a rejoin, a disconnect mid-intro, a join
/// during a story pause, one with the host hypnotised, the victory during it).
/// </summary>
[Trait("Topic", "world")]
public class SessionTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);
    private const int SolNumber = 82;

    private static HostSession NewHost(string id = "host") =>
        HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), id, "Host", Systems, TestContent.Shapes);

    private static PlayerSession Player(string id, InputScript? script = null) =>
        new(Systems, null, id, TestContent.Shapes.HyperFlagship.Count, script);

    [Fact]
    public void AScriptPlaysItsStepsAndPressesMenuKeysOnce()
    {
        var script = InputScript.Parse("thrust:2,left+thrust:1,down:2,select:1");
        var got = new List<(ShipInput, MenuKey?)>();
        for (int i = 0; i < 8; ++i)
            got.Add((script.Next(out var key), key));
        Assert.Equal(new (ShipInput, MenuKey?)[]
        {
            (ShipInput.Thrust, null), (ShipInput.Thrust, null), (ShipInput.Left | ShipInput.Thrust, null),
            (ShipInput.None, MenuKey.Down), (ShipInput.None, null), (ShipInput.None, MenuKey.Select),
            (ShipInput.None, null), (ShipInput.None, null),
        }, got);
        Assert.True(script.Done);
        Assert.Throws<ArgumentException>(() => InputScript.Parse("warp:3"));
        Assert.Throws<ArgumentException>(() => InputScript.Parse("thrust"));
        // A step of no frames would be skipped before its key is pressed: refused.
        Assert.Throws<ArgumentException>(() => InputScript.Parse("none:5,select:0"));
        // The giving screen's steps: give opens or closes it, page up and down are menu keys.
        script = InputScript.Parse("give:2,pageup:1,pagedown+give:1");
        var steps = new List<(ShipInput, MenuKey?, bool)>();
        for (int i = 0; i < 5; ++i)
            steps.Add((script.Next(out var key, out bool give), key, give));
        Assert.Equal(new (ShipInput, MenuKey?, bool)[]
        {
            (ShipInput.None, null, true), (ShipInput.None, null, false), (ShipInput.None, MenuKey.PageUp, false),
            (ShipInput.None, MenuKey.PageDown, true), (ShipInput.None, null, false),
        }, steps);
        // The menus' left and right (the shipyard's hangar, stage 4b item 7), apart from the ship's.
        script = InputScript.Parse("menuleft:1,left+menuright:1");
        Assert.Equal((ShipInput.None, (MenuKey?)MenuKey.Left), (script.Next(out var l), l));
        Assert.Equal((ShipInput.Left, (MenuKey?)MenuKey.Right), (script.Next(out var r), r));
    }

    [ContentFact]
    public void TheHostTakesGuestsByPeerAndRefusesAnotherVersion()
    {
        var host = NewHost();
        var logs = new List<string>();
        host.Logged += logs.Add;
        var refused = host.Hello(7, "old", "Old", Protocol.Version - 1);
        Assert.False(Protocol.Accepted(refused.Result));
        Assert.Contains("Version mismatch", refused.Message);
        Assert.Equal(0, host.Guests);

        var welcome = host.Hello(5, "guest", "Guest", Protocol.Version);
        Assert.True(Protocol.Accepted(welcome.Result));
        Assert.Equal(host.World.Settings.InputDelayFrames, welcome.InputDelayFrames);
        Assert.Equal(1, host.Guests);
        // Input from the peer goes to its player; from an unknown peer, nowhere.
        host.GuestInput(5, host.World.Frame + 1, (int)ShipInput.Thrust, host.World.Frame);
        host.GuestInput(99, host.World.Frame + 1, (int)ShipInput.Thrust, host.World.Frame);
        host.Step(ShipInput.None);
        // A second hello on the same connection changes nothing.
        var again = host.Hello(5, "other", "Other", Protocol.Version);
        Assert.Equal(JoinResult.AlreadyPresent, again.Result);
        Assert.Equal("guest", again.PlayerId);                        // the player already on it
        Assert.Equal(Protocol.WelcomeAction.Ignore, Protocol.OnWelcome(again, alreadyIn: true));   // the guest stays
        Assert.Equal(Protocol.WelcomeAction.Leave, Protocol.OnWelcome(refused, alreadyIn: false));
        Assert.Equal(Protocol.WelcomeAction.Join, Protocol.OnWelcome(welcome, alreadyIn: false));
        Assert.True(host.InGame(5));
        Assert.Null(host.World.Find("other"));
        host.GuestLeft(5);
        Assert.Equal(0, host.Guests);
        Assert.False(host.World.Find("guest")!.Present);
        Assert.Contains(logs, l => l == "guest left");
    }

    // Audit finding F10: a connection that says nothing, something that isn't a hello, or a hello that doesn't put it
    // in the game is closed (TakePeersToDrop), so it can't hold one of the game's slots; one in the game isn't.
    [ContentFact]
    public void AConnectionWithNoHelloInTimeIsClosed()
    {
        var host = NewHost();
        double now = 100;
        host.Clock = () => now;
        host.Connected(5);   // silent (a client before protocol 47 says its hello as an RPC, which never arrives)
        host.Connected(6);   // joins
        host.Connected(7);   // sends junk
        Assert.True(Protocol.Accepted(host.Hello(6, Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false)))!.Result));
        Assert.Null(host.Hello(7, new byte[] { 1, 2 }));
        Assert.Equal(new long[] { 7 }, host.TakePeersToDrop());   // not a hello: at once
        Assert.Empty(host.TakePeersToDrop());   // each once
        // The joined guest sends its input as a live client does (else it's let go: DeadSeconds).
        void Wait(double seconds)
        {
            for (double left = seconds; left > 0; left -= 1)
            {
                now += Math.Min(1, left);
                host.GuestInput(6, host.World.Frame + 1, 0, host.World.Frame);
            }
        }
        Wait(HostSession.HelloSeconds - 0.1);
        Assert.Empty(host.TakePeersToDrop());
        Wait(0.1);
        Assert.Equal(new long[] { 5 }, host.TakePeersToDrop());   // no hello in time; the joined guest stays
        Assert.Empty(host.TakePeersToDrop());
        Assert.True(host.InGame(6));
        // A guest watching the intro is in the game too; a malformed hello on a connection in the game closes nothing.
        host.Connected(8);
        Assert.Equal(JoinResult.Intro, host.Hello(8, Protocol.EncodeHandshake(new Protocol.Hello("x", "X", true)))!.Result);
        Assert.Null(host.Hello(6, new byte[] { 1, 2 }));
        Wait(HostSession.HelloSeconds * 2);
        Assert.Empty(host.TakePeersToDrop());
        // One that left before its time is forgotten.
        host.Connected(9);
        host.GuestLeft(9);
        Wait(HostSession.HelloSeconds);
        Assert.Empty(host.TakePeersToDrop());
    }

    // Audit finding F11: a guest's connection that died without closing (no input for SilentSeconds) is replaced by
    // the same player's new one, which joins (rejoins) at once; a live connection keeps its player (the same id from
    // a second game on one computer is still refused).
    [ContentFact]
    public void ARejoinReplacesTheSamePlayersDeadConnection()
    {
        var host = NewHost();
        double now = 100;
        host.Clock = () => now;
        byte[] hello = Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false));
        host.Connected(5);
        Assert.Equal(JoinResult.Joined, host.Hello(5, hello)!.Result);
        now += HostSession.SilentSeconds * 0.8;
        host.GuestInput(5, host.World.Frame + 1, (int)ShipInput.Thrust, host.World.Frame);
        // Live (input within SilentSeconds, though joined longer ago): another connection with its id is refused,
        // the first kept.
        now += HostSession.SilentSeconds - 0.1;
        host.Connected(6);
        Assert.Equal(JoinResult.AlreadyPresent, host.Hello(6, hello)!.Result);
        Assert.True(host.InGame(5));
        Assert.Empty(host.TakePeersToDrop());   // (6 is let go by the refusal's timer, as before)
        host.GuestLeft(6);
        // Silent: the new connection takes the player over, the old one let go and closed.
        now += 0.1;
        host.Connected(7);
        Assert.Equal(JoinResult.Rejoined, host.Hello(7, hello)!.Result);
        Assert.True(host.InGame(7));
        Assert.False(host.InGame(5));
        Assert.Equal(new long[] { 5 }, host.TakePeersToDrop());
        Assert.True(host.World.Find("guest")!.Present);
        // Its closing then changes nothing: the player stays on the new connection.
        host.GuestLeft(5);
        Assert.True(host.World.Find("guest")!.Present);
        Assert.Equal(1, host.Guests);

        // A connection silent DeadSeconds is let go on its own (its player leaves, as at a disconnect), without
        // waiting for a rejoin; one sending input stays.
        host.Connected(8);
        Assert.Equal(JoinResult.Joined, host.Hello(8, Protocol.EncodeHandshake(new Protocol.Hello("other", "Other", false)))!.Result);
        for (int i = 0; i < 10; ++i)
        {
            now += HostSession.DeadSeconds / 9;
            host.GuestInput(8, host.World.Frame + 1, 0, host.World.Frame);
            if (i < 8)
                Assert.Empty(host.TakePeersToDrop());
        }
        Assert.Equal(new long[] { 7 }, host.TakePeersToDrop());   // "guest" said nothing since its rejoin
        Assert.False(host.World.Find("guest")!.Present);
        Assert.True(host.World.Find("other")!.Present);
        Assert.Empty(host.TakePeersToDrop());
        host.GuestLeft(7);   // its closing finds nothing more to do
        Assert.Equal(1, host.Guests);

        // The host's game held up longer than DeadSeconds (its input unread meanwhile): the silence counts from then.
        now += HostSession.DeadSeconds / 2;
        host.HeldUp(HostSession.DeadSeconds * 2);
        now += HostSession.DeadSeconds * 2;
        Assert.Empty(host.TakePeersToDrop());
        Assert.True(host.InGame(8));
        now += HostSession.DeadSeconds / 2;
        Assert.Equal(new long[] { 8 }, host.TakePeersToDrop());
    }

    // The handshake as raw packets led by the version (protocol 47, the endgame plan's item 9, review round 1): a hello
    // of another version is refused saying so, its body not read, whatever its shape; the client reads a welcome of
    // another version as that refusal without reading its body either.
    [ContentFact]
    public void TheHandshakeChecksTheVersionBeforeReadingTheRest()
    {
        var host = NewHost();
        byte[] hello = Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false));
        Assert.Equal(Protocol.Version, Protocol.HandshakeVersion(hello));
        Assert.Equal(Protocol.Version, System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(hello));   // four little-endian bytes, first
        // Another version's hello, its body anything at all (here not JSON): refused, the mismatch said.
        byte[] other = new byte[] { 0, 0, 0, 0, 0xff, 0xfe };
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(other, Protocol.Version + 1);
        var refused = host.Hello(7, other)!;
        Assert.Equal(JoinResult.Full, refused.Result);
        Assert.Equal($"Version mismatch: host {Protocol.Version}, you {Protocol.Version + 1}.", refused.Message);
        Assert.Equal(0, host.Guests);
        Assert.False(host.InGame(7));
        // A packet too short for a version, or this version's but malformed, is no hello: nothing goes back.
        Assert.Null(host.Hello(8, new byte[] { 1, 2 }));
        byte[] bad = hello[..6];
        Assert.Null(host.Hello(8, bad));
        Assert.Equal(0, host.Guests);
        // This version's hello joins, its intro flag read (none here: the escort undocks).
        var welcome = host.Hello(5, hello)!;
        Assert.Equal((JoinResult.Joined, "guest"), (welcome.Result, welcome.PlayerId));
        Assert.True(host.InGame(5));
        var intro = host.Hello(6, Protocol.EncodeHandshake(new Protocol.Hello("x", "X", true)))!;
        Assert.Equal(JoinResult.Intro, intro.Result);

        // The welcome back: this version's read whole; another version's a refusal saying so, its body not read.
        var read = Protocol.ReadWelcome(Protocol.EncodeHandshake(welcome));
        Assert.Equal(welcome, read);
        byte[] newer = new byte[] { 0, 0, 0, 0, (byte)'?' };
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(newer, Protocol.Version + 3);
        var mismatch = Protocol.ReadWelcome(newer);
        Assert.Equal(Protocol.WelcomeAction.Leave, Protocol.OnWelcome(mismatch, alreadyIn: false));
        Assert.Equal($"Version mismatch: host {Protocol.Version + 3}, you {Protocol.Version}.", mismatch.Message);
        Assert.Throws<InvalidDataException>(() => Protocol.ReadWelcome(new byte[] { 1 }));
        Assert.Throws<InvalidDataException>(() => Protocol.ReadWelcome(hello[..6]));
        // What the client acts on is checked (audit finding F59): a known result, an id and message, a delay not negative.
        foreach (var badWelcome in new[] { welcome with { Result = (JoinResult)99 }, welcome with { PlayerId = null! },
                     welcome with { Message = null! }, welcome with { InputDelayFrames = -1 } })
            Assert.Throws<InvalidDataException>(() => Protocol.ReadWelcome(Protocol.EncodeHandshake(badWelcome)));
    }

    // Stage 6a item 6: a full game's refusal says the players the host's game seats (its MaxPlayers), not always 4.
    [ContentFact]
    public void AFullGamesRefusalSaysTheHostsMaxPlayers()
    {
        var host = HostSession.New(new GameSettings { MaxPlayers = 2 }, NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems,
            TestContent.Shapes);
        Assert.Equal(JoinResult.Joined, host.Hello(5, Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false)))!.Result);
        var refused = host.Hello(6, Protocol.EncodeHandshake(new Protocol.Hello("third", "Third", false)))!;
        Assert.Equal((JoinResult.Full, "The game is full (2 players)."), (refused.Result, refused.Message));
        Assert.Equal("The game is full (4 players).", Protocol.Describe(JoinResult.Full));
        Assert.Equal("The game is full (1 player).", Protocol.Full(1));
    }

    // Audit finding F64: --start-fuel's units past what a uint's hundredths hold fill the tanks, not wrap.
    [ContentFact]
    public void StartFuelBeyondAUintsHundredthsFillsTheTanks()
    {
        var host = NewHost();
        host.StartWithFuel(42_949_673);   // 4_294_967_300 hundredths: 4 wrapped
        Assert.Equal(host.World.Host.Ship.Flight.FuelCapacity, host.World.Host.Ship.Flight.Fuel);
        host.StartWithFuel(3);
        Assert.Equal(300u, host.World.Host.Ship.Flight.Fuel);
    }

    // Audit finding F62: a hello whose id or name no player may have (an empty id, as an empty player-id.txt gave;
    // over 64 characters; a control character) is refused, the id not echoed back; one at the limits joins.
    [Fact]
    public void AHelloWithAnIdOrNameNoPlayerMayHaveIsRefused()
    {
        var host = NewHost();
        long peer = 10;
        foreach (var (id, name) in new[] { ("", "Guest"), (new string('i', 65), "Guest"), ("guest", new string('n', 65)),
                     ("gu\nest", "Guest"), ("guest", "Gu\u0007est") })
        {
            var welcome = host.Hello(++peer, Protocol.EncodeHandshake(new Protocol.Hello(id, name, false)))!;
            Assert.Equal((JoinResult.Full, ""), (welcome.Result, welcome.PlayerId));
            Assert.Equal(Protocol.PlayerProblem(id, name), welcome.Message);
            Assert.False(host.InGame(peer));
        }
        Assert.Equal(0, host.Guests);
        string longest = new string('i', Protocol.MostIdChars);
        var joined = host.Hello(++peer, Protocol.EncodeHandshake(new Protocol.Hello(longest, new string('n', Protocol.MostNameChars), false)))!;
        Assert.Equal((JoinResult.Joined, longest), (joined.Result, joined.PlayerId));
    }

    // Audit finding F60: what a save could hold that the game can't run from is refused as the save loads, not left to
    // throw later (a date off the calendar, the number settings, the players' hosts, kinds and ids, a facing, the fuel
    // price, a hold's minerals past an int, a system flight's numbers).
    [Fact]
    public void ASaveTheGameCantRunFromIsRefused()
    {
        var host = NewHost();
        host.Hello(5, Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false)));
        string json = HostSave.ToJson(host.World);
        Assert.NotNull(HostSave.FromJson(json, Systems, TestContent.Shapes));
        void Refused(Action<System.Text.Json.Nodes.JsonNode> change, string why)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
            change(node);
            Assert.Contains(why, Assert.Throws<InvalidDataException>(
                () => HostSave.FromJson(node.ToJsonString(), Systems, TestContent.Shapes)).Message);
        }
        System.Text.Json.Nodes.JsonNode Guest(System.Text.Json.Nodes.JsonNode n) =>
            n["players"]!.AsArray().First(p => (string)p!["id"]! == "guest")!;
        System.Text.Json.Nodes.JsonNode Host(System.Text.Json.Nodes.JsonNode n) =>
            n["players"]!.AsArray().First(p => (string)p!["id"]! == "host")!;
        Refused(n => n["clock"]!["month"] = 13, "isn't a day");
        Refused(n => n["clock"]!["day"] = 30, "isn't a day");   // 2155-02
        Refused(n => n["clock"]!["day"] = 0, "isn't a day");
        Refused(n => n["clock"]!["frames_into_day"] = int.MaxValue, "int's last");
        Refused(n => n["clock"]!["frames_into_roll"] = int.MaxValue, "int's last");
        Refused(n => n["settings"]!["max_players"] = 0, "players");
        Refused(n => n["settings"]!["seconds_per_game_day"] = 0, "seconds");
        Refused(n => n["settings"]!["seconds_per_encounter_roll"] = -1, "seconds");
        Refused(n => n["settings"]!["input_delay_frames"] = -1, "input delay");
        Refused(n => Guest(n)["is_host"] = true, "2 hosts");
        Refused(n => Host(n)["is_host"] = false, "0 hosts");
        Refused(n => Guest(n)["kind"] = "flagship", "a guest with a ship of kind Flagship");
        Refused(n => Guest(n)["id"] = "host", "id twice");
        Refused(n => Guest(n)["id"] = "", "an empty id");
        Refused(n => Host(n)["flight"]!["facing"] = 16, "facing");
        Refused(n => n["story"]!["fuel_cost"] = 0, "fuel cost");
        Refused(n => Host(n)["hold"]!["minerals"] = new System.Text.Json.Nodes.JsonArray(int.MaxValue, int.MaxValue, 2, 0, 0, 0, 0, 0),
            "minerals in");
        Refused(n => n["story"]!["fuel_cost"] = 256, "fuel cost");   // a BYTE, as UQM saves it
        Assert.Equal(255, HostSave.FromJson(Change(n => n["story"]!["fuel_cost"] = 255), Systems, TestContent.Shapes).Story!.FuelCost);

        string Change(Action<System.Text.Json.Nodes.JsonNode> change)
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
            change(node);
            return node.ToJsonString();
        }
    }

    // Audit finding F59: a snapshot whose ship's place or star entry isn't on this player's star map is refused, as a
    // meeting's is, not left to throw where the client indexes the map.
    [Fact]
    public void ASnapshotsShipOffTheStarMapIsRefused()
    {
        int stars = Systems.Map.Stars.Count;
        var ship = new ShipSnapshot("p", "P", false, ShipKind.Flagship, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, false, Activity.Hyperspace);
        var sol = Systems[SolNumber];
        var good = new[]
        {
            ship,
            ship with { Activity = Activity.InnerSystem, SystemStar = SolNumber, InnerPlanet = 2, ZoomRadius = 1024 },
            ship with { Activity = Activity.Orbit, SystemStar = SolNumber, OrbitPlanet = 2, OrbitMoon = 0 },
            ship with { Entry = new StarEntryState(1, 0, 0, 0, 0, 0, stars - 1, 3) },
            ship with { Entry = new StarEntryState(1, 0, 0, 0, 0, 0, -1, 3, null, EntryKind.IntoQuasiSpace) },
        };
        var bad = new[]
        {
            ship with { SystemStar = stars },
            ship with { SystemStar = SolNumber, InnerPlanet = sol.Planets.Count },
            ship with { SystemStar = SolNumber, OrbitPlanet = 2, OrbitMoon = sol.Planets[2].NumPlanets },
            ship with { InnerPlanet = 0 },
            ship with { SystemStar = SolNumber, OrbitMoon = 0 },
            ship with { Entry = new StarEntryState(1, 0, 0, 0, 0, 0, stars, 3) },
        };
        long frame = 0;
        foreach (var s in good)
        {
            var sender = new SnapshotSender();
            sender.Record(new WorldSnapshot(++frame, 2155, 2, 17, new[] { s }));
            var me = Player("me");
            me.ReceiveSnapshot(sender.For(1));
            Assert.Equal(s, me.Snapshot!.Ships.Single());
        }
        foreach (var s in bad)
        {
            var sender = new SnapshotSender();
            sender.Record(new WorldSnapshot(++frame, 2155, 2, 17, new[] { s }));
            var me = Player("me");
            Assert.Throws<InvalidDataException>(() => me.ReceiveSnapshot(sender.For(1)));
            Assert.Null(me.Snapshot);
        }
        // A container's place too (its review): at a star and world of the map, or in space.
        var box = new ContainerSnapshot(1, "P", SolNumber, 2, 0, 0, 1);
        foreach (var (c, ok) in new[] { (box, true), (box with { Star = null, InnerPlanet = null }, true),
                     (box with { Star = stars }, false), (box with { InnerPlanet = sol.Planets.Count }, false),
                     (box with { Star = null }, false) })
        {
            var sender = new SnapshotSender();
            sender.Record(new WorldSnapshot(++frame, 2155, 2, 17, new[] { ship }, Containers: new[] { c }));
            var me = Player("me");
            if (ok)
            {
                me.ReceiveSnapshot(sender.For(1));
                Assert.Equal(c, me.Snapshot!.Containers!.Single());
            }
            else
                Assert.Throws<InvalidDataException>(() => me.ReceiveSnapshot(sender.For(1)));
        }
    }

    // A connection that already has a player, joined or watching its intro, is answered AlreadyPresent whatever its
    // hello's version, as before the handshake's packets (the endgame plan's item 9, review round 2): the version check
    // is for newcomers.
    [ContentFact]
    public void AConnectionAlreadyInIsAnsweredSoWhateverItsHellosVersion()
    {
        var host = NewHost();
        var logs = new List<string>();
        host.Logged += logs.Add;
        Assert.Equal(JoinResult.Joined, host.Hello(5, Protocol.EncodeHandshake(new Protocol.Hello("guest", "Guest", false)))!.Result);
        Assert.Equal(JoinResult.Intro, host.Hello(6, Protocol.EncodeHandshake(new Protocol.Hello("x", "X", true)))!.Result);
        foreach (var (peer, id) in new[] { (5L, "guest"), (6L, "x") })
        {
            var other = Protocol.EncodeHandshake(new Protocol.Hello("other", "Other", false), Protocol.Version + 1);
            var again = host.Hello(peer, other)!;
            Assert.Equal((JoinResult.AlreadyPresent, id), (again.Result, again.PlayerId));
            Assert.DoesNotContain("Version mismatch", again.Message);
            Assert.Equal(Protocol.WelcomeAction.Ignore, Protocol.OnWelcome(again, alreadyIn: true));   // the guest stays (in, or watching its intro)
            // This version's second hello too, its body read for the log.
            Assert.Equal(JoinResult.AlreadyPresent, host.Hello(peer, Protocol.EncodeHandshake(new Protocol.Hello("other", "Other", false)))!.Result);
            Assert.True(host.InGame(peer));
        }
        Assert.Contains("Other (other): AlreadyPresent, peer 5 is already guest", logs);
        Assert.Null(host.World.Find("other"));
        Assert.Equal(2, host.Guests);

        // A host claiming another version (--hello-version, testing) checks hellos against it and says it in the
        // mismatch; the client claiming one reads a welcome against it.
        var claiming = NewHost();
        claiming.Version = Protocol.Version + 1;
        var refused = claiming.Hello(7, Protocol.EncodeHandshake(new Protocol.Hello("g", "G", false)))!;
        Assert.Equal($"Version mismatch: host {Protocol.Version + 1}, you {Protocol.Version}.", refused.Message);
        Assert.Equal(JoinResult.Joined, claiming.Hello(8, Protocol.EncodeHandshake(new Protocol.Hello("g", "G", false), Protocol.Version + 1))!.Result);
        var read = Protocol.ReadWelcome(Protocol.EncodeHandshake(refused, Protocol.Version + 1), Protocol.Version + 1);
        Assert.Equal(refused, read);
        Assert.Equal($"Version mismatch: host {Protocol.Version}, you {Protocol.Version + 1}.",
            Protocol.ReadWelcome(Protocol.EncodeHandshake(refused), Protocol.Version + 1).Message);
    }

    [ContentFact]
    public void StartingInHyperspaceNeedsTheHostToBeInHyperspace()
    {
        var host = NewHost();
        Assert.Equal("Starting in hyperspace at 1752:1430", host.StartAt(1752, 1430));
        Assert.Equal((1752, 1430), ((int)host.World.Host.Ship.Flight.UniverseX, (int)host.World.Host.Ship.Flight.UniverseY));
        Assert.Null(host.World.Host.Ship.Flight.StarJustLeft);

        host.StartInOrbit(SolNumber, 2, null);
        Assert.Equal(Activity.Orbit, host.World.Host.Ship.Activity);
        Assert.Throws<InvalidOperationException>(() => host.StartAt(100, 200));   // in orbit: left alone
        Assert.Equal(Activity.Orbit, host.World.Host.Ship.Activity);
        Assert.Throws<ArgumentException>(() => host.StartInOrbit(SolNumber, 40, null));
    }

    [ContentFact]
    public void ALoadedGameIsTheSavesHosts()
    {
        var host = NewHost("original");
        var loaded = HostSession.Load(host.SaveJson()!, "Renamed", Systems, TestContent.Shapes);
        Assert.Equal("original", loaded.HostId);
        Assert.True(loaded.World.Host.Present);
        Assert.Equal("Renamed", loaded.World.Host.Name);
    }

    [ContentFact]
    public void InOrbitTheKeysGoToTheMenuAndNavigateHoldsTheActionKey()
    {
        var host = NewHost();
        host.StartInOrbit(SolNumber, 2, 1);   // Luna
        var player = Player("host");
        var logs = new List<string>();
        player.Logged += logs.Add;
        player.Observe(host.World.Snapshot());
        Assert.Equal(PlayerScreen.Orbit, player.Screen);
        Assert.NotNull(player.OrbitMenu);

        Assert.Equal(ShipInput.None, player.NextInput(ShipInput.Thrust));   // the keys go to the menu
        // Navigate is the fifth entry: leaving holds the action key for a few frames.
        for (int i = 0; i < 4; ++i)
            player.PressMenu(MenuKey.Down);
        player.PressMenu(MenuKey.Select);
        Assert.Equal("Leaving orbit...", player.OrbitMessage);
        Assert.Contains("Leaving orbit", logs);
        for (int i = 0; i < PlayerSession.LeaveFrames; ++i)
            Assert.Equal(ShipInput.Action, player.NextInput(ShipInput.None));
        for (int i = 0; i < 4; ++i)
            player.Observe(host.Step(ShipInput.Action));
        Assert.Equal(PlayerScreen.System, player.Screen);
        Assert.Null(player.OrbitMenu);
        Assert.Contains(logs, l => l.StartsWith("Saw host InnerSystem at frame "));
        Assert.Equal(ShipInput.Thrust, player.NextInput(ShipInput.Thrust));
    }

    [ContentFact]
    public void TheStatusSaysWhereEveryoneIs()
    {
        var host = NewHost();
        host.Hello(2, "guest", "Guest", Protocol.Version);
        var player = Player("guest");
        player.Status = "Playing.";
        player.Observe(host.Step(ShipInput.None));
        var lines = player.StatusLines();
        Assert.Equal("Attack on Crateris", lines[0]);
        Assert.Contains("Playing.", lines);
        Assert.Contains("You: hyperspace 175.2 : 145.0", lines);
        Assert.Contains("Crew 10, landers 1, minerals 0 / 500, bio 0, 0 RU, 0 Cr", lines);
        Assert.Contains(lines, l => l.StartsWith("  Host (host, flagship)"));
        Assert.Contains("Arrows: turn and thrust; Esc: the menu", lines);
        player.Notify("Hello", seconds: 1);
        Assert.Contains("Hello", player.StatusLines());
        player.Advance(1.5);
        Assert.DoesNotContain("Hello", player.StatusLines());
    }

    [Fact]
    public void ALongNoticeIsSplitIntoPagesBetweenParagraphsThenLinesSentencesAndWords()
    {
        string Words(int n, string end = ".") => string.Join(" ", Enumerable.Range(0, n).Select(i => $"word{i % 10}")) + end;
        void Fit(IEnumerable<string> pages) =>
            Assert.All(pages, p => Assert.InRange(PlayerSession.NoticeLines(p), 1, PlayerSession.NoticePageLines));
        // Paragraphs share a page while they fit (however many blank lines between them; an indent kept).
        string paragraph = Words(6);   // 41 characters: two lines
        Assert.Equal(new[] { $"Heading:\n  {paragraph}\n\n{paragraph}\n\n{paragraph}", paragraph },
            PlayerSession.NoticePages($"Heading:\n  {paragraph}\n\n\n{paragraph}\n \n\n{paragraph}\n\n{paragraph}\n"));
        // One too long for a page between its lines (a line each: the commander's closing lines).
        var lines = Enumerable.Range(1, 12).Select(i => $"line {i}").ToList();
        Assert.Equal(new[] { string.Join("\n", lines.Take(9)), string.Join("\n", lines.Skip(9)) },
            PlayerSession.NoticePages(string.Join("\n", lines)));
        // A line too long for a page at its sentences' ends.
        string sentence = Words(10);   // 60: three lines
        var bySentence = PlayerSession.NoticePages(string.Join(" ", Enumerable.Repeat(sentence, 5)));
        Fit(bySentence);
        Assert.Equal(new[] { $"{sentence} {sentence} {sentence}", $"{sentence} {sentence}" }, bySentence);   // 182 characters: nine lines
        // A sentence too long for a page between its words, and a word too long for one in pieces.
        string longest = Words(60, "");
        var byWord = PlayerSession.NoticePages(longest);
        Fit(byWord);
        Assert.True(byWord.Count > 1);
        Assert.Equal(longest, string.Join(" ", byWord));
        string word = new('x', 500);
        var byPiece = PlayerSession.NoticePages(word);
        Fit(byPiece);
        Assert.Equal(word, string.Concat(byPiece));
        // Windows' line ends are lines too.
        string big = Words(25);
        Assert.Equal(new[] { big, big }, PlayerSession.NoticePages($"{big}\r\n\r\n{big}"));
        // A notice that fits is its own page, as it is; so is nothing but blank space.
        Assert.Equal(new[] { "  a\n\n\nb " }, PlayerSession.NoticePages("  a\n\n\nb "));
        string blank = new(' ', 500);
        Assert.Equal(new[] { blank }, PlayerSession.NoticePages(blank));
        // Blank space makes no page of its own.
        var afterBlank = PlayerSession.NoticePages($"  \n{new string('z', 250)} end");
        Assert.DoesNotContain(afterBlank, p => p.Trim() == "");
        Assert.Equal($"{new string('z', 250)}end", string.Concat(afterBlank).Replace(" ", ""));
    }

    [ContentFact]
    public void ANoticeThatFitsOnlySqueezedIsShownSqueezed()
    {
        // Too many lines as it is, one page with its blank lines squeezed: that page is shown.
        var player = Player("guest");
        string text = "Heading:\n\n\n\n\n\n\n\nbody one\nbody two\nbody three";
        Assert.True(PlayerSession.NoticeLines(text) > PlayerSession.NoticePageLines);
        player.Notify(text);
        Assert.Equal("Heading:\n\nbody one\nbody two\nbody three", player.Notice);
        Assert.Equal(PlayerSession.NoticePages(text), new[] { player.Notice });
    }

    [ContentFact]
    public void ALongNoticeIsShownAPageAtATimeForAsLongAsItTakesToRead()
    {
        var player = Player("guest");
        string text = string.Join("\n\n", Enumerable.Range(0, 3).Select(i => new string((char)('a' + i), 150)));
        var pages = PlayerSession.NoticePages(text);
        Assert.Equal(3, pages.Count);
        void ShownInTurn(double each)
        {
            for (int i = 0; i < pages.Count; ++i)
            {
                Assert.Equal($"{pages[i]}\n({i + 1}/3)", player.Notice);
                Assert.Contains(player.Notice, player.StatusLines());
                player.Advance(each - 0.5);
                Assert.Equal($"{pages[i]}\n({i + 1}/3)", player.Notice);   // still being read
                player.Advance(0.6);
            }
            Assert.Equal("", player.Notice);
        }
        player.Notify(text, seconds: 1);
        ShownInTurn(150 / PlayerSession.ReadingPace);
        // Asked to show for longer: each page its share.
        player.Notify(text, seconds: 60);
        ShownInTurn(20);
        // A new notice puts the rest of a long one away.
        player.Notify(text);
        player.Notify("Hello");
        Assert.Equal("Hello", player.Notice);
        player.Advance(PlayerSession.NoticeSeconds + 0.1);
        Assert.Equal("", player.Notice);
    }

    [ContentFact]
    public void AFirstTimeGuestUndocksOnceAfterItsScene()
    {
        var host = NewHost();
        host.Hello(3, "guest", "Guest", Protocol.Version);
        var player = Player("guest");
        int told = 0;
        for (int i = 0; i < PlayerSession.UndockFrames + 5; ++i)
        {
            player.Observe(host.Step(ShipInput.None));
            if (player.UndockTick())
            {
                told++;
                host.GuestUndockShown(3);
            }
        }
        Assert.Equal(1, told);
        Assert.True(player.UndockDone);
        Assert.False(player.Undocking);
    }

    [ContentFact]
    public void TheScreenStaysOnHyperspaceWhileTheEntryPlays()
    {
        var host = NewHost();
        host.StartAt(1752, 1430);   // just south of Sol
        var player = Player("host");
        int frames = 0;
        while (host.World.Host.Ship.Activity == Activity.Hyperspace && frames++ < 200)
            player.Observe(host.Step(ShipInput.Thrust));
        Assert.Equal(Activity.OuterSystem, host.World.Host.Ship.Activity);
        var entry = player.Me!.Entry!;
        Assert.Equal(host.World.Frame, entry.ContactFrame);
        int shown = 0;
        while (player.Screen == PlayerScreen.Hyperspace && shown < 100)
        {
            shown++;
            player.Observe(host.Step(ShipInput.Thrust));
        }
        // The contact frame, then one frame for each step of the entry.
        Assert.Equal(entry.Steps + 1, shown);
        Assert.Equal(StarEntry.Turns(entry.Facing, TestContent.Shapes.HyperFlagship.Count), entry.Steps);
        Assert.Equal(PlayerScreen.System, player.Screen);
        Assert.Null(player.Me!.Entry);
    }

    [ContentFact]
    public void WhileYourEntryPlaysNothingIsSentAndTheStatusSaysSo()
    {
        var host = NewHost();
        host.StartAt(1752, 1430);
        var player = Player("host");
        for (int i = 0; i < 200 && host.World.Host.Ship.Activity == Activity.Hyperspace; ++i)
            player.Observe(host.Step(player.NextInput(ShipInput.Thrust)));
        Assert.True(player.Entering);
        Assert.Equal(ShipInput.None, player.NextInput(ShipInput.Thrust | ShipInput.Left));
        var lines = player.StatusLines();
        Assert.Contains(lines, l => l.StartsWith("You: entering star 82"));
        Assert.DoesNotContain("Arrows: turn and thrust; Esc: the menu", lines);
        // Held keys during the entry don't carry into the system after it.
        while (player.Entering)
            player.Observe(host.Step(player.NextInput(ShipInput.Thrust | ShipInput.Left)));
        var arrival = host.World.Host.Ship.Ip!;
        var (location, facing) = (arrival.Location, arrival.Facing);
        for (int i = 0; i < host.World.Settings.InputDelayFrames; ++i)
            player.Observe(host.Step(player.NextInput(ShipInput.None)));
        Assert.Equal((location, facing), (arrival.Location, arrival.Facing));
    }

    [ContentFact]
    public void AGuestJoiningDuringTheHostsEntryGoesInWithIt()
    {
        var host = NewHost();
        host.StartAt(1752, 1430);
        for (int i = 0; i < 200 && host.World.Host.Ship.Activity == Activity.Hyperspace; ++i)
            host.Step(ShipInput.Thrust);
        var entry = host.World.Host.Ship.Entry!;
        host.Step(ShipInput.None);
        host.Hello(4, "guest", "Guest", Protocol.Version);
        var guest = host.World.Find("guest")!.Ship;
        Assert.Equal(entry with { Following = "host" }, guest.Entry);
        // It rides in with the flagship: entering, but drawn only once, and
        // its undocking scene waits for the system.
        var player = Player("guest");
        player.Observe(host.World.Snapshot());
        Assert.True(player.Entering);
        Assert.Equal(new[] { "host" }, player.Entries.Drawn.Select(e => e.Ship.Id));
        Assert.False(player.UndockTick());
        Assert.False(player.Undocking);
        var at = guest.Ip!.Location;
        host.Step(ShipInput.None);
        Assert.Equal(at, guest.Ip!.Location);   // waiting with the flagship
        while (host.World.Host.Ship.Entry != null)
            host.Step(ShipInput.None);
        Assert.Null(guest.Entry);               // both arrive together
    }

    // ------------------------------------------------------------ the intro (the endgame plan's item 9)

    [ContentFact]
    public void AFirstJoinWatchesTheIntroThenItsShipJoinsAtTheHostsPlaceAsItIsThen()
    {
        var host = NewHost();
        var log = new List<string>();
        host.Logged += log.Add;
        var welcome = host.Hello(3, "guest", "Guest", Protocol.Version, intro: true);
        Assert.Equal((JoinResult.Intro, Protocol.IntroWelcome, "guest"), (welcome.Result, welcome.Message, welcome.PlayerId));
        Assert.Equal(Protocol.WelcomeAction.Join, Protocol.OnWelcome(welcome, alreadyIn: false));
        // No ship yet: not in the world nor the save, sent no snapshot; it holds its place and its connection.
        Assert.Null(host.World.Find("guest"));
        Assert.Equal(new[] { "guest" }, host.World.WatchingIntro);
        Assert.True(host.InGame(3) && host.WatchingIntro(3));
        Assert.Empty(host.GuestPeers);
        Assert.Equal(1, host.Guests);
        Assert.DoesNotContain("guest", host.SaveJson()!);
        // The client shows the intro alone, its end said once.
        var player = Player("guest");
        player.PlayIntro();
        Assert.Equal(PlayerScreen.Intro, player.Screen);
        // What's said meanwhile isn't shown over it, and waits for its end however long it plays.
        player.Status = "Connected.";
        player.Notify("Hello");
        player.Advance(100);
        Assert.Empty(player.MessageLines());
        // The host flies on meanwhile: the ship joins where the host is as the intro ends.
        for (int i = 0; i < 48; ++i)
            host.Step(ShipInput.Thrust);
        var at = host.World.Host.Ship.Flight;
        Assert.True(player.IntroOver());
        Assert.False(player.IntroOver());
        var joined = host.GuestIntroShown(3)!;
        Assert.Equal((JoinResult.Joined, Protocol.Describe(JoinResult.Joined), "guest"), (joined.Result, joined.Message, joined.PlayerId));
        Assert.Equal(Protocol.WelcomeAction.Join, Protocol.OnWelcome(joined, alreadyIn: true, watchingIntro: true));
        Assert.Equal(Protocol.WelcomeAction.Ignore, Protocol.OnWelcome(joined, alreadyIn: true));
        var ship = host.World.Find("guest")!;
        Assert.Equal((at.LogX, at.LogY, at.Facing), (ship.Ship.Flight.LogX, ship.Ship.Flight.LogY, ship.Ship.Flight.Facing));
        Assert.True(ship.Present && ship.UndockPending);
        Assert.Empty(host.World.WatchingIntro);
        Assert.Equal(new long[] { 3 }, host.GuestPeers);
        Assert.False(host.WatchingIntro(3));
        Assert.Null(host.GuestIntroShown(3));   // said once
        Assert.Contains("Guest (guest): Intro", log);
        Assert.Contains("Guest (guest): the intro is over, Joined", log);
        // Then its undocking scene, as any first join's.
        player.Observe(host.Step(ShipInput.None));
        Assert.True(player.UndockTick() || player.Undocking);
        Assert.Equal(new[] { "Connected.", "F1: the keys", "Hello" }, player.MessageLines().Take(3));
        Assert.Contains("Undocking from Host's flagship...", player.MessageLines());
    }

    [ContentFact]
    public void ARejoinWatchesNoIntro()
    {
        var host = NewHost();
        host.Hello(3, "guest", "Guest", Protocol.Version, intro: true);
        host.GuestIntroShown(3);
        host.GuestLeft(3);
        var back = host.Hello(4, "guest", "Guest", Protocol.Version, intro: true);
        Assert.Equal(JoinResult.Rejoined, back.Result);
        Assert.Empty(host.World.WatchingIntro);
        Assert.Equal(new long[] { 4 }, host.GuestPeers);
        // Nor is one shown to a client that skips it (--skip-intro): its first join is at once.
        Assert.Equal(JoinResult.Joined, host.Hello(5, "other", "Other", Protocol.Version).Result);
    }

    [ContentFact]
    public void ADisconnectMidIntroMakesNoShipAndTheNextJoinPlaysTheIntroAgain()
    {
        var host = NewHost();
        var log = new List<string>();
        host.Logged += log.Add;
        host.Hello(3, "guest", "Guest", Protocol.Version, intro: true);
        host.Step(ShipInput.None);
        host.GuestLeft(3);
        Assert.Null(host.World.Find("guest"));
        Assert.Empty(host.World.WatchingIntro);
        Assert.Equal(0, host.Guests);
        Assert.False(host.InGame(3));
        Assert.Contains("guest left during the intro, before their ship joined", log);
        Assert.Null(host.GuestIntroShown(3));   // an end said after the disconnect makes nothing
        Assert.Null(host.World.Find("guest"));
        Assert.DoesNotContain("guest", host.SaveJson()!);
        // Back: a first join again, the intro again.
        Assert.Equal(JoinResult.Intro, host.Hello(4, "guest", "Guest", Protocol.Version, intro: true).Result);
        Assert.Equal(JoinResult.Joined, host.GuestIntroShown(4)!.Result);
    }

    [ContentFact]
    public void APlayerWatchingTheIntroHoldsTheirPlaceInTheGame()
    {
        var host = NewHost();
        host.Hello(1, "a", "A", Protocol.Version);
        host.Hello(2, "b", "B", Protocol.Version);
        Assert.Equal(JoinResult.Intro, host.Hello(3, "c", "C", Protocol.Version, intro: true).Result);
        // Four with the host: no room for a fifth, whether it watches the intro or not.
        Assert.Equal(JoinResult.Full, host.Hello(4, "d", "D", Protocol.Version, intro: true).Result);
        Assert.Equal(JoinResult.Full, host.Hello(5, "d", "D", Protocol.Version).Result);
        Assert.Equal(JoinResult.Full, host.World.Join("d", "D"));
        // The same player again on another connection is already here.
        Assert.Equal(JoinResult.AlreadyPresent, host.Hello(6, "c", "C", Protocol.Version, intro: true).Result);
        Assert.Equal(JoinResult.AlreadyPresent, host.World.Join("c", "C"));
        Assert.Equal(JoinResult.Joined, host.GuestIntroShown(3)!.Result);
    }

    [ContentFact]
    public void AJoinDuringAStoryPausePlaysTheIntroThenWatchesThePause()
    {
        var host = NewHost();
        var world = host.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var pause = world.StartStoryPause(world.Host, "a test's pause", 0, "comandr", new() { ["STARBASE_VISITED"] = 0 })!;
        Assert.NotNull(pause);
        host.Step(ShipInput.None);
        Assert.Equal(JoinResult.Intro, host.Hello(3, "guest", "Guest", Protocol.Version, intro: true).Result);
        host.Step(ShipInput.None);
        Assert.Empty(host.TalkUpdates());   // nothing sent while it watches the intro
        Assert.Equal(JoinResult.Joined, host.GuestIntroShown(3)!.Result);
        Assert.Same(pause, world.StoryShown);
        // Then it watches the pause's talk as any joiner does (row 2), the host replying.
        var player = Player("guest");
        player.Observe(host.Step(ShipInput.None));
        var (peer, data) = Assert.Single(host.TalkUpdates());
        Assert.Equal(3, peer);
        player.ShowTalk(TalkView.Decode(data));
        Assert.Equal(PlayerScreen.Comm, player.Screen);
        Assert.True(player.StoryPaused && !player.Replying);
    }

    [ContentFact]
    public void AFirstJoinWithTheHostHypnotisedPlaysTheIntroThenTheHostsLog()
    {
        var host = NewHost();
        host.World.MeetingTalks = MeetingTests.SilentTalks(host.World);
        host.StartAt(5000, 5000);
        var ship = host.World.Host.Ship;
        ship.Hypnotized = true;
        var c = host.World.Clock;
        ship.Journey = new HypnosisJourney(316, 0, (new GameDate(c.Year, c.Month, c.Day), c.FramesIntoDay));
        host.Step(ShipInput.None);
        Assert.Equal(JoinResult.Intro, host.Hello(3, "guest", "Guest", Protocol.Version, intro: true).Result);
        Assert.Empty(host.JourneyUpdates());   // no log while the intro plays
        var welcome = host.GuestIntroShown(3)!;
        Assert.Equal((JoinResult.Joined, Protocol.DescribeAboard(JoinResult.Joined)), (welcome.Result, welcome.Message));
        Assert.True(host.World.Find("guest")!.Ship.Aboard);   // aboard the flagship, as row 94's first join
        host.Step(ShipInput.None);
        var (peer, entries) = Assert.Single(host.JourneyUpdates());
        Assert.Equal(3, peer);
        var player = Player("guest");
        player.ShowJourney(entries);
        Assert.Equal(PlayerScreen.HypnosisLog, player.Screen);
    }

    [ContentFact]
    public void TheVictoryDuringAnIntroTakesOverTheScreenAndMakesNoShip()
    {
        var host = NewHost();
        host.Hello(1, "a", "A", Protocol.Version);
        Assert.Equal(JoinResult.Intro, host.Hello(3, "guest", "Guest", Protocol.Version, intro: true).Result);
        var player = Player("guest");
        player.PlayIntro();
        host.StartEnding();
        host.Step(ShipInput.None);
        Assert.True(host.World.Won);
        var (_, guests) = host.TakeBattleNotices();
        var told = guests.Where(g => g.Peer == 3).Select(g => g.Notice).ToList();
        var victory = Assert.Single(told);
        Assert.Equal(BattleNoticeKind.Victory, victory.Kind);
        Assert.Equal(host.World.VictoryFlagship, victory.Flagship);
        player.ShowBattleNotice(victory);
        Assert.Equal(PlayerScreen.GameOver, player.Screen);
        Assert.True(player.Won);
        Assert.False(player.IntroOver());   // the ending has the screen: no ship asked for
        Assert.Null(host.GuestIntroShown(3));
        Assert.Null(host.World.Find("guest"));
        Assert.True(host.InGame(3));
        // Its connection closing then takes it out quietly.
        host.GuestLeft(3);
        Assert.Empty(host.World.WatchingIntro);
    }

    [ContentFact]
    public void ALossDuringAnIntroTakesOverTheScreenAndMakesNoShip()
    {
        // Reading (bo): the game over during someone's intro takes over their screen as the victory does.
        var host = NewHost();
        host.Hello(1, "a", "A", Protocol.Version);
        Assert.Equal(JoinResult.Intro, host.Hello(3, "guest", "Guest", Protocol.Version, intro: true).Result);
        var player = Player("guest");
        player.PlayIntro();
        host.World.LoseTheGameForTests();
        host.Step(ShipInput.None);
        Assert.True(host.World.GameOver);
        Assert.False(host.World.Won);
        var (_, guests) = host.TakeBattleNotices();
        var told = guests.Where(g => g.Peer == 3).Select(g => g.Notice).ToList();
        var over = Assert.Single(told);
        Assert.Equal(BattleNoticeKind.GameOver, over.Kind);
        Assert.Equal(BattleNotice.GameOverText(GameLoss.FlagshipLost), over.Text);
        player.ShowBattleNotice(over);
        Assert.Equal(PlayerScreen.GameOver, player.Screen);
        Assert.False(player.Won);
        Assert.False(player.IntroOver());   // the game over has the screen: no ship asked for
        Assert.Null(host.GuestIntroShown(3));
        Assert.Null(host.World.Find("guest"));
        Assert.True(host.InGame(3));
        host.GuestLeft(3);
        Assert.Empty(host.World.WatchingIntro);
    }

    [Fact]
    public void TheAboutScreenIsntOpenedUnderTheLogTheIntroOrTheGamesEnd()
    {
        // F1 doesn't open the about screen where a screen drawn over it would leave it taking the keys unseen (the
        // captain's log, the intro, the ending or the game over's words; the intro's and the ending's review round 1),
        // and it's closed as one comes up; everywhere else it opens.
        var covering = new[] { PlayerScreen.HypnosisLog, PlayerScreen.Intro, PlayerScreen.GameOver };
        foreach (var screen in Enum.GetValues<PlayerScreen>())
            Assert.Equal(covering.Contains(screen), PlayerSession.CoversAbout(screen));
    }

    [Fact]
    public void TheIntroTakesTheMenuKeysAndTheShipNone()
    {
        // While the intro plays, the menu keys (a script's too) go to its slides, once each, and the ship takes no
        // keys; once over, they're the game's again.
        var player = Player("host", InputScript.Parse("cancel:1,thrust:5"));
        player.PlayIntro();
        Assert.Equal(ShipInput.None, player.NextInput(ShipInput.None));   // the script's cancel
        Assert.Equal(new[] { MenuKey.Cancel }, player.TakeEndingKeys());
        Assert.Empty(player.TakeEndingKeys());
        Assert.Equal(ShipInput.None, player.NextInput(ShipInput.Thrust));
        player.PressMenu(MenuKey.Select);
        player.PressMenu(MenuKey.Select, repeat: true);
        Assert.Equal(new[] { MenuKey.Select }, player.TakeEndingKeys());
        Assert.True(player.IntroOver());
        player.PressMenu(MenuKey.Select);
        Assert.Empty(player.TakeEndingKeys());
    }

    // UQM's InitGameStructures: IN_INTERPLANETARY | START_INTERPLANETARY at SOL_X, SOL_Y, then ExploreSolarSys.
    [ContentFact]
    public void ANewGameBeginsInTheSolSystemAndItsGuestsWithIt()
    {
        const int sol = 82;
        var host = NewHost();
        host.BeginInSystem();
        var ship = host.World.Host.Ship;
        var arrival = SystemTransition.Arrive(Systems.Map.Stars[sol]);
        Assert.Equal((Activity.OuterSystem, (int?)sol), (ship.Activity, ship.SystemStar));
        Assert.Equal((arrival.Location, arrival.Facing), (ship.Ip!.Location, ship.Ip.Facing));
        Assert.Null(ship.Entry);   // no spin into the star, no keys held for one
        // It stays there and flies at once: up, towards the sun.
        for (int i = 0; i < 48; ++i)
            host.Step(ShipInput.Thrust);
        Assert.Equal(sol, ship.SystemStar);
        Assert.True(ship.Ip.Location.Y < arrival.Location.Y);
        // A guest joining for the first time comes in beside it.
        host.Hello(5, "guest", "Guest", Protocol.Version);
        Assert.Equal(sol, host.World.Find("guest")!.Ship.SystemStar);

        // Sol's groups (the drone's orbit) aren't the same in every game, though each starts on the same frame.
        var draws = Enumerable.Range(0, 8).Select(_ =>
        {
            var h = NewHost();
            h.BeginInSystem();
            h.Step(ShipInput.None);
            var groups = h.World.Snapshot().Groups!;
            Assert.NotEmpty(groups);
            return string.Join(";", groups);
        });
        Assert.True(draws.Distinct().Count() > 1);

        // A loaded game stays where it was saved, and so does a host put elsewhere.
        var hyper = NewHost();
        var loaded = HostSession.Load(hyper.SaveJson()!, "Host", Systems, TestContent.Shapes);
        loaded.BeginInSystem();
        Assert.Equal(Activity.Hyperspace, loaded.World.Host.Ship.Activity);
        hyper.StartAt(1000, 1000);
        hyper.BeginInSystem();
        Assert.Equal(Activity.Hyperspace, hyper.World.Host.Ship.Activity);
    }

    [ContentFact]
    public void ANewGameStartsWithTheIntroOnTheHostsScreenTheGameWaitingForIt()
    {
        var host = NewHost();
        // A new game's, not a loaded one's, nor at a testing start or with --skip-intro.
        Assert.True(host.StartsWithIntro(testingStart: false, skip: false));
        Assert.False(host.StartsWithIntro(testingStart: true, skip: false));
        Assert.False(host.StartsWithIntro(testingStart: false, skip: true));
        var loaded = HostSession.Load(host.SaveJson()!, "Host", Systems, TestContent.Shapes);
        Assert.False(loaded.NewGame);
        Assert.False(loaded.StartsWithIntro(testingStart: false, skip: false));
        var log = new List<string>();
        host.Logged += log.Add;
        Assert.True(host.BeginHostIntro());
        Assert.False(host.BeginHostIntro());
        Assert.True(host.HostIntro && host.World.HostPaused);
        Assert.False(host.TogglePause());   // the pause key can't lift it meanwhile
        var me = Player("host");
        me.PlayIntro();
        var start = host.World.Host.Ship.Flight;
        var (x, y, clock) = (start.LogX, start.LogY, host.World.Clock.ToString());
        for (int i = 0; i < 48; ++i)
            me.Observe(host.Step(ShipInput.Thrust));
        Assert.Equal(PlayerScreen.Intro, me.Screen);
        Assert.True(me.HostPaused);
        Assert.Equal((x, y, clock), (host.World.Host.Ship.Flight.LogX, host.World.Host.Ship.Flight.LogY, host.World.Clock.ToString()));
        // A guest joining meanwhile watches its own intro, then waits with the rest.
        Assert.Equal(JoinResult.Intro, host.Hello(3, "guest", "Guest", Protocol.Version, intro: true).Result);
        Assert.Equal(JoinResult.Joined, host.GuestIntroShown(3)!.Result);
        Assert.True(host.World.HostPaused);
        // Its end starts the game.
        Assert.True(me.IntroOver());
        host.HostIntroShown();
        Assert.False(host.HostIntro || host.World.HostPaused);
        for (int i = 0; i < 48; ++i)
            host.Step(ShipInput.Thrust);
        Assert.NotEqual((x, y), (host.World.Host.Ship.Flight.LogX, host.World.Host.Ship.Flight.LogY));
        Assert.Equal(new[] { "New game: the intro plays on the host's screen, the game waiting for it",
            "The host's intro is over: the game starts" }, log.Where(l => l.Contains("intro")).Except(log.Where(l => l.StartsWith("Guest"))));
        Assert.True(host.TogglePause());
    }
}
