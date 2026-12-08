// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Comm;

namespace Crateris.Presentation;

/// <summary>What happened to the out-takes, at a time on the credits' clock: "begin", "lines", "skip", "replay" or "end".</summary>
public sealed record OutTakeEvent(string Kind, int Index, long Time);

/// <summary>
/// The out-takes as the client plays them over the credits (the endgame
/// plan's item 10): each race's talk run on its own against a blank story
/// (<see cref="OutTakes.Run"/>), its lines lasting as long as the
/// communication screen's subtitles show them (each page's time, as
/// <see cref="CommScreen"/> turns them), skipped and played again as the
/// credits' loops say. What happened is kept (<see cref="Events"/>) for the
/// view to show: the race's window and subtitles, drawn by a
/// <see cref="CommScreen"/> of the talk's view.
/// </summary>
public sealed class OutTakePlayer : IOutTakes
{
    private readonly IReadOnlyList<OutTake> _outTakes;
    private readonly Func<int, int> _windowHeight;
    private readonly long[] _ticks;
    private long _linesEnd;

    /// <param name="outTakes">The fifteen, run (<see cref="OutTakes.Run"/>), in UQM's order.</param>
    /// <param name="windowHeight">Each one's window's height (its race's picture's first frame's).</param>
    public OutTakePlayer(IReadOnlyList<OutTake> outTakes, Func<int, int> windowHeight)
    {
        _outTakes = outTakes;
        _windowHeight = windowHeight;
        _ticks = outTakes.Select(o => LinesTicks(o.View.Lines)).ToArray();
    }

    /// <summary>How long lines take to play on the communication screen, in ticks: each page's time (<see cref="CommText.SplitPages"/>), as <see cref="CommScreen"/> turns them.</summary>
    public static long LinesTicks(IEnumerable<string> lines) =>
        lines.Sum(l => CommText.SplitPages(Encoding.UTF8.GetBytes(l)).Sum(p => (long)(p.Millis * 840 / 1000)));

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
        _linesEnd = now;
        Events.Add(new OutTakeEvent("begin", index, now));
    }

    public void StartLines(long now)
    {
        _linesEnd = now + _ticks[Current];
        Events.Add(new OutTakeEvent("lines", Current, now));
    }

    public bool Talking(long now) => now < _linesEnd;

    public void Skip(long now)
    {
        _linesEnd = now;
        Events.Add(new OutTakeEvent("skip", Current, now));
    }

    public void Replay(long now)
    {
        _linesEnd = now + _ticks[Current];
        Events.Add(new OutTakeEvent("replay", Current, now));
    }

    public void End(long now)
    {
        Events.Add(new OutTakeEvent("end", Current, now));
        Current = -1;
    }
}
