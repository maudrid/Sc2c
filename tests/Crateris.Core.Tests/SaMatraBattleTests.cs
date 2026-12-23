// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Combat;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.Uqm;
using Crateris.Core.World;
using static Crateris.Core.Tests.WorldBattleTests;

namespace Crateris.Core.Tests;

/// <summary>
/// The Sa-Matra as a ship (docs/plans/endgame.md, item 3): the last battle
/// against UQM's own (tests/golden/battle-samatra.json, recorded by
/// tools/extract/golden/battle.c with lastbat.c linked and CurrentActivity
/// IN_LAST_BATTLE): the flagship destroying the generators and flying into
/// the black gate with the bomb (the battle ends) and without it (the gate
/// is solid), into the gate while the generators live, a fleet ship
/// against it, and comets and sentinels at a ship sitting still; every
/// frame compared, each also on the wire. And the last battle's rules: the
/// Sa-Matra alone on side 1 and nowhere else, no planet or asteroids, the
/// Sa-Matra's crew never changing, no input from the computer, the camera
/// never zoomed fully in, the world's last battle (no captain's name, won
/// by the gate, paying nothing) and --start-battle lastbat.
/// </summary>
[Trait("Topic", "combat")]
public class SaMatraBattleTests
{
    private static readonly Lazy<JsonElement> Reference = new(() => Golden.Load("battle-samatra"));
    private static readonly ShipDescriptions Ships = ShipDescriptions.Load(DataDir);

    public static IEnumerable<object[]> Battles() => BattleReplay.Names("battle-samatra");

    [ContentTheory]
    [MemberData(nameof(Battles))]
    public void TheBattleIsUqms(string name)
    {
        var reference = Reference.Value;
        var recorded = BattleReplay.Recorded(reference, name);
        var input = recorded.GetProperty("input");
        var ai = input.GetProperty("ai").EnumerateArray().Select(a => a.ValueKind == JsonValueKind.Null ? (CyborgRating?)null
            : a.GetString() == "awesome" ? CyborgRating.Awesome : throw new InvalidDataException($"a rating {a}")).ToList();
        var sis = new List<SisShip>();
        var fleets = input.GetProperty("ships").EnumerateArray().Select((s, side) =>
        {
            var (code, crew) = ShipBattleTests.Ship(s);
            if (code is SisShip flagship)
                sis.Add(flagship);
            var icons = RaceShips.Icons(BattleReplay.Ships[s.GetProperty("ship").GetString()!], r => BattleReplay.Sheets.Value.Views(r));
            // No captain's name on either side: the first ship's and the Sa-Matra's (build.c).
            return (IReadOnlyList<Starship>)new[] { new Starship(code, (short)side, crew, 0) { CaptainsNameIndex = 0, Icons = icons } };
        }).ToList();
        var shipIds = input.GetProperty("ships").EnumerateArray().Select(s => s.GetProperty("ship").GetString()!).ToArray();
        Assert.Equal(SaMatraShip.Id, shipIds[1]);

        int frame = 0;
        var battle = BattleReplay.Run(reference, name, fleets, runAwayAllowed: false, colours: true, ai, b =>
        {
            RaceShipBattleTests.OnTheWire(name, frame++, b, shipIds);
            // Its crew never changes (DeltaCrew), whatever hits it, once its first frame gives it.
            if (frame > 1 && b.Fleet(1)[0].Ship is { } samatra)
                Assert.True(samatra.CrewLevel == 1, $"{name} frame {frame - 1}: the Sa-Matra's crew is {samatra.CrewLevel}");
        }, lastBattle: true);

        // gate_collision: the bomb's carrier touching the black gate ended it.
        bool carrier = recorded.GetProperty("bomb_carrier").GetInt32() == 1;
        Assert.Equal(carrier && recorded.GetProperty("ended").GetBoolean() && sis.Count == 1, battle.GateReachedBy != null);
        if (battle.GateReachedBy != null)
            Assert.Same(fleets[0][0], battle.GateReachedBy);
        Assert.Equal(carrier, sis.Any(s => s.BombCarrier));
        ShipBattleTests.CheckFreed(reference, name, battle, sis);
    }

    private static readonly SolidGraphics Graphics = new();

    private static IShipCode Code(string id) => RaceShips.Code(Ships[id], Graphics.Views);

    private static Starship Ship(string id, int side) =>
        new(Code(id), (short)side, (ushort)Ships[id].Crew, (ushort)Ships[id].MaxCrew);

    private static Battle NewBattle(bool lastBattle, params Starship[] enemies) =>
        new(Graphics.Arena(0), new[] { (IReadOnlyList<Starship>)new[] { Ship("chmmr", 0) }, enemies }, 9, lastBattle: lastBattle);

    [Fact]
    public void TheSaMatraIsTheLastBattlesSideOneAloneAndFoughtNowhereElse()
    {
        Assert.Throws<ArgumentException>(() => NewBattle(false, Ship(SaMatraShip.Id, 1)));
        Assert.Throws<ArgumentException>(() => NewBattle(true, Ship("ilwrath", 1)));
        Assert.Throws<ArgumentException>(() => NewBattle(true, Ship(SaMatraShip.Id, 1), Ship("ilwrath", 1)));
        Assert.Throws<ArgumentException>(() => new Battle(Graphics.Arena(0),
            new[] { (IReadOnlyList<Starship>)new[] { Ship("chmmr", 0) }, new[] { Ship(SaMatraShip.Id, 1) } }, 9,
            infiniteEnemy: true, lastBattle: true));
        var battle = NewBattle(true, Ship(SaMatraShip.Id, 1));
        Assert.True(battle.LastBattle);
        Assert.Throws<ArgumentException>(() => battle.Join(Ship("ilwrath", 1)));
        // init_samatra's ship only as the last battle's side 1.
        Assert.Throws<InvalidOperationException>(() => Code(SaMatraShip.Id).Load(NewBattle(false, Ship("ilwrath", 1)), Ship(SaMatraShip.Id, 1)));
        Assert.Throws<InvalidOperationException>(() => Code(SaMatraShip.Id).Load(battle, Ship(SaMatraShip.Id, 0)));
    }

    [Fact]
    public void TheLastBattleHasNoPlanetOrAsteroidsAndTheSaMatraPlacesItsPartsAtTheCentre()
    {
        var battle = NewBattle(true, Ship(SaMatraShip.Id, 1));
        // InitShips without free_gravity_well's planet and the asteroids: the two ships alone.
        Assert.Equal(new[] { battle.Fleet(0)[0].Ship, battle.Fleet(1)[0].Ship }, battle.List.Elements);
        var samatra = battle.Fleet(1)[0].Ship!;
        Assert.Equal((battle.Size.Width >> 1, battle.Size.Height >> 1), (samatra.Current.X, samatra.Current.Y));
        Assert.Equal(0, battle.Fleet(1)[0].ShipFacing);

        // Its first frame: eight generators, the turret and the gate, all its own and unmoving.
        battle.Step(_ => BattleInput.None);
        var parts = battle.List.Elements.Where(e => e.PlayerNr == 1 && e != samatra).ToList();
        Assert.Equal(10, parts.Count);
        Assert.All(parts, p => Assert.True(p.Velocity.IsZero));
        Assert.Equal((samatra.Current.X, samatra.Current.Y), (samatra.Next.X, samatra.Next.Y));
    }

    [Fact]
    public void TheSaMatrasCrewNeverChangesAndTheComputerGivesNoInput()
    {
        var battle = NewBattle(true, Ship(SaMatraShip.Id, 1));
        battle.Step(_ => BattleInput.None);
        var samatra = battle.Fleet(1)[0].Ship!;
        ushort crew = samatra.CrewLevel;
        Assert.True(battle.DeltaCrew(samatra, -5));
        Assert.True(battle.DeltaCrew(samatra, 5));
        battle.DoDamage(samatra, 3);
        Assert.Equal(crew, samatra.CrewLevel);
        // CREW_IMMUNE: the Syreen's song takes none of it away (AbandonShip).
        var chmmr = battle.Fleet(0)[0].Ship!;
        int elements = battle.List.Elements.Count();
        battle.AbandonShip(samatra, chmmr, 5);
        Assert.Equal(elements, battle.List.Elements.Count());
        Assert.Equal(crew, samatra.CrewLevel);
        // Elsewhere crew is crew.
        Assert.True(battle.DeltaCrew(chmmr, -5));
        Assert.Equal(Ships["chmmr"].Crew - 5, chmmr.CrewLevel);

        // intel.c: no input from the computer in the last battle, for either side.
        Assert.Equal(BattleInput.None, battle.ComputerIntelligence(battle.Fleet(0)[0]));
        Assert.Equal(BattleInput.None, battle.ComputerIntelligence(battle.Fleet(1)[0]));
    }

    [Fact]
    public void TheCameraNeverZoomsFullyIn()
    {
        // The ships together: the step zoom a step out, the smooth zoom at least 2x.
        Assert.Equal(0, Battle.CalcReduction(BattleZoom.Step, 0, 0, 0));
        Assert.Equal(1, Battle.CalcReduction(BattleZoom.Step, 0, 0, 0, lastBattle: true));
        Assert.True(Battle.CalcReduction(BattleZoom.Smooth, 1 << 8, 0, 0) < 2 << 8);
        Assert.Equal(2 << 8, Battle.CalcReduction(BattleZoom.Smooth, 1 << 8, 0, 0, lastBattle: true));
        // Far apart, as anywhere.
        Assert.Equal(Battle.CalcReduction(BattleZoom.Step, 2, 3000, 3000), Battle.CalcReduction(BattleZoom.Step, 2, 3000, 3000, lastBattle: true));
        Assert.Equal(Battle.CalcReduction(BattleZoom.Smooth, 4 << 8, 3000, 3000),
            Battle.CalcReduction(BattleZoom.Smooth, 4 << 8, 3000, 3000, lastBattle: true));
    }

    [Fact]
    public void TheWorldsLastBattleIsAgainstTheSaMatraAloneAndNowhereElse()
    {
        var last = new BattleStart(PaysSalvage: false, LastBattle: true);
        Assert.Throws<ArgumentException>(() => NewWorld().StartBattle("host", EnemyFleet.Of(SaMatraShip.Id)));
        Assert.Throws<ArgumentException>(() => NewWorld().StartBattle("host", EnemyFleet.Of(Ilwrath), last));
        Assert.Throws<ArgumentException>(() => NewWorld().StartBattle("host", EnemyFleet.Of(SaMatraShip.Id, SaMatraShip.Id), last));
        Assert.Throws<ArgumentException>(() => NewWorld().StartBattle("host", EnemyFleet.InfiniteOf(SaMatraShip.Id), last));
        Assert.DoesNotContain(SaMatraShip.Id, BattleKit.Enemies);
        Assert.Contains(Ships[SaMatraShip.Id], BattleKit.Fighters(Ships));

        var world = NewWorld();
        var wb = world.StartBattle("host", EnemyFleet.Of(SaMatraShip.Id), last);
        Assert.True(wb.Battle.LastBattle);
        Assert.IsType<SaMatraShip>(wb.Enemy.Code);
        Assert.Equal(0, wb.Enemy.CaptainsNameIndex);
    }

    [ContentFact]
    public void ReachingTheBlackGateWinsTheLastBattlePayingNothing()
    {
        var world = InSol();
        world.MakeBombShip();
        var wb = world.StartBattle("host", EnemyFleet.Of(SaMatraShip.Id), new BattleStart(PaysSalvage: false, LastBattle: true));
        var flagship = wb.FighterOf("host")!.Starship;
        Assert.True(Assert.IsType<SisShip>(flagship.Code).BombCarrier);
        for (int i = 0; i < 60 && !Warped(wb.Battle); ++i)
            Run(world, 1);
        Assert.Null(wb.Outcome);
        wb.Battle.ReachGate(flagship);
        Run(world, 1);
        Assert.Equal(BattleOutcome.Won, wb.Outcome);
        Assert.Equal(0u, wb.SalvagePaid);
    }

    [ContentFact]
    public void TheGatesWinNeedsTheCarrierAliveWhateverTheOthers()
    {
        // A guest joined and alive; the host's flagship, the bomb's carrier, touches the black gate: alive, the
        // battle is won, the victory (endgame item 6); in the frame its last crew goes, UQM's WON_LAST_BATTLE needs
        // the flagship's crew (comm.c), so the game is over, lost.
        foreach (bool dying in new[] { false, true })
        {
            var host = NewHost();
            host.StartBombShip();
            host.StartBattle(SaMatraShip.Id);
            host.Hello(1, "g1", "Guest 1", Net.Protocol.Version);
            var wb = WreckTests.JoinedInSol(host, "g1");
            var world = host.World;
            Assert.Equal(new[] { "host", "g1" }, wb.Fighters.Select(f => f.Player.Id));
            var flagship = wb.FighterOf("host")!.Starship;
            if (dying)
                wb.Battle.DoDamage(flagship.Ship!, (short)flagship.Ship!.CrewLevel);
            wb.Battle.ReachGate(flagship);
            Run(world, 1);
            Assert.Same(flagship, wb.Battle.GateReachedBy);
            Assert.Equal(dying ? BattleOutcome.Lost : BattleOutcome.Won, wb.Outcome);
            Assert.Equal(BattleExit.Fought, wb.FighterOf("g1")!.Exit);
            Assert.True(world.GameOver);
            Assert.Equal((!dying, dying ? GameLoss.FlagshipLost : GameLoss.None), (world.Won, world.Loss));
        }
    }

    [ContentFact]
    public void StartBattleLastbatStartsTheLastBattleWithOrWithoutTheBomb()
    {
        foreach (bool bomb in new[] { false, true })
        {
            var host = NewHost();
            if (bomb)
                host.StartBombShip();
            Assert.Equal("Starting in the last battle against the Sa-Matra by Earth" + (bomb ? ", carrying the bomb" : ", without the bomb"),
                host.StartBattle(" lastbat "));
            var wb = Assert.Single(host.World.Battles);
            Assert.True(wb.Battle.LastBattle);
            Assert.False(wb.Start.PaysSalvage);
            Assert.Equal(bomb, Assert.IsType<SisShip>(wb.FighterOf("host")!.Starship.Code).BombCarrier);
        }
        Assert.Throws<ArgumentException>(() => NewHost().StartBattle("lastbat,ilwrath"));
    }

    // ------------------------------------------------------------ several players' ships

    // A flagship with a gun in the nose, two thrusters and jets and a crew pod, the bomb's carrier or not.
    private static Starship Flagship(Func<IReadOnlyList<string?>, Views?> views, bool bomb, int crew = 40)
    {
        var modules = Enumerable.Repeat(ShipModules.EmptyModule, ShipModules.ModuleSlotCount).ToArray();
        modules[2] = ShipModules.CrewPod;
        modules[15] = ShipModules.GunWeapon;
        var loadout = new SisLoadout(
            Enumerable.Range(0, ShipModules.DriveSlotCount).Select(i => i < 2 ? ShipModules.FusionThruster : ShipModules.EmptyDrive).ToArray(),
            Enumerable.Range(0, ShipModules.JetSlotCount).Select(i => i < 2 ? ShipModules.TurningJets : ShipModules.EmptyJet).ToArray(),
            modules, crew, carriesBomb: bomb);
        var d = Ships[ShipDescriptions.Flagship];
        return new Starship(new SisShip(d, views(d.Graphics.Ship), views(d.Graphics.Weapon), loadout), 0, 0, 0);
    }

    private static Starship RaceShip(Func<IReadOnlyList<string?>, Views?> views, string id, int side) =>
        new(RaceShips.Code(Ships[id], views), (short)side, (ushort)Ships[id].Crew, (ushort)Ships[id].MaxCrew);

    // The last battle of several players' ships: the host's armada (a Chmmr picked first, its flagship, the
    // bomb's carrier, waiting) and a guest's flagship joined, every ship warped in.
    private static (Battle Battle, Starship Escort, Starship Carrier, Starship Guest) SeveralPlayers(
        Func<IReadOnlyList<string?>, Views?> views, BattleArena arena, uint seed, ArenaSize? size = null)
    {
        var escort = RaceShip(views, "chmmr", 0);
        var carrier = Flagship(views, bomb: true);
        var armada = new Armada(new[] { escort }, carrier);
        var battle = new Battle(arena, new[] { armada.Ships, new[] { RaceShip(views, SaMatraShip.Id, 1) } }, seed, size: size,
            lastBattle: true);
        Assert.True(battle.Pick(escort));
        var guest = Flagship(views, bomb: false);
        Assert.True(battle.Join(guest));
        bool Warped() => battle.Fleet(0).Where(s => s.Ship != null).All(In);
        for (int i = 0; i < 200 && !Warped(); ++i)
            battle.Step(_ => BattleInput.None);
        Assert.True(Warped(), "every ship warped in");
        return (battle, escort, carrier, guest);
    }

    // A ship warped in: drawn and solid.
    private static bool In(Starship s) =>
        s.Ship is { Prim: PrimType.Stamp } e && (e.StateFlags & (ElementFlags.Appearing | ElementFlags.NonSolid)) == 0;

    private static bool Sheet(Element e, string sheet) => e.Current.Frame.Sheet?.Id.StartsWith($"ship.samatra.graphics.{sheet}") == true;

    private static Element Gate(Battle battle) =>
        battle.List.Elements.Single(e => e.PlayerNr == 1 && Sheet(e, "samatra") && e.Current.Frame.Index >= 11);

    private static IEnumerable<Element> Sentinels(Battle battle) =>
        battle.List.Elements.Where(e => e.PlayerNr == 1 && Sheet(e, "sentinel") && e.Current.Frame.Index < 6
                                        && (e.StateFlags & ElementFlags.Disappearing) == 0);

    // An element put at a place moving dx, dy world units a frame, its contact test starting there.
    private static void Put(Battle battle, Element e, int x, int y, int dx = 0, int dy = 0)
    {
        e.Current.X = e.Next.X = (short)battle.WrapX(x);
        e.Current.Y = e.Next.Y = (short)battle.WrapY(y);
        e.Intersect.OriginX = e.Intersect.EndX = Battle.WorldToDisplay(e.Current.X);
        e.Intersect.OriginY = e.Intersect.EndY = Battle.WorldToDisplay(e.Current.Y);
        e.Velocity.SetComponents((short)Velocity.WorldToVelocity(dx), (short)Velocity.WorldToVelocity(dy));
    }

    // Every generator destroyed (15 hits each), and frames until the gate is black.
    private static void DestroyTheGenerators(Battle battle)
    {
        var generators = battle.List.Elements.Where(e => e.PlayerNr == 1 && Sheet(e, "generator")).ToList();
        Assert.Equal(8, generators.Count);
        foreach (var g in generators)
            battle.DoDamage(g, 15);
        for (int i = 0; i < 40 && Gate(battle).Prim != PrimType.StampFill; ++i)
            battle.Step(_ => BattleInput.None);
        Assert.Equal(PrimType.StampFill, Gate(battle).Prim);
        Assert.Equal(0, battle.Fleet(1)[0].RaceDesc!.Characteristics.MaxThrust);
    }

    // The ship flown straight up into the gate from under it (lastbat.c's gate image: 87 by 10 pixels from
    // (-58, 62) by the Sa-Matra's place): true once it has touched it (bounced back down, or the battle over).
    private static bool IntoTheGate(Battle battle, Starship ship)
    {
        var gate = Gate(battle);
        var e = ship.Ship!;
        Put(battle, e, gate.Current.X - 58, gate.Current.Y + 288 + 200, dy: -24);
        for (int i = 0; i < 30 && battle.InBattle; ++i)
        {
            battle.Step(_ => BattleInput.None);
            if (e.Velocity.Current().dy > 0)
                return true;
        }
        return !battle.InBattle;
    }

    [ContentFact]
    public void OnlyTheBombsCarrierEndsTheLastBattleAtTheBlackGateWithSeveralPlayers()
    {
        Views? Views(IReadOnlyList<string?> r) => BattleReplay.Sheets.Value.Views(r);
        var arena = BattleReplay.Sheets.Value.Arena(new[] { "planet.water.large", "planet.water.medium", "planet.water.small" });
        var (battle, escort, carrier, guest) = SeveralPlayers(Views, arena, 5);
        Assert.True(Assert.IsType<SisShip>(carrier.Code).BombCarrier);
        Assert.False(Assert.IsType<SisShip>(guest.Code).BombCarrier);
        DestroyTheGenerators(battle);

        // The host's fleet ship (the carrier waiting in the armada) and the guest's flagship bounce off it.
        foreach (var ship in new[] { escort, guest })
        {
            Assert.True(IntoTheGate(battle, ship), "the ship reached the gate");
            Assert.True(battle.InBattle, "the gate ended the battle for a ship not the bomb's carrier");
            Assert.Null(battle.GateReachedBy);
        }

        // The escort gone, the host picks the flagship, whose touch ends it.
        battle.DoDamage(escort.Ship!, (short)escort.Ship!.CrewLevel);
        var armada = carrier.Armada!;
        for (int i = 0; i < 200 && !armada.Picking; ++i)
            battle.Step(_ => BattleInput.None);
        Assert.True(battle.Pick(carrier));
        for (int i = 0; i < 200 && !In(carrier); ++i)
            battle.Step(_ => BattleInput.None);
        Assert.True(In(carrier), "the flagship warped in");
        Assert.True(IntoTheGate(battle, carrier), "the carrier reached the gate");
        Assert.False(battle.InBattle);
        Assert.Same(carrier, battle.GateReachedBy);
    }

    [Fact]
    public void TheSentinelsChaseEveryPlayersShipAndADrainedTargetGivesWayToOneAtRandom()
    {
        var (battle, escort, _, guest) = SeveralPlayers(Graphics.Views, Graphics.Arena(0), 3);
        // Each player's ship apart from the other, still.
        var centre = battle.Fleet(1)[0].Ship!;
        Put(battle, escort.Ship!, centre.Current.X - 2000, centre.Current.Y + 1500);
        Put(battle, guest.Ship!, centre.Current.X + 2000, centre.Current.Y + 1500);
        var chased = new HashSet<Starship>();
        Element? sentinel = null;
        for (int i = 0; i < 2000 && (chased.Count < 2 || sentinel == null); ++i)
        {
            battle.Step(_ => BattleInput.None);
            foreach (var s in Sentinels(battle))
                if (s.Target?.Parent is { } target && (target == escort || target == guest))
                {
                    chased.Add(target);
                    if (target == escort)
                        sentinel = s;
                }
        }
        Assert.Equal(new HashSet<Starship> { escort, guest }, chased);
        Assert.NotNull(sentinel);

        // Two more guests' flagships joined and warped in: four players' ships, put about the arena, still,
        // the guest's the nearest to the sentinel by far.
        var guest2 = Flagship(Graphics.Views, bomb: false);
        var guest3 = Flagship(Graphics.Views, bomb: false);
        Assert.True(battle.Join(guest2));
        Assert.True(battle.Join(guest3));
        for (int i = 0; i < 200 && !(In(guest2) && In(guest3)); ++i)
            battle.Step(_ => BattleInput.None);
        Assert.True(In(guest2) && In(guest3), "the guests warped in");
        Assert.Contains(sentinel!, Sentinels(battle));
        Put(battle, escort.Ship!, centre.Current.X - 2000, centre.Current.Y + 1500);
        Put(battle, guest.Ship!, centre.Current.X + 2000, centre.Current.Y + 1500);
        Put(battle, guest2.Ship!, centre.Current.X - 2500, centre.Current.Y - 2500);
        Put(battle, guest3.Ship!, centre.Current.X + 2500, centre.Current.Y - 2500);
        Put(battle, sentinel!, centre.Current.X + 1600, centre.Current.Y + 1400, dy: -8);

        // The escort's crew gone (as a drain takes it, the ship still there). The sentinel, due to steer (its
        // preprocess called alone: no other draw), turns from it to one of the three with crew chosen by one draw
        // of the battle's generator, the next number's remainder by three indexing them in the list's order;
        // UQM's would keep chasing the one without crew, stage 4b's rule would take the nearest (the guest's).
        battle.DeltaCrew(escort.Ship!, (short)-escort.Ship!.CrewLevel);
        Assert.Equal(0, escort.RaceDesc!.CrewLevel);
        var places = new List<string>();
        battle.Random.Places = places;
        // died: the escort let go as it dies (Untarget, in its own frame) before the sentinel steers (audit finding
        // F21: the sentinels steer every other frame, so about half see their target only once it's gone).
        bool died = false;
        Element? Steer()
        {
            sentinel.Target = escort.Ship;
            if (died)
            {
                battle.Untarget(escort.Ship!);
                Assert.Null(sentinel.Target);
            }
            sentinel.TurnWait = 0;
            sentinel.StateFlags &= ~ElementFlags.NonSolid;
            places.Clear();
            sentinel.PreprocessFunc!(sentinel);
            return sentinel.Target;
        }
        IReadOnlyList<Element> InList(params Starship[] ships) =>
            battle.List.Elements.Where(e => ships.Any(s => s.Ship == e)).ToList();
        void AtRandom(IReadOnlyList<Element> candidates)
        {
            var picked = new HashSet<Element>();
            for (int i = 0; i < 30; ++i)
            {
                uint next = new TfbRandom(battle.Random.Seed).Next();
                var target = Steer();
                Assert.Equal(new[] { "sentinel_preprocess" }, places);
                Assert.Same(candidates[(int)(next % (uint)candidates.Count)], target);
                Assert.True(target!.Parent!.RaceDesc!.CrewLevel > 0);
                picked.Add(target);
            }
            // Every one taken in turn, the nearest's not the only one.
            Assert.Equal(candidates.ToHashSet(), picked);
        }
        AtRandom(InList(guest, guest2, guest3));
        died = true;
        AtRandom(InList(guest, guest2, guest3));
        died = false;

        // A cloaked ship is never taken (as stage 4b's rule and TrackShip leave it): two left to pick from.
        var prim = guest3.Ship!.Prim;
        guest3.Ship.Prim = PrimType.None;
        AtRandom(InList(guest, guest2));
        guest3.Ship.Prim = prim;

        // With one other with crew left, nothing is drawn: the dead target is dropped and tracked again as
        // before, taking that one in the same frame.
        battle.DeltaCrew(guest2.Ship!, (short)-guest2.Ship!.CrewLevel);
        battle.DeltaCrew(guest3.Ship!, (short)-guest3.Ship!.CrewLevel);
        Assert.Same(guest.Ship, Steer());
        Assert.DoesNotContain("sentinel_preprocess", places);
        died = true;
        Assert.Same(guest.Ship, Steer());
        Assert.DoesNotContain("sentinel_preprocess", places);
        died = false;

        // With none, the target is kept, as UQM's, nothing drawn.
        battle.DeltaCrew(guest.Ship!, (short)-guest.Ship!.CrewLevel);
        Assert.Same(escort.Ship, Steer());
        Assert.DoesNotContain("sentinel_preprocess", places);
        battle.Random.Places = null;
    }

    // Audit finding F22: in an arena bigger than UQM's (contact across the seam, row 49), two sentinels touching
    // across the seam bounce away from each other the short way round, not the long way (UQM's raw difference).
    [Fact]
    public void SentinelsTouchingAcrossTheSeamBounceApart()
    {
        var (battle, _, _, _) = SeveralPlayers(Graphics.Views, Graphics.Arena(0), 3, ArenaSize.Scaled(1.5));
        Assert.True(battle.AcrossSeam);
        for (int i = 0; i < 2000 && Sentinels(battle).Count() < 2; ++i)
            battle.Step(_ => BattleInput.None);
        var (s0, s1) = (Sentinels(battle).First(), Sentinels(battle).Skip(1).First());
        s0.StateFlags &= ~ElementFlags.DefyPhysics;
        int width = battle.Size.Width >> Units.OneShift;
        // s0 just right of the seam, s1 just left of it: s1 is s0's neighbour to the left.
        (short X, short Y) at0 = (2, 100), at1 = ((short)(width - 2), 100);
        s0.Intersect.OriginX = 50;
        s0.CollisionFunc!(s0, at0, s1, at1);
        Assert.True(s0.Velocity.Current().dx > 0, $"bounced {s0.Velocity.Current()}");
    }

    [Fact]
    public void ASentinelsKnockIsCappedAtTheMostRecoil()
    {
        var (battle, escort, _, _) = SeveralPlayers(Graphics.Views, Graphics.Arena(0), 3);
        Element? sentinel = null;
        for (int i = 0; i < 400 && sentinel == null; ++i)
        {
            battle.Step(_ => BattleInput.None);
            sentinel = Sentinels(battle).FirstOrDefault();
        }
        Assert.NotNull(sentinel);
        var ship = escort.Ship!;
        var d = Ships[SaMatraShip.Id];
        int recoil = d.Define("RECOIL_VELOCITY"), most = d.Define("MAX_RECOIL_VELOCITY");
        Assert.Equal((1280, 5120), (recoil, most));

        // sentinel_collision on the ship, the sentinel going right: RECOIL_VELOCITY added along its way, and the
        // ship's velocity then cut to MAX_RECOIL_VELOCITY along its own way if more.
        (short, short) Knock(short dx, short dy)
        {
            sentinel!.HitPoints = 10;
            sentinel.LifeSpan = 1;
            sentinel.StateFlags &= ~(ElementFlags.Disappearing | ElementFlags.DefyPhysics);
            sentinel.Velocity.SetComponents(1024, 0);
            ship.Velocity.SetComponents(dx, dy);
            ship.TurnWait = ship.ThrustWait = 0;
            sentinel.CollisionFunc!(sentinel, (sentinel.Current.X, sentinel.Current.Y), ship, (ship.Current.X, ship.Current.Y));
            Assert.Equal(12, sentinel.TurnWait);
            return ship.Velocity.Current();
        }
        // Under the cap: the knock added.
        Assert.Equal((2000 + 1280, 0), Knock(2000, 0));
        // Over it: cut to 5120 along the way the knock left it going.
        Assert.Equal((5120, 0), Knock(4800, 0));
        ushort angle = UqmMath.ArcTan(4000 + 1280, 3000);
        Assert.Equal((UqmMath.Cosine(angle, 5120), UqmMath.Sine(angle, 5120)), Knock(4000, 3000));
        var (x, y) = ship.Velocity.Current();
        Assert.InRange(Math.Sqrt(x * x + y * y), 5100, 5130);
    }

    private static HostSession NewHost()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, WorldBattleTests.Systems.Value.Map), "host", "Host",
            WorldBattleTests.Systems.Value, TestContent.Shapes).Alone();
        host.World.BattleKit = Kit();
        return host;
    }
}
