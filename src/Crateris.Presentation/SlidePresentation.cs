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
// Present_GenerateSIS; src/uqm/fmv.c: Victory; src/uqm/gameinp.c:
// DoInput and FlushInput; src/libs/graphics/cmap.c: FadeScreen's time;
// src/libs/graphics/gfx_common.c: ScreenTransition's; src/libs/sound/
// sound.c: FadeMusic's), Copyright Paul Reiche, Fred Ford and Toys for
// Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2 or
// later.

using System.Security.Cryptography;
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
/// or its rotation) for the others.
/// </summary>
public sealed record SlideCall(long Time, string Name, object[] Args)
{
    public string Sheet { get; init; } = "";
    public SpriteImage? Picture { get; init; }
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
}

/// <summary>
/// UQM's slide show player, as Victory runs it for the ending: its fade
/// to black, slides.ending (which CALLs the others) and its last fade.
/// The code is intro.c's, step by step, on a clock of UQM's ticks that
/// moves only where UQM's sleeps (each wait's polls ONE_SECOND / 84
/// apart, a fade's end, the music's fade after each show, the text's
/// transitions); <see cref="Advance"/> runs it up to a time, so the client
/// keeps it level with real time and the tests run it through. Keys
/// pressed (<see cref="Press"/>) reach the first of DoInput's passes at
/// or after their time; FlushInput, as each show starts and ends, forgets
/// those pressed by then. Every call is recorded (<see cref="Calls"/>) as
/// golden/presentation.c records UQM's; <see cref="SlideScreen"/> paints
/// them. The text's opcodes (FONT, TEXT, TFI's and TFO's words) are the
/// endgame plan's item 8's: here TFI and TFO keep only their transitions'
/// time, and the colour TC sets is kept for LINE.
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

    /// <param name="content">The slide shows, their pictures and the flagship's.</param>
    /// <param name="show">slides.ending's file (the resource index's value).</param>
    /// <param name="start">The clock's start, in ticks (above 0: UQM's 0 time-out is none).</param>
    public SlidePresentation(ISlideContent content, string show, long start = 0)
    {
        _content = content;
        Now = start;
        _run = Victory(show).GetEnumerator();
    }

    /// <summary>The clock, in UQM's ticks.</summary>
    public long Now { get; private set; }

    /// <summary>Whether Victory has returned.</summary>
    public bool Done { get; private set; }

    public List<SlideCall> Calls { get; } = new();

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
        public Rgb TextColor;
        public URect ClipR;
        public int MovieFrame = -1, MovieEndFrame, InterframeDelay;
    }

    private IEnumerable<int> ShowPresentationFile(string file)
    {
        var table = _content.Show(file);
        Call("load", file, table?.Count ?? -1);
        if (table == null || table.Count == 0)
            yield break;   // ShowSlidePresentation: no string table, no show
        var oldRect = _clip ?? FullScreen;
        var p = new Show { File = file, Table = table, StartTime = Now, LastSyncTime = Now };
        foreach (var s in DoInput(p))
            yield return s;
        foreach (var s in SleepUntil(Now + OneSecond + 1))   // FadeMusic (0, ONE_SECOND)
            yield return s;
        SetClip(oldRect);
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
                    p.Ani = arg;
                    p.AniFrames = _content.AniFrames(arg);
                    Call("ani", arg, p.AniFrames);
                    break;
                case "MUSIC":
                    Call("music", arg);   // the audio stage's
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
                case "TC":
                    if (SlideScan.Hex(arg, out uint clr))
                        p.TextColor = new Rgb((byte)(clr >> 16), (byte)(clr >> 8), (byte)clr);
                    break;
                case "TFI":
                case "TFO":
                    // The text's fade in or out (its words are item 8's): the transition's time, batched.
                    Unbatch(p);
                    Call(opcode == "TFI" ? "textin" : "textout");
                    Call("batch");
                    foreach (var s in ScreenTransition())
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
                // NOOP, the text's other opcodes (FONT, TBC, TFC, TVA, TE, TEXT: item 8's) and any other: nothing.
            }
        }
        p.Result = false;
    }

    /// <summary>gfx_common.c's ScreenTransition: sleeps of ONE_SECOND / 100 until ONE_SECOND * 31 / 60 has gone.</summary>
    private IEnumerable<int> ScreenTransition()
    {
        const long duration = OneSecond * 31 / 60;
        long start = Now;
        int amount = 0;
        while (amount < 255)
        {
            foreach (var s in Sleep(OneSecond / 100))
                yield return s;
            amount = (int)Math.Min(255, (Now - start) * 255 / duration);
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
    private static bool Space(char c) => c is ' ' or '\t' or '\n' or '\v' or '\f' or '\r';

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
    public static int Ints(string s, int count, int[] into, int from = 0)
    {
        int i = from;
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
            i = j;
        }
        return count;
    }

    /// <summary>"%x".</summary>
    public static bool Hex(string s, out uint value)
    {
        value = 0;
        int i = 0;
        while (i < s.Length && Space(s[i]))
            ++i;
        if (i + 1 < s.Length && s[i] == '0' && s[i + 1] is 'x' or 'X' && i + 2 < s.Length && Uri.IsHexDigit(s[i + 2]))
            i += 2;
        int start = i;
        while (i < s.Length && Uri.IsHexDigit(s[i]))
            value = value * 16 + (uint)Convert.ToInt32(s[i++].ToString(), 16);
        return i > start;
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
