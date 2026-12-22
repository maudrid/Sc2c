// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Content;

/// <summary>
/// One of the UQM project's official 0.8.0 packages: its file name as the
/// project publishes it, its size and SHA-256 (pinned: anything else is
/// refused), where it's downloaded from, and for an add-on, the folder its
/// files are in, its name in UQM (<c>3domusic</c>, <c>3dovoice</c>).
/// </summary>
public sealed record OfficialPackage(string Title, string FileName, long Size, string Sha256, string DownloadUrl,
    string? AddonName = null)
{
    /// <summary>The size for a button: "115.2 MB".</summary>
    public string SizeText => $"{Size / 1e6:0.0} MB";
}

/// <summary>
/// The official UQM 0.8.0 packages (https://sourceforge.net/projects/sc2/files/UQM/0.8/):
/// the content, which the game needs, and the two 3DO add-ons, which are
/// optional: the 3DO version's voiceovers and its music. They're
/// downloaded and kept unchanged (docs/design.md, "First-run content
/// download") and read in place as <see cref="AddonPackage"/>s. Their
/// SHA-256s are of the files downloaded on 2026-11-06, the same as
/// SourceForge publishes for them (with their SHA-1 and MD5).
/// </summary>
public static class OfficialPackages
{
    private const string Folder = "https://sourceforge.net/projects/sc2/files/UQM/0.8/";

    public static readonly OfficialPackage Content = new("content", ContentPackage.FileName,
        ContentPackage.OfficialSize, ContentPackage.OfficialSha256, ContentPackage.DownloadUrl);

    /// <summary>The 3DO Voice Pack (uqmpack.nfo: "Voiceovers from the 3DO version of the game", Toys for Bob).</summary>
    public static readonly OfficialPackage Voice = new("3DO voiceovers", "uqm-0.8.0-voice.uqm",
        115_164_704, "9edbf51d77d8b533399c5f3afb549314a8210d7aab71ca2c51b4f24832337a45",
        Folder + "uqm-0.8.0-voice.uqm/download", "3dovoice");

    /// <summary>The 3DO Music Pack (uqmpack.nfo: "Alternate musical tracks from the 3DO version of the game", Toys for Bob).</summary>
    public static readonly OfficialPackage Music = new("3DO music", "uqm-0.8.0-3domusic.uqm",
        18_980_671, "44cd3cec7e9569b4117adb4d77f1522890972566267391ae09631485d231d8b9",
        Folder + "uqm-0.8.0-3domusic.uqm/download", "3domusic");

    /// <summary>The optional add-ons, in the order they're offered.</summary>
    public static readonly IReadOnlyList<OfficialPackage> Addons = new[] { Voice, Music };

    /// <summary>Where the game keeps a package, inside a user folder (beside the content).</summary>
    public static string StoredPath(string userFolder, OfficialPackage package) =>
        Path.Combine(userFolder, ContentLocation.UserSubfolder, package.FileName);

    /// <summary>
    /// Whether an add-on is in place: its file where the game keeps it, at
    /// its size. Its hash was checked when it was installed, and is again
    /// when it's opened (<see cref="AddonPackage.Open(string, OfficialPackage, bool)"/>).
    /// </summary>
    public static bool IsInstalled(string userFolder, OfficialPackage package)
    {
        var file = new FileInfo(StoredPath(userFolder, package));
        return file.Exists && file.Length == package.Size;
    }

    /// <summary>
    /// Which file is where the game keeps a package (null: none), to tell
    /// whether it's still the one that was there earlier in the run.
    /// </summary>
    public static FileStamp? StampOf(string userFolder, OfficialPackage package)
    {
        var file = new FileInfo(StoredPath(userFolder, package));
        return file.Exists ? new FileStamp(file.Length, file.LastWriteTimeUtc) : null;
    }
}

/// <summary>A file's size and when it was last written (<see cref="OfficialPackages.StampOf"/>).</summary>
public readonly record struct FileStamp(long Length, DateTime Written);
