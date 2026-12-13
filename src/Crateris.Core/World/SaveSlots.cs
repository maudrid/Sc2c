// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/gameopt.c MAX_SAVED_GAMES and
// LoadGameDescriptions, save.c SaveGame's uqmsave.NN files),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.RegularExpressions;

namespace Crateris.Core.World;

/// <summary>A game's autosave as the Load screen lists it: its game's id, its file and its summary.</summary>
public sealed record Autosave(string GameId, string Path, SaveSummary Summary);

/// <summary>
/// The host's saves in a folder (stage 6a item 1; the stage 6 plan's co-op
/// rule 3): UQM's 50 slots (MAX_SAVED_GAMES), each a file
/// (<c>slot-00.json</c> to <c>slot-49.json</c>, as UQM's uqmsave.00 to .49),
/// and the autosaves, one a game (<c>auto-ID.json</c>, by the game's id:
/// question 4), the newest <see cref="AutosavesKept"/> games' kept. Every
/// file is a whole <see cref="HostSave"/>, written whole or not at all
/// (<see cref="SaveFiles"/>); the lists read only the summaries at their
/// heads (<see cref="HostSave.ReadSummary(string)"/>). Nothing here
/// throws for a file that's missing, damaged or of another version: a slot
/// that won't read is listed as empty, as UQM's is.
/// </summary>
public sealed class SaveSlots
{
    /// <summary>MAX_SAVED_GAMES (gameopt.c): the slots.</summary>
    public const int SlotCount = 50;

    /// <summary>The games whose autosaves are kept (question 4): the newest three.</summary>
    public const int AutosavesKept = 3;

    private static readonly Regex AutosaveName = new(@"^auto-([A-Za-z0-9_-]{1,64})\.json$", RegexOptions.CultureInvariant);

    public SaveSlots(string folder)
    {
        ArgumentException.ThrowIfNullOrEmpty(folder);
        Folder = Path.GetFullPath(folder);
    }

    /// <summary>The folder (made when a save is first written into it).</summary>
    public string Folder { get; }

    /// <summary>A slot's file (0 to 49).</summary>
    public string SlotPath(int slot)
    {
        if (slot is < 0 or >= SlotCount)
            throw new ArgumentOutOfRangeException(nameof(slot), $"slot {slot} (0 to {SlotCount - 1})");
        return Path.Combine(Folder, $"slot-{slot:00}.json");
    }

    /// <summary>A game's autosave's file (<see cref="SaveSummary.IsGameId"/>, else an <see cref="ArgumentException"/>).</summary>
    public string AutosavePath(string gameId)
    {
        if (!SaveSummary.IsGameId(gameId))
            throw new ArgumentException($"{gameId} isn't a game id", nameof(gameId));
        return Path.Combine(Folder, $"auto-{gameId}.json");
    }

    /// <summary>The 50 slots' summaries, slot 0 first: null for an empty slot or one that won't read.</summary>
    public IReadOnlyList<SaveSummary?> ListSlots() =>
        Enumerable.Range(0, SlotCount).Select(slot => HostSave.ReadSummary(SlotPath(slot))).ToList();

    /// <summary>A slot's summary (null: empty, or it won't read).</summary>
    public SaveSummary? SlotSummary(int slot) => HostSave.ReadSummary(SlotPath(slot));

    /// <summary>The autosaves whose summaries read, newest first (by the time each was saved).</summary>
    public IReadOnlyList<Autosave> ListAutosaves() =>
        AutosaveFiles().Where(f => f.Summary is not null)
            .Select(f => new Autosave(f.GameId, f.Path, f.Summary!)).ToList();

    /// <summary>
    /// The newest autosave's file, whether its summary reads or not (a
    /// damaged one is the newest by its file's time): the game `--host`
    /// alone loads (a start with no options shows the main menu since stage
    /// 6a item 5); null if there's none.
    /// </summary>
    public string? NewestAutosavePath() => AutosaveFiles() is { Count: > 0 } files ? files[0].Path : null;

    /// <summary>
    /// A save's text to load (<paramref name="path"/>: a slot's or an
    /// autosave's): false, with why in <paramref name="error"/>, if it's
    /// missing or can't be read.
    /// </summary>
    public static bool TryRead(string path, out string? json, out string? error)
    {
        json = null;
        try
        {
            json = File.ReadAllText(path);
            error = null;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error = e is FileNotFoundException or DirectoryNotFoundException ? "There's no such file." : e.Message;
            return false;
        }
    }

    /// <summary>Writes a slot whole (or not at all: false, with why in <paramref name="error"/>, the slot as it was).</summary>
    public bool TryWriteSlot(int slot, string json, out string? error) => SaveFiles.TryWrite(SlotPath(slot), json, out error);

    /// <summary>
    /// Writes a game's autosave whole (or not at all: false, with why in
    /// <paramref name="error"/>, the file as it was). Once written, only the
    /// newest <see cref="AutosavesKept"/> games' autosaves are kept, this
    /// one always among them: the others are deleted (one that can't be is
    /// left).
    /// </summary>
    public bool TryWriteAutosave(string gameId, string json, out string? error)
    {
        string path = AutosavePath(gameId);
        if (!SaveFiles.TryWrite(path, json, out error))
            return false;
        var others = AutosaveFiles().Where(f => !string.Equals(f.Path, path, StringComparison.Ordinal)).ToList();
        foreach (var old in others.Skip(AutosavesKept - 1))
        {
            try
            {
                File.Delete(old.Path);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Left: the next autosave tries again.
            }
        }
        return true;
    }

    // Every autosave file in the folder, newest first: by the time its summary says it was saved, or for one whose
    // summary doesn't read (or says none) its file's time, then by name.
    private List<(string GameId, string Path, SaveSummary? Summary)> AutosaveFiles()
    {
        string[] files;
        try
        {
            files = Directory.Exists(Folder) ? Directory.GetFiles(Folder) : Array.Empty<string>();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new();
        }
        var found = new List<(string GameId, string Path, SaveSummary? Summary, DateTime When)>();
        foreach (string file in files)
        {
            var match = AutosaveName.Match(Path.GetFileName(file));
            if (!match.Success)
                continue;
            var summary = HostSave.ReadSummary(file);
            DateTime when;
            if (summary?.SavedAt is DateTime saved)
                when = saved.ToUniversalTime();
            else
            {
                try
                {
                    when = File.GetLastWriteTimeUtc(file);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    when = DateTime.MinValue;
                }
            }
            found.Add((match.Groups[1].Value, file, summary, when));
        }
        return found.OrderByDescending(f => f.When).ThenBy(f => f.Path, StringComparer.Ordinal)
            .Select(f => (f.GameId, f.Path, f.Summary)).ToList();
    }
}
