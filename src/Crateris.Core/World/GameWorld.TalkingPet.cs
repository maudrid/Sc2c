// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/generate/genpet.c:
// GenerateTalkingPet_generateOrbital, ZapToUrquanEncounter;
// src/uqm/planets/devices.c: TALKING_PET_DEVICE; src/uqm/comm.c:
// RaceCommunication's fake load, InitCommunication;
// src/uqm/comm/urquan/urquanc.c: post_urquan_enc), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Hyperspace;
using Crateris.Core.Story;
using Crateris.Core.Uqm;

namespace Crateris.Core.World;

/// <summary>
/// The Talking Pet's world (the stage 3c plan's item 10; its question 10):
/// genpet.c's whole at the Umgah's world (the table's entries in
/// <see cref="TalkWorlds"/>, <see cref="Story.PetsWorld"/>): the Umgah's
/// talk, the zombies' with the Pet, the Pet's deal once they're beaten or
/// the Umgah are gone, and the world orbited once the Pet is taken and the
/// Umgah are gone (their ruins). The hypnosis: PLAYER_HYPNOTIZED is each
/// ship's own (<see cref="PlayerShip.Hypnotized"/>), set by the Pet's talk
/// on its answerer; what follows is that ship's own journey (the owner's
/// decision of 2026-11-29, <see cref="HypnosisJourney"/>): its player's
/// screen fades to black, then the ship is gone from everyone else's for 5
/// game days (<see cref="HypnosisJourney.Days"/>) on the shared clock, which runs on for everyone, its player
/// reading the captain's log; then it's put at the Ur-Quan at (5288, 4892)
/// and charged the fuel for the way (topped up to a random 5 to 9 units
/// under 5). The Ur-Quan's group is that ship's alone, made beside it once
/// it's free in hyperspace (the journey over, or as it comes back: the
/// group isn't saved), meeting it under the Ur-Quan's lock or waiting for
/// it; their talk clears the field. The Pet used as a device: its talk, a
/// meeting with no group and no ships under the Umgah's lock, "a ship to
/// compel" by the groups near its user.
/// </summary>
public sealed partial class GameWorld
{
    /// <summary>
    /// Whether the story lets the Umgah's world be orbited now (genpet.c's
    /// test failing: the Pet taken, the Umgah gone and not its zombies;
    /// <see cref="PetsWorld.Start"/> asked without tracking a sphere), as
    /// each ship's system flight asks it (<see cref="Systems.IpFlight.PetsWorldOpen"/>).
    /// </summary>
    internal Func<bool> PetsWorldOpenNow => () =>
        Story is { } story && PetsWorld.Start(story.Get, () => story.WouldTrackSphere("UMGAH_SHIP")) == PetsWorldStart.Orbit;

    // The Pet's talk (TALKING_PET_CONVERSATION, the Umgah's lock's) with the answerer's ship, for a device used;
    // null while its script isn't ported.
    private Talk? PetTalk(Player player, uint seed) =>
        PetScriptPorted() ? ConversationTalk(player, PetConversation, seed, 0) : null;

    private const string PetConversation = "TALKING_PET_CONVERSATION";

    private bool PetScriptPorted() =>
        TalkLibrary is { } library && Story is { } story && DialogueLocks is not null
        && TalkLibrary.Ported.Contains(TalkLibrary.ScriptFor(library.Scripts, PetConversation, story, 0));

    // ---- genpet.c's code after its talks

    /// <summary>
    /// After the Umgah's or the zombies' talk and its battle at their world
    /// (genpet.c:117-137, <see cref="PetsWorld.After"/>): a hypnotised
    /// captain (the meeting's ship's PLAYER_HYPNOTIZED) sets off on its
    /// journey to the Ur-Quan (<see cref="StartJourney"/>), whether or not
    /// its player is still here (one leaving at the talk's closing lines, or
    /// a saved copy's: its fade done at once); else, with the player
    /// here and its ship by the world and free, the Pet's deal once its
    /// zombies have no ship left or the Umgah are gone; else nothing.
    /// </summary>
    private void AfterPetsWorld(Meeting m, bool survivors)
    {
        var player = m.Player;
        var ship = player.Ship;
        if (Story is not { } story || m.Star is not int star || m.World is not var (planet, moon))
            return;
        int Get(string field) => field == "PLAYER_HYPNOTIZED" ? (ship.Hypnotized ? 1 : 0) : story.Get(field);
        var after = PetsWorld.After(Get, survivors, () => story.StartSphereTracking("UMGAH_SHIP"));
        if (after == PetsWorldAfter.Zap)
        {
            if (ship.SystemStar == star && FreeToJump(ship))
                StartJourney(player);
            return;
        }
        if (after != PetsWorldAfter.PetTalk || m.LeftBattleEarly || !player.Present || ship.Destroyed
            || ship is not { Meeting: null, Visit: null, Battle: null } || ship.SystemStar != star || ship.Ip is not { Orbit: null })
            return;
        // The Pet's talk with no ships there, the ship still by the world, under the Umgah's lock: while another
        // player holds it (they met the zombies meanwhile), the deal waits for this player (StepPetDeal; review
        // round 1), as Fwiffo's talk waits; each player's in the order owed (review round 2).
        _petDeals.RemoveAll(d => d.Player == player.Id);
        _petDeals.Add((player.Id, star, planet, moon));
        StepPetDeal();
    }

    // The Pet's deals owed to players whose zombies' battle ended while another held the Umgah's lock (not saved),
    // in the order owed: each its player, and the world.
    private readonly List<(string Player, int Star, int Planet, int? Moon)> _petDeals = new();

    /// <summary>The players the Pet's deal waits for, in order (for tests).</summary>
    internal IReadOnlyList<string> PetDealsFor => _petDeals.Select(d => d.Player).ToList();

    /// <summary>
    /// The Pet's deals owed after their zombies were beaten (or with the
    /// Umgah gone), each frame, in the order owed: each is dropped if its
    /// player has gone, its ship is a wreck or has left the system, or the
    /// world no longer guards the Pet (genpet.c's test asked now: the Umgah
    /// neither its zombies nor gone, or the Pet taken and the Umgah gone and
    /// not its zombies: another player's deal took it; review round 2);
    /// the first whose ship is free in that system out of orbit (no meeting,
    /// visit, battle, entry or lander) while nobody else holds the Umgah's
    /// lock begins: the Pet's talk with no ships there (genpet.c:126-131),
    /// the others waiting on (each player told who's talking, once). A
    /// player whose ship sets off on the hypnosis's journey is no longer here
    /// for theirs (<see cref="Player.InWorld"/>): it's dropped.
    /// </summary>
    private void StepPetDeal()
    {
        if (_petDeals.Count == 0 || Story is not { } story)
            return;
        var start = PetsWorld.Start(story.Get, () => story.WouldTrackSphere("UMGAH_SHIP"));
        bool guarded = start is PetsWorldStart.Zombies or PetsWorldStart.None;
        _petDeals.RemoveAll(d => !guarded || Find(d.Player) is not { InWorld: true, Ship.Destroyed: false } p || p.Ship.SystemStar != d.Star);
        foreach (var (id, star, planet, moon) in _petDeals.ToList())
        {
            var player = Find(id)!;
            var ship = player.Ship;
            if (ship is not { Meeting: null, Visit: null, Battle: null, Entry: null, Lander: null, Hold.LanderOut: null }
                || ship.Ip is not { Orbit: null } || StoryPaused)
                continue;
            if (TalkHolder(PetConversation) is { } holder && holder != id)
            {
                TellWhoIsTalking(player, PetConversation, story.Rules.RaceIndex("UMGAH_SHIP"));
                continue;
            }
            _petDeals.RemoveAll(d => d.Player == id);
            MeetAtWorld(player, star, (planet, moon), PetsAlone);
            return;   // one at a time: the lock is its now
        }
    }

    // A ship the jump can take from its system: not a wreck, in no meeting, visit, battle or entry, its lander aboard.
    private static bool FreeToJump(PlayerShip ship) =>
        !ship.Destroyed && ship is { Meeting: null, Visit: null, Battle: null, Entry: null, Lander: null, Hold.LanderOut: null }
        && ship.Ip is not null;

    /// <summary>
    /// ZapToUrquanEncounter's start, the hypnotised ship's own (the owner's
    /// decision of 2026-11-29): its journey begins (<see cref="HypnosisJourney"/>)
    /// with its player's fade to black (FadeAllToBlack, two seconds of world
    /// frames), the ship stopped where it is and out of the world from now
    /// (<see cref="Player.InWorld"/>); for a player away (one who left at the
    /// talk's closing lines, or a saved copy's) the fade is done at once.
    /// Nobody else's screen fades and the clock runs on.
    /// </summary>
    private void StartJourney(Player player)
    {
        var ship = player.Ship;
        if (ship.SystemStar is not int star || !FreeToJump(ship) || ship.Journey is not null)
            return;
        ship.Ip!.Stop();
        ship.Flight.Stop();
        ship.Journey = new HypnosisJourney(star, TimeSkip.FadeFrames);
        _journeyNews.Add((Frame, player.Id, JourneyNews.Began));
        if (!player.Present)
            LeaveForJourney(player);
    }

    // The journey's fade done: the ship out of its system, where it waits unseen (its hyperspace place the star's),
    // gone from every other player's screens; its days counted from the clock's now (day 0 of the log).
    private void LeaveForJourney(Player player)
    {
        var ship = player.Ship;
        var placeBefore = PlaceOf(ship);
        ship.Journey!.EndFade(Clock);
        ship.Ip = null;
        ship.SystemStar = null;
        ship.Discovery = null;
        ship.Flight.Stop();
        // On the star's place in hyperspace with it the star just left, as a ship flying out of its system is
        // (SystemTransition.Leave), so nothing copying its place falls back in (review round 1).
        ship.Flight.StarJustLeft = ship.Journey.From;
        ship.ArilouSpaceSide = 0;
        // An away player's devices, left where the ship was (a save's copy loading it away, its closing then
        // starting the journey), go where it waits now, as a player leaving mid-fade leaves them (audit finding F26).
        if (!player.Present)
            foreach (var c in _containers.Where(c => c.Owner == player.Id && c.Place == placeBefore))
            {
                c.Place = PlaceOf(ship);
                _seenOutOfContainer.RemoveWhere(t => t.Container == c.Id);
            }
        _journeyNews.Add((Frame, player.Id, JourneyNews.Gone));
    }

    /// <summary>
    /// ZapToUrquanEncounter's end, once the journey's days have passed on
    /// the clock (its player here or away): the ship put in hyperspace at
    /// the Ur-Quan's place (5288, 4892), stopped, its fuel for the way from
    /// the star it left charged and, under 5 units, topped up to a random 5
    /// to 9 (<see cref="PetsWorld.Fuel"/>, as UQM charges after the days),
    /// back in the world as a loaded game's ship. The Ur-Quan's group then
    /// meets it while its player is here (<see cref="StepHypnosis"/>, the
    /// same frame), or as they come back.
    /// </summary>
    private void EndJourney(Player player)
    {
        var ship = player.Ship;
        var journey = ship.Journey!;
        if (Systems is { } systems && journey.From >= 0 && journey.From < systems.Map.Stars.Count)
        {
            var s = systems.Map.Stars[journey.From];
            uint seed = unchecked((uint)Frame * 2_654_435_761u + 0x5A50u);
            foreach (char ch in player.Id)
                seed = unchecked(seed * 31 + ch);
            var random = new TfbRandom(seed);
            (ship.Flight.Fuel, _, _) = PetsWorld.Fuel(s.X, s.Y, ship.Flight.Fuel, ship.Flight.FuelCapacity, random.Next);
        }
        uint fuel = ship.Flight.Fuel;
        ship.Journey = null;
        ship.Flight.PlaceAtUniverse(PetsWorld.UrquanX, PetsWorld.UrquanY);
        ship.Flight.Stop();
        ship.Flight.StarJustLeft = null;
        ship.Flight.ResetFuelCounters();
        ship.Flight.Fuel = fuel;
        ship.ArilouSpaceSide = 0;
        AppearsAsLoaded(player);
        _journeyNews.Add((Frame, player.Id, JourneyNews.Ended));
        if (!player.IsHost)
            return;
        // The new guests who joined meanwhile, aboard the flagship (the owner's decision of 2026-11-29): each
        // undocks beside it here, as a first join's escort undocks at the host's place (their player shown the
        // undocking scene), here or away.
        foreach (var p in _players.Where(p => p.Ship.Aboard))
        {
            var f = p.Ship.Flight;
            p.Ship.Aboard = false;
            f.LogX = ship.Flight.LogX;
            f.LogY = ship.Flight.LogY;
            f.Facing = ship.Flight.Facing;
            f.Stop();
            f.StarJustLeft = ship.Flight.StarJustLeft;
            f.ResetFuelCounters();
            p.Ship.ArilouSpaceSide = 0;
            AppearsAsLoaded(p);
            _journeyNews.Add((Frame, p.Id, JourneyNews.Undocked));
        }
    }

    /// <summary>What happened to a journey, for the host's log.</summary>
    internal enum JourneyNews
    {
        /// <summary>The captain hypnotised: their screen fading, the ship stopped.</summary>
        Began,

        /// <summary>The fade done: the ship gone from every other screen.</summary>
        Gone,

        /// <summary>The journey's days passed: the ship at the Ur-Quan, charged.</summary>
        Ended,

        /// <summary>A new guest's escort, aboard the hypnotised host's flagship, undocked beside it at the Ur-Quan.</summary>
        Undocked,
    }

    private readonly List<(long Frame, string Player, JourneyNews News)> _journeyNews = new();

    /// <summary>The journeys' news since last asked (the host's log and tests): the frame, whose ship and what.</summary>
    internal IReadOnlyList<(long Frame, string Player, JourneyNews News)> TakeJourneyNews()
    {
        var news = _journeyNews.ToList();
        _journeyNews.Clear();
        return news;
    }

    /// <summary>
    /// How many of the captain's log's entries a player is shown: null when
    /// their ship is on no journey, 0 during its fade, else those whose day
    /// the clock has reached (the client's log screen, <see cref="CaptainsLog"/>);
    /// a new guest aboard the hypnotised host's flagship is shown the host's.
    /// </summary>
    public int? JourneyEntries(string id) =>
        Find(id)?.Ship is not { } ship ? null
        : ship.Journey is { } j ? j.Entries(Clock)
        : ship.Aboard ? Host.Ship.Journey?.Entries(Clock) ?? 0   // a new guest aboard: the host's log
        : null;

    // The journeys going on, each frame the world runs (not during a pause): each fade a frame on (done at once for
    // a player away), and each journey whose days have passed ended.
    private void StepJourneys()
    {
        foreach (var p in _players)
        {
            if (p.Ship.Journey is not { } journey)
                continue;
            if (!journey.Faded)
            {
                if (!p.Present || journey.FadeFrame(Clock))
                    LeaveForJourney(p);
                continue;
            }
            if (journey.Over(Clock))
                EndJourney(p);
        }
    }

    // ---- the Ur-Quan's meeting

    /// <summary>
    /// Each frame after the surfaces: the Pet's deals waiting, the journeys
    /// going on (<see cref="StepJourneys"/>); then each hypnotised captain
    /// here whose ship is free in hyperspace (in the world, not on its
    /// journey; not QuasiSpace; no meeting, visit, battle, entry or spin,
    /// not spinning back in, not a wreck) meets
    /// the Ur-Quan: their group made beside the ship (ZapToUrquanEncounter's:
    /// one ship of theirs, one-shot, at the ship's place, their sphere's
    /// centre and strength as rolled), under their lock, the ship stopped;
    /// while another player holds the lock, it waits (told who's talking,
    /// once). The group is the ship's alone: not saved, and gone if the
    /// meeting is dropped; a ship coming back hypnotised (its player leaving
    /// after the journey's end, or a save made before the meeting loaded)
    /// meets one made afresh (the plan's question 10).
    /// </summary>
    private void StepHypnosis()
    {
        StepPetDeal();
        if (StoryPaused || GameOver || Story is null)
            return;
        StepJourneys();
        foreach (var p in _players)
        {
            var ship = p.Ship;
            if (!p.InWorld || !ship.Hypnotized || ship.Destroyed || ship.Activity != Activity.Hyperspace || ship.InQuasiSpace
                || ship.Meeting is not null || ship.Visit is not null || ship.Battle is not null || ship.Entry is not null
                || ship.Spin is not null || ship.AppearFrames > 0)
                continue;
            MeetTheUrquanHypnotised(p);
        }
    }

    // The hypnotised captain's meeting with the Ur-Quan (ZapToUrquanEncounter's encounter, comm.c's
    // URQUAN_CONVERSATION with the answerer's PLAYER_HYPNOTIZED: urquanc.c's hypnosis branch).
    private void MeetTheUrquanHypnotised(Player player)
    {
        var rules = Story!.Rules;
        int race = rules.RaceIndex("URQUAN_SHIP");
        if (!HasTalk(race) || Encounters is not { } encounters)
            return;
        string? conversation = ConversationOf(race);
        if (conversation is not null && !DialogueLocks!.TryTake(conversation, player.Id, out _))
        {
            TellWhoIsTalking(player, conversation, race);
            return;
        }
        var ship = player.Ship;
        var f = ship.Flight;
        var fleet = Story.Fleet("URQUAN_SHIP");
        // AllocEncounter, or with encounter_q full its head reused (one no other player is meeting).
        if (encounters.List.Count >= encounters.Cap && encounters.List.FirstOrDefault(e => e.MeetingPlayer is null) is { } reused)
            encounters.List.Remove(reused);
        var met = new HyperEncounter
        {
            Race = race, Flags = HyperEncounter.OneShot, Roller = player.Id, Hypnosis = true,
            OriginX = (short)fleet.LocX, OriginY = (short)fleet.LocY, Radius = (ushort)fleet.ActualStrength,
            LocX = f.UniverseX, LocY = f.UniverseY, LogX = f.LogX, LogY = f.LogY,
            MeetingPlayer = player.Id,
        };
        int crew = rules.RaceShips[race].Crew;
        met.Ships.Add(crew);
        encounters.List.Insert(0, met);   // InsertEncounter at the head
        HyperspaceMeetings.Add((Frame, player.Id, race));
        f.Stop();
        var m = new Meeting(player, race, rules.Races[race], FleetShips(race, new[] { (crew, (int?)null) }), NextRound())
        {
            Id = ++_meetingIds,
            Encounter = met,
            Conversation = conversation,
            Hypnosis = true,
        };
        ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        BeginTalk(m);
    }

    // ---- the Pet used as a device

    /// <summary>
    /// The Talking Pet used from the Devices list (devices.c's
    /// TALKING_PET_DEVICE, comm.c's fake load with GLOBAL_FLAGS_AND_DATA 0):
    /// its talk, a meeting with no group and no ships where the user's ship
    /// is (in hyperspace or QuasiSpace, a system's flight, or orbit, where
    /// it stays), under the Umgah's lock (the plan's co-op rules), the
    /// system's groups put aside for it and none standing down. Its writes
    /// (SHIP_TO_COMPEL with a group near, READY_TO_CONFUSE_URQUAN at the
    /// Sa-Matra) are made once it begins: Used; Talking (nothing begun, the
    /// user told who holds it) while another player talks to the Umgah;
    /// Failed (nothing begun) without the content's talk.
    /// </summary>
    private DeviceOutcome MeetPetByDevice(Player player, Dictionary<string, int> writes)
    {
        var rules = Story!.Rules;
        int race = rules.RaceIndex("UMGAH_SHIP");
        if (!PetScriptPorted())
            return DeviceOutcome.Failed;
        if (!DialogueLocks!.TryTake(PetConversation, player.Id, out _))
        {
            TellWhoIsTalking(player, PetConversation, race);
            return DeviceOutcome.Talking;
        }
        // SHIP_TO_COMPEL written each use, 1 or 0 (UQM's last talk's way out cleared it; review round 1).
        Story.Set("SHIP_TO_COMPEL", writes.GetValueOrDefault("SHIP_TO_COMPEL"));
        foreach (var (field, value) in writes)
            if (field is not ("GLOBAL_FLAGS_AND_DATA" or "SHIP_TO_COMPEL"))
                Story.Set(field, value);
        var ship = player.Ship;
        if (ship.SystemStar is int star && SystemGroups is { } sg && sg.Systems.TryGetValue(star, out var d))
            sg.StartWorldMeeting(d, -1);
        // The ship keeps its velocity through the talk, in hyperspace too (comm.c's fake load: starcon.c's loop
        // doesn't zero it; GameWorld.KeepsVelocity), and is back as a loaded game's after it (ReturnToFlight).
        var world = ship.OrbitedWorld;
        var m = new Meeting(player, race, rules.Races[race], Array.Empty<EnemyFleetShip>(), NextRound())
        {
            Id = ++_meetingIds,
            Star = ship.SystemStar,
            World = world is { } w ? (w.Planet, w.Moon) : null,
            Conversation = PetConversation,
            PetDevice = true,
        };
        ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        BeginTalk(m);
        return DeviceOutcome.Used;
    }

    /// <summary>
    /// "A ship to compel" (devices.c: SHIP_TO_COMPEL): whether a group is
    /// near the Pet's user (the plan's question 10): in hyperspace a group
    /// within its span (hyper.c's XOFFS, YOFFS: the encounters UQM's queue
    /// would hold round its one ship); in a system, any of the system's
    /// groups (ip_group_q's head, <see cref="DevicePlace.FirstGroupRace"/>).
    /// None in QuasiSpace, where no group is made.
    /// </summary>
    private bool GroupNear(Player player)
    {
        var ship = player.Ship;
        if (ship.SystemStar is not null || ship.InQuasiSpace || Encounters is not { } encounters)
            return false;
        var f = ship.Flight;
        return encounters.List.Any(e => HyperEncounters.InSpan(e, f.UniverseX, f.UniverseY));
    }
}
