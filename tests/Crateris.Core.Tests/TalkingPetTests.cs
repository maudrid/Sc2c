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
/// answerer (PLAYER_HYPNOTIZED each ship's own), that ship's own 5 days'
/// journey to the Ur-Quan (the owner's decision of 2026-11-29: its player's
/// fade and captain's log, the ship gone from the world and every other
/// screen while the clock runs on, then put at the Ur-Quan and charged),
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
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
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

    // Frames through a hypnotised ship's fade to black (TimeSkip.FadeFrames world frames): it's gone after.
    private static void ThroughTheFade(GameWorld world, string id)
    {
        Assert.False(world.Find(id)!.Ship.Journey!.Faded);
        Frames(world, TimeSkip.FadeFrames);
        Assert.True(world.Find(id)!.Ship.Away);
    }

    // The clock moved on some days (as the frames would move it; no hyperspace rolls), then a frame.
    private static void Days(GameWorld world, int days)
    {
        world.MoveClockDays(days);
        Frames(world, 1);
    }

    private static bool InSnapshot(GameWorld world, string id) => world.Snapshot().Ships.Any(s => s.Id == id);

    // The zombies' talk at their world, first visit, the captain hypnotised by its goodbye: its closing lines
    // heard, the ship's journey begun (its player's fade).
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
    public void TheZombiesPetHypnotisesItsAnswererWhoseShipAloneGoesOnItsOwnFiveDaysJourneyToTheUrquan()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var guest = world.Find("g")!.Ship;
        var host = world.Host.Ship;
        guest.Flight.Fuel = guest.Flight.FuelCapacity;
        uint fuel = guest.Flight.Fuel;
        world.PutInSystem("h", Sol);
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
        Assert.Null(guest.Journey);   // the journey comes after the closing lines
        MeetingTests.HearClosing(world, "g");
        Assert.Null(m.Battle);

        // The owner's decision of 2026-11-29: the guest's screen alone fades to black (two seconds), its ship
        // stopped where it is, out of the world already (no keys, no meetings); nobody waits, the clock runs on.
        var journey = Assert.IsType<HypnosisJourney>(guest.Journey);
        Assert.Equal((PetStar(world), false, 0), (journey.From, journey.Faded, world.JourneyEntries("g")));
        Assert.Equal((int?)PetStar(world), guest.SystemStar);
        Assert.False(world.Find("g")!.InWorld);
        Assert.Null(world.JourneyEntries("h"));
        Assert.False(world.StoryPaused);
        Assert.True(InSnapshot(world, "g"));   // seen by the others during the fade
        var (hostPlace, guestPlace) = (host.Ip!.Location, guest.Ip!.Location);
        for (int i = 0; i < TimeSkip.FadeFrames; ++i)
        {
            Assert.False(guest.Away);
            world.SubmitInput("h", world.Frame + 1, ShipInput.Thrust);
            world.SubmitInput("g", world.Frame + 1, ShipInput.Thrust);
            world.Step();
            if (guest.Ip is not null)
                Assert.Equal(guestPlace, guest.Ip.Location);   // the guest's keys move nothing
        }
        Assert.True(guest.Away);
        Assert.NotEqual(hostPlace, host.Ip!.Location);   // the host flew on meanwhile

        // The fade done: the ship out of its system, gone from every screen (not in the snapshot), its fuel and
        // place untouched until the end; day 0 of the log shown; the clock where it was.
        Assert.Equal((Activity.Hyperspace, (int?)null, fuel), (guest.Activity, guest.SystemStar, guest.Flight.Fuel));
        // On the star's place, it the star just left, as a ship flying out of its system (review round 1).
        var petStar = world.Systems!.Map.Stars[PetStar(world)];
        Assert.Equal(((short)petStar.X, (short)petStar.Y, (int?)PetStar(world)), (guest.Flight.UniverseX, guest.Flight.UniverseY, guest.Flight.StarJustLeft));
        Assert.False(InSnapshot(world, "g"));
        Assert.True(InSnapshot(world, "h"));
        Assert.Equal(1, world.JourneyEntries("g"));
        Assert.Equal(date, (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        // (the fade ended before the frame's clock tick)
        Assert.Equal((new GameDate(date.Item1, date.Item2, date.Item3), world.Clock.FramesIntoDay - 1), journey.Start);
        // An entry each day (CaptainsLog's days), the last the Ur-Quan's faint call on day 4.
        Days(world, 1);
        Assert.Equal(2, world.JourneyEntries("g"));
        Days(world, 3);
        Assert.Equal(5, world.JourneyEntries("g"));
        Assert.True(CaptainsLog.Entries[4].Faint);
        Assert.Null(world.MeetingOf("g"));
        Assert.True(guest.Away);
        Assert.False(InSnapshot(world, "g"));

        // The 5th day (the port's 5, not UQM's 15: the owner's decision of 2026-11-29): ZapToUrquanEncounter's end. The ship at (5288, 4892) in hyperspace, stopped, the way
        // charged (35.3 units from the Umgah's star), and, the same frame, the Ur-Quan's group, the guest's
        // alone, meets it: one ship, one-shot, at its place, their sphere's as rolled; the hypnosis branch (the
        // five seconds' fade in), at peace, under their lock. The host untouched.
        Days(world, 1);
        Assert.Null(guest.Journey);
        Assert.Null(world.JourneyEntries("g"));
        var after = new DateTime(date.Item1, date.Item2, date.Item3).AddDays(HypnosisJourney.Days);
        Assert.Equal((after.Year, after.Month, after.Day), (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (guest.Flight.UniverseX, guest.Flight.UniverseY));
        Assert.Equal(fuel - 3530, guest.Flight.Fuel);
        Assert.Equal((int?)Sol, host.SystemStar);
        Assert.True(InSnapshot(world, "g"));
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
        Assert.Null(saved.Find("g")!.Ship.Journey);
        Assert.DoesNotContain(saved.Encounters!.List, x => x.Race == e.Race && x.LocX == e.LocX && x.LocY == e.LocY);
        // Another player in hyperspace far off: the group stays for the meeting, neither dropped nor through its
        // vortex (audit finding F25: the guest was never in hyperspace, so nothing keeps it for them).
        world.PutInHyperspace("h");
        host.Flight.PlaceAtUniverse(500, 500);
        Frames(world, 30);
        Assert.Contains(e, world.Encounters!.List);
        Assert.False(e.Element is { InVortex: true });
        // The other player by it (in its span, shown it) and the group out of its sphere: it stays, not sent
        // through its vortex (review).
        host.Flight.PlaceAtUniverse(e.LocX, e.LocY);
        e.OriginX = (short)(e.LocX + 4 * e.Radius + 100);
        Frames(world, 30);
        Assert.Contains(e, world.Encounters!.List);
        Assert.NotNull(e.Element);
        Assert.False(e.Element!.InVortex);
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
        // The host back in hyperspace while the guest holds the Ur-Quan's lock: once it has spun in (leaving its
        // system, hyper_transition), no group yet, told who's talking.
        world.TakeNotices();
        world.PutInHyperspace("h");
        Frames(world, host.AppearFrames + 1);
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
    public void AHypnotisedGuestLeavingMidJourneyComesBackAtTheUrquanOnceItsDaysHavePassed()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        guest.Flight.Fuel = guest.Flight.FuelCapacity;
        uint fuel = guest.Flight.Fuel;
        Hypnotised(world, "g");
        Assert.False(guest.Journey!.Faded);
        // Leaving during the fade: the fade done at once (the ship out of its system, unseen); the days counted on
        // the clock while they're away, and the end made then: the ship put at the Ur-Quan and charged.
        world.Leave("g");
        Assert.True(guest.Away);
        Assert.Null(guest.SystemStar);
        Days(world, HypnosisJourney.Days - 1);
        Assert.NotNull(guest.Journey);
        Days(world, 1);
        Assert.Null(guest.Journey);
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (guest.Flight.UniverseX, guest.Flight.UniverseY));
        Assert.Equal(fuel - 3530, guest.Flight.Fuel);
        Frames(world, 2);
        Assert.Null(world.MeetingOf("g"));
        Assert.DoesNotContain(world.Encounters!.List, e => e.Hypnosis);
        // Saved and loaded: the field with the ship, no journey.
        var json = HostSave.ToJson(world);
        Assert.Contains("\"hypnotized\": true", json);
        var loaded = HostSave.FromJson(json, world.Systems!, TestContent.Shapes);
        loaded.TalkLibrary = world.TalkLibrary;
        loaded.DialogueLocks = DialogueLocks.Load(DataDir);
        Assert.True(loaded.Find("g")!.Ship.Hypnotized);
        Assert.Null(loaded.Find("g")!.Ship.Journey);
        Assert.False(loaded.Host.Ship.Hypnotized);
        // Coming back: the group made afresh beside the ship at the Ur-Quan (the rule from before).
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

    // Audit finding F26: a save at the Pet's closing lines writes its copy with the guest away, its devices left
    // where its ship is, by the Umgah's world, before the closing's end starts its journey and takes the ship out of
    // the system: the devices go with it, to where it waits, as a guest leaving at the closing lines leaves them.
    [ContentFact]
    public void ASaveAtThePetsClosingHasTheGuestsDevicesWhereItsShipWaits()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var m = Orbit(world, "g");
        world.SetDevice("g", "EGG_CASE0_ON_SHIP");
        Choose(world, "g", "bye_at_umgah");
        Assert.Equal(MeetingStep.Closing, m.Step);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        var ship = loaded.Find("g")!.Ship;
        Assert.Null(ship.SystemStar);
        var c = Assert.Single(loaded.Containers, c => c.Owner == "g");
        Assert.Equal(new BattlePlace(null, null, ship.Flight.LogX, ship.Flight.LogY), c.Place);
        // The same as the guest leaving there instead.
        world.Leave("g");
        Frames(world, 2);
        Assert.Equal(c.Place, Assert.Single(world.Containers, c => c.Owner == "g").Place);
    }

    [ContentFact]
    public void AGuestBackBeforeTheJourneysEndIsShownTheLogSoFarAndGoesOn()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        Hypnotised(world, "g");
        ThroughTheFade(world, "g");
        var start = guest.Journey!.Start;
        world.Leave("g");
        Days(world, 2);
        // Back on day 2: still away, out of the world and every screen, the log's first three entries shown.
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        Frames(world, 1);
        Assert.Equal((true, false, (int?)3), (guest.Away, world.Find("g")!.InWorld, world.JourneyEntries("g")));
        Assert.Equal(start, guest.Journey!.Start);
        Assert.False(InSnapshot(world, "g"));
        Assert.Null(world.MeetingOf("g"));
        Days(world, 3);
        Assert.True(world.MeetingOf("g") is { Hypnosis: true });
    }

    [ContentFact]
    public void TwoShipsOnTheJourneyAtOnceComeOutTogetherAndMeetTheUrquanInTurn()
    {
        // Review round 1: the guest hypnotised, then the host (the Pet's compulsion at once on a second visit), both
        // away at once; both out at the Ur-Quan the same frame; the host (first in the game) meets their group
        // holding the Ur-Quan's lock, the guest waiting there told who's talking, then meeting its own.
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        var (host, guest) = (world.Host.Ship, world.Find("g")!.Ship);
        Hypnotised(world, "g");
        ThroughTheFade(world, "g");
        var h = Orbit(world, "h");
        Assert.Equal(new[] { "HYPNOTIZE_AGAIN_1" }, Lines(h.Talk!));
        MeetingTests.HearClosing(world, "h");
        ThroughTheFade(world, "h");
        Assert.True(host.Away && guest.Away);
        Assert.Empty(world.Snapshot().Ships);
        Assert.Equal(((int?)1, (int?)1), (world.JourneyEntries("g"), world.JourneyEntries("h")));   // each its own log
        world.TakeNotices();
        Days(world, HypnosisJourney.Days);
        Assert.Null(host.Journey);
        Assert.Null(guest.Journey);
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (host.Flight.UniverseX, host.Flight.UniverseY));
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (guest.Flight.UniverseX, guest.Flight.UniverseY));
        var hm = Assert.IsType<Meeting>(world.MeetingOf("h"));
        Assert.True(hm.Hypnosis);
        Assert.Equal("h", world.DialogueLocks!.Holder("URQUAN_CONVERSATION"));
        Assert.Null(world.MeetingOf("g"));
        Assert.Contains("Host is talking to the Ur-Quan.", Told(world, "g"));
        // The host's talk over: the guest's own group, beside it, under the lock now free.
        Choose(world, "h", "bye_init_hypno");
        MeetingTests.HearClosing(world, "h");
        Frames(world, 1);
        var gm = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.True(gm.Hypnosis);
        Assert.NotSame(hm.Encounter, gm.Encounter);
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY, "g"), (gm.Encounter!.LocX, gm.Encounter.LocY, world.DialogueLocks.Holder("URQUAN_CONVERSATION")));
    }

    [ContentFact]
    public void ANewGuestJoiningWhileTheHostIsHypnotisedRidesAlongAndUndocksBesideItAtTheUrquan()
    {
        // The owner's decision of 2026-11-29: a guest joining for the first time while the host's ship is on its
        // journey is aboard the flagship, unseen and out of the world, shown the host's log; it undocks beside the
        // host as the host comes out at the Ur-Quan. A guest who was in the game comes back where it left.
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        Hypnotised(world, "h");
        Assert.Equal(JoinResult.Joined, world.Join("k", "k"));   // during the host's fade
        var k = world.Find("k")!.Ship;
        Assert.Equal((true, false, false, (int?)0), (k.Aboard, world.Find("k")!.InWorld, InSnapshot(world, "k"), world.JourneyEntries("k")));
        Assert.Null(k.SystemStar);
        ThroughTheFade(world, "h");
        Assert.Equal(1, world.JourneyEntries("k"));
        var (x, y) = (k.Flight.LogX, k.Flight.LogY);
        for (int i = 0; i < 5; ++i)
        {
            world.SubmitInput("k", world.Frame + 1, ShipInput.Thrust);   // its keys fly nothing
            world.Step();
        }
        Assert.Equal((x, y), (k.Flight.LogX, k.Flight.LogY));
        // The guest who was in the game, leaving and back: where it left, in the world.
        var guest = world.Find("g")!;
        var place = (guest.Ship.Flight.LogX, guest.Ship.Flight.LogY);
        world.Leave("g");
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        Assert.Equal((false, true, place), (guest.Ship.Aboard, guest.InWorld, (guest.Ship.Flight.LogX, guest.Ship.Flight.LogY)));
        // The new guest leaving and back: still aboard.
        world.Leave("k");
        Assert.Equal(JoinResult.Rejoined, world.Join("k", "k"));
        Assert.True(k.Aboard);
        // A save while it waits: back waiting; refused aboard a flagship on no journey.
        string json = HostSave.ToJson(world);
        Assert.Contains("\"aboard\": true", json);
        var saved = HostSave.FromJson(json, world.Systems!, TestContent.Shapes);
        Assert.Equal((true, true), (saved.Find("k")!.Ship.Aboard, saved.Host.Ship.Away));
        Assert.Equal(1, saved.JourneyEntries("k"));
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        node["players"]!.AsArray().Single(p => (string)p!["id"]! == "h")!["journey"] = null;
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(node.ToJsonString(), world.Systems!, TestContent.Shapes));
        Days(world, 2);
        Assert.Equal(3, world.JourneyEntries("k"));
        world.TakeJourneyNews();
        // The host out at the Ur-Quan: the new guest undocks beside it (its undocking scene still to show), free in
        // the world; the Ur-Quan's meeting is the host's.
        Days(world, 3);
        Assert.Null(world.Host.Ship.Journey);
        Assert.Equal((false, true, (int?)null), (k.Aboard, world.Find("k")!.InWorld, world.JourneyEntries("k")));
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY), (k.Flight.UniverseX, k.Flight.UniverseY));
        Assert.Equal((world.Host.Ship.Flight.LogX, world.Host.Ship.Flight.LogY), (k.Flight.LogX, k.Flight.LogY));
        Assert.Contains(world.Snapshot().Ships, s => s.Id == "k" && s.UndockPending);
        Assert.Contains(world.TakeJourneyNews(), n => n.Player == "k" && n.News == GameWorld.JourneyNews.Undocked);
        Assert.True(world.MeetingOf("h") is { Hypnosis: true });
        Assert.Null(world.MeetingOf("k"));
    }

    [ContentFact]
    public void GuestsAboardAreSavedInTheFadeAndUndockTogetherOneAwayComingBackWhereItUndocked()
    {
        // Review round 2: two new guests aboard during the host's fade; a save then loads them aboard, the host's fade
        // done; one away as the journey ends undocks all the same, and coming back is where it undocked, its
        // undocking scene to show; the other undocks with it.
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        Hypnotised(world, "h");
        Assert.Equal(JoinResult.Joined, world.Join("k", "k"));
        Assert.Equal(JoinResult.Joined, world.Join("m", "m"));
        string json = HostSave.ToJson(world);
        var saved = HostSave.FromJson(json, world.Systems!, TestContent.Shapes);
        Assert.Equal((true, true, true, (int?)1), (saved.Host.Ship.Away, saved.Find("k")!.Ship.Aboard, saved.Find("m")!.Ship.Aboard,
            saved.JourneyEntries("k")));
        // The save's refusals: aboard a flagship on no journey; a flagship or a wreck aboard.
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        foreach (var p in node["players"]!.AsArray())
            p!["journey"] = null;
        var noJourney = Assert.Throws<InvalidDataException>(() => HostSave.FromJson(node.ToJsonString(), world.Systems!, TestContent.Shapes));
        Assert.Contains("the flagship is on no journey", noJourney.Message);
        foreach (var (field, player) in new[] { ("aboard", "h"), ("wrecked", "k") })
        {
            var bad = System.Text.Json.Nodes.JsonNode.Parse(json)!;
            var p = bad["players"]!.AsArray().Single(q => (string)q!["id"]! == player)!;
            p[field] = true;
            var e = Assert.Throws<InvalidDataException>(() => HostSave.FromJson(bad.ToJsonString(), world.Systems!, TestContent.Shapes));
            Assert.Contains("a bad escort aboard the flagship", e.Message);
        }
        // A group made beside them while they wait is kept for nobody aboard as the save loads (LoadedInHyperspace).
        world.AddEncounterNear("k", Rules.RaceIndex("SPATHI_SHIP"), 1);
        var withGroup = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Frames(withGroup, 1);
        Assert.All(withGroup.Encounters!.List, e => Assert.False(e.KeptFor.ContainsKey("k") || e.KeptFor.ContainsKey("m")));
        // The live game: k away as the journey ends.
        ThroughTheFade(world, "h");
        world.Leave("k");
        Days(world, HypnosisJourney.Days);
        var (k, m) = (world.Find("k")!, world.Find("m")!);
        Assert.Null(world.Host.Ship.Journey);
        var at = (world.Host.Ship.Flight.LogX, world.Host.Ship.Flight.LogY);
        Assert.Equal((false, false, at, at), (k.Ship.Aboard, m.Ship.Aboard, (k.Ship.Flight.LogX, k.Ship.Flight.LogY), (m.Ship.Flight.LogX, m.Ship.Flight.LogY)));
        Assert.Contains(world.Snapshot().Ships, s => s.Id == "m" && s.UndockPending);
        Assert.DoesNotContain(world.Snapshot().Ships, s => s.Id == "k");
        Assert.Equal(JoinResult.Rejoined, world.Join("k", "k"));
        Frames(world, 1);
        Assert.Contains(world.Snapshot().Ships, s => s.Id == "k" && s.UndockPending
                                                     && (s.UniverseX, s.UniverseY) == (PetsWorld.UrquanX, PetsWorld.UrquanY));
        Assert.True(k.InWorld);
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
        Assert.Null(world.Find("g")!.Ship.Journey);
        Assert.Null(world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        Assert.Equal(MeetingStep.Done, m.Step);
    }

    [ContentFact]
    public void ASaveAtThePetsClosingLinesHasTheShipOnItsJourneyFromThen()
    {
        // The talk's end made in the saved copy as leaving then would make it (question 13): the journey begun,
        // its fade done at once (the copy's player is away), its days from the save's now; the ship out of its
        // system by the star, hypnotised, its fuel as it was. The live game waits on at the closing lines.
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var m = Orbit(world, "g");
        Choose(world, "g", "bye_at_umgah");
        Assert.Equal(MeetingStep.Closing, m.Step);
        var live = world.Find("g")!.Ship;
        var date = new GameDate(world.Clock.Year, world.Clock.Month, world.Clock.Day);
        string json = HostSave.ToJson(world);
        Assert.Contains("\"journey\"", json);
        var saved = HostSave.FromJson(json, world.Systems!, TestContent.Shapes);
        var ship = saved.Find("g")!.Ship;
        Assert.Equal((true, (int?)null, live.Flight.LogX, live.Flight.LogY, live.Flight.Fuel),
            (ship.Hypnotized, ship.SystemStar, ship.Flight.LogX, ship.Flight.LogY, ship.Flight.Fuel));
        Assert.Equal((PetStar(world), true, (date, world.Clock.FramesIntoDay)), (ship.Journey!.From, ship.Away, ship.Journey.Start!.Value));
        Assert.Equal(date, new GameDate(saved.Clock.Year, saved.Clock.Month, saved.Clock.Day));
        Assert.False(saved.StoryPaused);
        Assert.Equal((MeetingStep.Closing, (int?)PetStar(world)), (m.Step, live.SystemStar));
        Assert.Null(live.Journey);
    }

    [ContentFact]
    public void ASaveDuringTheJourneyLoadsBackToItsDaysLeftAndItsLog()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        Hypnotised(world, "g");
        // Saved during the fade: loaded with the fade done, its days from the save's now.
        var during = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal((true, (int?)null), (during.Find("g")!.Ship.Away, during.Find("g")!.Ship.SystemStar));
        ThroughTheFade(world, "g");
        var start = guest.Journey!.Start;
        Days(world, 3);
        // Saved on day 3: the same start, four entries, the ship unseen; the guest back on it, then its end.
        string json = HostSave.ToJson(world);
        var loaded = HostSave.FromJson(json, world.Systems!, TestContent.Shapes);
        loaded.TalkLibrary = world.TalkLibrary;
        loaded.DialogueLocks = DialogueLocks.Load(DataDir);
        var ship = loaded.Find("g")!.Ship;
        Assert.Equal((start, PetStar(world), true), (ship.Journey!.Start, ship.Journey.From, ship.Hypnotized));
        Assert.Equal(4, loaded.JourneyEntries("g"));
        Assert.Equal(JoinResult.Rejoined, loaded.Join("h", "Host"));
        Assert.Equal(JoinResult.Rejoined, loaded.Join("g", "g"));
        Frames(loaded, 1);
        Assert.False(InSnapshot(loaded, "g"));
        Assert.Null(loaded.MeetingOf("g"));
        Days(loaded, 2);
        Assert.Null(ship.Journey);
        Assert.True(loaded.MeetingOf("g") is { Hypnosis: true });
        // A save with a journey on a ship not hypnotised, or from no star, is refused.
        var node = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        var g = node["players"]!.AsArray().Single(p => (string)p!["id"]! == "g")!;
        g["hypnotized"] = false;
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(node.ToJsonString(), world.Systems!, TestContent.Shapes));
        g["hypnotized"] = true;
        g["journey"]!["from"] = 600;
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(node.ToJsonString(), world.Systems!, TestContent.Shapes));
    }

    [ContentFact]
    public void AStoryPausesDaysCountTowardTheJourneyAndItsFadeWaitsWithEverything()
    {
        var world = NewGame("g");
        world.Story!.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        Hypnotised(world, "g");
        // A story pause during the fade holds it (nothing runs but the story), as the host's pause does.
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's", 1));
        int fade = guest.Journey!.FadeLeft;
        Frames(world, 10);
        Assert.Equal(fade, guest.Journey.FadeLeft);
        ThroughThePause(world);
        fade = guest.Journey.FadeLeft;
        Assert.True(world.SetHostPause(true));
        Frames(world, 10);
        Assert.Equal(fade, guest.Journey.FadeLeft);
        Assert.True(world.SetHostPause(false));
        Frames(world, fade - 1);
        Assert.False(guest.Away);
        Frames(world, 1);
        Assert.True(guest.Away);
        // A story pause's days (the starbase's two weeks, say) are game days: the journey's 5 end a day after its 4.
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's four days", HypnosisJourney.Days - 1));
        ThroughThePause(world);
        Frames(world, 1);
        // Four days on, but the pause's days start each day afresh: day 4's entry waits for the frames into the
        // day the fade ended at, as the end does on day 5.
        Assert.Equal(4, world.JourneyEntries("g"));
        Assert.NotNull(guest.Journey);
        // The 5th day, at the frames into the day its fade ended at.
        Days(world, 1);
        Assert.Equal(5, world.JourneyEntries("g"));
        int frames = guest.Journey!.Start!.Value.Frames;
        Assert.True(frames > 0);
        Frames(world, frames - world.Clock.FramesIntoDay);
        Assert.NotNull(guest.Journey);
        Frames(world, 1);
        Assert.Null(guest.Journey);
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

    // Audit finding F27 (review): the Pet used in orbit of the Umgah's world (the Umgah gone, the Pet taken: the
    // world orbited), saved at its closing lines: the end carried is the device's (AfterCaster), not the world's
    // talk guessed from the place, and the copy's ship is kept in orbit. What's checked is the end the save carries:
    // in the states tried here (this one; a hypnotised captain) the copy came out the same either way, the world
    // talk's end acting on nothing (review).
    [ContentFact]
    public void APetTalkInOrbitOfTheUmgahsWorldSavedAtItsClosingEndsAsTheDevicesInTheCopy()
    {
        var world = NewGame("g");
        Extinct(world, "UMGAH_SHIP");
        world.Story!.Set("TALKING_PET", 1);
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        Leave(world, "h");
        world.PutInOrbit("h", PetStar(world), 0);
        Assert.Null(world.MeetingOf("h"));
        Assert.Equal(Activity.Orbit, world.Host.Ship.Activity);
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("h", PetDevice));
        var m = world.MeetingOf("h")!;
        Assert.True(m.PetDevice);
        Choose(world, "h", "bye_onboard");
        Assert.Equal(MeetingStep.Closing, m.Step);
        // The end the save carries is the device's: its kind, no world talk.
        var end = Assert.Single(world.ClosingEndsForSave());
        Assert.True(end.Kinds.PetDevice);
        Assert.Null(end.WorldTalk);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Null(loaded.Host.Ship.Meeting);
        Assert.Equal(Activity.Orbit, loaded.Host.Ship.Activity);
        Assert.NotNull(loaded.Host.Ship.Orbit);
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
        // genpet.c with no first talk: its code after it takes the hypnotised to the Ur-Quan before any Pet's talk:
        // the ship's journey (the owner's decision of 2026-11-29).
        var world = NewGame("g");
        Extinct(world, "UMGAH_SHIP");
        world.PutInSystem("h", Sol);
        var guest = world.Find("g")!.Ship;
        guest.Hypnotized = true;
        Leave(world, "g");
        world.PutInSystem("g", PetStar(world));
        world.PutInOrbit("g", PetStar(world), 0);
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal((PetStar(world), false), (guest.Journey!.From, world.StoryPaused));
        ThroughTheFade(world, "g");
        Days(world, HypnosisJourney.Days);
        Assert.Equal((PetsWorld.UrquanX, PetsWorld.UrquanY, (int?)null), (guest.Flight.UniverseX, guest.Flight.UniverseY, guest.SystemStar));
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
        Assert.Null(world.Host.Ship.Journey);
        Assert.Equal(1, story.Get("UMGAH_ZOMBIE_BLOBBIES"));
        // The guest, without it: HYPNOTIZE_AGAIN at once, hypnotised, the journey.
        Leave(world, "h");
        world.PutInSystem("h", Sol);
        var g = Orbit(world, "g");
        Assert.Equal(new[] { "HYPNOTIZE_AGAIN_1" }, Lines(g.Talk!));
        Assert.True(world.Find("g")!.Ship.Hypnotized);
        MeetingTests.HearClosing(world, "g");
        Assert.NotNull(world.Find("g")!.Ship.Journey);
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
    public void AtTheSaMatraTheCompulsionNeedsTheBombShipThereAndNothingElseDoes()
    {
        // The owner's rule (the endgame plan's question 1), on the talk's own field: with the bomb installed, the
        // Ur-Quan compelled only with the bomb ship in the Sa-Matra's system; otherwise what UQM's says without a
        // finished bomb, nothing compelled. Without the bomb UQM's own lines either way, and once compelled the
        // same wherever the bomb ship is. The field is UQM's one ship's (there) unless set.
        string[] Said(int bomb, int compelled, int utwigBomb, bool? there)
        {
            var story = StoryState.NewGame(Rules, new GameClock(2155, 2, 17));
            story.Set("READY_TO_CONFUSE_URQUAN", 1);
            story.Set("CHMMR_BOMB_STATE", bomb);
            story.Set("URQUAN_MESSED_UP", compelled);
            var ship = new TalkTests.TestShip { CrewCapacity = 50, FuelCapacity = 1000 };
            ship.SetDevice("TALKING_PET_ON_SHIP", 1);
            ship.SetDevice("UTWIG_BOMB_ON_SHIP", utwigBomb);
            var talk = UrquanMeetingTests.Library.Value.Create("talkpet", story, new Dictionary<string, int>(), ship,
                new GameClock(2155, 2, 17), 1);
            if (there is bool b)
                talk.BombShipAtSaMatra = b;
            talk.Load();
            talk.Hail();
            Assert.Equal((0, 1), (story.Get("READY_TO_CONFUSE_URQUAN"), story.Get("AWARE_OF_SAMATRA")));
            Assert.Equal(compelled, story.Get("URQUAN_MESSED_UP"));
            return Lines(talk);
        }
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Said(3, 0, 0, null));
        Assert.Equal(new[] { "I_SENSE_MY_SLAVES" }, Said(3, 0, 0, true));
        Assert.Equal(new[] { "HAVENT_GOT_EVERYTHING", "NEED_BOMB" }, Said(3, 0, 0, false));
        Assert.Equal(new[] { "HELLO_AFTER_COMPEL_URQUAN" }, Said(3, 1, 0, false));
        Assert.Equal(new[] { "HELLO_AFTER_COMPEL_URQUAN" }, Said(3, 1, 0, true));
        Assert.Equal(new[] { "HAVENT_GOT_EVERYTHING", "NEED_BOMB" }, Said(0, 0, 0, true));
        Assert.Equal(new[] { "HAVENT_GOT_EVERYTHING", "SOUP_UP_BOMB" }, Said(2, 0, 1, true));
        Assert.Equal(new[] { "HAVENT_GOT_EVERYTHING", "SOUP_UP_BOMB" }, Said(2, 0, 1, false));
    }

    [ContentFact]
    public void StartStateHypnotisesTheHostsShipSavedAsItsOwnNotTheSharedStorys()
    {
        var systems = SystemCatalog.Load(DataDir);
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "host", "Host", systems, TestContent.Shapes);
        Assert.Contains("PLAYER_HYPNOTIZED=1", host.StartWithState(new[] { "PLAYER_HYPNOTIZED=1" }));
        Assert.True(host.World.Host.Ship.Hypnotized);
        Assert.Throws<InvalidOperationException>(() => host.World.Story!.Get("PLAYER_HYPNOTIZED"));
        // Saved as the ship's own; the field in the shared story is refused.
        string json = HostSave.ToJson(host.World);
        Assert.True(HostSave.FromJson(json, systems, TestContent.Shapes).Host.Ship.Hypnotized);
        var doc = System.Text.Json.Nodes.JsonNode.Parse(json)!;
        Assert.Null(doc["story"]!["fields"]!["PLAYER_HYPNOTIZED"]);
        doc["story"]!["fields"]!["PLAYER_HYPNOTIZED"] = 1;
        Assert.Contains("PLAYER_HYPNOTIZED isn't shared story state",
            Assert.Throws<InvalidDataException>(() => HostSave.FromJson(doc.ToJsonString(), systems, TestContent.Shapes)).Message);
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
        // The host's closing lines heard: its own journey (nobody waits); the lock is free and the deal begins.
        MeetingTests.HearClosing(world, "h");
        Assert.NotNull(world.Host.Ship.Journey);
        Frames(world, 1);
        var deal = Assert.IsType<Meeting>(world.MeetingOf("g"));
        Assert.IsType<TalkingPetScript>(deal.Talk!.Script);
        Assert.Equal(new[] { "LETS_MAKE_A_DEAL" }, Lines(deal.Talk));
        Assert.Empty(world.PetDealsFor);
        Choose(world, "g", "what_kind_of_deal", "ok_lets_do_it");
        Assert.Equal((1, 0, 1), (world.Story.Get("TALKING_PET"), world.Story.Get("UMGAH_ZOMBIE_BLOBBIES"), world.Device("g", "TALKING_PET_ON_SHIP")));
    }

    [ContentFact]
    public void AWaitingDealIsDroppedAsItsPlayersShipSetsOffOnTheJourney()
    {
        // Reading (ca) of the change of 2026-11-29: a player on the hypnosis's journey is no longer here for a deal
        // waiting for them, as one who leaves (set by hand: the Pet's deal is owed to one the zombies didn't compel).
        var world = ZombiesBeatenWhileTheHostTalks();
        Assert.Equal(new[] { "g" }, world.PetDealsFor);
        var guest = world.Find("g")!.Ship;
        guest.Hypnotized = true;
        guest.Journey = new HypnosisJourney(PetStar(world), TimeSkip.FadeFrames);
        Frames(world, 1);
        Assert.Empty(world.PetDealsFor);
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

    // Audit finding F72: a first visit at the Umgah's world dropped before its questions end is taken back, so the
    // next visit has the questions (and their KNOW_UMGAH_ZOMBIES), not the compulsion at once; ended, it counts.
    [ContentFact]
    public void AFirstVisitToTheZombiesPetDroppedUnfinishedIsTakenBack()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("UMGAH_ZOMBIE_BLOBBIES", 1);
        world.PutInSystem("h", Sol);
        var m = Orbit(world, "g");
        Assert.Equal(new[] { "HELLO_AT_UMGAH" }, Lines(m.Talk!));
        Assert.Equal(1, story.Get("TALKING_PET_HOME_VISITS"));
        // A save mid-talk has it taken back; the live talk keeps it.
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal((0, 1), (saved.Story!.Get("TALKING_PET_HOME_VISITS"), story.Get("TALKING_PET_HOME_VISITS")));
        world.Leave("g");
        Assert.Equal((0, 0), (story.Get("TALKING_PET_HOME_VISITS"), story.Get("KNOW_UMGAH_ZOMBIES")));
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        world.PutInSystem("g", Sol);
        Frames(world, 30);
        m = Orbit(world, "g");
        Assert.Equal(new[] { "HELLO_AT_UMGAH" }, Lines(m.Talk!));   // the questions again
        Choose(world, "g", "bye_at_umgah");
        Assert.Equal((1, 1), (story.Get("TALKING_PET_HOME_VISITS"), story.Get("KNOW_UMGAH_ZOMBIES")));
        // Through its questions (its closing lines still playing): a save keeps the visit.
        saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal(1, saved.Story!.Get("TALKING_PET_HOME_VISITS"));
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
    public void AfterABattleTheJourneyTakesOnlyAShipStillInTheSystemAndFreeToLeave()
    {
        // The host hypnotised by set-up meets the Umgah at their world and fights; the guest joins the battle; the
        // host leaves it early. Still in the system and free as the guest's battle ends: the journey.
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
            world.TakeJourneyNews();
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
            bool jumped = world.TakeJourneyNews().Any(j => j.Player == "h" && j.News == GameWorld.JourneyNews.Began);
            Assert.Equal(jumped, host.Journey is not null);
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
