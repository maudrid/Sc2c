// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// The host's side of a game, without Godot: the world, the guests by
/// their network peer, their input, saves, and the testing start options.
/// The Godot layer moves messages and files; this decides what they do.
/// The host's own player plays through the same input path, with the same
/// delay (<see cref="Step"/>).
/// </summary>
public sealed class HostSession
{
    private readonly Dictionary<long, string> _peers = new();
    // The guests watching the intro before their first join (the endgame plan's item 9), by peer: no ship yet, so
    // sent no snapshot or view, only the notices of the game's end (GameWorld.WatchingIntro).
    private readonly Dictionary<long, string> _watching = new();
    private SnapshotSender _snapshots = new();
    // The connections told of a load in the session (stage 6a item 4), by peer, with the load's number they were told:
    // out of the game until they say hello again with that number, which rejoins them through the join path.
    private readonly Dictionary<long, int> _rejoining = new();
    // The connections not yet in the game, by when they connected (seconds by Clock), and when each connection last
    // sent input; the connections to close (audit findings F10 and F11: TakePeersToDrop).
    private readonly Dictionary<long, double> _connected = new();
    private readonly Dictionary<long, double> _heard = new();
    private readonly List<long> _toDrop = new();

    /// <summary>
    /// How long a connection may go without a hello that puts it in the
    /// game (joined, or watching the intro) before it's closed: a client
    /// that stalls, one too old to send a raw hello (before protocol 47) or
    /// anything else that connects and says nothing holds one of the
    /// game's connection slots only that long (audit finding F10).
    /// </summary>
    public const double HelloSeconds = 10;

    /// <summary>
    /// How long a guest's connection must have sent no input for a hello
    /// of the same player from a new connection to replace it: a client
    /// sends its input every frame it has a snapshot, so a connection
    /// silent that long is one that died without closing (a crash, a
    /// dropped network), which ENet would only time out later; a live one
    /// keeps its player (audit finding F11).
    /// </summary>
    public const double SilentSeconds = 1;

    /// <summary>
    /// How long a guest's connection may send no input before the host
    /// lets it go on its own (its player leaves, as at a disconnect: out of
    /// a battle, its ship waiting): a live client sends every frame, so it's
    /// a connection that died without closing, let go well before ENet's
    /// own timeout (up to 30 s), freeing its slot for the player's rejoin in
    /// a full game (audit finding F11).
    /// </summary>
    public const double DeadSeconds = 5;

    /// <summary>The time in seconds the connections' limits are measured in (tests set their own).</summary>
    public Func<double> Clock { get; set; } = () => Environment.TickCount64 / 1000.0;

    private HostSession(GameWorld world) => World = world;

    /// <summary>A host session over a world made otherwise (tests: a world set up as the endgame's helpers make it).</summary>
    internal static HostSession Over(GameWorld world) => new(world);

    /// <summary>The game: the one the session started with, or the save the host last loaded in the session (<see cref="LoadInSession"/>).</summary>
    public GameWorld World { get; private set; }

    /// <summary>
    /// How many saved games the host has loaded in the session (stage 6a
    /// item 4): 0 for the game it started with. Guests are told it with each
    /// load; each snapshot and each guest's input carry it (protocol 51), so
    /// the old game's aren't taken for the new one's.
    /// </summary>
    public int Game { get; private set; }

    /// <summary>The host's player id (a loaded game's is the save's).</summary>
    public string HostId => World.Host.Id;

    /// <summary>Guests in the game, by peer, those watching the intro before their first join among them.</summary>
    public int Guests => _peers.Count + _watching.Count;

    /// <summary>The peers of the guests in the game, who are sent snapshots.</summary>
    public IEnumerable<long> GuestPeers => _peers.Keys;

    /// <summary>Whether a peer has a player in the game, or is watching the intro before its first join (a refused hello from it mustn't close its connection).</summary>
    public bool InGame(long peer) => _peers.ContainsKey(peer) || _watching.ContainsKey(peer);

    /// <summary>Whether a peer is watching the intro before its first join (the endgame plan's item 9).</summary>
    public bool WatchingIntro(long peer) => _watching.ContainsKey(peer);

    /// <summary>
    /// Whether the host's player is watching the intro at the new game's
    /// start (the endgame plan's item 9): the game waits for it, under the
    /// host's pause (<see cref="BeginHostIntro"/>).
    /// </summary>
    public bool HostIntro { get; private set; }

    /// <summary>
    /// A new game's intro on the host's screen (the endgame plan's item 9,
    /// question 5): the game waits until it ends, as UQM's starts after
    /// Introduction, under the host's pause (every guest is shown it; one
    /// joining meanwhile watches their own intro, then waits with the rest);
    /// the pause key can't lift it meanwhile. False if the game is over.
    /// </summary>
    public bool BeginHostIntro()
    {
        if (HostIntro || !World.SetHostPause(true))
            return false;
        HostIntro = true;
        Logged?.Invoke("New game: the intro plays on the host's screen, the game waiting for it");
        return true;
    }

    /// <summary>The host's intro has ended (Esc, or run out): the game starts, the pause lifted.</summary>
    public void HostIntroShown()
    {
        if (!HostIntro)
            return;
        HostIntro = false;
        World.SetHostPause(false);
        Logged?.Invoke("The host's intro is over: the game starts");
    }

    public event Action<string>? Logged;

    /// <summary>A new game: the host in the flagship, in hyperspace at the start.</summary>
    public static HostSession New(GameSettings settings, NewGameData data, string hostId, string hostName,
        SystemCatalog systems, ContactShapes shapes) =>
        new(GameWorld.NewGame(settings, data, hostId, hostName, systems, shapes)) { NewGame = true };

    /// <summary>Whether this is a new game (<see cref="New"/>), not a loaded one.</summary>
    public bool NewGame { get; private set; }

    /// <summary>
    /// Whether the host's screen starts with the intro (the endgame plan's
    /// item 9, question 5): at a new game, as UQM's Introduction runs only
    /// when a new game starts (restart.c), not a loaded one; nor at a
    /// testing start (<paramref name="testingStart"/>: --start-at and the
    /// like, which put the game somewhere else at once), nor with
    /// <paramref name="skip"/> (--skip-intro).
    /// </summary>
    public bool StartsWithIntro(bool testingStart, bool skip) => NewGame && !testingStart && !skip;

    /// <summary>A saved game; the host (the save's) joins it under <paramref name="hostName"/>.</summary>
    public static HostSession Load(string json, string hostName, SystemCatalog systems, ContactShapes shapes)
    {
        var world = HostSave.FromJson(json, systems, shapes);
        world.Join(world.Host.Id, hostName);
        return new HostSession(world);
    }

    /// <summary>
    /// Loading in a session (stage 6a item 4, the stage 6 plan's rule 4 and
    /// question 5): the save in <paramref name="json"/> replaces the running
    /// game, the server and its connections kept, the host not asked first.
    /// The save loads as at the start (<see cref="Load"/>: its finale's
    /// step, the days' events since; the host back in it, the save's host,
    /// with no intro: a loaded game), and the content the running world was
    /// given goes to the new one (its dialogue locks none held). Nothing of
    /// the old game is kept: each guest's pending views, notices, battles,
    /// meetings and logs, the snapshots sent, the hold for the host's game
    /// menu and the host's intro go with it; the testing settings
    /// (<see cref="EncounterChoice"/>, <see cref="MeetingReplies"/>, the
    /// guests' start) stay. Every guest connected (one watching their intro
    /// too, and one still rejoining an earlier load) is out of the game until
    /// it says hello again with this load's number (<see cref="Game"/>,
    /// within <see cref="HelloSeconds"/>, or its connection is closed), which
    /// rejoins it through the join path: a player the save holds as a rejoin,
    /// their ship where the save has it; one it doesn't as a first join, with
    /// the intro if their client plays it. Returns the peers to tell
    /// (GameLoaded). A save that won't load throws (as <see cref="Load"/>),
    /// and so does a load once the game is over (InvalidOperationException:
    /// from the main menu, item 5), the running game left as it was.
    /// </summary>
    public IReadOnlyList<long> LoadInSession(string json, SystemCatalog systems, ContactShapes shapes)
    {
        if (World.GameOver)
            throw new InvalidOperationException("The game is over.");
        var old = World;
        var world = HostSave.FromJson(json, systems, shapes);
        world.Join(world.Host.Id, old.Host.Name);
        world.TalkLibrary = old.TalkLibrary;
        world.DeviceNames = old.DeviceNames;
        world.BattleKit = old.BattleKit;
        world.DialogueLocks = old.DialogueLocks?.Unheld();
        var told = _peers.Keys.Concat(_watching.Keys).Concat(_rejoining.Keys).Distinct().ToList();
        World = world;
        Game++;
        NewGame = false;
        HostIntro = false;
        MenuHeld = false;   // the new world isn't held; the host's menu has gone with the old game
        _startedAt = false;
        _endingAt = null;
        _snapshots = new SnapshotSender();
        _lastSnapshot = null;
        _gameOverSnapshot = false;
        _gameOverLogged = false;
        _talkSent.Clear();
        _meetingSent.Clear();
        _journeySent.Clear();
        _starbaseSent.Clear();
        _logEntriesLogged.Clear();
        _pausesLogged.Clear();
        _visitLogged = default;
        _meetingsLogged.Clear();
        _inBattle.Clear();
        _wrecks.Clear();
        _notices.Clear();
        _awayNotices.Clear();
        _toldOut.Clear();
        _toJoinBattle.Clear();
        _peers.Clear();
        _watching.Clear();
        double now = Clock();
        foreach (var peer in told)
        {
            _rejoining[peer] = Game;
            _connected[peer] = now;   // its hello awaited, as a new connection's
            _heard.Remove(peer);
        }
        Logged?.Invoke($"Loaded a saved game into the session (load {Game}, game {world.GameId}): "
            + (told.Count == 0 ? "no guests to tell" : $"{told.Count} guest{(told.Count == 1 ? "" : "s")} told, each to rejoin it"));
        return told;
    }

    // Where a player's ship is, for the log of a rejoin into a loaded game.
    private string PlaceOf(string id)
    {
        if (World.Find(id)?.Ship is not { } ship)
            return "";
        var f = ship.Flight;
        return $", {ship.Activity}{(ship.SystemStar is int star ? $" in system {star}" : "")}, log {f.LogX}:{f.LogY}";
    }

    /// <summary>
    /// The game as the host's save, or null once the flagship is lost (from
    /// the frame its crew ran out, or it surrendered to the Ur-Quan, through
    /// the game over: decision 12, the save is kept as it was, so loading it
    /// goes back to before the battle the flagship was lost in, or the talk
    /// it surrendered in), or while it waits at the closing lines of the talk
    /// it surrenders in (<see cref="GameWorld.FlagshipSurrendering"/>: the
    /// game over to come), so neither the autosave nor quitting writes one;
    /// nor once the game is won (the endgame plan's item 6, question 4:
    /// nothing is saved after the victory, the host's save the last one
    /// before it). Meetings at their closing lines are saved with their
    /// talks' ends (question 13), what couldn't be made logged. The save is
    /// named <paramref name="name"/> (empty: unnamed, as the autosaves are)
    /// and saved now (<paramref name="savedAt"/>, UTC, if given).
    /// </summary>
    public string? SaveJson(string name = "", DateTime? savedAt = null) =>
        World.GameLost || World.Won || World.FlagshipSurrendering ? null
        : HostSave.ToJson(World, Logged, name, savedAt ?? DateTime.UtcNow);

    /// <summary>
    /// --start-at: the host's ship in hyperspace at universe coordinates, at
    /// rest, out of QuasiSpace, as a loaded game's there (put on an open
    /// portal it's on, stage 3c item 9); a spawner's portal a loaded game
    /// had open is dropped. Only from hyperspace: a game loaded with the host
    /// in a system or in orbit is left where it is (InvalidOperationException).
    /// </summary>
    public string StartAt(short x, short y)
    {
        var host = World.Host.Ship;
        if (host.Activity != Activity.Hyperspace)
            throw new InvalidOperationException($"the host is in {host.Activity}, not hyperspace");
        host.Flight.PlaceAtUniverse(x, y);
        host.Flight.Stop();
        host.Flight.StarJustLeft = null;
        host.ArilouSpaceSide = 0;   // out of QuasiSpace, if a loaded game had it there (stage 3c item 9)
        host.Portal = null;   // a loaded game's spawner's portal is where it was, not here: dropped
        World.AppearsAsLoaded(World.Host);   // as a loaded game's ship where it's put: a portal it's on puts it on it
        _startedAt = true;
        return $"Starting in hyperspace at {x}:{y}";
    }

    /// <summary>
    /// --start-quasispace: the host's ship in QuasiSpace at universe
    /// coordinates, at rest (stage 3c item 9), as a loaded game's there: on
    /// the portal home if it's open there. Only from hyperspace, as
    /// --start-at (InvalidOperationException).
    /// </summary>
    public string StartInQuasiSpace(short x, short y)
    {
        World.PutInQuasiSpace(HostId, x, y);
        return $"Starting in QuasiSpace at {x}:{y}";
    }

    /// <summary>
    /// --start-autopilot (testing, stage 6b item 1): the host's ship's
    /// autopilot set to a universe point of its space as the star map's
    /// Enter and closing set one (stage 6b item 2: <see cref="OnStarMap"/>'s
    /// Set then Closed, the host's checks: at the ship's own place it's a
    /// clear; from orbit the closing leaves orbit, reading (fy)).
    /// InvalidOperationException for a refusal (not in flight or orbit, the
    /// lander down, ...); ArgumentOutOfRangeException for a point outside
    /// the universe.
    /// </summary>
    public string StartAutopilot(short x, short y)
    {
        if (!StarMapMessage.InUniverse(x, y))
            throw new ArgumentOutOfRangeException(nameof(x), $"{x}:{y} is outside the universe");
        var activity = World.Host.Ship.Activity;
        var refusal = World.OnStarMap(HostId, StarMapMessage.Set(x, y));
        if (refusal != StarMapRefusal.None)
            throw new InvalidOperationException($"the host is in {activity}: the autopilot is refused ({refusal})");
        bool set = World.Host.Ship.Flight.Autopilot is not null;
        World.OnStarMap(HostId, StarMapMessage.Closed);
        return !set ? $"Not starting on the autopilot: {x}:{y} is where the ship is"
            : activity == Activity.Orbit ? $"Starting on the autopilot to {x}:{y}, leaving orbit"
            : $"Starting on the autopilot to {x}:{y}";
    }

    // Whether --start-at put the host in hyperspace (--start-encounter's group comes there).
    private bool _startedAt;

    /// <summary>--start-orbit: the host's ship in orbit there (ArgumentException if there's no such world).</summary>
    public string StartInOrbit(int star, int planet, int? moon)
    {
        World.PutInOrbit(HostId, star, planet, moon);
        return $"Starting in orbit: star {star} planet {planet}" + (moon is int m ? $" moon {m}" : "");
    }

    /// <summary>
    /// --start-minerals (testing): the host's hold starts with these
    /// minerals (the 8 element categories' amounts), as if mined, to sell
    /// at the starbase (ArgumentException if they're not 8 or don't fit).
    /// </summary>
    public string StartWithMinerals(IReadOnlyList<int> amounts)
    {
        var hold = World.Host.Ship.Hold;
        if (amounts.Count != ShipHold.Categories || amounts.Any(a => a < 0))
            throw new ArgumentException($"{ShipHold.Categories} amounts, none below 0");
        if (amounts.Sum() > hold.FreeStorage)
            throw new ArgumentException($"{amounts.Sum()} units don't fit in {hold.FreeStorage} free");
        hold.MoveCargo(amounts, 0, 1);
        return $"Starting with {amounts.Sum()} units of minerals";
    }

    /// <summary>--start-units (testing): the host's wallet starts with these resource units.</summary>
    public string StartWithUnits(uint units)
    {
        World.Host.Ship.Hold.ResourceUnits = units;
        return $"Starting with {units} resource units";
    }

    /// <summary>--start-credits (testing): the host starts with these Melnorme credits (stage 3b-2 item 3: giving them).</summary>
    public string StartWithCredits(uint credits)
    {
        World.Host.Ship.Hold.Credits = credits;
        return $"Starting with {credits} Melnorme credits";
    }

    /// <summary>
    /// --start-fuel N (testing, stage 3b-2 item 4): the host's ship starts
    /// with N units of fuel, up to its tanks (0: stranded, for the
    /// Melnorme's rescue).
    /// </summary>
    public string StartWithFuel(uint units)
    {
        var flight = World.Host.Ship.Flight;
        flight.Fuel = (uint)Math.Min((ulong)units * Hyperspace.Fuel.Scale, flight.FuelCapacity);   // not wrapped (audit finding F64)
        return $"Starting with {flight.Fuel / Hyperspace.Fuel.Scale} units of fuel";
    }

    /// <summary>
    /// --start-bomb-ship (testing, the endgame plan's item 2): the host's
    /// flagship is the bomb ship at once, where it is
    /// (<see cref="GameWorld.MakeBombShip"/>: the Chmmr's rebuild and the
    /// bomb installed). Needs the story (InvalidOperationException).
    /// </summary>
    public string StartBombShip() => World.MakeBombShip();

    // --start-ending's victory: the world frame it comes at (null: none due).
    private long? _endingAt;

    /// <summary>
    /// --start-ending [FRAMES] (testing, the endgame plan's item 6): the
    /// victory, as the bomb's carrier through the Sa-Matra's gate brings it
    /// (<see cref="GameWorld.Won"/>), at the next step (0) or once the world
    /// has run FRAMES frames more, wherever the host and the guests are then,
    /// so guests can join first; with the host's flagship as it is (with
    /// --start-bomb-ship, the bomb ship), whose slots the ending's slides draw.
    /// Nothing once the game is over by then (won already, or lost), or being
    /// lost (its game over to come: the flagship surrendering at its talk's
    /// closing lines, say), the log saying which. Refused
    /// (InvalidOperationException) once the game is over, and for FRAMES
    /// below 0 (ArgumentOutOfRangeException).
    /// </summary>
    public string StartEnding(long frames = 0)
    {
        if (frames < 0)
            throw new ArgumentOutOfRangeException(nameof(frames), "--start-ending's frames are 0 or more");
        if (World.GameOver)
            throw new InvalidOperationException("the game is over");
        _endingAt = World.Frame + frames;
        return frames == 0 ? "The victory comes at once (--start-ending)" : $"The victory comes in {frames} frames (--start-ending)";
    }

    /// <summary>
    /// --start-devices (testing): these devices (by globdata.h's name, as
    /// data/devices.json has them, or number) are had: the shared ones (the
    /// portal spawner, the Lunar base) by their story field, every other
    /// one aboard the host's ship (stage 3c item 5: devices are held by
    /// ships), the Ultron in the state given, and the recorded ones'
    /// shared record set too (found or sold). Ones the Manifest never lists
    /// are refused (ArgumentException), as are two of the Ultron's states,
    /// which share one field.
    /// </summary>
    public string StartWithDevices(IEnumerable<string> devices)
    {
        if (World.Story is not { } story || World.Systems?.StoryRules is not { } rules)
            throw new InvalidOperationException("the story needs the content");
        var table = rules.Devices;
        var chosen = new List<Crateris.Core.Story.Device>();
        foreach (var name in devices)
        {
            var d = (int.TryParse(name, out int n) ? table.All.ElementAtOrDefault(n) : null)
                ?? table.All.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))
                ?? throw new ArgumentException($"no device {name}");
            if (!d.Listed)
                throw new ArgumentException($"{d.Name} is never listed");
            if (chosen.Any(c => c.Field == d.Field && c.Value != d.Value))
                throw new ArgumentException($"{d.Name} and {chosen.First(c => c.Field == d.Field).Name} are one field's values");
            chosen.Add(d);
        }
        foreach (var d in chosen)
            SetDeviceField(d.Field!, d.Value ?? 1);
        return $"Starting with {chosen.Count} devices aboard";
    }

    // A device's field set as the set-up options set it: a device held by
    // ships on the host's ship (with a recorded one's shared record), a
    // shared one in the story.
    private void SetDeviceField(string field, int value)
    {
        if (!DeviceTable.HeldByShips(field))
        {
            World.Story!.Set(field, value);
            return;
        }
        PlayerTalkShip.SetDeviceOf(World, World.Host, field, value);
        if (DeviceTable.RecordedFields.Contains(field))
            World.Story!.Set(field, value);
    }

    /// <summary>
    /// --start-state NAME=VALUE,... (testing, the stage 3b-2 plan's item 1):
    /// these story fields set (SET_GAME_STATE, by globdata.h's name as
    /// data/game-state.json has them), to reach a story state without
    /// playing to it. Like --start-devices it changes whatever game is
    /// loaded, and is saved with it. Needs the story
    /// (InvalidOperationException); a field that isn't one, one kept out of
    /// the shared story (<see cref="StoryState.NotShared"/>: each talk's,
    /// ship's or player's own; but the broadcaster's use, the devices held
    /// by ships (stage 3c item 5, a recorded device's shared record with
    /// them) and the Talking Pet's hypnosis (PLAYER_HYPNOTIZED, item 10) are
    /// set on the host's ship), or a value that isn't a number from 0 to
    /// what the field's bits hold is an ArgumentException, before anything
    /// changes. A field given twice takes the last value.
    /// </summary>
    public string StartWithState(IEnumerable<string> assignments)
    {
        if (World.Story is not { } story)
            throw new InvalidOperationException("the story needs the content");
        var table = story.Table;
        var chosen = new Dictionary<string, int>();
        foreach (var a in assignments)
        {
            int eq = a.IndexOf('=');
            if (eq <= 0)
                throw new ArgumentException($"{a}: a story field is set as NAME=VALUE");
            string name = a[..eq].Trim(), text = a[(eq + 1)..].Trim();
            if (!table.Contains(name))
                throw new ArgumentException($"{name} isn't a story field (data/game-state.json's names)");
            // The broadcaster's use is each player's own (stage 3b-2 item 4), a device held by ships each ship's
            // (stage 3c item 5) and the Talking Pet's hypnosis too (item 10): the host's are set.
            if (StoryState.NotShared.TryGetValue(name, out string? why) && name is not ("USED_BROADCASTER" or "PLAYER_HYPNOTIZED")
                && !DeviceTable.HeldByShips(name))
                throw new ArgumentException($"{name} isn't shared story state, so it can't be set at the start: {why}");
            var field = table[name];
            if (!int.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int value)
                || value > field.Max)
                throw new ArgumentException($"{name}={text}: {name} holds 0 to {field.Max} ({field.Bits} bit{(field.Bits == 1 ? "" : "s")})");
            chosen[name] = value;
        }
        foreach (var (name, value) in chosen)
        {
            if (name == "USED_BROADCASTER")
                World.Host.Ship.UsedBroadcaster = value != 0;
            else if (name == "PLAYER_HYPNOTIZED")
                World.Host.Ship.Hypnotized = value != 0;
            else if (DeviceTable.HeldByShips(name))
                SetDeviceField(name, value);
            else
                story.Set(name, value);
        }
        return $"Starting with {chosen.Count} story field{(chosen.Count == 1 ? "" : "s")} set"
               + (chosen.Count == 0 ? "" : $" ({string.Join(", ", chosen.Select(c => $"{c.Key}={c.Value}"))})");
    }

    /// <summary>
    /// --start-fleet SHIP[:CREW],... (testing, stage 4b item 6): the host's
    /// fleet is these ships, by data/ships.json's id (arilou, spathi, ...),
    /// each in the next slot with that crew (1 to its most; its race's
    /// starting crew without one) and a captain named as UQM names one
    /// (NameCaptain), whatever fleet there was. Like --start-units it changes
    /// whatever game is loaded, and is saved with it. Needs the story
    /// (InvalidOperationException); a ship of no race that can have a fleet
    /// (the flagship, the Androsynth, Chenjesu, Mmrnmhrm, the probe), a crew
    /// out of range, or more than 12 ships is an ArgumentException, changing
    /// nothing.
    /// </summary>
    public string StartWithFleet(IEnumerable<string> ships)
    {
        if (World.Story is not { } story)
            throw new InvalidOperationException("a fleet needs the content");
        var rules = story.Rules;
        var wanted = new List<(RaceShip Race, int Crew)>();
        foreach (var entry in ships)
        {
            var parts = entry.Split(':', StringSplitOptions.TrimEntries);
            var race = parts.Length <= 2 ? rules.RaceOfShip(parts[0]) : null;
            if (race is null)
                throw new ArgumentException($"{entry}: no ship of a race that can have a fleet (SHIP[:CREW], by data/ships.json's id)");
            int crew = race.Crew;
            if (parts.Length == 2 && (!int.TryParse(parts[1], out crew) || crew < 1 || crew > race.MaxCrew))
                throw new ArgumentException($"{entry}: a {parts[0]}'s crew is 1 to {race.MaxCrew}");
            wanted.Add((race, crew));
        }
        if (wanted.Count > HostFleet.MaxShips)
            throw new ArgumentException($"{wanted.Count} ships: a fleet has {HostFleet.MaxShips} at most");
        var fleet = new HostFleet();
        foreach (var (race, crew) in wanted)
        {
            fleet.Add(rules, race.Race, 1, World.FleetRandomForTesting);
            var made = fleet.Ships[^1];
            fleet.SetCrew(rules, made.Slot, crew);
        }
        World.Fleet.Restore(rules, fleet.Ships);
        return $"Starting with a fleet of {wanted.Count}" + (wanted.Count == 0 ? "" : $" ({string.Join(", ", wanted.Select(w => w.Race.Ship))})");
    }

    /// <summary>
    /// --start-allied SHIP,... (testing, stage 4b item 6): these ships'
    /// races are allied (SetRaceAllied), by data/ships.json's id, so the
    /// shipyard builds their ships. Changes whatever game is loaded, and is
    /// saved with it. Needs the story (InvalidOperationException); a ship of
    /// no race that can have a fleet is an ArgumentException, changing
    /// nothing.
    /// </summary>
    public string StartAllied(IEnumerable<string> ships)
    {
        if (World.Story is not { } story)
            throw new InvalidOperationException("alliances need the content");
        var races = ships.Select(s => story.Rules.RaceOfShip(s) ?? throw new ArgumentException($"{s}: no ship of a race that can be allied")).ToList();
        foreach (var r in races)
            story.SetAlliance(r.Race, Story.Allied.Good);
        return $"Starting allied with {string.Join(", ", races.Select(r => r.Ship))}";
    }

    /// <summary>
    /// --start-extinct SHIP,... (testing, the stage 3c plan's item 6): these
    /// ships' races are extinct, as the calendar's deaths leave a race (its
    /// fleet's strength 0, DEAD_GUY), by data/ships.json's id as
    /// --start-allied's, so their homeworlds' ruins can be reached (their
    /// talk no longer starts). Changes whatever game is loaded, and is
    /// saved with it. Needs the story (InvalidOperationException); a ship
    /// of no race that can have a fleet is an ArgumentException, changing
    /// nothing.
    /// </summary>
    public string StartExtinct(IEnumerable<string> ships)
    {
        if (World.Story is not { } story)
            throw new InvalidOperationException("the races' fates need the content");
        var races = ships.Select(s => story.Rules.RaceOfShip(s) ?? throw new ArgumentException($"{s}: no ship of a race that has a fleet")).ToList();
        foreach (var r in races)
        {
            story.SetFleet(r.Race, story.Fleet(r.Race) with { ActualStrength = 0 });
            story.SetAlliance(r.Race, Story.Allied.Dead);
        }
        return $"Starting with {string.Join(", ", races.Select(r => r.Ship))} extinct";
    }

    /// <summary>
    /// --start-tracked SHIP,... (testing, stage 6b item 4): these ships'
    /// races' spheres tracked, as a talk with them tracks them
    /// (StartSphereTracking: every player's copy of the known spheres
    /// starting them at strength 1 at their centre, the story marking them
    /// for players joining later), by data/ships.json's id, as
    /// --start-allied's. Changes whatever game is loaded, and is saved with
    /// it. Needs the story (InvalidOperationException); a ship of no race
    /// that can have a fleet is an ArgumentException, changing nothing.
    /// </summary>
    public string StartTracked(IEnumerable<string> ships)
    {
        if (World.Story is not { } story)
            throw new InvalidOperationException("the spheres need the content");
        var races = ships.Select(s => story.Rules.RaceOfShip(s) ?? throw new ArgumentException($"{s}: no ship of a race that has a fleet")).ToList();
        foreach (var r in races)
            story.StartSphereTracking(r.Race);
        return $"Starting with the spheres of {string.Join(", ", races.Select(r => r.Ship))} tracked";
    }

    /// <summary>
    /// --start-date YYYY-MM-DD (testing, the stage 3c plan's item 1): the
    /// clock moved on to that day, as the starbase's two weeks move it
    /// (MoveGameClockDays): each day's events run, the location gates
    /// asking where the players are, and the races' fleets grow and move;
    /// it says which events ran (the daily encounter event left out) and which
    /// a location gate held (each time it held one), and whether the
    /// Kohr-Ah have killed every race (the game lost: its end starts as the
    /// game does, <see cref="GameWorld.KohrAhVictorious"/>);
    /// no hyperspace encounters are rolled (the ships aren't flying
    /// meanwhile). Changes whatever game is loaded, and is saved with it.
    /// Needs the story (InvalidOperationException); a date that isn't one,
    /// or one before the clock's, is an ArgumentException, changing nothing.
    /// </summary>
    public string StartDate(string date)
    {
        if (World.Story is null)
            throw new InvalidOperationException("the clock's events need the content");
        var parts = date.Split('-');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int y) || !int.TryParse(parts[1], out int m)
            || !int.TryParse(parts[2], out int d) || y < 1 || y > 9999 || m < 1 || m > 12 || d < 1 || d > GameClock.DaysInMonth(m, y))
            throw new ArgumentException($"{date}: a date is YYYY-MM-DD");
        var c = World.Clock;
        int days = (new DateTime(y, m, d) - new DateTime(c.Year, c.Month, c.Day)).Days;
        if (days < 0)
            throw new ArgumentException($"{date}: the clock only goes forward, from {c.Year:D4}-{c.Month:D2}-{c.Day:D2}");
        var done = World.MoveClockDays(days);
        var ran = done.Where(e => !e.Held && e.Event.Event != "HYPERSPACE_ENCOUNTER_EVENT").Select(e => e.Event.Event).ToList();
        var held = done.Where(e => e.Held).Select(e => e.Event.Event).ToList();
        static string Listed(List<string> events, string what) =>
            $"{events.Count} event{(events.Count == 1 ? "" : "s")} {what}" + (events.Count == 0 ? "" : $" ({string.Join(", ", events)})");
        return $"Starting on {y:D4}-{m:D2}-{d:D2}: {days} day{(days == 1 ? "" : "s")} passed, {Listed(ran, "run")}"
               + (held.Count == 0 ? "" : $", {Listed(held, "held by a player in their race's system")}")
               + (World.KohrAhVictorious ? "; the Kohr-Ah have destroyed every race: the game is lost" : "");
    }

    /// <summary>
    /// The steps --start-visit takes (testing): <c>base-report</c>, the
    /// commander's talk where the Lunar base is reported, before the
    /// Ilwrath's (<see cref="StartVisit"/>).
    /// </summary>
    public static readonly IReadOnlyList<string> VisitSteps = new[] { "base-report" };

    /// <summary>
    /// --start-visit [STEP] (testing): the host's ship by Earth's starbase,
    /// in the visit's first talk, as if it had just flown into it: with no
    /// step the commander's first talk; <c>base-report</c> the commander's
    /// talk where the Lunar base is reported (<see cref="VisitStep.Commander"/>
    /// with the errands done: the radioactives given, the base taken and
    /// aboard, the commander met), whose replies bring the Ilwrath and its
    /// fight (stage 4a item 9). Needs the talks' content
    /// (InvalidOperationException); an unknown step is an ArgumentException.
    /// </summary>
    public string StartVisit(string? step = null)
    {
        if (step is not null && !VisitSteps.Contains(step))
            throw new ArgumentException($"no visit step {step} (steps: {string.Join(", ", VisitSteps)})");
        if (World.TalkLibrary is null || World.Systems is null || World.Story is null)
            throw new InvalidOperationException("the talks need the content");
        if (step == "base-report")
        {
            foreach (var f in new[] { "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED", "MOONBASE_ON_SHIP" })
                World.Story.Set(f, 1);
            World.CommanderMet = true;
        }
        int sol = World.Systems.Map.Stars.Single(s => s.Special == "SOL_DEFINED").Number;
        World.PutInOrbit(HostId, sol, 2, 1);
        World.Host.Ship.Ip!.ReturnFromOrbit();   // in Earth's inner system, by the starbase
        World.VisitStarbase(World.Host);
        return World.Visit is { } v ? $"Starting in the {v.Step} talk at Earth's starbase" : "Nothing to tell at Earth's starbase";
    }

    /// <summary>
    /// --start-docked (testing): the host's ship docked at Earth's
    /// starbase's menu, as after the opening: the starbase ready and the
    /// commander met, with no news. Needs the talks' content
    /// (InvalidOperationException).
    /// </summary>
    public string StartDocked()
    {
        if (World.TalkLibrary is null || World.Systems is null || World.Story is null)
            throw new InvalidOperationException("the starbase needs the content");
        AfterTheOpening();
        World.VisitStarbase(World.Host);
        return World.Host.Ship.Visit is { AtMenu: true } ? "Starting docked at Earth's starbase" : "Couldn't dock at Earth's starbase";
    }

    // The opening over (the starbase ready and the commander met, with no
    // news), the host's ship in flight in Earth's inner system, by Luna.
    private void AfterTheOpening()
    {
        var story = World.Story!;
        foreach (var f in new[] { "STARBASE_AVAILABLE", "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED" })
            story.Set(f, 1);
        story.Set("STARBASE_MONTH", World.Clock.Month);
        story.Set("STARBASE_DAY", World.Clock.Day);
        story.Set32("STARBASE_BULLETS0", 0xFFFFFFFF);   // no news
        World.CommanderMet = true;
        int sol = World.Systems!.Map.Stars.Single(s => s.Special == "SOL_DEFINED").Number;
        World.PutInOrbit(HostId, sol, 2, 1);
        World.Host.Ship.Ip!.ReturnFromOrbit();
    }

    /// <summary>
    /// --start-battle RACE[,RACE...] (testing): a game after the opening, as
    /// --start-docked leaves it (so a retreat is allowed), with the host's
    /// ship in flight in Earth's inner system, in a battle against a fleet
    /// of ported races' ships (<see cref="BattleKit.Enemies"/>; the Ilwrath
    /// cloaks here, as everywhere but in the Earth fight), each with its
    /// race's starting crew, coming in one at a time in the order given
    /// (stage 4b item 5), whose marker the others may fly into. Needs the
    /// content (InvalidOperationException); more than 14 ships, or a race
    /// not ported (or none between two commas), is an ArgumentException,
    /// before anything changes. <c>lastbat</c> alone is the last battle
    /// against the Sa-Matra (endgame item 3), paying nothing: with
    /// --start-bomb-ship the host's flagship is the bomb's carrier, whose
    /// touch of the black gate ends it.
    /// </summary>
    public string StartBattle(string races)
    {
        if (World.BattleKit is null || World.Systems is null || World.Story is null)
            throw new InvalidOperationException("a battle needs the content");
        if (races.Trim() == BattleKit.SaMatra)
        {
            AfterTheOpening();
            World.StartBattle(HostId, EnemyFleet.Of(BattleKit.SaMatra), new BattleStart(PaysSalvage: false, LastBattle: true));
            return "Starting in the last battle against the Sa-Matra by Earth"
                   + (World.Story.Get("CHMMR_BOMB_STATE") == 3 ? ", carrying the bomb" : ", without the bomb");
        }
        var fleet = races.Split(',', StringSplitOptions.TrimEntries);
        if (fleet.Length > EnemyFleet.MostShips)
            throw new ArgumentException($"{fleet.Length} ships: a fleet has {EnemyFleet.MostShips} at most");
        foreach (var race in fleet)
            if (!BattleKit.Enemies.Contains(race))
                throw new ArgumentException($"{race} isn't a ship that can be fought (ported: {string.Join(", ", BattleKit.Enemies)})");
        AfterTheOpening();
        var battle = World.StartBattle(HostId, EnemyFleet.Of(fleet));
        return fleet.Length == 1
            ? $"Starting in a battle against the {Combat.ShipDescriptions.Named(battle.EnemyShip.Id)} by Earth"
            : $"Starting in a battle against a fleet of {fleet.Length} ({string.Join(", ", fleet)}) by Earth";
    }

    /// <summary>
    /// --start-encounter SHIP[:SHIPS] (testing, stage 3b-1 item 5): a group of
    /// that ship's race (data/ships.json's id, or a race by races.h's name as
    /// data/races.json has it: YEHAT_REBEL_SHIP for the Yehat rebels, whose
    /// ship is the Yehat's, stage 3b-2 item 6; SHIPS ships, else the race's
    /// fewest in a group, at least one) appears by the host and flies at it:
    /// in hyperspace if the host is there (--start-at), else after the
    /// opening as --start-battle leaves it (in flight in Earth's inner system,
    /// by Luna), in that system. Touching it, the host meets it: the
    /// encounter screen (chosen on it, or by <see cref="EncounterChoice"/>;
    /// drawn since item 11, its choices in the status lines), the race's
    /// talk (every race's since stage 3b-2 item 11, logged, on the
    /// communication screen, its replies chosen there or by
    /// <see cref="MeetingReplies"/>), the battle (an attack, or a talk
    /// ending in one); a Chmmr group is emptied after its talk, with no
    /// battle (comm.c). In Earth's system a group joins Sol's own
    /// groups (the drone's), so an Ur-Quan group there gives the drone's
    /// message, as UQM's talk reads it (BattleGroupRef); --start-at meets
    /// them in hyperspace. A ship of no race, a race with no talk in space
    /// (the humans, the Syreen: RACE_COMMUNICATION's INVALID_CONVERSATION),
    /// or ships not 1 to 7 (MAX_HYPER_SHIPS), is an ArgumentException,
    /// before anything changes.
    /// </summary>
    public string StartEncounter(string spec)
    {
        if (World.Story is not { } story || World.Systems is null)
            throw new InvalidOperationException("a group needs the game's content");
        var parts = spec.Split(':', StringSplitOptions.TrimEntries);
        var raceShip = story.Rules.RaceOfShip(parts[0])
                       ?? (story.Rules.Races.Contains(parts[0]) ? story.Rules.RaceShip(parts[0]) : null);
        if (parts.Length > 2 || raceShip is null)
            throw new ArgumentException($"{spec}: SHIP[:SHIPS], SHIP a race's ship by data/ships.json's id or a race by races.h's name");
        // RACE_COMMUNICATION's INVALID_CONVERSATION: UQM never meets the humans' or the Syreen's ships in space.
        if (World.DialogueLocks is { } locks && locks.ConversationOf(raceShip.Race) is null)
            throw new ArgumentException($"{spec}: the {Meeting.RaceName(raceShip.Race)} have no talk in space (UQM never meets their ships there)");
        int race = story.Rules.RaceIndex(raceShip.Race);
        int ships = Math.Max(1, story.Rules.Fleets[race].MakeupMin);
        if (parts.Length == 2 && (!int.TryParse(parts[1], out ships) || ships < 1 || ships > Hyperspace.HyperEncounter.MaxShips))
            throw new ArgumentException($"{spec}: SHIPS is a number of ships, 1 to {Hyperspace.HyperEncounter.MaxShips}");
        if (!_startedAt || World.Host.Ship.Activity != Activity.Hyperspace)
            AfterTheOpening();
        else
        {
            foreach (var f in new[] { "STARBASE_AVAILABLE", "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED" })
                story.Set(f, 1);
            World.CommanderMet = true;
        }
        try
        {
            return World.AddEncounterNear(HostId, race, ships);
        }
        catch (ArgumentOutOfRangeException e)
        {
            throw new ArgumentException(e.Message);
        }
    }

    /// <summary>
    /// --encounter-choice hail|attack (testing): the host's choice at a
    /// meeting's encounter screen, made as the screen comes up; null: none
    /// (the host chooses on the screen, <see cref="ChooseEncounter"/>, as a
    /// guest does, <see cref="GuestEncounterChoice"/>).
    /// </summary>
    public EncounterAction? EncounterChoice { get; set; }

    /// <summary>
    /// --guests-in-orbit (testing): each guest joining for the first time is
    /// put in orbit where the host is as it joins (its undocking scene still
    /// shows), rather than in the inner system beside it.
    /// </summary>
    public bool GuestsStartInOrbit { get; set; }

    /// <summary>
    /// --guests-in-battle (testing): each guest joining for the first time,
    /// put beside the host as ever, joins the battle there as if it had
    /// flown into its marker (<see cref="GameWorld.LetIntoBattle"/>): let in
    /// again each frame until it's in a battle, gone, or no battle is where
    /// it is (so it's never put into a later one), so one busy meanwhile
    /// (a meeting's closing lines: the drone at Earth meets a guest undocking
    /// there) joins once it flies again.
    /// </summary>
    public bool GuestsJoinBattle { get; set; }

    // The guests --guests-in-battle lets in, until they're in a battle.
    private readonly HashSet<string> _toJoinBattle = new();

    /// <summary>
    /// A hello packet as it comes from the network (<see cref="Protocol.EncodeHandshake{T}"/>,
    /// protocol 47): its version read first, one of another version refused saying so without
    /// reading the rest (whose shape may differ), otherwise <see cref="Hello(long, string, string, int, bool)"/>.
    /// Null for a packet that isn't a hello (too short, or malformed): nothing goes back.
    /// </summary>
    public Protocol.Welcome? Hello(long peer, byte[] packet)
    {
        // A rejoin's hello answering an earlier load than the last one it was told of (stage 6a item 4): dropped,
        // its connection kept, as the hello answering the last load is on its way.
        if (_rejoining.TryGetValue(peer, out int told) && Protocol.HandshakeVersion(packet) == Version
            && TryReadHello(packet) is { } stale && stale.Game != told)
        {
            Logged?.Invoke($"Peer {peer}: a hello for load {stale.Game}, not the last one it was told of ({told}): dropped");
            return null;
        }
        if (HelloOf(peer, packet) is { } welcome)
            return welcome;
        // Not a hello, from a connection not in the game: closed (audit finding F10), not left holding a slot.
        if (!InGame(peer))
        {
            Logged?.Invoke($"Peer {peer}: not a hello, closed");
            Drop(peer);
        }
        return null;
    }

    private Protocol.Welcome? HelloOf(long peer, byte[] packet)
    {
        if (Protocol.HandshakeVersion(packet) is not { } version)
            return null;
        // A connection that already has a player (joined, or watching its intro) is answered so whatever the
        // hello's version, as before protocol 47: its body read only if it's this version's, for the log.
        if (InGame(peer))
        {
            var again = version == Version ? TryReadHello(packet) : null;
            return Hello(peer, again?.PlayerId ?? "?", again?.Name ?? "?", version);
        }
        if (version != Version)
        {
            string mismatch = Protocol.VersionMismatch(Version, version);
            Logged?.Invoke($"Peer {peer}: refused, protocol {version} ({mismatch})");
            return new Protocol.Welcome(JoinResult.Full, "", World.Settings.InputDelayFrames, mismatch, Game);
        }
        if (TryReadHello(packet) is not { PlayerId: not null, Name: not null } hello)
            return null;
        return Hello(peer, hello.PlayerId, hello.Name, version, hello.Intro);
    }

    // This version's hello's body, or null for a malformed one.
    private Protocol.Hello? TryReadHello(byte[] packet)
    {
        try
        {
            return Protocol.DecodeHandshake<Protocol.Hello>(packet, Version);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>
    /// The protocol version this host checks hellos against and sends in its
    /// welcomes: <see cref="Protocol.Version"/>, but for testing
    /// (--hello-version, a build claiming another version, to try the mismatch).
    /// </summary>
    public int Version { get; set; } = Protocol.Version;

    /// <summary>
    /// A guest says hello: refused if its version differs, its id or name isn't one a player may have
    /// (<see cref="Protocol.PlayerProblem"/>), or its connection
    /// already has a player, otherwise joined (or refused, if the game is full). The welcome goes back to it; an
    /// accepted guest's input and undocking are taken from its peer from now on. A first join whose client
    /// plays the intro (<paramref name="intro"/>, the endgame plan's item 9) is <see cref="JoinResult.Intro"/>:
    /// no ship until the intro ends (<see cref="GuestIntroShown"/>).
    /// </summary>
    public Protocol.Welcome Hello(long peer, string playerId, string name, int version, bool intro = false)
    {
        // An id or name no player may have is refused as a mismatch is, neither echoed nor logged (audit finding F62).
        if (!InGame(peer) && version == Version && Protocol.PlayerProblem(playerId, name) is { } problem)
        {
            Logged?.Invoke($"Peer {peer}: refused ({problem})");
            return new Protocol.Welcome(JoinResult.Full, "", World.Settings.InputDelayFrames, problem, Game);
        }
        if (!InGame(peer) && version == Version && SilentPeerOf(playerId, peer) is { } dead)
        {
            // The player's old connection died without closing (it has sent no input for SilentSeconds): it's
            // let go now, as if it had closed, and the player joins again on the new one (audit finding F11).
            Logged?.Invoke($"{playerId}: peer {dead} silent, let go for the new connection");
            GuestLeft(dead);
            Drop(dead);
        }
        // A connection told of a load in the session saying hello again (stage 6a item 4): its rejoin, through the
        // join path as any hello.
        bool rejoin = _rejoining.Remove(peer);
        JoinResult result;
        string message;
        if (_peers.TryGetValue(peer, out var already) || _watching.TryGetValue(peer, out already))
        {
            // One player a connection: a second hello changes nothing, and
            // the player already on it stays until the connection closes.
            result = JoinResult.AlreadyPresent;
            message = $"This connection is already in the game as {already}.";
        }
        else if (version != Version)
        {
            result = JoinResult.Full;
            message = Protocol.VersionMismatch(Version, version);
        }
        else
        {
            result = intro ? World.JoinAfterIntro(playerId, name) : World.Join(playerId, name);
            message = Protocol.Accepted(result) && World.Find(playerId)?.Ship.Aboard == true
                ? Protocol.DescribeAboard(result)   // aboard the hypnotised host's flagship (stage 3c item 10)
                : Protocol.Describe(result, World.Loss, World.Won, World.Settings.MaxPlayers);
        }
        // A repeated hello is answered (and logged) with the player already on the connection.
        string answered = already ?? playerId;
        Logged?.Invoke(already is not null ? $"{name} ({playerId}): {result}, peer {peer} is already {already}"
            : rejoin ? $"{name} ({playerId}): {result}, in the loaded game{(result == JoinResult.Rejoined ? PlaceOf(playerId) : "")}"
            : $"{name} ({playerId}): {result}");
        if (result == JoinResult.Intro)
        {
            _watching[peer] = playerId;
            _connected.Remove(peer);
        }
        else if (Protocol.Accepted(result))
            Admit(peer, playerId, result);
        return new Protocol.Welcome(result, answered, World.Settings.InputDelayFrames, message, Game);
    }

    // A guest's ship in the game: its input and views taken from its peer from now on.
    private void Admit(long peer, string playerId, JoinResult result)
    {
        if (result == JoinResult.Joined && GuestsStartInOrbit && World.Host.Ship.OrbitedWorld is { } w)
            World.PutInOrbit(playerId, w.Star, w.Planet, w.Moon);
        if (result == JoinResult.Joined && GuestsJoinBattle && World.LetIntoBattle(playerId))
            _toJoinBattle.Add(playerId);
        _peers[peer] = playerId;
        _heard[peer] = Clock();   // in the game: no longer waiting for its hello, and heard from as it joins
        _connected.Remove(peer);
        _snapshots.Forget(peer);   // a new guest starts from a full snapshot
    }

    /// <summary>
    /// A guest watching the intro before its first join says it has ended
    /// (the endgame plan's item 9): its ship joins now, at the host's place
    /// as it is now (or aboard the hypnotised host's flagship, or watching
    /// a story pause), and the welcome of that join goes back to it, as a
    /// hello's. Null, nothing to send: the peer isn't watching, or the game
    /// ended meanwhile (it was told, and its screen shows the end: no ship
    /// is made, and it stays till its connection closes).
    /// </summary>
    public Protocol.Welcome? GuestIntroShown(long peer)
    {
        if (!_watching.TryGetValue(peer, out var id) || World.GameOver)
            return null;
        _watching.Remove(peer);
        var result = World.IntroShown(id);
        var name = World.Find(id)?.Name ?? id;
        Logged?.Invoke($"{name} ({id}): the intro is over, {result}");
        if (!Protocol.Accepted(result))
            return null;
        Admit(peer, id, result);
        string message = World.Find(id)?.Ship.Aboard == true ? Protocol.DescribeAboard(result) : Protocol.Describe(result, maxPlayers: World.Settings.MaxPlayers);
        return new Protocol.Welcome(result, id, World.Settings.InputDelayFrames, message, Game);
    }

    /// <summary>
    /// A guest's input for a frame (only the seven input bits count, Special among them), with
    /// the frame of the newest snapshot it has (<paramref name="has"/>),
    /// which the host's next snapshots for it are deltas from. Input for
    /// another game than this one (<paramref name="game"/>, the load's number:
    /// sent before the guest heard of a load in the session, stage 6a item 4)
    /// is dropped.
    /// </summary>
    public void GuestInput(long peer, long frame, int input, long has, int game = 0)
    {
        if (game != Game || !_peers.TryGetValue(peer, out var id))
            return;
        _heard[peer] = Clock();   // alive (F11: SilentPeerOf)
        World.SubmitInput(id, frame, (ShipInput)(input & 127));   // Special (64) too: the battle's
        _snapshots.Acknowledge(peer, has);
    }

    /// <summary>
    /// A guest sends its lander down at a site it picked (planetside map
    /// units): refused, and logged, if it can't go now (a site off the map,
    /// the ship no longer in orbit, its lander already down).
    /// </summary>
    public DispatchRefusal GuestDispatch(long peer, int siteX, int siteY) =>
        _peers.TryGetValue(peer, out var id) ? Dispatch(id, siteX, siteY) : DispatchRefusal.NotInOrbit;

    /// <summary>A player's lander goes down (the host's own through here too).</summary>
    public DispatchRefusal Dispatch(string id, int siteX, int siteY)
    {
        if (siteX < 0 || siteX >= PlanetsideMap.Width || siteY < 0 || siteY >= PlanetsideMap.Height)
        {
            Logged?.Invoke($"{id}: landing site {siteX}, {siteY} is off the map");
            return DispatchRefusal.OffTheMap;
        }
        var refusal = World.Dispatch(id, siteX, siteY);
        Logged?.Invoke(refusal == DispatchRefusal.None
            ? $"{id}: lander down at {siteX}, {siteY}"
            : $"{id}: lander refused ({refusal})");
        return refusal;
    }

    /// <summary>
    /// A guest gives a wreck crew (item 7; item 11 sends it, from item 12's
    /// rescue screen): refused with a reason, or None. Its rescuer is the
    /// guest, whatever the message says.
    /// </summary>
    public RescueRefusal GuestRevive(long peer, string wreck, int crew) =>
        _peers.TryGetValue(peer, out var id) ? Revive(id, wreck, crew) : RescueRefusal.NoOne;

    /// <summary>A player gives a wreck crew (the host's own through here too), logged.</summary>
    public RescueRefusal Revive(string rescuer, string wreck, int crew)
    {
        var refusal = World.Revive(rescuer, wreck, crew);
        Logged?.Invoke(refusal == RescueRefusal.None ? $"{rescuer} revived {wreck} with {crew} crew"
            : $"{rescuer}'s rescue of {wreck} refused: {refusal}");
        return refusal;
    }

    /// <summary>
    /// A guest uses a device from its Devices list (stage 3c item 8): what
    /// came of it, for its client (the list closes on a use, stays open
    /// otherwise). A peer not in the game gets <see cref="DeviceOutcome.NotNow"/>.
    /// </summary>
    public DeviceOutcome GuestUseDevice(long peer, int device, int game = 0) =>
        game == Game && _peers.TryGetValue(peer, out var id) ? UseDevice(id, device) : DeviceOutcome.NotNow;

    /// <summary>A player uses a device (the host's own through here too), logged.</summary>
    public DeviceOutcome UseDevice(string id, int device)
    {
        var outcome = World.UseDevice(id, device);
        string name = World.Story?.Rules.Devices.All.ElementAtOrDefault(device)?.Name ?? $"device {device}";
        Logged?.Invoke($"{id} used the {name}: {outcome}");
        return outcome;
    }

    /// <summary>
    /// A guest's star map message (stage 6b item 2, protocol 53): refused
    /// for another game than the host's (sent before a load), a peer not in
    /// the game and a message that doesn't decode, else taken as the host's
    /// own are (<see cref="OnStarMap"/>). Nothing is answered: the snapshot
    /// shows the autopilot.
    /// </summary>
    public StarMapRefusal GuestStarMap(long peer, byte[] data, int game = 0)
    {
        if (game != Game)
            return StarMapRefusal.OtherGame;
        if (!_peers.TryGetValue(peer, out var id))
            return StarMapRefusal.NotInGame;
        StarMapMessage message;
        try
        {
            message = StarMapMessage.Decode(data);
        }
        catch (InvalidDataException e)
        {
            Logged?.Invoke($"{id}'s star map message is bad: {e.Message}");
            return StarMapRefusal.BadMessage;
        }
        return OnStarMap(id, message);
    }

    /// <summary>
    /// A player's star map message, the host's own through here too: checked
    /// and acted on by the world (<see cref="GameWorld.OnStarMap"/>), logged.
    /// </summary>
    public StarMapRefusal OnStarMap(string id, StarMapMessage message)
    {
        bool inOrbit = World.Find(id)?.Ship.Activity == Activity.Orbit;
        var refusal = World.OnStarMap(id, message);
        bool leftOrbit = inOrbit && World.Find(id)?.Ship.Activity != Activity.Orbit;
        string what = message.Kind switch
        {
            StarMapMessageKind.Opened => "opened the star map",
            StarMapMessageKind.Closed => "closed the star map",
            StarMapMessageKind.Clear => "cleared the autopilot",
            _ => World.Find(id)?.Ship.Flight.Autopilot is null && refusal == StarMapRefusal.None
                ? $"set the autopilot to {message.X}:{message.Y}, its own place: cleared"
                : $"set the autopilot to {message.X}:{message.Y}",
        };
        if (refusal == StarMapRefusal.Held)
            Logged?.Invoke($"{id}'s star map held for the pause: {message}");
        else if (refusal != StarMapRefusal.None)
            Logged?.Invoke($"{id}'s star map refused ({refusal}): {message}");
        else
            Logged?.Invoke($"{id} {what}" + (leftOrbit ? ", leaving orbit on the autopilot" : ""));
        return refusal;
    }

    /// <summary>A guest drops a unit of cargo overboard (anything wrong is ignored).</summary>
    public void GuestDiscard(long peer, int category)
    {
        if (_peers.TryGetValue(peer, out var id))
            World.DiscardCargo(id, category);
    }

    public void GuestUndockShown(long peer)
    {
        if (_peers.TryGetValue(peer, out var id))
            World.UndockShown(id);
    }

    /// <summary>A guest pages the story talk it replies in, in that round (anything wrong is ignored).</summary>
    public void GuestPageTalk(long peer, int round, int lines, int page)
    {
        if (_peers.TryGetValue(peer, out var id) && page is >= 0 and <= (int)TalkPage.SummaryTurn)
            World.PageTalk(id, round, lines, (TalkPage)page);
    }

    /// <summary>The host's own paging of the story talk it replies in (<see cref="GameWorld.PageTalk"/>).</summary>
    public bool PageTalk(string id, int round, int lines, TalkPage page) => World.PageTalk(id, round, lines, page);

    /// <summary>A guest chooses a reply in its talk, from the set offered in that round (anything wrong is ignored).</summary>
    public void GuestChooseReply(long peer, int round, int index)
    {
        if (_peers.TryGetValue(peer, out var id))
            ChooseReply(id, round, index);
    }

    /// <summary>A player chooses a reply in their talk, from the set offered in that round (the host's own through here too).</summary>
    public bool ChooseReply(string id, int round, int index)
    {
        bool chosen = World.ChooseReply(id, index, round);
        if (chosen)
            Logged?.Invoke($"{id}: reply {index}");
        return chosen;
    }

    /// <summary>
    /// A guest's choice at its meeting's encounter screen (stage 3b-1 item
    /// 10), for that meeting (<see cref="MeetingView.Id"/>): anything wrong
    /// (not a choice, another meeting, not at the screen) is ignored.
    /// </summary>
    public void GuestEncounterChoice(long peer, int meeting, int action)
    {
        if (_peers.TryGetValue(peer, out var id) && Enum.IsDefined((EncounterAction)action))
            ChooseEncounter(id, meeting, (EncounterAction)action);
    }

    /// <summary>
    /// A player's choice at their meeting's encounter screen, for that
    /// meeting (the host's own through here too): hail or attack
    /// (<see cref="GameWorld.EncounterChoice"/>), logged; false if it
    /// changed nothing.
    /// </summary>
    public bool ChooseEncounter(string id, int meeting, EncounterAction action)
    {
        bool chosen = World.EncounterChoice(id, action, meeting);
        if (chosen)
            Logged?.Invoke($"{id}: {action.ToString().ToLowerInvariant()}" + (World.HostPaused || World.StoryPaused ? " (made as the pause lifts)" : ""));
        return chosen;
    }

    /// <summary>A guest has gone through its meeting's closing lines (stage 3b-1 item 11): <see cref="ClosingDone"/>.</summary>
    public void GuestClosingDone(long peer, int meeting)
    {
        if (_peers.TryGetValue(peer, out var id))
            ClosingDone(id, meeting);
    }

    /// <summary>
    /// A player has gone through their meeting's closing lines, for that
    /// meeting (the host's own through here too): its battle or flight goes
    /// on (<see cref="GameWorld.ClosingDone"/>), logged; false if it changed nothing.
    /// </summary>
    public bool ClosingDone(string id, int meeting)
    {
        // Held for the pause's end if the game is paused as they're heard (the Talking Pet's journey its talk's end
        // starts is no pause: stage 3c item 10).
        bool held = World.HostPaused || World.StoryPaused;
        bool done = World.ClosingDone(id, meeting);
        if (done)
            Logged?.Invoke($"{id}: the closing lines heard" + (held ? " (the meeting goes on as the pause lifts)" : ""));
        return done;
    }

    /// <summary>A guest has gone through the story's held closing lines (stage 3c item 4): <see cref="StoryClosingDone"/>.</summary>
    public void GuestStoryClosingDone(long peer, int round)
    {
        if (_peers.TryGetValue(peer, out var id))
            StoryClosingDone(id, round);
    }

    /// <summary>
    /// The story's replier has gone through its held closing lines, for its
    /// set of replies <paramref name="round"/> (the Black Ur-Quan's last
    /// talk: the game over follows, <see cref="GameWorld.StoryClosingDone"/>),
    /// logged; false if it changed nothing.
    /// </summary>
    public bool StoryClosingDone(string id, int round)
    {
        bool done = World.StoryClosingDone(id, round);
        if (done)
            Logged?.Invoke($"{id}: the story's closing lines heard" + (World.HostPaused ? " (it ends as the pause lifts)" : ""));
        return done;
    }

    private readonly Dictionary<string, TalkView?> _talkSent = new();
    private readonly Dictionary<string, MeetingView?> _meetingSent = new();

    /// <summary>A player's meeting as they're shown it (stage 3b-1 item 10): null if they're in none.</summary>
    public MeetingView? MeetingFor(string id) => MeetingView.Of(World.MeetingOf(id));

    /// <summary>
    /// The meetings to send the guests: each guest whose meeting's view has
    /// changed since it was last sent (empty for none), as reliable
    /// messages, sent before <see cref="TalkUpdates"/>' talks (a meeting's
    /// talk is shown once its screen has passed).
    /// </summary>
    public List<(long Peer, byte[] Data)> MeetingUpdates()
    {
        var updates = new List<(long, byte[])>();
        foreach (var (peer, id) in _peers)
        {
            var view = MeetingFor(id);
            var sent = _meetingSent.GetValueOrDefault(id);
            if (view is null ? sent is null : view.Same(sent))
                continue;
            _meetingSent[id] = view;
            updates.Add((peer, view?.Encode() ?? Protocol.NoView));
        }
        return updates;
    }

    /// <summary>A guest gives another player something (item 9): refused with a reason, or None. Its sender is the guest, whatever the message says.</summary>
    public TradeRefusal GuestGive(long peer, byte[] data)
    {
        if (!_peers.TryGetValue(peer, out var id))
            return TradeRefusal.NoOne;
        Gift gift;
        try
        {
            gift = Gift.Decode(data);
        }
        catch (InvalidDataException)
        {
            return TradeRefusal.Nothing;
        }
        return Give(gift with { From = id });
    }

    /// <summary>A player gives another something (the host's own through here too).</summary>
    public TradeRefusal Give(Gift gift)
    {
        var refusal = World.Give(gift);
        Logged?.Invoke(refusal == TradeRefusal.None ? $"{gift.From} gave {gift.To} {gift.Describe(World.DeviceNames)}"
            : $"{gift.From}'s gift to {gift.To} refused: {refusal}");
        return refusal;
    }

    /// <summary>
    /// The gifts given since the last call, to tell their giver and their
    /// receiver: the host's own (the host is either), and each guest's by
    /// its peer.
    /// </summary>
    public (List<Gift> Host, List<(long Peer, Gift Gift)> Guests) TakeGifts()
    {
        var host = new List<Gift>();
        var guests = new List<(long, Gift)>();
        foreach (var gift in World.TakeGifts())
        {
            if (gift.From == HostId || gift.To == HostId)
                host.Add(gift);
            foreach (var (peer, id) in _peers)
                if (id == gift.From || id == gift.To)
                    guests.Add((peer, gift));
        }
        return (host, guests);
    }

    /// <summary>A guest's key on its starbase screen (anything wrong is ignored).</summary>
    public void GuestStarbaseKey(long peer, int key)
    {
        if (_peers.TryGetValue(peer, out var id) && Enum.IsDefined((Systems.MenuKey)key))
            StarbaseKey(id, (Systems.MenuKey)key);
    }

    /// <summary>
    /// A docked player's key on their starbase screen (the host's own
    /// through here too). Save/Load opens the player's game menu, their
    /// client told by their screen's view (<see cref="Starbase.StarbaseView.GameMenus"/>;
    /// stage 6a item 3).
    /// </summary>
    public Starbase.OutfitOutcome StarbaseKey(string id, Systems.MenuKey key)
    {
        var outcome = World.StarbaseKey(id, key, out bool gameMenu);
        if (gameMenu)
            Logged?.Invoke($"{id}: starbase Save/Load: the game menu");
        if (outcome is Starbase.OutfitOutcome.Acted or Starbase.OutfitOutcome.Refused)
            Logged?.Invoke($"{id}: starbase {key}: {outcome}");
        return outcome;
    }

    /// <summary>
    /// The host's pause key (stage 4a item 10, decision 15): pauses the
    /// game, or lifts the pause; only the host has it (guests have no
    /// message for it). Every player is shown it through the snapshot
    /// (<see cref="WorldSnapshot.HostPaused"/>). False once the game is over.
    /// </summary>
    public bool TogglePause()
    {
        // Not while the game waits for the host's intro, nor while it's held for the solo host's game menu.
        if (HostIntro || MenuHeld || !World.SetHostPause(!World.HostPaused))
            return false;
        Logged?.Invoke(World.HostPaused ? "The host paused the game" : "The host lifted the pause");
        return true;
    }

    /// <summary>
    /// Whether the world is held for the solo host's game menu (stage 6a
    /// item 3, the stage 6 plan's question 6 and rule 6): under the host's
    /// pause, which this hold set and lifts (<see cref="MenuHold"/>).
    /// </summary>
    public bool MenuHeld { get; private set; }

    /// <summary>
    /// Each frame before <see cref="Step"/>: whether the host's game menu
    /// (or the save/load screen or "Really Quit?" opened from it, or F10's
    /// "Really Quit?") is up (<paramref name="menuUp"/>). The world is held
    /// while it's up and no guest is in the game, one watching their intro
    /// counting as one (<see cref="Guests"/>), as UQM's one-player menus
    /// stop its world: under the host's pause, unless the host has paused
    /// already (that pause stands, the host's to lift) or the game is over.
    /// A guest joining meanwhile lifts the hold, as the menu closing does;
    /// one player's menu never holds the world otherwise (row 92's rule).
    /// The host screen holds it the same way (stage 6a item 6), its log
    /// line naming it (<paramref name="what"/>).
    /// </summary>
    public void MenuHold(bool menuUp, string what = "the game menu or \"Really Quit?\"")
    {
        bool hold = menuUp && Guests == 0;   // (none once the game is over: SetHostPause refuses)
        if (hold && !MenuHeld && !World.HostPaused && World.SetHostPause(true))
        {
            MenuHeld = true;
            Logged?.Invoke($"The game waits while the host has {what} up");
        }
        else if (!hold && MenuHeld)
        {
            MenuHeld = false;
            if (World.HostPaused)
                World.SetHostPause(false);
            Logged?.Invoke(Guests > 0 && menuUp ? "The game goes on: a guest is in the game" : "The game goes on");
        }
    }

    /// <summary>
    /// A guest renames its captain (<paramref name="captain"/>) or flagship
    /// (the in-game Settings, stage 6a item 8; an empty name is a name, as
    /// UQM's), as <see cref="Rename"/> takes it; one of another game (sent
    /// before a load in the session) is dropped. False if refused.
    /// </summary>
    public bool GuestRename(long peer, bool captain, string name, int game = 0) =>
        game == Game && _peers.TryGetValue(peer, out var id) && Rename(id, captain ? null : name, captain ? name : null);

    /// <summary>
    /// Renames a player's ship or captain, or both (null leaves it), from the
    /// in-game Settings wherever the game menu opens (stage 6a item 8): any
    /// player in the game, each name cut to UQM's 15 bytes (<see cref="ShipNames.Fit"/>).
    /// Refused (false) while the story is paused (the world held for everyone: the client says so),
    /// under the host's own pause (P: row 12), but not the solo host's menu
    /// hold (<see cref="MenuHeld"/>: UQM renames with its world stopped), and
    /// once the game is over; logged.
    /// </summary>
    public bool Rename(string id, string? ship, string? captain)
    {
        bool done = !World.StoryPaused && World.Find(id) is { Present: true }
            && World.Rename(id, ship, captain, evenHeldForMenu: MenuHeld);
        string what = (ship is not null ? $"flagship \"{ship}\"" : "") + (ship is not null && captain is not null ? ", " : "")
            + (captain is not null ? $"captain \"{captain}\"" : "");
        Logged?.Invoke(done ? $"{id} renamed: {what}" : $"{id}'s renaming refused: {what}");
        return done;
    }

    /// <summary>What a docked player's starbase screen is now: null if not docked.</summary>
    public Starbase.StarbaseView? StarbaseFor(string id) => World.StarbaseFor(id);

    private readonly Dictionary<string, Starbase.StarbaseView?> _starbaseSent = new();

    /// <summary>The starbase screens to send the guests: each whose screen has changed since it was last sent (empty for none).</summary>
    public List<(long Peer, byte[] Data)> StarbaseUpdates()
    {
        var updates = new List<(long, byte[])>();
        foreach (var (peer, id) in _peers)
        {
            var view = StarbaseFor(id);
            if (Equals(view, _starbaseSent.GetValueOrDefault(id)) && _starbaseSent.ContainsKey(id))
                continue;
            _starbaseSent[id] = view;
            updates.Add((peer, view?.Encode() ?? Protocol.NoView));
        }
        return updates;
    }

    /// <summary>
    /// The starbase's drawing to send the guests: each docked guest's
    /// since the last call, in order, as one message (reliable, sent
    /// before <see cref="StarbaseUpdates"/>' screens, as each is drawn over
    /// the last); empty for none.
    /// </summary>
    public List<(long Peer, byte[] Data)> StarbaseDrawings()
    {
        var drawings = new List<(long, byte[])>();
        foreach (var (peer, id) in _peers)
        {
            var drawn = World.TakeStarbaseDrawing(id);
            if (drawn.Count != 0)
                drawings.Add((peer, Starbase.StarbaseDrawing.Encode(drawn)));
        }
        return drawings;
    }

    /// <summary>A guest's client has no picture of its starbase screen: it's drawn afresh in the next drawings sent.</summary>
    public void GuestStarbaseRedraw(long peer)
    {
        if (_peers.TryGetValue(peer, out var id))
            World.RedrawStarbase(id);
    }

    /// <summary>The host's own starbase drawing since the last call (see <see cref="StarbaseDrawings"/>).</summary>
    public List<Starbase.StarbaseDrawing> HostStarbaseDrawing() => World.TakeStarbaseDrawing(HostId);

    /// <summary>The lander reports to show (World.TakeReports): the host's own, and each guest's by its peer.</summary>
    public (List<LanderReport> Host, List<(long Peer, LanderReport Report)> Guests) TakeReports()
    {
        var host = new List<LanderReport>();
        var guests = new List<(long, LanderReport)>();
        foreach (var (id, report) in World.TakeReports())
        {
            if (id == HostId)
                host.Add(report);
            else if (_peers.FirstOrDefault(p => p.Value == id) is { Value: not null } peer)
                guests.Add((peer.Key, report));
        }
        return (host, guests);
    }

    /// <summary>What a player in a talk is shown now: null if they're in none.</summary>
    public TalkView? TalkFor(string id) => World.TalkFor(id);

    // The captain's log's entries each player has had logged (stage 3c item 10).
    private readonly Dictionary<string, int> _logEntriesLogged = new();

    private readonly Dictionary<string, int?> _journeySent = new();

    /// <summary>
    /// A player's journey to the Ur-Quan as they're shown it (stage 3c item
    /// 10; the owner's decision of 2026-11-29): null when their ship is on
    /// none, 0 during its fade, else how many of the captain's log's
    /// entries are shown (<see cref="GameWorld.JourneyEntries"/>).
    /// </summary>
    public int? JourneyFor(string id) => World.JourneyEntries(id);

    /// <summary>
    /// The journeys to send the guests: each guest whose journey's view has
    /// changed since it was last sent (-1 for none), as reliable messages.
    /// </summary>
    public List<(long Peer, int Entries)> JourneyUpdates()
    {
        var updates = new List<(long, int)>();
        foreach (var (peer, id) in _peers)
        {
            var view = JourneyFor(id);
            if (view == _journeySent.GetValueOrDefault(id))
                continue;
            _journeySent[id] = view;
            updates.Add((peer, view ?? -1));
        }
        return updates;
    }

    /// <summary>
    /// The talks to send the guests: each guest whose talk view has changed
    /// since it was last sent (empty for none), as reliable messages.
    /// </summary>
    public List<(long Peer, byte[] Data)> TalkUpdates()
    {
        var updates = new List<(long, byte[])>();
        foreach (var (peer, id) in _peers)
        {
            var view = TalkFor(id);
            var sent = _talkSent.GetValueOrDefault(id);
            if (view is null ? sent is null : view.Same(sent))
                continue;
            _talkSent[id] = view;
            updates.Add((peer, view?.Encode() ?? Protocol.NoView));
        }
        return updates;
    }

    /// <summary>A guest's connection has gone: it leaves the game (its ship is kept for its return).</summary>
    public void GuestLeft(long peer)
    {
        _rejoining.Remove(peer);
        _snapshots.Forget(peer);
        _connected.Remove(peer);
        _heard.Remove(peer);
        _toDrop.Remove(peer);   // closed already (a drop for it is added after this when it's let go)
        if (_watching.Remove(peer, out var watcher))
        {
            // Gone mid-intro (the endgame plan's item 9): no ship was made; their next join is a first one again.
            World.Leave(watcher);
            Logged?.Invoke($"{watcher} left during the intro, before their ship joined");
        }
        if (_peers.Remove(peer, out var id))
        {
            _talkSent.Remove(id);
            _meetingSent.Remove(id);
            _journeySent.Remove(id);
            _starbaseSent.Remove(id);
            World.Leave(id);
            Logged?.Invoke($"{id} left");
        }
    }

    /// <summary>
    /// A connection opened (ENet's peer connected): it has <see cref="HelloSeconds"/>
    /// to say a hello that puts it in the game, or it's closed (<see cref="TakePeersToDrop"/>).
    /// </summary>
    public void Connected(long peer) => _connected[peer] = Clock();

    /// <summary>
    /// The host's own game was held up <paramref name="seconds"/> (a
    /// stall: a slow disk, a debugger), reading nothing meanwhile: the
    /// stall's time is left out of the connections' silences and hello
    /// waits, so input still unread isn't taken for a dead guest (review of
    /// audit finding F11).
    /// </summary>
    public void HeldUp(double seconds)
    {
        foreach (var peer in _heard.Keys.ToList())
            _heard[peer] += seconds;
        foreach (var peer in _connected.Keys.ToList())
            _connected[peer] += seconds;
    }

    /// <summary>
    /// The connections to close now (each once): those that said something
    /// that isn't a hello, or no hello that put them in the game within
    /// <see cref="HelloSeconds"/> (audit finding F10), a player's old
    /// connection a new one replaced, and a guest's that has sent no input
    /// for <see cref="DeadSeconds"/> (F11). Their players, if any, have
    /// already left; their closing (ENet's peer disconnected) finds nothing more to do.
    /// </summary>
    public IReadOnlyList<long> TakePeersToDrop()
    {
        double now = Clock();
        foreach (var (peer, id) in _peers.ToList())
        {
            if (now - _heard.GetValueOrDefault(peer, double.NegativeInfinity) >= DeadSeconds)
            {
                Logged?.Invoke($"{id}: peer {peer} silent {DeadSeconds} s, let go");
                GuestLeft(peer);
                Drop(peer);
            }
        }
        foreach (var (peer, since) in _connected.ToList())
        {
            if (InGame(peer))
                _connected.Remove(peer);
            else if (now - since >= HelloSeconds)
            {
                Logged?.Invoke($"Peer {peer}: no hello in {HelloSeconds} s, closed");
                Drop(peer);
            }
        }
        var drop = _toDrop.ToList();
        _toDrop.Clear();
        return drop;
    }

    private void Drop(long peer)
    {
        _connected.Remove(peer);
        if (!_toDrop.Contains(peer))
            _toDrop.Add(peer);
    }

    // The connection of a player in the game, other than this one, that has sent no input for SilentSeconds.
    private long? SilentPeerOf(string playerId, long peer)
    {
        double now = Clock();
        foreach (var (other, id) in _peers)
            if (other != peer && id == playerId && now - _heard.GetValueOrDefault(other, double.NegativeInfinity) >= SilentSeconds)
                return other;
        return null;
    }

    private bool _gameOverLogged;

    // What of each story pause has been logged: whether its skip's fade and days, its talk and how many of its events.
    private readonly List<(StoryPause Pause, bool Fading, bool Skipped, Talk? Talk, int Events)> _pausesLogged = new();

    // What of the starbase visit's two weeks has been logged.
    private (StarbaseVisit? Visit, bool Fading, bool Skipped) _visitLogged;

    // The story pauses in the log (stage 3c item 2), for headless runs and
    // bug reports: every story pause from its start to its end (one taken
    // and over between two frames, or one its Then takes as it ends, too),
    // a time skip's fade (the starbase's two weeks' too) and its days as
    // they pass, with the date after; a story pause's talk's lines,
    // replies and end, as a meeting's are.
    private void LogStory()
    {
        // Those logged before first (one ending as its Then takes the next), then the new ones, each in order.
        var all = _pausesLogged.Select(p => (Entry: p, New: false))
            .Concat(World.TakeNewPauses().Select(p => (Entry: (Pause: p, Fading: false, Skipped: false, Talk: (Talk?)null, Events: 0), New: true)))
            .ToList();
        _pausesLogged.Clear();
        foreach (var (entry, isNew) in all)
        {
            if (isNew)
                Logged?.Invoke($"A story pause for everyone: {entry.Pause.What}");
            var (pause, fading, skipped, talk, events) = entry;
            LogSkip(pause, ref fading, ref skipped);
            // Its talk, once begun (Talks: it may have begun and ended since the last frame).
            if (talk is null && pause.Talks.Count > 0)
            {
                talk = pause.Talks[0];
                Logged?.Invoke($"The story's talk ({talk.Script.Phrases.Name}), {pause.Replier.Id} replying, shown to everyone");
            }
            if (talk is not null)
                for (; events < talk.Events.Count; ++events)
                    switch (talk.Events[events])
                    {
                        case LineQueued { Clip: not null } l:
                            Logged?.Invoke($"  {talk.Script.Phrases.Name}: {l.Text}");
                            break;
                        case RepliesOffered o:
                            for (int r = 0; r < o.Replies.Count; ++r)
                                Logged?.Invoke($"  {pause.Replier.Id}'s reply {r}: {o.Replies[r].Text}");
                            break;
                        case ReplyChosen c:
                            Logged?.Invoke($"  {pause.Replier.Id} chose reply {c.Index}");
                            break;
                        case TalkEnded:
                            Logged?.Invoke("  The story's talk ends");
                            break;
                    }
            if (pause.Done)
                Logged?.Invoke($"The story pause is over: {pause.What}");
            else if (pause != World.Pause)
                Logged?.Invoke($"The story pause stops where it is: {pause.What}");   // the game's end took over (stage 3c item 4)
            else
                _pausesLogged.Add((pause, fading, skipped, talk, events));
        }
        if (World.Visit is { } visit)
        {
            var (was, fading, skipped) = _visitLogged;
            if (was != visit)
                (fading, skipped) = (false, false);
            LogSkip(visit, ref fading, ref skipped);
            _visitLogged = (visit, fading, skipped);
        }
        else
            _visitLogged = default;
    }

    // A sequence's time skip in the log: its fade as it begins, its days as they pass.
    private void LogSkip(TalkSequence sequence, ref bool fading, ref bool skipped)
    {
        if (sequence.Skip is not { } skip)
            return;
        if (!fading && (sequence.Step == VisitStep.TimePassing || skip.Skipped))
        {
            Logged?.Invoke($"Time passes: every screen fades to black, then {skip.Days} days pass (no encounters meanwhile)");
            fading = true;
        }
        if (!skipped && skip.Skipped)
        {
            var c = World.Clock;
            Logged?.Invoke($"{skip.Days} days passed: it's {c.Year:D4}-{c.Month:D2}-{c.Day:D2}"
                + (World.KohrAhVictorious ? "; the Kohr-Ah have destroyed every race" : World.GameOver ? "; the game is over" : ""));
            skipped = true;
        }
    }

    // What of each meeting going on has been logged: its step and how many of its talk's events.
    private readonly Dictionary<Meeting, (MeetingStep Step, int Events, bool Talked)> _meetingsLogged = new();

    // The meetings in the log, the meeting's record for headless runs and
    // bug reports: each step, the talk's lines and replies as they come, and how it
    // ended (a meeting begun and over in one frame too, as the drone's); an
    // instant victory's tally told its player (the battle-won screen's, as
    // a battle's end tells it).
    private void LogMeetings()
    {
        foreach (var begun in World.TakeNewMeetings())
            _meetingsLogged.TryAdd(begun, ((MeetingStep)(-1), 0, false));
        foreach (var (m, (step, logged, told)) in _meetingsLogged.ToList())
        {
            string id = m.Player.Id, race = Meeting.RaceName(m.RaceId);
            // The Talking Pet's talk, under the Umgah's lock (stage 3c item 10), named for whom it's with.
            string with = m.Conversation == "TALKING_PET_CONVERSATION" || m.Talk?.Script is Comm.Scripts.TalkingPetScript
                ? "Talking Pet" : race;
            string ships = m.LastBattle ? "the Sa-Matra"   // the last battle's screen (the endgame plan's item 5)
                : m.Infinite ? $"an infinite fleet of {race} ships"
                : m.Ships.Count == 0 ? $"no {race} ships"   // a world's talk with none there (the Syreen's starbase)
                : $"{m.Ships.Count} {race} ship{(m.Ships.Count == 1 ? "" : "s")}";
            int events = logged;
            bool talked = told;
            // The talk hailed before its lines (it may be over already), any other step after them.
            if (m.Hailed && !talked)
            {
                Logged?.Invoke($"{id} talks to the {with}");
                talked = true;
            }
            if (m.Talk is { } talk)
                for (; events < talk.Events.Count; ++events)
                    switch (talk.Events[events])
                    {
                        case LineQueued { Clip: not null } l:
                            // A line with a speaker's callback (the Zoq-Fot-Pik's) names him: "Zoq-Fot-Pik (Zoq)".
                            Logged?.Invoke($"  {with}{(l.Callback is { } cb && cb.StartsWith("SelectAlien", StringComparison.Ordinal) ? $" ({cb["SelectAlien".Length..][..1]}{cb["SelectAlien".Length..][1..].ToLowerInvariant()})" : "")}: {l.Text}");
                            break;
                        case LineQueued { Text.Length: > 0 } l:
                            Logged?.Invoke($"  {with} (on): {l.Text}");
                            break;
                        case MultiTrackQueued { TextBytes.Length: > 0 } mt:
                            Logged?.Invoke($"  {with} (on): {System.Text.Encoding.UTF8.GetString(mt.TextBytes)}");
                            break;
                        case RepliesOffered o:
                            for (int i = 0; i < o.Replies.Count; ++i)
                                Logged?.Invoke($"  {id}'s reply {i}: {o.Replies[i].Text}");
                            break;
                        case ReplyChosen c:
                            Logged?.Invoke($"  {id} chose reply {c.Index}");
                            break;
                        case TalkEnded e:
                            Logged?.Invoke($"  The talk with the {with} ends: {e.Segue.ToString().ToLowerInvariant()}");
                            break;
                    }
            if (m.Step != step && m.Step != MeetingStep.Talk)
                Logged?.Invoke(m.Step switch
                {
                    MeetingStep.Spin => $"{id} meets a group of {ships}",
                    MeetingStep.Encounter when m.LastBattle => $"{id} at the last battle's encounter screen: {ships}; hail or attack, either brings the Talking Pet's pep talk",
                    MeetingStep.Encounter => $"{id} at the encounter screen: {ships}, hail or attack",
                    MeetingStep.Closing => $"{id} hears the {with}'s closing lines",
                    MeetingStep.Battle => $"{id} fights the {race}",
                    _ when m.LastBattle => $"{id} is done with the last battle's encounter screen",
                    _ => m.InstantVictory
                        ? m.Left is { Count: > 0 }
                            ? $"{id}'s meeting with the {race} is over: an instant victory that wins nothing (at the Sa-Matra), no ships destroyed"
                            : $"{id}'s meeting with the {race} is over: an instant victory, the {race} ships destroyed, {m.Salvage} RU of salvage"
                        : $"{id}'s meeting with the {race} is over",
                });
            if (m.Step != step && m.Step == MeetingStep.Done && m.InstantVictory && m.Left is { Count: 0 } && World.Story is { } story)
            {
                string ship = story.Rules.RaceShips[m.Race].Ship;
                Tell(id, new BattleNotice(BattleNoticeKind.Ended, 0, ship, BattleOutcome.Won, BattleExit.Fought, m.Salvage,
                    m.Player.Ship.Hold.Crew, Destroyed: m.Ships.Count, Bounty: m.Ships.Count == 0 ? 0 : m.Salvage / (uint)m.Ships.Count));
            }
            if (m.Step == MeetingStep.Done)
                _meetingsLogged.Remove(m);
            else
                _meetingsLogged[m] = (m.Step, events, talked);
        }
    }

    /// <summary>
    /// --meeting-replies I[,I...] (testing): the host's replies in its
    /// meetings' talks, each reply's place among those offered, chosen in
    /// turn as each set comes (one a set, none while the host has paused or
    /// a story talk holds the game);
    /// past the last the host replies on the communication screen, as in
    /// any talk. A reply past those offered is logged and the rest of the
    /// queue dropped.
    /// </summary>
    public Queue<int> MeetingReplies { get; } = new();
    private readonly Dictionary<string, int> _inBattle = new();
    private readonly HashSet<string> _wrecks = new();
    private readonly List<(string PlayerId, BattleNotice Notice)> _notices = new();
    // Notices for players away when they came, told as they're back (a
    // wreck made, revived, or the game over meanwhile).
    private readonly List<(string PlayerId, BattleNotice Notice)> _awayNotices = new();
    // The fighters told they're out of a battle (left it before its end).
    private readonly HashSet<(int Battle, string Player)> _toldOut = new();

    // The world's battle news since the last frame, as notices for the
    // players present (stage 4a item 11), each logged: a ship joining a
    // battle (seen here, a frame on: the Ilwrath fight starts inside a
    // reply), a battle's end, a ship become a wreck, a battle too full to
    // join, a wreck flown into and one revived, and the game over; and the
    // world's notices of what other players set off (WorldNotice).
    // A notice for a player: now if present, else as they're back.
    private void Tell(string id, BattleNotice notice)
    {
        if (World.Find(id) is { Present: true })
            _notices.Add((id, notice));
        else
            _awayNotices.Add((id, notice));
    }

    private void TakeBattleNews()
    {
        // Those back since: their notices from while they were away (none
        // of a battle they joined: they left it as they went).
        for (int i = 0; i < _awayNotices.Count; ++i)
            if (World.Find(_awayNotices[i].PlayerId) is { Present: true })
            {
                _notices.Add(_awayNotices[i]);
                _awayNotices.RemoveAt(i--);
            }
        foreach (var p in World.Players)
        {
            if (p.Ship.Battle is { } wb && (!_inBattle.TryGetValue(p.Id, out int was) || was != wb.Id))
            {
                _inBattle[p.Id] = wb.Id;
                // Joining, the enemy ship fighting then; after, the encounter's race (a fleet's first ship's).
                Tell(p.Id, new BattleNotice(BattleNoticeKind.Joined, wb.Id, Combat.ShipDescriptions.Named(wb.EnemyShipNow.Id)));
            }
            else if (p.Ship.Battle is null)
                _inBattle.Remove(p.Id);
        }
        // A ship out of a battle still going on (retreated, or its player
        // disconnected): told then, with no outcome yet.
        foreach (var wb in World.Battles)
            foreach (var f in wb.Fighters)
                if (f.Exit is BattleExit.Retreated or BattleExit.Disconnected && _toldOut.Add((wb.Id, f.Player.Id)))
                    Tell(f.Player.Id, new BattleNotice(BattleNoticeKind.Ended, wb.Id, Combat.ShipDescriptions.Named(wb.EnemyShip.Id), null, f.Exit, 0, f.CrewLeft));
        foreach (var ended in World.TakeEndedBattles())
        {
            Logged?.Invoke($"Battle {ended.Id} against the {Combat.ShipDescriptions.Named(ended.EnemyShip.Id)} {ended.Outcome?.ToString().ToLowerInvariant()}: "
                + string.Join(", ", ended.Fighters.Select(f => $"{f.Player.Id} {f.Exit?.ToString().ToLowerInvariant()}")));
            // Those in it at a win paying salvage are told its tally (the battle-won screen's).
            foreach (var f in ended.Fighters)
                if (!_toldOut.Remove((ended.Id, f.Player.Id)))
                    Tell(f.Player.Id, new BattleNotice(BattleNoticeKind.Ended, ended.Id, Combat.ShipDescriptions.Named(ended.EnemyShip.Id), ended.Outcome, f.Exit,
                        f.Salvage, f.CrewLeft,
                        Destroyed: ended.Outcome == BattleOutcome.Won && f.Exit == BattleExit.Fought ? ended.EnemiesDestroyed : 0,
                        Bounty: ended.Outcome == BattleOutcome.Won && f.Exit == BattleExit.Fought ? ended.Bounty : 0));
        }
        foreach (var p in World.Players)
        {
            if (p.Ship.Wreck && _wrecks.Add(p.Id))
                Tell(p.Id, new BattleNotice(BattleNoticeKind.Wrecked));
            else if (!p.Ship.Wreck)
                _wrecks.Remove(p.Id);
        }
        foreach (var (player, text) in World.TakeBattleNotices())
        {
            Logged?.Invoke($"{player}: {text}");
            Tell(player, new BattleNotice(BattleNoticeKind.Told, Text: text));
        }
        // What other players set off (stage 3b-1 item 9, decision 11): in
        // words, to a player present; one away isn't told (it'd be stale by
        // the time they're back), unlike the battle news above.
        foreach (var notice in World.TakeNotices())
        {
            Logged?.Invoke($"{notice.PlayerId}: {notice.Text}");
            if (World.Find(notice.PlayerId) is { Present: true })
                _notices.Add((notice.PlayerId, new BattleNotice(BattleNoticeKind.Told, Text: notice.Text)));
        }
        foreach (var (rescuer, wreck) in World.TakeRescueOffers())
        {
            Logged?.Invoke($"{rescuer} is at {wreck}'s wreck");
            Tell(rescuer, new BattleNotice(BattleNoticeKind.RescueOffer, Other: wreck));
        }
        foreach (var revival in World.TakeRevivals())   // Revive logs each
        {
            Tell(revival.Rescuer, new BattleNotice(BattleNoticeKind.Revived, Crew: revival.Crew, Other: revival.Wreck, Text: BattleNotice.Rescuer));
            Tell(revival.Wreck, new BattleNotice(BattleNoticeKind.Revived, Crew: revival.Crew, Other: revival.Rescuer, Text: BattleNotice.Rescued));
        }
        // QuasiSpace's crossings (stage 3c item 9), before the meeting a crossing begins.
        foreach (var c in World.TakeCrossings())
            Logged?.Invoke(c.Kind switch
            {
                EntryKind.IntoQuasiSpace => $"{c.Player} went through a portal into QuasiSpace, at {c.X / 10.0:0.0} : {c.Y / 10.0:0.0}",
                EntryKind.OutOfQuasiSpace => $"{c.Player} went through the portal out to hyperspace, at {c.X / 10.0:0.0} : {c.Y / 10.0:0.0}",
                EntryKind.Vortex => $"{c.Player} went through a vortex out to hyperspace, at {c.X / 10.0:0.0} : {c.Y / 10.0:0.0}",
                _ => $"{c.Player} came to the Arilou's homeworld",
            });
        LogMeetings();
        LogStory();
        if (World.Won && !_gameOverLogged)
        {
            // The victory (the endgame plan's item 6): every player present told, wherever they are, with the host's
            // flagship's slots for the ending's slides (as the game over is told: one away can't come back).
            _gameOverLogged = true;
            Logged?.Invoke("Victory: the Sa-Matra is destroyed and the war is won; the game is over for everyone, "
                + "and nothing is saved after it");
            foreach (var p in World.Players)
                Tell(p.Id, BattleNotice.Victory(World.VictoryFlagship!));
            foreach (var id in World.WatchingIntro)   // the victory takes over their intro (the endgame plan's item 9)
                _notices.Add((id, BattleNotice.Victory(World.VictoryFlagship!)));
        }
        if (World.GameOver && !_gameOverLogged)
        {
            _gameOverLogged = true;
            Logged?.Invoke(World.Loss switch
            {
                GameLoss.Surrendered => "Game over: the flagship surrendered",
                GameLoss.KohrAhVictorious => "Game over: the Kohr-Ah have destroyed every race",
                GameLoss.UtwigBomb => "Game over: the flagship set off the Utwig bomb",
                _ => "Game over: the flagship was lost",
            });
            foreach (var p in World.Players)
                Tell(p.Id, new BattleNotice(BattleNoticeKind.GameOver, Text: BattleNotice.GameOverText(World.Loss)));
            foreach (var id in World.WatchingIntro)   // the game over takes over their intro too (the endgame plan's item 9)
                _notices.Add((id, new BattleNotice(BattleNoticeKind.GameOver, Text: BattleNotice.GameOverText(World.Loss))));
        }
    }

    /// <summary>
    /// The battle notices since last asked: the host's own, and each
    /// guest's by its peer (a notice for a player who's since left is dropped).
    /// </summary>
    public (List<BattleNotice> Host, List<(long Peer, BattleNotice Notice)> Guests) TakeBattleNotices()
    {
        var host = new List<BattleNotice>();
        var guests = new List<(long, BattleNotice)>();
        foreach (var (id, notice) in _notices)
        {
            if (id == HostId)
                host.Add(notice);
            foreach (var (peer, pid) in _peers.Concat(_watching))
                if (pid == id)
                    guests.Add((peer, notice));
        }
        _notices.Clear();
        return (host, guests);
    }
    // The Talking Pet's hypnosis (stage 3c item 10; the owner's decision of 2026-11-29): the hypnotised ship's own
    // journey to the Ur-Quan, and the captain's log its player is shown meanwhile; before the meetings (the Ur-Quan's
    // meets the ship as its journey ends).
    // The Chmmr's bomb ship (stage 3c item 11): taken to Earth, and the bomb installed.
    private void LogBomb()
    {
        foreach (var (_, news) in World.TakeBombNews())
            Logged?.Invoke(news switch
            {
                GameWorld.BombNews.AtStarbase => $"The Chmmr take {HostId}'s flagship, the bomb ship, to Earth's starbase: "
                                                + "its visit, two weeks to pass, as soon as nobody else talks to the commander",
                GameWorld.BombNews.AtEarth => $"The Chmmr take {HostId}'s flagship, the bomb ship, to Earth (no starbase): "
                                             + "two weeks to pass",
                _ => $"The Chmmr's bomb is installed in {HostId}'s flagship ({World.Clock})",
            });
    }

    private void LogJourneys()
    {
        foreach (var (_, player, news) in World.TakeJourneyNews())
        {
            var f = World.Find(player)!.Ship.Flight;
            Logged?.Invoke(news switch
            {
                GameWorld.JourneyNews.Began => $"{player}'s captain is hypnotised by the Talking Pet: their screen fades to black",
                GameWorld.JourneyNews.Gone => $"{player}'s ship sets off for the Ur-Quan: gone from every other screen for "
                                              + $"{HypnosisJourney.Days} days, the clock running on",
                GameWorld.JourneyNews.Undocked => $"{player}'s escort undocks from the flagship at the Ur-Quan, at "
                                                  + $"{f.UniverseX / 10.0:0.0} : {f.UniverseY / 10.0:0.0}",
                _ => $"{player}'s ship comes out at the Ur-Quan at {f.UniverseX / 10.0:0.0} : {f.UniverseY / 10.0:0.0}, "
                     + $"{f.Fuel / 100.0:0.##} units of fuel aboard",
            });
        }
        foreach (var p in World.Players)
        {
            int entries = World.JourneyEntries(p.Id) ?? 0;
            int logged = _logEntriesLogged.GetValueOrDefault(p.Id);
            for (int i = logged; i < entries && p.Present; ++i)
                Logged?.Invoke(p.Ship.Aboard
                    ? $"{p.Id}, aboard the flagship, is shown the host's captain's log ({World.Clock}): {CaptainsLog.Entries[i].Text}"
                    : $"{p.Id}'s captain's log ({World.Clock}): {CaptainsLog.Entries[i].Text}");
            if (entries == 0)
                _logEntriesLogged.Remove(p.Id);
            else if (p.Present)
                _logEntriesLogged[p.Id] = entries;
        }
    }

    private WorldSnapshot? _lastSnapshot;
    private bool _gameOverSnapshot;

    /// <summary>One world frame: the host's input (with the game's input delay), the step, and the snapshot for everyone.</summary>
    public WorldSnapshot Step(ShipInput hostInput)
    {
        // --start-ending's victory, once its frame has come (before the world's frame, which it stops); dropped if
        // the game is over first (its frames then never come).
        if (_endingAt is { } endingAt && (World.Frame >= endingAt || World.GameOver))
        {
            _endingAt = null;
            if (!World.WinTheGame())
                Logged?.Invoke(World.Won ? "--start-ending: no victory to bring, the war won already"
                    : World.GameOver ? "--start-ending: no victory, the game over and lost already"
                    : "--start-ending: no victory, the game being lost (its game over to come)");
        }
        World.SubmitInput(HostId, World.Frame + World.Settings.InputDelayFrames, hostInput);
        World.Step();
        foreach (var (id, message, refusal) in World.TakeReleasedStarMap())
            Logged?.Invoke(refusal == StarMapRefusal.None
                ? $"{id}'s star map, held through the pause, taken: {message}"
                : $"{id}'s star map, held through the pause, refused ({refusal}): {message}");
        foreach (var id in _toJoinBattle.ToList())
        {
            // In a battle, gone, or its battle gone (no battle where it is): it's let in no more.
            if (World.Find(id) is not { Present: true } p || p.Ship.Battle is not null || !World.LetIntoBattle(id))
                _toJoinBattle.Remove(id);
        }
        LogJourneys();
        LogMeetings();   // the encounter screen before a choice made at once (the talk is logged by Hailed)
        LogBomb();   // after the meeting that made the bomb ship is logged over
        if (EncounterChoice is { } choice && World.MeetingOf(HostId) is { Step: MeetingStep.Encounter })
            World.EncounterChoice(HostId, choice);
        // Not while the host has paused or a story talk holds the game: a
        // reply then is only held (and the next would replace it), so the
        // queue waits for the pause to end.
        if (MeetingReplies.Count > 0 && !World.HostPaused && !World.StoryPaused
            && World.MeetingOf(HostId) is { Step: MeetingStep.Talk, Talk.Replies.Count: > 0 } met)
        {
            int offered = met.Talk!.Replies.Count;
            if (MeetingReplies.Peek() >= offered)
            {
                // Past the replies offered: said, and the rest let go (the host
                // waits at the talk, as past the last), not tried every frame.
                Logged?.Invoke($"--meeting-replies: reply {MeetingReplies.Peek()} isn't offered (0 to {offered - 1}); "
                    + $"the {MeetingReplies.Count} left are dropped");
                MeetingReplies.Clear();
            }
            else if (World.ChooseReply(HostId, MeetingReplies.Peek(), met.Round))
                MeetingReplies.Dequeue();
        }
        TakeBattleNews();
        // Once the game is over the world has stopped (decision 12): its
        // frame no longer moves on, and the snapshot of the world as it
        // stopped stands. That is taken once, the first step the game is
        // seen over, though the world stopped between steps (the last guest
        // leaving the flagship's battle as it explodes ends it): numbered
        // after the last sent then, so the guests take it.
        if (World.GameOver && _gameOverSnapshot && _lastSnapshot is { } last)
            return last;
        var snapshot = World.Snapshot();
        if (_lastSnapshot is { } previous && snapshot.Frame <= previous.Frame)
            snapshot = snapshot with { Frame = previous.Frame + 1 };
        _gameOverSnapshot = World.GameOver;
        _snapshots.Record(snapshot);
        _lastSnapshot = snapshot;
        return snapshot;
    }

    /// <summary>
    /// The latest snapshot as the message for one guest: a delta from the
    /// newest one it's known to have, or in full (<see cref="SnapshotSender"/>);
    /// null, nothing to send, if it has said it has the latest (as after the
    /// game over, when the latest stands for good: not sent again in full
    /// every frame).
    /// </summary>
    public byte[]? SnapshotFor(long peer) =>
        _snapshots.HasLatest(peer) ? null : _snapshots.For(peer, _peers.GetValueOrDefault(peer));
}
