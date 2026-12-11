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
using Crateris.Core.Session;
using Crateris.Core.Story;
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
/// (tests/golden/system-groups.json). The Sa-Matra's touch (item 2): its
/// fleet fixed at the touch by the toucher (the endless one, or the six
/// remnants for the bomb ship once compelled), its fight paying nothing,
/// the six destroyed due to start the last battle, the Ur-Quan's lock
/// keeping the touch waiting; gensam.c's touch by state is
/// tests/golden/samatra-world.json; --start-bomb-ship.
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
        for (int i = 0; i < 600 && world.Find(id)!.Ship.Battle is { } wb; ++i)
        {
            // Its crew kept up: a retreat, not a death (the guards can kill it first, and after the game over no
            // meeting ends: audit finding F53).
            if (wb.FighterOf(id)?.Starship.RaceDesc is { } rd)
                rd.CrewLevel = rd.MaxCrew;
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

    // ------------------------------------------------------------ the touch (item 2)

    private const string Remnants = "urquan,blackurq,urquan,blackurq,urquan,blackurq";

    // The player touches the Sa-Matra (the fifth planet's moon): its meeting, if one starts.
    private static Meeting? Touch(GameWorld world, string id)
    {
        if (world.Find(id)!.Ship.Ip is { } ip)
            ip.EscapeCounter = 0;
        world.PutInOrbit(id, SaMatra(world), 4, 0);
        return world.MeetingOf(id);
    }

    private static string Ships(Meeting m) => (m.Infinite ? "infinite " : "") + string.Join(",", m.Ships.Select(s => s.Ship));

    // The players' ships kept whole meanwhile, for some frames with the given input for one player.
    private static void Fight(GameWorld world, WorldBattle wb, int frames, string id, ShipInput input)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var f in wb.Fighters)
                if (f.Starship.RaceDesc is { } rd)
                {
                    rd.CrewLevel = rd.MaxCrew;
                    if (f.Starship.Ship is { CrewLevel: > 0 } e)   // not while it comes in or warps out
                        e.CrewLevel = rd.MaxCrew;
                }
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, p.Id == id ? input : ShipInput.None);
            world.Step();
        }
    }

    // The player retreats from their meeting's battle, the players' ships kept whole meanwhile.
    private static void RunAway(GameWorld world, string id)
    {
        var ship = world.Find(id)!.Ship;
        for (int i = 0; i < 600 && ship.Battle is { } wb; ++i)
            Fight(world, wb, 1, id, ShipInput.TakeOff);
        Assert.Null(ship.Battle);
        Assert.False(ship.Destroyed);
    }

    // The system made afresh: everyone out of it, then the given players back in.
    private static void Remake(GameWorld world, params string[] ids)
    {
        foreach (var p in world.Players.Where(p => p.Ship.SystemStar == SaMatra(world)).ToList())
            world.PutInHyperspace(p.Id);
        Frames(world, 1);
        foreach (var id in ids)
            world.PutInSystem(id, SaMatra(world));
        Frames(world, 1);
    }

    // With fleet ships, the host's pick screen: the flagship (the bomb ship) flown, the fleet's ships kept back.
    private static void PickTheFlagship(GameWorld world, Meeting m)
    {
        if (m.Battle!.FighterOf("h")?.Pick is not { } menu)
            return;
        while (menu.Column != PickShipMenu.FlagshipColumn)
            world.PickShipKey("h", menu.Column < PickShipMenu.FlagshipColumn ? MenuKey.Right : MenuKey.Left);
        world.PickShipKey("h", MenuKey.Select);
    }

    private static List<(string, string)> Told(GameWorld world) =>
        world.TakeNotices().Select(n => (n.PlayerId, n.Text)).ToList();

    [ContentFact]
    public void TheTouchIsGensamsByState()
    {
        // tests/golden/samatra-world.json: GenerateSaMatra_generateOrbital at the fifth planet's moon, by the story,
        // UQM's one ship the bomb ship. The port's touch by the host's bomb ship starts the Ur-Quan's talk with
        // bit 7, the same ships (the endless fleet or the six remnants), the system's groups put aside, never an
        // orbit, URQUAN_PROTECTING_SAMATRA the meeting's own; and with none left (the port's six destroyed) the
        // last battle is due, the cavalry coming as UQM's asks it (the civil war, then the Yehat alive, then the
        // host's fleet's room).
        var golden = Golden.Load("samatra-world");
        var cases = golden.GetProperty("cases").EnumerateArray().ToList();
        Assert.Equal(12, cases.Count);
        var races = golden.GetProperty("races");
        int Recorded(string race) => races.GetProperty(race).GetInt32();
        int urquanComm = golden.GetProperty("conversations").GetProperty("URQUAN").GetInt32();
        int rebelComm = golden.GetProperty("conversations").GetProperty("YEHAT_REBEL").GetInt32();
        int lastBattle = golden.GetProperty("activity").GetProperty("IN_LAST_BATTLE").GetInt32();
        foreach (var c in cases)
        {
            string name = c.GetProperty("name").GetString()!;
            var state = c.GetProperty("state");
            var world = NewGame();
            Assert.Equal(golden.GetProperty("star").GetInt32(), SaMatra(world));
            var story = world.Story!;
            world.MakeBombShip();
            foreach (var f in new[] { "URQUAN_MESSED_UP", "KOHR_AH_FRENZY", "YEHAT_CIVIL_WAR" })
                story.Set(f, state.GetProperty(f).GetInt32());
            bool alive = state.GetProperty("alive").GetInt32() == 1;
            if (!alive)
            {
                story.SetFleet("YEHAT_SHIP", story.Fleets[Race(world, "YEHAT_SHIP")] with { ActualStrength = 0 });
                story.SetAlliance("YEHAT_SHIP", Allied.Dead);
            }
            int room = state.GetProperty("room").GetInt32();
            uint n = 0;
            if (room < HostFleet.MaxShips)
                world.Fleet.Add(story.Rules, "ARILOU_SHIP", HostFleet.MaxShips - room, () => n++);
            Assert.Equal(room, world.Fleet.Room);
            world.PutInSystem("h", SaMatra(world));
            Frames(world, 1);
            var d = Draw(world);
            int groups = d.Groups.Count;
            var calls = c.GetProperty("calls").EnumerateArray().ToList();
            string Kind(System.Text.Json.JsonElement k) => k[0].GetString()!;
            var m = Touch(world, "h");
            Assert.True(m is not null, name);
            Assert.Equal(0, c.GetProperty("entered").GetInt32());
            Assert.Null(world.Host.Ship.Ip!.Orbit);
            // The talk: the Ur-Quan's conversation, bit 7, under its lock, before any second comm.
            var comms = calls.Where(k => Kind(k) == "comm").Select(k => k[1].GetInt32()).ToList();
            Assert.Equal(urquanComm, comms[0]);
            Assert.Equal("URQUAN_CONVERSATION", m!.Conversation);
            Assert.Equal(m.WorldTalk!.GlobalFlags, calls.First(k => Kind(k) == "flags")[1].GetInt32());
            Assert.Equal(m.ProtectingSaMatra ? 1 : 0, calls.First(k => Kind(k) == "protecting")[1].GetInt32());
            // The ships cloned, in order: the endless fleet (65535) or the six with full crews (0).
            var clones = calls.Where(k => Kind(k) == "clone").Select(k => (k[1].GetInt32(), k[2].GetInt32())).ToList();
            var shipOf = new Dictionary<int, string> { [Recorded("URQUAN_SHIP")] = "urquan", [Recorded("BLACK_URQUAN_SHIP")] = "blackurq" };
            Assert.Equal((clones.Count == 1 && clones[0].Item2 == 65535 ? "infinite " : "") + string.Join(",", clones.Select(k => shipOf[k.Item1])),
                Ships(m));
            Assert.All(clones, k => Assert.Contains(k.Item2, new[] { 0, 65535 }));
            // The groups put aside first (PutGroupInfo GROUPS_RANDOM, GROUP_SAVE_IP), no race standing down (no
            // NotifyOthers), the talk's battle group the Sa-Matra's while this making built the guards.
            Assert.Equal((m.WorldTalk.PutAside, m.WorldTalk.StandDown), (Kind(calls[0]) == "put", calls.Any(k => Kind(k) == "notify")));
            Assert.Equal((0, 255), (calls[0][1].GetInt32(), calls[0][2].GetInt32()));
            Assert.Equal(story.Get("URQUAN_MESSED_UP") == 0 ? 16 : 0, groups);
            Assert.Equal(story.Get("URQUAN_MESSED_UP") == 0 ? "SAMATRA_GRPOFFS0" : null, m.Talk!.BattleGroup);
            // After it: with none left (the six destroyed), the last battle with the cavalry as UQM's.
            bool noneLeft = (c.GetProperty("activity").GetInt32() & lastBattle) != 0;
            Assert.Equal(state.GetProperty("destroy").GetInt32() == 1, noneLeft);
            Assert.Equal(noneLeft, c.GetProperty("protecting").GetInt32() == 1);
            if (!noneLeft)
                continue;
            Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
            PickTheFlagship(world, m);
            WorldTalkTests.WinTheBattle(world, m);
            Frames(world, 1);
            Assert.Empty(m.Left!);
            Assert.True(world.LastBattle is { Cavalry: var cavalry } && cavalry == comms.Contains(rebelComm), name);
            Assert.Equal(story.Get("YEHAT_CIVIL_WAR") != 0, calls.Any(k => Kind(k) == "sphere"));
            Assert.Equal(story.Get("YEHAT_CIVIL_WAR") != 0 && alive, calls.Any(k => Kind(k) == "escort"));
            Assert.All(calls.Where(k => Kind(k) == "sphere"), k => Assert.Equal((Recorded("YEHAT_SHIP"), alive ? 1 : 0), (k[1].GetInt32(), k[2].GetInt32())));
            Assert.All(calls.Where(k => Kind(k) == "escort"), k => Assert.Equal((Recorded("YEHAT_REBEL_SHIP"), room), (k[1].GetInt32(), k[2].GetInt32())));
        }
    }

    [ContentFact]
    public void AGuestsTouchBeforeAndAfterTheCompulsionMeetsTheEndlessFleetAndRetreats()
    {
        var world = NewGame("g");
        var story = world.Story!;
        world.MakeBombShip();
        world.PutInSystem("h", SaMatra(world));
        world.PutInSystem("g", SaMatra(world));
        Frames(world, 1);
        var d = Draw(world);
        uint units = world.Find("g")!.Ship.Hold.ResourceUnits;
        foreach (bool compelled in new[] { false, true })
        {
            var m = Touch(world, "g")!;
            Assert.Equal(("infinite urquan", true), (Ships(m), m.ProtectingSaMatra));
            Assert.Equal(compelled ? null : "SAMATRA_GRPOFFS0", m.Talk!.BattleGroup);
            Assert.Equal(MeetingStep.Encounter, m.Step);   // the Ur-Quan's talk is hostile
            Assert.Null(world.Find("g")!.Ship.Ip!.Orbit);
            // The groups put aside meanwhile, none standing down.
            Assert.All(d.Groups, g => Assert.Equal(IpGroup.OnStation | IpGroup.IgnoreFlagship, g.Task));
            Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
            var wb = m.Battle!;
            Assert.Equal((true, false), (wb.EnemyFleet.Infinite, wb.Start.PaysSalvage));
            Fight(world, wb, 30, "g", ShipInput.None);
            RunAway(world, "g");
            Assert.Equal(MeetingStep.Done, m.Step);
            Assert.Null(world.LastBattle);
            Assert.Equal(units, world.Find("g")!.Ship.Hold.ResourceUnits);
            Assert.Null(world.Find("g")!.Ship.Ip!.Orbit);   // flying on, by the Sa-Matra
            if (!compelled)
            {
                story.Set("URQUAN_MESSED_UP", 1);
                Remake(world, "h", "g");
                d = Draw(world);
                Assert.Empty(d.Groups);
            }
        }
    }

    [ContentFact]
    public void AFoughtTouchLeavingShipsTurnsTheFleetsFirstRaceOnThePlayersAsUqmsGuardsDo()
    {
        // gensam.c's touch comes back by EnterPlanetOrbit's LoadSolarSys and ResetSolarSys, no reinitNpcs: after a
        // battle with ships left, UninitEncounter's EncounterRace (the fleet's first ship's race: the Ur-Quan's
        // endless fleet, the Kohr-Ah's in the frenzy) turns that race's guards on the players (DoMissions); the
        // other race's stay on station, ignoring them. (The six destroyed: ATouchEndingWithTheSixDestroyedTurnsNobody.)
        foreach (bool frenzy in new[] { false, true })
        {
            var world = NewGame("g");
            world.MakeBombShip();
            world.Story!.Set("KOHR_AH_FRENZY", frenzy ? 1 : 0);
            int star = SaMatra(world);
            world.PutInSystem("h", star);
            world.PutInSystem("g", star);
            Frames(world, 1);
            Told(world);
            var d = Draw(world);
            var m = Touch(world, "g")!;
            string first = frenzy ? "BLACK_URQUAN_SHIP" : "URQUAN_SHIP";
            Assert.Equal(frenzy ? "infinite blackurq" : "infinite urquan", Ships(m));
            Assert.Equal("URQUAN_CONVERSATION", m.Conversation);
            Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
            Fight(world, m.Battle!, 30, "g", ShipInput.None);
            RunAway(world, "g");
            Frames(world, 1);
            var turned = d.Groups.Where(g => g.Race == Race(world, first)).ToList();
            Assert.Equal(12, turned.Count);
            Assert.All(turned, g => Assert.Equal((0, IpGroup.InterceptPlayer), (g.Task & IpGroup.IgnoreFlagship, g.DestLoc)));
            Assert.All(d.Groups.Except(turned), g => Assert.Equal(IpGroup.OnStation | IpGroup.IgnoreFlagship, g.Task));
            Assert.Equal(-1, d.EncounterRace);
            // The host, not in the battle, told the race turns on them.
            Assert.Contains(("h", $"The {Meeting.RaceName(first)}'s ships turn on you."), Told(world));
        }
    }

    [ContentFact]
    public void ATouchEndingWithTheSixDestroyedTurnsNobody()
    {
        // With the six destroyed (gensam.c's EncounterRace -1) nobody turns: the bomb ship, alone in the system,
        // compels the guards with its own Pet and touches the Sa-Matra at once, the fleeing guards still there (the
        // system's groups fly only while a player flies there). A touch ending with no fight turns nobody either
        // (BuildBattle's EncounterRace -1, no UninitEncounter), but can't be seen to: with guards in the system every
        // touch's talk greets with HELLO_SAMATRA, hostile, so it ends in a fight or is dropped (a player leaving,
        // AbandonMeeting, which ends nothing); the peaceful ending comes only with no guards made.
        var world = NewGame();
        var story = world.Story!;
        world.MakeBombShip();
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        UsePet(world, "h");
        Choose(world, "h", "compel_urquan");
        MeetingTests.HearClosing(world, "h");
        Frames(world, 1);
        Assert.Equal(1, story.Get("URQUAN_MESSED_UP"));
        var d = Draw(world);
        static bool Fleeing(IpGroup g) => (g.Task & ~IpGroup.ReformGroup) == (IpGroup.Flee | IpGroup.IgnoreFlagship);
        Assert.Equal(16, d.Groups.Count(g => g.InSystem && Fleeing(g)));
        var m = Touch(world, "h")!;
        Assert.Equal(Remnants, Ships(m));
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        WorldTalkTests.WinTheBattle(world, m);
        Frames(world, 2);
        Assert.Equal(MeetingStep.Done, m.Step);
        Assert.Empty(m.Left!);
        Assert.Contains(d.Groups, g => g.InSystem);
        // Still fleeing, ignoring the players (NotifyOthers' IPNL_INTERCEPT_PLAYER would clear IGNORE_FLAGSHIP).
        Assert.All(d.Groups, g => Assert.True(Fleeing(g), $"{g.Task}"));
    }

    [ContentFact]
    public void TouchingTheSaMatraDuringAnothersFightThereIsTheTouchersOwnTouch()
    {
        // A ship touching the moon while a guest fights the endless fleet there (the Ur-Quan's lock free once the
        // talk's battle has begun) starts a meeting of its own, its fleet by the toucher: after the compulsion, the
        // six for the host's bomb ship.
        var world = NewGame("g");
        world.MakeBombShip();
        world.Story!.Set("URQUAN_MESSED_UP", 1);
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        var guest = Touch(world, "g")!;
        Assert.Equal("infinite urquan", Ships(guest));
        Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
        var wb = guest.Battle!;
        Frames(world, 1);
        var m = Touch(world, "h")!;
        Assert.NotSame(guest, m);
        Assert.Equal((Remnants, true), (Ships(m), m.ProtectingSaMatra));
        // As if it had flown in from outside the marker's reach: only its being in its own meeting keeps it out.
        Assert.True(world.LetIntoBattle("h"));
        Assert.True(world.InReach(wb.Place, world.Host.Ship));
        Frames(world, 1);
        Assert.Same(m, world.MeetingOf("h"));
        Assert.Null(world.Host.Ship.Battle);
        Assert.DoesNotContain(wb.Fighters, f => f.Player.Id == "h");
    }

    [ContentFact]
    public void TheBombShipsTouchBeforeTheCompulsionMeetsTheEndlessFleetAndCantRetreat()
    {
        var world = NewGame();
        world.MakeBombShip();
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        var m = Touch(world, "h")!;
        Assert.Equal("infinite urquan", Ships(m));
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var wb = m.Battle!;
        for (int i = 0; i < 400 && !wb.Fighters.Any(f => f.Player.Id == "h" && f.FlyingOwnShip && f.Starship.Ship is not null); ++i)
            Fight(world, wb, 1, "h", ShipInput.None);
        Assert.Contains(wb.Fighters, f => f.Player.Id == "h" && f.FlyingOwnShip && f.Code.BombCarrier);
        Fight(world, wb, 300, "h", ShipInput.TakeOff);   // Escape held: the bomb's carrier can't run
        Assert.Null(wb.Outcome);
        Assert.Same(wb, world.Host.Ship.Battle);
        Assert.Equal(MeetingStep.Battle, m.Step);
    }

    [ContentFact]
    public void TheBombShipsTouchAfterTheCompulsionMeetsTheSixAndTheirDestructionStartsTheFinale()
    {
        var world = NewGame("g");
        var story = world.Story!;
        world.MakeBombShip();
        story.Set("URQUAN_MESSED_UP", 1);
        story.Set("YEHAT_CIVIL_WAR", 1);   // the cavalry, the host's fleet with room
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        Told(world);
        uint units = world.Host.Ship.Hold.ResourceUnits;
        var m = Touch(world, "h")!;
        Assert.Equal((Remnants, true), (Ships(m), m.ProtectingSaMatra));
        Assert.Null(m.Talk!.BattleGroup);   // no guards made
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var wb = m.Battle!;
        Assert.Equal((false, false), (wb.EnemyFleet.Infinite, wb.Start.PaysSalvage));
        Assert.Equal(Remnants, string.Join(",", wb.EnemyFleet.Ships.Select(s => s.Ship)));
        // A guest joins by the marker, at the Sa-Matra in the fifth planet's inner system (the host's place, by
        // the moon's image): flying in from out of its reach, 7 pixels from it, short of touching the Sa-Matra.
        Assert.Equal(4, wb.Place.InnerPlanet);
        var at = IpGeometry.LocationToDisplay(new IpPoint((short)wb.Place.X, (short)wb.Place.Y), IpGeometry.MaxZoomRadius);
        var near = IpGeometry.DisplayToLocation(new IpPoint((short)(at.X + 7), at.Y), IpGeometry.MaxZoomRadius);
        world.Find("g")!.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[star], near.X, near.Y, inner: 4);
        Assert.True(world.LetIntoBattle("g"));
        for (int i = 0; i < 60 && world.Find("g")!.Ship.Battle is null; ++i)
            Frames(world, 1);
        Assert.Same(wb, world.Find("g")!.Ship.Battle);
        WorldTalkTests.WinTheBattle(world, m);
        Frames(world, 1);
        Assert.Equal(MeetingStep.Done, m.Step);
        Assert.Empty(m.Left!);
        // No salvage and no tally; the finale begun (endgame item 5): the cavalry first, their talk's story pause
        // begun at the frame's end, the host its replier (LastBattleTests has the rest).
        Assert.Equal((0u, 0, units), (wb.SalvagePaid, wb.EnemiesDestroyed, world.Host.Ship.Hold.ResourceUnits));
        Assert.Equal(("h", true, LastBattleStep.Cavalry), (world.LastBattle!.PlayerId, world.LastBattle.Cavalry, world.LastBattle.Step));
        Assert.Equal(("the Yehat rebels' cavalry", "h"), (world.Pause!.What, world.Pause.Replier.Id));
        Assert.DoesNotContain(Told(world), t => t.Item2.Contains("later version", StringComparison.Ordinal));
        Assert.Null(world.Host.Ship.Ip!.Orbit);
        Assert.Null(world.Host.Ship.Meeting);
        // A save now loads into the finale at its encounter screen, the cavalry's ships given already (question 7).
        var loaded = HostSave.FromJson(HostSave.ToJson(world), SystemGroupTests.Systems.Value, TestContent.Shapes);
        Assert.Equal(("h", false, LastBattleStep.ScreenDue), (loaded.LastBattle!.PlayerId, loaded.LastBattle.Cavalry, loaded.LastBattle.Step));
        Assert.Equal((1, 3), (loaded.Story!.Get("URQUAN_MESSED_UP"), loaded.Story.Get("CHMMR_BOMB_STATE")));
    }

    [ContentFact]
    public void WithTheHostsFleetFullOrTheYehatGoneTheFinaleBeginsWithoutTheCavalry()
    {
        // gensam.c:216-218 through the game: the civil war on, but the host's fleet without room
        // (EscortFeasibilityStudy) or the Yehat gone (StartSphereTracking): no cavalry, told without it.
        foreach (bool full in new[] { true, false })
        {
            var world = NewGame();
            var story = world.Story!;
            world.MakeBombShip();
            story.Set("URQUAN_MESSED_UP", 1);
            story.Set("YEHAT_CIVIL_WAR", 1);
            uint n = 0;
            if (full)
                world.Fleet.Add(story.Rules, "ARILOU_SHIP", world.Fleet.Room, () => n++);
            else
            {
                story.SetFleet("YEHAT_SHIP", story.Fleets[Race(world, "YEHAT_SHIP")] with { ActualStrength = 0 });
                story.SetAlliance("YEHAT_SHIP", Allied.Dead);
            }
            Assert.Equal(full ? 0 : HostFleet.MaxShips, world.Fleet.Room);
            world.PutInSystem("h", SaMatra(world));
            Frames(world, 1);
            Told(world);
            var m = Touch(world, "h")!;
            Assert.Equal(Remnants, Ships(m));
            Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
            PickTheFlagship(world, m);
            WorldTalkTests.WinTheBattle(world, m);
            Frames(world, 1);
            Assert.Empty(m.Left!);
            // No cavalry: the host's encounter screen with the Sa-Matra at once, at the frame's end (endgame item 5).
            Assert.Equal(("h", false, LastBattleStep.Screen), (world.LastBattle!.PlayerId, world.LastBattle.Cavalry, world.LastBattle.Step));
            Assert.True(world.MeetingOf("h") is { LastBattle: true, Step: MeetingStep.Encounter });
            Assert.False(world.StoryPaused);
        }
    }

    [ContentFact]
    public void ACompulsionDuringTheBombShipsEndlessFleetMeetingLeavesThatMeetingAsItBegan()
    {
        // The fleet is fixed at the touch (gensam.c clones it before the talk): the bomb ship touches before the
        // compulsion and meets the endless fleet; a guest's Pet compels the Ur-Quan while the bomb ship is on its
        // encounter screen, and its battle is still with the endless fleet (made afresh at the battle's start it
        // would be the six remnants, the bomb ship's after the compulsion).
        var world = NewGame("g");
        var story = world.Story!;
        world.MakeBombShip();
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        var m = Touch(world, "h")!;
        Assert.Equal(("infinite urquan", MeetingStep.Encounter), (Ships(m), m.Step));
        // The Pet's talk compels the Ur-Quan, the bomb ship in the system.
        var pet = UsePet(world, "g");
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Lines(pet.Talk!));
        Choose(world, "g", "compel_urquan");
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(1, story.Get("URQUAN_MESSED_UP"));
        Assert.Equal(Remnants, string.Join(",", GameWorld.SaMatraFleet(story, bombShip: true).Races.Select(r =>
            story.Rules.RaceShips[story.Rules.RaceIndex(r)].Ship)));
        // The bomb ship's meeting as it began: the endless fleet, its greeting the guards' (the talk's battle group).
        Assert.Equal(("infinite urquan", true, "SAMATRA_GRPOFFS0"), (Ships(m), m.ProtectingSaMatra, m.Talk!.BattleGroup));
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var wb = m.Battle!;
        Assert.Equal((true, "urquan", false), (wb.EnemyFleet.Infinite, string.Join(",", wb.EnemyFleet.Ships.Select(s => s.Ship)),
            wb.Start.PaysSalvage));
        Assert.Null(world.LastBattle);
    }

    [ContentFact]
    public void TheBombShipJoiningAGuestsEndlessFleetBattleThereCantRetreat()
    {
        // The owner's decision (2026-12-04): the host's bomb ship flying into the marker's reach of a guest's battle
        // with the endless fleet at the Sa-Matra joins it, and as the bomb's carrier can't retreat (as UQM's bomb
        // ship can't: the endless fleet, the game over), the compulsion made or not.
        foreach (bool compelled in new[] { false, true })
        {
            var world = NewGame("g");
            world.MakeBombShip();
            world.Story!.Set("URQUAN_MESSED_UP", compelled ? 1 : 0);
            int star = SaMatra(world);
            world.PutInSystem("h", star);
            world.PutInSystem("g", star);
            Frames(world, 1);
            var m = Touch(world, "g")!;
            Assert.Equal("infinite urquan", Ships(m));
            Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
            var wb = m.Battle!;
            var at = IpGeometry.LocationToDisplay(new IpPoint((short)wb.Place.X, (short)wb.Place.Y), IpGeometry.MaxZoomRadius);
            var near = IpGeometry.DisplayToLocation(new IpPoint((short)(at.X + 7), at.Y), IpGeometry.MaxZoomRadius);
            world.Host.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[star], near.X, near.Y, inner: 4);
            Assert.True(world.LetIntoBattle("h"));
            for (int i = 0; i < 60 && world.Host.Ship.Battle is null; ++i)
                Frames(world, 1);
            Assert.Same(wb, world.Host.Ship.Battle);
            for (int i = 0; i < 600 && !wb.Fighters.Any(f => f.Player.Id == "h" && f.FlyingOwnShip && f.Starship.Ship is not null); ++i)
                Fight(world, wb, 1, "h", ShipInput.None);
            Assert.Contains(wb.Fighters, f => f.Player.Id == "h" && f.FlyingOwnShip && f.Code.BombCarrier);
            Fight(world, wb, 300, "h", ShipInput.TakeOff);   // Escape held: the bomb's carrier can't run
            Assert.Same(wb, world.Host.Ship.Battle);
            Assert.Null(wb.Outcome);
            Assert.True(wb.EnemyFleet.Infinite);
        }
    }

    [ContentFact]
    public void TheBombShipsTouchWaitsOnAGuestsUrquanLockAndMeetsTheSixAtItsNextTouch()
    {
        var world = NewGame("g");
        var story = world.Story!;
        world.MakeBombShip();
        story.Set("URQUAN_MESSED_UP", 1);
        int star = SaMatra(world);
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        Told(world);
        var guest = Touch(world, "g")!;
        Assert.Equal("infinite urquan", Ships(guest));
        // The guest's talk holds the Ur-Quan's lock: the bomb ship's touch starts nothing, by the world, told.
        Assert.Null(Touch(world, "h"));
        Assert.Null(world.Host.Ship.Ip!.Orbit);
        Assert.Contains(("h", "g is talking to the Ur-Quan."), Told(world));
        Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
        RunAway(world, "g");
        var m = Touch(world, "h")!;
        Assert.Equal(Remnants, Ships(m));
    }

    [ContentFact]
    public void AGuestsTalkWithAKohrAhGuardDoesntKeepTheBombShipsTouchWaiting()
    {
        // The guest meets a guard alone in the system, then the bomb ship comes in and touches the Sa-Matra.
        foreach (string race in new[] { "URQUAN_SHIP", "BLACK_URQUAN_SHIP" })
        {
            var world = NewGame("g");
            world.MakeBombShip();
            int star = SaMatra(world);
            world.PutInSystem("g", star);
            Frames(world, 1);
            var guard = MeetGuard(world, "g", Draw(world).Groups.First(g => g.Race == Race(world, race)));
            Assert.Equal(race, guard.RaceId);
            world.PutInSystem("h", star);
            Frames(world, 1);
            Told(world);
            var m = Touch(world, "h");
            if (race == "URQUAN_SHIP")
            {
                // An Ur-Quan guard's meeting holds the Ur-Quan's lock: the touch waits, the bomb ship told.
                Assert.Null(m);
                Assert.Contains(("h", "g is talking to the Ur-Quan."), Told(world));
            }
            else
            {
                // A Kohr-Ah guard's holds the Kohr-Ah's: the touch starts the Ur-Quan's talk.
                Assert.Equal(("infinite urquan", "URQUAN_CONVERSATION"), (Ships(m!), m!.Conversation));
            }
        }
    }

    [ContentFact]
    public void InTheFrenzyAfterTheCompulsionTheBombShipsHailEndsInPeaceTheSixLeftUntilAttacked()
    {
        var world = NewGame();
        var story = world.Story!;
        world.MakeBombShip();
        story.Set("URQUAN_MESSED_UP", 1);
        story.Set("KOHR_AH_FRENZY", 1);
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        // The first visit: INIT_FLEE_HUMAN, LoserUrquan's questions, bye_wars_over to peace.
        var m = Touch(world, "h")!;
        Assert.Equal((Remnants, MeetingStep.Encounter, (string?)null), (Ships(m), m.Step, m.Talk!.BattleGroup));
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Equal(new[] { "INIT_FLEE_HUMAN" }, Lines(m.Talk));
        Assert.Equal(new[] { "why_flee", "what_happens_now", "what_about_you", "bye_wars_over" }, Offers(m.Talk));
        Choose(world, "h", "why_flee");
        Assert.Contains("FLEE_BECAUSE", Lines(m.Talk));
        Choose(world, "h", "bye_wars_over");
        Assert.Contains("GOODBYE_WARS_OVER", Lines(m.Talk));
        MeetingTests.HearClosing(world, "h");
        Frames(world, 1);
        Assert.Equal((MeetingStep.Done, 6), (m.Step, m.Left!.Count));
        Assert.Null(world.LastBattle);
        Assert.Null(world.Host.Ship.Ip!.Orbit);
        Assert.Equal(1, story.Get("URQUAN_VISITS"));
        // The next: SUBSEQUENT_FLEE_HUMAN, peace at once; six afresh.
        var again = Touch(world, "h")!;
        Assert.Equal(Remnants, Ships(again));
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.Equal(new[] { "SUBSEQUENT_FLEE_HUMAN" }, Lines(again.Talk!));
        MeetingTests.HearClosing(world, "h");
        Frames(world, 1);
        Assert.Equal((MeetingStep.Done, 6), (again.Step, again.Left!.Count));
        Assert.Null(world.LastBattle);
        // Attack on the encounter screen fights them.
        var fought = Touch(world, "h")!;
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        Assert.Equal(MeetingStep.Battle, fought.Step);
        Assert.Equal((Remnants, false), (string.Join(",", fought.Battle!.EnemyFleet.Ships.Select(s => s.Ship)), fought.Battle.Start.PaysSalvage));
    }

    [ContentFact]
    public void StartBombShipMakesTheHostsFlagshipTheBombShip()
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "host", "Host", systems, TestContent.Shapes);
        var world = host.World;
        var story = world.Story!;
        var ship = world.Host.Ship;
        int crew = ship.Hold.Crew;
        Assert.Equal("The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)", host.StartBombShip());
        // chmmrc.c's rebuild without the starbase: the modules to the back, the bomb's ten in front, a thruster and
        // jets in every slot; its crew kept (as the hold allows), no landers, 1,000,000 RU, the Utwig bomb taken.
        Assert.Equal(new[] { 4, 5, 3, 1, 0, 1, 3, 4, 5, 2 }.Select(b => (byte)(ShipModules.BombModule0 + b)),
            ship.Modules.ModuleSlots.Take(10));
        Assert.All(ship.Modules.DriveSlots, s => Assert.Equal(ShipModules.FusionThruster, s));
        Assert.All(ship.Modules.JetSlots, s => Assert.Equal(ShipModules.TurningJets, s));
        Assert.Equal((Math.Min(crew, ship.Hold.CrewCapacity), 0, 1_000_000u), (ship.Hold.Crew, ship.Hold.Landers, ship.Hold.ResourceUnits));
        Assert.Equal((3, 0, 0, 0), (story.Get("CHMMR_BOMB_STATE"), story.Get("CHMMR_HOME_VISITS"), story.Get("CHMMR_STACK"),
            story.ModuleCost(ShipModules.Names[ShipModules.PlanetLander])));
        Assert.Equal(Allied.Good, story.Alliance("CHMMR_SHIP"));
        Assert.True(world.IsBombShip(world.Host));
        // Refused in a meeting.
        var met = NewGame();
        met.PutInSystem("h", SaMatra(met));
        Assert.NotNull(Touch(met, "h"));
        Assert.Throws<InvalidOperationException>(() => met.MakeBombShip());
        Assert.Equal(0, met.Story!.Get("CHMMR_BOMB_STATE"));
    }
}
