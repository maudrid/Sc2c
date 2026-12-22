// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/loadmele.c
// LoadTeamList, GetFleetByIndex, LoadTeamImage, DoSaveTeam;
// src/libs/resource/direct.c LoadDirEntryTable), Copyright Paul Reiche,
// Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>A team file of Load's list: its name in the folder, and its team.</summary>
public sealed record TeamFile(string FileName, MeleeTeam Team);

/// <summary>
/// The player's own teams (question 42 of the stage 6 plan): a folder of
/// UQM's <c>.mle</c> files, one a team (UQM's <c>teams</c> in its
/// configuration folder), so teams can be copied from a UQM install and
/// back. Nothing here throws for a folder or file that's missing, can't be
/// read or isn't a team.
/// </summary>
public sealed class TeamFiles
{
    /// <summary>The folder's name, in the client's user folder.</summary>
    public const string FolderName = "teams";

    /// <summary>A team file's ending (in lower case, as UQM matches it).</summary>
    public const string Extension = ".mle";

    public TeamFiles(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        Folder = Path.GetFullPath(folder);
    }

    /// <summary>The folder (made when a team is first saved in it).</summary>
    public string Folder { get; }

    /// <summary>
    /// The teams in the folder, in the order of the files' names (by their
    /// UTF-8 bytes, as strcmp: capitals first), as Load lists them after the
    /// prebuilt ones. A file whose name starts with a dot isn't listed; one
    /// that isn't a team is left out, said in <paramref name="problems"/>,
    /// as is one whose own name isn't UTF-8 (.NET can't open it) and a slot
    /// that has no ship's number.
    /// </summary>
    public IReadOnlyList<TeamFile> List(ICollection<string>? problems = null)
    {
        string[] names;
        try
        {
            names = Directory.Exists(Folder) ? Directory.GetFiles(Folder).Select(f => Path.GetFileName(f)).ToArray() : Array.Empty<string>();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            problems?.Add($"The teams in {Folder} couldn't be listed: {e.Message}");
            return Array.Empty<TeamFile>();
        }
        var teams = new List<TeamFile>();
        string? last = null;
        foreach (string name in names.Where(n => n.EndsWith(Extension, StringComparison.Ordinal) && n[0] != '.').OrderBy(n => n, ByBytes))
        {
            string path = Path.Combine(Folder, name);
            // Bytes that aren't UTF-8 come as U+FFFD, which no file may be named, or another one is (the same name twice then).
            bool twice = name == last;
            last = name;
            if (name.Contains('\uFFFD') && (twice || !File.Exists(path)))
            {
                problems?.Add($"{name}: its file name isn't UTF-8, so it can't be opened: rename it");
                continue;
            }
            var warnings = new List<string>();
            var team = Read(path, warnings);
            foreach (string warning in warnings)
                problems?.Add($"{name}: {warning}");
            if (team is not null)
                teams.Add(new TeamFile(name, team));
        }
        return teams;
    }

    private static readonly Comparer<string> ByBytes = Comparer<string>.Create((a, b) =>
        Encoding.UTF8.GetBytes(a).AsSpan().SequenceCompareTo(Encoding.UTF8.GetBytes(b)));

    /// <summary>LoadTeamImage: a file's team, or null, with why in <paramref name="warnings"/>, if it can't be read or is too short to be one.</summary>
    public static MeleeTeam? Read(string path, ICollection<string>? warnings = null)
    {
        var data = new byte[MeleeTeam.FileSize];
        int length;
        try
        {
            // Its length first: opening a pipe would wait for its writer (its length is 0). A link's own is its target's name's,
            // and .NET can take its target for another path than the system does: one it doesn't find is left to the opening.
            var info = File.ResolveLinkTarget(path, returnFinalTarget: true) as FileInfo ?? new FileInfo(path);
            length = info.Exists ? (int)Math.Min(info.Length, data.Length) : data.Length;
            if (length == data.Length)
            {
                using var file = File.OpenRead(path);
                length = file.ReadAtLeast(data, data.Length, throwOnEndOfStream: false);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            warnings?.Add($"it couldn't be read ({e.Message})");
            return null;
        }
        var team = MeleeTeam.Read(data.AsSpan(0, length), warnings);
        if (team is null)
            warnings?.Add($"it isn't a team ({length} bytes, fewer than {MeleeTeam.FileSize})");
        return team;
    }

    /// <summary>
    /// The file a team is saved in: its name and <see cref="Extension"/>
    /// (bytes of the name that aren't UTF-8 as U+FFFD), or null if no file
    /// here can have that name (it has a '/', say).
    /// </summary>
    public static string? FileNameOf(MeleeTeam team)
    {
        string name = Encoding.UTF8.GetString(team.NameBytes);
        return name.Contains('/') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ? null : name + Extension;
    }

    /// <summary>
    /// DoSaveTeam's file: the team written under its name, over any team of
    /// that name, whole or not at all; false, with why in
    /// <paramref name="error"/>, if it couldn't be (the folder as it was).
    /// </summary>
    public bool TrySave(MeleeTeam team, out string? error)
    {
        if (FileNameOf(team) is { } name)
            return SaveFiles.TryWrite(Path.Combine(Folder, name), team.ToFile(), out error);
        error = $"no file can be named \"{team.Name}\"";
        return false;
    }
}
