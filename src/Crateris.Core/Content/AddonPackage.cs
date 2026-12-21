// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// The add-ons are mounted and their indexes loaded as The Ur-Quan Masters
// 0.8.0 does (src/options.c mountAddonDir, mountDirZips, loadIndices and
// loadAddon; src/uqm/setup.c LoadKernel), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Content;

/// <summary>
/// One of UQM's add-on packages (<c>uqm-0.8.0-3domusic.uqm</c>,
/// <c>uqm-0.8.0-voice.uqm</c>): a zip whose files are in one folder named
/// for the add-on (<c>3domusic/</c>, <c>3dovoice/</c>), read in place. UQM
/// mounts the zips of its <c>addons</c> folder at <c>addons/</c>, so the
/// add-on's files are at <c>addons/3domusic/...</c>, the paths its index
/// names; loading it (<c>loadAddon</c>) reads every <c>.rmp</c> file in its
/// folder, in name order, as resource indexes. Load it into the content
/// with <see cref="ContentPackage.Load"/>.
/// </summary>
public sealed class AddonPackage : IDisposable
{
    /// <summary>Where UQM mounts the add-ons' zips.</summary>
    public const string MountFolder = "addons/";

    private readonly PackageZip _zip;

    private AddonPackage(PackageZip zip, string name)
    {
        _zip = zip;
        Name = name;
        Prefix = MountFolder + name + "/";
        // loadIndices: the folder's files matching \.[rR][mM][pP]$, sorted
        // as uio_getDirList sorts them (strcmp), each loaded in turn, a
        // later entry replacing an earlier one with the same id.
        string folder = name + "/";
        IndexFiles = zip.Files
            .Where(f => f.StartsWith(folder, StringComparison.Ordinal) && f.IndexOf('/', folder.Length) < 0
                && f.Length >= folder.Length + 4 && f[^4] == '.' && f[^3] is 'r' or 'R' && f[^2] is 'm' or 'M' && f[^1] is 'p' or 'P')
            .OrderBy(f => f, StringComparer.Ordinal)
            .ToList();
        if (IndexFiles.Count == 0)
            throw new ContentPackageException($"{zip.Path} has no resource index in {folder}: not the {name} add-on");
        var resources = new Dictionary<string, ResourceEntry>(StringComparer.Ordinal);
        foreach (string file in IndexFiles)
        {
            using var reader = new StreamReader(new MemoryStream(zip.TryRead(file)!));
            foreach (var (id, entry) in ResourceIndex.Parse(reader.ReadToEnd()))
                resources[id] = entry;
        }
        Resources = resources;
    }

    /// <summary>The add-on's name, its folder in the zip and under <c>addons/</c> (<c>3domusic</c>).</summary>
    public string Name { get; }

    /// <summary>Where the package file is.</summary>
    public string Path => _zip.Path;

    /// <summary>Its files' paths start with this: <c>addons/NAME/</c>.</summary>
    public string Prefix { get; }

    /// <summary>The index files read, in the order they were (their paths in the zip).</summary>
    public IReadOnlyList<string> IndexFiles { get; }

    /// <summary>Its index entries, by id (its index files' together).</summary>
    public IReadOnlyDictionary<string, ResourceEntry> Resources { get; }

    /// <summary>The paths of its files where UQM sees them (<c>addons/3domusic/battle.ogg</c>).</summary>
    public IEnumerable<string> Files => _zip.Files.Select(f => MountFolder + f);

    /// <summary>
    /// Opens an add-on package whose files are in the folder
    /// <paramref name="name"/>. With <paramref name="expectedSha256"/> the
    /// file must match it; null only for packages tests make themselves.
    /// </summary>
    public static AddonPackage Open(string path, string name, string? expectedSha256)
    {
        var zip = PackageZip.Open(path, expectedSha256, $"the official UQM 0.8.0 {name} add-on");
        try
        {
            return new AddonPackage(zip, name);
        }
        catch
        {
            zip.Dispose();
            throw;
        }
    }

    /// <summary>Opens one of the official add-ons, checking its SHA-256 unless <paramref name="checkOfficial"/> is off (test packages).</summary>
    public static AddonPackage Open(string path, OfficialPackage official, bool checkOfficial = true) =>
        Open(path, official.AddonName ?? throw new ArgumentException($"{official.Title} isn't an add-on", nameof(official)),
            checkOfficial ? official.Sha256 : null);

    /// <summary>Whether it holds a file at this path (<c>addons/NAME/...</c>).</summary>
    public bool HasFile(string path) =>
        path.StartsWith(MountFolder, StringComparison.Ordinal) && _zip.HasFile(path[MountFolder.Length..]);

    /// <summary>A file's size by its path (<c>addons/NAME/...</c>), or null if it has none there.</summary>
    public long? SizeOf(string path) =>
        path.StartsWith(MountFolder, StringComparison.Ordinal) ? _zip.SizeOf(path[MountFolder.Length..]) : null;

    /// <summary>A file's bytes by its path (<c>addons/NAME/...</c>), or null if it has none there; safe from any thread.</summary>
    public byte[]? TryRead(string path) =>
        path.StartsWith(MountFolder, StringComparison.Ordinal) ? _zip.TryRead(path[MountFolder.Length..]) : null;

    public void Dispose() => _zip.Dispose();
}
