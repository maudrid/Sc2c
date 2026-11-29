// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Data;

namespace Crateris.Core.Systems;

/// <summary>
/// The star map and the systems generated from it, each generated once on
/// first use. Systems are deterministic, so a system is the same whoever
/// asks and whenever.
/// </summary>
public sealed class SystemCatalog
{
    private readonly SolarSystem?[] _systems;

    public SystemCatalog(StarMap map, SystemGenerator generator, Lifeforms? lifeforms = null, Story.StoryRules? storyRules = null)
        : this(map, generator, lifeforms, storyRules, new Dictionary<SystemStoryState, SystemCatalog>())
    {
    }

    private SystemCatalog(StarMap map, SystemGenerator generator, Lifeforms? lifeforms, Story.StoryRules? storyRules,
        Dictionary<SystemStoryState, SystemCatalog> family)
    {
        Map = map;
        Generator = generator;
        Lifeforms = lifeforms;
        StoryRules = storyRules;
        _systems = new SolarSystem?[map.Stars.Count];
        _family = family;
        lock (family)
            family.TryAdd(generator.Story, this);
    }

    // The catalogs of the same map and data for each story the systems follow (ForStory).
    private readonly Dictionary<SystemStoryState, SystemCatalog> _family;

    /// <summary>
    /// The systems as a story makes them (Procyon's world shielded until
    /// the Chmmr are unleashed, Spathiwa's once the Spathi shield
    /// themselves: <see cref="SystemStoryState"/>): this catalog if it's
    /// that story's, else the one of the same map and data for it, made
    /// once and kept (stage 3c item 11: the game's systems follow its story
    /// as UQM's generate theirs from it on each entry).
    /// </summary>
    public SystemCatalog ForStory(SystemStoryState story)
    {
        if (story == Generator.Story)
            return this;
        lock (_family)
        {
            if (_family.TryGetValue(story, out var catalog))
                return catalog;
        }
        _ = new SystemCatalog(Map, new SystemGenerator(Generator.Types, story), Lifeforms, StoryRules, _family);
        lock (_family)
            return _family[story];
    }

    public StarMap Map { get; }

    /// <summary>The kinds of creature, for the surfaces of worlds (loaded with the catalog from its data).</summary>
    public Lifeforms? Lifeforms { get; }

    public SystemGenerator Generator { get; }

    /// <summary>What the game's story state is made from (loaded with the catalog from its data).</summary>
    public Story.StoryRules? StoryRules { get; }

    public static SystemCatalog Load(string dataDirectory, SystemStoryState? story = null) =>
        new(StarMap.Load(dataDirectory), new SystemGenerator(PlanetTypes.Load(dataDirectory), story),
            Lifeforms.Load(dataDirectory), Story.StoryRules.Load(dataDirectory));

    /// <summary>The system of a star (map number).</summary>
    public SolarSystem this[int star] => _systems[star] ??= Generator.Generate(Map.Stars[star]);

    /// <summary>Whether the star has this planet, and, if a moon is given, the planet has that moon.</summary>
    public bool HasWorld(int star, int planet, int? moon)
    {
        if ((uint)star >= (uint)_systems.Length)
            return false;
        SolarSystem sys = this[star];
        if ((uint)planet >= (uint)sys.Planets.Count)
            return false;
        return moon is not int m || (uint)m < sys.Planets[planet].NumPlanets;
    }
}
