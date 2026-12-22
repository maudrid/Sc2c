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
/// A voice clip the client has (stage 6c item 8): its name (as a talk's
/// view gives it, <see cref="Comm.LinePart.Clips"/>), its content file, its
/// length in seconds as UQM's decoder takes it (<see cref="OggInfo.Length"/>)
/// and its line's timestamps in milliseconds (each page's but the last,
/// <see cref="Conversation.ParseTimeStamps"/>; none for a line of one page).
/// </summary>
public sealed record VoiceClip(string Name, string Path, float Length, IReadOnlyList<int> TimeStamps);

/// <summary>The voice clips a client has: none without the voice add-on.</summary>
public interface IVoiceClips
{
    /// <summary>The clip by its name, or null if this client hasn't got it.</summary>
    VoiceClip? Find(string clip);
}

/// <summary>A clip in a <see cref="SpeechStream"/>: played from <see cref="From"/> seconds into it, from tick <see cref="Start"/> to <see cref="End"/>.</summary>
public sealed record SpeechPiece(VoiceClip Clip, long Start, long End, double From = 0);

/// <summary>
/// What a talk's lines sound like (stage 6c item 8): the clips in the
/// order they play, one after another, each at its time from the lines'
/// start (ticks, 840 a second), silence between them where a line has no
/// clip; <see cref="Ticks"/> the lines' whole length.
/// </summary>
public sealed record SpeechStream(IReadOnlyList<SpeechPiece> Pieces, long Ticks);

/// <summary>
/// The speech as the communication screen has it this frame: the lines'
/// stream, which playing of it this is (<see cref="Run"/>: another number
/// each time the lines start, or start again), and how far it is
/// (<see cref="At"/>, ticks from the lines' start; at the stream's end once
/// the lines have ended by themselves).
/// </summary>
public readonly record struct SpeechNow(SpeechStream Stream, int Run, long At);

/// <summary>
/// The voice add-on's clips (stage 6c item 8), by their names, which are
/// one of a kind across the add-on's conversations: so a line's clip is
/// found whichever talk's it is (a visit's view can have the last talk's
/// closing lines before the next one's). The conversations are read once,
/// off the caller's thread, from when this is made; a clip's length is read
/// from its file the first time it's asked for, and kept. A clip whose file
/// isn't in the content, or isn't Ogg Vorbis, is one the client hasn't got
/// (UQM plays silence for it, at its text's pace).
/// </summary>
public sealed class VoiceClips : IVoiceClips
{
    private readonly ContentPackage _package;
    private readonly Task<Dictionary<string, (string Path, string? TimeStamps)>> _index;
    private readonly Dictionary<string, VoiceClip?> _known = new(StringComparer.Ordinal);

    public VoiceClips(ContentPackage package)
    {
        _package = package;
        _index = Task.Run(ReadIndex);
    }

    /// <summary>How many clips the conversations name whose files are there.</summary>
    public int Count => _index.Result.Count;

    private Dictionary<string, (string Path, string? TimeStamps)> ReadIndex()
    {
        var index = new Dictionary<string, (string, string?)>(StringComparer.Ordinal);
        foreach (string id in _package.Resources.Where(r => r.Value.Type == "CONVERSATION").Select(r => r.Key).OrderBy(k => k, StringComparer.Ordinal))
        {
            Conversation conversation;
            try
            {
                conversation = Conversation.Load(_package, id);
            }
            catch (ContentPackageException)
            {
                continue;   // a conversation that doesn't read has no voices (its talk says so itself)
            }
            foreach (var e in conversation.Entries)
                if (e.Clip is { } clip && e.ClipPath is { } path && _package.HasFile(path))
                    index.TryAdd(clip, (path, e.TimeStamps));
        }
        return index;
    }

    public VoiceClip? Find(string clip)
    {
        if (_known.TryGetValue(clip, out var known))
            return known;
        VoiceClip? found = null;
        if (_index.Result.TryGetValue(clip, out var entry))
        {
            try
            {
                if (OggVorbis.ReadInfo(_package.ReadFile(entry.Path)) is { } info)
                    found = new VoiceClip(clip, entry.Path, info.Length, Conversation.ParseTimeStamps(entry.TimeStamps));
            }
            catch (ContentPackageException)
            {
            }
        }
        return _known[clip] = found;
    }
}
