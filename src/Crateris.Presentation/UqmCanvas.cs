// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/libs/graphics: the contexts'
// clip rectangles and colours, the drawing primitives; src/uqm/setup.c
// InitContexts, border.c InitSISContexts), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors, under
// the GNU GPL 2 or later.

using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>What one of UQM's drawing calls is.</summary>
public enum UqmDrawKind
{
    /// <summary>DrawStamp: <see cref="UqmDraw.Sheet"/>'s frame, its hot spot at (X, Y).</summary>
    Stamp,

    /// <summary>DrawFilledStamp: the frame's shape in the colour.</summary>
    FilledStamp,

    /// <summary>DrawFilledRectangle.</summary>
    Rect,

    /// <summary>DrawRectangle: its one-pixel outline.</summary>
    Outline,

    /// <summary>DrawPoint.</summary>
    Point,

    /// <summary>ClearDrawable: the context's clip rectangle in its background colour.</summary>
    Clear,

    /// <summary>font_DrawText: <see cref="UqmDraw.Text"/> in <see cref="UqmDraw.Font"/> from its baseline, in the colour or the font effect's frame.</summary>
    Text,

    /// <summary>DrawLine: from (X, Y) to (<see cref="UqmDraw.Width"/>, <see cref="UqmDraw.Height"/>), both ends drawn (line_prim).</summary>
    Line,

    /// <summary>
    /// SaveContextFrame (util.c): the screen's rectangle (X, Y, Width,
    /// Height) kept as it stands, to be put back by a <see cref="Restore"/>.
    /// </summary>
    Save,

    /// <summary>
    /// DrawStamp of a kept rectangle: the one last kept (and not put back
    /// yet) drawn at (X, Y), its size Width by Height, within the clip
    /// rectangle.
    /// </summary>
    Restore,

    /// <summary>
    /// DrawOval (planets/oval.c): the oval in the rectangle (X, Y, Width,
    /// Height), <see cref="UqmDraw.Count"/> points left out between those
    /// drawn, only its quarters <see cref="UqmDraw.Frame"/> (bits, as
    /// <see cref="Ovals.VisibleQuarters"/> found them where it was drawn).
    /// </summary>
    Oval,

    /// <summary>DrawFilledOval: the oval in the rectangle (X, Y, Width, Height), filled.</summary>
    FilledOval,

    /// <summary>
    /// LoadIntoExtraScreen: the screen's rectangle (X, Y, Width, Height)
    /// copied to the extra screen, there, not clipped.
    /// </summary>
    KeepExtra,

    /// <summary>
    /// DrawFromExtraScreen (scan.c's RepairBackRect): the extra screen's
    /// rectangle (X, Y, Width, Height) copied back to the screen, not clipped.
    /// </summary>
    FromExtra,

    /// <summary>
    /// CopyContextRect for a flash (flash.c's Flash_grabOriginal): the
    /// screen's rectangle (X, Y, Width, Height) kept for the
    /// <see cref="Flash"/>es of that same rectangle, several at once.
    /// </summary>
    KeepFlash,

    /// <summary>
    /// A flash's rectangle drawn (flash.c's Flash_drawFrame): what was kept
    /// of it, its colours multiplied by <see cref="UqmDraw.Count"/> over 256
    /// (DRAW_ADDITIVE on black, each at most 255); by <see cref="UqmFlash.Whole"/>
    /// (DRAW_FACTOR_1) as it was.
    /// </summary>
    Flash,
}

/// <summary>
/// One of UQM's drawing calls in the screen's pixels (320 by 240): the
/// shape of golden/screens.c's recording. A stamp's frame is its index in
/// the sheet (a GFXRES resource); text names its font (starcon, tiny,
/// micro), its alignment, how many characters (-1 all) and its effect
/// (a frame of graphics.fontgradient the characters take their colours
/// from, or -1; <see cref="EffectSheet"/> the sheet that frame is of when
/// it isn't graphics.fontgradient: the lander's font effect for the lander
/// report). <see cref="Clip"/> is the context's clip rectangle, in the
/// screen's pixels: UQM draws only inside it. <see cref="Scale"/> is a
/// stamp's graphic scale (SetGraphicScale: 256 its own size; 0 unset, the
/// same), as a battle's smooth zoom draws; <see cref="Bilinear"/> scales
/// it as TFB_SCALE_BILINEAR does (a slide's DRAW by index), not nearest.
/// </summary>
public readonly record struct UqmDraw(UqmDrawKind Kind, int X, int Y, int Width = 0, int Height = 0, Rgb Color = default,
    string Sheet = "", int Frame = 0, string Font = "", TextAlign Align = TextAlign.Left, int Count = -1, string Text = "",
    int Effect = -1, URect Clip = default, string EffectSheet = "", int Scale = 0, bool Bilinear = false);

/// <summary>UQM's RECT.</summary>
public struct URect : IEquatable<URect>
{
    public int X, Y, W, H;

    public URect(int x, int y, int w, int h) => (X, Y, W, H) = (x, y, w, h);

    public readonly bool Equals(URect o) => X == o.X && Y == o.Y && W == o.W && H == o.H;

    public override readonly bool Equals(object? o) => o is URect r && Equals(r);

    public override readonly int GetHashCode() => HashCode.Combine(X, Y, W, H);

    public override readonly string ToString() => $"({X}, {Y}, {W}, {H})";
}

/// <summary>
/// UQM's drawing contexts and primitives, recording each call in the
/// screen's coordinates (a context's clip rectangle's corner added) as
/// golden/screens.c records UQM's: what the starbase's screens are ported
/// onto, so they read as UQM's code does. The contexts are setup.c's and
/// border.c's: the screen, the status area, the SIS window and the
/// off-screen one (clipped as each use sets it), and globdata.c's radar.
/// </summary>
public sealed class UqmCanvas
{
    public const int ScreenWidth = 320, ScreenHeight = 240;
    public const int SafeX = 0, SafeY = 0;
    public const int StatusWidth = 64, StatusHeight = ScreenHeight - SafeY * 2;
    public const int SpaceWidth = ScreenWidth - StatusWidth - SafeX * 2, SpaceHeight = ScreenHeight - SafeY * 2;
    public const int SisOrgX = 7 + SafeX, SisOrgY = 10 + SafeY;
    public const int SisScreenWidth = SpaceWidth - 14, SisScreenHeight = SpaceHeight - 13;
    public const int RadarX = 4 + (ScreenWidth - StatusWidth - SafeX), RadarWidth = StatusWidth - 8, RadarHeight = 53;
    public const int RadarY = SisOrgY + SisScreenHeight - RadarHeight;

    public sealed class Context
    {
        public URect? Clip;
        /// <summary>
        /// A clip rectangle within <see cref="Clip"/> that leaves the
        /// drawing's origin where it is (SetContextClipRect with
        /// SetContextOrigin taking the corner back, as shipstat.c's
        /// InitShipStatus does with a rectangle), in the screen's
        /// coordinates; null for none.
        /// </summary>
        public URect? Within;
        public Rgb Fg, Bg;
        public string Font = "";
        public int Effect = -1;
        public string EffectSheet = "";
    }

    public readonly Context Screen = new(), Status = new(), Space = new(), OffScreen = new();

    /// <summary>RadarContext (globdata.c's CreateRadar): the radar's box in the status area (stage 6b item 8).</summary>
    public readonly Context Radar = new();
    private Context _cur;
    private readonly Func<string, int> _frameCount;
    private readonly Func<string, int, URect> _frameRect;
    private readonly IReadOnlyDictionary<string, int> _leading;

    /// <param name="frameCount">A sheet's number of frames (SetAbsFrameIndex wraps at it).</param>
    /// <param name="frameRect">A frame's GetFrameRect: its corner minus the hot spot, and its size.</param>
    /// <param name="leading">Each font's leading, by name.</param>
    public UqmCanvas(Func<string, int> frameCount, Func<string, int, URect> frameRect, IReadOnlyDictionary<string, int> leading)
    {
        _frameCount = frameCount;
        _frameRect = frameRect;
        _leading = leading;
        _cur = Screen;
        Status.Clip = new URect(SpaceWidth + SafeX, SafeY, StatusWidth, StatusHeight);
        Space.Clip = new URect(SisOrgX, SisOrgY, SisScreenWidth, SisScreenHeight);
        Radar.Clip = new URect(RadarX, RadarY, RadarWidth, RadarHeight);
    }

    /// <summary>What was drawn, in order.</summary>
    public List<UqmDraw> Drawn { get; } = new();

    public Context SetContext(Context c)
    {
        var old = _cur;
        _cur = c;
        return old;
    }

    public Rgb SetForeground(Rgb c)
    {
        var old = _cur.Fg;
        _cur.Fg = c;
        return old;
    }

    public Rgb SetBackground(Rgb c)
    {
        var old = _cur.Bg;
        _cur.Bg = c;
        return old;
    }

    public string SetFont(string f)
    {
        var old = _cur.Font;
        _cur.Font = f;
        return old;
    }

    /// <summary>SetContextFontEffect: a frame of graphics.fontgradient, -1 none.</summary>
    public int SetFontEffect(int frame)
    {
        int old = _cur.Effect;
        _cur.Effect = frame;
        _cur.EffectSheet = "";
        return old;
    }

    /// <summary>SetContextFontEffect with a frame of another sheet (<paramref name="sheet"/>; "" graphics.fontgradient).</summary>
    public (int Frame, string Sheet) SetFontEffect(int frame, string sheet)
    {
        var old = (_cur.Effect, _cur.EffectSheet);
        _cur.Effect = frame;
        _cur.EffectSheet = sheet;
        return old;
    }

    public void SetClipRect(URect? r) => _cur.Clip = r;

    /// <summary>GetContextClipRect: the screen when not clipped.</summary>
    public URect ClipRect => _cur.Within ?? _cur.Clip ?? new URect(0, 0, ScreenWidth, ScreenHeight);

    public int Leading => _leading.GetValueOrDefault(_cur.Font);

    /// <summary>SetAbsFrameIndex: the index wrapped at the sheet's size.</summary>
    public int Frame(string sheet, int index) => (int)((uint)index % (uint)_frameCount(sheet));

    public int FrameCount(string sheet) => _frameCount(sheet);

    public URect FrameRect(string sheet, int index) => _frameRect(sheet, Frame(sheet, index));

    private int Ox => _cur.Clip?.X ?? 0;
    private int Oy => _cur.Clip?.Y ?? 0;

    public void FillRect(URect r) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Rect, Ox + r.X, Oy + r.Y, r.W, r.H, _cur.Fg, Clip: ClipRect));

    public void Outline(URect r) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Outline, Ox + r.X, Oy + r.Y, r.W, r.H, _cur.Fg, Clip: ClipRect));

    public void Point(int x, int y) => Drawn.Add(new UqmDraw(UqmDrawKind.Point, Ox + x, Oy + y, Color: _cur.Fg, Clip: ClipRect));

    /// <summary>ClearDrawable: the clip rectangle (<see cref="Context.Within"/>'s, if one is set) in the background colour.</summary>
    public void Clear()
    {
        var r = ClipRect;
        int x = _cur.Within is { } w ? w.X : Ox, y = _cur.Within is { } v ? v.Y : Oy;
        Drawn.Add(new UqmDraw(UqmDrawKind.Clear, x, y, r.W, r.H, _cur.Bg, Clip: r));
    }

    /// <summary>
    /// DrawOval (oval.c): the oval in the rectangle, <paramref name="offPixels"/>
    /// points left out between those drawn; its quarters that may show in the
    /// space window are found here, where it's drawn (oval.c takes the
    /// context's origin for the space window's corner).
    /// </summary>
    public void Oval(URect r, int offPixels) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Oval, Ox + r.X, Oy + r.Y, r.W, r.H, _cur.Fg, Count: offPixels,
            Frame: Ovals.VisibleQuarters(r), Clip: ClipRect));

    /// <summary>DrawFilledOval (oval.c).</summary>
    public void FilledOval(URect r) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.FilledOval, Ox + r.X, Oy + r.Y, r.W, r.H, _cur.Fg, Clip: ClipRect));

    /// <summary>LoadIntoExtraScreen: the screen's rectangle (in the screen's coordinates) kept in the extra screen.</summary>
    public void KeepExtra(URect screen) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.KeepExtra, screen.X, screen.Y, screen.W, screen.H,
            Clip: new URect(0, 0, ScreenWidth, ScreenHeight)));

    /// <summary>DrawFromExtraScreen: the extra screen's rectangle (in the screen's coordinates) put back on the screen.</summary>
    public void FromExtra(URect screen) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.FromExtra, screen.X, screen.Y, screen.W, screen.H,
            Clip: new URect(0, 0, ScreenWidth, ScreenHeight)));

    /// <summary>DrawLine: from (<paramref name="x1"/>, <paramref name="y1"/>) to (<paramref name="x2"/>, <paramref name="y2"/>), both ends drawn.</summary>
    public void Line(int x1, int y1, int x2, int y2) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Line, Ox + x1, Oy + y1, Ox + x2, Oy + y2, _cur.Fg, Clip: ClipRect));

    public void Stamp(string sheet, int frame, int x, int y) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Stamp, Ox + x, Oy + y, Sheet: sheet, Frame: Frame(sheet, frame), Clip: ClipRect));

    public void FilledStamp(string sheet, int frame, int x, int y) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.FilledStamp, Ox + x, Oy + y, Color: _cur.Fg, Sheet: sheet, Frame: Frame(sheet, frame),
            Clip: ClipRect));

    public void Text(int x, int y, TextAlign align, string text, int count = -1) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Text, Ox + x, Oy + y, Color: _cur.Fg, Font: _cur.Font, Align: align, Count: count,
            Text: text, Effect: _cur.Effect, Clip: ClipRect, EffectSheet: _cur.Effect >= 0 ? _cur.EffectSheet : ""));

    /// <summary>
    /// SaveContextFrame (util.c): the rectangle (in the context; null its
    /// clip rectangle) kept as the screen has it, for <see cref="Restore"/>.
    /// </summary>
    public URect SaveRect(URect? r)
    {
        var at = r is URect k ? new URect(Ox + k.X, Oy + k.Y, k.W, k.H) : ClipRect;
        Drawn.Add(new UqmDraw(UqmDrawKind.Save, at.X, at.Y, at.W, at.H, Clip: ClipRect));
        return at;
    }

    /// <summary>The rectangle last kept (<paramref name="kept"/>, as <see cref="SaveRect"/> gave it) put back where it was.</summary>
    public void Restore(URect kept) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Restore, kept.X, kept.Y, kept.W, kept.H, Clip: ClipRect));

    /// <summary>A flash's rectangle (in the context) kept as the screen has it (<see cref="UqmDrawKind.KeepFlash"/>).</summary>
    public void KeepFlash(URect r) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.KeepFlash, Ox + r.X, Oy + r.Y, r.W, r.H, Clip: ClipRect));

    /// <summary>A flash's rectangle, kept before, drawn at a strength (<see cref="UqmDrawKind.Flash"/>).</summary>
    public void Flash(URect r, int factor) =>
        Drawn.Add(new UqmDraw(UqmDrawKind.Flash, Ox + r.X, Oy + r.Y, r.W, r.H, Count: factor, Clip: ClipRect));

    /// <summary>DrawStarConBox (util.c).</summary>
    public void StarConBox(URect r, int border, Rgb topLeft, Rgb bottomRight, bool fill, Rgb interior)
    {
        if (border == 0)
            border = 2;
        else
        {
            SetForeground(topLeft);
            var l = new URect(r.X, r.Y, r.W, 1);
            FillRect(l);
            if (border == 2)
            {
                ++l.X;
                ++l.Y;
                l.W -= 2;
                FillRect(l);
            }
            l = new URect(r.X, r.Y, 1, r.H);
            FillRect(l);
            if (border == 2)
            {
                ++l.X;
                ++l.Y;
                l.H -= 2;
                FillRect(l);
            }
            SetForeground(bottomRight);
            l.X = r.X + r.W - 1;
            l.Y = r.Y + 1;
            l.H = r.H - 1;
            FillRect(l);
            if (border == 2)
            {
                --l.X;
                ++l.Y;
                l.H -= 2;
                FillRect(l);
            }
            l.X = r.X;
            l.W = r.W;
            l.Y = r.Y + r.H - 1;
            l.H = 1;
            FillRect(l);
            if (border == 2)
            {
                ++l.X;
                --l.Y;
                l.W -= 2;
                FillRect(l);
            }
        }
        if (fill)
        {
            SetForeground(interior);
            FillRect(new URect(r.X + border, r.Y + border, r.W - (border << 1), r.H - (border << 1)));
        }
    }
}
