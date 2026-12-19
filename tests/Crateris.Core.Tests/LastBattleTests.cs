// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json.Nodes;
using Crateris.Core.Combat;
using Crateris.Core.Comm;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The last battle in the world (docs/plans/endgame.md, item 5): after the
/// Sa-Matra's six remnants die, the Yehat rebels' cavalry (a story pause
/// taking no lock, their ships given as it begins), the host's encounter
/// screen with the Sa-Matra (outside the pauses, the world running, either
/// choice hailing), the Talking Pet's pep talk (a story pause too), then
/// the battle at the Sa-Matra's place, joined by its marker, paying
/// nothing; the gate reached is the victory (item 6: VictoryTests); and
/// a save made in the finale loads into its step (question 7).
/// </summary>
[Trait("Topic", "world")]
public class LastBattleTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);

    // ---- the finale's helpers (KohrAhTests' genocide steps in the finale use them too)

    /// <summary>A game with the content's talks, locks and battles, a guest or more joined, no day nor roll.</summary>
    internal static GameWorld NewGame(params string[] guests)
    {
        var world = SystemGroupTests.NewWorld();
        foreach (var g in guests)
        {
            Assert.Equal(JoinResult.Joined, world.Join(g, g));
            world.UndockShown(g);
        }
        WithContent(world);
        world.Story!.Set("STARBASE_AVAILABLE", 1);   // a retreat allowed
        world.Story.Set("SLYLANDRO_MULTIPLIER", 0);
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
        return world;
    }

    private static void WithContent(GameWorld world)
    {
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        world.BattleKit = WorldBattleTests.Kit();
        world.MeetingTalks = MeetingTests.SilentTalks(world);
    }

    internal static int SaMatra(GameWorld world) =>
        world.Systems!.Map.Stars.Single(s => s.Special == SystemGroups.SaMatra).Number;

    internal static void Frames(GameWorld world, int frames, Func<string, ShipInput>? keys = null)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, keys?.Invoke(p.Id) ?? ShipInput.None);
            world.Step();
        }
    }

    /// <summary>The host's bomb ship (and the guests) in the Sa-Matra's system, the Ur-Quan compelled; the cavalry due at the six's destruction if the civil war is on.</summary>
    internal static GameWorld AtTheSaMatra(bool civilWar, params string[] guests)
    {
        var world = NewGame(guests);
        var story = world.Story!;
        world.MakeBombShip();
        story.Set("URQUAN_MESSED_UP", 1);
        story.Set("YEHAT_CIVIL_WAR", civilWar ? 1 : 0);
        foreach (var p in world.Players)
            world.PutInSystem(p.Id, SaMatra(world));
        Frames(world, 1);
        return world;
    }

    /// <summary>The bomb ship touches the Sa-Matra, attacks the six remnants and destroys them: the finale begins.</summary>
    internal static Meeting DestroyTheSix(GameWorld world)
    {
        if (world.Host.Ship.Ip is { } ip)
            ip.EscapeCounter = 0;
        world.PutInOrbit("h", SaMatra(world), 4, 0);
        var m = world.MeetingOf("h")!;
        Assert.Equal("urquan,blackurq,urquan,blackurq,urquan,blackurq", string.Join(",", m.Ships.Select(s => s.Ship)));
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        if (m.Battle!.FighterOf("h")?.Pick is { } menu)
        {
            while (menu.Column != PickShipMenu.FlagshipColumn)
                world.PickShipKey("h", menu.Column < PickShipMenu.FlagshipColumn ? MenuKey.Right : MenuKey.Left);
            world.PickShipKey("h", MenuKey.Select);
        }
        WorldTalkTests.WinTheBattle(world, m);
        Assert.Empty(m.Left!);
        Assert.NotNull(world.LastBattle);
        return m;
    }

    /// <summary>The story pause shown, its closing line held for the host: heard, and it ends at the next frame.</summary>
    internal static StoryPause HearThePause(GameWorld world, string what)
    {
        var pause = Assert.IsType<StoryPause>(world.StoryShown);
        Assert.Equal((what, VisitStep.StoryClosing, "h"), (pause.What, pause.Step, pause.Replier.Id));
        Assert.True(world.StoryClosingDone("h", pause.Round));
        Frames(world, 1);
        Assert.True(pause.Done);
        return pause;
    }

    internal const string Cavalry = "the Yehat rebels' cavalry", PepTalk = "the Talking Pet's pep talk";

    /// <summary>The host's last battle's encounter screen, up.</summary>
    internal static Meeting TheScreen(GameWorld world)
    {
        var m = world.MeetingOf("h");
        Assert.True(m is { LastBattle: true, Step: MeetingStep.Encounter }, $"{m?.RaceId} {m?.Step}");
        Assert.Same(m, world.LastBattle!.Screen);
        Assert.Equal(LastBattleStep.Screen, world.LastBattle.Step);
        return m!;
    }

    /// <summary>From the screen: a choice, the pep talk heard, the last battle begun.</summary>
    internal static WorldBattle ToTheBattle(GameWorld world, EncounterAction action = EncounterAction.Attack)
    {
        TheScreen(world);
        Assert.True(world.EncounterChoice("h", action));
        HearThePause(world, PepTalk);
        var wb = world.LastBattle!.Battle!;
        Assert.Equal(LastBattleStep.Battle, world.LastBattle.Step);
        return wb;
    }

    // The host's pick screen, if the fleet has ships: the cursor taken to the column given (the flagship's by default), picked.
    private static void Pick(GameWorld world, WorldBattle wb, int column = PickShipMenu.FlagshipColumn)
    {
        if (wb.FighterOf("h")?.Pick is not { } menu)
            return;
        while (menu.Column != column)
            world.PickShipKey("h", menu.Column < column ? MenuKey.Right : MenuKey.Left);
        Assert.Equal(PickOutcome.Chosen, world.PickShipKey("h", MenuKey.Select));
    }

    // The host's flagship flown in the last battle, its element in: it reaches the black gate.
    private static void ThroughTheGate(GameWorld world, WorldBattle wb)
    {
        Pick(world, wb);
        var flagship = wb.FighterOf("h")!.Starship;
        for (int i = 0; i < 200 && flagship.Ship is null; ++i)
            Frames(world, 1);
        Assert.NotNull(flagship.Ship);
        Assert.True(Assert.IsType<SisShip>(flagship.Code).BombCarrier);
        wb.Battle.ReachGate(flagship);
        Frames(world, 1);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
    }

    private static string[] Lines(Talk talk)
    {
        var names = Scripts[talk.Script.Phrases.Name];
        return talk.Events.OfType<LineQueued>().Select(l => names.Phrases[l.Phrase - 1]).ToArray();
    }

    private static List<(string, string)> Told(GameWorld world) => world.TakeNotices().Select(n => (n.PlayerId, n.Text)).ToList();

    private static string Fleet(GameWorld world) => string.Join(",", world.Fleet.Ships.Select(s => s.Race));

    private const string TheCavalrysEight =
        "YEHAT_REBEL_SHIP,YEHAT_REBEL_SHIP,YEHAT_REBEL_SHIP,YEHAT_REBEL_SHIP,PKUNK_SHIP,PKUNK_SHIP,PKUNK_SHIP,PKUNK_SHIP";

    /// <summary>The game saved and loaded, its content set again, the players given back (the host first).</summary>
    internal static GameWorld SavedAndLoaded(GameWorld world, out JsonNode save)
    {
        string json = HostSave.ToJson(world);
        save = JsonNode.Parse(json)!;
        var loaded = HostSave.FromJson(json, SystemGroupTests.Systems.Value, TestContent.Shapes);
        WithContent(loaded);
        loaded.Clock.FramesIntoDay = -100000;
        loaded.Clock.FramesIntoRoll = -100000;
        return loaded;
    }

    internal static void Rejoin(GameWorld world, params string[] ids)
    {
        foreach (var id in ids)
            Assert.Equal(JoinResult.Rejoined, world.Join(id, id == "h" ? "Host" : id));
    }

    // ---- the finale

    [ContentFact]
    public void TheFinaleIsTheCavalryTheScreenThePepTalkAndTheBattleJoinedByItsMarker()
    {
        var world = AtTheSaMatra(civilWar: true, "g");
        var story = world.Story!;
        Told(world);
        DestroyTheSix(world);
        // The cavalry's talk (rebel.c in IN_LAST_BATTLE): a story pause shown to everyone, the host replying, no lock
        // taken; its line said and its ships in the host's fleet as it begins, by its room (8 at most: half rebels).
        Assert.Equal(("h", true, LastBattleStep.Cavalry), (world.LastBattle!.PlayerId, world.LastBattle.Cavalry, world.LastBattle.Step));
        var cavalry = Assert.IsType<StoryPause>(world.StoryShown);
        Assert.True(world.StoryPaused);
        var talk = Assert.Single(cavalry.Talks);
        Assert.Equal(TalkActivity.InLastBattle, talk.Activity);
        Assert.Equal(new[] { "YEHAT_CAVALRY" }, Lines(talk));
        Assert.True(cavalry.IsStoryTalk(talk));
        Assert.Null(world.DialogueLocks!.Holder("YEHAT_CONVERSATION"));
        Assert.Equal(TheCavalrysEight, Fleet(world));
        Assert.Null(world.MeetingOf("h"));
        // Its closing line held for everyone until the host has heard it; then the host's encounter screen.
        Frames(world, 30);
        Assert.Same(cavalry, world.StoryShown);
        HearThePause(world, Cavalry);
        var screen = TheScreen(world);
        Assert.False(world.StoryPaused);
        Assert.Equal(Activity.Talk, world.Host.Ship.Activity);
        // As its player is shown it: the Sa-Matra alone, its picture the well, at the Sa-Matra's world; no lock.
        var view = MeetingView.Of(screen)!;
        Assert.True(view.LastBattle && view.OffersChoice);
        Assert.Equal(("SAMATRA_SHIP", "lastbat", WorldTypes.NumberOfPlanetTypes, SaMatra(world), 4, (int?)null),
            (view.Race, Assert.Single(view.Ships).Ship, (int)view.Well, view.Star!.Value, view.Planet!.Value, view.Moon));
        Assert.Null(world.DialogueLocks.Holder("URQUAN_CONVERSATION"));
        Assert.Null(world.DialogueLocks.Holder("TALKING_PET_CONVERSATION"));
        // Attack hails (DoSelectAction in IN_LAST_BATTLE): the screen goes, the pep talk begins, a story pause.
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        Assert.Equal(MeetingStep.Done, screen.Step);
        Assert.Null(world.MeetingOf("h"));
        var pep = Assert.IsType<StoryPause>(world.StoryShown);
        var petTalk = Assert.Single(pep.Talks);
        Assert.Equal((TalkActivity.InLastBattle, Segue.Hostile), (petTalk.Activity, petTalk.Segue));
        Assert.Equal(new[] { "HUMAN_PEP_TALK" }, Lines(petTalk));
        Assert.Null(world.DialogueLocks.Holder("UMGAH_CONVERSATION"));
        Assert.Equal(0, story.Get("SHIP_TO_COMPEL"));
        // Neither offers replies, yet each holds its closing line under a round of its own: the cavalry's heard
        // (a late repeat of it, say) doesn't end the pep talk's.
        Assert.NotEqual(cavalry.Round, pep.Round);
        Assert.False(world.StoryClosingDone("h", cavalry.Round));
        Frames(world, 2);
        Assert.Same(pep, world.StoryShown);
        HearThePause(world, PepTalk);
        // The battle at the Sa-Matra's place, paying nothing, the host's fleet with it, the flagship last.
        var wb = world.LastBattle!.Battle!;
        Assert.Same(wb, world.Host.Ship.Battle);
        Assert.Equal((true, false, 4), (wb.Battle.LastBattle, wb.Start.PaysSalvage, wb.Place.InnerPlanet!.Value));
        var armada = wb.FighterOf("h")!.Armada!;
        Assert.Equal(9, armada.Ships.Count);
        Assert.IsType<SisShip>(armada.Ships[^1].Code);
        Assert.Contains(("g", "Host is fighting the Sa-Matra."), Told(world));
        // A guest joins by its marker, flying in from out of its reach, once the host has picked (the flagship).
        Pick(world, wb);
        var at = IpGeometry.LocationToDisplay(new IpPoint((short)wb.Place.X, (short)wb.Place.Y), IpGeometry.MaxZoomRadius);
        var near = IpGeometry.DisplayToLocation(new IpPoint((short)(at.X + 7), at.Y), IpGeometry.MaxZoomRadius);
        world.Find("g")!.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[SaMatra(world)], near.X, near.Y, inner: 4);
        Assert.True(world.LetIntoBattle("g"));
        for (int i = 0; i < 60 && world.Find("g")!.Ship.Battle is null; ++i)
            Frames(world, 1);
        Assert.Same(wb, world.Find("g")!.Ship.Battle);
        // The bomb's carrier through the gate: won, nothing paid, the finale over; the victory (item 6: VictoryTests).
        uint units = world.Host.Ship.Hold.ResourceUnits;
        Told(world);
        ThroughTheGate(world, wb);
        Assert.Equal((0u, 0, units), (wb.SalvagePaid, wb.EnemiesDestroyed, world.Host.Ship.Hold.ResourceUnits));
        Assert.Null(world.LastBattle);
        Assert.True(world.Won && world.GameOver);
        Assert.Equal(GameLoss.None, world.Loss);
        Assert.DoesNotContain(Told(world), t => t.Item2.Contains("gate", StringComparison.Ordinal));   // the victory's own notice, not item 5's
        Assert.Equal("The bomb ship is through the Sa-Matra's gate.",
            new BattleNotice(BattleNoticeKind.Ended, wb.Id, ShipDescriptions.Named(wb.EnemyShip.Id), BattleOutcome.Won, BattleExit.Fought).Describe());
    }

    [ContentFact]
    public void WithoutTheCavalryTheScreenComesAtOnceAndHailWorksAsAttack()
    {
        var world = AtTheSaMatra(civilWar: false);
        DestroyTheSix(world);
        Assert.Equal((false, LastBattleStep.Screen), (world.LastBattle!.Cavalry, world.LastBattle.Step));
        Assert.Equal("", Fleet(world));
        var wb = ToTheBattle(world, EncounterAction.Hail);
        Assert.Null(wb.FighterOf("h")!.Armada);   // no fleet: the flagship alone
        ThroughTheGate(world, wb);
    }

    [ContentFact]
    public void AGuestHoldingTheYehatsLockAsTheSixDieWaitsUnderTheCavalrysPauseAndGoesOn()
    {
        // The finale's talks take no lock (question 3): a guest talking with the Yehat as the six die keeps their
        // lock, their talk held under the cavalry's pause and going on after it.
        var world = AtTheSaMatra(civilWar: true, "g");
        world.PutInHyperspace("g");
        Frames(world, 1);
        MeetingTests.GroupBy(world, "g", "YEHAT_SHIP");
        var guest = MeetingTests.Meet(world, "g");
        Assert.Equal("g", world.DialogueLocks!.Holder("YEHAT_CONVERSATION"));
        var step = guest.Step;
        Assert.True(step is MeetingStep.Encounter or MeetingStep.Talk, $"{step}");
        DestroyTheSix(world);
        Assert.Same(guest, world.MeetingOf("g"));
        Assert.Equal(step, guest.Step);
        Assert.Equal("g", world.DialogueLocks.Holder("YEHAT_CONVERSATION"));
        var cavalry = Assert.IsType<StoryPause>(world.StoryShown);
        Assert.Equal(new[] { "YEHAT_CAVALRY" }, Lines(Assert.Single(cavalry.Talks)));
        Assert.Equal(TheCavalrysEight, Fleet(world));
        // The guest's choice meanwhile is held for the pause's end.
        if (step == MeetingStep.Encounter)
            Assert.True(world.EncounterChoice("g", EncounterAction.Hail));
        Frames(world, 5);
        Assert.Equal(step, guest.Step);
        HearThePause(world, Cavalry);
        TheScreen(world);
        // Out of the pause the guest's meeting goes on (the held hail made), the Yehat's lock still theirs.
        Frames(world, 1);
        Assert.Equal(MeetingStep.Talk, guest.Step);
        Assert.Equal("g", world.DialogueLocks.Holder("YEHAT_CONVERSATION"));
    }

    [ContentFact]
    public void TheWorldRunsWhileTheHostsScreenIsUp()
    {
        // The screen is outside the story pauses (question 3): a guest flies, the clock runs, the host stays at it.
        var world = AtTheSaMatra(civilWar: false, "g");
        DestroyTheSix(world);
        var screen = TheScreen(world);
        var g = world.Find("g")!.Ship;
        var from = g.Ip!.Location;
        int into = world.Clock.FramesIntoDay;
        long frame = world.Frame;
        Frames(world, 60, id => id == "g" ? ShipInput.Thrust : ShipInput.None);
        Assert.False(world.StoryPaused);
        Assert.Equal(frame + 60, world.Frame);
        Assert.Equal(into + 60, world.Clock.FramesIntoDay);
        Assert.NotEqual(from, g.Ip!.Location);
        Assert.Same(screen, TheScreen(world));
        // A host who leaves it has it again once back (as UQM's load shows it again).
        world.Leave("h");
        Frames(world, 1);
        Assert.Equal(LastBattleStep.ScreenDue, world.LastBattle!.Step);
        Assert.Null(world.MeetingOf("h"));
        Rejoin(world, "h");
        Frames(world, 1);
        Assert.NotSame(screen, TheScreen(world));
    }

    [ContentFact]
    public void ACavalryWithRoomForOneGivesOneTerminatorAndNoFury()
    {
        // rebel.c's Intro: half the room (rounded up) rebels, the rest Pkunk; with room for one, one rebel and
        // AddEscortShips (PKUNK_SHIP, 0), which adds none (UQM's assert is off in its release build).
        var world = AtTheSaMatra(civilWar: true);
        uint n = 0;
        world.Fleet.Add(world.Story!.Rules, "ARILOU_SHIP", HostFleet.MaxShips - 1, () => n++);
        Assert.Equal(1, world.Fleet.Room);
        DestroyTheSix(world);
        Assert.True(world.LastBattle!.Cavalry);
        var cavalry = Assert.IsType<StoryPause>(world.StoryShown);
        Assert.Equal(new[] { "YEHAT_CAVALRY" }, Lines(Assert.Single(cavalry.Talks)));
        Assert.Equal(string.Join(",", Enumerable.Repeat("ARILOU_SHIP", HostFleet.MaxShips - 1).Append("YEHAT_REBEL_SHIP")), Fleet(world));
        HearThePause(world, Cavalry);
        TheScreen(world);
    }

    [ContentFact]
    public void TheBattleWaitsForTheHostsShipFreeInFlightInTheSaMatrasSystem()
    {
        // As the screen does: a host whose ship is elsewhere as the pep talk ends (another system, then in orbit
        // there) has the battle once back in flight in the Sa-Matra's system.
        var world = AtTheSaMatra(civilWar: false);
        DestroyTheSix(world);
        TheScreen(world);
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        var pep = Assert.IsType<StoryPause>(world.StoryShown);
        int elsewhere = world.Systems!.Map.Stars.First(s => s.Number != SaMatra(world)).Number;
        world.PutInSystem("h", elsewhere);
        HearThePause(world, PepTalk);
        Assert.True(pep.Done);
        Frames(world, 3);
        Assert.Equal(LastBattleStep.BattleDue, world.LastBattle!.Step);
        Assert.Null(world.Host.Ship.Battle);
        world.PutInSystem("h", SaMatra(world));
        world.PutInOrbit("h", SaMatra(world), 0);
        Frames(world, 3);
        Assert.Equal(LastBattleStep.BattleDue, world.LastBattle.Step);
        Assert.Null(world.Host.Ship.Battle);
        world.PutInSystem("h", SaMatra(world));
        Frames(world, 1);
        Assert.Equal(LastBattleStep.Battle, world.LastBattle.Step);
        Assert.Same(world.LastBattle.Battle, world.Host.Ship.Battle);
    }

    [ContentFact]
    public void AGuestsPetTalkFrozenUnderThePepTalkKeepsItsShipToCompel()
    {
        // The pep talk takes no lock (question 3) and its Intro clears SHIP_TO_COMPEL: a guest's Pet talk (the
        // device, a group near) frozen under its pause keeps the field, its "compel that ship" offered as it goes on.
        var world = AtTheSaMatra(civilWar: false, "g");
        var story = world.Story!;
        world.PutInHyperspace("g");
        Frames(world, 1);
        DestroyTheSix(world);
        TheScreen(world);
        world.SetDevice("g", "TALKING_PET_ON_SHIP");
        world.Encounters!.List.Clear();
        world.AddEncounterNear("g", story.Rules.RaceIndex("SPATHI_SHIP"), 1);
        int pet = story.Rules.Devices.All.Single(d => d.Name == "TALKING_PET_DEVICE").Id;
        Assert.Equal(DeviceOutcome.Used, world.UseDevice("g", pet));
        var m = world.MeetingOf("g")!;
        Assert.True(m.PetDevice);
        Assert.Equal(1, story.Get("SHIP_TO_COMPEL"));
        Assert.Equal("g", world.DialogueLocks!.Holder("UMGAH_CONVERSATION"));
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        Assert.Equal(new[] { "HUMAN_PEP_TALK" }, Lines(Assert.Single(Assert.IsType<StoryPause>(world.StoryShown).Talks)));
        Assert.Equal(1, story.Get("SHIP_TO_COMPEL"));
        HearThePause(world, PepTalk);
        Assert.Same(m, world.MeetingOf("g"));
        Assert.Equal("g", world.DialogueLocks.Holder("UMGAH_CONVERSATION"));
        Choose(world, "g", "whats_up_onboard");
        Assert.Contains("compel_that_ship", Offers(m.Talk!));
        Choose(world, "g", "compel_that_ship");
        Assert.Equal(0, story.Get("SHIP_TO_COMPEL"));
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

    private static void Choose(GameWorld world, string id, string phrase) =>
        Assert.True(world.ChooseReply(id, Reply(world.MeetingOf(id)!.Talk!, phrase)));

    // ---- question 7: saving in the finale

    [ContentFact]
    public void ASaveBeforeTheCavalrysShipsLoadsIntoTheirTalkAndOneAfterIntoTheScreenNoShipsGivenTwice()
    {
        var world = AtTheSaMatra(civilWar: true, "g");
        // Another story pause begun in the frame the six die (a day's time skip): the cavalry waits behind it.
        world.BeforeEndOfFrameForTests = () =>
        {
            if (world.LastBattle is { Step: LastBattleStep.CavalryDue } && world.Pause is null)
                Assert.NotNull(world.StartStoryPause(world.Find("g")!, "a day's skip", 1));
        };
        DestroyTheSix(world);
        world.BeforeEndOfFrameForTests = null;
        Assert.Equal(LastBattleStep.CavalryDue, world.LastBattle!.Step);
        Assert.Equal("a day's skip", world.Pause!.What);
        Assert.Equal("", Fleet(world));
        var loaded = SavedAndLoaded(world, out var save);
        Assert.Equal("cavalry", (string?)save["finale"]);
        Assert.Equal(22, (int)save["version"]!);   // 19 since item 5, 20 since stage 6a item 1 (the summary), 21 since 6b item 1, 22 since 6b item 4
        Assert.Equal(("h", true, LastBattleStep.CavalryDue), (loaded.LastBattle!.PlayerId, loaded.LastBattle.Cavalry, loaded.LastBattle.Step));
        // Nothing until the host is back; then the cavalry's talk, its ships given then.
        Frames(loaded, 5);
        Assert.False(loaded.StoryPaused);
        Rejoin(loaded, "h", "g");
        Frames(loaded, 1);
        var cavalry = Assert.IsType<StoryPause>(loaded.StoryShown);
        Assert.Equal(Cavalry, cavalry.What);
        Assert.Equal(TheCavalrysEight, Fleet(loaded));
        HearThePause(loaded, Cavalry);
        TheScreen(loaded);
        // Saved at the screen: it loads at the screen again, the cavalry's ships kept, not given again.
        var again = SavedAndLoaded(loaded, out save);
        Assert.Equal("last_battle", (string?)save["finale"]);
        Assert.Equal((false, LastBattleStep.ScreenDue), (again.LastBattle!.Cavalry, again.LastBattle.Step));
        Rejoin(again, "h", "g");
        Frames(again, 1);
        Assert.False(again.StoryPaused);
        TheScreen(again);
        Assert.Equal(TheCavalrysEight, Fleet(again));
        ThroughTheGate(again, ToTheBattle(again));
    }

    [ContentFact]
    public void ASaveDuringTheLastBattleLoadsTheHostAtTheScreenTheGuestOutsideAFleetShipLostGone()
    {
        var world = AtTheSaMatra(civilWar: true, "g");
        DestroyTheSix(world);
        HearThePause(world, Cavalry);
        var wb = ToTheBattle(world);
        // The guest joins; the host flies a rebel Yehat (slot 0), which dies.
        var at = IpGeometry.LocationToDisplay(new IpPoint((short)wb.Place.X, (short)wb.Place.Y), IpGeometry.MaxZoomRadius);
        var near = IpGeometry.DisplayToLocation(new IpPoint((short)(at.X + 7), at.Y), IpGeometry.MaxZoomRadius);
        world.Find("g")!.Ship.Ip = SystemGroupTests.FlightAt(SystemGroupTests.Systems.Value[SaMatra(world)], near.X, near.Y, inner: 4);
        Assert.True(world.LetIntoBattle("g"));
        Pick(world, wb, column: 0);
        var flown = wb.FighterOf("h")!.Armada!.Ships[0];
        for (int i = 0; i < 200 && (flown.Ship is null || world.Find("g")!.Ship.Battle is null); ++i)
            Frames(world, 1);
        Assert.Same(wb, world.Find("g")!.Ship.Battle);
        WorldBattleTests.Kill(wb.Battle, flown);
        for (int i = 0; i < 200 && wb.FighterOf("h")!.Pick is null; ++i)
            Frames(world, 1);
        Assert.NotNull(wb.FighterOf("h")!.Pick);   // the next ship to pick: the rebel's gone
        var loaded = SavedAndLoaded(world, out var save);
        Assert.Equal("last_battle", (string?)save["finale"]);
        Assert.Equal(TheCavalrysEight.Substring("YEHAT_REBEL_SHIP,".Length), Fleet(loaded));
        Assert.Empty(loaded.Battles);
        Rejoin(loaded, "h", "g");
        Frames(loaded, 1);
        TheScreen(loaded);
        // The guest outside the battle, flying where it joined it.
        var g = loaded.Find("g")!.Ship;
        Assert.Null(g.Battle);
        Assert.Equal(SaMatra(loaded), g.SystemStar);
        Assert.Null(loaded.MeetingOf("g"));
        ThroughTheGate(loaded, ToTheBattle(loaded));
    }

    [ContentFact]
    public void ASaveWithNoCavalryDueLoadsAtTheScreen()
    {
        var world = AtTheSaMatra(civilWar: false);
        DestroyTheSix(world);
        TheScreen(world);
        var loaded = SavedAndLoaded(world, out var save);
        Assert.Equal("last_battle", (string?)save["finale"]);
        Assert.Equal(LastBattleStep.ScreenDue, loaded.LastBattle!.Step);
        Rejoin(loaded, "h");
        Frames(loaded, 1);
        TheScreen(loaded);
        // Outside the finale nothing of it is saved.
        var before = SavedAndLoaded(NewGame(), out var ordinary);
        Assert.Null(ordinary["finale"]);
        Assert.Null(before.LastBattle);
    }

    [ContentFact]
    public void AFinaleSaveIsRefusedWithoutTheBombShipAtTheSaMatra()
    {
        // An ordinary game's save given a finale: its host isn't the bomb ship by the Sa-Matra.
        var world = NewGame();
        var save = JsonNode.Parse(HostSave.ToJson(world))!;
        save["finale"] = "last_battle";
        var e = Assert.Throws<InvalidDataException>(() =>
            HostSave.FromJson(save.ToJsonString(), SystemGroupTests.Systems.Value, TestContent.Shapes));
        Assert.Contains("bomb ship", e.Message);
        world.MakeBombShip();
        world.Story!.Set("URQUAN_MESSED_UP", 1);
        save = JsonNode.Parse(HostSave.ToJson(world))!;
        save["finale"] = "cavalry";
        e = Assert.Throws<InvalidDataException>(() =>
            HostSave.FromJson(save.ToJsonString(), SystemGroupTests.Systems.Value, TestContent.Shapes));
        Assert.Contains("Sa-Matra's system", e.Message);
        // The bomb ship at the Sa-Matra, its save loading; then each condition broken alone.
        var there = AtTheSaMatra(civilWar: false);
        var good = JsonNode.Parse(HostSave.ToJson(there))!;
        good["finale"] = "last_battle";
        Assert.NotNull(HostSave.FromJson(good.ToJsonString(), SystemGroupTests.Systems.Value, TestContent.Shapes).LastBattle);
        // (A host whose ship isn't the flagship is refused before, as any save's is: audit finding F60.)
        foreach (var (why, broken, says) in new (string, Action<JsonNode>, string)[]
                 {
                     ("not a flagship", j => j["players"]![0]!["kind"] = "escort", "a host with a ship of kind Escort"),
                     ("not compelled", j => SetStory(j, "URQUAN_MESSED_UP", 0), "bomb ship"),
                     ("no bomb", j => SetStory(j, "CHMMR_BOMB_STATE", 2), "bomb ship"),
                 })
        {
            var bad = JsonNode.Parse(good.ToJsonString())!;
            broken(bad);
            e = Assert.Throws<InvalidDataException>(() =>
                HostSave.FromJson(bad.ToJsonString(), SystemGroupTests.Systems.Value, TestContent.Shapes));
            Assert.True(e.Message.Contains(says, StringComparison.Ordinal), $"{why}: {e.Message}");
        }
        // A wrecked flagship is refused for every save, before the finale is asked.
        var wreck = JsonNode.Parse(good.ToJsonString())!;
        wreck["players"]![0]!["wrecked"] = true;
        e = Assert.Throws<InvalidDataException>(() =>
            HostSave.FromJson(wreck.ToJsonString(), SystemGroupTests.Systems.Value, TestContent.Shapes));
        Assert.Contains("can't be a wreck", e.Message);
        save["finale"] = 7;
        e = Assert.Throws<InvalidDataException>(() =>
            HostSave.FromJson(save.ToJsonString(), SystemGroupTests.Systems.Value, TestContent.Shapes));
        Assert.Contains("no step", e.Message);
    }

    // A story field set in a save's JSON (its shared story's fields by name).
    private static void SetStory(JsonNode save, string field, int value)
    {
        var story = save["story"]!;
        var fields = story["fields"] ?? story;
        fields[field] = value;
    }
}
