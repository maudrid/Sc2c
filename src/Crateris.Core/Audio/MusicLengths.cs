// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;

namespace Crateris.Core.Audio;

/// <summary>
/// How long each music track plays, from the client's own content (stage
/// 6c item 5), for the <see cref="MusicDirector"/>: a MUSICRES resource
/// (<c>music.redalert</c>, a ship's ditty) as the index has it with the
/// add-ons (<see cref="SoundData.Music"/>), or a content file a slide
/// show's MUSIC command names (<c>LoadMusicFile</c>'s). A module's length is
/// the frames its decoder gives not looping (<see cref="ModDecoder"/>: the
/// song to its end, the buffer it ends in filled on, as UQM's music stream
/// plays it), an Ogg track's its samples (<see cref="OggVorbis.ReadInfo"/>),
/// in UQM's ticks (840 a second), rounded up. The host never needs them
/// (question 29: the battle doesn't wait for a ditty beyond its 72 frames).
/// Each is worked out once and kept.
/// </summary>
public sealed class MusicLengths : IMusicTracks
{
    /// <summary>A track that never ends by itself (a module whose song jumps back, as twelve of UQM's do).</summary>
    public const long Endless = long.MaxValue;

    /// <summary>How long a module is decoded before it's taken as never ending (10 minutes; UQM's longest that ends is under 4).</summary>
    public const int MostSeconds = 600;

    private readonly ContentPackage _package;
    // Each file's length, by its path (music.orbit1 to 5 are one file in the base content).
    private readonly Dictionary<string, long?> _known = new(StringComparer.Ordinal);

    public MusicLengths(ContentPackage package) => _package = package;

    /// <summary>How many files have been decoded or read to measure them (each once).</summary>
    public int Measured { get; private set; }

    /// <summary>
    /// Whether the content has the track, without reading it: a MUSICRES
    /// resource the index has (the add-ons' too) or a file, there and not
    /// empty, a module or an Ogg file by its name. A file that's there but
    /// doesn't load is taken as there (UQM's LoadMusic would give none):
    /// the backend finds it out as it plays it.
    /// </summary>
    public bool Has(string track) => Resolve(track) is not null;

    /// <summary>
    /// The track's length in ticks: null if there's no such track (UQM's
    /// <c>LoadMusic</c> giving none: not in the index, not MUSICRES, a file
    /// that isn't there, empty or that no decoder takes; a module or Ogg
    /// file that doesn't load), <see cref="Endless"/> if it never ends.
    /// Decodes the whole module (up to <see cref="MostSeconds"/>, most of a
    /// second for one that never ends), so it's for the timed tracks: the
    /// red alert and the ditties.
    /// </summary>
    public long? Ticks(string track)
    {
        if (Resolve(track) is not var (path, format))
            return null;
        if (_known.TryGetValue(path, out var known))
            return known;
        ++Measured;
        byte[] file = _package.ReadFile(path);
        long? ticks = format switch
        {
            SoundFileFormat.Mod => ModTicks(file),
            SoundFileFormat.Ogg => OggVorbis.ReadInfo(file) is { } info ? ToTicks(info.Seconds) : null,
            _ => null,
        };
        _known[path] = ticks;
        return ticks;
    }

    // The track's file and format, or null if there's none.
    private (string Path, SoundFileFormat Format)? Resolve(string track)
    {
        string path;
        SoundFileFormat format;
        if (_package.Resources.ContainsKey(track))
        {
            if (SoundData.Music(_package, track) is not { } music)
                return null;
            (path, format) = (music.Path, music.Format);
        }
        else
            (path, format) = (track, SoundData.FormatOf(track));
        if (format is not (SoundFileFormat.Mod or SoundFileFormat.Ogg) || _package.FileSize(path) is null or 0)
            return null;
        return (path, format);
    }

    /// <summary>A module's length (null if it doesn't load), decoded to its end; <see cref="Endless"/> past <see cref="MostSeconds"/>.</summary>
    public static long? ModTicks(byte[] file)
    {
        if (ModDecoder.Load(file) is not { } decoder)
            return null;
        var buffer = new short[ModDecoder.BufferFrames * 2];
        long most = (long)MostSeconds * ModDecoder.Frequency, frames = 0;
        int n;
        while ((n = decoder.Decode(buffer)) > 0)
            if ((frames += n) > most)
                return Endless;
        return (frames * MusicDirector.OneSecond + ModDecoder.Frequency - 1) / ModDecoder.Frequency;
    }

    private static long ToTicks(double seconds) => (long)Math.Ceiling(seconds * MusicDirector.OneSecond);
}

/// <summary>
/// The client's music tracks, for the <see cref="MusicDirector"/>: whether
/// the content has one (every track it plays), and how long one plays (only
/// the timed ones it waits for: the red alert and the ditties).
/// </summary>
public interface IMusicTracks
{
    /// <summary>Whether the content has the track (a MUSICRES id or a content file).</summary>
    bool Has(string track);

    /// <summary>The track's length in ticks, null without it, <see cref="MusicLengths.Endless"/> if it never ends.</summary>
    long? Ticks(string track);
}
