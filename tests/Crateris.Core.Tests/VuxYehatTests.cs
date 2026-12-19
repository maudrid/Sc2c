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
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The VUX and the Yehat in the world (the stage 3b-2 plan's item 6): the
/// VUX homeworld's talk and its fight against their endless fleet,
/// Admiral ZEX at the Maidens' world at peace, his fleet's fight, the
/// beast given and his death (the world orbited from then on); the Yehat
/// homeworld's talk; the revolt offered with a Shofixti ship in the host's
/// fleet whoever answers, its event run at once (stage 3c item 1: the
/// rebels' fleet, everyone told) and the royalists touched fleeing after
/// (the rebellion check), the royalists after; the rebels (brought as
/// --start-encounter brings them) under the Yehat's lock, their ships to
/// the host's fleet. The scripts' every path is TalkTests' recordings.
/// </summary>
[Trait("Topic", "world")]
public class VuxYehatTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);

    // A system of random groups only (an Ur-Quan system), cleared for the group brought.
    private const int GroupStar = 311;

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

    private static int Race(GameWorld world, string race) => world.Story!.Rules.RaceIndex(race);

    private static void Frames(GameWorld world, int frames, ShipInput input = ShipInput.None)
    {
        for (int i = 0; i < frames; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, input);
            world.Step();
        }
    }

    private static Meeting Meet(GameWorld world, string id)
    {
        for (int i = 0; i < 600 && world.MeetingOf(id) is not { Step: not MeetingStep.Spin }; ++i)
            Frames(world, 1);
        return world.MeetingOf(id) ?? throw new Xunit.Sdk.XunitException($"{id} met nothing");
    }

    // A group of a race brought to the player in a system of no groups of its own, and met.
    private static Meeting MeetInSystem(GameWorld world, string id, string race, int ships = 1)
    {
        world.PutInSystem(id, GroupStar);
        Frames(world, 1);
        world.SystemGroups!.Systems[GroupStar].Groups.Clear();
        world.AddEncounterNear(id, Race(world, race), ships);
        return Meet(world, id);
    }

    private static int Reply(Talk talk, string phrase)
    {
        int n = Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase);
        int i = talk.Replies.ToList().FindIndex(r => r.Phrase == n);
        return i >= 0 ? i : throw new Xunit.Sdk.XunitException($"{phrase} isn't offered");
    }

    private static bool Offered(Talk talk, string phrase) =>
        talk.Replies.Any(r => r.Phrase == Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase));

    private static void Choose(GameWorld world, string id, string phrase) =>
        Assert.True(world.ChooseReply(id, Reply(world.MeetingOf(id)!.Talk!, phrase)));

    private static bool Said(Talk talk, string phrase) =>
        talk.Events.OfType<LineQueued>().Any(l => l.Phrase == Scripts[talk.Script.Phrases.Name].PhraseNumber(phrase));

    // The player retreats from their meeting's battle.
    private static void Retreat(GameWorld world, string id)
    {
        for (int i = 0; i < 600 && world.Find(id)!.Ship.Battle is not null; ++i)
        {
            foreach (var p in world.Players.Where(p => p.Present))
                world.SubmitInput(p.Id, world.Frame + 1, p.Id == id ? ShipInput.TakeOff : ShipInput.None);
            world.Step();
        }
        Assert.Null(world.Find(id)!.Ship.Battle);
    }

    [ContentFact]
    public void TheVuxHomeworldsTalkEndsInAFightWithTheirEndlessFleet()
    {
        var world = NewGame();
        int star = Star(world, "VUX_DEFINED");
        world.PutInOrbit("h", star, 0);
        var m = Assert.IsType<Meeting>(world.MeetingOf("h"));
        Assert.IsType<VuxScript>(m.Talk!.Script);
        Assert.Equal(1 << 7, m.Talk.Get("GLOBAL_FLAGS_AND_DATA"));
        Assert.True(m.Infinite);
        Assert.Equal("h", world.DialogueLocks!.Holder("VUX_CONVERSATION"));
        // Hostile (init_vux_comm): the encounter screen, then the homeworld's greeting.
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.True(Said(m.Talk, "HOMEWORLD_HELLO_1"));
        Assert.Equal(1, world.Story!.Get("VUX_HOME_VISITS"));
        // Their reasons asked, then the farewell: a fight.
        Choose(world, "h", "why_so_mean");
        Assert.True(Said(m.Talk, "URQUAN_SLAVES"));
        Choose(world, "h", "bye_hostile_space");
        Assert.True(Said(m.Talk, "GOODBYE_AND_DIE_HOSTILE_SPACE_1"));
        MeetingTests.HearClosing(world, "h");
        Assert.Equal(MeetingStep.Battle, m.Step);
        Assert.True(m.Battle!.EnemyFleet.Infinite);
        Assert.All(m.Battle.EnemyFleet.Ships, s => Assert.Equal("vux", s.Ship));
        Retreat(world, "h");
        // genvux.c returns after the talk at the homeworld, whatever happened: no orbit.
        Assert.NotEqual(Activity.Orbit, world.Host.Ship.Activity);
        Assert.Equal((1, 1), (world.Story.Get("VUX_STACK_1"), world.Story.Get("VUX_STACK_4")));
    }

    [ContentFact]
    public void ZexTalksAtPeaceAndKeepsTheWorldWhileHeLives()
    {
        var world = NewGame();
        var story = world.Story!;
        int star = Star(world, "MAIDENS_DEFINED");
        world.PutInOrbit("h", star, 0);
        var m = Assert.IsType<Meeting>(world.MeetingOf("h"));
        Assert.IsType<VuxScript>(m.Talk!.Script);
        Assert.Equal(1 << 6, m.Talk.Get("GLOBAL_FLAGS_AND_DATA"));
        Assert.True(m.Infinite);
        // At peace (bit 6): no encounter screen, his first greeting and his menagerie.
        Assert.Equal(MeetingStep.Talk, m.Step);
        Assert.True(Said(m.Talk, "ZEX_HELLO_1"));
        Choose(world, "h", "what_you_do_here");
        Assert.True(Said(m.Talk, "MY_MENAGERIE"));
        Choose(world, "h", "bye_zex");
        Assert.Equal(Segue.Peace, m.Talk.Segue);
        MeetingTests.HearClosing(world, "h");
        Assert.Null(m.Battle);
        Assert.Null(world.MeetingOf("h"));
        // He lives: the ship stays out of orbit (genvux.c returns while ZEX isn't dead).
        Assert.NotEqual(Activity.Orbit, world.Host.Ship.Activity);
        Assert.Equal((0, 1), (story.Get("ZEX_IS_DEAD"), story.Get("ZEX_STACK_1")));

        // Threatened ("take it by force", then "regardless"): a fight against his endless fleet; he lives on.
        world.PutInOrbit("h", star, 0);
        m = world.MeetingOf("h")!;
        Assert.True(Said(m.Talk!, "ZEX_HELLO_2"));
        Choose(world, "h", "take_by_force");
        Choose(world, "h", "regardless");
        Assert.True(Said(m.Talk!, "THEN_FIGHT"));
        MeetingTests.HearClosing(world, "h");
        Assert.Equal(MeetingStep.Battle, m.Step);
        Assert.True(m.Battle!.EnemyFleet.Infinite);
        Retreat(world, "h");
        Assert.NotEqual(Activity.Orbit, world.Host.Ship.Activity);
        Assert.Equal((0, 2, 0), (story.Get("ZEX_IS_DEAD"), story.Get("ZEX_STACK_3"), story.Get("ZEX_VISITS")));
    }

    [ContentFact]
    public void TheBeastGivenKillsZexAndTheWorldIsOrbitedFromThen()
    {
        var world = NewGame("g");
        var story = world.Story!;
        // The beast aboard the answerer's ship (3c's pickup; stage 3c item 5: devices are held by ships).
        world.SetDevice("g", "VUX_BEAST_ON_SHIP");
        int star = Star(world, "MAIDENS_DEFINED");
        world.PutInOrbit("g", star, 0);
        var m = world.MeetingOf("g")!;
        Assert.Equal("g", world.DialogueLocks!.Holder("VUX_CONVERSATION"));
        // Not offered until his wish is known: the creature asked about.
        Assert.False(Offered(m.Talk!, "i_have_beast"));
        foreach (var r in new[] { "what_you_do_here", "what_about_menagerie", "what_about_creature" })
            Choose(world, "g", r);
        Assert.Equal(1, story.Get("KNOW_ZEX_WANTS_MONSTER"));
        Choose(world, "g", "i_have_beast");
        Assert.True(Said(m.Talk!, "GIVE_BEAST"));
        Choose(world, "g", "why_trust_1");
        Choose(world, "g", "ok_take_beast");
        Assert.True(Said(m.Talk!, "FOOL_AIEE0"));
        Assert.Contains(m.Talk!.Events, e => e is ColorTransform { Map: 1 });   // his colours fade
        // Drawn on the client: the fade comes in the view, as FOOL_AIEE1 starts (differences.md row 83).
        var view = TalkView.Of(m)!;
        Assert.Equal(new[] { new ScreenChange(1, ScreenChangeKind.Fade, 1, Talk.OneSecond / 4) }, view.Screen!.Changes);
        Assert.Equal(2, view.Lines.Count);
        Assert.Equal((1, 0), (story.Get("ZEX_IS_DEAD"), world.Device("g", "VUX_BEAST_ON_SHIP")));
        Assert.Equal(Segue.Peace, m.Talk.Segue);
        MeetingTests.HearClosing(world, "g");
        Assert.Null(m.Battle);
        // genvux.c falls through to the orbit once he's dead.
        var guest = world.Find("g")!.Ship;
        Assert.Equal(Activity.Orbit, guest.Activity);
        Assert.Equal(((int, int?)?)(0, null), guest.Ip!.Orbit);
        // And from then on the world is orbited, by anyone: no talk.
        world.PutInOrbit("h", star, 0);
        Assert.Null(world.MeetingOf("h"));
        Assert.Equal(Activity.Orbit, world.Host.Ship.Activity);
    }

    [ContentFact]
    public void AVuxGroupInSpaceIsMetWithTheirTalk()
    {
        var world = NewGame();
        var m = MeetInSystem(world, "h", "VUX_SHIP", 2);
        Assert.IsType<VuxScript>(m.Talk!.Script);
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.True(Said(m.Talk, "SPACE_HELLO_1"));
        Choose(world, "h", "kill_you_squids_1");
        MeetingTests.HearClosing(world, "h");
        Assert.Equal(MeetingStep.Battle, m.Step);
        Assert.Equal(new[] { "vux", "vux" }, m.Battle!.EnemyFleet.Ships.Select(s => s.Ship));
    }

    [ContentFact]
    public void TheYehatHomeworldRefusesTheAllianceAndFights()
    {
        var world = NewGame();
        var story = world.Story!;
        int star = Star(world, "YEHAT_DEFINED");
        world.PutInOrbit("h", star, 0);
        var m = Assert.IsType<Meeting>(world.MeetingOf("h"));
        Assert.IsType<YehatScript>(m.Talk!.Script);
        Assert.Equal(1 << 7, m.Talk.Get("GLOBAL_FLAGS_AND_DATA"));
        Assert.True(m.Infinite);
        Assert.Equal(MeetingStep.Encounter, m.Step);
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.True(Said(m.Talk, "HOMEWORLD_HELLO_1"));
        // The alliance demanded with the answerer's names in it: "the enemy must die".
        int demand = Reply(m.Talk, "i_demand_you_ally_homeworld0");
        Assert.Contains("Zelnick", m.Talk.Replies[demand].Text);
        Choose(world, "h", "i_demand_you_ally_homeworld0");
        Assert.True(Said(m.Talk, "ENEMY_MUST_DIE"));
        Assert.Equal(1, story.Get("NO_YEHAT_ALLY_HOME"));
        MeetingTests.HearClosing(world, "h");
        Assert.Equal(MeetingStep.Battle, m.Step);
        Assert.All(m.Battle!.EnemyFleet.Ships, s => Assert.Equal("yehat", s.Ship));
        Retreat(world, "h");
        Assert.NotEqual(Activity.Orbit, world.Host.Ship.Activity);
    }

    // F06: the royalists fleeing after the revolt (the rebellion check: DestLoc 0, OrbitPos still a facing) while a
    // player orbits the Yehat homeworld. The talk's stand-down (NotifyOthers IPNL_ALL_CLEAR) turned UQM's fleeing
    // group's destination into that facing, which can be past the system's worlds; in UQM the talk always ends in a
    // battle and DoMissions' IPNL_INTERCEPT_PLAYER puts 0 back, but the port saves during the talk (the autosave) and
    // refused that save on load, and the groups flew on with it for the guest in the system. A fleeing group keeps
    // its way out, and its random facing is still drawn (UQM's sequence).
    [ContentFact]
    public void TheRoyalistsFleeingKeepTheirWayOutWhileTheHomeworldTalks()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("YEHAT_CIVIL_WAR", 1);
        int star = Star(world, "YEHAT_DEFINED");
        world.PutInSystem("h", star);
        world.PutInSystem("g", star);
        Frames(world, 1);
        var d = world.SystemGroups!.Systems[star];
        var fleeing = d.Groups.Where(g => g.Race == Race(world, "YEHAT_SHIP") && g.InSystem).ToList();
        Assert.NotEmpty(fleeing);
        int planets = world.Systems![star].Planets.Count;
        foreach (var g in fleeing)
        {
            g.Task = IpGroup.Flee | IpGroup.IgnoreFlagship;   // as the rebellion check leaves them
            g.DestLoc = 0;
            g.OrbitPos = 15;
        }
        Assert.True(planets < 15);

        world.PutInOrbit("h", star, 0);
        var m = Assert.IsType<Meeting>(world.MeetingOf("h"));
        Assert.IsType<YehatScript>(m.Talk!.Script);
        Assert.All(fleeing, g => Assert.Equal((IpGroup.Flee | IpGroup.IgnoreFlagship, (byte)0), (g.Task, g.DestLoc)));
        Assert.Contains(fleeing, g => g.OrbitPos != 15);   // the draw made

        // A save during the talk loads.
        var loaded = HostSave.FromJson(HostSave.ToJson(world), SystemGroupTests.Systems.Value, TestContent.Shapes);
        Assert.All(loaded.SystemGroups!.Systems[star].Groups.Where(g => g.Race == Race(world, "YEHAT_SHIP")),
            g => Assert.InRange(g.DestLoc, 0, planets));

        // Meanwhile they fly out of the system past the guest there.
        for (int i = 0; i < 3000 && fleeing.Any(g => g.InSystem); ++i)
            Frames(world, 1);
        Assert.All(fleeing, g => Assert.False(g.InSystem));
        Assert.Null(world.MeetingOf("g"));
    }

    [ContentFact]
    public void AGuestOffersTheHostsShofixtiAndTheYehatRevolt()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("SHOFIXTI_VISITS", 1);   // Tanaka met
        // Without a Shofixti ship in the host's fleet: "he's not here", a trick, and a fight.
        var m = MeetInSystem(world, "g", "YEHAT_SHIP");
        Assert.IsType<YehatScript>(m.Talk!.Script);
        Assert.True(world.EncounterChoice("g", EncounterAction.Hail));
        Choose(world, "g", "shofixti_alive_1");
        Assert.True(Said(m.Talk, "SEND_HIM_OVER_1"));
        Assert.False(Offered(m.Talk, "ok_send"));
        Choose(world, "g", "not_here");
        Assert.True(Said(m.Talk, "JUST_A_TRICK_1"));
        MeetingTests.HearClosing(world, "g");
        Assert.Equal(MeetingStep.Battle, m.Step);
        Retreat(world, "g");
        Assert.Equal(0, story.Get("YEHAT_CIVIL_WAR"));

        // A Shofixti ship in the host's fleet (only --start-fleet brings one before 3c): the guest may send it.
        world.Fleet.Add(story.Rules, "SHOFIXTI_SHIP", 1, () => 0u);
        int royalists = story.Fleet("YEHAT_SHIP").ActualStrength;
        m = MeetInSystem(world, "g", "YEHAT_SHIP");
        var group = world.SystemGroups!.Systems[GroupStar].Groups.Single();
        Assert.True(world.EncounterChoice("g", EncounterAction.Hail));
        Choose(world, "g", "shofixti_alive_2");   // told already
        world.TakeNotices();
        Choose(world, "g", "ok_send");
        Assert.True(Said(m.Talk!, "WE_REVOLT"));
        Assert.Equal(Segue.Peace, m.Talk!.Segue);
        Assert.Equal(1, story.Get("YEHAT_CIVIL_WAR"));
        // The revolt's event runs at once (stage 3c item 1): the royalists cut to two thirds, the rebels as many at
        // (5150, 0), their sphere tracked; the host told, as of the guest's talk.
        Assert.Equal(royalists * 2 / 3, story.Fleet("YEHAT_SHIP").ActualStrength);
        Assert.Equal((royalists * 2 / 3, 5150, 0, 1), (story.Fleet("YEHAT_REBEL_SHIP").ActualStrength,
            story.Fleet("YEHAT_REBEL_SHIP").LocX, story.Fleet("YEHAT_REBEL_SHIP").LocY, story.Fleet("YEHAT_REBEL_SHIP").Tracked ? 1 : 0));
        // Kept with what it changed, for a talk taken back (only an opening's is).
        Assert.Equal(new[] { "YEHAT_REBEL_SHIP", "YEHAT_SHIP" }, Assert.Single(m.Talk.RanAtOnce).Fleets.Keys.OrderBy(k => k));
        var told = Assert.Single(world.TakeNotices(), n => n.Event == NoticeEvent.CivilWar);
        Assert.Equal(("h", "g", "Yehat"), (told.PlayerId, told.By, told.Race));
        Assert.Equal("g started the Yehat's civil war: the rebels have a fleet of their own.", told.Text);
        MeetingTests.HearClosing(world, "g");
        Assert.Null(m.Battle);
        Assert.Equal(1, world.Fleet.CountOf("SHOFIXTI_SHIP"));   // the ship stays (UQM's too)
        // The rebellion check (check_yehat_rebellion, every system's reinitNpcs): with no battle, the royalist group
        // that stood down from the touch flees the system.
        Assert.Equal((IpGroup.Flee | IpGroup.IgnoreFlagship, (byte)0),
            ((byte)(group.Task & ~IpGroup.ReformGroup), group.DestLoc));

        // The royalists from then on.
        m = MeetInSystem(world, "h", "YEHAT_SHIP");
        Assert.True(world.EncounterChoice("h", EncounterAction.Hail));
        Assert.True(Said(m.Talk!, "ROYALIST_SPACE_HELLO_1"));
    }

    [ContentFact]
    public void TheRebelsTalkUnderTheYehatsLockAndGiveShipsToTheHostsFleet()
    {
        var world = NewGame("g");
        var story = world.Story!;
        story.Set("YEHAT_CIVIL_WAR", 1);
        world.TakeNotices();
        // The rebels' group (--start-encounter YEHAT_REBEL_SHIP until 3c's revolt): at peace, no encounter screen.
        var m = MeetInSystem(world, "g", "YEHAT_REBEL_SHIP");
        Assert.Equal(Race(world, "YEHAT_REBEL_SHIP"), m.Race);
        Assert.IsType<YehatRebelScript>(m.Talk!.Script);
        Assert.Equal(MeetingStep.Talk, m.Step);
        Assert.True(Said(m.Talk, "REBEL_HELLO_1"));
        // Their lock is the Yehat's: nobody meets a Yehat group meanwhile.
        Assert.Equal("g", world.DialogueLocks!.Holder("YEHAT_CONVERSATION"));
        Assert.Equal("g", world.DialogueLocks.Holder("YEHAT_REBEL_CONVERSATION"));
        Assert.False(world.MayMeet(world.Host, Race(world, "YEHAT_SHIP")));
        // Their ships: 4 royalist Yehat ships to the host's fleet, whoever answers; everyone told.
        Choose(world, "g", "any_ships");
        Assert.True(Said(m.Talk, "HAVE_ALL_SHIPS"));
        Assert.Equal(4, world.Fleet.CountOf("YEHAT_SHIP"));
        Assert.Contains(world.TakeNotices(), n => n.PlayerId == "h" && n.Event == NoticeEvent.ShipsGiven);
        // The next ships a month on.
        Assert.Equal((3, 17, 0), (story.Get("YEHAT_SHIP_MONTH"), story.Get("YEHAT_SHIP_DAY"), story.Get("YEHAT_SHIP_YEAR")));
        Choose(world, "g", "bye_rebel");
        Assert.Equal(Segue.Peace, m.Talk.Segue);
        MeetingTests.HearClosing(world, "g");
        Assert.Null(m.Battle);
        Assert.Null(world.DialogueLocks.Holder("YEHAT_CONVERSATION"));
        Assert.True(world.MayMeet(world.Host, Race(world, "YEHAT_SHIP")));
        // Asked again the same day: none yet.
        m = MeetInSystem(world, "h", "YEHAT_REBEL_SHIP");
        Assert.True(Said(m.Talk!, "REBEL_HELLO_2"));
        Choose(world, "h", "any_ships");
        Assert.True(Said(m.Talk!, "NO_SHIPS_YET"));
        Assert.Equal(4, world.Fleet.CountOf("YEHAT_SHIP"));
    }
}
