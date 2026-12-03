// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/planets/generate/gen*.c: each
// generator's generateOrbital; src/uqm/comm.c: InitCommunication;
// src/uqm/encount.c: BuildBattle, UninitEncounter; src/uqm/build.c:
// EscortFeasibilityStudy), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Story;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>
/// A world whose orbit starts a race's talk instead (a generator's
/// generateOrbital calling InitCommunication: stage 3b-1 item 7, the
/// stage 3b-2 plan's item 1): the special system, the planet and the moon
/// (matchWorld's), the race whose ships are there and whose lock the talk
/// takes, and GLOBAL_FLAGS_AND_DATA as the generator sets it for the talk
/// (1 &lt;&lt; 7 at a race's own world, 1 &lt;&lt; 6 at its second one,
/// 0 where it sets none). <see cref="Generator"/> names the C function.
/// </summary>
internal sealed record TalkWorld(string Special, int Planet, int? Moon, string Race, int GlobalFlags, string Generator)
{
    /// <summary>CloneShipFragment's INFINITE_FLEET: <see cref="Fleet"/>'s answer for an infinite fleet.</summary>
    public const int InfiniteFleet = -1;

    /// <summary>
    /// The conversation the talk starts (InitCommunication's), where it isn't
    /// the race's own met in space (races.h's RACE_COMMUNICATION): the
    /// Slylandro at home's SLYLANDRO_HOME_CONVERSATION, the Syreen's (who
    /// have none in space). Null: the race's own.
    /// </summary>
    public string? Conversation { get; init; }

    /// <summary>
    /// Whether the world is this entry's at all now: the generator's first
    /// test beyond matchWorld (the Taalo protector not yet taken, the bomb
    /// not yet taken, the Chmmr not yet unleashed). Null: always.
    /// </summary>
    public Func<StoryState, bool>? Matches { get; init; }

    /// <summary>
    /// The generator's test that starts the talk, in the generator's own
    /// order: the story's conditions and StartSphereTracking (the race
    /// lives), given as the second argument, so its tracking happens where
    /// UQM's does. By default the race living.
    /// </summary>
    public Func<StoryState, Func<bool>, bool> Guarded { get; init; } = (_, lives) => lives();

    /// <summary>
    /// The ships there (npc_built_ship_q as the generator clones them):
    /// <see cref="InfiniteFleet"/>, a guard of so many ships each with its
    /// race's starting crew (CloneShipFragment with crew_level 0), or 0 for
    /// none (the Slylandro at home, the Syreen's starbase: no ship cloned).
    /// </summary>
    public Func<StoryState, int> Fleet { get; init; } = _ => InfiniteFleet;

    /// <summary>Whether the race's groups in the system stand down for the talk (NotifyOthers IPNL_ALL_CLEAR).</summary>
    public bool StandDown { get; init; } = true;

    /// <summary>Whether the system's groups are put aside for the talk (PutGroupInfo GROUP_SAVE_IP, GetGroupInfo GROUP_LOAD_IP after).</summary>
    public bool PutAside { get; init; } = true;

    /// <summary>
    /// After the talk (and its battle), whether the ship stays out of orbit
    /// (generateOrbital returning at once), given whether any of the ships
    /// are left (GetHeadLink (&amp;npc_built_ship_q): an infinite fleet's
    /// always). Null: always (the generator returns whatever happened).
    /// Else the generator falls through to the orbit, setting
    /// <see cref="Unguarded"/>.
    /// </summary>
    public Func<StoryState, bool, bool>? Stays { get; init; }

    /// <summary>The story flag the generator sets as it falls through to the orbit (TAALO_UNPROTECTED, SUN_DEVICE_UNGUARDED, BOMB_UNPROTECTED), or null.</summary>
    public string? Unguarded { get; init; }

    /// <summary>
    /// The race whose sphere the generator's test tracks (StartSphereTracking,
    /// the <c>lives</c> given to <see cref="Guarded"/>), where it isn't the
    /// talk's: genzoq.c tracks the Zoq-Fot-Pik's before the Kohr-Ah's ship
    /// talks. Null: the talk's race.
    /// </summary>
    public string? TrackedRace { get; init; }

    /// <summary>
    /// The talk the generator goes on to when the ship doesn't stay out of
    /// orbit (<see cref="Stays"/> false): genzoq.c's Zoq-Fot-Pik's, once the
    /// Kohr-Ah's ship at their world is destroyed. Null: the orbit.
    /// </summary>
    public TalkWorld? Then { get; init; }

    /// <summary>
    /// The story's record that this guard is gone, where UQM keeps no story
    /// field for it (<see cref="StoryState.GuardRecords"/>): the Kohr-Ah's
    /// ship at the Zoq-Fot-Pik's world, which UQM's one player always
    /// destroys in their orbit, its <see cref="Then"/> following at once.
    /// Once it's destroyed, whoever destroyed it (the meeting's player, or
    /// another in its battle after they left), it's recorded gone; while
    /// the record stands, an orbit that passes the entry's test starts
    /// <see cref="Then"/>'s talk instead, so the rescue comes even when
    /// <see cref="Then"/> couldn't follow at once (its lock held, the
    /// meeting's player out of the battle or wrecked), and their death event
    /// spares them. The record goes as soon as ZOQFOT_DISTRESS isn't 1 (the
    /// rescue's thanks set it 0, whatever else sets it). Null: none.
    /// </summary>
    public string? GoneRecord { get; init; }

    /// <summary>
    /// Whether <see cref="Unguarded"/> is set too when the world is orbited
    /// with no talk while it's this entry's (genorz.c sets TAALO_UNPROTECTED
    /// after its whole test, the Orz extinct included).
    /// </summary>
    public bool UnguardedWhenOrbited { get; init; }

    /// <summary>
    /// Whether genpet.c's code after the talk follows it (stage 3c item 10,
    /// <see cref="Story.PetsWorld.After"/>): the journey to the Ur-Quan for
    /// a hypnotised captain's ship, or the Pet's deal once its zombies are beaten or
    /// the Umgah are gone (GameWorld.AfterPetsWorld). The ship stays by the
    /// world (<see cref="Stays"/> null).
    /// </summary>
    public bool PetsWorldAfter { get; init; }

    /// <summary>
    /// The ships there by their races (races.h's names), where they aren't
    /// <see cref="Fleet"/>'s of the talk's race: given the story and whether
    /// the toucher's ship is the host's bomb ship, a fleet of two races or of
    /// a race not the talk's (gensam.c's at the Sa-Matra:
    /// <see cref="GameWorld.SaMatraFleet"/>, fixed at the touch by the
    /// toucher, the endgame plan's question 1). Null: <see cref="Fleet"/>.
    /// </summary>
    public Func<StoryState, bool, TalkFleet>? FleetFor { get; init; }

    /// <summary>
    /// Whether this is gensam.c's touch of the Sa-Matra (the endgame plan's
    /// item 2): its URQUAN_PROTECTING_SAMATRA set, the meeting's own
    /// (<see cref="Meeting.ProtectingSaMatra"/>: a battle won there pays
    /// nothing and shows no tally), and with none of its ships left after
    /// the talk and its battle, the last battle's start
    /// (<see cref="GameWorld.LastBattle"/>).
    /// </summary>
    public bool SaMatra { get; init; }

    /// <summary>
    /// Whether this is genpet.c's talk with no first talk (the Umgah gone):
    /// its code after the talk comes first, so a hypnotised captain's ship
    /// sets off on its journey to the Ur-Quan instead (stage 3c item 10).
    /// </summary>
    public bool PetsWorldAlone { get; init; }
}

/// <summary>
/// A world's ships by their races (races.h's names), in the order they're
/// cloned (<see cref="TalkWorld.FleetFor"/>), and whether they're an
/// infinite fleet (its one ship).
/// </summary>
internal sealed record TalkFleet(IReadOnlyList<string> Races, bool Infinite);

/// <summary>
/// The last battle's start, as the Sa-Matra's six remnants are destroyed
/// (gensam.c:212-221, the endgame plan's item 2): when, whose meeting it
/// was (the bomb ship's: the host's), and whether the Yehat rebels'
/// cavalry comes first (settled now, question 7). Endgame item 5 picks it
/// up; until then nothing starts.
/// </summary>
internal sealed record LastBattleStart(long Frame, string PlayerId, bool Cavalry);

/// <summary>The worlds whose orbit starts a race's talk (stage 3b-1 item 7; generalised by the stage 3b-2 plan's item 1).</summary>
public sealed partial class GameWorld
{
    private static int Flag(StoryState s, string field) => s.Get(field);

    // genpet.c:117-137's Pet's talk with no ships there: its deal, once the zombies are beaten (after their talk),
    // or with the Umgah gone (the table's entry: no first talk). Before TalkWorlds, which holds it.
    // GLOBAL_FLAGS_AND_DATA 0: genpet.c sets it only while the Umgah live, and the first talk's end clears it.
    private static readonly TalkWorld PetsAlone =
        new("TALKING_PET_DEFINED", 0, null, "UMGAH_SHIP", 0, "GenerateTalkingPet_generateOrbital")
        {
            Conversation = "TALKING_PET_CONVERSATION",
            Guarded = (s, lives) => PetsWorld.Start(s.Get, lives) == PetsWorldStart.None,
            Fleet = _ => 0,
            PetsWorldAlone = true,
        };

    // genzoq.c:111: the Zoq-Fot-Pik's own talk at their world, after the Kohr-Ah's ship (the distress) or with none
    // (before TalkWorlds, which holds it: static fields are made in order).
    private static readonly TalkWorld ZoqFotPikHome =
        new("ZOQFOT_DEFINED", 0, null, "ZOQFOTPIK_SHIP", 1 << 7, "GenerateZoqFotPik_generateOrbital")
        {
            Guarded = (s, lives) => lives() && Flag(s, "ZOQFOT_DISTRESS") == 0,
            StandDown = false,
        };

    /// <summary>
    /// Every world whose orbit starts a talk in stage 3b-2's races, by its
    /// generator's generateOrbital, in the generator's order where two
    /// share a world (the bomb's moon: the Utwig, then the Druuge). An
    /// entry starts nothing while its talk's script isn't ported
    /// (<see cref="WorldScript"/>): the world is orbited as before; every
    /// entry's is since stage 3b-2 item 11 (the Syreen's starbase the
    /// last), so that's only without the content. The Chmmr's own talk at
    /// Procyon once they're unleashed (genchmmr.c:96, stage 3c item 11).
    /// The Sa-Matra (gensam.c, the endgame plan's item 2). genpet.c's whole (stage 3c item
    /// 10): the Umgah's talk, the zombies' with the Pet, the Pet alone with
    /// the Umgah gone, and after them what genpet.c does next
    /// (<see cref="TalkWorld.PetsWorldAfter"/>).
    /// </summary>
    internal static readonly IReadOnlyList<TalkWorld> TalkWorlds = new TalkWorld[]
    {
        // genilw.c:77.
        new("ILWRATH_DEFINED", 0, null, "ILWRATH_SHIP", 1 << 7, "GenerateIlwrath_generateOrbital"),
        // genspa.c:116: Spathiwa's moon, while the Spathi haven't shielded themselves (spahome.c's talk).
        new("SPATHI_DEFINED", 0, 0, "SPATHI_SHIP", 1 << 7, "GenerateSpathi_generateOrbital")
        {
            Guarded = (s, lives) => Flag(s, "SPATHI_SHIELDED_SELVES") == 0 && lives(),
        },
        // genvux.c:122: the VUX homeworld, and Admiral ZEX at the Maidens' world while he lives.
        new("VUX_DEFINED", 0, null, "VUX_SHIP", 1 << 7, "GenerateVux_generateOrbital"),
        new("MAIDENS_DEFINED", 0, null, "VUX_SHIP", 1 << 6, "GenerateVux_generateOrbital")
        {
            Guarded = (s, lives) => Flag(s, "ZEX_IS_DEAD") == 0 && lives(),
            Stays = (s, _) => Flag(s, "ZEX_IS_DEAD") == 0,
        },
        // genyeh.c:76.
        new("YEHAT_DEFINED", 0, null, "YEHAT_SHIP", 1 << 7, "GenerateYehat_generateOrbital"),
        // genorz.c:84: the Orz homeworld, and the Taalo protector's moon guarded by 14 Orz until none is left;
        // TAALO_UNPROTECTED set whenever either world is orbited past the test (the Orz extinct too).
        new("ORZ_DEFINED", 0, null, "ORZ_SHIP", 1 << 7, "GenerateOrz_generateOrbital")
        {
            Stays = (_, survivors) => survivors,
            Unguarded = "TAALO_UNPROTECTED",
            UnguardedWhenOrbited = true,
        },
        new("TAALO_PROTECTOR_DEFINED", 1, 2, "ORZ_SHIP", 1 << 6, "GenerateOrz_generateOrbital")
        {
            Matches = s => Flag(s, "TAALO_PROTECTOR") == 0,
            Guarded = (s, lives) => Flag(s, "TAALO_UNPROTECTED") == 0 && lives(),
            Fleet = _ => 14,
            Stays = (s, survivors) => survivors && Flag(s, "TAALO_UNPROTECTED") == 0,
            Unguarded = "TAALO_UNPROTECTED",
            UnguardedWhenOrbited = true,
        },
        // genmyc.c:86: the Mycon homeworld, and the Sun Device's world: an infinite fleet, or 5 ships once
        // the Mycon fell for the ambush, until none is left (SUN_DEVICE_UNGUARDED).
        new("MYCON_DEFINED", 0, null, "MYCON_SHIP", 1 << 7, "GenerateMycon_generateOrbital")
        {
            Stays = (_, survivors) => survivors,
            Unguarded = "SUN_DEVICE_UNGUARDED",
        },
        new("SUN_DEVICE_DEFINED", 0, null, "MYCON_SHIP", 1 << 6, "GenerateMycon_generateOrbital")
        {
            Guarded = (s, lives) => lives() && Flag(s, "SUN_DEVICE_UNGUARDED") == 0,
            Fleet = s => Flag(s, "MYCON_FELL_FOR_AMBUSH") == 0 ? TalkWorld.InfiniteFleet : 5,
            Stays = (_, survivors) => survivors,
            Unguarded = "SUN_DEVICE_UNGUARDED",
        },
        // genpku.c:78.
        new("PKUNK_DEFINED", 0, null, "PKUNK_SHIP", 1 << 7, "GeneratePkunk_generateOrbital"),
        // gendru.c:87.
        new("DRUUGE_DEFINED", 0, null, "DRUUGE_SHIP", 1 << 7, "GenerateDruuge_generateOrbital"),
        // genutw.c:102: the Utwig homeworld; the bomb's moon guarded by the Utwig until they have their
        // Ultron back, then by 5 Druuge until none is left (BOMB_UNPROTECTED), the Druuge not standing down.
        new("UTWIG_DEFINED", 0, null, "UTWIG_SHIP", 1 << 7, "GenerateUtwig_generateOrbital"),
        new("BOMB_DEFINED", 5, 1, "UTWIG_SHIP", 1 << 6, "GenerateUtwig_generateOrbital")
        {
            Matches = s => Flag(s, "UTWIG_BOMB") == 0,
            Guarded = (s, lives) => Flag(s, "UTWIG_HAVE_ULTRON") == 0 && lives(),
        },
        new("BOMB_DEFINED", 5, 1, "DRUUGE_SHIP", 1 << 6, "GenerateUtwig_generateOrbital")
        {
            Matches = s => Flag(s, "UTWIG_BOMB") == 0,
            Guarded = (s, lives) => Flag(s, "BOMB_UNPROTECTED") == 0 && lives(),
            Fleet = _ => 5,
            StandDown = false,
            Stays = (_, survivors) => survivors,
            Unguarded = "BOMB_UNPROTECTED",
        },
        // gensup.c:78.
        new("SUPOX_DEFINED", 0, null, "SUPOX_SHIP", 1 << 7, "GenerateSupox_generateOrbital"),
        // genthrad.c:94: the Thraddash homeworld, and the Aqua Helix's world while it's guarded and their
        // mission (THRADD_MISSION 1 to 3) hasn't taken them away.
        new("THRADD_DEFINED", 0, null, "THRADDASH_SHIP", 1 << 7, "GenerateThraddash_generateOrbital"),
        new("AQUA_HELIX_DEFINED", 0, null, "THRADDASH_SHIP", 1 << 6, "GenerateThraddash_generateOrbital")
        {
            Guarded = (s, lives) => lives() && HelixGuarded(s),
            Stays = (s, _) => HelixGuarded(s),
        },
        // genzoq.c:86: while ZOQFOT_DISTRESS is set (stage 3c item 1), the Kohr-Ah's ship attacking their world
        // talks first, one ship, not standing anyone down; destroyed, their own talk follows; else the ship stays
        // by the world. Then their own talk, with no distress.
        new("ZOQFOT_DEFINED", 0, null, "BLACK_URQUAN_SHIP", 1 << 7, "GenerateZoqFotPik_generateOrbital")
        {
            TrackedRace = "ZOQFOTPIK_SHIP",
            Guarded = (s, lives) => lives() && Flag(s, "ZOQFOT_DISTRESS") != 0,
            Fleet = _ => 1,
            StandDown = false,
            Stays = (_, survivors) => survivors,
            Then = ZoqFotPikHome,
            GoneRecord = "ZOQFOT_KOHR_AH",
        },
        ZoqFotPikHome,
        // genpet.c:81 (stage 3c item 10, Story.PetsWorld): the Umgah's own talk while they live and aren't the
        // Talking Pet's zombies, their endless fleet there; the zombies' 10 ships and the Pet's talk while they
        // are; with the Umgah gone the Pet alone (unless the Pet is taken and they aren't its zombies: then the
        // world is orbited, Surface.EnterOrbit, its ruins StoryWorlds'). Each with genpet.c's code after it.
        new("TALKING_PET_DEFINED", 0, null, "UMGAH_SHIP", 1 << 7, "GenerateTalkingPet_generateOrbital")
        {
            Guarded = (s, lives) => PetsWorld.Start(s.Get, lives) == PetsWorldStart.Umgah,
            PetsWorldAfter = true,
        },
        new("TALKING_PET_DEFINED", 0, null, "UMGAH_SHIP", 1 << 7, "GenerateTalkingPet_generateOrbital")
        {
            Conversation = "TALKING_PET_CONVERSATION",
            Guarded = (s, lives) => PetsWorld.Start(s.Get, lives) == PetsWorldStart.Zombies,
            Fleet = _ => PetsWorld.ZombieShips,
            PetsWorldAfter = true,
        },
        PetsAlone,
        // gensly.c:58: the Slylandro gas giant, with no ships and no test.
        new("SLYLANDRO_DEFINED", 3, null, "SLYLANDRO_SHIP", 0, "GenerateSlylandro_generateOrbital")
        {
            Conversation = "SLYLANDRO_HOME_CONVERSATION",
            Guarded = (_, _) => true,
            Fleet = _ => 0,
            StandDown = false,
            PutAside = false,
        },
        // gensyr.c:77: the Syreen's starbase, with no ships and no test.
        new("SYREEN_DEFINED", 0, 0, "SYREEN_SHIP", 0, "GenerateSyreen_generateOrbital")
        {
            Conversation = "SYREEN_CONVERSATION",
            Guarded = (_, _) => true,
            Fleet = _ => 0,
            StandDown = false,
            PutAside = false,
        },
        // genchmmr.c:96: the Chmmr's own talk at their world once they're unleashed (stage 3c item 11), with no ships
        // (InitCommunication alone), nothing put aside or standing down, the ship staying by the world; after
        // "proceed" (CHMMR_BOMB_STATE 2: END_INTERPLANETARY) the bomb ship is taken to Earth (GameWorld.StepBomb).
        // Their sphere isn't tested (they have none to track: InitCommunication tracks it as every talk does).
        new("CHMMR_DEFINED", 1, null, "CHMMR_SHIP", 1 << 7, "GenerateChmmr_generateOrbital")
        {
            Matches = s => Flag(s, "CHMMR_UNLEASHED") != 0,
            Guarded = (_, _) => true,
            Fleet = _ => 0,
            StandDown = false,
            PutAside = false,
        },
        // genchmmr.c:92: Procyon's Ilwrath, before the Chmmr are unleashed, with the Sun Device aboard
        // while the Ilwrath aren't deceived (the Ilwrath's bit 6 branch, stage 3b-1 item 7's); aboard any
        // player's ship (stage 3c item 5, the plan's readings of question 5).
        new("CHMMR_DEFINED", 1, null, "ILWRATH_SHIP", 1 << 6, "GenerateChmmr_generateOrbital")
        {
            Matches = s => Flag(s, "CHMMR_UNLEASHED") == 0,
            Guarded = (s, lives) => s.HeldByAnyShip("SUN_DEVICE_ON_SHIP") && Flag(s, "ILWRATH_DECEIVED") == 0 && lives(),
            StandDown = false,
        },
        // gensam.c:164: the Sa-Matra, the fifth planet's only moon (the endgame plan's item 2): always the Ur-Quan's
        // talk at bit 7 (no StartSphereTracking test: InitCommunication tracks their sphere), whatever the fleet's
        // race; no NotifyOthers; the system's groups put aside; the ship never put in orbit. Its fleet fixed at the
        // touch by the toucher (SaMatraFleet); URQUAN_PROTECTING_SAMATRA the meeting's own; with none left after it,
        // the last battle's start (LastBattleDue). Its greeting by the talk's battle group (BeginTalk): the
        // Sa-Matra's while the system's present making built the guards, else none.
        new("SAMATRA_DEFINED", 4, 0, "URQUAN_SHIP", 1 << 7, "GenerateSaMatra_generateOrbital")
        {
            Guarded = (_, _) => true,
            FleetFor = SaMatraFleet,
            StandDown = false,
            SaMatra = true,
        },
    };

    // gensam.c's URQUAN_REMNANTS: the Ur-Quan and the Kohr-Ah left to guard the Sa-Matra once compelled, each.
    private const int UrquanRemnants = 3;

    /// <summary>
    /// gensam.c's fleet at the Sa-Matra (:172-192), fixed at the touch by
    /// the toucher (the endgame plan's question 1): before the Talking Pet's
    /// compulsion (URQUAN_MESSED_UP) an infinite fleet of the Ur-Quan, or of
    /// the Kohr-Ah in the frenzy, for every ship, the bomb ship's too; after
    /// it the six remnants, an Ur-Quan and a Kohr-Ah in turn, three of each
    /// with their full crews (URQUAN_REMNANTS), for the host's bomb ship
    /// (<paramref name="bombShip"/>), and the infinite fleet still for any
    /// other ship (UQM's one ship is the bomb ship by then).
    /// </summary>
    internal static TalkFleet SaMatraFleet(StoryState s, bool bombShip) =>
        Flag(s, "URQUAN_MESSED_UP") != 0 && bombShip
            ? new TalkFleet(Enumerable.Range(0, UrquanRemnants).SelectMany(_ => new[] { "URQUAN_SHIP", "BLACK_URQUAN_SHIP" })
                .ToArray(), false)
            : new TalkFleet(new[] { Flag(s, "KOHR_AH_FRENZY") == 0 ? "URQUAN_SHIP" : "BLACK_URQUAN_SHIP" }, true);

    /// <summary>
    /// Whether a player's ship is the bomb ship: the host's flagship with the
    /// Chmmr's bomb installed (CHMMR_BOMB_STATE 3; the stage 3c plan's
    /// question 9, Outfitting.BombInstalled's test).
    /// </summary>
    internal bool IsBombShip(Player player) =>
        player.IsHost && player.Ship.Kind == ShipKind.Flagship && Story?.Get("CHMMR_BOMB_STATE") == 3;

    // genthrad.c:101: !HELIX_UNPROTECTED && (BYTE)(THRADD_MISSION - 1) >= 3.
    private static bool HelixGuarded(StoryState s) =>
        Flag(s, "HELIX_UNPROTECTED") == 0 && (byte)(Flag(s, "THRADD_MISSION") - 1) >= 3;

    /// <summary>The worlds whose orbit starts a talk: <see cref="TalkWorlds"/>; tests give their own.</summary>
    internal IReadOnlyList<TalkWorld> WorldTalkTable { get; set; } = TalkWorlds;

    /// <summary>
    /// The ported script a world's talk runs (init_race: the conversation's,
    /// chosen by the world's GLOBAL_FLAGS_AND_DATA), or null: none without
    /// the content or the locks, or while it isn't ported.
    /// </summary>
    internal string? WorldScript(TalkWorld w)
    {
        if (TalkLibrary is not { } library || Story is not { } story || DialogueLocks is null
            || (w.Conversation ?? ConversationOf(story.Rules.RaceIndex(w.Race))) is not { } conversation)
            return null;
        string script = TalkLibrary.ScriptFor(library.Scripts, conversation, story, w.GlobalFlags);
        return TalkLibrary.Ported.Contains(script) ? script : null;
    }

    // The conversation a world's talk starts.
    private string WorldConversation(TalkWorld w) => w.Conversation ?? ConversationOf(Story!.Rules.RaceIndex(w.Race))!;

    /// <summary>
    /// Orbiting a world, as its generator's generateOrbital decides: the
    /// <see cref="WorldTalkTable"/> entry whose talk starts instead of the
    /// orbit, or null for an orbit. The entries at the world that are its
    /// now (<see cref="TalkWorld.Matches"/>) are tested in order; the first
    /// guarded (<see cref="TalkWorld.Guarded"/>) starts its talk, if its
    /// script is ported (<see cref="WorldScript"/>), else the world is
    /// orbited as before, nothing changed. Otherwise it's an orbit, with
    /// the generator's side effects: the tests' StartSphereTracking, and
    /// TAALO_UNPROTECTED at the Orz's worlds
    /// (<see cref="TalkWorld.UnguardedWhenOrbited"/>), each only for an
    /// entry whose script is ported.
    /// </summary>
    internal TalkWorld? WorldTalkAt(int star, int planet, int? moon)
    {
        if (Systems is null || Story is not { } story)
            return null;
        string? special = Systems.Map.Stars[star].Special;
        var here = WorldTalkTable.Where(w => w.Special == special && w.Planet == planet && w.Moon == moon
                                             && (w.Matches?.Invoke(story) ?? true)).ToList();
        // The talk an entry starts: a guard recorded gone starts the talk that follows it.
        TalkWorld Starts(TalkWorld w) => w.GoneRecord is { } r && story.GuardsGone.Contains(r) && w.Then is { } next ? next : w;
        // Which starts its talk, asked without tracking a sphere.
        int first = here.FindIndex(w => w.Guarded(story, () => story.WouldTrackSphere(w.TrackedRace ?? w.Race)));
        // As the generator does it, the tests and their tracking with them,
        // up to that one (its talk not ported yet: orbited as before).
        foreach (var w in first >= 0 ? here.Take(first + 1) : here)
        {
            if (WorldScript(Starts(w)) is null)
                continue;
            if (w.Guarded(story, () => story.StartSphereTracking(w.TrackedRace ?? w.Race)))
                return Starts(w);
            if (first < 0 && w.UnguardedWhenOrbited && w.Unguarded is { } flag)
                story.Set(flag, 1);
        }
        return null;
    }

    /// <summary>
    /// The race (races.h's number) whose talk orbiting a world starts now
    /// (<see cref="WorldTalkAt"/>, with its side effects), or -1.
    /// </summary>
    internal int WorldTalkRace(int star, int planet, int? moon) =>
        WorldTalkAt(star, planet, moon) is { } w ? Story!.Rules.RaceIndex(w.Race) : -1;

    // The table's entry a meeting at a world was started by (a saved copy's meeting, question 13), or null.
    private TalkWorld? TalkWorldOf(int? star, (int Planet, int? Moon)? world, int race)
    {
        if (star is not int s || world is not var (planet, moon) || Systems is null || Story is null)
            return null;
        string? special = Systems.Map.Stars[s].Special;
        string raceId = Story.Rules.Races[race];
        return WorldTalkTable.FirstOrDefault(w => w.Special == special && w.Planet == planet && w.Moon == moon && w.Race == raceId);
    }

    /// <summary>
    /// A player's ship orbits a world whose talk starts instead
    /// (<see cref="WorldTalkAt"/>; the generator's generateOrbital): no
    /// orbit, the ship by the world, and the player meets the race's ships
    /// there as the generator clones them (<see cref="TalkWorld.Fleet"/>:
    /// an infinite fleet, a guard, or none; or <see cref="TalkWorld.FleetFor"/>'s,
    /// fixed now by the toucher: the Sa-Matra's). The system's groups are put
    /// aside for the talk, the race's standing down
    /// (<see cref="SystemGroups.StartWorldMeeting"/>), where the generator
    /// does so; the talk is told where it is (its own
    /// GLOBAL_FLAGS_AND_DATA) and, hostile, shows the encounter screen; a
    /// battle is against the ships there. With ships, BuildBattle's
    /// ESCAPE_COUNTER; with none, none (BuildBattle returns at once, or
    /// isn't called: the Syreen's) and no battle can follow. Under the
    /// lock of the talk's conversation, as a group met (decision 5): while
    /// another player holds it, nothing starts and the player is told
    /// who's talking. A player in a meeting (one whose battle others fight
    /// on, handoff question 3), a visit or a battle starts no talk, as such
    /// a player meets no group and starts no starbase visit: the world is
    /// an ordinary fly-by, the ship by it with no orbit (UQM never orbits
    /// it while its talk would start).
    /// </summary>
    private void MeetAtWorld(Player player, int star, (int Planet, int? Moon) world, TalkWorld w)
    {
        if (player.Ship is not { Meeting: null, Visit: null, Battle: null })
            return;
        if (w.PetsWorldAlone && player.Ship.Hypnotized)
        {
            // genpet.c with the Umgah gone: no first talk, and its code after it takes a hypnotised captain to the
            // Ur-Quan before any Pet's talk (stage 3c item 10): their ship's journey.
            StartJourney(player);
            return;
        }
        var rules = Story!.Rules;
        int race = rules.RaceIndex(w.Race);
        string conversation = WorldConversation(w);
        if (TalkHolder(conversation) is { } holder && holder != player.Id)
        {
            TellWhoIsTalking(player, conversation, race);
            return;
        }
        if (!DialogueLocks!.TryTake(conversation, player.Id, out _))
        {
            TellWhoIsTalking(player, conversation, race);
            return;
        }
        if (SystemGroups is { } sg && sg.Systems.TryGetValue(star, out var d) && w.PutAside)
            sg.StartWorldMeeting(d, w.StandDown ? race : -1);
        EnemyFleetShip[] ships;
        bool infinite;
        if (w.FleetFor is { } fleetFor)
        {
            // Its races' ships, fixed at the touch by the toucher (gensam.c's: whether it's the host's bomb ship).
            var f = fleetFor(Story, IsBombShip(player));
            ships = f.Races.Select(r => new EnemyFleetShip(rules.RaceShips[rules.RaceIndex(r)].Ship)).ToArray();
            infinite = f.Infinite;
        }
        else
        {
            int fleet = w.Fleet(Story);
            string ship = rules.RaceShips[race].Ship;
            ships = fleet == TalkWorld.InfiniteFleet ? new[] { new EnemyFleetShip(ship) }
                : Enumerable.Range(0, fleet).Select(_ => new EnemyFleetShip(ship)).ToArray();
            infinite = fleet == TalkWorld.InfiniteFleet;
        }
        var m = new Meeting(player, race, rules.Races[race], ships, NextRound())
        {
            Id = ++_meetingIds,
            Star = star,
            World = world,
            Infinite = infinite,
            Conversation = conversation,
            ProtectingSaMatra = w.SaMatra,   // gensam.c's SET_GAME_STATE (URQUAN_PROTECTING_SAMATRA, 1): the meeting's own
        };
        m.WorldTalk = w;
        // BuildBattle (NPC_PLAYER_NUM) in a system: ESCAPE_COUNTER, with ships to build.
        if (ships.Length > 0 && player.Ship.Ip is { Orbit: null } ip)
            ip.EscapeCounter = IpFlight.EscapeFrames;
        player.Ship.Meeting = m;
        _newMeetings.Add(m);
        TellMeetingBegun(m);
        BeginTalk(m);
    }

    /// <summary>
    /// A world's talk (<see cref="MeetAtWorld"/>), with the answerer's ship
    /// and the talk's own fields: GLOBAL_FLAGS_AND_DATA as the generator set
    /// it, which also picks the script where init_race chooses by it (the
    /// Spathi at Spathiwa run spahome.c); null while the script isn't ported.
    /// </summary>
    private Talk? WorldTalk(Player player, TalkWorld w, uint seed) =>
        WorldScript(w) is null ? null : ConversationTalk(player, WorldConversation(w), seed, w.GlobalFlags);

    /// <summary>
    /// After a world's talk and any battle (the generator's code after
    /// InitCommunication): unless the ship stays out of orbit
    /// (<see cref="TalkWorld.Stays"/>, given whether any of the ships are
    /// left), the generator falls through to the orbit: its flag set (a
    /// guard gone: <see cref="TalkWorld.Unguarded"/>) and, where it goes on
    /// to another talk (<see cref="TalkWorld.Then"/>), that talk begun
    /// (taking its lock, or the player told who holds it), else the player's ship
    /// put in orbit around the world, as UQM's EnterPlanetOrbit goes on to
    /// PlanetOrbitMenu, if it's still by it in flight there, out of any
    /// meeting, visit or battle, and was in the battle to its end (one who
    /// left it earlier is flying elsewhere: the guard's end only sets the flag).
    /// </summary>
    private void AfterWorldTalk(Meeting m, bool survivors)
    {
        if (m.WorldTalk is { PetsWorldAfter: true })
        {
            AfterPetsWorld(m, survivors);   // genpet.c's code after the talk (stage 3c item 10)
            return;
        }
        if (m.WorldTalk is { SaMatra: true })
        {
            // gensam.c:203-221: with ships left URQUAN_PROTECTING_SAMATRA back to 0 (the meeting's own, gone with
            // it) and the ship flies on by the Sa-Matra; with none left the last battle's start.
            if (!survivors)
                LastBattleDue(m);
            return;
        }
        if (m.WorldTalk is not { Stays: { } stays } w || Story is not { } story || stays(story, survivors))
            return;
        if (w.Unguarded is { } flag)
            story.Set(flag, 1);
        if (w.GoneRecord is { } gone)
            story.MarkGuardGone(gone);   // whoever destroyed it: the talk after it comes at the next orbit if not now
        var player = m.Player;
        var ship = player.Ship;
        if (m.LeftBattleEarly || !player.Present || ship.Destroyed || ship is not { Meeting: null, Visit: null, Battle: null }
            || ship.SystemStar != m.Star || ship.Ip is not { Orbit: null } ip || m.World is not var (planet, moon))
            return;
        if (w.Then is { } next && WorldScript(next) is not null)
        {
            // The generator goes on to the next talk (genzoq.c: the Zoq-Fot-Pik's, the Kohr-Ah's ship destroyed),
            // the ship still by the world.
            MeetAtWorld(player, m.Star!.Value, (planet, moon), next);
            return;
        }
        ip.PlaceInOrbit(planet, moon);
        if (ip.OrbitData is { Entered: false })
            ip.ReturnFromOrbit();
        else
            InOrbit(ship);
    }

    /// <summary>
    /// The last battle's start as the Sa-Matra's six remnants are destroyed
    /// (the endgame plan's item 2), for endgame item 5 to pick up; null
    /// before. Not saved: until item 5 nothing comes of it, and a save is
    /// as ever (question 7's rule comes with item 5).
    /// </summary>
    internal LastBattleStart? LastBattle { get; private set; }

    /// <summary>
    /// gensam.c:212-221: none of the Sa-Matra's ships left after its talk
    /// and battle (only the bomb ship's six remnants can be: an infinite
    /// fleet never is): the last battle starts (IN_LAST_BATTLE |
    /// START_ENCOUNTER), the Yehat rebels' cavalry first if
    /// <see cref="CavalryComes"/>, settled now (question 7), not later.
    /// Endgame item 5 picks it up (<see cref="LastBattle"/>); until then
    /// the ship flies on by the Sa-Matra and its player is told so
    /// (<see cref="NoticeEvent.LastBattleLater"/>). Nothing once the game
    /// is over or lost (UQM's flagship dying in the fight leaves its
    /// queue unread: the game over).
    /// </summary>
    private void LastBattleDue(Meeting m)
    {
        if (GameOver || GameLost || Story is not { } story)
            return;
        bool cavalry = CavalryComes(story, Fleet.Room);
        LastBattle = new LastBattleStart(Frame, m.Player.Id, cavalry);
        Notice(m.Player, NoticeEvent.LastBattleLater, m.Player.Id, RaceNameOf(m.Race),
            detail: cavalry ? " (the Yehat rebels' cavalry first)" : "");
    }

    /// <summary>
    /// gensam.c:216-218: whether the Yehat rebels' cavalry comes before the
    /// last battle (their talk, YEHAT_REBEL_CONVERSATION): the Yehat's civil
    /// war on (YEHAT_CIVIL_WAR), the Yehat alive (StartSphereTracking
    /// (YEHAT_SHIP), tracking their sphere as UQM's does, asked only with
    /// the civil war on) and the host's fleet with room
    /// (EscortFeasibilityStudy (YEHAT_REBEL_SHIP): <paramref name="room"/>,
    /// asked only with the Yehat alive), in that order.
    /// </summary>
    internal static bool CavalryComes(StoryState story, int room) =>
        story.Get("YEHAT_CIVIL_WAR") != 0 && story.StartSphereTracking("YEHAT_SHIP") && room > 0;

    /// <summary>
    /// UninitEncounter (encount.c:760): Thraddash ships destroyed in a
    /// battle with them (the group's first ship's race, EncounterRace)
    /// while THRADD_MANNER isn't set add to THRADDASH_BODY_COUNT, which
    /// stops at THRADDASH_BODY_THRESHOLD (25): the sum is capped, so a
    /// count set past it comes back to it. <paramref name="killed"/> is the
    /// ships UninitEncounter removes: those whose crew ran out (all, on a
    /// win), every player's kills in the battle among them (the owner's
    /// question 9); an infinite fleet's one ship never is (its crew_level
    /// stays INFINITE_FLEET).
    /// </summary>
    internal static void CountThraddashDead(StoryState story, string race, int killed)
    {
        if (killed == 0 || race != "THRADDASH_SHIP" || story.Get("THRADD_MANNER") != 0)
            return;
        int count = killed + story.Get("THRADDASH_BODY_COUNT");
        if (count > ThraddashBodyThreshold)
            count = ThraddashBodyThreshold;
        story.Set("THRADDASH_BODY_COUNT", count);
    }

    /// <summary>THRADDASH_BODY_THRESHOLD (globdata.h): the body count that wins their alliance.</summary>
    internal const int ThraddashBodyThreshold = 25;
}
