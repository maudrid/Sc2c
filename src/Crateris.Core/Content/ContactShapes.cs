// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0: the colour keys process_image
// (src/libs/graphics/gfxload.c) sets, and the pixels TFB_DrawCanvas_Intersect
// (src/libs/graphics/sdl/canvas.c) counts as touching, Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Uqm;

namespace Crateris.Core.Content;

/// <summary>
/// The shapes UQM tests for contact, from the content package: the
/// flagship's frames in a system and in hyperspace, the worlds' frames, the
/// orbit background (the starbase and the Sa-Matra), the hyperspace stars,
/// and the one-pixel frame UQM tests a new contact with (the last frame of
/// graphics.stars in a system, of graphics.ambient in hyperspace:
/// DecFrameIndex (stars_in_space)).
/// </summary>
public sealed class ContactShapes
{
    private ContactShapes(IReadOnlyDictionary<string, IReadOnlyList<IntersectFrame>> sheets)
    {
        Sheets = sheets;
        IpFlagship = sheets["graphics.flagship"];
        Worlds = sheets["graphics.planets"];
        Junk = sheets["graphics.orbitbackground"];
        IpPoint = sheets["graphics.stars"][^1];
        HyperFlagship = sheets["ship.flagship.graphics.hyperspace"];
        HyperStars = sheets["graphics.hyperstars"];
        QuasiStars = sheets["graphics.quasispace"];
        HyperPoint = sheets["graphics.ambient"][^1];
        Lander = sheets["graphics.lander"];
        MiscData = sheets["graphics.miscdata"];
        Canister = sheets["graphics.lifecan"];
        Quake = sheets["graphics.quake"];
        Lightning = sheets["graphics.lightning"];
        Lava = sheets["graphics.lavaspot"];
        Moonbase = sheets["graphics.moonbase"];
        EnergySheets = EnergyResources.ToDictionary(r => r.Key, r => sheets[r.Value]);
        Life = Enumerable.Range(0, LifeSheets).Select(n => sheets[$"graphics.life.{n}"]).ToArray();
    }

    /// <summary>The creature sheets: graphics.life.0 to 25 (load_life_form), one a kind.</summary>
    public const int LifeSheets = 26;

    /// <summary>
    /// The story worlds' energy nodes' sheets (their generators'
    /// PlanetSideFrame[1]), by the surface's sheet: the Lunar base, and
    /// stage 3c's (item 5).
    /// </summary>
    public static readonly IReadOnlyDictionary<Planetside.SurfaceSheet, string> EnergyResources =
        new Dictionary<Planetside.SurfaceSheet, string>
        {
            [Planetside.SurfaceSheet.Moonbase] = "graphics.moonbase",
            [Planetside.SurfaceSheet.Fwiffo] = "graphics.fwiffo",
            [Planetside.SurfaceSheet.Ruins] = "graphics.ruins",
            [Planetside.SurfaceSheet.Maidens] = "graphics.maidens",
            [Planetside.SurfaceSheet.UmgahCaster] = "graphics.umgahcaster",
            [Planetside.SurfaceSheet.BurvixCaster] = "graphics.burvixcaster",
            [Planetside.SurfaceSheet.UtwigBomb] = "graphics.utwigbomb",
            [Planetside.SurfaceSheet.TaaloDevice] = "graphics.taalodevice",
            [Planetside.SurfaceSheet.AquaHelix] = "graphics.aquahelix",
            [Planetside.SurfaceSheet.SunDevice] = "graphics.sundevice",
            [Planetside.SurfaceSheet.EggCase] = "graphics.eggcase",
            [Planetside.SurfaceSheet.SyreenVault] = "graphics.syreenvault",
            [Planetside.SurfaceSheet.UrquanWreck] = "graphics.urquanwreck",
        };

    /// <summary>The resources the shapes come from.</summary>
    public static readonly IReadOnlyList<string> Resources = new[]
    {
        "graphics.flagship", "graphics.planets", "graphics.orbitbackground", "graphics.stars",
        "ship.flagship.graphics.hyperspace", "graphics.hyperstars", "graphics.quasispace", "graphics.ambient",
        "graphics.lander", "graphics.miscdata", "graphics.lifecan",
        "graphics.quake", "graphics.lightning", "graphics.lavaspot",
    }.Concat(EnergyResources.Values).Concat(Enumerable.Range(0, LifeSheets).Select(n => $"graphics.life.{n}")).ToArray();

    /// <summary>Every sheet's frames, by resource id.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<IntersectFrame>> Sheets { get; }

    public IReadOnlyList<IntersectFrame> IpFlagship { get; }
    public IReadOnlyList<IntersectFrame> Worlds { get; }
    public IReadOnlyList<IntersectFrame> Junk { get; }
    public IntersectFrame IpPoint { get; }
    public IReadOnlyList<IntersectFrame> HyperFlagship { get; }
    public IReadOnlyList<IntersectFrame> HyperStars { get; }

    /// <summary>
    /// QuasiSpace's stars and its portal (graphics.quasispace, hyper.c's
    /// hyperstars[2], stage 3c item 9): its stars by the hyperspace stars'
    /// numbering, the portal by ARILOU_SPACE_COUNTER &gt;&gt; 1.
    /// </summary>
    public IReadOnlyList<IntersectFrame> QuasiStars { get; }

    /// <summary>The hyperspace stars' sheet, or QuasiSpace's.</summary>
    public IReadOnlyList<IntersectFrame> Stars(bool quasiSpace) => quasiSpace ? QuasiStars : HyperStars;
    public IntersectFrame HyperPoint { get; }

    /// <summary>The lander's sheet (LanderFrame[0]): its 16 facings, then its shots' 16.</summary>
    public IReadOnlyList<IntersectFrame> Lander { get; }

    /// <summary>The scan dots and the nodes on the surface (MiscDataFrame).</summary>
    public IReadOnlyList<IntersectFrame> MiscData { get; }

    /// <summary>A canned creature (graphics.lifecan, PlanetSideFrame[0]).</summary>
    public IReadOnlyList<IntersectFrame> Canister { get; }

    /// <summary>The hazards' sheets: an earthquake (LanderFrame[1]), lightning ([2]) and a lava spot ([3]).</summary>
    public IReadOnlyList<IntersectFrame> Quake { get; }

    /// <inheritdoc cref="Quake"/>
    public IReadOnlyList<IntersectFrame> Lightning { get; }

    /// <inheritdoc cref="Quake"/>
    public IReadOnlyList<IntersectFrame> Lava { get; }

    /// <summary>The Lunar base, Luna's energy node (graphics.moonbase, the Sol generator's PlanetSideFrame[1]).</summary>
    public IReadOnlyList<IntersectFrame> Moonbase { get; }

    /// <summary>Every story world's energy node sheet, the Lunar base's among them, by the surface's sheet (<see cref="EnergyResources"/>).</summary>
    public IReadOnlyDictionary<Planetside.SurfaceSheet, IReadOnlyList<IntersectFrame>> EnergySheets { get; }

    /// <summary>graphics.lightning's last frames, the strike on the ground, which UQM never shows: lightning shows one of the others at random (lightning_process).</summary>
    public const int LightningStrikeFrames = 7;

    /// <summary>Each kind of creature's sheet, by kind.</summary>
    public IReadOnlyList<IReadOnlyList<IntersectFrame>> Life { get; }

    /// <summary>The frames of MiscDataFrame the mineral nodes on the surface are drawn and touched with: from NUM_SCANDOT_TRANSITIONS * 2, five a category.</summary>
    public const int FirstMineralFrame = 4 * 2, MineralFramesPerCategory = 5;

    /// <summary>Reads the shapes; anything wrong with them is a <see cref="ContentPackageException"/>.</summary>
    public static ContactShapes Load(ContentPackage package) => Load(new AnimationSheets(package));

    /// <summary>
    /// Reads the shapes from sheets decoded once for everything that uses
    /// them. Every frame UQM can test for contact must have a known mask:
    /// the flagship's 16 facings in a system and in hyperspace, every
    /// world image, the starbase and the Sa-Matra, the hyperspace stars of
    /// every size and colour, and the one-pixel frames. Anything wrong is
    /// a <see cref="ContentPackageException"/>, found here rather than in
    /// the middle of a game.
    /// </summary>
    public static ContactShapes Load(AnimationSheets decoded)
    {
        ContactShapes shapes;
        try
        {
            var sheets = new Dictionary<string, IReadOnlyList<IntersectFrame>>();
            foreach (string id in Resources)
            {
                var frames = decoded[id].Select(f => Frame(f.Frame, f.Image)).ToList();
                if (frames.Count == 0)
                    throw new ContentPackageException($"{id} has no images");
                sheets[id] = frames;
            }
            shapes = new ContactShapes(sheets);
        }
        catch (Exception e) when (e is not ContentPackageException)
        {
            throw new ContentPackageException($"the sprites' shapes couldn't be read: {e.Message}", e);
        }
        void Need(string what, IReadOnlyList<IntersectFrame> frames, int count, params int[] only)
        {
            if (frames.Count < Math.Max(count, only.Length == 0 ? 0 : only.Max() + 1))
                throw new ContentPackageException($"{what} has {frames.Count} frames; contact needs more");
            // Every kind of image the loader makes has a shape (Frame), so
            // this only guards against one that hasn't.
            foreach (int i in only.Length > 0 ? only : Enumerable.Range(0, count))
                if (frames[i].Mask is null)
                    throw new ContentPackageException($"{what} frame {i} is tested for contact, but its shape can't be read");
        }
        Need("graphics.flagship", shapes.IpFlagship, Uqm.UqmMath.Facings);
        Need("graphics.planets", shapes.Worlds, Systems.WorldImages.WorldFrames);
        Need("graphics.orbitbackground", shapes.Junk, 0, Systems.WorldImages.StarbaseFrame, Systems.WorldImages.SaMatraFrame);
        Need("ship.flagship.graphics.hyperspace", shapes.HyperFlagship, Uqm.UqmMath.Facings);
        // The stars, then the portal's five sizes (SeedUniverse's 18 + (counter >> 1), its counters to 9 and 10).
        Need("graphics.hyperstars", shapes.HyperStars, Enum.GetValues<Data.StarSize>().Length * Data.Star.StarColors + 5);
        // QuasiSpace's: its portal's five sizes (counter >> 1), its stars (dwarfs, white and yellow).
        Need("graphics.quasispace", shapes.QuasiStars, Data.Star.StarColors);
        Need("graphics.stars", new[] { shapes.IpPoint }, 1);
        Need("graphics.ambient", new[] { shapes.HyperPoint }, 1);
        Need("graphics.lander", shapes.Lander, 2 * Uqm.UqmMath.Facings);
        Need("graphics.miscdata", shapes.MiscData, 0, Enumerable.Range(FirstMineralFrame,
            Data.PlanetTypes.ElementCategoryNames.Count * MineralFramesPerCategory).ToArray());
        // A creature or canister shows any of its sheet's frames.
        Need("graphics.lifecan", shapes.Canister, Math.Max(1, shapes.Canister.Count));
        for (int n = 0; n < LifeSheets; ++n)
            Need($"graphics.life.{n}", shapes.Life[n], Math.Max(1, shapes.Life[n].Count));
        // Quakes and lava spots show every frame; lightning, the last seven
        // aside, one at random, and touches nothing.
        Need("graphics.quake", shapes.Quake, shapes.Quake.Count);
        Need("graphics.lavaspot", shapes.Lava, shapes.Lava.Count);
        // An energy node shows every frame of its sheet.
        foreach (var (sheet, resource) in EnergyResources)
            Need(resource, shapes.EnergySheets[sheet], shapes.EnergySheets[sheet].Count);
        if (shapes.Lightning.Count <= LightningStrikeFrames)
            throw new ContentPackageException($"graphics.lightning has {shapes.Lightning.Count} frames; lightning needs more than {LightningStrikeFrames}");
        return shapes;
    }

    /// <summary>
    /// A frame's mask. The colour key is the one process_image sets
    /// (<see cref="ProcessImage.ColorKey"/>); TFB_DrawCanvas_Intersect then
    /// counts a pixel as touching if it isn't fully transparent (with an
    /// alpha channel) or isn't the colour key (0 when there's none). A
    /// true colour image without alpha (the planets in a battle) is first
    /// converted to the screen's format (TFB_DrawImage_New), 32 bits
    /// without alpha, which keeps each pixel's colour and the key's: a
    /// pixel touches if its colour isn't the key's, black when there's
    /// none. The intersection compares all 32 bits, so this rests on the
    /// unused byte being 0: SDL 1.2's blit writes 0 there, keyed or not, and
    /// SDL_ConvertSurface remaps the key with SDL_MapRGB, which leaves it 0;
    /// newer SDL 2 converts the key with the same blit as the pixels, so only
    /// an unkeyed frame needs it. The screens are 32 bits
    /// without alpha with SDL 1.2 or 2 (pure.c, opengl.c, sdl2_pure.c). Null (unknown) only for an image of another kind, which UQM's
    /// content doesn't have.
    /// </summary>
    public static IntersectFrame Frame(AnimationFrame frame, Png png)
    {
        byte[]? mask = null;
        if (png.BytesPerPixel == 1)
        {
            long key = ProcessImage.ColorKey(frame, png);
            if (key < 0)
                key = 0;
            mask = png.Pixels.Select(p => (byte)(p != key ? 1 : 0)).ToArray();
        }
        else if (png.HasAlpha)
        {
            mask = new byte[png.Width * png.Height];
            for (int i = 0; i < mask.Length; ++i)
                mask[i] = (byte)(png.Pixels[i * 4 + 3] != 0 ? 1 : 0);
        }
        else if (png.BytesPerPixel == 3)
        {
            long key = ProcessImage.ColorKey(frame, png);
            if (key < 0)
                key = 0;
            mask = new byte[png.Width * png.Height];
            for (int i = 0; i < mask.Length; ++i)
            {
                long rgb = png.Pixels[i * 3] | (png.Pixels[i * 3 + 1] << 8) | (png.Pixels[i * 3 + 2] << 16);
                mask[i] = (byte)(rgb != key ? 1 : 0);
            }
        }
        return new IntersectFrame(png.Width, png.Height, frame.HotSpotX, frame.HotSpotY, mask);
    }
}
