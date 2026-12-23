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
/// view gives it, <see cref="Comm.LinePart.Clips"/>), its content file and
/// its length in seconds as UQM's decoder takes it
/// (<see cref="OggInfo.Length"/>).
/// </summary>
public sealed record VoiceClip(string Name, string Path, float Length);

/// <summary>The voice clips a client has: none without the voice add-on.</summary>
public interface IVoiceClips
{
    /// <summary>The clip by its name, or null if this client hasn't got it.</summary>
    VoiceClip? Find(string clip);

    /// <summary>
    /// The clip's line's timestamps in milliseconds, each page's but the
    /// last (<see cref="Conversation.ParseTimeStamps"/>): the voice add-on
    /// has them for a clip it names whose file it hasn't got too (UQM plays
    /// silence for that one, the pages at their timestamps all the same).
    /// None for a line without any, or a clip the add-on doesn't name.
    /// </summary>
    IReadOnlyList<int> TimeStamps(string clip);

    /// <summary>
    /// What the clip says where the voice add-on's text for it isn't the
    /// base content's <paramref name="text"/>, as UQM shows it with speech
    /// on; null where they're the same.
    /// </summary>
    string? Words(string clip, string text) => null;
}

/// <summary>A clip in a <see cref="SpeechStream"/>: played from <see cref="From"/> seconds into it, from tick <see cref="Start"/> to <see cref="End"/>.</summary>
public sealed record SpeechPiece(VoiceClip Clip, long Start, long End, double From = 0);

/// <summary>
/// What a talk's lines sound like (stage 6c item 8): the clips in the
/// order they play, one after another, each at its time from the lines'
/// start (ticks, 840 a second), silence between them where a line has no
/// clip; <see cref="Ticks"/> the lines' whole length.
/// </summary>
public sealed record SpeechStream(IReadOnlyList<SpeechPiece> Pieces, long Ticks)
{
    /// <summary>Whether a clip plays at a tick: false inside a line without one.</summary>
    public bool Voiced(long at) => Pieces.Any(p => at >= p.Start && at < p.End);
}

/// <summary>
/// The speech as the communication screen has it this frame: the lines'
/// stream, which playing of it this is (<see cref="Run"/>: another number
/// each time the lines start, or a page back or on does), where that one
/// began (<see cref="From"/>: the page's start), and how far it is
/// (<see cref="At"/>, ticks from the lines' start; at the stream's end once
/// the lines have ended by themselves).
/// </summary>
public readonly record struct SpeechNow(SpeechStream Stream, int Run, long At, long From = 0);

/// <summary>
/// The voice add-on's clips (stage 6c item 8), by their names, which are
/// one of a kind across the add-on's conversations: so a line's clip is
/// found whichever talk's it is (a visit's view can have the last talk's
/// closing lines before the next one's). The conversations are read once,
/// off the caller's thread, from when this is made; a clip's length is read
/// from its file the first time it's asked for, and kept. A clip whose file
/// isn't in the content, or isn't Ogg Vorbis, is one the client hasn't got
/// (UQM plays silence for it, its pages at its timestamps, the last for its
/// text's length).
/// </summary>
public sealed class VoiceClips : IVoiceClips
{
    private readonly ContentPackage _package;
    private readonly Task<Dictionary<string, (string? Path, IReadOnlyList<int> TimeStamps)>> _index;
    // The add-on's text by clip and base text (two clips are two lines' each); written by the index's reading, read once it's done.
    private readonly Dictionary<(string Clip, string Text), string> _words = new();
    private readonly Dictionary<string, VoiceClip?> _known = new(StringComparer.Ordinal);

    public VoiceClips(ContentPackage package)
    {
        _package = package;
        _index = Task.Run(ReadIndex);
    }

    /// <summary>How many clips the conversations name whose files are there.</summary>
    public int Count => _index.Result.Values.Count(c => c.Path is not null);

    private Dictionary<string, (string? Path, IReadOnlyList<int> TimeStamps)> ReadIndex()
    {
        var index = new Dictionary<string, (string? Path, IReadOnlyList<int> TimeStamps)>(StringComparer.Ordinal);
        foreach (string id in _package.Resources.Where(r => r.Value.Type == "CONVERSATION").Select(r => r.Key).OrderBy(k => k, StringComparer.Ordinal))
        {
            Conversation conversation, said;
            try
            {
                conversation = Conversation.Load(_package, id);
                said = Conversation.Load(_package, id, addonText: true);
            }
            catch (ContentPackageException)
            {
                continue;   // a conversation that doesn't read has no voices (its talk says so itself)
            }
            foreach (var e in conversation.Entries)
            {
                if (e.Clip is { } named && said.IndexOf(e.Name) is >= 0 and var i && said[i].Clip == named && said[i].Text != e.Text)
                    _words.TryAdd((named, e.Text), said[i].Text);
                if (e.Clip is not { } clip || (index.TryGetValue(clip, out var known) && known.Path is not null))
                    continue;
                string? path = e.ClipPath is { } p && _package.HasFile(p) ? p : null;
                if (path is not null || known.TimeStamps is null)
                    index[clip] = (path, Conversation.ParseTimeStamps(e.TimeStamps));
            }
        }
        return index;
    }

    public IReadOnlyList<int> TimeStamps(string clip) => _index.Result.TryGetValue(clip, out var entry) ? entry.TimeStamps : Array.Empty<int>();

    public string? Words(string clip, string text) => _index.Result.Count > 0 ? _words.GetValueOrDefault((clip, text)) : null;

    public VoiceClip? Find(string clip)
    {
        if (_known.TryGetValue(clip, out var known))
            return known;
        VoiceClip? found = null;
        if (_index.Result.TryGetValue(clip, out var entry) && entry.Path is { } path)
        {
            try
            {
                if (OggVorbis.ReadInfo(_package.ReadFile(path)) is { } info)
                    found = new VoiceClip(clip, path, info.Length);
            }
            catch (ContentPackageException)
            {
            }
        }
        return _known[clip] = found;
    }
}
