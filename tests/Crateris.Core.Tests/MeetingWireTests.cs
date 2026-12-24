// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;
using static Crateris.Core.Tests.MeetingTests;

namespace Crateris.Core.Tests;

/// <summary>
/// Groups of alien ships and meetings with them on the wire
/// (docs/plans/stage-3b.md, item 10): each player sent the groups it sees
/// in its snapshots, as deltas; a guest's meeting sent to it (the encounter
/// screen's state), its choice sent back, the meeting's talk and its
/// closing lines (the drone's message) sent as a talk's, its replies back;
/// the battle-won screen's tally told those it's for; the protocol's version.
/// </summary>
[Trait("Topic", "world")]
public class MeetingWireTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private const int SolStar = 82, Earth = 2;

    // A host session with two guests (peers 1 and 2) in hyperspace, the
    // host at (5800, 6100) and each guest 600 units further east, every
    // race's groups kept, no day nor roll, the battles' content and the
    // dialogue locks; each race's talk the test's (MeetingTests.TestTalk:
    // a line, one reply, then its end), the last made kept.
    private sealed class Game
    {
        public required HostSession Host;
        public readonly List<TestScript> Made = new();
        public Segue Init = Segue.Hostile, End = Segue.Peace;
        public readonly List<string> Log = new();
        // A race's talk of the test's own (by race id), instead of TestTalk's.
        public readonly Dictionary<string, Func<uint, Talk>> Own = new();
        public GameWorld World => Host.World;
    }

    private static Game NewGame(int guests = 2, bool testTalks = true)
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "h", "Host", systems, TestContent.Shapes).Alone();
        var game = new Game { Host = host };
        host.Logged += game.Log.Add;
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
        if (testTalks)
        {
            world.EncounterRaces = world.Story.Rules.Races.ToHashSet();
            world.MeetingTalks = (_, race, seed) =>
            {
                if (game.Own.TryGetValue(world.Story!.Rules.Races[race], out var own))
                    return own(seed);
                var (talk, script) = TestTalk(world.Story!, game.Init, game.End, seed);
                game.Made.Add(script);
                return talk;
            };
        }
        short x = 5800;
        foreach (var p in world.Players)
        {
            p.Ship.Flight.PlaceAtUniverse(x, 6100);
            p.Ship.Flight.Stop();
            p.Ship.Flight.StarJustLeft = null;
            x += 600;
        }
        return game;
    }

    // MeetingTests.TestTalk with voice clips, as the content's lines have
    // (a line without one is spliced into the one before).
    private static (Talk Talk, TestScript Script) TestTalk(Story.StoryState story, Segue init, Segue end, uint seed, int colorMaps = 2)
    {
        var plain = ConversationScripts.Load(DataDir)["comandr"].Description with { Ambient = Array.Empty<CommAnimation>() };
        var phrases = new ConversationScript("probe", "init_probe_comm", plain, new[] { "HELLO", "BYE", "ask" });
        var lines = Content.Conversation.Parse("#(HELLO) hello.ogg\nHello\n#(BYE) bye.ogg\nBye\n#(ask)\nWhat?\n"u8);
        var script = new TestScript(phrases, init, end);
        var talk = new Talk(script, plain, lines, colorMaps, story, new Dictionary<string, int>(),
            new TalkTests.TestShip { Crew = 10, CrewCapacity = 50, Fuel = 100, FuelCapacity = 6000, Landers = 1 },
            new GameClock(2155, 2, 17), seed, _ => true);
        return (talk, script);
    }

    // A talk offering a set of replies again and again (sets of them), then over in peace.
    private sealed class RepeatScript : CommScript
    {
        private int _left;

        public RepeatScript(ConversationScript phrases, int sets) : base(phrases) => _left = sets;

        protected internal override void Init() => T.SetSegue(Segue.Peace);

        protected internal override void Intro() => Again(0);

        private void Again(int r)
        {
            if (_left-- > 0)
            {
                NPCPhrase("HELLO");
                Response("ask", Again);
            }
            else
                NPCPhrase("BYE");
        }
    }

    private static Talk RepeatTalk(Story.StoryState story, int sets, uint seed)
    {
        var plain = ConversationScripts.Load(DataDir)["comandr"].Description with { Ambient = Array.Empty<CommAnimation>() };
        var phrases = new ConversationScript("probe", "init_probe_comm", plain, new[] { "HELLO", "BYE", "ask" });
        var lines = Content.Conversation.Parse("#(HELLO) hello.ogg\nHello\n#(BYE) bye.ogg\nBye\n#(ask)\nWhat?\n"u8);
        return new Talk(new RepeatScript(phrases, sets), plain, lines, 2, story, new Dictionary<string, int>(),
            new TalkTests.TestShip { Crew = 10, CrewCapacity = 50, Fuel = 100, FuelCapacity = 6000, Landers = 1 },
            new GameClock(2155, 2, 17), seed, _ => true);
    }

    // Every set of replies a meeting's talk has offered, by its number in the game.
    private static IEnumerable<int> Sets(Meeting m) => Enumerable.Range(0, m.Talk!.Offers).Select(i => m.Talk.RoundOf(i, m.FirstRound));

    // Audit finding F67: a negative colour map index wraps as UQM's COUNT does, never below 0, and the talk screen
    // sends its colour map and a fade's numbers within what the client takes.
    [Fact]
    public void AColourMapIsNeverNegativeAndTheScreenSendsWhatTheClientTakes()
    {
        var clock = new GameClock(2155, 2, 17);
        // Cut to UQM's 16-bit COUNT, then wrapped: with 7 maps -1 is 65535 % 7, 1 (not 2^32 - 1's 3), 65536 is 0.
        var (talk, _) = TestTalk(Story.StoryState.NewGame(Story.StoryRules.Load(DataDir), clock), Segue.Peace, Segue.Peace, 1, colorMaps: 7);
        talk.SetColorMap(-1);
        Assert.Equal(1, talk.ColorMap);
        talk.SetColorMap(65536);
        Assert.Equal(0, talk.ColorMap);
        talk.SetColorMap(9);
        Assert.Equal(2, talk.ColorMap);
        talk.XFormColorMap(-1, 10);
        Assert.Equal(new ColorTransform(1, 10), talk.Events.OfType<ColorTransform>().Last());

        var screen = new TalkScreen(-5, Array.Empty<CommAnimationFlags>(), false,
            new[] { new ScreenChange(0, ScreenChangeKind.Fade, 999, -4), new ScreenChange(1, ScreenChangeKind.Fade, -2, 40000) });
        var w = new WireWriter();
        screen.Encode(w, 1);
        var r = new WireReader(w.Written);
        var back = TalkScreen.Decode(ref r, 1);
        Assert.Equal(0, back.ColorMap);
        Assert.Equal(new[] { new ScreenChange(0, ScreenChangeKind.Fade, TalkScreen.MostColorMap, 0),
            new ScreenChange(1, ScreenChangeKind.Fade, 0, TalkScreen.MostTime) }, back.Changes);
    }

    [ContentFact]
    public void EverySetOfRepliesInTheGameHasANumberOfItsOwn()
    {
        // Two meetings' talks side by side, each offering set after set: once
        // each counted on from its own first round, so they shared numbers.
        var game = NewGame(guests: 1);
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        game.Own["SPATHI_SHIP"] = seed => RepeatTalk(world.Story!, 6, seed);
        game.Own["ZOQFOTPIK_SHIP"] = seed => RepeatTalk(world.Story!, 6, seed);
        GroupBy(world, "h", "SPATHI_SHIP");
        FramesUntil(host, () => world.MeetingOf("h") is { Step: MeetingStep.Talk }, 300, g1);
        GroupBy(world, "g1", "ZOQFOTPIK_SHIP");
        FramesUntil(host, () => world.MeetingOf("g1") is { Step: MeetingStep.Talk }, 300, g1);
        var mh = world.MeetingOf("h")!;
        var mg = world.MeetingOf("g1")!;
        for (int i = 0; i < 6; ++i)
        {
            Assert.True(host.ChooseReply("h", mh.Round, 0));
            g1.Session.PressMenu(MenuKey.Select);   // as its client says it, the round it was shown
            Frame(host, g1);
            Frame(host, g1);
        }
        var all = Sets(mh).Concat(Sets(mg)).ToList();
        Assert.Equal(12, all.Count);
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.Equal(all.Count - 1, all.Max() - all.Min());   // one after another: the counter skips none
        // g1's replies all went to its own talk, by its rounds: over, its closing lines on its screen (item 11).
        Assert.Equal(MeetingStep.Closing, world.MeetingOf("g1")?.Step);
        Assert.True(mg.Talk!.Ended);
    }

    // A group of a race in hyperspace by a player (as one kept from before,
    // its element made on the next frame), dx universe units east.
    private static HyperEncounter GroupBy(GameWorld world, string id, string race, int ships = 2, short dx = 10)
    {
        var f = world.Find(id)!.Ship.Flight;
        var e = new HyperEncounter
        {
            Race = world.Story!.Rules.RaceIndex(race), Roller = id, OriginX = f.UniverseX, OriginY = f.UniverseY, Radius = 2000,
            LocX = (short)(f.UniverseX + dx), LocY = f.UniverseY,
            LogX = Uqm.Units.UniverseToLogX((short)(f.UniverseX + dx)), LogY = Uqm.Units.UniverseToLogY(f.UniverseY),
        };
        for (int i = 0; i < ships; ++i)
            e.Ships.Add(world.Story.Rules.RaceShips[e.Race].Crew);
        world.Encounters!.List.Add(e);
        return e;
    }

    // A guest's side: its session, fed what the host sends its peer.
    private sealed class Client
    {
        public required long Peer;
        public required PlayerSession Session;
        public readonly List<MeetingView?> Meetings = new();
        public readonly List<TalkView?> Talks = new();
        public readonly List<BattleNotice> Notices = new();
        public readonly List<string> Said = new();   // the session's log
    }

    private static Client NewClient(long peer)
    {
        var c = new Client
        {
            Peer = peer,
            Session = new PlayerSession(SystemGroupTests.Systems.Value, null, $"g{peer}", TestContent.Shapes.HyperFlagship.Count),
        };
        c.Session.Logged += c.Said.Add;
        return c;
    }

    // One host frame as the game runs it: the host's step (its own closing
    // lines gone through at once, as with no screen to play them on), then
    // each guest sent its snapshot (a delta from the one it said it has),
    // its meeting and talk if they changed, and its notices; then what each
    // sends back (its encounter screen's choice, its reply, its closing
    // lines gone through: a frame's time passing on a screen that doesn't
    // play them, so after the last replay's three seconds).
    private static WorldSnapshot Frame(HostSession host, params Client[] clients)
    {
        if (host.World.MeetingOf(host.HostId) is { Step: MeetingStep.Closing } own)
            host.ClosingDone(host.HostId, own.Id);
        var snapshot = host.Step(ShipInput.None);
        foreach (var c in clients)
        {
            if (host.SnapshotFor(c.Peer) is { } data)
                c.Session.ReceiveSnapshot(data);
            host.GuestInput(c.Peer, snapshot.Frame + 1, 0, c.Session.Snapshot?.Frame ?? -1);
        }
        Client Of(long peer) => clients.Single(c => c.Peer == peer);
        foreach (var (peer, data) in host.MeetingUpdates())
            if (clients.Any(c => c.Peer == peer))
            {
                var view = MeetingView.Decode(data);
                Of(peer).Meetings.Add(view);
                Of(peer).Session.ShowMeeting(view);
            }
        foreach (var (peer, data) in host.TalkUpdates())
            if (clients.Any(c => c.Peer == peer))
            {
                var view = TalkView.Decode(data);
                Of(peer).Talks.Add(view);
                Of(peer).Session.ShowTalk(view);
            }
        foreach (var (peer, notice) in host.TakeBattleNotices().Guests)
            if (clients.Any(c => c.Peer == peer))
            {
                var sent = BattleNotice.Decode(notice.Encode());
                Of(peer).Notices.Add(sent);
                Of(peer).Session.ShowBattleNotice(sent);
            }
        foreach (var c in clients)
        {
            if (c.Session.TakeEncounterChoice() is var (meeting, action))
                host.GuestEncounterChoice(c.Peer, meeting, (int)action);
            if (c.Session.TakeReply() is var (round, index))
                host.GuestChooseReply(c.Peer, round, index);
            c.Session.FollowClosing(false, FrameSeconds);
            if (c.Session.TakeClosingDone() is int closed)
                host.GuestClosingDone(c.Peer, closed);
            if (c.Session.TakeStoryClosingDone() is int heard)
                host.GuestStoryClosingDone(c.Peer, heard);
        }
        return snapshot;
    }

    // A world frame's time on a client (60 a second).
    private const double FrameSeconds = 1.0 / 60;

    private static void FramesUntil(HostSession host, Func<bool> done, int most, params Client[] clients)
    {
        for (int i = 0; i < most && !done(); ++i)
            Frame(host, clients);
        Assert.True(done(), "it didn't come to that");
    }

    // ---- groups in the snapshot

    [ContentFact]
    public void EachPlayerIsSentTheGroupsOnItsScreenInHyperspaceAsDeltas()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        var e = GroupBy(world, "g1", "SPATHI_SHIP", dx: 55);
        var radar = GroupBy(world, "g2", "SPATHI_SHIP", dx: 300);   // in g2's span, on no one's screen
        int spathi = world.Story!.Rules.RaceIndex("SPATHI_SHIP");
        var last = Frame(host, g1, g2);
        for (int i = 0; i < 20 && e.Element is not { Drawn: true }; ++i)
            last = Frame(host, g1, g2);
        Assert.True(e.Element!.Drawn);
        int deltas = g1.Session.SnapshotsDelta;
        for (int i = 0; i < 6; ++i)
        {
            // g1 is sent the group on its screen, as the world has it; g2,
            // 600 units off, the other, in its span but on no one's screen
            // (its radar's only: hidden); the host, 655 off the first,
            // nothing.
            var seen = Assert.Single(g1.Session.Snapshot!.Groups!);
            Assert.Equal((e.LogX, e.LogY), (e.Element.NextX, e.Element.NextY));
            Assert.Equal(new GroupSnapshot(e.SnapshotId, null, spathi, 0, e.LogX, e.LogY, e.Element.Frame, e.TransitionState), seen);
            Assert.Equal(GroupSnapshot.SeenBy(last, "g1"), g1.Session.Snapshot.Groups);
            Assert.Equal(g1.Session.Snapshot.Groups, g1.Session.Groups);
            Assert.Equal(new GroupSnapshot(radar.SnapshotId, null, spathi, 0, radar.LogX, radar.LogY, radar.Element!.Frame,
                radar.TransitionState, GroupSnapshotFlags.Hidden), Assert.Single(g2.Session.Snapshot!.Groups!));
            Assert.Empty(GroupSnapshot.SeenBy(last, "h"));
            Assert.Equal(new[] { seen, g2.Session.Snapshot.Groups![0] }, last.Groups!);
            last = Frame(host, g1, g2);
        }
        Assert.True(g1.Session.SnapshotsDelta > deltas);   // sent as deltas, the group's moves with them
        Assert.NotEqual(0, e.SnapshotId);
        // It flies at g1 and meets it: g1 then sees no groups (it's at the encounter screen).
        FramesUntil(host, () => world.MeetingOf("g1") is { Step: MeetingStep.Encounter }, 300, g1, g2);
        Frame(host, g1, g2);
        Assert.Null(g1.Session.Snapshot!.Groups);
        Assert.Empty(g1.Session.Groups);
    }

    [ContentFact]
    public void APlayerFlyingInASystemIsSentTheGroupsInItsView()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        world.PutInOrbit("g1", SolStar, 3);
        world.Find("g1")!.Ship.Ip!.ReturnFromOrbit();   // in Mars's inner system (Earth's has the drone)
        world.PutInOrbit("g2", SolStar, 4);
        world.Find("g2")!.Ship.Ip!.ReturnFromOrbit();   // in Jupiter's
        world.PutInOrbit("h", SolStar, 3);
        world.Host.Ship.Ip!.ReturnFromOrbit();   // the host in Mars's too
        Frame(host, g1, g2);
        world.AddEncounterNear("g1", world.Story!.Rules.RaceIndex("SPATHI_SHIP"), 1);
        var d = world.SystemGroups!.Systems[SolStar];
        var spathi = d.Groups.Single(g => g.Race == world.Story.Rules.RaceIndex("SPATHI_SHIP"));
        spathi.LocX += 3000;   // further off, so it flies a while before it meets g1
        var last = Frame(host, g1, g2);
        last = Frame(host, g1, g2);
        Assert.Equal(Activity.InnerSystem, world.Find("g1")!.Ship.Activity);
        var view = world.Find("g1")!.Ship.Ip!.View;
        var seen = g1.Session.Snapshot!.Groups!.Single(g => g.Id == spathi.GroupId);
        Assert.Equal(new GroupSnapshot(spathi.GroupId, SolStar, spathi.Race, view, spathi.LocX, spathi.LocY), seen);
        // Every group sent is in g1's view of Sol; g2, in Jupiter's, sees none of them.
        Assert.All(g1.Session.Snapshot.Groups!, g => Assert.Equal((SolStar, (int)view), (g.Star!.Value, g.View)));
        Assert.Equal(GroupSnapshot.SeenBy(last, "g1"), g1.Session.Snapshot.Groups);
        Assert.DoesNotContain(g2.Session.Snapshot!.Groups ?? Array.Empty<GroupSnapshot>(), g => g.View == view);
        // Flying, it moves on g1's screen from frame to frame, sent as deltas.
        var before = seen;
        for (int i = 0; i < 5; ++i)
            Frame(host, g1, g2);
        var after = g1.Session.Snapshot!.Groups!.Single(g => g.Id == spathi.GroupId);
        Assert.NotEqual((before.X, before.Y), (after.X, after.Y));
        Assert.Equal((spathi.LocX, spathi.LocY), ((short)after.X, (short)after.Y));
        // It meets one of the two in Mars's view; the other sees it met, held where it is.
        FramesUntil(host, () => world.MeetingOf("g1") is not null || world.MeetingOf("h") is not null, 2000, g1, g2);
        string other = world.MeetingOf("g1") is not null ? "h" : "g1";
        last = Frame(host, g1, g2);
        var met = GroupSnapshot.SeenBy(last, other).Single(g => g.Id == spathi.GroupId);
        Assert.Equal(GroupSnapshotFlags.Met, met.Flags & GroupSnapshotFlags.Met);
    }

    [Fact]
    public void GroupsRoundTripInFullAndAsDeltasAndBadOnesAreRefused()
    {
        static ShipSnapshot Ship(string id, Activity activity, int ux, int uy, int? star = null, int? inner = null) =>
            new(id, id, id == "a", ShipKind.Escort, 0, 0, ux, uy, 0, 0, 0, 100, 100, false, false, activity, star, inner);
        var ships = new[]
        {
            Ship("a", Activity.Hyperspace, 5000, 5000), Ship("b", Activity.InnerSystem, 0, 0, 7, 2),
            Ship("c", Activity.Orbit, 0, 0, 7, 2),
        };
        int Log(int u) => Uqm.Units.UniverseToLogX((short)u);
        var near = new GroupSnapshot(4, null, 3, 0, Log(5030), Uqm.Units.UniverseToLogY(5000), 31, 0);
        var far = new GroupSnapshot(5, null, 3, 0, Log(5600), Uqm.Units.UniverseToLogY(5000), 31, 0);   // out of a's span
        var inView = new GroupSnapshot(1, 7, 9, 3, -1200, 800, Flags: GroupSnapshotFlags.Met);
        var outer = new GroupSnapshot(2, 7, 9, 0, 300, 300, Flags: GroupSnapshotFlags.Hidden);
        var first = new WorldSnapshot(10, 2155, 2, 17, ships, Groups: new[] { near, far, inView, outer });
        var writer = new WireWriter();

        // Each viewer is sent what it sees: a ship in hyperspace those in its span, one in a system those in its view, one in orbit none.
        SnapshotCodec.Encode(writer, first, null, "a");
        var a1 = SnapshotCodec.Decode(writer.Written);
        Assert.Equal(new[] { near }, a1.Groups);
        SnapshotCodec.Encode(writer, first, null, "b");
        var b1 = SnapshotCodec.Decode(writer.Written);
        Assert.Equal(new[] { inView }, b1.Groups);
        SnapshotCodec.Encode(writer, first, null, "c");
        Assert.Null(SnapshotCodec.Decode(writer.Written).Groups);
        SnapshotCodec.Encode(writer, first);
        Assert.Null(SnapshotCodec.Decode(writer.Written).Groups);

        // A delta: the group seen moved, another new, one gone; decoded
        // from the base the viewer was sent or from the host's whole one.
        var moved = near with { X = near.X - 40, Frame = 30 };
        var come = new GroupSnapshot(6, null, 5, 0, Log(4600), Uqm.Units.UniverseToLogY(5300), 0, 9, GroupSnapshotFlags.Hidden);
        var second = first with { Frame = 11, Groups = new[] { come, moved, far, outer } };
        SnapshotCodec.Encode(writer, second, first, "a");
        Assert.Equal(new[] { come, moved }, SnapshotCodec.Decode(writer.Written, a1).Groups);
        Assert.Equal(new[] { come, moved }, SnapshotCodec.Decode(writer.Written, first).Groups);
        SnapshotCodec.Encode(writer, second, first, "b");
        var b2 = SnapshotCodec.Decode(writer.Written, b1);
        Assert.Null(b2.Groups);   // gone from b's view
        // Unchanged, the groups aren't sent again: the base's stand.
        var third = second with { Frame = 12 };
        var a2 = SnapshotCodec.Decode(Encoded(writer, second, first, "a"), a1);
        SnapshotCodec.Encode(writer, third, second, "a");
        int unchanged = writer.Length;
        Assert.Same(a2.Groups, SnapshotCodec.Decode(writer.Written, a2).Groups);
        SnapshotCodec.Encode(writer, third with { Groups = null }, second, "a");
        Assert.True(unchanged < writer.Length);   // the part says they're gone
        Assert.Null(SnapshotCodec.Decode(writer.Written, a2).Groups);

        // Bad groups are refused.
        SnapshotCodec.Encode(writer, first with { Groups = new[] { near with { Flags = (GroupSnapshotFlags)4 } } }, null, "a");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(writer.Written));
        SnapshotCodec.Encode(writer, first with { Groups = new[] { near, near with { X = near.X + 1 } } }, null, "a");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(writer.Written));
        SnapshotCodec.Encode(writer, first with { Groups = new[] { near with { Frame = -1 } } }, null, "a");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(writer.Written));
        SnapshotCodec.Encode(writer, first with { Groups = new[] { near with { Transition = short.MaxValue + 1 } } }, null, "a");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(writer.Written));
        Assert.Equal(new[] { near with { Transition = -3 } },   // a vortex going out: transition_state below 0
            SnapshotCodec.Decode(Encoded(writer, first with { Groups = new[] { near with { Transition = -3 } } }, null, "a")).Groups);
        // A group in a system numbered below 0 (seen by a ship said to be there).
        var odd = first with { Ships = new[] { Ship("b", Activity.InnerSystem, 0, 0, -5, 2) }, Groups = new[] { inView with { Star = -5 } } };
        SnapshotCodec.Encode(writer, odd, null, "b");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(writer.Written));
        // A delta naming a base group the base hasn't.
        SnapshotCodec.Encode(writer, second, first, "a");
        Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(writer.Written, first with { Groups = null }));
    }

    private static byte[] Encoded(WireWriter writer, WorldSnapshot snapshot, WorldSnapshot? baseSnapshot, string viewer)
    {
        SnapshotCodec.Encode(writer, snapshot, baseSnapshot, viewer);
        return writer.Written.ToArray();
    }

    // ---- the meeting's messages

    [Fact]
    public void MeetingsTalksAndTalliesRoundTripAndBadOnesAreRefused()
    {
        var view = new MeetingView(3, MeetingStep.Encounter, "URQUAN_SHIP",
            new[] { new EnemyFleetShip("urquan", 42), new EnemyFleetShip("urquan", 7) }, false, 82, 2, null);
        Assert.True(view.Same(MeetingView.Decode(view.Encode())));
        var world = view with { Step = MeetingStep.Talk, Ships = new[] { new EnemyFleetShip("ilwrath") }, Infinite = true, Planet = 0, Moon = 1 };
        var back = MeetingView.Decode(world.Encode())!;
        Assert.True(world.Same(back));
        Assert.Null(back.Ships[0].Crew);
        // The Sa-Matra's remnants (the endgame plan's item 2): a fleet of two races under the Ur-Quan's talk, each
        // ship its own kind, at the fifth planet's moon; no wire change.
        var remnants = view with
        {
            Ships = Enumerable.Range(0, 3).SelectMany(_ => new[] { new EnemyFleetShip("urquan"), new EnemyFleetShip("blackurq") }).ToArray(),
            Star = 313, Planet = 4, Moon = 0,
        };
        var mixed = MeetingView.Decode(remnants.Encode())!;
        Assert.True(remnants.Same(mixed));
        Assert.Equal(("URQUAN_SHIP", "urquan,blackurq,urquan,blackurq,urquan,blackurq"), (mixed.Race, string.Join(",", mixed.Ships.Select(x => x.Ship))));
        Assert.False(remnants.Same(remnants with { Ships = remnants.Ships.Reverse().ToArray() }));
        Assert.Null(MeetingView.Decode(Protocol.NoView));
        Assert.False(view.Same(view with { Step = MeetingStep.Talk }));
        Assert.Throws<InvalidDataException>(() => MeetingView.Decode(new byte[] { 3, 9 }));   // no such step
        Assert.Throws<InvalidDataException>(() => MeetingView.Decode(view.Encode().Concat(new byte[] { 0 }).ToArray()));
        Assert.Throws<InvalidDataException>(() => MeetingView.Decode(view.Encode()[..^2]));
        // Since item 11: the closing lines' step, the battle's planet and the planet named.
        var closing = view with { Step = MeetingStep.Closing, Well = 0x2C, Named = 3 };
        var again = MeetingView.Decode(closing.Encode())!;
        Assert.True(closing.Same(again));
        Assert.Equal((MeetingStep.Closing, (byte)0x2C, (int?)3), (again.Step, again.Well, again.Named));
        Assert.False(closing.Same(closing with { Well = 1 }));
        Assert.False(closing.Same(closing with { Named = null }));
        // A planet named on no star, or not on the star named, is refused by the client.
        var client = new PlayerSession(SystemGroupTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        Assert.Throws<InvalidDataException>(() => client.ShowMeeting(closing with { Star = null, Planet = null, Moon = null }));
        Assert.Throws<InvalidDataException>(() => client.ShowMeeting(closing with { Planet = null, Moon = null, Named = 99 }));

        var talk = new TalkView(VisitStep.Meeting, "urquan", new[] { "Hello" }, new[] { "Hi", "Bye" }, 5, "g1", "");
        Assert.True(talk.Same(TalkView.Decode(talk.Encode())));
        var bad = talk.Encode();
        bad[0] = (byte)VisitStep.IlwrathFight + 1;   // never sent
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(bad));

        var tally = new BattleNotice(BattleNoticeKind.Ended, 4, "spathi", BattleOutcome.Won, BattleExit.Fought, 93, 12, Destroyed: 3, Bounty: 62);
        Assert.Equal(tally, BattleNotice.Decode(tally.Encode()));
        Assert.Equal("The spathi battle group is destroyed: 3 ships, 93 RU of salvage.", tally.Describe());
        Assert.Equal("The spathi is destroyed: 93 RU of salvage.", (tally with { Destroyed = 1 }).Describe());
        Assert.Throws<InvalidDataException>(() =>
            BattleNotice.Decode((tally with { Destroyed = BattleNotice.MostDestroyed + 1 }).Encode()));
    }

    [ContentFact]
    public void TheLastBattlesScreenGoesOverTheWireUnchanged()
    {
        // The endgame plan's item 5: the Sa-Matra's race and ship, its picture as the well (NUMBER_OF_PLANET_TYPES),
        // at the fifth planet of Delta Crateris; told apart by its race, no wire change.
        var view = new MeetingView(9, MeetingStep.Encounter, Meeting.SaMatraRace, new[] { new EnemyFleetShip(Combat.SaMatraShip.Id) },
            Star: 313, Planet: 4, Well: WorldTypes.NumberOfPlanetTypes);
        var back = MeetingView.Decode(view.Encode())!;
        Assert.True(view.Same(back));
        Assert.True(back.LastBattle && back.OffersChoice);
        Assert.False(new MeetingView(1, MeetingStep.Encounter, "URQUAN_SHIP", view.Ships).LastBattle);
        Assert.Empty(Presentation.EncounterScreen.ShipIcons(back, _ => throw new KeyNotFoundException("the Sa-Matra has no icons")));
        Assert.Equal("planet.samatra.large", Presentation.EncounterScreen.WellSheet(back.Well, PlanetTypes.Load(Path.Combine(AppContext.BaseDirectory, "data"))));
        var client = new PlayerSession(SystemGroupTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        client.ShowMeeting(back);
        Assert.Same(back, client.Meeting);
        Assert.Equal("Sa-Matra", Meeting.RaceName(back.Race));
    }

    [Fact]
    public void ATalksScreenGoesOverTheWireAndBadOnesAreRefused()
    {
        // Protocols 31 and 32 (differences.md row 83): the screen as the lines start and the script's changes at
        // them; since 32 a one-shot ambient animation's start among them (the Talking Pet's strobe, the fourth
        // animation here: a colour animation, one-shot, off).
        var oneShot = CommAnimationFlags.Circular | CommAnimationFlags.PauseTalking | TalkScreen.OneShot | CommAnimationFlags.Disabled;
        var flags = new[] { CommAnimationFlags.YoYo, CommAnimationFlags.Circular, CommAnimationFlags.Random | CommAnimationFlags.PauseTalking, oneShot };
        var screen = new TalkScreen(1, flags, true, new[]
        {
            new ScreenChange(1, ScreenChangeKind.AmbientOff, 2),
            new ScreenChange(1, ScreenChangeKind.Fade, 0, 420),
            new ScreenChange(2, ScreenChangeKind.TalkingOff),
            new ScreenChange(2, ScreenChangeKind.TalkingOn),
            new ScreenChange(2, ScreenChangeKind.AmbientOn, 0),
            new ScreenChange(2, ScreenChangeKind.AmbientStart, 3),
        });
        var view = new TalkView(VisitStep.Meeting, "comandr", new[] { "One", "Two" }, new[] { "Bye" }, 3, "g1", "", Screen: screen);
        var sent = TalkView.Decode(view.Encode())!;
        Assert.True(view.Same(sent));
        // Protocol 55 (stage 6c item 4): the talk's song; 56 (item 8): each line's parts ("Two": a track, "w" spliced on, "o" appended).
        LinePart Part(string text, params string[] clips) => new(clips, text.Length);
        var one = new[] { Part("One", "comandr001.ogg") };
        var two = new[] { Part("T", "comandr002.ogg"), LinePart.SplicedOn(new[] { "comandr003.ogg", "comandr004.ogg" }, "w"), Part("o") };
        var sounded = view with { Song = "comm.commander.music", Parts = new[] { one, two } };
        var back = TalkView.Decode(sounded.Encode())!;
        Assert.True(sounded.Same(back));
        Assert.Equal("comm.commander.music", back.Song);
        Assert.Equal(two, back.Parts![1]);
        Assert.False(sounded.Same(view));
        Assert.False(sounded.Same(sounded with { Song = "comm.spathi.music" }));
        // Another clip, another split of the text, a part spliced or not: each another view.
        Assert.False(sounded.Same(sounded with { Parts = new[] { one, new[] { two[0], LinePart.SplicedOn(new[] { "comandr003.ogg" }, "w"), two[2] } } }));
        Assert.False(sounded.Same(sounded with { Parts = new[] { one, new[] { Part("Tw", "comandr002.ogg"), Part("o") } } }));
        Assert.False(two[0].Equals(two[0] with { Spliced = true }));
        Assert.Throws<InvalidOperationException>(() => (sounded with { Parts = new[] { one } }).Encode());
        void Refused(TalkView bad) => Assert.Throws<InvalidDataException>(() => TalkView.Decode(bad.Encode()));
        Refused(sounded with { Song = "" });
        Refused(sounded with { Parts = new[] { new[] { Part("One", "") }, two } });
        Assert.Null(TalkView.Decode(view.Encode())!.Parts);
        // The parts' lengths make up the line; a track has one clip.
        Refused(sounded with { Parts = new[] { one, two.Take(2).ToArray() } });
        Refused(sounded with { Parts = new[] { one, two.Append(Part("x")).ToArray() } });
        Refused(sounded with { Parts = new[] { new[] { Part("One", "a.ogg", "b.ogg") }, two } });
        // A part's clips within their bound (review round 1), a line's parts, and a name's length too.
        var many = Enumerable.Range(0, TalkView.MostLineClips).Select(k => $"comandr{k:000}.ogg").ToArray();
        var full = sounded with { Parts = new[] { new[] { LinePart.SplicedOn(many, "One") }, new[] { Part("Two", new string('x', TalkView.MostSoundName)) } } };
        Assert.True(full.Same(TalkView.Decode(full.Encode())!));
        Refused(sounded with { Parts = new[] { new[] { LinePart.SplicedOn(many.Append("one.ogg").ToArray(), "One") }, two } });
        var pieces = Enumerable.Repeat(Part(""), TalkView.MostLineParts - 1).Append(one[0]).ToArray();
        Assert.True((sounded with { Parts = new[] { pieces, two } }).Same(TalkView.Decode((sounded with { Parts = new[] { pieces, two } }).Encode())!));
        Refused(sounded with { Parts = new[] { pieces.Append(Part("")).ToArray(), two } });
        Refused(sounded with { Song = new string('x', TalkView.MostSoundName + 1) });
        Assert.Equal((1, true), (sent.Screen!.ColorMap, sent.Screen.Talking));
        Assert.Equal(flags, sent.Screen.Ambient);
        Assert.Equal(screen.Changes, sent.Screen.Changes);
        Assert.Null(TalkView.Decode((view with { Screen = null }).Encode())!.Screen);
        Assert.False(view.Same(view with { Screen = null }));
        Assert.False(view.Same(view with { Screen = screen with { ColorMap = 0 } }));
        Assert.False(view.Same(view with { Screen = screen with { Talking = false } }));
        Assert.False(view.Same(view with { Screen = screen with { Ambient = flags.Take(2).ToArray() } }));
        Assert.False(view.Same(view with { Screen = screen with { Changes = screen.Changes.Take(5).ToList() } }));
        Assert.Equal(new ScreenChange(2, ScreenChangeKind.AmbientStart, 3), sent.Screen.Changes[^1]);
        // A safety net (TalkView.Of makes none): a change past the lines' end goes at their end, not refused.
        var cut = TalkView.Decode((view with { Lines = Array.Empty<string>() }).Encode())!;
        Assert.All(cut.Screen!.Changes, c => Assert.Equal(0, c.Line));
        // The visit's end once docked (GameWorld: its last view with no lines): the screen as its changes leave it.
        var done = (view with { Speakers = new[] { "", "" } }).Over();
        Assert.Equal((VisitStep.Done, 0, (IReadOnlyList<string>?)null), (done.Step, done.Lines.Count, done.Speakers));
        var doneSent = TalkView.Decode(done.Encode())!;
        Assert.True(done.Same(doneSent));
        Assert.Empty(doneSent.Screen!.Changes);
        Assert.Equal((0, true), (doneSent.Screen.ColorMap, doneSent.Screen.Talking));
        // (The one-shot animation started is off again: it has played.)
        Assert.Equal(new[] { CommAnimationFlags.YoYo, CommAnimationFlags.Circular,
            CommAnimationFlags.Random | CommAnimationFlags.PauseTalking | CommAnimationFlags.Disabled, oneShot }, doneSent.Screen.Ambient);

        // A hostile client's view: each of the screen's numbers past its bound is refused.
        byte[] Hostile(Action<Net.WireWriter> write, int lines = 2)
        {
            var bare = new TalkView(VisitStep.Meeting, "comandr", Enumerable.Repeat("x", lines).ToArray(), Array.Empty<string>()).Encode();
            var w = new Net.WireWriter();
            foreach (byte b in bare[..^3])   // all but its "no screen", "no song" and "no parts"
                w.Byte(b);
            w.Byte(1);
            write(w);
            w.Byte(0);   // no song
            w.Byte(0);   // no parts (protocol 56)
            return w.Written.ToArray();
        }
        void Screen(Net.WireWriter w, ulong map = 0, ulong ambient = 1, byte talking = 1, ulong changes = 0)
        {
            w.Byte(0);   // how it comes in: not in this view (protocol 33)
            w.UInt(map);
            w.UInt(ambient);
            for (ulong i = 0; i < Math.Min(ambient, 64); ++i)
                w.Byte(0);
            w.Byte(talking);
            w.UInt(changes);
        }
        var plain = TalkView.Decode(Hostile(w => Screen(w)))!.Screen!;
        Assert.Equal((0, 1, true, 0), (plain.ColorMap, plain.Ambient.Count, plain.Talking, plain.Changes.Count));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w, map: TalkScreen.MostColorMap + 1))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w, ambient: TalkScreen.MostAmbient + 1))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w, ambient: 1UL << 40))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w, talking: 2))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w, changes: TalkScreen.MostChanges + 1))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w, changes: ulong.MaxValue))));
        void Change(Net.WireWriter w, ulong line, byte kind, params ulong[] values)
        {
            Screen(w, changes: 1);
            w.UInt(line);
            w.Byte(kind);
            foreach (var v in values)
                w.UInt(v);
        }
        Assert.Equal(new ScreenChange(2, ScreenChangeKind.Fade, 255, TalkScreen.MostTime),
            TalkView.Decode(Hostile(w => Change(w, 2, 0, 255, TalkScreen.MostTime)))!.Screen!.Changes.Single());
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 3, 3))));   // after the lines' end
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 6))));   // no such change
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 6, 0))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 5, 0))));   // a start of one that isn't one-shot
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 5, 1))));   // a start of no animation
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 5))));   // its number cut off
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 0, 256, 1))));   // no such colour map
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 0, 1, TalkScreen.MostTime + 1))));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 2, 1))));   // the only ambient is 0
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Change(w, 0, 1))));   // its number cut off
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => Screen(w)).Append((byte)0).ToArray()));
        var noScreen = (view with { Screen = null }).Encode();
        noScreen[^1] = 2;   // no such screen flag
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(noScreen));
    }

    [Fact]
    public void ATalksIntroGoesOverTheWireAndBadOnesAreRefused()
    {
        // Protocol 33 (stage 3c item 2): how the screen comes in (SetCommIntroMode), in the view whose lines start
        // as it's first drawn; a story pause's talk is a step of its own.
        var screen = new TalkScreen(0, new[] { CommAnimationFlags.YoYo }, true, Array.Empty<ScreenChange>(),
            new CommIntro(CommIntroMode.FadeInScreen, Talk.OneSecond * 5));
        var view = new TalkView(VisitStep.Story, "comandr", new[] { "One" }, Array.Empty<string>(), 3, "g1", "", Screen: screen);
        var sent = TalkView.Decode(view.Encode())!;
        Assert.True(view.Same(sent));
        Assert.Equal((VisitStep.Story, new CommIntro(CommIntroMode.FadeInScreen, 4200)), (sent.Step, sent.Screen!.Intro));
        Assert.False(view.Same(view with { Screen = screen with { Intro = null } }));
        Assert.False(view.Same(view with { Screen = screen with { Intro = new CommIntro(CommIntroMode.FadeInScreen, 840) } }));
        Assert.Null(TalkView.Decode((view with { Screen = screen with { Intro = null } }).Encode())!.Screen!.Intro);
        foreach (var mode in Enum.GetValues<CommIntroMode>())
            Assert.Equal(mode, TalkView.Decode((view with { Screen = screen with { Intro = new CommIntro(mode, 0) } }).Encode())!.Screen!.Intro!.Value.Mode);
        // The story's held closing lines (protocol 35, stage 3c item 4) a step of their own; a step past the last refused.
        Assert.Equal(VisitStep.StoryClosing, TalkView.Decode((view with { Step = VisitStep.StoryClosing }).Encode())!.Step);
        var past = view.Encode();
        past[0] = (byte)((int)VisitStep.StoryClosing + 2);
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(past));
        byte[] Hostile(Action<Net.WireWriter> intro)
        {
            var bare = new TalkView(VisitStep.Story, "comandr", Array.Empty<string>(), Array.Empty<string>()).Encode();
            var w = new Net.WireWriter();
            foreach (byte b in bare[..^3])   // all but its "no screen", "no song" and "no parts"
                w.Byte(b);
            w.Byte(1);
            intro(w);
            w.UInt(0);   // the colour map
            w.UInt(0);   // no ambient animations
            w.Byte(1);
            w.UInt(0);   // no changes
            w.Byte(0);   // no song
            w.Byte(0);   // no parts (protocol 56)
            return w.Written.ToArray();
        }
        Assert.Equal(new CommIntro(CommIntroMode.CrossfadeScreen, TalkScreen.MostTime), TalkView.Decode(Hostile(w =>
        {
            w.Byte(1);
            w.Byte((byte)CommIntroMode.CrossfadeScreen);
            w.UInt(TalkScreen.MostTime);
        }))!.Screen!.Intro);
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w => w.Byte(2))));   // no such flag
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w =>
        {
            w.Byte(1);
            w.Byte((byte)CommIntroMode.FadeInScreen + 1);   // no such mode
            w.UInt(0);
        })));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(Hostile(w =>
        {
            w.Byte(1);
            w.Byte((byte)CommIntroMode.FadeInScreen);
            w.UInt(TalkScreen.MostTime + 1);   // too long
        })));
    }

    [ContentFact]
    public void AnOldClientIsRefused()
    {
        // 27 a meeting's closing lines (stage 3b-1 item 11), 28 credits and fuel (3b-2 item 3), 29 the Melnorme's talk
        // (item 4), 30 the Zoq-Fot-Pik's speakers (item 5), 31 the talks' screen changes (row 83), 32 the Talking
        // Pet's strobe: a one-shot ambient animation's start among them (item 10), 33 the story pauses and the talks'
        // intro fades (stage 3c item 2), 34 the spheres the players know (item 3), 35 the story's held closing lines
        // and the Kohr-Ah's game over (item 4), 36 the devices held by ships, the containers and the devices given (item 5),
        // 37 the reports' entries and the story worlds' node sheets (item 5, part 2), 38 a landing refused while
        // the ship is in a talk or a battle in orbit (item 7), 39 a device's use asked and answered, and the bomb's
        // game over (item 8), 40 QuasiSpace: the ships' sides, the spawners' portals, the crossings, the
        // containers' sides and the spawner's use (item 9), 41 the hypnotised ship's own journey and its captain's
        // log (item 10, the owner's decision of 2026-11-29), 42 the Sun Device's use at the Chmmr's world
        // (DeviceOutcome.ChmmrFreed) and the later uses' outcome gone (item 11), 43 a gift refused to or from the
        // bomb ship held by the starbase (item 11, review round 2), 44 a ship's captain's window's special frame sent
        // as is, DrawCaptainsWindow's 12 for none (0 no longer "none": the stale recordings, the owner's decision of
        // 2026-12-05), 45 the victory's notice with the host's flagship's slots (the endgame plan's item 6), 46 the
        // intro: the hello says whether the client plays it, JoinResult.Intro, IntroShown and the second welcome
        // (the endgame plan's item 9), 47 the handshake as raw packets led by the version (item 9, review round 1),
        // 48 a talk's view with the round its lines answer (audit finding F18's review), 49 a battle ship's arrival
        // in its status (audit finding F44), 50 the starbase view's count of Save/Loads chosen, which opens the
        // player's game menu (stage 6a item 3), 51 loading in a session: the host's GameLoaded, the hello's and
        // each snapshot's and input's load number (stage 6a item 4), 52 a guest's rename one name at a time, anywhere,
        // with the load's number, and the starbase's FlagshipName drawn in either place (stage 6a item 8), 53 the
        // star map's messages and each ship's autopilot in the snapshot (stage 6b item 2), 54 the story's actual
        // spheres and each player's own known ones in the snapshot (stage 6b item 4), 55 the sounds: the battle's
        // elements' numbers and its last frames' sounds, the lander's, a talk's song and clips (stage 6c item 4), 56 how a talk's
        // lines were put together, each part with its clips (stage 6c item 8), 57 guests in Super Melee: the welcome's
        // mode and a melee's own messages (stage 6d item 8), 58 two players at a guest's keyboard there (item 9).
        Assert.Equal(61, Protocol.Version);
        var game = NewGame(guests: 0);
        var refused = game.Host.Hello(9, "old", "Old", 45);
        Assert.False(Protocol.Accepted(refused.Result));
        Assert.Contains("Version mismatch", refused.Message);
    }

    // ---- a guest's meeting

    [ContentFact]
    public void AGuestMeetsAGroupChoosesAtItsScreenRepliesAndIsShownTheClosingLines()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1, g2);
        var m = world.MeetingOf("g1")!;
        // The encounter screen's state: the race's ships, where, Hail or Attack (said in the status lines, its menu among them; the screen itself drawn since stage 3b-1 item 11).
        var shown = g1.Session.Meeting!;
        Assert.Equal((m.Id, "SPATHI_SHIP", false, (int?)null), (shown.Id, shown.Race, shown.Infinite, shown.Star));
        Assert.Equal(new[] { ("spathi", (int?)30), ("spathi", (int?)30) }, shown.Ships.Select(s => (s.Ship, s.Crew)));
        // A spin first (sent as it began), then the screen.
        Assert.Equal(new[] { MeetingStep.Spin, MeetingStep.Encounter }, g1.Meetings.Select(v => v!.Step));
        // Its menu, a guest's without the game menu.
        Assert.Equal(new[] { EncounterEntry.Hail, EncounterEntry.Attack }, g1.Session.EncounterMenu!.Value.Entries);
        Assert.Equal(0, g1.Session.EncounterMenu.Value.Selected);
        Assert.Null(g2.Session.EncounterMenu);
        Assert.Equal(PlayerScreen.Encounter, g1.Session.Screen);
        var lines = g1.Session.StatusLines();
        Assert.Contains("Encounter: 2 Spathi ships in deep space", lines);
        Assert.Contains("> Hail <   Attack", lines);
        Assert.True(g1.Session.IgnoresRepeatedSelect);
        // Neither the host nor the other guest is sent it.
        Assert.Null(host.MeetingFor("h"));
        Assert.Empty(g2.Meetings);
        Assert.Empty(g2.Talks);

        // A choice for another meeting changes nothing, the screen up.
        host.GuestEncounterChoice(1, m.Id + 1, (int)EncounterAction.Attack);
        Frame(host, g1, g2);
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Assert.DoesNotContain("g1: attack", game.Log);
        // The keys go round Hail and Attack; Enter chooses, once.
        g1.Session.PressMenu(MenuKey.Down);
        Assert.Equal(EncounterEntry.Attack, g1.Session.EncounterCursor);
        Assert.Contains("  Hail   > Attack <", g1.Session.StatusLines());
        g1.Session.PressMenu(MenuKey.Up);
        g1.Session.PressMenu(MenuKey.Select);
        g1.Session.PressMenu(MenuKey.Down);   // chosen: the keys do nothing more
        Assert.Equal(EncounterEntry.Hail, g1.Session.EncounterCursor);
        Frame(host, g1, g2);
        Assert.Contains("g1: hail", game.Log);
        Assert.Equal(MeetingStep.Talk, m.Step);
        // A choice sent again, or for another meeting, changes nothing.
        host.GuestEncounterChoice(1, m.Id, (int)EncounterAction.Attack);
        host.GuestEncounterChoice(1, m.Id + 1, (int)EncounterAction.Attack);
        Assert.Equal(MeetingStep.Talk, m.Step);

        // The talk, as the commander's is sent: the lines, the replies, g1 replying.
        Frame(host, g1, g2);
        var talk = g1.Session.Talk!;
        Assert.Equal((VisitStep.Meeting, "probe", "g1"), (talk.Step, talk.Script, talk.Replier));
        Assert.Equal(new[] { "Hello" }, talk.Lines);
        Assert.Equal(new[] { "What?" }, talk.Replies);
        Assert.Equal(m.Round, talk.Round);
        Assert.True(g1.Session.TalkShown && g1.Session.Replying);
        Assert.Equal(PlayerScreen.Comm, g1.Session.Screen);
        Assert.Equal(MeetingStep.Talk, g1.Session.Meeting!.Step);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1, g2);
        Assert.Contains("g1: reply 0", game.Log);

        // The talk over in peace: the closing lines (since the reply) on the communication screen, the meeting
        // waiting for g1 alone at its new step (item 11; the owner, question 10), under the race's lock still.
        Assert.Equal(MeetingStep.Closing, m.Step);
        Assert.Equal("g1", world.DialogueLocks!.Holder("SPATHI_CONVERSATION"));
        Frame(host, g1, g2);
        Assert.Equal(MeetingStep.Closing, g1.Session.Meeting!.Step);
        var closing = g1.Talks[^1]!;
        Assert.Equal((VisitStep.Meeting, "What?", "g1"), (closing.Step, closing.Said, closing.Replier));
        Assert.Equal(new[] { "Bye" }, closing.Lines);
        Assert.Empty(closing.Replies);
        Assert.Same(closing, g1.Session.Talk);
        Assert.True(g1.Session.AtClosingLines);
        Assert.DoesNotContain("Bye", g1.Session.Notice);
        Assert.Equal(PlayerScreen.Comm, g1.Session.Screen);
        // Another player goes on meanwhile (the world doesn't wait): g2 flies.
        long frame = world.Frame;
        // Gone through once played and the last replay's three seconds are up (DoLastReplay): then the meeting is over.
        int waited = 0;
        while (world.MeetingOf("g1") is not null && waited < 400)
        {
            Frame(host, g1, g2);
            ++waited;
        }
        Assert.InRange(waited, (int)(PlayerSession.LastReplaySeconds * 60) - 2, (int)(PlayerSession.LastReplaySeconds * 60) + 2);
        Assert.Equal(frame + waited, world.Frame);
        Assert.Contains("g1: the closing lines heard", game.Log);
        Assert.Null(world.DialogueLocks.Holder("SPATHI_CONVERSATION"));
        Frame(host, g1, g2);
        Assert.Null(g1.Session.Meeting);
        Assert.Null(g1.Meetings[^1]);
        Assert.Null(g1.Talks[^1]);
        Assert.Null(g1.Session.Talk);
        Assert.NotEqual(PlayerScreen.Comm, g1.Session.Screen);
        // Nothing more is sent for it; g2 was told of it only in words (item 9's notices).
        int talks = g1.Talks.Count;
        Frame(host, g1, g2);
        Assert.Equal(talks, g1.Talks.Count);
        Assert.Empty(g2.Meetings);
        Assert.Empty(g2.Talks);
        Assert.Contains(g2.Notices, n => n.Kind == BattleNoticeKind.Told && n.Text == "Guest 1 is meeting the Spathi.");
        Assert.Contains(g2.Notices, n => n.Kind == BattleNoticeKind.Told && n.Text == "Guest 1 made peace with the Spathi.");
    }

    [ContentFact]
    public void AGuestsAttackFightsAndTheBattleWonTallyIsTheirs()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        GroupBy(world, "g1", "SPATHI_SHIP", ships: 2);
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1, g2);
        var m = world.MeetingOf("g1")!;
        g1.Session.PressMenu(MenuKey.Down);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1, g2);
        Assert.Contains("g1: attack", game.Log);
        Assert.Equal(MeetingStep.Battle, m.Step);
        Frame(host, g1, g2);
        Assert.Equal(MeetingStep.Battle, g1.Session.Meeting!.Step);
        Assert.Null(g1.Session.Talk);   // attacked: no talk, no lines
        // Both Spathi destroyed, each once it's in and fighting.
        var wb = m.Battle!;
        // The arena's planet is the gravity well the encounter screen showed (BuildBattle's, item 11).
        Assert.Equal(m.BattlePlanet, wb.BattlePlanet);
        Assert.Equal(m.BattlePlanet, g1.Meetings.First(v => v!.Step == MeetingStep.Encounter)!.Well);
        int inFor = 0;
        for (int i = 0; i < 3000 && wb.Outcome is null; ++i)
        {
            inFor = wb.Enemy.Ship is not null && wb.Enemy.RaceDesc is { CrewLevel: > 0 } ? inFor + 1 : 0;
            if (inFor > 30)
            {
                WorldBattleTests.Kill(wb.Battle, wb.Enemy);
                inFor = 0;
            }
            Frame(host, g1, g2);
        }
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Frame(host, g1, g2);
        // The battle-won screen's tally: the ships destroyed, each's bounty, g1's salvage (all of it: alone in the battle).
        int bounty = world.BattleKit!.Salvage(world.BattleKit.Ships["spathi"]);
        var end = g1.Notices.Single(n => n.Kind == BattleNoticeKind.Ended);
        Assert.Equal((BattleOutcome.Won, BattleExit.Fought, 2, (uint)bounty, (uint)(2 * bounty)),
            (end.Outcome, end.Exit, end.Destroyed, end.Bounty, end.Salvage));
        Assert.Contains($"The spathi battle group is destroyed: 2 ships, {2 * bounty} RU of salvage.", g1.Session.Notice);
        Assert.DoesNotContain(g2.Notices, n => n.Kind == BattleNoticeKind.Ended);
        Assert.Null(g1.Session.Meeting);
        // The battle-won screen (item 11) once g1 is out of the battle, the ship waiting meanwhile; g2 none.
        Assert.Same(end, g1.Session.Tally);
        Assert.Null(g2.Session.Tally);
        FramesUntil(host, () => g1.Session.Me?.Activity == Activity.Hyperspace, 300, g1, g2);
        Assert.Equal(PlayerScreen.BattleWon, g1.Session.Screen);
        Assert.Equal(ShipInput.None, g1.Session.NextInput(ShipInput.Thrust));
        Assert.Contains(g1.Session.StatusLines(), l => l.StartsWith("Battle won: 2 ships destroyed", StringComparison.Ordinal));
        g1.Session.CloseTally();   // the screen has run
        Assert.Equal(PlayerScreen.Hyperspace, g1.Session.Screen);
        Assert.Equal(ShipInput.Thrust, g1.Session.NextInput(ShipInput.Thrust));
        // A tally not yet shown goes when a talk or battle comes first, once the player's out of the battle.
        g1.Session.ShowBattleNotice(end);
        Frame(host, g1, g2);
        var wb2 = world.StartBattle("g1", "spathi");
        Frame(host, g1, g2);
        Frame(host, g1, g2);
        Assert.Null(g1.Session.Tally);
    }

    [ContentFact]
    public void AnInstantVictoryIsToldAsABattleWon()
    {
        var game = NewGame();
        game.Init = Segue.Peace;   // a talk at once, no encounter screen
        game.End = Segue.Victory;
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        GroupBy(world, "g1", "SLYLANDRO_SHIP", ships: 3);
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1, g2);
        // Never at the screen: the talk at once.
        Assert.DoesNotContain(g1.Meetings, v => v is { Step: MeetingStep.Encounter });
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1, g2);
        // Its closing lines first (item 11), then the victory.
        Assert.Equal(MeetingStep.Closing, world.MeetingOf("g1")?.Step);
        Assert.Empty(g1.Notices.Where(n => n.Kind == BattleNoticeKind.Ended));
        FramesUntil(host, () => world.MeetingOf("g1") is null, 400, g1, g2);
        Frame(host, g1, g2);
        var probe = world.Story!.Rules.RaceShips[world.Story.Rules.RaceIndex("SLYLANDRO_SHIP")];
        uint bounty = (uint)(probe.Cost >> 3);
        Assert.NotEqual(0u, bounty);
        var won = g1.Notices.Single(n => n.Kind == BattleNoticeKind.Ended);
        Assert.Equal(new BattleNotice(BattleNoticeKind.Ended, 0, probe.Ship, BattleOutcome.Won, BattleExit.Fought, 3 * bounty,
            world.Find("g1")!.Ship.Hold.Crew, Destroyed: 3, Bounty: bounty), won);
        Assert.Empty(g2.Notices.Where(n => n.Kind == BattleNoticeKind.Ended));
        // Its client plays the battle-won screen (item 11), there being no battle to come out of; g2 none.
        Assert.Same(won, g1.Session.Tally);
        Assert.Equal(PlayerScreen.BattleWon, g1.Session.Screen);
        Assert.NotEqual(PlayerScreen.BattleWon, g2.Session.Screen);
    }

    [ContentFact]
    public void AChoiceMadeDuringAPauseIsMadeAsItEnds()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1);
        var m = world.MeetingOf("g1")!;
        Assert.True(host.TogglePause());
        Frame(host, g1);
        g1.Session.PressMenu(MenuKey.Select);   // sent, as the guest can't tell it'd be refused
        Frame(host, g1);
        Frame(host, g1);
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Assert.Contains("g1: hail (made as the pause lifts)", game.Log);
        Assert.True(host.TogglePause());
        Frame(host, g1);
        Assert.Equal(MeetingStep.Talk, m.Step);
    }

    [ContentFact]
    public void ClosingLinesGoneThroughDuringAPauseGoOnAsItEndsAndASaveThenIsWithoutTheMeeting()
    {
        // The owner's answer to question 10 (item 11): the meeting waits at its closing lines for its player
        // alone; one gone through during the host's pause goes on as it lifts (question 11's rule).
        var game = NewGame();
        game.End = Segue.Hostile;   // a battle after the closing lines
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        var group = GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1, g2);
        var m = world.MeetingOf("g1")!;
        g1.Session.PressMenu(MenuKey.Select);
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 10, g1, g2);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1, g2);
        Assert.Equal(MeetingStep.Closing, m.Step);
        Assert.Null(m.Battle);
        // A save now is an ordinary one: the meeting isn't in it (the group as before it, not met).
        var loaded = HostSave.FromJson(HostSave.ToJson(world), SystemGroupTests.Systems.Value, TestContent.Shapes);
        Assert.Null(loaded.MeetingOf("g1"));
        var kept = loaded.Encounters!.List.Single(e => e.Race == m.Race);
        Assert.Null(kept.MeetingPlayer);
        Assert.Equal(new[] { 30, 30 }, kept.Ships);
        Assert.Equal(0, kept.Flags & (HyperEncounter.OneShot | HyperEncounter.Reforming));
        // The host pauses; the closing lines are gone through meanwhile: kept, the battle starting as it lifts.
        Assert.True(host.TogglePause());
        FramesUntil(host, () => game.Log.Contains("g1: the closing lines heard (the meeting goes on as the pause lifts)"), 400, g1, g2);
        Assert.Equal(MeetingStep.Closing, m.Step);
        Assert.Equal("g1", world.DialogueLocks!.Holder("SPATHI_CONVERSATION"));
        Assert.True(host.TogglePause());
        Frame(host, g1, g2);
        Assert.Equal(MeetingStep.Battle, m.Step);
        Assert.NotNull(m.Battle);
        Assert.Null(world.DialogueLocks.Holder("SPATHI_CONVERSATION"));
        // A done sent again changes nothing.
        Assert.False(host.ClosingDone("g1", m.Id));
        Assert.Same(group, world.Encounters!.List.Single(e => e.Race == m.Race));
    }

    [ContentFact]
    public void ClosingLinesHeldThroughAPauseGoWithAPlayerWhoLeaves()
    {
        var game = NewGame(guests: 1);
        game.End = Segue.Hostile;
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var group = GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1);
        g1.Session.PressMenu(MenuKey.Select);
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 10, g1);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1);
        var m = world.MeetingOf("g1")!;
        Assert.True(host.TogglePause());
        Assert.True(host.ClosingDone("g1", m.Id));   // held for the pause's end
        Assert.Equal(new[] { ("g1", m.Id) }, world.HeldClosings);
        host.GuestLeft(1);
        Assert.Empty(world.HeldClosings);
        Assert.Null(world.MeetingOf("g1"));
        Assert.True(host.TogglePause());
        host.Step(ShipInput.None);
        Assert.Empty(world.Battles);   // nothing made as the pause lifts: no battle for the player gone
        Assert.Null(group.MeetingPlayer);
    }

    [Fact]
    public void ClosingLinesShownAgainAfterSomethingElsePlayFromTheStart()
    {
        // Item 11, review round 1: a story's closing lines shown over the meeting's, then these again: their wait
        // starts afresh (three seconds once played), not where it was.
        var s = new PlayerSession(SystemGroupTests.Systems.Value, null, "g1", TestContent.Shapes.HyperFlagship.Count);
        var meeting = new MeetingView(4, MeetingStep.Closing, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) });
        var lines = new TalkView(VisitStep.Meeting, "probe", new[] { "Bye" }, Array.Empty<string>(), 2, "g1", "What?");
        s.ShowMeeting(meeting);
        s.ShowTalk(lines);
        Assert.True(s.AtClosingLines);
        s.FollowClosing(false, PlayerSession.LastReplaySeconds - 0.5);
        Assert.Null(s.TakeClosingDone());
        // The story's closing lines come (a notice: no talk shown), then the meeting's again.
        s.ShowTalk(new TalkView(VisitStep.Done, "ilwrath", new[] { "Die!" }, Array.Empty<string>(), 1, "h", ""));
        Assert.False(s.AtClosingLines);
        s.FollowClosing(false, 1.0 / 60);
        s.ShowTalk(lines);
        Assert.True(s.AtClosingLines);
        s.FollowClosing(false, 1.0);
        Assert.Null(s.TakeClosingDone());   // would have run out had the wait gone on
        s.FollowClosing(false, PlayerSession.LastReplaySeconds - 1.0);
        Assert.Equal(4, s.TakeClosingDone());
    }

    [ContentFact]
    public void LeavingAtTheClosingLinesMakesTheTalksEndButStartsNoBattle()
    {
        // Item 11, review round 1: a player leaving at their meeting's closing lines doesn't undo the talk's end.
        var game = NewGame(guests: 1);
        game.Init = Segue.Peace;
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var group = GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1);
        Assert.Equal(MeetingStep.Closing, world.MeetingOf("g1")?.Step);
        host.GuestLeft(1);
        // In peace: written back as after the talk (re-forming, one-shot), the lock let go.
        Assert.Null(world.MeetingOf("g1"));
        Assert.Null(group.MeetingPlayer);
        Assert.Equal(HyperEncounter.OneShot | HyperEncounter.Reforming, group.Flags & (HyperEncounter.OneShot | HyperEncounter.Reforming));
        Assert.Null(world.DialogueLocks!.Holder("SPATHI_CONVERSATION"));
        Assert.Empty(world.Battles);

        // An instant victory: the leaver is paid, and its tally waits for its return (the client opening on the
        // battle-won screen then).
        LeaveAtClosingAndComeBack(Segue.Victory, "SLYLANDRO_SHIP", (game, group) =>
        {
            // Written back with no ships, re-forming (gone on the next frame's encounters), the lock let go.
            Assert.Empty(group.Ships);
            Assert.Equal(HyperEncounter.Reforming, group.Flags & HyperEncounter.Reforming);
            Assert.Null(group.MeetingPlayer);
            Assert.Null(game.World.DialogueLocks!.Holder("SLYLANDRO_CONVERSATION"));
        }, (game, again, units, group) =>
        {
            Assert.DoesNotContain(group, game.World.Encounters!.List);   // gone
            var probe = game.World.Story!.Rules.RaceShip("SLYLANDRO_SHIP");
            uint bounty = (uint)(probe.Cost >> 3);
            Assert.Equal(units + 2 * bounty, game.World.Find("g1")!.Ship.Hold.ResourceUnits);
            var won = again.Notices.Single(n => n.Kind == BattleNoticeKind.Ended);
            Assert.Equal((BattleOutcome.Won, 2, bounty, 2 * bounty), (won.Outcome, won.Destroyed, won.Bounty, won.Salvage));
            Assert.Same(won, again.Session.Tally);
            Assert.Equal(PlayerScreen.BattleWon, again.Session.Screen);
        });
        // A surrender: the leaver's ship a wreck, told so as it's back; no game over (a guest's ship).
        LeaveAtClosingAndComeBack(Segue.Defeat, "URQUAN_SHIP", (game, group) =>
        {
            // The group as after a talk without a battle: its ships, re-forming and one-shot; the lock let go.
            Assert.Equal(2, group.Ships.Count);
            Assert.Equal(HyperEncounter.OneShot | HyperEncounter.Reforming, group.Flags & (HyperEncounter.OneShot | HyperEncounter.Reforming));
            Assert.Null(group.MeetingPlayer);
            Assert.Null(game.World.DialogueLocks!.Holder("URQUAN_CONVERSATION"));
        }, (game, again, _, _) =>
        {
            Assert.False(game.World.GameOver);
            var ship = game.World.Find("g1")!.Ship;
            Assert.True(ship.Destroyed);
            Assert.Equal(0, ship.Hold.Crew);
            Assert.Contains(again.Notices, n => n.Kind == BattleNoticeKind.Wrecked);
            Assert.DoesNotContain(again.Notices, n => n.Kind == BattleNoticeKind.GameOver);
        });

        // The drone at Earth: its message given, the guest leaving at it, it flies off all the same (check_probe).
        var drone = NewGame(guests: 1, testTalks: false);
        drone.World.TalkLibrary = UrquanMeetingTests.Library.Value;
        var d1 = NewClient(1);
        drone.World.PutInOrbit("g1", SolStar, Earth);
        drone.World.Find("g1")!.Ship.Ip!.ReturnFromOrbit();
        FramesUntil(drone.Host, () => drone.World.SystemMeetings.Count > 0, 600, d1);
        var met = drone.World.SystemMeetings[0];
        Assert.Equal(MeetingStep.Closing, drone.World.MeetingOf("g1")?.Step);
        drone.Host.GuestLeft(1);
        Assert.Null(drone.World.MeetingOf("g1"));
        Assert.Equal(1, drone.World.Story!.Get("PROBE_MESSAGE_DELIVERED"));
        var probe = drone.World.SystemGroups!.Systems[SolStar].Groups.Single(g => g.Race == met.Race);
        Assert.Equal((IpGroup.Flee | IpGroup.IgnoreFlagship, (byte)0), (probe.Task, probe.DestLoc));
    }

    // A guest at its meeting's closing lines (a talk at once, ending as given) leaves, a frame passes, and it comes
    // back on a new connection and is sent what waited for it; then the checks (with its resource units before
    // and the group it met).
    // atLeave: checks as it leaves (the group as the leaving wrote it back, before frames move it on).
    private static void LeaveAtClosingAndComeBack(Segue end, string race, Action<Game, HyperEncounter> atLeave,
        Action<Game, Client, uint, HyperEncounter> check)
    {
        var game = NewGame(guests: 1);
        game.Init = Segue.Peace;
        game.End = end;
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var group = GroupBy(world, "g1", race);
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1);
        Assert.Equal(MeetingStep.Closing, world.MeetingOf("g1")?.Step);
        uint units = world.Find("g1")!.Ship.Hold.ResourceUnits;
        host.GuestLeft(1);
        atLeave(game, group);
        Assert.Null(world.MeetingOf("g1"));
        Assert.Empty(world.Battles);
        Frame(host, g1);
        Frame(host, g1);
        Assert.Equal(JoinResult.Rejoined, host.Hello(3, "g1", "Guest 1", Protocol.Version).Result);
        var again = NewClient(3);
        again.Session.PlayerId = "g1";
        Frame(host, again);
        Frame(host, again);
        check(game, again, units, group);
    }

    // A guest's meeting at its closing lines (a talk at once, ending as given): the game, the group, the meeting.
    private static (Game Game, HyperEncounter Group, Meeting Meeting) AtClosing(Segue end, string race)
    {
        var game = NewGame(guests: 1);
        game.Init = Segue.Peace;
        game.End = end;
        var g1 = NewClient(1);
        var group = GroupBy(game.World, "g1", race);
        FramesUntil(game.Host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(game.Host, g1);
        var m = game.World.MeetingOf("g1")!;
        Assert.Equal(MeetingStep.Closing, m.Step);
        return (game, group, m);
    }

    private static GameWorld SaveAndLoad(GameWorld world) =>
        HostSave.FromJson(HostSave.ToJson(world), SystemGroupTests.Systems.Value, TestContent.Shapes);

    // The live game as the save left it: the meeting waiting still, its group untouched, the lock held.
    private static void Unchanged(Game game, HyperEncounter group, Meeting m, string conversation, uint units, int flags, int ships)
    {
        Assert.Same(m, game.World.MeetingOf("g1"));
        Assert.Equal(MeetingStep.Closing, m.Step);
        Assert.Equal("g1", group.MeetingPlayer);
        Assert.Equal((flags, ships), (group.Flags, group.Ships.Count));
        Assert.Equal("g1", game.World.DialogueLocks!.Holder(conversation));
        Assert.Equal(units, game.World.Find("g1")!.Ship.Hold.ResourceUnits);
        Assert.False(game.World.Find("g1")!.Ship.Destroyed);
    }

    [ContentFact]
    public void ASaveAtTheClosingLinesCarriesTheTalksEnd()
    {
        // The owner, 2026-11-21 (question 13): the saved copy has the talk's end made, as leaving then makes it;
        // the live game goes on waiting for the player.
        HyperEncounter Saved(GameWorld loaded, HyperEncounter live) =>
            loaded.Encounters!.List.Single(e => e.Race == live.Race && e.LocX == live.LocX && e.LocY == live.LocY);

        // After a peace: written back re-forming and one-shot.
        var (game, group, m) = AtClosing(Segue.Peace, "SPATHI_SHIP");
        uint units = game.World.Find("g1")!.Ship.Hold.ResourceUnits;
        int flags = group.Flags, ships = group.Ships.Count;
        var loaded = SaveAndLoad(game.World);
        var e = Saved(loaded, group);
        Assert.Equal(HyperEncounter.OneShot | HyperEncounter.Reforming, e.Flags & (HyperEncounter.OneShot | HyperEncounter.Reforming));
        Assert.Equal(ships, e.Ships.Count);
        Assert.Null(loaded.MeetingOf("g1"));
        Unchanged(game, group, m, "SPATHI_CONVERSATION", units, flags, ships);
        // Going through the closing lines after it, the live game ends the meeting as ever.
        Assert.True(game.World.ClosingDone("g1", m.Id));
        Assert.Equal(HyperEncounter.OneShot, group.Flags & HyperEncounter.OneShot);

        // After an instant victory: the answerer paid, the group written back with none.
        (game, group, m) = AtClosing(Segue.Victory, "SLYLANDRO_SHIP");
        units = game.World.Find("g1")!.Ship.Hold.ResourceUnits;
        (flags, ships) = (group.Flags, group.Ships.Count);
        loaded = SaveAndLoad(game.World);
        uint bounty = (uint)(loaded.Story!.Rules.RaceShip("SLYLANDRO_SHIP").Cost >> 3);
        Assert.Equal(units + (uint)ships * bounty, loaded.Find("g1")!.Ship.Hold.ResourceUnits);
        Assert.Empty(Saved(loaded, group).Ships);
        Unchanged(game, group, m, "SLYLANDRO_CONVERSATION", units, flags, ships);

        // After a guest's surrender: its ship a wreck; the group re-forming, one-shot.
        (game, group, m) = AtClosing(Segue.Defeat, "URQUAN_SHIP");
        units = game.World.Find("g1")!.Ship.Hold.ResourceUnits;
        (flags, ships) = (group.Flags, group.Ships.Count);
        loaded = SaveAndLoad(game.World);
        var wreck = loaded.Find("g1")!.Ship;
        Assert.True(wreck.Destroyed);
        Assert.Equal(0, wreck.Hold.Crew);
        Assert.False(loaded.GameOver);
        Assert.Equal(HyperEncounter.OneShot, Saved(loaded, group).Flags & HyperEncounter.OneShot);
        Unchanged(game, group, m, "URQUAN_CONVERSATION", units, flags, ships);

        // After a hostile ending: no battle, the group as it was.
        (game, group, m) = AtClosing(Segue.Hostile, "SPATHI_SHIP");
        units = game.World.Find("g1")!.Ship.Hold.ResourceUnits;
        (flags, ships) = (group.Flags, group.Ships.Count);
        loaded = SaveAndLoad(game.World);
        e = Saved(loaded, group);
        Assert.Equal((flags & ~HyperEncounter.Reforming, ships), (e.Flags & ~HyperEncounter.Reforming, e.Ships.Count));
        Assert.Equal(0, e.Flags & (HyperEncounter.OneShot | HyperEncounter.Reforming));
        var saved = loaded.Find("g1")!.Ship;   // the player as it was: nothing of the talk's end made on it
        Assert.Equal((units, false), (saved.Hold.ResourceUnits, saved.Destroyed));
        Unchanged(game, group, m, "SPATHI_CONVERSATION", units, flags, ships);
    }

    [ContentFact]
    public void ASaveWithTwoMeetingsAtTheirClosingLinesCarriesBothEnds()
    {
        // g1's Spathi talk ends in peace, g2's probes in an instant victory; both wait at their closing lines.
        var game = NewGame(guests: 2);
        game.Init = Segue.Peace;
        game.End = Segue.Victory;
        var world = game.World;
        game.Own["SPATHI_SHIP"] = seed => RepeatTalk(world.Story!, 1, seed);
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        var spathi = GroupBy(world, "g1", "SPATHI_SHIP");
        var probes = GroupBy(world, "g2", "SLYLANDRO_SHIP");
        FramesUntil(game.Host, () => g1.Session.Talk is { Replies.Count: > 0 } && g2.Session.Talk is { Replies.Count: > 0 }, 300, g1, g2);
        g1.Session.PressMenu(MenuKey.Select);
        g2.Session.PressMenu(MenuKey.Select);
        Frame(game.Host, g1, g2);
        Assert.Equal((MeetingStep.Closing, MeetingStep.Closing), (world.MeetingOf("g1")?.Step, world.MeetingOf("g2")?.Step));
        uint units = world.Find("g2")!.Ship.Hold.ResourceUnits;
        var loaded = SaveAndLoad(world);
        HyperEncounter Saved(HyperEncounter live) =>
            loaded.Encounters!.List.Single(e => e.Race == live.Race && e.LocX == live.LocX && e.LocY == live.LocY);
        Assert.Equal(HyperEncounter.OneShot | HyperEncounter.Reforming, Saved(spathi).Flags & (HyperEncounter.OneShot | HyperEncounter.Reforming));
        Assert.Equal(2, Saved(spathi).Ships.Count);
        Assert.Empty(Saved(probes).Ships);
        uint bounty = (uint)(loaded.Story!.Rules.RaceShip("SLYLANDRO_SHIP").Cost >> 3);
        Assert.Equal(units + 2 * bounty, loaded.Find("g2")!.Ship.Hold.ResourceUnits);
        // Live: both still waiting, the groups and g2's units as they were.
        Assert.Equal((MeetingStep.Closing, MeetingStep.Closing), (world.MeetingOf("g1")?.Step, world.MeetingOf("g2")?.Step));
        Assert.Equal((0, 2), (spathi.Flags & HyperEncounter.OneShot, probes.Ships.Count));
        Assert.Equal(units, world.Find("g2")!.Ship.Hold.ResourceUnits);
    }

    [ContentFact]
    public void ASaveAtTheDronesMessageSendsItOffInTheSavedGame()
    {
        var game = NewGame(guests: 1, testTalks: false);
        game.World.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        game.World.PutInOrbit("g1", SolStar, Earth);
        game.World.Find("g1")!.Ship.Ip!.ReturnFromOrbit();
        FramesUntil(game.Host, () => game.World.SystemMeetings.Count > 0, 600, g1);
        var met = game.World.SystemMeetings[0];
        Assert.Equal(MeetingStep.Closing, game.World.MeetingOf("g1")?.Step);
        IpGroup Drone(GameWorld w) => w.SystemGroups!.Systems[SolStar].Groups.Single(g => g.Race == met.Race);
        var (task, dest) = (Drone(game.World).Task, Drone(game.World).DestLoc);
        var loaded = SaveAndLoad(game.World);
        Assert.Equal((IpGroup.Flee | IpGroup.IgnoreFlagship, (byte)0), (Drone(loaded).Task, Drone(loaded).DestLoc));
        Assert.Equal(1, loaded.Story!.Get("PROBE_MESSAGE_DELIVERED"));
        // The live drone waits for g1, as its meeting does.
        Assert.Equal((task, dest), (Drone(game.World).Task, Drone(game.World).DestLoc));
        Assert.Equal(MeetingStep.Closing, game.World.MeetingOf("g1")?.Step);
    }

    [ContentFact]
    public void TheFlagshipSurrenderingAtItsClosingLinesIsntSaved()
    {
        var game = NewGame(guests: 0);
        game.Init = Segue.Peace;
        game.End = Segue.Defeat;
        GroupBy(game.World, "h", "URQUAN_SHIP");
        FramesUntil(game.Host, () => game.World.MeetingOf("h") is { Step: MeetingStep.Talk, Talk.Replies.Count: > 0 }, 300);
        var m = game.World.MeetingOf("h")!;
        Assert.True(game.World.ChooseReply("h", 0, m.Round));
        Assert.Equal(MeetingStep.Closing, m.Step);
        Assert.True(game.World.FlagshipSurrendering);
        Assert.Throws<InvalidOperationException>(() => HostSave.ToJson(game.World));   // the game over to come: its save kept
        // The host's save (the autosave's, quitting's): none, as once the flagship is lost; nothing thrown.
        Assert.Null(game.Host.SaveJson());
        Assert.False(game.World.GameOver);
        Assert.Equal(MeetingStep.Closing, m.Step);
    }

    [ContentFact]
    public void StartEndingBringsNoVictoryWhileTheFlagshipSurrenders()
    {
        // The endgame plan's item 6: the flagship waiting at the closing lines of a talk it surrendered in, the game
        // is being lost (its game over to come): --start-ending's frame coming then brings no victory, saying why,
        // and the surrender's game over follows once the lines are heard.
        var game = NewGame(guests: 0);
        game.Init = Segue.Peace;
        game.End = Segue.Defeat;
        GroupBy(game.World, "h", "URQUAN_SHIP");
        FramesUntil(game.Host, () => game.World.MeetingOf("h") is { Step: MeetingStep.Talk, Talk.Replies.Count: > 0 }, 300);
        var m = game.World.MeetingOf("h")!;
        Assert.True(game.World.ChooseReply("h", 0, m.Round));
        Assert.True(game.World.FlagshipSurrendering);
        Assert.False(game.World.FlagshipLost);   // not yet: once the lines are heard
        Assert.Equal("The victory comes at once (--start-ending)", game.Host.StartEnding());
        game.Host.Step(ShipInput.None);
        Assert.False(game.World.Won);
        Assert.Null(game.World.VictoryFlagship);
        Assert.Contains("--start-ending: no victory, the game being lost (its game over to come)", game.Log);
        Assert.False(game.World.WinTheGame());   // nor through the world, while the lines play
        Assert.False(game.World.GameOver);
        MeetingTests.HearClosing(game.World, "h");
        Assert.True(game.World.GameOver);
        Assert.Equal((false, GameLoss.Surrendered), (game.World.Won, game.World.Loss));
    }

    [ContentFact]
    public void TheDronesMessageIsShownToTheGuestItMet()
    {
        var game = NewGame(guests: 1, testTalks: false);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        var said = new List<string>();
        g1.Session.Logged += said.Add;
        world.PutInOrbit("g1", SolStar, Earth);
        world.Find("g1")!.Ship.Ip!.ReturnFromOrbit();   // in Earth's inner system, the drone orbiting there
        FramesUntil(host, () => world.SystemMeetings.Count > 0, 600, g1);
        Frame(host, g1);
        // Its talk begun and over in one frame (its message, no screen, no replies): the message whole on the
        // communication screen as the meeting's closing lines, the meeting waiting for g1 (item 11; question 10).
        var m = world.MeetingOf("g1")!;
        Assert.Equal(MeetingStep.Closing, m.Step);
        Assert.Equal(MeetingStep.Closing, Assert.Single(g1.Meetings)!.Step);
        var message = Assert.Single(g1.Talks)!;
        Assert.Equal((VisitStep.Meeting, "g1", ""), (message.Step, message.Replier, message.Said));
        Assert.NotEmpty(message.Lines);
        Assert.Empty(message.Replies);
        Assert.Equal(host.TalkFor("g1"), message, TalkViewSame.Instance);
        Assert.DoesNotContain(said, l => l.Contains(OneLine(message.Lines[0])));   // not a notice now
        Assert.Same(message, g1.Session.Talk);
        Assert.Equal(PlayerScreen.Comm, g1.Session.Screen);
        Assert.Equal(1, world.Story!.Get("PROBE_MESSAGE_DELIVERED"));
        // The lines playing, or heard again, or the summary open (the screen busy), hold it; once they've
        // played the last replay's three seconds run, two after a replay (DoLastReplay).
        // (The frames above had it played already: its three seconds were running.)
        for (int i = 0; i < 600; ++i)
            g1.Session.FollowClosing(true, FrameSeconds);
        Assert.Null(g1.Session.TakeClosingDone());
        g1.Session.FollowClosing(false, PlayerSession.AfterReplaySeconds - 0.5);
        g1.Session.FollowClosing(true, FrameSeconds);   // heard again
        g1.Session.FollowClosing(false, PlayerSession.AfterReplaySeconds - 0.25);
        Assert.Null(g1.Session.TakeClosingDone());
        Assert.Equal(MeetingStep.Closing, m.Step);
        // A done for another meeting changes nothing.
        host.GuestClosingDone(1, m.Id + 1);
        Assert.Equal(MeetingStep.Closing, m.Step);
        g1.Session.FollowClosing(false, 0.5);
        Assert.Equal(m.Id, g1.Session.TakeClosingDone());
        host.GuestClosingDone(1, m.Id);
        Assert.Null(world.MeetingOf("g1"));   // over: the drone flies off
        Assert.Null(g1.Session.TakeClosingDone());
        g1.Session.FollowClosing(false, 10);
        Assert.Null(g1.Session.TakeClosingDone());   // said once
        Frame(host, g1);
        Assert.Null(g1.Session.Meeting);
        Assert.Null(g1.Session.Talk);
        Assert.NotEqual(PlayerScreen.Comm, g1.Session.Screen);
    }

    private static string OneLine(string text) => text.Replace('\n', ' ').Replace('\r', ' ');

    private sealed class TalkViewSame : IEqualityComparer<TalkView?>
    {
        public static readonly TalkViewSame Instance = new();
        public bool Equals(TalkView? a, TalkView? b) => a is null ? b is null : a.Same(b);
        public int GetHashCode(TalkView? v) => 0;
    }

    [Fact]
    public void TheHostsEncounterScreenHasTheGameMenuAGuestsHasHailAndAttackOnly()
    {
        // The owner, 2026-11-21 (question 9): UQM's third entry, the game
        // menu, for the host; it opens the game menu over the screen (stage
        // 6a item 3) and chooses nothing.
        PlayerSession At(string id, bool host)
        {
            var s = new PlayerSession(SystemGroupTests.Systems.Value, null, id, 32);
            s.Observe(new WorldSnapshot(1, 2155, 2, 17, new[]
            {
                new ShipSnapshot(id, id, host, host ? ShipKind.Flagship : ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, Activity.Talk),
            }));
            s.ShowMeeting(new MeetingView(1, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) }));
            return s;
        }
        var h = At("h", true);
        Assert.Contains("> Hail <   Attack     Game menu", h.StatusLines());
        h.PressMenu(MenuKey.Up);   // round, from Hail to the last
        Assert.Equal(EncounterEntry.GameMenu, h.EncounterCursor);
        Assert.Contains("  Hail     Attack   > Game menu <", h.StatusLines());
        h.PressMenu(MenuKey.Select);
        Assert.Equal((GameMenuFrom.Encounter, GameMenuItem.Save), (h.GameMenu!.From, h.GameMenu.Selected));
        Assert.Null(h.TakeEncounterChoice());
        h.PressMenu(MenuKey.Down);   // the game menu's keys now
        Assert.Equal((GameMenuItem.Load, EncounterEntry.GameMenu), (h.GameMenu.Selected, h.EncounterCursor));
        h.PressMenu(MenuKey.Cancel);   // back to the screen, still up
        Assert.Null(h.GameMenu);
        Assert.Null(h.TakeEncounterChoice());
        h.PressMenu(MenuKey.Down);   // the screen still up: round to Hail
        Assert.Equal(EncounterEntry.Hail, h.EncounterCursor);
        h.PressMenu(MenuKey.Down);
        h.PressMenu(MenuKey.Select);
        Assert.Equal((1, EncounterAction.Attack), h.TakeEncounterChoice());

        // On the game menu as the player is no longer the host (review): the
        // cursor shown and pressed from Hail, Select choosing Hail.
        var was = At("h", true);
        was.PressMenu(MenuKey.Up);
        Assert.Equal(EncounterEntry.GameMenu, was.EncounterCursor);
        was.Observe(new WorldSnapshot(2, 2155, 2, 17, new[]
        {
            new ShipSnapshot("h", "h", false, ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, Activity.Talk),
        }));
        Assert.Contains("> Hail <   Attack", was.StatusLines());
        was.PressMenu(MenuKey.Select);
        Assert.Equal((1, EncounterAction.Hail), was.TakeEncounterChoice());

        var g = At("g1", false);
        Assert.Contains("> Hail <   Attack", g.StatusLines());
        Assert.DoesNotContain(g.StatusLines(), l => l.Contains("Game menu"));
        g.PressMenu(MenuKey.Up);
        Assert.Equal(EncounterEntry.Attack, g.EncounterCursor);
        g.PressMenu(MenuKey.Up);
        Assert.Equal(EncounterEntry.Hail, g.EncounterCursor);
    }

    [Fact]
    public void ANewMeetingsScreenStartsOnHailAndOneOffTheStarMapIsRefused()
    {
        var me = new PlayerSession(SystemGroupTests.Systems.Value, null, "g1", 32);
        me.Observe(new WorldSnapshot(1, 2155, 2, 17, new[]
        {
            new ShipSnapshot("g1", "g1", false, ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, Activity.Talk),
        }));
        var first = new MeetingView(1, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) });
        me.ShowMeeting(first);
        me.PressMenu(MenuKey.Down);
        Assert.Equal(EncounterEntry.Attack, me.EncounterCursor);
        me.ShowMeeting(first with { Step = MeetingStep.Talk });   // the same meeting on: where it was
        Assert.Equal(EncounterEntry.Attack, me.EncounterCursor);
        me.ShowMeeting(first with { Id = 2 });   // the next meeting's screen: on Hail, as UQM's starts
        Assert.Equal(EncounterEntry.Hail, me.EncounterCursor);
        me.PressMenu(MenuKey.Select);
        Assert.Equal((2, EncounterAction.Hail), me.TakeEncounterChoice());
        // A place not on this player's star map is refused, changing nothing.
        int stars = SystemGroupTests.Systems.Value.Map.Stars.Count;
        Assert.Throws<InvalidDataException>(() => me.ShowMeeting(first with { Id = 3, Star = stars }));
        Assert.Throws<InvalidDataException>(() => me.ShowMeeting(first with { Id = 3, Star = SolStar, Planet = 40 }));
        Assert.Throws<InvalidDataException>(() => me.ShowMeeting(first with { Id = 3, Planet = 2 }));
        Assert.Equal(2, me.Meeting!.Id);
        me.ShowMeeting(first with { Id = 3, Star = SolStar, Planet = Earth, Moon = 0 });
        Assert.Contains(me.StatusLines(), l => l.StartsWith("Encounter: 1 Spathi ship at "));
    }

    [ContentFact]
    public void AWinPayingNoSalvageTellsNoTallyAndNorDoesTheSaMatrasGuard()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        // An Androsynth: of no race of the full game's, it pays nothing (UQM's VictoryState -1: no tally).
        var wb = world.StartBattle("g1", Combat.AndrosynthShip.Id);
        Win(host, wb, g1, g2);
        var end = g1.Notices.Single(n => n.Kind == BattleNoticeKind.Ended);
        Assert.Equal((BattleOutcome.Won, 0u, 0, 0u), (end.Outcome, end.Salvage, end.Destroyed, end.Bounty));
        // The instant victory while the Ur-Quan guard the Sa-Matra wins nothing: no tally either.
        // (URQUAN_PROTECTING_SAMATRA the meeting's own, the endgame plan's item 2: set by hand.)
        game.Init = Segue.Peace;
        game.End = Segue.Victory;
        GroupBy(world, "g2", "SLYLANDRO_SHIP", ships: 2);
        FramesUntil(host, () => g2.Session.Talk is { Replies.Count: > 0 }, 300, g1, g2);
        world.MeetingOf("g2")!.ProtectingSaMatra = true;
        g2.Session.PressMenu(MenuKey.Select);
        FramesUntil(host, () => world.MeetingOf("g2") is null, 400, g1, g2);   // its closing lines gone through (item 11)
        Frame(host, g1, g2);
        Assert.Contains(game.Log, l => l.Contains("an instant victory that wins nothing"));
        Assert.DoesNotContain(g2.Notices, n => n.Kind == BattleNoticeKind.Ended);
    }

    // A battle won: each enemy ship destroyed once it's in and fighting.
    private static void Win(HostSession host, WorldBattle wb, params Client[] clients)
    {
        int inFor = 0;
        for (int i = 0; i < 3000 && wb.Outcome is null; ++i)
        {
            inFor = wb.Enemy.Ship is not null && wb.Enemy.RaceDesc is { CrewLevel: > 0 } ? inFor + 1 : 0;
            if (inFor > 30)
            {
                WorldBattleTests.Kill(wb.Battle, wb.Enemy);
                inFor = 0;
            }
            else if (wb.Outcome is null)
                wb.Enemy.WeaponCounter = wb.Enemy.SpecialCounter = 2;   // disarmed: nothing it does decides the test
            Frame(host, clients);
        }
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Frame(host, clients);
    }

    [ContentFact]
    public void APlayerDestroyedBeforeTheWinIsToldNoTally()
    {
        var game = NewGame();
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        GroupBy(world, "g1", "SPATHI_SHIP", ships: 1);
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1, g2);
        var m = world.MeetingOf("g1")!;
        g1.Session.PressMenu(MenuKey.Down);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1, g2);
        var wb = m.Battle!;
        // g2 flies into its marker and joins; destroyed once in, before the win.
        var at = world.Find("g1")!.Ship.Flight;
        world.Find("g2")!.Ship.Flight.PlaceAtUniverse(at.UniverseX, at.UniverseY);
        Assert.True(world.LetIntoBattle("g2"));
        FramesUntil(host, () => wb.FighterOf("g2")?.Starship.Ship is not null, 300, g1, g2);
        for (int i = 0; i < 30; ++i)
            Frame(host, g1, g2);
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("g2")!.Starship);
        FramesUntil(host, () => wb.FighterOf("g2")!.Exit is not null, 600, g1, g2);
        Win(host, wb, g1, g2);
        Assert.Equal(BattleExit.Destroyed, wb.FighterOf("g2")!.Exit);
        var mine = g1.Notices.Single(n => n.Kind == BattleNoticeKind.Ended);
        Assert.Equal((BattleOutcome.Won, 1), (mine.Outcome, mine.Destroyed));
        var theirs = g2.Notices.Single(n => n.Kind == BattleNoticeKind.Ended);
        Assert.Equal((BattleOutcome.Won, BattleExit.Destroyed, 0, 0u), (theirs.Outcome, theirs.Exit, theirs.Destroyed, theirs.Bounty));
    }

    [ContentFact]
    public void ALeaversMeetingAndClosingLinesArentSentAgainToItsNewConnection()
    {
        var game = NewGame(guests: 1);
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        // A first meeting's talk at once, ended in peace: its closing lines shown to g1, then gone through.
        game.Init = Segue.Peace;
        var first = GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1);
        Frame(host, g1);
        Assert.Equal((VisitStep.Meeting, MeetingStep.Closing), (host.TalkFor("g1")!.Step, world.MeetingOf("g1")!.Step));
        FramesUntil(host, () => world.MeetingOf("g1") is null, 400, g1);
        Assert.Null(host.TalkFor("g1"));
        Assert.Equal(HyperEncounter.OneShot, first.Flags & HyperEncounter.OneShot);   // a talk without a battle: one-shot
        // The next meeting's talk, ended hostile: g1 leaves at its closing lines and comes back on a new connection.
        game.Init = Segue.Hostile;
        game.End = Segue.Hostile;
        var second = GroupBy(world, "g1", "ZOQFOTPIK_SHIP");
        FramesUntil(host, () => world.MeetingOf("g1") is { Step: MeetingStep.Encounter }, 300, g1);
        Assert.Null(host.TalkFor("g1"));
        g1.Session.PressMenu(MenuKey.Select);
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 10, g1);
        g1.Session.PressMenu(MenuKey.Select);
        Frame(host, g1);
        Frame(host, g1);
        Assert.Equal(new[] { "Bye" }, host.TalkFor("g1")!.Lines);
        Assert.Equal("g1", world.DialogueLocks!.Holder("ZOQFOTPIK_CONVERSATION"));
        host.GuestLeft(1);
        // No battle starts (review round 1: the talk's end made, but no battle for a player gone): the group as it
        // was, as when everyone retreats before it (not one-shot), the lock let go.
        Assert.Null(world.MeetingOf("g1"));
        Assert.Null(world.DialogueLocks.Holder("ZOQFOTPIK_CONVERSATION"));
        Assert.Equal(0, second.Flags & HyperEncounter.OneShot);
        Assert.Null(second.MeetingPlayer);
        Assert.Empty(world.Battles);
        Assert.Equal(JoinResult.Rejoined, host.Hello(3, "g1", "Guest 1", Protocol.Version).Result);
        var again = NewClient(3);
        again.Session.PlayerId = "g1";
        Frame(host, again);
        Assert.Null(host.TalkFor("g1"));
        Assert.Empty(again.Talks);
        Assert.Empty(again.Meetings);
        // At a third meeting's screen it leaves again (the meeting dropped) and comes back: nothing is sent of it
        // (flying on, it may meet the group again: a new meeting, sent as any).
        GroupBy(world, "g1", "UMGAH_SHIP");
        FramesUntil(host, () => again.Session.Meeting is { OffersChoice: true }, 300, again);
        host.GuestLeft(3);
        Assert.Equal(JoinResult.Rejoined, host.Hello(4, "g1", "Guest 1", Protocol.Version).Result);
        Assert.Null(world.MeetingOf("g1"));
        Assert.DoesNotContain(host.MeetingUpdates(), u => u.Peer == 4);
        Assert.DoesNotContain(host.TalkUpdates(), u => u.Peer == 4);
    }

    [ContentFact]
    public void ARepliesAndAChoiceSentDuringAStoryTalkAreMadeAfterItAndItsClosingLinesShown()
    {
        var game = NewGame(guests: 3);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        var g3 = NewClient(3);
        var all = new[] { g1, g2, g3 };
        game.Own["ZOQFOTPIK_SHIP"] = seed => RepeatTalk(world.Story!, 20, seed);   // g2's: set after set
        // g1 and g2 in their meetings' talks (at once), g3 at its encounter screen.
        game.Init = Segue.Peace;
        GroupBy(world, "g1", "SPATHI_SHIP");
        GroupBy(world, "g2", "ZOQFOTPIK_SHIP");
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 } && g2.Session.Talk is { Replies.Count: > 0 }, 300, all);
        game.Init = Segue.Hostile;
        GroupBy(world, "g3", "UMGAH_SHIP");
        FramesUntil(host, () => g3.Session.Meeting is { OffersChoice: true }, 300, all);
        var m1 = world.MeetingOf("g1")!;
        var m3 = world.MeetingOf("g3")!;

        // g1 replies and g3 chooses as the host's opening visit with the Lunar base reported starts: a story talk.
        g1.Session.PressMenu(MenuKey.Select);
        g3.Session.PressMenu(MenuKey.Select);
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.CommanderMet = true;
        world.VisitStarbase(world.Host);
        Assert.True(world.StoryPaused);
        Frame(host, all);
        Frame(host, all);
        // Kept, not refused: the talk and the screen wait for the story.
        Assert.Contains("g1: reply 0", game.Log);
        Assert.Contains("g3: hail (made as the pause lifts)", game.Log);
        Assert.Equal((MeetingStep.Talk, false), (m1.Step, m1.Talk!.Ended));
        Assert.Equal(MeetingStep.Encounter, m3.Step);
        Assert.True(g1.Session.TalkShown && !g1.Session.Replying);   // shown the story's

        // The commander's talk, then the Ilwrath's, end in its fight (no story pause): both made then.
        Say(host, "comandr", "base_was_abandoned");
        Say(host, "ilwrath", "surrender", all);
        Assert.False(world.StoryPaused);
        var wb = world.Visit!.Fight!;
        Frame(host, all);
        Assert.Equal(MeetingStep.Closing, m1.Step);   // its closing lines on its screen (item 11)
        Assert.Equal(MeetingStep.Talk, m3.Step);
        Frame(host, all);
        Assert.Equal(VisitStep.Meeting, g1.Talks[^1]!.Step);
        Assert.Equal(new[] { "Bye" }, g1.Talks[^1]!.Lines);
        // Everyone was shown the Ilwrath's closing lines as they were held for the host; once it had heard them, g1 is
        // shown its own meeting's and g2 its talk again at once, the Ilwrath's not told a second time between.
        foreach (var g in new[] { g1, g2 })
            Assert.Equal((VisitStep.StoryClosing, "ilwrath"), (g.Talks[^2]!.Step, g.Talks[^2]!.Script));
        Assert.Equal(VisitStep.Meeting, g2.Talks[^1]!.Step);
        Assert.Equal(VisitStep.Meeting, g2.Session.Talk!.Step);
        // g1 goes through its own closing lines and its meeting is over: the Ilwrath's lines aren't sent again
        // (item 11, review round 1: they were, as a second notice), nor said again.
        string ilwrathLine = OneLine(g1.Talks[^2]!.Lines[0]);
        int said = g1.Said.Count;
        Assert.True(host.ClosingDone("g1", m1.Id));   // as its client says it (quicker than its wait: the fight goes on)
        Frame(host, all);
        Frame(host, all);
        Assert.Null(world.MeetingOf("g1"));
        Assert.All(all, g => Assert.DoesNotContain(g.Talks, t => t is { Step: VisitStep.Done, Script: "ilwrath" }));
        Assert.Null(g1.Talks[^1]);
        Assert.Null(host.TalkFor("g1"));
        Assert.DoesNotContain(g1.Said.Skip(said), l => l.Contains(ilwrathLine, StringComparison.Ordinal));
        // g2 answers set after set in its talk during the fight, while the story's waits.
        var m2 = world.MeetingOf("g2")!;
        for (int i = 0; i < 4; ++i)
        {
            g2.Session.PressMenu(MenuKey.Select);
            Frame(host, all);
            Frame(host, all);
        }
        Assert.Equal(5, m2.Talk!.Offers);

        // The fight won, the alliance's story talk to its end.
        var visit = world.Visit!;
        Win(host, wb, all);
        Say(host, "comandr", "cook_their_butts");
        Say(host, "comandr", "name_2");
        for (int i = 0; i < StarbaseVisit.TimePassingFrames + 2; ++i)
            Frame(host, all);
        Say(host, "starbas", "goodbye_commander", all);
        Assert.Null(world.Visit);
        // No set of the story's shares its number with one of g2's meeting's (each set numbered by the game's one counter).
        var storySets = visit.Rounds().ToList();
        Assert.True(storySets.Count >= 4);
        Assert.Empty(storySets.Intersect(Sets(m2)));
        // g1, whose meeting closed during the fight, is shown the story's closing lines, not its meeting's again.
        var storyEnd = host.TalkFor("g1")!;
        Assert.Equal((VisitStep.Done, "starbas"), (storyEnd.Step, storyEnd.Script));
        Frame(host, all);
        Assert.Equal("starbas", g1.Talks[^1]!.Script);
        // g2, in its meeting's talk all along, saw them held; its talk comes straight after.
        Assert.Equal((VisitStep.StoryClosing, "starbas"), (g2.Talks[^2]!.Step, g2.Talks[^2]!.Script));
        Assert.Equal(VisitStep.Meeting, g2.Talks[^1]!.Step);
        Assert.Equal(VisitStep.Meeting, g2.Session.Talk!.Step);
    }

    [ContentFact]
    public void AnAttackHeldThroughAStoryTalkIsMadeAfterItsLastWordsWhichArentToldAgain()
    {
        // Item 11, review round 5, as since the last words are held on the talk's screen (2026-12-23): an attack held
        // through the story is made once they've been heard, and they aren't sent again over the battle.
        var game = NewGame(guests: 1);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        GroupBy(world, "g1", "UMGAH_SHIP");
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1);
        var m = world.MeetingOf("g1")!;
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.CommanderMet = true;
        world.VisitStarbase(world.Host);
        Assert.True(world.StoryPaused);
        g1.Session.PressMenu(MenuKey.Down);
        g1.Session.PressMenu(MenuKey.Select);   // Attack, held through the story
        Frame(host, g1);
        Assert.Contains("g1: attack (made as the pause lifts)", game.Log);
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Say(host, "comandr", "base_was_abandoned");
        Say(host, "ilwrath", "surrender", g1);
        Assert.False(world.StoryPaused);
        Assert.Equal((VisitStep.StoryClosing, "ilwrath"), (g1.Talks[^1]!.Step, g1.Talks[^1]!.Script));
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Frame(host, g1);
        Assert.Equal(MeetingStep.Battle, m.Step);
        Frame(host, g1);
        Assert.DoesNotContain(g1.Talks, t => t is { Step: VisitStep.Done, Script: "ilwrath" });
        Assert.Null(g1.Session.Talk);
    }

    [ContentFact]
    public void AWatchersSongFadesAtAStorysHeldLastWordsAsItsRepliersDoes()
    {
        // comm.c's end of a talk fades its music for everyone it's shown to, not only who answers.
        var game = NewGame(guests: 2);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.CommanderMet = true;
        world.VisitStarbase(world.Find("g1")!);
        Frame(host, g1, g2);
        var both = new[] { g1, g2 };
        Assert.Equal(new[] { true, false }, both.Select(g => g.Session.Replying));
        Assert.All(both, g => Assert.Equal((Audio.MusicPlace.Comm, false), (g.Session.MusicScene().Place, g.Session.MusicScene().Closing)));
        Say(host, "comandr", "base_was_abandoned", g1, g2);
        Assert.All(both, g => Assert.Equal((VisitStep.StoryClosing, true), (g.Session.Talk!.Step, g.Session.MusicScene().Closing)));
        Frame(host, g1, g2);   // the Ilwrath's
        Assert.All(both, g => Assert.False(g.Session.MusicScene().Closing));
    }

    [ContentFact]
    public void AStoryPausesHeldLastWordsArentToldAgainOverAMeetingsTalk()
    {
        // The finale's talks (the cavalry's, the pep talk's), which are no visit's: g1, in its own meeting's talk, sees
        // them held, then its talk, with no talk over between.
        var game = NewGame(guests: 1);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        game.Init = Segue.Peace;
        GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1);
        var pause = world.StartStoryPause(world.Host, "a test's talk", 0, "rebel", race: "YEHAT_REBEL_SHIP",
            activity: TalkActivity.InLastBattle, holdsClosing: true)!;
        for (int i = 0; i < 20 && pause.Step != VisitStep.StoryClosing; ++i)
            Assert.True(world.ChooseReply("h", 0));
        Frame(host, g1);
        Assert.Equal((VisitStep.StoryClosing, "rebel"), (g1.Session.Talk!.Step, g1.Session.Talk.Script));
        Assert.True(world.StoryClosingDone("h", pause.Round));
        Frame(host, g1);
        Frame(host, g1);
        Assert.Equal((VisitStep.Meeting, VisitStep.StoryClosing), (g1.Talks[^1]!.Step, g1.Talks[^2]!.Step));
        Assert.DoesNotContain(g1.Talks, t => t is { Step: VisitStep.Done });
    }

    [ContentFact]
    public void ATalkStraightAfterABattleWaitsForItsTally()
    {
        // The Zoq-Fot-Pik's rescue: the Kohr-Ah's ship beaten (UninitEncounter's tally), then their talk (genzoq.c).
        var game = NewGame(guests: 1, testTalks: false);
        var host = game.Host;
        var world = game.World;
        world.EncounterRaces = new HashSet<string>();
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.Story!.Set("ZOQFOT_DISTRESS", 1);
        var g1 = NewClient(1);
        var me = g1.Session;
        Frame(host, g1);
        world.PutInOrbit("g1", world.Systems!.Map.Stars.Single(s => s.Special == "ZOQFOT_DEFINED").Number, 0);
        var m = world.MeetingOf("g1")!;
        FramesUntil(host, () => me.Meeting is { OffersChoice: true }, 60, g1);
        Assert.True(world.EncounterChoice("g1", EncounterAction.Attack));
        FramesUntil(host, () => me.Screen == PlayerScreen.Battle, 600, g1);
        WorldTalkTests.WinTheBattle(world, m);
        FramesUntil(host, () => me.Tally is not null, 60, g1);
        for (int i = 0; i < 60; ++i)
        {
            Frame(host, g1);
            Assert.NotNull(me.Tally);
        }
        Assert.Equal((Activity.Talk, PlayerScreen.BattleWon), (me.Me!.Activity, me.Screen));
        var next = me.Meeting!;
        Assert.NotEqual(m.Id, next.Id);
        // The keys are the tally's, not the talk's behind it.
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);
        Assert.Null(me.TakeEncounterChoice());
        Assert.Null(me.TakeReply());
        // The host's story goes before it; the tally shows again after.
        world.CommanderMet = true;
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.VisitStarbase(world.Host);
        FramesUntil(host, () => me.StoryPaused, 5, g1);
        Frame(host, g1);
        Assert.Equal(PlayerScreen.Comm, me.Screen);
        Say(host, "comandr", "base_was_abandoned");
        Say(host, "ilwrath", "surrender");
        FramesUntil(host, () => !me.StoryPaused, 5, g1);
        Assert.Equal(PlayerScreen.BattleWon, me.Screen);
        // A skip with no talk fades over the tally, the talk behind it still unseen.
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's skip", 1));
        FramesUntil(host, () => me.TalklessSkip, 5, g1);
        Assert.Equal(PlayerScreen.BattleWon, me.Screen);
        Assert.Contains("Time passes...", me.StatusLines());
        FramesUntil(host, () => !me.StoryPaused, 1000, g1);
        Assert.Equal(PlayerScreen.BattleWon, me.Screen);
        me.CloseTally();
        Assert.Equal(next.Id, me.Meeting!.Id);
        Assert.Contains(me.Screen, new[] { PlayerScreen.Encounter, PlayerScreen.Comm });
    }

    [ContentFact]
    public void AStoryTalksRepliesPassedToAPlayerInTheirMeetingsTalkAreTheirsToSay()
    {
        var game = NewGame(guests: 1);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        game.Init = Segue.Peace;
        GroupBy(world, "h", "SPATHI_SHIP");
        FramesUntil(host, () => world.MeetingOf("h") is { Step: MeetingStep.Talk, Talk.Replies.Count: > 0 }, 300, g1);
        var m = world.MeetingOf("h")!;
        // g1 starts the opening's story talk; the host's --meeting-replies wait for it, not held one after another.
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.CommanderMet = true;
        world.VisitStarbase(world.Find("g1")!);
        Assert.True(world.StoryPaused);
        host.MeetingReplies.Enqueue(0);
        for (int i = 0; i < 3; ++i)
            Frame(host, g1);
        Assert.Single(host.MeetingReplies);
        Assert.Equal(MeetingStep.Talk, m.Step);
        host.MeetingReplies.Clear();   // the host replies by hand from here
        // g1 leaves: the story's replies pass to the host, in its meeting's talk, who is shown the story and says it.
        host.GuestLeft(1);
        Assert.Same(world.Host, world.Visit!.Replier);
        var shown = host.TalkFor("h")!;
        Assert.Equal(("comandr", "h"), (shown.Script, shown.Replier));
        // During the host's pause it says the story's reply and its meeting's: each held, neither replacing the other.
        int meetingRound = m.Round, sets = m.Talk!.Offers;
        Assert.NotEqual(meetingRound, world.Visit.Round);
        Assert.True(host.TogglePause());
        Say(host, "comandr", "base_was_abandoned");
        Assert.True(host.ChooseReply("h", meetingRound, 0));
        Assert.Equal(2, world.HeldReplies.Count(h => h.Id == "h"));   // the meeting's beside the story's
        Say(host, "comandr", "base_was_abandoned");   // said again: it replaces its own, not the meeting's
        Assert.Equal(new[] { world.Visit.Round, meetingRound }.Order(), world.HeldReplies.Where(h => h.Id == "h").Select(h => h.Round!.Value).Order());
        Assert.Equal("comandr", host.TalkFor("h")!.Script);
        Assert.True(host.TogglePause());
        // The story's made as the pause lifts (his last words heard, the Ilwrath's talk); the meeting's waits for the story's end.
        Assert.Equal(("comandr", VisitStep.StoryClosing), (host.TalkFor("h")!.Script, host.TalkFor("h")!.Step));
        world.Hear();
        Assert.Equal("ilwrath", host.TalkFor("h")!.Script);
        Assert.Equal((MeetingStep.Talk, sets), (m.Step, m.Talk.Offers));
        // The Ilwrath's answered: its fight has no starter (g1 gone), so the
        // opening is taken back, the story over, and the meeting's reply made.
        Say(host, "ilwrath", "surrender");
        Frame(host);
        Assert.False(world.StoryPaused);
        Assert.Contains(m.Talk.Events, e => e is ReplyChosen);
    }

    [ContentFact]
    public void AStoryRepliersMeetingReplyGoesToTheMeetingThoughItsSetCameAsTheStorysNumberOnceWould()
    {
        // The host in a meeting's talk offering set after set; g1 starts the
        // opening's story and fights its Ilwrath, the host answering its
        // meeting meanwhile (no story pause then); after the fight g1 leaves,
        // so the alliance's replies pass to the host. Counting on from each
        // talk's first round, the meeting's set and the story's came to the
        // same number here, and the meeting's reply went to the story.
        var game = NewGame(guests: 1);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        game.Own["SPATHI_SHIP"] = seed => RepeatTalk(world.Story!, 30, seed);
        GroupBy(world, "h", "SPATHI_SHIP");
        FramesUntil(host, () => world.MeetingOf("h") is { Step: MeetingStep.Talk, Talk.Offers: > 0 }, 300, g1);
        var m = world.MeetingOf("h")!;
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.Story!.Set("STARBASE_AVAILABLE", 0);
        world.CommanderMet = true;
        world.VisitStarbase(world.Find("g1")!);
        var visit = world.Visit!;
        Say(host, "comandr", "base_was_abandoned");
        Say(host, "ilwrath", "surrender");
        var wb = visit.Fight!;
        for (int i = 0; i < Answers; ++i)
            Assert.True(host.ChooseReply("h", m.Round, 0));   // no pause in the fight: made at once
        Win(host, wb, g1);
        host.GuestLeft(1);
        Assert.Same(world.Host, visit.Replier);
        Assert.True(world.StoryPaused);
        int storyRound = visit.Round, meetingRound = m.Round, meetingSets = m.Talk!.Offers, storyEvents = visit.Talk!.Events.Count;
        // The meeting's reply (for its set) is the meeting's: held through the story, not said in it.
        Assert.True(host.ChooseReply("h", meetingRound, 0));
        Assert.Equal(storyEvents, visit.Talk.Events.Count);
        Assert.Contains(world.HeldReplies, h => h.Id == "h" && h.Round == meetingRound);
        // The story's reply is the story's.
        Say(host, "comandr", "cook_their_butts");
        Assert.Equal(meetingSets, m.Talk.Offers);
        Assert.NotEqual(storyRound, visit.Round);
        Assert.NotEqual(storyRound, meetingRound);   // the game's numbers: the two sets never one
    }

    // The meeting's sets the host answers during the fight: with three, the
    // meeting's set and the story's came to one number (4) as each talk
    // counted on from its own first round.
    private const int Answers = 3;

    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);

    // The story talk's replier (the host) says the reply with this phrase id.
    private static void Say(HostSession host, string script, string phrase, params Client[] shown)
    {
        var talk = host.World.Visit!.Talk!;
        int n = Scripts[script].PhraseNumber(phrase);
        int i = talk.Replies.Select(r => r.Phrase).ToList().IndexOf(n);
        Assert.True(i >= 0, $"{phrase} isn't offered");
        Assert.True(host.ChooseReply(host.World.Visit.Replier.Id, host.World.Visit.Round, i));
        if (shown.Length > 0)
            Frame(host, shown);   // the last words of a talk it ended, held for its replier, on their screens
        host.World.Hear();
    }

    // ---- story pauses (stage 3c item 2)

    [ContentFact]
    public void TheKohrAhsVictoryIsShownOnEveryClientThenTheGameOverWithItsReason()
    {
        // Stage 3c item 4: every race dead, the Black Ur-Quan's last talk on every screen, its closing lines held
        // until the host's player (its replier) has gone through them; then the game over, saying why.
        var game = NewGame(guests: 2, testTalks: false);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        Frame(host, g1, g2);
        world.Story!.Set("KOHR_AH_KILLED_ALL", 1);   // as the genocide's last step sets it
        Frame(host, g1, g2);
        Assert.Null(host.SaveJson());
        foreach (var c in new[] { g1, g2 })
        {
            Assert.True(c.Session.StoryPaused);
            Assert.Equal((VisitStep.StoryClosing, "blackur", "h"), (c.Session.Talk!.Step, c.Session.Talk.Script, c.Session.Talk.Replier));
            Assert.True(c.Session.TalkShown);
            Assert.Equal(PlayerScreen.Comm, c.Session.Screen);
            Assert.False(c.Session.AtStoryClosingLines);   // the host's to go through
            Assert.False(c.Session.Replying && c.Session.Talk.Replies.Count > 0);
        }
        for (int i = 0; i < 300; ++i)
            Frame(host, g1, g2);   // the watchers' clients say nothing, however long
        Assert.False(world.GameOver);
        // The host's own client goes through them (the game's loop sends what its session says).
        var own = new PlayerSession(SystemGroupTests.Systems.Value, null, "h", TestContent.Shapes.HyperFlagship.Count);
        own.ShowTalk(TalkView.Decode(world.TalkFor("h")!.Encode()));
        Assert.True(own.AtStoryClosingLines);
        own.FollowClosing(busy: true, 10);   // while they play, nothing
        Assert.Null(own.TakeStoryClosingDone());
        own.FollowClosing(busy: false, PlayerSession.LastReplaySeconds + 0.1);
        int round = Assert.IsType<int>(own.TakeStoryClosingDone());
        Assert.Null(own.TakeStoryClosingDone());
        own.FollowClosing(busy: false, PlayerSession.LastReplaySeconds + 0.1);
        Assert.Null(own.TakeStoryClosingDone());   // said once, however long they go on being shown
        Assert.True(host.StoryClosingDone("h", round));
        Frame(host, g1, g2);
        Assert.True(world.GameOver);
        Frame(host, g1, g2);
        foreach (var c in new[] { g1, g2 })
        {
            Assert.True(c.Session.GameOver);
            Assert.Equal(GameLoss.KohrAhVictorious, c.Session.Loss);
            Assert.Equal(PlayerScreen.GameOver, c.Session.Screen);
            Assert.Contains(c.Notices, n => n.Describe() == "Game over: the Kohr-Ah have destroyed every race.");
        }
        Assert.Contains("A story pause for everyone: the Kohr-Ah have destroyed every race", game.Log);
        Assert.Contains("h: the story's closing lines heard", game.Log);
        Assert.Contains("Game over: the Kohr-Ah have destroyed every race", game.Log);
        var refused = host.Hello(9, "late", "Late", Protocol.Version);
        Assert.Equal(JoinResult.GameOver, refused.Result);
        Assert.Equal("The game is over: the Kohr-Ah have destroyed every race.", refused.Message);
    }

    [ContentFact]
    public void AStoryPauseIsShownOnEveryClientAndItsTalkAnsweredByItsReplierThroughTheirs()
    {
        var game = NewGame(guests: 2, testTalks: false);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        Frame(host, g1, g2);
        // A test's sequence: two days, then the commander's talk, g1 replying, fading in from the skip's black.
        var pause = world.StartStoryPause(world.Find("g1")!, "a test's pause", 2, "comandr", new() { ["STARBASE_VISITED"] = 0 },
            intro: StarbaseVisit.AfterTheDays)!;
        Frame(host, g1, g2);
        // The skip: every client paused for the story, shown the fade with no talk (its own screen stays under it).
        foreach (var c in new[] { g1, g2 })
        {
            Assert.True(c.Session.StoryPaused);
            Assert.Equal((VisitStep.TimePassing, ""), (c.Session.Talk!.Step, c.Session.Talk.Script));
            Assert.False(c.Session.TalkShown);
            Assert.NotEqual(PlayerScreen.Comm, c.Session.Screen);
            Assert.Contains("Time passes...", c.Session.StatusLines());
            Assert.DoesNotContain(c.Session.StatusLines(), l => l.StartsWith("The story's talk"));
        }
        FramesUntil(host, () => pause.Step == VisitStep.Story, TimeSkip.FadeFrames + 5, g1, g2);
        Frame(host, g1, g2);
        // The talk on everyone's communication screen, coming in as its sequence set it; g1 replies, g2 watches.
        foreach (var c in new[] { g1, g2 })
        {
            Assert.Equal((VisitStep.Story, "comandr", "g1"), (c.Session.Talk!.Step, c.Session.Talk.Script, c.Session.Talk.Replier));
            Assert.True(c.Session.TalkShown);
            Assert.Equal(PlayerScreen.Comm, c.Session.Screen);
            Assert.Equal(StarbaseVisit.AfterTheDays, c.Session.Talk.Screen!.Intro);
        }
        Assert.True(g1.Session.Replying);
        Assert.False(g2.Session.Replying);
        int talks = pause.Talk!.Events.OfType<ReplyChosen>().Count();
        g2.Session.PressMenu(MenuKey.Select);   // a watcher's choice does nothing
        Frame(host, g1, g2);
        Assert.Equal(talks, pause.Talk!.Events.OfType<ReplyChosen>().Count());
        for (int i = 0; i < 200 && world.Pause is not null; ++i)
        {
            g1.Session.PressMenu(MenuKey.Select);
            Frame(host, g1, g2);
        }
        Assert.Null(world.Pause);
        Frame(host, g1, g2);
        Assert.False(g2.Session.StoryPaused);
        Assert.False(g2.Session.TalkShown);
        // The host's log tells it, for headless runs: the pause, its skip, its talk and its end.
        int at = game.Log.IndexOf("A story pause for everyone: a test's pause");
        Assert.True(at >= 0);
        var log = game.Log.Skip(at).ToList();
        Assert.Equal("Time passes: every screen fades to black, then 2 days pass (no encounters meanwhile)", log[1]);
        Assert.StartsWith("2 days passed: it's 2155-", log[2]);
        Assert.Equal("The story's talk (comandr), g1 replying, shown to everyone", log[3]);
        Assert.Contains("  g1 chose reply 0", log);
        Assert.Contains("  The story's talk ends", log);
        Assert.Equal("The story pause is over: a test's pause", log.Last(l => l.StartsWith("The story pause")));
    }

    [Fact]
    public void UnderATalklessSkipAClientKeepsItsScreenAndIsGivenNoTalkKeys()
    {
        // Review round 1: a guest in its meeting's talk as a skip with no talk comes keeps that talk on its
        // communication screen under the fade (not the encounter screen), answers nothing and is told no keys; the
        // host in flight keeps its own screen. As the skip ends, the meeting's talk again.
        var game = NewGame(guests: 1);
        game.Init = Segue.Peace;
        var host = game.Host;
        var world = game.World;
        var g1 = NewClient(1);
        GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Talk is { Replies.Count: > 0 }, 300, g1);
        Assert.Equal(PlayerScreen.Comm, g1.Session.Screen);
        var meetingTalk = g1.Session.Talk;
        var pause = world.StartStoryPause(world.Find("g1")!, "a test's skip", 2)!;
        Frame(host, g1);
        Assert.True(g1.Session.StoryPaused && g1.Session.TalklessSkip);
        Assert.Equal(PlayerScreen.Comm, g1.Session.Screen);
        Assert.True(g1.Session.TalkShown);
        Assert.Same(meetingTalk, g1.Session.ShownTalk);
        Assert.False(g1.Session.Replying);   // the skip's replier, but nothing to answer
        Assert.Contains("Time passes...", g1.Session.StatusLines());
        Assert.DoesNotContain(g1.Session.StatusLines(), l => l.StartsWith("Esc:", StringComparison.Ordinal)
            || l.StartsWith("The story's talk", StringComparison.Ordinal));
        FramesUntil(host, () => world.Pause is null, TimeSkip.FadeFrames + 5, g1);
        Frame(host, g1);
        Assert.False(g1.Session.TalklessSkip);
        Assert.Equal(VisitStep.Meeting, g1.Session.ShownTalk!.Step);
        Assert.Equal(PlayerScreen.Comm, g1.Session.Screen);
        Assert.True(pause.Done);
        // The host's log tells the pause from start to end.
        Assert.Contains("A story pause for everyone: a test's skip", game.Log);
        Assert.Contains("The story pause is over: a test's skip", game.Log);
        game.Log.Clear();
        world.StartStoryPause(world.Host, "first", 1, then: _ => world.StartStoryPause(world.Host, "second", 1));
        for (int i = 0; i < 3 * TimeSkip.FadeFrames && (world.Pause is not null || !game.Log.Contains("The story pause is over: second")); ++i)
            Frame(host, g1);
        Assert.Equal(new[] { "A story pause for everyone: first", "The story pause is over: first",
            "A story pause for everyone: second", "The story pause is over: second" },
            game.Log.Where(l => l.StartsWith("A story pause", StringComparison.Ordinal) || l.StartsWith("The story pause", StringComparison.Ordinal)));
    }

    [ContentFact]
    public void UnderATalklessSkipTheEncounterScreenFlightAndTheCommandersTalkFromTheMenuStay()
    {
        // Review round 2: a guest at its encounter screen keeps it (not the communication screen), one docked in the
        // commander's talk from the menu keeps that talk on its communication screen (only under a general pause:
        // the visit's two weeks can't start while another player holds the commander's lock), and one flying keeps
        // its flight; as the skip ends, each as before.
        var game = NewGame(guests: 2);
        var host = game.Host;
        var world = game.World;
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        var g1 = NewClient(1);
        var g2 = NewClient(2);
        GroupBy(world, "g1", "SPATHI_SHIP");
        FramesUntil(host, () => g1.Session.Meeting is { OffersChoice: true }, 300, g1, g2);
        Assert.Equal(PlayerScreen.Encounter, g1.Session.Screen);
        Assert.Equal(PlayerScreen.Hyperspace, g2.Session.Screen);
        // g2 flies; then docked in the commander's talk.
        var pause = world.StartStoryPause(world.Host, "a test's skip", 1)!;
        Frame(host, g1, g2);
        Assert.True(g1.Session.TalklessSkip && g2.Session.TalklessSkip);
        Assert.Equal(PlayerScreen.Encounter, g1.Session.Screen);
        Assert.False(g1.Session.TalkShown);
        Assert.Equal(PlayerScreen.Hyperspace, g2.Session.Screen);
        FramesUntil(host, () => world.Pause is null, TimeSkip.FadeFrames + 5, g1, g2);
        world.PutInOrbit("g2", SolStar, Earth, 1);
        world.Find("g2")!.Ship.Ip!.ReturnFromOrbit();
        world.VisitStarbase(world.Find("g2")!);
        Assert.Equal(GameWorld.CommanderTalk.Started, world.TalkToCommander("g2", out _));
        FramesUntil(host, () => g2.Session.Talk is { Step: VisitStep.MenuTalk }, 10, g1, g2);
        Assert.Equal(PlayerScreen.Comm, g2.Session.Screen);
        var menuTalk = g2.Session.Talk;
        world.StartStoryPause(world.Host, "another skip", 1);
        Frame(host, g1, g2);
        Assert.True(g2.Session.TalklessSkip);
        Assert.Equal(PlayerScreen.Comm, g2.Session.Screen);
        Assert.Same(menuTalk, g2.Session.ShownTalk);
        Assert.False(g2.Session.Replying);
        FramesUntil(host, () => world.Pause is null, TimeSkip.FadeFrames + 5, g1, g2);
        Frame(host, g1, g2);
        Assert.Equal(VisitStep.MenuTalk, g2.Session.ShownTalk!.Step);
        Assert.Equal(PlayerScreen.Comm, g2.Session.Screen);
        Assert.Equal(PlayerScreen.Encounter, g1.Session.Screen);
        Assert.True(pause.Done);
    }

    [Fact]
    public void ThePausesTakenAndOverBetweenTwoOfTheHostsFramesAreLogged()
    {
        // Review round 2: LogStory's path for a pause it never saw going on: taken and over between two of its
        // calls (the world stepped on its own meanwhile), told whole as it next looks.
        var game = NewGame(guests: 0);
        var host = game.Host;
        var world = game.World;
        host.Step(ShipInput.None);
        game.Log.Clear();
        var pause = world.StartStoryPause(world.Host, "unseen", 2)!;
        for (int i = 0; i < TimeSkip.FadeFrames; ++i)
            world.Step();
        Assert.True(pause.Done);
        host.Step(ShipInput.None);
        var c = world.Clock;
        Assert.Equal(new[]
        {
            "A story pause for everyone: unseen",
            "Time passes: every screen fades to black, then 2 days pass (no encounters meanwhile)",
            $"2 days passed: it's {c.Year:D4}-{c.Month:D2}-{c.Day:D2}",
            "The story pause is over: unseen",
        }, game.Log.Where(l => l.Contains("unseen") || l.StartsWith("Time passes") || l.StartsWith("2 days")));
    }

    // ---- one player, as before

    [ContentFact]
    public void TheHostAloneMeetsThroughItsOwnSession()
    {
        var game = NewGame(guests: 0);
        var host = game.Host;
        var world = game.World;
        var me = new PlayerSession(SystemGroupTests.Systems.Value, null, "h", TestContent.Shapes.HyperFlagship.Count);
        GroupBy(world, "h", "SPATHI_SHIP");
        // The host's game: its own world's meeting and talk shown each frame, its choice and reply made at once.
        void HostFrame()
        {
            if (me.TakeReply() is var (round, index))
                host.ChooseReply("h", round, index);
            if (me.TakeEncounterChoice() is var (meeting, action))
                host.ChooseEncounter("h", meeting, action);
            if (me.TakeClosingDone() is int closed)
                host.ClosingDone("h", closed);
            me.Observe(host.Step(ShipInput.None));
            me.ShowMeeting(host.MeetingFor("h"));
            me.ShowTalk(host.TalkFor("h"));
            foreach (var n in host.TakeBattleNotices().Host)
                me.ShowBattleNotice(n);
            me.FollowClosing(false, FrameSeconds);
        }
        for (int i = 0; i < 300 && me.Meeting is not { OffersChoice: true }; ++i)
            HostFrame();
        Assert.Equal(PlayerScreen.Encounter, me.Screen);
        me.PressMenu(MenuKey.Select);
        HostFrame();
        Assert.Equal(PlayerScreen.Comm, me.Screen);
        Assert.Equal(new[] { "What?" }, me.Talk!.Replies);
        me.PressMenu(MenuKey.Select);
        HostFrame();
        HostFrame();
        // The closing lines on the communication screen as UQM's (item 11), the game going on once they've played.
        Assert.Equal(MeetingStep.Closing, world.MeetingOf("h")!.Step);
        Assert.Equal(PlayerScreen.Comm, me.Screen);
        Assert.Equal(new[] { "Bye" }, me.Talk!.Lines);
        Assert.True(me.AtClosingLines);
        for (int i = 0; i < 400 && world.MeetingOf("h") is not null; ++i)
            HostFrame();
        HostFrame();
        Assert.Null(world.MeetingOf("h"));
        Assert.Null(me.Meeting);
        Assert.Null(me.Talk);
        Assert.Contains("h: the closing lines heard", game.Log);
        Assert.Contains("h: hail", game.Log);
        Assert.Contains("h: reply 0", game.Log);
        // Alone, told nothing of it in words (item 9's notices are for the others).
        Assert.Empty(host.TakeBattleNotices().Host);
    }
}
