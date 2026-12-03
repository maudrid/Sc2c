// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.World;

/// <summary>
/// What a <see cref="WorldNotice"/> tells: an event another player set off
/// (docs/plans/stage-3b.md, decision 11), or one of the clock's events that
/// changed a race (the owner, 2026-11-21: every such event is told to every
/// player). Stage 3b-1 brought the first and 3b-2 its talks' (alliances,
/// ships given, prices raised); 3c its story events' (item 1: the
/// Shofixti's return, the Spathi's shield, the Zoq-Fot-Pik's distress and
/// death, the Yehat's civil war; item 3 the missions' steps; item 4 the
/// genocide's) and the leavers' containers (item 5).
/// </summary>
public enum NoticeEvent : byte
{
    /// <summary>A group passed through the player: another player is talking to its race (decision 5's notice).</summary>
    Talking,

    /// <summary>In the player's system: another player met a group (or orbited the race's world), and the race's groups stand down (decision 8).</summary>
    HoldOff,

    /// <summary>Another player met a group: in hyperspace, or in a system the player isn't in (the race's groups pass through the others while they talk).</summary>
    Meeting,

    /// <summary>Another player's meeting ended without a battle, in peace.</summary>
    Peace,

    /// <summary>Another player's talk ended hostile but no battle could start (the game over, no battle's content, ships that can't be fought).</summary>
    MeetingOver,

    /// <summary>Another player's battle started: a meeting's ending in one, or any other battle.</summary>
    Fighting,

    /// <summary>Another player surrendered at a meeting (the Ur-Quan's).</summary>
    Surrendered,

    /// <summary>Another player's talk destroyed the group at once (the Slylandro probe's destruct code).</summary>
    Destroyed,

    /// <summary>In the player's system: after another player's battle, the race's groups turn on the players (DoMissions).</summary>
    TurnOnYou,

    /// <summary>In the player's system: a group of the race spotted another player, and the race's groups turn on the players (NotifyOthers on detection).</summary>
    Spotted,

    /// <summary>In a system the player isn't in: after another player's battle there, the race's groups turn on the players there (DoMissions).</summary>
    TurnOnThem,

    /// <summary>In a system the player isn't in: a group of the race spotted another player, and the race's groups there turn on the players there.</summary>
    SpottedThere,

    /// <summary>A group that had flown at the player went: another player talked it away (one-shot in hyperspace, or sent off: the drone).</summary>
    ChaserTalkedAway,

    /// <summary>A group that had flown at the player went: another player's talk destroyed it at once (the instant victory).</summary>
    ChaserDestroyed,

    /// <summary>A group that had flown at the player went: destroyed in the battle another player's meeting started.</summary>
    ChaserDestroyedInBattle,

    /// <summary>A group that had flown at the player went after the battle another player's meeting started, which it survived (one-shot from its roll: the probes).</summary>
    ChaserGoneAfterBattle,

    /// <summary>A group that had flown at the player went after another player's meeting with it ended hostile with no battle to fight (one-shot, not fought: <see cref="MeetingOver"/>).</summary>
    ChaserGoneAfterMeeting,

    /// <summary>Another player's talk made an alliance with a race (SetRaceAllied): its ships go on sale at the starbase (stage 3b-2 item 1).</summary>
    AllianceMade,

    /// <summary>Another player's talk ended an alliance with a race (SetRaceAllied): its ships are no longer for sale (the Orz's).</summary>
    AllianceBroken,

    /// <summary>Another player's talk gave ships to the host's fleet (AddEscortShips): <see cref="WorldNotice.Count"/> of them, of the race named.</summary>
    ShipsGiven,

    /// <summary>Another player's talk took ships from the host's fleet (RemoveEscortShips: the Orz's, as their alliance breaks): <see cref="WorldNotice.Count"/> of them, of the race named.</summary>
    ShipsTaken,

    /// <summary>
    /// Another player angered the race (MELNORME_ANGER up: the Melnorme's,
    /// shared, the stage 3b-2 plan's question 6), to the level
    /// <see cref="WorldNotice.Count"/> (1 to 3; at 3 they come to no ship out of fuel).
    /// </summary>
    Angered,

    /// <summary>Another player calmed the race (MELNORME_ANGER back to 0: an apology, or a ship stripped).</summary>
    Calmed,

    /// <summary>
    /// Another player bought a module from the race (the Melnorme's
    /// catalog): it's for sale at the starbase for everyone (question 5);
    /// <see cref="WorldNotice.Race"/> names the module.
    /// </summary>
    ModuleForSale,

    /// <summary>
    /// Another player's talk changed the crew's price at the starbase
    /// (GLOBAL (CrewCost), shared: crew sold to the Druuge raise it, stage
    /// 3b-2 item 8), to <see cref="WorldNotice.Count"/> resource units a
    /// crew member; <see cref="WorldNotice.Race"/> names the race.
    /// </summary>
    CrewPrice,

    /// <summary>
    /// The clock's event (stage 3c item 1): the Shofixti came back
    /// (SHOFIXTI_RETURN_EVENT), allied, their ships for sale and the crew's
    /// price at the starbase lowered, to <see cref="WorldNotice.Count"/>
    /// resource units a crew member.
    /// </summary>
    Returned,

    /// <summary>The clock's event: the race shielded their world (SPATHI_SHIELD_EVENT), no longer allies, their fleet gone.</summary>
    Shielded,

    /// <summary>The clock's event: the race is in distress, the Kohr-Ah attacking their world (ZOQFOT_DISTRESS_EVENT).</summary>
    Distress,

    /// <summary>
    /// The clock's event: the race was destroyed, not rescued in time
    /// (ZOQFOT_DEATH_EVENT), by its losses (the Ilwrath's war), or by the
    /// Kohr-Ah's genocide (stage 3c item 4: <see cref="WorldNotice.Detail"/>
    /// "by the Kohr-Ah").
    /// </summary>
    Extinct,

    /// <summary>
    /// The race's civil war began (YEHAT_REBEL_EVENT, run at once by
    /// <see cref="WorldNotice.By"/>'s talk): the royalists' fleet cut to two
    /// thirds, the rebels' as large.
    /// </summary>
    CivilWar,

    /// <summary>
    /// A step of a race's mission (stage 3c item 3: the Pkunk's, the
    /// Thraddash's, the Ilwrath's, the Mycon's, the Utwig's and Supox's):
    /// its fleet setting off, arriving, losing ships, heading home or
    /// destroyed, in words (<see cref="WorldNotice.Detail"/>: "have set off
    /// to attack the Kohr-Ah"), with the talk that ran it, if one did;
    /// <see cref="WorldNotice.Race"/> names the race (or the two, "Utwig and
    /// the Supox").
    /// </summary>
    Mission,

    /// <summary>
    /// A player left the game holding devices (stage 3c item 5): they're in
    /// a container where their ship was (<see cref="WorldNotice.Count"/> of them).
    /// </summary>
    ContainerLeft,

    /// <summary>
    /// The player flew into a leaver's container and took its devices
    /// (<see cref="WorldNotice.Count"/> of them, named in <see cref="WorldNotice.Detail"/>);
    /// <see cref="WorldNotice.Race"/> names the leaver.
    /// </summary>
    ContainerYours,

    /// <summary>Another player took a leaver's container (<see cref="WorldNotice.Race"/> names the leaver).</summary>
    ContainerTaken,

    /// <summary>
    /// The bomb ship's player destroyed the Sa-Matra's six remnants (the
    /// endgame plan's item 2): the last battle is due, but comes with
    /// endgame item 5, so the ship flies on; <see cref="WorldNotice.Detail"/>
    /// says if the Yehat rebels' cavalry comes first.
    /// </summary>
    LastBattleLater,
}

/// <summary>
/// A notice for one player of what another player set off (stage 3b-1
/// item 9, decision 11): the event, the other player (<see cref="By"/>,
/// their name) and the race it's about (<see cref="Race"/>, as
/// <see cref="Meeting.RaceName"/> names it), and for ships given or taken
/// how many (<see cref="Count"/>; for an anger its level, for the crew's
/// price the new price; 0 for the other events), and for a mission's step
/// what the fleets are doing (<see cref="Detail"/>, stage 3c item 3). The world gathers them
/// (<see cref="GameWorld.TakeNotices"/>), each once for each player it
/// tells; the host's session sends each in words (<see cref="Text"/>) as
/// the battle notices are sent (<c>BattleNoticeKind.Told</c>) to a player
/// present, and drops it for one away (by the time they're back it's stale).
/// </summary>
public sealed record WorldNotice(string PlayerId, NoticeEvent Event, string By, string Race, int Count = 0, string Detail = "")
{
    /// <summary>In words, for the player it's for.</summary>
    public string Text => Event switch
    {
        NoticeEvent.Talking => $"{By} is talking to the {Race}.",
        NoticeEvent.HoldOff => $"The {Race} hold off: {By} is meeting them.",
        NoticeEvent.Meeting => $"{By} is meeting the {Race}.",
        NoticeEvent.Peace => $"{By} made peace with the {Race}.",
        NoticeEvent.MeetingOver => $"{By}'s meeting with the {Race} is over.",
        NoticeEvent.Fighting => $"{By} is fighting the {Race}.",
        NoticeEvent.Surrendered => $"{By} surrendered to the {Race}.",
        NoticeEvent.Destroyed => $"{By} destroyed the {Race}.",
        NoticeEvent.TurnOnYou => $"The {Race}'s ships turn on you.",
        NoticeEvent.Spotted => $"The {Race} turn on you: they spotted {By}.",
        NoticeEvent.TurnOnThem => $"The {Race}'s ships turn on the players where {By} fought them.",
        NoticeEvent.SpottedThere => $"The {Race} spotted {By} and turn on the players there.",
        NoticeEvent.ChaserTalkedAway => $"The {Race} chasing you are gone: {By} talked them away.",
        NoticeEvent.ChaserDestroyed => $"The {Race} chasing you are gone: {By} destroyed them.",
        NoticeEvent.ChaserDestroyedInBattle => $"The {Race} chasing you were destroyed in the battle {By} started.",
        NoticeEvent.ChaserGoneAfterBattle => $"The {Race} chasing you are gone after the battle {By} started.",
        NoticeEvent.ChaserGoneAfterMeeting => $"The {Race} chasing you are gone after {By}'s meeting with them.",
        NoticeEvent.AllianceMade => $"{By} made an alliance with the {Race}: their ships are for sale at the starbase.",
        NoticeEvent.AllianceBroken => $"The alliance with the {Race} is over ({By}'s talk): their ships are no longer for sale.",
        NoticeEvent.ShipsGiven => $"{Count} {Race} ship{(Count == 1 ? "" : "s")} joined the fleet ({By}'s talk).",
        NoticeEvent.ShipsTaken => $"{Count} {Race} ship{(Count == 1 ? "" : "s")} left the fleet ({By}'s talk).",
        NoticeEvent.Angered => Count >= 3 ? $"{By} angered the {Race}: they're hostile, and won't come to a ship out of fuel."
            : $"{By} angered the {Race}.",
        NoticeEvent.Calmed => $"{By} calmed the {Race}.",
        NoticeEvent.ModuleForSale => $"{By} bought the {Race} from the Melnorme: it's for sale at the starbase.",
        NoticeEvent.CrewPrice => $"{By} sold crew to the {Race}: crew cost {Count} RU each at the starbase now.",
        NoticeEvent.Returned => $"The {Race} are back and allied: their ships are for sale, and crew cost {Count} RU each at the starbase now.",
        NoticeEvent.Shielded => $"The {Race} have shielded their world: they're no longer allies, and their ships are gone.",
        NoticeEvent.Distress => $"The {Race} are in distress: the Kohr-Ah are attacking their world.",
        NoticeEvent.Extinct => Detail.Length > 0 ? $"The {Race} have been destroyed {Detail}." : $"The {Race} have been destroyed.",
        NoticeEvent.CivilWar => $"{By} started the {Race}'s civil war: the rebels have a fleet of their own.",
        NoticeEvent.Mission => $"The {Race} {Detail}.",
        NoticeEvent.ContainerLeft => $"{By} left the game: {(Count == 1 ? "their device is" : $"their {Count} devices are")} in a container where their ship was.",
        NoticeEvent.ContainerYours => $"You took {Race}'s container: {(Detail.Length > 0 ? Detail : Count == 1 ? "a device" : $"{Count} devices")}.",
        NoticeEvent.ContainerTaken => $"{By} took {Race}'s container.",
        NoticeEvent.LastBattleLater => $"The Ur-Quan's last ships at the Sa-Matra are destroyed: the last battle{Detail} comes in a later version, so the ship flies on.",
        _ => "",
    };
}
