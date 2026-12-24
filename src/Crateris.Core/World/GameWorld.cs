// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Planetside;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;

using Crateris.Core.Comm;

namespace Crateris.Core.World;

public enum JoinResult
{
    /// <summary>First time in this game: a new escort undocks from the host.</summary>
    Joined,
    /// <summary>Back again: the player's ship returns where they left it.</summary>
    Rejoined,
    /// <summary>Already connected.</summary>
    AlreadyPresent,
    /// <summary>The game already has the most players allowed.</summary>
    Full,
    /// <summary>The game is over: the flagship was lost (stage 4 decision 12) or surrendered (GameWorld.Surrendered), or the Kohr-Ah have destroyed every race (stage 3c item 4, GameWorld.Loss), or the game is won (the endgame plan's item 6, GameWorld.Won), and the world has stopped.</summary>
    GameOver,
    /// <summary>
    /// First time in this game, the joiner watching the intro first (the
    /// endgame plan's item 9): no ship yet; it joins as
    /// <see cref="Joined"/> when the intro ends (<see cref="GameWorld.IntroShown"/>).
    /// </summary>
    Intro,
}

/// <summary>
/// One ship as clients see it. Hyperspace fields (LogX .. Facing) are where
/// the ship is in hyperspace, or the star it will come out at while in a
/// system; VelocityX/Y is always hyperspace velocity. System fields are set
/// while in a system: the star, the inner system's planet, the ship's place
/// in the system (IpX/IpY), on the screen (Screen*), its facing and velocity
/// there (IpFacing, IpVelocityX/Y, in UQM's interplanetary units), the outer
/// view's zoom, and the world orbited. Thrusting is whether the ship is
/// thrusting (in hyperspace) or thrust last frame (in a system); the views
/// don't draw it, as UQM shows thrust only in battle (ion trails). ViewX and
/// ViewY are the ship's place in its hyperspace view, which lags the ship at
/// speed. Wrecked is a ship destroyed in a battle that's over, a wreck
/// (stage 4a item 7; <see cref="PlayerShip.Destroyed"/>): the snapshot's
/// codec doesn't carry it yet (item 11 widens the ship flags for it), so
/// only the host's own snapshot has it.
/// The host's ship carries the host's fleet (<see cref="Fleet"/>, stage
/// 4b item 9: what the shipyard's hangar, the roster and the pick screen
/// show); every other ship none. ArilouSide is the ship's ARILOU_SPACE_SIDE
/// (stage 3c item 9: 2 or 3 in QuasiSpace, whose place its hyperspace
/// fields then give), and PortalCounter, PortalX and PortalY its
/// spawner's portal while it's open (the counter its elements were last
/// made with, as drawn, <see cref="SpawnedPortal.Shown"/>; 0 for none; its
/// place in hyperspace, universe units). Autopilot: the ship's autopilot's
/// point (stage 6b item 2, protocol 53: <see cref="Hyperspace.HyperFlight.Autopilot"/>),
/// or none, for its player's AUTO-PILOT words and their star map (stage 6b item 7).
/// Clients generate systems themselves from the star number.
/// </summary>
public sealed record ShipSnapshot(
    string Id, string Name, bool IsHost, ShipKind Kind,
    int LogX, int LogY, int UniverseX, int UniverseY,
    int Facing, int VelocityX, int VelocityY,
    uint Fuel, uint FuelCapacity, bool Thrusting, bool UndockPending,
    Activity Activity = Activity.Hyperspace,
    int? SystemStar = null, int? InnerPlanet = null,
    int IpX = 0, int IpY = 0, int ScreenX = 0, int ScreenY = 0, int IpFacing = 0, int ZoomRadius = 0,
    int? OrbitPlanet = null, int? OrbitMoon = null, int IpVelocityX = 0, int IpVelocityY = 0,
    short ViewX = Crateris.Core.Hyperspace.HyperFlight.CenterX, short ViewY = Crateris.Core.Hyperspace.HyperFlight.CenterY,
    StarEntryState? Entry = null, HoldSnapshot? Hold = null,
    string? ShipName = null, string? CaptainName = null, ModulesState? Modules = null, bool Wrecked = false,
    FleetSnapshot? Fleet = null, int ArilouSide = 0, int PortalCounter = 0, int PortalX = 0, int PortalY = 0,
    (short X, short Y)? Autopilot = null)
{
    /// <summary>In QuasiSpace (ARILOU_SPACE_SIDE 2 or 3, stage 3c item 9): its hyperspace fields are QuasiSpace's.</summary>
    public bool InQuasiSpace => ArilouSide > 1;
}

/// <summary>A world someone is orbiting, with its taken nodes (the masks of <see cref="PlanetWorldState"/>).</summary>
public sealed record OrbitedWorldSnapshot(int Star, int Planet, int? Moon, uint MineralTaken, uint EnergyTaken, uint BiologicalTaken);

/// <summary>
/// The game at a frame: the date, the ships of the players present (and
/// every wreck, an away player's too), the worlds being orbited (with
/// their taken nodes) and the surfaces with landers on them, and the story state (made again only when it changes);
/// while the game is paused for a story talk, who replies in it
/// (<see cref="StoryPause"/>); and whether the host has paused it
/// (<see cref="HostPaused"/>); the battles (<see cref="Battles"/>) and
/// their markers (<see cref="Markers"/>); and the groups of alien ships
/// where a player flies (<see cref="Groups"/>, stage 3b-1 item 10: the
/// encounters in hyperspace while a player is there, the groups in the
/// systems players are in). A guest is sent only its own
/// lander's surface, only its own battle, the elements near its ship, and
/// only the groups it sees (<see cref="GroupSnapshot.SeenBy"/>). Every
/// leaver's container in space goes to everyone (<see cref="Containers"/>,
/// stage 3c item 5). Each player's known spheres (<see cref="Spheres"/>,
/// stage 6b item 4, co-op rule 12) go only to that player.
/// </summary>
public sealed record WorldSnapshot(long Frame, int Year, int Month, int Day, IReadOnlyList<ShipSnapshot> Ships,
    IReadOnlyList<OrbitedWorldSnapshot>? OrbitedWorlds = null, IReadOnlyList<SurfaceSnapshot>? Surfaces = null,
    Story.StorySnapshot? Story = null, string? StoryPause = null, bool HostPaused = false,
    IReadOnlyList<BattleSnapshot>? Battles = null, IReadOnlyList<BattleMarkerSnapshot>? Markers = null,
    IReadOnlyList<GroupSnapshot>? Groups = null, IReadOnlyList<ContainerSnapshot>? Containers = null,
    IReadOnlyList<PlayerSpheres>? Spheres = null)
{
    /// <summary>A player's known spheres in this snapshot (<see cref="Spheres"/>), or null if it has none for them.</summary>
    public PlayerSpheres? SpheresOf(string? player)
    {
        if (player is null || Spheres is null)
            return null;
        foreach (var s in Spheres)
            if (s.Id == player)
                return s;
        return null;
    }
}

/// <summary>
/// The host's authoritative game: world state (clock, planets) and every
/// player's state, present or away. Each player is in one activity
/// (<see cref="World.Activity"/>). The world steps at 24 frames a second,
/// hyperspace's rate; players in systems take 30 system frames a second,
/// one or two per world frame (five every four), so both match UQM's
/// rates frame for frame. Players whose landers are on a world's surface
/// share that world's one surface (<see cref="PlanetsideSurface"/>), which
/// takes 35 surface frames a second, one or two a world frame. Not
/// thread-safe; the server calls it from one thread.
/// </summary>
public sealed partial class GameWorld
{
    private readonly List<Player> _players = new();
    private readonly Dictionary<string, InputBuffer> _inputs = new();
    private readonly HashSet<string> _actionHeld = new();   // the action key was down last frame
    // Each world with landers on it has one surface, in the order they were made.
    private readonly List<(WorldId World, PlanetsideSurface Surface)> _surfaces = new();

    // The landers' sounds of the last BattleSoundFrame.RepeatFrames world frames, by world (stage 6c item 4).
    private readonly List<(WorldId World, LanderSoundSnapshot Sound)> _landerSounds = new();
    private readonly Dictionary<Lander, Player> _landerPlayers = new();
    private readonly Dictionary<Lander, LanderInput> _landerInput = new();
    private StorySnapshot? _storySnapshot;
    private long _storyVersion;
    private StoryState? _storyOf;
    private List<PlayerSpheres>? _spheresSnapshot;
    private long _spheresVersion;
    private StoryState? _spheresOf;

    public GameSettings Settings { get; }
    public GameClock Clock { get; }
    public long Frame { get; private set; }

    /// <summary>Planets and moons: taken nodes, shared by every player.</summary>
    public PlanetWorldState Planets { get; }

    /// <summary>
    /// The story state the group shares (docs/plans/stage-3.md, item 1):
    /// made from the systems' <see cref="SystemCatalog.StoryRules"/>, so a
    /// world without them (some tests) has none.
    /// </summary>
    public StoryState? Story
    {
        get => _story;
        internal set
        {
            _story = value;
            // The story's reads of a device held by ships outside talks (stage 3c item 5): any player's ship's.
            if (value is not null)
            {
                value.AnyShipHolds = AnyShipHolds;
                // Every player has a copy of the known spheres (co-op rule 12): one the story has none for, a new player's.
                foreach (var p in _players)
                    value.AddPlayerSpheres(p.Id);
            }
        }
    }

    private StoryState? _story;

    /// <summary>
    /// Whether any player's ship holds a device held by ships (by its story
    /// field, <see cref="DeviceTable.HeldFields"/>; stage 3c item 5): the
    /// story's reads outside talks (the plan's readings of question 5:
    /// Tanaka's brother while any ship holds the Maidens, Procyon's Ilwrath
    /// guard while any ship holds the Sun Device). Every player's ship
    /// counts, present, away or a wreck; a leaver's container isn't a ship.
    /// </summary>
    public bool AnyShipHolds(string field) =>
        Story is { } story && _players.Any(p => story.Rules.Devices.ValueOf(p.Ship.Hold.Devices, field) != 0);

    /// <summary>
    /// The talks' content (the content package's lines for the ported
    /// scripts): without it, touching a world that starts a talk leaves the
    /// ship in flight as if the talk had ended at once (docs/differences.md
    /// row 27), as in tests without the content.
    /// </summary>
    public Comm.TalkLibrary? TalkLibrary { get; set; }

    /// <summary>
    /// Whether the group has met the starbase's commander
    /// (STARBASE_VISITED before the alliance: comandr.c reads it as "met
    /// before", and nothing clears it until the alliance). The story's,
    /// so the group's. At the allied starbase the field is each player's
    /// own (decision 11).
    /// </summary>
    public bool CommanderMet { get; internal set; }

    /// <summary>
    /// The dialogue locks (stage 3a, item 7): who is in an ordinary talk
    /// with which race. The allied starbase's menu takes the commander's
    /// (item 8), and ships in space will take theirs (3b); a talk ending
    /// lets go of its lock, and a player leaving of all theirs. Null when not set
    /// (the game sets it from data/races.json; some tests don't).
    /// </summary>
    public Comm.DialogueLocks? DialogueLocks { get; set; }

    /// <summary>
    /// The visit to Earth's starbase in its opening, if any (before the
    /// starbase's menu): a story visit, one at a time (during the Ilwrath's
    /// fight, <see cref="VisitStep.IlwrathFight"/>, it pauses nothing, and
    /// its starter's ship isn't in it). Docked players' visits are their
    /// ships' own (<see cref="PlayerShip.Visit"/>).
    /// </summary>
    public StarbaseVisit? Visit { get; private set; }

    /// <summary>
    /// The story pause outside the starbase's opening, if any (stage 3c
    /// item 2: a time skip, a story talk shown to everyone, or both, which
    /// any sequence can take, <see cref="StartStoryPause"/>). One at a time,
    /// and never beside a story visit, but the game's end, which takes over
    /// from either (<see cref="StoryPause.TakesOver"/>: the Kohr-Ah's
    /// victory, stage 3c item 4).
    /// </summary>
    public StoryPause? Pause { get; private set; }

    /// <summary>
    /// What everyone is shown while the game is paused for the story: the
    /// game's end, once it has taken over (<see cref="StoryPause.TakesOver"/>);
    /// else the story visit (the starbase's opening, while it's story), or
    /// the story pause; null when the game isn't paused for one.
    /// </summary>
    public TalkSequence? StoryShown => Pause is { TakesOver: true } end ? end : Visit is { Story: true } visit ? visit : Pause;

    /// <summary>
    /// Whether the game is paused for the story (stage 3, decisions 6
    /// and 7; stage 3c item 2): a story talk or a time skip. The clock,
    /// every ship, the landers on their surfaces and the orbit menus stop,
    /// and everyone is shown it; a talk only its replier answers.
    /// </summary>
    public bool StoryPaused => StoryShown is not null;

    /// <summary>
    /// Whether the host has paused the game (stage 4, decision 15; UQM's
    /// pause, which only the host has here, docs/differences.md row 12):
    /// the world stops, its battles and the clock with it, and every
    /// player is shown it. Nothing changes the world meanwhile but players
    /// coming and going (a disconnect leaves a battle at once, decision 10,
    /// and a story talk it starts is shown, waiting for the pause to lift
    /// for its replies, which are kept as they come and chosen as it
    /// lifts); the talks' lines may still be paged. A star's entry already
    /// playing finishes on the screens, as in a story pause (it's timed by
    /// the frames, which go on). Not saved: a game loaded runs. The game's
    /// end lifts it.
    /// </summary>
    public bool HostPaused { get; private set; }

    /// <summary>The host pauses the game, or lifts the pause (<see cref="HostPaused"/>). False if the game is over (it has stopped already).</summary>
    public bool SetHostPause(bool paused)
    {
        if (GameOver)
            return false;
        HostPaused = paused;
        if (!paused)
        {
            // The replies chosen meanwhile, in the order they came: each
            // chosen now as it would have been (one that no longer fits, as
            // none would have, is dropped).
            var held = _heldReplies.ToList();
            _heldReplies.Clear();
            foreach (var (id, index, round) in held)
                ChooseReply(id, index, round);
        }
        return true;
    }

    // Replies chosen during the host's pause (and a meeting's during a
    // story talk's), kept for when it lifts (SetHostPause; StepFrame for
    // the story's): the replier's client counts a reply sent as said (one a
    // set), so one refused would leave its talk waiting for good.
    private readonly List<(string Id, int Index, int? Round)> _heldReplies = new();

    /// <summary>The replies held through a pause, for tests: a player's one for each set.</summary>
    internal IReadOnlyList<(string Id, int Index, int? Round)> HeldReplies => _heldReplies;

    // The world can't be changed now: the host's pause or the game's end.
    private bool Held => HostPaused || GameOver;

    /// <summary>
    /// The star map and its systems, when the world has them (always in the
    /// game; optional in tests), as the story makes them
    /// (<see cref="SystemCatalog.ForStory"/>: <see cref="FollowSystemStory"/>).
    /// </summary>
    public SystemCatalog? Systems { get; private set; }

    /// <summary>
    /// The systems follow the story (Procyon's world unshielded once the
    /// Chmmr are unleashed, stage 3c item 11; Spathiwa shielded once the
    /// Spathi shield themselves, item 1), as UQM's generatePlanets reads it
    /// on each entry and each reload: the world's systems are the story's
    /// (<see cref="SystemCatalog.ForStory"/>), asked at each frame's start
    /// and before a ship is put in a system. A ship in a system made for
    /// another story whose worlds differ has its flight made again in the
    /// story's, where it is (as UQM's game reloads the system after the Sun
    /// Device's talk, or a loaded game's), so its orbits are the story's as
    /// its player's screens are; one in orbit of a world that changed comes
    /// out of orbit by it (the world's talk, or its shield, is the story's
    /// next orbit's). A ship with its lander out keeps its flight until the
    /// lander is back aboard, then has it made again (each frame's asking,
    /// review round 2; reading (ci)).
    /// </summary>
    internal void FollowSystemStory()
    {
        if (Systems is not { } systems || Story is not { } story)
            return;
        if (story.SystemStory != systems.Generator.Story)
            Systems = systems = systems.ForStory(story.SystemStory);
        foreach (var p in _players)
        {
            var ship = p.Ship;
            if (ship.Ip is not { } ip || ship.SystemStar is not int star || ip.System.Generator.Story == systems.Generator.Story
                || ship.Lander is not null || ship.Hold.LanderOut is not null)
                continue;
            var now = systems[star];
            if (ip.System.Planets.Select(w => w.DataIndex).SequenceEqual(now.Planets.Select(w => w.DataIndex)))
                continue;   // its worlds the same: the flight stands
            var remade = IpFlight.Restore(now, ip.Save(), ship.Modules.Thrusters, ship.Modules.Jets, Shapes!);
            remade.PetsWorldOpen = ip.PetsWorldOpen;
            remade.EscapeCounter = ip.EscapeCounter;
            if (remade.Orbit is { } orbit && ip.System.Planets[orbit.Planet].DataIndex != now.Planets[orbit.Planet].DataIndex)
            {
                remade.ReturnFromOrbit();
                ship.Discovery = null;
            }
            ship.Ip = remade;
        }
    }

    public IReadOnlyList<Player> Players => _players;

    public Player Host => _players.Single(p => p.IsHost);

    /// <summary>
    /// The game's id (stage 6a item 1): fresh for a new world
    /// (<see cref="SaveSummary.NewGameId"/>), the save's for a loaded one, so
    /// it's kept through saves and loads. It names the game's autosave
    /// (<see cref="SaveSlots"/>).
    /// </summary>
    public string GameId { get; internal set; } = SaveSummary.NewGameId();

    /// <summary>The sprites' shapes, which decide contact with stars and worlds (with <see cref="Systems"/>).</summary>
    public ContactShapes? Shapes { get; }

    /// <summary>A world of hyperspace only, without systems (tests).</summary>
    public GameWorld(GameSettings settings, GameClock clock, long frame = 0)
        : this(settings, clock, frame, null, null, loading: false)
    {
    }

    /// <summary>A world with its systems, which needs the sprites' shapes from the content (content stage, decision 4).</summary>
    public GameWorld(GameSettings settings, GameClock clock, long frame, SystemCatalog systems, ContactShapes shapes)
        : this(settings, clock, frame, systems ?? throw new ArgumentNullException(nameof(systems)),
            shapes ?? throw new ArgumentNullException(nameof(shapes)), loading: false)
    {
    }

    /// <summary>For <see cref="HostSave"/>: systems and shapes both, or neither.</summary>
    internal GameWorld(GameSettings settings, GameClock clock, long frame, SystemCatalog? systems, ContactShapes? shapes, bool loading)
    {
        if ((systems is null) != (shapes is null))
            throw new ArgumentException("systems and the sprites' shapes go together");
        // A guest's escort is made from it: its hold, and its slots with room for everything.
        ShipHold.Check(settings.EscortLoadout);
        try
        {
            _ = ShipModules.FromLoadout(ShipKind.Escort, settings.EscortLoadout);
        }
        catch (ArgumentException e) when (e is not ArgumentOutOfRangeException)
        {
            throw new ArgumentOutOfRangeException(nameof(settings), e.Message);
        }
        settings.CheckBattle();
        settings.CheckEncounters();
        settings.CheckPortal();
        (settings.EscortCaps ?? throw new ArgumentNullException(nameof(settings), "no escort caps")).Check();
        Settings = settings;
        Clock = clock;
        Frame = frame;
        Systems = systems;
        Shapes = shapes;
        Planets = new PlanetWorldState(systems);
        if (!loading && systems?.StoryRules is { } rules)
            Story = StoryState.NewGame(rules, clock);
    }

    /// <summary>A new game with the host in the flagship, in hyperspace at the start position.</summary>
    public static GameWorld NewGame(GameSettings settings, NewGameData data, string hostId, string hostName) =>
        NewGame(new GameWorld(settings, new GameClock(data.Year, data.Month, data.Day)), data, hostId, hostName);

    /// <summary>A new game with its systems and the shapes that decide contact.</summary>
    public static GameWorld NewGame(GameSettings settings, NewGameData data, string hostId, string hostName,
        SystemCatalog systems, ContactShapes shapes) =>
        NewGame(new GameWorld(settings, new GameClock(data.Year, data.Month, data.Day), 0, systems, shapes), data, hostId, hostName);

    private static GameWorld NewGame(GameWorld world, NewGameData data, string hostId, string hostName)
    {
        var ship = new PlayerShip(ShipKind.Flagship, data.Flagship);
        ship.Flight.PlaceAtUniverse(data.StartUniverseX, data.StartUniverseY);
        ship.Flight.ResetFuelCounters();
        ship.Flight.StarJustLeft = data.StartStar;
        world.AddPlayer(new Player(hostId, hostName, isHost: true, ship) { Present = true });
        return world;
    }

    /// <summary>Restore a player from a save (not present until they rejoin).</summary>
    public void AddPlayer(Player player)
    {
        if (_players.Any(p => p.Id == player.Id))
            throw new ArgumentException($"Player {player.Id} is already in the game.");
        if (player.IsHost && _players.Any(p => p.IsHost))
            throw new ArgumentException("The game already has a host.");
        _players.Add(player);
        _inputs[player.Id] = new InputBuffer();
        // A new player's copy of the known spheres (co-op rule 12); a loaded game's players get theirs with its story.
        Story?.AddPlayerSpheres(player.Id);
    }

    public Player? Find(string id) => _players.FirstOrDefault(p => p.Id == id);

    // The players watching the intro before their first join (the endgame plan's item 9), by id, with their names:
    // no ship yet, nor in the save; each holds a place in the game (Full counts them).
    private readonly Dictionary<string, string> _watchingIntro = new();

    /// <summary>The players watching the intro before their first join (the endgame plan's item 9), not yet in <see cref="Players"/>.</summary>
    public IReadOnlyCollection<string> WatchingIntro => _watchingIntro.Keys;

    /// <summary>
    /// A join whose player watches the intro if it's their first (the
    /// endgame plan's item 9, question 5): a player with no ship in this
    /// game yet is shown it on their screen alone (<see cref="JoinResult.Intro"/>),
    /// holding a place in the game meanwhile, and their ship is made when it
    /// ends (<see cref="IntroShown"/>), at the host's place as it is then;
    /// a rejoin is <see cref="Join"/>'s, with no intro. Refused as a join
    /// is: already here (or watching), the game over, the game full.
    /// </summary>
    public JoinResult JoinAfterIntro(string id, string name)
    {
        if (Find(id) is not null || _watchingIntro.ContainsKey(id))
            return Join(id, name);
        if (GameOver)
            return JoinResult.GameOver;
        if (Seated(id) >= Settings.MaxPlayers)
            return JoinResult.Full;
        _watchingIntro[id] = name;
        return JoinResult.Intro;
    }

    /// <summary>
    /// The intro has ended on a first joiner's screen (Esc, or run out):
    /// their ship joins now as a first join's (<see cref="Join"/>: at the
    /// host's place as it is now, aboard the flagship if the host is on the
    /// Talking Pet's journey, watching a story pause if one is on). Not
    /// watching it: <see cref="JoinResult.AlreadyPresent"/> (nothing
    /// done). The game over meanwhile: <see cref="JoinResult.GameOver"/>, no ship.
    /// </summary>
    public JoinResult IntroShown(string id)
    {
        if (!_watchingIntro.Remove(id, out var name))
            return JoinResult.AlreadyPresent;
        return Join(id, name);
    }

    // The players present and those watching the intro (each holding a place), but the one joining.
    private int Seated(string joining) =>
        _players.Count(p => p.Present) + _watchingIntro.Keys.Count(w => w != joining);

    public JoinResult Join(string id, string name)
    {
        var existing = Find(id);
        if (existing is { Present: true } || existing is null && _watchingIntro.ContainsKey(id))
            return JoinResult.AlreadyPresent;
        if (GameOver)
            return JoinResult.GameOver;   // decision 12: the world has stopped
        if (Seated(id) >= Settings.MaxPlayers)
            return JoinResult.Full;

        if (existing != null)
        {
            existing.Name = name;
            existing.Present = true;
            // Back where it waited, as a loaded game's ship (CHECK_LOAD): a portal it's on puts it on that portal
            // on its first frame (stage 3c item 9).
            AppearsAsLoaded(existing);
            TakeBackContainer(existing);   // their devices back, if their container is still there (stage 3c item 5)
            _inputs[id].Clear();
            if (existing.Ship.InputHeldUntil >= Frame)
                _inputs[id].DropThrough(existing.Ship.InputHeldUntil);   // back during its entry
            return JoinResult.Rejoined;
        }

        // First join while the host's ship is on the Talking Pet's journey (the owner's decision of 2026-11-29,
        // stage 3c item 10): the new escort is aboard the flagship, unseen and out of the world, its player shown
        // the host's captain's log; it undocks beside the host as the host comes out at the Ur-Quan.
        if (Host.Ship.Journey is not null)
        {
            var aboard = new PlayerShip(ShipKind.Escort, Settings.EscortLoadout) { Name = ShipNames.Fit(Settings.EscortShipName), Aboard = true };
            aboard.Flight.LogX = Host.Ship.Flight.LogX;
            aboard.Flight.LogY = Host.Ship.Flight.LogY;
            aboard.Flight.Facing = Host.Ship.Flight.Facing;
            aboard.Flight.StarJustLeft = Host.Ship.Flight.StarJustLeft;
            aboard.Flight.ResetFuelCounters();
            AddPlayer(new Player(id, name, isHost: false, aboard) { Present = true, UndockPending = true });
            return JoinResult.Joined;
        }

        // First join: a new escort at the host's position, shown undocking
        // from the flagship to this player only (docs/differences.md row 14).
        // In a system the escort undocks there; with the host in orbit, in
        // the inner system next to the host's world (stage 2, decision 6).
        var hostShip = Host.Ship;
        var host = hostShip.Flight;
        var ship = new PlayerShip(ShipKind.Escort, Settings.EscortLoadout) { Name = ShipNames.Fit(Settings.EscortShipName) };
        ship.Flight.LogX = host.LogX;
        ship.Flight.LogY = host.LogY;
        ship.Flight.Facing = host.Facing;
        ship.Flight.StarJustLeft = host.StarJustLeft;   // undocking on a star doesn't drop into it
        ship.Flight.ResetFuelCounters();
        // In the host's space (stage 3c item 9): QuasiSpace's, on its portal as the host is; a portal it undocks
        // on puts it on that portal, as a loaded game's ship.
        ship.ArilouSpaceSide = hostShip.Ip is null ? hostShip.ArilouSpaceSide : 0;
        if (hostShip.Ip is { } hostIp)
        {
            ship.SystemStar = hostShip.SystemStar;
            ship.Ip = hostIp.JoinAt(ship.Modules.Thrusters, ship.Modules.Jets);
            // While the flagship's entry into the star plays, the escort
            // goes in with it: it waits, following the flagship's entry
            // (only the flagship's is drawn), and both arrive when it ends.
            if (hostShip.Entry is { } e && e.PlayingAt(Frame))
                ship.Entry = e with { Following = Host.Id };
        }
        var joined = new Player(id, name, isHost: false, ship) { Present = true, UndockPending = true };
        AddPlayer(joined);
        AppearsAsLoaded(joined);
        if (ship.Entry is not null)
            HoldInput(ship, hostShip.InputHeldUntil);
        return JoinResult.Joined;
    }

    /// <summary>
    /// Leave or disconnect: the ship vanishes and waits, stopped, in the save
    /// until the player rejoins; a wreck stays in space, for friends to
    /// revive meanwhile (stage 4a item 7).
    /// </summary>
    public void Leave(string id)
    {
        // Gone mid-intro (the endgame plan's item 9): no ship was made, so their next join is a first join again.
        _watchingIntro.Remove(id);
        var player = Find(id);
        if (player == null)
            return;
        if (GameOver)
        {
            // The world has stopped (decision 12): the player only goes.
            player.Present = false;
            _inputs[id].Clear();
            _actionHeld.Remove(id);
            return;
        }
        Withdraw(player);   // decision 5: its lander takes off at once, with its crew and cargo
        AbandonMeeting(player);   // a meeting before its battle is dropped; at its closing lines, the talk's end made but no battle (a hostile one dropped)
        DisconnectFromBattle(player);   // decision 10: a retreat at once
        player.Ship.Place = null;   // the choice at a wreck, their screen gone with it
        DialogueLocks?.ReleaseAll(id);
        FwiffoPlayerLeft(id);   // Fwiffo's talk not coming to them: the next lander back aboard brings it (stage 3c item 7)
        // The replier of a story talk leaving hands the replies on to the
        // next player in join order, the host first, so the story isn't
        // left half told (decision 7); with no one to take them, or for a
        // visit that isn't story, it's undone. During the Ilwrath's fight
        // its battle decides (AfterTheFight, below): a disconnect is a
        // retreat from it (above), and the replier is chosen as it ends.
        if (Pause is { } pause && pause.Replier == player)
        {
            // A story pause's talk goes on with the next player; nobody
            // left to take the replies is the end of the game (the host
            // leaving), and it waits with it.
            if (_players.FirstOrDefault(p => p.Present && p != player) is { } next)
                pause.Replier = next;
        }
        if (Visit is { Step: not VisitStep.IlwrathFight } visit && visit.Replier == player)
        {
            var next = visit.Story ? _players.FirstOrDefault(p => p.Present && p != player) : null;
            if (next is not null)
                visit.Replier = next;
            else
            {
                visit.Undo();
                AfterVisit(visit);
            }
        }
        // Docked: the visit ends as leaving the starbase does, its talk
        // with it; the ship waits in flight by the starbase.
        if (player.Ship.Visit is { Opening: false } docked)
        {
            docked.Abandon();
            AfterVisit(docked);
        }
        _ended.Remove(id);
        _heldReplies.RemoveAll(h => h.Id == id);   // the player's reply, choice and closing held through a pause go with them
        _heldChoices.RemoveAll(h => h.Id == id);
        _heldClosings.RemoveAll(h => h.Id == id);
        _heldStarMap.RemoveAll(h => h.Id == id);   // the star map's messages held through a pause (reading (hz))
        LeaveQuasiSpace(player);   // a crossing dropped, its spawner's portal closed (stage 3c item 9)
        if (player.Ship.Journey is { Faded: false })
            LeaveForJourney(player);   // the hypnotised ship's fade done at once: out of its system, unseen (stage 3c item 10)
        EndSpin(player);   // out of hyperspace from where its spin had taken it
        player.Ship.Flight.Stop();
        player.Ship.Ip?.Stop();   // in orbit it stays in orbit
        LeaveDevicesBehind(player, tell: true);   // its devices in a container where it waits (stage 3c item 5)
        player.Present = false;
        _inputs[id].Clear();
        _actionHeld.Remove(id);
        AfterMeetingBattles();   // a meeting's battle ended by the disconnect: the group written back
        AfterTheFight();   // the Ilwrath's fight ended by the disconnect: settled with the player gone
    }

    /// <summary>The client has shown the undocking scene.</summary>
    public void UndockShown(string id)
    {
        if (Find(id) is { } p)
            p.UndockPending = false;
    }

    /// <summary>
    /// A player's input for a frame. A client sends for the newest frame it has plus the input delay, so for
    /// no frame past <see cref="InputWindow"/>: one further on is dropped, not kept waiting for as long as the
    /// player stays (audit finding F61).
    /// </summary>
    public void SubmitInput(string id, long frame, ShipInput input)
    {
        if (frame <= InputWindow && Find(id) is { Present: true })
            _inputs[id].Submit(frame, input);
    }

    /// <summary>A player's inputs (the tests').</summary>
    internal InputBuffer InputsOf(string id) => _inputs[id];

    /// <summary>The furthest frame an input is taken for: this one plus the input delay, and the repeat's half second of slack.</summary>
    public long InputWindow => Frame + Settings.InputDelayFrames + InputBuffer.RepeatFrames;

    /// <summary>The surfaces with landers on them, by world, in the order they were made.</summary>
    public IReadOnlyList<(WorldId World, PlanetsideSurface Surface)> Surfaces => _surfaces;

    /// <summary>The surface of a world, if any lander is on it.</summary>
    public PlanetsideSurface? SurfaceOf(WorldId world) =>
        _surfaces.FirstOrDefault(s => s.World == world).Surface;

    /// <summary>Surface frames (35 a second) to run in world frame <paramref name="frame"/> (24 a second).</summary>
    public static int SurfaceFramesIn(long frame) =>
        (int)(frame * PlanetsideSurface.FrameRate / GameClock.FramesPerSecond
              - (frame - 1) * PlanetsideSurface.FrameRate / GameClock.FramesPerSecond);

    /// <summary>System frames (30 a second) to run in world frame <paramref name="frame"/> (24 a second).</summary>
    public static int SystemFramesIn(long frame) =>
        (int)(frame * IpFlight.FrameRate / GameClock.FramesPerSecond
              - (frame - 1) * IpFlight.FrameRate / GameClock.FramesPerSecond);

    /// <summary>Advance the whole game one world frame.</summary>
    public void Step()
    {
        try
        {
            StepFrame();
        }
        finally
        {
            _playersStepped = false;
        }
    }

    // Whether this world frame's players have been stepped (their flights
    // flown): a ship back in hyperspace after that waits for the next.
    private bool _playersStepped;

    private void StepFrame()
    {
        if (GameOver)
            return;   // the world stops (decision 12)
        Frame++;
        FollowSystemStory();   // the systems as the story makes them now (stage 3c item 11)
        // The Kohr-Ah's victory seen since the last frame (a game started so: --start-date's days, a save's,
        // --start-state's KOHR_AH_KILLED_ALL): the game's end begins.
        StartTheEndIfDue();
        if (GameOver)
            return;
        ScrapUnmannedFleetShips();   // the shipyard's ship of no crew, once its crew editing has ended any way
        bool paused = StoryPaused || HostPaused;
        if (_wasPaused && !paused)
        {
            // Input stamped for the pause's frames that arrives late is
            // dropped too, not taken now.
            foreach (var p in _players)
                _inputs[p.Id].DropThrough(Frame - 1);
        }
        _wasPaused = paused;
        if (!paused && _heldReplies.Count > 0)
        {
            // Replies held through a story talk's pause (a meeting's), made
            // now as the host's pause's are as it lifts.
            var held = _heldReplies.ToList();
            _heldReplies.Clear();
            foreach (var (id, index, round) in held)
                ChooseReply(id, index, round);
        }
        if (!paused)
            ReleaseStarMap();   // the star map's messages held through the pause (stage 6b item 7, reading (hz))
        if (!paused && _heldChoices.Count > 0)
        {
            // The encounter screens' choices made during a pause, made now
            // in the order they came (stage 3b-1 item 10).
            var choices = _heldChoices.ToList();
            _heldChoices.Clear();
            foreach (var (id, action, meeting) in choices)
                EncounterChoice(id, action, meeting);
        }
        // Co-op: a Melnorme talk's "buy" or "sell" offered again once a gift or another's find gives something
        // to trade (audit finding F18). Not during a pause, whose held replies are for the set offered.
        if (!paused)
            foreach (var p in _players)
                if (p.Ship.Meeting?.Talk?.Script is Comm.Scripts.MelnormeScript melnorme)
                    melnorme.TradeChanged();
        if (!paused && _heldClosings.Count > 0)
        {
            // Meetings' closing lines gone through during a pause: their
            // battles or flights go on now (stage 3b-1 item 11).
            var closings = _heldClosings.ToList();
            _heldClosings.Clear();
            foreach (var (id, meeting) in closings)
                ClosingDone(id, meeting);
        }
        if (HostPaused)
        {
            // The host's pause holds everything (decision 15), a story
            // talk too (its fade, and a battle running on to the game over,
            // wait with the rest): input read now is dropped.
            foreach (var p in _players.Where(p => p.Present))
            {
                _inputs[p.Id].Take(Frame);
                _actionHeld.Remove(p.Id);
            }
            _battleInput.Clear();
            return;
        }
        if (StoryPaused)
        {
            // Everything waits for the story (decision 7): input read now
            // is dropped, and only the story goes on (a time skip's fade),
            // and a battle whose flagship is dying (below).
            foreach (var p in _players.Where(p => p.Present))
            {
                _inputs[p.Id].Take(Frame);
                _actionHeld.Remove(p.Id);
            }
            if (StoryShown is StarbaseVisit visit)
            {
                visit.Frame();
                AfterVisit(visit);
            }
            else
            {
                Pause!.Frame();
                AfterPause(Pause);
            }
            // The Kohr-Ah's victory in the days just skipped: the game's end takes over now.
            StartTheEndIfDue();
            // The flagship's crew run out as a story talk started (its
            // starter touching the starbase in the same frame): the game is
            // lost all the same, and its battle runs on, unflown, to the
            // game over, which the pause would otherwise hold off.
            if (!GameOver && FlagshipDying() is { } lost)
                StepBattle(lost);
            _battleInput.Clear();
            return;
        }
        int systemFrames = SystemFramesIn(Frame);
        foreach (var p in _players)
        {
            if (!p.Present)
                continue;
            // Input stamped while an entry into a star played is dropped
            // by the buffer (HoldInput), however late it arrives.
            ShipInput input = _inputs[p.Id].Take(Frame);
            // The action key acts when pressed, not while held.
            bool actionPressed = (input & ShipInput.Action) != 0 && !_actionHeld.Contains(p.Id);
            if ((input & ShipInput.Action) != 0)
                _actionHeld.Add(p.Id);
            else
                _actionHeld.Remove(p.Id);
            if (p.Ship.Destroyed && p.Ship.Battle is null)
                continue;   // a wreck doesn't fly (decision 7)
            if (p.Ship.Journey is not null || p.Ship.Aboard)
                continue;   // on the Talking Pet's journey, or aboard its flagship: its input dropped, out of the world (stage 3c item 10)
            if (BombShipHeld(p))
                continue;   // the bomb ship in the Chmmr's hands until its 14 days begin (stage 3c item 11): its input dropped
            input = KeysAtPlace(p.Ship, input);
            switch (p.Ship.Activity)
            {
                case Activity.Hyperspace:
                    StepHyperspace(p.Ship, input);
                    break;
                case Activity.Battle:
                    // The battles step after everyone's flight (StepBattles).
                    _battleInput[p.Id] = input;
                    break;
                case Activity.Orbit:
                    if (actionPressed)
                        LeaveOrbit(p.Ship);
                    break;
                case Activity.Planetside:
                    // The surfaces step after everyone's input is in.
                    _landerInput[p.Ship.Lander!] = ToLanderInput(input);
                    break;
                case Activity.Talk:
                    // Replies come as their own messages (ChooseReply), as
                    // does a meeting's encounter screen's choice (EncounterChoice).
                    // The commander's last words in a talk from the menu
                    // heard, the menu is back.
                    if (p.Ship.Visit is { } own && (own == Visit || own.Step == VisitStep.StoryClosing))
                    {
                        own.Frame();
                        AfterVisit(own);
                    }
                    break;
                case Activity.Starbase:
                    // The starbase's menu is the player's own screen: what
                    // they choose comes as its own messages.
                    break;
                default:
                    // While the entry into the star plays, the ship can't be
                    // flown and its system hasn't loaded yet, as in UQM.
                    if (p.Ship.Entry is { } entry)
                    {
                        if (entry.PlayingAt(Frame))
                        {
                            // The spin's drift (unhyper_transition, then the move).
                            p.Ship.Spin?.Move();
                            break;
                        }
                        p.Ship.Entry = null;
                    }
                    // The spin's last frame: out of hyperspace (cleanup_hyperspace).
                    EndSpin(p);
                    // The system frames come after everyone's input is in,
                    // each with the system's groups (StepSystems).
                    _systemInput[p.Id] = input;
                    break;
            }
        }
        _playersStepped = true;
        StepSystems(systemFrames);
        JoinBattles();
        FlyIntoWrecks();
        FlyIntoContainers();
        StepBattles();
        AfterMeetingBattles();
        ForgetToldTalking();
        AfterTheFight();
        if (GameOver)
            return;   // the world stops at once (decision 12): no surface's frame, no clock
        StepSurfaces();
        StepFwiffo();   // Fwiffo's talk, once its ship's lander is back aboard (stage 3c item 7)
        StepHypnosis();   // a hypnotised ship's journey and its Ur-Quan meeting (stage 3c item 10)
        StepBomb();   // the Chmmr's bomb ship taken to Earth (stage 3c item 11)
        BeforeEndOfFrameForTests?.Invoke();
        StepLastBattle();   // the finale's next step (the endgame plan's item 5), behind any story pause begun this frame
        // The clock, and hyperspace's encounters (GameWorld.Encounters.cs).
        EndOfFrame();
        // The Kohr-Ah's victory in the day just begun: the game's end starts now, before anything else can.
        StartTheEndIfDue();
    }

    // The keys on the surface: turn, thrust, fire, take off.
    private static LanderInput ToLanderInput(ShipInput input) =>
        (LanderInput)(int)(input & (ShipInput.Left | ShipInput.Right | ShipInput.Thrust))
        | ((input & ShipInput.Fire) != 0 ? LanderInput.Fire : 0)
        | ((input & ShipInput.TakeOff) != 0 ? LanderInput.TakeOff : 0);

    /// <summary>
    /// Every surface's frames for this world frame, each lander with its
    /// player's input; what's taken is taken from the world for everyone;
    /// a lander that has gone back (or been lost) leaves its ship in orbit,
    /// and a surface with no landers left goes (the next landing there
    /// starts a new one, its creatures where UQM would put them again).
    /// </summary>
    private void StepSurfaces()
    {
        _landerSounds.RemoveAll(s => Frame - s.Sound.Frame >= BattleSoundFrame.RepeatFrames);
        int frames = SurfaceFramesIn(Frame);
        for (int k = 0; k < _surfaces.Count; ++k)
        {
            var (world, surface) = _surfaces[k];
            for (int i = 0; i < frames && surface.Landers.Count > 0; ++i)
            {
                surface.Step(l => _landerInput.GetValueOrDefault(l));
                // Its landers' sounds, each its player's, for the snapshots (stage 6c item 4): before a lander gone is let go.
                foreach (var (lander, sound) in surface.Sounds)
                    if (_landerPlayers.TryGetValue(lander, out var played))
                        _landerSounds.Add((world, new LanderSoundSnapshot(Frame, played.Id, sound)));
                surface.ClearSounds();
                foreach (var (scan, node) in surface.Taken)
                {
                    if (node >= PlanetWorldState.MaxNodes)
                        continue;
                    // The world's pickupLife, before the node is marked
                    // retrieved (lander.c): Spathiwa's Evil Ones.
                    if (scan == ScanType.Biological && Story is { } story && Systems is not null)
                        StoryWorlds.PickupLife(Systems.Map.Stars[world.Star].Special, world, story,
                            Planets.CountRetrieved(world, scan));
                    Planets.SetRetrieved(world, scan, node);
                }
                foreach (var gone in _landerPlayers.Keys.Where(l => l.Phase == LanderPhase.Gone).ToList())
                {
                    var player = _landerPlayers[gone];
                    LanderGone(gone);
                    FwiffoLanderBack(player);   // his talk, while FOUND_PLUTO_SPATHI is 1 (stage 3c item 7)
                }
            }
        }
        _surfaces.RemoveAll(s => s.Surface.Landers.Count == 0);
        _landerInput.Clear();
    }

    private void LanderGone(Lander lander)
    {
        if (_landerPlayers.Remove(lander, out var player) && player.Ship.Lander == lander)
            player.Ship.Lander = null;
        _landerInput.Remove(lander);
    }

    // A player's lander off its surface at once, back to the ship.
    private void Withdraw(Player player)
    {
        if (player.Ship.Lander is not { } lander)
            return;
        var surface = _surfaces.First(s => s.Surface.Landers.Contains(lander));
        surface.Surface.Withdraw(lander);
        LanderGone(lander);
        if (surface.Surface.Landers.Count == 0)
            _surfaces.Remove(surface);
    }

    private void StepHyperspace(PlayerShip ship, ShipInput input)
    {
        var player = _players.First(p => p.Ship == ship);
        // The portals' elements of the frame before die first (arilou_space_death, stage 3c item 9).
        PortalDeaths(player);
        // DEFY_PHYSICS for the ship's first frame back as it appears (a loaded game's, a rejoin's, a join's, a
        // start option's): spent on this frame whatever it does (a rejoining ship still spinning back in after a
        // meeting, a crossing or leaving a system spends it on a spin frame; the spin's last frame touches as
        // appearing anyway).
        bool appearing = ship.DefyPhysics;
        ship.DefyPhysics = false;
        if (ship.Meeting is { Step: MeetingStep.Spin } spinning)
        {
            // Spinning into a group it met (GameWorld.Meetings.cs).
            SpinIntoGroup(spinning.Player, spinning);
            return;
        }
        if (ship.Entry is { Crossing: true } crossing)
        {
            // Spinning into a QuasiSpace crossing (GameWorld.QuasiSpace.cs).
            StepCrossing(player, crossing);
            return;
        }
        if (ship.AppearFrames > 0)
        {
            // Spinning back in after a meeting, a crossing or leaving a
            // system: still, unsteered (its keys not taken),
            // untouchable until its last frame, which makes it
            // solid where it is (hyper_transition, DEFY_PHYSICS), so it
            // touches what's there: a portal it's on puts it on that portal.
            // Untouchable meanwhile, it's off the star it was on from its
            // second frame (hyper_death, the star's element untouched).
            if (Shapes is { } appearShapes
                && ship.AppearFrames - 1 <= AppearingFrames(ship.Flight.Facing, appearShapes.HyperFlagship.Count) - 3)
                ship.Flight.StarJustLeft = null;
            if (--ship.AppearFrames == 0 && InHqSpace(player))
            {
                // A star it's on is the star it's on again (hyper_collision, at rest), a portal it's on puts it on that portal.
                if (Systems is not null)
                    StarContact.Check(ship.Flight, Systems.Map.Of(ship.InQuasiSpace), Shapes!);
                TouchPortals(player, null, appearing: true);
                if (InHyperspace(player))
                    TouchEncounters(player, StarContact.SpritePosition(ship.Flight));
            }
            return;
        }
        var before = StarContact.SpritePosition(ship.Flight);
        ship.Flight.Step(input & ~ShipInput.Action);
        if (Systems is null)
            return;
        bool quasi = ship.InQuasiSpace;
        // Its player's choice at a wreck's place (GameWorld.Places.cs): the portal there, or the star, as if just touched.
        if (Entering(ship, PlaceKind.Portal) is not null && PortalBy(ship) is { } portal)
        {
            ship.ArilouSpaceSide = 0;
            StartCrossing(player, EntryKind.IntoQuasiSpace, -1, portal.X, portal.Y);
            return;
        }
        // A spawner's user can't enter a star while its portal is open (hyper_collision's PORTAL_COUNTER test); a
        // ship appearing as a loaded game's is on a star it touches, not into it (hyper_collision's APPEARING test).
        var touched = KeptFromStars(ship) ? null
            : StarContact.Check(ship.Flight, Systems.Map.Of(quasi), Shapes!, before, appearing);
        if (Entering(ship, PlaceKind.Star) is { } chosen)
            touched = Systems.Map.Stars[chosen.Number];
        else if (!quasi && touched is not null && KeptFrom(player, PlaceThing.OfStar(touched.Number)))
        {
            ship.Flight.StarJustLeft = touched.Number;   // on it, as one just left, until it's clear of it
            touched = null;
        }
        if (touched is { } quasiStar && quasi)
        {
            TouchQuasiStar(player, quasiStar);
            if (ship.Entry is not null)
                return;
        }
        else if (touched is { } star)
        {
            // The entry plays from where and how the ship touched the star
            // (init_transition); clients draw it from this.
            var f = ship.Flight;
            var entry = new StarEntryState(Frame, f.LogX, f.LogY, f.ViewX, f.ViewY, f.Facing, star.Number,
                StarEntry.Turns(f.Facing, Shapes!.HyperFlagship.Count));
            // For the encounters the ship stays in hyperspace while it spins
            // in, drifting as UQM's does (GameWorld.Encounters.cs).
            var spin = StarEntry.Spin(f, star, Shapes!.HyperFlagship.Count);
            EnterSystem(ship, star);
            ship.Entry = entry;
            ship.Spin = spin;
            HoldInput(ship, Frame + entry.Steps + Settings.InputDelayFrames);
            return;
        }
        // Not into a star: a portal it touches (stage 3c item 9), else the
        // group it touches, if any (a star touched in the same frame comes first).
        if (TouchPortals(player, before, appearing))
            return;
        if (InHyperspace(player))
            TouchEncounters(player, before);
    }

    /// <summary>
    /// After an entry into a star, input read while it still played on the
    /// player's screen (stamped up to its end plus the input delay) is
    /// dropped, however late it arrives, and the last input isn't repeated.
    /// </summary>
    private void HoldInput(PlayerShip ship, long through)
    {
        ship.InputHeldUntil = through;
        if (_players.FirstOrDefault(p => p.Ship == ship) is { } player)
            _inputs[player.Id].DropThrough(through);
    }

    // A ship's system frame. A world it reaches waits for the system's
    // groups (ReachedWorld, from StepSystems): returns whether it reached one.
    private bool StepSystem(PlayerShip ship, ShipInput input)
    {
        // The ship's autopilot flies it straight ahead, through the worlds, until a key leaves it (stage 6b item 1).
        bool autopilot = ship.Flight.Autopilot is not null;
        var player = _players.First(p => p.Ship == ship);
        var chosen = Entering(ship, PlaceKind.World);   // its player's choice at a wreck's place (GameWorld.Places.cs)
        var ev = ship.Ip!.Step(input & ~ShipInput.Action, ref autopilot, world => KeptFrom(player, PlaceThing.OfWorld(world)),
            chosen is { } w ? (w.Number, w.Moon) : null);
        if (ev is IpEvent.EnteredOrbit or IpEvent.EnteredInnerSystem)
            ship.Place = null;
        if (!autopilot)
            ship.Flight.ClearAutopilot();
        switch (ev)
        {
            case IpEvent.EnteredOrbit:
                return true;
            case IpEvent.LeftSystem:
                LeaveSystem(ship);
                break;
        }
        return false;
    }

    // A world the ship reached in this system frame, a group's touch in the
    // same frame not having begun a meeting (UQM's enterOrbital only marks
    // InOrbit, and the frame's START_ENCOUNTER ends DoIpFlight first).
    private void ReachedWorld(PlayerShip ship)
    {
        IpFlight ip = ship.Ip!;
        if (ip.Orbit is { } world && WorldTalkAt(ship.SystemStar!.Value, world.Planet, world.Moon) is { } talkWorld)
        {
            // A world whose talk starts instead of the orbit (the
            // Ilwrath homeworld, TalkWorlds): the ship by the world.
            ip.ReturnFromOrbit();
            MeetAtWorld(_players.First(p => p.Ship == ship), ship.SystemStar!.Value, world, talkWorld);
        }
        else if (!ip.OrbitData!.Entered)
        {
            // UQM starts a talk here instead of an orbit. The ship
            // stays by the world, in flight, while it goes on.
            var touched = ip.Orbit;
            ip.ReturnFromOrbit();
            if (IsEarthsStarbase(ship.SystemStar!.Value, touched))
                VisitStarbase(_players.First(p => p.Ship == ship));
            else
                ShowArrivalReport(_players.First(p => p.Ship == ship), ship.SystemStar!.Value, touched!.Value);
        }
        else
            InOrbit(ship);
    }

    // The ship flies out of its system into hyperspace (endInterPlanetary): the system's uninitNpcs (at the
    // Shofixti's, Tanaka or Katana marked lost with his group gone), and the broadcaster's use spent (the
    // ship's own).
    private void LeaveSystem(PlayerShip ship)
    {
        if (Story is { } story)
            SystemGroups?.MarkShofixtiLost(ship.SystemStar!.Value, story);
        ship.UsedBroadcaster = false;
        SystemTransition.Leave(ship.Flight, Systems!.Map.Stars[ship.SystemStar!.Value], ship.Ip!.Facing);
        ship.Ip = null;
        ship.SystemStar = null;
        // Into hyperspace as UQM's flagship is spawned there, not as a loaded game's (starcon.c's loop after
        // ExploreSolarSys; ship.c's ship_preprocess, APPEARING): it spins in from its next frame over
        // hyper_transition's frames for its facing, still, NONSOLID and taking no keys, the star left forgotten
        // meanwhile (hyper_death), and turns solid at rest with DEFY_PHYSICS on the spin's last frame, so it's on
        // the star again (hyper_collision) and a portal at the star's place puts it on that portal rather than
        // taking it through (StepHyperspace). Its fuel counted afresh (LoadHyperspace) in SystemTransition.Leave.
        if (Shapes is { } shapes)
            ship.AppearFrames = AppearingFrames(ship.Flight.Facing, shapes.HyperFlagship.Count) - 1;
        else if (_players.FirstOrDefault(p => p.Ship == ship) is { } leaver)
            AppearsAsLoaded(leaver);   // no sprites to count the spin by (tests): there at once
    }

    // Earth's first moon is the starbase (GenerateSol_generateMoons).
    private bool IsEarthsStarbase(int star, (int Planet, int? Moon)? world) =>
        Systems!.Map.Stars[star].Special == "SOL_DEFINED" && world == (2, 0);

    // A world whose generateOrbital shows a report as a ship comes to it, the ship not put in orbit (Procyon's
    // starbase, StoryWorlds.ArrivalReport; stage 3c item 6): the player's own, as UQM's DoDiscoveryReport there.
    private LanderReport? ArrivalReportAt(int star, (int Planet, int? Moon) world) =>
        Story is null || Systems is null ? null
            : StoryWorlds.ArrivalReport(Systems.Map.Stars[star].Special, new WorldId(star, world.Planet, world.Moon));

    private void ShowArrivalReport(Player player, int star, (int Planet, int? Moon) world)
    {
        if (ArrivalReportAt(star, world) is { } report)
            _reports.Add((player.Id, report));
    }

    /// <summary>
    /// A player touches Earth's starbase (VisitStarBase): before the
    /// alliance, the commander's talk and what follows it; with the Lunar
    /// base aboard, the starbase's opening; and once allied, the starbase's
    /// menu (docked). One opening goes on at a time: while another does, or
    /// without the talks' content, the ship stays in flight (docs/differences.md
    /// row 27); and it waits while another player talks to the commander
    /// from the menu (row 17). Once the game is lost (the flagship's crew run out,
    /// it surrendered to the Ur-Quan, or the Kohr-Ah have destroyed every
    /// race: <see cref="GameLost"/>) no ship
    /// touching it docks or starts a
    /// visit, so no story pause can start before the game over (stage 4a
    /// item 7).
    /// </summary>
    internal void VisitStarbase(Player player)
    {
        if (TalkLibrary is null || Story is null || player.Ship.Visit is not null || player.Ship.Battle is not null
            || player.Ship.Meeting is not null)
            return;   // a player in a battle or a meeting starts no talk (decision 11)
        if (GameLost)
            return;   // the game is lost: no visit (a story pause would hold off the game over)
        if (Pause is not null)
            return;   // the story pause holds every ship (none touches the starbase meanwhile)
        bool opening = Story.Get("STARBASE_AVAILABLE") == 0 || Story.Get("MOONBASE_ON_SHIP") != 0
            || Story.Get("CHMMR_BOMB_STATE") == 2;
        // The bomb's opening is the bomb ship's, the host's flagship (stage 3c item 11, StepBomb): another ship
        // touching the starbase meanwhile stays in flight, as one does while another opening goes on.
        if (Story.Get("CHMMR_BOMB_STATE") == 2 && !player.IsHost && Story.Get("STARBASE_AVAILABLE") != 0)
            return;
        if (opening)
        {
            if (Visit is not null)
                return;
            if (DialogueLocks?.Holder("COMMANDER_CONVERSATION") is { } holder && holder != player.Id)
                return;
            // Nor while another player talks to the Ilwrath, whose ship the
            // opening may bring (row 17; stage 3b-1 item 5).
            if (Story.Get("STARBASE_AVAILABLE") == 0
                && DialogueLocks?.Holder("ILWRATH_CONVERSATION") is { } ilwrath && ilwrath != player.Id)
                return;
        }
        var visit = new StarbaseVisit(this, player, NextRound());
        if (opening)
            _ended.Clear();
        else
            _ended.Remove(player.Id);
        if (visit.Done)
        {
            _ended[player.Id] = (visit, null);
            return;
        }
        player.Ship.Visit = visit;
        if (visit.Opening)
            Visit = visit;
    }

    /// <summary>
    /// The number of a set of replies a talk offers (Talk.RoundSource): one
    /// counter for the whole game, past every round in use, so no two sets
    /// share one (stage 3b-1 item 10, review round 3: a story's talk and a
    /// player's meeting's run side by side, each once counting on from its
    /// own first round).
    /// </summary>
    internal int NewRound() => _lastRound = Math.Max(_lastRound, NextRound()) + 1;

    private int _lastRound;

    // Rounds count on through every visit (StarbaseVisit.FirstRound).
    private int NextRound() =>
        Math.Max(Math.Max(_rounds, Math.Max(_lastRound, Math.Max(Visit?.Round ?? 0, Pause?.Round ?? 0))),
            _players.Select(p => Math.Max(p.Ship.Visit?.Round ?? 0, p.Ship.Meeting?.Round ?? 0)).DefaultIfEmpty(0).Max());

    /// <summary>
    /// The player in a talk chooses a reply from the set offered in
    /// <paramref name="round"/> (each set's number in the game, one counter
    /// for every talk: <see cref="StarbaseVisit.Round"/>, <see cref="Meeting.Round"/>;
    /// null for whatever is offered now). It goes to the story talk if the
    /// player replies in it (the replies passed to them) and the round is
    /// the story's (or none); else to their meeting's talk (stage 3b-1 item
    /// 10); else to a docked player's talk with the commander. False,
    /// changing nothing, if they're in none, it's no reply offered, or it
    /// was for a set already answered. During the host's pause one that
    /// fits now is kept (the player's last for that set), and chosen as the
    /// pause lifts if it still fits (<see cref="SetHostPause"/>); a
    /// meeting's is kept through a story talk's pause too, chosen at the
    /// first frame neither pause holds (<see cref="Step"/>).
    /// </summary>
    public bool ChooseReply(string id, int index, int? round = null)
    {
        if (GameOver || Find(id) is not { Present: true } player)
            return false;
        // The story talk's replier answers it (the replies passed to them,
        // as its starter left, while in their own meeting's talk: they're
        // shown the story's); a reply for their meeting's round goes to it.
        // (Only while the story's talk offers replies: during a time skip there's no talk to answer, and a reply
        // for the player's meeting goes to it, held through the pause, whatever its round.)
        var storyReplied = StoryShown is { Talk: { Ended: false, Replies.Count: > 0 } } s && s.Replier == player ? s : null;
        if (player.Ship.Meeting is { Step: MeetingStep.Talk } meeting && (storyReplied is null || round is int mr && mr != storyReplied.Round))
            return ChooseMeetingReply(meeting, index, round);   // held through any pause (stage 3b-1 item 10)
        TalkSequence? visit = Pause is { } pause ? (pause.Replier == player ? pause : null)
            : Visit is { } story && story.Replier == player ? story
            : !StoryPaused && player.Ship.Visit is { Step: VisitStep.MenuTalk } own ? own
            : null;
        if (visit is null || round is int r && r != visit.Round)
            return false;
        if (HostPaused)
        {
            if (visit.Talk is not { Ended: false } talk || index < 0 || index >= talk.Replies.Count)
                return false;
            _heldReplies.RemoveAll(h => h.Id == id && h.Round == visit.Round);   // the player's last for this set; a meeting's kept
            _heldReplies.Add((id, index, visit.Round));   // chosen as the pause lifts
            return true;
        }
        bool chosen = visit.Choose(index);
        AfterSequence(visit);
        return chosen;
    }

    /// <summary>
    /// The replier of the story talk paged its lines on their screen
    /// (skipped them, a page back or on, the summary): kept with the talk
    /// as it's shown, for everyone watching to follow (decision 7). False,
    /// changing nothing, from anyone else, in an ordinary talk (no one
    /// watches it), for lines other than those shown now
    /// (<paramref name="lines"/>, their <see cref="TalkView.LinesHash"/>:
    /// a reply can replace them in the same round), or past the most
    /// kept (<see cref="TalkView.Takes"/>).
    /// </summary>
    public bool PageTalk(string id, int round, int lines, TalkPage page)
    {
        if (GameOver || StoryShown is not { } visit || visit.Replier.Id != id || round != visit.Round
                || !Enum.IsDefined(page) || TalkView.Of(visit) is not { } view || view.LinesHash != lines)
            return false;
        if (visit.Paging?.Key != view.LinesKey)
            visit.Paging = new TalkPaging(view.LinesKey, new List<TalkPage>());
        if (!TalkView.Takes(page, visit.Paging.Pages.Count))
            return false;
        visit.Paging.Pages.Add(page);
        return true;
    }

    /// <summary>
    /// The replier of a talk that holds its closing lines (a story pause's,
    /// <see cref="StoryPause.HoldsClosing"/>: the Black Ur-Quan's last
    /// talk, stage 3c item 4; every talk of a starbase visit) has gone
    /// through them, for the set of replies <paramref name="round"/> (the
    /// view's): the pause ends at the next frame the host's pause doesn't
    /// hold, and the sequence that took it goes on (the game over); a visit
    /// goes on at once to what follows the talk, as a reply does, or once
    /// the pause holding it (the host's, another player's story) lifts. False, changing nothing, from anyone else,
    /// for another round, with no such lines shown, or said already.
    /// </summary>
    public bool StoryClosingDone(string id, int round)
    {
        if (GameOver || Find(id) is not { Present: true } player)
            return false;
        // The story's, or the player's own from the starbase's menu (heard as another's story came up: kept).
        bool Theirs(TalkSequence? t) => t is { Step: VisitStep.StoryClosing } && t.Replier == player && t.Round == round;
        var talk = Theirs(StoryShown) ? StoryShown! : Theirs(player.Ship.Visit) ? player.Ship.Visit! : null;
        if (talk is null || !talk.LinesHeard())
            return false;
        if (talk is StarbaseVisit visit && !HostPaused && (StoryShown is null || StoryShown == visit))
        {
            visit.GoOn();
            AfterVisit(visit);
        }
        return true;
    }

    /// <summary>What a docked player's request to talk to the commander came to.</summary>
    public enum CommanderTalk
    {
        /// <summary>The talk started.</summary>
        Started,

        /// <summary>Another player is talking to him (decision 8): <see cref="TalkToCommander"/> says who.</summary>
        Busy,

        /// <summary>Not docked at the starbase's menu (or the game is paused for a story).</summary>
        NotAtMenu,

        /// <summary>The host has paused the game (<see cref="HostPaused"/>).</summary>
        Paused,
    }

    /// <summary>
    /// The starbase menu's Talk: a docked player talks to the allied
    /// commander, an ordinary talk, theirs alone, under the dialogue lock
    /// (item 7): while another player talks to him, they're told who
    /// (<paramref name="holder"/>, decision 8).
    /// </summary>
    public CommanderTalk TalkToCommander(string id, out string? holder)
    {
        holder = null;
        if (HostPaused)
            return CommanderTalk.Paused;
        if (StoryPaused || GameOver || Find(id) is not { Present: true, Ship.Visit: { AtMenu: true } visit })
            return CommanderTalk.NotAtMenu;
        if (DialogueLocks is { } locks && !locks.TryTake("COMMANDER_CONVERSATION", id, out holder))
            return CommanderTalk.Busy;
        visit.TalkToCommander();
        AfterVisit(visit);
        return CommanderTalk.Started;
    }

    /// <summary>The starbase menu's Leave: the ship is back in flight by the starbase. False if not docked at the menu.</summary>
    public bool Depart(string id)
    {
        if (StoryPaused || Held || Find(id) is not { Present: true, Ship.Visit: { AtMenu: true } visit } || !visit.Depart())
            return false;
        AfterVisit(visit);
        return true;
    }

    /// <summary>
    /// Outfitting or the shipyard's crew, for a player docked at the
    /// starbase's menu, by UQM's rules (<see cref="Starbase.Outfitting"/>):
    /// false, changing nothing, if refused or not docked. The host's fleet
    /// ships are built, crewed and scrapped only by the host (stage 4b,
    /// decision 3): a guest's are refused.
    /// </summary>
    public bool Outfit(string id, Starbase.OutfitAction action)
    {
        if (StoryPaused || Held || Story is null || Find(id) is not { Present: true, Ship.Visit.AtMenu: true } player)
            return false;
        if (!OutfittingFor(player).Apply(action))
            return false;
        player.Ship.Refit();
        return true;
    }

    // A player's outfitting and shipyard rules: their own ship, and for the host the fleet (stage 4b, decision 3).
    private Starbase.Outfitting OutfittingFor(Player player) =>
        new(new OutfitShip(player.Ship), Story!, player.IsHost ? Fleet : null, FleetRandom, Settings.EscortCaps);

    /// <summary>
    /// A docked player's key on their starbase screen (DoStarBase, DoOutfit,
    /// DoShipyard), run here as their client sends it. <paramref name="gameMenu"/>
    /// is set when the player chose Save/Load (UQM's GameOptions): their
    /// game menu opens (stage 6a item 3; <see cref="Starbase.StarbaseMenu.GameMenus"/>
    /// tells their client), a guest's too, whose Save and Load it refuses.
    /// What the key did; None if not docked or paused.
    /// </summary>
    public Starbase.OutfitOutcome StarbaseKey(string id, Crateris.Core.Systems.MenuKey key, out bool gameMenu)
    {
        gameMenu = false;
        if (StoryPaused || Held || Story is null || Find(id) is not { Present: true, Ship.Visit: { AtMenu: true, Menu: { } m } visit } player)
            return Starbase.OutfitOutcome.None;
        var outcome = Starbase.OutfitOutcome.None;
        m.Noticed(StarbaseShipOf(player));   // what others changed, drawn before the key's own drawing
        switch (m.Screen)
        {
            case Starbase.StarbaseScreen.Menu:
                byte was = m.State;
                if (key is Crateris.Core.Systems.MenuKey.Left or Crateris.Core.Systems.MenuKey.Up)
                    m.State = (byte)(m.State == Starbase.StarbaseMenu.TalkCommander ? Starbase.StarbaseMenu.DepartBase : m.State - 1);
                else if (key is Crateris.Core.Systems.MenuKey.Right or Crateris.Core.Systems.MenuKey.Down)
                    m.State = (byte)(m.State == Starbase.StarbaseMenu.DepartBase ? Starbase.StarbaseMenu.TalkCommander : m.State + 1);
                if (m.State != was)
                    m.Drew(null, new() { new(Starbase.ScreenOpKind.MenuMoved, was, m.State) });   // DrawBaseStateStrings
                else if (key == Crateris.Core.Systems.MenuKey.Select)
                {
                    switch (m.State)
                    {
                        case Starbase.StarbaseMenu.TalkCommander:
                            if (TalkToCommander(id, out var holder) == CommanderTalk.Busy)
                            {
                                m.Busy = holder is null ? "" : Find(holder)?.Name ?? holder;
                                m.Refusals++;   // each time asked: the client says it by the count
                            }
                            else
                            {
                                m.Busy = null;
                                if (visit.At == VisitStep.MenuTalk)
                                    m.Screen = Starbase.StarbaseScreen.Talk;
                            }
                            break;
                        case Starbase.StarbaseMenu.OutfitStarship:
                            m.Outfit = new Starbase.OutfitMenu(new Starbase.Outfitting(new OutfitShip(player.Ship), Story, escortCaps: Settings.EscortCaps),
                                a => Outfit(id, a));
                            m.Screen = Starbase.StarbaseScreen.Outfit;
                            m.Outfit.Open();
                            m.Drew(StarbaseShipOf(player), m.Outfit.TakeOps());
                            break;
                        case Starbase.StarbaseMenu.Shipyard:
                            m.Yard = new Starbase.ShipyardMenu(OutfittingFor(player), a => Outfit(id, a));
                            m.Drew(StarbaseShipOf(player), m.Yard.TakeOps());
                            m.Screen = Starbase.StarbaseScreen.Shipyard;
                            break;
                        default:
                            Depart(id);
                            return Starbase.OutfitOutcome.Left;
                    }
                }
                return outcome;
            case Starbase.StarbaseScreen.Outfit:
                // Save/Load: GameOptions, the player's game menu (stage 6a item 3).
                outcome = m.Outfit!.Key(key);
                m.Drew(StarbaseShipOf(player), m.Outfit.TakeOps());   // with the ship as this key left it
                break;
            case Starbase.StarbaseScreen.Shipyard:
                outcome = m.Yard!.Key(key);
                m.Drew(StarbaseShipOf(player), m.Yard.TakeOps());
                break;
            default:
                return outcome;   // the talk's replies come as their own messages
        }
        gameMenu = outcome == Starbase.OutfitOutcome.SaveLoad;
        if (gameMenu)
            m.GameMenus++;
        if (outcome == Starbase.OutfitOutcome.Refused)
        {
            m.Busy = null;   // what this refusal says, not the commander's
            m.Refusals++;
        }
        else if (outcome == Starbase.OutfitOutcome.Left)
        {
            (m.Outfit, m.Yard, m.Screen) = (null, null, Starbase.StarbaseScreen.Menu);
            m.Opened();   // DoStarBase, not Initialized: the menu drawn afresh
        }
        return outcome;
    }

    /// <summary>
    /// What a docked player's starbase screen has drawn since the last
    /// take, in order, each with the ship as its key left it, to send to
    /// their client (empty: nothing, or not docked).
    /// </summary>
    public List<Starbase.StarbaseDrawing> TakeStarbaseDrawing(string id)
    {
        if (Find(id) is not { Ship.Visit.Menu: { } m } player || Story is null)
            return new();
        // What others changed since: only the story (the prices, the bomb), the hold (the units, the minerals), the
        // fuel (a gift, stage 3b-2 item 3) and the host's fleet change what Noticed draws, so the ship is looked at
        // again only when one has.
        var hold = player.Ship.Hold;
        var stamp = (Story.Version, hold.ResourceUnits, hold.MineralMass, player.Ship.Flight.Fuel, Fleet.Version);
        if (m.NoticedAt != stamp)
        {
            m.Noticed(StarbaseShipOf(player));
            m.NoticedAt = stamp;   // after: drawing what changed clears it
        }
        return m.TakeDrawing(() => StarbaseShipOf(player));
    }

    /// <summary>A docked player's client has no picture of its starbase screen: the next drawing taken draws it afresh.</summary>
    public void RedrawStarbase(string id)
    {
        if (Find(id) is { Ship.Visit.Menu: { } m })
            m.RedrawNext();
    }

    // A player's ship and the prices as the starbase's screens draw them.
    private Starbase.StarbaseShip StarbaseShipOf(Player player)
    {
        var ship = player.Ship;
        var story = Story!;
        bool flagship = ship.Kind == ShipKind.Flagship;
        return new Starbase.StarbaseShip(ship.Modules.ModuleSlots.ToArray(), ship.Modules.DriveSlots.ToArray(),
            ship.Modules.JetSlots.ToArray(), ship.Hold.Crew, ship.Flight.Fuel, ship.Hold.Landers, ship.Hold.ResourceUnits,
            ship.Hold.MineralMass,
            // The flagship's UQM names are the client's to read (null); a guest's captain is the name they joined with.
            ship.Name ?? (flagship ? null : ""), player.CaptainName ?? (flagship ? null : ShipNames.Fit(player.Name)),
            Starbase.Outfitting.BombStateFor(story, ship.Kind),
            (int)(ship.Hold.Upgrades & (LanderUpgrades.BioShield | LanderUpgrades.QuakeShield
                | LanderUpgrades.LightningShield | LanderUpgrades.LavaShield)),
            story.FuelCost, story.CrewCost,
            ShipModules.Names.Select(n => story.Rules.Modules.Contains(n) ? Starbase.Outfitting.CostFor(story, ship.Kind, n) : 0)
                .ToArray(),
            story.Rules.ModuleCostScale,
            // The host's fleet, which every player's hangar and status area show (stage 4b item 10).
            Fleet.Count == 0 ? null
                : Fleet.Ships.Select(s => new Starbase.HangarShip(s.Slot, story.Rules.RaceIndex(s.Race), s.Crew)).ToArray());
    }

    /// <summary>A docked player's starbase screen, as their client is shown it; null if not docked.</summary>
    public Starbase.StarbaseView? StarbaseFor(string id) =>
        Find(id)?.Ship.Visit is { At: VisitStep.Menu or VisitStep.MenuTalk, Menu: { } m } ? m.View() : null;

    /// <summary>
    /// A sequence takes a story pause (stage 3c item 2): a time skip of
    /// <paramref name="days"/> (none for 0), then a story talk with
    /// <paramref name="script"/> (none for null) that <paramref name="starter"/>
    /// answers, shown to everyone (<see cref="StoryPause"/>). When it ends,
    /// <paramref name="then"/> runs. Null, starting nothing, if the game is
    /// over or lost (<see cref="GameLost"/>: the game over to come), or already paused for the story (one at a time: the sequence
    /// tries again later), or without the story. The game's end
    /// (<paramref name="theEnd"/>, the Kohr-Ah's victory: <see cref="StartTheEndIfDue"/>)
    /// starts whatever is shown and the game being lost: it takes over from
    /// the story pause or story visit (which stop where they are, the
    /// pause's <see cref="StoryPause.Then"/> never run), and holds its
    /// closing lines (<see cref="StoryPause.HoldsClosing"/>), as the last
    /// battle's talks do (<paramref name="holdsClosing"/>: the endgame
    /// plan's item 5, whose next screen waits for them). Its talk is where
    /// <paramref name="activity"/> says (<see cref="Talk.Activity"/>), the
    /// default if null.
    /// </summary>
    internal StoryPause? StartStoryPause(Player starter, string what, int days, string? script = null,
        Dictionary<string, int>? own = null, string? race = null, CommIntro? intro = null, Action<StoryPause>? then = null,
        bool theEnd = false, TalkActivity? activity = null, bool holdsClosing = false)
    {
        if (GameOver || Story is null || (!theEnd && (StoryPaused || GameLost)))
            return null;
        // One holding its closing lines has a round of its own (NewRound), which its replier's StoryClosingDone
        // names: two such pauses one after the other, neither offering replies (the last battle's cavalry and pep
        // talk), aren't taken for one another, as they would be sharing the game's rounds so far.
        bool holds = theEnd || holdsClosing;
        var pause = new StoryPause(this, starter, holds ? NewRound() : NextRound(), what, days, script, own, race, intro, activity)
        {
            Then = then, TakesOver = theEnd, HoldsClosing = holds,
        };
        Pause = pause;
        _newPauses.Add(pause);
        // Everyone is shown it: no one's closing lines of an earlier story are still theirs to see.
        _ended.Clear();
        pause.Begin();
        AfterPause(pause);
        return pause;
    }

    private readonly List<StoryPause> _newPauses = new();

    /// <summary>The story pauses taken since last asked, in order (the host's log: each told from its start to its end).</summary>
    internal IReadOnlyList<StoryPause> TakeNewPauses()
    {
        var taken = _newPauses.ToList();
        _newPauses.Clear();
        return taken;
    }

    // What becomes of a talk sequence after a reply.
    private void AfterSequence(TalkSequence sequence)
    {
        switch (sequence)
        {
            case StarbaseVisit v:
                AfterVisit(v);
                break;
            case StoryPause p:
                AfterPause(p);
                break;
        }
    }

    // What becomes of the story pause after it changed: once it's over the
    // game goes on, those who watched its talk see its closing lines, as
    // they were (as a story visit's), and the sequence that took it goes on.
    private void AfterPause(StoryPause p)
    {
        _rounds = Math.Max(_rounds, p.Round);
        if (p != Pause || !p.Done)
            return;   // (the game lost during its days leaves it where it is, no talk and no Then: the end takes over, stage 3c item 4)
        Pause = null;
        if (p.Talked && TalkView.Of(p) is { } closing)
            foreach (var player in _players.Where(q => q.Present))
            {
                _ended[player.Id] = (p, closing with { Step = VisitStep.Done });
                if (!p.HoldsClosing)   // (else they've just been shown, held)
                    _storyClosingUntil[player.Id] = Frame + 1;
            }
        p.Then?.Invoke(p);
    }

    // What becomes of a visit after it changed: an opening that has docked
    // is no longer the story visit (its closing lines go on showing to
    // those who watched it), a talk with the commander that's over lets go
    // of his lock, and a visit that's over leaves its ship.
    private void AfterVisit(StarbaseVisit v)
    {
        try
        {
            AfterVisitChanged(v);
        }
        finally
        {
            ScrapUnmannedFleetShips();   // a visit that ended under the host's shipyard ends its crew editing
        }
    }

    private void AfterVisitChanged(StarbaseVisit v)
    {
        _rounds = Math.Max(_rounds, v.Round);
        // What its ordinary talks did (the allied commander's from the menu:
        // the Arilou's ships), told to the others; a story talk is shown to them.
        foreach (var talk in v.Talks.Where(t => !v.IsStoryTalk(t)))
            TellTalkEffects(v.Replier, talk);
        if (v.At != VisitStep.MenuTalk)
            DialogueLocks?.Release("COMMANDER_CONVERSATION", v.Starter.Id);
        if (v == Visit && v.Step == VisitStep.IlwrathFight && v.Fight is null)
            StartTheFight(v);
        // Whether the starter's ship is in the visit: not once it has gone
        // to the Ilwrath's fight and didn't fight it to the end (AfterTheFight).
        bool aboard = v.Starter.Ship.Visit == v;
        if (v == Visit && !v.Opening)
        {
            Visit = null;
            // Those who watched the story see its closing lines, as they
            // were: not the starter's own talks after it.
            if (!v.Undone && v.WasStory && TalkView.Of(v) is { } closing)
                foreach (var p in _players.Where(p => p.Present && (p != v.Starter || !aboard)))
                {
                    _ended[p.Id] = (v, closing with { Step = VisitStep.Done });
                    if (v.ClosingRound is null)   // (else they've just been shown, held)
                        _storyClosingUntil[p.Id] = Frame + 1;
                }
        }
        // An opening whose starter went away (the replies passed on), or
        // whose ship didn't fight the Ilwrath to the end (wrecked, or gone),
        // ends as it docks, nobody docked (decision 13): a starter back
        // comes back in flight by the starbase.
        if (v.AtMenu && (!v.Starter.Present || !aboard))
            v.Abandon();
        if (v.Done)
        {
            if (aboard)
                v.Starter.Ship.Visit = null;
            if (v.Undone)
            {
                // Nothing to show of a visit taken back (the Ilwrath's closing lines, shown as its fight began, go).
                foreach (var id in _ended.Where(e => e.Value.Visit == v).Select(e => e.Key).ToList())
                    _ended.Remove(id);
            }
            // Once docked, the starter was shown its talks' closing lines on
            // the menu: leaving shows none again.
            else if (aboard)
            {
                _ended[v.Starter.Id] = (v, v.Menu is null ? null
                    : TalkView.Of(v)?.Over());
            }
        }
    }

    /// <summary>
    /// The story to save: as it is, with the bulletins given in a docked
    /// player's talk with the commander kept as given (ByeBye would; a
    /// loaded game has no talk to finish).
    /// </summary>
    internal StoryState.Saved StoryForSave()
    {
        var story = Story!;
        var open = _players.Select(p => p.Ship.Visit)
            .Where(v => v is { Step: VisitStep.MenuTalk, Talk: { Ended: false, Script: Comm.Scripts.StarbaseScript } })
            .Select(v => ((Comm.Scripts.StarbaseScript)v!.Talk!.Script).GivenBulletins)
            .Aggregate(0u, (a, b) => a | b);
        if (open == 0)
            return story.Save();
        var copy = StoryState.Restore(story.Rules, story.Save());
        copy.Set32("STARBASE_BULLETS0", copy.Get32("STARBASE_BULLETS0") | open);
        return copy.Save();
    }

    private readonly Dictionary<string, (TalkSequence Visit, TalkView? Frozen)> _ended = new();
    private int _rounds;
    private bool _wasPaused;

    /// <summary>
    /// The talks a player is shown: the story's (a story visit or a story
    /// pause), to everyone; their own visit; or their last one, over, whose
    /// closing lines they're still shown (a story's to everyone who saw
    /// it). Null if none.
    /// </summary>
    public TalkSequence? VisitOf(string id) =>
        StoryShown is { } story ? story
        : Find(id)?.Ship.Visit is { } v && v.Starter.Id == id ? v
        : _ended.TryGetValue(id, out var e) ? e.Visit : null;

    /// <summary>
    /// The talk a player is shown (<see cref="VisitOf"/>): the closing lines
    /// of one they watched as they were when it ended. Outside a story
    /// talk and a visit, their meeting's talk (stage 3b-1 item 10:
    /// <see cref="TalkView.Of(Meeting?)"/>), its closing lines too while the
    /// meeting waits for them (<see cref="MeetingStep.Closing"/>: the lines
    /// since their last reply, the drone's message whole; item 11).
    /// </summary>
    public TalkView? TalkFor(string id)
    {
        if (StoryShown is null && Find(id)?.Ship is { Visit: null } ship)
        {
            // A story's closing lines just kept for them (_ended) are theirs
            // to see, as a notice, before their meeting's talk again or its
            // closing lines (a reply held through the story ending them): until
            // the world frame after the story's end, so the view sent after
            // the next step has them.
            if (_ended.TryGetValue(id, out var story) && story.Frozen is { } lines
                    && _storyClosingUntil.TryGetValue(id, out long until) && Frame <= until)
                return lines;
            if (ship.Meeting is { Step: MeetingStep.Talk or MeetingStep.Closing, Talk: not null } m)
                return TalkView.Of(m);
        }
        return StoryShown is not null || Find(id)?.Ship.Visit is not null || !_ended.TryGetValue(id, out var e)
            ? TalkView.Of(VisitOf(id))
            : e.Frozen ?? TalkView.Of(e.Visit);
    }

    // The world frame through which a story's closing lines kept for a
    // player (_ended) are shown before their meeting's talk (TalkFor): those
    // not held for their replier, which everyone has seen by then.
    private readonly Dictionary<string, long> _storyClosingUntil = new();

    private void EnterSystem(PlayerShip ship, Star star)
    {
        FollowSystemStory();   // a story changed since the frame began (a start option's, a talk's): its systems
        ship.Entry = null;
        ship.AppearFrames = 0;   // put in a system while spinning into hyperspace (the Chmmr's move, a start option): no more
        // ExploreSolarSys: the hyperspace position becomes the star's, so the
        // ship comes back out on it.
        ship.Flight.PlaceAtUniverse(star.X, star.Y);
        ship.Flight.Stop();
        // InitSolarSys: a fresh entry (ShipFacing 0, InterplanetaryTransition's "not reentering") clears the
        // autopilot (stage 6b item 1). Every way in here is one: flown into the star, or put there by a start option
        // or the Chmmr's move (whose UQM ship, back from orbit, has none).
        ship.Flight.ClearAutopilot();
        ship.SystemStar = star.Number;
        // InterplanetaryTransition: the broadcaster's use spent (the ship's own, stage 3b-2 item 4).
        ship.UsedBroadcaster = false;
        // A system is hyperspace's (stage 3c item 9): off any portal it was on (side 1).
        ship.ArilouSpaceSide = 0;
        ship.Ip = new IpFlight(Systems![star.Number], SystemTransition.Arrive(star),
            ship.Modules.Thrusters, ship.Modules.Jets, Shapes!)
        {
            PetsWorldOpen = PetsWorldOpenNow,
        };
    }

    private static void LeaveOrbit(PlayerShip ship) => ship.Ip!.ReturnFromOrbit();

    /// <summary>
    /// Puts a player straight into orbit around a world, as if they had
    /// flown there (for testing and debugging: --start-orbit). Checks the
    /// world first and changes nothing if it can't be orbited. At a world
    /// whose orbit starts a talk (the Ilwrath homeworld, the Syreen's
    /// starbase: <see cref="WorldTalkAt"/>) the talk starts instead, the
    /// ship by the world in flight, as flying into it does (a world whose
    /// orbit is never entered, the Syreen's starbase, the Slylandro gas
    /// giant, can be given for its talk).
    /// </summary>
    public void PutInOrbit(string id, int star, int planet, int? moon = null)
    {
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        if (Systems is null)
            throw new InvalidOperationException("this world has no systems");
        FollowSystemStory();   // the world as the story makes it now (a start option's story, stage 3c item 11)
        if (!Systems.HasWorld(star, planet, moon))
            throw new ArgumentException($"star {star} has no planet {planet}" + (moon is int m ? $" moon {m}" : ""));
        if (!Systems[star].EnterOrbit(planet, moon, PetsWorldOpenNow()).Entered && !StartsATalk(star, planet, moon)
                && ArrivalReportAt(star, (planet, moon)) is null)
            throw new ArgumentException($"star {star} planet {planet} moon {moon}: that world can't be orbited");

        if (player.Ship.Battle is not null)
            throw new InvalidOperationException($"{id} is in a battle");
        if (player.Ship.Destroyed || GameOver)
            throw new InvalidOperationException(GameOver ? "the game is over" : $"{id}'s ship is a wreck");
        Withdraw(player);
        PlayerShip ship = player.Ship;
        // Put straight there: no entry plays, so no input is held for one.
        EndSpin(player);
        ship.Entry = null;
        ship.InputHeldUntil = -1;
        _inputs[id].Clear();
        if (ship.SystemStar != star)
        {
            if (ship.Ip is not null)
                ship.Ip = null;   // out of the other system, straight into this one
            EnterSystem(ship, Systems.Map.Stars[star]);
        }
        if (ship.Ip!.Orbit is not null)
            LeaveOrbit(ship);
        ship.Ip.PlaceInOrbit(planet, moon);
        if (WorldTalkAt(star, planet, moon) is { } talkWorld)
        {
            // A world's talk starts as if the ship had flown into it, the
            // ship by the world (stage 3b-1 item 7).
            ship.Ip.ReturnFromOrbit();
            SyncSystemPlayers();   // the system's draw made, the ship just come in
            MeetAtWorld(player, star, (planet, moon), talkWorld);
        }
        else if (!ship.Ip.OrbitData!.Entered)
        {
            ship.Ip.ReturnFromOrbit();   // a world never entered whose talk doesn't start now: by it, as flying into it
            ShowArrivalReport(player, star, (planet, moon));
        }
        else
            InOrbit(ship);
    }

    /// <summary>
    /// A ship has gone into orbit (or a game is loaded with it there): what
    /// the world's generator does as the orbit begins (generateOrbital's
    /// story, past its talks): a rainbow world marked found, a shattered
    /// world seen (<see cref="StoryWorlds.Orbited"/>), and the ship's own
    /// place in the world's lander report (<see cref="StoryWorlds.Discovery"/>;
    /// stage 3c item 5, the plan's question 10).
    /// </summary>
    internal void InOrbit(PlayerShip ship)
    {
        ship.Discovery = null;
        if (Story is not { } story || Systems is null || ship.OrbitedWorld is not { } world)
            return;
        StoryWorlds.Orbited(Systems.Map, world, story);
        ship.Discovery = StoryWorlds.Discovery(Systems.Map.Stars[world.Star].Special, world, story,
            Planets.RetrieveMask(world, ScanType.Energy), field => story.Rules.Devices.ValueOf(ship.Hold.Devices, field));
    }

    // Whether one of the worlds whose orbit starts a talk is this one (asked without its side effects).
    private bool StartsATalk(int star, int planet, int? moon) =>
        Systems!.Map.Stars[star].Special is { } special
        && WorldTalkTable.Any(w => w.Special == special && w.Planet == planet && w.Moon == moon && WorldScript(w) is not null);

    /// <summary>
    /// Sends a present player's lander down at a landing site
    /// (DispatchLander), in planetside map units: checks the world and the
    /// ship as DoScan does, then takes the fuel, the lander leaves with its
    /// crew and comes down on the world's surface, made now if no other
    /// lander is there, with the nodes not yet taken and the world's hazards.
    /// It starts with the next surface frame. Returns why not, changing
    /// nothing, if it can't go (a request can come after the ship has left
    /// orbit, or while its lander is down, or while the ship is in a meeting
    /// it hasn't returned from or in a battle, as Fwiffo's talk and battle
    /// keep it in orbit: stage 3c item 7; a ship that left his battle early,
    /// others fighting on, is back in orbit and can land).
    /// </summary>
    public DispatchRefusal Dispatch(string id, int siteX, int siteY)
    {
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        if (siteX < 0 || siteX >= PlanetsideMap.Width || siteY < 0 || siteY >= PlanetsideMap.Height)
            throw new ArgumentOutOfRangeException(nameof(siteX), $"the landing site ({siteX}, {siteY}) is off the map");
        PlayerShip ship = player.Ship;
        if (HostPaused)
            return DispatchRefusal.HostPaused;
        if (StoryPaused)
            return DispatchRefusal.StoryPause;
        if (GameOver || !player.Present || ship.Orbit is not { Entered: true } orbit || ship.Entry is not null)
            return DispatchRefusal.NotInOrbit;
        // Fwiffo's talk and battle keep the ship in orbit (stage 3c item 7): no lander while it's in them. One
        // that left his battle early (Returned) is back in orbit, its meeting waiting only for the others' end.
        if (ship.Battle is not null || ship.Meeting is { Returned: false })
            return DispatchRefusal.InTalk;
        if (ship.Lander is not null || ship.Hold.LanderOut is not null)
            return DispatchRefusal.LanderOut;
        var refusal = Landing.Check(orbit, ship);
        if (refusal != DispatchRefusal.None)
            return refusal;
        if (Systems is null)
            throw new InvalidOperationException("this world has no systems");
        var world = ship.OrbitedWorld!.Value;
        var surface = SurfaceOf(world) ?? NewSurface(world, orbit);
        ship.Flight.Fuel -= Landing.FuelNeeded(orbit.Report!);
        ship.Hold.LanderLeaves();
        var lander = surface.Land(ship.Hold, siteX, siteY, flown: true);
        ship.Lander = lander;
        _landerPlayers[lander] = player;
        return DispatchRefusal.None;
    }

    /// <summary>A player has read their lander's report (put away): the lander it holds goes up (<see cref="Lander.Reading"/>).</summary>
    public void ReportRead(string id) => Find(id)?.Ship.Lander?.ReportRead();

    // A world's surface as a first lander finds it: its nodes not yet
    // taken (GeneratePlanetSide), its creatures, its hazards; its own
    // TFB_Random, seeded from the frame and the world, so no two landings
    // are alike (UQM's runs on from the program's start).
    private PlanetsideSurface NewSurface(WorldId world, OrbitData orbit)
    {
        var nodes = orbit.Nodes ?? throw new InvalidOperationException($"{world} has no surface to land on");
        var minerals = Planets.Remaining(world, ScanType.Mineral, nodes.Minerals)
            .Select(n => new SurfaceMineral(n.Node, n.Info.X, n.Info.Y, n.Info.Type, n.Info.Density));
        var life = Planets.Remaining(world, ScanType.Biological, nodes.Life)
            .Select(n => new SurfaceCreature(n.Node, n.Info.X, n.Info.Y, n.Info.Type));
        string? special = Systems!.Map.Stars[world.Star].Special;
        var energy = StoryWorlds.EnergySheet(special, world, Story, Planets.RetrieveMask(world, ScanType.Energy)) is { } sheet
                && !StoryWorlds.EnergyHidden(special, world, Story!)
            ? Planets.Remaining(world, ScanType.Energy, nodes.Energy).Select(n => new SurfaceEnergy(n.Node, n.Info.X, n.Info.Y, sheet))
            : null;
        uint seed = unchecked((uint)(Frame * 1_000_003 + world.Star * 7919 + world.Planet * 131 + (world.Moon ?? -1)));
        PlanetsideSurface? surface = null;
        surface = new PlanetsideSurface(new TfbRandom(seed), minerals, Systems!.Generator.Types.ElementCategory,
            Shapes, life, Systems.Lifeforms ?? throw new InvalidOperationException("the systems were loaded without their lifeforms"),
            HazardChances.For(orbit.Report!), energy,
            (lander, node) => PickupEnergy(special, world, surface!, lander, node),
            (lander, node) => PickupCreature(special, world, surface!, lander, node));
        _surfaces.Add((world, surface));
        return surface;
    }

    // A lander touched an energy node: the world's story decides
    // (StoryWorlds.PickupEnergy), by its ship's place in the world's report.
    // What it did is made so whether the node is taken or stays (review round
    // 1): a node that stays can show a report, with a take-off or without
    // (stage 3c item 6's ruins, wreck and vault).
    private bool PickupEnergy(string? special, WorldId world, PlanetsideSurface surface, Lander lander, int node)
    {
        if (Story is not { } story || !_landerPlayers.TryGetValue(lander, out var finder) || lander.Seized)
            return false;   // a lander held while its crew are lost (Fwiffo's) touches nothing new meanwhile
        var found = new Finder(PlaceIn(finder.Ship, world), field => PlayerTalkShip.DeviceOf(this, finder, field),
            Planets.RetrieveMask(world, ScanType.Energy));
        bool taken = StoryEnergyPickup(special, world, story, found, node);
        if (found.CrewLoss is { } loss)
        {
            // Fwiffo (stage 3c item 7): the lander's crew lost first, the rest after (GameWorld.Fwiffo.cs).
            PickupFwiffo(finder, world, surface, lander, loss);
            return false;
        }
        Found(finder, world, surface, lander, found);
        return taken;
    }

    /// <summary>A story world's pickupEnergy, as <see cref="StoryWorlds.PickupEnergy"/> has it.</summary>
    internal delegate bool EnergyPickup(string? special, WorldId world, StoryState story, Finder finder, int node);

    /// <summary>
    /// The story worlds' pickupEnergy (<see cref="StoryWorlds.PickupEnergy"/>);
    /// tests give a stand-in node that stays, as stage 3c item 6's will.
    /// </summary>
    internal EnergyPickup StoryEnergyPickup { get; set; } = StoryWorlds.PickupEnergy;

    // A lander (or its bolt) took a creature: a story world's may be a pickup
    // (StoryWorlds.PickupCreature: Zex's Beauty).
    private void PickupCreature(string? special, WorldId world, PlanetsideSurface surface, Lander lander, int node)
    {
        if (Story is not { } story || !_landerPlayers.TryGetValue(lander, out var finder))
            return;
        var found = new Finder(PlaceIn(finder.Ship, world));
        StoryWorlds.PickupCreature(special, world, story, found, node);
        Found(finder, world, surface, lander, found);
    }

    // A ship's place in the report of a world it orbits (null if it orbits another, or the text is gone).
    private static ReportPlace? PlaceIn(PlayerShip ship, WorldId world) =>
        ship.Discovery is { } place && place.World == world && ship.OrbitedWorld == world ? place : null;

    // What a story world's pickup did, made so (the stage 3c plan's question
    // 10): the ship's place in the report moved on; the devices given to the
    // finder's ship, or taken from it (the vault's shuttle); the ruins visited
    // marked (the Androsynth's, the node staying); a report with a take-off to
    // its player and word of it to the other landers there, which stay (stage
    // 3, decision 9); the group's story (the Androsynth's chapters) to its
    // player and word of it to every other player in the game, the other
    // landers there too; any other without a take-off, to the finder alone.
    private void Found(Player finder, WorldId world, PlanetsideSurface surface, Lander lander, Finder found)
    {
        if (finder.Ship.OrbitedWorld == world)
            finder.Ship.Discovery = found.Place;
        foreach (string field in found.Devices)
            GiveFound(finder, field);
        foreach (string field in found.Taken)
            PlayerTalkShip.SetDeviceOf(this, finder, field, 0);
        foreach (int bit in found.Visited)
            Planets.SetRetrieved(world, ScanType.Energy, bit);
        if (found.Takeoff)
            lander.Takeoff(found.Report);
        else if (found.Report is { } shown)
            lander.Shown(shown);
        if (found.Report is not { } report)
            return;
        _reports.Add((finder.Id, report));
        if (!found.Takeoff && !found.ToEveryone)
            return;
        var word = report with { FoundBy = finder.Id };
        var told = new HashSet<Player> { finder };
        foreach (var other in surface.Landers.Where(l => l != lander))
        {
            other.Told(word);
            if (_landerPlayers.TryGetValue(other, out var player) && told.Add(player))
                _reports.Add((player.Id, word));
        }
        if (found.ToEveryone)
            foreach (var player in _players.Where(p => p.InWorld && told.Add(p)))
                _reports.Add((player.Id, word));
    }

    /// <summary>
    /// A device a story world's pickup gives (stage 3c item 5; the plan's
    /// question 5): the finder's ship's. Unless a ship or a leaver's
    /// container in the game holds one of its field already (only a
    /// set-up can make that: --start-devices puts a device aboard without
    /// its world's story field, so its node is still there): then nobody
    /// is given a second, the device being one of a kind.
    /// </summary>
    private void GiveFound(Player finder, string field)
    {
        if (HeldInGame(field))
            return;
        PlayerTalkShip.SetDeviceOf(this, finder, field, 1);
    }

    /// <summary>
    /// Whether a ship (but <paramref name="except"/>'s, if given) or a
    /// leaver's container in the game holds a device of a field held by
    /// ships: a device being one of a kind (the stage 3c plan's question 5),
    /// none is given while one is (item 5's reading (n) for pickups, item
    /// 10's review round 2 for the talks' gifts).
    /// </summary>
    internal bool HeldInGame(string field, Player? except = null)
    {
        var devices = Story!.Rules.Devices;
        return _players.Any(p => p != except && devices.ValueOf(p.Ship.Hold.Devices, field) != 0)
               || _containers.Any(c => devices.ValueOf(c.Devices, field) != 0);
    }

    private readonly List<(string PlayerId, LanderReport Report)> _reports = new();

    // The energy nodes the story has taken from a world, sent as taken so
    // the scan follows the story (StoryWorlds.EnergyHidden): all of them.
    private uint StoryHidden(WorldId world) =>
        Story is { } story && Systems is not null
        && StoryWorlds.EnergyHidden(Systems.Map.Stars[world.Star].Special, world, story) ? uint.MaxValue : 0;

    /// <summary>
    /// A player gives another resource units and Melnorme credits,
    /// anywhere, minerals and bio data within a solar system, the minerals
    /// up to the receiver's room (stage 3a, item 9), fuel to a player
    /// close by (<see cref="Gift.CloseBy"/>: within a screen in hyperspace,
    /// or in the same system) in whole units up to the room in the receiver's
    /// tanks (the stage 3b-2 plan's item 3; audit finding F63), and a device their ship holds to a player
    /// close by, by fuel's rule (stage 3c item 5; question 5), unless the
    /// receiver holds one of its kind or either is in a talk. Both must be in the game; not while the
    /// game waits for a story talk or is over, nor to or from a ship in a
    /// battle, a wreck, or the bomb ship held by the starbase while its
    /// visit waits (<see cref="BombShipHeld"/>, stage 3c item 11). A player in a talk (a meeting's, the starbase's
    /// menu talk) can be given anything but a device: a Melnorme trader topped up with
    /// credits, a stranded player with fuel. Given, the gift goes on the
    /// list the receivers are told of (<see cref="TakeGifts"/>).
    /// </summary>
    public TradeRefusal Give(Gift gift)
    {
        if (GameOver)
            return TradeRefusal.GameOver;
        if (HostPaused)
            return TradeRefusal.HostPaused;
        if (StoryPaused)
            return TradeRefusal.Paused;
        // A player on the Talking Pet's journey is out of the world (stage 3c item 10): nothing to or from them.
        if (gift.From == gift.To || Find(gift.From) is not { InWorld: true } giver || Find(gift.To) is not { InWorld: true } taker)
            return TradeRefusal.NoOne;
        // A save during a battle keeps the hold as it joined (decision 14): nothing in or out meanwhile.
        if (giver.Ship.Battle is not null || taker.Ship.Battle is not null)
            return TradeRefusal.InBattle;
        // A wreck has no one aboard to give or take anything (item 7); it keeps its hold for its revival.
        if (giver.Ship.Destroyed || taker.Ship.Destroyed)
            return TradeRefusal.Wrecked;
        // The bomb ship held by the starbase while its visit waits is in the Chmmr's hands (stage 3c item 11).
        if (BombShipHeld(giver) || BombShipHeld(taker))
            return TradeRefusal.BombShipHeld;
        // The opening's starter's hold can be taken back (StarbaseVisit.Undo,
        // and a save is of it as before): no gifts to or from them meanwhile,
        // unless their part of it is settled (they left the Ilwrath's fight).
        // In the fight, they're in its battle (destroyed or not, till it
        // ends), refused as such above; outside it, the opening's talks
        // pause the game.
        if (Visit is { Opening: true, StarterSettled: false } opening
                && (opening.Starter.Id == gift.From || opening.Starter.Id == gift.To))
            return TradeRefusal.Paused;
        bool device = gift.Device != Gift.NoDevice;
        if (gift.Minerals.Count != ShipHold.Categories || gift.Minerals.Any(m => m < 0) || gift.BioData < 0
                || (gift.ResourceUnits == 0 && gift.Credits == 0 && gift.Fuel == 0 && !gift.Cargo && !device)
                || (device && Story?.Rules.Devices.IsHeld(gift.Device) != true)
                // Fuel in whole units, as the giving screen gives it: the outfitting rounds a ship's fuel to the
                // nearest unit as it opens, so hundredths passed between players (who then dock, in or out of a visit)
                // would be rounded up on both and make fuel from nothing; with whole units each ship's fraction is its
                // own flight's, rounded as UQM rounds it (audit finding F63).
                || gift.Fuel % Hyperspace.Fuel.Scale != 0)
            return TradeRefusal.Nothing;
        var from = giver.Ship.Hold;
        var to = taker.Ship.Hold;
        if (from.ResourceUnits < gift.ResourceUnits || from.Credits < gift.Credits || from.BioData < gift.BioData
                || FuelAboard(giver.Ship) < gift.Fuel || gift.Minerals.Where((m, i) => from.Minerals[i] < m).Any()
                || (device && !from.Devices.Contains(gift.Device)))
            return TradeRefusal.NotEnough;
        if (gift.Cargo && (giver.Ship.SystemStar is not int star || taker.Ship.SystemStar != star))
            return TradeRefusal.NotHere;
        if (gift.Fuel != 0 && !CloseBy(giver, taker))
            return TradeRefusal.TooFar;
        // A device goes by fuel's rule (stage 3c item 5, question 5); one of a kind the receiver holds (the Ultron's states) can't.
        if (device && !CloseBy(giver, taker))
            return TradeRefusal.DeviceTooFar;
        // A talk reads the devices aboard, and may have offered its replies by them (Tanaka's "females" with the
        // Maidens aboard): none goes to or from a ship in one (stage 3c item 5, review round 1).
        if (device && (InTalk(giver) || InTalk(taker)))
            return TradeRefusal.InTalk;
        if (device && Story!.Rules.Devices.ValueOf(to.Devices, Story.Rules.Devices.All[gift.Device].Field!) != 0)
            return TradeRefusal.HasOne;
        // The Melnorme's strip offered to the receiver may take the storage bays the minerals would need.
        if (gift.Minerals.Any(m => m != 0)
            && taker.Ship.Meeting?.Talk is { Ended: false, Script: Comm.Scripts.MelnormeScript { StripOffered: true } })
            return TradeRefusal.StripOffered;
        if (gift.Minerals.Sum(m => (long)m) > to.RoomForCargo)
            return TradeRefusal.NoRoom;
        if (gift.Fuel > TankRoom(taker.Ship))
            return TradeRefusal.NoTankRoom;
        // Past what a hold keeps (the bio data's int as well: audit finding F54, which play can't reach).
        if ((ulong)to.ResourceUnits + gift.ResourceUnits > uint.MaxValue || (ulong)to.Credits + gift.Credits > uint.MaxValue
                || (long)to.BioData + gift.BioData > int.MaxValue)
            return TradeRefusal.TooMuch;
        from.ResourceUnits -= gift.ResourceUnits;
        to.ResourceUnits += gift.ResourceUnits;
        from.Credits -= gift.Credits;
        to.Credits += gift.Credits;
        from.MoveCargo(gift.Minerals, gift.BioData, -1);
        to.MoveCargo(gift.Minerals, gift.BioData, +1);
        MoveFuel(giver.Ship, -(long)gift.Fuel);
        MoveFuel(taker.Ship, gift.Fuel);
        if (device)
        {
            from.RemoveDevice(gift.Device);
            to.AddDevice(gift.Device);
        }
        _gifts.Add(gift);
        return TradeRefusal.None;
    }

    // In a talk, or about to be: a meeting at its encounter screen, talk or closing lines, a visit's talk, the
    // commander's talk from the starbase's menu.
    private static bool InTalk(Player p) =>
        p.Ship.Activity == Activity.Talk || p.Ship.Visit is { Talk: { Ended: false } };

    /// <summary>
    /// Whether fuel can go between two players' ships (<see cref="Gift.CloseBy"/>):
    /// in the same system, or both in hyperspace within a screen of each
    /// other, where their ships are (in a meeting there, where it met the
    /// group), as the snapshot gives them, so the giving screen agrees.
    /// </summary>
    internal static bool CloseBy(Player a, Player b) =>
        Gift.CloseBy(a.Ship.SystemStar, a.Ship.Flight.UniverseX, a.Ship.Flight.UniverseY,
            b.Ship.SystemStar, b.Ship.Flight.UniverseX, b.Ship.Flight.UniverseY, a.Ship.InQuasiSpace, b.Ship.InQuasiSpace);

    /// <summary>
    /// The fuel aboard a ship (1/100 units), what it can give and what the
    /// snapshot sends: its flight's, but while it spins into a group it met,
    /// the spin's if less, as the spin burns fuel as it drifts and its fuel
    /// becomes the flight's at its end (<see cref="HyperFlight.TakePlaceOf"/>;
    /// a gift goes into both, <see cref="MoveFuel"/>). A spin into a star is
    /// the encounters' copy, dropped at its end: the flight's fuel stays the
    /// ship's then.
    /// </summary>
    internal static uint FuelAboard(PlayerShip ship) =>
        SpinsIntoGroup(ship) ? Math.Min(ship.Flight.Fuel, ship.Spin!.Fuel) : ship.Flight.Fuel;

    // Whether the ship spins into a group it met, its spin's flight to become its own.
    private static bool SpinsIntoGroup(PlayerShip ship) => ship.Meeting is { Step: MeetingStep.Spin } && ship.Spin is not null;

    /// <summary>
    /// The fuel a ship's tanks have room for (1/100 units), as a gift fills
    /// them: by the fuel aboard (<see cref="FuelAboard"/>), so while it
    /// spins into a group, by the spin's, which its fuel will be; the
    /// giving screen takes it from the snapshot's fuel, the same.
    /// </summary>
    internal static uint TankRoom(PlayerShip ship) =>
        ship.Flight.FuelCapacity > FuelAboard(ship) ? ship.Flight.FuelCapacity - FuelAboard(ship) : 0;

    // Fuel in or out of a ship's tanks (a gift): its flight's, and the spin's
    // into a group it met while it spins, whose fuel becomes the flight's at
    // its end (HyperFlight.TakePlaceOf, at the spin's end or the meeting
    // abandoned), so the gift stays. Give checked it against FuelAboard and
    // TankRoom, so the spin goes neither below empty nor past the tanks
    // (checked: a gift that would is a bug, not to be clamped), nor the
    // flight below empty. While it spins into a group, the room is the
    // spin's, and the flight, which hasn't burnt the drift's fuel, takes the
    // gift only up to its capacity: a save meanwhile (of the flight, where
    // it met the group) stays within the tanks, and the flight keeps at
    // least the spin's fuel (min(F + g, cap) >= s + g, as F >= s and
    // s + g <= cap). A spin into a star (the encounters' copy, dropped at
    // its end) is kept in step as far as it goes: it may have burnt more
    // than the flight has.
    private static void MoveFuel(PlayerShip ship, long delta)
    {
        bool group = SpinsIntoGroup(ship);
        ship.Flight.Fuel = group && delta > 0
            ? (uint)Math.Min(ship.Flight.Fuel + delta, ship.Flight.FuelCapacity)
            : checked((uint)(ship.Flight.Fuel + delta));
        if (ship.Spin is not { } spin)
            return;
        if (group)
            spin.Fuel = checked((uint)(spin.Fuel + delta));
        else
            spin.Fuel = (uint)Math.Clamp(spin.Fuel + delta, 0, uint.MaxValue);
    }

    private readonly List<Gift> _gifts = new();

    /// <summary>The gifts given since the last call, to tell their receivers.</summary>
    public List<Gift> TakeGifts()
    {
        var all = _gifts.ToList();
        _gifts.Clear();
        return all;
    }

    /// <summary>
    /// The lander reports to show since the last call, each to its player
    /// (DoDiscoveryReport): the finder's, and the word other landers there
    /// got (decision 9).
    /// </summary>
    public List<(string PlayerId, LanderReport Report)> TakeReports()
    {
        var all = _reports.ToList();
        _reports.Clear();
        return all;
    }

    /// <summary>
    /// A present player drops a unit of an element category overboard (the
    /// Manifest's cargo display); false, changing nothing, if there's none
    /// or no such category, or the ship is in a battle, a meeting (its talk
    /// or encounter screen: audit finding F55), docked, or a wreck.
    /// </summary>
    public bool DiscardCargo(string id, int category) =>
        !StoryPaused && !Held && Find(id) is { InWorld: true, Ship: { Visit: null, Battle: null, Meeting: null, Destroyed: false } } player
        && player.Ship.Hold.Discard(category);

    // A player's ship as outfitting sees it.
    private sealed class OutfitShip : Starbase.IOutfitShip
    {
        private readonly PlayerShip _ship;

        public OutfitShip(PlayerShip ship) => _ship = ship;

        public ShipKind Kind => _ship.Kind;

        public ShipModules Modules => _ship.Modules;

        public int Crew
        {
            get => _ship.Hold.Crew;
            set => _ship.Hold.SetCrew(value);
        }

        public uint Fuel
        {
            get => _ship.Flight.Fuel;
            set => _ship.Flight.Fuel = value;
        }

        public int Landers
        {
            get => _ship.Hold.Landers;
            set => _ship.Hold.SetLanders(value);
        }

        public uint ResourceUnits
        {
            get => _ship.Hold.ResourceUnits;
            set => _ship.Hold.ResourceUnits = value;
        }

        public int MineralMass => _ship.Hold.MineralMass;
    }

    /// <summary>
    /// Renames a player's ship or captain, or both (UQM's NameCaptainOrShip,
    /// from the in-game Settings): each cut to UQM's 15 bytes; null leaves it
    /// as it is. Docked at outfitting or the shipyard, the status area's
    /// name is drawn again (DrawNameString's normal state), and at
    /// outfitting the ship's name over the space window (onNamingDone).
    /// False if there's no such player, the game is over, or under the
    /// host's pause (but for the solo host's menu hold, <paramref name="evenHeldForMenu"/>).
    /// </summary>
    public bool Rename(string id, string? shipName, string? captainName, bool evenHeldForMenu = false)
    {
        if (GameOver || HostPaused && !evenHeldForMenu || Find(id) is not { } player)
            return false;
        if (shipName is not null)
            player.Ship.Name = ShipNames.Fit(shipName);
        if (captainName is not null)
            player.CaptainName = ShipNames.Fit(captainName);
        if (player.Ship.Visit is { Menu: { Screen: Starbase.StarbaseScreen.Outfit or Starbase.StarbaseScreen.Shipyard } menu })
        {
            menu.Noticed(StarbaseShipOf(player));
            var ops = new List<Starbase.ScreenOp>();
            if (captainName is not null)
                ops.Add(new(Starbase.ScreenOpKind.CaptainsName));
            if (shipName is not null)
                ops.Add(new(Starbase.ScreenOpKind.FlagshipName, Starbase.ScreenOp.InStatusArea));
            if (menu.Outfit is { } outfit)
            {
                outfit.Renamed();
                ops.AddRange(outfit.TakeOps());
            }
            menu.Drew(StarbaseShipOf(player), ops);
        }
        return true;
    }

    public WorldSnapshot Snapshot()
    {
        // A ship on the Talking Pet's journey, its fade done, is gone from every screen (the owner's decision of
        // 2026-11-29, stage 3c item 10): not in the snapshot, whoever it's sent to (its own player is shown its log).
        var present = _players.Where(p => p.Present && !p.Ship.Away).ToList();
        // The ships in space: the present players', and every wreck, an away player's too (stage 4a item 7).
        // At most the codec's ships (Net.SnapshotCodec.MostShips): every
        // present player's, and away players' wrecks up to the rest (those
        // of players who never come back would otherwise grow without end).
        int awayWrecks = Net.SnapshotCodec.MostShips - present.Count;
        var ships = _players.Where(p => present.Contains(p) || p.Ship.Wreck && awayWrecks-- > 0).Select(p =>
        {
            var f = p.Ship.Flight;
            var ip = p.Ship.Ip;
            var (vx, vy) = f.Velocity.Current();
            var (ivx, ivy) = ip?.Velocity.Current() ?? ((short)0, (short)0);
            return new ShipSnapshot(p.Id, p.Name, p.IsHost, p.Ship.Kind, f.LogX, f.LogY, f.UniverseX, f.UniverseY,
                f.Facing, vx, vy, FuelAboard(p.Ship), f.FuelCapacity,
                ip is null ? (f.Status & HyperFlight.StatusThrust) != 0 : ip.Orbit is null && ip.Thrusting,
                p.UndockPending, p.Ship.Activity, p.Ship.SystemStar, ip?.InnerPlanet,
                ip?.Location.X ?? 0, ip?.Location.Y ?? 0, ip?.Screen.X ?? 0, ip?.Screen.Y ?? 0,
                ip?.Facing ?? 0, ip?.ZoomRadius ?? 0, ip?.Orbit?.Planet, ip?.Orbit?.Moon, ivx, ivy, f.ViewX, f.ViewY,
                p.Ship.Entry is { } e && e.PlayingAt(Frame) ? e : null, p.Ship.Hold.Snapshot(),
                p.Ship.Name, p.CaptainName, p.Ship.Modules.Save(), p.Ship.Wreck, p.IsHost ? Fleet.Snapshot() : null,
                p.Ship.ArilouSpaceSide, p.Ship.Portal?.Shown ?? 0, p.Ship.Portal?.X ?? 0, p.Ship.Portal?.Y ?? 0,
                f.Autopilot);
        }).ToList();

        // Worlds being orbited, with what has been taken from them, so an
        // orbiting player's scan shows what's left right now.
        var orbited = present
            .Where(p => p.Ship.Ip?.Orbit is not null)
            .Select(p => new WorldId(p.Ship.SystemStar!.Value, p.Ship.Ip!.Orbit!.Value.Planet, p.Ship.Ip.Orbit.Value.Moon))
            .Distinct()
            .Select(w => new OrbitedWorldSnapshot(w.Star, w.Planet, w.Moon,
                Planets.RetrieveMask(w, ScanType.Mineral), Planets.RetrieveMask(w, ScanType.Energy) | StoryHidden(w),
                Planets.RetrieveMask(w, ScanType.Biological)))
            .ToList();

        _landerSounds.RemoveAll(s => Frame - s.Sound.Frame >= BattleSoundFrame.RepeatFrames);
        var surfaces = _surfaces.Select(s => new SurfaceSnapshot(s.World.Star, s.World.Planet, s.World.Moon,
                s.Surface.Landers.Select(l => LanderSnapshot.Of(_landerPlayers[l].Id, l)).ToList(),
                s.Surface.Elements.Where(e => e.Kind != SurfaceElementKind.Mineral).Select(SurfaceElementSnapshot.Of).ToList(),
                s.Surface.Taken.Where(t => t.Scan == ScanType.Mineral).Select(t => t.Node).Distinct().ToList(),
                _landerSounds.Count == 0 ? null : _landerSounds.Where(l => l.World == s.World).Select(l => l.Sound).ToList()))
            .ToList();
        // Made again when the story changed, or is another story state altogether.
        if (Story is { } story && (_storySnapshot is null || _storyVersion != story.Version || !ReferenceEquals(_storyOf, story)))
        {
            _storySnapshot = StorySnapshot.Of(story);
            _storyVersion = story.Version;
            _storyOf = story;
        }
        // Each player's known spheres (co-op rule 12; none for a player with none tracked), made again when one changed
        // (a new player's copy too).
        if (Story is { } st
            && (_spheresSnapshot is null || _spheresVersion != st.SpheresVersion || !ReferenceEquals(_spheresOf, st)))
        {
            _spheresSnapshot = _players.Select(p => SpheresOf(st, p.Id)).Where(s => s.Known.Count > 0).ToList();
            _spheresVersion = st.SpheresVersion;
            _spheresOf = st;
        }
        return new WorldSnapshot(Frame, Clock.Year, Clock.Month, Clock.Day, ships, orbited, surfaces,
            Story is null ? null : _storySnapshot, StoryShown?.Replier.Id, HostPaused,
            _battles.Select(BattleSnapshotOf).ToList(),
            _battles.Select(b => new BattleMarkerSnapshot(b.Id, b.Place.Star, b.Place.InnerPlanet, b.Place.X, b.Place.Y, b.EnemyShip.Id))
                .ToList(),
            GroupsSnapshot(present), ContainersSnapshot(), Story is null ? null : _spheresSnapshot);
    }

    // A player's known spheres as the snapshot carries them: the races tracked in their copy.
    private static PlayerSpheres SpheresOf(StoryState story, string id)
    {
        var known = story.KnownSpheres(id);
        return new PlayerSpheres(id, Enumerable.Range(0, known.Count).Where(i => known[i].Tracked)
            .Select(i => new RaceSphere(i, known[i].Strength, known[i].X, known[i].Y)));
    }
}
