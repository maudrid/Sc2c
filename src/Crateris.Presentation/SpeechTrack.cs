// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/libs/sound/trackplayer.c:
// SpliceTrack, SpliceMultiTrack; src/libs/sound/decoders/decoder.c:
// SoundDecoder_Load's times), Copyright Paul Reiche, Fred Ford and Toys
// for Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2
// or later.

using System.Text;
using Crateris.Core.Audio;
using Crateris.Core.Comm;

namespace Crateris.Presentation;

/// <summary>
/// A piece of the speech as UQM's track player cuts it (TFB_SoundChunk):
/// part of a clip (null: one the client hasn't got, silence at its
/// timestamps, or its text's pace past them), from
/// <see cref="ClipFrom"/> seconds into it, starting <see cref="Start"/>
/// seconds from the lines' start and lasting <see cref="Length"/>. A <see cref="Tagged"/> one starts a page of
/// subtitles (<see cref="Text"/>; null: none, a page of no words) and runs
/// its line's callback; the others play on under the page before.
/// </summary>
public sealed class SpeechChunk
{
    public VoiceClip? Clip { get; init; }
    public float ClipFrom { get; init; }
    public float Start { get; init; }
    public float Length { get; init; }
    public bool Tagged { get; internal set; }
    public int Track { get; internal set; }
    public bool Callback { get; internal set; }
    public List<byte>? Text { get; internal set; }

    /// <summary>chunk_end_time: when it ends, in ticks (ONE_SECOND 840) from the lines' start.</summary>
    public int EndTicks => (int)((float)(Start + Length) * 840);
}

/// <summary>
/// UQM's track player's queue (trackplayer.c), call for call: each
/// SpliceTrack and SpliceMultiTrack cuts its clips into
/// <see cref="Chunks"/>, with UQM's single-precision times.
/// </summary>
public sealed class SpeechSplicer
{
    private const int TextSpeed = 80, MaxMultiTracks = 20;

    private readonly List<SpeechChunk> _chunks = new();
    private float _length;          // sound_sample->length
    private int _trackCount;
    private bool _noPageBreak;
    private SpeechChunk? _lastSub;
    private VoiceClip? _lastClip;   // last_track_name
    private uint _offset;           // dec_offset, milliseconds

    public IReadOnlyList<SpeechChunk> Chunks => _chunks;

    // SoundDecoder_Load: a clip from startTime for runTime milliseconds (less than 0: to its end); one that isn't
    // there is a null decoder, silence for as long as runTime says.
    private SpeechChunk Load(VoiceClip? clip, uint startTime, int runTime)
    {
        float length;
        if (clip is null)
        {
            runTime = Math.Abs(runTime);
            startTime = 0;
            length = (float)(runTime / 1000.0);
        }
        else
            length = clip.Length;
        length = (float)(length - startTime / 1000.0f);
        if (length < 0)
            length = 0;
        else if (runTime > 0 && runTime / 1000.0 < length)
            length = (float)(runTime / 1000.0);
        var chunk = new SpeechChunk { Clip = clip, ClipFrom = startTime / 1000.0f, Start = _chunks.Count == 0 ? 0 : _length, Length = length };
        _chunks.Add(chunk);
        _length = (float)(_length + length);
        return chunk;
    }

    private void Advance(SpeechChunk chunk) => _offset += (uint)(float)(chunk.Length * 1000);

    /// <summary>
    /// SpliceTrack with a name: a new track (or, after
    /// <see cref="SpliceMultiTrack"/>, the last one going on), a page for
    /// each of the clip's timestamps and one more to its end; without
    /// timestamps, the pages at their text's pace, the last to the end.
    /// Pages past the timestamps' are dropped with their sound, as UQM
    /// drops them (<see cref="SpeechTrack"/> gives such a line timestamps).
    /// </summary>
    public void SpliceTrack(VoiceClip? clip, ReadOnlySpan<byte> text, IReadOnlyList<int>? timeStamps, bool callback = false)
    {
        _lastClip = clip;
        var pages = CommText.SplitPages(text);
        if (pages.Count == 0)
            return;
        var times = pages.Select(p => p.Millis).ToList();
        times[^1] = -times[^1];
        if (_noPageBreak && _trackCount > 0)
            _lastSub?.Text?.AddRange(pages[0].Page);
        else
            ++_trackCount;
        int count = pages.Count;
        if (timeStamps is { Count: > 0 })
        {
            for (int i = 0; i < timeStamps.Count; ++i)
                if (i < times.Count)
                    times[i] = timeStamps[i];
                else
                    times.Add(timeStamps[i]);
            count = timeStamps.Count + 1;
            if (count > pages.Count)
                times.Add(-100000);   // more text is most likely to be appended: the last chunk is the rest of the clip
        }
        _offset = 0;
        for (int page = 0; page < count; ++page)
        {
            var chunk = Load(clip, _offset, times[page]);
            Advance(chunk);
            chunk.Track = _trackCount - 1;
            if (!_noPageBreak)
            {
                chunk.Tagged = true;
                if (page < pages.Count)
                {
                    chunk.Text = pages[page].Page.ToList();
                    _lastSub = chunk;
                }
                chunk.Callback = callback;
            }
            _noPageBreak = false;
        }
    }

    /// <summary>
    /// SpliceTrack without a name: text appended to the last page, its
    /// further pages over the chunks the clip's timestamps left without
    /// text, or, past them, of what's left of the clip.
    /// </summary>
    public void Append(ReadOnlySpan<byte> text, bool callback = false)
    {
        if (_trackCount == 0 || _lastSub?.Text is null)
            return;
        var pages = CommText.SplitPages(text);
        if (pages.Count == 0)
            return;
        _lastSub.Text.AddRange(pages[0].Page);
        for (int page = 1; page < pages.Count; ++page)
        {
            int next = _chunks.IndexOf(_lastSub) + 1;
            while (next < _chunks.Count && !_chunks[next].Tagged)
                ++next;
            if (next < _chunks.Count)
                _lastSub = _chunks[next];
            else
            {
                var chunk = Load(_lastClip, _offset, page == pages.Count - 1 ? -pages[page].Millis : pages[page].Millis);
                Advance(chunk);
                chunk.Tagged = true;
                chunk.Track = _trackCount - 1;
                chunk.Callback = callback;
                _lastSub = chunk;
            }
            _lastSub.Text = pages[page].Page.ToList();
        }
    }

    /// <summary>
    /// SpliceMultiTrack: clips (a number's words) after the last track's,
    /// under its last page, their text added to it; the next track joins
    /// it too.
    /// </summary>
    public void SpliceMultiTrack(IReadOnlyList<VoiceClip?> clips, ReadOnlySpan<byte> text)
    {
        if (_chunks.Count == 0)
            return;
        int tracks = Math.Min(clips.Count, MaxMultiTracks);
        for (int i = 0; i < tracks; ++i)
            Load(clips[i], 0, -3 * TextSpeed).Track = _trackCount - 1;
        if (tracks == 0)
            return;
        int end = text.IndexOf((byte)0);
        _lastSub?.Text?.AddRange((end >= 0 ? text[..end] : text).ToArray());
        _noPageBreak = true;
    }
}

/// <summary>A page of a talk's subtitles: its words (none for a page of silence or sound alone), how long it's shown (ticks) and its line.</summary>
public readonly record struct SpeechPage(byte[] Text, int Ticks, int Line);

/// <summary>
/// A talk's lines as this client plays them (stage 6c item 8): their pages
/// and how long each is shown, and the clips that sound under them
/// (<see cref="Speech"/>, null if it has none of them).
/// <para>
/// A line with a clip here is paged by UQM's track player
/// (<see cref="SpeechSplicer"/>, fed its parts as the script queued them):
/// each page to its timestamp, the last to the clip's end, a number's
/// words' clips and a track joined to it in between. A clip the add-on
/// names without having its file (the Talking Pet's
/// HELLO_AFTER_COMPEL_URQUAN, the Kohr-Ah's PLEADING_IS_USELESS_3, the
/// out-takes) is silence, its pages at its timestamps and the last for its
/// text's length (UQM's null decoder). A line with neither is paged by its
/// text alone (<see cref="CommText.SplitPages"/>), as every line is without
/// the voices, silence in the speech meanwhile.
/// </para>
/// <para>
/// The text shown is the base content's (question 28), and 10 voiced lines
/// have more pages than their clips are timed for (the voice add-on's own
/// text for them, reworded to its recordings, is cut otherwise). Eight have
/// timestamps for fewer pages than they have: UQM's track player drops the
/// pages past them and stops the clip short. Two have no timestamps and
/// more text than their clips have time for: UQM's keeps each page at its
/// text's pace, and those past the clip's end pass unseen. Here the pages
/// the timestamps don't reach (with none, all of them) share what's left of
/// the clip, each as much of it as its text is of theirs, so every page is
/// shown, the port's choice (docs/differences.md row 133). A line without
/// timestamps whose last page still starts within its clip is paged as
/// UQM's: each at its text's pace, the last to the clip's end.
/// </para>
/// </summary>
public sealed class SpeechTrack
{
    private SpeechTrack(IReadOnlyList<SpeechPage> pages, SpeechStream? speech) => (Pages, Speech) = (pages, speech);

    public IReadOnlyList<SpeechPage> Pages { get; }

    public SpeechStream? Speech { get; }

    /// <param name="lines">The lines, in UTF-8.</param>
    /// <param name="parts">How each was put together (<see cref="TalkView.Parts"/>), or null.</param>
    /// <param name="voices">The client's clips, or null with no speech.</param>
    public static SpeechTrack Of(IReadOnlyList<byte[]> lines, IReadOnlyList<IReadOnlyList<LinePart>>? parts = null, IVoiceClips? voices = null)
    {
        var pages = new List<SpeechPage>();
        var pieces = new List<SpeechPiece>();
        long start = 0;
        for (int i = 0; i < lines.Count; ++i)
        {
            if (voices is not null && parts is not null && i < parts.Count
                && Voiced(lines[i], parts[i], voices, i, start, pages, pieces) is { } ticks)
            {
                start += ticks;
                continue;
            }
            foreach (var (page, millis) in CommText.SplitPages(lines[i]))
            {
                pages.Add(new SpeechPage(page, millis * 840 / 1000, i));
                start += pages[^1].Ticks;
            }
        }
        return new SpeechTrack(pages, pieces.Count > 0 ? new SpeechStream(pieces, start) : null);
    }

    // A line with a clip here, or with timestamps for one that isn't: its pages and clips added, its length returned; null (nothing
    // added) with neither.
    private static long? Voiced(byte[] line, IReadOnlyList<LinePart> parts, IVoiceClips voices, int index, long start,
        List<SpeechPage> pages, List<SpeechPiece> pieces)
    {
        var clips = parts.Select(p => p.Clips.Select(voices.Find).ToList()).ToList();
        var stamps = parts.Select(p => p.Spliced || p.Clips.Count == 0 ? Array.Empty<int>() : voices.TimeStamps(p.Clips[0])).ToList();
        if (!(clips.Any(c => c.Any(v => v is not null)) || stamps.Any(s => s.Count > 0)) || parts.Sum(p => (long)p.Length) != line.Length)
            return null;
        var splicer = new SpeechSplicer();
        for (int p = 0, at = 0; p < parts.Count; at += parts[p++].Length)
        {
            var text = line.AsSpan(at, parts[p].Length);
            if (parts[p].Spliced)
                splicer.SpliceMultiTrack(clips[p], text);
            else if (parts[p].Clips.Count == 0)
                splicer.Append(text);
            else
            {
                // The track's text with what's added to it, up to the next track.
                int end = at + parts[p].Length;
                for (int q = p + 1; q < parts.Count && (parts[q].Spliced || parts[q].Clips.Count == 0); ++q)
                    end += parts[q].Length;
                splicer.SpliceTrack(clips[p][0], text, Stamps(clips[p][0], stamps[p], line.AsSpan(at, end - at)));
            }
        }
        var chunks = splicer.Chunks;
        if (chunks.Count == 0)
            return null;
        int from = 0;   // the page's start, ticks from the line's
        for (int c = 0; c < chunks.Count; ++c)
        {
            if (c + 1 < chunks.Count && !chunks[c + 1].Tagged)
                continue;   // the page goes on under the next
            int first = c;
            while (first > 0 && !chunks[first].Tagged)
                --first;
            pages.Add(new SpeechPage(chunks[first].Text?.ToArray() ?? Array.Empty<byte>(), chunks[c].EndTicks - from, index));
            from = chunks[c].EndTicks;
        }
        // The clips, each played straight through its chunks.
        for (int c = 0; c < chunks.Count;)
        {
            int next = c + 1;
            while (next < chunks.Count && ReferenceEquals(chunks[next].Clip, chunks[c].Clip) && chunks[next].ClipFrom > 0)
                ++next;
            long begin = start + (c == 0 ? 0 : chunks[c - 1].EndTicks), stop = start + chunks[next - 1].EndTicks;
            if (chunks[c].Clip is { } clip && stop > begin)
                pieces.Add(new SpeechPiece(clip, begin, stop, chunks[c].ClipFrom));
            c = next;
        }
        return from;
    }

    // The clip's timestamps; or, if its text has more pages than they reach, those and the rest of the clip shared out among
    // the pages past them by their text's length (at least a millisecond each), or for a clip that isn't here, which is as
    // long as its pages, their text's length itself. With none at all, and the clip long enough at the text's pace for the last
    // page to start in it, none (text appended with pages of its own would still pass unseen, as UQM's; no talk does it).
    private static IReadOnlyList<int> Stamps(VoiceClip? clip, IReadOnlyList<int> stamps, ReadOnlySpan<byte> text)
    {
        var past = CommText.SplitPages(text).Skip(stamps.Count).ToList();
        if (past.Count <= 1)
            return stamps;
        if (stamps.Count == 0 && (clip is null || past.SkipLast(1).Sum(p => (double)p.Millis) < clip.Length * 1000.0))
            return stamps;   // (the last page runs to the clip's end, whatever its text's length)
        double share = clip is null ? 1 : Math.Max(0, clip.Length * 1000.0 - stamps.Sum(t => (double)t)) / past.Sum(p => (double)p.Millis);
        return stamps.Concat(past.SkipLast(1).Select(p => Math.Max(1, (int)(share * p.Millis)))).ToList();
    }
}
