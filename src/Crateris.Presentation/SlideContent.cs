// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Follows The Ur-Quan Masters 0.8.0 (src/libs/strings/sfileins.c:
// LoadStringTableFile; src/libs/graphics/filegfx.c and gfxload.c:
// LoadGraphicFile, _GetCelData, LoadFontFile; src/uqm/setup.c:
// colortable.main set at start), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using Crateris.Core.Content;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// The slide shows' content from the package: string tables and ANI
/// files by path (a frame whose image doesn't load is dropped, as
/// _GetCelData drops it), each ANI frame decoded when first drawn (the
/// ending's second show has 239), fonts by folder, and the flagship's
/// picture from its slots, its pieces in colortable.main's colour maps.
/// </summary>
public sealed class SlideContent : ISlideContent
{
    /// <summary>The ending's slide show resource.</summary>
    public const string EndingResource = "slides.ending";

    /// <summary>The intro's slide show resource (the endgame plan's item 9).</summary>
    public const string IntroResource = "slides.intro";

    private readonly ContentPackage _package;
    private readonly AnimationSheets _sheets;
    private readonly ModulesState? _flagship;
    private readonly Dictionary<string, IReadOnlyList<AnimationFrame>> _anis = new();
    private readonly Dictionary<(string, int), SpriteImage> _frames = new();
    private readonly Dictionary<string, UqmFont?> _fonts = new();

    /// <param name="flagship">The flagship DRAW SIS draws: the host's as the victory sent it; null for the intro, which
    /// draws none (every slot empty, should a script draw it).</param>
    public SlideContent(ContentPackage package, AnimationSheets sheets, ModulesState? flagship)
    {
        _package = package;
        _sheets = sheets;
        _flagship = flagship;
    }

    /// <summary>slides.ending's file.</summary>
    public string EndingFile => _package.Resource(EndingResource).Value;

    /// <summary>slides.intro's file.</summary>
    public string IntroFile => _package.Resource(IntroResource).Value;

    public StringTable? Show(string path) => _package.HasFile(path) ? StringTable.Parse(_package.ReadFile(path)) : null;

    private IReadOnlyList<AnimationFrame> Ani(string path)
    {
        if (!_anis.TryGetValue(path, out var frames))
            _anis[path] = frames = _package.HasFile(path)
                ? Animation.LoadFile(_package, path).Where(f => _package.HasFile(f.Path)).ToList()
                : Array.Empty<AnimationFrame>();
        return frames;
    }

    public int AniFrames(string path) => Ani(path).Count;

    public SpriteImage AniFrame(string path, int index)
    {
        if (!_frames.TryGetValue((path, index), out var img))
        {
            var frame = Ani(path)[index];
            var sheet = SpriteSheet.Of(new[] { (frame, Png.Decode(_package.ReadFile(frame.Path))) });
            _frames[(path, index)] = img = sheet.Render(0, new ColorMaps());
        }
        return img;
    }

    /// <summary>A FONT command's font by its folder, each loaded once (null: no font, <see cref="UqmFont.LoadFolder"/>); two loads of one folder share it, the player telling them apart.</summary>
    public UqmFont? Font(string path)
    {
        if (!_fonts.TryGetValue(path, out var font))
            _fonts[path] = font = UqmFont.LoadFolder(_package, path);
        return font;
    }

    public SisPicture Flagship()
    {
        var maps = new ColorMaps();
        maps.Set(BinaryTable.Load(_package, "colortable.main")[0]);
        return SisPicture.Compose(SpriteSheet.Load(_sheets, SisPicture.SkeletonSheet),
            SpriteSheet.Load(_sheets, SisPicture.ModulesSheet), maps, Slots(_flagship?.Drives, ShipModules.DriveSlotCount,
                ShipModules.EmptyDrive), Slots(_flagship?.Jets, ShipModules.JetSlotCount, ShipModules.EmptyJet),
            Slots(_flagship?.Modules, ShipModules.ModuleSlotCount, ShipModules.EmptyModule));
    }

    private static byte[] Slots(byte[]? slots, int count, byte empty)
    {
        var s = Enumerable.Repeat(empty, count).ToArray();
        if (slots != null)
            Array.Copy(slots, s, Math.Min(count, slots.Length));
        return s;
    }
}
