// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using Crateris.Core.World;

namespace Crateris.Core.Net;

/// <summary>What a host plays with its guests (a welcome says which).</summary>
public enum GameMode
{
    /// <summary>The story.</summary>
    Story,
    /// <summary>Super Melee (stage 6d item 8).</summary>
    Melee,
}

/// <summary>
/// Messages between host and clients. They travel as Godot RPCs, but for
/// the handshake (<see cref="EncodeHandshake{T}"/>); the payloads that
/// carry structure are bytes made here, so they can be tested without
/// Godot: the hello and the welcome as JSON, snapshots in a binary format
/// (<see cref="SnapshotCodec"/>).
///
/// Flow: a client connects and sends Hello (protocol version, stable
/// player id, name). The host answers Welcome (or a refusal), then sends
/// each guest in the game a Snapshot every frame: a delta from the newest
/// one the guest is known to have, or in full (<see cref="SnapshotSender"/>).
/// Clients send Input every frame for "latest snapshot frame + input
/// delay", with the latest snapshot frame they have, which the host's next
/// deltas for them are from. A client that has shown the undocking scene
/// sends UndockShown.
/// </summary>
public static class Protocol
{
    /// <summary>
    /// 2: snapshots carry activities (systems, orbit) and the action input bit.
    /// 3: snapshots carry entries into stars, and an escort's entry follows
    /// its host's (only the host's is drawn).
    /// 4: snapshots carry each ship's hold (crew, landers, minerals, bio data).
    /// 5: snapshots are binary, and deltas from what each guest has.
    /// 6: landers on surfaces: a guest's dispatch and its refusal, the fire
    /// and take-off input bits, each guest's own surface in its snapshots
    /// (its landers with the crew they took, what's on it as drawn with its
    /// fill colour, the deposits taken in its last frame), and dropping
    /// cargo overboard.
    /// 7: snapshots carry the story state (the game-state bits that changed,
    /// the prices, the races' standing).
    /// 8: each ship carries its stored ship's and captain's names (none for
    /// the flagship's UQM names and a guest's join name as captain).
    /// 9: a ship's hold carries its resource units; a ship can be in a talk
    /// (Activity.Talk); the talk a player is in is sent to them as a
    /// reliable message when it changes (TalkView), and their reply comes
    /// back as one.
    /// 10: snapshots say when the game is paused for a story talk, and who
    /// replies in it; everyone is sent a story talk, with its replier and
    /// the reply chosen. (The reply's round and the lander reports came in
    /// 9's stage, item 5, after it was numbered.)
    /// 11: the allied starbase (stage 3a, item 8): a ship can be docked at
    /// its menu (Activity.Starbase); ships carry their slots; a docked
    /// player's keys on the starbase's screens go to the host, which runs
    /// them, and a rename, each a reliable message; the host sends the
    /// player their screen (StarbaseView, saying who's talking to the
    /// commander when Talk was refused) as one when it changes.
    /// 12: a player gives another resource units, minerals or bio data
    /// (stage 3a, item 9): the gift goes to the host as a reliable message,
    /// refused with a reason, and its giver and receiver are told of it.
    /// 13: "no view" (no talk, not docked) is one zero byte
    /// (<see cref="NoView"/>), as Godot's RPC doesn't deliver an empty one.
    /// 14: the shipyard's screen as UQM's keys move round it (stage 3a,
    /// item 11): StarbaseView carries its mode (the menu, the cursor on the
    /// flagship or the hangar's slots, the crew) and the cursor.
    /// 15: the starbase's screens drawn (stage 3a, item 11): the host
    /// sends a docked player what their screen draws (StarbaseDrawing, a
    /// reliable message before their StarbaseView), each key's with the
    /// ship as that key left it; a client without a picture asks for the
    /// screen drawn afresh.
    /// 16: a drawing can redraw the shipyard's blueprint (ScreenOpKind.Blueprint,
    /// for minerals another player gives while it's open).
    /// 17: the replier of a story talk sends how they page it (TalkPage:
    /// skipped, played again, the summary, with the lines it was for), and the talk sent to everyone
    /// carries it for watchers to follow (decision 7).
    /// 18: the talk carries the minerals its replier's last reply sold
    /// (MineralSale: the hold before the sale, the worths, the bio data,
    /// the storage, the resource units and the bomb's state), which the
    /// replier's client counts down before the commander's reply.
    /// 19: a ship's hold says the room its lander that is out keeps
    /// (HoldSnapshot.LanderRoom), so the giving screen shows the room the
    /// host would take for a gift of minerals.
    /// 20: the snapshot says whether the host has paused the game
    /// (WorldSnapshot.HostPaused, stage 4a item 10); gifts and landings may
    /// be refused for it (TradeRefusal.HostPaused, DispatchRefusal.HostPaused;
    /// RescueRefusal.HostPaused once revivals are sent). Also new since 19,
    /// from stage 4a item 7: the welcome may be JoinResult.GameOver (a guest
    /// joining or coming back after the game over, its connection closed),
    /// and a gift may be refused as TradeRefusal.Wrecked or GameOver.
    /// 21: battles (stage 4a item 11): the snapshot carries the viewer's own
    /// battle (BattleSnapshot: the enemy's and every player ship's status
    /// and place, and the elements near the viewer's ship; a part sent
    /// every frame it's in one) and every battle's marker (a part sent when
    /// they change); a ship's flags carry its activity in four bits and
    /// whether it's a wreck; a snapshot holds up to 1024 ships; a guest's
    /// input keeps its Special key (64); the battle notices (ShowBattleNotice:
    /// a battle joined or ended, a wreck, a battle too full, a rescue offered
    /// or made, the game over) and a guest's revival (Revive, refused with a
    /// RescueRefusal) are reliable messages.
    /// 22: a battle carries what drawing it needs (stage 4a item 12): its
    /// camera this frame (with the battle's frames so far and every frame's
    /// scroll added up) and which player ship it followed, its stars'
    /// seed, and each ship's captain, captain's-window keys and element's
    /// crew and life for the status panel.
    /// 23: the host's fleet (stage 4b item 9): the host's ship carries its
    /// fleet ships (ShipSnapshot.Fleet: each one's slot, race, crew and
    /// captain); each battle's marker the race it's against (its enemy
    /// fleet's first ship's); a battle's sheets come before its ships, and
    /// each ship's status carries its captain's window as its code changed
    /// it (the special key's frame the Shofixti steps, the marks of the
    /// Orz's marines and the VUX's limpets, by their sheets there); the host
    /// in a battle with fleet ships carries them and the pick screen
    /// (BattleArmadaSnapshot: each ship's slot, ship, captain, crew and most,
    /// how it came out, whether it has flown and can be picked; the
    /// cursor while choosing); a starbase screen may be the shipyard's list
    /// of ships to build (YardMode.Build, with the race lit). No new
    /// message: the host's shipyard, roster and pick screen run in the
    /// host's own world, and guests have no fleet.
    /// 24: the starbase's drawing shows the host's fleet (stage 4b item 10):
    /// a drawing's ship carries the host's fleet ships (StarbaseShip.Fleet:
    /// each one's slot, race and crew), which the hangar and the status
    /// area's support ships show, and new drawing operations (a ship built
    /// or scrapped behind the hangar's doors, a ship's crew count, the list
    /// of ships to build).
    /// 25: each captain's window's mark carries its ordinal among the
    /// ship's marks (stage 4b item 10, review round 1), so a client draws
    /// exactly the marks newer than the last it drew.
    /// 26: groups of alien ships and meetings with them (stage 3b-1 item
    /// 10): a snapshot's parts are a number, not a byte, and carry the
    /// groups the viewer sees (GroupSnapshot: in hyperspace the encounters
    /// in its span, for its radar and screen, in a system those in its
    /// view; their race, place, frame and vortex, sent as deltas); a player's meeting is sent to
    /// them as a reliable message when it changes (MeetingView: its step,
    /// the race and ships met, where), and their choice at its encounter
    /// screen comes back as one (EncounterChoice, with the meeting's
    /// number); a meeting's talk is a talk's view (VisitStep.Meeting, its
    /// closing lines as VisitStep.Done), its replies chosen as any talk's;
    /// a battle's end carries the battle-won screen's tally (the ships
    /// destroyed and each one's bounty), and a meeting's instant victory
    /// is told as one. Item 9's notices still go in words (BattleNoticeKind.Told).
    /// 27: a meeting's closing lines (stage 3b-1 item 11; the owner's
    /// answer to question 10): a meeting has a step for them
    /// (MeetingStep.Closing, numbered after the talk), its talk's view
    /// showing them with no replies, and the player's client says when
    /// they've gone through them (ClosingDone, with the meeting's number);
    /// the closing lines are no longer a VisitStep.Done view. A meeting's
    /// view carries the battle's planet (MeetingView.Well), whose gravity
    /// well the encounter screen draws, and in a system the planet it names
    /// (MeetingView.Named).
    /// 28: Melnorme credits and fuel between players (stage 3b-2 item 3):
    /// a ship's hold carries its Melnorme credits (HoldSnapshot.Credits),
    /// and a gift carries credits and fuel (Gift.Credits, Gift.Fuel, after
    /// the bio data), fuel refused as TradeRefusal.TooFar or NoTankRoom.
    /// 29: the Melnorme's talk (stage 3b-2 item 4): a talk's view carries
    /// the credits the status area shows while it does (SMM_CREDITS) and
    /// the bio data the replier's reply sold, for their cargo display to
    /// count down.
    /// 30: the Zoq-Fot-Pik's two speakers (stage 3b-2 item 5): a talk's
    /// view carries each line's speaker (TalkView.Speakers: the callback
    /// its NPCPhrase_cb named), for the communication screen to switch.
    /// 31: the talks' screen changes (docs/differences.md row 83): a
    /// talk's view carries its communication screen (TalkView.Screen: the
    /// colour map, the ambient animations' flags and the talking animation
    /// as the lines start, and the fades, the ambient animations turned on
    /// or off and the talking stopped or started at the lines they're made
    /// at).
    /// 32: the Talking Pet's mind-control strobe (stage 3b-2 item 10; row
    /// 83): a talk's screen carries a one-shot ambient animation's start as
    /// a change of its own (ScreenChangeKind.AmbientStart), each time the
    /// script starts it, and has one-shot animations off in the flags it
    /// starts with.
    /// 33: story pauses generalised and the talks' intro fades (stage 3c
    /// item 2): a talk's view has a step for a story pause's talk
    /// (VisitStep.Story, numbered last), and its screen carries how it
    /// comes in (TalkScreen.Intro: SetCommIntroMode's mode and time) in the
    /// view whose lines start as it's first drawn.
    /// 34: the fleet missions (stage 3c item 3): the story part carries the
    /// spheres the players know (StorySnapshot.Fleets: each tracked race's
    /// strength and centre, for the status panel's fleet lines), sent when
    /// they change.
    /// 35: the Kohr-Ah's victory (stage 3c item 4): a talk's view has a
    /// step for a story pause's held closing lines (VisitStep.StoryClosing,
    /// numbered last: the Black Ur-Quan's last talk), whose replier's client
    /// says when they've gone through them (StoryClosingDone, with the
    /// view's round); the game over's notice says the Kohr-Ah won
    /// (BattleNotice.KilledAll).
    /// 36: devices held by ships (stage 3c item 5): a ship's hold carries
    /// the devices it holds (HoldSnapshot.Devices), a snapshot every
    /// leaver's container (WorldSnapshot.Containers: its number, leaver's
    /// name, place and devices), and a gift a device (Gift.Device, after
    /// the fuel), refused as TradeRefusal.DeviceTooFar, HasOne or InTalk.
    /// 37: the story worlds' reports and pickups (stage 3c item 5, part 2):
    /// a lander report carries the entry of its table shown (the ShowReport
    /// RPC's entry, between the table and who found it), and a surface
    /// element the story worlds' energy node sheets (SurfaceSheet's values
    /// after Moonbase).
    /// 38: Fwiffo on Pluto (stage 3c item 7, review round 2): a landing
    /// can be refused as the ship is in a talk or a battle in orbit
    /// (DispatchRefusal.InTalk, numbered last, in LandingRefused).
    /// 39: the menus and the devices (stage 3c item 8): a client asks the
    /// host to use a device (UseDevice, its number), and the host answers what
    /// came of it (DeviceUsed, a DeviceOutcome); a game over's notice may say
    /// the host's ship set off the Utwig bomb (BattleNotice.Bomb).
    /// 40: QuasiSpace (stage 3c item 9): a ship's ARILOU_SPACE_SIDE in its
    /// flags (bits 10 and 11) and its spawner's portal (its counter and
    /// place, three more numbers); a star entry says what it spins into
    /// (EntryKind) and where (a crossing's place); a container says whether
    /// it's in QuasiSpace; DeviceOutcome.Portal (the spawner used).
    /// 41: the hypnotised ship's own journey (stage 3c item 10, the owner's
    /// decision of 2026-11-29): the host sends its player their journey as
    /// a reliable message when it changes (ShowJourney: -1 for none, 0 while
    /// their screen fades, else the captain's log's entries shown); once its
    /// fade is done the ship is in no snapshot.
    /// 42: the Chmmr (stage 3c item 11): DeviceOutcome.ChmmrFreed (the Sun
    /// Device's flash at the Chmmr's world, their talk begun) where
    /// FlashChmmrLater was, and DeviceOutcome.Later gone (the values after
    /// it one lower).
    /// 43: the Chmmr, review round 2: a gift may be refused as
    /// TradeRefusal.BombShipHeld (to or from the bomb ship held by the
    /// starbase while its visit waits).
    /// 44: a ship's status sends its captain's window's special frame as
    /// is (BattleShipStatus.CaptainSpecial: DrawCaptainsWindow's 12 for a
    /// ship whose code keeps none), so 0 is the frame 0 a Glory Device
    /// counter wraps to on Tanaka's 15-frame window, no longer "none".
    /// 45: the victory (the endgame plan's item 6): a battle notice of its
    /// own (BattleNoticeKind.Victory), the game over won for everyone,
    /// carrying the host's flagship's slots (BattleNotice.Flagship) for the
    /// ending's slides; a join refused after it says so (JoinResult.GameOver's words).
    /// 46: the intro (the endgame plan's item 9): a guest's hello says
    /// whether its client plays the intro; a first join whose client does
    /// is welcomed as JoinResult.Intro (new, numbered last), no ship made,
    /// and once the intro has ended there (IntroShown, a new message) its
    /// ship joins and a second welcome (Joined) comes; the game's end
    /// meanwhile is told it (the victory's or the game over's notice).
    /// 47: the handshake (the hello and every welcome) is raw packets, not
    /// RPCs, each starting with its sender's version (<see cref="EncodeHandshake{T}"/>),
    /// so a client of another version is told of the mismatch: Godot numbers
    /// a node's RPCs by their sorted names and calls one only with its exact
    /// argument count, so with RPCs a hello whose arguments changed (46's
    /// intro flag) never reached the host's version check, and a welcome
    /// sent after an RPC was added (46's IntroShown) reached another method
    /// or none. Clients before 47 still get no answer from a 47 host; their
    /// connections are closed after <see cref="Session.HostSession.HelloSeconds"/> (audit finding F10).
    /// 48: a talk's view carries the round its lines are the answer to
    /// (TalkView.LinesRound), a set of replies offered afresh under the same
    /// lines (the Melnorme's "buy" once credits are given, audit finding F18)
    /// keeping them from being played again.
    /// 49: a battle ship's status carries its arrival (each spawn, a
    /// Pkunk's rebirth: BattleShipStatus.Arrival), so a client tells a ship
    /// come in afresh though every snapshot through the change was lost
    /// (audit finding F44).
    /// 50: a docked player's starbase view counts the Save/Loads chosen
    /// (StarbaseView.GameMenus), which open the player's game menu (stage 6a
    /// item 3), a guest's too.
    /// 51: loading in a session (stage 6a item 4): the host tells each guest
    /// it has loaded a saved game (GameLoaded, reliable, with the load's
    /// number, <see cref="Session.HostSession.Game"/>), and the guest, its
    /// game and screens reset, says hello again on the same connection, the
    /// hello carrying that number (<see cref="Hello.Game"/>), to rejoin
    /// through the join path; each snapshot (ReceiveSnapshot's second
    /// argument) and each guest's input (SendInput's fourth) carry the load's
    /// number too, so neither side takes the old game's for the new one's,
    /// and so does every welcome (<see cref="Welcome.Game"/>), which a client
    /// joining after a load takes up; a guest's device use and its answer
    /// carry it as well (UseDevice's second argument, DeviceUsed's second).
    /// 52: the in-game Settings (stage 6a item 8): a guest's rename
    /// (RenameShip) is one name at a time, the captain's or the flagship's,
    /// an empty one a name (UQM's), with the load's number, taken wherever
    /// the game menu opens, not only docked; a starbase drawing's
    /// FlagshipName says which of its two places it draws
    /// (<see cref="Starbase.ScreenOp.InStatusArea"/>).
    /// 53: the autopilot on the wire (stage 6b item 2): a player's star map
    /// messages (StarMap, reliable, with the load's number: the map opened
    /// or closed, the autopilot set to a point or cleared,
    /// <see cref="World.StarMapMessage"/>), which the host checks
    /// (<see cref="World.GameWorld.OnStarMap"/>), answering nothing (the
    /// snapshot shows what came of it); each ship's snapshot carries its
    /// autopilot (<see cref="World.ShipSnapshot.Autopilot"/>, two numbers
    /// after the portal's).
    /// 54: the spheres (stage 6b item 4): the story part carries the actual
    /// spheres of the races the story tracks (StorySnapshot.Spheres, the
    /// strength 0 for one gone; stage 3c's known ones before), and a
    /// snapshot carries the viewer's own known spheres (a part of its own,
    /// WorldSnapshot.Spheres, sent only to that player when they change);
    /// the map-opened message updates them on the host outside QuasiSpace.
    /// 55: the sounds on the wire (stage 6c item 4): a battle's elements
    /// carry their numbers in the battle (BattleElementSnapshot.Id, each from
    /// the last's), and the battle the sounds, stops and ditties of its last
    /// few frames (BattleSnapshot.Sounds, after the elements: the banks, then
    /// each frame's, by its number from the camera's); a surface its
    /// viewer's lander's sounds (SurfaceSnapshot.Sounds, after its
    /// elements); a talk's view its song and each line's voice clips
    /// (TalkView.Song and Clips, after its screen).
    /// 56: how a talk's lines were put together (stage 6c item 8): each
    /// line's parts, their lengths in its text with their voice clips
    /// (TalkView.Parts), where its clips' names alone were.
    /// 57: guests in Super Melee (stage 6d item 8): the welcome says what
    /// the host plays (<see cref="Welcome.Mode"/>), and a melee's guests are
    /// sent it as it stands (MeleeState, reliable) and its battle's frames
    /// (MeleeFrame, unreliable), and send what they ask for (MeleeRequest,
    /// reliable) and their keys (MeleeKeys, unreliable), all in
    /// <see cref="MeleeCodec"/>'s bytes. A story game's messages are as they were.
    /// 58: two players at one keyboard in a melee (stage 6d item 9): a
    /// guest may have both sides, each taken and left by itself
    /// (MeleeRequest.Sit with the second player's name, and Stand with its
    /// side), and each player's second one's name is with theirs (MeleePlayer.Second).
    /// 59: a talk's lines paged as UQM's Left and Right page them
    /// (TalkPage.Back, Forward and Last), where Left played them all again.
    /// 60: a lander's flight from its ship and back is part of its visit
    /// (<see cref="Planetside.LanderPhase"/>'s Launching and Returning), and
    /// a lander that takes off with a report waits for its player to have
    /// read it (ReportRead, reliable, empty).
    /// 61: a wreck with something else in its place: a rescue's offer says
    /// what there is to choose from (<see cref="Session.BattleNotice.Things"/>),
    /// and the player's choice other than a wreck is sent (ChoosePlace,
    /// reliable), refused as a revival is (RescueRefusal.Moved, new).
    /// </summary>
    public const int Version = 61;
    public const int DefaultPort = 24642;

    /// <summary>
    /// A port's number from a command line: 1 to 65535, or an
    /// <see cref="ArgumentException"/> naming <paramref name="what"/>.
    /// </summary>
    public static int ParsePort(string text, string what) =>
        int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int port)
        && port is >= 1 and <= 65535
            ? port
            : throw new ArgumentException($"{what}'s port is a number from 1 to 65535, not \"{text}\"");

    /// <summary>
    /// An address as a message shows it before ":port": an IPv6 address in
    /// brackets, so it reads back as --join takes it (audit finding F37's
    /// review).
    /// </summary>
    public static string AddressText(string address) => address.Contains(':') ? $"[{address}]" : address;

    /// <summary>
    /// --join's HOST[:PORT] (audit finding F37): a name or IPv4 address with
    /// an optional port after its colon; an IPv6 address bare (its colons
    /// its own, no port) or in brackets with an optional port after them
    /// (<c>[::1]:5000</c>). The port null when not given. A problem is an
    /// <see cref="ArgumentException"/> naming <paramref name="what"/> (the
    /// option, or the join screen's "The host": stage 6a item 6).
    /// </summary>
    public static (string Address, int? Port) ParseJoinTarget(string target, string what = "--join")
    {
        if (target.StartsWith('['))
        {
            int close = target.IndexOf(']');
            if (close < 2)
                throw new ArgumentException($"{what}'s address \"{target}\" has no closing ]");
            string inside = target[1..close], rest = target[(close + 1)..];
            if (rest.Length == 0)
                return (inside, null);
            if (rest[0] != ':')
                throw new ArgumentException($"{what}'s address \"{target}\" has something after its ] that isn't :PORT");
            return (inside, ParsePort(rest[1..], what));
        }
        int colon = target.IndexOf(':');
        if (colon < 0)
            return (target, null);
        if (target.IndexOf(':', colon + 1) >= 0)
            return (target, null);   // a bare IPv6 address: its colons are its own
        if (colon == 0)
            throw new ArgumentException($"{what}'s address \"{target}\" has no host before its port");
        return (target[..colon], ParsePort(target[(colon + 1)..], what));
    }

    /// <summary>
    /// "None" for a view sent by RPC (no talk, not docked): one zero byte,
    /// as Godot's RPC doesn't deliver an empty byte array (the call fails
    /// on arrival, "Method not found"). No view's encoding starts with 0.
    /// </summary>
    public static byte[] NoView => new byte[] { 0 };

    /// <summary>Whether an RPC's view is <see cref="NoView"/> (or empty).</summary>
    public static bool IsNoView(ReadOnlySpan<byte> data) => data.Length == 0 || data is [0];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };

    /// <summary>
    /// The host's answer to a hello. <paramref name="Game"/>: the host's
    /// game, as the number of saved games it has loaded in the session
    /// (HostSession.Game, stage 6a item 4), which the client's snapshots and
    /// input are then of: a client joining after a load (a new connection,
    /// a reconnect, one whose hello was on its way at the load) takes it up.
    /// <paramref name="Mode"/>: what's played there, which the client's
    /// game is then too (stage 6d item 8).
    /// </summary>
    public sealed record Welcome(JoinResult Result, string PlayerId, int InputDelayFrames, string Message, int Game = 0,
        GameMode Mode = GameMode.Story);

    /// <summary>
    /// A client's hello: its stable player id, its name, and whether it plays
    /// the intro at a first join (the endgame plan's item 9). Its version
    /// comes before it in the packet (<see cref="EncodeHandshake{T}"/>).
    /// <paramref name="Game"/>: after the host has loaded a saved game in the
    /// session (stage 6a item 4), the load's number the client was told
    /// (GameLoaded), so the host takes the hello as the rejoin it asked for
    /// and drops one answering an earlier load; 0 at a connection's first
    /// hello, where the host doesn't read it.
    /// </summary>
    public sealed record Hello(string PlayerId, string Name, bool Intro, int Game = 0);

    /// <summary>
    /// What a guest is told as the host loads a saved game in the session
    /// (stage 6a item 4, the stage 6 plan's rule 4), before the welcome of
    /// its rejoin.
    /// </summary>
    public const string LoadedNotice = "The host loaded a saved game.";

    /// <summary>
    /// A handshake message (<see cref="Hello"/> or <see cref="Welcome"/>) as
    /// a raw packet (SceneMultiplayer.SendBytes, not an RPC): this side's
    /// version as four little-endian bytes, then the message as JSON. The
    /// version leads, and is read before anything else, so it can be checked
    /// whatever else in the protocol, the message's shape included, has
    /// changed (protocol 47). Keep it so. <paramref name="version"/> is
    /// <see cref="Version"/> but for testing (--hello-version, a build
    /// claiming another version, to try the mismatch).
    /// </summary>
    public static byte[] EncodeHandshake<T>(T message, int version = Version)
    {
        byte[] body = Encode(message);
        var packet = new byte[4 + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(packet, version);
        body.CopyTo(packet, 4);
        return packet;
    }

    /// <summary>A handshake packet's version, or null for one too short to have one.</summary>
    public static int? HandshakeVersion(ReadOnlySpan<byte> packet) =>
        packet.Length >= 4 ? BinaryPrimitives.ReadInt32LittleEndian(packet) : null;

    /// <summary>A handshake packet's message, read only once its version is this side's (<paramref name="version"/>, as <see cref="EncodeHandshake{T}"/>'s).</summary>
    public static T DecodeHandshake<T>(byte[] packet, int version = Version) =>
        HandshakeVersion(packet) == version
            ? Decode<T>(packet[4..])
            : throw new InvalidDataException("Not a handshake of this version.");

    /// <summary>The words of a version mismatch, as the host and the client each say it.</summary>
    public static string VersionMismatch(int host, int client) => $"Version mismatch: host {host}, you {client}.";

    /// <summary>The longest player id and name, in characters (an id as gifts take it, <see cref="Gift.MaxId"/>).</summary>
    public const int MostIdChars = Gift.MaxId, MostNameChars = 64;

    /// <summary>
    /// What's wrong with a player id and name, or null: an id from 1 to <see cref="MostIdChars"/> characters, a
    /// name of at most <see cref="MostNameChars"/>, neither with a control character (audit finding F62). The host
    /// refuses a hello's that aren't; the client checks its own before it says hello.
    /// </summary>
    public static string? PlayerProblem(string id, string name) =>
        id.Length is 0 or > MostIdChars ? $"A player id has 1 to {MostIdChars} characters, not {id.Length}."
        : name.Length > MostNameChars ? $"A player name has at most {MostNameChars} characters, not {name.Length}."
        : id.Any(char.IsControl) || name.Any(char.IsControl) ? "A player id or name has a control character."
        : null;

    /// <summary>
    /// A welcome packet as the client reads it: one from a host of another
    /// version is a refusal saying so, its message not read (its shape may
    /// differ); a malformed one throws <see cref="InvalidDataException"/>.
    /// <paramref name="mine"/>: this side's version, as <see cref="EncodeHandshake{T}"/>'s.
    /// </summary>
    public static Welcome ReadWelcome(byte[] packet, int mine = Version)
    {
        int version = HandshakeVersion(packet) ?? throw new InvalidDataException("A welcome too short to have a version.");
        if (version != mine)
            return new Welcome(JoinResult.Full, "", 0, VersionMismatch(version, mine));
        Welcome welcome;
        try
        {
            welcome = DecodeHandshake<Welcome>(packet, mine);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"A bad welcome: {e.Message}", e);
        }
        // What the client acts on (audit finding F59): a known result, its id and message there, a delay not negative.
        if (!Enum.IsDefined(welcome.Result) || !Enum.IsDefined(welcome.Mode) || welcome.PlayerId is null || welcome.Message is null || welcome.InputDelayFrames < 0)
            throw new InvalidDataException("A bad welcome.");
        return welcome;
    }

    public static byte[] Encode<T>(T message) => JsonSerializer.SerializeToUtf8Bytes(message, Options);

    public static T Decode<T>(byte[] bytes) =>
        JsonSerializer.Deserialize<T>(bytes, Options) ?? throw new InvalidDataException("Empty message.");

    /// <summary>
    /// A join's answer to a guest whose escort is aboard the hypnotised
    /// host's flagship (stage 3c item 10, the owner's decision of
    /// 2026-11-29): it undocks later, the log saying no more.
    /// </summary>
    public static string DescribeAboard(JoinResult result) => result == JoinResult.Rejoined
        ? "Welcome back. Your escort is aboard the flagship."
        : "Joined. Your escort is aboard the flagship.";

    /// <summary>
    /// A join's answer in words; <paramref name="loss"/>: how a game over
    /// came (GameWorld.Loss), or <paramref name="won"/>: the victory ended it
    /// (GameWorld.Won, the endgame plan's item 6); <paramref name="maxPlayers"/>:
    /// the players the host's game seats (GameSettings.MaxPlayers), which a
    /// full game's words say (stage 6a item 6).
    /// </summary>
    public static string Describe(JoinResult result, GameLoss loss = GameLoss.None, bool won = false,
        int maxPlayers = GameSettings.DefaultMaxPlayers) => result switch
    {
        JoinResult.GameOver when won => VictoryRefusal,
        JoinResult.Joined => "Joined. Your escort is undocking from the flagship.",
        JoinResult.Intro => IntroWelcome,
        JoinResult.Rejoined => "Welcome back. Your ship is where you left it.",
        JoinResult.AlreadyPresent => "That player is already connected.",
        JoinResult.Full => Full(maxPlayers),
        JoinResult.GameOver => loss switch
        {
            GameLoss.Surrendered => "The game is over: the flagship surrendered.",
            GameLoss.KohrAhVictorious => "The game is over: the Kohr-Ah have destroyed every race.",
            GameLoss.UtwigBomb => "The game is over: the flagship set off the Utwig bomb.",
            _ => "The game is over: the flagship was lost.",
        },
        _ => result.ToString(),
    };

    /// <summary>A full game's words, with the players it seats (stage 6a item 6: the host's MaxPlayers).</summary>
    public static string Full(int maxPlayers) => $"The game is full ({maxPlayers} player{(maxPlayers == 1 ? "" : "s")}).";

    /// <summary>A join's welcome to Super Melee (stage 6d item 8).</summary>
    public const string MeleeWelcome = "You're in the host's Super Melee, watching. Choose a side's control to play it.";

    /// <summary>A first join's welcome while its player watches the intro (the endgame plan's item 9).</summary>
    public const string IntroWelcome = "Joined. The intro plays first; your escort joins when it ends.";

    /// <summary>A join refused after the victory (late guests, the endgame plan's item 6), in words.</summary>
    public const string VictoryRefusal = "The game is over: the Sa-Matra is destroyed and the war is won.";

    /// <summary>A refused join closes the connection.</summary>
    public static bool Accepted(JoinResult result) => result is JoinResult.Joined or JoinResult.Rejoined or JoinResult.Intro;

    /// <summary>What a guest does with a welcome.</summary>
    public enum WelcomeAction { Join, Leave, Ignore }

    /// <summary>
    /// What a guest does with a welcome: an accepted first welcome joins it,
    /// a refused one ends it; once in the game, a later welcome (the answer
    /// to a repeated hello) changes nothing, and the host keeps the player on
    /// the connection. While it watches the intro before its first join
    /// (<paramref name="watchingIntro"/>, the endgame plan's item 9), the
    /// welcome its end brings joins it.
    /// </summary>
    public static WelcomeAction OnWelcome(Welcome welcome, bool alreadyIn, bool watchingIntro = false) =>
        alreadyIn && !watchingIntro ? WelcomeAction.Ignore
        : Accepted(welcome.Result) ? WelcomeAction.Join : WelcomeAction.Leave;
}
