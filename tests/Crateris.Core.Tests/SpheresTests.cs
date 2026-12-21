// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json.Nodes;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.World;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// Each player's known spheres (docs/plans/stage-6.md, 6b item 4, co-op
/// rule 12): a tracking call starts every player's copy (an absent
/// player's too) and marks the race in the story, which a new player's
/// copy starts from; a player's map opening outside QuasiSpace (the host
/// taking its Opened) updates their copy alone, a sphere shrunk to 0 no
/// longer tracked there; each player is sent their own copy only, on the
/// wire as it changes, and their client walks it to the story's actual
/// spheres (a guest with a copy sent a message of their own); the copies
/// are saved with the players; a take-back (an opening's) puts back the
/// copies it changed and the races' marks (a mark only where its interval
/// changed it), a copy made since keeping only marked races. The walk itself is
/// <see cref="SphereWalkTests"/>'.
/// </summary>
[Trait("Topic", "world")]
public class SpheresTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private const int Sol = 82;

    private static HostSession NewHost()
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, systems.Map), "host", "Host", systems, TestContent.Shapes);
        host.World.EncounterRaces = new HashSet<string>();
        host.World.Clock.FramesIntoDay = -1000000;
        host.World.Clock.FramesIntoRoll = -1000000;
        return host;
    }

    // A guest (peer 1) in hyperspace out of Sol.
    private static void GuestInHyperspace(HostSession host, string id = "guest", long peer = 1)
    {
        host.Hello(peer, id, id, Protocol.Version);
        host.World.UndockShown(id);
        ToHyperspace(host, id);
    }

    // Out of Sol into hyperspace (off QuasiSpace's side), the spin played.
    private static void ToHyperspace(HostSession host, string id)
    {
        var world = host.World;
        world.PutInSystem(id, Sol);
        world.PutInHyperspace(id);
        for (int i = 0; i < 100 && world.Find(id)!.Ship.AppearFrames > 0; ++i)
            host.Step(ShipInput.None);
        Assert.Equal(Activity.Hyperspace, world.Find(id)!.Ship.Activity);
    }

    private static StarMapRefusal Opened(HostSession host, long peer = 1) =>
        host.GuestStarMap(peer, StarMapMessage.Opened.Encode(), host.Game);

    // The snapshot as the host sends it to a viewer, a frame on, decoded.
    private static WorldSnapshot Sent(HostSession host, string viewer, WorldSnapshot? baseSnapshot = null)
    {
        host.Step(ShipInput.None);
        var world = host.World;
        var w = new WireWriter();
        SnapshotCodec.Encode(w, world.Snapshot(), baseSnapshot, viewer);
        return SnapshotCodec.Decode(w.Written.ToArray(), baseSnapshot);
    }

    [ContentFact]
    public void TrackingStartsEveryPlayersCopyAndANewPlayersCopyStartsFromTheMark()
    {
        var host = NewHost();
        var world = host.World;
        var story = world.Story!;
        GuestInHyperspace(host);
        world.Leave("guest");   // absent: their copy is started too
        Assert.False(world.Find("guest")!.Present);
        story.StartSphereTracking("ILWRATH_SHIP");
        story.StartSphereTracking("SPATHI_SHIP");
        var ilwrath = new KnownSphere(1, 48, 1700);
        Assert.Equal(ilwrath, story.KnownSphere("host", "ILWRATH_SHIP"));
        Assert.Equal(ilwrath, story.KnownSphere("guest", "ILWRATH_SHIP"));
        // The host's map opens: theirs only is updated.
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { LocX = 300, LocY = 1500, ActualStrength = 200 });
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { ActualStrength = 0 });
        Assert.Equal(StarMapRefusal.None, host.OnStarMap("host", StarMapMessage.Opened));
        Assert.Equal(new KnownSphere(200, 300, 1500), story.KnownSphere("host", "ILWRATH_SHIP"));
        Assert.Equal(default, story.KnownSphere("host", "SPATHI_SHIP"));   // shrunk to 0: no longer tracked there
        Assert.Equal(ilwrath, story.KnownSphere("guest", "ILWRATH_SHIP"));
        Assert.NotEqual(0, story.KnownSphere("guest", "SPATHI_SHIP").Strength);
        Assert.True(story.Fleet("SPATHI_SHIP").Tracked);   // the mark stays
        // A tracking call again starts the host's Spathi copy only if they're back (not at 0: nothing).
        story.StartSphereTracking("SPATHI_SHIP");
        Assert.Equal(default, story.KnownSphere("host", "SPATHI_SHIP"));
        // A player joining later: the marked races as tracking would start them now, at 1 at their centre; none
        // for a race shrunk to 0, none for one not marked.
        GuestInHyperspace(host, "late", 2);
        Assert.Equal(new KnownSphere(1, 300, 1500), story.KnownSphere("late", "ILWRATH_SHIP"));
        Assert.Equal(default, story.KnownSphere("late", "SPATHI_SHIP"));
        Assert.Equal(1, story.KnownSpheres("late").Count(k => k.Tracked));
        // A map's opening updates only the races tracked in that copy (UpdateMap walks only those): the Spathi back
        // to strength stay untracked for the host and the later player, marked though they are.
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { ActualStrength = 100 });
        Assert.Equal(StarMapRefusal.None, host.OnStarMap("host", StarMapMessage.Opened));
        Assert.Equal(StarMapRefusal.None, Opened(host, 2));
        Assert.Equal(default, story.KnownSphere("host", "SPATHI_SHIP"));
        Assert.Equal(default, story.KnownSphere("late", "SPATHI_SHIP"));
        Assert.Equal(new KnownSphere(200, 300, 1500), story.KnownSphere("late", "ILWRATH_SHIP"));
        // A copy, once made, is kept: rejoining doesn't start it again.
        host.Hello(1, "guest", "guest", Protocol.Version);
        Assert.Equal(ilwrath, story.KnownSphere("guest", "ILWRATH_SHIP"));
    }

    [ContentFact]
    public void AGuestsMapOpeningUpdatesTheirCopyOutsideQuasiSpaceOnlyAndNotTillAPauseLifts()
    {
        var host = NewHost();
        var world = host.World;
        var story = world.Story!;
        GuestInHyperspace(host);
        story.StartSphereTracking("ILWRATH_SHIP");
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { LocX = 300, LocY = 1500 });
        var started = new KnownSphere(1, 48, 1700);
        // Held (the host's pause; reading (hz)): nothing updated meanwhile; taken as it lifts, then updated.
        world.SetHostPause(true);
        Assert.Equal(StarMapRefusal.Held, Opened(host));
        Assert.Equal(started, story.KnownSphere("guest", "ILWRATH_SHIP"));
        world.SetHostPause(false);
        host.Step(ShipInput.None);
        var first = new KnownSphere(story.Fleet("ILWRATH_SHIP").ActualStrength, 300, 1500);
        Assert.Equal(first, story.KnownSphere("guest", "ILWRATH_SHIP"));
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { LocX = 400, LocY = 1400 });
        // In QuasiSpace: taken, nothing updated (pstarmap.c:1598).
        world.PutInQuasiSpace("guest", 6134, 5860);
        Assert.Equal(StarMapRefusal.None, Opened(host));
        Assert.Equal(first, story.KnownSphere("guest", "ILWRATH_SHIP"));
        // Back in hyperspace: updated, the host's copy left.
        ToHyperspace(host, "guest");
        long before = story.SpheresVersion;
        Assert.Equal(StarMapRefusal.None, Opened(host));
        var now = new KnownSphere(story.Fleet("ILWRATH_SHIP").ActualStrength, 400, 1400);
        Assert.Equal(now, story.KnownSphere("guest", "ILWRATH_SHIP"));
        Assert.Equal(started, story.KnownSphere("host", "ILWRATH_SHIP"));
        Assert.True(story.SpheresVersion > before);
        // Again, with nothing changed: nothing to change.
        before = story.SpheresVersion;
        Assert.Equal(StarMapRefusal.None, Opened(host));
        Assert.Equal(before, story.SpheresVersion);
    }

    [ContentFact]
    public void EachPlayerIsSentTheirOwnCopyAsItChangesAndTheirClientWalksIt()
    {
        var host = NewHost();
        var world = host.World;
        var story = world.Story!;
        GuestInHyperspace(host);
        // None tracked: no copy sent.
        var first = Sent(host, "guest");
        Assert.Null(first.SpheresOf("guest"));
        story.StartSphereTracking("ILWRATH_SHIP");
        var tracked = Sent(host, "guest", first);
        var mine = Assert.IsType<PlayerSpheres>(tracked.SpheresOf("guest"));
        Assert.Equal(new[] { new RaceSphere(story.Rules.RaceIndex("ILWRATH_SHIP"), 1, 48, 1700) }, mine.Known);
        Assert.Null(tracked.SpheresOf("host"));   // nobody else's
        Assert.Equal(new[] { new RaceSphere(story.Rules.RaceIndex("ILWRATH_SHIP"), 256, 48, 1700) }, tracked.Story!.Spheres);
        // Unchanged: the base's kept.
        var kept = Sent(host, "guest", tracked);
        Assert.Equal(mine, kept.SpheresOf("guest"));
        // The host's own copy changing changes nothing sent to the guest.
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { LocX = 300, LocY = 1500 });
        host.OnStarMap("host", StarMapMessage.Opened);
        var hostOpened = Sent(host, "guest", kept);
        Assert.Equal(mine, hostOpened.SpheresOf("guest"));
        Assert.Equal(new KnownSphere(256, 300, 1500), Sent(host, "host").SpheresOf("host")!.Of(story.Rules.RaceIndex("ILWRATH_SHIP")));

        // The guest's client: their map's walk goes from their copy to the actual spheres the story part carries.
        var me = new PlayerSession(SystemGroupTests.Systems.Value, null, "guest", 32);
        me.Observe(hostOpened);
        var walk = Assert.IsType<SphereWalk>(me.NewSphereWalk());
        int ilwrath = story.Rules.RaceIndex("ILWRATH_SHIP");
        Assert.Equal(new KnownSphere(1, 48, 1700), walk.Known[ilwrath]);
        while (walk.Frame(false) is not null)
        {
        }
        Assert.Equal(new KnownSphere(256, 300, 1500), walk.Known[ilwrath]);
        Assert.Equal(story.Rules.Races.Count, walk.Known.Count);
        // As the host's Opened sets it, sent back as their copy.
        Assert.Equal(StarMapRefusal.None, Opened(host));
        var opened = Sent(host, "guest", hostOpened);
        Assert.Equal(walk.Known[ilwrath], opened.SpheresOf("guest")!.Of(ilwrath));
        // In QuasiSpace: no walk.
        world.PutInQuasiSpace("guest", 6134, 5860);
        me.Observe(Sent(host, "guest", opened));
        Assert.Null(me.NewSphereWalk());
    }

    private static StoryState NewStory() =>
        StoryState.NewGame(StoryRules.Load(DataDir), new GameClock(2155, 2, 17));

    [Fact]
    public void ATakeBackPutsTheCopiesItChangedBack()
    {
        var story = NewStory();
        story.AddPlayerSpheres("host");
        story.StartSphereTracking("YEHAT_SHIP");
        var known = story.KnownSphere("host", "YEHAT_SHIP");
        Assert.Equal(1, known.Strength);
        var before = story.Save();
        // The host's copy changes (their map opening), the race still marked.
        Assert.True(story.UpdateMap("host"));
        Assert.NotEqual(known, story.KnownSphere("host", "YEHAT_SHIP"));
        var changes = StoryState.Changes.Between(before, story.Save());
        Assert.Equal(new[] { "host" }, changes.Known!.Keys);
        changes.TakeBackFrom(story);
        Assert.Equal(known, story.KnownSphere("host", "YEHAT_SHIP"));
        Assert.True(story.Fleet("YEHAT_SHIP").Tracked);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(before), System.Text.Json.JsonSerializer.Serialize(story.Save()));
    }

    [Fact]
    public void ATakeBackPutsBackOnlyTheRacesItChangedInACopy()
    {
        // The opening's two weeks marking a race (ADVANCE_PKUNK_MISSION, the Yehat) and so changing the host's copy,
        // then a guest's meeting after them, the opening still on (GameWorld.BeginTalk), marking the Spathi in every
        // copy, and the host's map opened, updating the races its copy tracks (the Ilwrath's, tracked before); the
        // two weeks taken back (an Undo, or a save through StoryWithout): the Yehat goes from the host's copy, the
        // Spathi and the Ilwrath stay as they are since (review round 3: a copy isn't put back whole).
        var story = NewStory();
        story.AddPlayerSpheres("host");
        story.StartSphereTracking("ILWRATH_SHIP");
        var before = story.Save();
        story.StartSphereTracking("YEHAT_SHIP");
        var changes = StoryState.Changes.Between(before, story.Save());
        Assert.Equal(new[] { "YEHAT_SHIP" }, changes.Known!["host"].Keys);
        story.StartSphereTracking("SPATHI_SHIP");
        Assert.True(story.UpdateMap("host"));
        story.AddPlayerSpheres("late");
        var spathi = story.KnownSphere("host", "SPATHI_SHIP");
        var ilwrath = story.KnownSphere("host", "ILWRATH_SHIP");
        Assert.NotEqual(0, spathi.Strength);
        Assert.NotEqual(1, ilwrath.Strength);
        Assert.NotEqual(0, ilwrath.Strength);
        changes.TakeBackFrom(story);
        Assert.False(story.Fleet("YEHAT_SHIP").Tracked);
        Assert.True(story.Fleet("SPATHI_SHIP").Tracked);
        Assert.Equal(default, story.KnownSphere("host", "YEHAT_SHIP"));
        Assert.Equal(spathi, story.KnownSphere("host", "SPATHI_SHIP"));
        Assert.Equal(ilwrath, story.KnownSphere("host", "ILWRATH_SHIP"));
        Assert.Equal(default, story.KnownSphere("late", "YEHAT_SHIP"));
        var late = story.KnownSphere("late", "SPATHI_SHIP");
        Assert.Equal(1, late.Strength);
        var loaded = StoryState.Restore(story.Rules, story.Save());
        Assert.Equal(story.KnownSpheres("host"), loaded.KnownSpheres("host"));

        // A race already marked, untracked in the host's copy (shrunk away at a map opening), taken up again in the
        // interval (a tracking call): the mark unchanged, the take-back still leaves it untracked there.
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { ActualStrength = 0 });
        story.UpdateMap("host");
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { ActualStrength = 100 });
        Assert.Equal(default, story.KnownSphere("host", "SPATHI_SHIP"));
        before = story.Save();
        story.StartSphereTracking("SPATHI_SHIP");
        Assert.Equal(1, story.KnownSphere("host", "SPATHI_SHIP").Strength);
        changes = StoryState.Changes.Between(before, story.Save());
        Assert.Empty(changes.Retracked!);
        // Only the put-back changes a copy here (no mark changes, so nothing for ForgetUnmarked): its own bump
        // tells the copies' version, so the senders send the host its copy again (review round 4).
        long version = story.SpheresVersion;
        changes.TakeBackFrom(story);
        Assert.True(story.SpheresVersion > version);
        Assert.True(story.Fleet("SPATHI_SHIP").Tracked);
        Assert.Equal(default, story.KnownSphere("host", "SPATHI_SHIP"));
        Assert.Equal(late, story.KnownSphere("late", "SPATHI_SHIP"));
    }

    [Fact]
    public void ATakeBackOfAMarkClearsTheRaceInACopyMadeSince()
    {
        // The opening's two weeks marking a race (ADVANCE_PKUNK_MISSION, the Yehat), a guest joining, then the
        // two weeks taken back (an Undo, or a save during the opening): the guest's copy can't keep a race the
        // story no longer marks, or the save won't load.
        var story = NewStory();
        story.AddPlayerSpheres("host");
        var before = story.Save();
        Assert.False(story.Fleet("YEHAT_SHIP").Tracked);
        story.StartSphereTracking("YEHAT_SHIP");
        var changes = StoryState.Changes.Between(before, story.Save());
        story.AddPlayerSpheres("late");
        Assert.Equal(1, story.KnownSphere("late", "YEHAT_SHIP").Strength);
        changes.TakeBackFrom(story);
        Assert.False(story.Fleet("YEHAT_SHIP").Tracked);
        Assert.Equal(default, story.KnownSphere("host", "YEHAT_SHIP"));
        Assert.Equal(default, story.KnownSphere("late", "YEHAT_SHIP"));
        var loaded = StoryState.Restore(story.Rules, story.Save());
        Assert.Equal(story.KnownSpheres("late"), loaded.KnownSpheres("late"));

        // Only a copy made since changing (the host's has no copy in the first save, so isn't put back): the
        // clearing alone tells the copies' version, so the senders send it.
        var lone = NewStory();
        before = lone.Save();
        lone.StartSphereTracking("YEHAT_SHIP");
        changes = StoryState.Changes.Between(before, lone.Save());
        Assert.Empty(changes.Known!);
        lone.AddPlayerSpheres("late");
        long version = lone.SpheresVersion;
        changes.TakeBackFrom(lone);
        Assert.Equal(default, lone.KnownSphere("late", "YEHAT_SHIP"));
        Assert.Equal(version + 1, lone.SpheresVersion);
    }

    [Fact]
    public void ATakeBackKeepsAMarkSetSinceOnAFleetThatChanged()
    {
        // A fleet changed in the taken-back interval (its growth in the opening's two weeks), then its race met
        // after it (a guest's meeting marking it, GameWorld.BeginTalk): the fleet is put back as it was but its
        // mark, which the interval didn't change, and every copy keeps the race.
        var story = NewStory();
        story.AddPlayerSpheres("host");
        var before = story.Save();
        var spathi = story.Fleet("SPATHI_SHIP");
        Assert.False(spathi.Tracked);
        story.SetFleet("SPATHI_SHIP", spathi with { ActualStrength = spathi.ActualStrength + 10 });
        var changes = StoryState.Changes.Between(before, story.Save());
        Assert.Equal(new[] { "SPATHI_SHIP" }, changes.Fleets.Keys);
        Assert.Empty(changes.Retracked!);
        story.StartSphereTracking("SPATHI_SHIP");
        story.AddPlayerSpheres("late");
        var host = story.KnownSphere("host", "SPATHI_SHIP");
        var late = story.KnownSphere("late", "SPATHI_SHIP");
        Assert.NotEqual(0, host.Strength);
        Assert.NotEqual(0, late.Strength);
        changes.TakeBackFrom(story);
        Assert.Equal(spathi with { Tracked = true }, story.Fleet("SPATHI_SHIP"));
        Assert.Equal(host, story.KnownSphere("host", "SPATHI_SHIP"));
        Assert.Equal(late, story.KnownSphere("late", "SPATHI_SHIP"));
        StoryState.Restore(story.Rules, story.Save());   // loads
    }

    [Fact]
    public void RestoringATrackingLeavesACopyMadeSinceAsTheMarkWas()
    {
        // A player joining after the opening's talk started a race: the talk taken back, their copy follows the
        // story's mark as it was, cleared if the race wasn't marked, kept if it was.
        var story = NewStory();
        story.AddPlayerSpheres("host");
        var unmarked = story.TrackingOf("YEHAT_SHIP");
        Assert.False(unmarked.Tracked);
        story.StartSphereTracking("YEHAT_SHIP");
        story.AddPlayerSpheres("late");
        Assert.Equal(1, story.KnownSphere("late", "YEHAT_SHIP").Strength);
        story.RestoreTracking("YEHAT_SHIP", unmarked);
        Assert.False(story.Fleet("YEHAT_SHIP").Tracked);
        Assert.Equal(default, story.KnownSphere("host", "YEHAT_SHIP"));
        Assert.Equal(default, story.KnownSphere("late", "YEHAT_SHIP"));
        StoryState.Restore(story.Rules, story.Save());   // loads

        // Marked before (by an earlier talk), the host's copy then at 0 (shrunk away and back): a player joining
        // since keeps theirs.
        story.StartSphereTracking("SPATHI_SHIP");
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { ActualStrength = 0 });
        story.UpdateMap("host");
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { ActualStrength = 100 });
        var marked = story.TrackingOf("SPATHI_SHIP");
        Assert.True(marked.Tracked);
        Assert.Equal(default, marked.Known["host"]);
        story.AddPlayerSpheres("later");
        var later = story.KnownSphere("later", "SPATHI_SHIP");
        Assert.Equal(1, later.Strength);
        story.RestoreTracking("SPATHI_SHIP", marked);
        Assert.Equal(later, story.KnownSphere("later", "SPATHI_SHIP"));
        Assert.Equal(default, story.KnownSphere("host", "SPATHI_SHIP"));
    }

    [Fact]
    public void GuestsWithDifferentCopiesAreEachSentTheirOwn()
    {
        var sender = new SnapshotSender();
        var a = new PlayerSpheres("a", new[] { new RaceSphere(3, 1, 10, 20) });
        var b = new PlayerSpheres("b", new[] { new RaceSphere(3, 200, 30, 40), new RaceSphere(5, 1, 50, 60) });
        var s = new WorldSnapshot(1, 2155, 2, 17, Array.Empty<ShipSnapshot>(), Spheres: new[] { a, b });
        sender.Record(s);
        var toA = sender.For(1, "a");
        var toB = sender.For(2, "b");
        Assert.NotEqual(toA, toB);
        Assert.Equal(a, SnapshotCodec.Decode(toA).SpheresOf("a"));
        Assert.Equal(b, SnapshotCodec.Decode(toB).SpheresOf("b"));
        // A delta from the same base, the copies unchanged and changed: still each their own.
        sender.Acknowledge(1, 1);
        sender.Acknowledge(2, 1);
        var a2 = new PlayerSpheres("a", new[] { new RaceSphere(3, 150, 11, 21) });
        sender.Record(s with { Frame = 2, Spheres = new[] { a2, b } });
        var deltaA = sender.For(1, "a");
        var deltaB = sender.For(2, "b");
        Assert.NotEqual(deltaA, deltaB);
        Assert.Equal(a2, SnapshotCodec.Decode(deltaA, SnapshotCodec.Decode(toA)).SpheresOf("a"));
        Assert.Equal(b, SnapshotCodec.Decode(deltaB, SnapshotCodec.Decode(toB)).SpheresOf("b"));
        // A guest knowing none shares the message of a guest with no viewer.
        Assert.Same(sender.For(3, "c"), sender.For(4));

        // A's copy emptied (an opening's Undo clearing its only race, or the race shrunk to 0), C knowing none,
        // both on the same base: C asking first, A is still told its copy is now empty, not "unchanged".
        sender.Acknowledge(1, 2);
        sender.Acknowledge(3, 2);
        var s3 = s with { Frame = 3, Spheres = new[] { b } };
        sender.Record(s3);
        var toC = sender.For(3, "c");
        var emptied = sender.For(1, "a");
        Assert.NotEqual(toC, emptied);
        var aHad = SnapshotCodec.Decode(deltaA, SnapshotCodec.Decode(toA));
        Assert.Null(SnapshotCodec.Decode(emptied, aHad).SpheresOf("a"));
    }

    [Fact]
    public void BadKnownSpheresOnTheWireAreRefused()
    {
        WorldSnapshot With(params RaceSphere[] known) =>
            new(1, 2155, 2, 17, Array.Empty<ShipSnapshot>(), Spheres: new[] { new PlayerSpheres("g", known) });
        var good = With(new RaceSphere(3, 10, 1, 1), new RaceSphere(5, 65535, -32768, 32767));
        var w = new WireWriter();
        SnapshotCodec.Encode(w, good, null, "g");
        Assert.Equal(good.SpheresOf("g"), SnapshotCodec.Decode(w.Written.ToArray()).SpheresOf("g"));
        // Sent only to their player.
        w = new WireWriter();
        SnapshotCodec.Encode(w, good, null, "h");
        Assert.Null(SnapshotCodec.Decode(w.Written.ToArray()).SpheresOf("g"));
        foreach (var bad in new[]
        {
            With(new RaceSphere(3, 0, 1, 1)),
            With(new RaceSphere(3, 65536, 1, 1)),
            With(new RaceSphere(5, 10, 1, 1), new RaceSphere(5, 10, 1, 1)),
            With(new RaceSphere(5, 10, 1, 1), new RaceSphere(4, 10, 1, 1)),
            With(new RaceSphere(5, 10, 40000, 1)),
            With(new RaceSphere(5, 10, 1, -40000)),
            With(new RaceSphere(64, 10, 1, 1)),   // past the races a snapshot carries
        })
        {
            w = new WireWriter();
            SnapshotCodec.Encode(w, bad, null, "g");
            Assert.Throws<InvalidDataException>(() => SnapshotCodec.Decode(w.Written.ToArray()));
        }
    }

    [ContentFact]
    public void TheCopiesAreSavedWithThePlayersAndBadOnesAreRefused()
    {
        var host = NewHost();
        var world = host.World;
        var story = world.Story!;
        GuestInHyperspace(host);
        story.StartSphereTracking("ILWRATH_SHIP");
        story.StartSphereTracking("UTWIG_SHIP");
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { LocX = 300, LocY = 1500 });
        Assert.Equal(StarMapRefusal.None, Opened(host));
        var systems = SystemGroupTests.Systems.Value;
        string json = HostSave.ToJson(world);
        var node = JsonNode.Parse(json)!;
        Assert.Equal(22, HostSave.Version);
        Assert.Equal(HostSave.Version, node["version"]!.GetValue<int>());
        Assert.Null(node["story"]!["known"]);
        var guest = node["players"]!.AsArray().Single(p => p!["id"]!.GetValue<string>() == "guest")!;
        Assert.Equal(300, guest["spheres"]!["ILWRATH_SHIP"]!["x"]!.GetValue<int>());
        Assert.Equal(new[] { "strength", "x", "y" }, guest["spheres"]!["ILWRATH_SHIP"]!.AsObject().Select(p => p.Key));
        var loaded = HostSave.FromJson(json, systems, TestContent.Shapes);
        foreach (var id in new[] { "host", "guest" })
            Assert.Equal(story.KnownSpheres(id), loaded.Story!.KnownSpheres(id));
        Assert.True(loaded.Story!.Fleet("ILWRATH_SHIP").Tracked);
        Assert.NotEqual(loaded.Story.KnownSphere("host", "ILWRATH_SHIP"), loaded.Story.KnownSphere("guest", "ILWRATH_SHIP"));

        void Refused(Action<JsonNode> spoil)
        {
            var bad = JsonNode.Parse(json)!;
            spoil(bad["players"]!.AsArray().Single(p => p!["id"]!.GetValue<string>() == "guest")!);
            Assert.Throws<InvalidDataException>(() => HostSave.FromJson(bad.ToJsonString(), systems, TestContent.Shapes));
        }
        Refused(p => p["spheres"]!["NO_SHIP"] = p["spheres"]!["ILWRATH_SHIP"]!.DeepClone());
        Refused(p => p["spheres"]!["SPATHI_SHIP"] = p["spheres"]!["ILWRATH_SHIP"]!.DeepClone());   // not tracked by the story
        Refused(p => p["spheres"]!["ILWRATH_SHIP"]!["strength"] = 0);
        Refused(p => p["spheres"]!["ILWRATH_SHIP"]!["strength"] = 65536);
        Refused(p => p["spheres"]!["ILWRATH_SHIP"]!["x"] = 40000);
        // The copies in the story's part: refused (they're each player's).
        var inStory = JsonNode.Parse(json)!;
        inStory["story"]!["known"] = new JsonObject { ["guest"] = new JsonObject() };
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(inStory.ToJsonString(), systems, TestContent.Shapes));
    }
}
