// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Audio;
using Crateris.Core.Comm;

namespace Crateris.Presentation;

/// <summary>What happened to the out-takes, at a time on the credits' clock: "begin", "lines", "skip", "replay" (Left: a page back), "forward" or "end".</summary>
public sealed record OutTakeEvent(string Kind, int Index, long Time);

/// <summary>
/// The out-takes as the client plays them over the credits (the endgame
/// plan's item 10): each race's talk run on its own against a blank story
/// (<see cref="OutTakes.Run"/>), its lines lasting as long as the
/// communication screen's subtitles show them (each page's time, as
/// <see cref="CommScreen"/> turns them: silent, but with the voice add-on
/// at its timestamps for them, as UQM's), skipped and paged back and on as
/// the credits' loops say. What happened is kept (<see cref="Events"/>) for the
/// view to show: the race's window and subtitles, drawn by a
/// <see cref="CommScreen"/> of the talk's view.
/// </summary>
public sealed class OutTakePlayer : IOutTakes
{
    private readonly IReadOnlyList<OutTake> _outTakes;
    private readonly Func<int, int> _windowHeight;
    private readonly long[][] _pages;
    private long _linesStart, _linesEnd;

    /// <param name="outTakes">The fifteen, run (<see cref="OutTakes.Run"/>), in UQM's order.</param>
    /// <param name="windowHeight">Each one's window's height (its race's picture's first frame's).</param>
    /// <param name="voices">The client's voice clips, or null with no speech.</param>
    public OutTakePlayer(IReadOnlyList<OutTake> outTakes, Func<int, int> windowHeight, IVoiceClips? voices = null)
    {
        _outTakes = outTakes;
        _windowHeight = windowHeight;
        _pages = outTakes.Select(o => PageTicks(o.View, voices)).ToArray();
    }

    /// <summary>How long each page of a talk's lines takes to play on the communication screen, in ticks (<see cref="SpeechTrack"/>), as <see cref="CommScreen"/> turns them.</summary>
    public static long[] PageTicks(TalkView talk, IVoiceClips? voices = null) =>
        SpeechTrack.Of(talk.Lines.Select(l => Encoding.UTF8.GetBytes(l)).ToList(), talk.Parts, voices).Pages.Select(p => (long)p.Ticks).ToArray();

    /// <summary>How long a talk's lines take to play on the communication screen, in ticks: every page's time.</summary>
    public static long LinesTicks(TalkView talk, IVoiceClips? voices = null) => PageTicks(talk, voices).Sum();

    public IReadOnlyList<OutTake> List => _outTakes;

    /// <summary>The out-take playing (0 to 14), or -1.</summary>
    public int Current { get; private set; } = -1;

    /// <summary>Everything that happened, in order.</summary>
    public List<OutTakeEvent> Events { get; } = new();

    public int Count => _outTakes.Count;

    public string Conversation(int index) => _outTakes[index].Conversation;

    public int WindowHeight(int index) => _windowHeight(index);

    public bool SeguesInIntro(int index) => _outTakes[index].SeguesInIntro;

    public void Begin(int index, long now)
    {
        Current = index;
        _linesStart = _linesEnd = now;
        Events.Add(new OutTakeEvent("begin", index, now));
    }

    private void Play(long now)
    {
        _linesStart = now;
        _linesEnd = now + _pages[Current].Sum();
    }

    public void StartLines(long now)
    {
        Play(now);
        Events.Add(new OutTakeEvent("lines", Current, now));
    }

    public bool Talking(long now) => now < _linesEnd;

    public void Skip(long now)
    {
        _linesEnd = now;
        Events.Add(new OutTakeEvent("skip", Current, now));
    }

    // The page playing at now (its index and where it ends in the lines), or -1 once they're over.
    private int PageAt(long now, out long end)
    {
        end = 0;
        if (!Talking(now))
            return -1;
        var pages = _pages[Current];
        int k = 0;
        for (; k < pages.Length; ++k)
            if (now - _linesStart < (end += pages[k]))
                break;
        return k;
    }

    public void Back(long now)
    {
        Events.Add(new OutTakeEvent("replay", Current, now));
        var pages = _pages[Current];
        if (pages.Length == 0)
            return;
        int k = PageAt(now, out _);
        k = k < 0 ? pages.Length - 1 : Math.Max(k - 1, 0);
        _linesStart = now - pages.Take(k).Sum();
        _linesEnd = _linesStart + pages.Sum();
    }

    public void Forward(long now)
    {
        Events.Add(new OutTakeEvent("forward", Current, now));
        int k = PageAt(now, out long end);
        if (k < 0)
            return;
        var pages = _pages[Current];
        if (k + 1 >= pages.Length)
            _linesEnd = now;
        else
        {
            _linesStart = now - end;
            _linesEnd = _linesStart + pages.Sum();
        }
    }

    public void End(long now)
    {
        Events.Add(new OutTakeEvent("end", Current, now));
        Current = -1;
    }
}
