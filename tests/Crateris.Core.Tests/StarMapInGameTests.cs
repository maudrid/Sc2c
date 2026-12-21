// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using static Crateris.Core.Tests.StoryPickupsTests;

namespace Crateris.Core.Tests;

/// <summary>
/// The star map in the game (stage 6b item 7): its clock (14 of UQM's ticks
/// a frame at 60 frames a second, through the display's jitter), the
/// player's map (the spheres' walk before the first turn, any key cutting
/// it short, the opening's drawing after it, the host's autopilot copied in
/// only as it changes), the others on the map (co-op rule 11: Tab's choice,
/// the cursor following it, Enter at its place at that moment), the
/// session's map (opened by the hyperspace, system and orbit menus'
/// Starmap, its keys, the messages to the host, closed by Esc back to
/// flight or orbit's menu and as the ship leaves where it was opened, no
/// keys or frames under the pauses, the ship given none meanwhile), and the
/// script's map keys.
/// </summary>
[Trait("Topic", "hyperspace")]
public class StarMapInGameTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private const int SolStar = 82, Earth = 2, Luna = 1;
    private static readonly (short X, short Y) SolPlace = (1752, 1450);

    private static readonly Lazy<(Names Names, UqmFont Tiny)> Loaded =
        new(() => TestContent.With(p => (Names.Load(p), UqmFont.Load(p, "font.tiny"))));

    private static readonly Lazy<StarMap> Stars = new(() => StarMap.Load(DataDir));

    private static StarMapScreen NewScreen() =>
        new(Stars.Value, Loaded.Value.Names, null, StarMapText.MessageFits(Loaded.Value.Tiny));

    private static MenuKeys Key(string name) => MenuKeyBindings.Of(name);

    // ------------------------------------------------------------ the clock

    [Fact]
    public void TheClockRunsAFrameEachSixtiethOfASecondThroughJitterFourteenTicksEachAndDropsAStall()
    {
        var clock = new StarMapClock();
        Assert.Equal(14, StarMapClock.FrameTicks);
        // A display at 60 frames a second, each frame coming up to a quarter of one early or late: a frame each.
        var rng = new Random(7);
        double last = 0;
        for (int i = 1; i <= 600; ++i)
        {
            double at = (i + (rng.NextDouble() - 0.5) * 0.48) / 60;
            Assert.Equal(1, clock.Due(at - last));
            last = at;
            clock.Tick();
        }
        Assert.Equal(600 * 14, clock.Now);
        // A display at 144: a frame every other display frame or so, never two at once.
        int frames = 0;
        for (int i = 0; i < 144; ++i)
            frames += clock.Due(1.0 / 144);
        Assert.InRange(frames, 59, 61);
        // A stall of a second: at most four frames, the rest dropped.
        clock.Reset();
        Assert.Equal(StarMapClock.MostFrames, clock.Due(1.0));
        Assert.Equal(0, clock.Due(0));
        Assert.Equal(0, clock.Due(1.0 / 240));   // a quarter of a frame owed: none yet
        Assert.Equal(1, clock.Due(1.0 / 240));   // half: one
    }

    // ------------------------------------------------------------ the player's map

    private static StarMapState State((short X, short Y)? autopilot = null, IReadOnlyList<StarMapTarget>? targets = null) =>
        new(SolPlace, autopilot, 10000, false, targets ?? Array.Empty<StarMapTarget>());

    // Spheres: one race's known one, the actual one grown and moved (a walk of several frames).
    private static (KnownSphere[] Known, KnownSphere[] Actual) Spheres()
    {
        var known = new KnownSphere[3];
        var actual = new KnownSphere[3];
        known[1] = new KnownSphere(100, 3000, 3000);
        actual[1] = new KnownSphere(400, 3600, 3300);
        return (known, actual);
    }

    [ContentFact]
    public void TheSpheresWalkComesBeforeTheFirstTurnAnyKeyCutsItShortAndTheOpeningsDrawingFollowsIt()
    {
        var (known, actual) = Spheres();
        var map = new PlayerStarMap(NewScreen());
        map.Open(State(), false, new SphereWalk(known, actual), known);
        Assert.True(map.IsOpen);
        Assert.True(map.Walking);
        Assert.Empty(map.TakePaints());   // the opening's drawing waits for the walk's end
        Assert.Same(known, map.Spheres);
        int walked = 0;
        while (map.Walking)
        {
            Assert.Equal(StarMapStep.None, map.Frame(State()));
            var paints = map.TakePaints();
            if (map.Walking)
            {
                var p = Assert.Single(paints);
                Assert.NotNull(p.Walk);
                Assert.NotNull(p.Known);
                ++walked;
            }
            else
            {
                Assert.NotEmpty(paints);
                Assert.All(paints, p => Assert.NotNull(p.Draw));   // the opening's map, after the walk
                Assert.Equal(StarMapDrawKind.Map, paints[0].Draw!.Value.Kind);
            }
            Assert.True(walked < 1000);
        }
        Assert.True(walked > 3, $"{walked} redraws");
        Assert.Equal(actual, map.Spheres);
        Assert.Null(map.Screen.Title);   // no turn yet: the readout comes with the first
        map.Frame(State());
        Assert.NotNull(map.Screen.Title);

        // Again, a key pressed as it walks: the rest of the walk at once (UpdateMap's AnyButtonPress).
        map.Close(State());
        map.Open(State(), false, new SphereWalk(known, actual), known);
        map.Frame(State());
        map.Screen.Input.KeyDown(Key("Right"));
        int frames = 0;
        while (map.Walking && frames < 1000)
        {
            map.Frame(State());
            ++frames;
        }
        Assert.True(frames < walked, $"{frames} frames with a key, {walked} without");
        Assert.Equal(actual, map.Spheres);
        map.Screen.Input.KeyUp(Key("Right"));

        // In QuasiSpace (no walk): the opening's drawing at once.
        map.Close(State());
        map.Open(State(), true, null, known);
        Assert.False(map.Walking);
        Assert.NotEmpty(map.TakePaints());
    }

    [ContentFact]
    public void TheMapsTurnsAreNeverAsleepAtAFrameAndAHeldKeyMovesTheCursorAsUqmsDoes()
    {
        var map = new PlayerStarMap(NewScreen());
        map.Open(State(), true, null, Array.Empty<KnownSphere>());
        for (int i = 0; i < 120; ++i)
            Assert.Equal(0, (int)(map.Frame(State()) & StarMapStep.Asleep));
        // A held key: the gestalt repeat's accelerating moves, a turn each frame once it's at its fastest.
        var start = map.Screen.Cursor;
        map.Screen.Input.KeyDown(Key("Right"));
        var xs = new List<short>();
        for (int i = 0; i < 120; ++i)
        {
            map.Frame(State());
            xs.Add(map.Screen.Cursor.X);
        }
        map.Screen.Input.KeyUp(Key("Right"));
        Assert.True(xs[^1] > start.X);
        int movesAtTheEnd = xs.Skip(100).Zip(xs.Skip(99)).Count(p => p.First != p.Second);
        Assert.Equal(20, movesAtTheEnd);
    }

    [ContentFact]
    public void TheHostsAutopilotIsCopiedInOnlyAsItChanges()
    {
        var map = new PlayerStarMap(NewScreen());
        map.Open(State(), true, null, Array.Empty<KnownSphere>());
        map.Frame(State());
        // Enter: the autopilot set to the cursor (the ship's place: not at the own place in QuasiSpace? The cursor moved
        // first, so it isn't).
        map.Screen.Input.KeyDown(Key("Right"));
        map.Frame(State());
        map.Screen.Input.KeyUp(Key("Right"));
        map.Frame(State());
        map.Screen.Input.KeyDown(Key("Return"));
        var step = map.Frame(State());
        map.Screen.Input.KeyUp(Key("Return"));
        Assert.True((step & StarMapStep.AutopilotSet) != 0);
        var set = map.Screen.Autopilot;
        Assert.NotNull(set);
        // The host hasn't taken it yet: its snapshot still has none, and that doesn't overwrite the map's.
        for (int i = 0; i < 10; ++i)
            map.Frame(State());
        Assert.Equal(set, map.Screen.Autopilot);
        // The host's takes it: the same, nothing changes.
        map.Frame(State(set));
        Assert.Equal(set, map.Screen.Autopilot);
        // The host's changes (another player's? no: the guest's own script, or the host cleared it): copied in.
        map.Frame(State(((short)100, (short)200)));
        Assert.Equal(((short)100, (short)200), map.Screen.Autopilot);
        map.Frame(State());
        Assert.Null(map.Screen.Autopilot);
    }

    // ------------------------------------------------------------ the others on the map

    private static StarMapTarget Target(string key, short x, short y, StarMapTargetKind kind = StarMapTargetKind.Player) =>
        new(key, kind, $"{key}'s label", kind == StarMapTargetKind.Player ? key : null, x, y);

    [ContentFact]
    public void TabChoosesTheOthersInTurnTheCursorFollowsOneAsItMovesAndEnterSetsTheAutopilotThere()
    {
        var map = NewScreen();
        var a = Target("player:a", 3000, 3000);
        var b = Target("container:1", 5000, 6000, StarMapTargetKind.Container);
        map.Targets = new[] { a, b };
        map.Open(0, SolPlace, null, false, false);
        long now = 0;
        StarMapStep Turn()
        {
            var s = map.Step(now);
            now += 14;
            return s;
        }
        void Tap(string key)
        {
            map.Input.KeyDown(Key(key));
            Turn();
            map.Input.KeyUp(Key(key));
            Turn();
        }
        Turn();
        Assert.Null(map.Chosen);
        Tap("Tab");
        Assert.Equal(a, map.Chosen);
        Assert.Equal((a.X, a.Y), map.Cursor);
        Assert.Equal("player:a's label", map.Message!.Text);
        Assert.Equal(StarMapScreen.Coordinates((a.X, a.Y)), map.Title);
        Assert.StartsWith("Fuel: ", map.Status);
        // It moves: the cursor with it at the next turn.
        var moved = a with { X = 3100, Y = 2950 };
        map.Targets = new[] { moved, b };
        Turn();
        Assert.Equal((moved.X, moved.Y), map.Cursor);
        Assert.Equal(StarMapScreen.Coordinates((moved.X, moved.Y)), map.Title);
        // Tab again: the next; then round to the first.
        Tap("Tab");
        Assert.Equal(b, map.Chosen);
        Assert.Equal((b.X, b.Y), map.Cursor);
        Assert.Equal("container:1's label", map.Message!.Text);
        Tap("Tab");
        Assert.Equal(moved, map.Chosen);
        // Enter: the autopilot at its place at that moment (question 18).
        map.Targets = new[] { a with { X = 3200, Y = 2900 }, b };
        map.Input.KeyDown(Key("Return"));
        var step = Turn();
        map.Input.KeyUp(Key("Return"));
        Assert.True((step & StarMapStep.AutopilotSet) != 0);
        Assert.Equal(((short)3200, (short)2900), map.Autopilot);
        Turn();
        // A move lets it go: the cursor stays where the move takes it.
        Tap("Right");
        Assert.Null(map.Chosen);
        var after = map.Cursor;
        map.Targets = new[] { a with { X = 4000 }, b };
        Turn();
        Assert.Equal(after, map.Cursor);
        // Gone from the map: let go, the readout the cursor's own.
        Tap("Tab");
        Assert.Equal("player:a", map.Chosen!.Key);
        map.Targets = new[] { b };
        Turn();
        Assert.Null(map.Chosen);
        Assert.NotEqual("player:a's label", map.Message?.Text);
        // With none on the map, Tab does nothing but wait (UQM's).
        map.Targets = Array.Empty<StarMapTarget>();
        var at = map.Cursor;
        Tap("Tab");
        Assert.Equal(at, map.Cursor);
        Assert.Null(map.Chosen);
        // The search: its Tab is still its own (the next match), and it lets the choice go.
        map.Targets = new[] { b };
        Tap("Tab");
        Assert.NotNull(map.Chosen);
        Tap("/");
        Assert.True(map.Searching);
        Assert.Null(map.Chosen);
    }

    [ContentFact]
    public void TheOthersAreThePlayersWrecksAndTheirPlacesInTheMapsSpaceLabelledAsTheEdgeMarkers()
    {
        var world = NewGame(guests: 2);
        world.PutInSystem("host", SolStar);
        world.PutInSystem("g2", SolStar);
        world.PutInSystem("g1", SolStar);
        world.PutInHyperspace("g1");
        Frames(world, 100);
        var g1 = world.Find("g1")!.Ship;
        var snap = world.Snapshot();
        var names = Loaded.Value.Names;
        var fromG1 = StarMapTargets.Of(snap, "g1", false, Stars.Value, names.Cluster);
        Assert.DoesNotContain(fromG1, t => t.Player == "g1");
        var host = Assert.Single(fromG1, t => t.Player == "host");
        Assert.Equal(("player:host", StarMapTargetKind.Player, SolPlace.X, SolPlace.Y), (host.Key, host.Kind, host.X, host.Y));
        Assert.Equal($"Host: {names.Cluster(Stars.Value.Stars[SolStar])}", host.Label);
        Assert.Single(fromG1, t => t.Player == "g2");
        // From the host's: g1 in hyperspace, at its place, its name alone.
        var fromHost = StarMapTargets.Of(snap, "host", false, Stars.Value, names.Cluster);
        var seen = Assert.Single(fromHost, t => t.Player == "g1");
        var me = snap.Ships.Single(s => s.Id == "g1");
        Assert.Equal(("g1", (short)me.UniverseX, (short)me.UniverseY), (seen.Label, seen.X, seen.Y));
        // QuasiSpace's map: none of them (in hyperspace or a system).
        Assert.Empty(StarMapTargets.Of(snap, "host", true, Stars.Value, names.Cluster));
        // A wreck.
        world.Find("g2")!.Ship.Destroyed = true;
        var wreck = Assert.Single(StarMapTargets.Of(world.Snapshot(), "g1", false, Stars.Value, names.Cluster), t => t.Player == "g2");
        Assert.Equal(StarMapTargetKind.Wreck, wreck.Kind);
        Assert.StartsWith("g2 (wreck): ", wreck.Label);
        _ = g1;
    }

    // ------------------------------------------------------------ the session's map

    private static PlayerSession Session(GameWorld world, string id)
    {
        var me = new PlayerSession(SystemGroupTests.Systems.Value, Loaded.Value.Names, id, TestContent.Shapes.HyperFlagship.Count)
        {
            StarMapMessageFits = StarMapText.MessageFits(Loaded.Value.Tiny),
        };
        me.Observe(world.Snapshot());
        return me;
    }

    // The world a frame on, the player's map a few (its frames at 60 a second, the world's at 24).
    private static void Run(GameWorld world, PlayerSession me, int worldFrames = 1)
    {
        for (int i = 0; i < worldFrames; ++i)
        {
            Frames(world, 1);
            me.Observe(world.Snapshot());
            me.NextInput(ShipInput.None);
            me.Advance(1.0 / 24);
        }
    }

    // Each message the player's map sent, given to the host as it would be.
    private static List<StarMapMessage> Send(GameWorld world, PlayerSession me, string id)
    {
        var sent = me.TakeStarMapMessages().ToList();
        foreach (var m in sent)
            world.OnStarMap(id, m);
        return sent;
    }

    private static GameWorld GuestInHyperspace()
    {
        var world = NewGame();
        world.PutInSystem("guest", SolStar);
        world.PutInHyperspace("guest");
        Frames(world, 100);
        Assert.Equal(Activity.Hyperspace, world.Find("guest")!.Ship.Activity);
        return world;
    }

    private static void Tap(GameWorld world, PlayerSession me, string key)
    {
        me.StarMapKeyDown(Key(key));
        Run(world, me);
        me.StarMapKeyUp(Key(key));
        Run(world, me);
    }

    [ContentFact]
    public void TheHyperspaceMenusStarmapOpensTheMapItsEnterSetsTheGuestsAutopilotAndItsEscIsBackToFlight()
    {
        var world = GuestInHyperspace();
        var me = Session(world, "guest");
        var log = new List<string>();
        me.Logged += log.Add;
        // The radar (6b item 8) while the menu's closed: its box is the menu's.
        Assert.True(me.RadarShown);
        me.PressMenu(MenuKey.Cancel);
        Assert.False(me.RadarShown);
        Assert.Equal(OrbitMenuItem.Starmap, me.FlightMenu!.Selected);
        me.PressMenu(MenuKey.Select);
        Assert.True(me.StarMapOpen);
        Assert.False(me.RadarShown);
        Assert.Contains("The star map opened, its spheres walking", log);
        Assert.Equal(new[] { StarMapMessage.Opened }, Send(world, me, "guest"));
        // The menu under it takes no keys; the ship none.
        me.PressMenu(MenuKey.Down);
        Assert.Equal(OrbitMenuItem.Starmap, me.FlightMenu!.Selected);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        // The walk, then the readout in the SIS boxes.
        for (int i = 0; i < 200 && me.StarMap!.Walking; ++i)
            Run(world, me);
        Assert.False(me.StarMap!.Walking);
        Run(world, me);
        var readout = me.StarMapReadout!.Value;
        Assert.Equal(StarMapScreen.Coordinates(SolPlace), readout.Title);
        // Right, then Enter: the autopilot set there, sent to the host, who sets it.
        Tap(world, me, "Right");
        var cursor = me.StarMap!.Screen.Cursor;
        Assert.True(cursor.X > SolPlace.X);
        Tap(world, me, "Return");
        Assert.Equal(new[] { StarMapMessage.Set(cursor.X, cursor.Y) }, Send(world, me, "guest"));
        Run(world, me);
        Assert.Equal(cursor, world.Find("guest")!.Ship.Flight.Autopilot);
        Assert.Equal(cursor, me.StarMap!.Screen.Autopilot);
        // Escape: closed, back to flight, the host told; the keys the ship's once let go.
        me.StarMapKeyDown(Key("Escape"));
        Frames(world, 1);
        me.Observe(world.Snapshot());
        me.Advance(1.0 / 24);
        Assert.False(me.StarMapOpen);
        Assert.Null(me.StarMapReadout);
        Assert.Null(me.FlightMenu);
        Assert.True(me.RadarShown);
        Assert.Equal(new[] { StarMapMessage.Closed }, Send(world, me, "guest"));
        Assert.Contains("Back to flight", log);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.None));
        Assert.Equal(ShipInput.Thrust, me.NextInput(ShipInput.Thrust));
        me.StarMapKeyUp(Key("Escape"));
    }

    [ContentFact]
    public void TheMapClosesAsTheShipLeavesFlightOrItsPlaceAndFromOrbitAsItLeavesOrbitItsEscBackToTheOrbitMenu()
    {
        var world = GuestInHyperspace();
        var me = Session(world, "guest");
        me.PressMenu(MenuKey.Cancel);
        me.PressMenu(MenuKey.Select);
        Run(world, me, 3);
        Send(world, me, "guest");
        // Into a system: closed at once, the host told, the menu closed with it.
        world.PutInSystem("guest", SolStar);
        Run(world, me);
        Assert.False(me.StarMapOpen);
        Assert.Null(me.FlightMenu);
        Assert.False(me.RadarShown);   // no radar in a system (6b item 8)
        Assert.Equal(new[] { StarMapMessage.Closed }, Send(world, me, "guest"));

        // From the system menu, the ship put out of the system: its place changed, closed.
        Run(world, me, 30);
        me.PressMenu(MenuKey.Cancel);
        Assert.True(me.FlightMenu!.InSystem);
        me.PressMenu(MenuKey.Select);
        Assert.True(me.StarMapOpen);
        Run(world, me);
        world.PutInHyperspace("guest");
        Run(world, me);
        Assert.False(me.StarMapOpen);
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Closed }, Send(world, me, "guest"));

        // From orbit: Escape back to the orbit menu.
        world.PutInOrbit("guest", SolStar, Earth, Luna);
        Run(world, me);
        Assert.NotNull(me.OrbitMenu);
        me.PressMenu(MenuKey.Down);   // Starmap
        me.PressMenu(MenuKey.Select);
        Assert.True(me.StarMapOpen);
        Run(world, me, 3);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        for (int i = 0; i < 200 && me.StarMap!.Walking; ++i)
            Run(world, me);
        Tap(world, me, "Escape");
        Assert.False(me.StarMapOpen);
        Assert.NotNull(me.OrbitMenu);
        Assert.Equal(OrbitMenuItem.Starmap, me.OrbitMenu!.Selected);
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Closed }, Send(world, me, "guest"));
        // And again, orbit left meanwhile: closed.
        me.PressMenu(MenuKey.Select);
        Assert.True(me.StarMapOpen);
        Run(world, me);
        world.PutInSystem("guest", SolStar);
        Run(world, me);
        Assert.False(me.StarMapOpen);
        Assert.Equal(new[] { StarMapMessage.Opened, StarMapMessage.Closed }, Send(world, me, "guest"));
    }

    [ContentFact]
    public void UnderThePausesTheMapTakesNoKeysAndRunsNoFrames()
    {
        var world = GuestInHyperspace();
        var me = Session(world, "guest");
        me.PressMenu(MenuKey.Cancel);
        me.PressMenu(MenuKey.Select);
        for (int i = 0; i < 200 && me.StarMap!.Walking; ++i)
            Run(world, me);
        Run(world, me);
        Assert.True(me.StarMapHasKeys);
        Assert.True(world.SetHostPause(true));
        Run(world, me);
        Assert.False(me.StarMapHasKeys);
        long now = me.StarMap!.Clock.Now;
        var cursor = me.StarMap.Screen.Cursor;
        me.StarMapKeyDown(Key("Right"));
        Run(world, me, 5);
        me.StarMapKeyUp(Key("Right"));
        Assert.Equal(now, me.StarMap.Clock.Now);
        Assert.Equal(cursor, me.StarMap.Screen.Cursor);
        // A story pause too.
        world.SetHostPause(false);
        Run(world, me);
        Assert.True(me.StarMapHasKeys);
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's skip", 1));
        Run(world, me);
        Assert.False(me.StarMapHasKeys);
        now = me.StarMap.Clock.Now;
        Run(world, me, 3);
        Assert.Equal(now, me.StarMap.Clock.Now);
        Assert.True(me.StarMapOpen);
    }

    [ContentFact]
    public void AKeyLetGoAfterTheMapClosedIsntLeftHeldForAQuasiSpaceOpening()
    {
        // Review round 1: the Escape that closes the map comes up after it has closed; QuasiSpace's map doesn't flush
        // the keys as it opens (UpdateMap isn't run), so a key-up dropped would leave Cancel held, closing the next
        // map; a movement key held through an abort, the cursor drifting.
        var world = GuestInHyperspace();
        var me = Session(world, "guest");
        me.PressMenu(MenuKey.Cancel);
        me.PressMenu(MenuKey.Select);
        for (int i = 0; i < 200 && me.StarMap!.Walking; ++i)
            Run(world, me);
        me.StarMapKeyDown(Key("Escape"));
        Run(world, me);
        Assert.False(me.StarMapOpen);
        me.StarMapKeyUp(Key("Escape"));
        Run(world, me, 3);
        world.PutInQuasiSpace("guest", 5000, 5100);
        Run(world, me, 3);
        me.PressMenu(MenuKey.Cancel);
        me.PressMenu(MenuKey.Select);
        Assert.True(me.StarMapOpen);
        Assert.False(me.StarMap!.Walking);
        Run(world, me, 48);   // two seconds: past the repeat's every wait
        Assert.True(me.StarMapOpen);
        // A key held as the ship leaves (the abort), let go after: the next QuasiSpace map's cursor stays put.
        me.StarMapKeyDown(Key("Right"));
        Run(world, me);
        world.PutInSystem("guest", SolStar);
        Run(world, me);
        Assert.False(me.StarMapOpen);
        me.StarMapKeyUp(Key("Right"));
        world.PutInHyperspace("guest");
        Run(world, me, 100);
        world.PutInQuasiSpace("guest", 5000, 5100);
        Run(world, me, 3);
        me.PressMenu(MenuKey.Cancel);
        me.PressMenu(MenuKey.Select);
        Assert.True(me.StarMapOpen);
        Run(world, me);
        var at = me.StarMap!.Screen.Cursor;   // the first turn's (snapped to the star there)
        Run(world, me, 24);
        Assert.True(me.StarMapOpen);
        Assert.Equal(at, me.StarMap!.Screen.Cursor);
    }

    [ContentFact]
    public void PAndPauseAreTheHostsPauseOutsideTheSearchAndAlwaysUnderThePauseAndKeysGoNowhereUnderIt()
    {
        var world = GuestInHyperspace();
        var me = Session(world, "guest");
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: true, host: true));   // no map
        me.PressMenu(MenuKey.Cancel);
        me.PressMenu(MenuKey.Select);
        for (int i = 0; i < 200 && me.StarMap!.Walking; ++i)
            Run(world, me);
        Run(world, me);
        Assert.Equal(StarMapKey.Map, me.StarMapKeyFor(pauseKey: false, host: true));
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: true, host: true));    // the host's pause
        Assert.Equal(StarMapKey.Map, me.StarMapKeyFor(pauseKey: true, host: false));    // a guest's P: the map's
        // In the search, P is typed.
        Tap(world, me, "/");
        Assert.True(me.StarMap!.Screen.Searching);
        Assert.Equal(StarMapKey.Map, me.StarMapKeyFor(pauseKey: true, host: true));
        // Under the host's pause: P or Pause lifts it, search or not (review round 1: else nothing could), and the
        // other keys go nowhere.
        Assert.True(world.SetHostPause(true));
        Run(world, me);
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: true, host: true));
        Assert.Equal(StarMapKey.Nowhere, me.StarMapKeyFor(pauseKey: false, host: true));
        Assert.Equal(StarMapKey.Nowhere, me.StarMapKeyFor(pauseKey: true, host: false));
        // Under the host's pause, a rescue offer's screen over the map has the keys (review round 2).
        me.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "host"));
        Assert.NotNull(me.Rescue);
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: false, host: true));
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: false, host: false));
        Run(world, me);
        Assert.Null(me.Rescue);   // no wreck here: put away
        Assert.Equal(StarMapKey.Nowhere, me.StarMapKeyFor(pauseKey: false, host: true));
        // A story pause under the host's: what's over the map has them (review round 2).
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's skip", 1));
        Run(world, me);
        Assert.True(me.HostPaused && me.StoryPaused);
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: false, host: true));
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: false, host: false));
        // The story pause alone: the same.
        world.SetHostPause(false);
        Run(world, me);
        Assert.Equal(StarMapKey.Game, me.StarMapKeyFor(pauseKey: false, host: true));
    }

    [ContentFact]
    public void ContainersAndBattlesAreOnTheMapAtTheirPlacesBattlesOnlyOutsideQuasiSpace()
    {
        var names = Loaded.Value.Names;
        var sol = Stars.Value.Stars[SolStar];
        var snap = new WorldSnapshot(1, 2155, 2, 17, Array.Empty<ShipSnapshot>(),
            Containers: new[]
            {
                new ContainerSnapshot(1, "Ann", null, null, 40000, 50000, 2),
                new ContainerSnapshot(2, "Bob", SolStar, 2, 100, 200, 1),
                new ContainerSnapshot(3, "Cid", null, null, 40000, 50000, 0, Quasi: true),
            },
            Markers: new[]
            {
                new BattleMarkerSnapshot(7, null, null, 30000, 20000, "ilwrath"),
                new BattleMarkerSnapshot(8, SolStar, null, 10, 20, "spathi"),
            });
        string Race(string ship) => ship == "ilwrath" ? "Ilwrath" : "Spathi";
        var hyper = StarMapTargets.Of(snap, "me", false, Stars.Value, names.Cluster, Race);
        Assert.Equal(new[] { "container:1", "container:2", "battle:7", "battle:8" }, hyper.Select(t => t.Key));
        Assert.Equal(new StarMapTarget("container:1", StarMapTargetKind.Container, "Ann's container", null,
            Uqm.Units.LogXToUniverse(40000), Uqm.Units.LogYToUniverse(50000)), hyper[0]);
        Assert.Equal(new StarMapTarget("container:2", StarMapTargetKind.Container, $"Bob's container: {names.Cluster(sol)}", null,
            sol.X, sol.Y), hyper[1]);
        Assert.Equal(new StarMapTarget("battle:7", StarMapTargetKind.Battle, "battle: Ilwrath", null,
            Uqm.Units.LogXToUniverse(30000), Uqm.Units.LogYToUniverse(20000)), hyper[2]);
        Assert.Equal(new StarMapTarget("battle:8", StarMapTargetKind.Battle, $"battle: Spathi: {names.Cluster(sol)}", null,
            sol.X, sol.Y), hyper[3]);
        // Without the race names: the ship's id.
        Assert.Equal("battle: ilwrath", StarMapTargets.Of(snap, "me", false, Stars.Value, names.Cluster)[2].Label);
        // QuasiSpace's map: its own container alone, no battles.
        var quasi = StarMapTargets.Of(snap, "me", true, Stars.Value, names.Cluster, Race);
        var only = Assert.Single(quasi);
        Assert.Equal(("container:3", "Cid's container"), (only.Key, only.Label));
    }

    // ------------------------------------------------------------ the script

    [Fact]
    public void TheScriptsMapKeysGoDownAsTheirStepStartsAndUpAsTheNextStarts()
    {
        var script = InputScript.Parse("mapkey:Right:3,maptype:sol,mapkey:Return:1,none:1");
        Assert.Equal((3, MenuKeys.Right), (script.Steps[0].Frames, script.Steps[0].MapKey));
        var seen = new List<(MenuKeys, MenuKeys, string?)>();
        for (int i = 0; i < 7; ++i)
        {
            script.Next(out _, out _, out _, out _, out _, out _);
            seen.Add(script.MapKeys);
        }
        Assert.Equal(new (MenuKeys, MenuKeys, string?)[]
        {
            (MenuKeys.Right, MenuKeys.None, null),
            (MenuKeys.None, MenuKeys.None, null),
            (MenuKeys.None, MenuKeys.None, null),
            (MenuKeys.None, MenuKeys.Right, "sol"),
            (Key("Return"), MenuKeys.None, null),
            (MenuKeys.None, Key("Return"), null),
            (MenuKeys.None, MenuKeys.None, null),
        }, seen);
        // A key held at the script's end comes up.
        var last = InputScript.Parse("mapkey:Up:1");
        last.Next(out _, out _, out _, out _, out _, out _);
        last.Next(out _, out _, out _, out _, out _, out _);
        Assert.Equal((MenuKeys.None, MenuKeys.Up, (string?)null), last.MapKeys);
        foreach (var bad in new[] { "mapkey:Nope:1", "mapkey:Right:0", "mapkey:Right", "mapkey:Right:x", "maptype:" })
            Assert.Throws<ArgumentException>(() => InputScript.Parse(bad));
    }

    [ContentFact]
    public void AScriptOpensTheMapSetsTheAutopilotAndClosesIt()
    {
        var world = GuestInHyperspace();
        // (The keys let go between Right and Return: one pressed as the other's let go in the same frame keeps the
        // gestalt repeat's wait going, as UQM's does, so a tap of Return then would wait for it.)
        var script = InputScript.Parse("none:2,cancel:1,select:1,none:60,mapkey:Right:4,none:2,mapkey:Return:1,none:2,mapkey:Escape:1,none:4");
        var me = new PlayerSession(SystemGroupTests.Systems.Value, Loaded.Value.Names, "guest", TestContent.Shapes.HyperFlagship.Count,
            script);
        var log = new List<string>();
        me.Logged += log.Add;
        me.Observe(world.Snapshot());
        var sent = new List<StarMapMessage>();
        for (int i = 0; i < 90; ++i)
        {
            Frames(world, 1);
            me.Observe(world.Snapshot());
            me.NextInput(ShipInput.None);
            me.Advance(1.0 / 24);
            sent.AddRange(Send(world, me, "guest"));
        }
        Assert.False(me.StarMapOpen);
        Assert.Equal(3, sent.Count);
        Assert.Equal(StarMapMessage.Opened, sent[0]);
        Assert.Equal(StarMapMessage.Closed, sent[2]);
        var set = sent[1];
        Assert.Equal(StarMapMessageKind.Set, set.Kind);
        Assert.True(set.X > SolPlace.X);
        Assert.Equal((set.X, set.Y), world.Find("guest")!.Ship.Flight.Autopilot);
        Assert.Contains($"Star map: the autopilot set to {set.X}:{set.Y}", log);
    }
}
