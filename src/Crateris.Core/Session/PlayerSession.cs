// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.RegularExpressions;
using Crateris.Core.Comm;
using Crateris.Core.Starbase;
using Crateris.Core.Content;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>Which screen the local player sees.</summary>
public enum PlayerScreen
{
    Hyperspace,
    System,
    Orbit,
    Planetside,

    /// <summary>The communication screen: a talk this player is in, or watches in a story pause (<see cref="PlayerSession.TalkShown"/>).</summary>
    Comm,

    /// <summary>A battle this player's ship is in (fighting, or watching once destroyed): <see cref="PlayerSession.Battle"/>.</summary>
    Battle,

    /// <summary>
    /// The game is over, the flagship lost or surrendered
    /// (<see cref="PlayerSession.GameOver"/>), or won (<see cref="PlayerSession.Won"/>,
    /// the endgame plan's item 6: the ending's slides, items 7 and 8, then
    /// the credits and the out-takes, item 10; the victory's words only if
    /// those can't be played).
    /// </summary>
    GameOver,

    /// <summary>Docked at the allied starbase: its menu, outfitting or the shipyard (<see cref="PlayerSession.Starbase"/>).</summary>
    Starbase,

    /// <summary>
    /// A meeting's encounter screen (stage 3b-1 item 10, <see cref="PlayerSession.Meeting"/>):
    /// the group's ships, Hail or Attack; also a meeting's talk whose view
    /// hasn't come yet. Drawn as UQM's since item 11 (its menu: <see cref="EncounterMenu"/>).
    /// </summary>
    Encounter,

    /// <summary>
    /// The battle-won screen (UninitEncounter's tally, stage 3b-1 item 11:
    /// <see cref="PlayerSession.Tally"/>), after a battle this player was in
    /// at its win: the ship waits until it's over.
    /// </summary>
    BattleWon,

    /// <summary>
    /// The captain's log on black (the owner's decision of 2026-11-29, stage
    /// 3c item 10): this player's ship is on its journey to the Ur-Quan,
    /// gone from every other screen; its entries (<see cref="PlayerSession.Journey"/>)
    /// come one each game day. The game over and a story talk are shown over it.
    /// </summary>
    HypnosisLog,

    /// <summary>
    /// The intro's slides (the endgame plan's item 9): at a new game on the
    /// host's screen, the game waiting for it, and on a guest's first join on
    /// theirs, before their ship joins (<see cref="PlayerSession.IntroPlaying"/>).
    /// Only the game's end is shown over it.
    /// </summary>
    Intro,
}

/// <summary>
/// The local player's side of a game, the same for the host and a guest,
/// without Godot: the latest snapshot, what the player's keys (or a test
/// script) send, the orbit screen's menus for the current visit, the
/// undocking scene of a first-time guest, notices, which screen to show,
/// and the status text. The Godot layer feeds it keys, time and snapshots,
/// and draws what it says.
/// </summary>
public sealed partial class PlayerSession
{
    /// <summary>How long a notice shows, in seconds.</summary>
    public const double NoticeSeconds = 6;

    /// <summary>How many frames the action key is held after Navigate is chosen, so a lost packet can't lose it.</summary>
    public const int LeaveFrames = 4;

    /// <summary>The placeholder undocking scene's length (a message), in world frames.</summary>
    public const int UndockFrames = 2 * GameClock.FramesPerSecond;

    private readonly SystemCatalog _systems;
    private readonly Names? _names;
    private readonly InputScript? _script;
    private readonly Dictionary<string, Activity> _seenActivity = new();
    private int _leaveFrames;
    private (int X, int Y)? _landingSite;
    private readonly Queue<int> _discards = new();
    private bool _landingAsked;   // sent, not yet down or refused: the menu takes no keys
    private LanderPhase? _seenLanderPhase;
    private bool _wasSweeping;
    private int _undockFrames = -1;
    private double _time;
    private List<(string Text, double Until)> _notice = new();

    /// <param name="names">Star and world names for the status (null: by number).</param>
    /// <param name="entryFrameCount">The hyperspace flagship sheet's frame count, for star entries.</param>
    public PlayerSession(SystemCatalog systems, Names? names, string playerId, int entryFrameCount, InputScript? script = null)
    {
        _systems = systems;
        _names = names;
        PlayerId = playerId;
        _script = script;
        if (script is not null)
            script.IntroPlaying = () => IntroPlaying;   // intro:N steps (a fresh session for a loaded game takes it over)
        _entryFrameCount = entryFrameCount;
        Entries = new StarEntryTracker(systems.Map, entryFrameCount);
    }

    private readonly int _entryFrameCount;

    /// <summary>
    /// The game this session shows: 0 for the one the host's session started
    /// with, else the number of the host's load it was told of (stage 6a
    /// item 4: <see cref="HostSession.Game"/>). Snapshots of another game are dropped.
    /// </summary>
    public int Game { get; private set; }

    /// <summary>
    /// The host has loaded a saved game in the session (stage 6a item 4, the
    /// stage 6 plan's rule 4): this player's side of the old game goes, a
    /// fresh session for <paramref name="game"/> in its place: no snapshot,
    /// screen, talk, meeting, battle, starbase, menu (the game menu, its
    /// save/load screen, "Really Quit?", the flight and orbit menus), giving
    /// or rescue screen, intro, notice or request waiting for the host is
    /// kept. What belongs to the player and the program stays: the player's
    /// id, the script (where it has got to), the sounds heard and waiting
    /// (<see cref="Heard"/>, the old game's battle ended in them), the string tables, the costs'
    /// scale, the landing site's start, the status line, the guests' count
    /// and those listening to the log, the giving screen's close and the
    /// rescue screen's opening. The host's game sets the roster and pick
    /// screen of the new world. The new session says the host loaded a game
    /// (<see cref="Protocol.LoadedNotice"/>).
    /// </summary>
    public PlayerSession ForLoadedGame(int game)
    {
        var fresh = new PlayerSession(_systems, _names, PlayerId, _entryFrameCount, _script)
        {
            Game = game,
            StringTables = StringTables,
            ModuleCostScale = ModuleCostScale,
            SiteStart = SiteStart,
            Status = Status,
            NameFits = NameFits,
            Joystick = Joystick,
            SoundOn = SoundOn,
            MusicOn = MusicOn,
            StarMapMessageFits = StarMapMessageFits,
            BattleRaceName = BattleRaceName,
        };
        fresh._guestCount = _guestCount;
        fresh.Logged = Logged;
        fresh.TradeClosed = TradeClosed;
        fresh.RescueOpened = RescueOpened;
        HearTheGameEnd();
        fresh.Heard = Heard;   // (the old battle's end, and any cue not yet taken)
        fresh.Notify(Protocol.LoadedNotice);
        return fresh;
    }

    /// <summary>
    /// The game the host's welcome names (<see cref="Protocol.Welcome.Game"/>,
    /// stage 6a item 4), taken up by a session that has shown no game yet: a
    /// client joining after the host loaded a saved game in the session (a
    /// new connection, a reconnect, one whose hello was on its way at the
    /// load). False, nothing changed, once a snapshot is held: a session that
    /// has shown a game moves to another only by <see cref="ForLoadedGame"/>.
    /// </summary>
    public bool TakeUpGame(int game)
    {
        if (game == Game)
            return true;
        if (Snapshot is not null)
            return false;
        Log($"The host's game is load {game}");
        Game = game;
        return true;
    }

    private string _playerId = "";

    /// <summary>The local player's id (a host that loads a save takes the save's).</summary>
    public string PlayerId
    {
        get => _playerId;
        set
        {
            _playerId = value;
            Me = Snapshot?.Ships.FirstOrDefault(s => s.Id == value);
        }
    }

    public WorldSnapshot? Snapshot { get; private set; }

    /// <summary>The local player's ship in the snapshot (found once for each snapshot).</summary>
    public ShipSnapshot? Me { get; private set; }

    /// <summary>
    /// The groups of alien ships this player sees (stage 3b-1 item 10:
    /// <see cref="GroupSnapshot.SeenBy"/>; a guest is sent only these, the
    /// host's own snapshot has every one): the same list the views draw since item 11.
    /// </summary>
    public IReadOnlyList<GroupSnapshot> Groups => GroupSnapshot.SeenBy(Snapshot, PlayerId);

    /// <summary>Whether the local player's entry into a star is playing.</summary>
    public bool Entering => Me != null && Entries.Playing(Me.Id);

    /// <summary>The entries into stars playing in the snapshot.</summary>
    public StarEntryTracker Entries { get; }

    /// <summary>The orbit screen's menus for the current visit to a world, or null when not in orbit.</summary>
    public OrbitMenu? OrbitMenu { get; private set; }

    /// <summary>What the orbit screen last said (an item that comes later, a refusal, leaving).</summary>
    public string OrbitMessage
    {
        get => _orbitMessage;
        private set => (_orbitMessage, _orbitMessageUntil) = (value, _messageTime + MessageSeconds);
    }

    private string _orbitMessage = "", _flightMessage = "", _status = "";
    private double _orbitMessageUntil, _flightMessageUntil, _statusUntil;

    // The message lines' clock: it stands while nothing shows them (the intro, MessagesHidden), what's said meanwhile kept for after.
    private double _messageTime;

    /// <summary>Whether the message lines are out of sight (the main menu's host screen, an error's), set by the Godot layer: their time stands meanwhile.</summary>
    public bool MessagesHidden { get; set; }

    /// <summary>How long the message lines show a menu's message and a changed <see cref="Status"/>.</summary>
    public const double MessageSeconds = 8;

    /// <summary>
    /// The hyperspace or system menu while it's open (stage 3c item 8; the
    /// plan's question 4): opened by Esc in flight, closed by its Navigate,
    /// or as the ship leaves flight (a talk, a battle, orbit, docking, a
    /// star entered or left, a wreck). Null otherwise. While it's open the
    /// ship gets no keys.
    /// </summary>
    public FlightMenu? FlightMenu { get; private set; }

    /// <summary>What the hyperspace or system menu last said.</summary>
    public string FlightMessage
    {
        get => _flightMessage;
        private set => (_flightMessage, _flightMessageUntil) = (value, _messageTime + MessageSeconds);
    }

    /// <summary>
    /// The screen in view: <see cref="Screen"/>, but the flight's still
    /// while the red alert holds the encounter screen
    /// (<see cref="EncounterHeld"/>: InitEncounter draws nothing till the
    /// sting is over, all of the flight's screen staying up as it was:
    /// <see cref="FlightSnapshot"/>).
    /// </summary>
    public PlayerScreen ShownScreen => Screen != PlayerScreen.Encounter || !EncounterHeld ? Screen
        : Me?.SystemStar is not null ? PlayerScreen.System : PlayerScreen.Hyperspace;

    /// <summary>
    /// The snapshot the flight's screen is drawn from (its view and its
    /// radar): the newest, or once a meeting has begun, the last of the
    /// flight to it, so the picture stands still through the red alert, as
    /// UQM's does (the status area's gauges and date go on, the world not
    /// waiting).
    /// </summary>
    public WorldSnapshot? FlightSnapshot => FlightStill ? _flight!.Value.Snapshot : Snapshot;

    /// <summary>
    /// Whether <see cref="FlightSnapshot"/> stands still at a meeting. The
    /// player's own ship isn't on a still hyperspace picture: it has spun
    /// into the group it met (unhyper_transition's NO_PRIM on the spin's last frame).
    /// </summary>
    public bool FlightStill => Me is { Activity: Activity.Talk } me && _flight is { } last && last.Star == me.SystemStar;

    /// <summary>The entries into stars on the flight's screen: <see cref="Entries"/>, or on a still picture those of its frame.</summary>
    public StarEntryTracker FlightEntries
    {
        get
        {
            if (!FlightStill)
                return Entries;
            if (_stillEntries is null)
                (_stillEntries = new StarEntryTracker(_systems.Map, _entryFrameCount)).Observe(_flight!.Value.Snapshot);
            return _stillEntries;
        }
    }

    private StarEntryTracker? _stillEntries;

    // The last snapshot with the player's ship flying, and the system it flew in; null once it's anywhere but there or in a talk.
    private (WorldSnapshot Snapshot, int? Star)? _flight;

    /// <summary>
    /// Whether this player's radar is drawn (stage 6b item 8, co-op rule
    /// 13): on the hyperspace screen, QuasiSpace's too (SeedUniverse draws
    /// it every hyperspace frame, through a meeting's and a star's spin),
    /// while their flight menu is closed: its box is drawn where the radar
    /// is (question 23), and the star map and the game menu open from it.
    /// </summary>
    public bool RadarShown => Me is not null && ShownScreen == PlayerScreen.Hyperspace && FlightMenu is null && !StarMapOpen
        && GameMenu is null;

    /// <summary>
    /// Whether the system's menu stands in the status area with nothing lit
    /// (DrawMenuStateStrings (PM_STARMAP, -NAVIGATION)): all through a
    /// system's flight, till Esc opens it (<see cref="FlightMenu"/>). In
    /// hyperspace the radar is there instead (<see cref="RadarShown"/>).
    /// </summary>
    public bool SystemMenuIdle => Me is { Wrecked: false } && ShownScreen == PlayerScreen.System && FlightMenu is null && GameMenu is null;

    /// <summary>
    /// Whether the player's ship is still coming into orbit on their screen
    /// (LoadPlanet: the world made, then zooming in): the orbit menu isn't
    /// up yet and takes no key. The client sets it each frame; a headless
    /// one, which shows nothing, never does.
    /// </summary>
    public bool OrbitArriving { get; set; }

    // Where the flight menu was opened: the system's star, or -1 in hyperspace, -2 in QuasiSpace (stage 3c item 9).
    private int _flightPlace;

    private static int FlightPlace(ShipSnapshot me) => me.SystemStar ?? (me.InQuasiSpace ? -2 : -1);

    /// <summary>The menu open now with a Manifest: the orbit menu, or the hyperspace or system menu; null if neither.</summary>
    public ShipMenu? OpenMenu => (ShipMenu?)OrbitMenu ?? FlightMenu;

    /// <summary>Whether the ship is flying in hyperspace or a system (not entering a star, nor a wreck), where Esc opens the menu.</summary>
    private bool InFlight => Me is { Wrecked: false } me && me.Activity is Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem
        && !Entering;

    // The device whose use is to be asked of the host (once), and whether an answer is awaited: the list takes no keys till then.
    private int? _deviceToUse;
    private bool _deviceAsked;

    /// <summary>Whether a device's use has been asked of the host and its answer hasn't come: the Devices list waits.</summary>
    public bool DeviceAsked => _deviceAsked;

    /// <summary>The device the player chose to use, to ask the host once (it answers with <see cref="DeviceUsed"/>); null if none is waiting.</summary>
    public int? TakeDeviceUse()
    {
        var device = _deviceToUse;
        _deviceToUse = null;
        return device;
    }

    /// <summary>
    /// The host's answer to a device's use: a use closes the Devices list,
    /// back at the Manifest (DoManipulateDevices leaves the list on a
    /// success; a talk begun takes the ship out of flight, which closes the
    /// hyperspace or system menu); the portal spawner's closes the menu
    /// altogether, the ship spinning into its portal (stage 3c item 9:
    /// DoHyperspaceMenu's PORTAL_COUNTER test); the Sun Device's flash plays on this
    /// screen (<see cref="Flash"/>); anything else is said, the list staying open.
    /// An answer for another game (<paramref name="game"/>, the load's number:
    /// asked before the host loaded a saved game in the session, stage 6a
    /// item 4) is dropped: this session never asked it.
    /// </summary>
    public void DeviceUsed(DeviceOutcome outcome, int game = 0)
    {
        if (game != Game)
        {
            Log($"Device used: {outcome}, an answer for load {game}, not this game's ({Game}): dropped");
            return;
        }
        _deviceAsked = false;
        Log($"Device used: {outcome}");
        // DoManipulateDevices: MENU_SOUND_INVOKED on a use (the Sun Device's played by InvokeDevice, before its flash),
        // MENU_SOUND_FAILURE else; the co-op's own refusals too (stage 6c item 7).
        Sound(outcome is DeviceOutcome.Used or DeviceOutcome.Portal or DeviceOutcome.Flash or DeviceOutcome.ChmmrFreed
            ? MenuSound.Invoked : MenuSound.Failure);
        if (outcome == DeviceOutcome.Portal && FlightMenu is not null)
        {
            FlightMenu = null;
            FlightMessage = "";
            _waitForRelease = true;   // the key that chose it isn't the ship's
            Log("Back to flight: the portal opens");
            return;
        }
        string message = DeviceMessage(outcome);
        if (outcome is DeviceOutcome.Used or DeviceOutcome.Flash or DeviceOutcome.ChmmrFreed)
            OpenMenu?.CloseDevices();
        // The Sun Device's flash; at the Chmmr's world their talk begins under it, which the screen comes back to
        // from the white (stage 3c item 11: UQM's CIM_FADE_IN_SCREEN from the flash's white).
        if (outcome is DeviceOutcome.Flash or DeviceOutcome.ChmmrFreed)
            _flashFrom = _time;
        if (OrbitMenu is not null)
            OrbitMessage = message;
        else
            FlightMessage = message;
    }

    /// <summary>What a device's use came to, in words.</summary>
    public static string DeviceMessage(DeviceOutcome outcome) => outcome switch
    {
        DeviceOutcome.Used => "",
        DeviceOutcome.Portal => "",
        DeviceOutcome.Flash => "",
        DeviceOutcome.ChmmrFreed => "",
        DeviceOutcome.Failed => "Nothing happens.",
        DeviceOutcome.NotHeld => "The ship doesn't hold that device.",
        DeviceOutcome.HostShipOnly => "The bomb can be set off only aboard the host's ship.",
        DeviceOutcome.Talking => "Another player is talking to them.",
        _ => "Not now.",
    };

    /// <summary>How long the Sun Device's flash holds the screen (FadeScreen (FadeAllToWhite, ONE_SECOND), then two seconds' sleep): no keys meanwhile.</summary>
    public const double FlashHoldSeconds = 3;

    /// <summary>The flash's whole length: the hold, then FadeAllToColor over two seconds.</summary>
    public const double FlashSeconds = FlashHoldSeconds + 2;

    private double? _flashFrom;

    /// <summary>The seconds since the Sun Device's flash began on this screen (stage 3c item 8), while it plays; null otherwise.</summary>
    public double? Flash => _flashFrom is double t && _time - t < FlashSeconds ? _time - t : null;

    // Whether the flash holds the screen: the menus take no keys.
    private bool FlashHolding => Flash is < FlashHoldSeconds;

    /// <summary>Whether input comes from a script rather than keys.</summary>
    public bool Scripted => _script != null;

    /// <summary>The lasting status line (hosting, connected, an error), set by the Godot layer.</summary>
    public string Status
    {
        get => _status;
        set
        {
            if (value != _status)
                (_status, _statusUntil) = (value, _messageTime + MessageSeconds);
        }
    }

    /// <summary>The notice being shown (a long one's page), or "" once it has run out.</summary>
    public string Notice => _notice.FirstOrDefault(p => _messageTime < p.Until).Text ?? "";

    /// <summary>Whether a first-time guest's undocking scene is showing.</summary>
    public bool Undocking => _undockFrames >= 0 && !UndockDone;

    public bool UndockDone { get; private set; }

    /// <summary>What happened, for the log (read by the network test).</summary>
    public event Action<string>? Logged;

    private void Log(string message) => Logged?.Invoke(message);

    /// <summary>
    /// Shows a one-off message under the status line for a while (and logs
    /// it). One too long for a page (a lander report) is shown a page at a
    /// time (<see cref="NoticePages"/>), each numbered and up for as long as
    /// it takes to read (and for its share of <paramref name="seconds"/>, if
    /// longer), so it doesn't cover the screen.
    /// </summary>
    public void Notify(string message, double seconds = NoticeSeconds)
    {
        var pages = NoticePages(message);
        _notice = new();
        if (pages.Count == 1)
            _notice.Add((pages[0], _messageTime + seconds));   // the message, or it squeezed to fit (its blank lines and runs of spaces)
        else
        {
            double until = _messageTime;
            for (int i = 0; i < pages.Count; ++i)
            {
                until += Math.Max(Math.Max(NoticeSeconds, pages[i].Length / ReadingPace), seconds / pages.Count);
                _notice.Add(($"{pages[i]}\n({i + 1}/{pages.Count})", until));
            }
        }
        Log(message);
    }

    /// <summary>
    /// The short lines a page of a notice is let take, as
    /// <see cref="NoticeLines"/> reckons them (its number one more): two or
    /// three of the message strip's lines when the text has no breaks, and
    /// about all the debug text's column has room for with four players.
    /// </summary>
    public const int NoticePageLines = 9;

    /// <summary>The characters reckoned to a line of the debug text's column (about as many capitals as it holds, wrapped between words).</summary>
    public const int NoticeLineChars = 22;

    /// <summary>How fast a long notice's page is taken to be read, in characters a second.</summary>
    public const double ReadingPace = 20;

    /// <summary>
    /// The lines of that column a notice's text is reckoned to take,
    /// <see cref="NoticeLineChars"/> to a line: an estimate, not a bound
    /// (long words of wide letters wrap to more).
    /// </summary>
    public static int NoticeLines(string text) =>
        text.Split('\n').Sum(line => Math.Max(1, (line.Length + NoticeLineChars - 1) / NoticeLineChars));

    private static bool FitsAPage(string text) => NoticeLines(text) <= NoticePageLines;

    // How a notice too long for a page is split, in turn while a piece is still too long:
    // between paragraphs (one blank line or more; the next one's indent kept), lines,
    // sentences, words, and a word too long for a page into pieces that fit.
    private static readonly (Func<string, IEnumerable<string>> Split, string Joint)[] NoticeSplits =
    {
        (t => Regex.Split(t, @"\n(?:[ \t]*\n)+").Select(p => p.Trim('\n')).Where(p => p.Trim() != ""), "\n\n"),
        (t => t.Split('\n'), "\n"),
        (t => Regex.Split(t, @"(?<=[.!?]) +"), " "),
        (t => t.Split(' ', StringSplitOptions.RemoveEmptyEntries), " "),
        (t => t.Chunk(NoticeLineChars * NoticePageLines).Select(c => new string(c)), ""),
    };

    /// <summary>
    /// A notice's pages: the whole text if it fits on one; otherwise its
    /// paragraphs, together while they fit, one too long for a page split
    /// between its lines, then its sentences, then its words, and a word
    /// too long for a page cut into pieces; blank space alone makes no page.
    /// </summary>
    public static IReadOnlyList<string> NoticePages(string text)
    {
        if (FitsAPage(text))
            return new[] { text };
        var pages = new List<string>();
        var page = new StringBuilder();
        void Add(string piece, string joint)
        {
            if (piece.Trim() == "")
                return;   // no page of blank space
            if (page.Length > 0 && !FitsAPage($"{page}{joint}{piece}"))
            {
                pages.Add(page.ToString());
                page.Clear();
            }
            if (page.Length > 0)
                page.Append(joint);
            page.Append(piece);
        }
        // Each piece of text, split at the level given if too long; the first piece joined as the text is.
        void Split(string part, int level, string joint)
        {
            foreach (string piece in NoticeSplits[level].Split(part))
            {
                if (FitsAPage(piece) || level == NoticeSplits.Length - 1)
                    Add(piece, joint);
                else
                    Split(piece, level + 1, joint);
                joint = NoticeSplits[level].Joint;
            }
        }
        Split(text.Replace("\r\n", "\n"), 0, "");
        if (pages.Count == 0 && page.Length == 0)
            return new[] { text };   // nothing but blank space
        if (page.Length > 0)
            pages.Add(page.ToString());
        return pages;
    }

    /// <summary>
    /// A snapshot message from the host (<see cref="SnapshotReceiver"/>):
    /// observed once decoded. A delta from a snapshot not kept here is
    /// dropped; the host's next one is from a snapshot this guest has said
    /// it has. Bad data is refused with <see cref="InvalidDataException"/>:
    /// the decoder's, and a ship's or container's place or a star entry not on this player's
    /// star map (audit finding F59), as a meeting's is (<see cref="ShowMeeting"/>).
    /// A message of another game than this session's (<paramref name="game"/>,
    /// the host's load's number: <see cref="Game"/>) is dropped.
    /// </summary>
    public void ReceiveSnapshot(ReadOnlySpan<byte> data, int game = 0)
    {
        // One of another game than this session's (the old game's, come after the host's load in the session: stage
        // 6a item 4), dropped unread.
        if (game != Game)
        {
            SnapshotsOtherGame++;
            return;
        }
        if (_snapshots.Receive(data, out bool full) is { } snapshot)
        {
            foreach (var s in snapshot.Ships)
                if (!OnTheMap(s))
                    throw new InvalidDataException($"A ship's place isn't on the star map ({s.Id}).");
            foreach (var c in snapshot.Containers ?? Array.Empty<ContainerSnapshot>())
                if (c.Star is int star && ((uint)star >= (uint)_systems.Map.Stars.Count
                        || c.InnerPlanet is int inner && !_systems.HasWorld(star, inner, null))
                    || c.Star is null && c.InnerPlanet is not null)
                    throw new InvalidDataException($"A container's place isn't on the star map ({c.Id}).");
            if (full)
                SnapshotsFull++;
            else
                SnapshotsDelta++;
            Observe(snapshot);
        }
        else
            SnapshotsWithoutBase++;
    }

    // The star map's indices a ship's snapshot carries, each within it: its system, the world it's near or
    // orbits, and the star it's entering.
    private bool OnTheMap(ShipSnapshot s)
    {
        int stars = _systems.Map.Stars.Count;
        if (s.SystemStar is int star)
        {
            if ((uint)star >= (uint)stars
                || s.InnerPlanet is int inner && !_systems.HasWorld(star, inner, null)
                || s.OrbitPlanet is int planet && !_systems.HasWorld(star, planet, s.OrbitMoon))
                return false;
        }
        else if (s.InnerPlanet is not null || s.OrbitPlanet is not null)
            return false;
        if (s.OrbitMoon is not null && s.OrbitPlanet is null)
            return false;
        return s.Entry is not { Kind: EntryKind.Star } e || (uint)e.Star < (uint)stars;
    }

    /// <summary>Snapshot messages received in full, as deltas, and as deltas from a snapshot not kept (dropped).</summary>
    public int SnapshotsFull { get; private set; }

    /// <inheritdoc cref="SnapshotsFull"/>
    public int SnapshotsDelta { get; private set; }

    /// <inheritdoc cref="SnapshotsFull"/>
    public int SnapshotsWithoutBase { get; private set; }

    /// <summary>Snapshot messages of another game than this session's, dropped (stage 6a item 4: <see cref="Game"/>).</summary>
    public int SnapshotsOtherGame { get; private set; }

    private readonly SnapshotReceiver _snapshots = new();

    /// <summary>
    /// The sounds the snapshots carry for this player, each heard once
    /// (stage 6c item 4): their battle's (every one alone in it, those in
    /// their view with several players in it:
    /// <see cref="BattleSnapshot.SoundsSeenBy"/>) and their lander's,
    /// and their battle's end, however it comes, as cues for the player's
    /// sounds to take (<see cref="HeardSounds.Take"/>). A session for a
    /// loaded game (<see cref="ForLoadedGame"/>) takes the old one's over,
    /// the old game's battle ended in it.
    /// </summary>
    public HeardSounds Heard { get; private set; } = new();

    /// <summary>
    /// The game this session shows is over for the player (stage 6c item 4):
    /// the host loaded another in the session (<see cref="ForLoadedGame"/>)
    /// or the game ended to the main menu. The battle and the surface they
    /// were on end for <see cref="Heard"/>: the battle's end a cue
    /// (<see cref="SoundCueKind.BattleOver"/>), there to be taken.
    /// </summary>
    public void HearTheGameEnd()
    {
        Heard.Observe((BattleSnapshot?)null, PlayerId);
        Heard.Observe((SurfaceSnapshot?)null, PlayerId);
    }

    /// <summary>
    /// A snapshot arrived (or the host made one). Older ones than the one
    /// held are ignored. Logs each ship's activity when it changes, and
    /// keeps the orbit menu and star entries up to date.
    /// </summary>
    public void Observe(WorldSnapshot snapshot)
    {
        if (Snapshot != null && snapshot.Frame <= Snapshot.Frame)
            return;
        Snapshot = snapshot;
        Me = snapshot.Ships.FirstOrDefault(s => s.Id == PlayerId);
        // The battle's and the lander's sounds not yet heard (stage 6c item 4); none once the game is over.
        Heard.Observe(GameOver ? null : Battle, PlayerId);
        Heard.Observe(GameOver ? null : SnapshotCodec.SurfaceSeen(snapshot, PlayerId), PlayerId);
        if (Me is { Activity: Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem } flying)
            (_flight, _stillEntries) = ((snapshot, flying.SystemStar), null);
        else if (Me is not { Activity: Activity.Talk })
            _flight = null;
        if (Me is not null && Journey is null)
            _lastJourney = null;   // the ship back in the world: the log is over (JourneyShown)
        // A tally waits for the player out of its battle (or, a talk's instant victory, out of its talk); a talk,
        // starbase or battle after that ends it.
        if (Tally is { } tally)
        {
            // Out of what it came from: its battle, or for a talk's instant victory (no battle) the talk, so a
            // snapshot of the talk sent before the notice and reordered past it isn't taken for a new one (audit
            // finding F51). So a talk-born tally whose player is shown in a new talk before any snapshot out of the
            // first (every one between lost) waits through that talk too; shown late, not lost.
            // A talk straight after the battle (the Zoq-Fot-Pik rescued, the zombies beaten: InitCommunication once
            // UninitEncounter is over) waits for its tally instead (TallyFirst).
            if (Me?.Activity != (tally.Battle == 0 ? Activity.Talk : Activity.Battle) && !(tally.Battle != 0 && Me?.Activity == Activity.Talk))
                _tallyOut = true;
            if (_tallyOut && Me?.Activity is Activity.Talk or Activity.Starbase or Activity.Battle)
                Tally = null;
        }
        foreach (var s in snapshot.Ships)
        {
            if (_seenActivity.TryGetValue(s.Id, out var last) && last == s.Activity)
                continue;
            _seenActivity[s.Id] = s.Activity;
            Log($"Saw {s.Id} {s.Activity} at frame {snapshot.Frame}");
        }
        NoteAutopilots(snapshot);
        NoteSpheres(snapshot);
        Entries.Observe(snapshot);
        if (RescueOffer is { } wreck && snapshot.Ships.FirstOrDefault(s => s.Id == wreck) is not { Wrecked: true })
            RescueOffer = null;   // revived (by anyone), or gone
        FollowRescue();
        UpdateOrbitMenu();
        UpdateFlightMenu();
        FollowStarMap();   // closed as the ship leaves where it was opened (stage 6b item 7)
        UpdateGameMenu();
        // The Devices list follows the story the host sends while it's
        // open (another player's talk or lander can change what the group
        // carries; in UQM only using a device could, which leaves the list).
        OpenMenu?.RefreshDevices(Devices());
        FollowRoster();
        NoteLander();
        FollowTalk();
    }

    // The roster the message line was made for: one reopened or closed under it (a guest's talk changing the host's
    // fleet: audit finding F46's review) has its message made again, as the screen draws it.
    private RosterMenu? _rosterSaid;

    private void FollowRoster()
    {
        var open = OpenMenu?.Roster;
        if (ReferenceEquals(open, _rosterSaid))
            return;
        _rosterSaid = open;
        string message = open is null ? "" : RosterMessage(open, MenuOutcome.Moved);
        if (OrbitMenu is not null)
            OrbitMessage = message;
        else
            FlightMessage = message;
    }

    /// <summary>The local player's lander on its surface, as the last snapshot gives it; null if it isn't down.</summary>
    public LanderSnapshot? MyLander =>
        SnapshotCodec.SurfaceSeen(Snapshot, PlayerId)?.Landers.FirstOrDefault(l => l.PlayerId == PlayerId);

    // Logs the lander's landing, its crew all dying, its return with what
    // it brought, and the first sight of each other lander on its surface.
    private void NoteLander()
    {
        foreach (var other in SnapshotCodec.SurfaceSeen(Snapshot, PlayerId)?.Landers ?? Array.Empty<LanderSnapshot>())
        {
            if (other.PlayerId != PlayerId && other.Phase != LanderPhase.Launching && _seenLanders.Add(other.PlayerId))
                Log($"Saw {other.PlayerId}'s lander");
        }
        var lander = MyLander;
        if (lander is not null)
            _landingAsked = false;   // it's down: the request is answered
        if (lander is { Crew: 0 } && _seenLanderCrew > 0)
            Log("The lander's crew are all dead");
        var phase = lander?.Phase;
        if (phase == _seenLanderPhase)
        {
            _seenLanderCrew = lander?.Crew ?? -1;
            return;
        }
        if (phase == LanderPhase.Ground)
            Log("Landed");
        else if (phase is null && Me?.Hold is { } hold)
            Log((_seenLanderCrew == 0 ? "Lander lost. " : "")
                + $"Back in orbit: crew {hold.Crew}, landers {hold.Landers}, minerals {hold.MineralMass}, bio {hold.BioData}");
        _seenLanderPhase = phase;
        _seenLanderCrew = lander?.Crew ?? -1;
    }

    /// <summary>The host refused the landing asked for (a race: the ship left orbit, or its lander was already down).</summary>
    public void LandingRefused(DispatchRefusal refusal)
    {
        OrbitMessage = RefusalMessage(refusal);
        _landingAsked = false;
        Sound(MenuSound.Failure);   // scan.c's Dispatch refused, said by the host
        Log($"Landing refused: {refusal}");
    }

    private int _seenLanderCrew = -1;
    private readonly HashSet<string> _seenLanders = new();

    /// <summary>The cargo units dropped in the cargo display since last asked, by category, to send to the host.</summary>
    public IReadOnlyList<int> TakeDiscards()
    {
        var all = _discards.ToArray();
        _discards.Clear();
        return all;
    }

    /// <summary>
    /// The landing site picked in the orbit menu, to send to the host
    /// once (the host sends the lander down, or refuses); null if none is waiting.
    /// </summary>
    public (int X, int Y)? TakeLandingRequest()
    {
        var site = _landingSite;
        _landingSite = null;
        return site;
    }

    /// <summary>
    /// The ship input to send this frame, from the keys held (or the script,
    /// whose menu keys are pressed here). In orbit the keys go to the orbit
    /// menu instead. After Navigate, the action key is held a few frames.
    /// While the player's entry into a star plays, nothing is sent: the host
    /// ignores input read then anyway (by the frame it's stamped for, which
    /// covers a guest that sees the entry late), as UQM does. A script's
    /// steps still run by time.
    /// </summary>
    public ShipInput NextInput(ShipInput keys)
    {
        UpdateOrbitMenu();   // so a key on the first frame in orbit reaches the menu
        UpdateFlightMenu();
        FollowStarMap();
        UpdateGameMenu();
        ShipInput input;
        if (_script != null)
        {
            input = _script.Next(out var press, out bool give, out bool pause, out bool quit, out string? typed, out var map);
            // The star map's keys (stage 6b item 7): those let go first, so a key let go and pressed again as the next
            // step starts counts as a press.
            var (mapDown, mapUp, mapTyped) = _script.MapKeys;
            StarMapKeyUp(mapUp);
            StarMapKeyDown(mapDown);
            if (mapTyped is not null)
                StarMapType(mapTyped);
            _pausePressed |= pause;
            if (map is not null)
                SendStarMap(map);   // the star map's messages (stage 6b item 2), until the map (items 3 and 7)
            if (typed is not null)
                PressName(null, typed);   // into the Settings' name (stage 6a item 8)
            if (give)
                ToggleTrade();
            if (quit)
                AskQuit();   // F10
            if (press is MenuKey key)
                PressMenu(key);
            if (Trade is not null || AtWreck || FlightMenu is not null || GameMenu is not null || QuitBox is not null
                    || StarMapOpen)
                input = ShipInput.None;   // the ship waits while the giving or rescue screen, a menu or the map is open, as with keys
        }
        else
        {
            // After the giving screen closes, the ship waits for the keys to
            // be let go: the Esc that closed it mustn't take the lander off.
            if (_waitForRelease && keys == ShipInput.None)
                _waitForRelease = false;
            input = Me?.Activity is Activity.Orbit or Activity.Talk or Activity.Starbase || StoryPaused || Trade is not null
                    || Screen == PlayerScreen.BattleWon || FlightMenu is not null || GameMenu is not null || QuitBox is not null
                    || AtWreck || _waitForRelease || StarMapOpen
                ? ShipInput.None : keys;   // on the surface, the lander's keys
        }
        if (Entering || JourneyShown is not null || IntroPlaying)
            return ShipInput.None;   // (on the hypnosis's journey the ship takes no keys, nor during the intro)
        // A Navigate chosen just before a story pause, or the host's, leaves orbit after it.
        if (StoryPaused || HostPaused)
            return ShipInput.None;
        if (_leaveFrames > 0)
        {
            _leaveFrames--;
            return ShipInput.Action;
        }
        return input;
    }

    /// <summary>
    /// The talk this player is in, as the host last sent it (until the
    /// communication screen, item 11, in words); null if none.
    /// </summary>
    public TalkView? Talk { get; private set; }

    /// <summary>
    /// This player's ship's journey to the Ur-Quan as the host last sent it
    /// (the owner's decision of 2026-11-29, stage 3c item 10): null for
    /// none, 0 while their screen fades to black as the Pet's talk ends,
    /// else how many of the captain's log's entries are shown
    /// (<see cref="Story.CaptainsLog"/>). Meanwhile the ship takes no keys.
    /// </summary>
    public int? Journey { get; private set; }

    // The last journey's view, kept once it's over until the ship is back in a snapshot (JourneyShown).
    private int? _lastJourney;

    /// <summary>
    /// The journey as the screen shows it: <see cref="Journey"/>, and once
    /// it's over, its last view still until this player's ship is back in
    /// a snapshot or a talk is shown (review round 1: the journey's end and
    /// the Ur-Quan's talk come reliably, the snapshot with the ship back
    /// may come later on its own channel), so the screen stays black, the
    /// log up, until the talk fades in from it or the ship is seen again.
    /// </summary>
    public int? JourneyShown => Journey ?? (_lastJourney is int n && Me is null && !TalkShown ? n : null);

    /// <summary>The host sent this player's journey (null, or a negative number on the wire: none).</summary>
    public void ShowJourney(int? entries)
    {
        if (entries < 0)
            entries = null;
        if (entries is not null)
            _lastJourney = entries;
        else if (Me is not null)
            _lastJourney = null;
        if (entries == Journey)
            return;
        if (Journey is null && entries is not null)
        {
            // The ship is out of the world: the giving and rescue screens close, as the keys are no longer the ship's.
            if (Trade is not null)
                CloseTrade();
            if (AtWreck)
                LeaveWreck();
        }
        Journey = entries;
    }

    /// <summary>Whether the game is paused for a story talk (the host's last snapshot says so).</summary>
    public bool StoryPaused => Snapshot?.StoryPause is not null;

    private bool _pausePressed;

    /// <summary>Whether the script pressed the pause key since last asked (the host's session acts on it; a guest's is dropped).</summary>
    public bool TakePauseKey()
    {
        bool pressed = _pausePressed;
        _pausePressed = false;
        return pressed;
    }

    /// <summary>Whether the host has paused the game (the host's last snapshot says so): nothing moves till it lifts.</summary>
    public bool HostPaused => Snapshot?.HostPaused == true;

    /// <summary>
    /// Whether the communication screen shows a talk: this player's own
    /// (talking, or the commander's from the starbase's menu), or the
    /// story's that everyone watches while the game waits. A time skip
    /// with no talk before it in its story (no script) shows none: each
    /// player's own screen fades to black under it (stage 3c item 2).
    /// </summary>
    public bool TalkShown => TalklessSkip
        ? _talkUnderSkip is not null
        : Talk is { Step: not (VisitStep.Menu or VisitStep.Done) } && (Me?.Activity is Activity.Talk or Activity.Starbase || StoryPaused);

    /// <summary>
    /// Whether the story shown is a time skip with no talk before it (no
    /// script: stage 3c item 2): each player's screen stays as it was
    /// under its fade (<see cref="ShownTalk"/>, <see cref="Screen"/>), and
    /// there's nothing to answer.
    /// </summary>
    public bool TalklessSkip => Talk is { Step: VisitStep.TimePassing, Script: "" };

    /// <summary>
    /// The talk the communication screen shows: <see cref="Talk"/>, or
    /// during a talk-less skip the one it showed as the skip came (the
    /// player's own meeting's or the commander's from the menu), under the fade.
    /// </summary>
    public TalkView? ShownTalk => TalklessSkip ? _talkUnderSkip : Talk;

    // The talk the communication screen showed as a talk-less skip came (null if it showed none), kept under its
    // fade: with it, the screen is the communication screen still (TalkShown); without, the player's own screen
    // as ever (their encounter screen, their flight), which the world doesn't change while it waits; only the
    // client's own battle-won tally can close under the fade, showing the player's own screen beneath it.
    private TalkView? _talkUnderSkip;

    /// <summary>Whether this player answers the talk shown (the starter, or who the replies passed to); nobody during a talk-less skip.</summary>
    public bool Replying => !TalklessSkip && Talk is { } t && t.Replier == PlayerId;

    /// <summary>The reply the cursor is on.</summary>
    public int ReplyCursor { get; private set; }

    private (int Round, int Index)? _reply;
    private int _answered = -1;
    private TalkView? _lastView;

    /// <summary>
    /// The host sent this player's talk (null: none). A visit's closing
    /// lines, once it's over, show as a notice.
    /// </summary>
    public void ShowTalk(TalkView? view)
    {
        if (view is null ? _lastView is null : view.Same(_lastView))
            return;
        // A talk with the commander from the starbase's menu over with its
        // last lines never held on its own screen (it was cut short): they
        // show as a notice over the menu.
        if (view is { Step: VisitStep.Menu, Lines.Count: > 0 } && _lastView is { Step: not (VisitStep.Menu or VisitStep.Done or VisitStep.StoryClosing) })
            Notify(string.Join("\n", view.Lines.Select(OneLine)));
        bool heard = _lastView is { Step: VisitStep.StoryClosing } held && view is not null && held.Lines.SequenceEqual(view.Lines);
        _lastView = view;
        if (view is null || view.Step == VisitStep.Done)
            _answered = -1;   // the next talk's rounds are new
        if (view?.Step == VisitStep.Done)
        {
            if (view.Lines.Count > 0 && !heard)   // the last words heard out on the talk's screen aren't told again
                Notify(string.Join("\n", view.Lines.Select(OneLine)));
            view = null;
        }
        if (view is { Step: VisitStep.TimePassing, Script: "" })
        {
            // A talk-less skip: what was shown stays under its fade.
            if (!TalklessSkip)
                _talkUnderSkip = TalkShown ? Talk : null;
        }
        else
            _talkUnderSkip = null;
        if (view is null || Talk is null || view.Round != Talk.Round)
            ReplyCursor = 0;
        Talk = view;
        FollowTalk();
        UpdateGameMenu();   // a talk shown over the game menu's screen closes it (stage 6a item 3)
    }

    private static string OneLine(string text) => text.Replace('\n', ' ').Replace('\r', ' ');

    /// <summary>Where the landing site starts on the scan map, the middle if null (testing: --start-site X:Y, as a script can't move it).</summary>
    public (int X, int Y)? SiteStart { get; set; }

    /// <summary>A string table's texts by resource (the lander reports), from the content; null without it.</summary>
    public Func<string, IReadOnlyList<string>>? StringTables { get; set; }

    /// <summary>
    /// The lander report the host sent (DoDiscoveryReport). This player's
    /// own lander's goes to the screen, which types it into the scan map's
    /// area as UQM does (<see cref="TakeOwnReport"/>); another player's,
    /// found while this player's lander was on the same world, is a notice
    /// in the status panel saying who found it (stage 3, decision 9: the
    /// others stay and are told, their keys still their own).
    /// </summary>
    public void ShowReport(LanderReport report)
    {
        string text = ReportText(report.Resource, report.Entry);
        Log($"Lander report {report.Resource}" + (report.Entry != 0 ? $" entry {report.Entry}" : "")
            + (report.FoundBy is { } f ? $" (found by {f})" : ""));
        if (report.FoundBy is { } id)
        {
            string who = Snapshot?.Ships.FirstOrDefault(s => s.Id == id)?.Name ?? id;
            Notify($"{who}'s lander found it:\n{text}", ReportSeconds);
        }
        else
        {
            _ownReports.Enqueue((Story.StoryWorlds.IsArrivalReport(report.Resource), text));
            _reportUnread = true;
        }
    }

    private bool _reportUnread, _reportRead;

    /// <summary>
    /// Every frame, after the reports to show were taken: with the player's
    /// own all shown (or turned into notices) and the screen's put away
    /// (not <paramref name="up"/>), the host is to be told, since a lander
    /// may wait for it (<see cref="TakeReportRead"/>). A script has no keys
    /// for a report, so its lander doesn't wait.
    /// </summary>
    public void FollowReports(bool up)
    {
        if (!_reportUnread || _ownReports.Count > 0 || (up && !Scripted))
            return;
        _reportUnread = false;
        _reportRead = true;
    }

    /// <summary>Whether the player has just read their lander reports (once each time): sent to the host.</summary>
    public bool TakeReportRead()
    {
        bool read = _reportRead;
        _reportRead = false;
        return read;
    }

    // The report's text: its table's entry the finder's place in it gave (DiscoveryString's), "" for one it hasn't.
    private string ReportText(string resource, int entry) =>
        StringTables?.Invoke(resource) is { } texts && entry >= 0 && entry < texts.Count ? texts[entry] : "";

    // This player's own reports waiting to be shown, each with whether it's a world's report as a ship comes to it
    // (Procyon's starbase, StoryWorlds.ArrivalReport), shown on the system screen.
    private readonly Queue<(bool Arrival, string Text)> _ownReports = new();

    /// <summary>The next of this player's own lander reports to show (their texts, oldest first); null if none waits.</summary>
    public string? TakeOwnReport() => _ownReports.Count > 0 ? _ownReports.Dequeue().Text : null;

    /// <summary>The screens a lander report is shown on (over the scan map's area): planet-side and orbit.</summary>
    public static bool ShowsReports(PlayerScreen screen) => screen is PlayerScreen.Planetside or PlayerScreen.Orbit;

    /// <summary>
    /// The player's own report to show now on <paramref name="screen"/>
    /// (null: none), the screen <paramref name="free"/> for one: on a screen
    /// that shows them, the next waiting; on the system screen, a world's
    /// report as the ship comes to it (Procyon's starbase, typed over the
    /// space window as UQM's DoDiscoveryReport there; stage 3c item 6), any
    /// other waiting one a notice instead; in a talk, kept till the player
    /// is back; anywhere else, each waiting one a notice instead
    /// (<see cref="NoticeOwnReports"/>).
    /// </summary>
    public string? OwnReportFor(PlayerScreen screen, bool free)
    {
        if (ShowsReports(screen))
            return free ? TakeOwnReport() : null;
        if (screen == PlayerScreen.System)
        {
            NoticeOwnReports(keepArrivals: true);
            return free ? TakeOwnReport() : null;
        }
        if (screen != PlayerScreen.Comm)
            NoticeOwnReports();
        return null;
    }

    /// <summary>
    /// The player is somewhere their own reports can't be shown (not at the
    /// planet-side or orbit screen, nor in a talk they'll come back from):
    /// each waiting one is a notice instead, so none shows later at another
    /// world; at the system screen (<paramref name="keepArrivals"/>) a
    /// world's report as the ship comes to it is kept, to be shown there.
    /// </summary>
    public void NoticeOwnReports(bool keepArrivals = false)
    {
        int count = _ownReports.Count;
        for (int i = 0; i < count; ++i)
        {
            var report = _ownReports.Dequeue();
            if (keepArrivals && report.Arrival)
                _ownReports.Enqueue(report);
            else
                Notify(report.Text, ReportSeconds);
        }
    }

    /// <summary>How long a lander report shown as a notice stays up at least (a longer one a page at a time, each its share or as long as it takes to read, <see cref="Notify"/>).</summary>
    public const double ReportSeconds = 20;

    /// <summary>The reply chosen (its round and place), to send to the host once; null if none is waiting.</summary>
    public (int Round, int Index)? TakeReply()
    {
        var r = _reply;
        _reply = null;
        return r;
    }

    // In a talk the menu keys move the reply cursor (up and down, round)
    // and choose (select), as UQM's PlayerResponseInput.
    private void PressTalk(MenuKey key)
    {
        // One reply a set: the next waits for the host's next set. (At the closing lines, which have none, the
        // communication screen has the keys' sounds: CommScreen.SoundOf.)
        if (Talk is not { Replies.Count: > 0 } talk || _reply is not null || _answered == talk.Round)
            return;
        Sound(MenuPair.Vertical.Of(key));   // DoCommunication's
        int n = talk.Replies.Count;
        switch (key)
        {
            case MenuKey.Up:
                ReplyCursor = (ReplyCursor + n - 1) % n;
                break;
            case MenuKey.Down:
                ReplyCursor = (ReplyCursor + 1) % n;
                break;
            case MenuKey.Select:
                _reply = (talk.Round, ReplyCursor);
                _answered = talk.Round;
                Log($"Reply {ReplyCursor}: {talk.Replies[ReplyCursor]}");
                break;
        }
    }

    /// <summary>
    /// The meeting this player is in, as the host last sent it (stage 3b-1
    /// item 10): its step, the race and ships met, where; null if none. At
    /// its encounter screen (<see cref="MeetingView.OffersChoice"/>) the
    /// menu keys choose Hail or Attack (<see cref="EncounterCursor"/>), sent
    /// once (<see cref="TakeEncounterChoice"/>), or for the host the game
    /// menu (since stage 6a item 3); the screen is drawn since item 11,
    /// its menu <see cref="EncounterMenu"/>.
    /// </summary>
    public MeetingView? Meeting { get; private set; }

    /// <summary>The encounter screen's entry the cursor is on (UQM's starts on Hail).</summary>
    public EncounterEntry EncounterCursor { get; private set; }

    // The encounter screen's entries for this player: Hail and Attack, and
    // for the host the game menu (UQM's third; the owner, 2026-11-21).
    private EncounterEntry[] EncounterEntries => Me?.IsHost == true
        ? new[] { EncounterEntry.Hail, EncounterEntry.Attack, EncounterEntry.GameMenu }
        : new[] { EncounterEntry.Hail, EncounterEntry.Attack };

    private (int Meeting, EncounterAction Action)? _encounterChoice;
    private int _chosenMeeting;

    /// <summary>
    /// The host sent this player's meeting (null: none). One whose place
    /// isn't on this player's star map (a star, or a world of it, that isn't
    /// there) is refused with <see cref="InvalidDataException"/>, changing nothing.
    /// </summary>
    public void ShowMeeting(MeetingView? view)
    {
        if (view is null ? Meeting is null : view.Same(Meeting))
            return;
        if (view is { Star: int star } && ((uint)star >= (uint)_systems.Map.Stars.Count
                || view.Planet is int planet && !_systems.HasWorld(star, planet, view.Moon))
            || view is { Star: null, Planet: not null } || view is { Planet: null, Moon: not null }
            || view is { Named: int named } && (view.Star is not int at || !_systems.HasWorld(at, named, null)))
            throw new InvalidDataException("A meeting's place isn't on the star map.");
        if (view is not null && view.Id != Meeting?.Id)
            EncounterCursor = EncounterEntry.Hail;   // a new meeting's screen starts on Hail (InitEncounter)
        if (view is { OffersChoice: true } && Meeting is not { OffersChoice: true })
            Log($"Encounter: {EncounterWith(view)}");
        if (view is null)
            _chosenMeeting = _closingSent = 0;   // a game loaded anew numbers its meetings from 1 again
        Meeting = view;
        UpdateGameMenu();
    }

    /// <summary>
    /// DoCommunication's last replay once the closing lines have played:
    /// the talk ends after three seconds (FadeMusic (0, ONE_SECOND * 3)),
    /// or two after the lines are heard again or the summary closed.
    /// </summary>
    public const double LastReplaySeconds = 3, AfterReplaySeconds = 2;

    /// <summary>
    /// Whether this player's meeting waits at its closing lines (stage 3b-1
    /// item 11: <see cref="MeetingStep.Closing"/>), their communication
    /// screen showing them: the talk's view with no replies to choose.
    /// </summary>
    public bool AtClosingLines =>
        Meeting is { Step: MeetingStep.Closing } && Talk is { Step: VisitStep.Meeting, Replies.Count: 0 } t && t.Replier == PlayerId;

    /// <summary>
    /// Whether the story shown holds its closing lines for this player to
    /// go through, its replier (<see cref="VisitStep.StoryClosing"/>: the
    /// Black Ur-Quan's last talk, stage 3c item 4), their communication
    /// screen showing them: everyone else watches and waits.
    /// </summary>
    public bool AtStoryClosingLines => Talk is { Step: VisitStep.StoryClosing, Replies.Count: 0 } t && t.Replier == PlayerId;

    private string? _closingKey;
    private double _closingLeft;
    private bool _closingPlayed;
    private int _closingSent;
    private int? _closingDone;
    private int? _storyClosingSent, _storyClosingDone;

    /// <summary>
    /// Time passes on the communication screen at a meeting's closing lines
    /// (<see cref="AtClosingLines"/>), or the story's held ones
    /// (<see cref="AtStoryClosingLines"/>; call it every frame):
    /// <paramref name="busy"/> while the lines play (or play again, or
    /// wait for the minerals' count-down) or the summary is open. Once they've played and the last replay's time has
    /// run out (<see cref="LastReplaySeconds"/>, <see cref="AfterReplaySeconds"/>
    /// after a replay or the summary), they're gone through: said to the host
    /// once a meeting (<see cref="TakeClosingDone"/>), or once a story's set
    /// of replies (<see cref="TakeStoryClosingDone"/>). Lines shown again
    /// after something else (a story's closing lines shown meanwhile) play
    /// from the start, the wait with them.
    /// </summary>
    public void FollowClosing(bool busy, double seconds)
    {
        bool meeting = AtClosingLines;
        if (!meeting && !AtStoryClosingLines || TallyFirst)
        {
            _closingKey = null;   // not shown now: from the start when they are again
            return;
        }
        if (meeting ? Meeting!.Id == _closingSent : Talk!.Round == _storyClosingSent)
            return;
        string key = meeting ? $"{Meeting!.Id}\u0001{Talk!.LinesKey}" : $"story {Talk!.Round}\u0001{Talk.LinesKey}";
        if (key != _closingKey)
        {
            _closingKey = key;
            _closingLeft = LastReplaySeconds;
            _closingPlayed = false;
        }
        if (busy)
        {
            if (_closingPlayed)
                _closingLeft = AfterReplaySeconds;
            return;
        }
        _closingPlayed = true;
        _closingLeft -= seconds;
        if (_closingLeft > 0)
            return;
        if (meeting)
            _closingDone = _closingSent = Meeting!.Id;
        else
            _storyClosingDone = _storyClosingSent = Talk!.Round;
        Log("Closing lines heard");
    }

    /// <summary>The story's set of replies whose held closing lines this player has gone through, to send to the host once; null if none waits.</summary>
    public int? TakeStoryClosingDone()
    {
        var d = _storyClosingDone;
        _storyClosingDone = null;
        return d;
    }

    /// <summary>The meeting whose closing lines this player has gone through, to send to the host once; null if none waits.</summary>
    public int? TakeClosingDone()
    {
        var d = _closingDone;
        _closingDone = null;
        return d;
    }

    /// <summary>The encounter screen's choice made (its meeting and Hail or Attack), to send to the host once; null if none waits.</summary>
    public (int Meeting, EncounterAction Action)? TakeEncounterChoice()
    {
        var c = _encounterChoice;
        _encounterChoice = null;
        return c;
    }

    // At the encounter screen the menu keys move over the entries (up and
    // down, left and right, round, as DoMenuChooser) and choose (select): Hail or Attack is
    // one choice a meeting, which the host makes (held through its pause);
    // the host's Game menu opens the game menu over the screen, which stays
    // up under it (stage 6a item 3).
    private void PressEncounter(MenuKey key)
    {
        if (Meeting is not { OffersChoice: true } m || _chosenMeeting == m.Id)
            return;
        if (EncounterHeld)
        {
            Log($"Encounter: {key} while the red alert holds the screen, not taken");
            return;   // InitEncounter's WaitForSoundEnd: no choice until the sting is over (rule 18)
        }
        Sound(MenuPair.Menu.Of(key));   // encount.c's
        var entries = EncounterEntries;
        if (!entries.Contains(EncounterCursor))
            EncounterCursor = EncounterEntry.Hail;   // an entry no longer this player's (not the host now): back to Hail
        int at = Array.IndexOf(entries, EncounterCursor);
        switch (key)
        {
            case MenuKey.Up or MenuKey.Left:
                EncounterCursor = entries[(at + entries.Length - 1) % entries.Length];
                break;
            case MenuKey.Down or MenuKey.Right:
                EncounterCursor = entries[(at + 1) % entries.Length];
                break;
            case MenuKey.Select when EncounterCursor == EncounterEntry.GameMenu:
                OpenGameMenu(GameMenuFrom.Encounter);   // DoSelectAction's ATTACK + 1: GameOptions (stage 6a item 3)
                break;
            case MenuKey.Select:
                var action = EncounterCursor == EncounterEntry.Attack ? EncounterAction.Attack : EncounterAction.Hail;
                _encounterChoice = (m.Id, action);
                _chosenMeeting = m.Id;
                Log($"Encounter choice: {action}");
                break;
        }
    }

    private static string EntryLabel(EncounterEntry e) => e == EncounterEntry.GameMenu ? "Game menu" : e.ToString();

    // The group met, in words: "3 Ur-Quan ships in deep space".
    private string EncounterWith(MeetingView m)
    {
        string race = World.Meeting.RaceName(m.Race);
        string ships = m.LastBattle ? "the Sa-Matra, the last battle before it"   // the endgame plan's item 5
            : m.Infinite ? $"an endless fleet of {race} ships"
            : m.Ships.Count == 0 ? $"no {race} ships"
            : $"{m.Ships.Count} {race} ship{(m.Ships.Count == 1 ? "" : "s")}";
        if (m.Star is not int star)
            return $"{ships} in deep space";
        var at = _systems.Map.Stars[star];
        string cluster = _names?.Cluster(at) ?? $"star {star}";
        return m.Planet is int p ? $"{ships} at {_names?.PlanetOrMoon(at, p, m.Moon) ?? $"planet {p}"}, {cluster}" : $"{ships} at {cluster}";
    }

    /// <summary>
    /// The encounter screen's menu (UQM's PM_CONVERSE box) as it stands:
    /// its entries and the cursor's place, or null when it isn't offered.
    /// </summary>
    public (IReadOnlyList<EncounterEntry> Entries, int Selected)? EncounterMenu =>
        Screen == PlayerScreen.Encounter && !EncounterHeld && Meeting is { OffersChoice: true }
            ? (EncounterEntries, Math.Max(0, Array.IndexOf(EncounterEntries, EncounterCursor))) : null;

    private IEnumerable<string> EncounterLines(MeetingView m)
    {
        yield return $"Encounter: {EncounterWith(m)}";
        if (_chosenMeeting == m.Id)
            yield return $"{EncounterCursor}...";
        else
        {
            var cursor = EncounterEntries.Contains(EncounterCursor) ? EncounterCursor : EncounterEntry.Hail;
            yield return string.Join(" ", EncounterEntries.Select(e =>
                e == cursor ? $"> {EntryLabel(e)} <" : $"  {EntryLabel(e)}  ")).TrimEnd();
            yield return EncounterEntries.Length > 2 ? "Arrows: hail, attack or the game menu; Enter: choose" : "Arrows: hail or attack; Enter: choose";
        }
    }

    /// <summary>
    /// The docked player's starbase screen, as the host last sent it (the
    /// host runs it: the keys go there); null when not docked.
    /// </summary>
    public StarbaseView? Starbase { get; private set; }

    private readonly Queue<MenuKey> _starbaseKeys = new();
    private readonly Queue<(bool Captain, string Name)> _renames = new();

    /// <summary>The host sent this player's starbase screen (null: not docked). A refusal, a busy commander's too, shows as a notice, with the failure sound.</summary>
    public void ShowStarbase(StarbaseView? view)
    {
        if (view is not null && view.Refusals > (Starbase?.Refusals ?? int.MaxValue))
            Refused(view.Busy.Length > 0 ? $"The commander is talking with {view.Busy}."   // each Talk asked while he is
                : view.Screen == StarbaseScreen.Shipyard ? "The shipyard can't do that." : "That can't be done.");
        if (view is null && Starbase is not null)
            _starbaseKeys.Clear();
        bool gameMenu = view is not null && view.GameMenus > (Starbase?.GameMenus ?? int.MaxValue);
        Starbase = view;
        if (gameMenu)
            OpenGameMenu(GameMenuFrom.Starbase);   // outfitting's or the shipyard's Save/Load: GameOptions (stage 6a item 3)
        else
            UpdateGameMenu();
    }

    /// <summary>The keys pressed on the starbase screen since the last call, to send to the host.</summary>
    public IReadOnlyList<MenuKey> TakeStarbaseKeys()
    {
        var keys = _starbaseKeys.ToList();
        _starbaseKeys.Clear();
        return keys;
    }

    /// <summary>
    /// The renamings to send to the host, each once, in order (the in-game
    /// Settings' Change Captain and Change Ship, stage 6a item 8): whether
    /// it's the captain's name (else the flagship's), and the name.
    /// </summary>
    public IReadOnlyList<(bool Captain, string Name)> TakeRenames()
    {
        var r = _renames.ToList();
        _renames.Clear();
        return r;
    }

    /// <summary>The screen for giving another player something, while it's open (item 9); the ship waits meanwhile.</summary>
    public TradeScreen? Trade { get; private set; }

    private readonly Queue<Gift> _gifts = new();

    private bool _waitForRelease;

    /// <summary>
    /// Opens or closes the giving screen. It doesn't open while the game
    /// waits for a story talk (nothing can be given then, and the replier's
    /// keys are the talk's), in a talk (the communication screen has the
    /// keys, and the minerals' count-down the status area), over the cargo
    /// display or the Devices list, for a wreck (no one is aboard), or with no
    /// one else in the game but wrecks; and it closes when a talk is shown,
    /// or the player's ship becomes a wreck (<see cref="FollowTalk"/>).
    /// </summary>
    public void ToggleTrade()
    {
        if (Trade is not null)
        {
            CloseTrade();
            return;
        }
        if (GameMenu is not null || QuitBox is not null)
            Refused("Close the menu first.");   // the game menu or "Really Quit?" (the solo host's world held under it)
        else if (HostPaused)
            Refused(Gift.Why(TradeRefusal.HostPaused));
        else if (StoryPaused)
            Refused(Gift.Why(TradeRefusal.Paused));
        else if (TalkShown)
            Refused("Not during a talk.");
        else if (FlashHolding)
            return;   // the Sun Device's flash holds the screen (SleepThreadUntil), its keys too
        else if (JourneyShown is not null)
            return;   // on the hypnosis's journey (or its log still up as it ends: review round 2): nobody to give to, nothing to give (stage 3c item 10)
        else if (FlightMenu is not null)
            Refused("Close the menu first.");
        else if (OrbitMenu?.CargoOpen == true)
            Refused("Close the cargo display first.");
        else if (OrbitMenu?.DeviceList is not null)
            Refused("Close the Devices list first.");
        else if (OrbitMenu?.Roster is not null)
            Refused("Close the roster first.");
        else if (Rescue is not null)
            Refused("Close the rescue first.");
        else if (Place is not null)
            Refused("Close the menu first.");
        else if (Me?.Wrecked == true)
            Refused(Gift.Why(TradeRefusal.Wrecked));
        else if (TradeScreen.Others(Snapshot, PlayerId).Count == 0)
            Refused(Gift.Why(TradeRefusal.NoOne));
        else
        {
            Trade = new TradeScreen();
            Trade.Follow(Snapshot, PlayerId);   // the receiver, from the start
        }
    }

    /// <summary>
    /// Closes the Manifest's Devices list, back at the Manifest, as Esc would
    /// but not by a key (the game unable to draw it; in a story pause a key
    /// would be the talk's).
    /// </summary>
    public void CloseDevices()
    {
        if (OpenMenu is not { DeviceList: not null } menu)
            return;
        menu.CloseDevices();
        OrbitMessage = "";
        FlightMessage = "";
    }

    private void CloseTrade()
    {
        Trade = null;
        _waitForRelease = true;
        TradeClosed?.Invoke();
    }

    /// <summary>
    /// The giving screen closed (a key or a script's <c>give</c>, a talk
    /// shown, the story pausing the game, the player's own ship becoming a
    /// wreck, the game unable to draw it), as it
    /// closes: the keys held then aren't the game's till they've
    /// come up, before another key's repeat can reach what's under it.
    /// </summary>
    public event Action? TradeClosed;

    // A talk shown (the player's own, or the story's, which pauses the
    // game) closes the giving screen: its keys are the talk's, and the
    // status area the minerals' count-down's. So does the player's own ship
    // becoming a wreck (no one aboard to give); another's leaves it open.
    private void FollowTalk()
    {
        // A talk shown, or the player's ship a wreck (opened during its battle): nothing can be given now.
        if (Trade is not null && (StoryPaused || TalkShown || Me?.Wrecked == true))
            CloseTrade();
    }

    /// <summary>The gifts to send the host, once each.</summary>
    public IReadOnlyList<Gift> TakeGifts()
    {
        var all = _gifts.ToList();
        _gifts.Clear();
        return all;
    }

    // A refusal of this player's own, as a notice, with the menus' failure sound (stage 6c item 7, rule 14: other
    // players' doings are notices without one).
    private void Refused(string why)
    {
        Sound(MenuSound.Failure);
        Notify(why);
    }

    // A menu sound of the player's own (null: none).
    private void Sound(MenuSound? sound)
    {
        if (sound is { } s)
            Heard.Menu(s);
    }

    /// <summary>The host refused this player's gift: why, as a notice.</summary>
    public void TradeRefused(TradeRefusal refusal) => Refused(Gift.Why(refusal));

    /// <summary>
    /// The battle this player's ship is in, as the host last sent it (stage
    /// 4a item 11): the elements near its ship, every ship's status and
    /// place; null when in none. Item 12 draws it; until then the status
    /// lines say it.
    /// </summary>
    public BattleSnapshot? Battle => Snapshot?.Battles?.FirstOrDefault(b => b.FighterOf(PlayerId) is not null);

    /// <summary>The battle notices received, oldest first (stage 4a item 11): what item 12's screens show.</summary>
    public List<BattleNotice> BattleNotices { get; } = new();

    /// <summary>The most battle notices kept (the oldest go).</summary>
    public const int MostBattleNotices = 64;

    /// <summary>
    /// The wreck this player may give crew to (its player's id), offered as
    /// they flew into it; null once it's revived (by anyone: the snapshot no
    /// longer shows it a wreck) or another is offered.
    /// </summary>
    public string? RescueOffer { get; private set; }

    /// <summary>Whether the host has said the game is over (how: <see cref="Loss"/>, or <see cref="Won"/>).</summary>
    public bool GameOver { get; private set; }

    /// <summary>
    /// Whether this player is watching the intro (the endgame plan's item 9):
    /// the host at a new game, the game waiting for it; a guest at its first
    /// join, before its ship joins (welcomed as <see cref="JoinResult.Intro"/>).
    /// Its end (<see cref="IntroOver"/>) is said once: the host's game starts,
    /// a guest's ship joins. The game's end takes over the screen from it.
    /// </summary>
    public bool IntroPlaying { get; private set; }

    /// <summary>
    /// Whether a screen is drawn over the about screen, so F1 doesn't open it
    /// there and it's closed as the screen comes up (it would take the keys
    /// unseen, an Esc meant for the screen only closing it): the captain's
    /// log (stage 3c item 10), the intro (the endgame plan's item 9) and the
    /// game's end, the ending's slides or the game over's words.
    /// </summary>
    public static bool CoversAbout(PlayerScreen screen) =>
        screen is PlayerScreen.HypnosisLog or PlayerScreen.Intro or PlayerScreen.GameOver;

    /// <summary>The intro starts on this player's screen.</summary>
    public void PlayIntro()
    {
        IntroPlaying = true;
        Log("The intro begins");
    }

    /// <summary>
    /// The intro has ended on this screen (Esc, or run out): true once, the
    /// first time, unless the game is over (the end has taken over the
    /// screen; a guest's ship isn't asked for then).
    /// </summary>
    public bool IntroOver()
    {
        if (!IntroPlaying)
            return false;
        IntroPlaying = false;
        Log("The intro is over");
        return !GameOver;
    }

    /// <summary>
    /// Whether the game over the host told of is the victory (the endgame
    /// plan's item 6, <see cref="BattleNoticeKind.Victory"/>): won, not lost
    /// (<see cref="Loss"/> stays <see cref="GameLoss.None"/>).
    /// </summary>
    public bool Won { get; private set; }

    /// <summary>
    /// The host's flagship's slots the victory was sent with
    /// (<see cref="BattleNotice.Flagship"/>), for the ending's slides to draw
    /// the flagship from (<c>DRAW SIS</c>, the endgame plan's item 7); null before.
    /// </summary>
    public ModulesState? VictoryFlagship { get; private set; }

    private readonly Queue<MenuKey> _endingKeys = new();

    /// <summary>
    /// The menu keys pressed (a script's too) while the victory's ending
    /// plays (the endgame plan's item 7), or the intro (item 9): the client
    /// gives them to the slide show playing. Each is taken once.
    /// </summary>
    public IReadOnlyList<MenuKey> TakeEndingKeys()
    {
        var keys = _endingKeys.ToList();
        _endingKeys.Clear();
        return keys;
    }

    private bool _gameOverLeft;

    /// <summary>
    /// Whether a lost game's Select or Cancel (a script's too) has asked to
    /// leave the game over screen since this was last asked (stage 6a item
    /// 5): the client ends the game, back to the main menu, once the words
    /// are shown, as Enter or Esc on the keyboard does.
    /// </summary>
    public bool TakeGameOverLeft()
    {
        bool left = _gameOverLeft;
        _gameOverLeft = false;
        return left;
    }

    /// <summary>How the game over the host told of came: the flagship lost in a battle, its surrender (<see cref="BattleNotice.Surrender"/>), or the Kohr-Ah's victory (<see cref="BattleNotice.KilledAll"/>); <see cref="GameLoss.None"/> before.</summary>
    public GameLoss Loss { get; private set; }

    /// <summary>Whether the game over the host told of was the flagship's surrender (<see cref="BattleNotice.Surrender"/>), not its loss in a battle.</summary>
    public bool Surrendered => Loss == GameLoss.Surrendered;

    /// <summary>A battle notice from the host: kept, said in words, and logged.</summary>
    public void ShowBattleNotice(BattleNotice notice)
    {
        BattleNotices.Add(notice);
        if (BattleNotices.Count > MostBattleNotices)
            BattleNotices.RemoveAt(0);
        switch (notice.Kind)
        {
            case BattleNoticeKind.RescueOffer:
                RescueOffer = notice.Other;
                if (Trade is not null)
                    CloseTrade();   // the rescue's keys now
                // With something else there, a menu of it all first; alone, the rescue screen at once.
                Place = notice.Things is { Count: > 1 } things ? new PlaceMenu(things, Snapshot?.Frame) : null;
                Rescue = Place is null ? new RescueScreen(notice.Other, new[] { notice.Other }) : null;
                UpdateGameMenu();   // the rescue's keys now, not the game menu's (stage 6a item 3)
                _rescueOfferedAt = Snapshot?.Frame;
                RescueOpened?.Invoke();
                break;
            case BattleNoticeKind.Revived when notice.Other == RescueOffer:
                RescueOffer = null;
                break;
            case BattleNoticeKind.Ended when notice is { Outcome: BattleOutcome.Won, Destroyed: > 0 }:
                Tally = notice;
                _tallyOut = false;   // UninitEncounter's tally: the ships destroyed, each one's bounty, the player's salvage
                break;
            case BattleNoticeKind.GameOver:
                GameOver = true;
                Loss = BattleNotice.LossOf(notice.Text);
                break;
            case BattleNoticeKind.Victory:
                GameOver = true;
                Won = true;
                VictoryFlagship = notice.Flagship;
                break;
        }
        FollowRescue();
        if (GameOver)
        {
            // The game's end ends the player's battle (its sounds stop, stage 6c item 4) and their lander's sounds.
            HearTheGameEnd();
        }
        // The other player by name, as the snapshot has it (an away player's ship, revived, isn't in it any more).
        string name = Snapshot?.Ships.FirstOrDefault(s => s.Id == notice.Other)?.Name
            ?? (_revived.Wreck == notice.Other ? _revived.Name : null) ?? notice.Other;
        string text = (notice with { Other = name }).Describe();
        Notify(text);
        Log($"Battle notice: {notice.Kind} {text}");
    }

    /// <summary>
    /// A battle won's tally to show (the battle-won screen, stage 3b-1 item
    /// 11): the notice of its end, with the enemy ships destroyed, each
    /// one's bounty and this player's salvage; null when none is shown. It
    /// shows once the player is back in flight, until the screen has run
    /// (<see cref="CloseTally"/>); a talk, starbase or battle coming first
    /// ends it, once the player has been seen out of what the tally came
    /// from (its battle, or a talk's instant victory's talk: audit finding
    /// F51). A talk straight after the battle shows it first instead
    /// (<see cref="TallyFirst"/>).
    /// </summary>
    public BattleNotice? Tally { get; private set; }

    /// <summary>The battle-won screen has run to its end (or can't be drawn): the ship flies again.</summary>
    public void CloseTally() => Tally = null;

    /// <summary>
    /// Whether a meeting's talk that came straight after this player's
    /// battle waits behind the battle's tally, as InitCommunication follows
    /// UninitEncounter (the Zoq-Fot-Pik rescued, the zombies beaten). A
    /// story talk goes before the tally, everyone waiting for it; a skip with
    /// no talk only fades over it.
    /// </summary>
    private bool TallyFirst => Tally is { Battle: not 0 } && !_tallyOut && Me?.Activity == Activity.Talk && (!StoryPaused || TalklessSkip);

    private bool _tallyOut;

    private (string Wreck, int Crew)? _revive;

    /// <summary>
    /// The rescue screen (item 12), while it's open: opened as the player
    /// flies into a wreck (a rescue offered) with nothing else there, or
    /// chooses a wreck from the menu of what's there (<see cref="Place"/>, to
    /// which it goes back), closed by Esc, by giving, or
    /// once nothing is left to rescue here (the wrecks offered revived), the
    /// ship busy (no longer flying), a
    /// talk shown, a story pause or the game over; the host's pause leaves it
    /// open (a revival given meanwhile is refused, and said why). The ship
    /// waits meanwhile.
    /// </summary>
    public RescueScreen? Rescue { get; private set; }

    /// <summary>
    /// The menu of what's there, while the ship is stopped at a wreck with
    /// something else in the same place (a world, another wreck...): under
    /// the rescue screen while a wreck chosen from it is given crew, then
    /// up again with what's left; closed as the rescue screen is, or by
    /// choosing something else there, or flying on.
    /// </summary>
    public PlaceMenu? Place { get; private set; }

    /// <summary>Whether the ship is stopped at a wreck, its keys the rescue screen's or the menu's.</summary>
    private bool AtWreck => Rescue is not null || Place is not null;

    // What to tell the host the ship does at the wreck: goes to something there, or flies on (null).
    private readonly Queue<PlaceThing?> _placeChoices = new();

    /// <summary>The menu of what's there: its title, and its keys (the message strip's).</summary>
    public const string PlaceTitle = "What now?", PlaceKeys = "Up, down: choose. Enter: do it. Esc, Backspace: fly on";

    /// <summary>The choices at a wreck to send the host, in order (null: flies on), once each. After <see cref="TakeRevive"/>'s.</summary>
    public List<PlaceThing?> TakePlaceChoices()
    {
        var all = _placeChoices.ToList();
        _placeChoices.Clear();
        return all;
    }

    /// <summary>One of the rows of the menu of what's there (<see cref="PlaceMenu.Rows"/>), in words.</summary>
    public string PlaceWords(PlaceThing? row)
    {
        if (row is not { } thing)
            return "Fly on";
        switch (thing.Kind)
        {
            case PlaceKind.Wreck:
                return $"Rescue {Snapshot?.Ships.FirstOrDefault(s => s.Id == thing.Wreck)?.Name ?? thing.Wreck}";
            case PlaceKind.World when Me?.SystemStar is int star:
                var system = _systems.Map.Stars[star];
                if (system.Special == "SOL_DEFINED" && (thing.Number, thing.Moon) == (2, 0))
                    return "Go to the starbase";
                return $"Go to {_names?.PlanetOrMoon(system, thing.Number, thing.Moon) ?? (thing.Moon is null ? "the planet" : "the moon")}";
            case PlaceKind.World:
                return thing.Moon is null ? "Go to the planet" : "Go to the moon";
            case PlaceKind.Star:
                return $"Go to {_names?.Cluster(_systems.Map.Stars[thing.Number]) ?? "the star"}";
            case PlaceKind.Portal:
                return "Go into the portal";
            default:
                return "Join the battle";
        }
    }

    /// <summary>
    /// The rescue screen opened, as the ship flew into a wreck: the keys
    /// held then (flying into it) aren't the screen's till they've come up.
    /// </summary>
    public event Action? RescueOpened;

    // The snapshot's frame held as the rescue was offered: one older than the offer when every snapshot since the
    // ship reached the wreck's place was lost (audit finding F50), so the place isn't judged by it.
    private long? _rescueOfferedAt;

    private void FollowRescue()
    {
        if (!AtWreck)
            return;
        // (A wreck in the old snapshot's place says nothing: the ship may be shown in orbit of its world.) A
        // snapshot newer than the one held but older than the offer, reordered past its reliable notice, can still
        // be taken for the place (the client has no frame for the notice): accepted, as rare as it is narrow.
        bool placeKnown = Snapshot is { } now && (_rescueOfferedAt is not long at || now.Frame > at);
        if (GameOver || StoryPaused || TalkShown || Me?.Wrecked == true
            || placeKnown && Me is not { Activity: Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem })
            LeaveWreck();
        else if (placeKnown && Rescue?.Choices(Snapshot, PlayerId).Count == 0)
            CloseRescue();
        else if (Place?.StillThere(Snapshot).Count == 0)
            LeaveWreck();
    }

    // The rescue screen closed: the menu it was opened from again, if anything's left there, or the ship flies on.
    private void CloseRescue()
    {
        Rescue = null;
        if (Place is null || Place.StillThere(Snapshot).Count == 0)
            LeaveWreck();
    }

    // Done at the wreck: the ship goes to what was chosen there, or flies on.
    private void LeaveWreck(PlaceThing? to = null)
    {
        Rescue = null;
        Place = null;
        _placeChoices.Enqueue(to);
        _waitForRelease = true;
    }

    /// <summary>Gives a wreck crew (item 12's rescue screen): sent to the host once.</summary>
    public void Revive(string wreck, int crew)
    {
        _revive = (wreck, crew);
        _revived = (wreck, Snapshot?.Ships.FirstOrDefault(s => s.Id == wreck)?.Name);
    }

    // The last wreck given crew, and its player's name.
    private (string? Wreck, string? Name) _revived;

    /// <summary>The revival to send the host, once; null if none is waiting.</summary>
    public (string Wreck, int Crew)? TakeRevive()
    {
        var r = _revive;
        _revive = null;
        return r;
    }

    /// <summary>The host refused a revival, or a choice at a wreck (<see cref="TakePlaceChoices"/>).</summary>
    public void RescueRefused(RescueRefusal refusal)
    {
        Place?.Refused();
        Refused(RescueWhy(refusal));
    }

    /// <summary>Why a revival, or a choice at a wreck, was refused, in words.</summary>
    public static string RescueWhy(RescueRefusal refusal) => refusal switch
    {
        RescueRefusal.NoOne => "There's no one to rescue.",
        RescueRefusal.NotAWreck => "That ship isn't a wreck.",
        RescueRefusal.Busy => "Not while busy.",
        RescueRefusal.NotHere => "You aren't at the wreck.",
        RescueRefusal.Nothing => "There's no crew to give.",
        RescueRefusal.NotEnough => "You must keep at least one crew.",
        RescueRefusal.NoRoom => "The wreck hasn't room for that much crew.",
        RescueRefusal.Paused => "The game waits while the story's talk goes on.",
        RescueRefusal.GameOver => "The game is over.",
        RescueRefusal.HostPaused => "The host has paused the game.",
        RescueRefusal.Moved => "That isn't here any more.",
        _ => "",
    };

    /// <summary>A gift given: to its giver, that it went; to its receiver, what came and from whom.</summary>
    public void ShowGift(Gift gift)
    {
        string Name(string id) => Snapshot?.Ships.FirstOrDefault(s => s.Id == id)?.Name ?? id;
        string what = gift.Describe(DeviceName);
        if (gift.To == PlayerId)
            Notify($"{Name(gift.From)} gave you {what}.");
        else if (gift.From == PlayerId)
            Notify($"You gave {Name(gift.To)} {what}.");
        Log($"Gift from {gift.From} to {gift.To}: {what}");
    }

    /// <summary>A device's name in words (the content's), null without it or for no device.</summary>
    public string? DeviceName(int device) =>
        _names is { } names && _systems.StoryRules?.Devices.All.ElementAtOrDefault(device) is { Listed: true } ? names.Device(device) : null;

    /// <summary>
    /// A key for the orbit screen's menus (in a talk, for its replies; docked,
    /// for the starbase's screens; on the giving screen, for it). A
    /// <paramref name="repeat"/> is a held key's repeat: it doesn't open the
    /// hyperspace or system menu, so an Esc held on from the rescue screen,
    /// a retreat, the communication screen or the battle-won screen doesn't,
    /// and at a wreck an Enter or Esc held on does nothing more.
    /// </summary>
    public void PressMenu(MenuKey key, bool repeat = false)
    {
        UpdateGameMenu();   // (closing a "Really Quit?" its game menu asked, if the menu's screen has gone)
        // "Really Quit?" takes every key first, over whatever it was asked over (stage 6a item 3).
        if (QuitBox is { } box)
        {
            PressQuit(box, key, repeat);
            return;
        }
        if (Screen == PlayerScreen.Intro)
        {
            // The intro's slides take the menu keys, as the ending's do (the endgame plan's item 9).
            if (!repeat)
                _endingKeys.Enqueue(key);
            return;
        }
        if (Screen == PlayerScreen.GameOver)
        {
            // The victory's ending takes the menu keys (a held key's repeats don't count); a game lost takes none, nor
            // does anything under the game over screen (a menu, a talk, the rescue or giving screen: none is drawn),
            // but its Select or Cancel asks to leave it, as Enter or Esc on the keyboard does (stage 6a item 5).
            if (Won && !repeat)
                _endingKeys.Enqueue(key);
            else if (!Won && !repeat && key is MenuKey.Select or MenuKey.Cancel)
                _gameOverLeft = true;
            return;
        }
        // The game menu, over the menu or screen it was opened from (stage 6a item 3; kept or closed above).
        if (GameMenu is { } gameMenu)
        {
            PressGameMenu(gameMenu, key, repeat);
            return;
        }
        if (JourneyShown is not null && !AtWreck && Trade is null && !TalkShown)
            return;   // on the hypnosis's journey: the log takes no keys, nor does the ship (a story talk over it does)
        if (AtWreck && repeat && key is MenuKey.Select or MenuKey.Cancel)
            return;   // held on from the menu to the rescue screen or back, it would give crew, or fly on, unasked
        if (Rescue is { } rescue)
        {
            Sound(MenuPair.List.Of(key));   // the port's own screen: its page keys move, as the Devices list's
            if (key == MenuKey.Cancel)
                CloseRescue();
            else if (rescue.Press(key, Snapshot, PlayerId) is { } revival)
            {
                Revive(revival.Wreck, revival.Crew);
                Place?.Gave(revival.Wreck);
                CloseRescue();
            }
            return;
        }
        if (Place is { } place)
        {
            Sound(MenuPair.List.Of(key));   // as the rescue screen's
            if (!place.Press(key, Snapshot, out var chosen))
                return;
            if (chosen is { Kind: PlaceKind.Wreck } wreck)
                Rescue = new RescueScreen(wreck.Wreck, place.Wrecks);
            else if (chosen is not null && HostPaused)
                Refused(RescueWhy(RescueRefusal.HostPaused));   // the menu stays, for when the pause lifts
            else
                LeaveWreck(chosen);
            return;
        }
        if (Trade is { } trade)
        {
            Sound(MenuPair.List.Of(key));   // as the rescue screen's
            if (key == MenuKey.Cancel)
                CloseTrade();
            else if (trade.Press(key, Snapshot, PlayerId) is { } gift)
                _gifts.Enqueue(gift);
            return;
        }
        // A story talk comes first: the pick screen waits while the story
        // does (the world refuses its keys), and a host on it to whom the
        // replies have passed (the starter disconnecting, or the Ilwrath's
        // fight won by another) answers with the same keys.
        if (PickScreen?.Menu is not null && Me?.Activity != Activity.Talk && !StoryPaused)
        {
            // The host's pick screen in a battle (stage 4b item 8): the host's own world runs it.
            var picked = PickScreen.Lit;
            var did = PickScreen.Press(key);
            // DoPickBattleShip has no pair: it plays its own, a move as the cursor moves, success for a ship taken.
            Sound(did switch { PickOutcome.Moved => MenuSound.Move, PickOutcome.Chosen => MenuSound.Success, _ => null });
            if (did == PickOutcome.Chosen && picked is not null)
                Log((picked.Slot is int slot ? $"Picked the {picked.Ship} in slot {slot + 1}" : "Picked the flagship") + $", crew {picked.Crew}");
            return;
        }
        // The commander's talk shown from the starbase's menu, its snapshot still at the starbase (the one that
        // shows the talk lost): the talk's keys, as the screen is the talk's (audit finding F52).
        if (Me?.Activity == Activity.Starbase && !StoryPaused && !TalkShown)
        {
            // The pair by the screen as this client has it (none under the host's pause, which takes no key); a
            // refusal's failure comes with the host's answer (ShowStarbase).
            if (!HostPaused)
                Sound(Starbase?.SoundPair.Of(key));
            _starbaseKeys.Enqueue(key);
            return;
        }
        if (TallyFirst)
            return;   // the battle-won screen reads its own keys, the talk behind it none
        if (Me?.Activity == Activity.Talk || StoryPaused || TalkShown)
        {
            if (!StoryPaused && Meeting is { OffersChoice: true })
                PressEncounter(key);
            else if (Replying)
                PressTalk(key);
            return;   // a watcher's keys do nothing while the story waits
        }
        if (StarMapOpen)
            return;   // the star map has the keys (its own: StarMapKeyDown), the menu under it waits (stage 6b item 7)
        if (FlashHolding)
            return;   // the Sun Device's flash holds the screen (SleepThreadUntil)
        if (OrbitMenu is null && (FlightMenu is not null || InFlight))
        {
            PressFlight(key, repeat);
            return;
        }
        if (OrbitMenu == null || Me?.Activity == Activity.Planetside || _landingAsked)
            return;   // the keys drive the lander then (or will soon); the menu waits for its return
        if (HostPaused || _deviceAsked || OrbitArriving)
            return;   // the menu waits for the host's pause to lift, as the world does, for a device's answer, and to come up
        OrbitMenuItem item = OrbitMenu.Selected;
        bool roster = OrbitMenu.Roster is not null;
        Sound(OrbitMenu.SoundPair.Of(key));   // DoInput's, by the pair as it was before the key
        MenuOutcome outcome = OrbitMenu.Press(key, Taken, Kit);
        OrbitMessage = outcome switch
        {
            _ when OrbitMenu.Roster is { } open => RosterMessage(open, outcome),
            _ when roster => "",   // the roster left
            MenuOutcome.NotYet => $"{MenuLabel(item)} comes in a later stage.",
            MenuOutcome.UseDevice => "",
            MenuOutcome.Refused when item == OrbitMenuItem.DispatchLander => RefusalMessage(OrbitMenu.LastRefusal),
            MenuOutcome.Refused => "The world is shielded.",
            MenuOutcome.LeaveOrbit => "Leaving orbit...",
            MenuOutcome.PickingSite => $"Pick a landing site. Fuel: {OrbitMenu.LandingFuel / 100.0:0.0}",
            MenuOutcome.Dispatch => "Dispatching the lander...",
            _ => "",
        };
        _rosterSaid = OrbitMenu.Roster;   // the key's message is for the roster as it left it
        SoundRefusal(outcome);
        if (outcome == MenuOutcome.DiscardCargo)
            DiscardCargo(OrbitMenu.CargoSelected);
        if (outcome == MenuOutcome.UseDevice)
            AskDevice(OrbitMenu);
        if (outcome == MenuOutcome.ScanStarted)
            Log($"Scan started: {item}");
        if (outcome == MenuOutcome.PickingSite)
            Log("Picking a landing site");
        if (outcome == MenuOutcome.Dispatch)
        {
            Log($"Landing site picked: {OrbitMenu.Site!.X}, {OrbitMenu.Site.Y}");
            _landingSite = (OrbitMenu.Site.X, OrbitMenu.Site.Y);
            _landingAsked = true;
        }
        if (outcome == MenuOutcome.LeaveOrbit)
        {
            Log("Leaving orbit");
            _leaveFrames = LeaveFrames;
        }
        if (outcome == MenuOutcome.GameMenu)
            OpenGameMenu(GameMenuFrom.Orbit);
        if (outcome == MenuOutcome.StarMap)
            ShowStarMap(fromOrbit: true);   // planets.c's STARMAP (stage 6b item 7)
        // A key can finish the last scan type: log it as when it runs out.
        NoteScanEnd();
    }

    // A key for the hyperspace or system menu (stage 3c item 8): Esc in
    // flight opens it (HyperspaceMenu, SolarSysMenu: the cursor on Starmap);
    // open, it takes the keys, as orbit's does.
    private void PressFlight(MenuKey key, bool repeat)
    {
        if (HostPaused || _deviceAsked)
            return;   // the menu waits for the host's pause to lift, and for a device's answer
        if (FlightMenu is null)
        {
            // Only a fresh Esc opens it, and not over the battle-won screen, whose Esc ends its tally.
            if (key != MenuKey.Cancel || repeat || !InFlight || Tally is not null || Screen == PlayerScreen.BattleWon)
                return;
            var me = Me!;
            _flightPlace = FlightPlace(me);
            FlightMenu = new FlightMenu(me.SystemStar is not null) { Inventory = Devices, Fleet = Fleet };
            FlightMessage = "";
            Log(FlightMenu.InSystem ? "The system menu" : "The hyperspace menu");
            return;
        }
        var menu = FlightMenu;
        OrbitMenuItem item = menu.Selected;
        bool roster = menu.Roster is not null;
        Sound(menu.SoundPair.Of(key));
        MenuOutcome outcome = menu.Press(key);
        SoundRefusal(outcome);
        FlightMessage = outcome switch
        {
            _ when menu.Roster is { } open => RosterMessage(open, outcome),
            _ when roster => "",
            MenuOutcome.NotYet => $"{MenuLabel(item)} comes in a later stage.",
            _ => "",
        };
        _rosterSaid = menu.Roster;   // the key's message is for the roster as it left it
        switch (outcome)
        {
            case MenuOutcome.GameMenu:
                OpenGameMenu(menu.InSystem ? GameMenuFrom.System : GameMenuFrom.Hyperspace);
                break;
            case MenuOutcome.StarMap:
                ShowStarMap(fromOrbit: false);   // hyper.c's and solarsys.c's STARMAP (stage 6b item 7)
                break;
            case MenuOutcome.CloseMenu:
                FlightMenu = null;
                _waitForRelease = true;   // the key that chose Navigate isn't the ship's
                Log("Back to flight");
                break;
            case MenuOutcome.DiscardCargo:
                DiscardCargo(menu.CargoSelected);
                break;
            case MenuOutcome.UseDevice:
                AskDevice(menu);
                break;
        }
    }

    // DoDiscardCargo: a unit of the category dropped, only if there's some of it (a failure sound otherwise).
    private void DiscardCargo(int category)
    {
        if (Me?.Hold is { } hold && hold.Minerals[category] > 0)
        {
            _discards.Enqueue(category);
            Log($"Discarding a unit of category {category}");
        }
        else
            Sound(MenuSound.Failure);
    }

    // A ship menu's own failure sound: a shielded world's scan, a dispatch refused (scan.c), a crew that can't move
    // (roster.c); and a guest's Roster, which isn't there for them yet.
    private void SoundRefusal(MenuOutcome outcome)
    {
        if (outcome is MenuOutcome.Refused or MenuOutcome.NotYet)
            Sound(MenuSound.Failure);
    }

    // The Devices list's select: the device lit, asked of the host once; the list waits for the answer.
    private void AskDevice(ShipMenu menu)
    {
        if (menu.DeviceList is not { } list)
            return;
        int device = list[menu.DeviceCursor];
        _deviceToUse = device;
        _deviceAsked = true;
        Log($"Using device {device}");
    }

    // Keeps the hyperspace or system menu while the ship flies where it was
    // opened (UQM's menu holds the ship still, so it never sees it leave):
    // closed as it leaves flight, or comes into a system or out of one.
    private void UpdateFlightMenu()
    {
        if (FlightMenu is null)
            return;
        if (!InFlight || FlightPlace(Me!) != _flightPlace)
        {
            FlightMenu = null;
            FlightMessage = "";
            _deviceAsked = false;
        }
    }

    /// <summary>
    /// The host's fleet, for the Manifest's Roster (stage 4b item 7): the
    /// host's own world's, set by the host's game (the host plays locally);
    /// null for a guest, who has no fleet (their Roster comes later, as
    /// before). Taken by each orbit menu as it opens.
    /// </summary>
    public IRosterFleet? Fleet { get; set; }

    /// <summary>
    /// The host's pick screen in a battle (stage 4b item 8): the host's own
    /// world's (set by the host's game, as <see cref="Fleet"/>); null for a
    /// guest, who has no fleet. While it's open (<see cref="Picking"/>) the
    /// menu keys go to it.
    /// </summary>
    public IPickShipScreen? PickScreen { get; set; }

    /// <summary>Whether the host is choosing a ship on the pick screen.</summary>
    public bool Picking => PickScreen?.Menu is not null;

    /// <summary>
    /// Whether a held Select's repeats are ignored (the game's keyboard
    /// passes them on as menu keys): a talk's (a held Enter mustn't say one
    /// reply after another) and the pick screen's (an Enter or Space held
    /// since before it opened, firing, mustn't pick the flagship under the
    /// cursor, for good; UQM's own menu would take it).
    /// </summary>
    public bool IgnoresRepeatedSelect => Talk is not null || Picking || Meeting is { OffersChoice: true } || GameMenu is not null
        || QuitBox is not null;

    // The roster's lit ship and what to do, in words (its drawing is stage 4b item 10's).
    private string RosterMessage(RosterMenu roster, MenuOutcome outcome)
    {
        _rosterSaid = roster;
        var ships = Fleet?.Ships ?? Array.Empty<FleetShip>();
        string lit = roster.Selected < ships.Count
            ? $"{ships[roster.Selected].Race} in slot {ships[roster.Selected].Slot + 1}, crew {ships[roster.Selected].Crew}"
            : "no ship";
        if (outcome == MenuOutcome.Refused)
            return $"Roster: {lit}. That crew can't move.";
        return roster.ModifyingCrew
            ? $"Roster: {lit}. Up: a crew member to it from the flagship; down: one back; Enter: done"
            : $"Roster: {lit}. Arrows: another ship; Enter: its crew; Esc: back";
    }

    /// <summary>The ship's fuel, landers and crew as the host last said, for Dispatch lander's checks.</summary>
    private (uint Fuel, int Landers, int Crew)? Kit() =>
        Me is { Hold: { } hold } me ? (me.Fuel, hold.Landers, hold.Crew) : null;

    /// <summary>Why the lander can't go, in a message.</summary>
    public static string RefusalMessage(DispatchRefusal refusal) => refusal switch
    {
        DispatchRefusal.Shielded => "The world is shielded.",
        DispatchRefusal.GasGiant => "The lander can't go down to a gas giant.",
        DispatchRefusal.Fuel => "Not enough fuel to land.",
        DispatchRefusal.NoLander => "No lander aboard.",
        DispatchRefusal.NoCrew => "No crew to send down.",
        DispatchRefusal.NotInOrbit => "The ship isn't in orbit.",
        DispatchRefusal.LanderOut => "The lander is already down.",
        DispatchRefusal.StoryPause => "The game waits while the story's talk goes on.",
        DispatchRefusal.HostPaused => "The host has paused the game.",
        DispatchRefusal.OffTheMap => "That site is off the map.",
        DispatchRefusal.InTalk => "Not now: the ship is in a talk or a battle.",
        _ => "",
    };

    /// <summary>The engine's own label for a menu item, in messages.</summary>
    public static string MenuLabel(OrbitMenuItem item) => item switch
    {
        OrbitMenuItem.Scan => "Scan",
        OrbitMenuItem.Starmap => "Starmap",
        OrbitMenuItem.Manifest => "Manifest",
        OrbitMenuItem.GameMenu => "Game menu",
        OrbitMenuItem.Navigate => "Navigate (leave orbit)",
        OrbitMenuItem.Cargo => "Cargo",
        OrbitMenuItem.Devices => "Devices",
        OrbitMenuItem.Roster => "Roster",
        OrbitMenuItem.ExitManifest => "Exit",
        OrbitMenuItem.MineralScan => "Mineral scan",
        OrbitMenuItem.EnergyScan => "Energy scan",
        OrbitMenuItem.BiologicalScan => "Biological scan",
        OrbitMenuItem.AutoScan => "Auto scan",
        OrbitMenuItem.DispatchLander => "Dispatch lander",
        _ => "Exit scan",
    };

    /// <summary>Local time passes: the orbit screen's scans sweep, the landing site moves by the keys held, notices run out.</summary>
    public void Advance(double seconds, HeldKeys held = HeldKeys.None)
    {
        _time += seconds;
        if (!MessagesHidden && Screen != PlayerScreen.Intro)
            _messageTime += seconds;
        StepStarMap(seconds);   // the star map's frames (stage 6b item 7)
        if (Trade is not null)
            held = HeldKeys.None;   // the arrows are the giving screen's then, not the landing site's
        if (OrbitMenu == null || StoryPaused || HostPaused || GameOver)
            return;   // the scans wait for the story too, and for the host's pause; under the game over, stop (audit finding F64)
        OrbitMenu.Advance(seconds, held);
        NoteScanEnd();
    }

    private void NoteScanEnd()
    {
        if (OrbitMenu == null)
            return;
        if (_wasSweeping && !OrbitMenu.Scan.Sweeping)
        {
            var dots = OrbitMenu.Scan.Dots(Taken).ToList();
            Log($"Scan done: {dots.Count(d => d.Scan == ScanType.Mineral)} mineral, "
                + $"{dots.Count(d => d.Scan == ScanType.Energy)} energy, {dots.Count(d => d.Scan == ScanType.Biological)} life shown");
        }
        _wasSweeping = OrbitMenu.Scan.Sweeping;
    }

    /// <summary>
    /// A first-time guest's undocking scene, one world frame: true once,
    /// when the scene has been shown and the host should be told.
    /// </summary>
    public bool UndockTick()
    {
        var me = Me;
        if (me == null || !me.UndockPending || UndockDone || Entering)
            return false;   // while an entry plays, the scene waits for the system
        if (_undockFrames < 0)
        {
            _undockFrames = 0;
            Log("Undocking");
        }
        if (++_undockFrames < UndockFrames)
            return false;
        UndockDone = true;
        Notify("Undocked. You're flying your escort.");
        return true;
    }

    /// <summary>
    /// The deposits on the surface the local player's lander is on, as its
    /// last frame drew them: the world's mineral nodes not taken, and those
    /// taken in that frame (still drawn in it).
    /// </summary>
    public IReadOnlyList<(int Node, SurfaceNode Info)> Deposits() =>
        OrbitMenu?.Orbit.Nodes is { } nodes && SnapshotCodec.SurfaceSeen(Snapshot, PlayerId) is not null
            ? PlanetWorldState.Remaining(TakenAsDrawn(ScanType.Mineral), nodes.Minerals)
            : Array.Empty<(int, SurfaceNode)>();

    /// <summary>
    /// The taken-node mask as the surface's last frame drew it: deposits
    /// taken in that frame were still drawn, on the surface and on the scan
    /// map (RedrawSurfaceScan comes after the lander touches them, before
    /// they go).
    /// </summary>
    public uint TakenAsDrawn(ScanType scan)
    {
        uint mask = Taken(scan);
        if (scan == ScanType.Mineral && SnapshotCodec.SurfaceSeen(Snapshot, PlayerId) is { } surface)
        {
            foreach (int node in surface.DepositsTaken ?? Array.Empty<int>())
            {
                if (node < PlanetWorldState.MaxNodes)
                    mask &= ~(1u << node);
            }
        }
        return mask;
    }

    /// <summary>The host's taken-node mask for a scan type of the world being orbited.</summary>
    public uint Taken(ScanType scan)
    {
        if (OrbitMenu == null || Snapshot?.OrbitedWorlds is not { } worlds)
            return 0;
        var w = OrbitMenu.World;
        var o = worlds.FirstOrDefault(x => x.Star == w.Star && x.Planet == w.Planet && x.Moon == w.Moon);
        return o == null ? 0 : scan switch
        {
            ScanType.Mineral => o.MineralTaken,
            ScanType.Energy => o.EnergyTaken,
            _ => o.BiologicalTaken,
        };
    }

    /// <summary>
    /// The screen for the local player's activity. While the ship's entry
    /// into a star plays, it stays on hyperspace (docs/differences.md row 24).
    /// </summary>
    public PlayerScreen Screen
    {
        get
        {
            if (GameOver)
                return PlayerScreen.GameOver;
            if (IntroPlaying)
                return PlayerScreen.Intro;
            if (TallyFirst)
                return PlayerScreen.BattleWon;
            if (TalkShown)
                return PlayerScreen.Comm;
            // The captain's log once the fade is done (or the ship already gone from the snapshot), and after its
            // end until the ship is back (JourneyShown).
            if (JourneyShown is int entries && (entries > 0 || Me is null))
                return PlayerScreen.HypnosisLog;
            var me = Me;
            if (me?.Activity == Activity.Talk && Meeting is { Step: MeetingStep.Encounter or MeetingStep.Talk or MeetingStep.Closing })
                return PlayerScreen.Encounter;
            if (me?.Activity == Activity.Battle && Battle is not null)
                return PlayerScreen.Battle;
            if (Tally is not null && me is not null && !Entering && me.Activity is not (Activity.Talk or Activity.Starbase or Activity.Battle))
                return PlayerScreen.BattleWon;
            // In a battle not yet sent (its first frame on its way), or a talk or meeting not yet told of: the place it's in.
            if (me == null || me.Activity == Activity.Hyperspace || Entering
                || me.Activity is Activity.Battle or Activity.Talk && me.SystemStar is null)
                return PlayerScreen.Hyperspace;
            if (me.Activity == Activity.Starbase && Starbase is { Screen: not StarbaseScreen.Talk })
                return PlayerScreen.Starbase;
            return me.Activity switch
            {
                Activity.Orbit => PlayerScreen.Orbit,
                Activity.Planetside => PlayerScreen.Planetside,
                _ => PlayerScreen.System,
            };
        }
    }

    /// <summary>
    /// The devices on this player's Devices list (InventoryDevices; stage 3c
    /// item 5): the shared ones the story has (the portal spawner, the Lunar
    /// base) and those their own ship holds, by what the host last sent;
    /// none before it has.
    /// </summary>
    public IReadOnlyList<int> Devices() =>
        _systems.StoryRules is { } rules && Snapshot?.Story is { } story
            ? rules.Devices.Inventory(f => story.Get(rules.Table, f), Me?.Hold?.HeldDevices ?? Array.Empty<int>())
            : Array.Empty<int>();

    /// <summary>
    /// This player's known spheres as the host last sent them (co-op rule
    /// 12, stage 6b item 4: their own, sent only to them): the races tracked
    /// in their copy, each at the strength and centre their map last
    /// showed; null with none tracked, or no snapshot yet.
    /// </summary>
    public Story.PlayerSpheres? KnownSpheres => Snapshot?.SpheresOf(PlayerId);

    /// <summary>
    /// The spheres' walk for this player's map opening now (stage 6b item
    /// 4, question 15): from their known spheres (<see cref="KnownSpheres"/>)
    /// to the actual ones the story part last carried, as the host sets
    /// their known values to the actual ones on taking the map's opening;
    /// null in QuasiSpace (UQM walks them only outside it, pstarmap.c:1598),
    /// or before the story and the ship are known.
    /// </summary>
    public Hyperspace.SphereWalk? NewSphereWalk()
    {
        if (_systems.StoryRules is not { } rules || Snapshot?.Story is not { } story || Me is not { InQuasiSpace: false })
            return null;
        var known = new Story.KnownSphere[rules.Races.Count];
        var actual = new Story.KnownSphere[rules.Races.Count];
        foreach (var k in KnownSpheres?.Known ?? Array.Empty<Story.RaceSphere>())
            if (k.Race < known.Length)
                known[k.Race] = new Story.KnownSphere(k.Strength, k.X, k.Y);
        foreach (var a in story.Spheres)
            if (a.Race < actual.Length)
                actual[a.Race] = new Story.KnownSphere(a.Strength, a.X, a.Y);
        return new Hyperspace.SphereWalk(known, actual);
    }

    /// <summary>
    /// What the message strip at the window's foot says in normal play:
    /// only what UQM's screens have no place for. The status for a while
    /// after it changes (all the while with <paramref name="holdStatus"/>:
    /// the connection lost), with the key for help as the game starts; the
    /// notice; the menus' refusals; why the game waits. The rest is in <see cref="StatusLines"/>, the debug text.
    /// </summary>
    public IReadOnlyList<string> MessageLines(bool holdStatus = false)
    {
        var lines = new List<string>();
        if (Screen == PlayerScreen.Intro)
            return lines;
        if (holdStatus || _messageTime < _statusUntil)
            lines.Add(Status);
        if (_messageTime < KeyHelpSeconds)
            lines.Add("F1: the keys");
        lines.Add(Notice);
        if (WorldHeldForMenu && Snapshot?.Ships.Count > 1)   // alone, it's as UQM's menu holds its game
            lines.Add(WorldHeldLine);
        if (GameMenu is not null && !SaveScreenUp && QuitBox is null)
        {
            if (NameEntry is not null)
                lines.Add(NameEntryKeys);
            lines.Add(Settings is null ? GameMenuMessage : SettingsMessage);
        }
        bool roster = OpenMenu?.Roster is not null;   // drawn whole, its message only says it in words
        // (As a landing site is picked UQM's own say it: the gauges, the fuel in the status message box.)
        if (Screen == PlayerScreen.Orbit && !roster && OrbitMenu?.Picking != true && _messageTime < _orbitMessageUntil)
            lines.Add(OrbitMessage);
        if (Screen is PlayerScreen.Hyperspace or PlayerScreen.System && !roster && _messageTime < _flightMessageUntil)
            lines.Add(FlightMessage);
        if (Me is not null && BombShipHeld)
            lines.Add(BombShipHeldLine);
        if (Undocking)
            lines.Add(UndockingLine);
        if (TalklessSkip && StoryPaused && JourneyShown is null)
            lines.Add("Time passes...");
        else if (WatchedReplier is { } replier)
            lines.Add($"The story's talk: {replier} replies; the game waits.");
        if (Chooser is { } chooser)
            lines.Add($"{chooser} is choosing their next ship.");
        return lines.Where(l => !string.IsNullOrEmpty(l)).ToList();
    }

    /// <summary>How long after the game starts the message lines name the key for help.</summary>
    public const double KeyHelpSeconds = 15;

    private string UndockingLine => Snapshot?.Ships.FirstOrDefault(s => s.IsHost) is { } host
        ? $"Undocking from {host.Name}'s flagship..." : "Undocking from the flagship...";

    // Who replies in the story's talk this player only watches; null when there's none, or it's theirs.
    private string? WatchedReplier => Screen == PlayerScreen.Comm && Talk is { } talk && !Replying && talk.Script != ""
        ? Snapshot?.Ships.FirstOrDefault(s => s.Id == talk.Replier)?.Name ?? talk.Replier : null;

    // Another player of this player's battle choosing their next ship (the host's pick screen, stage 4b item 10): only
    // they see it drawn; the battle runs on for the others.
    private string? Chooser => Battle?.Fighters.FirstOrDefault(f => f.PlayerId != PlayerId && f.Armada?.Pick is not null) is { } f
        ? Snapshot?.Ships.FirstOrDefault(s => s.Id == f.PlayerId)?.Name ?? f.PlayerId : null;

    /// <summary>The status panel's lines: the debug text (F3, --debug-text).</summary>
    public IReadOnlyList<string> StatusLines()
    {
        var lines = new List<string> { "Attack on Crateris", Status, Notice };
        if (HostPaused && !WorldHeldForMenu)
            lines.Add(Me?.IsHost == true ? "PAUSED - P or Pause: go on" : "PAUSED by the host");
        // The game menu and "Really Quit?" (stage 6a item 3), over the screen's own lines.
        lines.AddRange(GameMenuLines());
        if (Snapshot != null)
        {
            lines.Add($"Date {Snapshot.Year:D4}-{Snapshot.Month:D2}-{Snapshot.Day:D2}");
            if (Me is { } me)
            {
                lines.Add($"You: {Where(me)}");
                lines.Add($"Fuel {me.Fuel / 100.0:0.00} / {me.FuelCapacity / 100}");
                if (me.Hold is { } h)
                    lines.Add($"Crew {h.Crew}, landers {h.Landers}, minerals {h.MineralMass} / {h.StorageCapacity}, bio {h.BioData}, {h.ResourceUnits} RU, {h.Credits} Cr");
                if (MyLander is { } l)
                    lines.Add($"Lander: {l.Phase.ToString().ToLowerInvariant()}, crew {l.Crew}, minerals {l.MineralMass}, bio {l.BioData}");
                if (BombShipHeld)
                    lines.Add(BombShipHeldLine);
            }
            // The ships in space: the players here, and the wrecks, whose players may be away (stage 4a item 7).
            lines.Add($"Ships ({Snapshot.Ships.Count}):");
            foreach (var s in Snapshot.Ships)
                lines.Add($"  {s.Name}{(s.IsHost ? " (host, flagship)" : " (escort)")}{(s.Wrecked ? " (wreck)" : "")}  {Where(s)}");
            // The leavers' containers, as the wrecks are (stage 3c item 5).
            if (Snapshot.Containers is { Count: > 0 } containers)
            {
                lines.Add($"Containers ({containers.Count}):");
                foreach (var c in containers)
                    lines.Add($"  {c.OwnerName}'s container ({c.Devices} device{(c.Devices == 1 ? "" : "s")})  {Where(c)}");
            }
        }
        if (Undocking)
            lines.Add(UndockingLine);
        if (JourneyShown is int entries && !TalkShown)
        {
            // The hypnosis's journey (stage 3c item 10): the log screen covers the panel; said here for the record.
            lines.Add(entries == 0 ? "Everything fades to black..." : "The captain's log:");
            foreach (var entry in Story.CaptainsLog.Entries.Take(entries))
                lines.Add("  " + entry.Text);
        }
        else if (TalklessSkip && StoryPaused)
            lines.Add("Time passes...");   // no talk: nothing to answer or page
        else if (Screen == PlayerScreen.BattleWon && Tally is { } tally)
            lines.Add($"Battle won: {tally.Destroyed} ship{(tally.Destroyed == 1 ? "" : "s")} destroyed, {tally.Salvage} RU scavenged; a key hurries it, Esc ends it");
        else if (Talk is { } talk && (Me?.Activity == Activity.Talk || StoryPaused || TalkShown))
        {
            if (!Replying && talk.Script != "")
            {
                string who = Snapshot?.Ships.FirstOrDefault(s => s.Id == talk.Replier)?.Name ?? talk.Replier;
                lines.Add($"The story's talk: {who} replies; the game waits.");
            }
            // The communication screen shows the talk itself.
            if (talk.Step == VisitStep.TimePassing)
                lines.Add("Time passes...");
            if (Replying)
                lines.Add(Replying && talk.Replies.Count > 0
                    ? "Esc: skip the lines, then the summary; Left, right: a page back or on; Up, down: choose a reply; Enter: say it"
                    : "Esc: skip the lines, then the summary; Left, right: a page back or on");
            // Watching a story talk: the replier pages the lines, and this screen follows (decision 7).
        }
        else if (Me?.Activity == Activity.Talk && Meeting is { OffersChoice: true } meeting)
            lines.AddRange(EncounterLines(meeting));
        else if (Me?.Activity == Activity.Talk)
        {
            // In a talk whose view hasn't come yet: no keys to show.
        }
        else if (Me?.Activity == Activity.Starbase && Starbase is { } sb)
            lines.AddRange(StarbaseLines(sb));
        else if (Me?.Activity == Activity.Planetside)
            lines.Add("Arrows: turn and thrust; Space: fire; Esc: take off");
        else if (Battle is not null && PickScreen?.Menu is { } pick)
        {
            // The pick screen (drawn over the battle since stage 4b item 10), said in words too.
            var lit = PickScreen.Lit;
            string under = lit is null ? "no ship that can fight"
                : (lit.Slot is int slot ? $"the {lit.Ship} in slot {slot + 1}" : "the flagship")
                  + $", crew {(lit.Crew >= lit.MaxCrew ? $"{lit.Crew}" : $"{lit.Crew}/{lit.MaxCrew}")}";
            lines.Add($"Choose a ship: {under}" + (pick.OnFlagship ? " (the last choice)" : ""));
            lines.Add("Arrows: another ship; Enter: send it in");
        }
        else if (Battle is { } battle)
        {
            // The status panel in words, in the status lines (the battle screen draws it).
            var mine = battle.FighterOf(PlayerId)!.Status;
            lines.Add($"In battle against the {Combat.ShipDescriptions.Named(battle.Enemy.Ship)}: crew {mine.Crew}/{mine.MaxCrew}, energy {mine.Energy}/{mine.MaxEnergy}; "
                + $"the enemy's crew {battle.Enemy.Crew}/{battle.Enemy.MaxCrew}");
            if (Chooser is { } chooser)
                lines.Add($"{chooser} is choosing their next ship.");
            lines.Add("Arrows: turn and thrust; Space: fire; Shift: special; Esc: retreat, where allowed");
        }
        else if (Place is { } place && Rescue is null)
        {
            var rows = place.Rows(Snapshot);
            lines.Add(PlaceTitle + " " + string.Join("   ", rows.Select((r, i) => i == place.Selected ? $"> {PlaceWords(r)} <" : PlaceWords(r))));
            lines.Add(PlaceKeys);
        }
        else if (FlightMenu is not null)
            lines.Add((FlightMenu.InSystem ? "The system menu" : "The hyperspace menu") + ": arrows choose, Enter selects, "
                + (FlightMenu.Page == ShipMenu.MenuPage.Orbit ? "Navigate goes back to flight" : "Esc goes back"));
        else if (Me?.Activity != Activity.Orbit && !Entering && Me?.Wrecked != true && JourneyShown is null)
            lines.Add("Arrows: turn and thrust; Esc: the menu");
        // The Manifest's Devices list is drawn in the status area (DevicesDisplay), which hides this panel while it's open.
        // The giving screen is drawn in the status area, which hides this panel while it's open.
        // Nothing to give on the hypnosis's journey (review round 1), nor the about screen over its log.
        bool onLog = Screen == PlayerScreen.HypnosisLog;
        if (Trade is null && Me?.Wrecked != true && TradeScreen.Others(Snapshot, PlayerId).Count > 0 && !StoryPaused && !HostPaused && !TalkShown
                && JourneyShown is null)   // giving waits while a talk goes on
            lines.Add("T: give another player something");
        if (Me?.IsHost == true && !HostPaused)
            lines.Add("P or Pause: pause the game");
        if (!onLog)
            lines.Add("F1: about and credits");
        lines.Add("F10: quit");
        return lines.Where(l => !string.IsNullOrEmpty(l)).ToList();
    }

    private static readonly string[] StarbaseItems = { "Talk to the commander", "Outfit the ship", "The shipyard", "Leave" };
    private static readonly string[] OutfitItems = { "Fuel", "Modules", "Save/Load", "Exit" };
    private static readonly string[] YardItems = { "Crew", "Save/Load", "Exit" };

    /// <summary>A module's name, in words (the status panel's, listing the outfitting menu as its keys' help, row 45).</summary>
    public static string ModuleName(byte piece) => piece switch
    {
        ShipModules.PlanetLander => "planet lander",
        ShipModules.FusionThruster => "fusion thruster",
        ShipModules.TurningJets => "turning jets",
        ShipModules.CrewPod => "crew pod",
        ShipModules.StorageBay => "storage bay",
        ShipModules.FuelTank => "fuel tank",
        ShipModules.HighEfficiencyFuelSystem => "high-efficiency fuel system",
        ShipModules.DynamoUnit => "dynamo unit",
        ShipModules.ShivaFurnace => "shiva furnace",
        ShipModules.GunWeapon => "ion-bolt gun",
        ShipModules.BlasterWeapon => "fusion blaster",
        ShipModules.CannonWeapon => "hellbore cannon",
        ShipModules.TrackingSystem => "tracking system",
        ShipModules.AntimissileDefense => "point defense",
        < ShipModules.EmptySlot => "the bomb",
        _ => "empty",
    };

    private static string Menu(IReadOnlyList<string> items, int at) =>
        string.Join("  ", items.Select((x, i) => i == at ? $"[{x}]" : x));

    // The starbase's screens in words beside their picture: where the cursor is, and the keys.
    private IEnumerable<string> StarbaseLines(StarbaseView sb)
    {
        var me = Me!;
        switch (sb.Screen)
        {
            case StarbaseScreen.Menu:
                yield return "The allied starbase:";
                yield return Menu(StarbaseItems, sb.State);
                yield return "Arrows: choose; Enter: go";
                break;
            case StarbaseScreen.Outfit when !sb.Installing:
                yield return "Outfitting:";
                yield return sb.OutfitState == OutfitMenu.DoFuel
                    ? "Fuel: up, down a unit; PgUp, PgDn a bar; Enter: done"
                    : Menu(OutfitItems, sb.OutfitState);
                if (sb.OutfitState != OutfitMenu.DoFuel)
                    yield return "Arrows: choose; Enter: go";
                break;
            case StarbaseScreen.Outfit when me.Modules is { } m:
                byte state = sb.OutfitState;
                var row = state switch
                {
                    ShipModules.PlanetLander or ShipModules.EmptyLander => SlotKind.Lander,
                    ShipModules.FusionThruster or ShipModules.EmptyDrive => SlotKind.Drive,
                    ShipModules.TurningJets or ShipModules.EmptyJet => SlotKind.Jet,
                    _ => SlotKind.Module,
                };
                string Slots(SlotKind kind)
                {
                    var pieces = kind switch
                    {
                        SlotKind.Lander => Enumerable.Range(0, ShipHold.MaxLanders)
                            .Select(i => i < (me.Hold?.Landers ?? 0) ? ShipModules.PlanetLander : ShipModules.EmptyLander).ToArray(),
                        SlotKind.Drive => m.Drives!,
                        SlotKind.Jet => m.Jets!,
                        _ => m.Modules!,
                    };
                    return string.Join(" ", pieces.Select((p, i) =>
                        (kind == row && i == sb.OutfitItem ? ">" : "") + (p < ShipModules.EmptySlot ? ModuleName(p).Split(' ')[0] : ".")));
                }
                yield return $"Drives:  {Slots(SlotKind.Drive)}";
                yield return $"Jets:    {Slots(SlotKind.Jet)}";
                yield return $"Modules: {Slots(SlotKind.Module)}";
                yield return $"Landers: {Slots(SlotKind.Lander)}";
                if (state < ShipModules.EmptySlot)
                {
                    // The ship's own price (an escort's lander and bay after the bomb: Outfitting.CostFor; stage 3c item
                    // 11, review round 1), as the host charges it.
                    int cost = Snapshot?.Story is { } st && _systems.StoryRules is { } rules
                        ? Outfitting.CostFor(st.ModuleCost[state], rules.ModuleCost.GetValueOrDefault(ShipModules.Names[state]),
                            st.Get(rules.Table, "CHMMR_BOMB_STATE"), me.Kind, ShipModules.Names[state])
                        : Snapshot?.Story?.ModuleCost[state] ?? 0;
                    yield return $"Buy: {ModuleName(state)}, {cost * ModuleCostScale} RU (left, right: choose; Enter: buy; Esc: back)";
                }
                else
                    yield return "Up, down: the row; left, right: the slot; Enter: buy into an empty one, or sell; Esc: back";
                break;
            case StarbaseScreen.Shipyard:
                yield return "The shipyard:";
                yield return sb.YardMode switch
                {
                    YardMode.Crew when !ShipyardMenu.OnFlagship(sb.YardCursor) =>
                        FleetShipIn(sb.YardCursor) is { } crewed
                            ? $"{crewed.Race} in slot {sb.YardCursor + 1}: crew {crewed.Crew}, {Snapshot?.Story?.CrewCost} RU each: up hires, down sends away (the last gives its cost back); Enter: done (a ship of no crew is scrapped)"
                            : $"Hangar slot {sb.YardCursor + 1}",
                    YardMode.Crew =>
                        $"Crew {me.Hold?.Crew} of {CrewRoom(me)}, {Snapshot?.Story?.CrewCost} RU each: up hires, down sends away; Enter: done",
                    YardMode.Build =>
                        $"Build into slot {sb.YardCursor + 1}: {sb.YardBuildRace ?? "?"} (arrows: another ship; Enter: build; Esc: back)",
                    YardMode.Ships => ShipyardMenu.OnFlagship(sb.YardCursor)
                        ? "The flagship (arrows: the hangar's slots; Enter: its crew; Esc: back)"
                        : Fleet is null
                            ? $"Hangar slot {(sb.YardCursor & 0xF) + 1}: the host's fleet (arrows: move; Esc: back)"
                            : FleetShipIn(sb.YardCursor) is { } ship
                                ? $"Hangar slot {sb.YardCursor + 1}: {ship.Race}, crew {ship.Crew} (arrows: move; Enter: its crew; Esc: back)"
                                : $"Hangar slot {sb.YardCursor + 1}, empty (arrows: move; Enter: build a ship; Esc: back)",
                    _ => Menu(YardItems, sb.YardState),
                };
                break;
        }
    }

    // The host's fleet ship in a hangar slot (the host's own fleet; none for a guest).
    private FleetShip? FleetShipIn(byte slot) => Fleet?.Ships.FirstOrDefault(s => s.Slot == slot);

    /// <summary>MODULE_COST_SCALE (data/modules.json): resource units a unit of a module's cost.</summary>
    public int ModuleCostScale { get; set; } = 50;

    private static int CrewRoom(ShipSnapshot me) =>
        me.Modules is { } m ? ShipModules.Restore(m).CrewCapacity : 0;

    /// <summary>Where a leaver's container is, in words (stage 3c item 5): its place in hyperspace, or its system and world.</summary>
    public string Where(ContainerSnapshot c)
    {
        if (c.Star is not int star)
            return $"{(c.Quasi ? "QuasiSpace" : "hyperspace")} {Units.LogXToUniverse(c.X) / 10.0:0.0} : {Units.LogYToUniverse(c.Y) / 10.0:0.0}";
        var at = _systems.Map.Stars[star];
        string cluster = _names?.Cluster(at) ?? $"star {star}";
        return c.InnerPlanet is int p ? $"the {cluster} system, near {_names?.PlanetName(at, p) ?? $"planet {p}"}" : $"the {cluster} system";
    }

    // A ship's place in hyperspace or QuasiSpace (stage 3c item 9), in the coordinates the game shows.
    private static string SpaceWhere(ShipSnapshot s) =>
        $"{(s.InQuasiSpace ? "QuasiSpace" : "hyperspace")} {s.UniverseX / 10.0:0.0} : {s.UniverseY / 10.0:0.0}";

    // What a crossing's spin goes into (stage 3c item 9).
    private static string Crossing(StarEntryState e) => e.Kind switch
    {
        EntryKind.Vortex => "entering a vortex,",
        EntryKind.ArilouHome => "entering the Arilou's homeworld,",
        EntryKind.IntoQuasiSpace => "entering a portal to QuasiSpace,",
        _ => "entering the portal to hyperspace,",
    };

    /// <summary>Where a ship is, in words (entering a star while its entry plays, as the screen shows it).</summary>
    public string Where(ShipSnapshot s)
    {
        if (s.Activity == Activity.Hyperspace || s.SystemStar is not int star)
            return Entries.Of(s.Id)?.State is { Crossing: true } crossing ? $"{Crossing(crossing)} {SpaceWhere(s)}" : SpaceWhere(s);
        var at = _systems.Map.Stars[star];
        string cluster = _names?.Cluster(at) ?? $"star {star}";
        if (Entries.Playing(s.Id))
            return $"entering {cluster}";
        return s.Activity switch
        {
            Activity.InnerSystem when s.InnerPlanet is int p => $"the {cluster} system, near {_names?.PlanetName(at, p) ?? $"planet {p}"}",
            Activity.Talk when s.InnerPlanet is int p => $"talking by {_names?.PlanetName(at, p) ?? $"planet {p}"}, {cluster}",   // at the starbase, or meeting a group
            Activity.Starbase when s.InnerPlanet is int p => $"docked at the starbase by {_names?.PlanetName(at, p) ?? $"planet {p}"}, {cluster}",
            Activity.Planetside when s.OrbitPlanet is int p =>
                $"landed on {_names?.PlanetOrMoon(at, p, s.OrbitMoon) ?? $"planet {p}" + (s.OrbitMoon is int m ? $" moon {m}" : "")}, {cluster}",
            Activity.Orbit when s.OrbitPlanet is int p =>
                $"orbiting {_names?.PlanetOrMoon(at, p, s.OrbitMoon) ?? $"planet {p}" + (s.OrbitMoon is int m ? $" moon {m}" : "")}, {cluster}",
            _ => $"the {cluster} system",
        };
    }

    /// <summary>
    /// Whether this player's ship is the bomb ship held by the starbase
    /// while its visit waits (stage 3c item 11: GameWorld.BombShipHeld, its
    /// keys doing nothing), as the snapshot shows it: the host's flagship in
    /// a system's flight with CHMMR_BOMB_STATE 2 and the starbase there,
    /// no story pause on (the ship is moved the frame its talk is over, and
    /// its visit, or a pause, takes it out of flight as it begins). Review
    /// round 2: nothing on its screen said so.
    /// </summary>
    public bool BombShipHeld =>
        Me is { IsHost: true, Activity: Activity.OuterSystem or Activity.InnerSystem } && Snapshot is { StoryPause: null, Story: { } story }
        && _systems.StoryRules is { } rules && story.Get(rules.Table, "CHMMR_BOMB_STATE") == 2
        && story.Get(rules.Table, "STARBASE_AVAILABLE") != 0;

    /// <summary>The status line while the bomb ship is held (<see cref="BombShipHeld"/>).</summary>
    public const string BombShipHeldLine = "The Chmmr hold the flagship at the starbase until the commander is free.";

    /// <summary>
    /// The systems as the story the host sends makes them (stage 3c item 11:
    /// Procyon's world once the Chmmr are unleashed, Spathiwa's shield), as
    /// the host's world has them (<see cref="SystemCatalog.ForStory"/>).
    /// </summary>
    public SystemCatalog SystemsNow => _systems.ForStory(SystemStoryState.Of(Snapshot?.Story, _systems.StoryRules?.Table));

    /// <summary>
    /// Keeps the orbit menu for the current visit to a world, through a
    /// landing too (UQM comes back to the scan screen with what was found);
    /// none when not in orbit.
    /// </summary>
    private void UpdateOrbitMenu()
    {
        var me = Me;
        if (me?.Activity is Activity.Orbit or Activity.Planetside && me.SystemStar is int star && me.OrbitPlanet is int planet)
        {
            var world = new WorldId(star, planet, me.OrbitMoon);
            if (OrbitMenu?.World != world)
            {
                // A new visit: the menu starts afresh, nothing found yet.
                // In orbit as the host has it: the Umgah's world too, once the story opens it (stage 3c item 10).
                OrbitMenu = new OrbitMenu(world, SystemsNow[star].EnterOrbit(planet, me.OrbitMoon, petsWorldOpen: true))
                {
                    Inventory = Devices, Fleet = Fleet, SiteStart = SiteStart,
                };
                OrbitMessage = "";
                _wasSweeping = false;
                _deviceAsked = false;   // an answer still on its way finds no list of this visit's to wait
            }
        }
        else if (OrbitMenu is not null)
        {
            OrbitMenu = null;
            _deviceAsked = false;
        }
    }
}
