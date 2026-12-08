// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/credits.c: Credits,
// OutTakes, DoCreditsInput, processCreditsFrame, Credits_RenderTextFrame,
// RenderCreditsScreen, InitCredits, UninitCredits; src/uqm/comm.c: the
// out-takes' loops, HailAlien, AlienTalkSegue, DoTalkSegue,
// DoCommunication, DoLastReplay; src/uqm/gameinp.c: DoInput and
// FlushInput; src/libs/graphics/cmap.c: FadeScreen's time;
// src/libs/graphics/gfx_common.c: ScreenTransition's time;
// src/libs/sound/sound.c: FadeMusic's time), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors, under
// the GNU GPL 2 or later.

using System.Text;
using Crateris.Core.Content;

namespace Crateris.Presentation;

/// <summary>The menu keys the credits answer (UQM's KEY_MENU_CANCEL, SELECT, UP, DOWN, LEFT and RIGHT).</summary>
public enum CreditsKey
{
    Cancel,
    Select,
    Up,
    Down,
    Left,
    Right,
}

/// <summary>
/// One call the credits make, with its time in UQM's ticks: the shape of
/// tests/golden/credits.json's calls (its notes say what each is).
/// </summary>
public sealed record CreditsCall(long Time, string Name, object?[] Args);

/// <summary>A line of a text frame: its bytes, baseline, alignment and font (by size: 13, 17, 45).</summary>
public sealed record CreditsLine(byte[] Text, int X, int Y, TextAlign Align, int Size, UqmFont Font);

/// <summary>A text frame (Credits_RenderTextFrame's): its number as made, the string it shows, its size, its lines.</summary>
public sealed record CreditsFrame(int Id, int StrIndex, int Width, int Height, IReadOnlyList<CreditsLine> Lines);

/// <summary>
/// What the credits screen shows: the background, each text frame at its
/// height on the screen, and the out-takes' window cut out (null: none).
/// </summary>
public sealed record CreditsPicture(IReadOnlyList<(CreditsFrame Frame, int Y)> Frames, URect? Hole);

/// <summary>
/// The out-takes over the credits (the endgame plan's item 10): what the
/// credits' player asks of each as UQM's loops run it. The client's runs
/// each race's talk and its communication screen; the tests' gives the
/// lines' times the recording's stand-in has.
/// </summary>
public interface IOutTakes
{
    /// <summary>How many (NUM_OUTTAKES).</summary>
    int Count { get; }

    /// <summary>The conversation out-take <paramref name="index"/> runs (InitCommunication's), as the recording names it.</summary>
    string Conversation(int index);

    /// <summary>Its window's height (GetFrameRect (CommData.AlienFrame)), CommWndRect's while it runs.</summary>
    int WindowHeight(int index);

    /// <summary>Whether its Intro plays its lines itself, before its talk's input loop (the Zoq-Fot-Pik's ZFPTalkSegue).</summary>
    bool SeguesInIntro(int index);

    /// <summary>HailAlien: out-take <paramref name="index"/>'s talk starts, its window up (its intro's crossfade comes next).</summary>
    void Begin(int index, long now);

    /// <summary>Its lines start playing (TalkSegue).</summary>
    void StartLines(long now);

    /// <summary>Whether its lines are still playing at <paramref name="now"/>.</summary>
    bool Talking(long now);

    /// <summary>Cancel while they play: they end at once (JumpTrack).</summary>
    void Skip(long now);

    /// <summary>
    /// Left (or the last replay's rewind, TalkSegue (0)): a page back, as
    /// UQM's FastReverse_Page (find_prev_page (cur_sub_chunk)): the page
    /// before the one playing from its start, the first again from the
    /// first; once they're over (cur_sub_chunk NULL), the last page.
    /// </summary>
    void Back(long now);

    /// <summary>Right while they play: the next page from its start, or their end from the last page (FastForward_Page).</summary>
    void Forward(long now);

    /// <summary>Its talk is over, its window gone.</summary>
    void End(long now);
}

/// <summary>The credits' content: credits.txt, the background's size and the three fonts (13, 17 and 45 points).</summary>
public sealed class CreditsContent
{
    /// <summary>The resources credits.c loads.</summary>
    public const string TableResource = "credits.credits", BackgroundResource = "credits.background";

    /// <summary>The fonts' resources, by size (CreditsFont).</summary>
    public static readonly IReadOnlyList<(int Size, string Resource)> FontResources = new[]
    {
        (13, "credits.font.pt13"), (17, "credits.font.pt17"), (45, "credits.font.pt45"),
    };

    public CreditsContent(StringTable table, int backgroundWidth, int backgroundHeight, IReadOnlyList<UqmFont> fonts)
    {
        Table = table;
        BackgroundWidth = backgroundWidth;
        BackgroundHeight = backgroundHeight;
        Fonts = fonts.Count == FontResources.Count ? fonts : throw new ArgumentException("three fonts", nameof(fonts));
    }

    public StringTable Table { get; }

    public int BackgroundWidth { get; }

    public int BackgroundHeight { get; }

    /// <summary>The fonts, in <see cref="FontResources"/>'s order.</summary>
    public IReadOnlyList<UqmFont> Fonts { get; }

    /// <summary>Loads them from the content.</summary>
    public static CreditsContent Load(ContentPackage package, SpriteImage background) =>
        new(StringTable.Load(package, TableResource), background.Width, background.Height,
            FontResources.Select(f => UqmFont.Load(package, f.Resource)).ToList());
}

/// <summary>
/// UQM's credits, as RestartMenu runs them after the victory's slides
/// (<c>Credits (TRUE)</c>: the fifteen out-takes over them, then the
/// credits until they've run through and a key ends them) or as its main
/// menu does (<c>Credits (FALSE)</c>, which a key ends at once or the time
/// out after they've run through). The code is credits.c's, step by step,
/// on a clock of UQM's ticks that moves only where UQM's sleeps (the
/// credits' input loop's passes ONE_SECOND / 36 apart, the out-takes'
/// loops as comm.c runs them, the fades); <see cref="Advance"/> runs it up
/// to a time, so the client keeps it level with real time and the tests
/// run it through. Each pass of an input loop calls processCreditsFrame
/// first, as gameinp.c's DoInput calls its callback: the scroll steps
/// only when its time has come, a step showing the frame the last one
/// prepared. Keys pressed (<see cref="Press"/>) reach the first pass at
/// or after their time; FlushInput, as the credits' own loop starts and
/// ends, forgets those pressed by then. Every call is recorded
/// (<see cref="Calls"/>) as golden/credits.c records UQM's.
/// The out-takes' loops (comm.c's, for a talk whose Intro says its lines
/// and returns): HailAlien; the input loop's first pass (unless the
/// Intro plays the lines itself) plays the lines, after the intro's
/// crossfade (ScreenTransition's time, its picture the port leaves out),
/// a pass every ONE_SECOND / 60 until one finds them over (cancel ending
/// them, left a page back, right a page on); its next pass is the last
/// replay, a pass every COMM_ANIM_RATE until its time-out, three seconds
/// after the lines (left playing their last page again, to their end, in
/// the lines' loop, SelectReplay's TalkSegue (0), then two seconds from
/// there); then ONE_SECOND / 60 more. The talking animation's transitions
/// (TalkSegue's waits for them, in which UQM runs no input callback, so
/// its credits pause a few frames) take no time: the port's choice.
/// </summary>
public sealed class Credits
{
    public const int OneSecond = 840;

    /// <summary>CREDITS_BASE_RATE, CREDITS_MAX_RATE (pixel lines a second) and CREDITS_FRAME_RATE.</summary>
    public const int BaseRate = 9, MaxRate = 130, FrameRate = 36;

    /// <summary>CREDITS_TIMEOUT.</summary>
    public const int TimeoutTicks = OneSecond * 5;

    /// <summary>MAX_CREDIT_FRAMES, MAX_TEXT_LINES and MAX_TEXT_COLS.</summary>
    public const int MaxFrames = 32, MaxTextLines = 50, MaxTextCols = 5;

    /// <summary>The screen's size (the credits' extent) and SIS_SCREEN_WIDTH (the out-takes' window's width).</summary>
    public const int Width = UqmCanvas.ScreenWidth, Height = UqmCanvas.ScreenHeight, WindowWidth = 242;

    /// <summary>The out-takes' window's top (CommWndRect.corner.y).</summary>
    public const int WindowY = 5;

    /// <summary>comm.c's COMM_ANIM_RATE.</summary>
    private const int CommAnimRate = OneSecond / 40;

    private readonly CreditsContent _content;
    private readonly IOutTakes? _outTakes;
    private readonly bool _withOutTakes;
    private readonly IEnumerator<int> _run;
    private readonly List<(long At, CreditsKey Key)> _keys = new();
    private readonly bool[] _pulsed = new bool[6];

    // credits.c's statics.
    private int _rate;
    private bool _outTakesRunning, _running;
    private readonly CreditsFrame?[] _textFrames = new CreditsFrame?[MaxFrames];
    private int _firstFrame, _lastFrame, _totalHeight, _curFrameOfs;
    private long _nextTime;
    private URect _window;
    private int _nextId = 2;   // the screen 0, the background 1 (as the recording numbers them)
    private CreditsFrame? _creditsFrame;
    private CreditsPicture _prepared = new(Array.Empty<(CreditsFrame, int)>(), null);

    /// <param name="content">credits.txt, the background and the fonts.</param>
    /// <param name="outTakes">The out-takes, or null for none (Credits (FALSE)).</param>
    /// <param name="start">The clock's start, in ticks.</param>
    public Credits(CreditsContent content, IOutTakes? outTakes, long start = 0)
    {
        _content = content;
        _outTakes = outTakes;
        _withOutTakes = outTakes != null;
        // CommWndRect as the last talk left it: SIS_SCREEN_WIDTH wide, placed by that; its height is each
        // out-take's, set (HailAlien) before the first render that cuts the window out.
        _window = new URect((Width - WindowWidth) / 2, WindowY, WindowWidth, 0);
        Now = start;
        _run = Run().GetEnumerator();
    }

    /// <summary>The clock, in UQM's ticks.</summary>
    public long Now { get; private set; }

    /// <summary>Whether Credits has returned.</summary>
    public bool Done { get; private set; }

    /// <summary>Whether the out-takes have all played.</summary>
    public bool OutTakesOver { get; private set; }

    /// <summary>Whether the credits have run through (CreditsRunning off once the out-takes are over), so a key ends them.</summary>
    public bool RunThrough => OutTakesOver && !_running;

    /// <summary>The out-take playing (0 to 14), or -1.</summary>
    public int OutTake { get; private set; } = -1;

    /// <summary>The scroll's rate now (CreditsRate), in pixel lines a second.</summary>
    public int Rate => _rate;

    public List<CreditsCall> Calls { get; } = new();

    /// <summary>What the screen shows now: the frame the last step stamped on it (none before the first).</summary>
    public CreditsPicture Shown { get; private set; } = new(Array.Empty<(CreditsFrame, int)>(), null);

    /// <summary>Whether the background is on the screen yet.</summary>
    public bool BackgroundShown { get; private set; }

    /// <summary>The last FadeScreen: its kind ("black", "color"), when it started and its length.</summary>
    public (string Kind, long Start, int Ticks) Fade { get; private set; } = ("black", 0, 0);

    /// <summary>The screen's brightness at <paramref name="now"/>: 0 black, 255 the picture (the fades in and out).</summary>
    public int FadeAmount(long now)
    {
        var (kind, start, ticks) = Fade;
        int to = kind == "color" ? 255 : 0, from = 255 - to;
        if (ticks <= 0 || now >= start + ticks)
            return to;
        if (now <= start)
            return from;
        return (int)(from + (to - from) * (now - start) / ticks);
    }

    /// <summary>A key pressed at a time (in ticks): kept for the first pass at or after it.</summary>
    public void Press(CreditsKey key, long at)
    {
        int i = _keys.Count;
        while (i > 0 && _keys[i - 1].At > at)
            --i;
        _keys.Insert(i, (at, key));
    }

    /// <summary>Runs every step that starts at or before <paramref name="until"/>.</summary>
    public void Advance(long until)
    {
        while (!Done && Now <= until)
            if (!_run.MoveNext())
                Done = true;
    }

    /// <summary>Runs to the end (the keys it needs pressed already).</summary>
    public void Finish()
    {
        while (!Done)
            if (!_run.MoveNext())
                Done = true;
    }

    private void Call(string name, params object?[] args) => Calls.Add(new CreditsCall(Now, name, args));

    // ------------------------------------------------------------ the clock

    private long FadeScreen(string kind, int ticks)
    {
        Call("fade", kind, ticks);
        Fade = (kind, Now, ticks);
        return ticks <= 0 ? Now : Now + ticks + 1;
    }

    // sound.c's FadeMusic: accepted with no music playing; a fade of 0 refused (now).
    private long FadeMusic(int ticks) => ticks > 0 ? Now + ticks + 1 : Now;

    private IEnumerable<int> SleepUntil(long t)
    {
        if (t > Now)
            Now = t;
        yield return 0;
    }

    private IEnumerable<int> Sleep(long t)
    {
        Now += t;
        yield return 0;
    }

    // ------------------------------------------------------------ gameinp.c

    private void TakeKeys(bool flush)
    {
        int n = 0;
        while (n < _keys.Count && _keys[n].At <= Now)
        {
            var key = _keys[n++].Key;
            string name = key.ToString().ToLowerInvariant();
            if (flush)
                Call("flushed", name);
            else
            {
                Call("key", name);
                _pulsed[(int)key] = true;
            }
        }
        _keys.RemoveRange(0, n);
    }

    private void FlushInput()
    {
        Array.Clear(_pulsed);
        TakeKeys(true);
    }

    private bool Pulsed(CreditsKey k) => _pulsed[(int)k];

    // A pass of DoInput: the keys pressed by then, then the callback (processCreditsFrame).
    private void Pass()
    {
        Array.Clear(_pulsed);
        TakeKeys(false);
        ProcessCreditsFrame();
    }

    // ------------------------------------------------------------ credits.c

    private IEnumerable<int> Run()
    {
        Call("music", "music.credits");
        Call("load", _content.Table.Count);
        Call("background");
        BackgroundShown = true;
        FadeScreen("color", OneSecond / 2);
        InitCredits();
        if (_withOutTakes)
        {
            _outTakesRunning = true;
            foreach (var s in OutTakes())
                yield return s;
            _outTakesRunning = false;
        }
        OutTakesOver = true;
        OutTake = -1;
        Call("playmusic");
        // DoInput (&cis, TRUE) with DoCreditsInput.
        bool allowCancel = !_withOutTakes, closeWhenDone = !_withOutTakes;
        long closeTimeOut = 0;
        FlushInput();
        while (true)
        {
            Pass();
            if (_running)
                closeTimeOut = 0;
            if (allowCancel && (Pulsed(CreditsKey.Select) || Pulsed(CreditsKey.Cancel)))
                break;
            if (Pulsed(CreditsKey.Up) || Pulsed(CreditsKey.Down))
            {
                int newRate = _rate;
                int step = Math.Abs(_rate) / 5 + 1;
                if (Pulsed(CreditsKey.Down))
                    newRate += step;
                else if (Pulsed(CreditsKey.Up))
                    newRate -= step;
                _rate = Math.Clamp(newRate, -MaxRate, MaxRate);
            }
            if (!_running)
                allowCancel = true;
            if (!_running && closeWhenDone)
            {
                if (closeTimeOut == 0)
                    closeTimeOut = Now + TimeoutTicks;
                else if (Now > closeTimeOut)
                    break;
            }
            if (!_running && (Pulsed(CreditsKey.Select) || Pulsed(CreditsKey.Cancel)))
                break;
            foreach (var s in Sleep(OneSecond / FrameRate))
                yield return s;
        }
        FlushInput();
        UninitCredits();
        foreach (var s in SleepUntil(FadeScreen("black", OneSecond / 2)))
            yield return s;
        Call("free", 1);   // FreeCredits: the background
        Call("over");
    }

    private void InitCredits()
    {
        _creditsFrame = MakeFrame(-1, Width, Height, Array.Empty<CreditsLine>());
        // The first credits frame is fake, the height of the screen, so that the credits roll in from the bottom.
        _textFrames[0] = MakeFrame(-1, 1, Height, Array.Empty<CreditsLine>());
        _firstFrame = 0;
        _lastFrame = 1;
        _totalHeight = Height;
        _curFrameOfs = 0;
        RenderCreditsScreen();
        _rate = BaseRate;
        _running = true;
    }

    private void UninitCredits()
    {
        Call("free", _creditsFrame!.Id);
        for (; _firstFrame != _lastFrame; _firstFrame = FrameIndex(_firstFrame + 1))
            Free(_firstFrame);
    }

    private CreditsFrame MakeFrame(int strIndex, int w, int h, IReadOnlyList<CreditsLine> lines)
    {
        var f = new CreditsFrame(_nextId++, strIndex, w, h, lines);
        Call("frame", f.Id, w, h);
        return f;
    }

    private void Free(int index)
    {
        Call("free", _textFrames[index]!.Id);
        _textFrames[index] = null;
    }

    private static int FrameIndex(int index) => (index + MaxFrames) % MaxFrames;

    private void RenderCreditsScreen()
    {
        var frames = new List<(CreditsFrame, int)>();
        int y = -_curFrameOfs;
        for (int i = _firstFrame; i != _lastFrame; i = FrameIndex(i + 1))
        {
            var f = _textFrames[i]!;
            frames.Add((f, y));
            y += f.Height;
        }
        URect? hole = _outTakesRunning ? _window : null;
        _prepared = new CreditsPicture(frames, hole);
        Call("render", _curFrameOfs, _rate, _running ? 1 : 0,
            frames.Select(f => new[] { f.Item1.Id, f.Item2 }).ToArray(),
            hole is { } r ? new[] { r.X, r.Y, r.W, r.H } : null);
    }

    private int CalcDeficitHeight()
    {
        int maxPos = -_curFrameOfs;
        for (int i = _firstFrame; i != _lastFrame; i = FrameIndex(i + 1))
            maxPos += _textFrames[i]!.Height;
        return Height - maxPos;
    }

    private void ProcessCreditsFrame()
    {
        if (Now < _nextTime)
            return;
        int rate = Math.Abs(_rate), direction, dirstep;
        if (rate != 0)
        {
            direction = _rate / rate;
            dirstep = (rate + FrameRate - 1) / FrameRate;
            rate = OneSecond * dirstep / rate;
            dirstep *= direction;
        }
        else
        {
            direction = 0;
            dirstep = 0;
            rate = OneSecond;
        }
        _nextTime = Now + rate;
        // The frame prepared last time, on the screen.
        Call("show");
        Shown = _prepared;
        int deficitHeight = CalcDeficitHeight();
        _curFrameOfs += dirstep;
        if (_curFrameOfs < -(Height / 20))
        {
            // At the beginning: slowing down.
            if (_rate < 0)
                _rate -= _rate / 10 - 1;
        }
        else if (deficitHeight > Height / 25)
        {
            // Almost over: slowing down.
            if (_rate > 0)
                _rate -= _rate / 10 + 1;
            _running = _rate != 0;
        }
        else if (!_running)
            _running = true;   // resumed

        if (_firstFrame != _lastFrame)
        {
            // The frames scrolled off the screen.
            if (direction > 0)
            {
                int h = _textFrames[_firstFrame]!.Height;
                if (_curFrameOfs >= h)
                {
                    _totalHeight -= h;
                    Free(_firstFrame);
                    _firstFrame = FrameIndex(_firstFrame + 1);
                    _curFrameOfs -= h;
                }
            }
            else if (direction < 0)
            {
                int index = FrameIndex(_lastFrame - 1);
                int h = _textFrames[index]!.Height;
                int framePos = _totalHeight - _curFrameOfs - h;
                if (framePos >= Height)
                {
                    _lastFrame = index;
                    _totalHeight -= h;
                    Free(_lastFrame);
                }
            }
        }

        int count = _content.Table.Count;
        if (direction > 0)
        {
            int nextS = 0;
            if (_firstFrame != _lastFrame)
                nextS = _textFrames[FrameIndex(_lastFrame - 1)]!.StrIndex + 1;
            while (_totalHeight - _curFrameOfs < Height && nextS < count)
            {
                var f = RenderTextFrame(ref nextS, direction, s => s - 1);
                if (f != null)
                {
                    _textFrames[_lastFrame] = f;
                    _totalHeight += f.Height;
                    _lastFrame = FrameIndex(_lastFrame + 1);
                }
            }
        }
        else if (direction < 0)
        {
            int nextS = count - 1;
            if (_firstFrame != _lastFrame)
                nextS = _textFrames[_firstFrame]!.StrIndex - 1;
            while (_curFrameOfs < 0 && nextS >= 0)
            {
                int index = FrameIndex(_firstFrame - 1);
                var f = RenderTextFrame(ref nextS, direction, s => s + 1);
                if (f != null)
                {
                    _textFrames[index] = f;
                    _totalHeight += f.Height;
                    _firstFrame = index;
                    _curFrameOfs += f.Height;
                }
            }
        }
        RenderCreditsScreen();
    }

    // The string's text up to its NUL (GetStringAddress), empty for none.
    private ReadOnlySpan<byte> Text(int index)
    {
        var raw = _content.Table.Raw(index);
        int n = raw.IndexOf((byte)0);
        return n < 0 ? raw : raw[..n];
    }

    // Credits_RenderTextFrame: the string at *istr (or the next one in the direction, past empty ones) laid out
    // in its font and columns, null if it makes none; strIndexOf gives the frame's strIndex from istr after.
    private CreditsFrame? RenderTextFrame(ref int istr, int dir, Func<int, int> strIndexOf)
    {
        int count = _content.Table.Count;
        if (istr < 0 || istr >= count)
        {
            int next = istr + dir;
            if (next < 0 || next >= count)
                return null;
            istr = next;
        }
        ReadOnlySpan<byte> str = default;
        // Skip empty strings.
        while (istr >= 0 && istr < count)
        {
            str = Text(istr);
            istr += dir;
            if (str.Length > 0)
                break;
        }
        if (str.Length == 0)
            return null;
        string s = Encoding.Latin1.GetString(str);
        // sscanf (pStr, "%d %31s %n", &size, salign, &scaned): 2, and size above 0.
        var size = new int[1];
        if (SlideScan.Ints(s, 1, size, out int afterSize) != 1)
            return null;
        if (!SlideScan.Word(s, afterSize, 31, out string salign, out int afterAlign))
            return null;
        if (size[0] <= 0)
            return null;
        int scanned = afterAlign;
        while (scanned < s.Length && SlideScan.IsSpace(s[scanned]))
            ++scanned;
        // utf8StringCopy into a buffer of 2048 bytes.
        var buf = str[scanned..];
        if (buf.Length > 2047)
            buf = buf[..2047];
        // ParseTextLines: up to MAX_TEXT_LINES lines.
        var rowsText = new List<byte[]>();
        int p = 0;
        while (rowsText.Count < MaxTextLines && p < buf.Length)
        {
            int nl = buf[p..].IndexOf((byte)'\n');
            int end = nl < 0 ? buf.Length : p + nl;
            rowsText.Add(buf[p..end].ToArray());
            p = end + 1;
        }
        int rows = rowsText.Count;
        if (rows == 0)
            return null;
        // The columns: each row's text cut at its first four tabs (MAX_TEXT_COLS), each piece after the first a
        // line of its own (while there are fewer than MAX_TEXT_LINES), the rows first, then the pieces in order.
        var lines = new List<(byte[] Text, int Col, int Row)>();
        var extra = new List<(byte[] Text, int Col, int Row)>();
        int cnt = rows;
        for (int i = 0; i < rows; ++i)
        {
            var t = rowsText[i];
            var cuts = new List<int>();
            for (int tab = Array.IndexOf(t, (byte)'\t'); tab >= 0 && cuts.Count < MaxTextCols - 1;
                 tab = Array.IndexOf(t, (byte)'\t', tab + 1))
                cuts.Add(tab);
            lines.Add((t[..(cuts.Count > 0 ? cuts[0] : t.Length)], 0, i + 1));
            for (int k = 0; k < cuts.Count; ++k)
            {
                if (cnt >= MaxTextLines)
                    continue;
                int end = k + 1 < cuts.Count ? cuts[k + 1] : t.Length;
                extra.Add((t[(cuts[k] + 1)..end], k + 1, i + 1));
                ++cnt;
            }
        }
        lines.AddRange(extra);
        // The alignments by default.
        var colAlign = new TextAlign[MaxTextCols];
        var colX = new int[MaxTextCols];
        for (int i = 0; i < MaxTextCols; ++i)
        {
            colAlign[i] = TextAlign.Left;
            colX[i] = Width / 64;
        }
        // The font: the first big enough.
        int fontIndex = CreditsContent.FontResources.ToList().FindIndex(f => size[0] <= f.Size);
        if (fontIndex < 0)
            return null;
        var font = _content.Fonts[fontIndex];
        int fontSize = CreditsContent.FontResources[fontIndex].Size;
        int leading = font.Leading;
        int space = font.TextRect(" "u8, int.MaxValue).Width;   // TEXT.CharCount (COUNT)~0: to the NUL
        // The columns' alignments: strtok (salign, ","), each "%c/%d".
        int c = 0;
        foreach (string col in salign.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            if (c >= MaxTextCols)
                break;
            colAlign[c] = TextAlign.Left;
            colX[c] = space;
            char ch = col[0];
            var x = new int[1];
            bool hasX = col.Length > 1 && col[1] == '/' && SlideScan.Ints(col, 1, x, 2) == 1;
            switch (ch)
            {
                case 'L':
                    if (hasX)
                        colX[c] = x[0];
                    break;
                case 'C':
                    colAlign[c] = TextAlign.Center;
                    colX[c] = hasX ? x[0] : Width / 2;
                    break;
                case 'R':
                    colAlign[c] = TextAlign.Right;
                    colX[c] = hasX ? x[0] : Width - space;
                    break;
            }
            ++c;
        }
        int frameIndexAfter = istr;
        var drawn = lines.Select(l => new CreditsLine(l.Text, colX[l.Col], l.Row * leading, colAlign[l.Col], fontSize, font)).ToList();
        var f = new CreditsFrame(_nextId++, strIndexOf(frameIndexAfter), Width, leading * rows + (leading >> 1), drawn);
        Call("frame", f.Id, f.Width, f.Height);
        foreach (var l in drawn)
            Call("text", f.Id, Encoding.Latin1.GetString(l.Text), l.X, l.Y, (int)l.Align, l.Size);
        return f;
    }

    // ------------------------------------------------------------ the out-takes (credits.c's OutTakes, comm.c's loops)

    private IEnumerable<int> OutTakes()
    {
        var o = _outTakes!;
        for (int i = 0; i < o.Count; ++i)
        {
            OutTake = i;
            _window = _window with { H = o.WindowHeight(i) };
            Call("outtake", o.Conversation(i), o.WindowHeight(i));
            o.Begin(i, Now);
            bool finished = false;
            if (o.SeguesInIntro(i))
            {
                foreach (var s in TalkSegue(o))
                    yield return s;
                finished = true;
            }
            // HailAlien's DoInput (&ES, FALSE) with DoCommunication.
            while (true)
            {
                Pass();
                if (!finished)
                {
                    foreach (var s in TalkSegue(o))
                        yield return s;
                    finished = true;
                    continue;
                }
                foreach (var s in LastReplay(o))
                    yield return s;
                foreach (var s in SleepUntil(FadeMusic(0) + OneSecond / 60))
                    yield return s;
                break;
            }
            o.End(Now);
            Call("outtakeend");
        }
    }

    // AlienTalkSegue's first time (CommIntroTransition's ScreenTransition), then TalkSegue's loop.
    private IEnumerable<int> TalkSegue(IOutTakes o)
    {
        long start = Now;
        int amount = 0;
        while (amount < 255)
        {
            foreach (var s in Sleep(OneSecond / 100))
                yield return s;
            amount = (int)Math.Min(255, (Now - start) * 255 / (OneSecond * 31 / 60));
        }
        Call("lines");
        o.StartLines(Now);
        foreach (var s in TalkLoop(o, rewind: false))
            yield return s;
        Call("talked");
    }

    // TalkSegue's DoInput with DoTalkSegue: cancel ends the lines at once (JumpTrack); right goes a page on
    // (FastForward_Page), left (or the rewind TalkSegue (0) asks for, on its first pass) a page back
    // (FastReverse_Page: with the lines over, their last page), either seeking, so it's the pass after that can find them over; a pass that finds them over ends the loop after
    // its sleep.
    private IEnumerable<int> TalkLoop(IOutTakes o, bool rewind)
    {
        long next = 0;
        bool seeking = false;
        while (true)
        {
            Pass();
            if (Pulsed(CreditsKey.Cancel))
            {
                Call("skip");
                o.Skip(Now);
                break;
            }
            if (Pulsed(CreditsKey.Right))
            {
                Call("forward");
                o.Forward(Now);
                seeking = true;
            }
            else if (Pulsed(CreditsKey.Left) || rewind)
            {
                if (!rewind)
                    Call("replay");
                rewind = false;
                o.Back(Now);
                seeking = true;
            }
            else if (seeking)
                seeking = false;
            bool ended = !seeking && !o.Talking(Now);
            foreach (var s in SleepUntil(next))
                yield return s;
            next = Now + OneSecond / 60;
            if (ended)
                break;
        }
    }

    // DoLastReplay's loop: until its time-out; left is SelectReplay, the lines' last page played again to their
    // end in TalkSegue (0)'s loop (a left there a page back), and then the time-out set again.
    private IEnumerable<int> LastReplay(IOutTakes o)
    {
        long timeOut = FadeMusic(OneSecond * 3) + OneSecond / 60, next = 0;
        while (true)
        {
            Pass();
            if (Now > timeOut)
                break;
            if (Pulsed(CreditsKey.Left))
            {
                Call("replay");
                foreach (var s in TalkLoop(o, rewind: true))
                    yield return s;
                Call("replayed");
                timeOut = FadeMusic(OneSecond * 2) + OneSecond / 60;
            }
            foreach (var s in SleepUntil(next))
                yield return s;
            next = Now + CommAnimRate;
        }
    }
}
