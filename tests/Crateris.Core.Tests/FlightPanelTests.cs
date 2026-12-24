// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.IO;
using System.Linq;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// UQM's screen round the space window: the status area with the player's
/// own ship (<see cref="FlightPanel"/>), the planet coming in
/// (<see cref="PlanetZoom"/>), the lander's gauges as it warms up, the
/// encounter's menu, and the port's own messages below the screen
/// (<see cref="PlayerSession.MessageLines"/>).
/// </summary>
[Trait("Topic", "drawing")]
public class FlightPanelTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);

    private static HostSession Host() =>
        HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems, TestContent.Shapes);

    private static PlayerSession Player(string id) => new(Systems, null, id, TestContent.Shapes.HyperFlagship.Count, null);

    [ContentFact]
    public void ThePanelShowsThePlayersOwnShipAndIsDrawnAgainOnlyWhenThatChanges()
    {
        var host = Host();
        host.Hello(2, "guest", "Guest", Protocol.Version);
        var snapshot = host.Step(Hyperspace.ShipInput.None);
        var strings = TestContent.With(GameStrings.Load);
        var canvas = StarbaseScreensTests.Canvas();
        var panel = new FlightPanel(canvas, new StarbaseScreens(canvas, StarbaseScreensTests.Placeholder, StarbaseScreensTests.TestRace),
            strings, ShipyardTests.RaceOf);
        string[] Texts() => canvas.Drawn.Where(d => d.Kind == UqmDrawKind.Text).Select(d => d.Text).ToArray();
        var mine = snapshot.Ships.Single(s => s.IsHost);
        Assert.True(panel.Frame(mine, 2, 17, 2155));
        Assert.Contains("Vindicator", Texts());
        Assert.Contains("Zelnick", Texts());
        Assert.Contains(mine.Hold!.Crew.ToString(), Texts());
        Assert.Contains((mine.Fuel / 100).ToString(), Texts());
        Assert.Equal(SisBoxes.Date(2, 17, 2155, i => strings[i]), Texts().Last());
        // The frame, over the whole screen, comes first, and once.
        Assert.Contains(canvas.Drawn, d => d.Kind == UqmDrawKind.Rect && d.X == 0 && d.Y == 0);
        int first = canvas.Drawn.Count;
        canvas.Drawn.Clear();
        // The same ship and day: nothing; less than a unit of fuel burnt: nothing.
        Assert.False(panel.Frame(mine, 2, 17, 2155));
        Assert.False(panel.Frame(mine with { Fuel = mine.Fuel - mine.Fuel % 100 }, 2, 17, 2155));
        Assert.Empty(canvas.Drawn);
        // A crew member lost, a unit burnt, the next day.
        Assert.True(panel.Frame(mine with { Hold = mine.Hold with { Crew = 7 } }, 2, 17, 2155));
        Assert.Contains("7", Texts());
        Assert.InRange(canvas.Drawn.Count, 1, first - 1);
        Assert.True(panel.Frame(mine, 2, 18, 2155));
        // The fleet's ships round the flagship are the host's, on their own panel alone.
        Assert.Contains(canvas.Drawn, d => d.Sheet == StarbaseScreensTests.TestRace(ShipyardTests.RaceOf(mine.Fleet!.Ships[0].Race))!.Icons);
        canvas.Drawn.Clear();
        var guests = snapshot.Ships.Single(s => !s.IsHost);
        Assert.True(panel.Frame(guests, 2, 18, 2155));
        Assert.Contains("Guest", Texts());
        Assert.Contains("10", Texts());
        // Without its modules or hold (another player's ship): nothing.
        Assert.False(panel.Frame(guests with { Hold = null }, 2, 19, 2155));
        Assert.False(panel.Frame(guests with { Modules = null }, 2, 19, 2155));
    }

    [Fact]
    public void ThePlanetComesInFromACornerSlowingAndEndsInItsPlace()
    {
        // ZoomInPlanetSphere: 28 pictures at 24 a second, 1.134 - e^(-2i/28), and the 29th in place.
        var (scale, x, y) = PlanetZoom.At(0, 1, 1)!.Value;
        Assert.Equal(0.134, scale, 6);
        Assert.Equal((121 + (int)(0.866 * 145 + 0.5), PlanetSphere.CenterY + (int)(0.866 * (PlanetZoom.ScreenHeight * 6 / 10) + 0.5)), (x, y));
        var other = PlanetZoom.At(0, -1, -1)!.Value;
        Assert.True(other.X < 0 && other.Y < 0);
        double last = 0, step = 1;
        for (int i = 0; i < PlanetZoom.Frames; ++i)
        {
            double at = PlanetZoom.At((i + 0.5) / PlanetZoom.Rate, 1, -1)!.Value.Scale;
            Assert.True(at > last && (i == 0 || at - last < step));
            (step, last) = (i == 0 ? 1 : at - last, at);
        }
        Assert.InRange(last, 0.95, 1);
        Assert.Null(PlanetZoom.At((double)PlanetZoom.Frames / PlanetZoom.Rate + 0.001, 1, 1));
    }

    [Fact]
    public void TheGaugesFillAsTheLanderWarmsUpAndEndAsTheSurfaceHasThem()
    {
        var hold = new HoldSnapshot(20, 1, 500, new int[8], 0);
        var lander = new LanderSnapshot("", 0, 0, 0, 0, LanderPhase.Launching, 12, LanderFlash.None, false, 0, 0, 0, 0, null, 12);
        int T = LanderFlight.WarmUpTick;
        System.Collections.Generic.List<SurfaceDraw> At(int step, LanderUpgrades up) =>
            LanderGauges.WarmingUp(hold with { Upgrades = up }, LanderFlight.WarmUpAt(step * T, 12, up));
        // The power first, then a crew member a step.
        Assert.Equal(LanderGauges.Idle(hold).Count + 1, At(0, LanderUpgrades.None).Count);
        Assert.Equal(5, At(7, LanderUpgrades.None).Count(d => d.Frame == 55));
        Assert.DoesNotContain(At(21, LanderUpgrades.None), d => d.Frame == 56);
        foreach (var up in new[] { LanderUpgrades.None, LanderUpgrades.Speed, LanderUpgrades.All })
            Assert.Equal(LanderGauges.Draw(lander, hold with { Upgrades = up }), At(LanderFlight.WarmUpTicks(12, up) / T, up));
    }

    [ContentFact]
    public void TheEncountersMenuAndTheStatusMessageAreInUqmsWordsAndPlaces()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        var strings = TestContent.With(GameStrings.Load);
        string Word(int pm) => strings[GameStrings.MainMenuBase + pm];
        Assert.Equal(new[] { "converse", "attack!", "game" }, new[] { 18, 19, 20 }.Select(i => Word(i).ToLowerInvariant()));
        var all = text.EncounterMenu(new[] { EncounterEntry.Hail, EncounterEntry.Attack, EncounterEntry.GameMenu }, 1);
        Assert.Equal(3, all.Texts.Count);
        Assert.Equal(2, text.EncounterMenu(new[] { EncounterEntry.Hail, EncounterEntry.Attack }, 0).Texts.Count);   // a guest's
        var said = text.StatusMessage("Sound ON");
        Assert.Equal((2, 130, 60, 7), (said.Rects[0].X, said.Rects[0].Y, said.Rects[0].Width, said.Rects[0].Height));
    }

    [ContentFact]
    public void TheMessagesSayOnlyWhatUqmsScreenHasNoPlaceForAndForAWhile()
    {
        var host = Host();
        host.Hello(2, "guest", "Guest", Protocol.Version);
        var me = Player("guest");
        me.Status = "Playing.";
        me.Observe(host.Step(Hyperspace.ShipInput.None));
        Assert.Equal(new[] { "Playing.", "F1: the keys" }, me.MessageLines());
        me.Notify("Hello", seconds: 2);
        Assert.Equal(new[] { "Playing.", "F1: the keys", "Hello" }, me.MessageLines());
        me.Advance(PlayerSession.MessageSeconds + 0.1);
        me.Status = "Playing.";   // set each frame, unchanged: not shown again
        Assert.Equal(new[] { "F1: the keys" }, me.MessageLines());
        me.Advance(PlayerSession.KeyHelpSeconds);
        Assert.Empty(me.MessageLines());
        Assert.Equal(new[] { "Playing." }, me.MessageLines(holdStatus: true));
        me.Status = "The connection was lost.";
        Assert.Equal(new[] { "The connection was lost." }, me.MessageLines());
        // The game menu held the world: said with another player here.
        me.Advance(PlayerSession.MessageSeconds + 0.1);
        me.WorldHeldForMenu = true;
        Assert.Contains(me.MessageLines(), l => l.StartsWith("The game waits"));
    }

    [ContentFact]
    public void TheMessagesTimeStandsWhileNothingShowsThem()
    {
        var host = Host();
        var me = Player("host");
        me.Status = "Hosting.";
        me.Observe(host.Step(Hyperspace.ShipInput.None));
        me.MessagesHidden = true;   // the host screen up
        me.Advance(100);
        me.MessagesHidden = false;
        Assert.Equal(new[] { "Hosting.", "F1: the keys" }, me.MessageLines());
        me.Advance(PlayerSession.KeyHelpSeconds + 0.1);
        Assert.Empty(me.MessageLines());
    }

    [ContentFact]
    public void TheMessagesNameWhoTheOthersWaitFor()
    {
        var host = Host();
        host.Hello(2, "guest", "Guest", Protocol.Version);
        host.World.UndockShown("guest");
        var snapshot = host.Step(Hyperspace.ShipInput.None);
        const string Choosing = "Host is choosing their next ship.", Replies = "The story's talk: Host replies; the game waits.";
        foreach (string id in new[] { "guest", "host" })
        {
            // The host at the pick screen, a guest in the battle with them.
            var me = Player(id);
            me.Observe(snapshot with { Battles = new[] { ShipyardTests.PickBattle(1, new BattlePickSnapshot(0, 5)) } });
            Assert.Equal(id == "guest", me.MessageLines().Contains(Choosing));
            me.Observe(snapshot with { Frame = snapshot.Frame + 1, Battles = new[] { ShipyardTests.PickBattle(2, null) } });
            Assert.DoesNotContain(Choosing, me.MessageLines());
            // A story talk the host answers.
            me = Player(id);
            me.Observe(snapshot with { StoryPause = "host" });
            me.ShowTalk(new TalkView(VisitStep.Story, "starbas", new[] { "..." }, new[] { "Yes" }, Replier: "host"));
            Assert.Equal(PlayerScreen.Comm, me.Screen);
            Assert.Equal(id == "guest", me.MessageLines().Contains(Replies));
        }
    }

    [Fact]
    public void TheLandersFlightKeepsTheHostsTimeAndIsAfreshEachWay()
    {
        static WorldSnapshot At(long frame) => new(frame, 2155, 2, 17, Array.Empty<ShipSnapshot>());
        var clock = new FlightClock();
        clock.Advance(1);
        Assert.Equal((null, 0.0), (clock.Phase, clock.Seconds));
        clock.Follow(LanderPhase.Launching, At(100));
        clock.Advance(0.02);
        Assert.Equal(0.02, clock.Seconds, 6);
        // No snapshot comes for a while: a frame on at most.
        clock.Advance(2);
        Assert.Equal(1 / 24.0, clock.Seconds, 6);
        // They come again: at the local clock's pace.
        clock.Follow(LanderPhase.Launching, At(104));
        clock.Advance(0.02);
        Assert.Equal(1 / 24.0 + 0.02, clock.Seconds, 6);
        // Far behind (frames of ours lost): caught up.
        clock.Follow(LanderPhase.Launching, At(148));
        clock.Advance(0.02);
        Assert.Equal((48 - FlightClock.MostBehind) / 24.0, clock.Seconds, 6);
        // On the ground, none; the way back starts afresh.
        clock.Follow(LanderPhase.Ground, At(150));
        Assert.Null(clock.Phase);
        clock.Follow(LanderPhase.Returning, At(200));
        Assert.Equal((LanderPhase.Returning, 0.0), (clock.Phase, clock.Seconds));
    }

    [ContentTheory]
    [InlineData("")]
    [InlineData("pause")]
    [InlineData("menu")]
    [InlineData("story")]
    public void TheFlightEndsWithTheHostsHoweverTheWorldStoodMeanwhile(string held)
    {
        var host = Host();
        host.World.PutInOrbit("host", 82, 2, 1);
        Assert.Equal(DispatchRefusal.None, host.Dispatch("host", 484, 148));
        var clock = new FlightClock();
        LanderSnapshot? lander = null;
        void Frame()
        {
            var snapshot = host.Step(Hyperspace.ShipInput.None);
            lander = SnapshotCodec.SurfaceSeen(snapshot, "host")!.Landers.Single();
            clock.Follow(lander.Phase, snapshot);
            clock.Advance(1 / 24.0);
        }
        for (int i = 0; i < 5; ++i)
            Frame();
        double before = clock.Seconds;
        if (held == "pause")
            Assert.True(host.TogglePause());
        else if (held == "menu")
            host.MenuHold(true);
        else if (held == "story")
            Assert.NotNull(host.World.StartStoryPause(host.World.Host, "a test's skip", 1));
        if (held != "")
        {
            int frames = 0;
            while (held == "story" ? host.World.StoryPaused : frames < 100)
            {
                Frame();
                Assert.True(++frames < 5000);
            }
            Assert.True(frames >= 20, $"held for {frames} frames");
            Assert.Equal(LanderPhase.Launching, lander!.Phase);
            Assert.InRange(clock.Seconds, before, before + 2 / 24.0);
        }
        if (held == "pause")
            host.TogglePause();
        else if (held == "menu")
            host.MenuHold(false);
        double last = 0;
        while (lander!.Phase == LanderPhase.Launching)
        {
            last = clock.Seconds;
            Frame();
        }
        // The last of the launch's pictures is over as the host's lander comes down, give or take a frame or two.
        double whole = (LanderFlight.WarmUpTicks(12, LanderUpgrades.None) + LanderFlight.LaunchPictures * LanderFlight.FlightTick) / (double)Lander.TicksPerSecond;
        Assert.InRange(last, whole - 3 / 24.0, whole + 3 / 24.0);
    }

    [ContentFact]
    public void ALandersCrewLeaveTheShipsCountAsTheyBoardAndItsFuelIsSaidAsTheSiteIsPicked()
    {
        var host = Host();
        var mine = host.Step(Hyperspace.ShipInput.None).Ships.Single();
        var canvas = StarbaseScreensTests.Canvas();
        var panel = new FlightPanel(canvas, new StarbaseScreens(canvas, StarbaseScreensTests.Placeholder, StarbaseScreensTests.TestRace),
            TestContent.With(GameStrings.Load), ShipyardTests.RaceOf);
        mine = mine with { Hold = mine.Hold! with { Crew = 38 } };   // twelve gone to the lander
        foreach (int toBoard in new[] { 12, 11, 0 })
        {
            canvas.Drawn.Clear();
            Assert.True(panel.Frame(mine, 2, 17, 2155, toBoard));
            Assert.Contains(canvas.Drawn, d => d.Kind == UqmDrawKind.Text && d.Text == (38 + toBoard).ToString());
        }
        Assert.Equal("Fuel Use:0.6", TestContent.With(OrbitScreenText.Load).LandingFuelText(56));
    }

    [ContentFact]
    public void TheSystemsMenuStandsUnlitThroughTheFlightAndHyperspaceHasTheRadarInstead()
    {
        var host = Host();
        var me = Player("host");
        void See() => me.Observe(host.Step(Hyperspace.ShipInput.None));
        See();
        Assert.Equal((PlayerScreen.Hyperspace, false, true), (me.Screen, me.SystemMenuIdle, me.RadarShown));
        host.BeginInSystem();
        See();
        Assert.Equal((PlayerScreen.System, true, false), (me.Screen, me.SystemMenuIdle, me.RadarShown));
        for (int i = 0; i < 200 && me.FlightMenu is null; ++i)   // (not while the ship is still coming in)
        {
            See();
            me.PressMenu(MenuKey.Cancel);
        }
        Assert.NotNull(me.FlightMenu);
        Assert.False(me.SystemMenuIdle);   // open: its entry lit
        foreach (var key in new[] { MenuKey.Up, MenuKey.Select })   // Navigate
            me.PressMenu(key);
        Assert.Null(me.FlightMenu);
        Assert.True(me.SystemMenuIdle);

        // A meeting: the flight's screen stays as it was, its menu too, till the red alert is over.
        Meet(me);
        Assert.Equal((PlayerScreen.System, true, false), (me.ShownScreen, me.SystemMenuIdle, me.RadarShown));
        me.EncounterHeld = false;
        Assert.Equal((PlayerScreen.Encounter, false, false), (me.ShownScreen, me.SystemMenuIdle, me.RadarShown));

        // Drawn as the menu is, without the bar behind the entry lit.
        var text = TestContent.With(OrbitScreenText.Load);
        var (idle, lit) = (text.Menu(FlightMenu.FirstPage, 0, highlight: false), text.Menu(FlightMenu.FirstPage, 0));
        Assert.Equal(new FlightMenu(inSystem: true).Items, FlightMenu.FirstPage);
        Assert.Equal(lit.Texts.Count, idle.Texts.Count);
        Assert.Contains(lit.Rects, r => r.Color.Equals(OrbitScreenText.MenuSelectedBackground));
        Assert.DoesNotContain(idle.Rects, r => r.Color.Equals(OrbitScreenText.MenuSelectedBackground));
        Assert.Single(idle.Texts.Select(t => t.Color).Distinct());
    }

    // The player's ship met by a group where it flies, the red alert holding the encounter screen.
    private static void Meet(PlayerSession me)
    {
        var flown = me.Snapshot!;
        var screen = me.Screen;
        for (int i = 1; i <= 2; ++i)
        {
            me.Observe(flown with
            {
                Frame = flown.Frame + i, Groups = null,
                Ships = flown.Ships.Select(s => s.Id == me.PlayerId ? s with { Activity = Activity.Talk } : s with { Entry = null }).ToArray(),
            });
            Assert.Equal(screen, me.Screen);   // the meeting not told of yet: where it is
        }
        me.ShowMeeting(new MeetingView(3, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) }));
        Assert.Equal(PlayerScreen.Encounter, me.Screen);
        me.EncounterHeld = true;
        Assert.Same(flown, me.FlightSnapshot);
        Assert.True(me.FlightStill);
    }

    [ContentFact]
    public void TheFlightsScreenStandsStillThroughAMeetingsRedAlert()
    {
        var host = Host();
        var me = Player("host");
        me.Observe(host.Step(Hyperspace.ShipInput.None));
        Assert.Same(me.Snapshot, me.FlightSnapshot);
        // In hyperspace: the last snapshot of the flight, the ship flying in it, its radar up.
        Meet(me);
        Assert.Equal((PlayerScreen.Hyperspace, true), (me.ShownScreen, me.RadarShown));
        Assert.Equal(Activity.Hyperspace, me.FlightSnapshot!.Ships.Single(s => s.Id == "host").Activity);
        // A friend who touches a star meanwhile isn't seen to: the picture's own entries.
        var now = me.Snapshot!;
        var entry = new StarEntryState(now.Frame + 1, now.Ships[0].LogX, now.Ships[0].LogY, 0, 0, Facing: 0, Star: 82, Steps: 20);
        me.Observe(now with { Frame = now.Frame + 1, Ships = now.Ships.Append(now.Ships[0] with { Id = "ann", Activity = Activity.Hyperspace, Entry = entry }).ToArray() });
        Assert.True(me.Entries.Playing("ann"));
        Assert.False(me.FlightEntries.Playing("ann"));
        me.EncounterHeld = false;
        Assert.Equal((PlayerScreen.Encounter, false), (me.ShownScreen, me.RadarShown));

        // One spinning into a star as the next meeting begins stays on its picture, and isn't on the one after's.
        void Fly(StarEntryState? friends)
        {
            me.ShowMeeting(null);   // the last one over
            var last = me.Snapshot!;
            me.Observe(last with { Frame = last.Frame + 1, Ships = last.Ships.Select(s => s with { Activity = Activity.Hyperspace, Entry = s.Id == "ann" ? friends : null }).ToArray() });
        }
        Fly(entry with { ContactFrame = me.Snapshot!.Frame + 1 });
        Assert.True(me.Entries.Playing("ann"));
        Meet(me);
        Assert.False(me.Entries.Playing("ann"));
        Assert.True(me.FlightEntries.Playing("ann"));
        Fly(null);
        Meet(me);
        Assert.False(me.FlightEntries.Playing("ann"));

        // Flying again, the newest; in orbit, no flight's to go back to.
        void Now(Activity activity, int? star)
        {
            var last = me.Snapshot!;
            me.Observe(last with { Frame = last.Frame + 1, Ships = last.Ships.Select(s => s with { Activity = activity, SystemStar = star }).ToArray() });
        }
        Now(Activity.Hyperspace, null);
        Assert.Same(me.Snapshot, me.FlightSnapshot);
        Assert.Same(me.Entries, me.FlightEntries);
        Now(Activity.Talk, 82);   // met elsewhere than it was last seen flying
        Assert.Same(me.Snapshot, me.FlightSnapshot);
        Now(Activity.OuterSystem, 82);
        Now(Activity.Orbit, 82);
        Now(Activity.Talk, 82);
        Assert.Same(me.Snapshot, me.FlightSnapshot);
    }

    [ContentFact]
    public void TheOrbitMenuTakesNoKeyTillTheShipHasComeIn()
    {
        var host = Host();
        host.World.PutInOrbit("host", 82, 0);   // Mercury
        var me = Player("host");
        me.Observe(host.Step(Hyperspace.ShipInput.None));
        Assert.Equal(PlayerScreen.Orbit, me.Screen);
        var first = me.OrbitMenu!.Selected;
        me.OrbitArriving = true;
        me.Heard.Take();
        foreach (var key in new[] { MenuKey.Down, MenuKey.Select, MenuKey.Cancel })
            me.PressMenu(key);
        Assert.Equal((first, false), (me.OrbitMenu.Selected, me.OrbitMenu.Scan.Visible));
        Assert.Empty(me.Heard.Take());
        me.OrbitArriving = false;
        me.PressMenu(MenuKey.Down);
        Assert.NotEqual(first, me.OrbitMenu.Selected);
        Assert.NotEmpty(me.Heard.Take());

        // The bar over the map: MAP_BORDER_HEIGHT, from the planet's space down to the map.
        var bar = OrbitScreenText.MapBorder;
        Assert.Equal(new[] { PlanetZoom.ScreenHeight, PlanetZoom.ScreenHeight + 1, PlanetZoom.ScreenHeight + 4 }, bar.Select(r => r.Y));
        Assert.Equal(IpGeometry.ScreenHeight - SurfaceMap.Height, bar[^1].Y + bar[^1].Height);
        Assert.Equal(PlanetsideScreen.Height, bar[0].Y);
        // UQM's picture for the map's place, as large as the map.
        var picture = TestContent.With(p => new PlanetsideSprites(p, new AnimationSheets(p))).Image(PlanetsideSheet.OrbitEnter, 0);
        Assert.Equal((SurfaceMap.Width, SurfaceMap.Height, 0, 0), (picture.Width, picture.Height, picture.HotSpotX, picture.HotSpotY));
    }

    [ContentFact]
    public void TheCommandersTalkHasItsOwnTitles()
    {
        var strings = TestContent.With(GameStrings.Load);
        var boxes = new FlightBoxes(i => strings[i]);
        var canvas = StarbaseScreensTests.Canvas();
        (string, string) Said(Action draw)
        {
            canvas.Drawn.Clear();
            draw();
            string In(URect box) => canvas.Drawn.Single(d => d.Kind == UqmDrawKind.Text && d.Clip.Equals(box)).Text;
            return (In(SisBoxes.MessageRect), In(SisBoxes.TitleRect));
        }
        Assert.Equal(("Starbase Commander", "Starbase"), Said(() => boxes.Commander(canvas)));
        Assert.Equal(("Sol", "Earth"), Said(() => boxes.Place(canvas, SisPlace.System, "Sol", "Earth")));
    }
}
