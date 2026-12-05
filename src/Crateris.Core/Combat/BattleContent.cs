// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/init.c: InitSpace;
// src/uqm/cons_res.c: load_gravity_well; src/uqm/setup.c: StatusFrame;
// src/uqm/collide.h: InitIntersectFrame), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;

namespace Crateris.Core.Combat;

/// <summary>
/// The graphics a battle draws, by resource id: each ship's (as its
/// description names it, <see cref="ShipGraphics.BattleResources"/>) and
/// the arena's: InitSpace's stars, explosions, blasts and asteroids, the
/// status panel's frames (StatusFrame, loaded at start by setup.c) and the
/// planet, any planet type's or a shielded world's (load_gravity_well).
/// </summary>
public static class BattleResources
{
    /// <summary>STAR_MASK_PMAP_ANIM (stars_in_space): the stars, and in its last frame floating crew, lasers and ion trails.</summary>
    public const string Stars = "graphics.stars";

    /// <summary>STATUS_MASK_PMAP_ANIM (StatusFrame): the status panel's frames.</summary>
    public const string Status = "graphics.status";

    /// <summary>BOOM_*_MASK_PMAP_ANIM (explosion): a ship or shot blowing up, big, medium and small.</summary>
    public static readonly IReadOnlyList<string> Explosion = Views("graphics.boom");

    /// <summary>BLAST_*_MASK_PMAP_ANIM (blast): a shot's hit, big, medium and small.</summary>
    public static readonly IReadOnlyList<string> Blast = Views("graphics.blast");

    /// <summary>ASTEROID_*_MASK_PMAP_ANIM (asteroid): an asteroid's spin, big, medium and small.</summary>
    public static readonly IReadOnlyList<string> Asteroid = Views("graphics.asteroid");

    private static string[] Views(string name) => new[] { $"{name}.large", $"{name}.medium", $"{name}.small" };

    /// <summary>Every planet sprite a battle can have, each type's and a shielded world's, big, medium and small.</summary>
    public static IEnumerable<IReadOnlyList<string>> Planets(PlanetTypes planets) =>
        Enumerable.Range(0, planets.Count).Select(i => planets[i].BattleSprites).Append(planets.ShieldedBattleSprites);

    /// <summary>The arena's resources: the stars, explosions, blasts, asteroids, status panel and every planet.</summary>
    public static IEnumerable<string> Arena(PlanetTypes planets) =>
        new[] { Stars, Status }.Concat(Explosion).Concat(Blast).Concat(Asteroid)
            .Concat(Planets(planets).SelectMany(p => p));

    /// <summary>Every graphics resource a battle between <paramref name="ships"/> draws, each once (the ships' race strings, a string table, aside).</summary>
    public static IReadOnlyList<string> All(IEnumerable<ShipDescription> ships, PlanetTypes planets) =>
        ships.SelectMany(s => s.Graphics.BattleResources()).Concat(Arena(planets)).Distinct().ToList();

    /// <summary>
    /// The sheets a battle tests for contact: the big size only, as
    /// InitIntersectFrame takes an element's frame from farray[0]. Each
    /// ship's ship, weapon and special, and its status panel's icons (frame
    /// 1, its silhouette, is what ModifySilhouette in weapon.c tests the
    /// VUX's limpets against as it places them on a ship's captain's
    /// window), the asteroids, blasts, explosions and stars, and every planet.
    /// </summary>
    public static IReadOnlyList<string> ContactSheets(IEnumerable<ShipDescription> ships, PlanetTypes planets)
    {
        var sheets = new List<string>();
        foreach (var ship in ships)
        {
            foreach (var views in new[] { ship.Graphics.Ship, ship.Graphics.Weapon, ship.Graphics.Special })
                if (ShipGraphics.Sheets(views) is { } s)
                    sheets.Add(s[0]);
            if (ship.Graphics.Icons is { } icons)
                sheets.Add(icons);
        }
        sheets.AddRange(new[] { Asteroid[0], Blast[0], Explosion[0], Stars });
        sheets.AddRange(Planets(planets).Select(p => p[0]));
        return sheets.Distinct().ToList();
    }
}

/// <summary>
/// The shapes a battle tests for contact (<see cref="BattleResources.ContactSheets"/>),
/// each frame's mask as UQM's loader and TFB_DrawCanvas_Intersect make it
/// (<see cref="ContactShapes.Frame"/>; the planets, true colour without
/// alpha, as converted to the screen's format).
/// </summary>
public sealed class BattleShapes
{
    private BattleShapes(IReadOnlyDictionary<string, IReadOnlyList<IntersectFrame>> sheets) => Sheets = sheets;

    /// <summary>Every sheet's frames, by resource id.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<IntersectFrame>> Sheets { get; }

    /// <summary>A sheet's frames, by resource id.</summary>
    public IReadOnlyList<IntersectFrame> this[string resourceId] => Sheets.TryGetValue(resourceId, out var frames)
        ? frames : throw new KeyNotFoundException($"no battle shapes for {resourceId}");

    /// <summary>
    /// The shapes for a battle between <paramref name="ships"/>, from sheets
    /// decoded once for everything that uses them. The game makes them for
    /// every ship a battle can have (<see cref="World.BattleKit.Fighters"/>)
    /// as the content is opened.
    /// </summary>
    public static BattleShapes Load(AnimationSheets decoded, IEnumerable<ShipDescription> ships, PlanetTypes planets)
    {
        var list = ships.ToList();
        var shapes = Load(decoded, BattleResources.ContactSheets(list, planets));
        // A ship turns through 16 facings, a frame each (ship_preprocess). The
        // Sa-Matra never turns: its hull is frame 0, its turret's frames 1 to
        // 10 and its gate's from 11 on the same sheet (lastbat.c).
        const int saMatraFrames = 12;
        foreach (var ship in list)
        {
            string hull = ShipGraphics.Sheets(ship.Graphics.Ship)?[0]
                ?? throw new ContentPackageException($"{ship.Id} has no ship graphics to fight with");
            int needs = ship.Id == SaMatraShip.Id ? saMatraFrames : UqmMath.Facings;
            if (shapes[hull].Count < needs)
                throw new ContentPackageException($"{hull} has {shapes[hull].Count} frames; {(ship.Id == SaMatraShip.Id ? "the Sa-Matra" : "a ship")} needs {needs}");
        }
        return shapes;
    }

    /// <summary>
    /// The shapes of these sheets. Every frame must have a known mask, and
    /// every sheet a frame; anything wrong is a <see cref="ContentPackageException"/>,
    /// found when it's made rather than in a battle (the game makes them as the
    /// content is opened, headless too).
    /// </summary>
    public static BattleShapes Load(AnimationSheets decoded, IEnumerable<string> sheets)
    {
        var loaded = new Dictionary<string, IReadOnlyList<IntersectFrame>>();
        try
        {
            foreach (string id in sheets)
            {
                var frames = decoded[id].Select(f => ContactShapes.Frame(f.Frame, f.Image)).ToList();
                if (frames.Count == 0)
                    throw new ContentPackageException($"{id} has no images");
                // Every kind of image the loader makes has a shape
                // (ContactShapes.Frame), so this only guards against one that hasn't.
                int unknown = frames.FindIndex(f => f.Mask is null);
                if (unknown >= 0)
                    throw new ContentPackageException($"{id} frame {unknown} is tested for contact, but its shape can't be read");
                loaded[id] = frames;
            }
        }
        catch (Exception e) when (e is not ContentPackageException)
        {
            throw new ContentPackageException($"the battle's shapes couldn't be read: {e.Message}", e);
        }
        return new BattleShapes(loaded);
    }
}

/// <summary>
/// The sheets a battle runs with, from the content: each resource's frames
/// counted (the zoom's sizes take an index round their own count), and for
/// the sheets collisions test (the big size) their shapes from
/// <see cref="BattleShapes"/>.
/// </summary>
public sealed class BattleSheets
{
    private readonly AnimationSheets _decoded;
    private readonly BattleShapes _shapes;
    private readonly Dictionary<string, Sheet> _sheets = new();
    private readonly Dictionary<string, Views> _views = new();

    // Sheets and views are made when first asked for, from several threads
    // at once (the tests replaying battles in parallel): one lock for both.
    private readonly object _lock = new();

    public BattleSheets(AnimationSheets decoded, BattleShapes shapes)
    {
        _decoded = decoded;
        _shapes = shapes;
    }

    /// <summary>A sheet by resource id.</summary>
    public Sheet this[string resourceId]
    {
        get
        {
            lock (_lock)
            {
                if (!_sheets.TryGetValue(resourceId, out var sheet))
                {
                    var frames = _decoded[resourceId];
                    _sheets[resourceId] = sheet = new Sheet(resourceId, frames.Count,
                        _shapes.Sheets.TryGetValue(resourceId, out var shapes) ? shapes : null,
                        frames.Select(f => new FrameRect(f.Image.Width, f.Image.Height, f.Frame.HotSpotX, f.Frame.HotSpotY))
                            .ToArray());
                }
                return sheet;
            }
        }
    }

    /// <summary>
    /// A farray: the sheets load_animation loads for a RACE_DESC's three
    /// sizes (<see cref="ShipGraphics.Sheets"/>), or null for none. The same
    /// sheets give the same <see cref="Combat.Views"/>, as UQM's farray is
    /// the one array in the RACE_DESC (the AI tells a ship's special shots
    /// by it: <see cref="RaceDesc.Special"/>).
    /// </summary>
    public Views? Views(IReadOnlyList<string?> resources)
    {
        if (ShipGraphics.Sheets(resources) is not { } sheets)
            return null;
        string key = string.Join("\n", sheets);
        lock (_lock)
        {
            if (!_views.TryGetValue(key, out var views))
                _views[key] = views = new Views(sheets.Select(s => this[s]).ToArray());
            return views;
        }
    }

    /// <summary>The arena's sheets (InitSpace's), with a planet's battle sprites (load_gravity_well).</summary>
    public BattleArena Arena(IReadOnlyList<string> planet) => new(
        new Views(this[BattleResources.Stars]), Views(BattleResources.Asteroid)!, Views(BattleResources.Blast)!,
        Views(BattleResources.Explosion)!, Views(planet)!);
}

/// <summary>
/// The sheets a battle in the world flies with: a ship's (its RACE_DESC's
/// three sizes, <see cref="BattleSheets.Views"/>) and the arena's, with the
/// planet a battle is fought by (BATTLE_PLANET, load_gravity_well). The
/// game's come from the content (<see cref="ContentBattleGraphics"/>); tests
/// may give sheets of their own.
/// </summary>
public interface IBattleGraphics
{
    /// <summary>A farray for a RACE_DESC's three sizes (<see cref="ShipGraphics.Ship"/> and the like), or null for none.</summary>
    Views? Views(IReadOnlyList<string?> resources);

    /// <summary>
    /// The arena, its planet by <paramref name="battlePlanet"/>, a world's
    /// data_index as BATTLE_PLANET holds it (load_gravity_well: a shielded
    /// world's shield, or its planet type's sprites).
    /// </summary>
    BattleArena Arena(byte battlePlanet);
}

/// <summary>A battle's sheets from the content (<see cref="BattleSheets"/>) and the planets' types.</summary>
public sealed class ContentBattleGraphics : IBattleGraphics
{
    private readonly BattleSheets _sheets;
    private readonly PlanetTypes _planets;

    public ContentBattleGraphics(BattleSheets sheets, PlanetTypes planets)
    {
        _sheets = sheets;
        _planets = planets;
    }

    public Views? Views(IReadOnlyList<string?> resources) => _sheets.Views(resources);

    public BattleArena Arena(byte battlePlanet) => _sheets.Arena(WorldTypes.IsShielded(battlePlanet)
        ? _planets.ShieldedBattleSprites
        : _planets[WorldTypes.PlanetType(battlePlanet)].BattleSprites);
}
