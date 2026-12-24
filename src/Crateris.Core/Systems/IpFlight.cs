// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (planets/solarsys.c and ipdisp.c),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Uqm;

namespace Crateris.Core.Systems;

/// <summary>What happened in an interplanetary frame.</summary>
public enum IpEvent
{
    None = 0,
    Zoom = 1,
    EnteredInnerSystem = 2,
    LeftInnerSystem = 3,
    EnteredOrbit = 4,
    LeftSystem = 5,
}

/// <summary>
/// Everything needed to put an <see cref="IpFlight"/> back as it was (host
/// save). Screen images, moons and the zoom box are derived from these.
/// </summary>
public sealed record IpFlightState(
    int Facing, int[] Velocity, int LocationX, int LocationY, int ScreenX, int ScreenY,
    int ZoomRadius, int SunLocationX, int SunLocationY, int? InnerPlanet, int WaitIntersect,
    int TurnCounter, int ThrustCounter, int? OrbitPlanet, int? OrbitMoon);

/// <summary>
/// One ship flying inside a star system (UQM's interplanetary flight), at
/// 30 frames a second: the outer system with its zoom levels, a planet's
/// inner system with its moons, and touching a world to enter orbit.
/// Follows IP_frame in solarsys.c: controls, then CheckShipLocation, then
/// the flagship moves (flag_ship_preprocess).
/// </summary>
public sealed class IpFlight
{
    public const int FrameRate = 30;    // ONE_SECOND / IP_FRAME_RATE
    private const int ThrustIncrement = 8;   // IP_SHIP_THRUST_INCREMENT
    private const int TurnWaitBase = 17;     // IP_SHIP_TURN_WAIT
    private const int TurnDecrement = 2;     // IP_SHIP_TURN_DECREMENT
    private const int ThrustWait = 1;
    private const int InnerEntryDistance = WorldTypes.MinMoonRadius
        + (WorldTypes.MaxMoons - 1) * WorldTypes.MoonDelta + WorldTypes.MoonDelta / 4;
    private const ushort AllCollisionsOff = 0xFFFF;
    private const int CenterX = SystemLayout.CenterX;
    private const int CenterY = SystemLayout.CenterY;

    private readonly ContactShapes _shapes;
    private readonly IpPoint[] _planetImage;
    private readonly IntersectFrame[] _planetFrame;
    private IpPoint[] _moonImage = Array.Empty<IpPoint>();
    private IntersectFrame[] _moonFrame = Array.Empty<IntersectFrame>();
    private IntersectFrame? _innerPlanetFrame;
    private IpRect _scaleRect;

    public SolarSystem System { get; }

    /// <summary>Facing 0..15, 0 up, clockwise (the ShipStamp frame). Set by tests (a ship turned before it leaves).</summary>
    public ushort Facing { get; internal set; }

    public Velocity Velocity;

    /// <summary>The ship's place in the system (ip_location): outer system units, or inner system units while in an inner system.</summary>
    public IpPoint Location { get; private set; }

    /// <summary>The ship on the screen (ShipStamp.origin).</summary>
    public IpPoint Screen { get; private set; }

    /// <summary>The outer view's zoom (SunDesc[0].radius).</summary>
    public short ZoomRadius { get; private set; }

    /// <summary>In an inner system: where the planet is in the outer system (SunDesc[0].location).</summary>
    public IpPoint SunLocation { get; private set; }

    /// <summary>The planet whose inner system the ship is in, or null in the outer system.</summary>
    public int? InnerPlanet { get; private set; }

    /// <summary>The inner system's moons (empty in the outer system).</summary>
    public IReadOnlyList<WorldDesc> Moons { get; private set; } = Array.Empty<WorldDesc>();

    /// <summary>The world being touched, so it isn't entered again until the ship clears it (WaitIntersect).</summary>
    public ushort WaitIntersect { get; private set; }

    public byte TurnCounter { get; private set; }
    public byte ThrustCounter { get; private set; }
    public byte MaxSpeed { get; private set; }
    public byte TurnWait { get; private set; }

    /// <summary>
    /// ESCAPE_COUNTER: frames of flight left in which the ship can't touch
    /// anything (<see cref="EscapeFrames"/> after a battle, and from the
    /// start of the Ilwrath's talk, as BuildBattle sets it before a talk with
    /// a ship in a system). Each of the ship's own, where UQM's is the game's
    /// (stage 3, decision 11). Not saved: a game loaded has none.
    /// </summary>
    public byte EscapeCounter { get; internal set; }

    /// <summary>The escape counter BuildBattle sets in a system (110).</summary>
    public const byte EscapeFrames = 110;

    /// <summary>
    /// Whether the ship's element is new (spawn_flag_ship's APPEARING): its
    /// first frame after arriving, coming back from orbit, a meeting or a
    /// battle, or being loaded. That frame its controls and its place are
    /// checked, but it doesn't move and its escape counter doesn't run
    /// down (flag_ship_preprocess isn't run for an element appearing).
    /// </summary>
    public bool Appearing { get; private set; }

    /// <summary>The view the ship is in: 0 the outer system, or 1 + the planet whose inner system it's in (getFlagshipLocation).</summary>
    public byte View => InnerPlanet is int p ? (byte)(p + 1) : (byte)0;

    // The view the ship's element was in last (its sys_loc): a frame that
    // changes the view leaves the ship untouchable by the groups.
    private byte _elementView;

    /// <summary>
    /// The ship as the system's groups saw it in the last frame (its
    /// element): on the screen from <see cref="ContactFrom"/> to
    /// <see cref="ContactTo"/>, facing <see cref="ContactFacing"/>, and
    /// whether it can touch them (<see cref="ContactSolid"/>: not in its
    /// escape counter's frames nor on the frame its view changed).
    /// </summary>
    public IpPoint ContactFrom { get; private set; }

    public IpPoint ContactTo { get; private set; }

    public int ContactFacing { get; private set; }

    public bool ContactSolid { get; private set; }

    /// <summary>Whether the last frame was the ship's element's first (<see cref="Appearing"/>).</summary>
    public bool ContactAppearing { get; private set; }

    /// <summary>The ship's thrusters and jets changed (outfitting): its top speed and turning.</summary>
    public void Refit(int thrusters, int jets)
    {
        MaxSpeed = (byte)((thrusters + 5) * ThrustIncrement);
        TurnWait = (byte)(TurnWaitBase - TurnDecrement * jets);
    }

    /// <summary>After <see cref="IpEvent.EnteredOrbit"/>: the world orbited (moon null for the planet itself).</summary>
    public (int Planet, int? Moon)? Orbit
    {
        get => _orbit;
        private set
        {
            _orbit = value;
            _orbitData = null;
        }
    }

    /// <summary>
    /// What entering orbit gives for that world: report, scan seeds and
    /// nodes, or <see cref="OrbitData.Entered"/> false for a world where UQM
    /// starts a conversation instead. Null when not in orbit.
    /// </summary>
    public OrbitData? OrbitData =>
        _orbit is { } o ? (_orbitData ??= System.EnterOrbit(o.Planet, o.Moon, PetsWorldOpen?.Invoke() ?? false)) : null;

    /// <summary>
    /// Whether the story lets the Umgah's world be orbited now
    /// (<see cref="Surface.EnterOrbit"/>'s petsWorldOpen), asked as the
    /// orbit's data is made: the game's story (stage 3c item 10); none, a
    /// new game's (never).
    /// </summary>
    internal Func<bool>? PetsWorldOpen { get; set; }

    private (int Planet, int? Moon)? _orbit;
    private OrbitData? _orbitData;

    /// <summary>Where planets are on the screen in the outer view.</summary>
    public IReadOnlyList<IpPoint> PlanetScreen => _planetImage;

    /// <summary>Where moons are on the screen in the inner view.</summary>
    public IReadOnlyList<IpPoint> MoonScreen => _moonImage;

    /// <summary>Arrives from hyperspace (InitSolarSys).</summary>
    public IpFlight(SolarSystem system, SystemArrival arrival, int thrusters, int jets, ContactShapes shapes)
        : this(system, thrusters, jets, shapes)
    {
        Facing = arrival.Facing;
        Screen = arrival.ScreenPosition;
        Location = arrival.Location;

        CheckZoomLevel();
        ValidateOrbits();
        CheckIntersect();   // ResetSolarSys
        Appear();
    }

    private IpFlight(SolarSystem system, int thrusters, int jets, ContactShapes shapes)
    {
        System = system;
        _shapes = shapes;
        _planetImage = new IpPoint[system.Planets.Count];
        _planetFrame = new IntersectFrame[system.Planets.Count];
        MaxSpeed = (byte)((thrusters + 5) * ThrustIncrement);
        TurnWait = (byte)(TurnWaitBase - TurnDecrement * jets);
    }

    /// <summary>The state to save (see <see cref="Restore"/>).</summary>
    public IpFlightState Save() => new(
        Facing, Velocity.ToArray(), Location.X, Location.Y, Screen.X, Screen.Y, ZoomRadius,
        SunLocation.X, SunLocation.Y, InnerPlanet, WaitIntersect, TurnCounter, ThrustCounter,
        Orbit?.Planet, Orbit?.Moon);

    /// <summary>Puts a flight back as it was saved. Throws InvalidDataException if the state can't be.</summary>
    public static IpFlight Restore(SolarSystem system, IpFlightState s, int thrusters, int jets, ContactShapes shapes)
    {
        static void Require(bool ok, string what)
        {
            if (!ok)
                throw new InvalidDataException($"system flight: {what}");
        }

        Require(s.Facing is >= 0 and < 16, "facing");
        Require(IsZoom(s.ZoomRadius), "zoom radius");
        Require(s.InnerPlanet is null || (uint)s.InnerPlanet < (uint)system.Planets.Count, "inner planet");
        Require(s.OrbitPlanet is null || s.OrbitPlanet == s.InnerPlanet, "orbit outside its inner system");
        if (s.OrbitPlanet is int op && s.OrbitMoon is int om)
            Require((uint)om < system.Planets[op].NumPlanets, "orbit moon");
        Require(s.OrbitPlanet is not null || s.OrbitMoon is null, "orbit moon without a planet");
        // What's kept in UQM's types, each within it (audit finding F60): not cut down to another place. (An orbit
        // of a world with no planet data, a starbase's, is the docked ship's: kept.)
        Require(s.Velocity is not null, "velocity");
        static bool Coord(int v) => v is >= short.MinValue and <= short.MaxValue;
        Require(Coord(s.LocationX) && Coord(s.LocationY) && Coord(s.ScreenX) && Coord(s.ScreenY)
            && Coord(s.SunLocationX) && Coord(s.SunLocationY), "a place out of COORD's range");
        Require(s.WaitIntersect is >= 0 and <= ushort.MaxValue && s.TurnCounter is >= 0 and <= byte.MaxValue
            && s.ThrustCounter is >= 0 and <= byte.MaxValue, "a counter out of range");

        var f = new IpFlight(system, thrusters, jets, shapes)
        {
            Facing = (ushort)s.Facing,
            Velocity = Velocity.FromArray(s.Velocity!),   // checked above
            Location = new IpPoint((short)s.LocationX, (short)s.LocationY),
            Screen = new IpPoint((short)s.ScreenX, (short)s.ScreenY),
            ZoomRadius = (short)s.ZoomRadius,
            SunLocation = new IpPoint((short)s.SunLocationX, (short)s.SunLocationY),
            WaitIntersect = (ushort)s.WaitIntersect,
            TurnCounter = (byte)s.TurnCounter,
            ThrustCounter = (byte)s.ThrustCounter,
        };
        f._scaleRect = ScaleRect(f.ZoomRadius);
        f.ValidateOrbits();
        if (s.InnerPlanet is int p)
        {
            f.InnerPlanet = p;
            f.Moons = system.Moons(p);
            f.ValidateInnerOrbits();
        }
        if (s.OrbitPlanet is int orbitPlanet)
            f.Orbit = (orbitPlanet, s.OrbitMoon);
        f.Appear();
        return f;
    }

    /// <summary>
    /// A second ship at this one's place, at rest and not in orbit: a guest
    /// undocking from the host in a system. It keeps this ship's contact,
    /// so it doesn't drop into the world the host is touching.
    /// </summary>
    public IpFlight JoinAt(int thrusters, int jets)
    {
        var joined = Restore(System, AtRest(Save()), thrusters, jets, _shapes);
        joined.PetsWorldOpen = PetsWorldOpen;
        return joined;
    }

    /// <summary>
    /// A flight's state at rest where it is, out of orbit: what a ship put
    /// at another's place takes (<see cref="JoinAt"/>; a wreck at its
    /// battle's place, stage 4a item 7).
    /// </summary>
    public static IpFlightState AtRest(IpFlightState s) => s with
    {
        Velocity = new Velocity().ToArray(), OrbitPlanet = null, OrbitMoon = null, TurnCounter = 0, ThrustCounter = 0,
    };

    /// <summary>Comes to a stop where it is (a player leaving the game).</summary>
    public void Stop() => Velocity.Zero();

    /// <summary>
    /// Puts the ship straight into orbit around a planet or one of its moons,
    /// as if it had flown there (for testing and debugging).
    /// </summary>
    public void PlaceInOrbit(int planet, int? moon)
    {
        if ((uint)planet >= (uint)System.Planets.Count)
            throw new ArgumentOutOfRangeException(nameof(planet));
        if (InnerPlanet is not null && InnerPlanet != planet)
            LeaveInnerSystem();
        if (InnerPlanet is null)
        {
            EnterInnerSystem(planet);
            ValidateInnerOrbits();
        }
        if (moon is int m && (uint)m >= (uint)Moons.Count)
            throw new ArgumentOutOfRangeException(nameof(moon));
        Velocity.Zero();
        Screen = moon is int mm ? _moonImage[mm] : new IpPoint(CenterX, CenterY);
        Location = IpGeometry.DisplayToLocation(Screen, IpGeometry.MaxZoomRadius);
        WaitIntersect = MakeWord(planet + 1, moon is int w ? w + 2 : 1);
        Orbit = (planet, moon);
    }

    private static bool IsZoom(int r)
    {
        for (int z = IpGeometry.MaxZoomRadius; z >= IpGeometry.MinZoomRadius; z >>= 1)
        {
            if (r == z)
                return true;
        }
        return false;
    }

    /// <summary>The zoom-in box FindRadius leaves for a zoom radius (it depends only on the radius).</summary>
    private static IpRect ScaleRect(int radius)
    {
        int nextRadius = radius > IpGeometry.MinZoomRadius ? radius >> 1 : 0;
        return SystemLayout.OrbitRect(nextRadius, nextRadius, nextRadius, IpGeometry.DisplayFactor, IpGeometry.DisplayFactor >> 2, radius);
    }

    /// <summary>Whether the last frame's input thrust (for drawing the flame; not the autopilot's, as hyperspace's StatusThrust).</summary>
    public bool Thrusting { get; private set; }

    /// <summary>One frame with this frame's input, with no autopilot.</summary>
    public IpEvent Step(ShipInput input)
    {
        bool autopilot = false;
        return Step(input, ref autopilot);
    }

    /// <summary>The worlds to touch in the view the ship is in: the planets in the outer view, a planet (no moon) and its moons in its inner system.</summary>
    public IEnumerable<(int Planet, int? Moon)> Worlds => InnerPlanet is not int planet
        ? Enumerable.Range(0, _planetImage.Length).Select(p => (p, (int?)null))
        : Enumerable.Range(0, _moonImage.Length).Select(m => (planet, (int?)m)).Prepend((planet, null));

    /// <summary>Where the middle of one of <see cref="Worlds"/> is on the ship's screen; null for a world not in its view.</summary>
    public IpPoint? ScreenOf((int Planet, int? Moon) world) => InnerPlanet is not int planet
        ? world.Moon is null && (uint)world.Planet < (uint)_planetImage.Length ? _planetImage[world.Planet] : null
        : world.Planet != planet ? null
        : world.Moon is not int m ? new IpPoint(CenterX, CenterY)
        : (uint)m < (uint)_moonImage.Length ? _moonImage[m] : null;

    /// <summary>
    /// One frame with this frame's input and the ship's autopilot (stage 6b
    /// item 1: whether it has one, <see cref="HyperFlight.Autopilot"/>,
    /// whose point a system doesn't use): Left, Right or Thrust clear it
    /// (<paramref name="autopilot"/> comes back false); while it's on, the
    /// ship thrusts at its facing every frame and touches no world (no
    /// inner system nor orbit entered), its zoom changing and leaving the
    /// system as ever (ProcessShipControls, CheckShipLocation).
    /// A world touched isn't entered if <paramref name="keptFrom"/> says so
    /// (the port's: a wreck there, GameWorld.Places.cs), and is then, as one
    /// left, not touched again until the ship is clear of it;
    /// <paramref name="enter"/> is a world to enter as if touched now, of
    /// <see cref="Worlds"/>.
    /// </summary>
    public IpEvent Step(ShipInput input, ref bool autopilot, Func<(int Planet, int? Moon), bool>? keptFrom = null,
        (int Planet, int? Moon)? enter = null)
    {
        if (Orbit is not null)
            throw new InvalidOperationException("in orbit: call ReturnFromOrbit first");

        bool appearing = Appearing;
        Appearing = false;
        IpPoint appearedAt = Screen;
        int appearedFacing = Facing;
        ProcessShipControls(input, ref autopilot);
        Thrusting = (input & ShipInput.Thrust) != 0;

        // ESCAPE_COUNTER (flag_ship_preprocess, each frame of flight): after
        // a battle the ship flies through everything for a while (stage 4
        // item 6: the worlds and the starbase too, where UQM's makes it
        // NONSOLID to the ships in the system only; UQM's worlds are tested
        // apart), then touches nothing it's still on until it's clear of
        // everything, as after leaving an inner system. An element
        // appearing isn't preprocessed: its counter doesn't run down.
        byte escapeBefore = EscapeCounter;
        if (EscapeCounter > 0)
        {
            if (!appearing)
                --EscapeCounter;
            WaitIntersect = AllCollisionsOff;
        }

        IpEvent ev = CheckShipLocation(autopilot, keptFrom, enter, out bool locChange, out short newRadius);
        if (ev == IpEvent.LeftSystem)
        {
            // IP_frame's RedrawQueue still runs on the frame the ship leaves.
            Moved(appearing, appearedAt, appearedFacing, escapeBefore);
            return ev;
        }

        if (ev == IpEvent.None && locChange)
        {
            if (InnerPlanet is not null)
            {
                ev = IpEvent.EnteredInnerSystem;
                ValidateInnerOrbits();
            }
            else if (ZoomRadius == newRadius)
            {
                ev = IpEvent.LeftInnerSystem;
                ValidateOrbits();
            }
            else
            {
                // ScaleSystem
                ev = IpEvent.Zoom;
                ZoomRadius = newRadius;
                Screen = IpGeometry.LocationToDisplay(Location, ZoomRadius);
                ValidateOrbits();
            }
        }

        Moved(appearing, appearedAt, appearedFacing, escapeBefore);
        return ev;
    }

    // RedrawQueue's flag_ship_preprocess: the ship moves, unless its
    // element is appearing (it stays where it was made, facing as it was),
    // and is solid to the groups unless its view has just changed or its
    // escape counter is running.
    private void Moved(bool appearing, IpPoint appearedAt, int appearedFacing, byte escapeBefore)
    {
        ContactAppearing = appearing;
        if (appearing)
        {
            ContactFrom = ContactTo = appearedAt;
            ContactFacing = appearedFacing;
            ContactSolid = escapeBefore == 0;
            return;
        }
        int radius = InnerPlanet is null ? ZoomRadius : IpGeometry.MaxZoomRadius;
        ContactFrom = IpGeometry.LocationToDisplay(Location, radius);
        MoveFlagship();
        ContactTo = Screen;
        ContactFacing = Facing;
        bool viewChanged = _elementView != View;
        _elementView = View;
        ContactSolid = !viewChanged && escapeBefore == 0;
    }

    /// <summary>
    /// An orbit reached in this frame not entered after all, the frame's
    /// encounter winning (enterOrbital only marks InOrbit, and FreeSolarSys
    /// forgets it): the ship stays where it touched the world, as
    /// LoadSolarSys puts it back at the ship's stamp, for its meeting and
    /// <see cref="Reenter"/> after it.
    /// </summary>
    public void ForgetOrbit()
    {
        if (Orbit is null)
            throw new InvalidOperationException("not in orbit");
        Orbit = null;
    }

    /// <summary>
    /// Back to flight after orbit, as EnterPlanetOrbit does: on the world,
    /// at rest, still in its inner system, with the contact remembered so
    /// the ship doesn't go straight back into orbit.
    /// </summary>
    public void ReturnFromOrbit()
    {
        if (Orbit is not { } orbit)
            throw new InvalidOperationException("not in orbit");
        var (planet, moon) = orbit;

        Screen = moon is int m ? _moonImage[m] : new IpPoint(CenterX, CenterY);
        // saveNonOrbitalLocation and LoadSolarSys: the inner system is set
        // up again around the same planet.
        Location = IpGeometry.DisplayToLocation(Screen, IpGeometry.MaxZoomRadius);
        Moons = System.Moons(planet);
        CheckZoomLevel();
        ValidateOrbits();
        ValidateInnerOrbits();
        CheckIntersect();   // ResetSolarSys
        Orbit = null;
        Appear();
    }

    /// <summary>
    /// Back in flight after a meeting or a battle in the system, where the
    /// ship was (ExploreSolarSys again: a new SOLARSYS_STATE, InitSolarSys
    /// coming back, then ResetSolarSys): in an inner system its place made
    /// again from where it is on the screen (LoadSolarSys), the zoom found
    /// again for where it is, its turning and thrusting waits and its
    /// worlds' contact afresh, and its element made again
    /// (<see cref="Appearing"/>). Its velocity is kept: a meeting stops the
    /// ship before it comes back (GameWorld.StopForMeeting, starcon.c's
    /// loop), but a device's talk's (UQM's fake load).
    /// <paramref name="reinitNpcs"/> is the system's generator's reinitNpcs
    /// as it touches the ship, run after the zoom and the orbits are found
    /// and before the worlds' contact (InitSolarSys's order): given the
    /// flight, a place in the system to put the ship (ip_location, its
    /// screen place made from it at the zoom: XFormIPLoc), or null to leave
    /// it (the Sa-Matra's puts a guard's player out from the ring,
    /// <see cref="SystemGroups.SaMatraPutOut"/>).
    /// </summary>
    public void Reenter(Func<IpFlight, IpPoint?>? reinitNpcs = null)
    {
        if (Orbit is not null)
            throw new InvalidOperationException("in orbit: call ReturnFromOrbit");
        if (InnerPlanet is not null)
            Location = IpGeometry.DisplayToLocation(Screen, IpGeometry.MaxZoomRadius);
        TurnCounter = 0;
        ThrustCounter = 0;
        WaitIntersect = 0;
        CheckZoomLevel();
        ValidateOrbits();
        if (InnerPlanet is not null)
            ValidateInnerOrbits();
        if (reinitNpcs?.Invoke(this) is { } at)
        {
            Location = at;
            Screen = IpGeometry.LocationToDisplay(at, ZoomRadius);
        }
        CheckIntersect();
        Appear();
    }

    // DoMissions' spawn_flag_ship: the ship's element is made where the
    // ship is on the screen, APPEARING, in the view it's in.
    private void Appear()
    {
        Appearing = true;
        _elementView = View;
        ContactFrom = ContactTo = Screen;
        ContactFacing = Facing;
    }

    // ---- controls ----

    private void ProcessShipControls(ShipInput input, ref bool autopilot)
    {
        int dy = (input & ShipInput.Thrust) != 0 ? -1 : 0;
        int dx = 0;
        if ((input & ShipInput.Left) != 0)
            dx -= 1;
        if ((input & ShipInput.Right) != 0)
            dx += 1;
        // The keys leave the autopilot; on it, the ship thrusts.
        if (dx != 0 || dy < 0)
            autopilot = false;
        else if (autopilot)
            dy = -1;
        else
            dy = 0;

        int index = Facing;
        if (TurnCounter > 0)
            --TurnCounter;
        else if (dx != 0)
        {
            index = UqmMath.NormalizeFacing(dx < 0 ? index - 1 : index + 1);
            Facing = (ushort)index;
            TurnCounter = TurnWait;
        }
        if (ThrustCounter > 0)
            --ThrustCounter;
        else if (dy < 0)
        {
            InertialThrust(UqmMath.FacingToAngle(index));
            ThrustCounter = ThrustWait;
        }
    }

    /// <summary>flagship_inertial_thrust.</summary>
    private void InertialThrust(int currentAngle)
    {
        byte maxSpeed = MaxSpeed;
        var (curX, curY) = Velocity.Current();
        int travelAngle = Velocity.TravelAngle;
        if (travelAngle == currentAngle
            && curX == UqmMath.Cosine(currentAngle, maxSpeed)
            && curY == UqmMath.Sine(currentAngle, maxSpeed))
            return;

        short deltaX = (short)(curX + UqmMath.Cosine(currentAngle, ThrustIncrement));
        short deltaY = (short)(curY + UqmMath.Sine(currentAngle, ThrustIncrement));
        uint desired = (uint)((long)deltaX * deltaX) + (uint)((long)deltaY * deltaY);
        uint max2 = (uint)((ushort)maxSpeed * maxSpeed);
        if (desired <= max2)
            Velocity.SetComponents(deltaX, deltaY);
        else if (travelAngle == currentAngle)
            Velocity.SetComponents(UqmMath.Cosine(currentAngle, maxSpeed), UqmMath.Sine(currentAngle, maxSpeed));
        else
        {
            Velocity v = Velocity;
            v.Delta(
                UqmMath.Cosine(currentAngle, ThrustIncrement >> 1) - UqmMath.Cosine(travelAngle, ThrustIncrement),
                UqmMath.Sine(currentAngle, ThrustIncrement >> 1) - UqmMath.Sine(travelAngle, ThrustIncrement));
            var (vx, vy) = v.Current();
            desired = (uint)((long)vx * vx) + (uint)((long)vy * vy);
            if (desired > max2)
            {
                Velocity.SetComponents(UqmMath.Cosine(currentAngle, maxSpeed), UqmMath.Sine(currentAngle, maxSpeed));
                return;
            }
            Velocity = v;
        }
    }

    /// <summary>flag_ship_preprocess: move by the velocity, slowed in the zoomed-in outer views.</summary>
    private void MoveFlagship()
    {
        var (vdx, vdy) = Velocity.Current();
        int radius = InnerPlanet is null ? ZoomRadius : IpGeometry.MaxZoomRadius;
        if (radius == IpGeometry.MinZoomRadius)
        {
            vdx = (short)(vdx >> 2);
            vdy = (short)(vdy >> 2);
        }
        else if (radius < IpGeometry.MaxZoomRadius)
        {
            vdx = (short)(vdx >> 1);
            vdy = (short)(vdy >> 1);
        }
        Location = new IpPoint((short)(Location.X + vdx), (short)(Location.Y + vdy));
        Screen = IpGeometry.LocationToDisplay(Location, radius);
    }

    // ---- where the ship is ----

    private IpEvent CheckShipLocation(bool autopilot, Func<(int Planet, int? Moon), bool>? keptFrom, (int Planet, int? Moon)? enter,
        out bool locChange, out short newRadius)
    {
        short radius = ZoomRadius;
        newRadius = radius;
        locChange = false;

        if (Screen.X < 0 || Screen.X >= IpGeometry.ScreenWidth || Screen.Y < 0 || Screen.Y >= IpGeometry.ScreenHeight)
        {
            if (InnerPlanet is null)
            {
                if (radius == IpGeometry.MaxZoomRadius)
                    return IpEvent.LeftSystem;
                newRadius = FindRadius(Location, IpGeometry.MaxZoomRadius << 1);
            }
            else
                LeaveInnerSystem();
            locChange = true;
            return IpEvent.None;
        }

        if (InnerPlanet is null && _scaleRect.Contains(Screen))
        {
            newRadius = FindRadius(Location, radius);
            locChange = true;
            return IpEvent.None;
        }

        // On the autopilot no world is touched (CheckIntersect isn't run).
        (int Planet, int? Moon)? hit = enter;
        if (hit is null && !autopilot && CheckIntersect() is int touched)
        {
            // World -1 is the inner system's planet itself.
            hit = InnerPlanet is int inner ? (inner, touched < 0 ? null : touched) : (touched, null);
            if (keptFrom?.Invoke(hit.Value) == true)
                hit = null;
        }
        if (hit is { } world)
        {
            if (InnerPlanet is not null)
            {
                // enterOrbital
                Velocity.Zero();
                Orbit = world;
                return IpEvent.EnteredOrbit;
            }
            EnterInnerSystem(world.Planet);
            locChange = true;
        }
        return IpEvent.None;
    }

    private void EnterInnerSystem(int planet)
    {
        int angle = UqmMath.FacingToAngle(Facing) + UqmMath.HalfCircle;
        int x = CenterX + UqmMath.Cosine(angle, InnerEntryDistance);
        int y = CenterY + UqmMath.Sine(angle, InnerEntryDistance);
        if (y < 0)
            y = 1;
        else if (y >= IpGeometry.ScreenHeight)
            y = IpGeometry.ScreenHeight - 1 - 1;
        Screen = new IpPoint((short)x, (short)y);
        Location = IpGeometry.DisplayToLocation(Screen, IpGeometry.MaxZoomRadius);
        SunLocation = IpGeometry.DisplayToLocation(_planetImage[planet], ZoomRadius);   // planetOuterLocation
        Velocity.Zero();
        Moons = System.Moons(planet);
        InnerPlanet = planet;
    }

    private void LeaveInnerSystem()
    {
        int planet = InnerPlanet!.Value;
        InnerPlanet = null;
        Moons = Array.Empty<WorldDesc>();
        _moonImage = Array.Empty<IpPoint>();
        _moonFrame = Array.Empty<IntersectFrame>();

        ushort outerPlanetWait = MakeWord(planet + 1, 0);
        Location = SunLocation;
        Screen = IpGeometry.LocationToDisplay(Location, ZoomRadius);
        Velocity.Zero();

        WaitIntersect = outerPlanetWait;
        CheckIntersect();
        if (WaitIntersect != outerPlanetWait)
            WaitIntersect = AllCollisionsOff;
    }

    private static ushort MakeWord(int lo, int hi) => (ushort)((byte)lo | ((byte)hi << 8));

    /// <summary>
    /// CheckIntersect: UQM's sprite intersection (<see cref="Intersection"/>)
    /// of the flagship's frame for its facing against each world, still. A
    /// new contact is with the world's centre (UQM's one-pixel frame);
    /// a world still being touched is tested with its whole image, so the
    /// contact lasts until the ship has cleared it (getCollisionFrame).
    /// </summary>
    /// <returns>
    /// The world newly touched: in the outer system a planet index; in an
    /// inner system -1 for the planet itself or a moon index. Null if none.
    /// </returns>
    private int? CheckIntersect()
    {
        ushort newWait = 0;
        var ship = new IntersectControl(_shapes.IpFlagship[Facing], Screen.X, Screen.Y);

        bool Touches(IpPoint at, ushort word, IntersectFrame image)
        {
            var frame = WaitIntersect != AllCollisionsOff && WaitIntersect != word ? _shapes.IpPoint : image;
            return Intersection.DrawablesIntersect(ship, new IntersectControl(frame, (short)at.X, (short)at.Y),
                Intersection.MaxTimeValue) != 0;
        }

        if (InnerPlanet is int planet)
        {
            // The planet in the middle of the inner view.
            ushort word = MakeWord(planet + 1, 1);
            if (Touches(new IpPoint(CenterX, CenterY), word, _innerPlanetFrame!))
            {
                newWait = word;
                if (WaitIntersect != AllCollisionsOff && WaitIntersect != newWait)
                {
                    WaitIntersect = newWait;
                    return -1;
                }
            }

            for (int m = 0; m < Moons.Count; ++m)
            {
                ushort mw = MakeWord(planet + 1, m + 2);
                if (!Touches(_moonImage[m], mw, _moonFrame[m]))
                    continue;
                newWait = mw;
                if (WaitIntersect == AllCollisionsOff)
                    break;
                if (WaitIntersect == newWait)
                    continue;
                WaitIntersect = newWait;
                return m;
            }
        }
        else
        {
            // The sun can't be touched.
            for (int p = 0; p < _planetImage.Length; ++p)
            {
                ushort pw = MakeWord(p + 1, 0);
                if (!Touches(_planetImage[p], pw, _planetFrame[p]))
                    continue;
                newWait = pw;
                if (WaitIntersect == AllCollisionsOff)
                    break;
                if (WaitIntersect == newWait)
                    continue;
                WaitIntersect = newWait;
                return p;
            }
        }

        if (WaitIntersect != AllCollisionsOff || newWait == 0)
            WaitIntersect = newWait;
        return null;
    }

    // ---- zoom and orbits ----

    private void CheckZoomLevel()
    {
        IpPoint shipLoc = InnerPlanet is null ? Location : SunLocation;
        ZoomRadius = FindRadius(shipLoc, IpGeometry.MaxZoomRadius << 1);
        if (InnerPlanet is null)
            Screen = IpGeometry.LocationToDisplay(shipLoc, ZoomRadius);
    }

    private short FindRadius(IpPoint shipLoc, int fromRadius)
    {
        IpPoint displayLoc;
        do
        {
            fromRadius >>= 1;
            _scaleRect = ScaleRect(fromRadius);
            displayLoc = IpGeometry.LocationToDisplay(shipLoc, fromRadius);
        } while (_scaleRect.Contains(displayLoc));
        return (short)fromRadius;
    }

    /// <summary>ValidateOrbit's image of a world (<see cref="WorldImages.Of"/>), as a shape.</summary>
    private IntersectFrame WorldFrame(WorldDesc world, int add, WorldDesc lightFrom)
    {
        var (sheet, frame) = WorldImages.Of(world,
            SystemLayout.ImageSize(System.Generator, world.DataIndex, add), lightFrom);
        return sheet == SystemSheet.Worlds ? _shapes.Worlds[frame] : _shapes.Junk[frame];
    }

    /// <summary>ValidateOrbits: planet images in the outer view at the current zoom.</summary>
    private void ValidateOrbits()
    {
        int add = SystemLayout.OuterSizeAdd(ZoomRadius);
        for (int i = 0; i < _planetImage.Length; ++i)
        {
            WorldDesc p = System.Planets[i];
            _planetImage[i] = SystemLayout.OuterPlanet(p, ZoomRadius);
            _planetFrame[i] = WorldFrame(p, add, p);
        }
    }

    /// <summary>ValidateInnerOrbits: the planet in the middle and its moons.</summary>
    private void ValidateInnerOrbits()
    {
        int planet = InnerPlanet!.Value;
        WorldDesc pl = System.Planets[planet];
        _innerPlanetFrame = WorldFrame(pl, SystemLayout.InnerPlanetSizeAdd, pl);
        _moonImage = new IpPoint[Moons.Count];
        _moonFrame = new IntersectFrame[Moons.Count];
        for (int m = 0; m < Moons.Count; ++m)
        {
            _moonImage[m] = SystemLayout.InnerMoon(Moons[m]);
            _moonFrame[m] = WorldFrame(Moons[m], SystemLayout.MoonSizeAdd, pl);
        }
    }
}
