// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0
// (src/uqm/ships/lastbat/lastbat.c: comet_preprocess, comet_collision,
// spawn_comet, turret_preprocess, gate_collision, gate_preprocess,
// generator_death, generator_preprocess, generator_collision,
// sentinel_preprocess, sentinel_collision, samatra_intelligence,
// samatra_postprocess, samatra_preprocess, init_samatra), Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Uqm;

namespace Crateris.Core.Combat;

/// <summary>
/// lastbat.c: the Sa-Matra, the last battle's enemy (endgame item 3). It
/// fights only there (<see cref="Battle.LastBattle"/>), on side 1, alone:
/// it sits at the arena's centre, can't move or turn, and its crew never
/// changes. On its first frame it places eight generators round itself
/// (UQM's offsets from the centre, on its special sheet's frames 0 to 9),
/// its turret (the furnace, the ship sheet's frames 1 to 10) and its gate
/// (the ship sheet's frames from 11). While any generator lives it
/// launches yellow comets (up to 3 at once, homing, each spawning the next
/// as it fades, the weapon sheet's frames 24 to 29) and green sentinels
/// (up to 4, chasing a player ship and knocking it back, or going home,
/// frames 0 to 5, their deaths 6 to 11), and its gate hurts a player ship
/// touching it (1 a frame) and destroys players' shots. With every
/// generator gone the gate turns black and solid; the bomb's carrier
/// touching it ends the battle (<see cref="Battle.GateReachedBy"/>).
/// <para>
/// UQM keeps its counts in its characteristics: the generators left in
/// max_thrust (num_generators), the comets and sentinels in weapon_wait
/// and special_wait (cleared each frame, counted up by those alive). Its
/// elements touch only side 0's (RPG_PLAYER_NUM: every player's here).
/// </para>
/// <para>
/// Co-op: the gate takes only the bomb's carrier, the host's flagship
/// flown as itself (<see cref="SisShip.BombCarrier"/>: UQM's BOMB_CARRIER
/// is a game state, set as the flagship comes in with the bomb); a
/// sentinel's target whose crew is gone gives way to another player's ship
/// with crew chosen at random, one draw of the battle's generator when
/// there are two or more (<see cref="Battle.RetargetDeadTargetAtRandom"/>,
/// the owner's decision on endgame reading (q)), where other shots that keep
/// their target take the nearest (<see cref="Battle.DropDeadTarget"/>,
/// stage 4b decision 6). With one such ship it is tracked as now, nothing
/// drawn; a one-player battle has no other ship, so the target is kept and
/// nothing drawn, as UQM's.
/// </para>
/// </summary>
public sealed class SaMatraShip : IShipCode
{
    public const string Id = "lastbat";

    // samatra_preprocess's offs[]: each generator's place from the centre, in pixels.
    private static readonly (int X, int Y)[] GeneratorOffsets =
    {
        (-127 - 9, -53 + 18), (-38 - 9, -88 + 18), (44 - 9, -85 + 18), (127 - 9, -60 + 18),
        (124 - 9, 28 + 18), (73 - 9, 61 + 18), (-87 - 9, 58 + 18), (-136 - 9, 29 + 18),
    };

    // RPG_PLAYER_NUM and NPC_PLAYER_NUM: the players' side and the Sa-Matra's.
    private const int PlayersSide = 0, SaMatrasSide = 1;

    // A comet's or the gate's mass against anything but a ship: enough to destroy a shot.
    private const int ShotMass = 50;

    // The comet's frames: from the first, solid, to the last.
    private const int CometFrame = 24, CometLastFrame = 29;

    // The generator's frames alive, and the frame its death starts after.
    private const int GeneratorFrames = 10;

    // The turret's frames (1 to 10) and the gate's first.
    private const int TurretFrames = 10, GateFrame = 11;

    // A sentinel's frames, and its death's first and length.
    private const int SentinelFrames = 6, SentinelDeathFrame = 6, SentinelDeathLife = 6;

    // (ONE_SECOND / BATTLE_FRAME_RATE) >> 1: how long a sentinel waits after knocking a ship back.
    private const int SentinelRecoilWait = 24 >> 1;

    // A generator's death: frames 9 to 21, a frame every other.
    private const int GeneratorDeathSteps = 12;

    private readonly ShipDescription _description;
    private readonly Views? _hull, _weapon, _generator;

    /// <param name="description">The Sa-Matra's description (data/ships.json's lastbat).</param>
    /// <param name="hull">Its ship sheets (ship_data.ship): the hull, the turret's and the gate's frames.</param>
    /// <param name="weapon">Its weapon's sheets (ship_data.weapon): the sentinels' and comets' frames.</param>
    /// <param name="generator">Its special's sheets (ship_data.special): the generators' frames.</param>
    public SaMatraShip(ShipDescription description, Views? hull, Views? weapon, Views? generator)
    {
        _description = RaceShips.Check(description, Id);
        _hull = hull;
        _weapon = weapon;
        _generator = generator;
    }

    // lastbat.c's #defines, and its elements' functions, one of each a
    // battle (sentinel_collision tells another sentinel by its preprocess_func).
    private sealed class Kit
    {
        public int WeaponWait, SpecialWait, ShipMass, CometDamage, CometHits, CometSpeed, CometLife, CometTurnWait,
            MaxComets, CometOffset, SentinelSpeed, SentinelLife, SentinelOffset, SentinelHits, SentinelDamage,
            TrackWait, AnimationWait, RecoilVelocity, MaxRecoilVelocity, MaxSentinels, GateDamage, GateHits,
            GeneratorHits, MaxGenerators, TurretWait;

        public ElementProcess CometPreprocess = null!, SentinelPreprocess = null!, GeneratorPreprocess = null!,
            GeneratorDeath = null!, TurretPreprocess = null!, GatePreprocess = null!;

        public ElementCollision CometCollision = null!, SentinelCollision = null!, GeneratorCollision = null!,
            GateCollision = null!;
    }

    /// <summary>
    /// init_samatra: samatra_desc with its sheets and lastbat.c's battle
    /// code. Refused (an <see cref="InvalidOperationException"/>) outside
    /// the last battle or on side 0: it's placed and spared as the last
    /// battle's side 1.
    /// </summary>
    public RaceDesc Load(Battle battle, Starship starship)
    {
        if (!battle.LastBattle || starship.PlayerNr != SaMatrasSide)
            throw new InvalidOperationException("the Sa-Matra fights only as the last battle's side 1");
        var d = _description;
        var rd = RaceShips.NewRaceDesc(d, _hull, _weapon, _generator);
        var k = new Kit
        {
            WeaponWait = d.Define("WEAPON_WAIT"), SpecialWait = d.Define("SPECIAL_WAIT"), ShipMass = d.Define("SHIP_MASS"),
            CometDamage = d.Define("COMET_DAMAGE"), CometHits = d.Define("COMET_HITS"), CometSpeed = d.Define("COMET_SPEED"),
            CometLife = d.Define("COMET_LIFE"), CometTurnWait = d.Define("COMET_TURN_WAIT"),
            MaxComets = d.Define("MAX_COMETS"), CometOffset = d.Define("COMET_OFFSET"),
            SentinelSpeed = d.Define("SENTINEL_SPEED"), SentinelLife = d.Define("SENTINEL_LIFE"),
            SentinelOffset = d.Define("SENTINEL_OFFSET"), SentinelHits = d.Define("SENTINEL_HITS"),
            SentinelDamage = d.Define("SENTINEL_DAMAGE"), TrackWait = d.Define("TRACK_WAIT"),
            AnimationWait = d.Define("ANIMATION_WAIT"), RecoilVelocity = d.Define("RECOIL_VELOCITY"),
            MaxRecoilVelocity = d.Define("MAX_RECOIL_VELOCITY"), MaxSentinels = d.Define("MAX_SENTINELS"),
            GateDamage = d.Define("GATE_DAMAGE"), GateHits = d.Define("GATE_HITS"),
            GeneratorHits = d.Define("GENERATOR_HITS"), MaxGenerators = d.Define("MAX_GENERATORS"),
            TurretWait = d.Define("TURRET_WAIT"),
        };
        if (k.MaxGenerators != GeneratorOffsets.Length)
            throw new InvalidDataException($"lastbat has {k.MaxGenerators} generators, but {GeneratorOffsets.Length} places for them");
        k.CometPreprocess = e => CometPreprocess(battle, e, k);
        k.SentinelPreprocess = e => SentinelPreprocess(battle, e, k);
        k.GeneratorPreprocess = e => GeneratorPreprocess(e, k);
        k.GeneratorDeath = GeneratorDeath;
        k.TurretPreprocess = e => TurretPreprocess(e, k);
        k.GatePreprocess = e => GatePreprocess(e, k);
        k.CometCollision = (e0, at0, e1, at1) => CometCollision(battle, e0, at0, e1, at1, k);
        k.SentinelCollision = (e0, at0, e1, at1) => SentinelCollision(battle, e0, at0, e1, at1, k);
        k.GeneratorCollision = GeneratorCollision;
        k.GateCollision = (e0, at0, e1, at1) => GateCollision(battle, e0, at0, e1, at1, k);

        rd.Preprocess = e => Preprocess(battle, e, k);
        rd.Postprocess = e => Postprocess(battle, e, k);
        // samatra_intelligence: the stock AI, which never flies it (computer_intelligence gives no input in the last battle).
        rd.Intelligence = (ship, concerns, count) => battle.ShipIntelligence(ship, concerns, count);
        return rd;
    }

    // comet_preprocess: a frame on each frame, living on until the last;
    // reaching 25 it counts itself, spawns the next comet where it is, goes
    // non-solid and slows to half.
    private static void CometPreprocess(Battle battle, Element e, Kit k)
    {
        int frameIndex = e.Current.Frame.Index + 1;
        if (frameIndex < CometLastFrame)
        {
            if (frameIndex == CometFrame + 1)
            {
                ++e.Parent!.RaceDesc!.Characteristics.WeaponWait;
                SpawnComet(battle, e, k);
                e.StateFlags |= ElementFlags.NonSolid;
                var (dx, dy) = e.Velocity.Current();
                e.Velocity.SetComponents((short)(dx / 2), (short)(dy / 2));
            }
            ++e.LifeSpan;
        }
        e.Next.Frame = e.Current.Frame.SetAbs(frameIndex);
        e.StateFlags |= ElementFlags.Changing;
    }

    // comet_collision: only against a player's element; 2 damage to a
    // ship, which it passes through unharmed (no blast), destroying anything
    // else; a comet gone is counted off.
    private static void CometCollision(Battle battle, Element e0, (short X, short Y) at0, Element e1,
        (short X, short Y) at1, Kit k)
    {
        if (e1.PlayerNr != PlayersSide)
            return;
        bool ship = (e1.StateFlags & ElementFlags.PlayerShip) != 0;
        e0.MassPoints = (byte)(ship ? k.CometDamage : ShotMass);
        ushort oldHits = e0.HitPoints;
        ushort oldLife = e0.LifeSpan;
        var blast = battle.WeaponCollision(e0, at0, e1, at1);
        if (ship)
        {
            e0.HitPoints = oldHits;
            e0.LifeSpan = oldLife;
            e0.StateFlags &= ~(ElementFlags.Disappearing | ElementFlags.NonSolid | ElementFlags.Collision);
            if (blast != null)
            {
                battle.List.Remove(blast);
                battle.List.Free(blast);
            }
        }
        if ((e0.StateFlags & ElementFlags.Disappearing) != 0)
            --e0.Parent!.RaceDesc!.Characteristics.WeaponWait;
    }

    // spawn_comet: a comet where the element is: from the Sa-Matra at speed
    // a random way, from a comet with its speed and hits; then a turn
    // towards its target (the nearest player ship, kept once chosen) every
    // COMET_TURN_WAIT + 1 frames.
    private static Element? SpawnComet(Battle battle, Element e, Kit k)
    {
        var starShip = e.Parent!;
        var block = new MissileBlock
        {
            Cx = e.Next.X, Cy = e.Next.Y, FrameArray = starShip.RaceDesc!.Weapon!, Face = 0, Index = CometFrame,
            Sender = e.PlayerNr, Flags = ElementFlags.IgnoreSimilar, PixOffs = 0, Speed = 0,
            HitPoints = (short)k.CometHits, Damage = (short)k.CometDamage, Life = (ushort)k.CometLife,
            PreprocessFunc = k.CometPreprocess, BlastOffs = (short)k.CometOffset,
        };
        var comet = battle.InitializeMissile(block);
        if (comet == null)
            return null;
        battle.List.Put(comet);
        comet.CollisionFunc = k.CometCollision;
        comet.Parent = starShip;

        int facing;
        comet.TurnWait = e.TurnWait;
        comet.Target = e.Target;
        if ((e.StateFlags & ElementFlags.PlayerShip) != 0)
        {
            comet.TurnWait = 0;
            facing = (ushort)battle.Random.Next("spawn_comet");
            comet.Velocity.SetVector(k.CometSpeed, facing);
        }
        else
        {
            comet.Velocity = e.Velocity;
            comet.HitPoints = e.HitPoints;
            facing = UqmMath.AngleToFacing(comet.Velocity.TravelAngle);
        }

        if (comet.TurnWait != 0)
            --comet.TurnWait;
        else
        {
            ushort f = UqmMath.NormalizeFacing(facing);
            if (battle.TrackShip(comet, ref f) > 0)
                comet.Velocity.SetVector(k.CometSpeed, f);
            comet.TurnWait = (byte)k.CometTurnWait;
        }
        return comet;
    }

    // turret_preprocess: the furnace's next frame, 1 to 10, every TURRET_WAIT + 1 frames.
    private static void TurretPreprocess(Element e, Kit k)
    {
        if (e.TurnWait > 0)
            --e.TurnWait;
        else
        {
            e.Next.Frame = e.Current.Frame.SetAbs(e.Current.Frame.Index % TurretFrames + 1);
            e.StateFlags |= ElementFlags.Changing;
            e.TurnWait = (byte)k.TurretWait;
        }
    }

    // gate_collision: only against a player's element. With every generator
    // gone it's solid to them, and the bomb's carrier touching it black ends
    // the battle; before, it does a ship 1 damage, destroys anything else,
    // and stays as it was (its hits back, no blast).
    private static void GateCollision(Battle battle, Element e0, (short X, short Y) at0, Element e1,
        (short X, short Y) at1, Kit k)
    {
        if (e1.PlayerNr != PlayersSide)
            return;
        bool ship = (e1.StateFlags & ElementFlags.PlayerShip) != 0;
        if (e0.Parent!.RaceDesc!.Characteristics.MaxThrust == 0)
        {
            if ((e1.StateFlags & ElementFlags.FiniteLife) == 0)
                e0.StateFlags |= ElementFlags.Collision;
            // Co-op: BOMB_CARRIER is the host's flagship's, flown as itself.
            if (ship && e0.Prim == PrimType.StampFill && e1.Parent is { Code: SisShip { BombCarrier: true } } carrier)
                battle.ReachGate(carrier);
        }
        else
        {
            e0.MassPoints = (byte)(ship ? k.GateDamage : ShotMass);
            e0.HitPoints = (ushort)k.GateHits;
            var blast = battle.WeaponCollision(e0, at0, e1, at1);
            e0.StateFlags &= ~(ElementFlags.Disappearing | ElementFlags.NonSolid | ElementFlags.Collision);
            e0.LifeSpan = Battle.NormalLife;
            if (blast != null)
            {
                battle.List.Remove(blast);
                battle.List.Free(blast);
            }
        }
    }

    // gate_preprocess: with every generator gone, the gate becomes solid as
    // a ship of the most mass, for good, drawn black; before, it lives on,
    // cycling through its frames from 11.
    private static void GatePreprocess(Element e, Kit k)
    {
        if (e.Parent!.RaceDesc!.Characteristics.MaxThrust == 0)
        {
            e.MassPoints = (byte)k.ShipMass;
            e.StateFlags &= ~ElementFlags.FiniteLife;
            e.LifeSpan = Battle.NormalLife + 1;
            e.PreprocessFunc = null;
            e.PrimColor = Battle.Rgb15(0x00, 0x00, 0x00);   // BLACK_COLOR
            e.Prim = PrimType.StampFill;
        }
        else
        {
            ++e.LifeSpan;
            e.Next.Frame = e.Current.Frame.Inc();
            if (e.Next.Frame.Index == 0)
                e.Next.Frame = e.Next.Frame.SetAbs(GateFrame);
            e.StateFlags |= ElementFlags.Changing;
        }
    }

    // generator_death: a generator destroyed is counted off, goes
    // non-solid, and breaks up through frames 9 to 21, a frame every other.
    private static void GeneratorDeath(Element e)
    {
        if ((e.StateFlags & ElementFlags.FiniteLife) == 0)
        {
            --e.Parent!.RaceDesc!.Characteristics.MaxThrust;
            e.StateFlags |= ElementFlags.FiniteLife | ElementFlags.NonSolid;
            e.PreprocessFunc = null;
            e.TurnWait = GeneratorDeathSteps;
            e.ThrustWait = 0;
            e.Current.Frame = e.Current.Frame.SetAbs(GeneratorFrames - 1);
        }

        if (e.ThrustWait != 0)
        {
            --e.ThrustWait;
            e.StateFlags &= ~ElementFlags.Disappearing;
            e.StateFlags |= ElementFlags.Changing;
            ++e.LifeSpan;
        }
        else if (e.TurnWait-- != 0)
        {
            e.StateFlags &= ~ElementFlags.Disappearing;
            e.StateFlags |= ElementFlags.Changing;
            ++e.LifeSpan;
            e.Next.Frame = e.Current.Frame.Inc();
            e.ThrustWait = 1;
        }
    }

    // generator_preprocess: its frames 0 to 9 in turn, slower as it's hurt,
    // still once it's down to 5 hits or fewer.
    private static void GeneratorPreprocess(Element e, Kit k)
    {
        if (e.TurnWait > 0)
            --e.TurnWait;
        else if ((e.TurnWait = (byte)((k.GeneratorHits - e.HitPoints) / 5)) < 3)
        {
            e.Next.Frame = e.Current.Frame.SetAbs((e.Current.Frame.Index + 1) % GeneratorFrames);
            e.StateFlags |= ElementFlags.Changing;
        }
    }

    // generator_collision: anything but a short-lived element bounces off it.
    private static void GeneratorCollision(Element e0, (short X, short Y) at0, Element e1, (short X, short Y) at1)
    {
        if ((e1.StateFlags & ElementFlags.FiniteLife) == 0)
            e0.StateFlags |= ElementFlags.Collision;
    }

    // sentinel_preprocess: a sentinel counts itself, lives on, spins through
    // frames 0 to 5; every TRACK_WAIT + 1 frames it turns a step towards
    // where its target will be (the nearest player ship, kept once chosen;
    // co-op, one whose crew is gone gives way to one with crew at random),
    // or home to the Sa-Matra when it's further from home than the target
    // is; non-solid after knocking a ship back, it sets off a random way.
    private static void SentinelPreprocess(Battle battle, Element e, Kit k)
    {
        var starShip = e.Parent!;
        ++starShip.RaceDesc!.Characteristics.SpecialWait;
        ++e.LifeSpan;

        if (e.ThrustWait != 0)
            --e.ThrustWait;
        else
        {
            e.Next.Frame = e.Current.Frame.SetAbs((e.Current.Frame.Index + 1) % SentinelFrames);
            e.StateFlags |= ElementFlags.Changing;
            e.ThrustWait = (byte)k.AnimationWait;
        }

        if (e.TurnWait > 0)
        {
            --e.TurnWait;
            return;
        }

        int facing;
        if ((e.StateFlags & ElementFlags.NonSolid) == 0)
            facing = UqmMath.AngleToFacing(e.Velocity.TravelAngle);
        else
        {
            e.StateFlags &= ~ElementFlags.NonSolid;
            facing = (ushort)battle.Random.Next("sentinel_preprocess");
            e.Velocity.SetVector(k.SentinelSpeed, facing);
        }
        facing = UqmMath.NormalizeFacing(facing);
        // Co-op: a kept target whose crew is gone gives way to a player's ship with crew chosen at random
        // (the owner's decision on endgame reading (q)); with only one, it is dropped and tracked again below.
        battle.RetargetDeadTargetAtRandom(e, "sentinel_preprocess");
        battle.RetargetAfterDeadTarget(e, "sentinel_preprocess");
        if (e.Target == null)
        {
            ushort f = (ushort)facing;
            battle.TrackShip(e, ref f);
        }

        Element? target;
        if (e.Target == null)
            target = starShip.Ship;
        else if (starShip.Ship == null)
            target = e.Target;
        else
        {
            var home = starShip.Ship;
            var enemy = e.Target;
            // UQM's raw differences, measured across the seam where contact is (row 49, audit finding F22).
            short dx0 = battle.SeamDeltaX(home.Current.X - e.Current.X), dy0 = battle.SeamDeltaY(home.Current.Y - e.Current.Y);
            short dx1 = battle.SeamDeltaX(home.Current.X - enemy.Current.X), dy1 = battle.SeamDeltaY(home.Current.Y - enemy.Current.Y);
            target = (long)dx0 * dx0 + (long)dy0 * dy0 > (long)dx1 * dx1 + (long)dy1 * dy1 ? home : enemy;
        }

        if (target != null)
        {
            short dx = battle.WrapDeltaX(target.Current.X - e.Current.X);
            short dy = battle.WrapDeltaY(target.Current.Y - e.Current.Y);
            ushort numFrames = Battle.WorldToTurn(UqmMath.SquareRoot((uint)((long)dx * dx + (long)dy * dy)));
            if (numFrames == 0)
                numFrames = 1;
            var targetVelocity = target.Velocity;
            (dx, dy) = targetVelocity.Next(numFrames);
            dx = battle.WrapDeltaX(target.Current.X + dx - e.Current.X);
            dy = battle.WrapDeltaY(target.Current.Y + dy - e.Current.Y);

            int turn = UqmMath.NormalizeFacing(UqmMath.AngleToFacing(UqmMath.ArcTan(dx, dy)) - facing);
            if (turn > 0)
            {
                if (turn <= UqmMath.AngleToFacing(UqmMath.HalfCircle))
                    ++facing;
                else
                    --facing;
            }
            e.Velocity.SetVector(k.SentinelSpeed, facing);
        }

        e.TurnWait = (byte)k.TrackWait;
    }

    // sentinel_collision: against another sentinel, a bounce away from it;
    // against anything not the Sa-Matra's, the hit, and a player ship with
    // crew (not a planet) knocked back along the sentinel's way, the
    // sentinel surviving it and waiting; a sentinel gone is counted off and
    // breaks up on its own frames.
    private static void SentinelCollision(Battle battle, Element e0, (short X, short Y) at0, Element e1,
        (short X, short Y) at1, Kit k)
    {
        if (e1.PlayerNr == SaMatrasSide)
        {
            if (e0.PreprocessFunc == e1.PreprocessFunc
                && (e0.StateFlags & ElementFlags.DefyPhysics) == 0
                && (at0.X != e0.Intersect.OriginX || at0.Y != e0.Intersect.OriginY))
            {
                // The contact points across the seam where contact is tested so (row 49, audit finding F22).
                int angle = UqmMath.ArcTan(battle.SeamDisplayDeltaX(at0.X - at1.X), battle.SeamDisplayDeltaY(at0.Y - at1.Y));
                int speed = Velocity.WorldToVelocity(k.SentinelSpeed);
                e0.Velocity.SetComponents(UqmMath.Cosine(angle, speed), UqmMath.Sine(angle, speed));
                e0.TurnWait = (byte)k.TrackWait;
                e0.StateFlags |= ElementFlags.Collision | ElementFlags.DefyPhysics;
            }
            return;
        }

        ushort oldHits = e0.HitPoints;
        ushort oldLife = e0.LifeSpan;
        e0.BlastOffset = 0;
        var blast = battle.WeaponCollision(e0, at0, e1, at1);
        e0.ThrustWait = 0;

        if ((e1.StateFlags & ElementFlags.PlayerShip) != 0
            && e1.CrewLevel != 0
            && !Battle.GravityMass(e1.MassPoints + 1))
        {
            e0.LifeSpan = oldLife;
            e0.HitPoints = oldHits;
            e0.StateFlags &= ~ElementFlags.Disappearing;
            e0.StateFlags |= ElementFlags.DefyPhysics;
            e0.TurnWait = SentinelRecoilWait;

            var starShip = e1.Parent!;
            starShip.CurStatusFlags &= ~(StatusFlags.ShipAtMaxSpeed | StatusFlags.ShipBeyondMaxSpeed);
            if (e1.TurnWait < Battle.CollisionTurnWait)
                e1.TurnWait += Battle.CollisionTurnWait;
            if (e1.ThrustWait < Battle.CollisionThrustWait)
                e1.ThrustWait += Battle.CollisionThrustWait;

            int angle = e0.Velocity.TravelAngle;
            e1.Velocity.Delta(UqmMath.Cosine(angle, k.RecoilVelocity), UqmMath.Sine(angle, k.RecoilVelocity));
            var (dx, dy) = e1.Velocity.Current();
            if ((long)dx * dx + (long)dy * dy > (long)k.MaxRecoilVelocity * k.MaxRecoilVelocity)
            {
                angle = UqmMath.ArcTan(dx, dy);
                e1.Velocity.SetComponents(UqmMath.Cosine(angle, k.MaxRecoilVelocity),
                    UqmMath.Sine(angle, k.MaxRecoilVelocity));
            }

            e0.Velocity.Zero();
        }

        if ((e0.StateFlags & ElementFlags.Disappearing) != 0)
        {
            --e0.Parent!.RaceDesc!.Characteristics.SpecialWait;
            if (blast != null)
            {
                blast.LifeSpan = SentinelDeathLife;
                blast.Current.Frame = blast.Current.FrameArray![0].SetAbs(SentinelDeathFrame);
            }
        }
    }

    // samatra_postprocess: while any generator lives, a comet when the
    // weapon's counter is down and fewer than three are about, and a
    // sentinel when the special's is and fewer than four are.
    private static void Postprocess(Battle battle, Element e, Kit k)
    {
        var starShip = e.Parent!;
        var rd = starShip.RaceDesc!;
        if (rd.Characteristics.MaxThrust == 0)
            return;

        if (starShip.WeaponCounter == 0
            && rd.Characteristics.WeaponWait < k.MaxComets
            && SpawnComet(battle, e, k) != null)
            starShip.WeaponCounter = (byte)k.WeaponWait;

        if (starShip.SpecialCounter == 0 && rd.Characteristics.SpecialWait < k.MaxSentinels)
        {
            var block = new MissileBlock
            {
                Cx = e.Next.X, Cy = e.Next.Y, FrameArray = rd.Weapon!, Face = 0, Index = 0, Sender = e.PlayerNr,
                Flags = ElementFlags.None, PixOffs = 0, Speed = (short)k.SentinelSpeed,
                HitPoints = (short)k.SentinelHits, Damage = (short)k.SentinelDamage, Life = (ushort)k.SentinelLife,
                PreprocessFunc = k.SentinelPreprocess, BlastOffs = (short)k.SentinelOffset,
            };
            var sentinel = battle.InitializeMissile(block);
            if (sentinel != null)
            {
                sentinel.CollisionFunc = k.SentinelCollision;
                sentinel.TurnWait = (byte)(k.TrackWait + 2);
                sentinel.Parent = starShip;
                starShip.SpecialCounter = (byte)k.SpecialWait;
                battle.List.Put(sentinel);
            }
        }
    }

    // samatra_preprocess: the counts of comets and sentinels about start
    // afresh each frame (those alive count themselves); it never turns or
    // thrusts. On its first frame: the eight generators at the list's head,
    // each on a random frame; the turret and the gate after it; and its
    // first comet and sentinel half their waits away.
    private static void Preprocess(Battle battle, Element e, Kit k)
    {
        var starShip = e.Parent!;
        var rd = starShip.RaceDesc!;
        rd.Characteristics.WeaponWait = 0;
        rd.Characteristics.SpecialWait = 0;
        if ((e.StateFlags & ElementFlags.Appearing) == 0)
        {
            ++e.TurnWait;
            ++e.ThrustWait;
            return;
        }

        int centreX = battle.Size.Width >> 1, centreY = battle.Size.Height >> 1;
        for (rd.Characteristics.MaxThrust = 0; rd.Characteristics.MaxThrust < k.MaxGenerators; ++rd.Characteristics.MaxThrust)
        {
            var generator = battle.List.Alloc();
            if (generator == null)
                continue;
            var (x, y) = GeneratorOffsets[rd.Characteristics.MaxThrust];
            generator.HitPoints = (ushort)k.GeneratorHits;
            generator.MassPoints = Battle.MaxShipMass * 10;
            generator.LifeSpan = Battle.NormalLife;
            generator.PlayerNr = e.PlayerNr;
            generator.StateFlags = ElementFlags.Appearing | ElementFlags.IgnoreSimilar;
            generator.Prim = PrimType.Stamp;
            generator.Current.X = Battle.VisAlign(centreX + Battle.DisplayToWorld(x));
            generator.Current.Y = Battle.VisAlign(centreY + Battle.DisplayToWorld(y));
            generator.Current.FrameArray = rd.Special;
            generator.Current.Frame = rd.Special![0].SetAbs((byte)battle.Random.Next("samatra_preprocess") % GeneratorFrames);
            generator.PreprocessFunc = k.GeneratorPreprocess;
            generator.CollisionFunc = k.GeneratorCollision;
            generator.DeathFunc = k.GeneratorDeath;
            generator.Parent = starShip;
            battle.List.Insert(generator, battle.List.Head);
        }

        var turret = battle.List.Alloc();
        if (turret != null)
        {
            turret.HitPoints = 1;
            turret.LifeSpan = Battle.NormalLife;
            turret.PlayerNr = e.PlayerNr;
            turret.StateFlags = ElementFlags.Appearing | ElementFlags.IgnoreSimilar | ElementFlags.NonSolid;
            turret.Prim = PrimType.Stamp;
            turret.Current.X = (short)centreX;
            turret.Current.Y = (short)centreY;
            turret.Current.FrameArray = rd.Ship;
            turret.Current.Frame = rd.Ship![0].SetAbs(1);
            turret.PreprocessFunc = k.TurretPreprocess;
            turret.Parent = starShip;
            battle.List.Insert(turret, e.Successor);
        }

        var gate = battle.List.Alloc();
        if (gate != null)
        {
            gate.HitPoints = (ushort)k.GateHits;
            gate.MassPoints = (byte)k.GateDamage;
            gate.LifeSpan = 2;
            gate.PlayerNr = e.PlayerNr;
            gate.StateFlags = ElementFlags.Appearing | ElementFlags.FiniteLife | ElementFlags.IgnoreSimilar;
            gate.Prim = PrimType.Stamp;
            gate.Current.X = (short)centreX;
            gate.Current.Y = (short)centreY;
            gate.Current.FrameArray = rd.Ship;
            gate.Current.Frame = rd.Ship![0].SetAbs(GateFrame);
            gate.PreprocessFunc = k.GatePreprocess;
            gate.CollisionFunc = k.GateCollision;
            gate.Parent = starShip;
            battle.List.Insert(gate, e.Successor);
        }

        starShip.WeaponCounter = (byte)(k.WeaponWait >> 1);
        starShip.SpecialCounter = (byte)(k.SpecialWait >> 1);
    }
}
