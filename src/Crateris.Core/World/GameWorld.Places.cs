// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Hyperspace;
using Crateris.Core.Uqm;

namespace Crateris.Core.World;

/// <summary>What a ship can come to at a wreck's place (<see cref="PlaceThing"/>); its numbers are on the wire.</summary>
public enum PlaceKind : byte
{
    /// <summary>A player's wreck, to give crew.</summary>
    Wreck,

    /// <summary>A world of the system: a planet to fly to (from the outer view) or orbit, a moon, Earth's starbase.</summary>
    World,

    /// <summary>A star, in hyperspace.</summary>
    Star,

    /// <summary>A portal into QuasiSpace, in hyperspace.</summary>
    Portal,

    /// <summary>A battle going on, to join.</summary>
    Battle,
}

/// <summary>
/// One of the things where a ship has come to a wreck: the wreck's player
/// (<paramref name="Wreck"/>), or <paramref name="Number"/> the planet
/// (with its <paramref name="Moon"/>, if it's one), the star or the battle.
/// </summary>
public readonly record struct PlaceThing(PlaceKind Kind, string Wreck = "", int Number = 0, int? Moon = null)
{
    public static PlaceThing OfWreck(string id) => new(PlaceKind.Wreck, id);

    public static PlaceThing OfWorld((int Planet, int? Moon) world) => new(PlaceKind.World, "", world.Planet, world.Moon);

    public static PlaceThing OfStar(int star) => new(PlaceKind.Star, "", star);

    public static PlaceThing OfPortal => new(PlaceKind.Portal);

    public static PlaceThing OfBattle(int battle) => new(PlaceKind.Battle, "", battle);
}

/// <summary>A ship stopped at a wreck, for its player to choose: what's there, the wrecks first (<see cref="GameWorld.TakePlaceOffers"/>).</summary>
public sealed record PlaceOffer(string Player, IReadOnlyList<PlaceThing> Things)
{
    /// <summary>The first wreck.</summary>
    public string Wreck => Things[0].Wreck;
}

/// <summary>
/// Where a ship stopped at a wreck (<see cref="PlayerShip.Place"/>; not
/// saved): what's there, and what its player has chosen.
/// </summary>
internal sealed class PlaceStop
{
    public required IReadOnlyList<PlaceThing> Things { get; init; }

    /// <summary>Where the ship stopped.</summary>
    public required BattlePlace At { get; init; }

    /// <summary>How far from everything there its ship must be to have left the place, in pixels of its screen: further than it stopped from any of it.</summary>
    public required long Reach { get; init; }

    /// <summary>The world frame until which the ship takes no keys unless its player answers: those held as it flew in go on coming until their screen shows the choice.</summary>
    public required long HeldUntil { get; init; }

    /// <summary>Whether its player has chosen something to go to, and so has no menu up (it may have been refused, or a battle have no room yet).</summary>
    public bool Answered { get; set; }

    /// <summary>Whether the keys held as it flew in have come up.</summary>
    public bool KeysUp { get; set; }

    /// <summary>What its player chose to go to, on the ship's next frame.</summary>
    public PlaceThing? Entering { get; set; }

    /// <summary>The ship flies on: it passes over what's there until it's well clear.</summary>
    public bool FlyingOn { get; set; }
}

// A wreck with something else in its place (the owner, 2026-12-24): its player chooses which.
public sealed partial class GameWorld
{
    // How long a ship stopped at a wreck takes no keys, its player not answering: three seconds, more than the way there
    // and back of a slow connection. (However their menu closes, it answers; this is for an answer that never comes.)
    private const int PlaceHoldFrames = 72;

    private readonly List<PlaceOffer> _placeOffers = new();

    // What ships would have gone into in this frame but for the wrecks there (KeptFrom), until FlyIntoWrecks offers it.
    private readonly List<(Player Player, PlaceThing Thing, List<Player> Wrecks)> _keptFrom = new();

    /// <summary>
    /// How near things are to be in one place for a ship, in pixels of its
    /// screen: a wreck's reach and the ship's own size from its middle (large
    /// in hyperspace, a few pixels in a system). Nearer than this the ship
    /// can touch the one before it comes within the other's reach.
    /// </summary>
    private int PlaceReach(PlayerShip ship) => Settings.BattleMarkerReach
        + (Shapes is not { } shapes ? 0 : ship.Ip is null ? _hyperSize ??= Size(shapes.HyperFlagship) : _ipSize ??= Size(shapes.IpFlagship));

    private int? _hyperSize, _ipSize;

    private static int Size(IEnumerable<IntersectFrame> facings) => facings.Max(f =>
        Math.Max(Math.Max(f.HotSpotX, f.Width - f.HotSpotX), Math.Max(f.HotSpotY, f.Height - f.HotSpotY)));

    /// <summary>
    /// The ships stopped at a wreck since the last call, each with what's
    /// there, for their players to choose from: the wrecks to rescue
    /// (<see cref="Revive"/>), and what else they can go to
    /// (<see cref="ChoosePlace"/>).
    /// </summary>
    public List<PlaceOffer> TakePlaceOffers()
    {
        var all = _placeOffers.ToList();
        _placeOffers.Clear();
        return all;
    }

    /// <summary>
    /// The player of a ship stopped at a wreck (<see cref="TakePlaceOffers"/>)
    /// chooses one of the other things there, which the ship goes to on its
    /// next frame as if it had just touched it (a world, a star, a portal, a
    /// battle), or null to fly on, over everything there. A wreck is chosen
    /// by giving it crew. Refused with a reason, changing nothing.
    /// </summary>
    public RescueRefusal ChoosePlace(string id, PlaceThing? thing)
    {
        if (GameOver)
            return RescueRefusal.GameOver;
        if (Find(id) is not { InWorld: true } player)
            return RescueRefusal.NoOne;
        if (StopOf(player) is not { FlyingOn: false } place)
            return thing is null ? RescueRefusal.None : RescueRefusal.Moved;
        if (thing is not { } chosen)
        {
            place.Entering = null;
            place.FlyingOn = true;
            return RescueRefusal.None;
        }
        place.Answered = true;   // refused below, too: the ship's keys are its player's again
        if (HostPaused)
            return RescueRefusal.HostPaused;
        if (StoryPaused)
            return RescueRefusal.Paused;
        if (chosen.Kind == PlaceKind.Wreck || !place.Things.Contains(chosen) || OffsetOf(chosen, player.Ship) is null)
            return RescueRefusal.Moved;
        place.Entering = chosen;
        return RescueRefusal.None;
    }

    // The ship's stop, while it's still where it stopped.
    private static PlaceStop? StopOf(Player player) =>
        player.Ship.Place is { } place && Flying(player) && PlaceOf(player.Ship) == place.At ? place : null;

    // How far a thing in the ship's part of the world is from it, in pixels of its screen; null if it's gone: a battle
    // can end, a portal close and a wreck be revived while the player chooses.
    private (long X, long Y)? OffsetOf(PlaceThing thing, PlayerShip ship)
    {
        switch (thing.Kind)
        {
            case PlaceKind.Wreck:
                return Find(thing.Wreck) is { } wreck && IsWreck(wreck) && PlaceOf(wreck.Ship) is var lies && InPlace(lies, ship)
                    ? OffsetOf(lies, ship) : null;
            case PlaceKind.Battle:
                return _battles.FirstOrDefault(b => b.Id == thing.Number) is { } wb && InPlace(wb.Place, ship) ? OffsetOf(wb.Place, ship) : null;
            case PlaceKind.World:
                return ship.Ip?.ScreenOf((thing.Number, thing.Moon)) is { } at ? (at.X - ship.Ip.Screen.X, at.Y - ship.Ip.Screen.Y) : null;
            case PlaceKind.Star:
                return ship.Ip is null && Systems?.Map.Stars[thing.Number] is { } star ? OffsetOf(InUniverse(star.X, star.Y), ship) : null;
            default:
                return PortalBy(ship) is { } portal ? OffsetOf(InUniverse(portal.X, portal.Y), ship) : null;
        }
    }

    private static BattlePlace InUniverse(short x, short y) => new(null, null, Units.UniverseToLogX(x), Units.UniverseToLogY(y));

    // The portal nearest a ship in hyperspace, if it's near enough to touch (its image and the ship's) or in one place with a wreck there.
    private (short X, short Y)? PortalBy(PlayerShip ship) => ship.Ip is not null || ship.InQuasiSpace ? null
        : OpenPortals(quasiSpace: false).Select(p => (At: (p.X, p.Y), Off: OffsetOf(InUniverse(p.X, p.Y), ship)))
            .Where(p => Within(p.Off, 3 * PlaceReach(ship))).OrderBy(p => p.Off.X * p.Off.X + p.Off.Y * p.Off.Y)
            .Select(p => ((short, short)?)p.At).FirstOrDefault();

    private static bool Within((long X, long Y) offset, long reach) => offset.X * offset.X + offset.Y * offset.Y <= reach * reach;

    private static (long X, long Y) Between((long X, long Y) a, (long X, long Y) b) => (a.X - b.X, a.Y - b.Y);

    /// <summary>
    /// The keys a ship takes: none as it stops at a wreck, until those held
    /// then have come up and its player has answered, or had time to.
    /// </summary>
    private ShipInput KeysAtPlace(PlayerShip ship, ShipInput input)
    {
        if (ship.Place is not { FlyingOn: false } place)
            return input;
        if ((input & (ShipInput.Left | ShipInput.Right | ShipInput.Thrust)) == 0)
            place.KeysUp = true;
        return place.KeysUp && (place.Answered || Frame >= place.HeldUntil) ? input : ShipInput.None;
    }

    // What a ship's player chose to go to, if it's of this kind.
    private static PlaceThing? Entering(PlayerShip ship, PlaceKind kind) =>
        ship.Place?.Entering is { } thing && thing.Kind == kind ? thing : null;

    // The wrecks a ship flying free could rescue in one place with it, or with what it touches (how far that is from it).
    private List<Player> WrecksBy(Player player, (long X, long Y)? touched = null)
    {
        if (player.Ship.Hold.Crew < 2)
            return new List<Player>();
        int reach = PlaceReach(player.Ship);
        return _players.Where(w => w != player && OffsetOf(PlaceThing.OfWreck(w.Id), player.Ship) is { } offset
            && (Within(offset, reach) || touched is { } t && Within(Between(offset, t), reach))).ToList();
    }

    /// <summary>
    /// Whether a ship touching <paramref name="thing"/> doesn't go into it:
    /// its player has been offered it here (and is choosing, or flying on
    /// past it), or there's a wreck to rescue here too, and the ship stops
    /// for its player to choose (FlyIntoWrecks).
    /// </summary>
    private bool KeptFrom(Player player, PlaceThing thing)
    {
        if (player.Ship.Place?.Things.Contains(thing) == true)
            return true;
        var wrecks = WrecksBy(player, OffsetOf(thing, player.Ship));
        if (wrecks.Count == 0)
            return false;
        player.Ship.Flight.Stop();
        player.Ship.Ip?.Stop();
        _keptFrom.Add((player, thing, wrecks));
        return true;
    }

    // Each stop followed: gone once its ship is out of flight or elsewhere, or, flying on, clear of everything there;
    // one moved on by its keys flies on.
    private void FollowPlaces()
    {
        foreach (var player in _players)
        {
            var ship = player.Ship;
            if (ship.Place is not { } place)
                continue;
            if (!Flying(player) || !InPlace(place.At, ship))
            {
                ship.Place = null;
                continue;
            }
            if (PlaceOf(ship) != place.At || place.Entering is { } thing && OffsetOf(thing, ship) is null)
            {
                place.Entering = null;
                place.FlyingOn = true;
            }
            if (place.FlyingOn && !place.Things.Any(t => OffsetOf(t, ship) is { } offset && Within(offset, place.Reach)))
                ship.Place = null;
        }
    }

    // A ship stopped at a wreck: what's there gathered, and offered to its player. What it touched is among it however far it is.
    private void StopAtPlace(Player player, List<PlaceThing> touched, IEnumerable<Player> byWhatItTouched)
    {
        var ship = player.Ship;
        ship.Flight.Stop();
        ship.Ip?.Stop();
        ship.Flight.ClearAutopilot();   // or it would fly the ship on
        var wrecks = WrecksBy(player).Union(byWhatItTouched).ToList();
        var things = _players.Where(wrecks.Contains).Select(w => PlaceThing.OfWreck(w.Id)).ToList();
        things.AddRange(touched.Union(ThingsBy(player, wrecks)));
        long furthest = things.Select(t => OffsetOf(t, ship)).OfType<(long X, long Y)>().Max(o => (long)Math.Sqrt(o.X * o.X + o.Y * o.Y));
        ship.Place = new PlaceStop
        {
            Things = things, At = PlaceOf(ship), HeldUntil = Frame + PlaceHoldFrames,
            Reach = Math.Max(PlaceReach(ship), furthest + Settings.BattleMarkerReach),
        };
        foreach (var thing in things)
        {
            if (thing.Kind == PlaceKind.Wreck)
                _seenOutOfWreck.Remove((player.Id, thing.Wreck));
            else if (thing.Kind == PlaceKind.Battle)
                _battles.First(b => b.Id == thing.Number).SeenOutOfReach.Remove(player.Id);
        }
        _placeOffers.Add(new PlaceOffer(player.Id, things));
    }

    // What else a ship could go to in one place with it, or with those wrecks.
    private IEnumerable<PlaceThing> ThingsBy(Player player, List<Player> wrecks)
    {
        var ship = player.Ship;
        int reach = PlaceReach(ship);
        var there = wrecks.Select(w => OffsetOf(PlaceOf(w.Ship), ship)).ToList();
        return Things().Where(t => OffsetOf(t, ship) is { } offset
            && (Within(offset, reach) || there.Any(w => Within(Between(offset, w), reach))));

        IEnumerable<PlaceThing> Things()
        {
            if (ship.Ip is { } ip)
            {
                foreach (var world in ip.Worlds)
                    yield return PlaceThing.OfWorld(world);
            }
            else if (Systems is not null && !ship.InQuasiSpace)   // no battle is fought in QuasiSpace, so no wreck lies there
            {
                if (!KeptFromStars(ship))
                    foreach (var star in Systems.Map.Stars)
                        yield return PlaceThing.OfStar(star.Number);
                yield return PlaceThing.OfPortal;
            }
            foreach (var wb in _battles.Where(wb => MayJoin(wb, player)))
                yield return PlaceThing.OfBattle(wb.Id);
        }
    }
}
