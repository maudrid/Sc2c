// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0's sound resources
// (src/libs/sound/resinst.c, music.c _GetMusicData, sfx.c
// _GetSoundBankData, decoders/decoder.c SoundDecoder_Load), Copyright
// Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;

namespace Crateris.Core.Content;

/// <summary>The sound file formats UQM's decoders take, by file extension.</summary>
public enum SoundFileFormat
{
    /// <summary>An extension no decoder takes.</summary>
    Unsupported,
    Wav,
    /// <summary>A ProTracker module (the base content's music).</summary>
    Mod,
    /// <summary>Ogg Vorbis (the add-ons' music and voices).</summary>
    Ogg,
    Duk,
    Aif,
}

/// <summary>A music resource (MUSICRES): its id, its file and the file's format.</summary>
public sealed record MusicTrack(string Id, string Path, SoundFileFormat Format);

/// <summary>The sound and music resources of the content (with any add-ons loaded).</summary>
public static class SoundData
{
    /// <summary>
    /// A file's format as <c>SoundDecoder_Load</c> picks its decoder: by
    /// what follows the file name's last '.', matched exactly (so
    /// <c>.WAV</c> isn't a WAV), "wav", "mod", "ogg", "duk" or "aif".
    /// </summary>
    public static SoundFileFormat FormatOf(string path)
    {
        int dot = path.LastIndexOf('.');
        if (dot < 0)
            return SoundFileFormat.Unsupported;
        return path[(dot + 1)..] switch
        {
            "wav" => SoundFileFormat.Wav,
            "mod" => SoundFileFormat.Mod,
            "ogg" => SoundFileFormat.Ogg,
            "duk" => SoundFileFormat.Duk,
            "aif" => SoundFileFormat.Aif,
            _ => SoundFileFormat.Unsupported,
        };
    }

    /// <summary>
    /// A music resource by id (<c>music.battle</c>, <c>comm.urquan.music</c>,
    /// <c>ship.vux.ditty</c>), as the index has it with the add-ons loaded:
    /// with the 3DO music, its Ogg tracks in place of the base's modules.
    /// Null where UQM's <c>LoadMusic</c> gets nothing: no such id, an id
    /// that isn't MUSICRES, a file that isn't there or is empty
    /// (<c>LoadResourceFromPath</c>), or one no decoder takes
    /// (<c>_GetMusicData</c>). <c>music.credits</c> is the 3DO music's
    /// only: with the base content alone it's null.
    /// </summary>
    public static MusicTrack? Music(ContentPackage package, string id)
    {
        if (!package.Resources.TryGetValue(id, out var entry) || entry.Type != "MUSICRES")
            return null;
        var format = FormatOf(entry.Value);
        if (format == SoundFileFormat.Unsupported || package.FileSize(entry.Value) is null or 0)
            return null;
        return new MusicTrack(id, entry.Value, format);
    }

    /// <summary>MAX_FX: a sound bank holds at most this many sounds.</summary>
    public const int MaxSounds = 256;

    private const int LineBuffer = 1024;

    /// <summary>
    /// The files a sound list (<c>.snd</c>) names, as <c>_GetSoundBankData</c>
    /// reads it: lines as fgets reads them (at most 1,023 bytes at a time),
    /// each line's first word (sscanf's <c>%s</c>: up to a space, tab or
    /// newline, or a NUL), a line with none skipped; each a file in the
    /// list's own folder (what comes before the list's path's last '/', or
    /// with none its last '\').
    /// </summary>
    public static IReadOnlyList<string> SoundList(ReadOnlySpan<byte> data, string listPath)
    {
        int slash = listPath.LastIndexOf('/');
        if (slash < 0)
            slash = listPath.LastIndexOf('\\');
        string folder = listPath[..(slash + 1)];
        var files = new List<string>();
        int pos = 0;
        while (pos < data.Length)
        {
            int max = Math.Min(LineBuffer - 1, data.Length - pos);
            int nl = data.Slice(pos, max).IndexOf((byte)'\n');
            int take = nl >= 0 ? nl + 1 : max;
            var line = data.Slice(pos, take);
            pos += take;
            int nul = line.IndexOf((byte)0);
            if (nul >= 0)
                line = line[..nul];
            int start = 0;
            while (start < line.Length && IsSpace(line[start]))
                ++start;
            int end = start;
            while (end < line.Length && !IsSpace(line[end]))
                ++end;
            if (end > start)
                files.Add(folder + Encoding.UTF8.GetString(line[start..end]));
        }
        return files;
    }

    // C's isspace in the "C" locale.
    private static bool IsSpace(byte c) => c is (byte)' ' or (byte)'\t' or (byte)'\n' or (byte)'\v' or (byte)'\f' or (byte)'\r';

    /// <summary>
    /// A sound bank (SNDRES: a ship's sounds, the battle's, the lander's,
    /// the menus'), as <c>_GetSoundBankData</c> loads it: each file of its
    /// list decoded in turn, a file that isn't there or doesn't decode
    /// left out (the next ones moving up), at most <see cref="MaxSounds"/>.
    /// Null if the id isn't SNDRES, its list isn't there, or no sound
    /// decodes. The official lists name only WAVs; a file of another
    /// format is refused (the port decodes only WAVs here).
    /// </summary>
    public static IReadOnlyList<WavSound>? SoundBank(ContentPackage package, string id)
    {
        if (!package.Resources.TryGetValue(id, out var entry) || entry.Type != "SNDRES" || !package.HasFile(entry.Value))
            return null;
        var sounds = new List<WavSound>();
        foreach (string file in SoundList(package.ReadFile(entry.Value), entry.Value))
        {
            if (sounds.Count >= MaxSounds)
                break;
            var format = FormatOf(file);
            if (format == SoundFileFormat.Unsupported || !package.HasFile(file))
                continue;   // SoundDecoder_Load: no decoder, or no file
            if (format != SoundFileFormat.Wav)
                throw new ContentPackageException($"{id}'s {file}: only WAV sounds are read");
            if (WavSound.Read(package.ReadFile(file)) is { } sound)
                sounds.Add(sound);
        }
        return sounds.Count == 0 ? null : sounds;
    }
}
