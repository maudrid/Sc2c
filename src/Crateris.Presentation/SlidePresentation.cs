// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/intro.c: the slide
// show's player, ShowSlidePresentation, DoPresentation and its opcodes,
// ParseTextLines, DrawTextEffect, Present_GenerateSIS; src/uqm/fmv.c:
// Victory; src/uqm/gameinp.c: DoInput and FlushInput; src/libs/graphics/
// cmap.c: FadeScreen's time; src/libs/graphics/gfx_common.c:
// ScreenTransition, SetTransitionSource, ExpandRect; src/libs/graphics/
// font.c: SetContextFont, DestroyFont, GetContextFontLeading,
// font_DrawTracedText; src/libs/strings/unicode.c: utf8StringCopy;
// src/libs/sound/sound.c: FadeMusic's time), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors, under
// the GNU GPL 2 or later.

using System.Security.Cryptography;
using System.Text;
using Crateris.Core.Content;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>The menu keys a slide show answers (UQM's KEY_MENU_CANCEL, SELECT, SPECIAL and RIGHT).</summary>
public enum SlideKey
{
    Cancel,
    Select,
    Special,
    Right,
}

/// <summary>
/// One call the slide show's player makes, with its time in UQM's ticks:
/// the shape of tests/golden/presentation.json's calls (its notes say what
/// each is). A stamp also carries what to draw: the ANI file's path
/// (<see cref="Sheet"/>) for a frame of it, or the picture (the flagship's
/// or its rotation) for the others. A text carries its font
/// (<see cref="Font"/>, null for none) and its bytes (<see cref="Text"/>,
/// up to its NUL; its string argument is those bytes each as the
/// character of its number, as the recording has it).
/// </summary>
public sealed record SlideCall(long Time, string Name, object[] Args)
{
    public string Sheet { get; init; } = "";
    public SpriteImage? Picture { get; init; }
    public UqmFont? Font { get; init; }
    public byte[] Text { get; init; } = Array.Empty<byte>();
}

/// <summary>What the player reads from the content.</summary>
public interface ISlideContent
{
    /// <summary>A slide show's string table by its path (LoadStringTableFile), or null if there's none.</summary>
    StringTable? Show(string path);

    /// <summary>An ANI file's number of frames by its path (LoadGraphicFile), 0 if there's none.</summary>
    int AniFrames(string path);

    /// <summary>An ANI file's frame as drawn.</summary>
    SpriteImage AniFrame(string path, int index);

    /// <summary>The flagship's picture (Present_GenerateSIS's).</summary>
    SisPicture Flagship();

    /// <summary>A font by its folder (LoadFontFile), or null if there's none.</summary>
    UqmFont? Font(string path);
}

/// <summary>
/// UQM's slide show player, as Victory runs it for the ending: its fade
/// to black, slides.ending (which CALLs the others) and its last fade; or
/// as Introduction runs it for the intro (<see cref="Introduction"/>, the
/// endgame plan's item 9): slides.intro, then its half-second fade.
/// The code is intro.c's, step by step, on a clock of UQM's ticks that
/// moves only where UQM's sleeps (each wait's polls ONE_SECOND / 84
/// apart, a fade's end, the music's fade after each show, the text's
/// transitions' steps); <see cref="Advance"/> runs it up to a time, so the
/// client keeps it level with real time and the tests run it through.
/// Keys pressed (<see cref="Press"/>) reach the first of DoInput's passes
/// at or after their time; FlushInput, as each show starts and ends,
/// forgets those pressed by then. Every call is recorded
/// (<see cref="Calls"/>) as golden/presentation.c records UQM's;
/// <see cref="SlideScreen"/> paints them. The text (the endgame plan's
/// item 8) is intro.c's too: each show's five fonts (none at first, the
/// caller's given back as it ends), the colours, TVA and TE, TEXT, and
/// TFI's lines in the show's 512-byte buffer, which TEXT, FONT, ANI,
/// MUSIC and CALL write over too, so TFO draws whatever its lines then
/// read, as UQM's does.
/// </summary>
public sealed class SlidePresentation
{
    public const int OneSecond = 840;

    /// <summary>GSCALE_IDENTITY.</summary>
    public const int ScaleIdentity = 256;

    /// <summary>TFB_SCALE_NEAREST and TFB_SCALE_BILINEAR.</summary>
    public const int ScaleNearest = 1, ScaleBilinear = 2;

    private const int ScreenWidth = UqmCanvas.ScreenWidth, ScreenHeight = UqmCanvas.ScreenHeight;
    private static readonly URect FullScreen = new(0, 0, ScreenWidth, ScreenHeight);

    private readonly ISlideContent _content;
    private readonly IEnumerator<int> _run;
    private readonly List<(long At, SlideKey Key)> _keys = new();
    private readonly bool[] _pulsed = new bool[4];
    private URect? _clip;   // the screen context's clip rectangle (null: none)
    private int _scale = ScaleIdentity, _scaleMode = ScaleNearest;
    private SisPicture? _flagship;
    private SlideFont? _font;   // the screen context's font (null: none)
    private Rgb _foreground;    // the screen context's foreground colour

    /// <param name="content">The slide shows, their pictures and the flagship's.</param>
    /// <param name="show">slides.ending's file (the resource index's value).</param>
    /// <param name="start">The clock's start, in ticks (above 0: UQM's 0 time-out is none).</param>
    public SlidePresentation(ISlideContent content, string show, long start = 0)
        : this(content, show, start, intro: false)
    {
    }

    private SlidePresentation(ISlideContent content, string show, long start, bool intro)
    {
        _content = content;
        Now = start;
        _run = (intro ? IntroductionRun(show) : Victory(show)).GetEnumerator();
    }

    /// <summary>
    /// The intro (the endgame plan's item 9), as fmv.c's Introduction runs
    /// it at a new game: <paramref name="show"/> (slides.intro's file), then
    /// a fade to black over half a second; no fade before it. It CALLs
    /// nothing, so one Esc ends it.
    /// </summary>
    public static SlidePresentation Introduction(ISlideContent content, string show, long start = 0) =>
        new(content, show, start, intro: true);

    /// <summary>The clock, in UQM's ticks.</summary>
    public long Now { get; private set; }

    /// <summary>Whether Victory (or Introduction) has returned.</summary>
    public bool Done { get; private set; }

    public List<SlideCall> Calls { get; } = new();

    /// <summary>
    /// The words each TFI and TEXT puts up, as text (UTF-8, lines joined by
    /// " / "), with their times: the port's account for the client's log,
    /// not one of UQM's calls.
    /// </summary>
    public List<(long Time, string Text)> Words { get; } = new();

    /// <summary>A key pressed at a time (in ticks): kept for the first pass at or after it.</summary>
    public void Press(SlideKey key, long at)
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

    /// <summary>Runs to the end.</summary>
    public void Finish()
    {
        while (!Done)
            if (!_run.MoveNext())
                Done = true;
    }

    private void Call(string name, params object[] args) => Calls.Add(new SlideCall(Now, name, args));

    // ------------------------------------------------------------ fmv.c, sound.c, cmap.c

    private IEnumerable<int> Victory(string show)
    {
        foreach (var s in SleepUntil(FadeScreen("black", OneSecond / 2)))
            yield return s;
        foreach (var s in ShowPresentationFile(show))
            yield return s;
        FadeScreen("black", 0);
        Call("over");
    }

    /// <summary>fmv.c's Introduction: ShowPresentation (INTROPRES_STRTAB), then SleepThreadUntil (FadeScreen (FadeAllToBlack, ONE_SECOND / 2)).</summary>
    private IEnumerable<int> IntroductionRun(string show)
    {
        foreach (var s in ShowPresentationFile(show))
            yield return s;
        foreach (var s in SleepUntil(FadeScreen("black", OneSecond / 2)))
            yield return s;
        Call("over");
    }

    /// <summary>FadeScreen: when the fade ends (logged; <see cref="SlideScreen"/> fades).</summary>
    private long FadeScreen(string kind, int ticks)
    {
        short interval = unchecked((short)ticks);
        Call("fade", kind, (int)interval);
        return interval <= 0 ? Now : Now + interval + 1;
    }

    /// <summary>SleepThreadUntil.</summary>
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

    private bool Pulsed(SlideKey k) => _pulsed[(int)k];

    private IEnumerable<int> DoInput(Show p)
    {
        Call("begin", p.File);
        FlushInput();
        do
        {
            Array.Clear(_pulsed);
            TakeKeys(false);
            foreach (var s in DoPresentation(p))
                yield return s;
        } while (p.Result);
        Call("end", p.File, Pulsed(SlideKey.Cancel) ? "cancel" : "done");
        FlushInput();
    }

    // ------------------------------------------------------------ intro.c

    /// <summary>
    /// A font a FONT command loaded: its folder as the recording names it,
    /// and the font. Each load is a font of its own, compared by reference
    /// as UQM compares its FONT pointers (DestroyFont), though
    /// <see cref="ISlideContent.Font"/> may give two loads of one folder
    /// the same <see cref="UqmFont"/>.
    /// </summary>
    private sealed class SlideFont(string file, UqmFont font)
    {
        public string File { get; } = file;
        public UqmFont Font { get; } = font;
    }

    /// <summary>MAX_FONTS, MAX_TEXT_LINES and the size of the show's Buffer.</summary>
    private const int MaxFonts = 5, MaxTextLines = 15, BufferSize = 512;

    private sealed class Show
    {
        public required string File;
        public required StringTable Table;
        public long StartTime, LastSyncTime, TimeOut;
        public bool TimeOutOnSkip, Batched, Result;
        public string Ani = "";
        public int AniFrames;
        public SisPicture? Sis;
        public (SpriteImage? Image, int Angle)? Rotated;
        public int LastDrawKind = -1, LastAngle, OperIndex;
        public Rgb TextColor, TextBackColor, TextFadeColor;
        public int TextVPos = 'B', TextEffect;
        public URect ClipR, TFadeR;
        public int MovieFrame = -1, MovieEndFrame, InterframeDelay;
        public readonly SlideFont?[] Fonts = new SlideFont?[MaxFonts];
        public readonly byte[] Buffer = new byte[BufferSize];
        public readonly (int At, int X, int Y)[] TextLines = new (int, int, int)[MaxTextLines];   // in Buffer
        public int LinesCount;
    }

    private IEnumerable<int> ShowPresentationFile(string file)
    {
        var table = _content.Show(file);
        Call("load", file, table?.Count ?? -1);
        if (table == null || table.Count == 0)
            yield break;   // ShowSlidePresentation: no string table, no show
        var oldRect = _clip ?? FullScreen;
        var oldFont = SetFont(null);
        var p = new Show { File = file, Table = table, StartTime = Now, LastSyncTime = Now };
        foreach (var s in DoInput(p))
            yield return s;
        foreach (var s in SleepUntil(Now + OneSecond + 1))   // FadeMusic (0, ONE_SECOND)
            yield return s;
        foreach (var f in p.Fonts)
            DestroyFont(f);
        SetFont(oldFont);
        SetClip(oldRect);
    }

    /// <summary>SetContextFont on the screen.</summary>
    private SlideFont? SetFont(SlideFont? font)
    {
        var last = _font;
        _font = font;
        Call("setfont", font?.File ?? "");
        return last;
    }

    /// <summary>DestroyFont: the context's font none first if it's this one.</summary>
    private void DestroyFont(SlideFont? font)
    {
        if (font != null && ReferenceEquals(_font, font))
            SetFont(null);
    }

    /// <summary>SetContextClipRect on the screen: a rectangle the screen's size is none.</summary>
    private void SetClip(URect r)
    {
        _clip = r.Equals(FullScreen) ? null : r;
        var c = _clip ?? FullScreen;
        Call("clip", c.X, c.Y, c.W, c.H);
    }

    private object[] ClipArgs()
    {
        var c = _clip ?? FullScreen;
        return new object[] { c.X, c.Y, c.W, c.H };
    }

    private void Batch(Show p)
    {
        if (p.Batched)
            return;
        p.Batched = true;
        Call("batch");
    }

    private void Unbatch(Show p)
    {
        if (!p.Batched)
            return;
        Call("unbatch");
        p.Batched = false;   // the yield (TaskSwitch) takes no time
    }

    private long Ticks(int msecs) => unchecked(msecs * OneSecond / 1000);

    /// <summary>A TimeCount (a DWORD) from a sum.</summary>
    private static long Count(long t) => (uint)t;

    private IEnumerable<int> DoPresentation(Show p)
    {
        p.Result = true;
        if (Pulsed(SlideKey.Cancel))
        {
            p.Result = false;
            yield break;
        }
        if (p.TimeOut != 0)
        {
            long delay = OneSecond / 84;
            if (Now >= p.TimeOut)
            {
                if (p.MovieFrame >= 0)
                {
                    DrawStamp(p, AniStamp(p, p.MovieFrame), 0, 0);
                    if (++p.MovieFrame > p.MovieEndFrame)
                        p.MovieFrame = -1;
                    delay = p.InterframeDelay;
                }
                else
                {
                    p.TimeOut = 0;
                    yield break;
                }
            }
            if (p.TimeOutOnSkip && (Pulsed(SlideKey.Select) || Pulsed(SlideKey.Special) || Pulsed(SlideKey.Right)))
            {
                p.TimeOut = 0;
                p.MovieFrame = -1;
                yield break;
            }
            foreach (var s in Sleep(delay))
                yield return s;
            yield break;
        }

        while (p.OperIndex < p.Table.Count)
        {
            string line = p.Table[p.OperIndex++];
            if (p.Table.Raw(p.OperIndex - 1).Length == 0)
                continue;
            if (!SlideScan.Word(line, 0, 15, out string opcode, out _))
                continue;
            int at = Math.Min(line.Length, opcode.Length);
            if (at < line.Length)
                ++at;
            string arg = line[at..];
            opcode = opcode.ToUpperInvariant();
            // The argument byte for byte (everything before it is blanks and the opcode, ASCII), each byte a char.
            byte[] argBytes = ArgBytes(p.Table, p.OperIndex - 1, at);
            string bytes = Encoding.Latin1.GetString(argBytes);
            var n = new int[5];
            switch (opcode)
            {
                case "DIMS":
                    if (SlideScan.Ints(arg, 2, n) == 2)
                    {
                        p.ClipR = new URect((ScreenWidth - n[0]) / 2, (ScreenHeight - n[1]) / 2, n[0], n[1]);
                        SetClip(p.ClipR);
                    }
                    break;
                case "ANI":
                    CopyString(p.Buffer, argBytes);
                    p.Ani = arg;
                    p.AniFrames = _content.AniFrames(arg);
                    Call("ani", arg, p.AniFrames);
                    break;
                case "MUSIC":
                    CopyString(p.Buffer, argBytes);
                    Call("music", arg);   // (the client's MusicDirector plays it)
                    break;
                case "WAIT":
                    Unbatch(p);
                    if (SlideScan.Ints(arg, 1, n) == 1)
                    {
                        p.TimeOut = Count(Now + Ticks(n[0]));
                        p.TimeOutOnSkip = true;
                        yield break;
                    }
                    break;
                case "SYNC":
                    Unbatch(p);
                    if (SlideScan.Ints(arg, 1, n) == 1)
                    {
                        p.LastSyncTime = Count(p.StartTime + Ticks(n[0]));
                        p.TimeOut = p.LastSyncTime;
                        p.TimeOutOnSkip = false;
                        yield break;
                    }
                    break;
                case "RESYNC":
                    p.LastSyncTime = p.StartTime = Now;
                    break;
                case "DSYNC":
                    Unbatch(p);
                    if (SlideScan.Ints(arg, 1, n) == 1)
                    {
                        p.TimeOut = Count(p.LastSyncTime + Ticks(n[0]));
                        p.TimeOutOnSkip = false;
                        yield break;
                    }
                    break;
                case "FONT":
                    Font(p, bytes);
                    break;
                case "TC":
                    ParseColor(bytes, ref p.TextColor);
                    break;
                case "TBC":
                    ParseColor(bytes, ref p.TextBackColor);
                    break;
                case "TFC":
                    ParseColor(bytes, ref p.TextFadeColor);
                    break;
                case "TVA":
                    p.TextVPos = ToUpper(bytes);
                    break;
                case "TE":
                    p.TextEffect = ToUpper(bytes);
                    break;
                case "TEXT":
                    if (SlideScan.Ints(bytes, 2, n, out int end) == 2 && Scanset(bytes, end, p.Buffer))
                    {
                        var text = Line(p.Buffer, 0);
                        Words.Add((Now, Encoding.UTF8.GetString(text)));
                        DrawTextEffect(text, (short)n[0], (short)n[1], p.TextColor, p.TextBackColor, p.TextEffect);
                    }
                    break;
                case "TFI":
                    foreach (var s in FadeTextIn(p, bytes))
                        yield return s;
                    break;
                case "TFO":
                    Unbatch(p);
                    SetTransitionSource(p.TFadeR);
                    Call("batch");
                    for (int i = 0; i < p.LinesCount; ++i)
                        DrawTextLine(p, i, p.TextFadeColor, p.TextFadeColor);
                    foreach (var s in ScreenTransition(p.TFadeR))
                        yield return s;
                    Call("unbatch");
                    break;
                case "SAVEBG":
                    Call("savebg", p.ClipR.X, p.ClipR.Y, p.ClipR.W, p.ClipR.H);
                    break;
                case "RESTBG":
                    Call("restbg", p.ClipR.X, p.ClipR.Y, p.ClipR.W, p.ClipR.H);
                    break;
                case "DRAW":
                    Draw(p, arg);
                    break;
                case "BATCH":
                    Batch(p);
                    break;
                case "UNBATCH":
                    Unbatch(p);
                    break;
                case "FTC":
                case "FTB":
                case "FTW":
                    Unbatch(p);
                    if (SlideScan.Ints(arg, 1, n) == 1)
                    {
                        p.TimeOut = Count(FadeScreen(opcode == "FTC" ? "color" : opcode == "FTB" ? "black" : "white",
                            (int)Ticks(n[0])) + OneSecond / 10);
                        p.TimeOutOnSkip = false;
                    }
                    yield break;   // DoFadeScreen returns TRUE, a number or not
                case "CLS":
                {
                    Unbatch(p);
                    var c = _clip ?? FullScreen;
                    Call("clear", c.X, c.Y, c.W, c.H, 0, 0, 0);
                    break;
                }
                case "CALL":
                    Unbatch(p);
                    CopyString(p.Buffer, argBytes);
                    foreach (var s in ShowPresentationFile(arg))
                        yield return s;
                    break;
                case "LINE":
                    if (SlideScan.Ints(arg, 4, n) == 4)
                    {
                        int ox = _clip?.X ?? 0, oy = _clip?.Y ?? 0;
                        Calls.Add(new SlideCall(Now, "line", new object[]
                            { n[0] + ox, n[1] + oy, n[2] + ox, n[3] + oy, (int)p.TextColor.R, (int)p.TextColor.G,
                                (int)p.TextColor.B }.Concat(ClipArgs()).ToArray()));
                    }
                    break;
                case "MOVIE":
                    if (SlideScan.Ints(arg, 3, n) == 3 && n[0] > 0 && n[1] >= 0 && n[2] >= 0 && n[2] >= n[1])
                    {
                        Unbatch(p);
                        p.MovieFrame = n[1];
                        p.MovieEndFrame = n[2];
                        p.InterframeDelay = OneSecond / n[0];
                        p.TimeOut = Now;
                        p.TimeOutOnSkip = true;
                        yield break;
                    }
                    break;
                // NOOP and any other: nothing.
            }
        }
        p.Result = false;
    }

    // ------------------------------------------------------------ the text

    /// <summary>A string's bytes after the opcode (its NUL left off).</summary>
    private static byte[] ArgBytes(StringTable table, int index, int at)
    {
        var raw = table.Raw(index);
        return raw[Math.Min(at, raw.Length - 1)..^1].ToArray();
    }

    /// <summary>utf8StringCopy into the show's buffer: strncpy (the rest zeroed), the last byte NUL.</summary>
    private static void CopyString(byte[] buffer, byte[] src)
    {
        int n = Math.Min(buffer.Length, src.Length);
        Array.Copy(src, buffer, n);
        Array.Clear(buffer, n, buffer.Length - n);
        buffer[^1] = 0;
    }

    /// <summary>The bytes from a place in the buffer up to its NUL.</summary>
    private static byte[] Line(byte[] buffer, int at)
    {
        int end = Array.IndexOf(buffer, (byte)0, at);
        return buffer[at..(end < 0 ? buffer.Length : end)];
    }

    /// <summary>
    /// sscanf's " %255[^\n]" after the numbers: blanks skipped, then up to
    /// 255 bytes that aren't a newline written into the buffer with a NUL;
    /// false (the buffer untouched) if there are none.
    /// </summary>
    private static bool Scanset(string bytes, int from, byte[] buffer)
    {
        int i = from;
        while (i < bytes.Length && SlideScan.IsSpace(bytes[i]))
            ++i;
        int start = i;
        while (i < bytes.Length && bytes[i] != '\n' && i - start < 255)
            ++i;
        if (i == start)
            return false;
        for (int k = start; k < i; ++k)
            buffer[k - start] = (byte)bytes[k];
        buffer[i - start] = 0;
        return true;
    }

    /// <summary>ParseColorString: "%x", its low three bytes the colour; nothing if it isn't a number.</summary>
    private static void ParseColor(string bytes, ref Rgb color)
    {
        if (SlideScan.Hex(bytes, out uint clr))
            color = new Rgb((byte)(clr >> 16), (byte)(clr >> 8), (byte)clr);
    }

    /// <summary>toupper of the argument's first byte (0 if there's none), in the C locale.</summary>
    private static int ToUpper(string bytes)
    {
        int c = bytes.Length > 0 ? bytes[0] : 0;
        return c is >= 'a' and <= 'z' ? c - 32 : c;
    }

    /// <summary>
    /// FONT: "%d %255[^\n]" (the buffer's first byte cleared first, so a
    /// FONT with no file clears it too); a bad index or no number is
    /// skipped; a file loads into the index (its old font destroyed);
    /// either way the index's font (none if it has none) becomes the
    /// context's.
    /// </summary>
    private void Font(Show p, string bytes)
    {
        var n = new int[1];
        p.Buffer[0] = 0;
        int count = SlideScan.Ints(bytes, 1, n, out int end);
        if (count == 1 && Scanset(bytes, end, p.Buffer))
            ++count;
        int index = n[0];
        if (count < 1 || index < 0 || index >= MaxFonts)
            return;   // "Bad FONT command"
        if (p.Buffer[0] != 0)
        {
            DestroyFont(p.Fonts[index]);
            var file = Line(p.Buffer, 0);
            string name = Encoding.Latin1.GetString(file);
            var font = _content.Font(Encoding.UTF8.GetString(file));
            Call("font", name, font?.Leading ?? -1);
            p.Fonts[index] = font == null ? null : new SlideFont(name, font);
        }
        SetFont(p.Fonts[index]);
    }

    /// <summary>
    /// ParseTextLines: the buffer's text up to its NUL split at its
    /// newlines (each made a NUL), at most MAX_TEXT_LINES; a newline at the
    /// end starts no line.
    /// </summary>
    private static int ParseTextLines(Show p)
    {
        int end = Array.IndexOf(p.Buffer, (byte)0);
        int at = 0, i = 0;
        for (; i < MaxTextLines && at < end; ++i)
        {
            int term = Array.IndexOf(p.Buffer, (byte)'\n', at, end - at);
            if (term < 0)
                term = end;
            p.Buffer[term] = 0;
            p.TextLines[i] = (at, 0, 0);
            at = term + 1;
        }
        return i;
    }

    /// <summary>TFI: the words fade in from the fade colour over the transition.</summary>
    private IEnumerable<int> FadeTextIn(Show p, string bytes)
    {
        CopyString(p.Buffer, Encoding.Latin1.GetBytes(bytes));
        p.LinesCount = ParseTextLines(p);
        Unbatch(p);
        short leading = (short)(_font?.Font.Leading ?? 0);   // GetContextFontLeading: 0 without a font
        short height = (short)p.ClipR.H;
        short y = p.TextVPos switch
        {
            'T' => leading,
            'M' => (short)((height - p.LinesCount * leading) / 2),
            _ => (short)(height - p.LinesCount * leading),
        };
        p.TFadeR = p.ClipR;
        p.TFadeR.Y = (short)(p.TFadeR.Y + y - leading);
        p.TFadeR.H = (short)((p.LinesCount + 1) * leading);
        var words = new List<string>();
        for (int i = 0; i < p.LinesCount; ++i, y += leading)
        {
            p.TextLines[i] = (p.TextLines[i].At, ScreenWidth / 2, y);
            words.Add(Encoding.UTF8.GetString(Line(p.Buffer, p.TextLines[i].At)));
        }
        Words.Add((Now, string.Join(" / ", words)));
        for (int i = 0; i < p.LinesCount; ++i)
            DrawTextLine(p, i, p.TextFadeColor, p.TextFadeColor);
        SetTransitionSource(p.TFadeR);
        Call("batch");
        for (int i = 0; i < p.LinesCount; ++i)
            DrawTextLine(p, i, p.TextColor, p.TextBackColor);
        foreach (var s in ScreenTransition(p.TFadeR))
            yield return s;
        Call("unbatch");
    }

    /// <summary>A TFI line, as its place in the buffer now reads.</summary>
    private void DrawTextLine(Show p, int i, Rgb fore, Rgb back)
    {
        var (at, x, y) = p.TextLines[i];
        DrawTextEffect(Line(p.Buffer, at), x, y, fore, back, p.TextEffect);
    }

    /// <summary>DrawTextEffect: traced (font.c's font_DrawTracedText) for 'T', plain in the fore colour for anything else.</summary>
    private void DrawTextEffect(byte[] text, int x, int y, Rgb fore, Rgb back, int effect)
    {
        if (effect == 'T')
        {
            var oldFg = _foreground;
            _foreground = back;
            DrawText(text, x - 1, y);
            DrawText(text, x + 1, y);
            DrawText(text, x, y - 1);
            DrawText(text, x, y + 1);
            _foreground = fore;
            DrawText(text, x, y);
            _foreground = oldFg;
        }
        else
        {
            _foreground = fore;
            DrawText(text, x, y);
        }
    }

    /// <summary>font_DrawText on the screen, centred on its baseline, in the context's font and foreground colour.</summary>
    private void DrawText(byte[] text, int x, int y)
    {
        int ox = _clip?.X ?? 0, oy = _clip?.Y ?? 0;
        Calls.Add(new SlideCall(Now, "text", new object[]
            {
                Encoding.Latin1.GetString(text), (short)x + ox, (short)y + oy, (int)TextAlign.Center, (int)_foreground.R,
                (int)_foreground.G, (int)_foreground.B, _font?.File ?? "",
            }.Concat(ClipArgs()).ToArray()) { Font = _font?.Font, Text = text });
    }

    /// <summary>gfx_common.c's SetTransitionSource: ExpandRect's rectangle copied from the screen to the transition screen.</summary>
    private void SetTransitionSource(URect r)
    {
        const int expansion = 2;
        if (r.X - expansion >= 0)
        {
            r.W += expansion;
            r.X -= expansion;
        }
        else
        {
            r.W += r.X;
            r.X = 0;
        }
        if (r.Y - expansion >= 0)
        {
            r.H += expansion;
            r.Y -= expansion;
        }
        else
        {
            r.H += r.Y;
            r.Y = 0;
        }
        r.W = r.X + r.W + expansion <= ScreenWidth ? r.W + expansion : ScreenWidth - r.X;
        r.H = r.Y + r.H + expansion <= ScreenHeight ? r.H + expansion : ScreenHeight - r.Y;
        Call("transitionsource", (int)(short)r.X, (int)(short)r.Y, (int)(short)r.W, (int)(short)r.H);
    }

    /// <summary>
    /// gfx_common.c's ScreenTransition within a rectangle: the transition
    /// screen over the screen (the batch let go), then each sleep of
    /// ONE_SECOND / 100 a new TransitionAmount, until 255 once
    /// ONE_SECOND * 31 / 60 has gone.
    /// </summary>
    private IEnumerable<int> ScreenTransition(URect r)
    {
        const long duration = OneSecond * 31 / 60;
        Call("transition", r.X, r.Y, r.W, r.H);
        long start = Now;
        int amount = 0;
        while (amount < 255)
        {
            foreach (var s in Sleep(OneSecond / 100))
                yield return s;
            amount = (int)Math.Min(255, (Now - start) * 255 / duration);
            Call("transitionstep", amount);
        }
    }

    private enum DrawKind
    {
        Index = 0,
        Sis = 1,
    }

    /// <summary>A frame of the show's ANI (SetAbsFrameIndex: the index as a COUNT, wrapped), or null for none.</summary>
    private (string Kind, int Frame, SpriteImage? Image, string Sheet)? AniStamp(Show p, int index)
    {
        if (p.AniFrames <= 0)
            return null;
        return ("ani", (ushort)index % p.AniFrames, null, p.Ani);
    }

    private void Draw(Show p, string arg)
    {
        var n = new int[5];
        DrawKind what;
        int scaleMode, cargs;
        if (SlideScan.Word(arg, 0, 15, out string name, out int end) && name.ToUpperInvariant() == "SIS")
        {
            what = DrawKind.Sis;
            scaleMode = ScaleNearest;
            cargs = SlideScan.Ints(arg, 4, n, end) + 1;
            Array.Copy(n, 0, n, 1, 4);
        }
        else
        {
            what = DrawKind.Index;
            scaleMode = ScaleBilinear;
            cargs = SlideScan.Ints(arg, 5, n);
        }
        if (cargs < 1)
            return;   // "Bad DRAW command"
        int index = n[0], x = n[1], y = n[2], scale = n[3], angle = n[4];
        if (cargs < 5)
            angle = 0;
        if (cargs < 4)
            scale = ScaleIdentity;
        if (cargs < 3)
            x = y = 0;

        (string Kind, int Frame, SpriteImage? Image, string Sheet)? stamp;
        if (what == DrawKind.Index)
            stamp = AniStamp(p, index);
        else
        {
            if (p.Sis == null)
                GenerateSis(p);
            stamp = ("sis", 0, p.Sis!.Image, "");
        }
        if (angle != 0)
        {
            if (angle != p.LastAngle || (int)what != p.LastDrawKind)
            {
                SpriteImage? source = stamp is { } st ? st.Image ?? _content.AniFrame(st.Sheet, st.Frame) : null;
                SpriteImage? rotated = null;
                if (source != null)
                {
                    rotated = SlideRotation.Rotate(source, -angle);
                    Call("rotate", -angle, rotated.Width, rotated.Height, rotated.HotSpotX, rotated.HotSpotY,
                        SlideRotation.RgbSha(rotated));
                }
                p.Rotated = (rotated, -angle);
                p.LastAngle = angle;
                p.LastDrawKind = (int)what;
            }
            stamp = p.Rotated!.Value.Image is { } r ? ("rot", p.Rotated.Value.Angle, r, "") : null;
        }
        int oldMode = _scaleMode, oldScale = _scale;
        _scaleMode = scaleMode;
        _scale = scale != 0 ? scale : ScaleIdentity;
        DrawStamp(p, stamp, x, y);
        _scale = oldScale != 0 ? oldScale : ScaleIdentity;
        _scaleMode = oldMode;
    }

    private void DrawStamp(Show p, (string Kind, int Frame, SpriteImage? Image, string Sheet)? stamp, int x, int y)
    {
        if (stamp is not { } s)
            return;   // a NULL frame isn't drawn
        int ox = _clip?.X ?? 0, oy = _clip?.Y ?? 0;
        Calls.Add(new SlideCall(Now, "stamp", new object[] { s.Kind, s.Frame, x + ox, y + oy, _scale, _scaleMode }
            .Concat(ClipArgs()).ToArray()) { Sheet = s.Sheet, Picture = s.Image });
    }

    private void GenerateSis(Show p)
    {
        var sis = _flagship ??= _content.Flagship();
        foreach (var (res, frame, x, y) in sis.Stamps)
            Call("sis", res, frame, x, y);
        Call("sisdone", sis.Image.Width, sis.Image.Height, SlideRotation.RgbSha(sis.Image));
        p.Sis = sis;
    }
}

/// <summary>The parts of sscanf the slide shows' opcodes use, as glibc's does them.</summary>
public static class SlideScan
{
    /// <summary>isspace in the C locale.</summary>
    public static bool IsSpace(char c) => c is ' ' or '\t' or '\n' or '\v' or '\f' or '\r';

    private static bool Space(char c) => IsSpace(c);

    /// <summary>"%Ns": a word of at most <paramref name="max"/> characters after any blanks; false at the end.</summary>
    public static bool Word(string s, int from, int max, out string word, out int end)
    {
        int i = from;
        while (i < s.Length && Space(s[i]))
            ++i;
        int start = i;
        while (i < s.Length && !Space(s[i]) && i - start < max)
            ++i;
        word = s[start..i];
        end = i;
        return i > start;
    }

    /// <summary>
    /// "%d %d ...": up to <paramref name="count"/> numbers into
    /// <paramref name="into"/>; how many were read, or -1 (EOF) if the
    /// string ends before the first.
    /// </summary>
    public static int Ints(string s, int count, int[] into, int from = 0) => Ints(s, count, into, out _, from);

    /// <summary>As <see cref="Ints(string, int, int[], int)"/>, with where the last number read ends.</summary>
    public static int Ints(string s, int count, int[] into, out int end, int from = 0)
    {
        int i = from;
        end = from;
        for (int k = 0; k < count; ++k)
        {
            while (i < s.Length && Space(s[i]))
                ++i;
            if (i >= s.Length)
                return k == 0 ? -1 : k;
            int j = i;
            bool negative = false;
            if (s[j] is '+' or '-')
                negative = s[j++] == '-';
            if (j >= s.Length || !char.IsAsciiDigit(s[j]))
                return k;
            long v = 0;
            while (j < s.Length && char.IsAsciiDigit(s[j]))
            {
                if (v < int.MaxValue + 1L)
                    v = v * 10 + (s[j] - '0');
                ++j;
            }
            into[k] = unchecked((int)(negative ? -v : v));
            i = end = j;
        }
        return count;
    }

    /// <summary>
    /// "%x" as glibc reads it: blanks, an optional sign, an optional 0x,
    /// hex digits (strtoul's: a value past 64 bits is ULONG_MAX, a minus
    /// negates any other), kept to 32 bits; false if there are no digits.
    /// </summary>
    public static bool Hex(string s, out uint value)
    {
        value = 0;
        int i = 0;
        while (i < s.Length && Space(s[i]))
            ++i;
        bool negative = false;
        if (i < s.Length && s[i] is '+' or '-')
            negative = s[i++] == '-';
        if (i + 1 < s.Length && s[i] == '0' && s[i + 1] is 'x' or 'X' && i + 2 < s.Length && Uri.IsHexDigit(s[i + 2]))
            i += 2;
        int start = i;
        ulong v = 0;
        bool overflow = false;
        for (; i < s.Length && Uri.IsHexDigit(s[i]); ++i)
        {
            overflow |= v > ulong.MaxValue >> 4;
            v = (v << 4) | (uint)Convert.ToInt32(s[i].ToString(), 16);
        }
        if (i == start)
            return false;
        v = overflow ? ulong.MaxValue : negative ? unchecked(0UL - v) : v;
        value = unchecked((uint)v);
        return true;
    }
}

/// <summary>
/// The flagship's picture as Present_GenerateSIS makes it: a true colour
/// picture the skeleton's size cleared to (8, 8, 8), which is then its
/// transparent colour (alpha 0 here); the skeleton's frame 0 at its
/// corner; each drive, jet and module piece below EMPTY_SLOT from
/// graphics.outfitmodules at its slot's place; its hot spot its middle.
/// <see cref="Stamps"/> are the pieces' stamps, as recorded.
/// </summary>
public sealed record SisPicture(SpriteImage Image, IReadOnlyList<(string Resource, int Frame, int X, int Y)> Stamps)
{
    public const string SkeletonSheet = "graphics.flagshipskeleton", ModulesSheet = "graphics.outfitmodules";

    // sis.h's DRIVE_TOP_X and _Y, JET_TOP_X and _Y, MODULE_TOP_X and _Y, SHIP_PIECE_OFFSET; MODULE_YOFS_P.
    private const int DriveX = 33, DriveY = 65 + 21, JetX = 70, JetY = 73 + 21, ModuleX = 17, ModuleY = 96 + 21;
    private const int PieceOffset = 12, YOffset = -79;
    private const byte EmptySlot = 20;

    public static readonly Rgb Back = new(8, 8, 8);   // BUILD_COLOR (MAKE_RGB15 (1, 1, 1), 7)

    public static SisPicture Compose(SpriteSheet skeleton, SpriteSheet modules, ColorMaps maps,
        IReadOnlyList<byte> drives, IReadOnlyList<byte> jets, IReadOnlyList<byte> moduleSlots)
    {
        var skel = skeleton.Render(0, maps);
        int w = skel.Width, h = skel.Height;
        var rgba = new byte[w * h * 4];
        for (int i = 0; i < rgba.Length; i += 4)
            (rgba[i], rgba[i + 1], rgba[i + 2]) = (Back.R, Back.G, Back.B);
        var stamps = new List<(string, int, int, int)>();

        void Stamp(SpriteImage img, int x, int y)
        {
            // A keyed palette picture onto the true colour one: each pixel but the key, in its colour.
            for (int sy = 0; sy < img.Height; ++sy)
                for (int sx = 0; sx < img.Width; ++sx)
                {
                    int o = (sy * img.Width + sx) * 4;
                    int dx = x - img.HotSpotX + sx, dy = y - img.HotSpotY + sy;
                    if (img.Rgba[o + 3] == 0 || dx < 0 || dy < 0 || dx >= w || dy >= h)
                        continue;
                    int t = (dy * w + dx) * 4;
                    (rgba[t], rgba[t + 1], rgba[t + 2]) = (img.Rgba[o], img.Rgba[o + 1], img.Rgba[o + 2]);
                }
        }

        Stamp(skel, 0, 0);
        stamps.Add((SkeletonSheet, 0, 0, 0));
        void Pieces(IReadOnlyList<byte> slots, int x0, int y0)
        {
            for (int slot = 0; slot < slots.Count; ++slot)
            {
                byte piece = slots[slot];
                if (piece >= EmptySlot)
                    continue;
                int x = x0 + slot * PieceOffset, y = y0 + YOffset, frame = piece % modules.Count;
                Stamp(modules.Render(frame, maps), x, y);
                stamps.Add((ModulesSheet, frame, x, y));
            }
        }
        Pieces(drives, DriveX, DriveY);
        Pieces(jets, JetX, JetY);
        Pieces(moduleSlots, ModuleX, ModuleY);
        // SetFrameTransparentColor (SisBack): the background, and any piece's pixel in its colour, is transparent.
        for (int i = 0; i < rgba.Length; i += 4)
            rgba[i + 3] = rgba[i] == Back.R && rgba[i + 1] == Back.G && rgba[i + 2] == Back.B ? (byte)0 : (byte)255;
        return new SisPicture(new SpriteImage(w, h, w / 2, h / 2, rgba) { Blank = (Back.R, Back.G, Back.B, 0) }, stamps);
    }
}

/// <summary>
/// drawable.c's RotateFrame for a slide's DRAW with an angle: the picture
/// rotated by rotozoom.c's rotateSurface without smoothing (the target the
/// size rotozoomSurfaceSizeTrig gives, starting as the picture's
/// <see cref="SpriteImage.Blank"/>: canvas.c's TFB_DrawCanvas_New_RotationTarget
/// and TFB_DrawCanvas_Rotate fill a keyed true colour target with the key,
/// transformSurfaceY clears a palette one to its key's index or to index 0,
/// and a true colour one without a key is left zeroed), every pixel the
/// picture reaches copied as it is, and the hot spot turned with it (at the
/// middle for a picture whose hot spot is within a pixel of its middle). A
/// palette picture's target has no colour key in UQM 0.8.0 (canvas.c's
/// TFB_DrawCanvas_GetTransparentIndex tests TFB_GetColorKey's result the
/// wrong way round), so its rotation has no transparency: its blank is
/// opaque, and so is every pixel copied, the picture's own key pixels drawn
/// in their colour. Drawn unrotated, the picture keeps its key.
/// </summary>
public static class SlideRotation
{
    public static SpriteImage Rotate(SpriteImage src, int angleDeg)
    {
        // rotozoomSurfaceSizeTrig, zoom 1.
        double radangle = angleDeg * (Math.PI / 180.0);
        double sangle = Math.Sin(radangle), cangle = Math.Cos(radangle);
        double hx = src.Width / 2, hy = src.Height / 2;
        int halfW = (int)Math.Max(Math.Ceiling(Math.Abs(cangle * hx) + Math.Abs(sangle * hy)), 1);
        int halfH = (int)Math.Max(Math.Ceiling(Math.Abs(sangle * hx) + Math.Abs(cangle * hy)), 1);
        int w = 2 * halfW, h = 2 * halfH;
        var rgba = new byte[w * h * 4];
        if (src.Blank is { } blank)
            for (int i = 0; i < rgba.Length; i += 4)
                (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = blank;
        // An opaque blank: a target with no transparency (a palette picture's, or a true colour one's with neither
        // key nor alpha channel, whose pixels are all opaque already).
        bool opaque = src.Blank is { A: 255 };
        if (Math.Abs((double)angleDeg) <= 0.001)
        {
            // rotateSurface's angle 0: the picture as it is.
            for (int y = 0; y < Math.Min(src.Height, h); ++y)
                Array.Copy(src.Rgba, y * src.Width * 4, rgba, y * w * 4, 4 * Math.Min(src.Width, w));
            if (opaque)
                for (int i = 3; i < rgba.Length; i += 4)
                    rgba[i] = 255;
        }
        else
        {
            // transformSurfaceRGBA, not smooth.
            int isin = (int)(sangle * 65536.0), icos = (int)(cangle * 65536.0);
            int cx = halfW, cy = halfH;
            int xd = (src.Width - w) << 15, yd = (src.Height - h) << 15;
            int ax = unchecked((cx << 16) - icos * cx), ay = unchecked((cy << 16) - isin * cx);
            for (int y = 0, o = 0; y < h; ++y)
            {
                int dy = cy - y;
                int sdx = unchecked(ax + isin * dy + xd), sdy = unchecked(ay - icos * dy + yd);
                for (int x = 0; x < w; ++x, o += 4)
                {
                    int px = (short)(sdx >> 16), py = (short)(sdy >> 16);
                    if (px >= 0 && py >= 0 && px < src.Width && py < src.Height)
                    {
                        Array.Copy(src.Rgba, (py * src.Width + px) * 4, rgba, o, 4);
                        if (opaque)
                            rgba[o + 3] = 255;
                    }
                    sdx = unchecked(sdx + icos);
                    sdy = unchecked(sdy + isin);
                }
            }
        }

        // RotateFrame's hot spot.
        double angle = angleDeg * Math.PI / 180;
        double ddx = src.HotSpotX - src.Width / 2, ddy = src.HotSpotY - src.Height / 2;
        double dd = Math.Sqrt(ddx * ddx + ddy * ddy);
        if ((int)dd != 0)
        {
            double organg = Math.Atan2(-ddy, ddx);
            ddx = Math.Cos(organg + angle) * dd;
            ddy = -Math.Sin(organg + angle) * dd;
        }
        return new SpriteImage(w, h, w / 2 + (int)ddx, h / 2 + (int)ddy, rgba) { Blank = src.Blank };
    }

    /// <summary>The SHA-256 of a picture's RGB, row by row (the recording's: its pixels are the content's).</summary>
    public static string RgbSha(SpriteImage img)
    {
        var rgb = new byte[img.Width * img.Height * 3];
        for (int i = 0, o = 0; i < rgb.Length; i += 3, o += 4)
            (rgb[i], rgb[i + 1], rgb[i + 2]) = (img.Rgba[o], img.Rgba[o + 1], img.Rgba[o + 2]);
        return Convert.ToHexString(SHA256.HashData(rgb)).ToLowerInvariant();
    }
}
