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
using Crateris.Core.Starbase;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The Chmmr (the stage 3c plan's item 11; its question 9): a broadcaster's
/// shielded talk in orbit of their world, the Sun Device freeing them, their
/// world's talk once freed, and the bomb ship: the host's flagship alone
/// answers ready (their readiness reads the Pet and the bomb aboard and the
/// host answering, Talk.HostAnswering), and once "proceed" has rebuilt it
/// it's taken to Earth's starbase for the 14 days (the visit's two weeks,
/// everyone's story pause) and the commander's talk that installs the bomb,
/// or without the starbase to Earth for the 14 days with no talk
/// (InstallBombAtEarth); its crew, fuel and minerals cut to what the
/// rebuilt ship holds; a save before the bomb is installed takes it there
/// again on loading; after the bomb Sol's groups are gone, and the bomb's
/// locks and the free landers and bays are the flagship's alone.
/// </summary>
[Trait("Topic", "world")]
public class ChmmrTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);
    private static readonly StoryRules Rules = StoryRules.Load(DataDir);

    private static GameWorld NewGame(bool starbase = true)
    {
        var world = SystemGroupTests.NewWorld();
        Assert.Equal(JoinResult.Joined, world.Join("g", "g"));
        world.UndockShown("g");
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        world.BattleKit = WorldBattleTests.Kit();
        var story = world.Story!;
        if (starbase)
        {
            foreach (var f in new[] { "STARBASE_AVAILABLE", "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED" })
                story.Set(f, 1);
            world.CommanderMet = true;
        }
        story.Set("SLYLANDRO_MULTIPLIER", 0);
        // Procyon's Ilwrath gone, so no guard meets a ship with the Sun Device (genchmmr.c).
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { ActualStrength = 0 });
        story.SetAlliance("ILWRATH_SHIP", Allied.Dead);
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
        return world;
    }

    private static int Star(GameWorld world, string special) => world.Systems!.Map.Stars.Single(s => s.Special == special).Number;

    // A host session with one guest, g, whose client is fed its snapshots.
    private sealed class Net
    {
        public required HostSession Host;
        public required PlayerSession Guest;
        public GameWorld World => Host.World;
    }

    private static Net NewNet()
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "h", "Host", systems, TestContent.Shapes);
        Assert.Equal(JoinResult.Joined, host.Hello(1, "g", "g", Crateris.Core.Net.Protocol.Version).Result);
        var world = host.World;
        world.UndockShown("g");
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        foreach (var f in new[] { "STARBASE_AVAILABLE", "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED" })
            world.Story!.Set(f, 1);
        world.CommanderMet = true;
        world.Story!.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;
        world.Clock.FramesIntoRoll = -100000;
        return new Net { Host = host, Guest = new PlayerSession(systems, null, "g", TestContent.Shapes.HyperFlagship.Count) };
    }

    private static void Frame(Net net)
    {
        var snapshot = net.Host.Step(ShipInput.None);
        if (net.Host.SnapshotFor(1) is { } data)
            net.Guest.ReceiveSnapshot(data);
        net.Host.GuestInput(1, snapshot.Frame + 1, 0, net.Guest.Snapshot?.Frame ?? -1);
    }

    private static GameDate Today(GameWorld world) => new(world.Clock.Year, world.Clock.Month, world.Clock.Day);

    private static int Id(string device) => Rules.Devices.All.Single(d => d.Name == device).Id;

    private static void Frames(GameWorld world, int frames)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, ShipInput.None);
            world.Step();
        }
    }

    private static int Reply(Talk talk, string phrase)
    {
        int n = Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase);
        int i = talk.Replies.ToList().FindIndex(r => r.Phrase == n);
        return i >= 0 ? i : throw new Xunit.Sdk.XunitException($"{phrase} isn't offered");
    }

    private static bool Offered(Talk talk, string phrase) =>
        talk.Replies.Any(r => r.Phrase == Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase));

    private static void Choose(GameWorld world, string id, params string[] phrases)
    {
        foreach (var phrase in phrases)
            Assert.True(world.ChooseReply(id, Reply(world.MeetingOf(id)!.Talk!, phrase)));
    }

    private static bool Said(Talk talk, string phrase) =>
        talk.Events.OfType<LineQueued>().Any(l => l.Phrase == Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase));

    // The Chmmr freed, the Pet and the bomb aboard a player's ship: ready, if it's the host's.
    private static void Unleashed(GameWorld world, string id)
    {
        world.Story!.Set("CHMMR_UNLEASHED", 1);
        world.SetDevice(id, "TALKING_PET_ON_SHIP");
        world.SetDevice(id, "UTWIG_BOMB_ON_SHIP");
    }

    // The player orbits the Chmmr's world (Procyon's second planet).
    private static Meeting? Orbit(GameWorld world, string id)
    {
        world.PutInOrbit(id, Star(world, "CHMMR_DEFINED"), 1);
        return world.MeetingOf(id);
    }

    // The host's flagship proceeds at the Chmmr's world and goes through the closing lines.
    private static Meeting Proceed(GameWorld world)
    {
        var m = Orbit(world, "h")!;
        Assert.True(Said(m.Talk!, "YOU_ARE_READY"));
        Choose(world, "h", "proceed");
        Assert.True(Said(m.Talk!, "TAKE_2_WEEKS"));
        Assert.Equal(2, world.Story!.Get("CHMMR_BOMB_STATE"));
        MeetingTests.HearClosing(world, "h");
        Assert.Null(world.MeetingOf("h"));
        return m;
    }

    private static void ThroughTheFade(GameWorld world, Func<bool> passing)
    {
        for (int i = 0; i < 2000 && passing(); ++i)
            Frames(world, 1);
        Assert.False(passing());
    }

    // ------------------------------------------------------------ genchmmr.c, against UQM

    [Fact]
    public void TheChmmrsWorldIsGenchmmrs()
    {
        // tests/golden/chmmr-world.json: GenerateChmmr_generateOrbital at Procyon's second planet, by the story.
        // The port's TalkWorlds entries there (the Chmmr's own once unleashed, Procyon's Ilwrath before) start
        // the same talk with the same flags, ships and groups put aside, asking StartSphereTracking as often;
        // with none the world is orbited; the system (SystemCatalog.ForStory) shields the planet as UQM's does;
        // and END_INTERPLANETARY (the bomb ship taken to Earth: GameWorld.StepBomb) comes with CHMMR_BOMB_STATE 2.
        var golden = Golden.Load("chmmr-world");
        var catalog = SystemCatalog.Load(DataDir);
        int star = catalog.Map.Stars.Single(s => s.Special == "CHMMR_DEFINED").Number;
        Assert.Equal(golden.GetProperty("star").GetInt32(), star);
        Assert.Equal(1, golden.GetProperty("planet").GetInt32());
        var conversations = golden.GetProperty("conversations");
        var conversationOf = new Dictionary<string, int>
        {
            ["CHMMR_SHIP"] = conversations.GetProperty("CHMMR").GetInt32(),
            ["ILWRATH_SHIP"] = conversations.GetProperty("ILWRATH").GetInt32(),
        };
        int endInterplanetary = golden.GetProperty("activity").GetProperty("END_INTERPLANETARY").GetInt32();
        var entries = GameWorld.TalkWorlds.Where(w => w.Special == "CHMMR_DEFINED" && w.Planet == 1 && w.Moon is null).ToList();
        Assert.Equal(new[] { "CHMMR_SHIP", "ILWRATH_SHIP" }, entries.Select(w => w.Race));
        var cases = golden.GetProperty("cases").EnumerateArray().ToList();
        Assert.Equal(10, cases.Count);
        foreach (var c in cases)
        {
            string name = c.GetProperty("name").GetString()!;
            var state = c.GetProperty("state");
            var story = StoryState.NewGame(Rules, new GameClock(2155, 2, 17));
            foreach (var f in new[] { "CHMMR_UNLEASHED", "CHMMR_BOMB_STATE", "ILWRATH_DECEIVED" })
                story.Set(f, state.GetProperty(f).GetInt32());
            bool sun = state.GetProperty("SUN_DEVICE_ON_SHIP").GetInt32() == 1;
            story.AnyShipHolds = f => f == "SUN_DEVICE_ON_SHIP" && sun;
            bool alive = state.GetProperty("alive").GetInt32() == 1;
            var system = catalog.ForStory(story.SystemStory)[star];
            Assert.True(((system.Planets[1].DataIndex & WorldTypes.Shielded) != 0) == (c.GetProperty("shielded").GetInt32() == 1), name);
            int asked = 0;
            bool Live()
            {
                ++asked;
                return alive;
            }

            var started = entries.Where(w => w.Matches?.Invoke(story) ?? true).FirstOrDefault(w => w.Guarded(story, Live));
            var calls = c.GetProperty("calls").EnumerateArray().ToList();
            string Kind(System.Text.Json.JsonElement k) => k[0].GetString()!;
            Assert.True(calls.Count(k => Kind(k) == "sphere") == asked, name);
            Assert.All(calls.Where(k => Kind(k) == "sphere"), k => Assert.Equal(Rules.RaceIndex("ILWRATH_SHIP"), k[1].GetInt32()));
            Assert.True((started is null) == (c.GetProperty("entered").GetInt32() == 1), name);
            var comms = calls.Where(k => Kind(k) == "comm").Select(k => k[1].GetInt32()).ToList();
            var flags = calls.Where(k => Kind(k) == "flags").Select(k => k[1].GetInt32()).ToList();
            var clones = calls.Where(k => Kind(k) == "clone").Select(k => (k[1].GetInt32(), k[2].GetInt32())).ToList();
            if (started is null)
            {
                Assert.Empty(comms);
                Assert.True(system.EnterOrbit(1, null, false).Entered, name);
                continue;
            }
            Assert.Equal(new[] { conversationOf[started.Race] }, comms);
            Assert.Equal(new[] { started.GlobalFlags }, flags);
            int fleet = started.Fleet(story);
            Assert.Equal(fleet == TalkWorld.InfiniteFleet ? new[] { (Rules.RaceIndex(started.Race), 65535) }
                : Enumerable.Repeat((Rules.RaceIndex(started.Race), 0), fleet).ToArray(), clones);
            Assert.Equal(started.PutAside, calls.Any(k => Kind(k) == "put"));
            Assert.Equal(started.StandDown, false);   // genchmmr.c calls no NotifyOthers
            Assert.True(((c.GetProperty("activity").GetInt32() & endInterplanetary) != 0)
                        == (started.Race == "CHMMR_SHIP" && story.Get("CHMMR_BOMB_STATE") == 2), name);
            if (started.Race == "CHMMR_SHIP")
                Assert.False(system.EnterOrbit(1, null, false).Entered, name);
        }
    }

    // ------------------------------------------------------------ the shielded talk

    [ContentFact]
    public void ABroadcasterInOrbitStartsTheirShieldedTalkUnderTheirLockTheShipStayingInOrbit()
    {
        // UseCaster in orbit of the Chmmr's world before they're freed: the fake load's talk with
        // GLOBAL_FLAGS_AND_DATA bit 7, no group and no ships, under the Chmmr's lock, the ship in orbit.
        var world = NewGame();
        world.SetDevice("h", "UMGAH_BROADCASTERS_ON_SHIP");
        world.SetDevice("g", "BURV_BROADCASTERS_ON_SHIP");
        Assert.Null(Orbit(world, "h"));
        Assert.Null(Orbit(world, "g"));
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("h", Id("UMGAH_HYPERWAVE_DEVICE")));
        var m = world.MeetingOf("h")!;
        Assert.Equal((1 << 7, 0, "h"), (m.CasterFlags, m.Ships.Count, world.DialogueLocks!.Holder("CHMMR_CONVERSATION")));
        Assert.IsType<ChmmrScript>(m.Talk!.Script);
        Assert.Equal(1 << 7, m.Talk.OwnFields["GLOBAL_FLAGS_AND_DATA"]);
        Assert.True(Said(m.Talk, "WHY_YOU_HERE_1"));
        Assert.NotNull(world.Host.Ship.Ip!.Orbit);
        // Another player's broadcaster meanwhile: nothing begun, told who's talking.
        world.TakeNotices();
        Assert.Equal(DeviceOutcome.Talking, world.UseDevice("g", Id("BURVIX_HYPERWAVE_DEVICE")));
        Assert.Null(world.MeetingOf("g"));
        Assert.Contains(world.TakeNotices(), n => n.PlayerId == "g" && n.Event == NoticeEvent.Talking);
        // Their advice: how to defeat the Ur-Quan (CHMMR_BOMB_STATE 1), then goodbye.
        Choose(world, "h", "need_advice", "how_defeat_urquan", "enough_advice", "bye_shielded");
        Assert.Equal(1, world.Story!.Get("CHMMR_BOMB_STATE"));
        MeetingTests.HearClosing(world, "h");
        Assert.Null(world.MeetingOf("h"));
        Assert.Equal(Activity.Orbit, world.Host.Ship.Activity);   // still in orbit
        Assert.Null(world.DialogueLocks.Holder("CHMMR_CONVERSATION"));
        // Now the guest's.
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", Id("BURVIX_HYPERWAVE_DEVICE")));
        Assert.True(Said(world.MeetingOf("g")!.Talk!, "WHY_YOU_HERE_2"));
    }

    // ------------------------------------------------------------ the Sun Device

    [ContentFact]
    public void TheSunDeviceFreesThemTheirTalkComingInFromItsFlashTheShipByTheirWorldAfter()
    {
        // devices.c: CHMMR_EMERGING, then RaceCommunication with their ship (emptied after: no battle); chmmrc.c's
        // emerging intro fades the screen in over 2 s, and CHMMR_UNLEASHED at once. The ship's orbit isn't saved:
        // it comes back by their world.
        var world = NewGame();
        world.SetDevice("h", "SUN_DEVICE_ON_SHIP");
        Assert.Null(Orbit(world, "h"));
        Assert.NotEqual(0, world.Systems![Star(world, "CHMMR_DEFINED")].Planets[1].DataIndex & WorldTypes.Shielded);
        Assert.Equal(DeviceOutcome.ChmmrFreed, world.UseDevice("h", Id("SUN_EFFICIENCY_DEVICE")));
        var m = world.MeetingOf("h")!;
        Assert.True(m.SunDevice);
        Assert.Equal((0, 0, "h"), (m.CasterFlags, m.Ships.Count, world.DialogueLocks!.Holder("CHMMR_CONVERSATION")));
        Assert.Equal(new IntroModeSet(CommIntroMode.FadeInScreen, 2 * Talk.OneSecond), m.Talk!.Events.OfType<IntroModeSet>().Single());
        Assert.True(Said(m.Talk, "WE_ARE_FREE"));
        Assert.True(Said(m.Talk, "WHO_ARE_YOU"));
        Assert.Equal((1, 1), (world.Story!.Get("CHMMR_EMERGING"), world.Story.Get("CHMMR_UNLEASHED")));
        Assert.Null(world.Host.Ship.Ip!.Orbit);
        Choose(world, "h", "i_am_savior", "serious_1");
        Assert.True(Said(m.Talk, "NEED_DISTRACTION"));
        Assert.True(Said(m.Talk, "RETURN_WHEN_READY"));
        Assert.Equal(0, world.Story.Get("CHMMR_EMERGING"));
        Choose(world, "h", "bye");
        MeetingTests.HearClosing(world, "h");
        Assert.Null(world.MeetingOf("h"));
        Assert.Equal(Activity.InnerSystem, world.Host.Ship.Activity);
        Assert.Equal(1, world.Host.Ship.Ip!.InnerPlanet);
        Assert.Null(world.Host.Ship.Ip.Orbit);
        // Their world's shield is down in the game's systems from the next frame (genchmmr.c: CHMMR_UNLEASHED).
        Frames(world, 1);
        Assert.Equal(0, world.Systems![Star(world, "CHMMR_DEFINED")].Planets[1].DataIndex & WorldTypes.Shielded);
    }

    [ContentFact]
    public void AFreeingTalkDroppedBeforeTheLogsSettlesWhatTheyWrite()
    {
        // Not UQM's (an abort there loses CHMMR_UNLEASHED too): the freeing talk's Intro sets CHMMR_UNLEASHED,
        // so no later talk is this one; every way on reaches the logs (ChmmrFree's second part), which write
        // CHMMR_EMERGING 0 (the first reply does already) and AWARE_OF_SAMATRA. A talk dropped before them
        // settles both: in a save's copy (the live talk untouched), or as its player leaves.
        var world = NewGame();
        var story = world.Story!;
        world.SetDevice("g", "SUN_DEVICE_ON_SHIP");
        Assert.Null(Orbit(world, "g"));
        Assert.Equal(DeviceOutcome.ChmmrFreed, world.UseDevice("g", Id("SUN_EFFICIENCY_DEVICE")));
        var m = world.MeetingOf("g")!;
        Assert.True(Said(m.Talk!, "WHO_ARE_YOU"));
        Assert.True(m.Talk!.SettlesWhenDropped);
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes).Story!;
        Assert.Equal((1, 0, 1), (saved.Get("CHMMR_UNLEASHED"), saved.Get("CHMMR_EMERGING"), saved.Get("AWARE_OF_SAMATRA")));
        Assert.Equal((1, 0), (story.Get("CHMMR_EMERGING"), story.Get("AWARE_OF_SAMATRA")));
        Choose(world, "g", "i_am_savior");
        Assert.True(Said(m.Talk, "WHY_HAVE_YOU_FREED_US"));
        Assert.Equal(0, story.Get("CHMMR_EMERGING"));
        Assert.True(m.Talk.SettlesWhenDropped);
        int events = m.Talk.Events.Count;
        world.Leave("g");
        Assert.Equal((0, 1), (story.Get("CHMMR_EMERGING"), story.Get("AWARE_OF_SAMATRA")));
        Assert.Equal(new TalkEvent[] { new StateSet("AWARE_OF_SAMATRA", 1) }, m.Talk.Events.Skip(events));
        Assert.Null(world.DialogueLocks!.Holder("CHMMR_CONVERSATION"));

        // Once the logs are heard there's nothing to settle.
        world = NewGame();
        world.SetDevice("h", "SUN_DEVICE_ON_SHIP");
        Assert.Null(Orbit(world, "h"));
        Assert.Equal(DeviceOutcome.ChmmrFreed, world.UseDevice("h", Id("SUN_EFFICIENCY_DEVICE")));
        m = world.MeetingOf("h")!;
        Choose(world, "h", "i_am_savior", "serious_1");
        Assert.True(Said(m.Talk!, "WILL_HELP_ANALYZE_LOGS"));
        Assert.Equal(1, world.Story!.Get("AWARE_OF_SAMATRA"));
        Assert.False(m.Talk!.SettlesWhenDropped);
    }

    [ContentFact]
    public void TheSunDeviceWritesNothingWhileAnotherPlayerTalksToTheChmmr()
    {
        var world = NewGame();
        world.SetDevice("h", "SUN_DEVICE_ON_SHIP");
        world.SetDevice("g", "UMGAH_BROADCASTERS_ON_SHIP");
        Assert.Null(Orbit(world, "h"));
        Assert.Null(Orbit(world, "g"));
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", Id("UMGAH_HYPERWAVE_DEVICE")));
        world.TakeNotices();
        Assert.Equal(DeviceOutcome.Talking, world.UseDevice("h", Id("SUN_EFFICIENCY_DEVICE")));
        Assert.Equal((0, 0), (world.Story!.Get("CHMMR_EMERGING"), world.Story.Get("CHMMR_UNLEASHED")));
        Assert.Null(world.MeetingOf("h"));
        Assert.NotNull(world.Host.Ship.Ip!.Orbit);
        Assert.Contains(world.TakeNotices(), n => n.PlayerId == "h" && n.Event == NoticeEvent.Talking);
    }

    [ContentFact]
    public void AGuestFreeingThemWithThePetAndTheBombAboardIsNotReady()
    {
        // The stage 3c plan's question 9: readiness reads the host answering too, in ChmmrFree as in Intro.
        var world = NewGame();
        world.SetDevice("g", "SUN_DEVICE_ON_SHIP");
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        world.SetDevice("g", "UTWIG_BOMB_ON_SHIP");
        Assert.Null(Orbit(world, "g"));
        Assert.Equal(DeviceOutcome.ChmmrFreed, world.UseDevice("g", Id("SUN_EFFICIENCY_DEVICE")));
        var m = world.MeetingOf("g")!;
        Assert.False(m.Talk!.HostAnswering);
        Choose(world, "g", "i_am_silly", "silly");
        Assert.True(Said(m.Talk, "HAVE_TALKING_PET"));
        Assert.True(Said(m.Talk, "HAVE_BOMB"));
        Assert.True(Said(m.Talk, "RETURN_WHEN_READY"));
        Assert.False(Said(m.Talk, "WE_WILL_IMPROVE_BOMB"));
        Assert.False(Offered(m.Talk, "proceed"));
        Assert.False(Offered(m.Talk, "where_weapon"));   // they see the bomb aboard
        Choose(world, "g", "bye");
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(0, world.Story!.Get("CHMMR_BOMB_STATE"));
        Assert.Equal(1, world.Device("g", "UTWIG_BOMB_ON_SHIP"));
    }

    [ContentFact]
    public void TheSystemsFollowTheStoryAndASaveLoadsWithThem()
    {
        // genchmmr.c and genspa.c make Procyon's world unshielded once the Chmmr are unleashed and Spathiwa
        // shielded once the Spathi shield themselves, on each entry: the world's systems are the story's from the
        // next frame (SystemCatalog.ForStory, reading (ci)), a ship's flight there made again in them, and a save is
        // loaded in its story's.
        var world = NewGame();
        int procyon = Star(world, "CHMMR_DEFINED"), spathi = Star(world, "SPATHI_DEFINED");
        var given = world.Systems!;
        world.PutInSystem("h", procyon);
        var flown = world.Host.Ship.Ip!.System;
        world.Story!.Set("CHMMR_UNLEASHED", 1);
        world.Story.Set("SPATHI_SHIELDED_SELVES", 1);
        Frames(world, 1);
        Assert.Equal(0, world.Systems![procyon].Planets[1].DataIndex & WorldTypes.Shielded);
        Assert.NotEqual(0, world.Systems[spathi].Planets[0].DataIndex & WorldTypes.Shielded);
        Assert.NotEqual(0, given[procyon].Planets[1].DataIndex & WorldTypes.Shielded);   // the catalog given is a new game's still
        Assert.Same(world.Systems, given.ForStory(world.Story.SystemStory));
        Assert.Same(given, world.Systems.ForStory(SystemStoryState.NewGame));
        // A ship already there has its flight made again in the story's system (review round 1), as one coming in.
        Assert.NotSame(flown, world.Host.Ship.Ip!.System);
        Assert.Same(world.Systems[procyon], world.Host.Ship.Ip!.System);
        world.PutInSystem("g", procyon);
        Assert.Same(world.Systems[procyon], world.Find("g")!.Ship.Ip!.System);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), given, TestContent.Shapes);
        Assert.Same(world.Systems, loaded.Systems);
        Assert.Same(loaded.Systems![procyon], loaded.Host.Ship.Ip!.System);
    }

    // ------------------------------------------------------------ their world once freed

    [ContentFact]
    public void TheirWorldOnceFreedStartsTheirTalkAndOnlyTheHostIsReady()
    {
        // genchmmr.c:96: CHMMR_UNLEASHED, GLOBAL_FLAGS_AND_DATA bit 7, InitCommunication with no ships; the ship
        // stays by the world, never in orbit. A guest with both aboard hears "return when ready".
        var world = NewGame();
        Unleashed(world, "g");
        var m = Orbit(world, "g")!;
        Assert.NotNull(m.WorldTalk);
        Assert.Equal((0, 1 << 7), (m.Ships.Count, m.Talk!.OwnFields["GLOBAL_FLAGS_AND_DATA"]));
        Assert.True(Said(m.Talk, "RETURN_WHEN_READY"));
        Assert.False(Said(m.Talk, "YOU_ARE_READY"));
        Assert.Null(world.Find("g")!.Ship.Ip!.Orbit);
        Choose(world, "g", "bye");
        MeetingTests.HearClosing(world, "g");
        Assert.Null(world.MeetingOf("g"));
        Assert.Null(world.Find("g")!.Ship.Ip!.Orbit);
        Frames(world, 2);
        Assert.Equal(0, world.Story!.Get("CHMMR_BOMB_STATE"));
        // The host, with the guest's devices handed over: ready.
        world.SetDevice("g", "TALKING_PET_ON_SHIP", 0);
        world.SetDevice("g", "UTWIG_BOMB_ON_SHIP", 0);
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        world.SetDevice("h", "UTWIG_BOMB_ON_SHIP");
        m = Orbit(world, "h")!;
        Assert.True(m.Talk!.HostAnswering);
        Assert.True(Said(m.Talk, "YOU_ARE_READY"));
        Assert.True(Offered(m.Talk, "proceed"));
    }

    // ------------------------------------------------------------ the bomb ship, with the starbase

    [ContentFact]
    public void ProceedTakesTheHostsFlagshipToTheStarbaseForTheTwoWeeksAndTheCommanderInstallsTheBomb()
    {
        var world = NewGame();
        Unleashed(world, "h");
        var host = world.Host.Ship;
        var date = Today(world);
        Proceed(world);
        // Rebuilt (chmmrc.c, with the starbase): the reserve's fuel, no crew, no minerals, the bomb's ten modules.
        Assert.Equal((1000000u, 0, 0, 1000u), (host.Hold.ResourceUnits, host.Hold.Landers, host.Hold.Crew, host.Flight.Fuel));
        // A guest touching the starbase meanwhile docks at no opening: the bomb's is the host's.
        int sol = Star(world, "SOL_DEFINED");
        world.PutInOrbit("g", sol, GameWorld.EarthPlanet, 1);   // by Luna
        world.VisitStarbase(world.Find("g")!);
        Assert.Null(world.Find("g")!.Ship.Visit);
        // The next frame: taken to Earth's starbase (STARBASE_INNER), its visit begun, the two weeks passing.
        Frames(world, 1);
        Assert.Equal(sol, host.SystemStar);
        Assert.Equal((GameWorld.EarthPlanet, (int?)null), (host.Ip!.InnerPlanet!.Value, host.Ip.Orbit?.Planet));
        Assert.Equal((86, 113), ((int)host.Ip.Screen.X, (int)host.Ip.Screen.Y));
        var visit = host.Visit!;
        Assert.Same(visit, world.Visit);
        Assert.Equal(VisitStep.TimePassing, visit.Step);
        Assert.True(world.StoryPaused);
        Assert.Contains((world.Frame, GameWorld.BombNews.AtStarbase), world.TakeBombNews());
        ThroughTheFade(world, () => visit.Step == VisitStep.TimePassing);
        Assert.Equal(date.Plus(StarbaseVisit.LostDays), Today(world));
        // The allied commander's talk, story, shown to everyone: the bomb (starbas.c), installed as it ends.
        Assert.Equal(VisitStep.StarbaseReady, visit.Step);
        Assert.IsType<StarbaseScript>(visit.Talk!.Script);
        Assert.Same(visit, world.VisitOf("g"));
        Assert.Equal(2, world.Story!.Get("CHMMR_BOMB_STATE"));
        int bye = visit.Talk.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts["starbas"].PhraseNumber("goodbye_commander"));
        Assert.True(world.ChooseReply("h", bye, visit.Round));
        world.Hear();
        Assert.Equal(3, world.Story.Get("CHMMR_BOMB_STATE"));
        Assert.Equal(VisitStep.Menu, visit.Step);
        Assert.False(world.StoryPaused);
        Assert.Contains(world.TakeBombNews(), n => n.News == GameWorld.BombNews.Installed);
        // Nothing more: the bomb's state stays.
        Frames(world, 3);
        Assert.Equal(VisitStep.Menu, visit.Step);
        Assert.Equal(3, world.Story.Get("CHMMR_BOMB_STATE"));
        // Off from the starbase, in flight after the bomb: not held (review round 2).
        world.StarbaseKey("h", MenuKey.Up, out _);
        world.StarbaseKey("h", MenuKey.Select, out _);
        Assert.Null(host.Visit);
        Frames(world, 1);
        var hostScreen = new PlayerSession(SystemGroupTests.Systems.Value, null, "h", TestContent.Shapes.HyperFlagship.Count);
        hostScreen.Observe(world.Snapshot());
        Assert.True(world.Host.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem);
        Assert.False(hostScreen.BombShipHeld);
    }

    [ContentFact]
    public void AfterTheBombTheLocksAndTheFreeLandersAndBaysAreTheFlagshipsAlone()
    {
        // The stage 3c plan's question 9: the host's flagship can't hold landers or change the bomb's slots, and the
        // landers and bays are off sale to it (cost 0); a guest's ship outfits as before, at the starting prices.
        var world = NewGame();
        Unleashed(world, "h");
        Proceed(world);
        Frames(world, 1);
        var visit = world.Host.Ship.Visit!;
        ThroughTheFade(world, () => visit.Step == VisitStep.TimePassing);
        int bye = visit.Talk!.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts["starbas"].PhraseNumber("goodbye_commander"));
        Assert.True(world.ChooseReply("h", bye, visit.Round));
        world.Hear();
        var story = world.Story!;
        Assert.Equal((0, 0), (story.ModuleCost("PLANET_LANDER"), story.ModuleCost("STORAGE_BAY")));
        // The host's flagship: no lander, no module in the bomb's slots; one past them.
        Assert.False(world.Outfit("h", new Install(SlotKind.Lander, 0, ShipModules.PlanetLander)));
        Assert.False(world.Outfit("h", new Install(SlotKind.Module, 12, ShipModules.StorageBay)));   // off sale
        Assert.False(world.Outfit("h", new Install(SlotKind.Module, 0, ShipModules.CrewPod)));
        Assert.False(world.Outfit("h", new Remove(SlotKind.Module, 0)));
        Assert.True(world.Outfit("h", new Install(SlotKind.Module, 12, ShipModules.CrewPod)));
        // A guest's ship, docked: a lander and a bay at their starting prices.
        var guest = world.Find("g")!;
        world.PutInOrbit("g", Star(world, "SOL_DEFINED"), GameWorld.EarthPlanet, 1);
        world.VisitStarbase(guest);
        Assert.True(guest.Ship.Visit!.AtMenu);
        guest.Ship.Hold.ResourceUnits = 10000;
        int lander = Rules.ModuleCost["PLANET_LANDER"] * Rules.ModuleCostScale;
        int bay = Rules.ModuleCost["STORAGE_BAY"] * Rules.ModuleCostScale;
        Assert.True(lander > 0 && bay > 0);
        int landers = guest.Ship.Hold.Landers;
        Assert.True(world.Outfit("g", new Install(SlotKind.Lander, landers, ShipModules.PlanetLander)));
        Assert.Equal((landers + 1, 10000u - (uint)lander), (guest.Ship.Hold.Landers, guest.Ship.Hold.ResourceUnits));
        int empty = guest.Ship.Modules.ModuleSlots.ToList().FindIndex(s => s == ShipModules.EmptyModule);
        Assert.True(empty >= 0);
        Assert.True(world.Outfit("g", new Install(SlotKind.Module, empty, ShipModules.StorageBay)));
        Assert.Equal(10000u - (uint)lander - (uint)bay, guest.Ship.Hold.ResourceUnits);
        // The starbase's screens: the bomb's state (its slots, UNLIMITED) and prices as each ship has them.
        Assert.Equal((3, 1), (Outfitting.BombStateFor(story, ShipKind.Flagship), Outfitting.BombStateFor(story, ShipKind.Escort)));
        Assert.Equal((0, Rules.ModuleCost["PLANET_LANDER"]),
            (Outfitting.CostFor(story, ShipKind.Flagship, "PLANET_LANDER"), Outfitting.CostFor(story, ShipKind.Escort, "PLANET_LANDER")));
        Assert.Equal(story.ModuleCost("CREW_POD"), Outfitting.CostFor(story, ShipKind.Escort, "CREW_POD"));
    }

    [ContentFact]
    public void ASaveBeforeTheBombIsInstalledTakesTheShipThereAgainOnLoading()
    {
        // A save during the bomb's opening is of the game without it (CHMMR_BOMB_STATE 2, the ship rebuilt): loaded,
        // the bomb ship is taken to the starbase again and its two weeks pass, as UQM's can't be saved meanwhile.
        var world = NewGame();
        Unleashed(world, "h");
        Proceed(world);
        Frames(world, 1);
        Assert.Equal(VisitStep.TimePassing, world.Host.Ship.Visit!.Step);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        loaded.TalkLibrary = world.TalkLibrary;
        loaded.DialogueLocks = DialogueLocks.Load(DataDir);
        Assert.Equal(2, loaded.Story!.Get("CHMMR_BOMB_STATE"));
        Assert.Null(loaded.Visit);
        Assert.Equal(1000000u, loaded.Host.Ship.Hold.ResourceUnits);
        loaded.Clock.FramesIntoDay = -100000;
        loaded.Clock.FramesIntoRoll = -100000;
        Assert.Equal(JoinResult.Rejoined, loaded.Join("h", "Host"));
        Frames(loaded, 1);
        Assert.Equal(VisitStep.TimePassing, loaded.Host.Ship.Visit!.Step);
        Assert.Same(loaded.Host.Ship.Visit, loaded.Visit);
        Assert.Equal(Star(loaded, "SOL_DEFINED"), loaded.Host.Ship.SystemStar);
    }

    [ContentFact]
    public void SolsGroupsAreGoneOnceTheBombIsInstalled()
    {
        // GenerateSol_reinitNpcs with CHMMR_BOMB_STATE 3: no groups as the game comes back into Sol.
        var world = NewGame();
        world.EncounterRaces = Rules.Races.ToHashSet();
        Unleashed(world, "h");
        Proceed(world);
        Frames(world, 1);
        var visit = world.Host.Ship.Visit!;
        int sol = Star(world, "SOL_DEFINED");
        world.PutInSystem("g", sol);
        world.AddEncounterNear("g", Rules.RaceIndex("SPATHI_SHIP"), 1);
        var d = world.SystemGroups!.Systems[sol];
        Assert.Contains(d.Groups, g => g.Race == Rules.RaceIndex("SPATHI_SHIP"));
        ThroughTheFade(world, () => visit.Step == VisitStep.TimePassing);
        int bye = visit.Talk!.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts["starbas"].PhraseNumber("goodbye_commander"));
        Assert.True(world.ChooseReply("h", bye, visit.Round));
        world.Hear();
        Assert.Equal(3, world.Story!.Get("CHMMR_BOMB_STATE"));
        Assert.Empty(d.Groups);
    }

    [ContentFact]
    public void AfterTheBombSolsGroupsAreGoneAsAMeetingThereEnds()
    {
        // GenerateSol_reinitNpcs as the game comes back from a meeting in Sol: with CHMMR_BOMB_STATE 3 no group is
        // left (no probe check), before it the default reinit (the groups stay). The same once the probe is dead
        // and Sol has no defined group (d.Defined null: UQM clears by the star's generator, audit finding F15).
        foreach (var (bomb, probeDead) in new[] { (2, false), (3, false), (2, true), (3, true) })
        {
            var world = NewGame();
            world.EncounterRaces = Rules.Races.ToHashSet();
            int sol = Star(world, "SOL_DEFINED");
            world.PutInHyperspace("h");   // out of Sol (where a new game starts it), so the system can be made afresh
            world.PutInSystem("g", sol);
            var sg = world.SystemGroups!;
            if (probeDead)
            {
                // The drone dead, Sol made afresh: DefaultInit finds no defined group and draws random ones.
                Frames(world, 1);
                foreach (var ships in sg.Defined["SOL_DEFINED"])
                    ships.Kill();
                Remake(world, sol);
            }
            // Set now: at 2, frames would have the bomb ship's visit pause the game (StepBomb).
            world.Story!.Set("CHMMR_BOMB_STATE", bomb);
            world.AddEncounterNear("g", Rules.RaceIndex("SPATHI_SHIP"), 1);
            world.AddEncounterNear("g", Rules.RaceIndex("SPATHI_SHIP"), 2);
            var d = sg.Systems[sol];
            Assert.Equal(probeDead ? null : "SOL_DEFINED", d.Defined);
            int before = d.Groups.Count;
            Assert.True(before >= 2);
            sg.EndMeeting(d, d.Groups[^1], null, -1, world.Story);
            Assert.Equal(bomb == 3 ? 0 : before, d.Groups.Count);
            if (probeDead && bomb == 3)
            {
                // The random draw's ships are dead with them: Sol made afresh within its week brings none back.
                Assert.All(d.RandomGroups!, g => Assert.Empty(g.Ships));
                Remake(world, sol);
                Assert.Empty(sg.Systems[sol].Groups);
            }
        }
    }

    // Everyone out of the system, then "g" back: its groups made afresh.
    private static void Remake(GameWorld world, int star)
    {
        foreach (var id in world.SystemGroups!.Systems[star].Present.ToList())
            world.PutInHyperspace(id);
        Frames(world, 1);
        Assert.False(world.SystemGroups.Systems.ContainsKey(star) && world.SystemGroups.Systems[star].Present.Count > 0);
        world.PutInSystem("g", star);
        Frames(world, 1);
    }

    [ContentFact]
    public void AfterTheBombAGuestsMineralSaleShowsItsOwnResourceUnits()
    {
        // sis.c's status message says UNLIMITED from CHMMR_BOMB_STATE 2: the bomb ship's (the host's) alone.
        var world = NewGame();
        world.Story!.Set("CHMMR_BOMB_STATE", 3);
        int sol = Star(world, "SOL_DEFINED");
        foreach (var (id, state) in new[] { ("g", 1), ("h", 3) })
        {
            var p = world.Find(id)!;
            world.PutInOrbit(id, sol, GameWorld.EarthPlanet, 1);
            world.VisitStarbase(p);
            Assert.True(p.Ship.Visit!.AtMenu);
            p.Ship.Hold.LanderLeaves();
            p.Ship.Hold.LanderReturns(p.Ship.Hold.LanderOut!.Value.Crew, new[] { 0, 0, 0, 0, 0, 0, 10, 0 }, 0);
            Assert.Equal(GameWorld.CommanderTalk.Started, world.TalkToCommander(id, out _));
            var talk = p.Ship.Visit.Talk!;
            int sell = talk.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts["starbas"].PhraseNumber("have_minerals"));
            Assert.True(world.ChooseReply(id, sell));
            Assert.Equal(state, world.TalkFor(id)!.Sale!.BombState);
            int bye = talk.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts["starbas"].PhraseNumber("goodbye_commander"));
            Assert.True(world.ChooseReply(id, bye));
            world.Hear();
        }
    }

    [Fact]
    public void AClientsSystemsFollowTheStoryItIsSent()
    {
        // The client's screens and orbit menu draw the systems as the host's story makes them (PlayerSession.SystemsNow).
        var story = StoryState.NewGame(Rules, new GameClock(2155, 2, 17));
        Assert.Equal(SystemStoryState.NewGame, SystemStoryState.Of(StorySnapshot.Of(story), Rules.Table));
        story.Set("CHMMR_UNLEASHED", 1);
        Assert.Equal(new SystemStoryState(ChmmrUnleashed: true), SystemStoryState.Of(StorySnapshot.Of(story), Rules.Table));
        story.Set("SPATHI_SHIELDED_SELVES", 1);
        Assert.Equal(story.SystemStory, SystemStoryState.Of(StorySnapshot.Of(story), Rules.Table));
        Assert.Equal(SystemStoryState.NewGame, SystemStoryState.Of(null, Rules.Table));
    }

    // ------------------------------------------------------------ the bomb ship, without the starbase

    [ContentFact]
    public void WithoutTheStarbaseTheShipIsTakenToEarthTheDaysPassAndTheBombIsInstalledWhatNoLongerFitsLeftBehind()
    {
        // 'Beating the game differently': the layout moved to the back, the bomb's ten modules over the first
        // ten slots. Sixteen modules: those in slots 0 to 9 (four storage bays, three crew pods, three fuel
        // tanks) are lost, and the crew, fuel and minerals they held are cut to what the rest hold (reading
        // (ch): UQM's keeps them past full). Then InstallBombAtEarth: by Earth, the 14 days a story pause with
        // no talk, the bomb installed (CHMMR_BOMB_STATE 3) as it ends. The save takes the ship as it is.
        var world = NewGame(starbase: false);
        Unleashed(world, "h");
        var host = world.Host.Ship;
        byte[] layout =
        {
            ShipModules.StorageBay, ShipModules.StorageBay, ShipModules.StorageBay, ShipModules.StorageBay,
            ShipModules.CrewPod, ShipModules.CrewPod, ShipModules.CrewPod,
            ShipModules.FuelTank, ShipModules.FuelTank, ShipModules.FuelTank,
            ShipModules.StorageBay, ShipModules.StorageBay, ShipModules.CrewPod, ShipModules.CrewPod,
            ShipModules.FuelTank, ShipModules.FuelTank,
        };
        for (int i = 0; i < layout.Length; ++i)
            host.Modules.SetModule(i, layout[i]);
        host.Refit();
        host.Hold.Restore(host.Hold.Save() with
        {
            Crew = host.Hold.CrewCapacity, Minerals = new[] { 400, 400, 400, 400, 400, 400, 400, 200 },
        });
        host.Flight.Fuel = host.Flight.FuelCapacity;
        Assert.Equal((3000, 3000), (host.Hold.MineralMass, host.Hold.StorageCapacity));
        var date = Today(world);
        Proceed(world);
        // The rebuild: modules 10 to 15 kept; what no longer fits cut, the commonest minerals first.
        Assert.Equal(layout[10..], host.Modules.ModuleSlots.Skip(10).ToArray());
        Assert.Equal((1000, 0), (host.Hold.StorageCapacity, host.Hold.MineralMass - 1000));
        Assert.Equal(new[] { 0, 0, 0, 0, 0, 400, 400, 200 }, host.Hold.Minerals);
        Assert.Equal(host.Hold.CrewCapacity, host.Hold.Crew);
        Assert.True(host.Hold.Crew < 5 * 50);
        Assert.Equal(host.Flight.FuelCapacity, host.Flight.Fuel);
        Assert.Equal(Fuel.TankCapacity(2), host.Flight.Fuel);
        // The next frame: by Earth (EARTH_INNER), the 14 days passing, everyone held.
        Frames(world, 1);
        Assert.Equal(Star(world, "SOL_DEFINED"), host.SystemStar);
        Assert.Equal((121, 113), ((int)host.Ip!.Screen.X, (int)host.Ip.Screen.Y));
        Assert.Equal(GameWorld.EarthPlanet, host.Ip.InnerPlanet);
        Assert.Null(host.Ip.Orbit);
        Assert.Null(host.Visit);
        var pause = world.Pause!;
        Assert.Equal((VisitStep.TimePassing, 14), (pause.Step, pause.Skip!.Days));
        Assert.Contains(world.TakeBombNews(), n => n.News == GameWorld.BombNews.AtEarth);
        // A save meanwhile is of the bomb not yet installed, the ship rebuilt: it loads.
        var during = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal(2, during.Story!.Get("CHMMR_BOMB_STATE"));
        ThroughTheFade(world, () => world.StoryPaused);
        Assert.Equal(date.Plus(StarbaseVisit.LostDays), Today(world));
        Assert.Equal(3, world.Story!.Get("CHMMR_BOMB_STATE"));
        Assert.Null(world.Pause);
        Assert.Contains(world.TakeBombNews(), n => n.News == GameWorld.BombNews.Installed);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal((3, 1000), (loaded.Story!.Get("CHMMR_BOMB_STATE"), loaded.Host.Ship.Hold.MineralMass));
        Frames(world, 3);
        Assert.Null(world.Pause);   // once
    }

    // Audit finding F19: a guest docked at the starbase who talks to the commander while the bomb waits
    // (CHMMR_BOMB_STATE 2): the talk isn't story (its effects told as any menu talk's), and the guest neither hears
    // nor uses up the bomb ship's bulletin ("this work is now complete"), the host's flagship's.
    [ContentFact]
    public void AGuestTalkingToTheCommanderWhileTheBombWaitsHearsNoBombNews()
    {
        var world = NewGame();
        var story = world.Story!;
        var guest = world.Find("g")!;
        world.PutInOrbit("g", Star(world, "SOL_DEFINED"), GameWorld.EarthPlanet, 1);
        world.VisitStarbase(guest);
        var visit = guest.Ship.Visit!;
        Assert.True(visit.AtMenu);
        story.Set("CHMMR_BOMB_STATE", 2);
        Assert.Equal(GameWorld.CommanderTalk.Started, world.TalkToCommander("g", out _));
        Assert.False(visit.Story);
        var talk = visit.Talk!;
        Assert.False(Said(talk, "STARBASE_BULLETIN_19"));
        Assert.Equal(0u, ((StarbaseScript)talk.Script).GivenBulletins & 1u << 18);
    }

    [ContentFact]
    public void TheBombShipIsHeldByTheStarbaseWhileAnotherPlayerTalksToTheCommander()
    {
        // The bomb ship is moved at once, as UQM's "proceed" moves it, and held in the Chmmr's hands (no keys, no
        // group meets it, no device) while its visit waits for another player's talk with the commander; then the
        // visit begins (review round 1: it flew, met and fought meanwhile, with no crew).
        var world = NewGame();
        world.EncounterRaces = Rules.Races.ToHashSet();
        Unleashed(world, "h");
        var guest = world.Find("g")!;
        int sol = Star(world, "SOL_DEFINED");
        world.PutInOrbit("g", sol, GameWorld.EarthPlanet, 1);
        world.VisitStarbase(guest);
        Assert.True(guest.Ship.Visit!.AtMenu);
        Assert.Equal(GameWorld.CommanderTalk.Started, world.TalkToCommander("g", out _));
        // At the Chmmr's closing lines (CHMMR_BOMB_STATE 2 already, no pause) the ship is in its talk: not held yet.
        var hostScreen = new PlayerSession(SystemGroupTests.Systems.Value, null, "h", TestContent.Shapes.HyperFlagship.Count);
        var m = Orbit(world, "h")!;
        Choose(world, "h", "proceed");
        Assert.Equal(MeetingStep.Closing, m.Step);
        hostScreen.Observe(world.Snapshot());
        Assert.Equal((2, Activity.Talk), (world.Story!.Get("CHMMR_BOMB_STATE"), hostScreen.Me!.Activity));
        Assert.False(hostScreen.BombShipHeld);
        MeetingTests.HearClosing(world, "h");
        Frames(world, 1);
        var host = world.Host.Ship;
        Assert.Equal(sol, host.SystemStar);
        Assert.Equal((86, 113), ((int)host.Ip!.Screen.X, (int)host.Ip.Screen.Y));
        Assert.Null(host.Visit);
        Assert.True(world.BombShipHeld(world.Host));
        // No keys: it doesn't move; no group meets it; no device is used aboard.
        var at = host.Ip.Location;
        int spathi = Rules.RaceIndex("SPATHI_SHIP");
        Assert.False(world.MayMeetOrRescue(world.Host, spathi));   // a group touching it passes through
        Assert.True(world.MayMeetOrRescue(guest, spathi));
        for (int i = 0; i < 200; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, p.IsHost ? ShipInput.Thrust | ShipInput.Left : ShipInput.None);
            world.Step();
        }
        Assert.Equal(at, host.Ip.Location);
        Assert.Equal(DeviceOutcome.NotNow, world.UseDevice("h", Id("TALKING_PET_DEVICE")));
        // Nothing goes to or from it (review round 2).
        var none = new int[ShipHold.Categories];
        guest.Ship.Hold.ResourceUnits = 100;
        Assert.Equal(TradeRefusal.BombShipHeld, world.Give(new Gift("h", "g", 10, none, 0)));
        Assert.Equal(TradeRefusal.BombShipHeld, world.Give(new Gift("g", "h", 10, none, 0)));
        Assert.Equal(TradeRefusal.BombShipHeld, world.Give(new Gift("h", "g", 0, none, 0, Device: Id("TALKING_PET_DEVICE"))));
        Assert.Equal(1, world.Device("h", "TALKING_PET_ON_SHIP"));
        Assert.Equal("The Chmmr hold the flagship at the starbase: nothing goes to or from it.", Gift.Why(TradeRefusal.BombShipHeld));
        // Its player's screen says so (review round 2): the host's client, from the snapshot.
        hostScreen.Observe(world.Snapshot());
        Assert.True(hostScreen.BombShipHeld);
        Assert.Contains(PlayerSession.BombShipHeldLine, hostScreen.StatusLines());
        Assert.Contains(PlayerSession.BombShipHeldLine, hostScreen.MessageLines());
        // Not while another story pause holds everyone (review round 3): its screen shows the pause.
        var other = world.StartStoryPause(guest, "a test's skip", 1)!;
        Frames(world, 1);
        hostScreen.Observe(world.Snapshot());
        Assert.True(hostScreen.StoryPaused);
        Assert.Equal(Activity.InnerSystem, hostScreen.Me!.Activity);
        Assert.False(hostScreen.BombShipHeld);
        ThroughTheFade(world, () => world.Pause == other);
        Assert.True(world.BombShipHeld(world.Host));
        hostScreen.Observe(world.Snapshot());
        Assert.True(hostScreen.BombShipHeld);
        // Another player flying in Sol meanwhile isn't held.
        Assert.Equal(JoinResult.Joined, world.Join("g2", "g2"));
        world.UndockShown("g2");
        world.PutInSystem("g2", sol);
        var g2Screen = new PlayerSession(SystemGroupTests.Systems.Value, null, "g2", TestContent.Shapes.HyperFlagship.Count);
        g2Screen.Observe(world.Snapshot());
        Assert.True(world.Find("g2")!.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem);
        Assert.False(g2Screen.BombShipHeld);
        Assert.Equal(2, world.Story!.Get("CHMMR_BOMB_STATE"));
        // His talk with the guest installs nothing: the bomb is the bomb ship's.
        var talk = guest.Ship.Visit!.Talk!;
        int bye = talk.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts["starbas"].PhraseNumber("goodbye_commander"));
        Assert.True(world.ChooseReply("g", bye));
        world.Hear();
        Assert.Equal((VisitStep.Menu, 2), (guest.Ship.Visit!.Step, world.Story.Get("CHMMR_BOMB_STATE")));
        Frames(world, 1);
        Assert.Equal(VisitStep.TimePassing, host.Visit!.Step);
        Assert.False(world.BombShipHeld(world.Host));
        hostScreen.Observe(world.Snapshot());
        Assert.False(hostScreen.BombShipHeld);
        Assert.DoesNotContain(PlayerSession.BombShipHeldLine, hostScreen.StatusLines());
    }

    [ContentFact]
    public void TheHostFreeingThemReadyProceedsAndIsTakenToTheStarbase()
    {
        // The Sun Device's talk (ChmmrFree) with the Pet and the bomb aboard the host's ship: ready, "proceed", the
        // rebuild, then the move and the visit's two weeks, the Chmmr's lock let go.
        var world = NewGame();
        world.SetDevice("h", "SUN_DEVICE_ON_SHIP");
        world.SetDevice("h", "TALKING_PET_ON_SHIP");
        world.SetDevice("h", "UTWIG_BOMB_ON_SHIP");
        Assert.Null(Orbit(world, "h"));
        Assert.Equal(DeviceOutcome.ChmmrFreed, world.UseDevice("h", Id("SUN_EFFICIENCY_DEVICE")));
        var m = world.MeetingOf("h")!;
        Assert.True(m.SunDevice);
        Choose(world, "h", "i_am_silly", "silly");
        Assert.True(Said(m.Talk!, "HAVE_BOMB"));
        Assert.True(Said(m.Talk!, "WE_WILL_IMPROVE_BOMB"));
        Choose(world, "h", "proceed");
        Assert.Equal(2, world.Story!.Get("CHMMR_BOMB_STATE"));
        MeetingTests.HearClosing(world, "h");
        Assert.Null(world.DialogueLocks!.Holder("CHMMR_CONVERSATION"));
        Frames(world, 1);
        var host = world.Host.Ship;
        Assert.Equal((Star(world, "SOL_DEFINED"), VisitStep.TimePassing, 1000000u),
            (host.SystemStar!.Value, host.Visit!.Step, host.Hold.ResourceUnits));
        Assert.Equal(0, world.Device("h", "UTWIG_BOMB_ON_SHIP"));
    }

    [ContentFact]
    public void TheKohrAhsEndDuringTheBombsDaysTakesOver()
    {
        // Without the starbase: the genocide's last race killed during the 14 days (KOHR_AH_KILLED_ALL) stops the
        // bomb's pause there; its Then never runs (the bomb not installed), and the game's end takes over.
        var world = NewGame(starbase: false);
        Unleashed(world, "h");
        Proceed(world);
        world.DayForTests = () =>
        {
            if (world.Story!.Get("KOHR_AH_KILLED_ALL") == 0)
                world.Story.Set("KOHR_AH_KILLED_ALL", 1);
        };
        Frames(world, 1);
        var pause = world.Pause!;
        Assert.Equal("the Chmmr install the bomb", pause.What);
        ThroughTheFade(world, () => world.Pause == pause);
        Assert.True(world.KohrAhVictorious);
        Assert.NotSame(pause, world.Pause);
        Assert.True(world.Pause!.TakesOver);
        Frames(world, 5);
        Assert.Equal(2, world.Story!.Get("CHMMR_BOMB_STATE"));
        Assert.DoesNotContain(world.TakeBombNews(), n => n.News == GameWorld.BombNews.Installed);
    }

    [ContentFact]
    public void AShipAlreadyInASystemFollowsTheStoryAsItsClientDoes()
    {
        // Spathiwa shielded while a guest's ship waits in the Spathi's system, its player away (the shield event's gate
        // counts only players here): its flight is made again in the story's system, so the host refuses the landing
        // its client's orbit menu shows shielded (review round 1).
        var net = NewNet();
        var world = net.World;
        int kahr = Star(world, "SPATHI_DEFINED");
        world.PutInSystem("g", kahr);
        Frame(net);
        world.Leave("g");
        world.Story!.Set("SPATHI_SHIELDED_SELVES", 1);
        Frame(net);
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        Assert.Equal(kahr, world.Find("g")!.Ship.SystemStar);
        Assert.Same(world.Systems![kahr], world.Find("g")!.Ship.Ip!.System);
        world.PutInOrbit("g", kahr, 0);
        Assert.Null(world.Find("g")!.Ship.Ip!.OrbitData!.Nodes);
        Assert.Equal(DispatchRefusal.Shielded, world.Dispatch("g", 100, 100));
        for (int i = 0; i < 3; ++i)
            Frame(net);
        Assert.True(net.Guest.OrbitMenu!.Shielded);
    }

    [ContentFact]
    public void AStartOptionsStoryIsTheSystemsAtOnce()
    {
        // --start-state then --start-orbit (or a ship coming into a system) with no frame between: the orbit and
        // the system are the story's (review round 1).
        var world = NewGame();
        int kahr = Star(world, "SPATHI_DEFINED");
        world.Story!.Set("SPATHI_SHIELDED_SELVES", 1);
        world.PutInOrbit("h", kahr, 0);
        Assert.Null(world.Host.Ship.Ip!.OrbitData!.Nodes);
        Assert.Equal(DispatchRefusal.Shielded, world.Dispatch("h", 100, 100));
        world = NewGame();
        world.Story!.Set("SPATHI_SHIELDED_SELVES", 1);
        world.PutInSystem("g", kahr);
        Assert.NotEqual(0, world.Find("g")!.Ship.Ip!.System.Planets[0].DataIndex & WorldTypes.Shielded);
        // A ship already in the system as the story changes, put in orbit with no frame between (review round 2).
        world = NewGame();
        world.PutInSystem("h", kahr);
        world.Story!.Set("SPATHI_SHIELDED_SELVES", 1);
        world.PutInOrbit("h", kahr, 0);
        Assert.Null(world.Host.Ship.Ip!.OrbitData!.Nodes);
        Assert.Equal(DispatchRefusal.Shielded, world.Dispatch("h", 100, 100));
    }

    [ContentFact]
    public void AShipWithItsLanderOutAsTheStoryChangesFollowsItOnceTheLanderIsBack()
    {
        // A guest's lander down on Procyon's first planet as the Chmmr are freed: its flight is kept while the lander
        // is out, then made again in the story's system once it's back (review round 2: it was kept for good).
        var world = NewGame();
        int procyon = Star(world, "CHMMR_DEFINED");
        world.PutInOrbit("g", procyon, 0);
        StoryPickupsTests.Land(world, "g", 100, 100);
        var g = world.Find("g")!.Ship;
        var old = g.Ip!.System;
        world.Story!.Set("CHMMR_UNLEASHED", 1);
        Frames(world, 1);
        Assert.Same(old, g.Ip!.System);
        for (int i = 0; i < 600 && (g.Lander is not null || g.Hold.LanderOut is not null); ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, p.Id == "g" ? ShipInput.TakeOff : ShipInput.None);
            world.Step();
        }
        Assert.Null(g.Hold.LanderOut);
        Frames(world, 1);
        Assert.Same(world.Systems![procyon], g.Ip!.System);
        Assert.Equal(0, g.Ip.System.Planets[1].DataIndex & WorldTypes.Shielded);
        Assert.Equal(((int, int?)?)(0, null), g.Ip.Orbit);   // still in orbit of the world that didn't change
    }

    [ContentFact]
    public void AShipInOrbitOfTheirWorldAsTheyreFreedLeavesItAndDoesntFreeThemAgain()
    {
        // The host frees them while a guest is in orbit of their world: the guest, handed the Sun Device before its
        // flight follows the story, gets a plain flash (they aren't freed twice, CHMMR_EMERGING not set again); at the
        // next frame its flight is made again in the story's system and it's out of orbit, by the world.
        var world = NewGame();
        world.SetDevice("h", "SUN_DEVICE_ON_SHIP");
        Assert.Null(Orbit(world, "h"));
        Assert.Null(Orbit(world, "g"));
        Assert.Equal(DeviceOutcome.ChmmrFreed, world.UseDevice("h", Id("SUN_EFFICIENCY_DEVICE")));
        Choose(world, "h", "i_am_silly", "silly");
        Assert.Equal((0, 1), (world.Story!.Get("CHMMR_EMERGING"), world.Story.Get("CHMMR_UNLEASHED")));
        world.SetDevice("h", "SUN_DEVICE_ON_SHIP", 0);
        world.SetDevice("g", "SUN_DEVICE_ON_SHIP");
        Assert.Equal(DeviceOutcome.Flash, world.UseDevice("g", Id("SUN_EFFICIENCY_DEVICE")));
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal(0, world.Story.Get("CHMMR_EMERGING"));
        Frames(world, 1);
        var g = world.Find("g")!.Ship;
        Assert.Null(g.Ip!.Orbit);
        Assert.Equal(1, g.Ip.InnerPlanet);
        Assert.Same(world.Systems![Star(world, "CHMMR_DEFINED")], g.Ip.System);
    }

    [ContentFact]
    public void AGuestsBuyLineAfterTheBombIsItsOwnPrice()
    {
        // The starbase's buy line on a guest's client: a lander at its starting price, as the host charges it, not
        // the Chmmr's 0 (review round 1).
        var net = NewNet();
        var world = net.World;
        var story = world.Story!;
        story.Set("CHMMR_BOMB_STATE", 3);
        story.SetModuleCost("PLANET_LANDER", 0);
        story.SetModuleCost("STORAGE_BAY", 0);
        var guest = world.Find("g")!;
        world.PutInOrbit("g", Star(world, "SOL_DEFINED"), GameWorld.EarthPlanet, 1);
        world.VisitStarbase(guest);
        Assert.True(guest.Ship.Visit!.AtMenu);
        foreach (var key in new[] { MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Select, MenuKey.Down })
            world.StarbaseKey("g", key, out _);
        for (int i = 0; i < guest.Ship.Hold.Landers; ++i)
            world.StarbaseKey("g", MenuKey.Right, out _);
        world.StarbaseKey("g", MenuKey.Select, out _);
        var view = world.StarbaseFor("g")!;
        Assert.Equal(ShipModules.PlanetLander, view.OutfitState);
        Frame(net);
        net.Guest.ShowStarbase(view);
        int price = Rules.ModuleCost["PLANET_LANDER"] * Rules.ModuleCostScale;
        Assert.Contains(net.Guest.StatusLines(), l => l.StartsWith("Buy: ", StringComparison.Ordinal) && l.Contains($", {price} RU"));
    }

    [Fact]
    public void AClientShowsTheChmmrFreedFlashAndTheLocksWords()
    {
        // PlayerSession.DeviceUsed: the Sun Device at the Chmmr's world flashes like any, with no words.
        var session = new PlayerSession(SystemGroupTests.Systems.Value, null, "g", TestContent.Shapes.HyperFlagship.Count);
        Assert.Null(session.Flash);
        session.DeviceUsed(DeviceOutcome.ChmmrFreed);
        Assert.NotNull(session.Flash);
        Assert.Equal("", session.FlightMessage);
        Assert.Equal("", PlayerSession.DeviceMessage(DeviceOutcome.ChmmrFreed));
        Assert.Equal("Another player is talking to them.", PlayerSession.DeviceMessage(DeviceOutcome.Talking));
    }
}
