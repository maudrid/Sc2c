// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/comm.c: RaceCommunication,
// InitCommunication; src/uqm/encount.c: InitEncounter, DoSelectAction,
// BuildBattle, EncounterBattle, UninitEncounter), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>Where a meeting with a group is (RaceCommunication's order).</summary>
public enum MeetingStep
{
    /// <summary>In hyperspace, the ship spinning into the group it touched (encounter_collision's RANDOM_ENCOUNTER_TRANSITION), still in hyperspace until the spin's last frame.</summary>
    Spin,

    /// <summary>The encounter screen (InitEncounter): the group's ships, Hail or Attack.</summary>
    Encounter,

    /// <summary>The race's talk (HailAlien), under its dialogue lock.</summary>
    Talk,

    /// <summary>
    /// The talk over, its closing lines on the player's communication screen
    /// (the alien's lines after the last reply, the drone's message whole:
    /// DoCommunication's last replay, num_responses 0), the meeting waiting
    /// for that player alone until they've gone through them, under the
    /// race's lock still, before its battle or flight (the owner,
    /// 2026-11-21, question 10; stage 3b-1 item 11).
    /// </summary>
    Closing,

    /// <summary>The battle against the group's ships (EncounterBattle), its marker where they met.</summary>
    Battle,

    /// <summary>Over: the group has re-formed or gone.</summary>
    Done,
}

/// <summary>The encounter screen's choices (DoSelectAction's HAIL and ATTACK).</summary>
public enum EncounterAction
{
    Hail,
    Attack,
}

/// <summary>
/// The encounter screen's entries as a player's cursor goes over them:
/// Hail and Attack (<see cref="EncounterAction"/>), and for the host the
/// game menu (DoSelectAction's ATTACK + 1, GameOptions; the owner,
/// 2026-11-21, question 9), which comes in a later stage as orbit's does.
/// </summary>
public enum EncounterEntry
{
    Hail,
    Attack,
    GameMenu,
}

/// <summary>
/// One player's meeting with a group of alien ships it touched
/// (docs/plans/stage-3b.md, item 5; decision 5: the player it touches
/// meets it alone): in hyperspace the ship's spin into the group, then
/// RaceCommunication's order: the race's talk loaded (its init sets
/// whether it's hostile), the encounter screen if it is (Hail or Attack),
/// the talk (an ordinary one, under the race's dialogue lock), the battle
/// against the group's ships with their crew if the talk ends hostile or
/// the player attacks (at a race's world, its infinite fleet: <see cref="World"/>),
/// and the group written back: re-forming with the
/// ships left (one-shot after a talk without a battle), or gone. The group
/// stays where it met the player meanwhile. Not saved, as talks and battles
/// aren't.
/// </summary>
public sealed class Meeting
{
    internal Meeting(Player player, int race, string raceId, IReadOnlyList<EnemyFleetShip> ships, int firstRound)
    {
        Player = player;
        Race = race;
        RaceId = raceId;
        Ships = ships.ToArray();
        FirstRound = firstRound;
    }

    /// <summary>
    /// The meeting's number in the game (from 1, not saved), which the
    /// encounter screen's choice is sent with (stage 3b-1 item 10), so a
    /// choice meant for one meeting can't choose in the next.
    /// </summary>
    public int Id { get; internal init; }

    /// <summary>The player meeting the group.</summary>
    public Player Player { get; }

    /// <summary>The group's race (races.h's number; the first ship's, which picks the talk).</summary>
    public int Race { get; }

    /// <summary>The group's race by name (data/races.json's).</summary>
    public string RaceId { get; }

    /// <summary>The group's ships as met (npc_built_ship_q): each ship, its crew and captain.</summary>
    public IReadOnlyList<EnemyFleetShip> Ships { get; }

    /// <summary>The hyperspace group met, or null for a system's.</summary>
    public HyperEncounter? Encounter { get; internal init; }

    /// <summary>The system of the group met, or null in hyperspace.</summary>
    public int? Star { get; internal init; }

    /// <summary>The system's group met, or null in hyperspace or at a world.</summary>
    public IpGroup? Group { get; internal init; }

    /// <summary>
    /// The world whose orbit started the meeting (the Ilwrath homeworld:
    /// genilw.c's generateOrbital; every one in GameWorld.TalkWorlds), its
    /// planet and moon, or null for a group met. Its talk knows where it
    /// is (GLOBAL_FLAGS_AND_DATA as the world's generator sets it: bit 7
    /// at a race's own world, bit 6 at its second), and its ships are the
    /// world's: an infinite fleet, a guard of so many, or none.
    /// </summary>
    public (int Planet, int? Moon)? World { get; internal init; }

    /// <summary>
    /// Whether the ships are an infinite fleet (CloneShipFragment's
    /// INFINITE_FLEET: a race's world's), their one ship brought back with
    /// full crew each time it dies.
    /// </summary>
    public bool Infinite { get; internal init; }

    /// <summary>
    /// The battle's planet (BATTLE_PLANET's world, a data_index; in
    /// hyperspace a random type), chosen as the meeting's talk loads, as
    /// BuildBattle loads the gravity well before the encounter screen
    /// draws it: its battle's arena has the same.
    /// </summary>
    public byte BattlePlanet { get; internal set; }

    /// <summary>
    /// In a system (not at a world), the planet the encounter screen names
    /// (GLOBAL_SIS (PlanetName) as generateName sets it: the inner
    /// system's, or the closest in the outer system), or null.
    /// </summary>
    public int? NamedPlanet { get; internal set; }

    public MeetingStep Step { get; internal set; }

    /// <summary>
    /// The frames of the ship's spin into the group still to come, its
    /// last frame (out of hyperspace) among them (hyperspace). Counted in
    /// the spin's own frames, as the spin back in is
    /// (<see cref="PlayerShip.AppearFrames"/>), so a pause doesn't shorten it.
    /// </summary>
    public int SpinFrames { get; internal set; }

    /// <summary>The conversation whose dialogue lock the meeting holds until its talk is over, or null (none, or no locks).</summary>
    public string? Conversation { get; internal set; }

    /// <summary>
    /// The race's talk: every meeting begun has one (a meeting begins only
    /// where its talk can be made since every race's is ported, stage 3b-2
    /// item 11: docs/differences.md row 68); null only for a saved copy's
    /// meeting at its closing lines (<see cref="EndedAs"/>).
    /// </summary>
    public Talk? Talk { get; internal set; }

    /// <summary>Whether the player hailed (from the screen, or at once: the talk's init wasn't hostile).</summary>
    public bool Hailed { get; internal set; }

    /// <summary>
    /// The Melnorme's rescue-only talk (the owner's question 7, stage 3b-2
    /// item 4): met while another player held the Melnorme's lock, by a
    /// stranded player with nothing to trade, the players having met them,
    /// got down to business and not angered them; it takes no lock, and its
    /// talk goes straight to the rescue (<see cref="Comm.Scripts.MelnormeScript.RescueOnly"/>).
    /// </summary>
    public bool RescueOnly { get; internal set; }

    /// <summary>The battle against the group, once the talk ended hostile or the player attacked.</summary>
    public WorldBattle? Battle { get; internal set; }

    /// <summary>
    /// Whether the talk ended in instant victory (setSegue (Segue_victory):
    /// the Slylandro probe's destruct code), no battle fought: the group's
    /// ships destroyed as on a battle won, <see cref="Salvage"/> paid to the
    /// player; at the Sa-Matra (<see cref="ProtectingSaMatra"/>) it wins
    /// nothing (no ship destroyed, no salvage: <see cref="Left"/> holds them all).
    /// </summary>
    public bool InstantVictory { get; internal set; }

    /// <summary>
    /// URQUAN_PROTECTING_SAMATRA, the meeting's own (the endgame plan's item
    /// 2; docs/differences.md row 36): set for the Sa-Matra's touch
    /// (gensam.c's generateOrbital), so a battle won there pays nothing and
    /// shows no tally (UninitEncounter's VictoryState 0), and an instant
    /// victory there wins nothing, while every other player's battle and
    /// talk meanwhile pays as ever.
    /// </summary>
    public bool ProtectingSaMatra { get; internal set; }

    /// <summary>The resource units an instant victory paid the player (UninitEncounter's bounty for each ship).</summary>
    public uint Salvage { get; internal set; }

    /// <summary>
    /// The ships left once it's over (UninitEncounter's npc_built_ship_q):
    /// each ship's crew and captain, in the group's order; all of them after a
    /// talk without a battle, none after a battle won.
    /// </summary>
    public IReadOnlyList<(int Crew, int Captain)>? Left { get; internal set; }

    // The player's ship back in flight from the meeting (after its battle, or as it ended).
    internal bool Returned;

    // The player out of the meeting's battle before it ended (a retreat while others fought on).
    internal bool LeftBattleEarly;

    // The world's entry whose orbit started the meeting (GameWorld.TalkWorlds), or null for a group met.
    internal TalkWorld? WorldTalk;

    /// <summary>
    /// Whether this is Fwiffo's meeting (stage 3c item 7): his one ship, met
    /// in orbit after a lander came back aboard while FOUND_PLUTO_SPATHI was
    /// 1, with no group in the system (its groups put aside, none standing
    /// down); the ship stays in orbit through it.
    /// </summary>
    public bool Fwiffo { get; internal init; }

    /// <summary>
    /// A broadcaster's talk with the Ilwrath (stage 3c item 8) or the
    /// shielded Chmmr (item 11): its GLOBAL_FLAGS_AND_DATA (bit 4 the
    /// Ilwrath's home system's "gods", bit 5 a ship of theirs in the system,
    /// bit 7 the Chmmr's world), 0 for any other meeting. No group and no
    /// ships: no battle follows; a ship in orbit stays in orbit through it.
    /// </summary>
    public int CasterFlags { get; internal init; }

    /// <summary>
    /// Whether this is the Arilou's talk at their homeworld in QuasiSpace
    /// (stage 3c item 9: InterplanetaryTransition's START_ENCOUNTER there,
    /// RaceCommunication's ARILOU_CONVERSATION with no ships): a meeting with
    /// no group and no ships, under the Arilou's lock, in QuasiSpace.
    /// </summary>
    public bool ArilouHome { get; internal init; }

    /// <summary>
    /// Whether this is the Talking Pet's talk as a device used (stage 3c item
    /// 10: devices.c's TALKING_PET_DEVICE, comm.c's fake load with
    /// GLOBAL_FLAGS_AND_DATA 0): a meeting with no group and no ships, under
    /// the Umgah's lock, where the user's ship is; a ship in orbit stays in
    /// orbit through it.
    /// </summary>
    public bool PetDevice { get; internal init; }

    /// <summary>
    /// Whether this is a hypnotised captain's meeting with the Ur-Quan
    /// (stage 3c item 10: ZapToUrquanEncounter's group, made beside the ship
    /// in hyperspace): its group (<see cref="Encounter"/>) is that ship's
    /// alone and isn't saved.
    /// </summary>
    public bool Hypnosis { get; internal init; }

    /// <summary>
    /// Whether this is the Chmmr's talk as the Sun Device frees them (stage
    /// 3c item 11: devices.c's SUN_EFFICIENCY_DEVICE in orbit of their world,
    /// CHMMR_EMERGING set, RaceCommunication with their one ship, which
    /// comm.c empties after the talk): a meeting with no group and no ships,
    /// under the Chmmr's lock, the ship out of orbit by their world (the
    /// orbit not saved: UQM's comes back by the world).
    /// </summary>
    public bool SunDevice { get; internal init; }

    /// <summary>
    /// Whether this is the last battle's encounter screen (the endgame
    /// plan's item 5: comm.c's RaceCommunication in IN_LAST_BATTLE, the
    /// Sa-Matra cloned, the pep talk's hostile init showing InitEncounter):
    /// the host's, with the Sa-Matra alone (<see cref="SaMatraRace"/>), no
    /// group, no talk of its own and no lock; either choice hails
    /// (DoSelectAction), bringing the Talking Pet's pep talk
    /// (<see cref="GameWorld.LastBattle"/>). The world runs on meanwhile:
    /// it's outside the story pauses.
    /// </summary>
    public bool LastBattle { get; internal init; }

    /// <summary>The last battle's encounter screen's race (races.h's SAMATRA_SHIP, the drone's number): <see cref="LastBattle"/>.</summary>
    public const string SaMatraRace = "SAMATRA_SHIP";

    /// <summary>Whether the meeting has no group of the system's (Fwiffo's, a device's) or of hyperspace's (the Arilou at home, the Pet's): none stands down for it.</summary>
    internal bool NoGroup => Fwiffo || CasterFlags != 0 || ArilouHome || PetDevice || SunDevice || LastBattle;

    // How a saved copy's stand-in for a meeting at its closing lines ended its talk (no Talk there: question 13).
    internal Segue? EndedAs;

    /// <summary>How many sets of replies the game's talks offered before this meeting's talk.</summary>
    public int FirstRound { get; }

    /// <summary>
    /// The set of replies offered now: a round names one set of replies in
    /// the whole game (the game's one counter numbers every set in every
    /// talk, stage 3b-1 item 10, so a story's and a meeting's running side
    /// by side never share one); <see cref="FirstRound"/> before any.
    /// </summary>
    public int Round => Talk is { Offers: > 0 } t ? t.RoundOf(t.Offers - 1, FirstRound) : FirstRound;

    /// <summary>A race's name for the players' notices.</summary>
    public static string RaceName(string race) => race switch
    {
        "URQUAN_SHIP" or "URQUAN_DRONE_SHIP" => "Ur-Quan",
        "BLACK_URQUAN_SHIP" => "Kohr-Ah",
        "ZOQFOTPIK_SHIP" => "Zoq-Fot-Pik",
        "YEHAT_REBEL_SHIP" => "Yehat",
        "HUMAN_SHIP" => "Earthlings",
        SaMatraRace => "Sa-Matra",
        _ => race.EndsWith("_SHIP", StringComparison.Ordinal)
            ? race[0] + race[1..^5].ToLowerInvariant()
            : race,
    };
}
