// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/libs/graphics/gfxload.c
// _GetFontData, processFontChar; font.c TextRect, _text_blt, getCharFrame;
// boxint.c BoxIntersect; libs/strings/unicode.c getCharFromString;
// libs/graphics/sdl/canvas.c TFB_DrawCanvas_GetFontCharData),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;

namespace Crateris.Presentation;

/// <summary>Text alignment (TEXT_ALIGN in UQM): about the baseline's x.</summary>
public enum TextAlign { Left = 0, Center = 1, Right = 2 }

/// <summary>
/// One character of a UQM font (TFB_Char): its image as alpha values, row
/// by row, and where it sits: <see cref="HotSpotY"/> above the baseline,
/// <see cref="DispWidth"/> to the next character.
/// </summary>
public sealed record FontGlyph(int Char, int Width, int Height, int HotSpotX, int HotSpotY,
    int DispWidth, int DispHeight, byte[] Alpha);

/// <summary>A character as _text_blt draws it: the pen position on the baseline (the image goes at minus the hot spot).</summary>
public readonly record struct PlacedGlyph(FontGlyph Glyph, int X, int Y)
{
    /// <summary>The top left of the character's image.</summary>
    public int Left => X - Glyph.HotSpotX;
    public int Top => Y - Glyph.HotSpotY;
}

/// <summary>
/// Text laid out as UQM's font_DrawText does: TextRect's result (false for
/// nothing to draw), its rectangle and character count, and the characters
/// _text_blt draws.
/// </summary>
public sealed record TextLayout(bool Drawn, int X, int Y, int Width, int Height, int CharCount, IReadOnlyList<PlacedGlyph> Glyphs);

/// <summary>
/// A UQM font (a FONTRES resource: a folder of PNG images named by their
/// character number in hex, such as <c>base/fonts/starcon.fon/00041.png</c>),
/// read as <c>_GetFontData</c> reads it, and text laid out as UQM lays it out.
/// </summary>
public sealed class UqmFont
{
    /// <summary>MAX_DELTAS: font_DrawText lays out at most this many characters.</summary>
    public const int MaxDeltas = 100;

    private readonly Dictionary<int, FontGlyph> _glyphs;

    private UqmFont(Dictionary<int, FontGlyph> glyphs, int leading, int leadingWidth)
    {
        _glyphs = glyphs;
        Leading = leading;
        LeadingWidth = leadingWidth;
    }

    /// <summary>The line height: the tallest character's DispHeight, plus one.</summary>
    public int Leading { get; }

    /// <summary>The widest character's DispWidth.</summary>
    public int LeadingWidth { get; }

    /// <summary>The characters, by character number.</summary>
    public IReadOnlyDictionary<int, FontGlyph> Glyphs => _glyphs;

    /// <summary>Reads a FONTRES resource from the content package.</summary>
    public static UqmFont Load(ContentPackage package, string resourceId)
    {
        var entry = package.Resource(resourceId);
        if (entry.Type != "FONTRES")
            throw new ContentPackageException($"{resourceId} is {entry.Type}, not a font");
        string folder = entry.Value.TrimEnd('/') + "/";
        var files = package.Files.Where(f => f.StartsWith(folder, StringComparison.Ordinal)
                && f.Length > folder.Length && f.IndexOf('/', folder.Length) < 0)
            .Select(f => (Path: f, Name: f[folder.Length..]));
        var font = FromFiles(files.Select(f => (f.Name, (Func<byte[]>)(() => package.ReadFile(f.Path)))));
        if (font._glyphs.Count == 0)
            throw new ContentPackageException($"{resourceId} ({entry.Value}) has no characters");
        return font;
    }

    /// <summary>
    /// A font by its folder, as a slide show's FONT command loads it
    /// (filegfx.c's LoadFontFile: res_OpenResFile's directory, then
    /// _GetFontData): the files directly in it, as <see cref="FromFiles"/>
    /// reads them. Null, no font, when the folder has no file whose name
    /// has a '.' and doesn't start with one (LoadDirEntryTable's "."
    /// listing empty: _GetFontData's err), the package having no such
    /// folder or only folders in it. A path naming a file (not a zip) is no
    /// font here too, where UQM 0.8.0 tries it as a zip and then lists it
    /// as a folder it can't open (endgame item 8, reading (bj)); a zip
    /// would be mounted and give a font in UQM, none here (the content
    /// has no zip in it). A folder with such files and no characters among
    /// them is a font all the same, its Leading 1.
    /// </summary>
    public static UqmFont? LoadFolder(ContentPackage package, string folder) =>
        LoadFolder(package.Files, folder, package.ReadFile);

    /// <summary><see cref="LoadFolder(ContentPackage, string)"/> over a list of file paths and a way to read them.</summary>
    public static UqmFont? LoadFolder(IEnumerable<string> paths, string folder, Func<string, byte[]> read)
    {
        string prefix = folder.TrimEnd('/') + "/";
        var files = paths.Where(f => f.StartsWith(prefix, StringComparison.Ordinal)
            && f.IndexOf('/', prefix.Length) < 0).Select(f => (Path: f, Name: f[prefix.Length..])).ToList();
        if (prefix == "/" || !files.Any(f => Listed(f.Name)))
            return null;
        return FromFiles(files.Select(f => (f.Name, (Func<byte[]>)(() => read(f.Path)))));
    }

    // LoadDirEntryTable (contentDir, path, ".", match_MATCH_SUBSTRING): a name with a '.', not starting with one.
    private static bool Listed(string name) => name.Contains('.') && name[0] != '.';

    /// <summary>
    /// Builds a font from its files, as _GetFontData does: names with a '.'
    /// in them (not first), read as a character number by
    /// <c>sscanf (name, "%x.")</c>, which takes the hex digits a name starts
    /// with whatever follows them (fontgradient-000.png is character 0xF;
    /// above 0xFFFF, or no hex digit, is skipped); images that don't load or are
    /// empty are skipped. UQM's loader reads only PNG images, so the two
    /// XPM files in 0.8.0's credits font are skipped (PNG images of the same
    /// characters sit beside them). Where two images give one character
    /// (none do in 0.8.0's fonts; base/fonts' six fontgradient pictures do,
    /// as a folder no shipped script loads), the first is kept and the rest
    /// dropped, the Leading counting only the kept: UQM keeps the first in
    /// its listing's name order after qsort by character, which glibc's
    /// merge sort leaves in name order (tests/golden/fonts.json records
    /// base/fonts with UQM's own _GetFontData).
    /// </summary>
    public static UqmFont FromFiles(IEnumerable<(string Name, Func<byte[]> Read)> files)
    {
        var chars = new SortedDictionary<int, FontGlyph>();
        foreach (var (name, read) in files.Where(f => Listed(f.Name)).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            if (CharNumber(name) is not uint index || index > 0xffff || chars.ContainsKey((int)index))
                continue;
            byte[] data = read();
            if (!Png.IsPng(data))
                continue;
            Png image;
            try
            {
                image = Png.Decode(data);
            }
            catch (ContentPackageException)
            {
                continue;   // UQM skips a character whose image doesn't load
            }
            if (image.Width == 0 || image.Height == 0)
                continue;
            chars[(int)index] = Glyph((int)index, image);
        }
        int leading = 0, leadingWidth = 0;
        foreach (var g in chars.Values)
        {
            leading = Math.Max(leading, g.DispHeight);
            leadingWidth = Math.Max(leadingWidth, g.DispWidth);
        }
        return new UqmFont(new Dictionary<int, FontGlyph>(chars), leading + 1, leadingWidth);
    }

    // sscanf (name, "%x.", &index) == 1: glibc's %x (SlideScan.Hex: the C locale's blanks, an optional sign and
    // 0x, the hex digits a name starts with, whatever follows them, the '.' not matching only ending the scan;
    // strtoul's unsigned long, 64 bits on the LP64 builds UQM and the recorders run, saturating past them and
    // negated by a minus, then kept to the unsigned int's 32: 100000041.png is character 0x41. Windows' 32-bit
    // long would saturate at 32 bits.)
    private static uint? CharNumber(string name) => SlideScan.Hex(name, out uint value) ? value : null;

    // processFontChar, with the alpha as TFB_DrawCanvas_GetFontCharData makes it:
    // the alpha channel, or without one the intensity (2 R + 4 G + B) / 7.
    private static FontGlyph Glyph(int index, Png image)
    {
        var alpha = new byte[image.Width * image.Height];
        for (int y = 0; y < image.Height; ++y)
        {
            for (int x = 0; x < image.Width; ++x)
            {
                var (r, g, b, a) = image.GetRgba(x, y);
                alpha[y * image.Width + x] = image.HasAlpha ? a : (byte)((r * 2 + g * 4 + b) / 7);
            }
        }
        int tune = image.Height == 8 ? -1 : image.Height == 9 ? -2 : image.Height > 9 ? -3 : 0;
        return new FontGlyph(index, image.Width, image.Height, 0, image.Height + tune,
            image.Width + 1, image.Height + 1, alpha);
    }

    /// <summary>getCharFrame: the character, or null if the font hasn't got it.</summary>
    public FontGlyph? Glyph(int ch) => _glyphs.GetValueOrDefault(ch);

    /// <summary>Lays out text at a baseline as font_DrawText does (TextRect, then _text_blt).</summary>
    public TextLayout Layout(string text, int baselineX, int baselineY, TextAlign align = TextAlign.Left) =>
        Layout(Encoding.UTF8.GetBytes(text), baselineX, baselineY, align);

    /// <summary>Lays out UTF-8 bytes (up to a NUL) as font_DrawText does.</summary>
    public TextLayout Layout(ReadOnlySpan<byte> utf8, int baselineX, int baselineY, TextAlign align = TextAlign.Left)
    {
        // TextRect, with font_DrawText's CharCount of ~0 cut to MAX_DELTAS.
        int charCount = MaxDeltas, numChars = MaxDeltas;
        int topY = 0, botY = 0, width = 0, lastDelta = -1;
        int pos = 0;
        int next = NextChar(utf8, ref pos);
        if (next == 0)
            numChars = 0;
        while (numChars-- > 0)
        {
            int lastWidth = width;
            int ch = next;
            if (numChars > 0)
            {
                next = NextChar(utf8, ref pos);
                if (next == 0)
                {
                    charCount -= numChars;
                    numChars = 0;
                }
            }
            if (Glyph(ch) is { DispWidth: > 0 } g)
            {
                int y = -g.HotSpotY;
                if (y < topY)
                    topY = y;
                y += g.DispHeight;
                if (y > botY)
                    botY = y;
                width += g.DispWidth;
            }
            lastDelta = (byte)(width - lastWidth);
        }
        int height = botY - topY;
        if (width <= 0 || height <= 0)
            return new TextLayout(false, baselineX, baselineY, 0, 0, charCount, Array.Empty<PlacedGlyph>());
        if (lastDelta > 0)
            --width;   // subtract off default character spacing
        int x = align switch { TextAlign.Left => 0, TextAlign.Center => -(width >> 1), _ => -width } + baselineX;
        int top = topY + baselineY;

        // _text_blt: each character whose box meets the rectangle.
        var placed = new List<PlacedGlyph>();
        int originX = x;
        pos = 0;
        numChars = charCount;
        next = NextChar(utf8, ref pos);
        if (next == 0)
            numChars = 0;
        while (numChars-- > 0)
        {
            int ch = next;
            if (numChars > 0)
            {
                next = NextChar(utf8, ref pos);
                if (next == 0)
                    numChars = 0;
            }
            if (Glyph(ch) is { DispWidth: > 0 } g)
            {
                if (Overlap(originX - g.HotSpotX, baselineY - g.HotSpotY, g.DispWidth, g.DispHeight, x, top, width, height))
                    placed.Add(new PlacedGlyph(g, originX, baselineY));
                originX += g.DispWidth;
            }
        }
        return new TextLayout(true, x, top, width, height, charCount, placed);
    }

    /// <summary>
    /// TextRect for the first <paramref name="charCount"/> characters of
    /// the text (up to a NUL), without a delta array: the count cut to
    /// MAX_DELTAS and to the text's end, as TextRect leaves TEXT.CharCount,
    /// and the width (0 if nothing would be drawn).
    /// </summary>
    public (int Width, int CharCount) TextRect(ReadOnlySpan<byte> utf8, int charCount)
    {
        if (charCount == 0)
            return (0, 0);
        int numChars = Math.Min(charCount, MaxDeltas);
        charCount = numChars;
        int topY = 0, botY = 0, width = 0, lastDelta = 0;
        int pos = 0, next = 0;
        if (numChars > 0)
        {
            next = NextChar(utf8, ref pos);
            if (next == 0)
                numChars = 0;
        }
        while (numChars-- > 0)
        {
            int lastWidth = width, ch = next;
            if (numChars > 0)
            {
                next = NextChar(utf8, ref pos);
                if (next == 0)
                {
                    charCount -= numChars;
                    numChars = 0;
                }
            }
            if (Glyph(ch) is { DispWidth: > 0 } g)
            {
                int y = -g.HotSpotY;
                if (y < topY)
                    topY = y;
                y += g.DispHeight;
                if (y > botY)
                    botY = y;
                width += g.DispWidth;
            }
            lastDelta = (byte)(width - lastWidth);
        }
        if (width <= 0 || botY - topY <= 0)
            return (0, charCount);
        return (lastDelta > 0 ? width - 1 : width, charCount);
    }

    /// <summary>
    /// TextRect with a delta array (as DrawSaveNameString calls it): every
    /// character up to the text's end (no MAX_DELTAS cut with the array
    /// given), the count of them (TEXT.CharCount as TextRect leaves it),
    /// each one's advance (its DispWidth, 0 for a character the font
    /// hasn't; the last one less the spacing after it), the width, the
    /// rectangle's top and height from the baseline, and whether there's
    /// anything to draw (TextRect's result: false, the rectangle empty).
    /// </summary>
    public (bool Drawn, int Width, int Top, int Height, int CharCount, byte[] Deltas) TextRectDeltas(string text)
    {
        var deltas = new List<byte>();
        int topY = 0, botY = 0, width = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == 0)
                break;
            int lastWidth = width;
            if (Glyph(rune.Value) is { DispWidth: > 0 } g)
            {
                int y = -g.HotSpotY;
                if (y < topY)
                    topY = y;
                y += g.DispHeight;
                if (y > botY)
                    botY = y;
                width += g.DispWidth;
            }
            deltas.Add((byte)(width - lastWidth));
        }
        var d = deltas.ToArray();
        if (width <= 0 || botY - topY <= 0)
            return (false, 0, 0, 0, d.Length, d);
        if (d[^1] > 0)
        {   // subtract off default character spacing
            --d[^1];
            --width;
        }
        return (true, width, topY, botY - topY, d.Length, d);
    }

    /// <summary>The width TextRect gives the text (0 for nothing drawn).</summary>
    public int Width(string text) => Layout(text, 0, 0).Width;

    // BoxIntersect's test: whether the two boxes share any pixel.
    private static bool Overlap(int x1, int y1, int w1, int h1, int x2, int y2, int w2, int h2)
    {
        int dx = x1 - x2, w = w1, delta = w2 - dx;
        if (delta <= w)
            w = delta;
        if (dx < 0)
            w += dx;
        if (w <= 0)
            return false;
        int dy = y1 - y2, h = h1;
        delta = h2 - dy;
        if (delta <= h)
            h = delta;
        if (dy < 0)
            h += dy;
        return h > 0;
    }

    // getCharFromString: one character of UTF-8, or 0 at the end or for a bad
    // sequence (which then ends the text, since 0 is the end to its callers).
    /// <summary>getCharFromString: the character at a byte position (0 at the end), the position moved past it.</summary>
    public static int NextChar(ReadOnlySpan<byte> s, ref int pos)
    {
        byte b = At(s, pos);
        if (b < 0x80)
        {
            if (pos < s.Length)
                pos++;
            return b;
        }
        int need, result, min;
        if ((b & 0xe0) == 0xc0) { need = 1; result = b & 0x1f; min = 0x80; }
        else if ((b & 0xf0) == 0xe0) { need = 2; result = b & 0x0f; min = 0x800; }
        else if ((b & 0xf8) == 0xf0) { need = 3; result = b & 0x07; min = 0x10000; }
        else
        {
            Resync(s, ref pos);
            return 0;
        }
        pos++;
        for (int k = 0; k < need; ++k)
        {
            if ((At(s, pos) & 0xc0) != 0x80)
            {
                Resync(s, ref pos);
                return 0;
            }
            result = (result << 6) | (At(s, pos) & 0x3f);
            pos++;
        }
        if (result < min)
        {
            Resync(s, ref pos);
            return 0;
        }
        return result;
    }

    // The byte at i, or the terminating NUL past the end.
    private static byte At(ReadOnlySpan<byte> s, int i) => i < s.Length ? s[i] : (byte)0;

    private static void Resync(ReadOnlySpan<byte> s, ref int pos)
    {
        while (pos < s.Length && (s[pos] & 0xc0) == 0x80)
            pos++;
    }
}
