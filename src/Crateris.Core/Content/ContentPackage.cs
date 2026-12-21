// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// The resource index rules follow The Ur-Quan Masters 0.8.0
// (src/libs/resource/propfile.c PropFile_from_string and resinit.c
// newResourceDesc and process_resource_desc),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.IO.Compression;
using System.Security.Cryptography;

namespace Crateris.Core.Content;

/// <summary>One entry of a resource index: an id, its type (BINTAB, GFXRES, STRTAB and so on) and its value (usually a path).</summary>
public sealed record ResourceEntry(string Id, string Type, string Value);

/// <summary>
/// UQM's resource index files (<c>uqm.rmp</c>, the <c>.key</c> files): one
/// <c>id = TYPE:value</c> per line, read with UQM's property file rules.
/// </summary>
public static class ResourceIndex
{
    /// <summary>The type UQM gives an entry with no type, or a type it doesn't know.</summary>
    public const string UnknownType = "UNKNOWNRES";

    /// <summary>The types UQM 0.8.0 registers (every InstallResTypeVectors call).</summary>
    public static readonly IReadOnlySet<string> KnownTypes = new HashSet<string>(StringComparer.Ordinal)
    {
        "3DOVID", "BINTAB", "BOOLEAN", "COLOR", "CONVERSATION", "FONTRES", "GFXRES",
        "INT32", "MUSICRES", "SHIP", "SNDRES", "STRING", "STRTAB", UnknownType,
    };

    /// <summary>
    /// Reads an index as PropFile_from_string does: blank lines and lines
    /// starting with '#' are skipped, a '#' ends a line, key and value are
    /// trimmed, and a line without '=' is ignored. A later entry with the
    /// same id replaces an earlier one (process_resource_desc). The type
    /// is what comes before the first ':'; with no ':', or a type UQM
    /// doesn't register, the entry is UNKNOWNRES with the whole value
    /// (newResourceDesc).
    /// </summary>
    public static IReadOnlyDictionary<string, ResourceEntry> Parse(string text)
    {
        var entries = new Dictionary<string, ResourceEntry>(StringComparer.Ordinal);
        int i = 0, len = text.Length;
        while (i < len)
        {
            while (i < len && IsSpace(text[i]))
                i++;
            if (i >= len)
                break;
            if (text[i] == '#')
            {
                SkipLine(text, ref i);
                continue;
            }
            int keyStart = i;
            while (i < len && text[i] != '=' && text[i] != '\n' && text[i] != '#')
                i++;
            if (i >= len)
                break;   // a bare key at the end
            if (text[i] != '=')
            {
                SkipLine(text, ref i);   // a key without a value
                continue;
            }
            int keyEnd = i;
            while (keyEnd > keyStart && IsSpace(text[keyEnd - 1]))
                keyEnd--;
            i++;
            while (i < len && text[i] != '#' && text[i] != '\n' && IsSpace(text[i]))
                i++;
            int valueStart = i;
            while (i < len && text[i] != '#' && text[i] != '\n')
                i++;
            int valueEnd = i;
            while (valueEnd > valueStart && IsSpace(text[valueEnd - 1]))
                valueEnd--;
            SkipLine(text, ref i);

            string key = text[keyStart..keyEnd];
            string value = text[valueStart..valueEnd];
            int colon = value.IndexOf(':');
            entries[key] = colon >= 0 && KnownTypes.Contains(value[..colon])
                ? new ResourceEntry(key, value[..colon], value[(colon + 1)..])
                : new ResourceEntry(key, UnknownType, value);
        }
        return entries;
    }

    // C's isspace in the "C" locale.
    private static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\v' or '\f' or '\r';

    private static void SkipLine(string text, ref int i)
    {
        while (i < text.Length && text[i] != '\n')
            i++;
        i++;
    }
}

/// <summary>Why a content package can't be used.</summary>
public sealed class ContentPackageException : Exception
{
    public ContentPackageException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}

/// <summary>
/// A package file opened for reading: one zip, kept open, its files by
/// path. Opening it checks its SHA-256 when one is expected, with one
/// open file for both the check and the reading, so what is read is what
/// was checked. Its files can be read from any thread (they take turns).
/// </summary>
internal sealed class PackageZip : IDisposable
{
    private readonly ZipArchive _zip;
    private readonly Dictionary<string, ZipArchiveEntry> _files;

    private PackageZip(string path, ZipArchive zip)
    {
        Path = path;
        _zip = zip;
        _files = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
        foreach (var e in zip.Entries)
        {
            if (!e.FullName.EndsWith('/'))
                _files[e.FullName] = e;
        }
    }

    public string Path { get; }

    public IEnumerable<string> Files => _files.Keys;

    /// <summary>
    /// Opens a package file; with <paramref name="expectedSha256"/> it must
    /// match it, else it isn't <paramref name="what"/> ("the official UQM
    /// 0.8.0 content").
    /// </summary>
    public static PackageZip Open(string path, string? expectedSha256, string what)
    {
        if (!File.Exists(path))
            throw new ContentPackageException($"{path} doesn't exist");
        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Not readable (its permissions, a disk error): said as any other bad package (audit finding F40).
            throw new ContentPackageException($"{path} can't be read: {e.Message}", e);
        }
        try
        {
            if (expectedSha256 is not null)
            {
                string actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                if (!string.Equals(actual, expectedSha256, StringComparison.OrdinalIgnoreCase))
                    throw new ContentPackageException(
                        $"{path} isn't {what} (SHA-256 {actual}, expected {expectedSha256})");
                stream.Position = 0;
            }
            return new PackageZip(path, new ZipArchive(stream, ZipArchiveMode.Read));
        }
        catch (InvalidDataException e)
        {
            stream.Dispose();
            throw new ContentPackageException($"{path} isn't a zip file: {e.Message}", e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            stream.Dispose();
            throw new ContentPackageException($"{path} can't be read: {e.Message}", e);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    public bool HasFile(string path) => _files.ContainsKey(path);

    /// <summary>A file's size in bytes; null if there's none at that path.</summary>
    public long? SizeOf(string path) => _files.TryGetValue(path, out var e) ? e.Length : null;

    /// <summary>A file's bytes; null if there's none at that path.</summary>
    public byte[]? TryRead(string path)
    {
        if (!_files.TryGetValue(path, out var entry))
            return null;
        // The package is one open file, so reads take turns.
        lock (_zip)
        {
            using var s = entry.Open();
            using var m = new MemoryStream((int)entry.Length);
            s.CopyTo(m);
            return m.ToArray();
        }
    }

    public void Dispose() => _zip.Dispose();
}

/// <summary>
/// The UQM 0.8.0 content package (<c>uqm-0.8.0-content.uqm</c>, a zip),
/// read in place as UQM reads it, never unpacked or changed. Opening it
/// checks its SHA-256 against the official release's, so the engine only
/// uses the official content (<c>docs/design.md</c>, "First-run content
/// download"). Files are named by their path in the package
/// (<c>base/gamestrings.txt</c>) or found through the resource index
/// (<c>uqm.rmp</c>). Add-ons (<see cref="AddonPackage"/>: the 3DO music and
/// voices) can be loaded on top, as UQM's <c>loadAddon</c> loads them: their
/// index entries replace the base's with the same id, and their files are
/// read at <c>addons/NAME/...</c>, where UQM mounts them. Not thread-safe
/// (but files can be read from any thread).
///
/// The file stays open while the package is in use; it can be renamed or
/// deleted meanwhile but not written to. Code that replaces the package
/// (a new download) writes a new file next to it and moves it into place.
/// </summary>
public sealed class ContentPackage : IDisposable
{
    /// <summary>The package's file name, as the UQM project publishes it.</summary>
    public const string FileName = "uqm-0.8.0-content.uqm";

    /// <summary>The official package's size in bytes.</summary>
    public const long OfficialSize = 11_547_353;

    /// <summary>The official package's SHA-256, from the UQM project's SourceForge download on 2026-11-01.</summary>
    public const string OfficialSha256 = "77d75ac25e6fb755a33c4ba3b38a7b7bc41fcbc02896891b0cc9ac9214b72eef";

    /// <summary>Where the official package is downloaded from (SourceForge redirects to a mirror).</summary>
    public const string DownloadUrl = "https://sourceforge.net/projects/sc2/files/UQM/0.8/uqm-0.8.0-content.uqm/download";

    /// <summary>The resource index inside the package.</summary>
    public const string IndexFile = "uqm.rmp";

    private readonly PackageZip _zip;
    private readonly Dictionary<string, ResourceEntry> _resources;
    private readonly List<AddonPackage> _addons = new();

    private ContentPackage(PackageZip zip)
    {
        _zip = zip;
        var index = zip.TryRead(IndexFile)
            ?? throw new ContentPackageException($"{zip.Path} has no {IndexFile}: not a UQM content package");
        using var reader = new StreamReader(new MemoryStream(index));
        BaseResources = ResourceIndex.Parse(reader.ReadToEnd());
        _resources = new Dictionary<string, ResourceEntry>(BaseResources, StringComparer.Ordinal);
    }

    /// <summary>Where the package file is.</summary>
    public string Path => _zip.Path;

    /// <summary>
    /// The resource index, by id: the package's (<c>uqm.rmp</c>) with the
    /// loaded add-ons' entries over it.
    /// </summary>
    public IReadOnlyDictionary<string, ResourceEntry> Resources => _resources;

    /// <summary>The package's own resource index (<c>uqm.rmp</c>), without the add-ons'.</summary>
    public IReadOnlyDictionary<string, ResourceEntry> BaseResources { get; }

    /// <summary>The add-ons loaded, in the order they were.</summary>
    public IReadOnlyList<AddonPackage> Addons => _addons;

    /// <summary>The paths of the files in the package (not the add-ons': <see cref="AddonPackage.Files"/>).</summary>
    public IEnumerable<string> Files => _zip.Files;

    /// <summary>
    /// Opens a package. With <paramref name="expectedSha256"/> (the official
    /// hash by default) the file must match it; pass null only for test
    /// packages the tests make themselves.
    /// </summary>
    public static ContentPackage Open(string path, string? expectedSha256 = OfficialSha256)
    {
        var zip = PackageZip.Open(path, expectedSha256, "the official UQM 0.8.0 content");
        try
        {
            return new ContentPackage(zip);
        }
        catch
        {
            zip.Dispose();
            throw;
        }
    }

    /// <summary>A file's SHA-256, as lowercase hex.</summary>
    public static string Sha256Of(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    /// <summary>
    /// Loads an add-on as UQM's <c>loadAddon</c> does: its index entries
    /// replace any with the same id (the base's, or an add-on's loaded
    /// before), and its files are read at <c>addons/NAME/...</c>. The
    /// package owns it from then on and disposes it with itself. An add-on
    /// of a name already loaded is refused.
    /// </summary>
    public void Load(AddonPackage addon)
    {
        if (_addons.Any(a => a.Name == addon.Name))
            throw new ContentPackageException($"the add-on {addon.Name} is already loaded");
        _addons.Add(addon);
        foreach (var (id, entry) in addon.Resources)
            _resources[id] = entry;
    }

    /// <summary>
    /// Loads the 3DO add-ons as UQM's <c>LoadKernel</c> does (<c>setup.c</c>):
    /// the music if it's preferred, then the voices if speech is on, each
    /// only if its package is there. Speech is used only with the voices
    /// loaded (UQM's <c>usingSpeech</c>). Both are opened (and checked)
    /// before either is loaded, and neither may be loaded already, so one
    /// that's refused (or already loaded) leaves neither newly loaded; both
    /// are disposed then.
    /// </summary>
    public AddonsLoaded LoadAddons(AddonOptions options)
    {
        AddonPackage? music = null, voice = null;
        try
        {
            if (options.Prefer3doMusic && options.MusicPackage is { } m && File.Exists(m))
                music = AddonPackage.Open(m, OfficialPackages.Music, options.CheckOfficial);
            if (options.Speech && options.VoicePackage is { } v && File.Exists(v))
                voice = AddonPackage.Open(v, OfficialPackages.Voice, options.CheckOfficial);
            // As Load refuses one already loaded: checked for both before either is.
            foreach (var addon in new[] { music, voice })
            {
                if (addon is not null && _addons.Any(a => a.Name == addon.Name))
                    throw new ContentPackageException($"the add-on {addon.Name} is already loaded");
            }
        }
        catch
        {
            music?.Dispose();
            voice?.Dispose();
            throw;
        }
        if (music is not null)
            Load(music);
        if (voice is not null)
            Load(voice);
        return new AddonsLoaded(music is not null, voice is not null);
    }

    /// <summary>Whether the package (or a loaded add-on, at <c>addons/NAME/...</c>) holds a file at this path.</summary>
    public bool HasFile(string path) =>
        AddonOf(path) is { } addon ? addon.HasFile(path) : _zip.HasFile(path);

    /// <summary>A file's size in bytes, by its path (an add-on's at <c>addons/NAME/...</c>); null if there's none.</summary>
    public long? FileSize(string path) =>
        AddonOf(path) is { } addon ? addon.SizeOf(path) : _zip.SizeOf(path);

    /// <summary>A file's bytes, by its path (an add-on's at <c>addons/NAME/...</c>); safe from any thread. A missing file is a <see cref="ContentPackageException"/>.</summary>
    public byte[] ReadFile(string path)
    {
        var bytes = AddonOf(path) is { } addon ? addon.TryRead(path) : _zip.TryRead(path);
        return bytes ?? throw new ContentPackageException($"{Path} has no file {path}");
    }

    // UQM mounts each add-on's zip at addons/, so a path under addons/NAME/
    // is the add-on NAME's (when it's loaded).
    private AddonPackage? AddonOf(string path)
    {
        if (!path.StartsWith(AddonPackage.MountFolder, StringComparison.Ordinal))
            return null;
        foreach (var a in _addons)
        {
            if (path.Length > a.Prefix.Length && path.StartsWith(a.Prefix, StringComparison.Ordinal))
                return a;
        }
        return null;
    }

    /// <summary>A resource's entry, by id. A missing resource is a <see cref="ContentPackageException"/>.</summary>
    public ResourceEntry Resource(string id) =>
        Resources.TryGetValue(id, out var e) ? e : throw new ContentPackageException($"{Path} has no resource {id}");

    /// <summary>The bytes of a resource that names a file (STRTAB, BINTAB, GFXRES's list and so on).</summary>
    public byte[] ReadResource(string id) => ReadFile(Resource(id).Value);

    public void Dispose()
    {
        foreach (var a in _addons)
            a.Dispose();
        _zip.Dispose();
    }
}

/// <summary>
/// Which of the 3DO add-ons to load (<see cref="ContentPackage.LoadAddons"/>):
/// their package files (null or missing: not there) and the player's
/// options, the 3DO music preference (UQM's <c>opt3doMusic</c>, on by
/// default) and speech (<c>optSpeech</c>). <see cref="CheckOfficial"/> off
/// only for packages tests make themselves.
/// </summary>
public sealed record AddonOptions(string? MusicPackage, bool Prefer3doMusic, string? VoicePackage, bool Speech,
    bool CheckOfficial = true);

/// <summary>What <see cref="ContentPackage.LoadAddons"/> loaded: the 3DO music, and the voices (speech is used).</summary>
public readonly record struct AddonsLoaded(bool Music, bool Speech);
