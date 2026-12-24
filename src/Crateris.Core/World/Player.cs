// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

public enum ShipKind
{
    Flagship,
    Escort,
}

/// <summary>What a player is doing (each runs on the host at its own frame rate).</summary>
public enum Activity
{
    /// <summary>Flying in hyperspace, 24 frames a second.</summary>
    Hyperspace,
    /// <summary>Flying in a system's outer view, 30 frames a second.</summary>
    OuterSystem,
    /// <summary>Flying in a planet's inner system, 30 frames a second.</summary>
    InnerSystem,
    /// <summary>In orbit around a planet or moon; the ship doesn't move.</summary>
    Orbit,
    /// <summary>In orbit, with its lander on the world's surface, 35 frames a second.</summary>
    Planetside,
    /// <summary>
    /// In a talk (or between the talks of a visit, as time passes), or at a
    /// meeting's encounter screen: the ship waits where it touched the world
    /// in its system, or where it met the group (in its system, or in
    /// hyperspace where its spin into the group took it).
    /// </summary>
    Talk,
    /// <summary>Docked at the allied starbase, at its menu (outfitting and the shipyard are the player's own screens there).</summary>
    Starbase,
    /// <summary>
    /// In a battle (stage 4a item 6), 24 frames a second: fighting, running
    /// away, or, its ship destroyed, watching it to its end. The ship waits
    /// stopped where it joined, in hyperspace or its system (the battle's
    /// marker), and is back there when it leaves.
    /// </summary>
    Battle,
}

/// <summary>A player's ship. The host flies the flagship; guests captain escorts.</summary>
public sealed class PlayerShip
{
    public ShipKind Kind { get; }
    public ShipLoadout Loadout { get; }

    /// <summary>Crew, landers, minerals and bio data aboard, and the lander's upgrades.</summary>
    public ShipHold Hold { get; }

    /// <summary>
    /// The ship's name (ShipName), or null for the flagship's UQM name
    /// (<see cref="ShipNames"/>). An escort's is set when it's made.
    /// </summary>
    public string? Name { get; internal set; }

    /// <summary>
    /// Flight in hyperspace. While in a system it keeps the hyperspace
    /// position the ship returns to: the star's (ExploreSolarSys).
    /// </summary>
    public HyperFlight Flight { get; }

    /// <summary>The star (map number) whose system the ship is in, or null in hyperspace.</summary>
    public int? SystemStar { get; internal set; }

    /// <summary>Flight inside that system, or null in hyperspace.</summary>
    public IpFlight? Ip { get; internal set; }

    /// <summary>
    /// While the ship's entry into a star plays (<see cref="StarEntry"/>):
    /// where and how it touched the star. Its system flight waits until
    /// the entry is over. Not saved: a game loaded mid-entry starts in the
    /// system.
    /// </summary>
    public StarEntryState? Entry { get; internal set; }

    /// <summary>
    /// While its own entry into a star plays (not one it follows), or while
    /// it spins into a group it met in hyperspace (<see cref="Meeting"/>'s
    /// spin): the ship's hyperspace flight as the spin moves it
    /// (<see cref="StarEntry.Spin"/>). UQM's flagship is in hyperspace until
    /// the spin's last frame, so for the encounters the ship still is: it
    /// rolls, is flown at from here, and can't be touched
    /// (docs/differences.md rows 24 and 69). Not saved.
    /// </summary>
    internal HyperFlight? Spin { get; set; }

    /// <summary>
    /// The last world frame whose input is ignored after an entry into a
    /// star: input for frames up to the entry's end plus the input delay
    /// was read while the entry was still playing on its player's screen.
    /// </summary>
    public long InputHeldUntil { get; internal set; } = -1;

    /// <summary>In orbit: the world's report, scan seeds and nodes (from <see cref="IpFlight.OrbitData"/>).</summary>
    public OrbitData? Orbit => Ip?.OrbitData;

    /// <summary>The world orbited, or null when not in orbit.</summary>
    public WorldId? OrbitedWorld => Ip?.Orbit is { } o ? new WorldId(SystemStar!.Value, o.Planet, o.Moon) : null;

    /// <summary>The ship's lander on the orbited world's surface, while it's there (not saved: a save keeps it in orbit).</summary>
    public Planetside.Lander? Lander { get; internal set; }

    /// <summary>
    /// The ship's place in the lander report of the world it orbits
    /// (UQM's DiscoveryString, stage 3c item 5): made as it goes into orbit
    /// (<see cref="Story.StoryWorlds.Discovery"/>), moved on or dropped as
    /// its landers' reports are shown, and read only while the ship orbits
    /// that world. Not saved: a game loaded in orbit makes it afresh, as
    /// UQM's generateOrbital does.
    /// </summary>
    public Story.ReportPlace? Discovery { get; internal set; }

    /// <summary>
    /// The visit to Earth's starbase this ship is on, while it's on one (not
    /// saved): not during the Ilwrath's fight, which its starter's ship
    /// fights in flight, nor after it unless that ship fought it to the end.
    /// </summary>
    public StarbaseVisit? Visit { get; internal set; }

    /// <summary>
    /// The group this ship is meeting, while the meeting goes on (stage 3b-1
    /// item 5; not saved, as talks and battles aren't): its spin into a
    /// group in hyperspace, the encounter screen, the talk (the ship waits
    /// where it met the group: <see cref="Activity.Talk"/>), the battle.
    /// </summary>
    public Meeting? Meeting { get; internal set; }

    /// <summary>
    /// Hyperspace frames left of the ship's spin back in after a meeting, a
    /// QuasiSpace crossing or leaving a system (hyper_transition, as Battle
    /// starts hyperspace again without a loaded game): it doesn't move,
    /// steer or touch anything meanwhile, though it's in hyperspace for the
    /// encounters. Not saved (a ship loaded comes back as a loaded game's);
    /// kept while its player is away.
    /// </summary>
    internal int AppearFrames { get; set; }

    /// <summary>
    /// ARILOU_SPACE_SIDE, this ship's own (StoryState.NotShared): whether
    /// it's in hyperspace (0, or 1 while on a portal it came out of) or
    /// QuasiSpace (3, or 2 on its portal), which the Arilou's talk reads
    /// (the stage 3b-2 plan's item 1: a meeting's talk is given its
    /// answerer's) and every place check compares (stage 3c item 9: a
    /// ship in QuasiSpace has no star, as one in hyperspace, and its flight
    /// is in QuasiSpace's coordinates). Its flight burns no fuel there
    /// (<see cref="HyperFlight.Quasi"/>, kept in step). Saved.
    /// </summary>
    public int ArilouSpaceSide
    {
        get => _arilouSpaceSide;
        internal set
        {
            _arilouSpaceSide = value;
            Flight.Quasi = value > 1;
        }
    }

    private int _arilouSpaceSide;

    /// <summary>In QuasiSpace (ARILOU_SPACE_SIDE 2 or 3: inQuasiSpace, as in hyperspace no star).</summary>
    public bool InQuasiSpace => ArilouSpaceSide > 1;

    /// <summary>
    /// The portal this ship's spawner opened (stage 3c item 9, question 7:
    /// PORTAL_COUNTER and its place made the user's), while it's open, or
    /// null. Saved while its user hasn't gone through.
    /// </summary>
    public SpawnedPortal? Portal { get; internal set; }

    /// <summary>
    /// The portals' elements as the last frame's SeedUniverse made them
    /// round this ship (<see cref="PortalElement"/>), and those of the frame
    /// before, whose deaths come first in this frame (arilou_space_death).
    /// Not saved: made afresh each frame.
    /// </summary>
    internal List<PortalElement> PortalElements { get; set; } = new();

    internal List<PortalElement> PortalElementsBefore { get; set; } = new();

    /// <summary>
    /// The ship's element DEFY_PHYSICS (and APPEARING) for its next
    /// hyperspace frame, as a loaded game's ship appears (CHECK_LOAD's first
    /// frame; a rejoining player's, a new escort's, one a start option puts
    /// somewhere): a portal it's on puts it on that portal (ARILOU_SPACE_SIDE
    /// 1 or 2) rather than taking it through, and a star it's on is the star
    /// it's on, not entered. Spent on that frame whatever the ship does in
    /// it. (A ship spinning in, <see cref="AppearFrames"/>, has DEFY_PHYSICS
    /// on its spin's last frame instead.)
    /// </summary>
    internal bool DefyPhysics { get; set; }

    /// <summary>
    /// MELNORME_RESCUE_REFUSED: whether this player refused the Melnorme's
    /// rescue last time (each player's own: the stage 3b-2 plan's question
    /// 7), which their next rescue asks after. Saved.
    /// </summary>
    public int MelnormeRescueRefused { get; internal set; }

    /// <summary>MELNORME_RESCUE_COUNT: how many times the Melnorme have rescued this player, as their lines count it (0 to 7; each player's own).</summary>
    public int MelnormeRescueCount { get; internal set; }

    /// <summary>
    /// USED_BROADCASTER: this player used the broadcaster since their last
    /// roll in hyperspace (each player's own, the stage 3b-2 plan's
    /// scope): their next roll brings the Melnorme at 100%, and spends it, as
    /// entering or leaving a system does. The device is stage 3c's;
    /// <c>--start-state USED_BROADCASTER=1</c> sets the host's. Saved.
    /// </summary>
    public bool UsedBroadcaster { get; internal set; }

    /// <summary>
    /// PLAYER_HYPNOTIZED: the Talking Pet has hypnotised this ship's captain
    /// (each ship's own, the stage 3c plan's question 10; stage 3c item 10):
    /// set as the Pet's talk ends with its compulsion, read by this ship's
    /// talks (the Ur-Quan's hypnosis branch) and by genpet.c's code after
    /// the Pet's talk (the ship's journey to the Ur-Quan, <see cref="Journey"/>),
    /// cleared by this ship's Ur-Quan talk. While it's set and the ship
    /// is free in hyperspace, the Ur-Quan's group is made beside it and meets
    /// it (<c>GameWorld.StepHypnosis</c>). <c>--start-state
    /// PLAYER_HYPNOTIZED=1</c> sets the host's. Saved.
    /// </summary>
    public bool Hypnotized { get; internal set; }

    /// <summary>
    /// The hypnotised ship's journey to the Ur-Quan while it's on it (the
    /// owner's decision of 2026-11-29, stage 3c item 10), else null: from
    /// the Pet's talk's end, its player's fade, then 5 game days gone from
    /// every other player's screens. From its start the ship is out of the
    /// world (<see cref="Player.InWorld"/>): it doesn't fly, meet, fight,
    /// give or take; once its fade is done it's in no system and isn't in
    /// the snapshot. Saved, its fade done.
    /// </summary>
    public HypnosisJourney? Journey { get; internal set; }

    /// <summary>
    /// A new guest's escort aboard the hypnotised host's flagship (the
    /// owner's decision of 2026-11-29, stage 3c item 10): a guest joining
    /// for the first time while the host's ship is on its journey to the
    /// Ur-Quan rides along, out of the world and unseen, shown the host's
    /// captain's log, and undocks beside the host as the host comes out at
    /// the Ur-Quan. Saved.
    /// </summary>
    public bool Aboard { get; internal set; }

    /// <summary>
    /// Gone from every other player's screens (not in the snapshot): on its
    /// journey with its fade done, or a new guest's escort waiting aboard
    /// the hypnotised host's flagship.
    /// </summary>
    public bool Away => Journey is { Faded: true } || Aboard;

    /// <summary>The battle this ship is in, fighting or watching (not saved: decision 14).</summary>
    public WorldBattle? Battle { get; internal set; }

    /// <summary>
    /// Destroyed in a battle: its crew ran out. While the battle goes on
    /// its player watches it (<see cref="Battle"/> still set); once it's
    /// over the ship is a wreck at the battle's place (stage 4a item 7,
    /// decision 7) with no crew, which doesn't fly, land, talk, join
    /// battles, give or take gifts or drop cargo, and keeps its cargo, fuel
    /// and modules until a friend revives it (<see cref="GameWorld.Revive"/>).
    /// Saved as a wreck (<see cref="HostSave"/>), as is a ship
    /// destroyed in a battle still running. Its activity is its flight's
    /// (the snapshot says it's a wreck, <see cref="ShipSnapshot.Wrecked"/>).
    /// The flagship destroyed is the game over (<see cref="GameWorld.GameOver"/>).
    /// Its autopilot goes with its crew (stage 6b item 1, reading (fu)): a
    /// revived wreck waits where it is, not flying off on its old course.
    /// </summary>
    public bool Destroyed
    {
        get => _destroyed;
        internal set
        {
            _destroyed = value;
            if (value)
                Flight.ClearAutopilot();
        }
    }

    private bool _destroyed;

    /// <summary>
    /// Where the ship stopped at a wreck, for its player to choose what to
    /// do there, until it's well clear of the place (GameWorld.Places.cs;
    /// not saved), or null.
    /// </summary>
    internal PlaceStop? Place { get; set; }

    /// <summary>
    /// A wreck (stage 4a item 7): destroyed in a battle that's over. Never
    /// the flagship, whose loss is the game over.
    /// </summary>
    public bool Wreck => Destroyed && Battle is null && Kind != ShipKind.Flagship;

    public Activity Activity => Battle is not null ? Activity.Battle : Visit is { AtMenu: true } ? Activity.Starbase
        : Visit is not null || Meeting is { Step: MeetingStep.Encounter or MeetingStep.Talk or MeetingStep.Closing } ? Activity.Talk : Ip switch
    {
        null => Activity.Hyperspace,
        { Orbit: not null } when Lander is not null => Activity.Planetside,
        { Orbit: not null } => Activity.Orbit,
        { InnerPlanet: not null } => Activity.InnerSystem,
        _ => Activity.OuterSystem,
    };

    /// <summary>
    /// The ship's slots (sis.h's drive, jet and module slots), which
    /// outfitting changes: its drive, its crew, storage and fuel capacities
    /// follow them.
    /// </summary>
    public ShipModules Modules { get; }

    /// <param name="modules">Its slots; the loadout's (<see cref="ShipModules.FromLoadout"/>) if not given.</param>
    public PlayerShip(ShipKind kind, ShipLoadout loadout, ShipModules? modules = null)
    {
        Kind = kind;
        Loadout = loadout;
        // A flagship's gun is UQM's own, in its slots, not its loadout's.
        if (kind == ShipKind.Flagship && loadout.Guns != 0)
            throw new ArgumentException($"a flagship's gun is UQM's own, not {loadout.Guns} of its loadout's");
        Modules = modules ?? ShipModules.FromLoadout(kind, loadout);
        // A flagship holds crew in its crew pods only, as UQM's does (its
        // battle description counts nothing else, SisLoadout.From).
        if (kind == ShipKind.Flagship && Modules.KitCrew != 0)
            throw new ArgumentException($"a flagship holds crew in crew pods only, not {Modules.KitCrew} beside them");
        Hold = new ShipHold(loadout, Modules);
        Flight = new HyperFlight(ShipDrive.ForHyperspace(Modules.Thrusters, Modules.Jets), Modules.FuelCapacity)
        {
            Fuel = loadout.Fuel,
        };
    }

    /// <summary>The slots changed (outfitting): the drive in hyperspace and in a system, and the capacities, follow.</summary>
    internal void Refit()
    {
        Flight.Drive = ShipDrive.ForHyperspace(Modules.Thrusters, Modules.Jets);
        Flight.FuelCapacity = Modules.FuelCapacity;
        Ip?.Refit(Modules.Thrusters, Modules.Jets);
        Hold.Refitted();
    }
}

/// <summary>
/// A player in the host's game, kept in the host's save while away.
/// The id is stable per player (the client keeps it), so a returning
/// player gets their own ship back.
/// </summary>
public sealed class Player
{
    public string Id { get; }
    public string Name { get; set; }
    public bool IsHost { get; }
    public PlayerShip Ship { get; }

    /// <summary>
    /// Connected and flying. Absent players' ships wait in the save, not in
    /// space, but for a wreck, which stays in space (stage 4a item 7).
    /// </summary>
    public bool Present { get; set; }

    /// <summary>
    /// Present and in the world: not on the Talking Pet's journey to the
    /// Ur-Quan (<see cref="PlayerShip.Journey"/>; the owner's decision of
    /// 2026-11-29). A player on it is connected and shown their log, the
    /// story pauses and the game over, but meets, fights, gives, takes and
    /// is near nothing, and isn't told the world's notices, as one away isn't.
    /// So is a new guest waiting aboard the hypnotised host's flagship
    /// (<see cref="PlayerShip.Aboard"/>).
    /// </summary>
    public bool InWorld => Present && Ship.Journey is null && !Ship.Aboard;

    /// <summary>
    /// The captain's name (CommanderName), or null for the default: the
    /// flagship's UQM name, a guest's the name they join with (<see cref="ShipNames"/>).
    /// </summary>
    public string? CaptainName { get; internal set; }

    /// <summary>Set on a guest's first join until their client has shown the undocking scene.</summary>
    public bool UndockPending { get; set; }

    public Player(string id, string name, bool isHost, PlayerShip ship)
    {
        Id = id;
        Name = name;
        IsHost = isHost;
        Ship = ship;
    }
}

/// <summary>
/// What a ship spins into (stage 3c item 9): a hyperspace star (its
/// system), and in QuasiSpace's crossings (ARILOU_SPACE_TRANSITION and
/// InterplanetaryTransition's QuasiSpace half) a vortex out to hyperspace,
/// the Arilou's homeworld (their talk), a portal into QuasiSpace (the
/// Arilou's or a spawner's) or QuasiSpace's portal out to hyperspace.
/// </summary>
public enum EntryKind : byte
{
    Star,
    Vortex,
    ArilouHome,
    IntoQuasiSpace,
    OutOfQuasiSpace,
}

/// <summary>
/// A ship's contact with a star, as the entry starts from it: the world
/// frame of the contact, the ship's hyperspace position and its place in
/// its view then (so its sprite was at LogX + ViewX - CenterX), its
/// facing, the star, and how many frames the entry plays after the contact
/// frame (<see cref="StarEntry.Animate"/>'s steps). The system's flight
/// starts on the frame after the last. An escort that joined during its
/// host's entry has the host's, <paramref name="Following"/> the host: it
/// waits with it and arrives with it, but rides in with the flagship rather
/// than being drawn entering itself. Since stage 3c item 9 also a spin into
/// a QuasiSpace crossing (<see cref="Kind"/>): the star's number is then a
/// QuasiSpace star's (a vortex, the homeworld) or -1 (a portal), and
/// <see cref="ToX"/>, <see cref="ToY"/> where it spins to, in universe
/// units of its space.
/// </summary>
public sealed record StarEntryState(long ContactFrame, int LogX, int LogY, short ViewX, short ViewY, int Facing,
    int Star, int Steps, string? Following = null, EntryKind Kind = EntryKind.Star, short ToX = 0, short ToY = 0)
{
    /// <summary>Where the ship's sprite was at contact, in hyperspace logical units.</summary>
    public (long X, long Y) Sprite => HyperFlight.SpriteAt(LogX, LogY, ViewX, ViewY);

    /// <summary>A crossing in or out of QuasiSpace, or within it, rather than an entry into a star's system.</summary>
    public bool Crossing => Kind != EntryKind.Star;

    /// <summary>Whether the spin plays in QuasiSpace (out through a vortex or into the Arilou's homeworld, or out through QuasiSpace's portal).</summary>
    public bool InQuasiSpace => Kind is EntryKind.Vortex or EntryKind.ArilouHome or EntryKind.OutOfQuasiSpace;

    /// <summary>Where the spin goes, in logical units: the star's place, or the crossing's.</summary>
    public (long X, long Y) Target(StarMap map) => Kind == EntryKind.Star
        ? (Uqm.Units.UniverseToLogX(map.Stars[Star].X), Uqm.Units.UniverseToLogY(map.Stars[Star].Y))
        : (Uqm.Units.UniverseToLogX(ToX), Uqm.Units.UniverseToLogY(ToY));

    /// <summary>Whether the entry is still playing at a world frame (the contact frame and the steps after it).</summary>
    public bool PlayingAt(long frame) => frame >= ContactFrame && frame <= ContactFrame + Steps;
}

/// <summary>
/// A portal a ship's spawner opened in hyperspace (stage 3c item 9,
/// question 7): devices.c's PORTAL_COUNTER, each ship's own (1 as it
/// opens, up a frame to 10, SeedUniverse) and its place (SeedUniverse's
/// portal_pt: where the ship was, universe units). Anyone who reaches it
/// goes through while it's open; its user can't enter a star meanwhile
/// until they have; it closes <see cref="GameSettings.PortalCloseSeconds"/>
/// after they have (<see cref="ClosingFrames"/>), or at once as they leave the
/// game or their ship is lost.
/// </summary>
public sealed class SpawnedPortal
{
    public SpawnedPortal(short x, short y, int counter = 1)
    {
        X = x;
        Y = y;
        Counter = counter;
        Shown = counter;
    }

    public short X { get; }

    public short Y { get; }

    /// <summary>PORTAL_COUNTER: 1 as it opens, then up a frame to <see cref="Open"/>.</summary>
    public int Counter { get; internal set; }

    /// <summary>The counter's last value (SeedUniverse's 10): wide open.</summary>
    public const int Open = 10;

    /// <summary>
    /// Once its user has gone through, the world frames left before it
    /// closes, counted down only in frames the world runs (not during the
    /// host's pause or a story pause); null before.
    /// </summary>
    public int? ClosingFrames { get; internal set; }

    /// <summary>
    /// The counter its elements were last made with (SeedUniverse's, before
    /// it goes up): what clients draw (<see cref="ShipSnapshot.PortalCounter"/>).
    /// </summary>
    public int Shown { get; internal set; }

    /// <summary>Its frame of the hyperspace stars' sheet as its elements were last made (<see cref="Shown"/>'s), as clients draw it: ((PORTAL_COUNTER - 1) &gt;&gt; 1) + 18.</summary>
    public int ShownFrame => ((Shown - 1) >> 1) + PortalElement.HyperspaceFirstFrame;
}

/// <summary>
/// A portal's element round one ship, as SeedUniverse makes it each frame
/// (stage 3c item 9): where (universe units of the ship's space), its frame
/// of the stars' sheet (hyperspace's, or QuasiSpace's in QuasiSpace),
/// whether it has arilou_space_death (made while the ship was on a portal,
/// ARILOU_SPACE_SIDE 1 or 2: then it's touched with its own image, else
/// with one pixel), whose spawner's it is (null for the Arilou's) and
/// whether the ship touched it in its frame (DEFY_PHYSICS | COLLISION).
/// </summary>
internal sealed class PortalElement
{
    /// <summary>SD.Index's 18 in hyperspace: the portals' frames follow the stars' 18 there.</summary>
    public const int HyperspaceFirstFrame = 18;

    public PortalElement(short x, short y, int frame, bool death, string? owner)
    {
        X = x;
        Y = y;
        Frame = frame;
        Death = death;
        Owner = owner;
    }

    public short X { get; }
    public short Y { get; }
    public int Frame { get; }
    public bool Death { get; }
    public string? Owner { get; }
    public bool Collided { get; set; }
}
