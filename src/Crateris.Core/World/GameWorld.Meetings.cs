// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/comm.c: RaceCommunication,
// InitCommunication; src/uqm/encount.c: BuildBattle, EncounterBattle,
// UninitEncounter; src/uqm/hyper.c: encounter_collision, init_transition,
// unhyper_transition, cleanup_hyperspace, hyper_transition;
// src/uqm/starcon.c: the main loop's return to hyperspace after an
// encounter), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;

namespace Crateris.Core.World;

/// <summary>
/// Meeting a group (docs/plans/stage-3b.md, item 5): the player whose
/// ship touches a group meets it alone (decision 5), in RaceCommunication's
/// order (<see cref="Meeting"/>).
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// The talk of a race met in space (by races.h's number), with the
    /// answerer's ship, new and not yet loaded (the meeting says where it
    /// is: <see cref="Talk.Activity"/>, <see cref="Talk.BattleGroup"/>);
    /// null while the race's talk isn't ported (docs/differences.md row 68):
    /// the meeting then shows the encounter screen, a hail ending at once as
    /// a talk ending in peace. By default <see cref="RaceTalk"/>; tests give
    /// their own (null puts the default back).
    /// </summary>
    internal Func<Player, int, uint, Talk?> MeetingTalks
    {
        get => _meetingTalks ?? RaceTalk;
        set => _meetingTalks = value;
    }

    private Func<Player, int, uint, Talk?>? _meetingTalks;

    /// <summary>
    /// A race's talk as RaceCommunication picks it (stage 3b-1 item 6): the
    /// race's conversation (RACE_COMMUNICATION by the group's first ship's
    /// race: <see cref="DialogueLocks.ConversationOf"/>; the drone's
    /// URQUAN_DRONE_CONVERSATION runs the Ur-Quan's script, init_race),
    /// from the <see cref="TalkLibrary"/>, with the answerer's ship
    /// (<see cref="PlayerTalkShip"/>: their names, crew, fuel and hold) and
    /// the talk's own fields; null without the content or the locks, or
    /// for a race with no conversation in space (the humans, the Syreen:
    /// INVALID_CONVERSATION). Such a talk is ordinary (stage 3b, decision
    /// 6: <see cref="TalkRules"/>); while a race's is story (the opening's
    /// Ilwrath, the Kohr-Ah's at the end) no meeting begins
    /// (<see cref="MayMeet"/>).
    /// </summary>
    internal Talk? RaceTalk(Player player, int race, uint seed) => RaceTalk(player, race, seed, 0);

    /// <summary>
    /// <see cref="RaceTalk(Player, int, uint)"/> where the talk is told
    /// where it is by <paramref name="globalFlags"/> (GLOBAL_FLAGS_AND_DATA,
    /// the talk's own: bit 7 at the race's world, stage 3b-1 item 7), which
    /// also picks the script where init_race chooses by it (the Spathi at
    /// Spathiwa run spahome.c, <see cref="Comm.Scripts.SpathiHomeScript"/>:
    /// <see cref="TalkLibrary.ScriptFor"/>);
    /// null while that script isn't ported.
    /// </summary>
    internal Talk? RaceTalk(Player player, int race, uint seed, int globalFlags) =>
        RaceScript(race, globalFlags) is null ? null : ConversationTalk(player, ConversationOf(race)!, seed, globalFlags);

    // A conversation's talk with the answerer's ship and the talk's own
    // fields, its script ported (RaceScript, WorldScript: checked first).
    private Talk ConversationTalk(Player player, string conversation, uint seed, int globalFlags)
    {
        string script = TalkLibrary.ScriptFor(TalkLibrary!.Scripts, conversation, Story!, globalFlags);
        if (TalkRules.IsStory(script, Story!))
            throw new InvalidOperationException($"the {script} talk is story: a race met in space starts an ordinary talk");
        // The talk's own fields: where it is, and the answerer's
        // ARILOU_SPACE_SIDE (in hyperspace or QuasiSpace: the Arilou's read
        // it), each ship's own (the stage 3b-2 plan's item 1; stage 3c's
        // QuasiSpace sets it), and its PLAYER_HYPNOTIZED (the Talking Pet's
        // sets it, the Ur-Quan's read and clear it: stage 3c item 10),
        // written back to the ship as the talk ends (TalkOver).
        var own = new Dictionary<string, int>
        {
            ["ARILOU_SPACE_SIDE"] = player.Ship.ArilouSpaceSide,
            ["PLAYER_HYPNOTIZED"] = player.Ship.Hypnotized ? 1 : 0,
        };
        if (globalFlags != 0)
            own["GLOBAL_FLAGS_AND_DATA"] = globalFlags;
        var talk = TalkLibrary!.Create(script, Story!, own, new PlayerTalkShip(player, TalkLibrary.Strings, this), Clock, seed);
        // Whether the host answers, the talk's own too (the Chmmr's readiness: the stage 3c plan's question 9).
        talk.HostAnswering = player.IsHost;
        // Whether the host's ship (the bomb ship) is in the Sa-Matra's system, the talk's own too (the Talking
        // Pet's compulsion: the endgame plan's question 1).
        talk.BombShipAtSaMatra = HostInSystem(Crateris.Core.Systems.SystemGroups.SaMatra);
        return talk;
    }

    // The ported script a race's talk runs (init_race), or null: none
    // without the content or the locks, or for a race with no conversation.
    private string? RaceScript(int race, int globalFlags)
    {
        if (TalkLibrary is not { } library || Story is not { } story || ConversationOf(race) is not { } conversation)
            return null;
        string script = TalkLibrary.ScriptFor(library.Scripts, conversation, story, globalFlags);
        return TalkLibrary.Ported.Contains(script) ? script : null;
    }

    /// <summary>
    /// Whether a group of a race can be met: its talk can be made
    /// (<see cref="MeetingTalks"/>: the race's, <see cref="RaceTalk(Player, int, uint)"/>,
    /// or the tests' own). Every race with a conversation in space talks
    /// since stage 3b-2 item 11, so the stand-in meeting (an encounter
    /// screen whose hail ended at once) is gone: without the content, or
    /// for a race UQM never meets in space, a group touching a player
    /// passes through them, as one whose race's lock another holds does.
    /// </summary>
    internal bool HasTalk(int race) => _meetingTalks is not null || RaceScript(race, 0) is not null;

    // The meetings begun since the host's session last asked (its log).
    private readonly List<Meeting> _newMeetings = new();

    // The last meeting's number (Meeting.Id).
    private int _meetingIds;

    // Encounter screens' choices made during a pause, made as it ends (StepFrame).
    private readonly List<(string Id, EncounterAction Action, int Meeting)> _heldChoices = new();

    /// <summary>The meetings begun since last asked (over already, some of them: a talk ending at once), for the host's log.</summary>
    internal IReadOnlyList<Meeting> TakeNewMeetings()
    {
        var begun = _newMeetings.ToList();
        _newMeetings.Clear();
        return begun;
    }

    // Who has been told that another player is talking to a race (decision
    // 5): told once while that player holds the lock.
    private readonly HashSet<(string Player, string Holder, string Conversation)> _toldTalking = new();

    // The conversation a group of a race starts, if any.
    private string? ConversationOf(int race) =>
        Story is { } story ? DialogueLocks?.ConversationOf(story.Rules.Races[race]) : null;

    // The dialogue lock a group of a race comes under (the race its
    // conversation locks), if any.
    private string? LockOf(int race) => ConversationOf(race) is { } c ? DialogueLocks!.RaceOf(c) : null;

    /// <summary>
    /// Whether a player may meet a group of a race now: not while another
    /// player holds the race's dialogue lock (decision 5: the group passes
    /// through them, and they're told who's talking), nor while the race's
    /// talk is story (the opening's Ilwrath at Earth, while
    /// PROBE_ILWRATH_ENCOUNTER is set: TalkRules), which only the story
    /// starts: the others are told the visit's starter holds it, and the
    /// starter (back after leaving the fight, say) meets them no more than
    /// anyone else does.
    /// </summary>
    internal bool MayMeet(Player player, int race) =>
        ConversationOf(race) is not { } c || !IsStoryNow(c) && (TalkHolder(c) is not { } holder || holder == player.Id);

    /// <summary>
    /// Whether a player may meet a group of a race now, its lock held by
    /// another or not: <see cref="MayMeet"/>, or the Melnorme's rescue-only
    /// talk (<see cref="RescueOnly"/>); never where no talk can be made
    /// (<see cref="HasTalk"/>): the group passes through them.
    /// </summary>
    internal bool MayMeetOrRescue(Player player, int race) =>
        HasTalk(race) && !BombShipHeld(player) && (MayMeet(player, race) || RescueOnly(player, race));

    /// <summary>
    /// The Melnorme's rescue-only talk (the owner's question 7): a group of
    /// the Melnorme touching a player while another player holds their lock
    /// is met all the same, without the lock, if the players have met them
    /// (MET_MELNORME), got down to business (MELNORME_YACK_STACK2 past 5)
    /// and not angered them (MELNORME_ANGER 0), and the player has nothing
    /// to trade: no fuel, bio data or credits, and no rainbow world found
    /// and unsold (NatureOfConversation's test). The anger is read once,
    /// here, at the touch.
    /// </summary>
    internal bool RescueOnly(Player player, int race)
    {
        if (Story is not { } story || story.Rules.Races[race] != "MELNORME_SHIP"
            || TalkHolder(race) is not { } holder || holder == player.Id)
            return false;
        var hold = player.Ship.Hold;
        return story.Get("MET_MELNORME") != 0 && story.Get("MELNORME_YACK_STACK2") > 5 && story.Get("MELNORME_ANGER") == 0
               && FuelAboard(player.Ship) == 0 && hold.BioData == 0 && hold.Credits == 0 && NewRainbowWorlds(story) == 0;
    }

    /// <summary>The rainbow worlds found and not yet sold to the Melnorme (melnorm.c's count, a byte).</summary>
    internal static int NewRainbowWorlds(Story.StoryState story)
    {
        int mask = story.Get("RAINBOW_WORLD0") | story.Get("RAINBOW_WORLD1") << 8;
        byte n = (byte)-story.Get("MELNORME_RAINBOW_COUNT");
        for (; mask != 0; mask >>= 1)
            n += (byte)(mask & 1);
        return n;
    }

    // Who holds a race's talk: its lock's holder, or while its talk is
    // story, the story's starter (a story pause's, or the visit's; "" with
    // none); null for nobody.
    private string? TalkHolder(int race) => ConversationOf(race) is { } c ? TalkHolder(c) : null;

    private string? TalkHolder(string conversation)
    {
        if (DialogueLocks!.Holder(conversation) is { } holder)
            return holder;
        return IsStoryNow(conversation) ? (StoryShown ?? Visit)?.Starter.Id ?? "" : null;
    }

    // Whether a conversation's talk is story now (TalkRules): only the
    // story starts it; a meeting's ConversationTalk refuses it.
    private bool IsStoryNow(string conversation)
    {
        if (TalkLibrary is not { } library || Story is not { } story)
            return false;
        string script = TalkLibrary.ScriptFor(library.Scripts, conversation, story, 0);
        return TalkRules.Scripts.Contains(script) && TalkRules.IsStory(script, story);
    }

    // The player is told once who is talking to the race of a group passing through them.
    private void TellWhoIsTalking(Player player, int race)
    {
        if (ConversationOf(race) is { } c)
            TellWhoIsTalking(player, c, race);
    }

    // The same for a conversation of the race's (a world's talk: the Syreen's, the Slylandro at home).
    private void TellWhoIsTalking(Player player, string c, int race)
    {
        if (TalkHolder(c) is not { } holder || holder == player.Id)
            return;
        if (!_toldTalking.Add((player.Id, holder, c)))
            return;
        Notice(player, NoticeEvent.Talking, holder, RaceNameOf(race));
    }

    // Forget who was told about locks let go since.
    private void ForgetToldTalking() =>
        _toldTalking.RemoveWhere(t => DialogueLocks is null || TalkHolder(t.Conversation) != t.Holder);

    // A group's ships as the battle takes them: the race's ship with each one's crew (and captain).
    private IReadOnlyList<EnemyFleetShip> FleetShips(int race, IEnumerable<(int Crew, int? Captain)> ships)
    {
        string ship = Story!.Rules.RaceShips[race].Ship;
        return ships.Select(s => new EnemyFleetShip(ship, s.Crew, s.Captain)).ToList();
    }

    // ---- hyperspace

    /// <summary>
    /// A player's ship touched a group in hyperspace (encounter_collision):
    /// the group stops where it is, the player's meeting begins, and the
    /// ship spins into it (init_transition), still in hyperspace for the
    /// encounters until the spin's last frame (as into a star:
    /// <see cref="PlayerShip.Spin"/>). The player's dialogue lock for the
    /// race is taken now, so the race's groups pass through others meanwhile.
    /// </summary>
    private void MeetInHyperspace(Player player, HyperEncounter met)
    {
        if (!HasTalk(met.Race) || !TakeMeetingLock(player, met.Race, out var conversation, out bool rescueOnly))
            return;
        // encounter_collision: every group's element made non-solid (each
        // on a screen is solid again on the next frame, tested from where
        // it is then), the one met stopped and marked.
        foreach (var e in Encounters!.List)
            if (e.Element is { } other)
                other.Nonsolid = true;
        var el = met.Element!;
        el.Met = player.Id;
        el.Velocity.Zero();
        met.MeetingPlayer = player.Id;
        HyperspaceMeetings.Add((Frame, player.Id, met.Race));
        var ship = player.Ship;
        int frames = Shapes!.HyperFlagship.Count;
        ship.Spin = StarEntry.Spin(ship.Flight, el.NextX, el.NextY, frames);
        var m = new Meeting(player, met.Race, Story!.Rules.Races[met.Race],
            FleetShips(met.Race, met.Ships.Select(c => (c, (int?)null))), NextRound())
        {
            Id = ++_meetingIds,
            Encounter = met,
            Step = MeetingStep.Spin,
            SpinFrames = StarEntry.Turns(ship.Flight.Facing, frames) + 1,
            Conversation = conversation,
            RescueOnly = rescueOnly,
        };
        ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        HoldInput(ship, Frame + m.SpinFrames + Settings.InputDelayFrames);
    }

    // A frame of the ship's spin into the group: the drift, or on its last
    // frame (unhyper_transition's cleanup_hyperspace) out of hyperspace where
    // the spin took it, the group met at the head of the list (for
    // RaceCommunication), and the meeting goes on.
    private void SpinIntoGroup(Player player, Meeting m)
    {
        var ship = player.Ship;
        if (--m.SpinFrames > 0)
        {
            ship.Spin!.Move();
            return;
        }
        ship.Flight.TakePlaceOf(ship.Spin!);
        ship.Spin = null;
        // Input read while it spun is dropped (a pause meanwhile put its end later).
        HoldInput(ship, Math.Max(ship.InputHeldUntil, Frame + Settings.InputDelayFrames));
        if (Encounters is { } encounters && MetEncounter(m) is { } e)
        {
            encounters.List.Remove(e);
            encounters.List.Insert(0, e);
        }
        BeginTalk(m);
    }

    // The group a hyperspace meeting met (a list taken back keeps it as a copy).
    private HyperEncounter? MetEncounter(Meeting m) =>
        Encounters is not { } encounters ? null
        : encounters.List.Contains(m.Encounter!) ? m.Encounter
        : encounters.List.FirstOrDefault(e => e.MeetingPlayer == m.Player.Id);

    /// <summary>
    /// hyper_transition's frames as hyperspace starts again without a loaded
    /// game: the flagship spins back in from its last frame to its facing,
    /// unsteered, still and untouchable, before it flies.
    /// </summary>
    internal static int AppearingFrames(int facing, int frameCount) =>
        frameCount - UqmMath.Facings + 2 + UqmMath.NormalizeFacing(UqmMath.Facings - facing);

    // ---- systems

    // A player's ship touched a group in a system (ip_group_collision: the
    // touch, the re-forming and the standing down done): the meeting begins
    // at once (UninitSolarSys' GetGroupInfo, BuildBattle's escape counter).
    private void MeetInSystem(SystemGroups sg, SystemDraw d, SystemFlyer f)
    {
        var g = f.Met!;
        var player = Find(f.Id)!;
        if (!HasTalk(g.Race) || !TakeMeetingLock(player, g.Race, out var conversation, out bool rescueOnly))
            return;
        SystemMeetings.Add((Frame, f.Id, d.Star, g.Race, g.GroupId));
        var ships = sg.StartMeeting(d, g, f.Id);
        var m = new Meeting(player, g.Race, Story!.Rules.Races[g.Race],
            FleetShips(g.Race, ships is null ? Array.Empty<(int, int?)>()
                : ships.Ships.Zip(ships.Captains, (c, n) => (c, (int?)n))), NextRound())
        {
            Id = ++_meetingIds,
            Star = d.Star,
            Group = g,
            Conversation = conversation,
            RescueOnly = rescueOnly,
        };
        // A world reached in this frame isn't entered (UQM's enterOrbital only
        // marks InOrbit, and START_ENCOUNTER ends DoIpFlight first): the
        // ship is in flight where it touched it (ReachedWorld isn't run).
        if (f.Flight.Orbit is not null)
            f.Flight.ForgetOrbit();
        f.Flight.EscapeCounter = IpFlight.EscapeFrames;
        player.Ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        BeginTalk(m);
    }

    // ---- the talk

    // A meeting's dialogue lock taken as it begins (the race's conversation,
    // or null if it has none). The touch is checked first (MayMeet; in a
    // system SystemGroups.MayMeet, which also passes through a second touch
    // of the race in one frame), so the take doesn't fail; if it did, no
    // meeting begins (no talk runs without the lock) and the player is told
    // who's talking, as a touch passing through is.
    // The Melnorme's rescue-only talk (rescueOnly) takes none: the lock held by another, it begins without it.
    private bool TakeMeetingLock(Player player, int race, out string? conversation, out bool rescueOnly)
    {
        rescueOnly = false;
        conversation = ConversationOf(race);
        if (conversation is null || DialogueLocks!.TryTake(conversation, player.Id, out _))
            return true;
        conversation = null;
        if (RescueOnly(player, race))
        {
            rescueOnly = true;
            return true;
        }
        TellWhoIsTalking(player, race);
        return false;
    }

    private void ReleaseMeetingLock(Meeting m)
    {
        if (m.Conversation is { } c)
            DialogueLocks?.Release(c, m.Player.Id);
        m.Conversation = null;
    }

    // InitCommunication: the race's sphere tracked (not the drone's), the
    // talk loaded (its init sets whether it's hostile), then the encounter
    // screen if it is, else the hail at once.
    private void BeginTalk(Meeting m)
    {
        // The player's last talk's closing lines are no longer shown (TalkFor).
        _ended.Remove(m.Player.Id);
        // starcon.c's loop as the encounter starts: the ship stopped (but a device's talk's).
        StopForMeeting(m);
        if (m.RaceId != "URQUAN_DRONE_SHIP")
            Story!.StartSphereTracking(m.RaceId);
        uint seed = unchecked((uint)Frame * 2_654_435_761u + (uint)m.Race * 40_503u + 0x4D454554u);
        foreach (char ch in m.Player.Id)
            seed = unchecked(seed * 31 + ch);
        // The talk's own random seed (decision 12), as a visit's talks have.
        // Every meeting has its talk: one begins only where it can be made (HasTalk, WorldScript).
        var talk = (m.WorldTalk is { } w ? WorldTalk(m.Player, w, seed)
                       : m.CasterFlags != 0 ? RaceTalk(m.Player, m.Race, seed, m.CasterFlags)
                       : m.PetDevice ? PetTalk(m.Player, seed)
                       : MeetingTalks(m.Player, m.Race, seed))
                   ?? throw new InvalidOperationException($"a meeting with the {m.RaceId} has no talk");
        // BuildBattle's centrepiece, loaded as the encounter screen comes up (its gravity well drawn in its middle):
        // in a system BATTLE_PLANET's world, in hyperspace a random type; the battle's arena then has it.
        m.BattlePlanet = m.Player.Ship.Ip is not null ? BattlePlanetAt(m.Player.Ship, seed) : RandomPlanetType(seed);
        m.NamedPlanet = m.Player.Ship.Ip is not null && m.World is null ? NamedPlanet(m.Player.Ship) : null;
        m.Talk = talk;
        // The rescue-only talk starts at the rescue, without the greeting (question 7).
        if (m.RescueOnly && talk.Script is Comm.Scripts.MelnormeScript melnorme)
            melnorme.RescueOnly = true;
        // Where the talk is, as its script reads it: LOBYTE (GLOBAL
        // (CurrentActivity)), and in a system its own groups' offset
        // (BattleGroupRef: Sol's drone, the colony's guard, ...).
        talk.RoundSource = NewRound;   // before its first set of replies (Hail)
        talk.Activity = m.Star is null ? TalkActivity.InHyperspace : TalkActivity.InInterplanetary;
        talk.BattleGroup = m.Star is int star && SystemGroups is { } sg && sg.Systems.TryGetValue(star, out var d)
            ? Crateris.Core.Systems.SystemGroups.OffsetField(d.Defined) : null;
        // GetHeadLink (&GLOBAL (npc_built_ship_q)): the ships met (the Talking Pet's script reads it).
        talk.EnemyShips = m.Ships.Count > 0;
        talk.Load();
        TellTalkEffects(m.Player, talk);
        if (talk.OffersAttack)
        {
            m.Step = MeetingStep.Encounter;
            return;
        }
        m.Step = MeetingStep.Talk;
        m.Hailed = true;
        talk.Hail();
        TellTalkEffects(m.Player, talk);
        if (talk.Ended)
            TalkOver(m);
    }

    /// <summary>
    /// The encounter screen's choice (InitEncounter's DoSelectAction): hail,
    /// and the race's talk runs (under its lock); attack, and the battle
    /// starts against the group's ships; during the host's pause or a
    /// story talk's, made as the pause ends (true; another choice before
    /// then replaces it). False, changing nothing, if the player isn't at
    /// the encounter screen, or the game is over,
    /// or the choice is for another meeting than theirs
    /// (<paramref name="meeting"/>, a <see cref="Meeting.Id"/>: a guest's,
    /// stage 3b-1 item 10; null for whichever they're in).
    /// </summary>
    public bool EncounterChoice(string id, EncounterAction action, int? meeting = null)
    {
        if (GameOver || Find(id) is not { Present: true, Ship.Meeting: { Step: MeetingStep.Encounter } m }
            || !Enum.IsDefined(action) || meeting is int n && n != m.Id)
            return false;
        if (HostPaused || StoryPaused)
        {
            // Kept for the pause's end (the host's, or a story talk's), as a
            // reply is through the host's: the chooser's client counts a
            // choice sent as made, so one refused would leave them at the
            // screen for good.
            _heldChoices.RemoveAll(h => h.Id == id);
            _heldChoices.Add((id, action, m.Id));
            return true;
        }
        if (m.LastBattle)
        {
            // The last battle's screen (the endgame plan's item 5): Attack hails too (DoSelectAction), the pep talk next.
            LastBattleScreenChosen(m);
            return true;
        }
        var talk = m.Talk!;   // a meeting at the encounter screen has its talk (BeginTalk), but the last battle's
        if (action == EncounterAction.Hail)
        {
            m.Hailed = true;
            m.Step = MeetingStep.Talk;
            talk.Hail();
            TellTalkEffects(m.Player, talk);
            if (!talk.Ended)
                return true;
        }
        else
        {
            talk.Attack();
            TellTalkEffects(m.Player, talk);
        }
        TalkOver(m);
        return true;
    }

    // A meeting's talk chooses a reply: false if none of that round is offered.
    private bool ChooseMeetingReply(Meeting m, int index, int? round)
    {
        if (m.Talk is not { Ended: false } talk || round is int r && r != m.Round
            || index < 0 || index >= talk.Replies.Count)
            return false;
        if (HostPaused || StoryPaused)
        {
            // Kept for the pause's end (GameWorld.SetHostPause, StepFrame).
            _heldReplies.RemoveAll(h => h.Id == m.Player.Id && h.Round == m.Round);   // the last for this set; a story's kept
            _heldReplies.Add((m.Player.Id, index, m.Round));
            return true;
        }
        talk.Choose(index);
        TellTalkEffects(m.Player, talk);
        _rounds = Math.Max(_rounds, m.Round);
        if (talk.Ended)
            TalkOver(m);
        return true;
    }

    // The talk is over (InitCommunication after it). Hailed, with lines
    // since the player's last reply (the alien's after it, the drone's
    // message whole), the meeting waits at its closing lines (Closing) for
    // that player to go through them on their communication screen
    // (DoCommunication's last replay; the owner, 2026-11-21, question 10),
    // the race's lock held meanwhile; then, or at once without them, it
    // goes on (AfterTalk).
    private void TalkOver(Meeting m)
    {
        _rounds = Math.Max(_rounds, m.Round);
        // The answerer's own PLAYER_HYPNOTIZED as the talk left it (the Pet's compulsion, the Ur-Quan's
        // post_urquan_enc): the ship's from now on (stage 3c item 10). A talk dropped before its end writes
        // nothing back, as the plan's question 10 has it.
        if (m.Talk?.OwnFields.TryGetValue("PLAYER_HYPNOTIZED", out int hypnotized) == true)
            m.Player.Ship.Hypnotized = hypnotized != 0;
        // The Chmmr's bomb ship rebuilt: no more crew, fuel or minerals than it holds now (stage 3c item 11).
        FitBombShip(m);
        if (m.Hailed && m.Player.Present && !GameOver && TalkView.Of(m) is { Lines.Count: > 0 })
        {
            m.Step = MeetingStep.Closing;
            return;
        }
        AfterTalk(m);
    }

    /// <summary>
    /// The player has gone through their meeting's closing lines
    /// (<see cref="MeetingStep.Closing"/>: their client played them on the
    /// communication screen and the last replay's time ran out): its battle
    /// starts or its ship flies on. During the host's pause or a story
    /// talk's, kept and made as the pause ends (true), as an encounter
    /// choice is. False, changing nothing, if the player's meeting isn't at
    /// its closing lines, or the game is over, or it's for another meeting
    /// (<paramref name="meeting"/>, a <see cref="Meeting.Id"/>; null for
    /// whichever they're in).
    /// </summary>
    public bool ClosingDone(string id, int? meeting = null)
    {
        if (GameOver || Find(id) is not { Present: true, Ship.Meeting: { Step: MeetingStep.Closing } m }
            || meeting is int n && n != m.Id)
            return false;
        if (HostPaused || StoryPaused)
        {
            _heldClosings.RemoveAll(h => h.Id == id);
            _heldClosings.Add((id, m.Id));
            return true;
        }
        AfterTalk(m);
        return true;
    }

    // Whether a meeting's talk, over, goes to a battle (hostile, with ships to fight, its player here).
    private bool WouldFight(Meeting m)
    {
        var segue = m.Talk?.Segue ?? m.EndedAs;
        bool hostile = m.Talk is not null || m.EndedAs is not null ? segue is Segue.Hostile : !m.Hailed;
        return hostile && m.Ships.Count > 0 && BattleKit is not null
               && m.Ships.All(s => BattleKit.Enemies.Contains(s.Ship)) && m.Player.Present && !GameOver;
    }

    /// <summary>
    /// A meeting waiting at its closing lines, as a save carries its talk's end
    /// (the owner, 2026-11-21, question 13): its player, the group met (by its
    /// place in hyperspace, or its system and number), how the talk ended,
    /// and whether it would fight.
    /// </summary>
    internal sealed record ClosingEnd(string PlayerId, int Race, IReadOnlyList<EnemyFleetShip> Ships, Segue? EndedAs, bool Hailed,
        bool WouldFight, (int Race, short LocX, short LocY, short OriginX, short OriginY, string? Roller)? Encounter,
        int? Star, int? GroupId, (int Planet, int? Moon)? World, bool Infinite, TalkWorld? WorldTalk = null,
        MeetingKinds Kinds = default);

    /// <summary>
    /// A meeting's own kind, as a save's copy makes its end (audit finding
    /// F27): Fwiffo's talk, a caster's, the Arilou at home, the Pet's
    /// device talk, the Sun Device's, the last battle.
    /// </summary>
    internal readonly record struct MeetingKinds(bool Fwiffo, int CasterFlags, bool ArilouHome, bool PetDevice,
        bool SunDevice, bool LastBattle);

    /// <summary>
    /// Whether the flagship waits at the closing lines of a talk it
    /// surrendered in: the game over comes once they're heard, so the game
    /// isn't saved (its save kept as it was, as once the flagship is lost).
    /// </summary>
    public bool FlagshipSurrendering => _players.Any(p => p.Ship.Kind == ShipKind.Flagship
        && p.Ship.Meeting is { Step: MeetingStep.Closing } m && (m.Talk?.Segue ?? m.EndedAs) == Segue.Defeat);

    /// <summary>
    /// The meetings' talks going on that would leave something unsettled
    /// if dropped now (<see cref="Comm.Talk.SettlesWhenDropped"/>): a save
    /// has no meeting, so its copy's story is settled as if each were
    /// (<see cref="Comm.Talk.SettleDroppedIn"/>, HostSave.ToJson).
    /// </summary>
    internal List<Comm.Talk> UnfinishedTalksForSave() =>
        _players.Select(p => p.Ship.Meeting?.Talk).Where(t => t is { SettlesWhenDropped: true }).Select(t => t!).ToList();

    /// <summary>The meetings waiting at their closing lines, as a save is to carry their ends (question 13).</summary>
    internal List<ClosingEnd> ClosingEndsForSave()
    {
        var ends = new List<ClosingEnd>();
        foreach (var p in _players)
        {
            // A hypnotised captain's Ur-Quan meeting: its group isn't saved, nor its end (stage 3c item 10, review round 1).
            if (p.Ship.Meeting is not { Step: MeetingStep.Closing } m || m.Hypnosis)
                continue;
            var e = m.Encounter is not null ? MetEncounter(m) : null;
            ends.Add(new ClosingEnd(p.Id, m.Race, m.Ships, m.Talk?.Segue, m.Hailed, WouldFight(m),
                e is null ? null : (e.Race, e.LocX, e.LocY, e.OriginX, e.OriginY, e.Roller), m.Star, m.Group?.GroupId, m.World,
                m.Infinite, m.WorldTalk,
                new MeetingKinds(m.Fwiffo, m.CasterFlags, m.ArilouHome, m.PetDevice, m.SunDevice, m.LastBattle)));
        }
        return ends;
    }

    /// <summary>
    /// A saved copy of the game (question 13): each meeting that waited at
    /// its closing lines ends here as leaving then would end it
    /// (<see cref="AbandonMeeting"/>): its talk's end made (after a peace the
    /// group written back, one-shot, the drone sent off; a surrender or an
    /// instant victory as they go), no battle, a hostile ending's group as
    /// it was. Only for a copy loaded from the save: the live game's meeting
    /// goes on waiting for its player.
    /// </summary>
    internal void MakeClosingEnds(IEnumerable<ClosingEnd> ends, Action<string>? log = null)
    {
        foreach (var end in ends)
        {
            if (end.WouldFight || Find(end.PlayerId) is not { } player)
                continue;   // a hostile ending: the group as it was (question 2)
            HyperEncounter? met = null;
            if (end.Encounter is var (race, x, y, ox, oy, roller))
            {
                met = Encounters?.List.FirstOrDefault(e => e.Race == race && e.LocX == x && e.LocY == y
                                                           && e.OriginX == ox && e.OriginY == oy && e.Roller == roller);
                if (met is null)
                {
                    log?.Invoke($"The save: {end.PlayerId}'s group in hyperspace isn't in it; its meeting's end isn't made");
                    continue;
                }
            }
            IpGroup? group = null;
            if (end.GroupId is int id)
            {
                if (end.Star is not int star || SystemGroups is not { } sg || !sg.Systems.TryGetValue(star, out var d)
                    || (group = d.Groups.FirstOrDefault(g => g.GroupId == id && g.Race == end.Race)) is null)
                {
                    log?.Invoke($"The save: {end.PlayerId}'s group in its system isn't in it; its meeting's end isn't made");
                    continue;
                }
            }
            // The live meeting's own world talk, none for one that wasn't (a device's, Fwiffo's: audit finding F27).
            var worldTalk = end.WorldTalk;
            var k = end.Kinds;
            var m = new Meeting(player, end.Race, Story!.Rules.Races[end.Race], end.Ships, 0)
            {
                Fwiffo = k.Fwiffo,
                CasterFlags = k.CasterFlags,
                ArilouHome = k.ArilouHome,
                PetDevice = k.PetDevice,
                SunDevice = k.SunDevice,
                LastBattle = k.LastBattle,
                Encounter = met,
                Star = end.Star,
                Group = group,
                World = end.World,
                Infinite = end.Infinite,
                WorldTalk = worldTalk,
                ProtectingSaMatra = worldTalk is { SaMatra: true },
                Step = MeetingStep.Closing,
                Hailed = end.Hailed,
                EndedAs = end.EndedAs,
            };
            player.Ship.Meeting = m;
            AfterTalk(m, mayFight: false);
            player.Ship.Meeting = null;
        }
    }

    /// <summary>Closing lines gone through during a pause, held for its end, for tests.</summary>
    internal IReadOnlyList<(string Id, int Meeting)> HeldClosings => _heldClosings;

    // Closing lines gone through during a pause, made as it ends (StepFrame).
    private readonly List<(string Id, int Meeting)> _heldClosings = new();

    // After the talk and its closing lines: its lock let go; hostile (an
    // attack, or a talk ending in battle) and with ships to fight, the
    // battle (BuildBattle, EncounterBattle); else the meeting ends as a talk
    // without a battle does. A story's closing lines kept for the player
    // (_ended), shown already in their window, aren't shown again as the
    // meeting's talk goes. With mayFight false (its player leaving at the
    // closing lines) a battle isn't started: false, the meeting left for
    // its caller to drop, the group as it was.
    private bool AfterTalk(Meeting m, bool mayFight = true)
    {
        ReleaseMeetingLock(m);
        string id = m.Player.Id;
        if (!_storyClosingUntil.TryGetValue(id, out long until) || Frame > until)
            _ended.Remove(id);
        var segue = m.Talk?.Segue ?? m.EndedAs;
        if (segue == Segue.Defeat)
        {
            Surrender(m);
            return true;
        }
        if (segue == Segue.Victory && m.Ships.Count > 0)
        {
            InstantVictory(m);
            return true;
        }
        if (WouldFight(m))
        {
            if (!mayFight)
                return false;
            m.Step = MeetingStep.Battle;
            m.Battle = StartBattle(m);
            return true;
        }
        EndMeeting(m, fought: false);
        return true;
    }

    /// <summary>
    /// A talk ending in instant victory (setSegue (Segue_victory): the
    /// Slylandro probe sent the destruct code, stage 3b-1 item 8):
    /// EncounterBattle as UQM's, whose Battle starts no fight (instantVictory:
    /// the player's side left, the other's none), so UninitEncounter tallies
    /// a battle won: every one of the group's ships destroyed, each paying
    /// the race's bounty (RACE_SHIP_COST / 8) to the answerer, the only one
    /// in it (unless at the Sa-Matra, URQUAN_PROTECTING_SAMATRA the
    /// meeting's own: <see cref="Meeting.ProtectingSaMatra"/>, no victory,
    /// nothing destroyed; no talk there ends so, the Ur-Quan's having no
    /// instant victory). The meeting then ends as after a battle
    /// (RaceCommunication's status 1): in hyperspace the group re-forms with
    /// no ships, and goes,
    /// one-shot as every probe is from its roll; in a system the group is gone, the race's groups
    /// turn on the players (EncounterRace) and the numbers are seeded afresh
    /// (Battle's). comm.c's own clearing of the group for the Slylandro in a
    /// system (status 0) is never reached, as the instant victory's status
    /// is 1 and the probe's talk ends nowhere else in peace.
    /// </summary>
    private void InstantVictory(Meeting m)
    {
        var rules = Story!.Rules;
        bool victory = !m.ProtectingSaMatra;
        m.InstantVictory = true;
        if (victory)
        {
            uint salvage = (uint)(m.Ships.Count * (rules.RaceShips[m.Race].Cost >> 3));
            m.Salvage = salvage;
            var hold = m.Player.Ship.Hold;
            hold.ResourceUnits = (uint)Math.Min(uint.MaxValue, (ulong)hold.ResourceUnits + salvage);
        }
        EndMeeting(m, fought: true, victory ? new List<(int, int)>() : null);
    }

    /// <summary>
    /// The player surrendered (the Ur-Quan's: setSegue (Segue_defeat), the
    /// crew (COUNT)~0). UQM's game is then over (starcon.c leaves its loop);
    /// here, as a ship's crew run out is (stage 4a, decision 7, and decision
    /// 12): the host's flagship surrendering is the game over for everyone,
    /// another ship (a guest's) a wreck where it is, with no crew, for a
    /// friend to revive. The group goes on as after a talk without a battle
    /// (RaceCommunication's status 0: re-forming, one-shot in hyperspace).
    /// A placeholder for the owner (docs/handoff.md: what a guest's
    /// surrender does).
    /// </summary>
    private void Surrender(Meeting m)
    {
        var ship = m.Player.Ship;
        ship.Hold.SetCrew(0);
        ship.Destroyed = true;   // stopped already (the spin's end), and a wreck doesn't fly
        if (ship.Kind == ShipKind.Flagship)
            LoseTheGame(GameLoss.Surrendered);
        EndMeeting(m, fought: false);
    }

    // ---- the end

    /// <summary>
    /// After the battles' frame: a meeting's player back in flight from its
    /// battle (retreated, or the battle over) spins back into hyperspace; a
    /// meeting whose battle is over ends (UninitEncounter: the ships that
    /// died gone, every one on a win, the rest with the crew they had left).
    /// </summary>
    private void AfterMeetingBattles()
    {
        if (GameOver)
            return;   // the world stops (decision 12): no meeting ends after it (audit finding F53)
        foreach (var p in _players)
        {
            if (p.Ship.Meeting is not { Step: MeetingStep.Battle, Battle: { } wb } m)
                continue;
            if (!m.Returned && p.Ship.Battle != wb)
            {
                m.LeftBattleEarly = wb.Outcome is null;
                ReturnToFlight(m);
                if (m.Fwiffo && m.LeftBattleEarly)
                    AfterFwiffo(m);   // back in orbit from his battle: the orbit's start done afresh (stage 3c item 7)
            }
            if (wb.Outcome is not null)
                EndMeeting(m, fought: true);
        }
    }

    // Whether a meeting's ship keeps its velocity through it: a device's talk
    // (the Talking Pet's, the broadcaster's with the Ilwrath or the Chmmr,
    // Fwiffo's at Pluto), which UQM starts as a fake load (devices.c and
    // scan.c set NextActivity's CHECK_LOAD, comm.c's RaceCommunication
    // CurrentActivity's), so starcon.c's loop doesn't zero the flagship's
    // velocity before it or after. Every other meeting's ship is stopped
    // both sides (the Sun Device's Chmmr talk too: no CHECK_LOAD).
    private static bool KeepsVelocity(Meeting m) => m.PetDevice || m.CasterFlags != 0 || m.Fwiffo;

    // starcon.c's loop (ZeroVelocityComponents (&GLOBAL (velocity)), on
    // every pass unless CHECK_LOAD): a meeting's ship stopped as it goes
    // into the meeting and as it comes out, in hyperspace or a system (the
    // meeting's player's own ship only, the owner's decision of 2026-11-30;
    // a battle's start and end stop it too: StartBattle, BackInFlight).
    private static void StopForMeeting(Meeting m)
    {
        if (KeepsVelocity(m))
            return;
        var ship = m.Player.Ship;
        ship.Flight.Velocity.Zero();
        ship.Ip?.Stop();
    }

    // The meeting's player out of it, back in flight where they met the
    // group, stopped (StopForMeeting: starcon.c's ZeroVelocityComponents as
    // its loop comes back from the encounter; but a device's talk's, back
    // as from a loaded game, flying on as it was): in hyperspace spinning
    // back in (hyper_transition; the Pet's talk there at once, as a loaded
    // game's); in a system its element made again with the escape counter
    // (a battle's BackInFlight does that).
    // At the Sa-Matra (endgame item 1), the meeting's player put out from the
    // ring as it comes back into flight after its guard's meeting
    // (GenerateSaMatra_reinitNpcs' GuardEngaged): from a battle, the battle's
    // BackInFlight brought the ship back already, and it comes back again here
    // put out; a player away is put out all the same, so its ship isn't left
    // touching the guard, solid on station at once, as it comes back.
    private void ReturnToFlight(Meeting m)
    {
        m.Returned = true;
        var ship = m.Player.Ship;
        var putOut = GuardPutOut(m);
        if (ship.Destroyed || ship.Battle is not null)
            return;
        // starcon.c's loop as the game comes back from the encounter: the ship stopped (but a device's talk's).
        StopForMeeting(m);
        if (putOut is not null && ship.Ip is { Orbit: null } guarded && (m.Battle is not null || !m.Player.Present)
            && putOut(guarded) is not null)
            guarded.Reenter(putOut);
        if (!m.Player.Present)
            return;
        if (m.Star is null)
        {
            if (ship.SystemStar is null && KeepsVelocity(m))
            {
                // The Pet's talk (comm.c's fake load): hyperspace comes back as a loaded game's, the ship there at
                // once (hyper_transition's CHECK_LOAD), flying on as it was (sis_hyper_preprocess takes GLOBAL
                // (velocity)); its element new (ship.c's spawn_ship: its turn and thrust waits 0), the view on it,
                // the fuel counted afresh (LoadHyperspace).
                var speed = ship.Flight.Velocity;
                ship.Flight.Stop();
                ship.Flight.Velocity = speed;
                ship.Flight.ResetFuelCounters();
                AppearsAsLoaded(m.Player);
                return;
            }
            if (ship.SystemStar is null && Shapes is { } shapes)
            {
                // Its first frame back is this one if the players' flights
                // have been flown already (back from a battle, or a talk that
                // ended as its spin did), else the next.
                ship.AppearFrames = AppearingFrames(ship.Flight.Facing, shapes.HyperFlagship.Count)
                                    - (_playersStepped ? 1 : 0);
            }
            return;
        }
        if (m.Battle is null && ship.Ip is { Orbit: null } ip)
        {
            // BuildBattle's, with ships to build (a world with none: none).
            if (m.Ships.Count > 0)
                ip.EscapeCounter = IpFlight.EscapeFrames;
            ip.Reenter(putOut);
        }
    }

    // SystemGroups.SaMatraPutOut for a meeting's group, as its flight comes back (null for any meeting but one
    // with a group in the Sa-Matra's system, and for one whose battle is over with no ship of the guard left, won
    // or not: UQM's GuardEngaged doesn't count a group gone, though the world returns the ship to flight before
    // the group's written back; review rounds 1 and 2). A player leaving the battle while it goes on is put out
    // then, the guard still there.
    private Func<IpFlight, IpPoint?>? GuardPutOut(Meeting m) =>
        m.Group is { } g && m.Star is int star && SystemGroups is { } sg && Systems is { } systems
        && m.Battle is not { EnemyFleetLeft: { Infinite: false, Ships.Count: 0 } }
        && sg.Systems.TryGetValue(star, out var d) && d.Special == Crateris.Core.Systems.SystemGroups.SaMatra
            ? f => sg.SaMatraPutOut(d, g, Story, systems[star], f.Location, f.ZoomRadius)
            : null;

    // RaceCommunication's end: the group written back with the ships left
    // (a battle's: UninitEncounter's; a talk's: all of them, a Chmmr's none), re-forming, and
    // one-shot if no battle was fought (hyperspace); in a system as the game
    // comes back from it (reinitNpcs), a battle's race turning the race's
    // groups on the players (DoMissions).
    // UninitEncounter's EncounterRace: the race of the fleet's first ship (npc_built_ship_q's head), which at the
    // Sa-Matra needn't be the talk's (the Kohr-Ah's endless fleet in the frenzy, under the Ur-Quan's talk).
    private int FirstShipRace(Meeting m) =>
        Story!.Rules.RaceIndex(Story.Rules.RaceOfShip(m.Ships[0].Ship)?.Race
                               ?? throw new InvalidOperationException($"{m.Ships[0].Ship} is no race's ship"));

    private void EndMeeting(Meeting m, bool fought, List<(int Crew, int Captain)>? instantLeft = null)
    {
        ReleaseMeetingLock(m);
        // comm.c:1539: after a talk with a Chmmr group (not one aborted), ReinitQueue
        // (&npc_built_ship_q): the group is written back with no ships, and goes, with no
        // battle (their talk is at peace from init). Only a group --start-encounter brings
        // meets one (UQM never makes them); their talks at their world have no group.
        bool emptied = !fought && m.RaceId == "CHMMR_SHIP";
        List<(int Crew, int Captain)> left;
        if (instantLeft is not null)
            left = instantLeft;
        else if (fought && m.Battle is { } wb)
        {
            // UninitEncounter: those whose crew ran out are gone (on a win,
            // every one: none is left able to fight), the rest keep theirs.
            left = new();
            for (int i = 0; i < wb.Enemies.Count; ++i)
                if (wb.Enemies[i].Starship.CrewLevel > 0)
                    left.Add((wb.Enemies[i].Starship.CrewLevel, wb.Enemies[i].Starship.CaptainsNameIndex));
        }
        else if (emptied)
            left = new();
        else
            left = m.Ships.Select(s => (s.Crew ?? 0, s.Captain ?? 0)).ToList();
        m.Left = left;
        // UninitEncounter's ships_killed: those it removes (an infinite fleet's never).
        if (fought)
            CountThraddashDead(Story!, m.RaceId, m.Infinite ? 0 : m.Ships.Count - left.Count);
        m.Step = MeetingStep.Done;
        var player = m.Player;
        if (player.Ship.Meeting == m)
            player.Ship.Meeting = null;

        // Whether the group goes through this meeting (the others it had
        // flown at are told so, decision 11), and whom it had flown at.
        bool gone = false;
        IReadOnlyCollection<string> chased = Array.Empty<string>();
        if (m.Encounter is not null)
        {
            if (MetEncounter(m) is { } e)
            {
                chased = e.Chased.ToList();
                e.MeetingPlayer = null;
                e.Ships.Clear();
                e.Ships.AddRange(left.Select(s => s.Crew));
                e.Flags |= HyperEncounter.Reforming;
                if (!fought)
                    e.Flags |= HyperEncounter.OneShot;
                e.Element = null;   // made afresh (AddEncounterElement: re-forming, or gone)
                // Its fate as AddEncounterElement makes it: one-shot (after a
                // talk, or from its roll: the probes) or with no ships, it goes.
                gone = (e.Flags & HyperEncounter.OneShot) != 0 || e.Ships.Count == 0;
            }
        }
        else if (m.Star is int meetingStar && SystemGroups is { } sg && sg.Systems.TryGetValue(meetingStar, out var d))
        {
            if (m.Group is { } g)
            {
                chased = g.Chased.ToList();
                bool fleeing = IsFleeing(g);
                sg.EndMeeting(d, g, fought || emptied ? left : null, fought ? m.Race : -1, Story);
                // Gone: destroyed (none left), or sent off out of the system as the game comes back (the drone,
                // check_probe; the Zoq-Fot-Pik scout after a talk or a battle it survives, the recruited Shofixti).
                gone = (fought || emptied) && left.Count == 0 || !fleeing && IsFleeing(g);
            }
            else if (m.WorldTalk is { SaMatra: true })
            {
                // gensam.c's touch, its game back by EnterPlanetOrbit's LoadSolarSys and ResetSolarSys (no
                // reinitNpcs): after a battle with ships left, UninitEncounter's EncounterRace (the fleet's
                // first ship's race: the Kohr-Ah's endless fleet's in the frenzy) turns that race's guards on
                // the players (DoMissions; the endless fleet's one ship always left); with none left gensam.c's
                // EncounterRace -1 (:215); with no fight BuildBattle's -1, no UninitEncounter setting it.
                bool turned = fought && (m.Infinite || left.Count > 0);
                sg.EndWorldMeeting(d, turned ? FirstShipRace(m) : -1, Story, reinit: false);
            }
            else if (m.WorldTalk is not { PutAside: false })
                sg.EndWorldMeeting(d, fought ? m.Race : -1, Story);   // the race's world's, or a device's

            if (fought)
                d.Random = NewSystemRandom(d.Star);   // Battle seeds TFB_Random afresh
            // ResetSolarSys: with nobody else flying there, every element is
            // made again (InitDisplayList, DoMissions).
            if (!_players.Any(p => p != player && p.Ship.SystemStar == d.Star && p.Present
                                   && p.Ship.Activity is Activity.OuterSystem or Activity.InnerSystem))
                d.Elements = null;
        }
        TellMeetingEnded(m, fought, gone, chased);
        if (!m.Returned)
            ReturnToFlight(m);
        if (m.Fwiffo)
        {
            if (!m.LeftBattleEarly)
                AfterFwiffo(m);   // one who left his battle early was back in orbit as they left (AfterMeetingBattles)
        }
        else if (m.CasterFlags != 0 || m.PetDevice)
            AfterCaster(m);   // a device's talk (the broadcaster's, the Talking Pet's): a ship still in orbit as after Fwiffo's
        else if (m.World is not null)
            AfterWorldTalk(m, m.Infinite || left.Count > 0);
    }

    private static bool IsFleeing(IpGroup g) => (g.Task & ~(IpGroup.IgnoreFlagship | IpGroup.ReformGroup)) == IpGroup.Flee;

    /// <summary>
    /// A player leaving mid-meeting before its battle: the meeting is
    /// dropped as a game aborted in it (RaceCommunication returns without
    /// writing the group back): the group goes on as it was, its lock let
    /// go, and a ship spinning into it stops where the spin took it. At its
    /// closing lines (stage 3b-1 item 11, review round 1) the talk's end is
    /// made all the same, as if they'd been heard, so leaving doesn't undo
    /// what the talk decided: the group written back after a peace
    /// (one-shot, the drone sent off), a surrender or an instant victory as
    /// they'd go; only no battle starts: a hostile ending is dropped as
    /// above, the group going on as it was, as UQM's abort leaves it (the
    /// owner's question 2).
    /// </summary>
    private void AbandonMeeting(Player player)
    {
        if (player.Ship.Meeting is not { } m || m.Step == MeetingStep.Battle)
            return;
        if (m.Step == MeetingStep.Closing && AfterTalk(m, mayFight: false))
            return;
        // A talk left before its end settles what it has done already
        // (CommScript.DroppedUnfinished: the crew sold to the Druuge
        // counted, the others told if the crew's price rises).
        if (m.Talk is { SettlesWhenDropped: true } unfinished)
        {
            unfinished.DropUnfinished();
            TellTalkEffects(player, unfinished);
        }
        ReleaseMeetingLock(m);
        if (m.Step == MeetingStep.Spin && player.Ship.Spin is { } spin)
        {
            player.Ship.Flight.TakePlaceOf(spin);
            player.Ship.Spin = null;
        }
        if (m.Encounter is not null && MetEncounter(m) is { } e)
        {
            e.MeetingPlayer = null;
            if (e.Element is { } el && el.Met == player.Id)
                el.Met = null;
        }
        if (m.Group is { } g)
            g.InMeeting = null;
        // The hypnotised captain's Ur-Quan group is that ship's alone and isn't kept: made afresh beside it as it
        // comes back (StepHypnosis; stage 3c item 10).
        if (m.Encounter is { Hypnosis: true } hypnosis)
            Encounters?.List.Remove(hypnosis);
        m.Step = MeetingStep.Done;
        player.Ship.Meeting = null;
    }

    /// <summary>
    /// Testing (--start-encounter): a group of a race (races.h's number) of
    /// <paramref name="ships"/> ships, each with its race's starting crew,
    /// appears by a player's ship and flies at them: in hyperspace a screen
    /// away to the east, coming in through its vortex, in a sphere of its own
    /// round the player (so it doesn't leave it); in a system in the
    /// player's view, 600 units east, intercepting. It flies whatever
    /// <see cref="EncounterRaces"/> holds (decision 2 drops only the groups
    /// the game's draws make). Throws if the player isn't flying in
    /// hyperspace or a system.
    /// </summary>
    internal string AddEncounterNear(string id, int race, int ships)
    {
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        var rules = Story?.Rules ?? throw new InvalidOperationException("a group needs a story");
        if (ships < 1)
            throw new ArgumentOutOfRangeException(nameof(ships), "a group has a ship at least");
        int crew = rules.RaceShips[race].Crew;
        var ship = player.Ship;
        string name = Meeting.RaceName(rules.Races[race]);
        if (ship.InQuasiSpace && ship.Activity == Activity.Hyperspace)
            throw new InvalidOperationException("the player is in QuasiSpace, where no group comes");
        if (ship.Activity == Activity.Hyperspace && Encounters is { } encounters)
        {
            if (ships > HyperEncounter.MaxShips)
                throw new ArgumentOutOfRangeException(nameof(ships), $"a group in hyperspace has {HyperEncounter.MaxShips} ships at most");
            if (encounters.List.Count >= encounters.Cap)
                throw new InvalidOperationException("hyperspace has as many groups as it holds");
            var f = ship.Flight;
            short x = (short)Math.Min(f.UniverseX + HyperEncounters.ScreenX, Units.MaxXUniverse);
            var e = new HyperEncounter
            {
                Race = race, Roller = id, OriginX = f.UniverseX, OriginY = f.UniverseY, Radius = 2000,
                LocX = x, LocY = f.UniverseY, LogX = Units.UniverseToLogX(x), LogY = Units.UniverseToLogY(f.UniverseY),
                TransitionState = 9,
                Flags = encounters.RolledFlags(Story, race, f.Fuel, ship.UsedBroadcaster),   // a real roll's: the probes one-shot
            };
            for (int i = 0; i < ships; ++i)
                e.Ships.Add(crew);
            encounters.List.Add(e);
            return $"A group of {ships} {name} ship{(ships == 1 ? "" : "s")} comes in by the host in hyperspace";
        }
        if (ship.Activity is not (Activity.OuterSystem or Activity.InnerSystem) || ship.SystemStar is not int star
            || SystemGroups is not { } sg || Systems is null)
            throw new InvalidOperationException("the player isn't flying in hyperspace or a system");
        SyncSystemPlayers();   // the system's draw made, if the player has only just come in
        var d = sg.Systems[star];
        var list = d.Defined is { } special ? sg.Defined[special] : d.RandomGroups ??= new();
        int groupId = list.Count == 0 ? 1 : list.Max(g => g.Id) + 1;
        list.Add(new GroupShips(groupId, race, Enumerable.Repeat(crew, ships)));
        var ip = ship.Ip!;
        d.Groups.Add(new IpGroup
        {
            GroupId = groupId, Race = race, SysLoc = ip.View, Task = IpGroup.OnStation, DestLoc = IpGroup.InterceptPlayer,
            LocX = (short)(ip.Location.X + 600), LocY = ip.Location.Y,
        });
        d.Elements = null;   // made again with it (DoMissions)
        return $"A group of {ships} {name} ship{(ships == 1 ? "" : "s")} appears by the host in the system";
    }

    /// <summary>The meeting a player is in, or null.</summary>
    public Meeting? MeetingOf(string id) => Find(id)?.Ship.Meeting;
}
