// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Comm;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The victory (docs/plans/endgame.md, item 6; question 4): the last battle
/// won through the Sa-Matra's gate, or <c>--start-ending</c>, ends the game
/// for everyone, won: the world stops wherever each player is, every player
/// is sent the victory with the host's flagship's slots (protocol 45),
/// nothing is saved after it, and late guests are refused. Each client
/// plays the ending's slides (item 7), the menu keys going to them, then
/// shows the victory's words on the game over's screen.
/// </summary>
[Trait("Topic", "net")]
public class VictoryTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    // A guest's client: its session, fed the notices the host sends its peer.
    private static PlayerSession Client(string id) =>
        new(SystemGroupTests.Systems.Value, null, id, TestContent.Shapes.HyperFlagship.Count);

    // The notices each guest's peer was sent, decoded as its client decodes them, and the host's own.
    private static (List<BattleNotice> Host, Dictionary<long, List<BattleNotice>> Guests) Notices(HostSession host)
    {
        var (own, guests) = host.TakeBattleNotices();
        var byPeer = new Dictionary<long, List<BattleNotice>>();
        foreach (var (peer, n) in guests)
            (byPeer.TryGetValue(peer, out var list) ? list : byPeer[peer] = new()).Add(BattleNotice.Decode(n.Encode()));
        return (own, byPeer);
    }

    private static HostSession NewHost(int guests)
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "h", "Host", systems, TestContent.Shapes);
        var world = host.World;
        for (int i = 1; i <= guests; ++i)
        {
            Assert.Equal(JoinResult.Joined, host.Hello(i, $"g{i}", $"Guest {i}", Protocol.Version).Result);
            world.UndockShown($"g{i}");
        }
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Story.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
        world.BattleKit = WorldBattleTests.Kit();
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        return host;
    }

    // Each ship's place and activity, to see the world has stopped.
    private static List<(string, Activity, int, int, int, int)> Places(GameWorld world) => world.Players
        .Select(p => (p.Id, p.Ship.Activity, p.Ship.Flight.LogX, p.Ship.Flight.LogY, (int)(p.Ship.Ip?.Location.X ?? 0), (int)(p.Ship.Ip?.Location.Y ?? 0)))
        .ToList();

    // What every client is told of the victory and shows: the game over won, its words, the host's flagship's slots.
    private static void ShowsTheVictory(BattleNotice notice, ModulesState flagship, string id)
    {
        Assert.Equal(BattleNoticeKind.Victory, notice.Kind);
        Assert.Equal(flagship, notice.Flagship);
        Assert.Equal("The Sa-Matra is destroyed: the war is won.", notice.Describe());
        var client = Client(id);
        client.ShowBattleNotice(notice);
        Assert.True(client.GameOver && client.Won);
        Assert.Equal(GameLoss.None, client.Loss);
        Assert.Equal(PlayerScreen.GameOver, client.Screen);
        Assert.Equal(flagship, client.VictoryFlagship);
        // The menu keys (a script's too) go to the ending's slides (item 7), each once, a held key's repeats not.
        Assert.Empty(client.TakeEndingKeys());
        client.PressMenu(MenuKey.Cancel);
        client.PressMenu(MenuKey.Select, repeat: true);
        client.PressMenu(MenuKey.Right);
        Assert.Equal(new[] { MenuKey.Cancel, MenuKey.Right }, client.TakeEndingKeys());
        Assert.Empty(client.TakeEndingKeys());
    }

    // ---- the gate

    [ContentFact]
    public void TheGateWonIsTheVictoryForEveryoneWhereverTheyAre()
    {
        // The host's bomb ship at the Sa-Matra, the Ur-Quan compelled (LastBattleTests' finale), three guests:
        // g1 joining the last battle by its marker, g2 in a battle of its own, g3 in orbit round another world.
        var world = LastBattleTests.AtTheSaMatra(civilWar: false);
        var host = HostSession.Over(world);
        var log = new List<string>();
        host.Logged += log.Add;
        foreach (int i in new[] { 1, 2, 3 })
        {
            Assert.Equal(JoinResult.Joined, host.Hello(i, $"g{i}", $"Guest {i}", Protocol.Version).Result);
            world.UndockShown($"g{i}");
        }
        int star = LastBattleTests.SaMatra(world);
        LastBattleTests.DestroyTheSix(world);
        var wb = LastBattleTests.ToTheBattle(world);
        Assert.Null(wb.FighterOf("h")!.Armada);   // no fleet: the flagship alone, no pick
        var at = IpGeometry.LocationToDisplay(new IpPoint((short)wb.Place.X, (short)wb.Place.Y), IpGeometry.MaxZoomRadius);
        var near = IpGeometry.DisplayToLocation(new IpPoint((short)(at.X + 7), at.Y), IpGeometry.MaxZoomRadius);
        world.Find("g1")!.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[star], near.X, near.Y, inner: 4);
        Assert.True(world.LetIntoBattle("g1"));
        for (int i = 0; i < 60 && world.Find("g1")!.Ship.Battle is null; ++i)
            host.Step(ShipInput.None);
        Assert.Same(wb, world.Find("g1")!.Ship.Battle);
        var own = world.StartBattle("g2", EnemyFleet.Of("ilwrath"));
        world.PutInOrbit("g3", star, 0);
        for (int i = 0; i < 5; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(Activity.Orbit, world.Find("g3")!.Ship.Activity);
        var flagship = wb.FighterOf("h")!.Starship;
        for (int i = 0; i < 200 && flagship.Ship is null; ++i)
            host.Step(ShipInput.None);
        Assert.True(own.Battle.Frames > 0);
        Assert.NotNull(host.SaveJson());   // saved up to the victory (the finale's save, question 7)
        Notices(host);
        log.Clear();
        Assert.Equal("The victory comes in 5000 frames (--start-ending)", host.StartEnding(5000));   // the gate first

        // The bomb's carrier through the black gate, alive: won, and the victory at once, in that frame; g2's battle,
        // stepped after the last battle, doesn't step in it (every other battle stops in that very frame).
        wb.Battle.ReachGate(flagship);
        long frame = world.Frame + 1;
        int ownBefore = own.Battle.Frames;
        host.Step(ShipInput.None);
        Assert.Equal(ownBefore, own.Battle.Frames);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Assert.True(world.Won && world.GameOver);
        Assert.Equal((GameLoss.None, false, false), (world.Loss, world.GameLost, world.FlagshipLost));
        Assert.Null(world.LastBattle);   // the finale over (the genocide's hold with it)
        Assert.Equal(frame, world.Frame);
        var slots = world.Host.Ship.Modules.Save();
        Assert.Equal(slots, world.VictoryFlagship);
        Assert.Equal(ShipModules.BombModules, slots.Modules!.Count(m => m >= ShipModules.BombModule0 && m < ShipModules.Modules));   // the bomb ship's
        Assert.Contains("Victory: the Sa-Matra is destroyed and the war is won; the game is over for everyone, and nothing is saved after it", log);

        // Everyone told, wherever they are: the host, the guest in the last battle (its end first), the guest in its
        // own battle and the one in orbit; each client shows the victory with the host's flagship's slots.
        var (hostTold, guestsTold) = Notices(host);
        ShowsTheVictory(Assert.Single(hostTold, n => n.Kind == BattleNoticeKind.Victory), slots, "h");
        Assert.Equal(new long[] { 1, 2, 3 }, guestsTold.Keys.Order());
        foreach (var (peer, told) in guestsTold)
            ShowsTheVictory(Assert.Single(told, n => n.Kind == BattleNoticeKind.Victory), slots, $"g{peer}");
        Assert.Equal(new[] { BattleNoticeKind.Ended, BattleNoticeKind.Victory }, guestsTold[1].Select(n => n.Kind));
        Assert.DoesNotContain(BattleNoticeKind.GameOver, hostTold.Concat(guestsTold.Values.SelectMany(v => v)).Select(n => n.Kind));

        // The world has stopped: no frame, no ship moving, the other battle not stepping, the orbit kept, told once.
        var places = Places(world);
        int ownFrames = own.Battle.Frames;
        for (int i = 0; i < 30; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present && !p.IsHost))
                world.SubmitInput(p.Id, world.Frame + 1, ShipInput.Thrust | ShipInput.Left);
            host.Step(ShipInput.Thrust);
        }
        Assert.Equal(frame, world.Frame);
        Assert.Equal(places, Places(world));
        Assert.Equal(ownFrames, own.Battle.Frames);
        Assert.Contains(own, world.Battles);
        Assert.Equal(Activity.Orbit, world.Find("g3")!.Ship.Activity);
        var again = Notices(host);
        Assert.Empty(again.Host);
        Assert.Empty(again.Guests);
        Assert.Contains("--start-ending: no victory to bring, the war won already", log);   // its frame dropped, saying so

        // Nothing is saved after it, nor can be; a late guest and a guest who left are refused, saying why.
        Assert.Null(host.SaveJson());
        Assert.Throws<InvalidOperationException>(() => HostSave.ToJson(world));
        var late = host.Hello(9, "late", "Late", Protocol.Version);
        Assert.Equal((JoinResult.GameOver, "The game is over: the Sa-Matra is destroyed and the war is won."), (late.Result, late.Message));
        host.GuestLeft(3);
        var back = host.Hello(10, "g3", "Guest 3", Protocol.Version);
        Assert.Equal((JoinResult.GameOver, Protocol.VictoryRefusal), (back.Result, back.Message));
        Assert.False(host.World.SetHostPause(true));   // nothing to pause
    }

    [ContentFact]
    public void TheCarrierDyingAtTheGateIsTheGameOverNotTheVictory()
    {
        // UQM's WON_LAST_BATTLE needs the flagship's crew (comm.c): lost in the frame it reaches the gate, the game
        // is over, lost: the game over's notice, not the victory's; nothing more saved, as at any loss.
        var world = LastBattleTests.AtTheSaMatra(civilWar: false);
        var host = HostSession.Over(world);
        LastBattleTests.DestroyTheSix(world);
        var wb = LastBattleTests.ToTheBattle(world);
        var flagship = wb.FighterOf("h")!.Starship;
        for (int i = 0; i < 300 && flagship.Ship is not { CrewLevel: > 0 }; ++i)   // warped in, its crew aboard
            host.Step(ShipInput.None);
        Notices(host);
        wb.Battle.DoDamage(flagship.Ship!, (short)flagship.Ship!.CrewLevel);
        Assert.Equal(0, flagship.RaceDesc!.CrewLevel);
        wb.Battle.ReachGate(flagship);
        for (int i = 0; i < 200 && !world.GameOver; ++i)
            host.Step(ShipInput.None);
        Assert.Equal((BattleOutcome.Lost, BattleExit.Destroyed), (wb.Outcome, wb.FighterOf("h")!.Exit));
        Assert.True(world.GameOver);
        Assert.Equal((false, GameLoss.FlagshipLost), (world.Won, world.Loss));
        Assert.Null(world.VictoryFlagship);
        var (told, _) = Notices(host);
        Assert.Contains(told, n => n.Kind == BattleNoticeKind.GameOver);
        Assert.DoesNotContain(told, n => n.Kind == BattleNoticeKind.Victory);
        Assert.Equal("The game is over: the flagship was lost.", host.Hello(9, "late", "Late", Protocol.Version).Message);
    }

    // ---- --start-ending

    [ContentFact]
    public void StartEndingBringsTheVictoryAtItsFrameWhereverThePlayersAre()
    {
        // The host's bomb ship, two guests: g1 in a battle of its own, g2 in a story pause's talk with everyone, the
        // host's pause on as the frame comes (the world's frames go on under it): the victory all the same, the
        // pause lifted, the story pause left frozen where it was.
        var host = NewHost(guests: 2);
        var world = host.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var log = new List<string>();
        host.Logged += log.Add;
        host.StartBombShip();
        Assert.Equal("The victory comes in 40 frames (--start-ending)", host.StartEnding(40));
        long due = world.Frame + 40;
        var own = world.StartBattle("g1", EnemyFleet.Of("ilwrath"));
        for (int i = 0; i < 10; ++i)
            host.Step(ShipInput.None);
        var pause = world.StartStoryPause(world.Find("g2")!, "a test's pause", 0, "comandr", new() { ["STARBASE_VISITED"] = 0 })!;
        Assert.NotNull(pause);
        Assert.True(world.SetHostPause(true));
        while (world.Frame < due)
        {
            Assert.False(world.Won);
            host.Step(ShipInput.None);
        }
        Assert.False(world.Won);   // due now: at the next step, before the world's frame
        Notices(host);
        host.Step(ShipInput.None);
        Assert.True(world.Won && world.GameOver);
        Assert.Equal(due, world.Frame);
        Assert.False(world.HostPaused);
        Assert.Same(pause, world.StoryShown);
        Assert.Equal(world.Host.Ship.Modules.Save(), world.VictoryFlagship);
        Assert.Equal(ShipModules.BombModules, world.VictoryFlagship!.Modules!.Count(m => m >= ShipModules.BombModule0 && m < ShipModules.Modules));
        var (hostTold, guestsTold) = Notices(host);
        ShowsTheVictory(Assert.Single(hostTold), world.VictoryFlagship, "h");
        foreach (long peer in new long[] { 1, 2 })
            ShowsTheVictory(Assert.Single(guestsTold[peer]), world.VictoryFlagship, $"g{peer}");
        int frames = own.Battle.Frames;
        host.Step(ShipInput.None);
        Assert.Equal((due, frames), (world.Frame, own.Battle.Frames));
        Assert.Null(host.SaveJson());
        Assert.Throws<InvalidOperationException>(() => host.StartEnding());
        Assert.Contains(log, l => l.StartsWith("Victory: ", StringComparison.Ordinal));
    }

    [ContentFact]
    public void StartEndingAtOnceAndItsRefusals()
    {
        var host = NewHost(guests: 0);
        Assert.Throws<ArgumentOutOfRangeException>(() => host.StartEnding(-1));
        // At once: the next step's, before the world's first frame; the flagship as it is (no bomb ship).
        Assert.Equal("The victory comes at once (--start-ending)", host.StartEnding());
        long frame = host.World.Frame;
        host.Step(ShipInput.None);
        Assert.True(host.World.Won);
        Assert.Equal(frame, host.World.Frame);
        Assert.DoesNotContain(host.World.VictoryFlagship!.Modules!, m => m >= ShipModules.BombModule0 && m < ShipModules.Modules);
        Assert.Throws<InvalidOperationException>(() => host.StartEnding(5));
    }

    [ContentFact]
    public void StartEndingBringsNoVictoryOnceTheGameIsLost()
    {
        // The Kohr-Ah's victory set before the frame (without the talks' content the game is over at once):
        // lost, so no victory, and the log says so.
        var host = NewHost(guests: 0);
        var log = new List<string>();
        host.Logged += log.Add;
        host.StartEnding(3);
        host.StartWithState(new[] { "KOHR_AH_KILLED_ALL=1" });
        for (int i = 0; i < 6; ++i)
            host.Step(ShipInput.None);
        Assert.True(host.World.GameOver);
        Assert.Equal((false, GameLoss.KohrAhVictorious), (host.World.Won, host.World.Loss));
        Assert.Contains("--start-ending: no victory, the game over and lost already", log);
        Assert.Equal(new[] { BattleNoticeKind.GameOver }, Notices(host).Host.Select(n => n.Kind));
    }

    // ---- the wire and the client

    [Fact]
    public void TheVictorysNoticeCarriesTheFlagshipsSlotsAndNoOtherDoes()
    {
        var slots = ShipModules.FromLoadout(ShipKind.Escort, new GameSettings().EscortLoadout).Save();
        var victory = BattleNotice.Victory(slots);
        var back = BattleNotice.Decode(victory.Encode());
        Assert.Equal(victory, back);
        Assert.Equal(slots, back.Flagship);
        Assert.Equal(BattleNotice.VictoryText, back.Describe());
        // Only the victory's carries them: another notice given slots goes without them.
        var over = new BattleNotice(BattleNoticeKind.GameOver, Flagship: slots);
        Assert.Null(BattleNotice.Decode(over.Encode()).Flagship);
        Assert.Equal(new BattleNotice(BattleNoticeKind.GameOver).Encode(), over.Encode());
        // A victory without slots isn't sent, and isn't taken.
        Assert.Throws<InvalidOperationException>(() => new BattleNotice(BattleNoticeKind.Victory).Encode());
        var bare = new BattleNotice(BattleNoticeKind.GameOver).Encode();
        bare[0] = (byte)BattleNoticeKind.Victory;
        Assert.ThrowsAny<Exception>(() => BattleNotice.Decode(bare));
        var noSlots = bare.Append((byte)0).ToArray();
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(noSlots));
        // A slot holding what its kind can't (a crew pod in a drive slot) is refused, as the snapshot's are.
        var badDrive = new ModulesState(slots.Drives!.ToArray(), slots.Jets, slots.Modules, slots.KitCrew);
        badDrive.Drives![0] = ShipModules.CrewPod;
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(BattleNotice.Victory(badDrive).Encode()));
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(victory.Encode().Append((byte)0).ToArray()));
        Assert.Equal(61, Protocol.Version);   // 45 the victory's notice; 46 the intro (item 9); 47 the raw handshake; 48 the lines' round; 49 a ship's arrival; 50 the starbase's Save/Loads (stage 6a item 3); 51 loading in a session (item 4); 52 the in-game Settings' renames (item 8); 53 the star map's messages and the autopilot (stage 6b item 2); 54 the spheres, each player's own (stage 6b item 4); 55 the sounds on the wire (stage 6c item 4); 56 the lines' parts (stage 6c item 8); 57 guests in Super Melee (stage 6d item 8); 58 two players at one keyboard in it (item 9); 59 a talk's lines paged as UQM's; 61 the choice at a wreck's place
        Assert.Equal(Protocol.VictoryRefusal, Protocol.Describe(JoinResult.GameOver, won: true));
        Assert.Equal("The game is over: the flagship was lost.", Protocol.Describe(JoinResult.GameOver));
    }

    [Fact]
    public void TheVictoryTakesOverAnyScreenOnTheClient()
    {
        // Whatever the client shows (here the hypnotised ship's captain's log), the victory's words take over.
        var slots = ShipModules.FromLoadout(ShipKind.Escort, new GameSettings().EscortLoadout).Save();
        var client = Client("g1");
        client.ShowJourney(2);
        Assert.Equal(PlayerScreen.HypnosisLog, client.Screen);
        client.ShowBattleNotice(BattleNotice.Victory(slots));
        Assert.Equal(PlayerScreen.GameOver, client.Screen);
        Assert.True(client.Won);
        Assert.Equal(slots, client.VictoryFlagship);
        // A game over that isn't the victory leaves Won false.
        var lost = Client("g2");
        lost.ShowBattleNotice(new BattleNotice(BattleNoticeKind.GameOver));
        Assert.True(lost.GameOver);
        Assert.False(lost.Won);
        Assert.Null(lost.VictoryFlagship);
    }

    [Fact]
    public void ALostGameOverTakesNoMenuKeys()
    {
        // A game lost has no ending to give the menu keys to (a script's: the client takes the keyboard's itself, for
        // the words), and they go nowhere else either: not to what was under the game over screen (the flight
        // menu they'd open, a talk's replies, the rescue or giving screen), which nothing draws any more and whose
        // gifts and revivals the host would refuse. Before item 7 they went on to those.
        var world = StoryPickupsTests.NewGame();
        var flying = Client("guest");
        flying.Observe(world.Snapshot());
        flying.PressMenu(MenuKey.Cancel);
        Assert.NotNull(flying.FlightMenu);   // in flight, Esc opens the hyperspace menu
        var lost = Client("guest");
        lost.Observe(world.Snapshot());
        lost.ShowBattleNotice(new BattleNotice(BattleNoticeKind.GameOver));
        foreach (var key in new[] { MenuKey.Cancel, MenuKey.Select, MenuKey.Right, MenuKey.Down })
            lost.PressMenu(key);
        Assert.Null(lost.FlightMenu);
        Assert.Empty(lost.TakeEndingKeys());
        // Its Select or Cancel asks to leave the game over screen (stage 6a item 5: back to the main menu), once.
        Assert.True(lost.TakeGameOverLeft());
        Assert.False(lost.TakeGameOverLeft());
        lost.PressMenu(MenuKey.Right);
        Assert.False(lost.TakeGameOverLeft());
        Assert.False(flying.TakeGameOverLeft());
        Assert.Empty(lost.TakeGifts());
        Assert.Null(lost.TakeRevive());
        Assert.Equal(PlayerScreen.GameOver, lost.Screen);
    }
}
