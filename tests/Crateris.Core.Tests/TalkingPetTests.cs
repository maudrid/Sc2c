// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Comm;
using Crateris.Core.Comm.Scripts;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The Talking Pet's world (the stage 3c plan's item 10; its question 10):
/// genpet.c's whole against UQM's own (tests/golden/pet-world.json: which
/// talk orbiting the Umgah's world starts, what follows it, the jump's
/// encounter and fuel); in the game, the zombies' talk hypnotising its
/// answerer (PLAYER_HYPNOTIZED each ship's own), the jump moving and
/// charging only that ship and passing 15 days as everyone's story pause,
/// the Ur-Quan's group made beside it and meeting it under their lock (or
/// waiting), their talk clearing the field; the zombies beaten and the Pet's
/// deal bringing it aboard the answerer's ship; the Pet alone with the Umgah
/// gone, and their ruins once it's taken; the hypnosis saved with the ship
/// and its group made afresh on coming back; the zombies back with the Pet
/// taken; the Pet used as a device (a ship to compel, the Sa-Matra).
/// </summary>
[Trait("Topic", "story")]
public class TalkingPetTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);
    private static readonly StoryRules Rules = StoryRules.Load(DataDir);

    // commglue.h's CONVERSATION numbers the recording names: UMGAH_CONVERSATION, TALKING_PET_CONVERSATION.
    private const int UmgahConversation = 17, PetConversation = 22;

    // ------------------------------------------------------------ genpet.c, against UQM

    [Fact]
    public void GenpetsTalksJumpAndFuelAreUqms()
    {
        var golden = Golden.Load("pet-world");
        var cases = golden.GetProperty("cases").EnumerateArray().ToList();
        Assert.Equal(17, cases.Count);
        int umgah = Rules.RaceIndex("UMGAH_SHIP"), urquan = Rules.RaceIndex("URQUAN_SHIP");
        var u = golden.GetProperty("urquan");
        Assert.Equal(urquan, u.GetProperty("race").GetInt32());
        int starX = golden.GetProperty("star_x").GetInt32(), starY = golden.GetProperty("star_y").GetInt32();
        var map = StarMap.Load(DataDir);
        var star = map.Stars.Single(s => s.Special == "TALKING_PET_DEFINED");
        Assert.Equal((golden.GetProperty("star").GetInt32(), starX, starY), (star.Number, (int)star.X, (int)star.Y));
        var activity = golden.GetProperty("activity");
        int zapped = activity.GetProperty("IN_HYPERSPACE").GetInt32() | activity.GetProperty("START_ENCOUNTER").GetInt32();
        foreach (var c in cases)
        {
            string name = c.GetProperty("name").GetString()!;
            var state = c.GetProperty("state");
            var fields = new Dictionary<string, int>
            {
                ["UMGAH_ZOMBIE_BLOBBIES"] = state.GetProperty("UMGAH_ZOMBIE_BLOBBIES").GetInt32(),
                ["TALKING_PET"] = state.GetProperty("TALKING_PET").GetInt32(),
                ["PLAYER_HYPNOTIZED"] = state.GetProperty("PLAYER_HYPNOTIZED").GetInt32(),
            };
            bool alive = state.GetProperty("alive").GetInt32() == 1;
            var calls = c.GetProperty("calls").EnumerateArray().ToList();
            string Kind(JsonElement call) => call[0].GetString()!;
            // StartSphereTracking asked as often, in the same places, with the same answer.
            int asked = 0;
            bool Live()
            {
                ++asked;
                return alive;
            }

            var start = PetsWorld.Start(f => fields[f], Live);
            Assert.True((start == PetsWorldStart.Orbit) == (c.GetProperty("entered").GetInt32() == 1), name);
            var clones = calls.Where(k => Kind(k) == "clone").Select(k => (Race: k[1].GetInt32(), Crew: k[2].GetInt32())).ToList();
            var comms = calls.Where(k => Kind(k) == "comm").Select(k => k[1].GetInt32()).ToList();
            var expectedClones = start switch
            {
                PetsWorldStart.Umgah => new[] { (umgah, 65535) },
                PetsWorldStart.Zombies => Enumerable.Repeat((umgah, 0), PetsWorld.ZombieShips).ToArray(),
                _ => Array.Empty<(int, int)>(),
            };
            Assert.Equal(expectedClones, clones);
            var talks = new List<int>();
            if (start == PetsWorldStart.Umgah)
                talks.Add(UmgahConversation);
            else if (start == PetsWorldStart.Zombies)
                talks.Add(PetConversation);
            if (start != PetsWorldStart.Orbit)
            {
                // The first talk's doing, as the case says; then genpet.c's code after it.
                if (state.GetProperty("hypnotize").GetInt32() == 1)
                    fields["PLAYER_HYPNOTIZED"] = 1;
                bool survivors = clones.Count > 0 && state.GetProperty("destroy").GetInt32() == 0;
                var after = PetsWorld.After(f => fields[f], survivors, Live);
                if (after == PetsWorldAfter.PetTalk)
                    talks.Add(PetConversation);
                Assert.True((after == PetsWorldAfter.Zap) == calls.Any(k => Kind(k) == "insert"), name);
                Assert.True((after == PetsWorldAfter.Zap) == (c.GetProperty("activity").GetInt32() == zapped), name);
                // The groups put aside and back, the Umgah's sphere's: every state that doesn't orbit.
                Assert.Equal(new[] { "put", "reinit" }, calls.Where(k => Kind(k) is "put" or "reinit").Take(2).Select(Kind));
                Assert.Equal("get", Kind(calls[^1]));
                if (after == PetsWorldAfter.Zap)
                    CheckZap(c, name, starX, starY, u);
            }
            Assert.Equal(talks, comms);
            Assert.True(calls.Count(k => Kind(k) == "sphere") == asked, $"{name}: StartSphereTracking asked {asked} times");
            Assert.All(calls.Where(k => Kind(k) == "sphere"), k => Assert.Equal(umgah, k[1].GetInt32()));
            Assert.Equal(fields["PLAYER_HYPNOTIZED"], c.GetProperty("hypnotized").GetInt32());
        }
    }

    // ZapToUrquanEncounter: the encounter, the fade and the days, the fuel, the ship's place.
    private static void CheckZap(JsonElement c, string name, int starX, int starY, JsonElement u)
    {
        var calls = c.GetProperty("calls").EnumerateArray().ToList();
        var state = c.GetProperty("state");
        var fade = calls.Single(k => k[0].GetString() == "fade");
        Assert.Equal(2 * Talk.OneSecond, fade[2].GetInt32());   // FadeAllToBlack over two seconds: TimeSkip's fade
        Assert.Equal(TimeSkip.FadeFrames, 2 * GameClock.FramesPerSecond);
        Assert.Equal(PetsWorld.LostDays, calls.Single(k => k[0].GetString() == "days")[1].GetInt32());
        // With encounter_q full, AllocEncounter fails and the head is reused, removed first (the port drops the
        // first group nobody is meeting: MeetTheUrquanHypnotised, tested in the game below).
        int insert = calls.FindIndex(k => k[0].GetString() == "insert");
        Assert.Equal(state.GetProperty("full").GetInt32() == 1, insert > 0 && calls[insert - 1][0].GetString() == "remove");
        Assert.Equal(state.GetProperty("full").GetInt32() == 1, calls.Any(k => k[0].GetString() == "remove"));
        var e = c.GetProperty("encounter");
        Assert.Equal((u.GetProperty("x").GetInt32(), u.GetProperty("y").GetInt32()), (e.GetProperty("origin")[0].GetInt32(), e.GetProperty("origin")[1].GetInt32()));
        Assert.Equal(u.GetProperty("strength").GetInt32(), e.GetProperty("radius").GetInt32());
        Assert.Equal((u.GetProperty("race").GetInt32(), 1, (int)HyperEncounter.OneShot, 0),
            (e.GetProperty("race").GetInt32(), e.GetProperty("num_ships").GetInt32(), e.GetProperty("flags").GetInt32(),
                e.GetProperty("transition_state").GetInt32()));
        Assert.Equal(new[] { u.GetProperty("race").GetInt32(), u.GetProperty("crew").GetInt32(), u.GetProperty("max_crew").GetInt32(),
            u.GetProperty("max_energy").GetInt32() }, e.GetProperty("ship").EnumerateArray().Select(x => x.GetInt32()));
        Assert.Equal(((int)PetsWorld.UrquanX, (int)PetsWorld.UrquanY), (e.GetProperty("loc")[0].GetInt32(), e.GetProperty("loc")[1].GetInt32()));
        int logX = Units.UniverseToLogX(PetsWorld.UrquanX), logY = Units.UniverseToLogY(PetsWorld.UrquanY);
        Assert.Equal((logX, logY), (e.GetProperty("log")[0].GetInt32(), e.GetProperty("log")[1].GetInt32()));
        Assert.Equal((logX, logY), (c.GetProperty("log_x").GetInt32(), c.GetProperty("log_y").GetInt32()));
        // The fuel: the way charged, then, under 5 units, topped up by TFB_Random's.
        uint randomAsked = 0;
        bool drew = false;
        var (fuel, topUp, r) = PetsWorld.Fuel(starX, starY, state.GetProperty("fuel").GetUInt32(), state.GetProperty("capacity").GetUInt32(),
            () =>
            {
                drew = true;
                return randomAsked = state.GetProperty("random").GetUInt32();
            });
        var deltas = calls.Where(k => k[0].GetString() == "fuel").Select(k => k[1].GetInt32()).ToList();
        Assert.Equal(-PetsWorld.Charged(starX, starY), deltas[0]);
        Assert.Equal(topUp is { } t ? new[] { deltas[0], t } : new[] { deltas[0] }, deltas);
        Assert.True(drew == calls.Any(k => k[0].GetString() == "random"), name);
        Assert.Equal(drew ? randomAsked : null, r);
        Assert.Equal(c.GetProperty("fuel").GetUInt32(), fuel);
    }

    [Fact]
    public void TheWayToTheUrquanFromTheUmgahsStarCostsThirtyFiveUnits()
    {
        // From (1978, 5968) to (5288, 4892): square_root (3310² + 1076²) = 3480, and half a unit.
        Assert.Equal(3530, PetsWorld.Charged(1978, 5968));
        Assert.Equal((4470u, (int?)null, (uint?)null), PetsWorld.Fuel(1978, 5968, 8000, 10000, () => throw new InvalidOperationException()));
        Assert.Equal((700u, (int?)230, (uint?)12), PetsWorld.Fuel(1978, 5968, 4000, 10000, () => 12));   // 5 + 12 % 5 = 7 units
    }

    // ------------------------------------------------------------ in the game

    private const int Sol = 82;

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
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Story.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;   // no day's roll meanwhile
        return world;
    }

    private static int Star(GameWorld world, string special) =>
        world.Systems!.Map.Stars.Single(s => s.Special == special).Number;

    private static int PetStar(GameWorld world) => Star(world, "TALKING_PET_DEFINED");

    private static void Frames(GameWorld world, int frames)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, ShipInput.None);
            world.Step();
        }
    }

    // The player's ship orbits the Umgah's world: the meeting that starts (its last escape counter run out).
    private static Meeting Orbit(GameWorld world, string id)
    {
        Leave(world, id);
        world.PutInOrbit(id, PetStar(world), 0);
        return Assert.IsType<Meeting>(world.MeetingOf(id));
    }

    private static void Leave(GameWorld world, string id)
    {
        if (world.Find(id)!.Ship.Ip is { } ip)
        {
            if (ip.Orbit is not null)
                ip.ReturnFromOrbit();
            ip.EscapeCounter = 0;
        }
    }

    private static void Extinct(GameWorld world, string race)
    {
        world.Story!.Set("KOHR_AH_FRENZY", 1);   // the genocide's event sets it first (gameev.c)
        world.Story.SetAlliance(race, Allied.Dead);
        world.Story.SetFleet(race, world.Story.Fleet(race) with { ActualStrength = 0 });
    }

    private static int Reply(Talk talk, string phrase)
    {
        int n = Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase);
        int i = talk.Replies.ToList().FindIndex(r => r.Phrase == n);
        return i >= 0 ? i : throw new Xunit.Sdk.XunitException($"{phrase} isn't offered");
    }

    private static string[] Offers(Talk talk)
    {
        var names = Scripts[talk.Script.Phrases.Name];
        return talk.Replies.Select(r => names.Phrases[r.Phrase - 1]).ToArray();
    }

    private static void Choose(GameWorld world, string id, params string[] phrases)
    {
        foreach (var phrase in phrases)
            Assert.True(world.ChooseReply(id, Reply(world.MeetingOf(id)!.Talk!, phrase)));
    }

    private static string[] Lines(Talk talk)
    {
        var names = Scripts[talk.Script.Phrases.Name];
        return talk.Events.OfType<LineQueued>().Select(l => names.Phrases[l.Phrase - 1]).ToArray();
    }

    private static string[] Told(GameWorld world, string id) =>
        world.TakeNotices().Where(n => n.PlayerId == id).Select(n => n.Text).ToArray();

    // Frames until the story pause going on is over.
    private static void ThroughThePause(GameWorld world)
    {
        for (int i = 0; i < 400 && world.StoryPaused; ++i)
            Frames(world, 1);
        Assert.False(world.StoryPaused);
    }

    // The zombies' talk at their world, first visit, the captain hypnotised by its goodbye: its closing lines
    // heard, the jump made (the 15 days' pause taken).
    private static Meeting Hypnotised(GameWorld world, string id)
    {
        var m = Orbit(world, id);
        Assert.IsType<TalkingPetScript>(m.Talk!.Script);
        Choose(world, id, "bye_at_umgah");
        Assert.True(world.Find(id)!.Ship.Hypnotized);
        MeetingTests.HearClosing(world, id);
        return m;
    }

    [ContentFact]
    public void TheZombiesPetHypnotisesItsAnswererAndOnlyThatShipIsTakenToTheUrquanAfterEveryonesFifteenDays()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var guest = world.Find("g")!.Ship;
        var host = world.Host.Ship;
        guest.Flight.Fuel = guest.Flight.FuelCapacity;
        uint fuel = guest.Flight.Fuel;
        world.PutInSystem("h", Sol);
        var hostPlace = (host.SystemStar, host.Ip!.Location);
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);

        // genpet.c:104-112: the zombies' 10 ships (crew_level 0: their own), the Pet's talk at bit 7, under the
        // Umgah's lock, their groups standing down; the first visit's questions, the goodbye its compulsion.
        var m = Orbit(world, "g");
        Assert.Equal((MeetingStep.Talk, 10, false, 1 << 7), (m.Step, m.Ships.Count, m.Infinite, m.Talk!.Get("GLOBAL_FLAGS_AND_DATA")));
        Assert.All(m.Ships, s => Assert.Equal("umgah", s.Ship));
        Assert.Equal(new[] { "HELLO_AT_UMGAH" }, Lines(m.Talk));
        Assert.Equal("g", world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        Assert.Equal(0, m.Talk.OwnFields["PLAYER_HYPNOTIZED"]);
        Choose(world, "g", "bye_at_umgah");
        // The answerer's own (question 10): set on the guest's ship, not shared and not the host's.
        Assert.Equal((1, true, false), (m.Talk.OwnFields["PLAYER_HYPNOTIZED"], guest.Hypnotized, host.Hypnotized));
        Assert.Throws<InvalidOperationException>(() => story.Get("PLAYER_HYPNOTIZED"));
        Assert.False(world.StoryPaused);   // the jump comes after the closing lines
        MeetingTests.HearClosing(world, "g");
        Assert.Null(m.Battle);

        // ZapToUrquanEncounter: the guest's ship alone in hyperspace at (5288, 4892), stopped, the way charged
        // (35.3 units from the Umgah's star), the days everyone's story pause (item 2's), the host's ship untouched.
        Assert.Equal((Activity.Hyperspace, (int?)null), (guest.Activity, guest.SystemStar));
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (guest.Flight.UniverseX, guest.Flight.UniverseY));
        Assert.Equal(fuel - 3530, guest.Flight.Fuel);
        Assert.Equal(hostPlace, (host.SystemStar, host.Ip!.Location));
        Assert.True(world.StoryPaused);
        Assert.Equal((PetsWorld.LostDays, "g"), (world.Pause!.Skip!.Days, world.Pause.Starter.Id));
        Assert.Null(world.MeetingOf("g"));
        ThroughThePause(world);
        var after = new DateTime(date.Item1, date.Item2, date.Item3).AddDays(15);
        Assert.Equal((after.Year, after.Month, after.Day), (world.Clock.Year, world.Clock.Month, world.Clock.Day));

        // As the pause ends, the Ur-Quan's group, the guest's alone, meets it: one ship, one-shot, at its place,
        // their sphere's as rolled; the hypnosis branch (the five seconds' fade in), at peace, under their lock.
        Frames(world, 1);
        var u = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.True(u.Hypnosis);
        Assert.IsType<UrquanScript>(u.Talk!.Script);
        var e = u.Encounter!;
        Assert.Equal((true, HyperEncounter.OneShot, 1, PetsWorld.UrquanX, PetsWorld.UrquanY), (e.Hypnosis, e.Flags, e.Ships.Count, e.LocX, e.LocY));
        Assert.Equal(((short)story.Fleet("URQUAN_SHIP").LocX, (ushort)story.Fleet("URQUAN_SHIP").ActualStrength), (e.OriginX, e.Radius));
        Assert.Same(e, world.Encounters!.List[0]);
        Assert.Equal((MeetingStep.Talk, "g"), (u.Step, world.DialogueLocks.Holder("URQUAN_CONVERSATION")));
        Assert.Equal(new[] { "INIT_URQUAN_WAKE_UP" }, Lines(u.Talk));
        Assert.Equal(new IntroModeSet(CommIntroMode.FadeInScreen, 5 * Talk.OneSecond), u.Talk.Events.OfType<IntroModeSet>().Single());
        // Not saved: a save during it has the guest hypnotised still and no such group.
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.True(saved.Find("g")!.Ship.Hypnotized);
        Assert.DoesNotContain(saved.Encounters!.List, x => x.Race == e.Race && x.LocX == e.LocX && x.LocY == e.LocY);
        // Their talk's end clears it (post_urquan_enc); every way out a fight with their one ship.
        Choose(world, "g", "bye_init_hypno");
        Assert.False(guest.Hypnotized);
        Assert.Equal(Segue.Hostile, u.Talk.Segue);
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(MeetingStep.Battle, u.Step);
        Assert.Equal(("urquan", 1), (u.Battle!.EnemyFleet.Ships[0].Ship, u.Battle.EnemyFleet.Ships.Count));
    }

    [ContentFact]
    public void AnotherPlayersUrquanTalkNeitherHypnotisesNorClearsAndTheHypnotisedWaitForTheirLock()
    {
        var world = NewGame("g");
        var host = world.Host.Ship;
        host.Hypnotized = true;   // as the Pet's talk leaves it, the host in a system meanwhile
        world.PutInSystem("h", Sol);
        // The guest meets the Ur-Quan: their ordinary talk (its own field 0), the host's kept.
        world.PutInSystem("g", 311);
        Frames(world, 1);
        world.SystemGroups!.Systems[311].Groups.Clear();
        world.AddEncounterNear("g", Rules.RaceIndex("URQUAN_SHIP"), 1);
        Meeting? m = null;
        for (int i = 0; i < 600 && (m = world.MeetingOf("g")) is null; ++i)
            Frames(world, 1);
        Assert.NotNull(m);
        Assert.False(m!.Hypnosis);
        Assert.Equal(0, m.Talk!.OwnFields["PLAYER_HYPNOTIZED"]);
        Assert.Equal(MeetingStep.Encounter, m.Step);   // hostile from init: not the hypnosis's peace
        // The host back in hyperspace while the guest holds the Ur-Quan's lock: no group yet, told who's talking.
        world.TakeNotices();
        world.PutInHyperspace("h");
        Frames(world, 2);
        Assert.Null(world.MeetingOf("h"));
        Assert.Contains("g is talking to the Ur-Quan.", Told(world, "h"));
        Assert.DoesNotContain(world.Encounters!.List, e => e.Hypnosis);
        // The guest's talk over (attacked: post_urquan_enc clears only the guest's own), the host's kept.
        Assert.True(world.EncounterChoice("g", EncounterAction.Attack));
        Assert.True(host.Hypnotized);
        Frames(world, 1);
        var hm = Assert.IsType<Meeting>(world.MeetingOf("h"));
        Assert.True(hm.Hypnosis);
        Assert.Equal((host.Flight.UniverseX, host.Flight.UniverseY), (hm.Encounter!.LocX, hm.Encounter.LocY));
        Assert.Equal(new[] { "INIT_URQUAN_WAKE_UP" }, Lines(hm.Talk!));
        // Left before its end: the field stays, the group goes, and comes back beside the ship as it rejoins.
        world.Leave("h");
        Assert.True(host.Hypnotized);
        Assert.DoesNotContain(world.Encounters.List, e => e.Hypnosis);
        Assert.Null(world.DialogueLocks!.Holder("URQUAN_CONVERSATION"));
    }

    [ContentFact]
    public void AHypnotisedGuestComingBackOrLoadedMeetsTheUrquanMadeBesideTheirShip()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        Hypnotised(world, "g");
        Assert.True(world.StoryPaused);
        // Leaving during the 15 days: the ship waits where the jump put it, hypnotised; the days go on.
        world.Leave("g");
        ThroughThePause(world);
        Frames(world, 2);
        Assert.Null(world.MeetingOf("g"));
        Assert.DoesNotContain(world.Encounters!.List, e => e.Hypnosis);
        // Saved and loaded: the field with the ship (version 17).
        var json = HostSave.ToJson(world);
        Assert.Contains("\"hypnotized\": true", json);
        var loaded = HostSave.FromJson(json, world.Systems!, TestContent.Shapes);
        loaded.TalkLibrary = world.TalkLibrary;
        loaded.DialogueLocks = DialogueLocks.Load(DataDir);
        Assert.True(loaded.Find("g")!.Ship.Hypnotized);
        Assert.False(loaded.Host.Ship.Hypnotized);
        // Coming back: the group made afresh beside the ship.
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        Frames(world, 1);
        var m = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.True(m.Hypnosis);
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (m.Encounter!.LocX, m.Encounter.LocY));
        Assert.Equal(JoinResult.Rejoined, loaded.Join("h", "Host"));
        Assert.Equal(JoinResult.Rejoined, loaded.Join("g", "g"));
        Frames(loaded, 1);
        Assert.True(loaded.MeetingOf("g") is { Hypnosis: true });
        Assert.Null(loaded.MeetingOf("h"));
    }

    [ContentFact]
    public void ThePetsTalkLeftBeforeItsEndHypnotisesNobody()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var m = Orbit(world, "g");
        Choose(world, "g", "what_are_you");
        // A save meanwhile has nobody hypnotised; leaving drops the talk and its field with it.
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.False(saved.Find("g")!.Ship.Hypnotized);
        world.Leave("g");
        Assert.False(world.Find("g")!.Ship.Hypnotized);
        Assert.False(world.StoryPaused);
        Assert.Null(world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        Assert.Equal(MeetingStep.Done, m.Step);
    }

    [ContentFact]
    public void ASaveAtThePetsClosingLinesHasTheShipTakenToTheUrquanButNotTheDays()
    {
        // The talk's end made in the saved copy as leaving then would make it (question 13): the jump, the ship
        // moved and charged, hypnotised; no days (the copy's player is away: no pause). The live game waits on.
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var m = Orbit(world, "g");
        Choose(world, "g", "bye_at_umgah");
        Assert.Equal(MeetingStep.Closing, m.Step);
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        var ship = saved.Find("g")!.Ship;
        Assert.Equal((true, (int?)null, PetsWorld.UrquanX, PetsWorld.UrquanY),
            (ship.Hypnotized, ship.SystemStar, ship.Flight.UniverseX, ship.Flight.UniverseY));
        Assert.Equal(date, (saved.Clock.Year, saved.Clock.Month, saved.Clock.Day));
        Assert.False(saved.StoryPaused);
        Assert.Equal((MeetingStep.Closing, (int?)PetStar(world)), (m.Step, world.Find("g")!.Ship.SystemStar));
    }

    [ContentFact]
    public void AJumpWhileAnotherStoryPauseGoesOnTakesItsDaysOnceThatOneEnds()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var m = Orbit(world, "g");
        Choose(world, "g", "bye_at_umgah");
        Assert.Equal(MeetingStep.Closing, m.Step);
        // Another story pause meanwhile; the guest leaves at the closing lines: the talk's end made (the jump,
        // the ship moved), its days due until that pause ends, then taken (the host its starter, the guest away).
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's", 1));
        var date = new DateTime(world.Clock.Year, world.Clock.Month, world.Clock.Day);
        world.Leave("g");
        var guest = world.Find("g")!.Ship;
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY, (int?)null), (guest.Flight.UniverseX, guest.Flight.UniverseY, guest.SystemStar));
        Assert.Equal(new[] { "g" }, world.HypnosisDaysDue);
        ThroughThePause(world);
        Frames(world, 1);
        Assert.Empty(world.HypnosisDaysDue);
        Assert.True(world.StoryPaused);
        Assert.Equal((15, "h"), (world.Pause!.Skip!.Days, world.Pause.Starter.Id));
        ThroughThePause(world);
        var after = date.AddDays(16);
        Assert.Equal((after.Year, after.Month, after.Day), (world.Clock.Year, world.Clock.Month, world.Clock.Day));
    }

    [ContentFact]
    public void TheZombiesBeatenThePetsDealBringsItAboardTheAnswerersShipAndTheUmgahRewardThem()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.SetDevice("g", "TAALO_PROTECTOR_ON_SHIP");
        world.PutInSystem("h", Sol);
        var m = Orbit(world, "g");
        Choose(world, "g", "bye_at_umgah");
        Assert.Equal(Segue.Hostile, m.Talk!.Segue);   // CANT_COMPEL: a fight with its 10 zombies
        Assert.False(world.Find("g")!.Ship.Hypnotized);
        MeetingTests.HearClosing(world, "g");
        Assert.Equal((MeetingStep.Battle, 10), (m.Step, m.Battle!.EnemyFleet.Ships.Count));
        WorldTalkTests.WinTheBattle(world, m);
        Frames(world, 1);
        // genpet.c:126-131: no ship of theirs left, the Pet's talk with none there, its deal; the ship by the world.
        var deal = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.NotSame(m, deal);
        Assert.IsType<TalkingPetScript>(deal.Talk!.Script);
        Assert.Equal((0, false, 0), (deal.Ships.Count, deal.Talk.EnemyShips, deal.Talk.Get("GLOBAL_FLAGS_AND_DATA")));
        Assert.Equal(new[] { "LETS_MAKE_A_DEAL" }, Lines(deal.Talk));
        Choose(world, "g", "what_kind_of_deal", "ok_lets_do_it");
        Assert.Equal((1, 0, 1, 0), (story.Get("TALKING_PET"), story.Get("UMGAH_ZOMBIE_BLOBBIES"), world.Device("g", "TALKING_PET_ON_SHIP"),
            world.Device("h", "TALKING_PET_ON_SHIP")));
        MeetingTests.HearClosing(world, "g");
        var ship = world.Find("g")!.Ship;
        Assert.Null(world.MeetingOf("g"));
        Assert.Null(ship.Ip!.Orbit);   // genpet.c returns: no orbit
        Assert.False(world.StoryPaused);
        // The Umgah, themselves again and alive: their reward's talk at the world.
        var reward = Orbit(world, "g");
        Assert.IsType<UmgahScript>(reward.Talk!.Script);
        Assert.Equal(new[] { "POST_ZOMBIE_HWLD_HELLO" }, Lines(reward.Talk));
    }

    [ContentFact]
    public void WithTheUmgahGoneThePetIsAloneThenTheirWorldIsOrbitedForItsRuins()
    {
        var world = NewGame("g");
        var story = world.Story!;
        Extinct(world, "UMGAH_SHIP");
        int star = PetStar(world);
        // genpet.c:117-137 with no first talk: the Pet's own, no ships, no bit set; its deal "the Umgah are gone".
        Assert.False(world.PetsWorldOpenNow());
        var m = Orbit(world, "h");
        Assert.IsType<TalkingPetScript>(m.Talk!.Script);
        Assert.Equal((0, 0), (m.Ships.Count, m.Talk.Get("GLOBAL_FLAGS_AND_DATA")));
        Assert.Equal(new[] { "UMGAH_ALL_GONE" }, Lines(m.Talk));
        Choose(world, "h", "what_kind_of_deal", "ok_lets_do_it");
        MeetingTests.HearClosing(world, "h");
        Assert.Equal(1, world.Device("h", "TALKING_PET_ON_SHIP"));
        Assert.Null(world.Host.Ship.Ip!.Orbit);
        // The Pet taken, the Umgah gone and not its zombies: genpet.c's test fails and the world is orbited, its
        // weather 0 (GenerateTalkingPet_generateOrbital), its ruins a site (stage 3c item 6).
        Assert.True(world.PetsWorldOpenNow());
        Leave(world, "g");
        world.PutInOrbit("g", star, 0);
        var guest = world.Find("g")!.Ship;
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal(Activity.Orbit, guest.Activity);
        Assert.True(guest.Orbit!.Entered);
        Assert.Equal(0, guest.Orbit.Report!.Weather);
        Assert.Equal(16, guest.Orbit.Nodes!.Energy.Count);
        Assert.NotNull(guest.Discovery);
        Assert.NotNull(StoryWorlds.SiteOf("TALKING_PET_DEFINED", new WorldId(star, 0, null)));
        // A save with the ship in orbit there loads (the orbit asked once the story is loaded).
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.True(loaded.Find("g")!.Ship.Orbit!.Entered);
        // The client's orbit menu has the world (in orbit as the host has it).
        Assert.True(world.Systems![star].EnterOrbit(0, null, petsWorldOpen: true).Entered);
        Assert.False(world.Systems[star].EnterOrbit(0).Entered);   // a new game's: never
    }

    [ContentFact]
    public void AHypnotisedCaptainAtTheWorldWithTheUmgahGoneIsTakenStraightToTheUrquan()
    {
        // genpet.c with no first talk: its code after it takes the hypnotised to the Ur-Quan before any Pet's talk.
        var world = NewGame("g");
        Extinct(world, "UMGAH_SHIP");
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        guest.Hypnotized = true;
        Leave(world, "g");
        world.PutInSystem("g", PetStar(world));
        world.PutInOrbit("g", PetStar(world), 0);
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY, (int?)null), (guest.Flight.UniverseX, guest.Flight.UniverseY, guest.SystemStar));
        Assert.True(world.StoryPaused);
        ThroughThePause(world);
        Frames(world, 1);
        Assert.True(world.MeetingOf("g") is { Hypnosis: true });
    }

    [ContentFact]
    public void TheZombiesBackWithThePetTakenGreetItsHolderAsADeviceAndCompelAnotherCaptain()
    {
        // post_arilou_enc makes the Umgah zombies again with the Pet taken (TALKING_PET): genpet.c's zombies and
        // the Pet's talk, which reads the answerer's ship: its holder hears it as a device, at peace, the zombies
        // still there after; a player without it is compelled as UQM's player who hadn't taken it.
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("TALKING_PET", 1);
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        story.Set("TALKING_PET_HOME_VISITS", 1);
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        world.PutInSystem("g", Sol);
        var m = Orbit(world, "h");
        Assert.Equal((10, true), (m.Ships.Count, m.Talk!.EnemyShips));
        Assert.StartsWith("HELLO_AS_DEVICE_", Lines(m.Talk).Single());
        Choose(world, "h", "bye_onboard");
        MeetingTests.HearClosing(world, "h");
        Assert.Null(m.Battle);
        Assert.Null(world.MeetingOf("h"));   // the zombies left with their ships: nothing after (genpet.c:137)
        Assert.False(world.StoryPaused);
        Assert.Equal(1, story.Get("UMGAH_ZOMBIE_BLOBBIES"));
        // The guest, without it: HYPNOTIZE_AGAIN at once, hypnotised, the jump.
        Leave(world, "h");
        world.PutInSystem("h", Sol);
        var g = Orbit(world, "g");
        Assert.Equal(new[] { "HYPNOTIZE_AGAIN_1" }, Lines(g.Talk!));
        Assert.True(world.Find("g")!.Ship.Hypnotized);
        MeetingTests.HearClosing(world, "g");
        Assert.True(world.StoryPaused);
    }

    // ------------------------------------------------------------ the Pet as a device

    private static int PetDevice => Rules.Devices.All.Single(d => d.Name == "TALKING_PET_DEVICE").Id;

    [ContentFact]
    public void ThePetUsedIsItsTalkUnderTheUmgahsLockAndCompelsOnlyWithAGroupNear()
    {
        var world = NewGame("g");
        var story = world.Story!;
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        Assert.Equal(DeviceOutcome.NotHeld, world.UseDevice("h", PetDevice));
        // In hyperspace, no group near: its talk, a meeting with no group and no ships; no ship to compel.
        var guest = world.Find("g")!.Ship;
        world.Encounters!.List.Clear();
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        var m = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.True(m.PetDevice);
        Assert.Equal((0, (int?)null, MeetingStep.Talk), (m.Ships.Count, m.Star, m.Step));
        Assert.IsType<TalkingPetScript>(m.Talk!.Script);
        Assert.Equal("g", world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        Assert.Equal(0, story.Get("SHIP_TO_COMPEL"));
        Assert.DoesNotContain("compel_that_ship", Offers(m.Talk));
        // While it talks, another can't talk to the Umgah (the Pet's lock): the host with a Pet too is told.
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        world.TakeNotices();
        Assert.Equal(DeviceOutcome.Talking, world.UseDevice("h", PetDevice));
        Assert.Contains("g is talking to the Umgah.", Told(world, "h"));
        Choose(world, "g", "bye_onboard");
        MeetingTests.HearClosing(world, "g");
        Assert.Null(world.MeetingOf("g"));
        Assert.Null(world.DialogueLocks.Holder("UMGAH_CONVERSATION"));
        Frames(world, 60);
        // A group near in hyperspace: SHIP_TO_COMPEL, "compel that ship", which saves its power (and clears it).
        world.SetDevice("h", "TALKING_PET_ON_SHIP", 0);
        world.AddEncounterNear("g", Rules.RaceIndex("SPATHI_SHIP"), 1);
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        m = world.MeetingOf("g")!;
        Assert.Equal(1, story.Get("SHIP_TO_COMPEL"));
        Choose(world, "g", "compel_that_ship");
        Assert.Equal(0, story.Get("SHIP_TO_COMPEL"));
        MeetingTests.HearClosing(world, "g");
        Frames(world, 60);   // spun back in
        // In a system with a group: the same, the groups put aside for it and back after, the ship kept in orbit
        // through it.
        int urquanStar = 311;
        world.PutInSystem("g", urquanStar);
        Frames(world, 1);
        var d = world.SystemGroups!.Systems[urquanStar];
        Assert.NotEmpty(d.Groups);
        world.PutInOrbit("g", urquanStar, 0);
        Assert.Equal(Activity.Orbit, guest.Activity);
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        m = world.MeetingOf("g")!;
        Assert.Equal((urquanStar, ((int, int?)?)(0, null), 1), (m.Star!.Value, m.World, story.Get("SHIP_TO_COMPEL")));
        Choose(world, "g", "bye_onboard");
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(Activity.Orbit, guest.Activity);
        Assert.NotEmpty(d.Groups);
    }

    [ContentFact]
    public void AtTheSaMatraThePetIsReadyToConfuseTheUrquanAndSaysWhatsMissing()
    {
        var world = NewGame();
        var story = world.Story!;
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        world.PutInSystem("h", Star(world, "SAMATRA_DEFINED"));
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("h", PetDevice));
        var m = world.MeetingOf("h")!;
        // READY_TO_CONFUSE_URQUAN set by the use and cleared by the talk; without the bomb ship, what's missing.
        Assert.Equal(new[] { "HAVENT_GOT_EVERYTHING", "NEED_BOMB" }, Lines(m.Talk!));
        Assert.Equal((0, 1), (story.Get("READY_TO_CONFUSE_URQUAN"), story.Get("AWARE_OF_SAMATRA")));
    }

    [ContentFact]
    public void StartStateHypnotisesTheHostsShipAndAnOlderSavesSharedFieldIsTheHosts()
    {
        var systems = SystemCatalog.Load(DataDir);
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "host", "Host", systems, TestContent.Shapes);
        Assert.Contains("PLAYER_HYPNOTIZED=1", host.StartWithState(new[] { "PLAYER_HYPNOTIZED=1" }));
        Assert.True(host.World.Host.Ship.Hypnotized);
        Assert.Throws<InvalidOperationException>(() => host.World.Story!.Get("PLAYER_HYPNOTIZED"));
        // A version 16 save: its shared field the host's ship's; a hypnotised ship in it refused.
        string json = HostSave.ToJson(host.World);
        var doc = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        doc["version"] = 16;
        var players = doc["players"]!.AsArray();
        players[0]!["hypnotized"] = false;
        doc["story"]!["fields"]!["PLAYER_HYPNOTIZED"] = 1;
        var older = HostSave.FromJson(doc.ToJsonString(), systems, TestContent.Shapes);
        Assert.True(older.Host.Ship.Hypnotized);
        doc["version"] = 17;
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(doc.ToJsonString(), systems, TestContent.Shapes));
        doc["story"]!["fields"]!.AsObject().Remove("PLAYER_HYPNOTIZED");
        doc["version"] = 16;
        players[0]!["hypnotized"] = true;
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(doc.ToJsonString(), systems, TestContent.Shapes));
    }

    // ------------------------------------------------------------ review round 1

    [ContentFact]
    public void AShipKeptInOrbitAtTheUmgahsWorldAsTheStoryClosesItLoadsOutOfOrbitByIt()
    {
        // The Pet taken, the Umgah gone: the host orbits for the ruins, its lander down. Then the zombies come back
        // (post_arilou_enc sets UMGAH_ZOMBIE_BLOBBIES whether or not the Umgah live): the live ship stays in orbit
        // (its orbit made as it began), but a save loads it out of orbit by the world, as its flight asks afresh.
        var world = NewGame("g");
        var story = world.Story!;
        Extinct(world, "UMGAH_SHIP");
        story.Set("TALKING_PET", 1);
        int star = PetStar(world);
        Leave(world, "h");
        world.PutInOrbit("h", star, 0);
        var host = world.Host.Ship;
        Assert.Equal(Activity.Orbit, host.Activity);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("h", 100, 100));
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        Assert.False(world.PetsWorldOpenNow());
        Assert.NotNull(host.Ip!.Orbit);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        var ship = loaded.Host.Ship;
        Assert.Equal((star, (ValueTuple<int, int?>?)null, Activity.InnerSystem), (ship.SystemStar!.Value, ship.Ip!.Orbit, ship.Activity));
        Assert.Null(ship.Discovery);
        Assert.Equal(1, ship.Hold.Landers);   // the lander saved aboard
    }

    [Fact]
    public void WithoutTheTalksTheOpenUmgahsWorldIsOrbitedByPutInOrbit()
    {
        // Without the content's talks (no world's talk starts), --start-orbit at the open world orbits it.
        var world = SystemGroupTests.NewWorld();
        Extinct(world, "UMGAH_SHIP");
        world.Story!.Set("TALKING_PET", 1);
        world.PutInOrbit("h", PetStar(world), 0);
        Assert.Equal(Activity.Orbit, world.Host.Ship.Activity);
    }

    // The guest, with the Taalo protector, at the zombies' world: CANT_COMPEL and the fight with their 10 ships,
    // its closing lines heard; then the host meets the zombies too (compelled at once, at its closing lines,
    // holding the Umgah's lock); then the guest's fight won.
    private static GameWorld ZombiesBeatenWhileTheHostTalks()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.SetDevice("g", "TAALO_PROTECTOR_ON_SHIP");
        var m = Orbit(world, "g");
        Choose(world, "g", "bye_at_umgah");
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(MeetingStep.Battle, m.Step);
        var h = Orbit(world, "h");
        Assert.Equal(new[] { "HYPNOTIZE_AGAIN_1" }, Lines(h.Talk!));
        Assert.Equal((MeetingStep.Closing, "h"), (h.Step, world.DialogueLocks!.Holder("UMGAH_CONVERSATION")));
        world.TakeNotices();
        WorldTalkTests.WinTheBattle(world, m);
        Frames(world, 1);
        return world;
    }

    [ContentFact]
    public void ThePetsDealWaitsForTheUmgahsLockOnceTheZombiesAreBeaten()
    {
        var world = ZombiesBeatenWhileTheHostTalks();
        // The deal owed to the guest waits, told who's talking; the zombies still the Pet's.
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal(new[] { "g" }, world.PetDealsFor);
        Assert.Contains("Host is talking to the Umgah.", Told(world, "g"));
        Assert.Equal(1, world.Story!.Get("UMGAH_ZOMBIE_BLOBBIES"));
        // The host's closing lines heard: its jump and the 15 days; then the lock is free and the deal begins.
        MeetingTests.HearClosing(world, "h");
        ThroughThePause(world);
        Frames(world, 1);
        var deal = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.IsType<TalkingPetScript>(deal.Talk!.Script);
        Assert.Equal(new[] { "LETS_MAKE_A_DEAL" }, Lines(deal.Talk));
        Assert.Empty(world.PetDealsFor);
        Choose(world, "g", "what_kind_of_deal", "ok_lets_do_it");
        Assert.Equal((1, 0, 1), (world.Story.Get("TALKING_PET"), world.Story.Get("UMGAH_ZOMBIE_BLOBBIES"), world.Device("g", "TALKING_PET_ON_SHIP")));
    }

    [ContentFact]
    public void AWaitingDealIsDroppedAsTheStoryMovesOnOrItsShipLeaves()
    {
        var world = ZombiesBeatenWhileTheHostTalks();
        Assert.Equal(new[] { "g" }, world.PetDealsFor);
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 0);   // freed meanwhile (another's deal)
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
        world = ZombiesBeatenWhileTheHostTalks();
        world.PutInHyperspace("g");
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
    }

    [ContentFact]
    public void AShipToCompelLastsOnlyAsLongAsThePetsTalk()
    {
        var world = NewGame("g");
        var story = world.Story!;
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        Frames(world, 30);
        world.AddEncounterNear("g", Rules.RaceIndex("SPATHI_SHIP"), 1);
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        Assert.Equal(1, story.Get("SHIP_TO_COMPEL"));
        // A save mid-talk has it as every way out of the talk leaves it: 0; the live talk keeps it.
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal((0, 1), (saved.Story!.Get("SHIP_TO_COMPEL"), story.Get("SHIP_TO_COMPEL")));
        // Dropped (its player leaving): 0, the lock let go.
        world.Leave("g");
        Assert.Equal(0, story.Get("SHIP_TO_COMPEL"));
        Assert.Null(world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        // The next use with nothing near offers none.
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        world.Encounters!.List.Clear();
        Frames(world, 30);
        story.Set("SHIP_TO_COMPEL", 1);   // left set however: the use writes it afresh
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        Assert.Equal(0, story.Get("SHIP_TO_COMPEL"));
        Assert.DoesNotContain("compel_that_ship", Offers(world.MeetingOf("g")!.Talk!));
    }

    [ContentFact]
    public void ThePetUsedInASystemsFlightLeavesTheShipFlyingAndDroppedPutsTheGroupsBack()
    {
        var world = NewGame("g");
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        const int urquanStar = 311;
        world.PutInSystem("g", urquanStar);
        Frames(world, 1);
        var d = world.SystemGroups!.Systems[urquanStar];
        int groups = d.Groups.Count;
        Assert.True(groups > 0);
        var guest = world.Find("g")!.Ship;
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        var m = world.MeetingOf("g")!;
        Assert.Equal((urquanStar, (ValueTuple<int, int?>?)null), (m.Star!.Value, m.World));
        Choose(world, "g", "bye_onboard");
        MeetingTests.HearClosing(world, "g");
        Assert.Null(world.MeetingOf("g"));
        Assert.True(guest.Activity is Activity.InnerSystem or Activity.OuterSystem);
        Assert.Equal(groups, d.Groups.Count);
        // Dropped mid-talk (its player leaving): the lock let go and the groups back.
        Leave(world, "g");
        Frames(world, 30);
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", PetDevice));
        world.Leave("g");
        Assert.Null(world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        Assert.Equal(groups, d.Groups.Count);
    }

    [ContentFact]
    public void AHypnosisTalksPeacefulClosingLinesSaveWithNothingToLog()
    {
        var world = NewGame();
        world.Host.Ship.Hypnotized = true;
        Frames(world, 1);
        Assert.True(world.MeetingOf("h") is { Hypnosis: true });
        Choose(world, "h", "compulsion", "alien_mind_control", "falling_asleep");
        Assert.Equal((MeetingStep.Closing, Segue.Peace), (world.MeetingOf("h")!.Step, world.MeetingOf("h")!.Talk!.Segue));
        var log = new List<string>();
        HostSave.ToJson(world, log.Add);
        Assert.Empty(log);
    }

    [ContentFact]
    public void AnEscortUndockingAndAWreckPutBackInTheUmgahsSystemAskTheStoryForItsWorld()
    {
        var world = NewGame();
        Extinct(world, "UMGAH_SHIP");
        world.Story!.Set("TALKING_PET", 1);
        int star = PetStar(world);
        Leave(world, "h");
        world.PutInOrbit("h", star, 0);
        // A guest joining undocks beside the host's world (IpFlight.JoinAt) and orbits it.
        Assert.Equal(JoinResult.Joined, world.Join("g", "g"));
        world.UndockShown("g");
        var guest = world.Find("g")!.Ship;
        Assert.Equal(star, guest.SystemStar);
        world.PutInOrbit("g", star, 0);
        Assert.Equal(Activity.Orbit, guest.Activity);
        Assert.True(guest.Orbit!.Entered);
        // Wrecked in a battle there: its flight put back at the battle's place, asking the story still.
        guest.Ip!.ReturnFromOrbit();
        world.Host.Ship.Ip!.ReturnFromOrbit();
        var wb = world.StartBattle("h", "umgah");
        Assert.True(world.LetIntoBattle("g"));
        for (int i = 0; i < 60 && (guest.Battle != wb || !WorldBattleTests.Warped(wb.Battle)); ++i)
            Frames(world, 1);
        WorldBattleTests.Kill(wb.Battle, wb.Fighters.Single(f => f.Player.Id == "g").Starship);
        Frames(world, 1);
        WorldBattleTests.Kill(wb.Battle, wb.Enemy);
        WorldBattleTests.RunOut(world, wb);
        Assert.True(guest.Wreck);
        Assert.True(guest.Ip!.PetsWorldOpen!());
    }

    [ContentFact]
    public void TheHypnotisedsGroupTakesTheFirstUnmetGroupsPlaceInAFullList()
    {
        var world = NewGame("g");
        var encounters = world.Encounters!;
        encounters.List.Clear();
        int spathi = Rules.RaceIndex("SPATHI_SHIP");
        for (int i = 0; i < encounters.Cap; ++i)
            world.AddEncounterNear("h", spathi, 1);   // a screen off, coming in
        var first = encounters.List[0];
        first.MeetingPlayer = "g";   // being met: kept
        var second = encounters.List[1];
        world.Host.Ship.Hypnotized = true;
        Frames(world, 1);
        Assert.True(world.MeetingOf("h") is { Hypnosis: true });
        Assert.True(encounters.Cap == encounters.List.Count, string.Join(",", encounters.List.Select(e => $"{e.Race}:{e.LocX}:{e.MeetingPlayer}:{e.Hypnosis}")));
        Assert.DoesNotContain(second, encounters.List);
        Assert.Contains(first, encounters.List);
        Assert.True(encounters.List[0].Hypnosis);
        // Every group met: none dropped, the list one past its cap while the meeting lasts (reading (bm)).
        world = NewGame("g");
        encounters = world.Encounters!;
        encounters.List.Clear();
        for (int i = 0; i < encounters.Cap; ++i)
            world.AddEncounterNear("h", spathi, 1);
        foreach (var e in encounters.List)
            e.MeetingPlayer = "g";
        world.Host.Ship.Hypnotized = true;
        Frames(world, 1);
        Assert.Equal(encounters.Cap + 1, encounters.List.Count);
    }

    [ContentFact]
    public void AfterABattleTheJumpTakesOnlyAShipStillInTheSystemAndFreeToLeave()
    {
        // The host hypnotised by set-up meets the Umgah at their world and fights; the guest joins the battle; the
        // host leaves it early. Still in the system and free as the guest's battle ends: the jump.
        foreach (string variant in new[] { "stays", "hyperspace", "lander" })
        {
            var world = NewGame("g");
            int star = PetStar(world);
            var host = world.Host.Ship;
            host.Hypnotized = true;
            var m = Orbit(world, "h");
            Assert.IsType<UmgahScript>(m.Talk!.Script);
            // The guest comes to the world while the host holds the Umgah's lock: by it, no talk.
            Leave(world, "g");
            world.PutInOrbit("g", star, 0);
            Assert.Null(world.MeetingOf("g"));
            Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
            Assert.Equal(MeetingStep.Battle, m.Step);
            var wb = m.Battle!;
            var guest = world.Find("g")!.Ship;
            for (int i = 0; i < 30 && guest.Battle != wb; ++i)
            {
                world.LetIntoBattle("g");
                Frames(world, 1);
            }
            Assert.Equal(wb, guest.Battle);
            for (int i = 0; i < 400 && host.Battle == wb; ++i)
            {
                foreach (var f in wb.Fighters)
                    if (f.Starship.RaceDesc is { } own)
                        own.CrewLevel = own.MaxCrew;
                foreach (var p in world.Players.Where(p => p.Present))
                    world.SubmitInput(p.Id, world.Frame + 1, p.Id == "h" ? ShipInput.TakeOff : ShipInput.None);
                world.Step();
            }
            Assert.Null(host.Battle);
            Assert.True(m.LeftBattleEarly);
            if (variant == "hyperspace")
                world.PutInHyperspace("h");
            else if (variant == "lander")
            {
                int landable = Enumerable.Range(1, world.Systems![star].Planets.Count - 1)
                    .First(p => Landing.World(world.Systems[star].EnterOrbit(p)) == DispatchRefusal.None);
                world.PutInOrbit("h", star, landable);
                var refusal = world.Dispatch("h", 100, 100);
                Assert.True(refusal == DispatchRefusal.None, $"{refusal} {host.Activity} {host.Flight.Fuel} {host.Hold.Crew}");
            }
            world.TakeJumps();
            // The guest retreats: the battle over, genpet.c's code after it.
            for (int i = 0; i < 400 && guest.Battle == wb; ++i)
            {
                foreach (var f in wb.Fighters)
                    if (f.Starship.RaceDesc is { } own)
                        own.CrewLevel = own.MaxCrew;
                foreach (var p in world.Players.Where(p => p.Present))
                    world.SubmitInput(p.Id, world.Frame + 1, p.Id == "g" ? ShipInput.TakeOff : ShipInput.None);
                world.Step();
            }
            Assert.NotNull(wb.Outcome);
            bool jumped = world.TakeJumps().Any(j => j.Player == "h");
            Assert.True(jumped == (variant == "stays"), variant);
            Assert.True(host.Hypnotized, variant);
        }
    }

    [ContentFact]
    public void TheUmgahsOtherWorldsAreOrbitedInEveryStateAndTheirSphereIsKnownOnlyOnceTheirWorldIsOrbited()
    {
        foreach (var (zombies, pet, gone) in new[] { (1, 0, false), (0, 0, true), (0, 1, true), (1, 1, true), (0, 1, false) })
        {
            var world = NewGame();
            var story = world.Story!;
            story.Set("UMGAH_ZOMBIE_BLOBBIES", zombies);
            story.Set("TALKING_PET", pet);
            if (gone)
                Extinct(world, "UMGAH_SHIP");
            int star = PetStar(world);
            Leave(world, "h");
            world.PutInOrbit("h", star, 1);
            Assert.Null(world.MeetingOf("h"));
            Assert.Equal(Activity.Orbit, world.Host.Ship.Activity);
            Assert.Equal(0, story.Fleet("UMGAH_SHIP").KnownStrength);   // their sphere not shown by the other worlds
        }
        // The zombies: genpet.c:93's StartSphereTracking makes the Umgah's sphere known as their world is orbited.
        var w = NewGame();
        w.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        Assert.Equal(0, w.Story.Fleet("UMGAH_SHIP").KnownStrength);
        Orbit(w, "h");
        Assert.NotEqual(0, w.Story.Fleet("UMGAH_SHIP").KnownStrength);
    }

    // ------------------------------------------------------------ review round 2

    // A player with the Taalo protector at the zombies' world: CANT_COMPEL, its closing lines heard, the fight.
    private static Meeting FightTheZombies(GameWorld world, string id)
    {
        world.SetDevice(id, "TAALO_PROTECTOR_ON_SHIP");
        var m = Orbit(world, id);
        Assert.Equal(Segue.Hostile, m.Talk!.Segue is Segue.Hostile ? Segue.Hostile : Pick(world, id, m));
        if (m.Step == MeetingStep.Closing)
            MeetingTests.HearClosing(world, id);
        Assert.Equal(MeetingStep.Battle, m.Step);
        return m;
    }

    // The first visit's goodbye (later visits compel at once).
    private static Segue Pick(GameWorld world, string id, Meeting m)
    {
        Choose(world, id, "bye_at_umgah");
        return m.Talk!.Segue;
    }

    [ContentFact]
    public void AWaitingDealIsDroppedOnceAnotherPlayerHasTakenThePet()
    {
        // The guest fights the zombies; the Umgah die meanwhile; the host gets the Pet alone, holding the lock; the
        // guest's fight won, its deal waits; the host takes the Pet: the guest's deal goes (no second Pet).
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var m = FightTheZombies(world, "g");
        Extinct(world, "UMGAH_SHIP");
        var h = Orbit(world, "h");
        Assert.Equal(new[] { "UMGAH_ALL_GONE" }, Lines(h.Talk!));
        WorldTalkTests.WinTheBattle(world, m);
        Frames(world, 1);
        Assert.Equal(new[] { "g" }, world.PetDealsFor);
        Choose(world, "h", "what_kind_of_deal", "ok_lets_do_it");
        MeetingTests.HearClosing(world, "h");
        Frames(world, 2);
        Assert.Empty(world.PetDealsFor);
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal((1, 0), (world.Device("h", "TALKING_PET_ON_SHIP"), world.Device("g", "TALKING_PET_ON_SHIP")));
    }

    // No system groups fly (the Umgah's there turn on the players after a battle with them, and would meet them
    // while the long fights go on).
    private static GameWorld NoGroups(GameWorld world)
    {
        world.EncounterRaces = new HashSet<string>();
        return world;
    }

    [ContentFact]
    public void EveryPlayersDealWaitsInTurn()
    {
        // Two players beat their zombies while the host holds the Umgah's lock: both deals wait, in order. The
        // second leaving, the first's comes once the lock is free.
        var world = NoGroups(NewGame("g", "k"));
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var mg = FightTheZombies(world, "g");
        var mk = FightTheZombies(world, "k");
        var h = Orbit(world, "h");
        Assert.Equal(MeetingStep.Closing, h.Step);   // compelled at once: the lock held at its closing lines
        WorldTalkTests.WinTheBattle(world, mg);
        WorldTalkTests.WinTheBattle(world, mk);
        Frames(world, 1);
        Assert.Equal(new[] { "g", "k" }, world.PetDealsFor);
        world.Leave("k");
        MeetingTests.HearClosing(world, "h");
        ThroughThePause(world);
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
        Assert.True(world.MeetingOf("g") is { Talk.Script: TalkingPetScript });
        // Both here: the first begins, the second waits for it, and is dropped as the first frees the Umgah.
        world = NoGroups(NewGame("g", "k"));
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        mg = FightTheZombies(world, "g");
        mk = FightTheZombies(world, "k");
        Orbit(world, "h");
        WorldTalkTests.WinTheBattle(world, mg);
        WorldTalkTests.WinTheBattle(world, mk);
        Frames(world, 1);
        MeetingTests.HearClosing(world, "h");
        ThroughThePause(world);
        Frames(world, 1);
        Assert.True(world.MeetingOf("g") is { Talk.Script: TalkingPetScript });
        Assert.Null(world.MeetingOf("k"));
        Assert.Equal(new[] { "k" }, world.PetDealsFor);
        world.TakeNotices();
        Frames(world, 1);
        Assert.Contains("g is talking to the Umgah.", Told(world, "k"));
        Choose(world, "g", "what_kind_of_deal", "ok_lets_do_it");
        MeetingTests.HearClosing(world, "g");
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
        Assert.Null(world.MeetingOf("k"));
    }

    [ContentFact]
    public void AWaitingDealIsDroppedAsItsPlayerLeavesOrItsShipIsWrecked()
    {
        var world = ZombiesBeatenWhileTheHostTalks();
        world.Leave("g");
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
        world = ZombiesBeatenWhileTheHostTalks();
        world.Find("g")!.Ship.Destroyed = true;
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
    }

    [ContentTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheZombiesBackBeatenByOneWithoutThePetGiveNoSecondPet(bool inContainer)
    {
        // The zombies back with the Pet taken (post_arilou_enc): a player without it but with the Taalo protector
        // is refused the compulsion, fights the 10 and wins; the Pet's deal follows (genpet.c:126), its story writes
        // as ever, but no second Pet: one is aboard another ship, or in the container of a player who left with it.
        var world = NoGroups(NewGame("g", "k"));
        var story = world.Story!;
        story.Set("TALKING_PET", 1);
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        story.Set("TALKING_PET_HOME_VISITS", 1);
        world.SetDevice("k", "TALKING_PET_ON_SHIP");
        if (inContainer)
            world.Leave("k");
        var m = FightTheZombies(world, "g");
        WorldTalkTests.WinTheBattle(world, m);
        Frames(world, 1);
        var deal = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.Equal(new[] { "LETS_MAKE_A_DEAL" }, Lines(deal.Talk!));
        Choose(world, "g", "what_kind_of_deal", "ok_lets_do_it");
        Assert.Equal((1, 0), (story.Get("TALKING_PET"), story.Get("UMGAH_ZOMBIE_BLOBBIES")));
        Assert.Equal(0, world.Device("g", "TALKING_PET_ON_SHIP"));
        Assert.Equal(inContainer ? 0 : 1, world.Device("k", "TALKING_PET_ON_SHIP"));
        Assert.Equal(inContainer ? 1 : 0, world.Containers.Count);
        // One Pet in the game: the save loads (a device held twice is refused).
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal(0, loaded.Device("g", "TALKING_PET_ON_SHIP"));
    }

    // ------------------------------------------------------------ review round 3

    [ContentFact]
    public void AWaitingDealWhoseShipIsBusyLetsTheNextBegin()
    {
        // Two deals waiting while the host holds the Umgah's lock; the first's ship then in orbit of another world
        // there (busy): as the lock frees, the second begins, the first waiting on.
        var world = NoGroups(NewGame("g", "k"));
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var mg = FightTheZombies(world, "g");
        var mk = FightTheZombies(world, "k");
        Orbit(world, "h");
        WorldTalkTests.WinTheBattle(world, mg);
        WorldTalkTests.WinTheBattle(world, mk);
        Frames(world, 1);
        Assert.Equal(new[] { "g", "k" }, world.PetDealsFor);
        Leave(world, "g");
        world.PutInOrbit("g", PetStar(world), 1);
        Assert.Equal(Activity.Orbit, world.Find("g")!.Ship.Activity);
        MeetingTests.HearClosing(world, "h");
        ThroughThePause(world);
        Frames(world, 1);
        Assert.True(world.MeetingOf("k") is { Talk.Script: TalkingPetScript });
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal(new[] { "g" }, world.PetDealsFor);
    }

    [ContentTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void AVisitsTalkGivesNoSecondDeviceOfAKind(bool inContainer)
    {
        // The visits' talk ship (AnswererTalkShip: the answerer's, passing on as the replies do) writes devices
        // through the same guard as a meeting's: none the answerer doesn't hold while another ship or a leaver's
        // container has one; one it holds is changed as ever.
        var world = NewGame("g", "k");
        world.SetDevice("k", "TALKING_PET_ON_SHIP");
        if (inContainer)
            world.Leave("k");
        var guest = world.Find("g")!;
        var ship = new AnswererTalkShip(() => guest, world.TalkLibrary!.Strings, world);
        ship.SetDevice("TALKING_PET_ON_SHIP", 1);
        Assert.Equal(0, world.Device("g", "TALKING_PET_ON_SHIP"));
        ship.SetDevice("SUN_DEVICE_ON_SHIP", 1);   // one of a kind nobody holds: given
        Assert.Equal(1, world.Device("g", "SUN_DEVICE_ON_SHIP"));
        ship.SetDevice("SUN_DEVICE_ON_SHIP", 0);
        Assert.Equal(0, world.Device("g", "SUN_DEVICE_ON_SHIP"));
    }
}
