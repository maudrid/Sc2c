// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0, src/uqm/planets/lander.c
// (PlanetSide, InitPlanetSide, LandingTakeoffSequence, IdlePlanetSide,
// DoPlanetSide, ScrollPlanetSide, BuildObjectList, LanderFire),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Core.Planetside;

/// <summary>A lander's keys for one surface frame (the recording's flags).</summary>
[Flags]
public enum LanderInput
{
    None = 0,
    Left = 1,
    Right = 2,
    Thrust = 4,
    Fire = 8,
    /// <summary>Escape or the special key: take off.</summary>
    TakeOff = 16,
}

/// <summary>What hurts a lander's crew: UQM's disasters (planets.h), each with its shield's bit (1 &lt;&lt; disaster) in LANDER_SHIELDS and <see cref="LanderUpgrades"/>.</summary>
public enum LanderDisaster { Biological = 0, Earthquake, Lightning, Lavaspot }

/// <summary>How a lander is drawn after a hit (ScrollPlanetSide).</summary>
public enum LanderFlash { None, Damage, Shield }

/// <summary>
/// The lander's sounds (planets.h's enum), each its place in
/// <c>sounds.lander</c> (LANDER_SOUNDS): the four disasters, then the
/// lander's own.
/// </summary>
public enum LanderSound
{
    BiologicalDisaster = 0,
    EarthquakeDisaster,
    LightningDisaster,
    LavaspotDisaster,
    Injured,
    Shoots,
    Hits,
    LifeformCanned,
    Pickup,
    Full,
    Departs,
    Returns,
    Destroyed,
}

/// <summary>Where a lander is in its visit to the surface.</summary>
public enum LanderPhase
{
    /// <summary>Waiting a second over the site, then coming down (LandingTakeoffSequence).</summary>
    Landing,
    /// <summary>On the ground, driven by its player (DoPlanetSide).</summary>
    Ground,
    /// <summary>Going up, then waiting half a second (LandingTakeoffSequence).</summary>
    TakingOff,
    /// <summary>Back in orbit.</summary>
    Gone,
    /// <summary>Its crew boarding, then flying from its ship to the planet (<see cref="LanderFlight"/>): seen from orbit, not on the surface yet.</summary>
    Launching,
    /// <summary>Flying from the planet back to its ship (<see cref="LanderFlight"/>): seen from orbit, off the surface.</summary>
    Returning,
}

/// <summary>
/// One lander's visit to a planet's surface, as UQM's PlanetSide runs it,
/// at 35 frames a second: it comes down near the picked site facing a
/// random way, is driven while on the ground (turning one facing every 3
/// frames, moving at one speed while thrust is held, firing a bolt every
/// 16 frames, or 8 with the shot upgrade), and takes off again. The
/// surface wraps east and west; at a pole the lander stops, and keeps
/// still under thrust until it turns. Its surface steps it
/// (<see cref="PlanetsideSurface.Step"/>). It comes with the crew the ship
/// sent out (<see cref="ShipHold.LanderLeaves"/>), who go back when it has
/// taken off. Sent by <see cref="World.GameWorld.Dispatch"/> it takes the
/// time UQM's animations of the crew boarding, the launch and the return
/// take, before and after (<see cref="LanderPhase.Launching"/>,
/// <see cref="LanderPhase.Returning"/>), meeting nothing on the surface meanwhile.
/// </summary>
public sealed class Lander
{
    /// <summary>RANDOM_MISS: the lander comes down up to this far from the site, each way.</summary>
    public const int RandomMiss = 64;
    /// <summary>The frames waiting over the site before coming down: a second (IdlePlanetSide).</summary>
    public const int LandingWaitFrames = 35;
    /// <summary>The frames waiting after going up: half a second, 420 of UQM's ticks at 24 a frame.</summary>
    public const int TakeOffWaitFrames = 18;
    /// <summary>DISTANCE_COVERED: how far above its place the lander is when it's off the screen (SURFACE_HEIGHT / 2 + 10).</summary>
    public const int OffScreen = 83;
    /// <summary>SHUTTLE_TURN_WAIT: frames between turns.</summary>
    public const int TurnWait = 2;
    /// <summary>SHUTTLE_FIRE_WAIT: frames to wait after a bolt before the next (halved with the shot upgrade), so a bolt every 16 frames, or 8.</summary>
    public const int FireWait = 15;
    /// <summary>The lander's speed in world units, over <see cref="SpeedDenominator"/>: 16, or 28 upgraded.</summary>
    public const int Speed = 2 * 8, FastSpeed = 2 * 14, SpeedDenominator = 10;
    /// <summary>A bolt's speed in world units (2 * 3) and its life in frames.</summary>
    public const int BoltSpeed = 2 * 3, BoltLife = 12;

    /// <summary>
    /// How far above its place the lander is drawn at each step of coming
    /// down or going up: 1, 3, 6, ... until past <see cref="OffScreen"/>
    /// (LandingTakeoffSequence's landingOfs, negated).
    /// </summary>
    public static readonly IReadOnlyList<int> Heights = MakeHeights();

    /// <summary>NUM_TEXT_FRAMES: frames the mineral text shows for.</summary>
    public const int TextFrames = 32;
    /// <summary>DAMAGE_CYCLE: frames a hurt lander flashes for.</summary>
    public const int DamageCycle = 6;
    /// <summary>EXPLOSION_LIFE: the explosion's frames, three surface frames each.</summary>
    public const int ExplosionLife = 10;
    /// <summary>EXPLOSION_WAIT_FRAMES: two seconds after the explosion before the lander is given up (ONE_SECOND * 2 / PLANET_SIDE_RATE).</summary>
    public const int ExplosionWaitFrames = 840 * 2 / 24;
    /// <summary>The explosion's first frame in the lander's sheet.</summary>
    public const int ExplosionFrame = 46;
    /// <summary>ONE_SECOND (timelib.h): UQM's clock ticks in a second.</summary>
    public const int TicksPerSecond = 840;
    /// <summary>PLANET_SIDE_RATE (ONE_SECOND / 35): the ticks of one surface frame.</summary>
    public const int FrameTicks = TicksPerSecond / PlanetsideSurface.FrameRate;

    private readonly PlanetsideSurface _surface;
    private readonly ShipHold _hold;
    private readonly bool _fast, _quickShot, _flown;
    private readonly int[] _minerals = new int[ShipHold.Categories];
    private Velocity _velocity;
    private int _turnWait, _weaponWait, _phaseFrame, _lastDx, _lastDy, _trip;

    /// <summary>
    /// The ship's lander, out with its crew, comes down with the ship's
    /// lander upgrades: it faces a random way (PlanetSide), then lands up to
    /// <see cref="RandomMiss"/> from the site each way, wrapping east and
    /// west and kept off the poles (InitPlanetSide).
    /// </summary>
    internal Lander(PlanetsideSurface surface, ShipHold hold, int siteX, int siteY, bool flown = false)
    {
        _flown = flown;
        if (flown)
            Phase = FramePhase = LanderPhase.Launching;
        _surface = surface;
        _hold = hold;
        Crew = CrewTaken = hold.LanderOut!.Value.Crew;
        _trip = hold.LanderTrips;
        MineralCapacity = hold.LanderOut.Value.MineralCapacity;
        _fast = (hold.Upgrades & LanderUpgrades.Speed) != 0;
        _quickShot = (hold.Upgrades & LanderUpgrades.Shot) != 0;
        Facing = UqmMath.NormalizeFacing((int)surface.Random.Next());
        int x = siteX - (RandomMiss - (int)(surface.Random.Next() % (RandomMiss << 1)));
        if (x < 0)
            x += PlanetsideMap.Width;
        else if (x >= PlanetsideMap.Width)
            x -= PlanetsideMap.Width;
        int y = siteY - (RandomMiss - (int)(surface.Random.Next() % (RandomMiss << 1)));
        X = x;
        Y = Math.Clamp(y, 0, PlanetsideMap.Height - 1);
    }

    /// <summary>The lander's place (curLanderLoc), in planetside map units.</summary>
    public int X { get; private set; }

    /// <inheritdoc cref="X"/>
    public int Y { get; private set; }

    /// <summary>The way it faces, 0 (north) to 15 clockwise.</summary>
    public int Facing { get; private set; }

    /// <summary>The crew aboard.</summary>
    public int Crew { get; private set; }

    /// <summary>The crew it came down with (its gauge's cells).</summary>
    public int CrewTaken { get; }

    /// <summary>Minerals aboard (ElementLevel), and the most it can carry (MaxElementLevel: 50, or 100 with the cargo upgrade, no more than the ship's bays have room for).</summary>
    public int MineralMass { get; private set; }

    /// <inheritdoc cref="MineralMass"/>
    public int MineralCapacity { get; }

    /// <summary>Minerals aboard by element category (ElementAmounts).</summary>
    public IReadOnlyList<int> Minerals => _minerals;

    /// <summary>Bio data aboard (BiologicalLevel), up to <see cref="ShipHold.MaxScrounged"/>: canned creatures picked up.</summary>
    public int BioData { get; private set; }

    /// <summary>
    /// The text shown after a pickup (MineralText, NumFrames): frames left,
    /// the amount, the element (its name is the text's other lines), and
    /// where it's drawn on the lander's view (its baseline), which moves
    /// with the ground. Null when there's none.
    /// </summary>
    public MineralText? Text { get; private set; }

    public LanderPhase Phase { get; private set; } = LanderPhase.Landing;

    /// <summary>The phase the last frame was drawn in: a frame that lands is the landing's last, the one that ends the take-off its last.</summary>
    public LanderPhase FramePhase { get; private set; } = LanderPhase.Landing;

    /// <summary>
    /// How far above its place the lander was drawn in the last frame
    /// (landingOffset, as a height): 0 on the ground, <see cref="OffScreen"/>
    /// while it waits above the screen.
    /// </summary>
    public int Height { get; private set; } = OffScreen;

    /// <summary>The flash's frames left as the lander was drawn this frame (a hit after it shows from the next).</summary>
    public int DrawnDamageIndex { get; private set; }

    /// <summary>Frames left of the hurt lander's flash (damage_index).</summary>
    public int DamageIndex { get; private set; }

    /// <summary>Whether the last hurt was stopped by a shield (shieldHit): the flash is the shield's.</summary>
    public bool ShieldHit { get; private set; }

    /// <summary>How far a lost lander's explosion has gone (explosion_index): 0 before it.</summary>
    public int ExplosionIndex { get; internal set; }

    /// <summary>Whether the lander was drawn in the last frame: alive, still flashing, or early in its explosion.</summary>
    public bool Drawn { get; private set; } = true;

    /// <summary>
    /// Sent up by its world (SetLanderTakeoff: InTransit): it touches
    /// nothing more this frame and lightning can't hurt it, and it takes off
    /// next frame as if its player had asked.
    /// </summary>
    public bool InTransit { get; private set; }

    /// <summary>
    /// Whether it's between its ship and the planet (as its last frame was,
    /// or its next is): not on the surface, where nothing meets it or shows it.
    /// </summary>
    public bool Away => FramePhase is LanderPhase.Launching or LanderPhase.Returning;

    /// <summary>
    /// Held on the ground till its player has read the report it takes off
    /// with (DoDiscoveryReport, which UQM's game waits for before the
    /// lander goes up): nothing touches it (<see cref="InTransit"/>) and
    /// its keys aren't read, but the take-off's, which ends it.
    /// </summary>
    public bool Reading { get; private set; }

    /// <summary>Its player has put the report away: it goes up.</summary>
    internal void ReportRead() => Reading = false;

    /// <summary>
    /// The lander report its player is shown (DoDiscoveryReport): the
    /// world's discovery, such as the Lunar base's; or, when another lander
    /// made it, word of it (decision 9). Null if none.
    /// </summary>
    public LanderReport? Report { get; private set; }

    /// <summary>Another lander on this surface made a discovery: this one stays, and its player is told.</summary>
    internal void Told(LanderReport report) => Report = report;

    /// <summary>
    /// A story world's report with no take-off (the ruins', stage 3c item
    /// 6): shown to this lander's player alone, and it stays.
    /// </summary>
    internal void Shown(LanderReport report) => Report = report;

    /// <summary>
    /// What a story world's generator does when the lander picks up its
    /// energy node (GenerateDefault_landerReport, SetLanderTakeoff): it shows
    /// the report, and the lander goes up once it's read (<see cref="Reading"/>).
    /// </summary>
    internal void Takeoff(LanderReport? report)
    {
        Report = report;
        InTransit = true;
        Reading = report is not null;
    }

    /// <summary>Whether lightning struck it this frame (KILL_CREW): it's hurt as the frame ends.</summary>
    internal bool Struck { get; set; }

    /// <summary>Whether the last frame was one (a lost lander's last call has no frame: it's given up).</summary>
    internal bool FrameDrawn { get; private set; }

    /// <summary>
    /// The lander's part of a surface frame: it moves and fires. Keys count
    /// only on the ground; take-off there starts going up in the same frame
    /// (DoPlanetSide stops, and the take-off's first frame comes in its place).
    /// </summary>
    internal void Frame(LanderInput input)
    {
        FrameDrawn = true;
        if (Phase == LanderPhase.Ground && Crew > 0 && _loss is null && ((input & LanderInput.TakeOff) != 0 || (InTransit && !Reading)))
        {
            Reading = false;
            Phase = LanderPhase.TakingOff;
            _phaseFrame = 0;
            Play(LanderSound.Returns);
        }
        else if (Phase == LanderPhase.Ground && Crew == 0 && DamageIndex == 0)
        {
            // DoPlanetSide with all the crew dead and the flash over: the
            // explosion, then two seconds, then the lander is given up.
            if (ExplosionIndex > ExplosionLife + ExplosionWaitFrames)
            {
                Phase = LanderPhase.Gone;
                FrameDrawn = false;
                return;
            }
            if (ExplosionIndex > ExplosionLife)
                ExplosionIndex++;
            else if (ExplosionIndex == 0 && _surface.HasRoom(this))   // a full queue: next frame
            {
                _surface.AddFirst(new SurfaceElement
                {
                    Kind = SurfaceElementKind.Explosion, X = X, Y = Y, Owner = this,
                    TurnWait = 0x22,   // MAKE_BYTE (2, 2): a new frame every 3
                    LifeSpan = ExplosionLife * 3, Sheet = SurfaceSheet.Lander, Frame = ExplosionFrame,
                });
                Play(LanderSound.Destroyed);
                ExplosionIndex++;
            }
        }
        FramePhase = Phase;
        switch (Phase)
        {
            case LanderPhase.Launching:
                Height = OffScreen;
                Scroll(0, 0);
                ++_phaseFrame;
                // AnimateLanderWarmup's end, before AnimateLaunch.
                int warm = LanderFlight.WarmUpTicks(CrewTaken, _hold.Upgrades);
                if (_phaseFrame == LanderFlight.SurfaceFrames(warm))
                    Play(LanderSound.Departs);
                if (_phaseFrame == LanderFlight.SurfaceFrames(warm + LanderFlight.LaunchPictures * LanderFlight.FlightTick))
                {
                    Phase = LanderPhase.Landing;
                    _phaseFrame = 0;
                }
                break;
            case LanderPhase.Returning:
                Height = OffScreen;
                Scroll(0, 0);
                if (++_phaseFrame == LanderFlight.SurfaceFrames(LanderFlight.ReturnPictures * LanderFlight.FlightTick))
                    Phase = LanderPhase.Gone;
                break;
            case LanderPhase.Landing:
                Height = _phaseFrame < LandingWaitFrames
                    ? OffScreen
                    : Heights[Heights.Count - 1 - (_phaseFrame - LandingWaitFrames)];
                Scroll(0, 0);
                if (++_phaseFrame == LandingWaitFrames + Heights.Count)
                    Land();
                break;
            case LanderPhase.Ground:
                if (Crew > 0 && _loss is null && !Reading)
                    Drive(input);
                else
                    Scroll(0, 0);   // dead, or held while its crew are lost or its report is read: no keys
                break;
            case LanderPhase.TakingOff:
                Height = _phaseFrame < Heights.Count ? Heights[_phaseFrame] : OffScreen;
                Scroll(0, 0);
                if (++_phaseFrame == Heights.Count + TakeOffWaitFrames)
                    (Phase, _phaseFrame) = (_flown ? LanderPhase.Returning : LanderPhase.Gone, 0);
                break;
            case LanderPhase.Gone:
                throw new InvalidOperationException("the lander has gone back to orbit");
        }
    }

    /// <summary>The ship whose lander this is.</summary>
    public ShipHold Hold => _hold;

    /// <summary>
    /// ScrollPlanetSide's drawing: the lander is drawn while it has crew,
    /// while its flash lasts, and for the explosion's first frames; its
    /// flash counts down as it's drawn.
    /// </summary>
    internal void Draw()
    {
        Drawn = !Away && (Crew > 0 || DamageIndex > 0 || ExplosionIndex < 3);
        Flash = !Drawn || DamageIndex == 0 ? LanderFlash.None : ShieldHit ? LanderFlash.Shield : LanderFlash.Damage;
        if (Flash != LanderFlash.None)
            DamageIndex--;
        DrawnDamageIndex = DamageIndex;
    }

    /// <summary>
    /// How the last frame drew the lander after a hit: filled with the
    /// damage colour (DamageColorCycle at <see cref="DamageIndex"/>), or,
    /// if a shield held, with its shield's white over it.
    /// </summary>
    public LanderFlash Flash { get; private set; }

    /// <summary>
    /// DeltaLanderCrew: a crew member dies, unless the lander has a shield
    /// against it and the shield holds (95 times in 100); either way the
    /// lander flashes.
    /// </summary>
    internal void Hurt(LanderDisaster disaster)
    {
        if (Crew < 1)
            return;
        ShieldHit = ((int)_hold.Upgrades & (1 << (int)disaster)) != 0;
        if (!ShieldHit || _surface.Random.Next() % 100 >= 95)
        {
            ShieldHit = false;
            Crew--;
            Play(LanderSound.Injured);
        }
        DamageIndex = DamageCycle;
    }

    // A sound of the lander's (PlaySound with LanderSounds), its player's to hear (co-op rule 14).
    private void Play(LanderSound sound) => _surface.PlaySound(this, sound);

    // KillLanderCrewSeq's run (gensol.c's Fwiffo): how many to lose, the
    // ticks between them, how many are lost, the frames since it began, and
    // what the world does at its end (true: the lander lived through it).
    private sealed class CrewLoss
    {
        public int Count, Period, Lost, Frames;
        public Action<bool> Done = _ => { };
    }

    private CrewLoss? _loss;

    /// <summary>
    /// Whether the lander is held while its crew are lost one by one
    /// (<see cref="LoseCrew"/>): its keys aren't read and it doesn't move or
    /// take off, while the world goes on round it.
    /// </summary>
    public bool Seized => _loss is not null;

    /// <summary>
    /// KillLanderCrewSeq (lander.c), as a story world's pickup asks it
    /// (gensol.c: Fwiffo on Pluto, 8 crew a twentieth of a second apart):
    /// one crew member lost now, then one every <paramref name="periodTicks"/>
    /// of UQM's clock, each as LANDER_INJURED's DeltaLanderCrew (no shield:
    /// its bit lies past LANDER_SHIELDS' four, so nothing is drawn at
    /// random), until <paramref name="count"/> are lost or the crew are all
    /// dead. UQM's game waits meanwhile; here only this lander is held (no
    /// keys, no move, no take-off) while the world goes on round it (the
    /// stage 3c plan's question 10), a loss falling on the first surface
    /// frame that begins at or after its tick (<see cref="FrameTicks"/>
    /// each). <paramref name="done"/> is called at the run's end: true once
    /// its last wait is over with crew left (count × period ticks after it
    /// began), false as soon as the crew are all dead (whatever killed the
    /// last). A lander taken off the surface (its player leaving) ends it
    /// without a call.
    /// </summary>
    internal void LoseCrew(int count, int periodTicks, Action<bool> done)
    {
        if (_loss is not null)
            throw new InvalidOperationException("the lander's crew are being lost already");
        if (count < 1 || periodTicks < 1)
            throw new ArgumentOutOfRangeException(nameof(count), "a crew loss is one at least, some ticks apart");
        // Asked as the lander touches the node, so the frame it begins in ends
        // with this lander's own CrewLossFrame (PlanetsideSurface.Step): frame 0.
        _loss = new CrewLoss { Count = count, Period = periodTicks, Frames = -1, Done = done };
        Injure();
        _loss.Lost = 1;
        if (Crew == 0)
            EndCrewLoss(false);
    }

    /// <summary>
    /// The end of a surface frame for a lander whose crew are being lost
    /// (<see cref="LoseCrew"/>): the losses whose ticks this next frame has
    /// reached, then the run's end if its last wait is over.
    /// </summary>
    internal void CrewLossFrame()
    {
        if (_loss is not { } l)
            return;
        if (Crew == 0)
        {
            EndCrewLoss(false);   // killed by something else meanwhile
            return;
        }
        int ticks = ++l.Frames * FrameTicks;
        while (l.Lost < l.Count && l.Lost * l.Period <= ticks)
        {
            Injure();
            l.Lost++;
            if (Crew == 0)
            {
                EndCrewLoss(false);
                return;
            }
        }
        if (l.Count * l.Period <= ticks)
            EndCrewLoss(true);
    }

    private void EndCrewLoss(bool lived)
    {
        var done = _loss!.Done;
        _loss = null;
        done(lived);
    }

    // DeltaLanderCrew (-1, LANDER_INJURED): a crew member dies, no shield
    // asked about (LANDER_INJURED's bit 4 lies past LANDER_SHIELDS' four;
    // the port's upgrade bit 4 is the speed, so the upgrades aren't read),
    // and the lander flashes.
    private void Injure()
    {
        if (Crew < 1)
            return;
        ShieldHit = false;
        Crew--;
        DamageIndex = DamageCycle;
        Play(LanderSound.Injured);
    }

    /// <summary>For tests of rules UQM has no recording for: puts the lander at a place.</summary>
    internal void PlaceForTest(int x, int y)
    {
        X = x;
        Y = y;
    }

    /// <summary>For tests of rules UQM has no recording for: the crew all die at once.</summary>
    internal void KillForTest() => Crew = 0;

    /// <summary>pickupBioNode: bio data, as much as there's room for of 50 (nothing if full).</summary>
    internal bool PickUpBioData(int amount)
    {
        if (BioData >= ShipHold.MaxScrounged)
        {
            Play(LanderSound.Full);
            return false;
        }
        Play(LanderSound.Pickup);   // FillLanderHold
        BioData += Math.Min(amount, ShipHold.MaxScrounged - BioData);
        return true;
    }

    /// <summary>Taken off the surface at once (<see cref="PlanetsideSurface.Withdraw"/>).</summary>
    internal void Withdrawn()
    {
        Phase = LanderPhase.Gone;
        FrameDrawn = false;
        _loss = null;   // a crew loss ends with it, nothing more done
    }

    // PlanetSide after the take-off: the crew go back to the ship with the
    // minerals by category and the bio data. A hold restored since the
    // lander left has already counted the crew back aboard (ShipHold.Save),
    // so has no lander out, or has sent another since: this trip is over.
    // The host never does that to a landed ship: a save is only loaded at
    // the start, and it keeps a landed player's crew and cargo aboard
    // (ShipHold.SaveWithLanderBack).

    internal void BackAboard()
    {
        if (_hold.LanderOut is not null && _hold.LanderTrips == _trip)
            _hold.LanderReturns(Crew, _minerals, BioData);
    }

    // DoPlanetSide's first call: the lander sets off the way it faces.
    private void Land()
    {
        Phase = LanderPhase.Ground;
        _turnWait = 0;
        _weaponWait = 0;
        SetHeading();
    }

    private void Drive(LanderInput input)
    {
        Height = 0;
        if (_turnWait > 0)
            _turnWait--;
        else if ((input & (LanderInput.Left | LanderInput.Right)) != 0)
        {
            Facing = UqmMath.NormalizeFacing(Facing + ((input & LanderInput.Left) != 0 ? -1 : 1));
            SetHeading();
            _turnWait = TurnWait;
        }
        int dx = 0, dy = 0;
        bool thrust = (input & LanderInput.Thrust) != 0;
        if (thrust)
            (dx, dy) = _velocity.Next(1);
        if (_weaponWait > 0)
            _weaponWait--;
        else if ((input & LanderInput.Fire) != 0)
        {
            Fire(thrust);
            _weaponWait = _quickShot ? FireWait >> 1 : FireWait;
        }
        Scroll(dx, dy);
    }

    private void SetHeading()
    {
        int angle = UqmMath.FacingToAngle(Facing);
        int speed = Velocity.WorldToVelocity(_fast ? FastSpeed : Speed);
        _velocity.SetComponents((short)(UqmMath.Cosine(angle, speed) / SpeedDenominator),
            (short)(UqmMath.Sine(angle, speed) / SpeedDenominator));
    }

    // LanderFire: a bolt from where the lander is, at its own speed plus
    // the lander's while thrust is held.
    private void Fire(bool thrust)
    {
        if (!_surface.HasRoom(this))
            return;   // the queue is full: no bolt, but the wait starts all the same
        var (wdx, wdy) = thrust ? _velocity.Current() : ((short)0, (short)0);
        int angle = UqmMath.FacingToAngle(Facing);
        // The shot images follow the lander's 16 facings in its sheet.
        var bolt = new SurfaceElement
        {
            Kind = SurfaceElementKind.Bolt, X = X, Y = Y, LifeSpan = BoltLife,
            Frame = Facing + UqmMath.Facings, Owner = this,
        };
        bolt.Velocity.SetComponents((short)(UqmMath.Cosine(angle, Velocity.WorldToVelocity(BoltSpeed)) + wdx),
            (short)(UqmMath.Sine(angle, Velocity.WorldToVelocity(BoltSpeed)) + wdy));
        _surface.AddFirst(bolt);
        Play(LanderSound.Shoots);
    }

    // ScrollPlanetSide: the lander moves, stopping at a pole (where its
    // velocity is lost, and with it any move east or west), wrapping east
    // and west. The rest of the frame is the surface's (PlanetsideSurface.Step).
    private void Scroll(int dx, int dy)
    {
        int y = Y + dy;
        if (y < 0 || y > PlanetsideMap.Height - 1)
        {
            y = Math.Clamp(y, 0, PlanetsideMap.Height - 1);
            dy = y - Y;
            dx = 0;
            _velocity.Zero();
        }
        int x = X + dx;
        if (x < 0)
            x += PlanetsideMap.Width;
        else if (x >= PlanetsideMap.Width)
            x -= PlanetsideMap.Width;
        X = x;
        Y = y;
        _lastDx = dx;
        _lastDy = dy;
    }

    /// <summary>
    /// pickupMineralNode: the lander takes what it has room for of a
    /// deposit (nothing if it's full: the deposit stays), into its element
    /// category, and shows the amount and the element where it touched
    /// (<paramref name="dx"/>, <paramref name="dy"/>: the deposit's contact
    /// point from the lander's, on the view).
    /// </summary>
    internal bool PickUpMinerals(SurfaceElement deposit, int amount, int dx, int dy)
    {
        if (MineralMass >= MineralCapacity)
        {
            Play(LanderSound.Full);
            return false;
        }
        Play(LanderSound.Pickup);   // FillLanderHold
        amount = Math.Min(amount, MineralCapacity - MineralMass);
        MineralMass += amount;
        _minerals[deposit.Category] += amount;
        Text = new MineralText(TextFrames, amount, deposit.Element,
            (PlanetsideSurface.ViewWidth >> 1) + dx, (PlanetsideSurface.ViewHeight >> 1) + dy);
        return true;
    }

    // ScrollPlanetSide's end: the mineral text counts down and moves with the ground.
    internal void TextFrame()
    {
        TextDrawn = false;
        if (Text is not { } t || t.Frames == 0)
            return;
        Text = t with { Frames = t.Frames - 1, X = t.X - _lastDx, Y = t.Y - _lastDy };
        TextDrawn = true;
    }

    /// <summary>Whether the mineral text was drawn in the last frame (its frames counting down).</summary>
    public bool TextDrawn { get; private set; }

    private static int[] MakeHeights()
    {
        var heights = new List<int>();
        for (int sum = 0, i = 1; sum < OffScreen; ++i)
            heights.Add(sum += i);
        return heights.ToArray();
    }
}

/// <summary>The text shown after a pickup: frames left, the amount, the element, and its baseline on the lander's view.</summary>
public readonly record struct MineralText(int Frames, int Amount, int Element, int X, int Y);

/// <summary>
/// A lander report (DoDiscoveryReport): the string table of the world's
/// discovery (text.moonbase for the Lunar base), the entry of it shown (the
/// finder's ship's place in the world's text, stage 3c item 5: the Umgah
/// broadcaster's second entry while the Spathi aren't shielded, a cycling
/// report's next), and who made it when it was another player's lander
/// (null for this lander's own).
/// </summary>
public sealed record LanderReport(string Resource, int Entry = 0, string? FoundBy = null);
