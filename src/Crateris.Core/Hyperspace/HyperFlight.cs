// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0: ship_preprocess and inertial_thrust
// (src/uqm/ship.c), sis_hyper_preprocess (src/uqm/ships/sis_ship/sis_ship.c),
// MoveSIS (src/uqm/hyper.c), PreProcess and CalcView (src/uqm/process.c) and
// DeltaSISGauges_fuelDelta (src/uqm/sis.c). Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Uqm;

namespace Crateris.Core.Hyperspace;

[Flags]
public enum ShipInput : byte
{
    None = 0,
    Left = 1,
    Right = 2,
    Thrust = 4,

    /// <summary>The select key: in orbit, leave orbit (UQM's Navigate). Ignored while flying.</summary>
    Action = 8,

    /// <summary>The weapon key: on a planet's surface, the lander fires. Ignored elsewhere until battle.</summary>
    Fire = 16,

    /// <summary>
    /// Escape on a planet's surface: the lander takes off. A key of its own,
    /// so a press that reaches the host after the lander is back can't leave orbit.
    /// </summary>
    TakeOff = 32,

    /// <summary>
    /// The special key: in a battle, the ship's special (stage 4a item 6;
    /// a guest's too, and --script's special, since item 11). Ignored elsewhere.
    /// </summary>
    Special = 64,
}

/// <summary>
/// One ship flying in hyperspace, stepped one battle frame (1/24 s) at a
/// time exactly as UQM steps the flagship: input, turning and thrust (or
/// slowing down when not thrusting), movement, then the view scroll that
/// moves the ship's hyperspace position and burns fuel.
///
/// UQM keeps this state in globals and statics (one flagship). Here each
/// player's ship has its own instance, with its own autopilot
/// (<see cref="Autopilot"/>, stage 6b item 1). In QuasiSpace
/// (<see cref="Quasi"/>, stage 3c item 9) the same flight burns no fuel and
/// thrusts without it.
/// </summary>
public sealed class HyperFlight
{
    // Status flags (races.h).
    public const ushort StatusLeft = 1 << 0;
    public const ushort StatusRight = 1 << 1;
    public const ushort StatusThrust = 1 << 2;
    public const ushort StatusWeapon = 1 << 3;
    public const ushort StatusSpecial = 1 << 4;
    public const ushort StatusAtMaxSpeed = 1 << 7;
    public const ushort StatusBeyondMaxSpeed = 1 << 8;
    public const ushort StatusInGravityWell = 1 << 9;

    /// <summary>The middle of the hyperspace view, where the ship sits when the view has caught up.</summary>
    public const int CenterX = Units.LogSpaceWidth >> 1;
    public const int CenterY = Units.LogSpaceHeight >> 1;

    public ShipDrive Drive { get; set; }

    /// <summary>Fuel tank capacity in 1/100 units (GetFuelTankCapacity).</summary>
    public uint FuelCapacity { get; set; }

    public ushort Facing { get; set; }
    public Velocity Velocity;
    public ushort Status { get; set; }
    public byte TurnWait { get; set; }
    public byte ThrustWait { get; set; }

    /// <summary>Hyperspace position in logical units (GLOBAL_SIS log_x/log_y).</summary>
    public int LogX { get; set; }
    public int LogY { get; set; }

    /// <summary>Fuel on board in 1/100 units (GLOBAL_SIS FuelOnBoard).</summary>
    public uint Fuel { get; set; }

    /// <summary>
    /// Flying in QuasiSpace (ARILOU_SPACE_SIDE 2 or more, stage 3c item 9):
    /// MoveSIS burns no fuel there, and sis_hyper_preprocess thrusts with
    /// none aboard. The ship's own side is <c>PlayerShip.ArilouSpaceSide</c>,
    /// which keeps this in step.
    /// </summary>
    public bool Quasi { get; set; }

    // The ship's place in the hyperspace view (ELEMENT next.location).
    // The view scrolls each frame to bring it back to the centre.
    public short ViewX { get; set; } = CenterX;
    public short ViewY { get; set; } = CenterY;

    /// <summary>
    /// Where a ship's sprite is, in hyperspace logical units: its position
    /// plus how far it is from the middle of its view. At high speed the
    /// view's scroll (at most ORG_JUMP a frame) lags the ship, and UQM tests
    /// and draws the sprite where it is.
    /// </summary>
    public static (long X, long Y) SpriteAt(int logX, int logY, short viewX, short viewY) =>
        (logX + (long)(viewX - CenterX), logY + (long)(viewY - CenterY));

    /// <summary>
    /// The star (map number) the ship has just come out of and is still on,
    /// which it can't fall back into (UQM's CurStarDescPtr in hyperspace).
    /// <see cref="StarContact.Check"/> clears it on the first frame the ship
    /// no longer overlaps the star.
    /// </summary>
    public int? StarJustLeft { get; set; }

    /// <summary>
    /// The autopilot's point (GLOBAL (autopilot), stage 6b item 1), in the
    /// universe units of the ship's space (hyperspace's or QuasiSpace's), or
    /// null for none (UQM's ~0). It's the ship's, kept while the ship is in a
    /// system, where it flies the ship straight ahead
    /// (<see cref="Crateris.Core.Systems.IpFlight.Step(ShipInput, ref bool, System.Func{System.ValueTuple{int, int?}, bool}, System.ValueTuple{int, int?}?)"/>); in
    /// hyperspace <see cref="Step"/> steers by it (sis_hyper_preprocess) and
    /// <see cref="StarContact.Check"/> lets only its star be entered.
    /// Cleared by the keys, by arriving, by the point falling more than a
    /// quadrant off the heading once it's locked, and by the world where UQM
    /// clears it (a fresh entry into a system, a QuasiSpace crossing) and in
    /// the port's own cases (<see cref="Crateris.Core.World.GameWorld"/>'s
    /// Autopilot part: the ship destroyed, the bomb ship moved, a stop at a
    /// wreck).
    /// </summary>
    public (short X, short Y)? Autopilot { get; set; }

    /// <summary>
    /// A destination chosen (the star map's Enter, then its closing:
    /// pstarmap.c), with <paramref name="shipPlace"/> where the ship is in
    /// the map's terms (its universe place, or in a system its star's): a
    /// point at the ship's own place is taken as a clear, as UQM's map
    /// clears it as it closes; any other is the new autopilot. Either way
    /// the heading is unlocked (<see cref="StatusAtMaxSpeed"/> cleared), as
    /// the hyperspace menu's closing unlocks UQM's (sis_hyper_postprocess):
    /// the port unlocks it only here (co-op rule 10), so a new destination
    /// after the lock steers rather than cancels. Returns whether an
    /// autopilot is set.
    /// </summary>
    public bool SetAutopilot(short x, short y, (short X, short Y) shipPlace)
    {
        Autopilot = (x, y) == shipPlace ? null : (x, y);
        Status &= unchecked((ushort)~StatusAtMaxSpeed);
        return Autopilot is not null;
    }

    /// <summary>No autopilot (UQM's ~0), the status left as it is.</summary>
    public void ClearAutopilot() => Autopilot = null;

    // MoveSIS fuel accounting (statics in hyper.c).
    public ushort FuelDistX { get; set; }
    public ushort FuelDistY { get; set; }
    public ushort FuelDistExtra { get; set; }
    public byte FuelTicks { get; set; } = 1;

    public HyperFlight(ShipDrive drive, uint fuelCapacity)
    {
        Drive = drive;
        FuelCapacity = fuelCapacity;
    }

    public short UniverseX => Units.LogXToUniverse(LogX);

    public short UniverseY => Units.LogYToUniverse(LogY);

    public void PlaceAtUniverse(short x, short y)
    {
        LogX = Units.UniverseToLogX(x);
        LogY = Units.UniverseToLogY(y);
    }

    /// <summary>A copy flying on alone from here (its drive shared).</summary>
    public HyperFlight Copy() => (HyperFlight)MemberwiseClone();

    /// <summary>Entering hyperspace resets the fuel counters (LoadHyperspace).</summary>
    public void ResetFuelCounters()
    {
        FuelDistX = FuelDistY = FuelDistExtra = 0;
        FuelTicks = 1;
    }

    /// <summary>
    /// The ship is where another flight of it has taken it (its spin into a
    /// group, or its crossing through a portal or a vortex, whose last frame leaves hyperspace there:
    /// the hyperspace place and its fuel), stopped, its view centred on that
    /// place (as Battle spawns the flagship again), its fuel counters started
    /// over (hyperspace starting again runs LoadHyperspace, from InitShips).
    /// </summary>
    internal void TakePlaceOf(HyperFlight other)
    {
        LogX = other.LogX;
        LogY = other.LogY;
        Fuel = other.Fuel;
        ResetFuelCounters();
        Facing = other.Facing;
        Stop();
    }

    /// <summary>Come to a standstill where the ship is (used when a player leaves).</summary>
    public void Stop()
    {
        Velocity.Zero();
        Status = 0;
        TurnWait = ThrustWait = 0;
        ViewX = CenterX;
        ViewY = CenterY;
    }

    /// <summary>Advance one battle frame with this frame's input.</summary>
    public void Step(ShipInput input)
    {
        Preprocess((ushort)((byte)input & (StatusLeft | StatusRight | StatusThrust)));
        Move();
    }

    /// <summary>
    /// A frame with no preprocess of the ship's own: its move and the
    /// view's scroll alone, as while it spins into a star
    /// (unhyper_transition stands in for ship_preprocess).
    /// </summary>
    public void Move()
    {
        // PreProcess (process.c): move by velocity.
        var (dx, dy) = Velocity.Next(1);
        ViewX += dx;
        ViewY += dy;

        // CalcView (process.c): scroll the view back to the ship (its place
        // aligned to a whole pixel, DISPLAY_ALIGN, as PreProcessQueue takes
        // it), at most ORG_JUMP per frame, moving the hyperspace position
        // with it.
        int vdx = Units.WrapDeltaX((short)(CenterX - DisplayAlign(ViewX)));
        int vdy = Units.WrapDeltaY((short)(CenterY - DisplayAlign(ViewY)));
        short sdx = (short)Math.Clamp(vdx, -Units.OrgJumpX, Units.OrgJumpX);
        short sdy = (short)Math.Clamp(vdy, -Units.OrgJumpY, Units.OrgJumpY);
        if (sdx != 0 || sdy != 0)
            MoveSis(ref sdx, ref sdy);
        ViewX += sdx;
        ViewY += sdy;
    }

    // ship_preprocess with sis_hyper_preprocess as the ship's preprocess
    // function.
    private void Preprocess(ushort input)
    {
        ushort cur = (ushort)(Status & ~(StatusLeft | StatusRight | StatusThrust | StatusWeapon | StatusSpecial));
        cur |= input;
        Status = cur;

        HyperPreprocess();
        cur = Status;

        if (TurnWait != 0)
            --TurnWait;
        else if ((cur & (StatusLeft | StatusRight)) != 0)
        {
            Facing = (cur & StatusLeft) != 0
                ? UqmMath.NormalizeFacing(Facing - 1)
                : UqmMath.NormalizeFacing(Facing + 1);
            TurnWait = (byte)Drive.TurnWait;
        }

        if (ThrustWait != 0)
            --ThrustWait;
        else if ((cur & StatusThrust) != 0)
        {
            ushort thrustStatus = InertialThrust();
            Status &= unchecked((ushort)~(StatusAtMaxSpeed | StatusBeyondMaxSpeed | StatusInGravityWell));
            Status |= thrustStatus;
            ThrustWait = (byte)Drive.ThrustWait;
        }
    }

    // sis_hyper_preprocess, its variables reused as UQM's: with no autopilot,
    // or Left, Right or Thrust held (or the autopilot's point reached, or
    // fallen more than a quadrant off the locked heading), the autopilot is
    // left, and when not thrusting (or out of fuel in hyperspace) the ship
    // slows down one thrust step per thrust_wait. On the autopilot the ship
    // turns toward its point one step at a time (setting Left or Right for
    // ship_preprocess's turn), its speed zeroed as it comes to face it, then
    // with fuel (or in QuasiSpace) it speeds up toward the point, the
    // heading locked (SHIP_AT_MAX_SPEED); without, it slows down.
    private void HyperPreprocess()
    {
        short udx = 0, udy = 0;
        short dx = 0, dy = 0;
        int accelerateDirection = 0;

        bool leave = Autopilot is null || (Status & (StatusLeft | StatusRight | StatusThrust)) != 0;
        if (!leave)
        {
            var (autopilotX, autopilotY) = Autopilot!.Value;
            udx = (short)(autopilotX - UniverseX);
            udy = (short)-(autopilotY - UniverseY);
            if ((dx = udx) < 0)
                dx = (short)-dx;
            if ((dy = udy) < 0)
                dy = (short)-dy;
            if (dx <= 1 && dy <= 1)
                leave = true;   // arrived
            else
            {
                int facing = UqmMath.NormalizeFacing(UqmMath.AngleToFacing(UqmMath.ArcTan(udx, udy)));

                // "This prevents ship from flying backwards on auto-pilot."
                if ((Status & StatusAtMaxSpeed) != 0)
                {
                    if (UqmMath.NormalizeFacing(Facing + UqmMath.AngleToFacing(UqmMath.Quadrant) - facing)
                            > UqmMath.AngleToFacing(UqmMath.HalfCircle))
                        leave = true;
                    else
                        facing = Facing;
                }
                else if (facing != Facing && TurnWait == 0)
                {
                    if (UqmMath.NormalizeFacing(Facing - facing) >= UqmMath.AngleToFacing(UqmMath.HalfCircle))
                    {
                        facing = UqmMath.NormalizeFacing(facing - 1);
                        Status |= StatusRight;
                    }
                    else if (Facing != facing)
                    {
                        facing = UqmMath.NormalizeFacing(facing + 1);
                        Status |= StatusLeft;
                    }

                    if (facing == Facing)
                        Velocity.Zero();
                }

                if (!leave)
                {
                    (dx, dy) = Velocity.Current();
                    if ((Fuel != 0 || Quasi) && facing == Facing)
                    {
                        Status |= StatusAtMaxSpeed;
                        accelerateDirection = 1;
                    }
                    else
                    {
                        accelerateDirection = -1;
                        udx = (short)(dx << 4);
                        udy = (short)(dy << 4);
                    }
                }
            }
        }
        if (leave)
        {
            // LeaveAutoPilot
            Autopilot = null;
            if ((Status & StatusThrust) == 0 || Fuel == 0 && !Quasi)
            {
                accelerateDirection = -1;
                (dx, dy) = Velocity.Current();
                udx = (short)(dx << 4);
                udy = (short)(dy << 4);
                Status &= unchecked((ushort)~StatusThrust);
            }
        }

        if (ThrustWait == 0 && accelerateDirection != 0)
        {
            short velocityIncrement = (short)Velocity.WorldToVelocity(Drive.ThrustIncrement);
            ushort dist = UqmMath.SquareRoot((uint)((long)udx * udx + (long)udy * udy));
            if (dist == 0)
                dist = 1;

            short speed = (short)UqmMath.SquareRoot((uint)((long)dx * dx + (long)dy * dy));
            if (accelerateDirection < 0)
            {
                // Slow down one step.
                dy = (short)((speed / velocityIncrement - 1) * velocityIncrement);
                if (dy < speed - velocityIncrement)
                    dy = (short)(speed - velocityIncrement);
                if ((speed = dy) < 0)
                    speed = 0;
                Status &= unchecked((ushort)~StatusAtMaxSpeed);
            }
            else
            {
                // Speed up one step, toward the autopilot's point.
                short maxVelocity = (short)Velocity.WorldToVelocity(Drive.MaxThrust);
                dy = (short)((speed / velocityIncrement + 1) * velocityIncrement);
                if (dy < speed + velocityIncrement)
                    dy = (short)(speed + velocityIncrement);
                if ((speed = dy) > maxVelocity)
                {
                    speed = maxVelocity;
                    Status |= StatusAtMaxSpeed;
                }
            }

            dx = (short)((long)udx * speed / dist);
            dy = (short)((long)udy * speed / dist);
            Velocity.SetComponents(dx, dy);
            ThrustWait = (byte)Drive.ThrustWait;
        }
    }

    // inertial_thrust (ship.c). Hyperspace has no gravity wells.
    private ushort InertialThrust()
    {
        int currentAngle = UqmMath.FacingToAngle(Facing);
        ushort travelAngle = Velocity.TravelAngle;
        int thrustIncrement = Drive.ThrustIncrement;
        int maxThrust = Drive.MaxThrust;

        if (thrustIncrement == maxThrust)
        {
            Velocity.SetVector(maxThrust, Facing);
            return StatusAtMaxSpeed;
        }
        if (travelAngle == currentAngle
            && (Status & (StatusAtMaxSpeed | StatusBeyondMaxSpeed)) != 0
            && (Status & StatusInGravityWell) == 0)
        {
            return (ushort)(Status & (StatusAtMaxSpeed | StatusBeyondMaxSpeed));
        }

        short inc = (short)Velocity.WorldToVelocity(thrustIncrement);
        var (curDx, curDy) = Velocity.Current();
        uint currentSpeed = VelocitySquared(curDx, curDy);
        short deltaX = (short)(curDx + UqmMath.Cosine(currentAngle, inc));
        short deltaY = (short)(curDy + UqmMath.Sine(currentAngle, inc));
        uint desiredSpeed = VelocitySquared(deltaX, deltaY);
        uint maxSpeed = VelocitySquared((short)Velocity.WorldToVelocity(maxThrust), 0);

        if (desiredSpeed <= maxSpeed)
        {
            Velocity.SetComponents(deltaX, deltaY);
        }
        else if (desiredSpeed < currentSpeed)
        {
            // Slowing down after going beyond max speed.
            Velocity.SetComponents(deltaX, deltaY);
            return StatusAtMaxSpeed | StatusBeyondMaxSpeed;
        }
        else if (travelAngle == currentAngle)
        {
            if (currentSpeed <= maxSpeed)
                Velocity.SetVector(maxThrust, Facing);
            return StatusAtMaxSpeed;
        }
        else
        {
            // At max speed, thrusting at an angle only turns the travel vector.
            Velocity v = Velocity;
            v.Delta(
                UqmMath.Cosine(currentAngle, inc >> 1) - UqmMath.Cosine(travelAngle, inc),
                UqmMath.Sine(currentAngle, inc >> 1) - UqmMath.Sine(travelAngle, inc));
            var (vdx, vdy) = v.Current();
            desiredSpeed = VelocitySquared(vdx, vdy);
            if (desiredSpeed > maxSpeed)
            {
                if (desiredSpeed < currentSpeed)
                    Velocity = v;
                return StatusAtMaxSpeed | StatusBeyondMaxSpeed;
            }
            Velocity = v;
        }
        return 0;
    }

    // DISPLAY_ALIGN (units.h): down to a whole pixel (SCALED_ONE logical units).
    private static short DisplayAlign(short x) => (short)(x & ~((1 << Units.OneShift) - 1));

    private static uint VelocitySquared(short dx, short dy) => (uint)((long)dx * dx + (long)dy * dy);

    // MoveSIS (hyper.c): move the hyperspace position, stop at the edges of
    // the universe, and burn fuel by distance travelled (in hyperspace only:
    // ARILOU_SPACE_SIDE 1 or less).
    private void MoveSis(ref short pdx, ref short pdy)
    {
        short newDx = pdx;
        LogX -= newDx;
        if (LogX < 0)
        {
            newDx = (short)(newDx + LogX);
            LogX = 0;
        }
        else if (LogX > Units.MaxXLogical)
        {
            newDx = (short)(newDx + (LogX - Units.MaxXLogical));
            LogX = Units.MaxXLogical;
        }

        short newDy = pdy;
        LogY -= newDy;
        if (LogY < 0)
        {
            newDy = (short)(newDy + LogY);
            LogY = 0;
        }
        else if (LogY > Units.MaxYLogical)
        {
            newDy = (short)(newDy + (LogY - Units.MaxYLogical));
            LogY = Units.MaxYLogical;
        }

        if (newDx != pdx || newDy != pdy)
        {
            pdx = newDx;
            pdy = newDy;
            // The ship is put where the clipped scroll will leave it.
            ViewX = (short)(CenterX - newDx);
            ViewY = (short)(CenterY - newDy);
        }

        if (Fuel != 0 && !Quasi)
        {
            if (newDx < 0)
                newDx = (short)-newDx;
            FuelDistX = (ushort)(FuelDistX + newDx);
            if (newDy < 0)
                newDy = (short)-newDy;
            FuelDistY = (ushort)(FuelDistY + newDy);

            uint adjDx = (uint)Units.LogXToUniverse(16 * FuelDistX);
            uint adjDy = (uint)(Units.MaxYUniverse - Units.LogYToUniverse(16 * FuelDistY));
            ushort hyperDist = (ushort)(UqmMath.SquareRoot(adjDx * adjDx + adjDy * adjDy) + FuelDistExtra);
            ushort curFuelTicks = (ushort)(hyperDist >> 4);

            if (curFuelTicks > FuelTicks)
            {
                DeltaFuel((short)(FuelTicks - curFuelTicks));
                if (curFuelTicks > 0x00FF)
                {
                    FuelDistX = 0;
                    FuelDistExtra = (ushort)(hyperDist & ((1 << 4) - 1));
                    FuelDistY = 0;
                    curFuelTicks = 0;
                }
                FuelTicks = (byte)curFuelTicks;
            }
        }
    }

    // DeltaSISGauges_fuelDelta (sis.c), without the drawing.
    private void DeltaFuel(short delta)
    {
        if (delta == 0)
            return;
        if (delta < 0 && Fuel <= (uint)-delta)
            Fuel = 0;
        else
        {
            Fuel = (uint)(Fuel + delta);
            if (Fuel > FuelCapacity)
                Fuel = FuelCapacity;
        }
    }
}
