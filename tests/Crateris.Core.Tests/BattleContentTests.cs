// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The battle's content from the package: every sheet every ship a battle
/// can have (the flagship and every race ship: <see cref="World.BattleKit.Fighters"/>)
/// and the arena use loads and draws, with UQM's frame counts, and the
/// shapes a battle tests for contact are UQM's (tests/golden/battle-masks.json,
/// recorded by UQM's own image loader).
/// </summary>
[Trait("Topic", "combat")]
public class BattleContentTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly PlanetTypes Planets = PlanetTypes.Load(Data);
    private static readonly ShipDescriptions Ships = ShipDescriptions.Load(Data);
    private static readonly ShipDescription[] Fighters = World.BattleKit.Fighters(Ships).ToArray();
    private static readonly ShipDescription Ilwrath = Ships[ShipDescriptions.Ilwrath];

    private static readonly Lazy<AnimationSheets> Sheets = new(() => TestContent.With(p =>
    {
        // Decoded up front under the package's lock, as the sheets read it lazily.
        var sheets = new AnimationSheets(p);
        foreach (string id in BattleResources.All(Fighters, Planets))
            _ = sheets[id];
        return sheets;
    }));

    [ContentFact]
    public void EveryResourceTheBattleUsesLoads()
    {
        var sprites = TestContent.With(p => new BattleSprites(p, Sheets.Value, Fighters, Planets));
        var all = BattleResources.All(Fighters, Planets);
        // The battle's resources, and the pick screen's frame drawn over it (stage 4b item 10: its two frames).
        Assert.Equal(all.Append(PickScreenDrawing.PickSheet).OrderBy(r => r), sprites.Resources.OrderBy(r => r));
        Assert.Equal(2, sprites.Count(PickScreenDrawing.PickSheet));
        // The flagship and 25 race ships, each with its ship sheets, a
        // captain's window and icons, Tanaka's damaged scout (stage 3b-2
        // item 5), the Shofixti's icons with a hull and captain's window of
        // its own, and the Sa-Matra (endgame item 3), with a captain's window
        // but no icons.
        Assert.Equal(28, Fighters.Length);
        Assert.Equal(ShipDescriptions.TanakasScout, Fighters[^2].Id);
        Assert.Equal(SaMatraShip.Id, Fighters[^1].Id);
        Assert.Equal(27, all.Count(r => r.EndsWith(".captain")));
        Assert.Single(all, r => r.EndsWith(".oldcaptain"));
        Assert.Equal(3, all.Count(r => r.Contains(".oldscout.")));
        Assert.Equal(26, all.Count(r => r.EndsWith(".icons")));
        Assert.Null(Fighters[^1].Graphics.Icons);
        // Every resource's frames as UQM's loader loads them (battle-masks.json's frames).
        var frames = Golden.Load("battle-masks").GetProperty("frames");
        Assert.Equal(frames.EnumerateObject().Select(f => f.Name).OrderBy(n => n), all.OrderBy(r => r));
        foreach (var f in frames.EnumerateObject())
            Assert.True(f.Value.GetInt32() == sprites.Count(f.Name), $"{f.Name}: {sprites.Count(f.Name)} frames, UQM {f.Value}");
        // Every ship turns through 16 facings at each zoom, and every
        // captain's window has UQM's 15 frames (the background, then the
        // turn's, thrust's, weapon's and special's, DrawCaptainsWindow) but
        // the Shofixti's 20 (its self-destruct's three more steps); the
        // Sa-Matra, which never turns, has its hull, its turret's 10 and its
        // gate's 4, and a captain's window of one frame (it has no captain).
        foreach (var ship in Fighters)
        {
            bool samatra = ship.Id == SaMatraShip.Id;
            Assert.All(ship.Graphics.Ship, r => Assert.Equal(samatra ? 15 : 16, sprites.Count(r!)));
            Assert.True(sprites.Count(ship.Graphics.Captain!) == (ship.Id == "shofixti" ? 20 : samatra ? 1 : 15), $"{ship.Id}'s captain");
        }
        // The package's sheets, as UQM 0.8.0's are: 16 facings of each
        // ship at each zoom, the flagship's 27 shots (blasters, cannons
        // and tracking), the hellfire's 8, both captains' 15 frames, the
        // status panel's icons, the stars' 3, explosions' 9, blasts' 8,
        // the asteroids' 21 (16 facings and the 5 of breaking up), the
        // status panel's 6 and a planet's one.
        foreach (var (resource, count) in new (string, int)[]
                 {
                     ("ship.flagship.graphics.flagship.large", 16), ("ship.flagship.graphics.flagship.medium", 16),
                     ("ship.flagship.graphics.flagship.small", 16), ("ship.flagship.graphics.blaster.large", 27),
                     ("ship.flagship.graphics.blaster.small", 27), ("ship.flagship.graphics.captain", 15),
                     ("ship.flagship.icons", 1),
                     ("ship.ilwrath.graphics.avenger.large", 16), ("ship.ilwrath.graphics.avenger.small", 16),
                     ("ship.ilwrath.graphics.fire.large", 8), ("ship.ilwrath.graphics.fire.medium", 8),
                     ("ship.ilwrath.graphics.captain", 15), ("ship.ilwrath.icons", 2),
                     (BattleResources.Stars, 3), (BattleResources.Explosion[0], 9), (BattleResources.Blast[2], 8),
                     (BattleResources.Asteroid[1], 21), (BattleResources.Status, 6),
                     ("planet.water.large", 1), ("planet.slaveshield.medium", 1),
                 })
            Assert.True(count == sprites.Count(resource), $"{resource}: {sprites.Count(resource)} frames, UQM {count}");
        // Every frame shows something but the asteroid's last at the
        // smallest zoom (it has broken up to nothing), the Chmmr's muzzle
        // sheet's first 16 at each zoom (a clear pixel each, placed at the
        // muzzle: only their hot spots are used) and a clear frame of the
        // Mycon's captain's window; each zoom smaller than the one before.
        var empty = all.SelectMany(r => Enumerable.Range(0, sprites.Count(r))
                .Where(f => sprites.Image(r, f).Rgba.Where((_, i) => i % 4 == 3).All(a => a == 0))
                .Select(f => $"{r} {f}"))
            .ToList();
        var clear = new[] { "large", "medium", "small" }
            .SelectMany(size => Enumerable.Range(0, 16).Select(f => $"ship.chmmr.graphics.muzzle.{size} {f}"))
            .Append("ship.mycon.graphics.captain 11").Append("graphics.asteroid.small 20");
        Assert.True(empty.OrderBy(e => e).SequenceEqual(clear.OrderBy(e => e)), string.Join("; ", empty));
        foreach (var views in BattleResources.Planets(Planets).Concat(Fighters.Select(f => f.Graphics.Ship)).Append(BattleResources.Asteroid))
            Assert.True(sprites.Image(views[0]!, 0).Width > sprites.Image(views[1]!, 0).Width
                        && sprites.Image(views[1]!, 0).Width > sprites.Image(views[2]!, 0).Width, $"{views[0]}'s zooms");
        // A planet in battle is true colour, its black clear.
        var water = sprites.Image("planet.water.large", 0);
        Assert.Equal(0, water.Rgba[3]);
        Assert.Equal(255, water.Rgba[(water.Height / 2 * water.Width + water.Width / 2) * 4 + 3]);
    }

    [ContentFact]
    public void TheRaceStringsTheStatusPanelShowsLoad()
    {
        // The status panel names a ship from its race strings (shipstat.c:
        // entry 1) and its captain from one of the 16 from NAME_OFFSET, 5
        // (build.h, PickCaptainName). The flagship's names are the player's own.
        // The Sa-Matra's status panel names nothing (lastbat.c's race_strings: none).
        Assert.Null(Fighters[0].RaceStrings);
        Assert.Null(Fighters[^1].RaceStrings);
        foreach (var ship in Fighters[1..^1])
        {
            var table = TestContent.With(p => StringTable.Load(p, ship.RaceStrings!));
            Assert.True(table.Count >= 5 + 16, $"{ship.RaceStrings} has {table.Count} strings");
            Assert.All(Enumerable.Range(5, 16).Append(1), i => Assert.True(table[i] != "", $"{ship.RaceStrings} {i} is empty"));
        }
    }

    [ContentFact]
    public void TheShapesAreTheOnesUqmTests()
    {
        var shapes = BattleShapes.Load(Sheets.Value, Fighters, Planets);
        var want = Golden.Load("battle-masks").GetProperty("sheets");
        // The recording has the same sheets as the port tests.
        Assert.Equal(want.EnumerateObject().Select(s => s.Name).OrderBy(n => n), shapes.Sheets.Keys.OrderBy(n => n));
        Assert.Equal(BattleResources.ContactSheets(Fighters, Planets).OrderBy(n => n), shapes.Sheets.Keys.OrderBy(n => n));
        int frames = 0;
        foreach (var sheet in want.EnumerateObject())
        {
            var mine = shapes[sheet.Name];
            var uqm = sheet.Value.EnumerateArray().ToList();
            Assert.True(uqm.Count == mine.Count, $"{sheet.Name}: {mine.Count} frames, UQM {uqm.Count}");
            for (int i = 0; i < uqm.Count; ++i)
            {
                var f = mine[i];
                Assert.True((uqm[i][0].GetInt32(), uqm[i][1].GetInt32(), uqm[i][2].GetInt32(), uqm[i][3].GetInt32())
                    == (f.Width, f.Height, f.HotSpotX, f.HotSpotY), $"{sheet.Name} {i}: size or hot spot");
                Assert.True(uqm[i][4].GetString() == Golden.Sha256(f.Mask!), $"{sheet.Name} {i}: the mask differs from UQM's");
                frames++;
            }
        }
        // The flagship's and the Ilwrath's (and their icons), the arena's
        // and the planets', then stage 4b's race ships' and their icons
        // (Tanaka's damaged scout's own hull among them).
        int raceFrames = Fighters.Where(f => f.Id is not (ShipDescriptions.Flagship or ShipDescriptions.Ilwrath))
            .SelectMany(f => new[] { f.Graphics.Ship, f.Graphics.Weapon, f.Graphics.Special }
                .Select(ShipGraphics.Sheets).OfType<IReadOnlyList<string>>().Select(v => v[0]).Append(f.Graphics.Icons).OfType<string>())
            .Distinct().Sum(id => want.GetProperty(id).GetArrayLength());
        Assert.Equal(16 + 27 + 1 + 16 + 8 + 2 + 21 + 8 + 9 + 3 + 60, frames - raceFrames);
        // Stage 4b's 1,202, the damaged scout's hull (16), and the Sa-Matra's
        // ship, weapon and special sheets (15, 30 and 22: every frame, as
        // UQM's loader makes them).
        Assert.Equal(1218 + 15 + 30 + 22, frames);
        // The VUX's limpets are placed on a ship's silhouette, its icons'
        // frame 1 (ModifySilhouette): every race ship's icons have it.
        Assert.All(Fighters[1..^1], f => Assert.Equal(2, shapes[f.Graphics.Icons!].Count));
        // A planet's black corners don't touch; its middle does.
        var water = shapes["planet.water.large"][0];
        Assert.Equal(0, water.Mask![0]);
        Assert.Equal(1, water.Mask[water.Height / 2 * water.Width + water.Width / 2]);
    }

    [ContentFact]
    public void ATrueColourFrameTouchesWhereItIsntItsKey()
    {
        // The conversion to the screen's format keeps the colours: a pixel
        // touches unless it's the colour key's colour (black with none).
        var png = Png.Decode(TestContent.With(p => p.ReadFile(Animation.Load(p, "planet.water.large")[0].Path)));
        Assert.Equal((3, false), (png.BytesPerPixel, png.HasAlpha));
        var keyed = ContactShapes.Frame(new AnimationFrame("x", 0, -1, 0, 0), png);
        var unkeyed = ContactShapes.Frame(new AnimationFrame("x", -1, -1, 0, 0), png);
        Assert.Equal(keyed.Mask, unkeyed.Mask);
        for (int i = 0; i < keyed.Mask!.Length; ++i)
            Assert.Equal((png.Pixels[i * 3] | png.Pixels[i * 3 + 1] | png.Pixels[i * 3 + 2]) != 0 ? 1 : 0, keyed.Mask[i]);
        Assert.Contains((byte)0, keyed.Mask);
        Assert.Contains((byte)1, keyed.Mask);
    }

    [Fact]
    public void ATrueColourFramesKeyComesFromItsPng()
    {
        // UQM's loader on a 24-bit image with a tRNS colour (images.json's
        // rgb8_key): its key is the PNG's (R | G << 8 | B << 16) for an .ani
        // transparent colour other than 0 or -1, and only that colour can't touch.
        var own = Golden.Load("images").GetProperty("own").EnumerateArray().First(c => c.GetProperty("name").GetString() == "rgb8_key");
        var result = own.GetProperty("result");
        var png = Png.Decode(Convert.FromHexString(own.GetProperty("png").GetString()!));
        long key = result[5].GetInt64();
        var pixels = Convert.FromHexString(result[7].GetString()!);
        var want = Enumerable.Range(0, pixels.Length / 3)
            .Select(i => (byte)((pixels[i * 3] | pixels[i * 3 + 1] << 8 | pixels[i * 3 + 2] << 16) != key ? 1 : 0)).ToArray();
        Assert.Equal(new byte[] { 1, 0, 1, 1, 1, 1 }, want);
        Assert.Equal(want, ContactShapes.Frame(new AnimationFrame("x", 5, -1, 0, 0), png).Mask);
        // With 0 or -1 the PNG's key is dropped: the key is black, or none, and
        // then too black can't touch (this image has no black; the water
        // planet's does: ATrueColourFrameTouchesWhereItIsntItsKey).
        Assert.Equal(new byte[] { 1, 1, 1, 1, 1, 1 }, ContactShapes.Frame(new AnimationFrame("x", 0, -1, 0, 0), png).Mask);
        Assert.Equal(new byte[] { 1, 1, 1, 1, 1, 1 }, ContactShapes.Frame(new AnimationFrame("x", -1, -1, 0, 0), png).Mask);
    }

    [ContentFact]
    public void ASheetWithoutImagesIsRefused()
    {
        var empty = new AnimationSheets(new Dictionary<string, IReadOnlyList<(AnimationFrame, Png)>> { ["graphics.stars"] = Array.Empty<(AnimationFrame, Png)>() });
        Assert.Throws<ContentPackageException>(() => BattleShapes.Load(empty, new[] { "graphics.stars" }));
        // A ship needs its 16 facings.
        var one = Sheets.Value["ship.ilwrath.graphics.avenger.large"].Take(1).ToList();
        var sheets = BattleResources.ContactSheets(new[] { Ilwrath }, Planets).ToDictionary(id => id, id => id == "ship.ilwrath.graphics.avenger.large" ? one : Sheets.Value[id]);
        Assert.Throws<ContentPackageException>(() => BattleShapes.Load(new AnimationSheets(sheets), new[] { Ilwrath }, Planets));
    }

    // A system's groups are drawn by their races' melee icons (spawn_ip_group), the Ur-Quan drone's at Earth too, which
    // no battle loads: without its sheet the drone flew unseen (the owner, 2026-12-23).
    [ContentFact]
    public void EveryGroupsIconLoadsTheDronesToo()
    {
        Assert.Contains("ship.drone.meleeicons", SystemSprites.GroupSheets(Ships));
        var sprites = TestContent.With(p => new BattleSprites(p, new AnimationSheets(p), Fighters, Planets, SystemSprites.GroupSheets(Ships)));
        foreach (string sheet in SystemSprites.GroupSheets(Ships))
        {
            var icon = sprites.Image(sheet, SystemSprites.GroupIconFrame);
            Assert.Contains(Enumerable.Range(0, icon.Width * icon.Height), i => icon.Rgba[i * 4 + 3] != 0);
        }
    }
}
