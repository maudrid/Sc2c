// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/generate/gensam.c:
// GenerateSaMatra_generateOrbital's end; src/uqm/comm.c: RaceCommunication
// and InitCommunication in IN_LAST_BATTLE; src/uqm/encount.c: InitEncounter,
// DoSelectAction, BuildBattle; src/uqm/gameev.c: the genocide's gate),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Story;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>Where the finale is (the endgame plan's item 5), in UQM's order.</summary>
public enum LastBattleStep
{
    /// <summary>The Yehat rebels' cavalry due: their talk's story pause not begun yet (it may wait behind another).</summary>
    CavalryDue,

    /// <summary>The cavalry's story pause going on: its talk has given its ships as it began.</summary>
    Cavalry,

    /// <summary>The last battle's encounter screen due, once the host's ship is free in the Sa-Matra's system.</summary>
    ScreenDue,

    /// <summary>The host at the last battle's encounter screen (<see cref="Meeting.LastBattle"/>), the world running.</summary>
    Screen,

    /// <summary>The Talking Pet's pep talk due: its story pause not begun yet.</summary>
    PepTalkDue,

    /// <summary>The pep talk's story pause going on.</summary>
    PepTalk,

    /// <summary>The last battle due, once the host's ship can fight.</summary>
    BattleDue,

    /// <summary>The last battle going on (<see cref="LastBattleState.Battle"/>), joined by its marker.</summary>
    Battle,
}

/// <summary>
/// The finale, from the Sa-Matra's six remnants destroyed (gensam.c:212-221:
/// IN_LAST_BATTLE | START_ENCOUNTER) to the last battle's end (the endgame
/// plan's item 5): whose it is (the host's: the bomb ship's), whether the
/// Yehat rebels' cavalry comes first (settled at the six's destruction,
/// question 7, not asked again), and where it is (<see cref="Step"/>).
/// </summary>
public sealed class LastBattleState
{
    internal LastBattleState(long frame, string playerId, bool cavalry, LastBattleStep step)
    {
        Frame = frame;
        PlayerId = playerId;
        Cavalry = cavalry;
        Step = step;
    }

    /// <summary>The world's frame it began at (the six's destruction, or the save's load).</summary>
    public long Frame { get; }

    /// <summary>The host's id: the bomb ship's player.</summary>
    public string PlayerId { get; }

    /// <summary>
    /// Whether the cavalry came, or comes, first (gensam.c:216-218's three
    /// tests at the six's destruction); a save loaded past it doesn't say
    /// (false: what it gave is in the host's fleet already).
    /// </summary>
    public bool Cavalry { get; }

    /// <summary>Where the finale is.</summary>
    public LastBattleStep Step { get; internal set; }

    /// <summary>The last battle's encounter screen, while it's up (<see cref="LastBattleStep.Screen"/>).</summary>
    public Meeting? Screen { get; internal set; }

    /// <summary>The last battle, once it's begun (<see cref="LastBattleStep.Battle"/>).</summary>
    public WorldBattle? Battle { get; internal set; }

    /// <summary>
    /// What a save made now records (question 7): the cavalry's talk while
    /// it's due, its ships not given yet; from its pause's start on (its
    /// ships given as its line is said) the last battle's encounter screen.
    /// </summary>
    public FinaleSave Saved => Step == LastBattleStep.CavalryDue ? FinaleSave.Cavalry : FinaleSave.LastBattle;
}

/// <summary>The finale's step a save loads into (the endgame plan's question 7).</summary>
public enum FinaleSave
{
    /// <summary>The cavalry's talk, its ships not given yet; then the screen, the pep talk and the battle.</summary>
    Cavalry,

    /// <summary>The last battle's encounter screen (the cavalry's ships kept, not given again), the pep talk and the battle.</summary>
    LastBattle,
}

/// <summary>The finale (the endgame plan's item 5).</summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// The finale going on (the endgame plan's item 5), from the Sa-Matra's
    /// six remnants destroyed to the last battle's end (or the victory);
    /// null outside it.
    /// It holds the Kohr-Ah's genocide (question 6:
    /// <see cref="StoryState.InTheFinale"/>), and a save made during it
    /// loads into it (question 7: <see cref="LastBattleState.Saved"/>).
    /// </summary>
    public LastBattleState? LastBattle { get; private set; }

    /// <summary>
    /// The victory (the endgame plan's item 6; question 4): the last battle
    /// won, the bomb's carrier through the Sa-Matra's gate alive
    /// (comm.c's WON_LAST_BATTLE), or <c>--start-ending</c>
    /// (<see cref="Session.HostSession.StartEnding"/>). The game is over for
    /// everyone (<see cref="GameOver"/>, not lost: <see cref="Loss"/> stays
    /// <see cref="GameLoss.None"/>): the world stops wherever each player is,
    /// late guests are refused, and nothing is saved after it
    /// (<see cref="Session.HostSession.SaveJson"/>, <see cref="HostSave.ToJson"/>),
    /// as UQM's RestartMenu saves nothing on its way to Victory and the
    /// credits (restart.c:262-289). Not saved.
    /// </summary>
    public bool Won { get; private set; }

    /// <summary>
    /// The host's flagship's slots as the victory came (its drive, jet and
    /// module slots), sent to every player with it for the ending's slides,
    /// whose <c>DRAW SIS</c> draws the flagship from them
    /// (intro.c's Present_GenerateSIS; the endgame plan's item 7); null before.
    /// </summary>
    public ModulesState? VictoryFlagship { get; private set; }

    /// <summary>
    /// The victory, now (<see cref="Won"/>): the finale over (the genocide's
    /// hold with it), the host's flagship's slots kept for the ending, the
    /// game over for everyone, the host's pause lifted (the game has stopped
    /// for good). False, nothing done, once the game is over or being lost
    /// (the flagship's crew run out, its surrender, the Kohr-Ah's victory),
    /// its surrender's closing lines being heard included
    /// (<see cref="FlagshipSurrendering"/>: its game over is to come then).
    /// </summary>
    internal bool WinTheGame()
    {
        if (GameOver || GameLost || Host.Ship.Destroyed || FlagshipSurrendering)
            return false;
        LastBattle = null;
        Won = true;
        VictoryFlagship = Host.Ship.Modules.Save();
        GameOver = true;
        HostPaused = false;
        return true;
    }

    /// <summary>
    /// gensam.c:212-221: none of the Sa-Matra's ships left after its talk
    /// and battle (only the bomb ship's six remnants can be: an infinite
    /// fleet never is): the finale begins (IN_LAST_BATTLE |
    /// START_ENCOUNTER), the Yehat rebels' cavalry first if
    /// <see cref="CavalryComes"/>, settled now (question 7), not later;
    /// its steps follow from this frame's end (<see cref="StepLastBattle"/>).
    /// Nothing once the game is over or lost (UQM's flagship dying in the
    /// fight leaves its queue unread: the game over).
    /// </summary>
    private void LastBattleDue(Meeting m)
    {
        if (GameOver || GameLost || Story is not { } story || LastBattle is not null)
            return;
        bool cavalry = CavalryComes(story, Fleet.Room);
        LastBattle = new LastBattleState(Frame, m.Player.Id, cavalry, cavalry ? LastBattleStep.CavalryDue : LastBattleStep.ScreenDue);
    }

    /// <summary>
    /// A loaded save's finale (question 7): the cavalry's talk due, or the
    /// last battle's encounter screen, for the host, who's checked by
    /// <see cref="HostSave"/> to be the bomb ship in the Sa-Matra's system.
    /// </summary>
    internal void LoadFinale(FinaleSave saved, string hostId) =>
        LastBattle = new LastBattleState(Frame, hostId, saved == FinaleSave.Cavalry,
            saved == FinaleSave.Cavalry ? LastBattleStep.CavalryDue : LastBattleStep.ScreenDue);

    /// <summary>
    /// The finale's next step, once a frame (after the world's own, not
    /// while it's paused): the cavalry's talk, a story pause, once nothing
    /// else holds the story (its talk said in IN_LAST_BATTLE, its ships
    /// given as it begins: rebel.c's Intro); then the host's encounter
    /// screen once their ship is free in the Sa-Matra's system (the world
    /// running on: outside the pauses); after it the pep talk, a story
    /// pause too; then the battle; and its end (<see cref="AfterLastBattle"/>).
    /// A step that can't begin yet (the host away, the story paused) waits.
    /// </summary>
    private void StepLastBattle()
    {
        if (LastBattle is not { } lb || GameOver || GameLost || StoryPaused || HostPaused)
            return;
        var host = Find(lb.PlayerId);
        switch (lb.Step)
        {
            case LastBattleStep.CavalryDue:
                if (host is { Present: true, InWorld: true })
                    StartCavalry(lb, host);
                break;
            case LastBattleStep.ScreenDue:
                if (host is not null)
                    OpenLastBattleScreen(lb, host);
                break;
            case LastBattleStep.Screen:
                // Its player gone from it (they left: AbandonMeeting): it comes up again once they're back.
                if (lb.Screen is not { Step: MeetingStep.Encounter } || host?.Ship.Meeting != lb.Screen)
                {
                    lb.Screen = null;
                    lb.Step = LastBattleStep.ScreenDue;
                }
                break;
            case LastBattleStep.PepTalkDue:
                if (host is { Present: true, InWorld: true })
                    StartPepTalk(lb, host);
                break;
            case LastBattleStep.BattleDue:
                if (host is not null)
                    StartLastBattle(lb, host);
                break;
            case LastBattleStep.Battle:
                if (lb.Battle is { Outcome: not null } wb)
                    AfterLastBattle(lb, wb);
                break;
        }
    }

    // The cavalry's talk (comm.c's InitCommunication (YEHAT_REBEL_CONVERSATION) in IN_LAST_BATTLE), a story pause
    // that takes no lock (question 3), shown to everyone, the host its first replier; its closing line held until
    // its replier has heard it, so the screen comes after it on every screen.
    private void StartCavalry(LastBattleState lb, Player host)
    {
        var pause = StartStoryPause(host, "the Yehat rebels' cavalry", 0, "rebel", race: "YEHAT_REBEL_SHIP",
            activity: TalkActivity.InLastBattle, holdsClosing: true,
            then: _ =>
            {
                if (LastBattle != lb)
                    return;
                lb.Step = LastBattleStep.ScreenDue;
                if (Find(lb.PlayerId) is { } h)
                    OpenLastBattleScreen(lb, h);
            });
        if (pause is not null && LastBattle == lb && lb.Step == LastBattleStep.CavalryDue)
            lb.Step = LastBattleStep.Cavalry;
    }

    // InitEncounter in IN_LAST_BATTLE: the host's screen with the Sa-Matra (RaceCommunication's clone of
    // SAMATRA_SHIP), its picture BuildBattle's load_gravity_well (NUMBER_OF_PLANET_TYPES), no ship drawn; titled as
    // any system's, at the Sa-Matra's world. Only with the host's ship free in flight in the Sa-Matra's system.
    private void OpenLastBattleScreen(LastBattleState lb, Player host)
    {
        var ship = host.Ship;
        if (lb.Step != LastBattleStep.ScreenDue || !HostFreeAtTheSaMatra(host) || Story is not { } story)
            return;
        var m = new Meeting(host, story.Rules.RaceIndex("URQUAN_DRONE_SHIP"), Meeting.SaMatraRace,
            new[] { new EnemyFleetShip(BattleKit.SaMatra) }, NextRound())
        {
            Id = ++_meetingIds,
            Star = ship.SystemStar,
            World = (SaMatraPlanet, null),
            LastBattle = true,
            Step = MeetingStep.Encounter,
            BattlePlanet = WorldTypes.NumberOfPlanetTypes,
        };
        _ended.Remove(host.Id);   // the last talk's closing lines are no longer shown (TalkFor)
        StopForMeeting(m);
        ship.Meeting = m;
        _newMeetings.Add(m);
        lb.Screen = m;
        lb.Step = LastBattleStep.Screen;
    }

    // The Sa-Matra's world: the fifth planet of its system (TalkWorlds' SAMATRA_DEFINED entry).
    private const int SaMatraPlanet = 4;

    /// <summary>
    /// The last battle's encounter screen's choice (DoSelectAction in
    /// IN_LAST_BATTLE: Attack hails too): the screen goes, and the Talking
    /// Pet's pep talk, a story pause (question 3), begins.
    /// </summary>
    private void LastBattleScreenChosen(Meeting m)
    {
        m.Step = MeetingStep.Done;
        m.Returned = true;
        if (m.Player.Ship.Meeting == m)
            m.Player.Ship.Meeting = null;
        if (LastBattle is not { } lb || lb.Screen != m)
            return;
        lb.Screen = null;
        lb.Step = LastBattleStep.PepTalkDue;
        StartPepTalk(lb, m.Player);
    }

    // The pep talk (InitCommunication (TALKING_PET_CONVERSATION) in IN_LAST_BATTLE: talkpet.c's Intro, its init
    // hostile), a story pause that takes no lock, whoever holds the Pet (UQM's builds it whether or not it's aboard);
    // its closing line held, then the battle.
    private void StartPepTalk(LastBattleState lb, Player host)
    {
        // Its Intro clears SHIP_TO_COMPEL (talkpet.c's IN_LAST_BATTLE branch), shared story; UQM's one player has no
        // other Pet talk then. Taking no lock (question 3), the pep talk may freeze another player's Pet talk under
        // its pause (the Pet used as a device, under the Umgah's lock), whose "compel that ship" reads the field
        // when it goes on: that talk keeps its value. Outside a Pet talk the field is 0 anyway (each use writes it
        // afresh, each Pet talk's end clears it).
        int compel = Story?.Get("SHIP_TO_COMPEL") ?? 0;
        var pause = StartStoryPause(host, "the Talking Pet's pep talk", 0, "talkpet", race: "UMGAH_SHIP",
            activity: TalkActivity.InLastBattle, holdsClosing: true,
            then: _ =>
            {
                if (LastBattle != lb)
                    return;
                lb.Step = LastBattleStep.BattleDue;
                if (Find(lb.PlayerId) is { } h)
                    StartLastBattle(lb, h);
            });
        if (pause is not null && Story is { } story && DialogueLocks?.Holder(PetConversation) is not null)
            story.Set("SHIP_TO_COMPEL", compel);
        if (pause is not null && LastBattle == lb && lb.Step == LastBattleStep.PepTalkDue)
            lb.Step = LastBattleStep.PepTalk;
    }

    // The host's ship free in flight in the Sa-Matra's system, as the finale's screen and battle need it: there, alive,
    // not orbiting, landed, visiting, meeting, fighting, entering a star or on the hypnotised journey.
    private bool HostFreeAtTheSaMatra(Player host) =>
        host.Present && host.InWorld
        && host.Ship is { Destroyed: false, Meeting: null, Visit: null, Battle: null, Entry: null, Lander: null, Journey: null }
        && host.Ship.Activity is (Activity.OuterSystem or Activity.InnerSystem)
        && host.Ship.Ip is { Orbit: null }
        && InSystemOf(host, SystemGroups.SaMatra, everyone: false);

    // EncounterBattle in IN_LAST_BATTLE: the battle against the Sa-Matra alone where the host's ship is, paying no
    // salvage (no tally, no battle-won screen), the host's fleet ships brought along, the flagship last (stage 4b
    // item 8); joined by its marker (question 2). Waits until the host's ship is free there, as the screen does.
    private void StartLastBattle(LastBattleState lb, Player host)
    {
        if (lb.Step != LastBattleStep.BattleDue || BattleKit is null || StoryPaused || !HostFreeAtTheSaMatra(host))
            return;
        lb.Battle = StartBattle(host.Id, EnemyFleet.Of(BattleKit.SaMatra), new BattleStart(PaysSalvage: false, LastBattle: true));
        lb.Step = LastBattleStep.Battle;
    }

    // The last battle over and not won (a win is the victory, at the battle's end: WinTheGame, which stops the world
    // before this runs). Lost with the game over (the bomb ship lost): nothing more. Lost otherwise (its host left it,
    // and everyone else too): the encounter screen again once the host's back, as a save made in the battle loads.
    private void AfterLastBattle(LastBattleState lb, WorldBattle wb)
    {
        lb.Battle = null;
        if (GameOver || GameLost)
        {
            LastBattle = null;
            return;
        }
        lb.Step = LastBattleStep.ScreenDue;
    }
}
