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
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The hypnotised ship's own journey to the Ur-Quan (the owner's decision of
/// 2026-11-29, a change to stage 3c item 10; its talks and the journey's
/// course are in <see cref="TalkingPetTests"/>): while it's on it, out of the
/// world for everyone else (not in the snapshot, met by nothing, no gifts,
/// devices or notices, near nothing), its devices still held; a leaver's
/// container; the host on it with the world going on for everyone; the game
/// over meanwhile; the captain's log on the wire and the player's screen;
/// the log's layout in the player's font.
/// </summary>
[Trait("Topic", "story")]
public class HypnosisJourneyTests
{
    private const int PetStar = 316;

    // A game with the host and a guest, both in hyperspace side by side at (5000, 5000), the clock running.
    private static GameWorld TwoInHyperspace()
    {
        var world = SystemGroupTests.NewWorld();
        Assert.Equal(JoinResult.Joined, world.Join("g", "g"));
        world.UndockShown("g");
        world.Story!.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Host.Ship.Flight.PlaceAtUniverse(5000, 5000);
        world.Find("g")!.Ship.Flight.PlaceAtUniverse(5000, 5000);
        Frames(world, 1);
        return world;
    }

    // A player's ship set on its journey with its fade done (as LeaveForJourney leaves it: out of every system).
    private static HypnosisJourney SetOff(GameWorld world, string id)
    {
        var ship = world.Find(id)!.Ship;
        ship.Hypnotized = true;
        var c = world.Clock;
        ship.Journey = new HypnosisJourney(PetStar, 0, (new GameDate(c.Year, c.Month, c.Day), c.FramesIntoDay));
        return ship.Journey;
    }

    private static void Frames(GameWorld world, int frames, ShipInput input = ShipInput.None)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, input);
            world.Step();
        }
    }

    private static Gift Units(string from, string to) => new(from, to, 1, new int[ShipHold.Categories], 0);

    [ContentFact]
    public void OnItsJourneyAShipIsOutOfTheWorldForEveryoneElse()
    {
        var world = TwoInHyperspace();
        var guest = world.Find("g")!;
        guest.Ship.Hold.ResourceUnits = 5;
        world.Host.Ship.Hold.ResourceUnits = 5;
        world.SetDevice("g", "ROSY_SPHERE_ON_SHIP");
        SetOff(world, "g");
        var (x, y) = (guest.Ship.Flight.LogX, guest.Ship.Flight.LogY);
        Frames(world, 5, ShipInput.Thrust);
        // Its keys fly nothing; it isn't in the snapshot (no ship drawn, no marker, no status line anywhere), and
        // it's in hyperspace for no encounter, near nothing, and told no notice.
        Assert.Equal((x, y), (guest.Ship.Flight.LogX, guest.Ship.Flight.LogY));
        var snapshot = world.Snapshot();
        Assert.Equal(new[] { "h" }, snapshot.Ships.Select(s => s.Id));
        Assert.False(guest.InWorld);
        Assert.True(guest.Present);
        Assert.False(GameWorld.InHyperspace(guest));
        Assert.False(world.IsNear(guest, null, guest.Ship.Flight.UniverseX, guest.Ship.Flight.UniverseY));
        Assert.DoesNotContain(guest, world.Others("h"));
        // No gifts either way (units go at any distance between players in the world), no device used.
        Assert.Equal(TradeRefusal.NoOne, world.Give(Units("h", "g")));
        Assert.Equal(TradeRefusal.NoOne, world.Give(Units("g", "h")));
        Assert.Equal(DeviceOutcome.NotNow, world.UseDevice("g", Rules(world).Devices.All.Single(d => d.Name == "ROSY_SPHERE_DEVICE").Id));
        // Its devices are still held: a device being one of a kind, no talk or pickup gives another meanwhile.
        Assert.True(world.HeldInGame("ROSY_SPHERE_ON_SHIP"));
        // A group made beside it meets the host only.
        world.AddEncounterNear("h", Rules(world).RaceIndex("SPATHI_SHIP"), 1);
        for (int i = 0; i < 600 && world.MeetingOf("h") is null; ++i)
            Frames(world, 1);
        Assert.NotNull(world.MeetingOf("h"));
        Assert.Null(world.MeetingOf("g"));
        // Out of the world as it began, its fade still going: its keys fly nothing then either.
        var other = TwoInHyperspace();
        var ship = other.Find("g")!.Ship;
        ship.Hypnotized = true;
        other.PutInSystem("g", PetStar);
        Frames(other, 1);
        ship.Journey = new HypnosisJourney(PetStar, 10);
        var at = ship.Ip!.Location;
        Frames(other, 5, ShipInput.Thrust);
        Assert.Equal(at, ship.Ip!.Location);
        Assert.Contains(other.Snapshot().Ships, s => s.Id == "g");   // seen by the others until its fade is done
        Assert.Equal(TradeRefusal.NoOne, other.Give(Units("h", "g")));
    }

    private static StoryRules Rules(GameWorld world) => world.Story!.Rules;

    [ContentFact]
    public void AHypnotisedPlayerLeavingOnTheJourneyLeavesTheirDevicesWhereTheShipLeftItsSystem()
    {
        // The leaver's container where their ship waits, as any leaver's: on the journey that's in hyperspace by
        // the star whose system it left; back before the journey's end, they take it back aboard.
        var world = TwoInHyperspace();
        var ship = world.Find("g")!.Ship;
        ship.Hypnotized = true;
        world.SetDevice("g", "ROSY_SPHERE_ON_SHIP");
        world.PutInSystem("g", PetStar);
        Frames(world, 1);
        ship.Journey = new HypnosisJourney(PetStar, 10);
        world.Leave("g");
        Assert.True(ship.Away);
        var c = Assert.Single(world.Containers);
        Assert.Equal((null, ship.Flight.LogX, ship.Flight.LogY), (c.Place.Star, c.Place.X, c.Place.Y));
        var star = world.Systems!.Map.Stars[PetStar];
        Assert.Equal((star.X, star.Y), (ship.Flight.UniverseX, ship.Flight.UniverseY));
        Assert.Equal(0, world.Device("g", "ROSY_SPHERE_ON_SHIP"));
        Assert.Equal(JoinResult.Rejoined, world.Join("g", "g"));
        Assert.Empty(world.Containers);
        Assert.Equal(1, world.Device("g", "ROSY_SPHERE_ON_SHIP"));
        Assert.True(ship.Away);
    }

    [ContentFact]
    public void TheHostOnTheJourneyLeavesTheWorldGoingOnForEveryone()
    {
        var world = TwoInHyperspace();
        world.Clock.FramesIntoDay = 0;
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);
        var guest = world.Find("g")!.Ship;
        SetOff(world, "h");
        var (x, y) = (guest.Flight.LogX, guest.Flight.LogY);
        int framesPerDay = (int)Math.Round(world.Settings.SecondsPerGameDay * GameClock.FramesPerSecond);
        Frames(world, framesPerDay + 1, ShipInput.Thrust);
        // Nobody waits: the guest flies, the clock runs, the host's ship is in no snapshot.
        Assert.False(world.StoryPaused);
        Assert.NotEqual((x, y), (guest.Flight.LogX, guest.Flight.LogY));
        Assert.NotEqual(date, (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        Assert.Equal(new[] { "g" }, world.Snapshot().Ships.Select(s => s.Id));
        Assert.True(world.Host.Present);
        // A new guest meanwhile is aboard the flagship (the owner's decision of 2026-11-29; TalkingPetTests has its
        // undocking at the Ur-Quan): unseen, out of the world, shown the host's log.
        Assert.Equal(JoinResult.Joined, world.Join("k", "k"));
        Assert.True(world.Find("k")!.Ship.Aboard);
        Assert.False(world.Find("k")!.InWorld);
        Assert.Equal(world.JourneyEntries("h"), world.JourneyEntries("k"));
        Assert.Equal(new[] { "g" }, world.Snapshot().Ships.Select(s => s.Id));
        // The game over meanwhile (the genocide, or a loss as it would come) stops the world, the journey with it.
        world.LoseTheGameForTests();
        var j = world.Host.Ship.Journey;
        Frames(world, 5);
        Assert.Same(j, world.Host.Ship.Journey);
    }

    [ContentFact]
    public void TheHypnotisedPlayerIsSentTheirLogAndShownItTheGameOverOverIt()
    {
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(Path.Combine(AppContext.BaseDirectory, "data"), systems.Map),
            "h", "Host", systems, TestContent.Shapes);
        host.World.MeetingTalks = MeetingTests.SilentTalks(host.World);
        host.StartAt(5000, 5000);
        host.Hello(1, "g", "Guest", Protocol.Version);
        host.World.UndockShown("g");
        host.Step(ShipInput.None);
        Assert.Empty(host.JourneyUpdates());
        var log = new List<string>();
        host.Logged += log.Add;
        var journey = SetOff(host.World, "g");
        host.Step(ShipInput.None);
        // Sent reliably as it changes: the entries shown (here day 0's); nothing more until it changes. Logged.
        Assert.Equal(new[] { (1L, 1) }, host.JourneyUpdates());
        Assert.Contains(log, l => l.StartsWith("g's captain's log (") && l.EndsWith(CaptainsLog.Entries[0].Text));
        Assert.Empty(host.JourneyUpdates());
        Assert.Null(host.JourneyFor("h"));
        host.World.MoveClockDays(1);
        host.Step(ShipInput.None);
        Assert.Equal(new[] { (1L, 2) }, host.JourneyUpdates());

        // The guest's screen: the log, the ship taking no keys, the giving screen not opening.
        var me = new PlayerSession(systems, null, "g", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(host.World.Snapshot());
        Assert.Null(me.Me);
        me.ShowJourney(0);
        Assert.Equal(PlayerScreen.HypnosisLog, me.Screen);   // its ship gone from the snapshot already: the log
        me.ShowJourney(2);
        Assert.Equal((PlayerScreen.HypnosisLog, ShipInput.None), (me.Screen, me.NextInput(ShipInput.Thrust)));
        me.ToggleTrade();
        Assert.Null(me.Trade);
        Assert.Contains("The captain's log:", me.StatusLines());
        Assert.Contains("  " + CaptainsLog.Entries[1].Text, me.StatusLines());
        // During the fade with its ship still in the snapshot: its own screen, under the fade.
        var fading = new PlayerSession(systems, null, "h", TestContent.Shapes.HyperFlagship.Count);
        fading.Observe(host.World.Snapshot());
        fading.ShowJourney(0);
        Assert.Equal(PlayerScreen.Hyperspace, fading.Screen);
        fading.ShowJourney(-1);
        Assert.Null(fading.Journey);
        Assert.Null(fading.JourneyShown);   // its ship in the snapshot: nothing kept

        // The journey's end before the snapshot with the ship back (review round 1: the reliable messages and the
        // snapshots go on channels of their own): the screen stays the log, black, until the ship is seen again
        // or a talk is shown, which then fades in from the black.
        Assert.DoesNotContain("T: give another player something", me.StatusLines());
        Assert.DoesNotContain("F1: about and credits", me.StatusLines());
        me.ShowJourney(-1);
        Assert.Equal((null, (int?)2, PlayerScreen.HypnosisLog), (me.Journey, me.JourneyShown, me.Screen));
        // Its keys still the log's meanwhile (review round 2): no giving screen, no ship's keys, no "T:".
        me.ToggleTrade();
        Assert.Null(me.Trade);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        Assert.DoesNotContain("T: give another player something", me.StatusLines());
        Assert.Contains("The captain's log:", me.StatusLines());
        var fade = new ScreenFade();
        fade.Follow(null, false, false, 0, me.JourneyShown);
        Assert.Equal(1, fade.Black(0));
        var urquan = new TalkView(VisitStep.Meeting, "urquan", new[] { "...answer our transmissions..." }, Array.Empty<string>(),
            Replier: "g", Screen: new TalkScreen(0, Array.Empty<CommAnimationFlags>(), true, Array.Empty<ScreenChange>(),
                new CommIntro(CommIntroMode.FadeInScreen, 5 * 840)));
        // The Ur-Quan's talk come before the ship's snapshot: still the log, black; then the ship seen in its talk:
        // the communication screen, fading in from the black.
        me.ShowTalk(urquan);
        Assert.Equal(PlayerScreen.HypnosisLog, me.Screen);
        fade.Follow(urquan, false, me.TalkShown, 100, me.JourneyShown);
        Assert.Equal(1, fade.Black(100));
        var now = host.World.Snapshot();
        var back = now with { Frame = now.Frame + 100, Ships = now.Ships.Select(s => s with { Id = "g", Activity = Activity.Talk }).ToList() };
        me.Observe(back);
        Assert.Equal((null, PlayerScreen.Comm), (me.JourneyShown, me.Screen));
        fade.Follow(urquan, false, me.TalkShown, 200, me.JourneyShown);
        Assert.Equal(1, fade.Black(200));
        Assert.Equal(0.5, fade.Black(200 + 5 * 420), 3);
        // Seen again with no talk (the guest undocked at the Ur-Quan, or the host waiting for the Ur-Quan's lock):
        // its own screen, the log over.
        var other = new PlayerSession(systems, null, "g", TestContent.Shapes.HyperFlagship.Count);
        other.Observe(now);
        other.ShowJourney(5);
        other.ShowJourney(-1);
        Assert.Equal(PlayerScreen.HypnosisLog, other.Screen);
        other.Observe(back with { Frame = back.Frame + 1, Ships = now.Ships.Select(s => s with { Id = "g" }).ToList() });
        Assert.Equal((null, PlayerScreen.Hyperspace), (other.JourneyShown, other.Screen));

        // The game over is told to every player, the one on the journey too, and shown over the log.
        host.World.LoseTheGameForTests();
        host.Step(ShipInput.None);
        var (_, guests) = host.TakeBattleNotices();
        var over = Assert.Single(guests, n => n.Notice.Kind == BattleNoticeKind.GameOver);
        me.ShowBattleNotice(over.Notice);
        Assert.Equal(PlayerScreen.GameOver, me.Screen);
        Assert.NotNull(journey);
    }

    [ContentFact]
    public void AGuestGoingAboardIsWelcomedAboardTheFlagship()
    {
        // Review round 2: a guest joining while the host is on its journey is told its escort is aboard (not
        // undocking), the log saying no more; back while it waits, the same.
        var systems = SystemGroupTests.Systems.Value;
        var host = HostSession.New(new GameSettings(), NewGameData.Load(Path.Combine(AppContext.BaseDirectory, "data"), systems.Map),
            "h", "Host", systems, TestContent.Shapes);
        host.World.MeetingTalks = MeetingTests.SilentTalks(host.World);
        host.StartAt(5000, 5000);
        host.Hello(1, "g", "Guest", Protocol.Version);
        SetOff(host.World, "h");
        var welcome = host.Hello(2, "k", "K", Protocol.Version);
        Assert.Equal((JoinResult.Joined, "Joined. Your escort is aboard the flagship."), (welcome.Result, welcome.Message));
        host.GuestLeft(2);
        welcome = host.Hello(3, "k", "K", Protocol.Version);
        Assert.Equal((JoinResult.Rejoined, "Welcome back. Your escort is aboard the flagship."), (welcome.Result, welcome.Message));
        // A guest who was in the game before is welcomed back as ever.
        host.GuestLeft(1);
        Assert.Equal(Protocol.Describe(JoinResult.Rejoined), host.Hello(4, "g", "Guest", Protocol.Version).Message);
    }

    [Fact]
    public void TheJourneysFadeTheLogHoldsBlackAndTheUrquansTalkFadesInFromIt()
    {
        var fade = new ScreenFade();
        fade.Follow(null, false, false, 0);
        // As the Pet's talk ends: two seconds to black (ZapToUrquanEncounter's FadeScreen), this screen alone.
        fade.Follow(null, false, false, 100, journey: 0);
        fade.Follow(null, false, false, 940, journey: 0);
        Assert.Equal(0.5, fade.Black(940), 3);
        fade.Follow(null, false, false, 1780, journey: 1);
        Assert.Equal(1, fade.Black(1780));
        // The Ur-Quan's talk, its screen fading in over 5 s from black.
        var urquan = new TalkView(VisitStep.Meeting, "urquan", new[] { "...answer our transmissions..." }, Array.Empty<string>(),
            Replier: "g", Screen: new TalkScreen(0, Array.Empty<CommAnimationFlags>(), true, Array.Empty<ScreenChange>(),
                new CommIntro(CommIntroMode.FadeInScreen, 5 * 840)));
        fade.Follow(urquan, false, true, 2000);
        Assert.Equal(1, fade.Black(2000));
        Assert.Equal(0.5, fade.Black(2000 + 5 * 420), 3);
        // A player back mid-journey: black at once.
        var back = new ScreenFade();
        back.Follow(null, false, false, 0, journey: 3);
        Assert.Equal(1, back.Black(0));
        // The journey over with no talk (a guest aboard undocking, a ship waiting for the lock): back in over the
        // two seconds it faded out in (review round 2).
        back.Follow(null, false, false, 100, journey: null);
        Assert.Equal(1, back.Black(100));
        back.Follow(null, false, false, 940, journey: null);
        Assert.Equal(0.5, back.Black(940), 3);
        Assert.Equal(0, back.Black(1780));
        // A story talk shown over the log (no intro) comes at once, and the log after it is black at once again.
        var over = new ScreenFade();
        over.Follow(null, false, false, 0, journey: 3);
        var story = new TalkView(VisitStep.Story, "starbas", new[] { "..." }, Array.Empty<string>(), Replier: "h");
        over.Follow(story, true, true, 10, journey: 3);
        Assert.Equal(0, over.Black(10));
        over.Follow(null, false, false, 20, journey: 3);
        Assert.Equal(1, over.Black(20));
    }

    [ContentFact]
    public void TheLogIsLaidOutInThePlayersFontItsScrambledDateGarbledAsTheFontCanDrawIt()
    {
        var font = TestContent.With(p => UqmFont.Load(p, "font." + CaptainsLogScreen.Font));
        // No UQM font has ▒ (U+2592): drawn as '#', the closest the player's font has.
        Assert.Null(font.Glyph(CaptainsLog.Scrambled));
        Assert.NotNull(font.Glyph('#'));
        Assert.Equal("Captain's log, ### ##.####: We plotted a new course to... um...",
            CaptainsLogScreen.Drawable(font, CaptainsLog.Entries[1].Text));
        Assert.Empty(CaptainsLogScreen.Layout(font, 0));
        var all = CaptainsLogScreen.Layout(font, CaptainsLog.Entries.Count);
        // Every line within the screen's margins, one below another, the last (the Ur-Quan's call) faint.
        Assert.All(all, t => Assert.InRange(t.Layout.X + t.Layout.Width, 0, CaptainsLogScreen.Width - CaptainsLogScreen.Margin));
        Assert.All(all, t => Assert.InRange(t.Layout.Y, 0, CaptainsLogScreen.Height - 1));
        Assert.Equal(all.Select(t => t.Layout.Y).Order(), all.Select(t => t.Layout.Y));
        Assert.Equal(CaptainsLogScreen.Faint, all[^1].Color);
        Assert.All(all.SkipLast(1), t => Assert.Equal(CaptainsLogScreen.Text, t.Color));
        Assert.True(all.Count > CaptainsLog.Entries.Count);   // the long entries wrap
        // Each entry added below the ones before: two entries' screen is the first lines of all five's.
        var two = CaptainsLogScreen.Layout(font, 2);
        Assert.Equal(two.Select(t => (t.Layout.Y, t.Layout.CharCount)), all.Take(two.Count).Select(t => (t.Layout.Y, t.Layout.CharCount)));
    }

    [Fact]
    public void TheLogsEntriesComeEachDayTheLastFaint()
    {
        Assert.Equal(new[] { 0, 1, 2, 3, 4 }, CaptainsLog.Entries.Select(e => e.Day));
        Assert.Equal(new[] { false, false, false, false, true }, CaptainsLog.Entries.Select(e => e.Faint));
        Assert.All(CaptainsLog.Entries.Take(4), e => Assert.StartsWith("Captain's log, ▒▒▒ ▒▒.▒▒▒▒: ", e.Text));
        Assert.Equal("...answer our transmissions...", CaptainsLog.Entries[4].Text);
        // The journey's entries by the clock, from its start's frames into the day.
        var clock = new GameClock(2155, 2, 28) { FramesIntoDay = 50 };
        var j = new HypnosisJourney(PetStar, 0, (new GameDate(2155, 2, 28), 50));
        Assert.Equal((1, false), (j.Entries(clock), j.Over(clock)));
        clock.NextDay();
        clock.FramesIntoDay = 49;
        Assert.Equal(1, j.Entries(clock));
        clock.FramesIntoDay = 50;
        Assert.Equal(2, j.Entries(clock));
        // 5 days, not UQM's LOST_DAYS 15 (the owner's decision of 2026-11-29).
        Assert.Equal(5, HypnosisJourney.Days);
        for (int i = 0; i < 4; ++i)
            clock.NextDay();
        Assert.Equal((2155, 3, 5), (clock.Year, clock.Month, clock.Day));
        Assert.Equal((5, true), (j.Entries(clock), j.Over(clock)));
        clock.FramesIntoDay = 49;
        Assert.False(j.Over(clock));
        Assert.Throws<ArgumentException>(() => new HypnosisJourney(PetStar, 0));
        Assert.Throws<ArgumentException>(() => new HypnosisJourney(PetStar, 5, (new GameDate(2155, 2, 28), 0)));
    }
}
