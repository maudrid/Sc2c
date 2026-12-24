// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/encount.c: BuildBattle,
// EncounterBattle, UninitEncounter; src/uqm/comm.c: InitCommunication's
// BuildBattle; src/uqm/battle.c: RunAwayAllowed; src/uqm/pickship.c: the
// retreat's fuel; src/uqm/planets/solarsys.c: BATTLE_PLANET by the closest
// planet), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;

namespace Crateris.Core.World;

// Battles in the world (stage 4a item 6).
public sealed partial class GameWorld
{
    /// <summary>RUN_AWAY_FUEL_COST: 5 units of fuel, in hundredths.</summary>
    public const uint RetreatFuelCost = 5 * 100;

    private readonly List<WorldBattle> _battles = new();
    private readonly List<WorldBattle> _endedBattles = new();
    private readonly Dictionary<string, ShipInput> _battleInput = new();
    private readonly List<(string PlayerId, string Text)> _battleNotices = new();
    private readonly HashSet<(string PlayerId, int Battle)> _toldFull = new();
    private int _battleIds;

    /// <summary>
    /// The ships' descriptions and the battle's sheets, without which no
    /// battle can start (the game gives them as the content is opened; some
    /// tests give sheets of their own, some none).
    /// </summary>
    public BattleKit? BattleKit { get; set; }

    /// <summary>The battles going on, in the order they started; each has a marker where it started.</summary>
    public IReadOnlyList<WorldBattle> Battles => _battles;

    /// <summary>
    /// The flagship was lost (decision 12), or surrendered (below): the game is over for the group,
    /// and the world stops (nothing steps, joins or changes any more: a
    /// guest is refused, <see cref="JoinResult.GameOver"/>). As UQM's: its
    /// crew run out, it explodes, and once the explosion is over (and the
    /// enemy's victory ditty has played at least MIN_DITTY_FRAME_COUNT's 72
    /// frames: UQM waits for the ditty to end too, the engine here for no
    /// music) new_ship finds its side out of ships (the flagship picked
    /// leaves battle_counter at 1, pickship.c; IN_BATTLE cleared,
    /// tactrans.c) and the battle ends, the game over (CrewEnlisted = ~0:
    /// UninitEncounter skipped, starcon.c's loop left). That the other
    /// players' battle stops with it, unfinished, whoever is still
    /// fighting, and every other battle with the world, is this port's
    /// (UQM has only the one ship); at its battle's end if that comes
    /// first. Item 11 tells every player; item 12 shows UQM's
    /// game over and ends the host's game. From the frame its crew ran out
    /// (<see cref="FlagshipLost"/>) no save is made, so the host's save is
    /// kept as it was before the battle. The flagship surrendering to the
    /// Ur-Quan (stage 3b-1 item 6, <see cref="Surrendered"/>) is the game
    /// over too, from its talk once its closing lines have been gone through
    /// (stage 3b-1 item 11): no battle, and no save from the talk's end
    /// (<see cref="FlagshipSurrendering"/> while the lines play). The
    /// Kohr-Ah destroying every race is the game over too (stage 3c item 4,
    /// <see cref="KohrAhVictorious"/>), once the Black Ur-Quan's last talk
    /// has been gone through. How it was lost: <see cref="Loss"/>. The
    /// victory ends it too, won, not lost (<see cref="Won"/>, the endgame
    /// plan's item 6): the world stops as at any game over.
    /// </summary>
    public bool GameOver { get; private set; }

    /// <summary>How the game was lost, once it's over (<see cref="GameOver"/>); <see cref="GameLoss.None"/> before.</summary>
    public GameLoss Loss { get; private set; }

    /// <summary>
    /// The Kohr-Ah have destroyed every race (KOHR_AH_KILLED_ALL, stage 3c
    /// item 4: black_urquan_genocide reaching Sol with nobody left, UQM's
    /// CrewEnlisted = ~0): the game is lost for everyone from the moment the
    /// field is set, by a day's events (in a time skip's days, in
    /// <c>--start-date</c>'s, or as a save loads), or by <c>--start-state</c>.
    /// From then on no save is made and no visit or other story pause
    /// starts (<see cref="GameLost"/>); a sequence whose days set it stops
    /// where it is, as UQM's VisitStarBase returns (starbase.c:494), and the
    /// Black Ur-Quan's last talk is shown to everyone on a story pause that
    /// takes over from whatever story is shown (<see cref="StoryPause.TakesOver"/>),
    /// the host's player answering; once its closing lines have been gone
    /// through, the game is over (<see cref="GameLoss.KohrAhVictorious"/>).
    /// </summary>
    public bool KohrAhVictorious { get; private set; }

    /// <summary>
    /// The game is lost, or being lost: the flagship's crew ran out or it
    /// surrendered (<see cref="FlagshipLost"/>), or the Kohr-Ah have
    /// destroyed every race (<see cref="KohrAhVictorious"/>). No save is
    /// made, and no visit or story pause starts (but the game's end).
    /// </summary>
    public bool GameLost => FlagshipLost || KohrAhVictorious;

    /// <summary>
    /// The flagship's crew has run out in a battle (it's exploding, or the
    /// game is over), or it has surrendered to the Ur-Quan from a talk
    /// (<see cref="Surrendered"/>, the game over at once): from this frame
    /// no ship touching the starbase docks or starts a visit there, so no
    /// story pause starts (it would hold off the game over; one started in
    /// the same frame doesn't: the flagship's battle runs on through it to
    /// the game over), and no save is made
    /// (<see cref="Session.HostSession.SaveJson"/>; <see cref="HostSave.ToJson"/>
    /// refuses), so loading the host's save goes back to before the battle
    /// (decision 12), or before the talk after a surrender, not to the
    /// flagship as it joined the battle it's lost in (decision 14).
    /// </summary>
    public bool FlagshipLost { get; private set; }

    /// <summary>
    /// The battles whose markers a player is shown (and may fly into): those
    /// where the player's ship is flying, in hyperspace or the same part
    /// (outer or inner) of the same system (joining one also needs it open to
    /// the player: not left by them, not decided, <see cref="JoinBattles"/>).
    /// None for a player away, in no flight (in orbit, a talk, docked,
    /// entering a star), in a battle, or destroyed.
    /// </summary>
    public IReadOnlyList<WorldBattle> MarkersFor(string id)
    {
        if (Find(id) is not { } player)
            return Array.Empty<WorldBattle>();
        if (!Flying(player))
            return Array.Empty<WorldBattle>();
        return _battles.Where(b => InPlace(b.Place, player.Ship)).ToList();
    }

    /// <summary>The battles that ended since the last call, each with its outcome and how each ship came out.</summary>
    public List<WorldBattle> TakeEndedBattles()
    {
        var all = _endedBattles.ToList();
        _endedBattles.Clear();
        return all;
    }

    /// <summary>What players are to be told about battles since the last call (a battle too full to join).</summary>
    public List<(string PlayerId, string Text)> TakeBattleNotices()
    {
        var all = _battleNotices.ToList();
        _battleNotices.Clear();
        return all;
    }

    /// <summary>
    /// A player's ship starts a battle against one enemy ship (an
    /// <see cref="EnemyFleet"/> of one, with <see cref="BattleStart.EnemyCrew"/>):
    /// as <see cref="StartBattle(string, EnemyFleet, BattleStart?)"/>.
    /// </summary>
    public WorldBattle StartBattle(string id, string enemy, BattleStart? start = null)
    {
        start ??= new BattleStart();
        return StartBattle(id, EnemyFleet.Of(enemy, start.EnemyCrew), start, crewInStart: true);
    }

    /// <summary>
    /// A player's ship starts a battle where it is, in flight, against an
    /// enemy fleet of ported races' ships (<see cref="BattleKit.Enemies"/>),
    /// as UQM's EncounterBattle does after a talk that ends hostile (3b's
    /// talks and item 9's Ilwrath call it; --start-battle does now): its
    /// ships come in one at a time, in the fleet's order, the next as one
    /// dies (BuildBattle's race_q[1]; an infinite fleet's one ship brought
    /// back each time, with full crew). The
    /// ship stops where it is, which is the battle's marker; the arena's
    /// planet is BATTLE_PLANET's (the inner system's planet, or in the outer
    /// system the planet closest on the screen, as UQM names the place of
    /// an encounter), in hyperspace a random type's, as BuildBattle's; the
    /// arena's size and the list's cap are the settings'. The ship warps in
    /// as the enemy does, the enemy first; the host with fleet ships brings
    /// them too and chooses the first on the pick screen (stage 4b item 8:
    /// <see cref="PickShipKey"/>), the battle waiting meanwhile. Each battle is seeded by its
    /// frame and number (UQM seeds from the clock). Refused (an
    /// <see cref="InvalidOperationException"/>) without the battle's content,
    /// during a story talk, after the game is over, or for a ship not
    /// present and in flight (or in orbit for Fwiffo's battle, stage 3c
    /// item 7: the ship fights from orbit and stays in it), or already in a
    /// battle, or destroyed; a
    /// fleet empty or of more than MAX_SHIPS_PER_SIDE's 14, a ship not ported, a crew out of its ship's range, an
    /// infinite fleet of more than one ship or with a crew, or
    /// <see cref="BattleStart.EnemyCrew"/> given with a fleet are argument errors.
    /// The last battle (<see cref="BattleStart.LastBattle"/>, endgame item 3)
    /// is against the Sa-Matra alone (<see cref="BattleKit.SaMatra"/>, with
    /// no captain's name), which isn't fought in any other: either otherwise
    /// is an argument error.
    /// </summary>
    public WorldBattle StartBattle(string id, EnemyFleet fleet, BattleStart? start = null) =>
        StartBattle(id, fleet, start ?? new BattleStart(), crewInStart: false);

    // A meeting's battle, its arena's planet the one its encounter screen showed; at the Sa-Matra
    // (URQUAN_PROTECTING_SAMATRA, the meeting's own: endgame item 2) paying no salvage and showing no tally,
    // as UninitEncounter's VictoryState 0.
    private WorldBattle StartBattle(Meeting m) =>
        StartBattle(m.Player.Id, new EnemyFleet(m.Ships, m.Infinite), new BattleStart(PaysSalvage: !m.ProtectingSaMatra),
            crewInStart: false, m.BattlePlanet);

    // crewInStart: the one ship's crew is the start's EnemyCrew, which the battle keeps in its Start.
    // battlePlanet: the arena's planet chosen already (a meeting's, shown on its encounter screen), or null for here and now.
    private WorldBattle StartBattle(string id, EnemyFleet fleet, BattleStart start, bool crewInStart, byte? battlePlanet = null)
    {
        var kit = BattleKit ?? throw new InvalidOperationException("battles need the battle's content");
        if (fleet.Ships.Count is 0 or > EnemyFleet.MostShips)
            throw new ArgumentException($"an enemy fleet has 1 to {EnemyFleet.MostShips} ships", nameof(fleet));
        if (fleet.Infinite && (fleet.Ships.Count != 1 || fleet.Ships[0].Crew is not null))
            throw new ArgumentException("an infinite fleet is one ship, with full crew", nameof(fleet));
        if (start.EnemyCrew is not null && !crewInStart)
            throw new ArgumentException("a fleet's crews are its ships'", nameof(start));
        // The last battle (endgame item 3) is against the Sa-Matra alone; it's fought nowhere else.
        if (start.LastBattle && (fleet.Infinite || fleet.Ships.Count != 1 || fleet.Ships[0].Ship != BattleKit.SaMatra))
            throw new ArgumentException($"the last battle is against the Sa-Matra ({BattleKit.SaMatra}) alone", nameof(fleet));
        foreach (var s in fleet.Ships)
            if (!BattleKit.Enemies.Contains(s.Ship) && !(start.LastBattle && s.Ship == BattleKit.SaMatra))
                throw new ArgumentException(s.Ship == BattleKit.SaMatra
                    ? $"the Sa-Matra ({BattleKit.SaMatra}) is fought only in the last battle"
                    : $"{s.Ship} isn't a ship that can be fought (ported: {string.Join(", ", BattleKit.Enemies)})");
        var player = Find(id) ?? throw new ArgumentException($"no player {id}");
        var ship = player.Ship;
        if (GameOver || StoryPaused)
            throw new InvalidOperationException("the game is paused or over");
        if (!player.InWorld || ship.Destroyed || ship.Battle is not null || ship.Entry is not null
            || ship.Activity is not (Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem)
               && !(ship.Activity == Activity.Orbit && ship.Meeting is { Fwiffo: true, Step: MeetingStep.Battle }))
            throw new InvalidOperationException($"{id}'s ship isn't in flight, free to fight ({ship.Activity})");
        foreach (var s in fleet.Ships)
        {
            var d = kit.Ships[s.Ship];
            if (s.Crew is int c && (c < 1 || c > d.MaxCrew))
                throw new ArgumentOutOfRangeException(nameof(fleet), $"{c} crew for a ship of {d.MaxCrew}");
        }

        int number = ++_battleIds;
        uint seed = unchecked((uint)(Frame * 1_000_003 + number * 7919));
        BattlePlace place;
        byte planet;
        if (ship.Ip is { } ip)
        {
            ip.Stop();
            place = new BattlePlace(ship.SystemStar, ip.InnerPlanet, ip.Location.X, ip.Location.Y);
            planet = battlePlanet ?? BattlePlanetAt(ship, seed);
        }
        else
        {
            ship.Flight.Stop();
            place = new BattlePlace(null, null, ship.Flight.LogX, ship.Flight.LogY, ship.InQuasiSpace);
            planet = battlePlanet ?? RandomPlanetType(seed);
        }

        // BuildBattle's race_q[1] from the fleet: each ship with its crew (an infinite fleet's, its most),
        // its captain named as CloneShipFragment names it (NameCaptain: PickCaptainName drawn again while
        // another ship of its race in the fleet has the name; from UQM's general generator: here one of
        // the battle's own seed, not the battle's, whose draws are UQM's).
        var names = new TfbRandom(seed ^ 0x9E3779B9);
        var enemies = new List<(Starship, ShipDescription)>();
        foreach (var s in fleet.Ships)
        {
            // An encounter's Shofixti is Tanaka's damaged scout until they're recruited (init_shofixti).
            var description = kit.Ships[BattleKit.FlownAs(s.Ship, Story)];
            int crew = fleet.Infinite ? description.MaxCrew : s.Crew ?? description.Crew;
            var enemyShip = new Starship(RaceShips.Code(description, kit.Graphics.Views, start.NoCloak), 1, (ushort)crew,
                (ushort)description.MaxCrew) { Icons = RaceShips.Icons(description, kit.Graphics.Views) };
            byte name;
            if (start.LastBattle)
                name = 0;   // the Sa-Matra has no captain's name (build.c's SAMATRA_SHIP)
            else if (s.Captain is int captain && !fleet.Infinite)
                name = (byte)captain;   // the group's own (a system's group file keeps each ship's)
            else
            {
                do
                    name = (byte)((names.Next() & (Battle.NumCaptainsNames - 1)) + Battle.CaptainNameOffset);
                while (enemies.Any(e => e.Item2.Id == description.Id && e.Item1.CaptainsNameIndex == name));
            }
            enemyShip.CaptainsNameIndex = name;
            enemies.Add((enemyShip, description));
        }
        var fighter = NewFighter(player);
        // Retreat is the world's to allow, per player and frame (RetreatAllowed): the battle lets side 0 run.
        // The host with fleet ships brings them all (race_q[0]), and picks the first (stage 4b item 8).
        var battle = new Battle(kit.Graphics.Arena(planet),
            new[] { fighter.Armada?.Ships ?? new[] { fighter.Starship }, enemies.Select(e => e.Item1).ToArray() },
            seed, runAwayAllowed: true, size: ArenaSize.Scaled(Settings.BattleArenaScale), maxElements: Settings.BattleMaxElements,
            infiniteEnemy: fleet.Infinite, lastBattle: start.LastBattle);
        var wb = new WorldBattle(number, place, planet, battle, enemies, fleet, start, id, Frame)
        {
            PlaceIp = ship.Ip is { } at ? IpFlight.AtRest(at.Save()) : null,
            PlaceStarJustLeft = ship.Ip is null ? ship.Flight.StarJustLeft : null,
        };
        wb.Add(fighter);
        Joined(wb, fighter);
        // Those there already join only once they've been out of its reach and come back (JoinBattles).
        _battles.Add(wb);
        ship.Battle = wb;
        TellBattleStarted(player, fleet);
        return wb;
    }

    // BATTLE_PLANET in a system: the inner system's planet, or in the
    // outer system the planet whose image is closest to the ship on the
    // screen (closestPlanetInterPlanetary); a system without planets (UQM
    // keeps the last BATTLE_PLANET) takes a random type.
    internal byte BattlePlanetAt(PlayerShip ship, uint seed) =>
        NamedPlanet(ship) is int p ? Systems![ship.SystemStar!.Value].Planets[p].DataIndex : RandomPlanetType(seed);

    // The planet whose name and BATTLE_PLANET a system's encounter takes
    // (generateName): the inner system's, or in the outer system the one
    // whose image is closest to the ship (closestPlanetInterPlanetary);
    // null for a system without planets.
    internal int? NamedPlanet(PlayerShip ship)
    {
        var ip = ship.Ip!;
        var system = Systems![ship.SystemStar!.Value];
        if (ip.InnerPlanet is int inner)
            return inner;
        int? best = null;
        long bestDistance = long.MaxValue;
        for (int i = 0; i < system.Planets.Count; ++i)
        {
            var at = SystemLayout.OuterPlanet(system.Planets[i], ip.ZoomRadius);
            long dx = ip.Screen.X - at.X, dy = ip.Screen.Y - at.Y;
            if (dx * dx + dy * dy < bestDistance)
            {
                bestDistance = dx * dx + dy * dy;
                best = i;
            }
        }
        return best;
    }

    // BuildBattle in hyperspace: (COUNT)TFB_Random () % NUMBER_OF_PLANET_TYPES,
    // drawn here from a generator of the battle's own.
    internal static byte RandomPlanetType(uint seed) =>
        (byte)((ushort)new TfbRandom(~seed).Next() % WorldTypes.NumberOfPlanetTypes);

    // A player's ship for a battle: the flagship's battle code with this
    // ship's slots and crew (decision 3), the bomb aboard the flagship from
    // CHMMR_BOMB_STATE 3, and a Starship with no crew of its own, new for
    // each battle (SisShip.Load); what it had as it joined, for a save; the
    // host's fleet ships with it (stage 4b item 8).
    private BattleFighter NewFighter(Player player)
    {
        var kit = BattleKit!;
        var ship = player.Ship;
        var sis = kit.Ships[ShipDescriptions.Flagship];
        bool bomb = ship.Kind == ShipKind.Flagship && Story?.Get("CHMMR_BOMB_STATE") == 3;
        var code = new SisShip(sis, kit.Graphics.Views(sis.Graphics.Ship), kit.Graphics.Views(sis.Graphics.Weapon),
            SisLoadout.From(ship.Kind, ship.Modules, ship.Hold.Crew, bomb));
        return new BattleFighter(player, code, new Starship(code, 0, 0, 0) { Icons = RaceShips.Icons(sis, kit.Graphics.Views) },
            ship.Hold.Save(), ship.Flight.Fuel, Frame, FleetShipsFor(player));
    }

    // A player in a battle: one with an armada picks its first ship (the
    // pick screen opens), watching from where the enemy is meanwhile.
    private static void Joined(WorldBattle wb, BattleFighter fighter)
    {
        if (fighter.Armada is null)
            return;
        (fighter.LastX, fighter.LastY) = wb.Enemy.Ship is { } enemy ? (enemy.Current.X, enemy.Current.Y) : (wb.EnemyLastX, wb.EnemyLastY);
        UpdatePicks(wb);
    }

    /// <summary>
    /// After every ship's flight this frame, before the battles step (so
    /// ships join between battle frames): a ship that flies into the marker
    /// of a battle in its place (decision 6: from outside the settings'
    /// reach of it on its screen to inside) joins, warping in where UQM's
    /// spawn_ship puts a ship, and waits stopped there. Only entering
    /// counts: a ship first seen inside the reach (there as the battle
    /// started, a new guest put by the host there, row 14, or a ship back in
    /// flight there from a talk, a dock or an entry) doesn't join until it
    /// has been out of the reach and comes back, so it can fly away (one
    /// without fuel, in hyperspace, can't come back: as a star just left).
    /// A battle it has left (retreated or disconnected), a destroyed ship, a
    /// battle decided (the enemy has no ship left able to fight) or over
    /// can't be joined; one whose list is full can't now, which its player
    /// is told once, and is tried again while the ship stays in it; one
    /// waiting for the host's pick (<see cref="WaitsForPick"/>) is joined
    /// once the host has chosen. The host with fleet ships brings them in
    /// and chooses the first (stage 4b item 8).
    /// </summary>
    private void JoinBattles()
    {
        if (_battles.Count == 0 || BattleKit is null)
            return;
        foreach (var player in _players)
        {
            var ship = player.Ship;
            bool flying = Flying(player);
            foreach (var wb in _battles)
            {
                // Out of flight or out of the place: not known to have been out of its reach.
                if (!flying || !InPlace(wb.Place, ship))
                {
                    wb.SeenOutOfReach.Remove(player.Id);
                    continue;
                }
                // Its player's choice at a wreck's place (GameWorld.Places.cs): in from where the ship stopped.
                bool chosen = Entering(ship, PlaceKind.Battle)?.Number == wb.Id;
                if (!chosen && !InReach(wb.Place, ship))
                {
                    wb.SeenOutOfReach.Add(player.Id);
                    continue;
                }
                var battle = wb.Battle;
                // Not while it waits for the host's pick (stage 4b decision 2): it joins once the host has chosen.
                if (!chosen && !wb.SeenOutOfReach.Contains(player.Id) || !MayJoin(wb, player) || WaitsForPick(wb))
                    continue;
                if (!chosen && KeptFrom(player, PlaceThing.OfBattle(wb.Id)))
                {
                    wb.SeenOutOfReach.Remove(player.Id);
                    continue;
                }
                var fighter = NewFighter(player);
                if (fighter.Armada is { } armada)
                {
                    if (battle.BattleCounter[0] + armada.Ships.Count > byte.MaxValue)
                        continue;
                    battle.JoinArmada(armada);
                }
                else if (!battle.Join(fighter.Starship))
                {
                    // Still seen out of its reach: tried again next frame.
                    if (_toldFull.Add((player.Id, wb.Id)))
                        _battleNotices.Add((player.Id, "The battle is too crowded to join just now."));
                    continue;
                }
                wb.SeenOutOfReach.Remove(player.Id);
                wb.Add(fighter);
                Joined(wb, fighter);
                ship.Battle = wb;
                ship.Flight.Stop();
                ship.Ip?.Stop();
                break;
            }
        }
    }

    // Whether a battle can take a player's ship (it may have to wait for the host's pick: WaitsForPick).
    private static bool MayJoin(WorldBattle wb, Player player) => !wb.Left.Contains(player.Id) && wb.Battle.InBattle
        && wb.Battle.BattleCounter[1] != 0 && wb.Battle.BattleCounter[0] != byte.MaxValue;

    /// <summary>
    /// Testing (--guests-in-battle): a player's ship by a battle's marker
    /// counts as having been out of its reach, so it joins the battle on the
    /// next frame it's in reach, as if it had flown in. False if no battle
    /// is in its place.
    /// </summary>
    public bool LetIntoBattle(string id)
    {
        if (Find(id) is not { } player || _battles.FirstOrDefault(b => InPlace(b.Place, player.Ship)) is not { } wb)
            return false;
        wb.SeenOutOfReach.Add(id);
        return true;
    }

    // A present player's ship flying (in hyperspace or a system, not entering
    // a star, not spinning into a group it met or back in after a meeting,
    // not in a battle, not destroyed): one that may fly into a marker.
    private static bool Flying(Player player) => player.InWorld && !player.Ship.Destroyed && player.Ship.Battle is null
        && player.Ship.Entry is null && player.Ship.Spin is null && player.Ship.AppearFrames == 0
        && player.Ship.Activity is Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem;

    // Whether a ship is in a battle's (a wreck's, a container's) place: hyperspace, or QuasiSpace (stage 3c
    // item 9: the same side), or the same part of the same system.
    private static bool InPlace(BattlePlace place, PlayerShip ship) => place.InHyperspace
        ? ship.Ip is null && ship.InQuasiSpace == place.Quasi
        : ship.SystemStar == place.Star && ship.Ip is { } ip && ip.InnerPlanet == place.InnerPlanet;

    // Whether a ship is within reach of a battle's marker, on its screen:
    // in hyperspace a pixel is 4 logical units (WORLD_TO_DISPLAY, at 1x);
    // in a system, the view's own at its zoom. The ship must be in the
    // battle's place (InPlace).
    internal bool InReach(BattlePlace place, PlayerShip ship) => Within(OffsetOf(place, ship), Settings.BattleMarkerReach);

    // How far a place is from a ship, in those pixels.
    private static (long X, long Y) OffsetOf(BattlePlace place, PlayerShip ship)
    {
        if (place.InHyperspace)
        {
            var (x, y) = StarContact.SpritePosition(ship.Flight);
            return (-((x - place.X) >> Units.OneShift), -((y - place.Y) >> Units.OneShift));
        }
        var ip = ship.Ip!;
        int radius = ip.InnerPlanet is null ? ip.ZoomRadius : IpGeometry.MaxZoomRadius;
        var at = IpGeometry.LocationToDisplay(new IpPoint((short)place.X, (short)place.Y), radius);
        return (at.X - ip.Screen.X, at.Y - ip.Screen.Y);
    }

    /// <summary>
    /// Each battle's frame, after every ship's flight (so ships join between
    /// battle frames): each player's ship takes its player's keys (Fire the
    /// weapon, Special the special, Escape, the key taking off uses, a
    /// retreat where allowed), the enemy UQM's AI at its full-game rating
    /// (COMPUTER_CONTROL | AWESOME_RATING). Then who is out: a ship whose
    /// crew has run out is destroyed (its player watches the battle on, to
    /// its end), one that has warped out has retreated and is back in
    /// flight (the host's fleet ship: gone, or out of this battle, and the
    /// host chooses the next, stage 4b item 8); and a battle over ends. A
    /// battle waiting for the host's pick doesn't step.
    /// </summary>
    private void StepBattles()
    {
        foreach (var wb in _battles.ToList())
        {
            if (GameOver)
                break;   // the world stops at once
            StepBattle(wb);
        }
        _battleInput.Clear();
    }

    // A battle's frame: the host's pick waiting for room comes in first;
    // the battle doesn't step while it waits for the host's pick
    // (WaitsForPick, stage 4b decision 2).
    private void StepBattle(WorldBattle wb)
    {
        var battle = wb.Battle;
        PlaceWaitingPicks(wb);
        bool stepped = battle.InBattle && !WaitsForPick(wb);
        if (stepped)
            battle.Step(ship => ship.PlayerNr == 0 ? PlayerBattleInput(wb, ship) : battle.ComputerIntelligence(ship));
        AfterBattleFrame(wb, stepped);
        // What the frame played, for the snapshots (stage 6c item 4): after AfterBattleFrame, which stops the battle's
        // sounds at a co-op game over. A battle that ended in it is gone from the snapshot, its end a stop itself.
        if (stepped)
            wb.KeepSounds(Frame);
    }

    // The battle whose flagship's crew has run out (it's exploding: its
    // crew stays 0 until new_ship frees it, and the game is over then), if any.
    private WorldBattle? FlagshipDying() => _battles.FirstOrDefault(wb => wb.Fighters.Any(f =>
        f.Player.Ship.Kind == ShipKind.Flagship && f.Player.Ship.Battle == wb && f.OwnStarship.RaceDesc is { CrewLevel: 0 }));

    private BattleInput PlayerBattleInput(WorldBattle wb, Starship ship)
    {
        // The player flying it: their own ship, or a fleet ship of the host's (the one flown now, Starship).
        var fighter = wb.Fighters.First(f => f.Starship == ship);
        if (!fighter.Player.Present || !_battleInput.TryGetValue(fighter.Player.Id, out var input))
            return BattleInput.None;
        return ToBattleInput(input, RetreatAllowed(wb, fighter));
    }

    /// <summary>
    /// RunAwayAllowed, for one player's ship (read each frame, as UQM's is):
    /// a battle that allows it (an encounter: the Earth Ilwrath's doesn't),
    /// once the starbase is available (a world without a story, some
    /// tests', has no rule against it), and not the bomb's carrier. UQM's
    /// BOMB_CARRIER is the game's, and stops the one ship there is from
    /// running; here it stops only the flagship carrying the bomb, so the
    /// flagship joining doesn't keep its teammates from retreating
    /// (stage 4a item 6). A disconnect leaves all the same (decision 10).
    /// </summary>
    private bool RetreatAllowed(WorldBattle wb, BattleFighter fighter) =>
        wb.Start.RetreatAllowed && (Story is null || Story.Get("STARBASE_AVAILABLE") != 0)
        && !(fighter.FlyingOwnShip && fighter.Code.BombCarrier);   // a fleet ship flown isn't the bomb's carrier

    // The keys in battle: turn, thrust, the weapon (Fire), the special,
    // and Escape (the key taking off uses) where a retreat is allowed.
    private static BattleInput ToBattleInput(ShipInput input, bool retreat) =>
        (BattleInput)(int)(input & (ShipInput.Left | ShipInput.Right | ShipInput.Thrust))
        | ((input & ShipInput.Fire) != 0 ? BattleInput.Weapon : 0)
        | ((input & ShipInput.Special) != 0 ? BattleInput.Special : 0)
        | (retreat && (input & ShipInput.TakeOff) != 0 ? BattleInput.Escape : 0);

    private void AfterBattleFrame(WorldBattle wb, bool stepped)
    {
        // Each ship's place, or its last moved with the frame's scroll as
        // every element is (the snapshot's, for a ship gone once its
        // explosion is over: its player watches from there). Only after a
        // frame stepped: a battle waiting for the host's pick has no scroll
        // of its own (its last frame's mustn't move the places again).
        var battle = wb.Battle;
        (short, short) Follow(Element? ship, short x, short y) => ship is not null ? (ship.Current.X, ship.Current.Y)
            : ((short)battle.WrapX(x + battle.ScrollX), (short)battle.WrapY(y + battle.ScrollY));
        if (stepped)
        {
            (wb.EnemyLastX, wb.EnemyLastY) = Follow(wb.Enemy.Ship, wb.EnemyLastX, wb.EnemyLastY);
            foreach (var f in wb.Fighters)
                if (f.Player.Ship.Battle == wb)
                    (f.LastX, f.LastY) = Follow(f.Starship.Ship, f.LastX, f.LastY);
        }
        SettleFleetShips(wb);   // a fleet ship dead is gone; one warped out is out for this battle
        foreach (var fighter in wb.Fighters.Where(f => f.Exit is null && f.FlyingOwnShip).ToList())
        {
            var starship = fighter.Starship;
            if (starship.RaceDesc is { CrewLevel: 0 })
                FighterDestroyed(fighter);   // out once its crew is 0, watching on
            else if (starship.RaceDesc is null && fighter.Code.Result is { } freed)
            {
                // Warped out: new_ship freed it with its crew.
                if (freed.Destroyed)
                    FighterDestroyed(fighter);
                else
                    LeaveBattle(wb, fighter, BattleExit.Retreated, freed.CrewLeft);
            }
        }
        // The flagship's explosion over, new_ship has freed it: in UQM its
        // side would be out of ships (the flagship its last, CrewEnlisted =
        // ~0) and the battle over; here others may still fight in it, and
        // the battle stops with the world, unfinished (this port's).
        if (wb.Fighters.FirstOrDefault(f => f.Exit == BattleExit.Destroyed && f.Player.Ship.Kind == ShipKind.Flagship
                && f.OwnStarship.RaceDesc is null && f.Player.Ship.Battle == wb) is { } flagship && wb.Battle.InBattle)
        {
            // UQM's flagship's death ends its battle, Battle and UninitShips
            // stopping every sound after the frame's: so here, the others in it too.
            wb.Battle.StopSound();
            EndGame(flagship);
            return;
        }
        if (!wb.Battle.InBattle)
            EndBattle(wb);
        else
            UpdatePicks(wb);   // the host picks as a fleet ship is freed; the pick screen closes once the enemy has none left
    }

    // A player's ship whose crew has run out: it watches the battle on, and
    // a wreck at its end (item 7); the flagship's is the game lost.
    private void FighterDestroyed(BattleFighter fighter)
    {
        fighter.Exit = BattleExit.Destroyed;
        if (fighter.Player.Ship.Kind == ShipKind.Flagship)
            FlagshipLost = true;
    }

    // The game over (decision 12): the flagship lost, with no crew; the world
    // stops. (A surrender ends the game from its talk, the Kohr-Ah's victory
    // from the Black Ur-Quan's last talk: LoseTheGame.)
    private void EndGame(BattleFighter flagship)
    {
        flagship.CrewLeft = 0;
        flagship.Player.Ship.Hold.SetCrew(0);
        flagship.Player.Ship.Destroyed = true;
        LoseTheGame(GameLoss.FlagshipLost);
    }

    private void LoseTheGame(GameLoss why)
    {
        if (why != GameLoss.KohrAhVictorious)
            FlagshipLost = true;
        GameOver = true;
        Loss = why;
        HostPaused = false;   // the game has stopped for good: no pause to lift (decision 12)
    }

    /// <summary>The game was lost by the flagship's surrender (to the Ur-Quan), not in a battle.</summary>
    public bool Surrendered => Loss == GameLoss.Surrendered;

    // A player's ship leaving a battle mid-battle with its crew (a retreat,
    // or a disconnect): its crew back aboard, 5 units of fuel paid (its
    // last ship: in 4a, its only one; the host's flagship, picked last,
    // stage 4b item 8), and back in flight where it joined; the host's
    // fleet ships' crews written to the fleet.
    private void LeaveBattle(WorldBattle wb, BattleFighter fighter, BattleExit exit, int crew)
    {
        fighter.Exit = exit;
        fighter.CrewLeft = crew;
        fighter.Pick = null;
        fighter.PickedWaiting = null;
        WriteBackFleet(fighter);
        wb.Leaves(fighter.Player.Id);
        var ship = fighter.Player.Ship;
        ship.Hold.SetCrew(crew);
        // pickship.c: down by RUN_AWAY_FUEL_COST, to no lower than 0.
        ship.Flight.Fuel = ship.Flight.Fuel > RetreatFuelCost ? ship.Flight.Fuel - RetreatFuelCost : 0;
        BackInFlight(ship);
    }

    // Out of a battle, alive: in flight where it joined, and in a system
    // unable to touch anything for ESCAPE_COUNTER's 110 frames, so it can
    // fly clear (UQM sets it as the battle is built; here every ship
    // leaving a battle in a system has it, joiners too). A ship that fought
    // from orbit (Fwiffo's battle, stage 3c item 7) is still in orbit and
    // keeps the counter it had: UQM's fake load saves ESCAPE_COUNTER before
    // his talk and puts it back after (comm.c), and nothing in orbit counts
    // it down (review round 1).
    private static void BackInFlight(PlayerShip ship)
    {
        ship.Battle = null;
        // Stopped (starcon.c's loop after the encounter; as it was from the battle's start or its join).
        ship.Flight.Velocity.Zero();
        ship.Ip?.Stop();
        // Hyperspace starting again after the battle counts the fuel afresh
        // (Battle's InitShips runs LoadHyperspace), a joiner's too; a ship
        // in a system has its counters started over as it leaves for
        // hyperspace anyway.
        ship.Flight.ResetFuelCounters();
        if (ship.Ip is { Orbit: null } ip)
        {
            ip.EscapeCounter = IpFlight.EscapeFrames;
            // The system comes back (InitSolarSys, ResetSolarSys): the
            // ship's element is made again where it is.
            ip.Reenter();
        }
    }

    /// <summary>
    /// A player disconnecting mid-battle (decision 10): their ship leaves at
    /// once, keeping its crew, paying the retreat's fuel even where a
    /// retreat isn't allowed, and is back in flight; a ship already
    /// destroyed stays destroyed (its player's back watching if they return
    /// before the battle ends). The battle ends if no one is left in it.
    /// </summary>
    private void DisconnectFromBattle(Player player)
    {
        if (player.Ship.Battle is not { } wb || wb.FighterOf(player.Id) is not { Exit: null } fighter)
            return;
        if (fighter.Armada is { } armada)
        {
            // The host with fleet ships (stage 4b item 8): the armada leaves
            // whole; a fleet ship flown leaves with its crew (one dying dies:
            // gone as it's freed), and the flagship's crew is as it joined
            // unless it was flown.
            bool own = fighter.FlyingOwnShip;
            wb.Battle.LeaveArmada(armada);
            SettleFleetShips(wb);
            LeaveBattle(wb, fighter, BattleExit.Disconnected,
                own ? fighter.Code.Result!.Value.CrewLeft : player.Ship.Hold.Crew);
        }
        else
        {
            wb.Battle.Leave(fighter.Starship);
            LeaveBattle(wb, fighter, BattleExit.Disconnected, fighter.Code.Result!.Value.CrewLeft);
        }
        // The Ilwrath's fight's starter: its part of the visit settled now,
        // its hold as before the visit with the crew it left with, its fuel
        // as before it, the fuel paid after (stage 4a item 9), so what it
        // does once back isn't taken back later.
        if (Visit is { Step: VisitStep.IlwrathFight } visit && visit.Fight == wb && visit.Starter == player)
            visit.SettleStarter();
        if (!wb.Battle.InBattle)
            EndBattle(wb);
    }

    /// <summary>
    /// A battle over (one side has no ship left able to fight): UninitShips
    /// (the floating crew to the ships left, each ship freed), then each
    /// player's ship still in it: destroyed (its crew 0: a wreck at the
    /// battle's place, item 7; the flagship's is the game over), still
    /// running away (cut short: retreated, its fuel paid, item 5's rule),
    /// or alive, its crew back aboard. The host flying a fleet ship or on
    /// the pick screen is still in it (stage 4b item 8, decision 2): the
    /// flagship waits, counted; the fleet ship flown keeps its crew, or is
    /// gone; the fleet's crews are written back. Won if the
    /// enemy is out and a player still in it (decision 9), or in the last
    /// battle if the bomb's carrier reached the Sa-Matra's black gate
    /// (<see cref="Battle.GateReachedBy"/>) and is still in it, alive (it
    /// pays nothing), and a
    /// battle that pays salvage pays the encounter race's RACE_SHIP_COST / 8
    /// for each enemy ship (none for a race without a ship cost), split
    /// equally between those players, one share each whatever they fly
    /// (stage 4b decision 5), the remainder to the one that joined
    /// first. The enemy's fleet left is recorded (<see cref="WorldBattle.EnemyFleetLeft"/>).
    /// The marker goes, and those still in it are back in flight.
    /// </summary>
    private void EndBattle(WorldBattle wb)
    {
        var battle = wb.Battle;
        var runningAway = wb.Fighters.Where(f => f.Exit is null && battle.RunningAway(f.Starship)).ToList();
        battle.UninitShips();
        // The host's fleet ship in it at the end (stage 4b item 8): its crew
        // as UninitShips recorded it, kept (UninitEncounter); still running
        // away, it retreated; with none, it's gone (decision 4).
        foreach (var fighter in wb.Fighters)
            foreach (var fs in fighter.FleetShips.Where(s => s.Flown && s.Exit is null))
                SettleFleetShip(fs, runningAway.Any(f => f.Starship == fs.Starship) ? BattleExit.Retreated : BattleExit.Fought);
        var survivors = new List<BattleFighter>();
        foreach (var fighter in wb.Fighters.Where(f => f.Exit is null || f.Exit == BattleExit.Destroyed && f.Player.Ship.Battle == wb).ToList())
        {
            var ship = fighter.Player.Ship;
            if (fighter.Exit is null && !fighter.FlyingOwnShip)
            {
                // The host flying a fleet ship, or on the pick screen: the
                // flagship, not picked yet, is counted among the ships able to
                // fight (battle_counter[0]), so the host is in the battle at
                // its end (decision 2: a win closes the pick screen), with one
                // share of the salvage whatever they flew (decision 5).
                fighter.Exit = BattleExit.Fought;
                fighter.CrewLeft = ship.Hold.Crew;
                fighter.Pick = null;
                fighter.PickedWaiting = null;
                WriteBackFleet(fighter);
                BackInFlight(ship);
                survivors.Add(fighter);
                continue;
            }
            var freed = fighter.Code.Result ?? throw new InvalidOperationException("a ship in the battle wasn't freed");
            if (fighter.Exit == BattleExit.Destroyed || freed.Destroyed)
            {
                FighterDestroyed(fighter);
                fighter.CrewLeft = 0;
                ship.Battle = null;
                if (ship.Kind == ShipKind.Flagship)
                    EndGame(fighter);
                else
                    Wreck(wb, ship);
            }
            else if (runningAway.Contains(fighter))
                LeaveBattle(wb, fighter, BattleExit.Retreated, freed.CrewLeft);
            else
            {
                fighter.Exit = BattleExit.Fought;
                fighter.CrewLeft = freed.CrewLeft;
                ship.Hold.SetCrew(freed.CrewLeft);
                WriteBackFleet(fighter);
                BackInFlight(ship);
                survivors.Add(fighter);
            }
        }

        // The last battle is won by the bomb's carrier reaching the Sa-Matra's black gate (gate_collision),
        // which is never destroyed, and only with the carrier still alive at the end: UQM's WON_LAST_BATTLE
        // needs the flagship's crew (comm.c: CrewEnlisted not ~0); a carrier whose last crew went in the
        // frame it reached the gate is lost, the game over (endgame item 3); won, it is the victory (item 6: below).
        bool gateWon = battle.GateReachedBy is { } carrier && survivors.Any(f => f.Starship == carrier);
        // The game over (the flagship lost here or in another battle this frame): no win, no salvage (UQM's
        // UninitEncounter isn't reached: audit finding F53).
        bool won = !GameOver && survivors.Count > 0 && (battle.BattleCounter[1] == 0 || gateWon);
        wb.Outcome = won ? BattleOutcome.Won : BattleOutcome.Lost;
        // UninitEncounter's npc_built_ship_q: those destroyed are gone (on a win, every
        // one), the rest keeping the crew recorded (UpdateShipFragCrew, as each died,
        // and for the one still in it UninitShips'); an infinite fleet stays.
        wb.EnemyFleetLeft = wb.EnemyFleet.Infinite ? wb.EnemyFleet
            : new EnemyFleet(wb.Enemies.Where(e => e.Starship.CrewLevel > 0)
                .Select(e => new EnemyFleetShip(e.Ship.Id, e.Starship.CrewLevel)).ToList());
        if (won && wb.Start.PaysSalvage)
        {
            // Every enemy ship counts on a victory (UninitEncounter), each paying the
            // encounter race's bounty (EncounterRace: the fleet's first ship's), whatever its own.
            int bounty = BattleKit!.Salvage(wb.EnemyShip);
            uint salvage = (uint)(battle.Fleet(1).Count * bounty);
            wb.SalvagePaid = salvage;
            // The battle-won screen's tally (stage 3b-1 item 10): the ships destroyed, each its bounty.
            if (salvage > 0)
                (wb.EnemiesDestroyed, wb.Bounty) = (battle.Fleet(1).Count, (uint)bounty);
            uint share = salvage / (uint)survivors.Count, remainder = salvage % (uint)survivors.Count;
            for (int i = 0; i < survivors.Count; ++i)
            {
                var fighter = survivors[i];
                fighter.Salvage = share + (i == 0 ? remainder : 0);
                var hold = fighter.Player.Ship.Hold;
                hold.ResourceUnits = (uint)Math.Min(uint.MaxValue, (ulong)hold.ResourceUnits + fighter.Salvage);
            }
        }
        _battles.Remove(wb);
        _toldFull.RemoveWhere(t => t.Battle == wb.Id);
        _endedBattles.Add(wb);
        // The last battle won is the victory (comm.c: WON_LAST_BATTLE once the battle is over with the flagship's
        // crew), at once: the world stops in this frame, every other battle with it (the endgame plan's item 6).
        if (won && wb.Start.LastBattle)
            WinTheGame();
    }

    /// <summary>
    /// An element as it's drawn after the frame, as the snapshot sends it: a
    /// line from its start as drawn (<see cref="Element.LineStartX"/>) to its
    /// end (its place), anything else at its place; with its number in the
    /// battle (<see cref="Element.Serial"/>, stage 6c item 4).
    /// </summary>
    internal static BattleElementSnapshot ElementSnapshot(Element e) =>
        new(e.Prim, e.Prim == PrimType.Line ? e.LineStartX : e.Current.X, e.Prim == PrimType.Line ? e.LineStartY : e.Current.Y,
            e.Prim == PrimType.Line ? e.Current.X : (short)0, e.Prim == PrimType.Line ? e.Current.Y : (short)0,
            e.Current.FrameArray is { } views ? views[0].Sheet!.Id : e.Current.Frame.Sheet?.Id ?? "",
            e.Current.Frame.Index, e.PrimColor, e.Serial);

    /// <summary>
    /// A ship's status panel as the snapshot sends it (<paramref name="ship"/>
    /// its id in data/ships.json): its crew and energy (its description's,
    /// or, out of the battle, its own crew), captain, keys, element's crew
    /// and life; and its captain's window as the ship's code changed it (its
    /// special key's frame where the code keeps its own, and the marks on
    /// it since it was drawn that still show, <see cref="SilhouetteMarks.Shown"/>:
    /// both stay on a ship gone, its panel standing as it last was).
    /// </summary>
    internal static BattleShipStatus StatusSnapshot(string ship, Starship s)
    {
        var shown = s.Silhouette.Shown;
        var marks = shown.Count == 0 ? Array.Empty<SilhouetteMarkSnapshot>()
            : shown.Select((m, i) => new SilhouetteMarkSnapshot(m.Frame.Sheet?.Id ?? "", m.Frame.Index, m.X, m.Y, m.Erase,
                s.Silhouette.ShownOrdinals[i])).ToArray();
        // The energy's label as the panel last drew it (PostProcessStatus: old_status_flags): energy taken or given
        // after it in the frame (another element's DeltaEnergy, the Earthling's point defence) shows on the next. A
        // ship out of crew has its keys as PostProcessStatus read them before clearing them (the Shofixti's Glory
        // Device going off in its own postprocess draws the keys pressed in that frame).
        var drawn = StatusFlags.LowOnEnergy;
        if (s.Ship is { CrewLevel: 0 })
            drawn |= StatusFlags.Left | StatusFlags.Right | StatusFlags.Thrust | StatusFlags.Weapon | StatusFlags.Special;
        var flags = (s.CurStatusFlags & ~drawn) | (s.OldStatusFlags & drawn);
        // The special key's frame: the ship's code's own where it keeps one (any frame of its sheet: the old scout's
        // 15-frame window wraps to 0), DrawCaptainsWindow's otherwise.
        int special = s.CaptainSpecial.IsNull ? BattleShipStatus.DrawnSpecial : s.CaptainSpecial.Index;
        return s.RaceDesc is { } r
            ? new BattleShipStatus(ship, r.CrewLevel, r.MaxCrew, r.EnergyLevel, r.MaxEnergy, s.CaptainsNameIndex, flags,
                s.Ship?.CrewLevel ?? 0, s.Ship?.LifeSpan ?? 0, s.Ship is null, special, marks, s.Arrival)
            : new BattleShipStatus(ship, s.CrewLevel, s.MaxCrew, 0, 0, s.CaptainsNameIndex, flags, Gone: s.Ship is null,
                CaptainSpecial: special, Marks: marks, Arrival: s.Arrival);
    }

    // A battle as the snapshot holds it: its ships' status and places (the
    // host's fleet ships and pick screen with the host's), and its elements
    // as they're drawn this frame.
    private BattleSnapshot BattleSnapshotOf(WorldBattle wb)
    {
        static BattleShipStatus Status(string ship, Starship s) => StatusSnapshot(ship, s);
        // The player whose view is the battle's camera, UQM's: the one whose ship it follows, when it follows
        // only one of theirs; when it follows none (the frame a ship stops being one, or none left), the
        // first player still in the battle, as with one player UQM's camera is theirs whatever it follows.
        // With several followed (none fighting, each still a ship), none: each player's view is their own.
        var present = wb.Fighters.Where(f => f.Player.Ship.Battle == wb).ToList();
        var followed = present.Where(f => f.Starship.Ship is { } e && wb.Battle.CameraFollowed(e)).ToList();
        var viewer = followed.Count == 1 ? followed[0] : followed.Count == 0 ? present.FirstOrDefault() : null;
        // A ship's place, or its last once it's gone (its explosion over: its
        // player still watches), kept after each frame (AfterBattleFrame).
        var fighters = present
            .Select(f => f.Starship.Ship is { } ship
                ? new BattleFighterSnapshot(f.Player.Id, Status(f.ShipId, f.Starship), ship.Current.X, ship.Current.Y, f == viewer,
                    ArmadaSnapshot(f))
                : new BattleFighterSnapshot(f.Player.Id, Status(f.ShipId, f.Starship), f.LastX, f.LastY, f == viewer, ArmadaSnapshot(f)))
            .ToList();
        var (ex, ey) = wb.Enemy.Ship is { } enemy ? (enemy.Current.X, enemy.Current.Y) : (wb.EnemyLastX, wb.EnemyLastY);
        var elements = wb.Battle.List.Elements.Where(wb.Battle.Drawn).Select(ElementSnapshot).ToList();
        var enemyNow = wb.Enemy;
        return new BattleSnapshot(wb.Id, wb.Battle.Size.Width, wb.Battle.Size.Height, Status(wb.EnemyShipOf(enemyNow).Id, enemyNow),
            ex, ey, fighters, elements, wb.Battle.Camera, wb.Battle.StarSeed, wb.SoundsAt(Frame));
    }

    // The host's fleet ships in the battle and the pick screen, as the
    // snapshot sends them (stage 4b item 9): each ship's crew now (its
    // element's while it flies: RaceDesc's; else its own, as it joined or
    // came out), and whether it can be picked (DoPickBattleShip's CurFrame,
    // as PickShipKey picks); null for a player with no fleet ships. (A
    // player whose own ship is out, Exit set, is never choosing: the pick
    // screen is closed then, UpdatePicks.)
    private BattleArmadaSnapshot? ArmadaSnapshot(BattleFighter f)
    {
        if (f.Armada is null)
            return null;
        var ships = f.FleetShips.Select(fs => new BattleFleetShipSnapshot(fs.Joined.Slot, fs.Ship.Id, fs.Joined.Captain,
                fs.Starship.RaceDesc?.CrewLevel ?? fs.Starship.CrewLevel, fs.Starship.MaxCrew, fs.Exit, fs.Flown,
                PickableAt(f, fs.Joined.Slot) == fs.Starship))
            .ToArray();
        return new BattleArmadaSnapshot(ships, f.Pick is { } menu ? new BattlePickSnapshot(menu.Row, menu.Column) : null);
    }
}

/// <summary>How the game was lost (<see cref="GameWorld.Loss"/>).</summary>
public enum GameLoss
{
    /// <summary>It isn't over.</summary>
    None,

    /// <summary>The host's flagship was lost in a battle (stage 4 decision 12).</summary>
    FlagshipLost,

    /// <summary>The host's flagship surrendered to the Ur-Quan (stage 3b-1 item 6).</summary>
    Surrendered,

    /// <summary>The Kohr-Ah destroyed every race (stage 3c item 4, <see cref="GameWorld.KohrAhVictorious"/>).</summary>
    KohrAhVictorious,

    /// <summary>The host's ship set off the Utwig bomb (stage 3c item 8, <see cref="GameWorld.BombSetOff"/>).</summary>
    UtwigBomb,
}
