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
using Crateris.Core.World;
using Xunit;
using static Crateris.Core.Tests.WorldBattleTests;

namespace Crateris.Core.Tests;

/// <summary>
/// Battles on the wire (docs/plans/stage-4.md, item 11): each player's
/// battle in its snapshot, the markers, the battle notices sent reliably,
/// a guest's Special key and its revival request; the last battle told by
/// its enemy (endgame item 4).
/// </summary>
[Trait("Topic", "combat")]
public class BattleWireTests
{
    private static HostSession Host()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, WorldBattleTests.Systems.Value.Map), "host", "Host",
            WorldBattleTests.Systems.Value, TestContent.Shapes).Alone();
        host.World.BattleKit = Kit();
        host.StartBattle(Ilwrath);
        host.Hello(1, "g1", "Guest 1", Protocol.Version);
        host.Hello(2, "g2", "Guest 2", Protocol.Version);
        return host;
    }

    [ContentFact]
    public void EachPlayerIsSentItsOwnBattleAndEveryoneTheMarkers()
    {
        var host = Host();
        var wb = WreckTests.JoinedInSol(host, "g1");
        var last = host.Step(ShipInput.None);
        var g1 = SnapshotCodec.Decode(host.SnapshotFor(1)!);
        var g2 = SnapshotCodec.Decode(host.SnapshotFor(2)!);
        var seen = Assert.Single(g1.Battles!);
        Assert.Equal(wb.Id, seen.Id);
        Assert.Equal(new[] { "host", "g1" }, seen.Fighters.Select(f => f.PlayerId));
        Assert.Equal((Ilwrath, 22), (seen.Enemy.Ship, seen.Enemy.MaxCrew));
        var mine = seen.FighterOf("g1")!;
        var ship = wb.FighterOf("g1")!.Starship.Ship!;
        Assert.Equal((ship.Current.X, ship.Current.Y), (mine.X, mine.Y));
        Assert.Contains(seen.Elements, e => e.Prim == Combat.PrimType.Stamp && e.Sheet.Contains("flagship") && (e.X, e.Y) == (mine.X, mine.Y));
        // The world's battle holds every element; g1 is sent those near its ship.
        Assert.Equal(last.Battles!.Single().SeenBy("g1").Elements, seen.Elements);
        Assert.Null(g2.Battles);   // by the marker, not in it (its message isn't g1's)
        Assert.Equal(new BattleMarkerSnapshot(wb.Id, wb.Place.Star, wb.Place.InnerPlanet, wb.Place.X, wb.Place.Y, Ilwrath),
            Assert.Single(g2.Markers!));
        // The status lines say it in words too (the battle screen draws it).
        var session = new PlayerSession(WorldBattleTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        session.Observe(g1);
        Assert.Same(g1.Battles![0], session.Battle);
        Assert.Contains(session.StatusLines(), l => l.StartsWith($"In battle against the {Ilwrath}: crew "));
    }

    /// <summary>
    /// The last battle on the wire (endgame item 4): each player in it, the
    /// host and a guest joined by its marker, is sent the Sa-Matra as its
    /// enemy, which says it's the last battle (<see cref="BattleSnapshot.LastBattle"/>:
    /// each player's own camera never zooms fully in, the Sa-Matra's slot is
    /// its captain's window), every frame sent one the client loads; its
    /// parts go as elements of its own sheets (the hull, the turret and gate,
    /// the generators: <see cref="SaMatraBattleTests"/> sends every frame
    /// of UQM's last battles through the codec too); an ordinary battle isn't
    /// the last.
    /// </summary>
    [ContentFact]
    public void TheLastBattleIsToldByItsEnemyAndItsPartsAreSent()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, WorldBattleTests.Systems.Value.Map), "host", "Host",
            WorldBattleTests.Systems.Value, TestContent.Shapes).Alone();
        host.World.BattleKit = Kit();
        host.StartBombShip();
        host.StartBattle(Combat.SaMatraShip.Id);
        host.Hello(1, "g1", "Guest 1", Protocol.Version);
        WreckTests.JoinedInSol(host, "g1");
        WorldSnapshot last = null!;
        for (int i = 0; i < 3; ++i)
            last = host.Step(ShipInput.None);
        var frames = Golden.Load("battle-masks").GetProperty("frames");
        // The host's own (its world's snapshot) and the guest's, through the codec.
        foreach (var b in new[] { Assert.Single(last.Battles!), Assert.Single(SnapshotCodec.Decode(host.SnapshotFor(1)!).Battles!) })
        {
            Assert.True(b.LastBattle);
            Assert.Equal((Combat.SaMatraShip.Id, 1), (b.Enemy.Ship, b.Enemy.Crew));
            foreach (var e in b.Elements.Where(e => e.Prim is Combat.PrimType.Stamp or Combat.PrimType.StampFill))
                Assert.True(e.Frame < frames.GetProperty(e.Sheet).GetInt32(), $"{e.Sheet} frame {e.Frame}");
        }
        // The world's battle as a player by the Sa-Matra is sent it (every element near it) through the codec: its parts
        // as elements of its own sheets, the hull (0), the turret (1 to 10) and the gate (from 11) on the hull's.
        var wb = Assert.Single(host.World.Battles);
        var lastBattle = Assert.Single(last.Battles!);
        var whole = lastBattle with
        {
            Fighters = lastBattle.Fighters.Select(f => f with { X = lastBattle.EnemyX, Y = lastBattle.EnemyY }).ToList(),
            Elements = wb.Battle.List.Elements.Where(wb.Battle.Drawn).Select(GameWorld.ElementSnapshot).ToList(),
        };
        var w = new WireWriter();
        SnapshotCodec.Encode(w, last with { Battles = new[] { whole } }, null, "g1");
        var got = Assert.Single(SnapshotCodec.Decode(w.Written).Battles!);
        Assert.True(got.Equals(whole.SeenBy("g1")) && got.LastBattle);
        var hull = got.Elements.Where(e => e.Sheet == "ship.samatra.graphics.samatra.large").Select(e => e.Frame).ToList();
        Assert.Equal(3, hull.Count);
        Assert.Contains((ushort)0, hull);
        Assert.Contains(hull, f => f is >= 1 and <= 10);
        Assert.Contains(hull, f => f >= 11);
        Assert.Equal(8, got.Elements.Count(e => e.Sheet == "ship.samatra.graphics.generator.large"));
        var ordinary = Host();
        WreckTests.JoinedInSol(ordinary, "g1");
        ordinary.Step(ShipInput.None);
        Assert.False(Assert.Single(SnapshotCodec.Decode(ordinary.SnapshotFor(1)!).Battles!).LastBattle);
    }

    /// <summary>
    /// The last battle won (the endgame plan's item 5): each fighter is told
    /// its end as any battle's, the enemy named the Sa-Matra, nothing
    /// destroyed and no salvage, so no client shows a tally (no battle-won
    /// screen); the host's log names it. No wire change.
    /// </summary>
    [ContentFact]
    public void TheLastBattlesEndIsToldWithNoTally()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, WorldBattleTests.Systems.Value.Map), "host", "Host",
            WorldBattleTests.Systems.Value, TestContent.Shapes).Alone();
        host.World.BattleKit = Kit();
        var log = new List<string>();
        host.Logged += log.Add;
        host.StartBombShip();
        host.StartBattle(Combat.SaMatraShip.Id);
        host.Hello(1, "g1", "Guest 1", Protocol.Version);
        var wb = WreckTests.JoinedInSol(host, "g1");
        host.TakeBattleNotices();
        var flagship = wb.FighterOf("host")!.Starship;
        wb.Battle.ReachGate(flagship);
        host.Step(ShipInput.None);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        var (own, guests) = host.TakeBattleNotices();
        var ended = new[] { Assert.Single(own, n => n.Kind == BattleNoticeKind.Ended), Assert.Single(guests, g => g.Notice.Kind == BattleNoticeKind.Ended).Notice };
        var client = new PlayerSession(WorldBattleTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        foreach (var n in ended)
        {
            var back = BattleNotice.Decode(n.Encode());
            Assert.Equal(n, back);
            Assert.Equal(("Sa-Matra", BattleOutcome.Won, 0u, 0, 0u), (back.Enemy, back.Outcome!.Value, back.Salvage, back.Destroyed, back.Bounty));
            Assert.Equal("The bomb ship is through the Sa-Matra's gate.", back.Describe());
            client.ShowBattleNotice(back);
            Assert.Null(client.Tally);
        }
        Assert.Contains(log, l => l.StartsWith($"Battle {wb.Id} against the Sa-Matra won", StringComparison.Ordinal));
    }

    [ContentFact]
    public void ABattlesStartEndAndWrecksAreToldToItsPlayers()
    {
        var host = Host();
        var wb = WreckTests.JoinedInSol(host, "g1");
        var (own, guests) = BattleNews(host);
        Assert.Equal(new BattleNotice(BattleNoticeKind.Joined, wb.Id, Ilwrath), Assert.Single(own));
        Assert.Equal((1L, new BattleNotice(BattleNoticeKind.Joined, wb.Id, Ilwrath)), Assert.Single(guests));
        // g1 destroyed, then the Ilwrath: won by the host, g1 a wreck.
        var dying = wb.FighterOf("g1")!.Starship.Ship!;
        var where = (dying.Current.X, dying.Current.Y);
        Kill(wb.Battle, wb.FighterOf("g1")!.Starship);
        WorldSnapshot? last = null;
        for (int i = 0; i < 300 && (last is null || wb.FighterOf("g1")!.Starship.Ship is not null); ++i)
        {
            wb.Enemy.WeaponCounter = wb.Enemy.SpecialCounter = 2;   // disarmed: nothing it does decides the test
            last = host.Step(ShipInput.None);
            // Where it is (exploding), or was, moved with the frame's scroll as every element is.
            where = wb.FighterOf("g1")!.Starship.Ship is { } s ? (s.Current.X, s.Current.Y)
                : ((short)wb.Battle.WrapX(where.X + wb.Battle.ScrollX), (short)wb.Battle.WrapY(where.Y + wb.Battle.ScrollY));
        }
        Assert.Null(wb.Outcome);
        // Its explosion over, g1 watches from where its ship was (its view and its minimap dot there, not at 0,0).
        Assert.Null(wb.FighterOf("g1")!.Starship.Ship);
        var watching = last!.Battles!.Single().FighterOf("g1")!;
        Assert.Equal(where, (watching.X, watching.Y));
        Kill(wb.Battle, wb.Enemy);
        for (int i = 0; i < 600 && wb.Outcome is null; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        (own, guests) = BattleNews(host);
        var hostEnd = Assert.Single(own);
        Assert.Equal((BattleNoticeKind.Ended, BattleOutcome.Won, BattleExit.Fought), (hostEnd.Kind, hostEnd.Outcome, hostEnd.Exit));
        Assert.Equal(wb.FighterOf("host")!.Salvage, hostEnd.Salvage);
        Assert.Equal(new[] { BattleNoticeKind.Ended, BattleNoticeKind.Wrecked }, guests.Select(g => g.Notice.Kind));
        Assert.All(guests, g => Assert.Equal(1L, g.Peer));
        Assert.Equal(BattleExit.Destroyed, guests[0].Notice.Exit);
        // Nothing new is told again.
        host.Step(ShipInput.None);
        Assert.Empty(BattleNews(host).Guests);
    }

    // The battle notices since last asked, without the notices in words
    // (Told: here the drone at Sol spotting and meeting the guests flying
    // there, stage 3b-1 item 9).
    private static (List<BattleNotice> Host, List<(long Peer, BattleNotice Notice)> Guests) BattleNews(HostSession host)
    {
        var (own, guests) = host.TakeBattleNotices();
        return (own.Where(n => n.Kind != BattleNoticeKind.Told).ToList(), guests.Where(g => g.Notice.Kind != BattleNoticeKind.Told).ToList());
    }

    [ContentFact]
    public void AFleetsNoticesNameTheShipJoinedAgainstAndTheEncounterRace()
    {
        // Stage 4b item 5: joining mid-fleet names the ship fighting then; the end, the encounter's race (the first's).
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, WorldBattleTests.Systems.Value.Map), "host", "Host",
            WorldBattleTests.Systems.Value, TestContent.Shapes).Alone();
        host.World.BattleKit = Kit();
        host.World.EncounterRaces = new HashSet<string>();   // no groups: the drone orbiting Earth would meet the players (UrquanMeetingTests are its)
        host.StartBattle("ilwrath,spathi");
        host.Hello(1, "g1", "Guest 1", Protocol.Version);
        var wb = host.World.Battles.Single();
        for (int i = 0; i < 60 && !Warped(wb.Battle); ++i)
            host.Step(ShipInput.None);
        Kill(wb.Battle, wb.Enemy);
        for (int i = 0; i < 200 && wb.EnemyShipNow.Id != "spathi"; ++i)
        {
            wb.Enemy.WeaponCounter = wb.Enemy.SpecialCounter = 2;
            host.Step(ShipInput.None);
        }
        WreckTests.JoinedInSol(host, "g1");
        var (own, guests) = host.TakeBattleNotices();
        Assert.Equal(new BattleNotice(BattleNoticeKind.Joined, wb.Id, Ilwrath), Assert.Single(own));
        Assert.Equal((1L, new BattleNotice(BattleNoticeKind.Joined, wb.Id, "spathi")), Assert.Single(guests));
        Kill(wb.Battle, wb.Enemy);
        for (int i = 0; i < 600 && wb.Outcome is null; ++i)
            host.Step(ShipInput.None);
        (own, guests) = host.TakeBattleNotices();
        Assert.Equal((BattleNoticeKind.Ended, BattleOutcome.Won, Ilwrath), (own[0].Kind, own[0].Outcome, own[0].Enemy));
        Assert.Equal((BattleNoticeKind.Ended, Ilwrath, 125u), (guests[0].Notice.Kind, guests[0].Notice.Enemy, guests[0].Notice.Salvage));
    }

    [ContentFact]
    public void TheGameOverIsToldToEveryone()
    {
        var host = Host();
        var wb = WreckTests.JoinedInSol(host, "g1");
        host.TakeBattleNotices();
        Kill(wb.Battle, wb.FighterOf("host")!.Starship);
        host.Step(ShipInput.None);
        host.GuestLeft(1);
        host.Step(ShipInput.None);
        Assert.True(host.World.GameOver);
        var (own, guests) = host.TakeBattleNotices();
        Assert.Contains(own, n => n.Kind == BattleNoticeKind.GameOver);
        Assert.Equal(new[] { (2L, BattleNoticeKind.GameOver) }, guests.Select(g => (g.Peer, g.Notice.Kind)));
        host.Step(ShipInput.None);
        Assert.Empty(host.TakeBattleNotices().Host);   // once
    }

    [ContentFact]
    public void ALeaverIsToldAsItLeavesAndAnAwayPlayerAsItsBack()
    {
        var host = Host();
        var wb = WreckTests.JoinedInSol(host, "g1", "g2");
        host.TakeBattleNotices();
        // g2 disconnects mid-battle (a retreat at once): told as it's back, not at the battle's end.
        host.GuestLeft(2);
        host.Step(ShipInput.None);
        Assert.Empty(host.TakeBattleNotices().Guests);   // away
        host.Hello(3, "g2", "Guest 2", Protocol.Version);
        host.Step(ShipInput.None);
        var back = Assert.Single(host.TakeBattleNotices().Guests);
        Assert.Equal((3L, BattleNoticeKind.Ended, (BattleOutcome?)null, (BattleExit?)BattleExit.Disconnected),
            (back.Peer, back.Notice.Kind, back.Notice.Outcome, back.Notice.Exit));
        // g1 destroyed, then away as the battle ends: its wreck told as it's back.
        Kill(wb.Battle, wb.FighterOf("g1")!.Starship);
        host.Step(ShipInput.None);
        host.GuestLeft(1);
        Kill(wb.Battle, wb.Enemy);
        for (int i = 0; i < 600 && wb.Outcome is null; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        var (own, guests) = host.TakeBattleNotices();
        Assert.Contains(own, n => n.Kind == BattleNoticeKind.Ended && n.Outcome == BattleOutcome.Won);
        Assert.DoesNotContain(guests, g => g.Peer == 3);   // g2 was told already, as it came back
        host.Hello(4, "g1", "Guest 1", Protocol.Version);
        host.Step(ShipInput.None);
        Assert.Contains(BattleNoticeKind.Wrecked, host.TakeBattleNotices().Guests.Where(g => g.Peer == 4).Select(g => g.Notice.Kind));
    }

    [ContentFact]
    public void ABattleEndedByADisconnectDuringTheHostsPauseIsTold()
    {
        // g1 alone fights an Ilwrath of its own; the host pauses; g1 disconnects (a retreat at once): the battle
        // ends there and then, the world held, and g1 is told as it's back.
        var host = Host();
        host.Step(ShipInput.None);
        var wb = host.World.StartBattle("g1", Ilwrath);
        host.Step(ShipInput.None);
        host.TakeBattleNotices();
        Assert.True(host.TogglePause());
        host.GuestLeft(1);
        Assert.Equal(BattleOutcome.Lost, wb.Outcome);
        host.Step(ShipInput.None);
        Assert.True(host.World.HostPaused);
        host.Hello(3, "g1", "Guest 1", Protocol.Version);
        host.Step(ShipInput.None);
        var told = Assert.Single(host.TakeBattleNotices().Guests);
        Assert.Equal((3L, BattleNoticeKind.Ended, (BattleOutcome?)BattleOutcome.Lost, (BattleExit?)BattleExit.Disconnected),
            (told.Peer, told.Notice.Kind, told.Notice.Outcome, told.Notice.Exit));
    }

    [ContentFact]
    public void ARescueOfferGoesOnceTheWreckIsRevivedByAnyone()
    {
        var session = new PlayerSession(WorldBattleTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        ShipSnapshot Ship(string id, bool wreck) => new ShipSnapshot(id, id, false, ShipKind.Escort, 0, 0, 0, 0, 0, 0, 0, 0, 0,
            false, false, Activity.Hyperspace, null, null, 0, 0, 0, 0, 0, 0, null, null, 0, 0, 0, 0) with { Wrecked = wreck };
        session.Observe(new WorldSnapshot(1, 2155, 1, 1, new[] { Ship("g1", false), Ship("g2", true) }));
        session.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "g2"));
        session.Observe(new WorldSnapshot(2, 2155, 1, 1, new[] { Ship("g1", false), Ship("g2", true) }));
        Assert.Equal("g2", session.RescueOffer);   // still a wreck
        session.Observe(new WorldSnapshot(3, 2155, 1, 1, new[] { Ship("g1", false), Ship("g2", false) }));
        Assert.Null(session.RescueOffer);   // revived, by another player
    }

    [Fact]
    public void NoticesRoundTripAndBadOnesAreRefused()
    {
        var notices = new[]
        {
            new BattleNotice(BattleNoticeKind.Joined, 4, "ilwrath"),
            new BattleNotice(BattleNoticeKind.Ended, 4, "ilwrath", BattleOutcome.Won, BattleExit.Fought, 125, 30),
            new BattleNotice(BattleNoticeKind.Ended, 4, "ilwrath", BattleOutcome.Lost, BattleExit.Disconnected, 0, 7),
            new BattleNotice(BattleNoticeKind.Wrecked),
            new BattleNotice(BattleNoticeKind.Told, Text: "The battle is too crowded to join just now."),
            new BattleNotice(BattleNoticeKind.RescueOffer, Other: "g2"),
            new BattleNotice(BattleNoticeKind.Revived, Crew: 5, Other: "g2", Text: BattleNotice.Rescuer),
            new BattleNotice(BattleNoticeKind.GameOver),
            new BattleNotice(BattleNoticeKind.GameOver, Text: BattleNotice.Surrender),
        };
        foreach (var n in notices)
        {
            Assert.Equal(n, BattleNotice.Decode(n.Encode()));
            Assert.NotEqual("", n.Describe());
        }
        var bytes = notices[1].Encode();
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(bytes.Append((byte)0).ToArray()));
        Assert.ThrowsAny<Exception>(() => BattleNotice.Decode(bytes[..^1]));
        var bad = (byte[])bytes.Clone();
        bad[0] = 99;
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(bad));
    }

    [ContentFact]
    public void ASessionKeepsTheRescueOfferAndTheGameOverAndAGuestsSpecialKeyGoesThrough()
    {
        var session = new PlayerSession(WorldBattleTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        session.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "g2"));
        Assert.Equal("g2", session.RescueOffer);
        Assert.Equal("You're at g2's wreck: you can give it crew.", session.Notice);
        session.Revive("g2", 3);
        Assert.Equal(("g2", 3), session.TakeRevive());
        Assert.Null(session.TakeRevive());
        session.ShowBattleNotice(new BattleNotice(BattleNoticeKind.Revived, Crew: 3, Other: "g2", Text: BattleNotice.Rescuer));
        Assert.Null(session.RescueOffer);
        session.RescueRefused(RescueRefusal.NotHere);
        Assert.Equal("You aren't at the wreck.", session.Notice);
        session.ShowBattleNotice(new BattleNotice(BattleNoticeKind.GameOver));
        Assert.True(session.GameOver);
        Assert.False(session.Surrendered);
        Assert.Equal("Game over: the flagship was lost.", session.Notice);
        Assert.Equal(3, session.BattleNotices.Count);

        // --script's special, and a guest's Special through the host.
        Assert.Equal(ShipInput.Special | ShipInput.Fire, InputScript.Parse("special+fire:1").Steps[0].Input);
        var host = Host();
        var wb = WreckTests.JoinedInSol(host, "g1");
        var ilwrathCrew = wb.Enemy.RaceDesc!.CrewLevel;
        host.GuestInput(1, host.World.Frame + 1, (int)ShipInput.Special, 0);
        host.Step(ShipInput.None);
        Assert.NotEqual(0, (int)(wb.FighterOf("g1")!.Starship.ShipInputState & Combat.StatusFlags.Special));
        Assert.True(ilwrathCrew > 0);
    }
}
