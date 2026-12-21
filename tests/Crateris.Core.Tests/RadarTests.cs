// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Data;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;
using Crateris.Presentation;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// The radar (docs/plans/stage-6.md, 6b item 8) against what UQM's own
/// radar draws (tests/golden/radar-draw.json, recorded by golden/hyperspace.c
/// built with RECORD_DRAW on hyperspace-encounters.json's and
/// quasispace.json's scenarios): each recorded frame's ship, side, portals
/// and encounters (that file's frame, as SeedUniverse had them) go to
/// <see cref="Radar.Draw"/>, and its calls are UQM's, call by call where
/// the frame is kept whole and by their hash where it isn't: the ground and
/// grid, the stars by size (QuasiSpace's, the Arilou's homeworld a super
/// giant), the portals, every encounter, the ship and the border. Then the
/// others (co-op rule 13) and the scene a player's snapshot gives.
/// </summary>
[Trait("Topic", "drawing")]
public class RadarTests
{
    private static readonly JsonElement Root = Golden.Load("radar-draw");
    private static readonly Dictionary<string, JsonElement> Sources = new()
    {
        ["hyperspace-encounters"] = Golden.Load("hyperspace-encounters").GetProperty("scenarios"),
        ["quasispace"] = Golden.Load("quasispace").GetProperty("scenarios"),
    };
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly Lazy<StarMap> Stars = new(() => StarMap.Load(DataDir));
    private static readonly URect Box = new(UqmCanvas.RadarX, UqmCanvas.RadarY, UqmCanvas.RadarWidth, UqmCanvas.RadarHeight);

    public static IEnumerable<object[]> Scenarios() =>
        Root.GetProperty("scenarios").EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static UqmCanvas NewCanvas() =>
        new(s => s == Radar.Sheet ? 97 : throw new InvalidOperationException(s), (_, _) => default, new Dictionary<string, int>());

    // A call as golden/hyperspace.c writes the radar's: without its clip, which is the radar's box.
    private static string Json(UqmDraw d)
    {
        Assert.Equal(Box, d.Clip);
        var call = d.Kind switch
        {
            UqmDrawKind.Stamp => new JsonArray("s", d.Sheet, d.Frame, d.X, d.Y),
            UqmDrawKind.FilledStamp => new JsonArray("f", d.Sheet, d.Frame, d.X, d.Y, d.Color.R, d.Color.G, d.Color.B),
            UqmDrawKind.Rect => new JsonArray("r", d.X, d.Y, d.Width, d.Height, d.Color.R, d.Color.G, d.Color.B),
            UqmDrawKind.Point => new JsonArray("p", d.X, d.Y, d.Color.R, d.Color.G, d.Color.B),
            UqmDrawKind.Clear => new JsonArray("c", d.X, d.Y, d.Width, d.Height, d.Color.R, d.Color.G, d.Color.B),
            _ => throw new InvalidOperationException($"the radar drew a {d.Kind}"),
        };
        return call.ToJsonString();
    }

    // golden_uqm.py's radar_hash: the first 16 hex digits of the SHA-256 of the calls' compact JSON.
    private static string Hash(IEnumerable<string> calls) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("[" + string.Join(",", calls) + "]")))[..16].ToLowerInvariant();

    /// <summary>The port's radar draws each recorded frame as UQM's did.</summary>
    [Theory]
    [MemberData(nameof(Scenarios))]
    public void TheRadarIsDrawnAsUqmDrawsIt(string name)
    {
        var sc = Root.GetProperty("scenarios").EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);
        string from = sc.GetProperty("from").GetString()!;
        var source = Sources[from].EnumerateArray().Single(s => s.GetProperty("name").GetString() == name);
        var radar = new Radar(Stars.Value);
        (short X, short Y)? portal = null;   // SeedUniverse's static portal_pt: where the spawner's portal opened
        int whole = 0, hashed = 0;
        foreach (string part in new[] { "frames", "after" })
        {
            if (!sc.TryGetProperty(part, out var drawn))
                continue;
            var frames = source.GetProperty(part).EnumerateArray().ToList();
            var want = drawn.EnumerateArray().ToList();
            Assert.Equal(frames.Count, want.Count);
            for (int t = 0; t < frames.Count; ++t)
            {
                var scene = Scene(frames[t], from == "quasispace", ref portal);
                var canvas = NewCanvas();
                radar.Draw(canvas, scene);
                var got = canvas.Drawn.Select(Json).ToList();
                string where = $"{name} {part} frame {t}";
                if (want[t].ValueKind == JsonValueKind.String)
                {
                    Assert.True(want[t].GetString() == Hash(got), $"{where}: the port's calls aren't UQM's (by their hash):\n"
                        + string.Join("\n", got));
                    ++hashed;
                    continue;
                }
                var calls = want[t].EnumerateArray().Select(c => JsonNode.Parse(c.GetRawText())!.ToJsonString()).ToList();
                for (int i = 0; i < Math.Max(calls.Count, got.Count); ++i)
                    Assert.True(i < calls.Count && i < got.Count && calls[i] == got[i],
                        $"{where}, call {i} of {calls.Count} (the port's {got.Count}):\n UQM  {(i < calls.Count ? calls[i] : "(none)")}\n"
                        + $" port {(i < got.Count ? got[i] : "(none)")}");
                ++whole;
            }
        }
        Assert.True(whole > 0);
        _ = hashed;
    }

    // A recorded frame as SeedUniverse had it: the ship's place (log_x, log_y, as the frame was recorded before the
    // flagship moved), and in QuasiSpace's recording the side ([9]), ARILOU_SPACE_COUNTER ([10]) and PORTAL_COUNTER
    // ([11], after SeedUniverse moved it on: nonzero whenever it was, and 2 on the frame the spawner's portal opened,
    // at the ship's place then); the encounters' loc_pt ([8], those ProcessEncounters kept, in encounter_q's order).
    private static RadarScene Scene(JsonElement f, bool quasiRecording, ref (short X, short Y)? portal)
    {
        var ship = (Units.LogXToUniverse(f[0].GetInt32()), Units.LogYToUniverse(f[1].GetInt32()));
        int side = 0, arilou = 0, counter = 0;
        if (quasiRecording)
            (side, arilou, counter) = (f[9].GetInt32(), f[10].GetInt32(), f[11].GetInt32());
        if (counter == 2)
            portal = ship;
        var portals = new List<(short X, short Y)>();
        if (counter != 0)
            portals.Add(portal ?? throw new InvalidOperationException("a spawner's portal without its opening"));
        if (arilou != 0)
            portals.Add(side <= 1 ? (StarMap.ArilouPortalX, StarMap.ArilouPortalY) : (StarMap.QuasiPortalX, StarMap.QuasiPortalY));
        var encounters = f[8].EnumerateArray().Select(e => ((short)e[7].GetInt32(), (short)e[8].GetInt32())).ToList();
        return new RadarScene(ship, side >= 2, portals, encounters, Array.Empty<RadarBlip>());
    }

    /// <summary>The recording keeps whole frames of every kind of blip, and the box is UQM's.</summary>
    [Fact]
    public void TheRecordingKeepsEveryBlipWholeSomewhere()
    {
        Assert.Equal(new[] { Box.X, Box.Y, Box.W, Box.H }, Root.GetProperty("box").Ints());
        var frames = Root.GetProperty("scenarios").EnumerateArray()
            .SelectMany(s => new[] { "frames", "after" }.Where(p => s.TryGetProperty(p, out _)).SelectMany(p => s.GetProperty(p).EnumerateArray()))
            .Where(f => f.ValueKind == JsonValueKind.Array).ToList();
        var stamped = frames.SelectMany(f => f.EnumerateArray()).Where(c => c[0].GetString() == "s").Select(c => c[2].GetInt32()).ToHashSet();
        Assert.Superset(new HashSet<int> { 90, 91, 92, 93, 94, 95 }, stamped);
    }

    // ------------------------------------------------------------ the others (co-op rule 13)

    private static int Lx(int ux) => Units.UniverseToLogX((short)ux);

    private static int Ly(int uy) => Units.UniverseToLogY((short)uy);

    private static ShipSnapshot Ship(string id, int ux, int uy, bool wreck = false, int side = 0, int? star = null,
        Activity activity = Activity.Hyperspace) =>
        new(id, id, id == "me", ShipKind.Flagship, Lx(ux), Ly(uy), ux, uy, 0, 0, 0, 100, 100,
            false, false, activity, SystemStar: star, Wrecked: wreck, ArilouSide: side);

    /// <summary>
    /// The others are filled blips in their edge markers' colours, after the
    /// encounters and before the ship's blip: a player or a wreck the ship's
    /// blip, a container or a battle an encounter's; one in a system at its
    /// star; those beyond the span, or in the other space, not drawn.
    /// </summary>
    [Fact]
    public void TheOthersAreBlipsInTheirMarkersColoursBetweenTheEncountersAndTheShip()
    {
        const short X = 5000, Y = 5000;
        var map = Stars.Value;
        var star = map.Stars.Select((s, i) => (s, i)).First(p => Math.Abs(p.s.X - X) < 300 && Math.Abs(p.s.Y - Y) < 250);
        var snap = new WorldSnapshot(1, 2155, 2, 17, new[]
            {
                Ship("me", X, Y),
                Ship("ann", X + 100, Y - 50),
                Ship("bob", X - 200, Y + 100, wreck: true),
                Ship("cid", X + 600, Y),   // beyond the span
                Ship("dee", X + 10, Y + 10, side: 3),   // in QuasiSpace
                Ship("eve", 0, 0, star: star.i, activity: Activity.OuterSystem),
            },
            Containers: new[] { new ContainerSnapshot(1, "Ann", null, null, Lx(X - 30), Ly(Y + 30), 2) },
            Markers: new[] { new BattleMarkerSnapshot(7, null, null, Lx(X + 100), Ly(Y - 50), "ilwrath") },
            Groups: new[] { new GroupSnapshot(3, null, 18, 0, Lx(X + 300), Ly(Y + 200), 1, 0, GroupSnapshotFlags.Hidden) });
        var scene = Radar.SceneOf(snap, "me", Lx(X), Ly(Y), false, map, 0);
        Assert.Equal((X, Y), scene.Ship);
        // The hidden encounter (off the screen) is on the radar.
        Assert.Equal(new[] { ((short)(X + 300), (short)(Y + 200)) }, scene.Encounters);
        var canvas = NewCanvas();
        new Radar(map).Draw(canvas, scene);
        var drawn = canvas.Drawn;
        int encounter = drawn.FindIndex(d => d.Kind == UqmDrawKind.Stamp && d.Frame == Radar.EncounterFrame);
        int ship = drawn.FindIndex(d => d.Kind == UqmDrawKind.Stamp && d.Frame == Radar.ShipFrame);
        var filled = drawn.Select((d, i) => (d, i)).Where(p => p.d.Kind == UqmDrawKind.FilledStamp).ToList();
        Assert.All(filled, p => Assert.InRange(p.i, encounter + 1, ship - 1));
        // ann, bob, eve at her star, the container, the battle (cid beyond the span, dee in QuasiSpace).
        var want = new[]
        {
            (Radar.ShipFrame, EdgeMarkers.ColorOf(MarkerKind.Player), (short)(X + 100), (short)(Y - 50)),
            (Radar.ShipFrame, EdgeMarkers.ColorOf(MarkerKind.Wreck), (short)(X - 200), (short)(Y + 100)),
            (Radar.ShipFrame, EdgeMarkers.ColorOf(MarkerKind.Player), star.s.X, star.s.Y),
            (Radar.EncounterFrame, EdgeMarkers.ColorOf(MarkerKind.Container), Units.LogXToUniverse(Lx(X - 30)),
                Units.LogYToUniverse(Ly(Y + 30))),
            (Radar.EncounterFrame, EdgeMarkers.ColorOf(MarkerKind.Battle), Units.LogXToUniverse(Lx(X + 100)),
                Units.LogYToUniverse(Ly(Y - 50))),
        };
        Assert.Equal(want.Length, filled.Count);
        var c = drawn[ship];   // the ship's blip, at the middle: the others are placed from it
        for (int i = 0; i < want.Length; ++i)
        {
            var (frame, color, ux, uy) = want[i];
            var d = filled[i].d;
            Assert.Equal((Radar.Sheet, frame, color), (d.Sheet, d.Frame, d.Color));
            Assert.Equal(c.X + (int)((long)ux * 56 / 756) - (int)((long)X * 56 / 756), d.X);
            Assert.Equal(c.Y + (int)((long)(9999 - uy) * 53 / 600) - (int)((long)(9999 - Y) * 53 / 600), d.Y);
        }
        // The colours are the markers' own: light green, grey, orange, red.
        Assert.Equal(new Rgb(144, 238, 144), EdgeMarkers.ColorOf(MarkerKind.Player));
        Assert.Equal(new Rgb(140, 140, 140), EdgeMarkers.ColorOf(MarkerKind.Wreck));
        Assert.Equal(new Rgb(255, 153, 51), EdgeMarkers.ColorOf(MarkerKind.Container));
        Assert.Equal(new Rgb(255, 64, 51), EdgeMarkers.ColorOf(MarkerKind.Battle));

        // From QuasiSpace: dee alone, no encounters, no battles.
        var quasi = Radar.SceneOf(snap, "me", Lx(X), Ly(Y), true, map, 0);
        Assert.Empty(quasi.Encounters);
        Assert.Equal(new[] { new RadarBlip(MarkerKind.Player, (short)(X + 10), (short)(Y + 10)) }, quasi.Others);
    }

    /// <summary>The scene's portals are those open in its space, in Portals.Open's order (a spawner's, then the Arilou's).</summary>
    [Fact]
    public void TheScenesPortalsAreThoseOpenInItsSpace()
    {
        var me = Ship("me", 400, 6300) with { PortalCounter = 3, PortalX = 410, PortalY = 6310 };
        var snap = new WorldSnapshot(1, 2155, 2, 17, new[] { me });
        var hyper = Radar.SceneOf(snap, "me", me.LogX, me.LogY, false, Stars.Value, arilouCounter: 4);
        Assert.Equal(new (short, short)[] { (410, 6310), (StarMap.ArilouPortalX, StarMap.ArilouPortalY) }, hyper.Portals);
        var quasi = Radar.SceneOf(snap, "me", me.LogX, me.LogY, true, Stars.Value, arilouCounter: 4);
        Assert.Equal(new (short, short)[] { (StarMap.QuasiPortalX, StarMap.QuasiPortalY) }, quasi.Portals);
        // Both portals within the span of a ship at the Arilou's: the Arilou's drawn first, as SeedUniverse's last.
        var canvas = NewCanvas();
        new Radar(Stars.Value).Draw(canvas, hyper);
        var portals = canvas.Drawn.Where(d => d.Kind == UqmDrawKind.Stamp && d.Frame == Radar.PortalFrame).ToList();
        Assert.Equal(2, portals.Count);
        Assert.True(portals[0].X > portals[1].X);   // the Arilou's (x 438) first, right of the spawner's (x 410)
    }

    /// <summary>
    /// A portal is drawn only within SeedUniverse's span (hyper.c's
    /// <c>sx &lt; 0 || sy &lt; 0 || sx &gt;= XOFFS &lt;&lt; 1 || sy &gt;= YOFFS &lt;&lt; 1</c>):
    /// from XOFFS and YOFFS left of and above the ship, up to one short of
    /// them right of and below it.
    /// </summary>
    [Fact]
    public void APortalIsDrawnOnlyWithinTheSpan()
    {
        const short X = 5000, Y = 5000;
        const int sx = Radar.SpanX, sy = Radar.SpanY;
        var drawn = new (short, short)[] { (X - sx, Y), (X + sx - 1, Y), (X, Y - sy), (X, Y + sy - 1) };
        var outside = new (short, short)[] { (X - sx - 1, Y), (X + sx, Y), (X, Y - sy - 1), (X, Y + sy), (X + 600, Y + 600) };
        foreach (var p in drawn.Concat(outside))
        {
            var canvas = NewCanvas();
            new Radar(Stars.Value).Draw(canvas, new RadarScene((X, Y), false, new[] { p },
                Array.Empty<(short, short)>(), Array.Empty<RadarBlip>()));
            var portals = canvas.Drawn.Where(d => d.Kind == UqmDrawKind.Stamp && d.Frame == Radar.PortalFrame).ToList();
            Assert.True(portals.Count == (drawn.Contains(p) ? 1 : 0), $"the portal at {p}: {portals.Count} drawn");
        }
    }
}
