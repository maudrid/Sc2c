// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.Linq;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The hyperspace screen as UQM draws it (<see cref="HyperScreen"/>): the
/// dark red background, the stars near the ship from their sprites, and
/// the flagships of the players in hyperspace by facing, three times UQM's
/// size, and a ship flying into a star turning and drifting onto it as UQM
/// plays it (<see cref="StarEntry"/>). Each player's name is written beside
/// their ship (the engine's own). In QuasiSpace (stage 3c item 9) the same
/// screen is green, with QuasiSpace's stars and colour map, and only the
/// ships there; the portals open in the ship's space are drawn as
/// SeedUniverse stamps them (<see cref="Portals"/>).
/// </summary>
public partial class HyperspaceView : Control
{
    /// <summary>LoadHyperspace's background: MAKE_RGB15 (0x07, 0x00, 0x00).</summary>
    private static readonly Color Background = SisScreen.ToColor(Rgb.From15(0x07, 0x00, 0x00));

    /// <summary>LoadHyperspace's background in QuasiSpace: MAKE_RGB15 (0x00, 0x1A, 0x00).</summary>
    private static readonly Color QuasiBackground = SisScreen.ToColor(Rgb.From15(0x00, 0x1A, 0x00));

    private readonly StarMap _map;
    private WorldSnapshot? _snapshot;
    private string _me = "";
    private StarEntryTracker? _entries;

    public HyperspaceView(StarMap map)
    {
        _map = map;
        ClipContents = true;
        Size = SisScreen.Size;
        TextureFilter = TextureFilterEnum.Nearest;
    }

    public HyperspaceView() : this(null!)
    {
    }

    /// <summary>The names of stars, for the markers to other players (set once the content is open).</summary>
    public Names? Names { get; set; }

    /// <summary>The sprites (set once the content is open, before the game starts).</summary>
    public SpriteTextures? Sprites { get; set; }

    private bool _met;

    /// <summary>A race ship's icon and name for a battle's marker (<see cref="BattleScreenView.RaceLook"/>).</summary>
    public Func<string, (SpriteImage Icon, string Name)?>? RaceLook { get; set; }

    /// <summary>The story's ARILOU_SPACE_COUNTER in a snapshot (the Arilou's portal open while it's up), 0 without the story.</summary>
    public Func<WorldSnapshot?, int>? ArilouCounter { get; set; }

    /// <summary>A snapshot to draw, and the entries into stars it shows; <paramref name="met"/>: standing still at the player's meeting, their ship gone into the group.</summary>
    public void Show(WorldSnapshot? snapshot, string me, StarEntryTracker entries, bool met = false)
    {
        _met = met;
        _snapshot = snapshot;
        _me = me;
        _entries = entries;
        QueueRedraw();
    }

    // Flying in hyperspace, or in a battle there (drawn where it is, at the battle's marker, on other
    // players' screens; its own player sees the battle screen).
    private static bool InHyperspace(ShipSnapshot s) =>
        s.Activity == Activity.Hyperspace || s.Activity == Activity.Battle && s.SystemStar is null;

    /// <summary>
    /// Where a ship's hyperspace screen is (and its radar, stage 6b item 8):
    /// the ship's place, or while its entry into a star plays, where it
    /// touched the star; and its space (QuasiSpace, stage 3c item 9: the
    /// ship's side, or while a crossing plays, the side it spins in). Null
    /// for a ship that isn't in hyperspace and isn't entering a star.
    /// </summary>
    public static (int LogX, int LogY, bool Quasi)? ScreenPlace(ShipSnapshot me, StarEntryTracker entries)
    {
        bool quasi = entries.Of(me.Id)?.State is { Crossing: true } crossing ? crossing.InQuasiSpace : me.InQuasiSpace;
        if (entries.Of(me.Id) is { } mine)
            return (mine.State.LogX, mine.State.LogY, quasi);
        return InHyperspace(me) ? (me.LogX, me.LogY, quasi) : null;
    }

    public override void _Draw()
    {
        // The local player's ship, or until it's known, the first one.
        var me = _snapshot?.Ships.FirstOrDefault(s => s.Id == _me) ?? _snapshot?.Ships.FirstOrDefault();
        // QuasiSpace (stage 3c item 9): the ship's side, or while a crossing plays, the side it spins in.
        bool quasi = me is not null && (_entries?.Of(me.Id)?.State is { Crossing: true } crossing ? crossing.InQuasiSpace : me.InQuasiSpace);
        DrawRect(new Rect2(Vector2.Zero, Size), quasi ? QuasiBackground : Background);
        if (me == null || Sprites == null || _entries == null)
            return;
        // Where the screen is: the ship's place, or while its entry into a
        // star plays, where it touched the star.
        if (ScreenPlace(me, _entries) is not { } place)
            return;
        var (logX, logY, _) = place;
        int ux = Units.LogXToUniverse(logX), uy = Units.LogYToUniverse(logY);
        var space = Sprites.Sprites;

        foreach (Star star in _map.Of(quasi).InYRange(uy - StarContact.ReachY, uy + StarContact.ReachY))
        {
            if (!StarContact.InReach(star, ux, uy))
                continue;
            var (x, y) = HyperScreen.Star(star, logX, logY);
            Sprites.Draw(this, space.Space(quasi, false, star.HyperspaceFrame), x, y);
        }

        // The portals open in this space (stage 3c item 9), each a stamp of its frame where AllocHyperElement puts it.
        int arilou = ArilouCounter?.Invoke(_snapshot) ?? 0;
        foreach (var p in Portals.Open(_snapshot, quasi, arilou))
        {
            if (!StarContact.InReach(p.X, p.Y, ux, uy))
                continue;
            var (x, y) = HyperScreen.Place(p.X, p.Y, logX, logY);
            Sprites.Draw(this, space.Space(quasi, false, p.Frame), x, y);
        }

        // The groups of alien ships it sees (stage 3b-1 item 11): each a stamp of its frame of the hyperspace
        // stars' sheet (its vortex's, or the globe), where ProcessEncounter puts its element. None in QuasiSpace.
        foreach (var g in GroupSnapshot.SeenBy(_snapshot, me.Id))
            if (HyperScreen.Group(g, logX, logY) is var (gx, gy, frame))
                Sprites.Draw(this, Sprites.Sprites.Hyper(false, frame), gx, gy);

        // Only ships in this ship's space are drawn here (stage 2, decision 3; hyperspace's or QuasiSpace's, stage
        // 3c item 9), and only those near enough to be on the screen. As in UQM, a ship
        // shows no thrust outside battle (ion trails are battle only).
        var font = ThemeDB.FallbackFont;
        foreach (var ship in _snapshot!.Ships.Where(s => InHyperspace(s) && s.InQuasiSpace == quasi
                     && _entries.Of(s.Id) is null && !(_met && s.Id == me.Id)
                     && StarContact.InReach(s.UniverseX, s.UniverseY, ux, uy)))
        {
            var (x, y) = HyperScreen.Ship(ship.LogX, ship.LogY, ship.ViewX, ship.ViewY, logX, logY);
            var image = space.Space(quasi, true, ship.Facing);
            if (ship.Wrecked)
            {
                // A wreck lies still, dimmed (stage 4a item 12).
                var at = new Vector2(x - image.HotSpotX, y - image.HotSpotY) * SisScreen.Scale;
                DrawTextureRect(Sprites.Texture(image), new Rect2(at, new Vector2(image.Width, image.Height) * SisScreen.Scale), false,
                    SystemView.WreckTint);
            }
            else
                Sprites.Draw(this, image, x, y);
            string label = ship.Wrecked ? ship.Name + " (wreck)" : ship.Activity == Activity.Battle ? ship.Name + " (battle)" : ship.Name;
            DrawString(font, new Vector2(x + 9, y - 6) * SisScreen.Scale, label, HorizontalAlignment.Left, -1, 14,
                ship.Wrecked ? SystemView.WreckTint : SisScreen.ShipColor(ship, _me));
        }

        // The battles fought in hyperspace near the ship, each at its marker (stage 4a item 6); none in QuasiSpace.
        foreach (var b in _snapshot.Markers ?? Array.Empty<BattleMarkerSnapshot>())
        {
            if (quasi || b.Star is not null || !StarContact.InReach(Units.LogXToUniverse(b.X), Units.LogYToUniverse(b.Y), ux, uy))
                continue;
            var (x, y) = HyperScreen.Sprite(b.X, b.Y, logX, logY);
            SisScreen.BattleMarker(this, new Vector2(x, y) * SisScreen.Scale, Sprites, RaceLook?.Invoke(b.EnemyShip));
        }

        // The leavers' containers in hyperspace near the ship (stage 3c item 5), each at its place.
        foreach (var c in _snapshot.Containers ?? Array.Empty<ContainerSnapshot>())
        {
            if (c.Star is not null || c.Quasi != quasi || !StarContact.InReach(Units.LogXToUniverse(c.X), Units.LogYToUniverse(c.Y), ux, uy))
                continue;
            var (x, y) = HyperScreen.Sprite(c.X, c.Y, logX, logY);
            SisScreen.Container(this, new Vector2(x, y) * SisScreen.Scale, EdgeMarkers.ContainerName(c));
        }

        // The markers to the other players, wrecks and containers not drawn on this screen (question 12).
        SisScreen.EdgeMarkers(this, EdgeMarkers.InHyperspace(_snapshot, me.Id, logX, logY, _map,
            st => Names?.Cluster(st) ?? $"star {st.Number}", quasi, arilou));

        // Ships entering a star: turning and drifting onto it, as UQM plays
        // it (an escort that joined meanwhile rides in with the flagship).
        foreach (var e in _entries.Drawn)
        {
            // Only those spinning in this space (a crossing out of QuasiSpace plays there).
            if ((e.State.Crossing ? e.State.InQuasiSpace : false) != quasi
                || !StarContact.InReach(Units.LogXToUniverse((int)e.X), Units.LogYToUniverse((int)e.Y), ux, uy))
                continue;
            var (x, y) = HyperScreen.Sprite(e.X, e.Y, logX, logY);
            Sprites.Draw(this, space.Space(quasi, true, e.Frame), x, y);
            DrawString(font, new Vector2(x + 9, y - 6) * SisScreen.Scale, e.Ship.Name, HorizontalAlignment.Left, -1, 14,
                SisScreen.ShipColor(e.Ship, _me));
        }
    }
}
