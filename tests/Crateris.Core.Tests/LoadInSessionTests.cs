// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// Loading in a session (stage 6a item 4, the stage 6 plan's rule 4): the
/// host's world replaced by a save, the server and its connections kept;
/// every guest told and rejoining through the join path (a player the save
/// holds where the save has their ship, one it doesn't as a first join, the
/// intro first if their client plays it); the host with no intro; a finale
/// save's step; a load that fails leaving the game as it was; the hold and
/// the old game's pending state gone; the old game's input and snapshots
/// dropped on both sides; a guest's session afresh.
/// </summary>
[Trait("Topic", "world")]
public class LoadInSessionTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);

    private static HostSession NewHost(string id = "host") =>
        HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), id, "Host", Systems, TestContent.Shapes);

    // A guest's hello as it comes from the network, rejoining after load GAME (0: a connection's first hello).
    private static byte[] HelloPacket(string id, string name, bool intro = false, int game = 0) =>
        Protocol.EncodeHandshake(new Protocol.Hello(id, name, intro, game));

    /// <summary>A saved game (another game than the running one) holding guest "a", gone, waiting at 3000:3000.</summary>
    private static (string Json, GameWorld World) SaveWithGuestA()
    {
        var saved = NewHost();
        Assert.Equal(JoinResult.Joined, saved.Hello(1, "a", "A", Protocol.Version).Result);
        saved.World.UndockShown("a");
        saved.World.Find("a")!.Ship.Flight.PlaceAtUniverse(3000, 3000);
        saved.GuestLeft(1);
        return (saved.SaveJson()!, saved.World);
    }

    private static void Frames(HostSession host, int frames)
    {
        for (int i = 0; i < frames; ++i)
            host.Step(ShipInput.None);
    }

    [ContentFact]
    public void TheWorldIsReplacedAndEveryGuestRejoinsThroughTheJoinPath()
    {
        var (json, savedWorld) = SaveWithGuestA();
        var host = NewHost();
        var log = new List<string>();
        host.Logged += log.Add;
        Assert.Equal(JoinResult.Joined, host.Hello(1, "a", "A", Protocol.Version).Result);
        Assert.Equal(JoinResult.Intro, host.Hello(2, "b", "B", Protocol.Version, intro: true).Result);   // watching their intro
        Assert.Equal(JoinResult.Joined, host.Hello(3, "c", "C", Protocol.Version).Result);
        Frames(host, 30);
        var old = host.World;
        Assert.NotEqual(savedWorld.GameId, old.GameId);

        var told = host.LoadInSession(json, Systems, TestContent.Shapes);

        // Every guest told, the one watching their intro too; none in the game until they say hello again.
        Assert.Equal(new long[] { 1, 2, 3 }, told.OrderBy(p => p));
        Assert.NotSame(old, host.World);
        Assert.Equal((1, savedWorld.GameId, savedWorld.Frame), (host.Game, host.World.GameId, host.World.Frame));
        Assert.Equal(0, host.Guests);
        Assert.All(told, p => Assert.False(host.InGame(p)));
        Assert.Empty(host.World.WatchingIntro);
        // The host is the save's, back in it, with no intro (a loaded game).
        Assert.Equal("host", host.HostId);
        Assert.True(host.World.Host.Present);
        Assert.Equal("Host", host.World.Host.Name);
        Assert.False(host.NewGame);
        Assert.False(host.HostIntro);
        Assert.False(host.StartsWithIntro(testingStart: false, skip: false));
        Assert.False(host.World.HostPaused);
        Assert.Contains($"Loaded a saved game into the session (load 1, game {savedWorld.GameId}): 3 guests told, each to rejoin it", log);
        // Each guest's old player isn't in the new game: A is the save's, waiting; B and C aren't in it.
        Assert.False(host.World.Find("a")!.Present);
        Assert.Null(host.World.Find("b"));
        Assert.Null(host.World.Find("c"));

        // A rejoins where the save has its ship.
        var a = host.Hello(1, HelloPacket("a", "A", game: 1));
        Assert.Equal(JoinResult.Rejoined, a!.Result);
        var savedA = savedWorld.Find("a")!.Ship.Flight;
        var aNow = host.World.Find("a")!.Ship.Flight;
        Assert.Equal((savedA.LogX, savedA.LogY), (aNow.LogX, aNow.LogY));
        Assert.Contains($"A (a): Rejoined, in the loaded game, Hyperspace, log {savedA.LogX}:{savedA.LogY}", log);
        // B, new to the save, its client playing the intro: a first join, the intro first, then its ship.
        Assert.Equal(JoinResult.Intro, host.Hello(2, HelloPacket("b", "B", intro: true, game: 1))!.Result);
        Assert.Contains("B (b): Intro, in the loaded game", log);
        Assert.Equal(new[] { "b" }, host.World.WatchingIntro);
        Assert.Equal(JoinResult.Joined, host.GuestIntroShown(2)!.Result);
        // C, new to the save, its client playing no intro: a first join, undocking from the host.
        Assert.Equal(JoinResult.Joined, host.Hello(3, HelloPacket("c", "C", game: 1))!.Result);
        Assert.True(host.World.Find("c")!.UndockPending);
        Assert.Equal(3, host.Guests);
        Assert.All(told, p => Assert.True(host.InGame(p)));

        // The new game's snapshots start afresh: each guest is sent one in full, of the new game, which a guest's
        // session for that load takes.
        var snapshot = host.Step(ShipInput.None);
        Assert.Equal(savedWorld.Frame + 1, snapshot.Frame);
        var guest = new PlayerSession(Systems, null, "a", TestContent.Shapes.HyperFlagship.Count).ForLoadedGame(host.Game);
        guest.ReceiveSnapshot(host.SnapshotFor(1)!, host.Game);
        Assert.Equal((1, snapshot.Frame), (guest.SnapshotsFull, guest.Snapshot!.Frame));
        Assert.Equal((savedA.LogX, savedA.LogY), (guest.Me!.LogX, guest.Me.LogY));
    }

    [ContentFact]
    public void AHelloAnsweringAnEarlierLoadIsDroppedAndAGuestThatNeverAnswersIsLetGo()
    {
        var (json, _) = SaveWithGuestA();
        var host = NewHost();
        double now = 100;
        host.Clock = () => now;
        host.Hello(1, "a", "A", Protocol.Version);
        host.Hello(2, "d", "D", Protocol.Version);
        Assert.Equal(new long[] { 1, 2 }, host.LoadInSession(json, Systems, TestContent.Shapes).OrderBy(p => p));
        // A hello for no load (or an earlier one) from a connection told of load 1: dropped, the connection kept.
        Assert.Null(host.Hello(1, HelloPacket("a", "A", game: 0)));
        Assert.False(host.InGame(1));
        Assert.Empty(host.TakePeersToDrop());
        // A second load before A answers: A is told again, and its answer to the first is dropped too.
        Assert.Equal(new long[] { 1, 2 }, host.LoadInSession(json, Systems, TestContent.Shapes).OrderBy(p => p));
        Assert.Equal(2, host.Game);
        Assert.Null(host.Hello(1, HelloPacket("a", "A", game: 1)));
        Assert.Equal(JoinResult.Rejoined, host.Hello(1, HelloPacket("a", "A", game: 2))!.Result);
        // D never says hello again: its connection is closed after HelloSeconds, as a new connection's would be.
        var log = new List<string>();
        host.Logged += log.Add;
        now += HostSession.HelloSeconds - 1;
        host.TakePeersToDrop();
        Assert.DoesNotContain(log, l => l.StartsWith("Peer 2: no hello"));
        now += 1;
        Assert.Contains(2L, host.TakePeersToDrop());
        Assert.Contains($"Peer 2: no hello in {HostSession.HelloSeconds} s, closed", log);
        Assert.DoesNotContain(log, l => l.StartsWith("Peer 1: no hello"));
    }

    [ContentFact]
    public void TheOldGamesInputAndMessagesAreDroppedTheNewGamesTaken()
    {
        var (json, _) = SaveWithGuestA();
        var host = NewHost();
        host.Hello(1, "a", "A", Protocol.Version);
        Frames(host, 2);
        host.LoadInSession(json, Systems, TestContent.Shapes);
        // Before its hello: what the guest sent from the old game finds no player.
        Assert.Equal(TradeRefusal.NoOne, host.GuestGive(1, new Gift("a", "host", 1, new int[8], 0).Encode()));
        Assert.Equal(DeviceOutcome.NotNow, host.GuestUseDevice(1, 0));
        host.Hello(1, HelloPacket("a", "A", game: 1));
        var ship = host.World.Find("a")!.Ship.Flight;
        var at = (ship.LogX, ship.LogY);
        // Its old game's input (load 0), come late, is dropped; the new game's (load 1) is taken.
        for (int i = 0; i < 12; ++i)
        {
            host.GuestInput(1, host.World.Frame + 1, (int)ShipInput.Thrust, host.World.Frame, game: 0);
            host.Step(ShipInput.None);
        }
        Assert.Equal(at, (ship.LogX, ship.LogY));
        for (int i = 0; i < 12; ++i)
        {
            host.GuestInput(1, host.World.Frame + 1, (int)ShipInput.Thrust, host.World.Frame, game: 1);
            host.Step(ShipInput.None);
        }
        Assert.NotEqual(at, (ship.LogX, ship.LogY));
    }

    [ContentFact]
    public void AConnectionAfterTheLoadOrWithItsHelloOnTheWayJoinsTheLoadedGameAndPlays()
    {
        // Review round 1: a client joining after a load is told the load's number by its welcome, so it takes the
        // loaded game's snapshots and its input counts.
        var (json, savedWorld) = SaveWithGuestA();
        var host = NewHost();
        host.Hello(1, "c", "C", Protocol.Version);
        host.Connected(2);   // a connection whose hello is on its way at the load
        Assert.Equal(new long[] { 1 }, host.LoadInSession(json, Systems, TestContent.Shapes));
        foreach (var (peer, id, result) in new[] { (2L, "d", JoinResult.Joined), (3L, "e", JoinResult.Joined), (4L, "a", JoinResult.Rejoined) })
        {
            // A first hello (game 0, as a new client's): the welcome names the loaded game.
            var welcome = host.Hello(peer, HelloPacket(id, id.ToUpperInvariant()))!;
            Assert.Equal((result, 1), (welcome.Result, welcome.Game));
            Assert.True(host.InGame(peer));
            var me = new PlayerSession(Systems, null, id, TestContent.Shapes.HyperFlagship.Count);
            Assert.True(me.TakeUpGame(welcome.Game));
            Assert.Equal(1, me.Game);
            if (result == JoinResult.Joined)
                host.World.UndockShown(id);
            host.Step(ShipInput.None);
            me.ReceiveSnapshot(host.SnapshotFor(peer)!, host.Game);
            Assert.Equal((0, host.World.Frame), (me.SnapshotsOtherGame, me.Snapshot!.Frame));
            Assert.NotNull(me.Me);
            var ship = host.World.Find(id)!.Ship.Flight;
            var at = (ship.LogX, ship.LogY);
            for (int i = 0; i < 12; ++i)
            {
                host.GuestInput(peer, host.World.Frame + 1, (int)ShipInput.Thrust, me.Snapshot.Frame, me.Game);
                host.Step(ShipInput.None);
            }
            Assert.NotEqual(at, (ship.LogX, ship.LogY));
            // Once it has shown the game, another load reaches it only through ForLoadedGame.
            Assert.False(me.TakeUpGame(2));
            Assert.Equal(1, me.Game);
        }
        // The host's refusals name the game too.
        Assert.Equal(1, host.Hello(9, HelloPacket("", "Nobody"))!.Game);
    }

    [ContentFact]
    public void ADeviceUseAskedOfTheOldGameIsntMadeAndItsAnswerIsDropped()
    {
        var (json, _) = SaveWithGuestA();
        var host = NewHost();
        host.Hello(1, "a", "A", Protocol.Version);
        host.LoadInSession(json, Systems, TestContent.Shapes);
        host.Hello(1, HelloPacket("a", "A", game: 1));
        var log = new List<string>();
        host.Logged += log.Add;
        Assert.Equal(DeviceOutcome.NotNow, host.GuestUseDevice(1, 0, game: 0));
        Assert.DoesNotContain(log, l => l.StartsWith("a used the "));
        host.GuestUseDevice(1, 0, game: 1);
        Assert.Contains(log, l => l.StartsWith("a used the "));
        // The fresh session drops an answer to the old game's request: no message, the list not closed.
        var me = new PlayerSession(Systems, null, "a", TestContent.Shapes.HyperFlagship.Count).ForLoadedGame(1);
        me.DeviceUsed(DeviceOutcome.NotNow, game: 0);
        Assert.Equal("", me.FlightMessage);
        me.DeviceUsed(DeviceOutcome.NotNow, game: 1);
        Assert.NotEqual("", me.FlightMessage);
    }

    [ContentFact]
    public void ALoadThatFailsLeavesTheGameAsItWas()
    {
        var (json, _) = SaveWithGuestA();
        var host = NewHost();
        var log = new List<string>();
        host.Logged += log.Add;
        host.Hello(1, "a", "A", Protocol.Version);
        Assert.Equal(JoinResult.Intro, host.Hello(2, "b", "B", Protocol.Version, intro: true).Result);
        Frames(host, 5);
        var world = host.World;
        long frame = world.Frame;
        var damaged = json[..(json.Length / 2)];
        var otherVersion = json.Replace($"\"version\": {HostSave.Version},", "\"version\": 19,");
        Assert.NotEqual(json, otherVersion);
        foreach (var bad in new[] { damaged, otherVersion, "" })
        {
            Assert.ThrowsAny<Exception>(() => host.LoadInSession(bad, Systems, TestContent.Shapes));
            Assert.Same(world, host.World);
            Assert.Equal((0, 2, frame), (host.Game, host.Guests, host.World.Frame));
            Assert.True(host.InGame(1) && host.WatchingIntro(2));
        }
        Assert.DoesNotContain(log, l => l.StartsWith("Loaded a saved game"));
        // The game goes on as it was, the guests in it.
        Assert.Equal(frame + 1, host.Step(ShipInput.None).Frame);
        Assert.NotNull(host.SnapshotFor(1));
        // Once the game is over nothing is loaded in the session (that's the main menu's), the game as it was.
        world.LoseTheGameForTests();
        host.Step(ShipInput.None);
        Assert.Throws<InvalidOperationException>(() => host.LoadInSession(json, Systems, TestContent.Shapes));
        Assert.Same(world, host.World);
        Assert.True(host.InGame(1));
    }

    [ContentFact]
    public void TheHoldTheHostsIntroAndTheOldGamesPendingNoticesGo()
    {
        var (json, _) = SaveWithGuestA();
        // The solo host's game menu's hold: the new game isn't held, and the hold works afresh in it.
        var host = NewHost();
        host.MenuHold(true);
        Assert.True(host.MenuHeld && host.World.HostPaused);
        host.LoadInSession(json, Systems, TestContent.Shapes);
        Assert.False(host.MenuHeld);
        Assert.False(host.World.HostPaused);
        host.MenuHold(false);
        Frames(host, 2);
        host.MenuHold(true);
        Assert.True(host.MenuHeld && host.World.HostPaused);
        // A new game's intro on the host's screen: gone with the game, the loaded one starting at once.
        var intro = NewHost();
        Assert.True(intro.BeginHostIntro());
        intro.LoadInSession(json, Systems, TestContent.Shapes);
        Assert.False(intro.HostIntro);
        Assert.False(intro.World.HostPaused);
        Assert.True(intro.TogglePause());   // the pause key the host's again
        // The old game's battle notices not yet taken are dropped, not told in the new game.
        var battle = NewHost();
        battle.World.BattleKit = WorldBattleTests.Kit();
        battle.StartBattle("ilwrath");
        battle.Step(ShipInput.None);   // the host's joining of the battle, to be told
        battle.LoadInSession(json, Systems, TestContent.Shapes);
        Assert.Same(WorldBattleTests.Kit().GetType(), battle.World.BattleKit!.GetType());   // the content goes to the new world
        var (own, guests) = battle.TakeBattleNotices();
        Assert.Empty(own);
        Assert.Empty(guests);
        battle.Step(ShipInput.None);
        Assert.Empty(battle.TakeBattleNotices().Host);
    }

    [ContentFact]
    public void AFinaleSaveLoadsIntoItsStepAsAtTheStart()
    {
        var world = LastBattleTests.AtTheSaMatra(civilWar: false);
        LastBattleTests.DestroyTheSix(world);
        LastBattleTests.TheScreen(world);
        string json = HostSave.ToJson(world);
        var running = LastBattleTests.NewGame();
        running.Clock.FramesIntoDay = 0;
        var host = HostSession.Over(running);
        host.LoadInSession(json, SystemGroupTests.Systems.Value, TestContent.Shapes);
        Assert.Equal(LastBattleStep.ScreenDue, host.World.LastBattle!.Step);
        Assert.NotSame(running.DialogueLocks, host.World.DialogueLocks);   // none held in the new world
        Assert.Same(running.TalkLibrary, host.World.TalkLibrary);
        host.Step(ShipInput.None);
        LastBattleTests.TheScreen(host.World);   // the host back at the last battle's screen
    }

    [Fact]
    public void AScriptsIntroStepWaitsForTheIntroOnThisScreenAFreshSessionsToo()
    {
        // The network test's guest new to a loaded game ends the intro it is shown then, whenever that comes.
        var script = InputScript.Parse("intro:2,cancel:1,none:1");
        Assert.True(script.Steps[0].WaitIntro);
        Assert.Equal(2, script.Steps[0].Frames);
        var old = new PlayerSession(Systems, null, "g", 32, script);
        var me = old.ForLoadedGame(1);
        for (int i = 0; i < 6; ++i)
            me.NextInput(ShipInput.None);
        Assert.Equal(0, me.TakeEndingKeys().Count);
        me.PlayIntro();
        me.NextInput(ShipInput.None);   // cancel: to the intro
        Assert.Equal(new[] { MenuKey.Cancel }, me.TakeEndingKeys());
        Assert.False(script.Done);
        me.NextInput(ShipInput.None);
        Assert.True(script.Done);
        // Without a session (nothing says whether the intro plays) it waits for ever.
        var alone = InputScript.Parse("intro:1,select:1");
        for (int i = 0; i < 3; ++i)
            alone.Next(out _);
        Assert.False(alone.Done);
        foreach (var bad in new[] { "intro:0", "intro:x" })
            Assert.Throws<ArgumentException>(() => InputScript.Parse(bad));
    }

    [ContentFact]
    public void AGuestToldOfALoadStartsAfreshKeepingItsIdScriptAndLog()
    {
        var host = NewHost();
        host.Hello(1, "g", "G", Protocol.Version);
        host.World.UndockShown("g");
        host.Step(ShipInput.None);
        var script = InputScript.Parse("none:2,thrust:3");
        var log = new List<string>();
        Func<string, IReadOnlyList<string>> tables = _ => new[] { "x" };
        var me = new PlayerSession(Systems, null, "g", TestContent.Shapes.HyperFlagship.Count, script)
        {
            ModuleCostScale = 7, Status = "Playing", StringTables = tables, SiteStart = (3, 4),
        };
        me.Logged += log.Add;
        me.ReceiveSnapshot(host.SnapshotFor(1)!);
        Assert.NotNull(me.Me);
        me.NextInput(ShipInput.None);
        me.NextInput(ShipInput.None);   // the script's two frames of none
        me.PressMenu(MenuKey.Cancel);   // the hyperspace menu
        Assert.NotNull(me.FlightMenu);
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);   // the game menu
        Assert.NotNull(me.GameMenu);
        me.AskQuit();
        me.Notify("Something of the old game");

        var fresh = me.ForLoadedGame(1);

        Assert.Equal((1, "g"), (fresh.Game, fresh.PlayerId));
        Assert.Null(fresh.Snapshot);
        Assert.Null(fresh.Me);
        Assert.Null(fresh.FlightMenu);
        Assert.Null(fresh.GameMenu);
        Assert.Null(fresh.QuitBox);
        Assert.False(fresh.SaveScreenUp);
        Assert.Null(fresh.Talk);
        Assert.Null(fresh.Meeting);
        Assert.Null(fresh.Starbase);
        Assert.Null(fresh.Trade);
        Assert.False(fresh.IntroPlaying || fresh.GameOver);
        Assert.Equal((0, 0), (fresh.SnapshotsFull, fresh.SnapshotsDelta));
        // Told, in words and in the log; what's the player's and the program's kept.
        Assert.Equal(Protocol.LoadedNotice, fresh.Notice);
        Assert.Contains(Protocol.LoadedNotice, log);
        Assert.Equal((7, "Playing", (3, 4)), (fresh.ModuleCostScale, fresh.Status, fresh.SiteStart!.Value));
        Assert.Same(tables, fresh.StringTables);
        // The old game's snapshots (load 0) are dropped; the new game's taken, the script going on where it was.
        var old = host.SnapshotFor(1)!;
        fresh.ReceiveSnapshot(old, 0);
        Assert.Null(fresh.Snapshot);
        Assert.Equal(1, fresh.SnapshotsOtherGame);
        fresh.ReceiveSnapshot(old, 1);
        Assert.NotNull(fresh.Me);
        Assert.Equal(ShipInput.Thrust, fresh.NextInput(ShipInput.None));
    }
}
