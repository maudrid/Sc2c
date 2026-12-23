// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Planetside;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// UQM's opening at Earth (docs/plans/stage-3.md, item 5): the Lunar base
/// on Luna (gensol.c), and the visit to the starbase that runs the
/// commander, the Ilwrath and the alliance (starbase.c's VisitStarBase),
/// with the Ilwrath's fight by Earth (docs/plans/stage-4.md, item 9).
/// </summary>
[Trait("Topic", "opening")]
public class OpeningTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly SystemCatalog Systems = SystemCatalog.Load(DataDir);
    private static readonly StoryRules Rules = StoryRules.Load(DataDir);
    private const int Sol = 82, Earth = 2, Luna = 1;
    private static readonly WorldId Moon = new(Sol, Earth, Luna);

    // The Lunar base's place on the planetside map (GenerateSol_generateEnergy, at MAG_SHIFT).
    private const int BaseX = SurfaceMap.Width * 3 / 4 << PlanetsideMap.MagShift, BaseY = SurfaceMap.Height / 4 << PlanetsideMap.MagShift;

    private static GameWorld NewWorld(bool guest = false)
    {
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host",
            Systems, TestContent.Shapes);
        world.EncounterRaces = new HashSet<string>();   // no groups: the drone orbiting Earth would meet the players (UrquanMeetingTests are its)
        if (guest)
        {
            Assert.Equal(JoinResult.Joined, world.Join("guest", "Guest"));
            world.UndockShown("guest");
        }
        return world;
    }

    private static void Run(GameWorld world, int frames)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, ShipInput.None);
            world.Step();
        }
    }

    // Lands and drives a player's lander onto the Lunar base (it comes down
    // a little off its site, as UQM's does), until its report shows.
    private static void DriveToTheBase(GameWorld world, string id)
    {
        var lander = world.Find(id)!.Ship.Lander!;
        for (int i = 0; i < 2000 && lander.Report is null; ++i)
        {
            ShipInput keys = ShipInput.None;
            if (lander.Phase == LanderPhase.Ground)
            {
                int dx = BaseX - lander.X, dy = BaseY - lander.Y;
                int want = Uqm.UqmMath.AngleToFacing(Uqm.UqmMath.ArcTan((short)dx, (short)dy));
                int turn = (want - lander.Facing) & (Uqm.UqmMath.Facings - 1);
                keys = turn == 0 ? ShipInput.Thrust : turn > Uqm.UqmMath.Facings / 2 ? ShipInput.Left : ShipInput.Right;
            }
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, p.Id == id ? keys : ShipInput.None);
            world.Step();
        }
    }

    [ContentFact]
    public void TheLunarBaseIsOnLunaUntilTaken()
    {
        var world = NewWorld();
        world.PutInOrbit("host", Sol, Earth, Luna);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("host", 10, 10));
        var surface = world.SurfaceOf(Moon)!;
        var node = Assert.Single(surface.Elements, e => e.Kind == SurfaceElementKind.Energy);
        Assert.Equal((BaseX, BaseY, SurfaceSheet.Moonbase, ScanType.Energy, 0), (node.X, node.Y, node.Sheet, node.Scan, node.Node));
        // GeneratePlanetSide's order: the creatures, the base, the minerals.
        var kinds = surface.Elements.Select(e => e.Kind).ToList();
        Assert.True(kinds.LastIndexOf(SurfaceElementKind.Creature) < kinds.IndexOf(SurfaceElementKind.Energy)
            && kinds.IndexOf(SurfaceElementKind.Energy) < kinds.IndexOf(SurfaceElementKind.Mineral));
        // It animates through its sheet as a creature does, a frame every five.
        int before = node.Frame;
        Run(world, 10);
        Assert.Equal(before, node.Frame);   // nothing goes on till the lander has flown there
        Run(world, 60);
        Assert.NotEqual(before, node.Frame);
    }

    [ContentFact]
    public void TakingTheLunarBaseShowsItsReportAndSendsTheLanderUp()
    {
        var world = NewWorld();
        world.PutInOrbit("host", Sol, Earth, Luna);
        var hold = world.Host.Ship.Hold;
        int crew = hold.Crew;
        Assert.Equal(DispatchRefusal.None, world.Dispatch("host", BaseX, BaseY));
        var lander = world.Host.Ship.Lander!;
        DriveToTheBase(world, "host");
        Assert.Equal(new LanderReport(StoryWorlds.MoonbaseReport), lander.Report);
        Assert.Equal((1, 1), (world.Story!.Get("MOONBASE_DESTROYED"), world.Story.Get("MOONBASE_ON_SHIP")));
        Assert.True(world.Planets.IsRetrieved(Moon, ScanType.Energy, 0));
        // DoDiscoveryReport: it waits on the ground while its player reads, its keys not read, nothing touching it.
        Assert.True(lander.Reading);
        var stood = (lander.X, lander.Y, lander.Facing);
        for (int i = 0; i < 200; ++i)
        {
            world.SubmitInput("host", world.Frame + 1, ShipInput.Thrust | ShipInput.Left | ShipInput.Fire);
            world.Step();
        }
        Assert.Equal((LanderPhase.Ground, 12, stood), (lander.Phase, lander.Crew, (lander.X, lander.Y, lander.Facing)));
        // Read, it goes up by itself and comes back aboard with its crew.
        world.ReportRead("host");
        for (int i = 0; i < 400 && world.Host.Ship.Lander is not null; ++i)
            Run(world, 1);
        Assert.Null(world.Host.Ship.Lander);
        Assert.Equal(crew, hold.Crew);
        Assert.Equal(Activity.Orbit, world.Host.Ship.Activity);
        // The next landing finds no base.
        Assert.Equal(DispatchRefusal.None, world.Dispatch("host", 10, 10));
        Assert.DoesNotContain(world.SurfaceOf(Moon)!.Elements, e => e.Kind == SurfaceElementKind.Energy);
    }

    [ContentFact]
    public void AnotherLanderOnLunaStaysAndIsTold()
    {
        var world = NewWorld(guest: true);
        world.PutInOrbit("host", Sol, Earth, Luna);
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("guest", 40, 40));
        Assert.Equal(DispatchRefusal.None, world.Dispatch("host", BaseX, BaseY));
        var host = world.Host.Ship.Lander!;
        var guest = world.Find("guest")!.Ship.Lander!;
        DriveToTheBase(world, "host");
        Assert.Equal(new LanderReport(StoryWorlds.MoonbaseReport, FoundBy: "host"), guest.Report);
        world.ReportRead("guest");   // word of it only: nothing waits for that
        Run(world, 100);
        Assert.Same(host, world.Host.Ship.Lander);
        world.ReportRead("host");
        Run(world, 100);
        Assert.Null(world.Host.Ship.Lander);
        Assert.Equal(LanderPhase.Ground, guest.Phase);
    }

    [ContentFact]
    public void TheFindersScreenTypesTheReportAndTheOthersAreToldWhoFoundIt()
    {
        var table = TestContent.With(p => StringTable.Load(p, StoryWorlds.MoonbaseReport));
        IReadOnlyList<string> Tables(string id) => id == StoryWorlds.MoonbaseReport ? new[] { table[0] } : Array.Empty<string>();
        var finder = new PlayerSession(Systems, null, "host", TestContent.Shapes.HyperFlagship.Count) { StringTables = Tables };
        finder.ShowReport(new LanderReport(StoryWorlds.MoonbaseReport));
        // The finder's own goes to the screen (DoDiscoveryReport, item 11), not the status panel.
        Assert.Equal(table[0], finder.TakeOwnReport());
        Assert.Null(finder.TakeOwnReport());
        Assert.DoesNotContain("found it", string.Join("\n", finder.StatusLines()));
        // Another player on Luna is told who found it, as a notice; nothing goes to their screen.
        var other = new PlayerSession(Systems, null, "guest", TestContent.Shapes.HyperFlagship.Count) { StringTables = Tables };
        other.ShowReport(new LanderReport(StoryWorlds.MoonbaseReport, FoundBy: "host"));
        Assert.Null(other.TakeOwnReport());
        Assert.StartsWith("host's lander found it:\n" + table[0][..20], other.Notice);
        Assert.Contains(other.Notice, other.StatusLines());
        // All of it, a page at a time.
        var shown = new List<string>();
        for (int i = 0; i < 1000 && other.Notice != ""; ++i, other.Advance(1))
            if (shown.LastOrDefault() != other.Notice)
                shown.Add(other.Notice);
        Assert.True(shown.Count > 1);
        string Squeezed(string s) => string.Concat(s.Where(c => !char.IsWhiteSpace(c)));
        Assert.Equal(Squeezed("host's lander found it:\n" + table[0]),
            Squeezed(string.Concat(shown.Select((p, i) => p[..p.LastIndexOf('\n')]))));
        Assert.All(shown, p => Assert.InRange(PlayerSession.NoticeLines(p), 1, PlayerSession.NoticePageLines + 1));
        // Shown in orbit or planet-side once the screen is free; kept through a talk.
        finder.ShowReport(new LanderReport(StoryWorlds.MoonbaseReport));
        Assert.Null(finder.OwnReportFor(PlayerScreen.Orbit, free: false));
        Assert.Null(finder.OwnReportFor(PlayerScreen.Comm, free: true));
        Assert.Equal(table[0], finder.OwnReportFor(PlayerScreen.Planetside, free: true));
        // Somewhere it can't be shown: a notice instead, not kept for another world.
        finder.ShowReport(new LanderReport(StoryWorlds.MoonbaseReport));
        Assert.Null(finder.OwnReportFor(PlayerScreen.Hyperspace, free: true));
        Assert.Null(finder.OwnReportFor(PlayerScreen.Orbit, free: true));
        Assert.StartsWith(table[0][..20], finder.Notice);
    }

    // ------------------------------------------------------------ the visit

    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);
    private static readonly Lazy<TalkLibrary> Library = new(() => TestContent.With(p => TalkLibrary.Load(p, Scripts)));

    private static GameWorld WithTalks(bool guest = false)
    {
        var world = NewWorld(guest);
        world.TalkLibrary = Library.Value;
        world.PutInOrbit("host", Sol, Earth, Luna);
        world.Host.Ship.Ip!.ReturnFromOrbit();   // in Earth's inner system, by the starbase
        return world;
    }

    // The starter's reply by its phrase id.
    private static void Say(GameWorld world, string script, string phrase)
    {
        var talk = world.Visit!.Talk!;
        int n = Scripts[script].PhraseNumber(phrase);
        int i = talk.Replies.Select(r => r.Phrase).ToList().IndexOf(n);
        Assert.True(i >= 0, $"{phrase} isn't offered: {string.Join(", ", talk.Replies.Select(r => r.Phrase))}");
        Assert.True(world.ChooseReply(world.Visit.Replier.Id, i));
        world.Hear();
    }

    [ContentFact]
    public void TheFirstVisitIsTheCommandersTalkAndTheGroupHasMetHim()
    {
        var world = WithTalks();
        world.VisitStarbase(world.Host);
        var visit = world.Visit!;
        Assert.Equal((VisitStep.Commander, Activity.Talk), (visit.Step, world.Host.Ship.Activity));
        Assert.False(world.CommanderMet);
        Say(world, "comandr", "yes_this_is_supply_ship");
        Say(world, "comandr", "i_lied");
        Say(world, "comandr", "ok_i_will_get_radios");
        Assert.Null(world.Visit);
        Assert.Null(world.Host.Ship.Visit);
        Assert.True(world.CommanderMet);   // the first visit's STARBASE_VISITED, the group's
        Assert.Equal(Activity.InnerSystem, world.Host.Ship.Activity);
        Assert.Equal(0, world.Story!.Get("RADIOACTIVES_PROVIDED"));
        // The next visit is "again": no first meeting.
        world.VisitStarbase(world.Host);
        Assert.Contains(world.Visit!.Talk!.Events.OfType<StateSet>(), e => e.Field == "BATTLE_SEGUE");
        Assert.DoesNotContain(world.Visit.Talk.Events.OfType<StateSet>(), e => e.Field == "STARBASE_VISITED");
    }

    // Audit finding F19: a guest's alliance while the bomb waits (CHMMR_BOMB_STATE 2, the Lunar base not aboard)
    // docks: the bomb's two weeks are the bomb ship's (the host's flagship's), not spent for a guest without it.
    [ContentFact]
    public void AGuestsAllianceWhileTheBombWaitsDocksWithNoTwoWeeks()
    {
        var world = WithTalks(guest: true);
        var story = world.Story!;
        story.Set("RADIOACTIVES_PROVIDED", 1);
        story.Set("MOONBASE_DESTROYED", 1);
        story.Set("CHMMR_BOMB_STATE", 2);
        world.CommanderMet = true;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        world.Find("guest")!.Ship.Ip!.ReturnFromOrbit();
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);
        world.VisitStarbase(world.Find("guest")!);
        var visit = world.Visit!;
        Say(world, "comandr", "base_was_abandoned");
        Say(world, "ilwrath", "surrender");
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        Assert.Equal(1, story.Get("STARBASE_AVAILABLE"));
        Assert.Equal(VisitStep.Menu, visit.Step);
        Assert.Null(visit.Skip);
        Assert.Equal(date, (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        Assert.Equal(2, story.Get("CHMMR_BOMB_STATE"));
    }

    [ContentFact]
    public void TheOpeningRunsFromTheBaseReportedToTheStarbaseReady()
    {
        var world = WithTalks(guest: true);
        var story = world.Story!;
        story.Set("RADIOACTIVES_PROVIDED", 1);
        story.Set("MOONBASE_DESTROYED", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.CommanderMet = true;
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);
        world.VisitStarbase(world.Host);
        var visit = world.Visit!;

        Say(world, "comandr", "base_was_abandoned");
        Assert.Equal(VisitStep.Ilwrath, visit.Step);       // HERE_COMES_ILWRATH
        // InitCommunication: their sphere known from their talk on (StartSphereTracking).
        Assert.True(story.Fleet("ILWRATH_SHIP").Tracked);
        Assert.Equal(new KnownSphere(1, 48, 1700), story.KnownSphere("host", "ILWRATH_SHIP"));
        Say(world, "ilwrath", "surrender");
        Assert.Equal(Segue.Hostile, visit.Talks[1].Segue);  // without the battle's content its battle counts as won
        Assert.Equal(VisitStep.Alliance, visit.Step);
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        Assert.Equal((1, 1, 0), (story.Get("STARBASE_AVAILABLE"), story.Get("NEW_ALLIANCE_NAME"), story.Get("PROBE_ILWRATH_ENCOUNTER")));

        // Two weeks pass, as the screen fades over two seconds.
        Assert.Equal(VisitStep.TimePassing, visit.Step);
        Run(world, StarbaseVisit.TimePassingFrames - 1);
        Assert.Equal(VisitStep.TimePassing, visit.Step);
        Run(world, 1);
        Assert.Equal(VisitStep.StarbaseReady, visit.Step);
        var now = new DateTime(date.Year, date.Month, date.Day).AddDays(StarbaseVisit.LostDays);
        Assert.Equal((now.Year, now.Month, now.Day), (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        Assert.Equal((now.Month, now.Day), (story.Get("STARBASE_MONTH"), story.Get("STARBASE_DAY")));

        Say(world, "starbas", "goodbye_commander");
        Assert.Null(world.Visit);
        Assert.Equal(0, story.Get("MOONBASE_ON_SHIP"));     // post_starbase_enc
        // The 2,500 resource units, the answerer's: not split (the owner's rule; the players may give them on).
        Assert.Equal((2500u, 0u), (world.Host.Ship.Hold.ResourceUnits, world.Find("guest")!.Ship.Hold.ResourceUnits));
        // Then the starter is docked at the starbase's menu (item 8), and
        // the guest is shown the story's closing lines, as they were.
        Assert.Equal((Activity.Starbase, VisitStep.Menu), (world.Host.Ship.Activity, world.Host.Ship.Visit!.Step));
        Assert.Equal(VisitStep.Done, world.TalkFor("guest")!.Step);
        Assert.False(world.StoryPaused);
    }

    // Audit finding F54 (its review): the two weeks' skip taken back, by a save mid-visit or the visit undone, keeps
    // the day's frames as they were before it, with those since, not those the skip left.
    [ContentFact]
    public void AVisitsTwoWeeksTakenBackKeepTheDaysFrames()
    {
        var world = WithTalks();
        var story = world.Story!;
        story.Set("RADIOACTIVES_PROVIDED", 1);
        story.Set("MOONBASE_DESTROYED", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.CommanderMet = true;
        world.Clock.FramesIntoDay = 100;
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);
        world.VisitStarbase(world.Host);
        var visit = world.Visit!;
        Say(world, "comandr", "base_was_abandoned");
        Say(world, "ilwrath", "surrender");
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        Assert.Equal(VisitStep.TimePassing, visit.Step);
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(VisitStep.StarbaseReady, visit.Step);
        Assert.NotEqual(date, (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        int framesPerDay = GameClock.FramesPerDay(world.Settings.SecondsPerGameDay);
        int expected = Math.Min(100 + world.Clock.FramesIntoDay, framesPerDay - 1);
        Assert.NotEqual(world.Clock.FramesIntoDay, expected);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal((date, expected), ((loaded.Clock.Year, loaded.Clock.Month, loaded.Clock.Day), loaded.Clock.FramesIntoDay));
        world.Leave("host");
        Assert.True(visit.Undone);
        Assert.Equal((date, expected), ((world.Clock.Year, world.Clock.Month, world.Clock.Day), world.Clock.FramesIntoDay));
    }

    [ContentFact]
    public void ASaveDuringAVisitIsOfTheGameBeforeItAndLeavingUndoesIt()
    {
        var world = WithTalks();
        var story = world.Story!;
        world.Host.Ship.Flight.Fuel = 150;
        world.VisitStarbase(world.Host);
        Say(world, "comandr", "yes_this_is_supply_ship");
        Say(world, "comandr", "i_lied");
        Say(world, "comandr", "need_fuel_mercury");      // 5 units given, GIVEN_FUEL_BEFORE set
        Assert.Equal(650u, world.Host.Ship.Flight.Fuel);
        Assert.Equal(1, story.Get("GIVEN_FUEL_BEFORE"));
        var loaded = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(150u, loaded.Host.Ship.Flight.Fuel);
        Assert.Equal(0, loaded.Story!.Get("GIVEN_FUEL_BEFORE"));
        Assert.False(loaded.CommanderMet);
        Assert.Null(loaded.Visit);

        world.Leave("host");
        Assert.Null(world.Visit);
        Assert.Equal(150u, world.Host.Ship.Flight.Fuel);
        Assert.Equal(0, world.Story!.Get("GIVEN_FUEL_BEFORE"));
        Assert.False(world.CommanderMet);
    }

    [ContentFact]
    public void OneStoryVisitAtATimeAndNoneWithoutTheTalks()
    {
        var world = WithTalks(guest: true);
        world.PutInOrbit("guest", Sol, Earth, Luna);
        world.Find("guest")!.Ship.Ip!.ReturnFromOrbit();
        world.VisitStarbase(world.Host);
        world.VisitStarbase(world.Find("guest")!);
        Assert.Equal(world.Host, world.Visit!.Starter);
        Assert.Null(world.Find("guest")!.Ship.Visit);
        Assert.False(world.ChooseReply("guest", 0));
        Assert.False(world.ChooseReply("host", 9));

        var bare = NewWorld();
        bare.PutInOrbit("host", Sol, Earth, Luna);
        bare.VisitStarbase(bare.Host);
        Assert.Null(bare.Visit);
    }

    [ContentFact]
    public void TheCommandersGiftsGoToTheStartersShipWithinWhatItHolds()
    {
        var world = WithTalks();
        var hold = world.Host.Ship.Hold;
        // A new flagship's one crew pod holds 50; an escort's kit 10.
        Assert.Equal(50, hold.CrewCapacity);
        Assert.Equal(10, new GameSettings().EscortLoadout.CrewCapacity);
        hold.LanderLeaves();
        hold.LanderReturns(0, new int[8], 0);   // the lander lost, and its crew
        Assert.Equal(0, hold.Landers);
        world.VisitStarbase(world.Host);
        Say(world, "comandr", "yes_this_is_supply_ship");
        Say(world, "comandr", "i_lied");
        Say(world, "comandr", "i_lost_my_lander");
        Assert.Equal((1, 42), (hold.Landers, hold.Crew));   // 38 + 4
    }

    [ContentFact]
    public void FlyingIntoEarthsStarbaseStartsTheVisit()
    {
        var world = WithTalks();
        var ship = world.Host.Ship;
        // Off Luna, steer at the starbase (Earth's first moon) and thrust.
        for (int i = 0; i < 24 * 60 && ship.Visit is null; ++i)
        {
            var ip = ship.Ip!;
            var target = ip.MoonScreen[0];
            int want = Uqm.UqmMath.AngleToFacing(Uqm.UqmMath.ArcTan((short)(target.X - ip.Screen.X), (short)(target.Y - ip.Screen.Y)));
            int turn = (want - ip.Facing) & (Uqm.UqmMath.Facings - 1);
            var keys = turn == 0 ? ShipInput.Thrust : turn > Uqm.UqmMath.Facings / 2 ? ShipInput.Left : ShipInput.Right;
            world.SubmitInput("host", world.Frame + 1, keys);
            world.Step();
        }
        Assert.Equal(VisitStep.Commander, ship.Visit?.Step);
        Assert.Equal(Activity.Talk, ship.Activity);
        Assert.Null(ship.Ip!.Orbit);   // in flight by the starbase
    }

    [ContentFact]
    public void AGuestIsSentItsTalkAndItsReplyComesBack()
    {
        var host = Session.HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Zelnick",
            Systems, TestContent.Shapes);
        host.World.TalkLibrary = Library.Value;
        host.Hello(1, "guest", "Guest", Net.Protocol.Version);
        host.World.UndockShown("guest");
        host.World.PutInOrbit("guest", Sol, Earth, Luna);
        var guest = host.World.Find("guest")!;
        guest.Ship.Ip!.ReturnFromOrbit();
        Assert.Empty(host.TalkUpdates());
        host.World.VisitStarbase(guest);

        var (peer, data) = Assert.Single(host.TalkUpdates());
        Assert.Equal(1, peer);
        var view = TalkView.Decode(data)!;
        Assert.Equal((VisitStep.Commander, "comandr", 3), (view.Step, view.Script, view.Replies.Count));
        Assert.Single(view.Lines);                 // ARE_YOU_SUPPLY_SHIP
        Assert.Contains("Wayfarer", view.Replies[0]); // the escort's name, spliced in
        Assert.Empty(host.TalkUpdates());          // sent once
        Assert.Equal("guest", host.TalkFor("host")!.Replier);   // a story talk: the host watches it

        Assert.Equal(1, view.Round);
        host.GuestChooseReply(1, view.Round, 1);   // yes_this_is_supply_ship
        view = TalkView.Decode(Assert.Single(host.TalkUpdates()).Data)!;
        Assert.Equal((2, 2), (view.Round, view.Replies.Count));   // i_lied, plumb_out
        Assert.Single(view.Lines);                 // ABOUT_TIME: the lines since the reply
        host.GuestChooseReply(1, 1, 0);            // a reply for the set already answered: ignored
        host.GuestChooseReply(1, 2, view.Replies.Count);   // no such reply: ignored
        Assert.Empty(host.TalkUpdates());
        host.GuestChooseReply(1, 2, 0);
        view = TalkView.Decode(Assert.Single(host.TalkUpdates()).Data)!;
        host.GuestChooseReply(1, view.Round, IndexOf(host, "guest", "ok_i_will_get_radios"));
        // Its closing line (THANKS_FOR_HELPING), with no replies, held until the guest has heard it; then it's over.
        view = TalkView.Decode(Assert.Single(host.TalkUpdates()).Data)!;
        Assert.Equal((VisitStep.StoryClosing, 1, 0), (view.Step, view.Lines.Count, view.Replies.Count));
        host.GuestStoryClosingDone(1, view.Round - 1);   // for other lines: ignored
        Assert.NotNull(host.World.Visit);
        host.GuestStoryClosingDone(1, view.Round);
        view = TalkView.Decode(Assert.Single(host.TalkUpdates()).Data)!;
        Assert.Equal((VisitStep.Done, 1, 0), (view.Step, view.Lines.Count, view.Replies.Count));
        Assert.Null(host.World.Visit);
        Assert.Null(TalkView.Decode(Array.Empty<byte>()));
        // "None" goes as one zero byte (Godot's RPC drops an empty byte
        // array's call): the guest's starbase screen, never docked.
        var (_, none) = Assert.Single(host.StarbaseUpdates());
        Assert.Equal(Net.Protocol.NoView, none);
        Assert.Null(Starbase.StarbaseView.Decode(none));
        Assert.Null(TalkView.Decode(Net.Protocol.NoView));
    }

    private static int IndexOf(Session.HostSession host, string id, string phrase)
    {
        int n = Scripts["comandr"].PhraseNumber(phrase);
        return host.World.Find(id)!.Ship.Visit!.Talk!.Replies.Select(r => r.Phrase).ToList().IndexOf(n);
    }

    [Fact]
    public void ATalkViewRoundTripsAndBadOnesAreRefused()
    {
        var view = new TalkView(VisitStep.Alliance, "comandr", new[] { "Hello", "Zoë!" }, new[] { "a", "b" }, 7);
        Assert.True(view.Same(TalkView.Decode(view.Encode())));
        Assert.False(view.Same(view with { Round = 8 }));
        // The replier's paging, for watchers to follow.
        var paged = view with { Paging = Enum.GetValues<TalkPage>() };
        Assert.Equal(paged.PagingSoFar, TalkView.Decode(paged.Encode())!.PagingSoFar);
        Assert.False(view.Same(paged));
        var bad = paged.Encode();
        bad[^2] = 9;   // no such paging (the last byte says there's no sale)
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(bad));
        // The minerals the replier's reply sold, for their client to count down.
        var sale = new MineralSale(new[] { 1, 0, 2, 0, 0, 0, 1, 9 }, new[] { 1, 2, 3, 4, 5, 6, 8, 25 }, 3, 1500,
            4_000_000_000, 2);
        var sold = view with { Sale = sale };
        Assert.Equal(sale, TalkView.Decode(sold.Encode())!.Sale);
        Assert.True(sold.Same(TalkView.Decode(sold.Encode())));
        Assert.False(view.Same(sold));
        Assert.False(sold.Same(view with { Sale = sale with { Amounts = new[] { 1, 0, 2, 0, 0, 0, 1, 8 } } }));
        bad = view.Encode();
        bad[^1] = 2;   // no such sale
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(bad));
        bad = sold.Encode();
        bad[^1] = 0xFF;   // the bomb's state, its varint left unfinished
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(bad));
        Assert.Throws<ArgumentException>(() => (view with { Sale = sale with { Amounts = new[] { 1 } } }).Encode());
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(new byte[] { 99 }));
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(view.Encode().Append((byte)0).ToArray()));   // bytes after its end
        var big = new Net.WireWriter();
        big.UInt((1UL << 32) + 1);   // a step that only cutting it down would make Commander
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(big.Written.ToArray()));
        var w = new Net.WireWriter();
        w.UInt(1);
        w.String("x");
        w.UInt(0);   // round
        w.UInt(0);
        w.UInt(9);   // more replies than a talk has
        Assert.Throws<InvalidDataException>(() => TalkView.Decode(w.Written.ToArray()));
        // The round the lines answer (protocol 48): kept, and none after the view's own round.
        var later = view with { Round = 9, LinesRound = 7 };
        Assert.Equal((9, 7), (TalkView.Decode(later.Encode())!.Round, TalkView.Decode(later.Encode())!.LinesSet));
        Assert.Equal(view.LinesKey, later.LinesKey);
        w = new Net.WireWriter();
        w.UInt(1);
        w.String("x");
        w.UInt(2);   // round
        w.String("");
        w.String("");
        w.UInt(0);
        w.UInt(0);
        w.UInt(3);   // the lines' set three rounds back, before the first
        w.UInt(0);   // the rest a view's: no paging, sale, credits, bio sale, speakers or screen
        foreach (var _ in Enumerable.Range(0, 5))
            w.Byte(0);
        var e = Assert.Throws<InvalidDataException>(() => TalkView.Decode(w.Written.ToArray()));
        Assert.Equal("Bad talk lines' round.", e.Message);
    }

    [ContentFact]
    public void AStoryTalkPausesEverythingAndEveryoneWatches()
    {
        // A guest's lander is down on Luna and a third player flies when
        // the host starts the commander's talk: everything waits for it.
        var world = WithTalks(guest: true);
        Assert.Equal(JoinResult.Joined, world.Join("third", "Third"));
        world.UndockShown("third");
        world.PutInOrbit("guest", Sol, Earth, Luna);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("guest", 40, 40));
        Run(world, 60);
        var lander = world.Find("guest")!.Ship.Lander!;
        var third = world.Find("third")!.Ship.Ip!;   // undocked by the host, in Earth's inner system
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day, world.Clock.FramesIntoDay);
        world.VisitStarbase(world.Host);
        Assert.True(world.StoryPaused);
        Assert.Equal("host", world.Snapshot().StoryPause);
        var before = (lander.X, lander.Y, lander.Phase, third.Location.X, third.Location.Y);
        for (int i = 0; i < 100; ++i)
        {
            world.SubmitInput("guest", world.Frame + 1, ShipInput.Thrust | ShipInput.Fire);
            world.SubmitInput("third", world.Frame + 1, ShipInput.Thrust);
            world.Step();
        }
        Assert.Equal(before, (lander.X, lander.Y, lander.Phase, third.Location.X, third.Location.Y));
        Assert.Equal(date, (world.Clock.Year, world.Clock.Month, world.Clock.Day, world.Clock.FramesIntoDay));
        Assert.Equal(DispatchRefusal.StoryPause, world.Dispatch("third", 10, 10));
        Assert.False(world.DiscardCargo("guest", 0));
        // Only the starter replies; everyone is shown the talk.
        Assert.False(world.ChooseReply("guest", 0));
        Assert.Same(world.Visit, world.VisitOf("guest"));
        Assert.Same(world.Visit, world.VisitOf("third"));
        Say(world, "comandr", "yes_this_is_supply_ship");
        Say(world, "comandr", "i_lied");
        Say(world, "comandr", "ok_i_will_get_radios");
        Assert.False(world.StoryPaused);
        Assert.Null(world.Snapshot().StoryPause);
        // And the game goes on: the third player's ship flies again.
        for (int i = 0; i < 24; ++i)
        {
            world.SubmitInput("third", world.Frame + 1, ShipInput.Thrust);
            world.Step();
        }
        Assert.NotEqual((before.Item4, before.Item5), (third.Location.X, third.Location.Y));
        // Its closing lines go to everyone who watched.
        Assert.Equal(VisitStep.Done, world.VisitOf("third")!.Step);
    }

    [ContentFact]
    public void TheRepliesPassToTheNextPlayerWhenTheirReplierLeaves()
    {
        var world = WithTalks(guest: true);
        Assert.Equal(JoinResult.Joined, world.Join("third", "Third"));
        world.UndockShown("third");
        var guest = world.Find("guest")!;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        guest.Ship.Ip!.ReturnFromOrbit();
        world.VisitStarbase(guest);
        Assert.Equal(guest, world.Visit!.Replier);
        Say(world, "comandr", "yes_this_is_supply_ship");
        // The guest goes: the host, first in join order, replies now; the
        // talk is still the guest's (their ship, their names).
        world.Leave("guest");
        Assert.Equal(world.Host, world.Visit!.Replier);
        Assert.Equal(guest, world.Visit.Starter);
        Assert.False(world.ChooseReply("third", 0));
        Say(world, "comandr", "i_lied");
        world.Leave("host");
        Assert.Equal("third", world.Visit!.Replier.Id);
        Say(world, "comandr", "ok_i_will_get_radios");
        Assert.Null(world.Visit);
        Assert.True(world.CommanderMet);
        // A player who joins during a story talk watches it.
        Assert.Equal(JoinResult.Rejoined, world.Join("guest", "Guest"));
        world.VisitStarbase(world.Find("third")!);
        Assert.Equal(JoinResult.Rejoined, world.Join("host", "Host"));
        Assert.Same(world.Visit, world.VisitOf("host"));
        // With no one left to reply, the talk is undone.
        world.Leave("host");
        world.Leave("guest");
        world.Leave("third");
        Assert.Null(world.Visit);
    }

    [ContentFact]
    public void APageForTheLinesAReplyEndingTheTalkReplacedIsRefused()
    {
        var world = WithTalks(guest: true);
        var story = world.Story!;
        story.Set("RADIOACTIVES_PROVIDED", 1);
        story.Set("MOONBASE_DESTROYED", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.CommanderMet = true;
        world.VisitStarbase(world.Host);
        var visit = world.Visit!;
        Say(world, "comandr", "base_was_abandoned");
        Say(world, "ilwrath", "surrender");
        Say(world, "comandr", "cook_their_butts");
        int round = visit.Round, lines = TalkView.Of(visit)!.LinesHash;
        Say(world, "comandr", "name_2");   // the talk ends: new lines, no new replies, a round of their own
        Assert.Equal(round + 1, visit.Round);
        (int old, round) = (round, visit.Round);
        int now = TalkView.Of(visit)!.LinesHash;
        Assert.NotEqual(lines, now);
        Assert.False(world.PageTalk("host", old, lines, TalkPage.Skip));
        Assert.False(world.PageTalk("host", round, lines, TalkPage.Skip));
        Assert.True(world.PageTalk("host", round, now, TalkPage.Skip));
    }

    [ContentFact]
    public void TimePassingIsShownToEveryone()
    {
        var world = WithTalks(guest: true);
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(world.Host);
        var view = TalkView.Of(world.VisitOf("guest"))!;
        Assert.Equal((VisitStep.TimePassing, "host"), (view.Step, view.Replier));
        Assert.True(world.StoryPaused);
    }

    [ContentFact]
    public void TheGiftIsTheAnswerersAlone()
    {
        var world = WithTalks(guest: true);
        Assert.Equal(JoinResult.Joined, world.Join("third", "Third"));
        world.UndockShown("third");
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(world.Host);
        Assert.Equal(VisitStep.TimePassing, world.Visit!.Step);
        world.Clock.FramesIntoDay = 50;
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(0, world.Clock.FramesIntoDay);   // MoveGameClockDays: the day starts afresh (and the clock waits for the story)
        Say(world, "starbas", "goodbye_commander");
        Assert.Equal((2500u, 0u, 0u), (world.Host.Ship.Hold.ResourceUnits, world.Find("guest")!.Ship.Hold.ResourceUnits,
            world.Find("third")!.Ship.Hold.ResourceUnits));
    }

    [ContentFact]
    public void LeavingAsTheStarbaseIsReadyTakesTheTwoWeeksBack()
    {
        var world = WithTalks();
        var story = world.Story!;
        // To 10 August 2155 (the Arilou's portal opening and closing each
        // month on the way), so the two weeks pass over the Slylandro's
        // ramp-up on the 18th (and the Arilou's 17th).
        world.MoveClockDays(174);
        var events = story.Events.ToList();
        Assert.Equal(new StoryEvent("HYPERSPACE_ENCOUNTER_EVENT", 2155, 8, 11), events[0]);
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        var date = (world.Clock.Year, world.Clock.Month, world.Clock.Day);
        Assert.Equal((2155, 8, 10), date);
        world.VisitStarbase(world.Host);
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(VisitStep.StarbaseReady, world.Visit!.Step);
        Assert.Equal(2500u, world.Host.Ship.Hold.ResourceUnits);
        // MoveGameClockDays: each of the two weeks' days ran its events.
        Assert.Equal(2, story.Get("SLYLANDRO_MULTIPLIER"));
        Assert.Equal(new StoryEvent("HYPERSPACE_ENCOUNTER_EVENT", 2155, 8, 25), story.Events[0]);
        Assert.Contains(new StoryEvent("SLYLANDRO_RAMP_UP", 2156, 2, 16), story.Events);
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(date, (saved.Clock.Year, saved.Clock.Month, saved.Clock.Day));
        Assert.Equal((0u, 0, 0), (saved.Host.Ship.Hold.ResourceUnits, saved.Story!.Get("STARBASE_MONTH"), saved.Story.Get("STARBASE_DAY")));
        // Saved without the two weeks' events: nothing was due as it loaded.
        Assert.Equal(events, saved.Story.Events);
        Assert.Equal(1, saved.Story.Get("SLYLANDRO_MULTIPLIER"));
        Assert.Equal(0, saved.HyperspaceEncounterRollCount);
        world.Leave("host");
        Assert.Equal(date, (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        Assert.Equal((0u, 1), (world.Host.Ship.Hold.ResourceUnits, story.Get("MOONBASE_ON_SHIP")));
        // Taken back with them: the events as before, the ramp-up to come again.
        Assert.Equal(events, story.Events);
        Assert.Equal(1, story.Get("SLYLANDRO_MULTIPLIER"));
        world.MoveClockDays(14);
        Assert.Equal(2, story.Get("SLYLANDRO_MULTIPLIER"));
    }

    [ContentFact]
    public void TheTwoWeeksRollNoEncountersForThePlayersInHyperspace()
    {
        // A guest in hyperspace in the Ur-Quan's sphere (stage 3b item 3):
        // a time skip is a story pause, and no day of it rolls (the stage 3c
        // plan's question 3: UQM's player is never in hyperspace during
        // one); the fleets still move, and every event still runs.
        var world = WithTalks(guest: true);
        var guest = world.Find("guest")!;
        guest.Ship.Ip = null;
        guest.Ship.SystemStar = null;
        guest.Ship.Flight.PlaceAtUniverse(5800, 6100);
        guest.Ship.Flight.StarJustLeft = null;
        world.EncounterRaces = world.Story!.Rules.Races.ToHashSet();
        var story = world.Story;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        Run(world, 1);
        // A fleet on its way (a mission's course, stage 3c item 3's), 100 days to go.
        var spathi = story.Fleet("SPATHI_SHIP");
        story.SetFleet("SPATHI_SHIP", spathi with { DestLocX = (short)(spathi.LocX + 1000), DestLocY = spathi.LocY, DaysLeft = 100 });
        uint seed = world.HyperspaceRandomOf("guest").Seed;
        int days = world.HyperspaceEncounterRollCount;
        var fleets = story.Rules.Races.Select(story.Fleet).ToList();
        // What the same days do to the fleets run outside a pause (rolling for nobody: the fleets don't depend on it).
        var twin = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        twin.MoveClockDays(StarbaseVisit.LostDays);
        world.VisitStarbase(world.Host);
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(VisitStep.StarbaseReady, world.Visit!.Step);
        Assert.Empty(world.Encounters!.List);
        Assert.Equal(seed, world.HyperspaceRandomOf("guest").Seed);
        Assert.Equal(days, world.HyperspaceEncounterRollCount);
        // The fleets moved over the two weeks (check_race_growth), as the same days move them outside a pause.
        var after = story.Rules.Races.Select(story.Fleet).ToList();
        Assert.NotEqual(fleets, after);
        Assert.Equal((spathi.LocX + 140, 86), (story.Fleet("SPATHI_SHIP").LocX, story.Fleet("SPATHI_SHIP").DaysLeft));
        Assert.Equal(twin.Story!.Rules.Races.Select(twin.Story.Fleet), after);
    }

    [ContentFact]
    public void LeavingAsTheStarbaseIsReadyTakesBackTheEventsTheTwoWeeksRan()
    {
        var world = WithTalks();
        var story = world.Story!;
        // To 10 March 2155, so the two weeks pass over the Arilou's
        // entrance on the 17th and the Shofixti's return on the 15th (with
        // crew bought at 5 RU, its price lowered to 3), the Pkunk's mission
        // on the 13th (run since stage 3c item 3, the Pkunk setting off),
        // and the Kohr-Ah's genocide on the 12th (run since item 4: the
        // frenzy, their fleet off to the Druuge).
        world.MoveClockDays(21);
        Assert.Equal((2155, 3, 10), (world.Clock.Year, world.Clock.Month, world.Clock.Day));
        var arilou = new StoryEvent("ARILOU_ENTRANCE_EVENT", 2155, 3, 17);
        var genocide = new StoryEvent("KOHR_AH_GENOCIDE_EVENT", 2155, 3, 12);
        Assert.True(story.Events.Add(false, 3, 15, 2155, "SHOFIXTI_RETURN_EVENT", world.Clock));
        Assert.True(story.Events.Add(false, 3, 12, 2155, "KOHR_AH_GENOCIDE_EVENT", world.Clock));
        Assert.True(story.Events.Add(false, 3, 13, 2155, "ADVANCE_PKUNK_MISSION", world.Clock));
        var pkunk = story.Fleet("PKUNK_SHIP");
        var kohrAh = story.Fleet("BLACK_URQUAN_SHIP");
        story.SetCrewCost(5);
        story.Set("CREW_PURCHASED0", 44);
        story.Set("CREW_PURCHASED1", 1);
        Assert.Contains(arilou, story.Events);
        var events = story.Events.ToList();
        var alliances = story.Alliances.ToList();
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(world.Host);
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(VisitStep.StarbaseReady, world.Visit!.Step);
        Assert.Equal((1, 9500, 2792), (story.Get("KOHR_AH_FRENZY"), story.Fleet("BLACK_URQUAN_SHIP").DestLocX, story.Fleet("BLACK_URQUAN_SHIP").DestLocY));
        Assert.DoesNotContain(arilou, story.Events);
        Assert.Equal((3, 0, 0), (story.CrewCost, story.Get("CREW_PURCHASED0"), story.Get("CREW_PURCHASED1")));
        Assert.Contains(new StoryEvent("ARILOU_ENTRANCE_EVENT", 2155, 4, 17), story.Events);   // opened on the 17th, closed on the 20th
        Assert.Equal(Allied.Good, story.Alliance("SHOFIXTI_SHIP"));
        Assert.Equal((1, 182 - 12), (story.Get("PKUNK_MISSION"), story.Fleet("PKUNK_SHIP").DaysLeft));   // 13 to 24 March
        // A save made now is of the game without the two weeks: queued, not run.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(events, saved.Story!.Events);
        Assert.Equal((5, 44, 1), (saved.Story.CrewCost, saved.Story.Get("CREW_PURCHASED0"), saved.Story.Get("CREW_PURCHASED1")));
        Assert.Equal(alliances, saved.Story.Alliances);
        Assert.Equal((0, pkunk), (saved.Story.Get("PKUNK_MISSION"), saved.Story.Fleet("PKUNK_SHIP")));
        Assert.Equal((0, kohrAh), (saved.Story.Get("KOHR_AH_FRENZY"), saved.Story.Fleet("BLACK_URQUAN_SHIP")));
        world.Leave("host");
        Assert.Equal(events, story.Events);
        Assert.Equal((5, 44, 1), (story.CrewCost, story.Get("CREW_PURCHASED0"), story.Get("CREW_PURCHASED1")));
        Assert.Equal(alliances, story.Alliances);
        Assert.Equal((0, pkunk), (story.Get("PKUNK_MISSION"), story.Fleet("PKUNK_SHIP")));
        Assert.Equal((0, kohrAh), (story.Get("KOHR_AH_FRENZY"), story.Fleet("BLACK_URQUAN_SHIP")));
        // The days come again: each event once, not twice.
        var done = world.MoveClockDays(14);
        Assert.Equal(1, done.Count(e => e.Event == genocide));
        Assert.Equal(1, story.Get("KOHR_AH_FRENZY"));
        Assert.Equal(1, done.Count(e => e.Event == arilou));
        Assert.Equal(1, done.Count(e => e.Event.Event == "SHOFIXTI_RETURN_EVENT"));
        Assert.Equal(1, done.Count(e => e.Event.Event == "ADVANCE_PKUNK_MISSION"));
        Assert.Equal(3, story.CrewCost);
        Assert.Equal(1, story.Get("PKUNK_MISSION"));
    }

    [ContentFact]
    public void AMissionAnOpeningsTalkRanAtOnceIsTakenBackWithTheOpening()
    {
        // UQM's opening talks run no event, but anything they ran at once is
        // taken back with the opening (stage 3c item 1), and since item 3 a
        // mission's event is one that runs at once: here the Thraddash's,
        // as the commander's talk would run it, with the Ilwrath's war
        // waiting on their return home (THRADD_MISSION 3), so it runs the
        // Ilwrath's mission at once from within it too.
        var world = WithTalks();
        var story = world.Story!;
        story.Set("THRADD_MISSION", 3);
        story.Set("ILWRATH_FIGHT_THRADDASH", 1);
        story.SetRaceAllied("THRADDASH_SHIP", true);
        string before = System.Text.Json.JsonSerializer.Serialize(story.Save());
        world.VisitStarbase(world.Host);
        var talk = world.Visit!.Talk!;
        talk.AddEvent(true, 0, 0, 0, "ADVANCE_THRADD_MISSION");
        Assert.Equal((4, 1), (story.Get("THRADD_MISSION"), story.Get("HELIX_UNPROTECTED")));
        Assert.Equal((2517, 8214, Allied.Bad), (story.Fleet("ILWRATH_SHIP").DestLocX, story.Fleet("ILWRATH_SHIP").DestLocY,
            story.Alliance("THRADDASH_SHIP")));
        Assert.Single(talk.RanAtOnce);
        // A save made now is of the game without them, and leaving takes them back whole.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(saved.Story!.Save()));
        world.Leave("host");
        Assert.Null(world.Visit);
        Assert.Equal(before, System.Text.Json.JsonSerializer.Serialize(story.Save()));
    }

    [ContentFact]
    public void LeavingAsTheStarbaseIsReadyTakesBackWhatTheTwoWeeksDidToTheFleets()
    {
        var world = WithTalks();
        var story = world.Story!;
        // Fleets as 3c's events leave them: the Spathi losing 50 a day
        // (gone on the fourth), the Ur-Quan heading for (5000, 5000), the
        // Ilwrath arriving in a week and running the ramp-up there.
        story.SetFleet("SPATHI_SHIP", story.Fleet("SPATHI_SHIP") with { Growth = 206 });
        story.SetRaceDest("URQUAN_SHIP", 5000, 5000, 20, null);
        story.SetRaceDest("ILWRATH_SHIP", 2500, 8070, 7, "SLYLANDRO_RAMP_UP");
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        var fleets = story.Fleets.ToList();
        var alliances = story.Alliances.ToList();
        world.VisitStarbase(world.Host);
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(VisitStep.StarbaseReady, world.Visit!.Step);
        Assert.Equal((0, Allied.Dead), (story.Fleet("SPATHI_SHIP").ActualStrength, story.Alliance("SPATHI_SHIP")));
        Assert.Equal((2500, 8070), (story.Fleet("ILWRATH_SHIP").LocX, story.Fleet("ILWRATH_SHIP").LocY));
        Assert.Equal(6, story.Fleet("URQUAN_SHIP").DaysLeft);
        Assert.Equal(2, story.Get("SLYLANDRO_MULTIPLIER"));
        var after = story.Fleets.ToList();
        // A save made now is without the two weeks: the fleets and standings as before them.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(fleets, saved.Story!.Fleets);
        Assert.Equal(alliances, saved.Story.Alliances);
        Assert.Equal(1, saved.Story.Get("SLYLANDRO_MULTIPLIER"));
        // Taken back with them.
        world.Leave("host");
        Assert.Equal(fleets, story.Fleets);
        Assert.Equal(alliances, story.Alliances);
        Assert.Equal(1, story.Get("SLYLANDRO_MULTIPLIER"));
        // The same days again go as they went.
        world.MoveClockDays(StarbaseVisit.LostDays);
        Assert.Equal(after, story.Fleets);
        Assert.Equal(Allied.Dead, story.Alliance("SPATHI_SHIP"));
    }

    [ContentFact]
    public void TheIlwrathsSphereTrackedByTheirTalkIsTakenBackWithTheOpening()
    {
        var world = WithTalks();
        var story = world.Story!;
        story.Set("RADIOACTIVES_PROVIDED", 1);
        story.Set("MOONBASE_DESTROYED", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.CommanderMet = true;
        var before = story.Fleet("ILWRATH_SHIP");
        Assert.False(before.Tracked);
        world.VisitStarbase(world.Host);
        // The commander's talk is the humans', who have no sphere.
        Assert.False(story.Fleet("HUMAN_SHIP").Tracked);
        Say(world, "comandr", "base_was_abandoned");
        Assert.Equal(VisitStep.Ilwrath, world.Visit!.Step);
        Assert.Equal(before with { Tracked = true }, story.Fleet("ILWRATH_SHIP"));
        Assert.Equal(new KnownSphere(1, 48, 1700), story.KnownSphere("host", "ILWRATH_SHIP"));
        // A save during it is without it (the mark and the host's copy); leaving undoes it.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(before, saved.Story!.Fleet("ILWRATH_SHIP"));
        Assert.Equal(default, saved.Story.KnownSphere("host", "ILWRATH_SHIP"));
        world.Leave("host");
        Assert.Null(world.Visit);
        Assert.Equal(before, story.Fleet("ILWRATH_SHIP"));
        Assert.Equal(default, story.KnownSphere("host", "ILWRATH_SHIP"));
    }

    [ContentFact]
    public void AFleetTheTalkTrackedAndTheTwoWeeksChangedIsTakenBackWhole()
    {
        // The Ilwrath growing (as a 3c event could leave them): their talk
        // tracks their sphere, then the two weeks change their fleet. The
        // days' take-back puts back the fleet from before the days (tracked),
        // so the talk's tracking has to be taken back after it.
        var world = Reported();
        var story = world.Story!;
        story.SetFleet("ILWRATH_SHIP", story.Fleet("ILWRATH_SHIP") with { Growth = 10 });
        var before = story.Fleet("ILWRATH_SHIP");
        Assert.False(before.Tracked);
        var wb = ToTheFight(world, "host");
        KillTheIlwrath(world, wb);
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        // The days of the fight went as days go (not the opening's to take
        // back): the fleet as the two weeks begin, but for the talk's tracking.
        Assert.Equal(VisitStep.TimePassing, world.Visit!.Step);
        var tracked = story.Fleet("ILWRATH_SHIP");
        Assert.True(tracked.Tracked);
        Assert.Equal(new KnownSphere(1, 48, 1700), story.KnownSphere("host", "ILWRATH_SHIP"));
        var expected = tracked with { Tracked = false };
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal(VisitStep.StarbaseReady, world.Visit!.Step);
        var after = story.Fleet("ILWRATH_SHIP");
        Assert.True(after.Tracked);
        Assert.Equal(new KnownSphere(1, 48, 1700), story.KnownSphere("host", "ILWRATH_SHIP"));
        Assert.Equal(tracked.ActualStrength + 10 * StarbaseVisit.LostDays, after.ActualStrength);
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(expected, saved.Story!.Fleet("ILWRATH_SHIP"));
        Assert.Equal(default, saved.Story.KnownSphere("host", "ILWRATH_SHIP"));
        world.Leave("host");
        Assert.Null(world.Visit);
        Assert.Equal(expected, story.Fleet("ILWRATH_SHIP"));
        Assert.Equal(default, story.KnownSphere("host", "ILWRATH_SHIP"));
    }

    [ContentFact]
    public void NoCargoGoesOverboardDuringAVisit()
    {
        var world = WithTalks();
        world.VisitStarbase(world.Host);
        Assert.False(world.DiscardCargo("host", 0));
    }

    [ContentFact]
    public void SavesKeepTheResourceUnitsAndTheMeeting()
    {
        var world = WithTalks();
        world.Host.Ship.Hold.ResourceUnits = 1234;
        world.CommanderMet = true;
        string json = HostSave.ToJson(world);
        var loaded = HostSave.FromJson(json, Systems, TestContent.Shapes);
        Assert.Equal((1234u, true), (loaded.Host.Ship.Hold.ResourceUnits, loaded.CommanderMet));
        Assert.Equal(50, loaded.Host.Ship.Hold.CrewCapacity);
    }

    [ContentFact]
    public void ASavedEscortHoldsItsKitsTenCrew()
    {
        var world = WithTalks(guest: true);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal((50, 10), (loaded.Host.Ship.Hold.CrewCapacity, loaded.Find("guest")!.Ship.Hold.CrewCapacity));
        Assert.Equal(10, loaded.Settings.EscortLoadout.CrewCapacity);
    }

    [ContentFact]
    public void AWatchersKeysDoNothingAndTheRepliersChoose()
    {
        var host = Session.HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Zelnick",
            Systems, TestContent.Shapes);
        host.World.TalkLibrary = Library.Value;
        host.Hello(1, "guest", "Guest", Net.Protocol.Version);
        host.World.UndockShown("guest");
        host.World.PutInOrbit("host", Sol, Earth, Luna);
        host.World.Host.Ship.Ip!.ReturnFromOrbit();
        host.World.PutInOrbit("guest", Sol, Earth, Luna);   // in orbit: its menu waits too
        host.World.VisitStarbase(host.World.Host);
        var me = new Session.PlayerSession(Systems, null, "host", TestContent.Shapes.HyperFlagship.Count);
        var watcher = new Session.PlayerSession(Systems, null, "guest", TestContent.Shapes.HyperFlagship.Count);
        var snap = host.Step(ShipInput.None);
        me.Observe(snap);
        watcher.Observe(snap);
        me.ShowTalk(host.TalkFor("host"));
        watcher.ShowTalk(TalkView.Decode(host.TalkUpdates().Single().Data));
        Assert.True(me.StoryPaused && watcher.StoryPaused);
        Assert.True(me.Replying);
        Assert.False(watcher.Replying);
        Assert.Contains(watcher.StatusLines(), l => l.Contains("Zelnick replies"));
        Assert.Equal(ShipInput.None, watcher.NextInput(ShipInput.Thrust));
        watcher.PressMenu(MenuKey.Select);
        Assert.Null(watcher.TakeReply());
        var menu = watcher.OrbitMenu!;
        var scan = menu.Selected;
        watcher.PressMenu(MenuKey.Down);
        Assert.Equal(scan, menu.Selected);   // the orbit menu waits for the story
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);
        Assert.Equal((1, 1), me.TakeReply());
        me.PressMenu(MenuKey.Select);        // one reply a set
        Assert.Null(me.TakeReply());
    }

    // The host's player session, answering through the host as Main does.
    private static void Answer(HostSession host, PlayerSession me, params string[] phrases)
    {
        foreach (string phrase in phrases)
        {
            me.Observe(host.Step(ShipInput.None));
            me.ShowTalk(host.TalkFor(me.PlayerId));
            int i = IndexOf(host, me.PlayerId, phrase);
            Assert.True(i >= 0, $"{phrase} isn't offered");
            while (me.ReplyCursor != i)
                me.PressMenu(MenuKey.Down);
            me.PressMenu(MenuKey.Select);
            var (round, index) = me.TakeReply()!.Value;
            Assert.True(host.ChooseReply(me.PlayerId, round, index), $"{phrase} wasn't taken");
            me.Observe(host.Step(ShipInput.None));
        }
        me.ShowTalk(host.TalkFor(me.PlayerId));
    }

    private static HostSession HostWithTalks()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Zelnick",
            Systems, TestContent.Shapes);
        host.World.TalkLibrary = Library.Value;
        host.StartVisit();
        return host;
    }

    // As the owner met it (2026-12-23): the commander's last words played on the Ilwrath's screen, the Ilwrath's after
    // their battle, and the commander's again after the two weeks. Each talk's last words belong to its own screen,
    // once, before what follows (DoCommunication, VisitStarBase).
    [ContentFact]
    public void EachTalksLastWordsAreHeardOnItsOwnScreenOnceBeforeWhatFollows()
    {
        var world = Reported(2);
        world.VisitStarbase(world.Host);
        var visit = world.Visit!;
        TalkView View() => world.TalkFor("host")!;
        void Reply(string script, string phrase)
        {
            int i = visit.Talk!.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts[script].PhraseNumber(phrase));
            Assert.True(world.ChooseReply("host", i));
        }
        // His last words, on his screen, for as long as the replier listens; nobody else says they're heard.
        List<string> Held(string script, VisitStep at)
        {
            var v = View();
            Assert.Equal((VisitStep.StoryClosing, at, script, 0), (v.Step, visit.At, v.Script, v.Replies.Count));
            Assert.NotEmpty(v.Lines);
            world.Step();
            Assert.True(View().Same(v));
            Assert.False(world.StoryClosingDone("g1", v.Round));
            Assert.True(world.StoryClosingDone("host", v.Round));
            Assert.False(world.StoryClosingDone("host", v.Round));
            return v.Lines.ToList();
        }
        Reply("comandr", "base_was_abandoned");
        var commanders = Held("comandr", VisitStep.Commander);
        Assert.Equal((VisitStep.Ilwrath, "ilwrath", ""), (View().Step, View().Script, View().Said));
        Assert.Empty(View().Lines.Intersect(commanders));
        Reply("ilwrath", "surrender");
        Assert.Null(world.Host.Ship.Battle);   // not before the Ilwrath has finished
        var ilwraths = Held("ilwrath", VisitStep.Ilwrath);
        Assert.Equal(VisitStep.IlwrathFight, visit.Step);
        Disarmed(world, visit.Fight!, 30, _ => ShipInput.None);   // its warp-in done
        KillTheIlwrath(world, visit.Fight!);
        Assert.Equal((VisitStep.Alliance, "comandr"), (View().Step, View().Script));
        Assert.NotEmpty(View().Lines);
        Assert.Empty(View().Lines.Intersect(ilwraths));
        while (visit.Step == VisitStep.Alliance)
            Assert.True(world.ChooseReply("host", 0));
        var goodbyes = Held("comandr", VisitStep.Alliance);
        // The two weeks, under his last screen: the same lines, so they aren't played again.
        Assert.Equal(VisitStep.TimePassing, visit.Step);
        Assert.Equal(goodbyes, View().Lines);
        string key = View().LinesKey;
        while (visit.Step == VisitStep.TimePassing)
        {
            Assert.Equal(key, View().LinesKey);
            world.Step();
        }
        Assert.Equal((VisitStep.StarbaseReady, "starbas"), (View().Step, View().Script));
        Assert.Empty(View().Lines.Intersect(goodbyes));
    }

    [ContentFact]
    public void ARepliersSecondVisitTakesItsReplies()
    {
        // Rounds count on through the game, so what was answered in one
        // visit doesn't stop the next one's being answered.
        var host = HostWithTalks();
        var me = new PlayerSession(Systems, null, "host", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(host.Step(ShipInput.None));
        Answer(host, me, "yes_this_is_supply_ship", "i_lied", "ok_i_will_get_radios");
        host.World.Hear();
        Assert.Null(host.World.Visit);
        var story = host.World.Story!;
        story.Set("RADIOACTIVES_PROVIDED", 1);
        story.Set("MOONBASE_DESTROYED", 1);
        host.World.VisitStarbase(host.World.Host);
        Assert.Equal(5, host.World.Visit!.Round);   // three sets, his last words' own round, this one
        Answer(host, me, "base_was_abandoned");
        host.World.Hear();
        Assert.Equal(VisitStep.Ilwrath, host.World.Visit!.Step);
    }

    [ContentFact]
    public void TheRepliesPassingOnIsSentToEveryoneAndTheStarterBackWatches()
    {
        var host = HostWithTalks();
        host.World.Leave("host");   // a guest starts it instead, below
        host.World.Join("host", "Zelnick");
        Assert.Null(host.World.Visit);
        host.Hello(1, "guest", "Guest", Net.Protocol.Version);
        host.Hello(2, "third", "Third", Net.Protocol.Version);
        host.World.UndockShown("guest");
        host.World.UndockShown("third");
        var guest = host.World.Find("guest")!;
        host.World.VisitStarbase(guest);
        Assert.Equal(2, host.TalkUpdates().Count);
        Assert.True(host.ChooseReply("guest", host.World.Visit!.Round, IndexOf(host, "guest", "yes_this_is_supply_ship")));
        var said = TalkView.Decode(host.TalkUpdates().Single(u => u.Peer == 2).Data)!;
        Assert.Contains("supply", said.Said, StringComparison.OrdinalIgnoreCase);   // watchers see the reply chosen
        var save = HostSave.FromJson(host.SaveJson()!, Systems, TestContent.Shapes);
        host.GuestLeft(1);
        var view = TalkView.Decode(Assert.Single(host.TalkUpdates()).Data)!;   // the third player's
        Assert.Equal("host", view.Replier);
        Assert.Equal("host", host.TalkFor("host")!.Replier);
        // A save while the replies are the host's is still of the game without the visit.
        var saved = HostSave.FromJson(host.SaveJson()!, Systems, TestContent.Shapes);
        Assert.False(saved.CommanderMet);
        Assert.Equal(save.Story!.Get("STARBASE_AVAILABLE"), saved.Story!.Get("STARBASE_AVAILABLE"));
        // The starter comes back: they watch, and can't reply.
        host.Hello(3, "guest", "Guest", Net.Protocol.Version);
        Assert.Equal("host", host.TalkFor("guest")!.Replier);
        Assert.False(host.ChooseReply("guest", host.World.Visit!.Round, 0));
    }

    [ContentFact]
    public void AnUndoneVisitPutsBackOnlyWhatItsTalksWrote()
    {
        var world = WithTalks();
        world.Host.Ship.Flight.Fuel = 150;
        world.VisitStarbase(world.Host);
        Say(world, "comandr", "yes_this_is_supply_ship");
        Say(world, "comandr", "i_lied");
        Say(world, "comandr", "need_fuel_mercury");
        world.Story!.Set("SPATHI_VISITS", 2);   // something else changed the story meanwhile
        world.Leave("host");                     // no one to take the replies: undone
        Assert.Null(world.Visit);
        Assert.Equal((0, 2), (world.Story.Get("GIVEN_FUEL_BEFORE"), world.Story.Get("SPATHI_VISITS")));
        Assert.Equal(150u, world.Host.Ship.Flight.Fuel);
        Assert.False(world.CommanderMet);
        Assert.Null(world.VisitOf("host"));      // nothing to show of it
    }

    [Fact]
    public void EveryPortedScriptHasARuleAndTheStarbasesDependsOnTheVisit()
    {
        Assert.All(TalkLibrary.Ported, s => Assert.Contains(s, TalkRules.Scripts));
        var story = StoryState.NewGame(Rules, new GameClock(2155, 2, 17));
        Assert.True(TalkRules.IsStory("comandr", story));
        Assert.False(TalkRules.IsStory("ilwrath", story));   // met in space (3b): ordinary
        Assert.False(TalkRules.IsStory("starbas", story));   // from the starbase's menu
        story.Set("MOONBASE_ON_SHIP", 1);
        Assert.True(TalkRules.IsStory("starbas", story));
        // Every script is ported since stage 3b-2 item 11; a name that isn't a script has no rule.
        Assert.Throws<KeyNotFoundException>(() => TalkRules.IsStory("no-such-script", story));
    }

    [ContentFact]
    public void ALeaveOrbitChosenAsAPauseStartsWaitsForIt()
    {
        var host = HostWithTalks();
        host.Hello(1, "guest", "Guest", Net.Protocol.Version);
        host.World.UndockShown("guest");
        host.World.PutInOrbit("guest", Sol, Earth, Luna);
        var watcher = new PlayerSession(Systems, null, "guest", TestContent.Shapes.HyperFlagship.Count);
        watcher.Observe(host.World.Snapshot());
        Assert.Equal(ShipInput.None, watcher.NextInput(ShipInput.None));
        Assert.True(watcher.StoryPaused);
    }

    [ContentFact]
    public void WatchersAreSentHowTheReplierPagesTheStoryTalk()
    {
        var host = HostWithTalks();
        host.Hello(1, "guest", "Guest", Net.Protocol.Version);
        host.World.UndockShown("guest");
        var world = host.World;
        int round = world.Visit!.Round;
        int Lines() => host.TalkFor("host")!.LinesHash;
        Assert.Empty(host.TalkFor("guest")!.PagingSoFar);
        Assert.Equal(Lines(), TalkView.Decode(host.TalkFor("guest")!.Encode())!.LinesHash);   // the same everywhere
        // Only the replier pages it, and only the lines shown, in the set of replies shown.
        Assert.False(host.PageTalk("guest", round, Lines(), TalkPage.Skip));
        Assert.False(host.PageTalk("host", round - 1, Lines(), TalkPage.Skip));
        Assert.False(host.PageTalk("host", round, Lines() + 1, TalkPage.Skip));   // lines a reply has just replaced
        Assert.True(host.PageTalk("host", round, Lines(), TalkPage.Skip));
        host.GuestPageTalk(1, round, Lines(), (int)TalkPage.Back);   // a watcher's: ignored
        Assert.True(host.PageTalk("host", round, Lines(), TalkPage.Summary));
        var watched = host.TalkFor("guest")!;
        Assert.Equal(new[] { TalkPage.Skip, TalkPage.Summary }, watched.PagingSoFar);
        Assert.Equal(watched.PagingSoFar, host.TalkFor("host")!.PagingSoFar);
        // It's sent: the view changed.
        Assert.Equal(new[] { TalkPage.Skip, TalkPage.Summary },
            TalkView.Decode(host.TalkUpdates().Single(u => u.Peer == 1).Data)!.PagingSoFar);
        // A reply: new lines, paged afresh; a page for the old ones refused.
        int old = Lines();
        Assert.True(host.ChooseReply("host", round, IndexOf(host, "host", "yes_this_is_supply_ship")));
        Assert.Empty(host.TalkFor("guest")!.PagingSoFar);
        Assert.False(host.PageTalk("host", world.Visit!.Round, old, TalkPage.Skip));
        Assert.True(host.PageTalk("host", world.Visit!.Round, Lines(), TalkPage.Back));
        Assert.Equal(new[] { TalkPage.Back }, host.TalkFor("guest")!.PagingSoFar);
        // The replier leaves: the replies, and the paging, pass to the guest; the one who left is refused.
        world.Leave("host");
        Assert.Equal("guest", world.Visit!.Replier.Id);
        int lines = host.TalkFor("guest")!.LinesHash;
        Assert.False(host.PageTalk("host", world.Visit.Round, lines, TalkPage.Skip));
        host.GuestPageTalk(1, world.Visit.Round, lines, (int)TalkPage.Skip);
        host.GuestPageTalk(1, world.Visit.Round, lines, 256);   // past the pages: not one cut down to Skip
        host.GuestPageTalk(1, world.Visit.Round, lines, -1);
        Assert.Equal(new[] { TalkPage.Back, TalkPage.Skip }, host.TalkFor("guest")!.PagingSoFar);
        // Every page has its number on the wire, and one past the last is refused.
        host.GuestPageTalk(1, world.Visit.Round, lines, (int)TalkPage.Last);
        host.GuestPageTalk(1, world.Visit.Round, lines, (int)TalkPage.Forward);
        host.GuestPageTalk(1, world.Visit.Round, lines, Enum.GetValues<TalkPage>().Length);
        Assert.Equal(new[] { TalkPage.Back, TalkPage.Skip, TalkPage.Last, TalkPage.Forward }, host.TalkFor("guest")!.PagingSoFar);
        // Bounded.
        for (int i = 4; i < TalkView.MostPaging * 3 / 4; ++i)
            Assert.True(world.PageTalk("guest", world.Visit.Round, lines, TalkPage.Back));
        foreach (var held in new[] { TalkPage.Back, TalkPage.Forward, TalkPage.Last })
            Assert.False(world.PageTalk("guest", world.Visit.Round, lines, held));
        // Left held down leaves room for the skips and the summary.
        for (int i = TalkView.MostPaging * 3 / 4; i < TalkView.MostPaging; ++i)
            Assert.True(world.PageTalk("guest", world.Visit.Round, lines, i % 2 == 0 ? TalkPage.Skip : TalkPage.Summary));
        Assert.False(world.PageTalk("guest", world.Visit.Round, lines, TalkPage.Skip));
    }

    // ------------------------------------------------------------ the Ilwrath's fight (stage 4a item 9)

    // The errands done (the radioactives given, the Lunar base taken and
    // aboard, the commander met), with the talks and the battle's kit; the
    // host and guests g1 ... in Earth's inner system, by the starbase.
    internal static GameWorld Reported(int players = 1)
    {
        var world = WorldBattleTests.InSol(players);
        world.TalkLibrary = Library.Value;
        foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
            world.Story!.Set(f, 1);
        world.CommanderMet = true;
        return world;
    }

    // The starter reports the base and answers the Ilwrath: its fight
    // starts, the starter warping in.
    internal static WorldBattle ToTheFight(GameWorld world, string starter)
    {
        world.VisitStarbase(world.Find(starter)!);
        Say(world, "comandr", "base_was_abandoned");
        Say(world, "ilwrath", "surrender");
        var wb = world.Visit!.Fight!;
        for (int i = 0; i < 60 && !WorldBattleTests.Warped(wb.Battle); ++i)
            Disarmed(world, wb, 1);
        Assert.True(WorldBattleTests.Warped(wb.Battle));
        return wb;
    }

    // Frames with the Ilwrath unable to fire or cloak, so nothing it does decides a test.
    private static void Disarmed(GameWorld world, WorldBattle wb, int frames, Func<string, ShipInput>? keys = null)
    {
        for (int i = 0; i < frames; ++i)
        {
            if (wb.Outcome is null)
                wb.Enemy.WeaponCounter = wb.Enemy.SpecialCounter = 2;
            WorldBattleTests.Run(world, 1, keys);
        }
    }

    // Players by the starbase, there as the fight started, fly off and
    // back into its marker: they join, and warp in.
    private static void FlyIn(GameWorld world, WorldBattle wb, params string[] ids)
    {
        foreach (var id in ids)
            world.Find(id)!.Ship.Ip!.EscapeCounter = 250;
        Disarmed(world, wb, 12, id => ids.Contains(id) ? ShipInput.Thrust : ShipInput.None);
        int back = (world.Find(ids[0])!.Ship.Ip!.Facing + 8) % 16;
        for (int i = 0; i < 300 && world.Find(ids[0])!.Ship.Ip!.Facing != back; ++i)
            Disarmed(world, wb, 1, id => ids.Contains(id) ? ShipInput.Left : ShipInput.None);
        for (int i = 0; i < 400 && ids.Any(id => world.Find(id)!.Ship.Battle is null); ++i)
            Disarmed(world, wb, 1, id => ids.Contains(id) && world.Find(id)!.Ship.Battle is null ? ShipInput.Thrust : ShipInput.None);
        Assert.All(ids, id => Assert.Same(wb, world.Find(id)!.Ship.Battle));
        for (int i = 0; i < 60 && !WorldBattleTests.Warped(wb.Battle); ++i)
            Disarmed(world, wb, 1);
        Assert.True(WorldBattleTests.Warped(wb.Battle));
    }

    // The Ilwrath killed, and its explosion over: the fight ends.
    private static void KillTheIlwrath(GameWorld world, WorldBattle wb)
    {
        WorldBattleTests.Kill(wb.Battle, wb.Enemy);
        for (int i = 0; i < 600 && wb.Outcome is null; ++i)
            Run(world, 1);
        Assert.NotNull(wb.Outcome);
    }

    // The alliance and the starbase's opening, answered by whoever replies.
    private static void ToTheStarbaseReady(GameWorld world)
    {
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        Run(world, StarbaseVisit.TimePassingFrames);
        Say(world, "starbas", "goodbye_commander");
        Assert.Null(world.Visit);
        Assert.Equal(1, world.Story!.Get("STARBASE_AVAILABLE"));
    }

    // Audit finding F28: a guest wins the Ilwrath's fight while the host's flagship is exploding in another
    // battle: the alliance talk isn't started (it waits, the game over coming first).
    [ContentFact]
    public void TheIlwrathKilledWhileTheFlagshipExplodesElsewhereStartsNoAllianceTalk()
    {
        var world = Reported(2);
        var other = world.StartBattle("host", WorldBattleTests.Ilwrath);
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        for (int i = 0; i < 60 && !WorldBattleTests.Warped(other.Battle); ++i)
            Run(world, 1);
        // The Ilwrath killed, then the flagship: its crew run out as the Ilwrath's fight ends (each's end 109 frames on).
        WorldBattleTests.Kill(wb.Battle, wb.Enemy);
        Run(world, 20);
        WorldBattleTests.Kill(other.Battle, other.FighterOf("host")!.Starship);
        bool talked = false;
        for (int i = 0; i < 600 && !world.GameOver; ++i)
        {
            Run(world, 1);
            talked |= visit.Step == VisitStep.Alliance || world.TalkFor("g1")?.Step == VisitStep.Alliance;
        }
        Assert.NotNull(wb.Outcome);
        Assert.True(world.GameOver);
        Assert.False(talked);
    }

    [ContentFact]
    public void TheIlwrathsTalkEndsInItsFightByEarthAndWinningItGoesOnToTheAlliance()
    {
        var world = Reported(2);
        var host = world.Host;
        var story = world.Story!;
        world.VisitStarbase(host);
        var visit = world.Visit!;
        Say(world, "comandr", "base_was_abandoned");
        Assert.Equal(1, story.Get("PROBE_ILWRATH_ENCOUNTER"));
        Say(world, "ilwrath", "surrender");

        // The talk hands over: no pause, the starter's ship in its battle where it was, by the starbase.
        Assert.Equal(VisitStep.IlwrathFight, visit.Step);
        Assert.Same(visit, world.Visit);
        Assert.False(world.StoryPaused);
        var wb = visit.Fight!;
        Assert.Same(wb, Assert.Single(world.Battles));
        Assert.Null(host.Ship.Visit);
        Assert.Equal((Activity.Battle, "host"), (host.Ship.Activity, wb.StartedBy));
        Assert.Equal(new BattlePlace(Sol, Earth, host.Ship.Ip!.Location.X, host.Ship.Ip.Location.Y), wb.Place);
        // UQM's Earth Ilwrath: 7 crew, no cloak, no salvage, no retreat.
        Assert.Equal(new BattleStart(EnemyCrew: 7, NoCloak: true, PaysSalvage: false, RetreatAllowed: false), wb.Start);
        Assert.Equal((ShipDescriptions.Ilwrath, 7), (wb.EnemyShip.Id, (int)wb.Enemy.CrewLevel));
        // Everyone is shown the Ilwrath's closing lines, as a talk over; the guest sees its marker.
        foreach (var id in new[] { "host", "g1" })
        {
            var view = world.TalkFor(id)!;
            Assert.Equal((VisitStep.Done, "ilwrath"), (view.Step, view.Script));
            Assert.NotEmpty(view.Lines);
            Assert.Empty(view.Replies);
        }
        Assert.Same(wb, Assert.Single(world.MarkersFor("g1")));
        // Its warp-in done, its first frames run: the Ilwrath has its 7 crew, and Escape doesn't retreat.
        Disarmed(world, wb, 30, id => id == "host" ? ShipInput.TakeOff : ShipInput.None);
        Assert.Equal(7, wb.Enemy.RaceDesc!.CrewLevel);
        Assert.True(wb.Battle.Fighting(wb.FighterOf("host")!.Starship));
        // A save meanwhile: the game without the visit, the starter's hold and fuel as before it, whatever they are now.
        host.Ship.Flight.Fuel += 300;
        host.Ship.Hold.ResourceUnits += 77;
        var midFight = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal(visit.FuelBefore, midFight.Host.Ship.Flight.Fuel);
        Assert.Equivalent(visit.HoldBefore, midFight.Host.Ship.Hold.Save(), strict: true);
        Assert.Equal(0, midFight.Story!.Get("PROBE_ILWRATH_ENCOUNTER"));
        Assert.Empty(midFight.Battles);
        // No other opening meanwhile: the guest touching the starbase stays in flight.
        world.VisitStarbase(world.Find("g1")!);
        Assert.Same(visit, world.Visit);
        Assert.Null(world.Find("g1")!.Ship.Visit);

        KillTheIlwrath(world, wb);
        Assert.Equal((BattleOutcome.Won, 0u), (wb.Outcome, wb.SalvagePaid));
        Assert.Empty(world.Battles);
        // The commander's alliance talk follows, the starter talking again and replying.
        Assert.Equal((VisitStep.Alliance, host), (visit.Step, visit.Replier));
        Assert.True(world.StoryPaused);
        Assert.Same(visit, host.Ship.Visit);
        Assert.Equal(Activity.Talk, host.Ship.Activity);
        Assert.Contains("comandr", world.TalkFor("g1")!.Script);
        ToTheStarbaseReady(world);
        Assert.Equal((0, 1), (story.Get("PROBE_ILWRATH_ENCOUNTER"), story.Get("NEW_ALLIANCE_NAME")));
        // The starter docks, as the opening ends.
        Assert.Equal((Activity.Starbase, VisitStep.Menu), (host.Ship.Activity, host.Ship.Visit!.Step));
    }

    [ContentFact]
    public void AnotherPlayerInTheFightWinsItWithTheStarterWhoGoesOnAndDocks()
    {
        var world = Reported(2);
        var wb = ToTheFight(world, "g1");
        var g1 = world.Find("g1")!;
        Assert.Equal(Activity.Battle, g1.Ship.Activity);
        FlyIn(world, wb, "host");
        Assert.Equal(new[] { "g1", "host" }, wb.Fighters.Select(f => f.Player.Id));
        KillTheIlwrath(world, wb);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Assert.Equal((VisitStep.Alliance, g1), (world.Visit!.Step, world.Visit.Replier));
        Assert.Same(world.Visit, g1.Ship.Visit);
        ToTheStarbaseReady(world);
        Assert.Equal(Activity.Starbase, g1.Ship.Activity);
        Assert.Equal(Activity.InnerSystem, world.Host.Ship.Activity);
    }

    [ContentFact]
    public void TheStarterWreckedPassesTheRepliesOnAndNobodyDocks()
    {
        var world = Reported(2);
        var wb = ToTheFight(world, "g1");
        var g1 = world.Find("g1")!;
        var holdBefore = world.Visit!.HoldBefore;
        FlyIn(world, wb, "host");
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("g1")!.Starship);
        Run(world, 1);
        // A save meanwhile: the game without the visit, the starter a wreck with its hold from before it.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.True(saved.Find("g1")!.Ship.Wreck);
        Assert.Equivalent(holdBefore with { Crew = 0 }, saved.Find("g1")!.Ship.Hold.Save(), strict: true);
        Assert.Equal(0, saved.Story!.Get("PROBE_ILWRATH_ENCOUNTER"));
        Assert.Null(saved.Visit);

        KillTheIlwrath(world, wb);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Assert.True(g1.Ship.Wreck);
        Assert.Equal((wb.Place.X, wb.Place.Y), ((int)g1.Ship.Ip!.Location.X, (int)g1.Ship.Ip.Location.Y));
        // The replies pass to the next player in join order, the host; the wreck watches.
        var visit = world.Visit!;
        Assert.Equal((VisitStep.Alliance, world.Host), (visit.Step, visit.Replier));
        Assert.Same(g1, visit.Starter);
        Assert.Null(g1.Ship.Visit);
        Assert.Null(world.Host.Ship.Visit);
        Assert.Same(visit, world.VisitOf("g1"));
        Assert.False(world.ChooseReply("g1", 0));
        ToTheStarbaseReady(world);
        Assert.True(visit.Done);
        Assert.False(visit.Undone);
        // Nobody docked; the wreck stays by Earth for a friend to revive, and saw the story's end.
        Assert.Equal((Activity.InnerSystem, Activity.InnerSystem), (world.Host.Ship.Activity, g1.Ship.Activity));
        Assert.Null(g1.Ship.Visit);
        Assert.True(g1.Ship.Wreck);
        Assert.Equal(VisitStep.Done, world.TalkFor("g1")!.Step);
        Assert.Equal("starbas", world.TalkFor("g1")!.Script);
    }

    [ContentFact]
    public void TheStarterGoneAndAnotherWinningPassesTheRepliesOnAndNobodyDocks()
    {
        var world = Reported(2);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        FlyIn(world, wb, "host");
        // The starter, hurt down to its captain and 1 crew, disconnects: a retreat at once, paying its fuel, though the fight
        // can't be retreated from; its part of the visit settled there and then: its hold as before the
        // visit, but with the crew it left with (not refunded, though the fight is then won).
        var starship = wb.FighterOf("g1")!.Starship;
        wb.Battle.DoDamage(starship.Ship!, (short)(starship.RaceDesc!.CrewLevel - 2));
        g1.Ship.Hold.ResourceUnits += 50;
        g1.Ship.Flight.Fuel = 900;   // whatever it is as it leaves: put back as before the visit, less 5 units
        world.Leave("g1");
        var left = wb.FighterOf("g1")!;
        Assert.Equal((BattleExit.Disconnected, 1), (left.Exit, left.CrewLeft));
        Assert.True(visit.StarterSettled);
        Assert.Equal(700u, g1.Ship.Flight.Fuel);
        Assert.Equivalent(visit.HoldBefore with { Crew = 1 }, g1.Ship.Hold.Save(), strict: true);
        Assert.Equal(VisitStep.IlwrathFight, visit.Step);   // the fight goes on: not taken back
        // A save meanwhile: the game without the visit, the starter's disconnect paid.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equal((700u, 0), (saved.Find("g1")!.Ship.Flight.Fuel, saved.Story!.Get("PROBE_ILWRATH_ENCOUNTER")));

        // The starter back, flying by the starbase, outside the fight (it left it), its ship its own again.
        Assert.Equal(JoinResult.Rejoined, world.Join("g1", "Guest 1"));
        Assert.Equal(Activity.InnerSystem, g1.Ship.Activity);
        world.TakeNotices();
        // The Ilwrath's talk is story while the fight goes on: an Ilwrath
        // group passes through everyone, the starter back included (its
        // talk would be refused as story, and the host's world stop).
        world.DialogueLocks = Comm.DialogueLocks.Load(DataDir);   // the races' conversations, as the game has them
        int ilwrath = world.Story!.Rules.RaceIndex("ILWRATH_SHIP");
        Assert.False(world.MayMeet(g1, ilwrath));
        Assert.False(world.MayMeet(world.Host, ilwrath));
        // Their homeworld, flown into by the starter: an ordinary fly-by.
        int ilwrathStar = world.Systems!.Map.Stars.Single(s => s.Special == "ILWRATH_DEFINED").Number;
        world.PutInOrbit("g1", ilwrathStar, 0);
        Assert.Null(world.MeetingOf("g1"));
        Assert.Null(world.DialogueLocks.Holder("ILWRATH_CONVERSATION"));
        Assert.Equal(Activity.InnerSystem, g1.Ship.Activity);   // no orbit: by the world
        // A broadcaster there: not now, for the starter too, who isn't told
        // another player is talking (it's the one said to hold the talk).
        world.SetDevice("g1", "UMGAH_BROADCASTERS_ON_SHIP");
        int broadcaster = world.Story.Rules.Devices.All.Single(d => d.Name == "UMGAH_HYPERWAVE_DEVICE").Id;
        Assert.Equal(DeviceOutcome.NotNow, world.UseDevice("g1", broadcaster));
        Assert.Null(world.MeetingOf("g1"));
        // Nor, since it came back, at the homeworld either.
        Assert.DoesNotContain(world.TakeNotices(), n => n.PlayerId == "g1" && n.Event == NoticeEvent.Talking);
        world.PutInOrbit("g1", Sol, Earth, Luna);
        world.Find("g1")!.Ship.Ip!.ReturnFromOrbit();   // back by the starbase
        g1.Ship.Flight.Fuel = 650;
        KillTheIlwrath(world, wb);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Assert.Equal((VisitStep.Alliance, world.Host), (visit.Step, visit.Replier));
        Assert.Null(g1.Ship.Visit);
        Assert.Same(visit, world.VisitOf("g1"));   // watching the story with the others
        ToTheStarbaseReady(world);
        Assert.True(visit.Done);
        Assert.False(visit.Undone);
        Assert.Equal((Activity.InnerSystem, Activity.InnerSystem), (world.Host.Ship.Activity, g1.Ship.Activity));
        Assert.Equal((650u, 1), (g1.Ship.Flight.Fuel, g1.Ship.Hold.Crew));
    }

    [ContentFact]
    public void TheTalksAfterTheStarterLeftAreTheAnswerersShips()
    {
        // The starter g1, carrying 10 units of common minerals, disconnects from the fight and stays away; the host
        // wins it and answers the talks after: its ship's name in them, the gift its own, and g1's minerals not
        // offered for sale (the host has none).
        var world = Reported(3);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        Assert.True(world.Rename("g1", "Wanderer", null));
        Assert.True(world.Rename("host", "Lodestar", null));
        var minerals = new int[ShipHold.Categories];
        minerals[0] = 10;
        g1.Ship.Hold.MoveCargo(minerals, 0, +1);
        var wb = ToTheFight(world, "g1");
        FlyIn(world, wb, "host");
        world.Leave("g1");
        uint[] before = world.Players.Select(p => p.Ship.Hold.ResourceUnits).ToArray();
        KillTheIlwrath(world, wb);
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        Run(world, StarbaseVisit.TimePassingFrames);
        var view = TalkView.Of(world.Visit)!;
        Assert.Equal((VisitStep.StarbaseReady, "host"), (view.Step, view.Replier));
        string lines = string.Join(" ", view.Lines);
        Assert.Contains("Lodestar", lines);
        Assert.DoesNotContain("Wanderer", lines);
        var talk = world.Visit!.Talk!;
        Assert.DoesNotContain(Scripts["starbas"].PhraseNumber("have_minerals"), talk.Replies.Select(r => r.Phrase));
        Say(world, "starbas", "goodbye_commander");
        Assert.Null(world.Visit);
        Assert.Equal(10, g1.Ship.Hold.Minerals[0]);
        Assert.Equal(new uint[] { 2500, 0, 0 }, world.Players.Select((p, i) => p.Ship.Hold.ResourceUnits - before[i]).ToArray());
    }

    [ContentFact]
    public void TheRepliesPassedOnTheTalkIsTheNewAnswerersAndTakingItBackPutsBackEachShip()
    {
        // The guest starts the story; the host carries 10 units of common minerals.
        var world = WithTalks(guest: true);
        var guest = world.Find("guest")!;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        guest.Ship.Ip!.ReturnFromOrbit();
        var minerals = new int[ShipHold.Categories];
        minerals[0] = 10;
        world.Host.Ship.Hold.MoveCargo(minerals, 0, +1);
        world.Host.Ship.Hold.LanderLeaves();   // its lander out, its crew with it
        int hostAboard = world.Host.Ship.Hold.Crew;
        var hostHold = world.Host.Ship.Hold.Save();
        uint hostFuel = world.Host.Ship.Flight.Fuel;
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(guest);
        var visit = world.Visit!;
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal((VisitStep.StarbaseReady, 2500u), (visit.Step, guest.Ship.Hold.ResourceUnits));
        // The guest leaves: the replies pass to the host, and the talk goes on with the host's ship.
        world.Leave("guest");
        Assert.Same(world.Host, visit.Replier);
        // The replies offered stay as they were offered (for the guest's ship: no sale); the next set is for the host's.
        Assert.DoesNotContain(Scripts["starbas"].PhraseNumber("have_minerals"), visit.Talk!.Replies.Select(r => r.Phrase));
        Say(world, "starbas", "need_info");
        Say(world, "starbas", "no_need_info");
        Say(world, "starbas", "have_minerals");
        uint worth = (uint)(10 * story.ElementWorth[0]);
        Assert.Equal((0, worth), (world.Host.Ship.Hold.Minerals[0], world.Host.Ship.Hold.ResourceUnits));
        Assert.NotNull(TalkView.Of(visit)!.Sale);   // the host's sale, counted down on its screen
        // A save meanwhile is of the game without the visit: the host's minerals aboard, unsold.
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        Assert.Equivalent(hostHold, saved.Host.Ship.Hold.Save(), strict: true);
        Assert.Equal(0u, saved.Find("guest")!.Ship.Hold.ResourceUnits);
        // The host gone too, nobody left to answer: taken back, each ship as before its talks.
        world.Leave("host");
        Assert.True(visit.Undone);
        Assert.Equivalent(hostHold, world.Host.Ship.Hold.Save(), strict: true);
        Assert.Equal((hostFuel, hostAboard), (world.Host.Ship.Flight.Fuel, world.Host.Ship.Hold.Crew));   // the lander's crew not counted aboard
        Assert.Equal(0u, guest.Ship.Hold.ResourceUnits);
    }

    // Audit finding F29: "new devices" offered for the guest's ship, the replies passed to the host whose ship has
    // none: nothing said of devices (no head and tail with nothing between), as a sale offered so isn't made.
    [ContentFact]
    public void NewDevicesOfferedForAShipLeftAreNotTalkedOfForTheNextReplier()
    {
        var world = WithTalks(guest: true);
        var guest = world.Find("guest")!;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        guest.Ship.Ip!.ReturnFromOrbit();
        world.SetDevice("guest", "TALKING_PET_ON_SHIP");   // the guest's ship's alone
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(guest);
        var visit = world.Visit!;
        Run(world, StarbaseVisit.TimePassingFrames);
        Say(world, "starbas", "need_info");
        Say(world, "starbas", "no_need_info");
        Assert.Same(guest, visit.Replier);
        Assert.Contains(Scripts["starbas"].PhraseNumber("new_devices"), visit.Talk!.Replies.Select(r => r.Phrase));
        world.Leave("guest");
        Assert.Same(world.Host, visit.Replier);
        Say(world, "starbas", "new_devices");
        var talk = visit.Talk!;
        var head = Scripts["starbas"].PhraseNumber("DEVICE_HEAD");
        Assert.DoesNotContain(talk.Events.OfType<LineQueued>(), l => l.Phrase == head);
        Assert.DoesNotContain(Scripts["starbas"].PhraseNumber("new_devices"), talk.Replies.Select(r => r.Phrase));
        Assert.Contains(Scripts["starbas"].PhraseNumber("goodbye_commander"), talk.Replies.Select(r => r.Phrase));
    }

    [ContentFact]
    public void AStarterBackDocksAndAnswersItsOwnMenuTalks()
    {
        var world = WithTalks(guest: true);
        var guest = world.Find("guest")!;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        guest.Ship.Ip!.ReturnFromOrbit();
        Assert.True(world.Rename("guest", null, "Quinlan"));
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(guest);
        var visit = world.Visit!;
        Run(world, StarbaseVisit.TimePassingFrames);
        // The guest leaves and comes back while the host answers: the host ends the talk, and the guest docks.
        world.Leave("guest");
        Assert.Equal(JoinResult.Rejoined, world.Join("guest", "Guest"));
        Assert.Same(world.Host, visit.Replier);
        Say(world, "starbas", "goodbye_commander");
        Assert.Equal(VisitStep.Menu, guest.Ship.Visit!.Step);
        Assert.Same(guest, visit.Replier);
        Assert.Equal(2500u, guest.Ship.Hold.ResourceUnits);   // given as it answered, not split
        // Its own talk with the commander: its names, its ship.
        Assert.Equal(GameWorld.CommanderTalk.Started, world.TalkToCommander("guest", out _));
        var own = guest.Ship.Visit!;
        Assert.Equal((VisitStep.MenuTalk, "guest", "Quinlan"), (own.Step, TalkView.Of(own)!.Replier, own.Talk!.Ship.CaptainName));
    }

    [ContentFact]
    public void ASettledStartersLaterTalksAreTakenBackWithTheVisit()
    {
        // The starter g1 leaves the fight (settled) and comes back; the host wins it and answers, then leaves as
        // two weeks pass: g1 answers the starbase's readiness, then leaves too, and the visit is taken back.
        var world = Reported(2);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        FlyIn(world, wb, "host");
        world.Leave("g1");
        Assert.True(visit.StarterSettled);
        Assert.Equal(JoinResult.Rejoined, world.Join("g1", "Guest 1"));
        var settled = g1.Ship.Hold.Save();
        KillTheIlwrath(world, wb);
        Say(world, "comandr", "cook_their_butts");
        Say(world, "comandr", "name_2");
        world.Leave("host");
        Assert.Same(g1, visit.Replier);
        Run(world, StarbaseVisit.TimePassingFrames);
        Assert.Equal((VisitStep.StarbaseReady, settled.ResourceUnits + 2500), (visit.Step, g1.Ship.Hold.ResourceUnits));
        world.Leave("g1");
        Assert.True(visit.Undone);
        Assert.Equivalent(settled, g1.Ship.Hold.Save(), strict: true);
    }

    [ContentFact]
    public void RepliesOfferedForTheLastAnswerersShipDoNothingOddOnTheNext()
    {
        // The guest, carrying minerals, is offered the sale, then leaves: the host, with none, chooses it.
        var world = WithTalks(guest: true);
        var guest = world.Find("guest")!;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        guest.Ship.Ip!.ReturnFromOrbit();
        var minerals = new int[ShipHold.Categories];
        minerals[0] = 10;
        guest.Ship.Hold.MoveCargo(minerals, 0, +1);
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(guest);
        var visit = world.Visit!;
        Run(world, StarbaseVisit.TimePassingFrames);
        world.Leave("guest");
        Say(world, "starbas", "have_minerals");
        // Nothing sold, no load counted, no sale shown; the guest's minerals untouched.
        Assert.Equal((0u, 0, 10), (world.Host.Ship.Hold.ResourceUnits, story.Get("LIGHT_MINERAL_LOAD"), guest.Ship.Hold.Minerals[0]));
        Assert.Null(TalkView.Of(visit)!.Sale);
        Assert.Empty(visit.Talk!.Sales);

        // A lander given to a ship already full (offered for one short of them) leaves it full.
        world.Host.Ship.Hold.SetLanders(ShipHold.MaxLanders);
        var ship = new AnswererTalkShip(() => world.Host, Library.Value.Strings, world);
        ship.Landers++;
        Assert.Equal(ShipHold.MaxLanders, world.Host.Ship.Hold.Landers);
    }

    [ContentFact]
    public void TakingTheTalksBackLeavesALanderThatIsOutItsCrewAndItsPlace()
    {
        // The talks give the host a lander with 4 crew (the commander's NewLander); it sends the lander out, then the
        // talks are taken back: the crew from those aboard, and the lander that is out stays counted till it's back.
        var world = WithTalks();
        var hold = world.Host.Ship.Hold;
        hold.SetLanders(0);
        var ship = new AnswererTalkShip(() => world.Host, Library.Value.Strings, world);
        ship.Landers++;
        ship.Crew += 4;
        hold.LanderLeaves();
        int aboard = hold.Crew;
        // A save meanwhile, the lander as back aboard: it stays the ship's there too.
        var saved = ship.Changes[world.Host].Without(hold.Save(), world.Host.Ship.Flight.Fuel, hold.CrewCapacity, landersAtLeast: 1);
        Assert.Equal(1, saved.Hold.Landers);
        ship.Changes[world.Host].TakeBackFrom(world.Host.Ship);
        Assert.Equal((aboard - 4, 1), (hold.Crew, hold.Landers));
    }

    [ContentFact]
    public void ASaveDuringTheOpeningKeepsALanderThatIsOutAsUndoWould()
    {
        // The guest starts the story and leaves; the host answers, and the talks give its ship a lander and 4 crew
        // (as the commander's NewLander would); the host has only those 4 aboard, and sends the lander out with them.
        var world = WithTalks(guest: true);
        var guest = world.Find("guest")!;
        world.PutInOrbit("guest", Sol, Earth, Luna);
        guest.Ship.Ip!.ReturnFromOrbit();
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(guest);
        var visit = world.Visit!;
        Run(world, StarbaseVisit.TimePassingFrames);
        world.Leave("guest");
        var hold = world.Host.Ship.Hold;
        hold.SetLanders(0);
        hold.SetCrew(0);
        var ship = visit.Talk!.Ship;
        ship.Landers++;
        ship.Crew += 4;
        hold.LanderLeaves();
        Assert.Equal((0, 1), (hold.Crew, hold.Landers));
        // Saved without the talks: the lander that is out stays (as Undo leaves it, till it's back), and its crew
        // with it (Undo takes the talks' 4 from none aboard: none; the lander brings its 4 back).
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes).Host.Ship.Hold;
        Assert.Equal((4, 1), (saved.Crew, saved.Landers));
        // Back aboard, the talks' lander and crew are taken off.
        hold.LanderReturns(4, new int[ShipHold.Categories], 0);
        saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes).Host.Ship.Hold;
        Assert.Equal((0, 0), (saved.Crew, saved.Landers));
    }

    [ContentFact]
    public void TheHostsPauseHoldsAStoryTalkADisconnectStartsInIt()
    {
        // g1 alone fights the Ilwrath, whose crew has just run out; the host pauses; g1 disconnects: the fight
        // ends (a retreat at once) and the alliance talk starts, the host to answer, inside the host's pause.
        var world = Reported(2);
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        wb.Battle.DoDamage(wb.Enemy.Ship!, (short)wb.Enemy.Ship!.CrewLevel);
        Assert.True(world.SetHostPause(true));
        world.Leave("g1");
        Assert.NotNull(wb.Outcome);   // nobody left in it, but the Ilwrath dead: the alliance follows
        Assert.Equal((VisitStep.Alliance, world.Host), (visit.Step, visit.Replier));
        Assert.True(world.StoryPaused && world.HostPaused);
        // Shown meanwhile, its replies waiting for the pause to lift.
        var view = TalkView.Of(visit)!;
        Assert.Equal(("comandr", "host"), (view.Script, view.Replier));
        Assert.NotEmpty(view.Replies);
        // A reply chosen meanwhile (the key, or one sent as the host paused) is kept, and chosen as the pause lifts:
        // the replier's client counts it said.
        int round = visit.Round;
        int first = Scripts["comandr"].PhraseNumber("cook_their_butts");
        // Only one that fits now is kept: not one for another set, nor past the replies, nor from a watcher.
        Assert.False(world.ChooseReply("host", 0, round - 1));
        Assert.False(world.ChooseReply("host", visit.Talk!.Replies.Count, round));
        Assert.False(world.ChooseReply("g1", 0, round));
        // Two for the set: the last is the one kept (name_2, below, follows only cook_their_butts).
        var phrases = visit.Talk!.Replies.Select(r => r.Phrase).ToList();
        Assert.True(world.ChooseReply("host", phrases.FindIndex(p => p != first), round));
        Assert.True(world.ChooseReply("host", phrases.IndexOf(first), round));
        Run(world, 24);
        Assert.Equal((VisitStep.Alliance, round), (visit.Step, visit.Round));
        // Lifted: the reply is said, and the story pause goes on, the host answering.
        Assert.True(world.SetHostPause(false));
        Assert.True(world.StoryPaused);
        Assert.True(visit.Round > round);
        Assert.Equal(phrases.IndexOf(first), visit.Talk!.Events.OfType<ReplyChosen>().Last().Index);   // the last kept
        Say(world, "comandr", "name_2");
    }

    [ContentFact]
    public void NothingDockedChangesWhileTheHostHasPaused()
    {
        // Docked at the starbase's menu (the alliance made, nothing to tell), minerals aboard.
        var world = WithTalks();
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.CommanderMet = true;
        world.VisitStarbase(world.Host);
        var docked = world.Host.Ship.Visit!;
        Assert.Equal(VisitStep.Menu, docked.Step);
        world.Host.Ship.Hold.ResourceUnits = 1000;
        Assert.True(world.SetHostPause(true));
        int state = docked.Menu!.State;
        Assert.Equal(Starbase.OutfitOutcome.None, world.StarbaseKey("host", MenuKey.Down, out _));
        Assert.Equal(state, docked.Menu.State);
        Assert.False(world.Outfit("host", new Starbase.HireCrew()));
        Assert.False(world.Depart("host"));
        Assert.False(world.Rename("host", "Paused", null));
        Assert.Same(docked, world.Host.Ship.Visit);
        Assert.Equal(1000u, world.Host.Ship.Hold.ResourceUnits);
        // Lifted: the same keys act.
        Assert.True(world.SetHostPause(false));
        world.StarbaseKey("host", MenuKey.Down, out _);
        Assert.NotEqual(state, docked.Menu.State);
        Assert.True(world.Depart("host"));
    }

    [ContentFact]
    public void TheGamesEndLiftsTheHostsPause()
    {
        // The host's flagship dies in the fight with g1 still in it; the host pauses; g1 disconnects: the battle
        // ends with the flagship lost, the game over, and the pause gone with it.
        var world = Reported(2);
        var wb = ToTheFight(world, "host");
        FlyIn(world, wb, "g1");
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("host")!.Starship);
        Run(world, 1);
        Assert.True(world.SetHostPause(true));
        world.Leave("g1");
        Assert.True(world.GameOver);
        Assert.False(world.HostPaused);
        Assert.False(world.Snapshot().HostPaused);
        Assert.False(world.SetHostPause(true));
    }

    [ContentFact]
    public void TheAnswerersMineralSaleIsItsOwn()
    {
        var world = WithTalks(guest: true);
        var minerals = new int[ShipHold.Categories];
        minerals[0] = 10;
        world.Host.Ship.Hold.MoveCargo(minerals, 0, +1);
        var story = world.Story!;
        story.Set("STARBASE_AVAILABLE", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        world.VisitStarbase(world.Host);
        Run(world, StarbaseVisit.TimePassingFrames);
        Say(world, "starbas", "have_minerals");
        Say(world, "starbas", "goodbye_commander");
        uint worth = (uint)(10 * story.ElementWorth[0]);
        Assert.True(worth > 0);
        Assert.Equal((2500u + worth, 0u), (world.Host.Ship.Hold.ResourceUnits, world.Find("guest")!.Ship.Hold.ResourceUnits));
    }

    [ContentFact]
    public void AWreckedStartersGiftGoesToItsAnswerer()
    {
        // Three players: the starter g1 wrecked in the fight, g2 wins it.
        var world = Reported(3);
        var wb = ToTheFight(world, "g1");
        FlyIn(world, wb, "g2");
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("g1")!.Starship);
        Run(world, 1);
        // A gift to it mid-fight: refused as its battle's (a destroyed ship is in its battle till the battle ends),
        // not as the story's pause.
        var gift = new Gift("host", "g1", 1, new int[ShipHold.Categories], 0);
        Disarmed(world, wb, 200);
        Assert.Null(wb.Outcome);
        Assert.Equal(TradeRefusal.InBattle, world.Give(gift));
        uint[] before = world.Players.Select(p => p.Ship.Hold.ResourceUnits).ToArray();
        KillTheIlwrath(world, wb);
        ToTheStarbaseReady(world);
        Assert.True(world.Find("g1")!.Ship.Wreck);
        // The host answers the talks after the fight (the starter wrecked): the gift is the host's.
        Assert.Equal(new uint[] { 2500, 0, 0 },
            world.Players.Select((p, i) => p.Ship.Hold.ResourceUnits - before[i]).ToArray());
    }

    [ContentFact]
    public void AStarterBackFromTheFightKeepsWhatItDidWhenTheVisitIsTakenBack()
    {
        var world = Reported(3);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        FlyIn(world, wb, "g2");
        world.Host.Ship.Hold.ResourceUnits = 100;
        var gift = new Gift("host", "g1", 10, new int[8], 0);
        Assert.Equal(TradeRefusal.InBattle, world.Give(gift));   // in the fight (and its hold may be taken back)
        world.Leave("g1");
        Assert.Equal(JoinResult.Rejoined, world.Join("g1", "Guest 1"));
        Assert.Equal(700u, g1.Ship.Flight.Fuel);
        Assert.Equal(TradeRefusal.None, world.Give(gift));   // settled: its own again
        Assert.Equal(visit.HoldBefore.ResourceUnits + 10, g1.Ship.Hold.ResourceUnits);
        // Back in the game, it flies and takes on resource units: kept in a save meanwhile ...
        g1.Ship.Flight.Fuel = 100;
        g1.Ship.Hold.ResourceUnits += 40;
        var held = g1.Ship.Hold.Save();
        var saved = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes).Find("g1")!.Ship;
        Assert.Equal(100u, saved.Flight.Fuel);
        Assert.Equivalent(held, saved.Hold.Save(), strict: true);
        // ... and when the visit is taken back (g2 destroyed, the Ilwrath alive), its escape counter running on.
        g1.Ship.Ip!.EscapeCounter = 255;
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("g2")!.Starship);
        for (int i = 0; i < 300 && wb.Outcome is null; ++i)
            Run(world, 1);
        Assert.InRange((int)g1.Ship.Ip!.EscapeCounter, 1, 254);
        Assert.Equal(BattleOutcome.Lost, wb.Outcome);
        Assert.True(visit.Undone);
        Assert.Null(world.Visit);
        Assert.Equal(100u, g1.Ship.Flight.Fuel);
        Assert.Equivalent(held, g1.Ship.Hold.Save(), strict: true);
        Assert.True(world.Find("g2")!.Ship.Wreck);
    }

    [ContentFact]
    public void OnlyTheStartersDisconnectSettlesItsPartOfTheVisit()
    {
        var world = Reported(3);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        world.Host.Ship.Hold.ResourceUnits = 100;
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        FlyIn(world, wb, "g2");
        world.Leave("g2");
        Assert.Equal(BattleExit.Disconnected, wb.FighterOf("g2")!.Exit);
        Assert.False(visit.StarterSettled);
        Assert.Equal(1200u, g1.Ship.Flight.Fuel);
        Assert.True(wb.Battle.Fighting(wb.FighterOf("g1")!.Starship));
        Assert.Equal(TradeRefusal.InBattle, world.Give(new Gift("host", "g1", 10, new int[8], 0)));
    }

    [ContentFact]
    public void TheStarterWreckedWithOthersInTheFightPassesTheRepliesToTheHost()
    {
        // Three players, the starter g1 and g2 fighting, the host never in it: g1 wrecked, g2 wins.
        var world = Reported(3);
        var wb = ToTheFight(world, "g1");
        FlyIn(world, wb, "g2");
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("g1")!.Starship);
        Run(world, 1);
        KillTheIlwrath(world, wb);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Assert.Equal(BattleExit.Fought, wb.FighterOf("g2")!.Exit);
        var visit = world.Visit!;
        Assert.Equal((VisitStep.Alliance, world.Host), (visit.Step, visit.Replier));
        Assert.False(world.ChooseReply("g2", 0));
        ToTheStarbaseReady(world);
        Assert.True(visit.Done);
        Assert.All(world.Players, p => Assert.Null(p.Ship.Visit));
        Assert.Equal(Activity.InnerSystem, world.Find("g2")!.Ship.Activity);
    }

    [ContentFact]
    public void LosingTheFlagshipInTheFightEndsTheGameAndNothingActsOnIt()
    {
        var world = Reported(2);
        var story = world.Story!;
        var wb = ToTheFight(world, "host");
        var visit = world.Visit!;
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("host")!.Starship);
        Run(world, 1);
        Assert.True(world.FlagshipLost);
        Assert.Throws<InvalidOperationException>(() => HostSave.ToJson(world));   // the save from before the visit is kept
        for (int i = 0; i < 300 && !world.GameOver; ++i)
            Run(world, 1);
        Assert.True(world.GameOver);
        Assert.Equal(BattleOutcome.Lost, wb.Outcome);
        Assert.Same(wb, Assert.Single(world.TakeEndedBattles()));
        // The visit isn't taken back, nor goes on: the game is over.
        Assert.Same(visit, world.Visit);
        Assert.Equal((VisitStep.IlwrathFight, false), (visit.Step, visit.Undone));
        Assert.Equal(1, story.Get("PROBE_ILWRATH_ENCOUNTER"));
        Assert.False(world.StoryPaused);
    }

    [ContentFact]
    public void TheFlagshipLostWithAnotherStillFightingEndsTheGameUnfinished()
    {
        var world = Reported(2);
        var wb = ToTheFight(world, "g1");
        FlyIn(world, wb, "host");
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("host")!.Starship);
        for (int i = 0; i < 300 && !world.GameOver; ++i)
            Disarmed(world, wb, 1);
        Assert.True(world.GameOver);
        Assert.Null(wb.Outcome);
        Assert.True(wb.Battle.Fighting(wb.FighterOf("g1")!.Starship));
        Assert.Equal(VisitStep.IlwrathFight, world.Visit!.Step);
        Assert.False(world.Visit.Undone);
    }

    [ContentFact]
    public void EveryPlayerOutOfTheFightTakesTheVisitBackAWreckStayingAWreck()
    {
        var world = Reported(2);
        var story = world.Story!;
        var g1 = world.Find("g1")!;
        var wb = ToTheFight(world, "g1");
        var visit = world.Visit!;
        var before = visit.HoldBefore;
        WorldBattleTests.Kill(wb.Battle, wb.FighterOf("g1")!.Starship);
        g1.Ship.Flight.Fuel += 250;   // whatever the visit changed is put back
        for (int i = 0; i < 300 && wb.Outcome is null; ++i)
            Run(world, 1);
        Assert.Equal(BattleOutcome.Lost, wb.Outcome);
        Assert.Equal(7, (int)wb.Enemy.CrewLevel);   // the Ilwrath alive
        // Taken back: what its talks wrote, the commander's meeting as it was; the starter a wreck, its hold from before.
        Assert.Null(world.Visit);
        Assert.True(visit.Undone);
        Assert.False(world.StoryPaused);
        Assert.Equal((0, 1, 1), (story.Get("PROBE_ILWRATH_ENCOUNTER"), story.Get("MOONBASE_ON_SHIP"), story.Get("RADIOACTIVES_PROVIDED")));
        Assert.Equal(0, story.Get("STARBASE_AVAILABLE"));
        Assert.True(world.CommanderMet);
        Assert.True(g1.Ship.Wreck);
        Assert.Equivalent(before with { Crew = 0 }, g1.Ship.Hold.Save(), strict: true);
        Assert.Equal(visit.FuelBefore, g1.Ship.Flight.Fuel);
        Assert.Null(world.VisitOf("g1"));
        Assert.Null(world.VisitOf("host"));
        Assert.Null(world.TalkFor("host"));
        // It saves and loads a wreck.
        Assert.True(HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes).Find("g1")!.Ship.Wreck);

        // The Ilwrath comes again, whole, on the next report to the commander.
        var again = ToTheFight(world, "host");
        Assert.NotSame(wb, again);
        Assert.Equal(7, again.Enemy.RaceDesc!.CrewLevel);
    }

    [ContentFact]
    public void TheStartersDisconnectAloneTakesTheVisitBackAndPaysItsFuelAfter()
    {
        var world = Reported(2);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        var wb = ToTheFight(world, "g1");
        var starship = wb.FighterOf("g1")!.Starship;
        wb.Battle.DoDamage(starship.Ship!, 4);
        int crew = starship.RaceDesc!.CrewLevel - 1;   // without the captain
        var before = world.Visit!.HoldBefore;
        world.Leave("g1");
        Assert.Equal((BattleOutcome.Lost, BattleExit.Disconnected), (wb.Outcome, wb.FighterOf("g1")!.Exit));
        Assert.Null(world.Visit);
        Assert.Equal(0, world.Story!.Get("PROBE_ILWRATH_ENCOUNTER"));
        // As before the visit, but with the crew it left with (a disconnect keeps its crew, the fight's losses
        // not refunded), then the retreat's 5 units: not given back by taking the visit back.
        Assert.Equal(crew, wb.FighterOf("g1")!.CrewLeft);
        Assert.Equal(before.Crew - 4, crew);
        Assert.Equal((700u, crew, false), (g1.Ship.Flight.Fuel, g1.Ship.Hold.Crew, g1.Ship.Destroyed));
        // The escape counter it left the fight with is its own: not cleared as the visit is taken back.
        Assert.Equal(IpFlight.EscapeFrames, (int)g1.Ship.Ip!.EscapeCounter);
        // With less than 5 units, down to none.
        var other = Reported(2);
        other.Find("g1")!.Ship.Flight.Fuel = 300;
        ToTheFight(other, "g1");
        other.Leave("g1");
        Assert.Null(other.Visit);
        Assert.Equal(0u, other.Find("g1")!.Ship.Flight.Fuel);
    }

    [ContentFact]
    public void TheLastPlayerLeavingAsTheIlwrathExplodesGoesOnToTheAlliance()
    {
        var world = Reported(2);
        var g1 = world.Find("g1")!;
        g1.Ship.Flight.Fuel = 1200;
        var wb = ToTheFight(world, "g1");
        WorldBattleTests.Kill(wb.Battle, wb.Enemy);
        Run(world, 1);
        Assert.Null(wb.Outcome);   // exploding
        world.Leave("g1");
        // The battle ends at once, lost (no ship of the players' left in it), but the Ilwrath is dead.
        Assert.Equal((BattleOutcome.Lost, 0), (wb.Outcome, (int)wb.Enemy.CrewLevel));
        var visit = world.Visit!;
        Assert.Equal((VisitStep.Alliance, world.Host), (visit.Step, visit.Replier));
        Assert.Equal(700u, g1.Ship.Flight.Fuel);
        ToTheStarbaseReady(world);
        Assert.Equal(Activity.InnerSystem, world.Host.Ship.Activity);
        Assert.Null(g1.Ship.Visit);
    }

    [ContentFact]
    public void AStarterGoneBeforeTheFightCantFightItAndTheVisitIsTakenBack()
    {
        var world = Reported(2);
        world.VisitStarbase(world.Find("g1")!);
        Say(world, "comandr", "base_was_abandoned");
        world.Leave("g1");
        Assert.Equal(world.Host, world.Visit!.Replier);
        Say(world, "ilwrath", "surrender");
        Assert.Null(world.Visit);
        Assert.Empty(world.Battles);
        Assert.Equal(0, world.Story!.Get("PROBE_ILWRATH_ENCOUNTER"));
        Assert.Null(world.TalkFor("host"));
    }

    [ContentFact]
    public void StartVisitBaseReportStartsAtTheCommandersTalkBeforeTheIlwrath()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Zelnick",
            Systems, TestContent.Shapes);
        host.World.TalkLibrary = Library.Value;
        host.World.BattleKit = WorldBattleTests.Kit();
        Assert.Throws<ArgumentException>(() => host.StartVisit("ilwrath"));
        Assert.Null(host.World.Visit);
        Assert.Equal("Starting in the Commander talk at Earth's starbase", host.StartVisit("base-report"));
        var world = host.World;
        Assert.Equal(VisitStep.Commander, world.Visit!.Step);
        Assert.True(world.CommanderMet);
        Assert.Equal((1, 1, 1), (world.Story!.Get("RADIOACTIVES_PROVIDED"), world.Story.Get("MOONBASE_DESTROYED"), world.Story.Get("MOONBASE_ON_SHIP")));
        Say(world, "comandr", "base_was_abandoned");
        Assert.Equal(VisitStep.Ilwrath, world.Visit!.Step);
        Say(world, "ilwrath", "surrender");
        Assert.Equal(VisitStep.IlwrathFight, world.Visit!.Step);
        Assert.Equal(Activity.Battle, world.Host.Ship.Activity);
        Assert.Equal(new[] { "base-report" }, HostSession.VisitSteps);
    }
}
