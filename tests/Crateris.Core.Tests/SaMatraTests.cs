// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Comm.Scripts;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The Sa-Matra's guards (docs/plans/endgame.md, item 1) in the co-op
/// game: gensam.c's sixteen guards round the fifth planet, by the frenzy,
/// each met with its race's Sa-Matra talk; after a meeting the guard solid
/// on station at once and only its player put out from the ring; the
/// Talking Pet's compulsion only with the host's bomb ship in the system
/// (the owner's rule, question 1), every guard then fleeing for everyone
/// and none made after; the guards saved with their system. UQM's own
/// guards for one flagship are SystemGroupTests' recording
/// (tests/golden/system-groups.json).
/// </summary>
[Trait("Topic", "world")]
public class SaMatraTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);

    private static GameWorld NewGame(params string[] guests)
    {
        var world = SystemGroupTests.NewWorld();
        foreach (var g in guests)
        {
            Assert.Equal(JoinResult.Joined, world.Join(g, g));
            world.UndockShown(g);
        }
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        world.BattleKit = WorldBattleTests.Kit();
        world.Story!.Set("STARBASE_AVAILABLE", 1);   // a retreat allowed
        world.Story.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
        return world;
    }

    private static int SaMatra(GameWorld world) =>
        world.Systems!.Map.Stars.Single(s => s.Special == SystemGroups.SaMatra).Number;

    private static SystemDraw Draw(GameWorld world) => world.SystemGroups!.Systems[SaMatra(world)];

    private static int Race(GameWorld world, string race) => world.Story!.Rules.RaceIndex(race);

    private static int PetDevice(GameWorld world) => world.Story!.Rules.Devices.All.Single(d => d.Name == "TALKING_PET_DEVICE").Id;

    private static void Frames(GameWorld world, int frames)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, ShipInput.None);
            world.Step();
        }
    }

    private static string[] Lines(Talk talk)
    {
        var names = Scripts[talk.Script.Phrases.Name];
        return talk.Events.OfType<LineQueued>().Select(l => names.Phrases[l.Phrase - 1]).ToArray();
    }

    private static string[] Offers(Talk talk)
    {
        var names = Scripts[talk.Script.Phrases.Name];
        return talk.Replies.Select(r => names.Phrases[r.Phrase - 1]).ToArray();
    }

    private static void Choose(GameWorld world, string id, string phrase)
    {
        var talk = world.MeetingOf(id)!.Talk!;
        int n = Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase);
        Assert.True(world.ChooseReply(id, talk.Replies.ToList().FindIndex(r => r.Phrase == n)));
    }

    // The player retreats from their meeting's battle.
    private static void Retreat(GameWorld world, string id)
    {
        for (int i = 0; i < 600 && world.Find(id)!.Ship.Battle is not null; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, p.Id == id ? ShipInput.TakeOff : ShipInput.None);
            world.Step();
        }
        Assert.Null(world.Find(id)!.Ship.Battle);
    }

    // The player's ship put on a guard (its flight made there afresh, no escape counter; at a zoom of its own, so
    // the guards drawn for others are where it sees them): it touches it.
    private static Meeting MeetGuard(GameWorld world, string id, IpGroup guard, int? zoom = null)
    {
        world.Find(id)!.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[SaMatra(world)], guard.LocX, guard.LocY,
            zoom: zoom);
        Frames(world, 2);
        var m = Assert.IsType<Meeting>(world.MeetingOf(id));
        Assert.Same(guard, m.Group);
        return m;
    }

    // The Pet used by a player there: its talk's meeting.
    private static Meeting UsePet(GameWorld world, string id)
    {
        Assert.Equal(DeviceOutcome.Used, world.UseDevice(id, PetDevice(world)));
        var m = world.MeetingOf(id)!;
        Assert.IsType<TalkingPetScript>(m.Talk!.Script);
        return m;
    }

    // Where the fifth planet is in the outer system at a flight's zoom (planetOuterLocation (4)), and how far the flight is from it.
    private static double FromTheFifthPlanet(GameWorld world, IpFlight f)
    {
        var org = SystemGroups.PlanetOuterLocation(SystemGroupTests.Systems.Value[SaMatra(world)], 4, f.ZoomRadius);
        return Math.Sqrt(Math.Pow(f.Location.X - org.X, 2) + Math.Pow(f.Location.Y - org.Y, 2));
    }

    [ContentFact]
    public void TheGuardsAreSixteenOnStationRoundTheFifthPlanetTheirRacesSwappedInTheFrenzy()
    {
        foreach (bool frenzy in new[] { false, true })
        {
            var world = NewGame();
            world.Story!.Set("KOHR_AH_FRENZY", frenzy ? 1 : 0);
            world.PutInSystem("h", SaMatra(world));
            Frames(world, 1);
            var d = Draw(world);
            var sg = world.SystemGroups!;
            Assert.Equal((SystemGroups.SaMatra, SystemGroups.SaMatra), (d.Special, d.Defined));
            Assert.Equal(16, d.Groups.Count);
            int first = Race(world, frenzy ? "BLACK_URQUAN_SHIP" : "URQUAN_SHIP");
            int second = Race(world, frenzy ? "URQUAN_SHIP" : "BLACK_URQUAN_SHIP");
            Assert.Equal(Enumerable.Repeat(first, 12).Concat(Enumerable.Repeat(second, 4)), d.Groups.Select(g => g.Race));
            Assert.All(d.Groups, g =>
            {
                Assert.Equal((IpGroup.OnStation | IpGroup.IgnoreFlagship, (byte)5, (byte)0), (g.Task, g.DestLoc, g.SysLoc));
                var ships = sg.ShipsOf(d, g)!;
                Assert.Equal(Enumerable.Repeat(world.Story.Rules.RaceShips[g.Race].Crew, 14), ships.Ships);
                Assert.Equal(14, ships.Captains.Distinct().Count());   // each ship of a race its own name
            });
            // Nobody's chased: the guards ignore the players.
            Frames(world, 60);
            Assert.All(d.Groups, g => Assert.Equal(IpGroup.OnStation | IpGroup.IgnoreFlagship, g.Task));
            Assert.Null(world.MeetingOf("h"));
        }
    }

    [ContentFact]
    public void AGuardsMeetingIsItsSaMatraTalkAndAfterItTheGuardIsSolidOnStationAndOnlyItsPlayerPutOut()
    {
        var world = NewGame("g", "g2");
        var story = world.Story!;
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        // Another player in the system, in orbit: nobody flies there while the host fights, so the guards keep
        // their places (the one met stays where it met the host, the others would close up on it).
        world.PutInOrbit("g2", star, 0);
        Frames(world, 1);
        var d = Draw(world);
        var guard = d.Groups[0];
        var other = world.Find("g2")!.Ship.Ip!;
        var otherAt = other.Location;
        var m = MeetGuard(world, "h", guard);
        Assert.Equal("SAMATRA_GRPOFFS0", m.Talk!.BattleGroup);
        Assert.Equal(MeetingStep.Encounter, m.Step);   // the Ur-Quan there are hostile
        Assert.Equal(14, m.Ships.Count);
        Assert.True((guard.Task & IpGroup.ReformGroup) != 0);   // re-forming from the touch
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Equal(new[] { "HELLO_SAMATRA" }, Lines(m.Talk));
        Assert.Equal(1, story.Get("AWARE_OF_SAMATRA"));
        MeetingTests.HearClosing(world, "h");
        Assert.Equal(MeetingStep.Battle, m.Step);
        Retreat(world, "h");
        Assert.Equal(MeetingStep.Done, m.Step);
        // The re-form cancelled: on station at once, with its ships; no race turned on the players.
        Assert.Equal((IpGroup.OnStation | IpGroup.IgnoreFlagship, (ushort)0, (string?)null), (guard.Task, guard.GroupCounter, guard.InMeeting));
        Assert.Equal(14, world.SystemGroups!.ShipsOf(d, guard)!.Ships.Count);
        Assert.Equal(-1, d.EncounterRace);
        // Its player 3000 units out from the fifth planet, outside the ring (1600); the other player where they were.
        var host = world.Host.Ship.Ip!;
        Assert.InRange(FromTheFifthPlanet(world, host), 2997, 3003);
        Assert.Equal(otherAt, other.Location);
        // The next frame the guard is drawn and solid, and another player coming in touches it at once (at the
        // host's zoom, the guard drawn for the host where the newcomer sees it).
        Frames(world, 1);
        Assert.Equal((true, false), (guard.Element!.Drawn, (guard.Element.Flags & Combat.ElementFlags.NonSolid) != 0));
        world.PutInSystem("g", star);
        var again = MeetGuard(world, "g", guard, host.ZoomRadius);
        Assert.Equal("SAMATRA_GRPOFFS0", again.Talk!.BattleGroup);
    }

    [ContentFact]
    public void AGuestLeavingTheGameInAGuardsBattleIsPutOutAllTheSame()
    {
        // Its ship isn't left touching the guard, solid on station at once, for its return.
        var world = NewGame("g");
        int star = SaMatra(world);
        world.PutInSystem("g", star);
        Frames(world, 1);
        var guard = Draw(world).Groups[0];
        var m = MeetGuard(world, "g", guard);
        Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
        Assert.Equal(MeetingStep.Battle, m.Step);
        Frames(world, 5);
        world.Leave("g");
        for (int i = 0; i < 600 && m.Step != MeetingStep.Done; ++i)
            Frames(world, 1);
        Assert.Equal(MeetingStep.Done, m.Step);
        Assert.Equal((IpGroup.OnStation | IpGroup.IgnoreFlagship, (ushort)0), (guard.Task, guard.GroupCounter));
        Assert.InRange(FromTheFifthPlanet(world, world.Find("g")!.Ship.Ip!), 2997, 3003);
    }

    [ContentFact]
    public void AGuardDestroyedWholePutsNobodyOut()
    {
        // UQM's GuardEngaged needs a group still there (review round 1: the world returns the ship to flight
        // before the group is written back).
        var world = NewGame();
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        var d = Draw(world);
        var guard = d.Groups[0];
        world.SystemGroups!.ShipsOf(d, guard)!.SetShips(new[] { 1 }, new[] { 5 });   // one ship left of an earlier fight
        var m = MeetGuard(world, "h", guard);
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var wb = m.Battle!;
        var at = world.Host.Ship.Ip!.Location;
        for (int i = 0; i < 600 && m.Step != MeetingStep.Done; ++i)
        {
            if (wb.Enemy is { Ship.CrewLevel: > 0 } enemy)   // once its element has its crew, so its death records 0
                WorldBattleTests.Kill(wb.Battle, enemy);
            Frames(world, 1);
        }
        Assert.Equal((MeetingStep.Done, BattleOutcome.Won), (m.Step, wb.Outcome));
        Assert.DoesNotContain(guard, d.Groups);
        Assert.Equal(at, world.Host.Ship.Ip!.Location);
    }

    [ContentFact]
    public void AGuardDestroyedWholeAsItsPlayerWarpsOutPutsNobodyOut()
    {
        // The battle lost (nobody left in it at its end), the guard destroyed all the same: no group left, nobody
        // put out (review round 2).
        var world = NewGame();
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        var d = Draw(world);
        var guard = d.Groups[0];
        world.SystemGroups!.ShipsOf(d, guard)!.SetShips(new[] { 1 }, new[] { 5 });
        var m = MeetGuard(world, "h", guard);
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var wb = m.Battle!;
        var at = world.Host.Ship.Ip!.Location;
        bool warping = false;
        for (int i = 0; i < 600 && m.Step != MeetingStep.Done; ++i)
        {
            // Escape pressed once the guard's ship is in; it dies while the flagship warps out.
            if (!warping && wb.Enemy is { Ship.CrewLevel: > 0 })
                warping = true;
            world.SubmitInput("h", world.Frame + 1, warping ? ShipInput.TakeOff : ShipInput.None);
            if (warping && i % 5 == 4 && wb.Enemy is { Ship.CrewLevel: > 0 } enemy)
                WorldBattleTests.Kill(wb.Battle, enemy);
            world.Step();
        }
        Assert.Equal(MeetingStep.Done, m.Step);
        Assert.DoesNotContain(guard, d.Groups);
        Assert.Equal(at, world.Host.Ship.Ip!.Location);
        Assert.Equal(BattleOutcome.Lost, wb.Outcome);
    }

    [ContentFact]
    public void APlayerRetreatingWhileAnotherFightsOnIsPutOutAsTheyLeaveAndStaysSoOnceTheGuardIsDestroyed()
    {
        // GenerateSaMatra_reinitNpcs' put-out as each player comes back, the guard still there then (review
        // round 3): the meeting's guest retreats while the host, who flew into the battle's marker, fights on.
        var world = NewGame("g");
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        var d = Draw(world);
        var guard = d.Groups[0];
        world.SystemGroups!.ShipsOf(d, guard)!.SetShips(new[] { 42 }, new[] { 5 });
        var m = MeetGuard(world, "g", guard);
        Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
        var wb = m.Battle!;
        var guestIp = world.Find("g")!.Ship.Ip!;
        Frames(world, 1);   // the host, flying elsewhere, seen out of the battle's reach first
        world.Host.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[star], wb.Place.X, wb.Place.Y,
            zoom: guestIp.ZoomRadius);
        for (int i = 0; i < 60 && world.Host.Ship.Battle is null; ++i)
            Frames(world, 1);
        Assert.Same(wb, world.Host.Ship.Battle);
        for (int i = 0; i < 600 && world.Find("g")!.Ship.Battle is not null; ++i)
        {
            world.SubmitInput("h", world.Frame + 1, ShipInput.None);
            world.SubmitInput("g", world.Frame + 1, ShipInput.TakeOff);
            world.Step();
        }
        Assert.Null(world.Find("g")!.Ship.Battle);
        Assert.Null(wb.Outcome);   // the host fights on
        var guest = world.Find("g")!.Ship.Ip!;
        Assert.Contains(guard, d.Groups);   // the guard still there as the guest is put out
        Assert.InRange(FromTheFifthPlanet(world, guest), 2997, 3003);
        var putAt = guest.Location;
        for (int i = 0; i < 600 && m.Step != MeetingStep.Done; ++i)
        {
            if (wb.Enemy is { Ship.CrewLevel: > 0 } enemy)
                WorldBattleTests.Kill(wb.Battle, enemy);
            world.SubmitInput("h", world.Frame + 1, ShipInput.None);
            world.SubmitInput("g", world.Frame + 1, ShipInput.None);
            world.Step();
        }
        Assert.Equal((MeetingStep.Done, BattleOutcome.Won), (m.Step, wb.Outcome));
        Assert.DoesNotContain(guard, d.Groups);
        Assert.Equal(putAt, world.Find("g")!.Ship.Ip!.Location);   // at rest where it was put, not moved again
    }

    [ContentFact]
    public void AKohrAhGuardGreetsWithItsSaMatraLines()
    {
        var world = NewGame();
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        var guard = Draw(world).Groups.First(g => g.Race == Race(world, "BLACK_URQUAN_SHIP"));
        var m = MeetGuard(world, "h", guard);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Contains("HELLO_SAMATRA", Lines(m.Talk!));
        Assert.Equal("BLACK_URQUAN_SHIP", m.RaceId);
    }

    [ContentFact]
    public void ThePetCompelsTheGuardsOnlyWithTheBombShipInTheSystemAndThenTheyFleeForEveryone()
    {
        var world = NewGame("g", "g2");
        var story = world.Story!;
        int star = SaMatra(world);
        story.Set("CHMMR_BOMB_STATE", 3);
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        world.PutInSystem("g", star);
        world.PutInSystem("g2", star);
        Frames(world, 1);
        var d = Draw(world);
        Assert.False(world.HostInSystem(SystemGroups.SaMatra));
        // The bomb ship (the host's) elsewhere: what's still missing, nothing compelled, the Pet ready again.
        for (int use = 0; use < 2; ++use)
        {
            var m = UsePet(world, "g");
            Assert.False(m.Talk!.BombShipAtSaMatra);
            Assert.Equal(new[] { "HAVENT_GOT_EVERYTHING", "NEED_BOMB" }, Lines(m.Talk));
            Assert.Equal((0, 0, 1), (story.Get("URQUAN_MESSED_UP"), story.Get("READY_TO_CONFUSE_URQUAN"), story.Get("AWARE_OF_SAMATRA")));
            MeetingTests.HearClosing(world, "g");
            Assert.Null(world.MeetingOf("g"));
            Assert.Equal(16, d.Groups.Count);
            Assert.All(d.Groups, g => Assert.Equal(IpGroup.OnStation | IpGroup.IgnoreFlagship, g.Task));
            Frames(world, 1);
        }
        // The bomb ship flies into the system: the Pet compels the Ur-Quan.
        world.PutInSystem("h", star);
        Frames(world, 1);
        var c = UsePet(world, "g");
        Assert.True(c.Talk!.BombShipAtSaMatra);
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Lines(c.Talk));
        Assert.Contains("compel_urquan", Offers(c.Talk));
        Choose(world, "g", "compel_urquan");
        Assert.Equal(1, story.Get("URQUAN_MESSED_UP"));
        // Until the talk is over the guards are as they were; as it ends every guard flees, ignoring everyone.
        Assert.All(d.Groups, g => Assert.Equal(IpGroup.OnStation | IpGroup.IgnoreFlagship, g.Task));
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(16, d.Groups.Count);
        Assert.All(d.Groups, g => Assert.Equal((IpGroup.Flee | IpGroup.IgnoreFlagship, (byte)0), (g.Task, g.DestLoc)));
        Frames(world, 1);
        Assert.All(d.Groups, g => Assert.True((g.Element!.Flags & Combat.ElementFlags.NonSolid) != 0, "a fleeing guard can't be met"));
        for (int i = 0; i < 3000 && d.Groups.Any(g => g.InSystem); ++i)
            Frames(world, 1);
        Assert.All(d.Groups, g => Assert.False(g.InSystem));
        Assert.Null(world.MeetingOf("g2"));
        // Everyone gone and back: none made, the guards' record dropped.
        foreach (var id in new[] { "h", "g", "g2" })
            world.PutInHyperspace(id);
        Frames(world, 1);
        world.PutInSystem("g", star);
        Frames(world, 1);
        d = Draw(world);
        Assert.Empty(d.Groups);
        Assert.Null(d.Defined);
        Assert.False(world.SystemGroups!.Defined.ContainsKey(SystemGroups.SaMatra));
        // The Pet used again with the bomb ship elsewhere: already compelled, wherever it is.
        var after = UsePet(world, "g");
        Assert.False(after.Talk!.BombShipAtSaMatra);
        Assert.Equal(new[] { "HELLO_AFTER_COMPEL_URQUAN" }, Lines(after.Talk));
    }

    [ContentFact]
    public void TheBombShipLandedInTheSystemCountsAsThere()
    {
        var world = NewGame("g");
        var story = world.Story!;
        int star = SaMatra(world);
        story.Set("CHMMR_BOMB_STATE", 3);
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        world.PutInOrbit("h", star, 0);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("h", 500, 150));
        world.PutInSystem("g", star);
        Frames(world, 60);
        Assert.Equal(Activity.Planetside, world.Host.Ship.Activity);
        var m = UsePet(world, "g");
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Lines(m.Talk!));
        Choose(world, "g", "compel_urquan");
        MeetingTests.HearClosing(world, "g");
        Assert.All(Draw(world).Groups, g => Assert.Equal(IpGroup.Flee | IpGroup.IgnoreFlagship, g.Task));
    }

    [ContentFact]
    public void TheBombShipInAGuardsMeetingThereCountsAsThereAndIsntPutOutOnceTheGuardsAreCompelled()
    {
        var world = NewGame("g");
        var story = world.Story!;
        int star = SaMatra(world);
        story.Set("CHMMR_BOMB_STATE", 3);
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        var d = Draw(world);
        var guard = d.Groups[3];
        var met = MeetGuard(world, "h", guard);   // its encounter screen up, under the Ur-Quan's lock
        // The Pet's talk under the Umgah's: the bomb ship there, in its meeting.
        var m = UsePet(world, "g");
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Lines(m.Talk!));
        Choose(world, "g", "compel_urquan");
        MeetingTests.HearClosing(world, "g");
        // Every guard flees, the host's too, which stays where it met the host until its meeting is over.
        Assert.All(d.Groups, g => Assert.Equal(IpGroup.Flee | IpGroup.IgnoreFlagship, g.Task & ~IpGroup.ReformGroup));
        Assert.Equal("h", guard.InMeeting);
        // The host's battle with it, retreated from: the guard flees on, re-forming; the host isn't put out.
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var at = world.Host.Ship.Ip!.Location;
        Retreat(world, "h");
        Assert.Equal(MeetingStep.Done, met.Step);
        Assert.Equal((IpGroup.Flee | IpGroup.IgnoreFlagship | IpGroup.ReformGroup, (byte)0), (guard.Task, guard.DestLoc));
        Assert.Equal(at, world.Host.Ship.Ip!.Location);
    }

    [ContentFact]
    public void TheBombShipInAGuardsBattleThereCountsAsThere()
    {
        var world = NewGame("g");
        int star = SaMatra(world);
        world.Story!.Set("CHMMR_BOMB_STATE", 3);
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        MeetGuard(world, "h", Draw(world).Groups[3]);
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        Frames(world, 5);
        Assert.NotNull(world.Host.Ship.Battle);
        var m = UsePet(world, "g");
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Lines(m.Talk!));
    }

    [ContentFact]
    public void TheGuardsAreSavedWithTheirSystemAndMadeWholeAtTheNextMaking()
    {
        var world = NewGame();
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        Frames(world, 5);
        var d = Draw(world);
        var sg = world.SystemGroups!;
        var hurt = d.Groups[2];
        sg.ShipsOf(d, hurt)!.SetShips(new[] { 7, 42 }, new[] { 5, 6 });   // a battle's survivors
        var loaded = HostSave.FromJson(HostSave.ToJson(world), SystemGroupTests.Systems.Value, TestContent.Shapes);
        loaded.EncounterRaces = world.EncounterRaces;
        loaded.Join("h", "Host");
        var lsg = loaded.SystemGroups!;
        var l = lsg.Systems[star];
        Assert.Equal((SystemGroups.SaMatra, SystemGroups.SaMatra), (l.Special, l.Defined));
        Assert.Equal(sg.Defined[SystemGroups.SaMatra].Select(g => (g.Id, g.Race, string.Join(",", g.Ships), string.Join(",", g.Captains))),
            lsg.Defined[SystemGroups.SaMatra].Select(g => (g.Id, g.Race, string.Join(",", g.Ships), string.Join(",", g.Captains))));
        Assert.Equal(d.Groups.Select(g => (g.GroupId, g.Race, g.Task, g.DestLoc, g.OrbitPos, g.LocX, g.LocY)),
            l.Groups.Select(g => (g.GroupId, g.Race, g.Task, g.DestLoc, g.OrbitPos, g.LocX, g.LocY)));
        // Left and made afresh: the guards whole again.
        loaded.PutInHyperspace("h");
        Frames(loaded, 1);
        loaded.PutInSystem("h", star);
        Frames(loaded, 1);
        Assert.Equal(14, lsg.ShipsOf(lsg.Systems[star], lsg.Systems[star].Groups[2])!.Ships.Count);
    }
}
