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
using System.Threading.Tasks;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Planetside;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// Drawing shared by the hyperspace, system and orbit views: UQM's 242 x
/// 227 system screen three times its size, the orbit ellipses, markers for
/// players in orbit, and the circle the orbit screen shows in placeholder
/// colours (by colour family) while the planet is made.
/// </summary>
public static class SisScreen
{
    public const float Scale = 3f;
    public static readonly Vector2 Size = new(IpGeometry.ScreenWidth * Scale, IpGeometry.ScreenHeight * Scale);

    /// <summary>The game's window, before it's stretched to the player's (project.godot's viewport): UQM's screen, nothing round it.</summary>
    public static readonly Vector2 Window = new(UqmCanvas.ScreenWidth * Scale, UqmCanvas.ScreenHeight * Scale);

    /// <summary>Where UQM's whole screen (320 by 240) is on the window: all of it.</summary>
    public static readonly Vector2 ScreenAt = (Window - new Vector2(UqmCanvas.ScreenWidth, UqmCanvas.ScreenHeight) * Scale) / 2;

    /// <summary>Where the space window (SIS_ORG) is on the window.</summary>
    public static readonly Vector2 SpaceAt = ScreenAt + new Vector2(UqmCanvas.SisOrgX, UqmCanvas.SisOrgY) * Scale;

    /// <summary>Where the status area is on the window: UQM's place, the screen's right side.</summary>
    public static readonly Vector2 StatusAt = ScreenAt + new Vector2(UqmCanvas.SafeX + UqmCanvas.SpaceWidth, UqmCanvas.SafeY) * Scale;

    /// <summary>The bar between the space above and the scan map (DrawPlanetSurfaceBorder), on a view in the space window's place.</summary>
    public static void MapBorder(CanvasItem canvas)
    {
        foreach (var r in OrbitScreenText.MapBorder)
            canvas.DrawRect(new Rect2(r.X * Scale, r.Y * Scale, r.Width * Scale, r.Height * Scale), UqmText.ToColor(r.Color));
    }

    /// <summary>Whether the debug text is on (F3, --debug-text): the status lines, and the views' own notes.</summary>
    public static bool DebugText { get; set; }

    public static Color ToColor(Rgb c) => Color.Color8(c.R, c.G, c.B);

    /// <summary>Placeholder colours for UQM's planet colour families (PLANCOLOR).</summary>
    public static Color Body(string family) => family switch
    {
        "BLUE_BODY" => new Color(0.30f, 0.45f, 0.95f),
        "CYAN_BODY" => new Color(0.30f, 0.85f, 0.90f),
        "GREEN_BODY" => new Color(0.35f, 0.80f, 0.35f),
        "ORANGE_BODY" => new Color(0.95f, 0.60f, 0.20f),
        "PURPLE_BODY" => new Color(0.65f, 0.35f, 0.85f),
        "RED_BODY" => new Color(0.90f, 0.25f, 0.20f),
        "VIOLET_BODY" => new Color(0.80f, 0.45f, 0.90f),
        "WHITE_BODY" => new Color(0.90f, 0.90f, 0.90f),
        "YELLOW_BODY" => new Color(0.95f, 0.90f, 0.30f),
        _ => Colors.Gray,
    };

    /// <summary>A world's colour: its type's colour family, grey for the starbase and the Sa-Matra.</summary>
    public static Color World(SolarSystem system, WorldDesc w) => WorldTypes.HasPlanetData(w.DataIndex)
        ? Body(system.Generator.Types[WorldTypes.PlanetType(w.DataIndex)].BodyColor)
        : new Color(0.7f, 0.7f, 0.75f);

    public static void Ellipse(CanvasItem c, IpRect r, Color color, float width = 1.5f)
    {
        var centre = new Vector2(r.X + r.Width / 2f, r.Y + r.Height / 2f) * Scale;
        var radii = new Vector2(r.Width / 2f, r.Height / 2f) * Scale;
        int n = Math.Clamp((int)(radii.X / 3), 48, 720);
        var pts = new Vector2[n + 1];
        for (int i = 0; i <= n; ++i)
        {
            float a = Mathf.Tau * i / n;
            pts[i] = centre + new Vector2(Mathf.Cos(a) * radii.X, Mathf.Sin(a) * radii.Y);
        }
        c.DrawPolyline(pts, color, width);
    }

    /// <summary>A player in orbit: a diamond beside the world, with the name.</summary>
    public static void OrbitMarker(CanvasItem c, Vector2 p, float worldRadius, Color color, string name, int index)
    {
        var at = p + new Vector2(worldRadius + 8 + index * 14, -worldRadius - 6);
        c.DrawColoredPolygon(new[] { at + new Vector2(0, -5), at + new Vector2(5, 0), at + new Vector2(0, 5), at + new Vector2(-5, 0) }, color);
        c.DrawString(ThemeDB.FallbackFont, at + new Vector2(7, -4), name + " (orbit)", HorizontalAlignment.Left, -1, 13, color);
    }

    /// <summary>
    /// Where UQM's status area (STATUS_WIDTH wide) has its origin, in a view's coordinates.
    /// </summary>
    public static Vector2 StatusOrigin(Control view) => StatusAt - view.Position;

    /// <summary>The radar box in the status area (RADAR_X, RADAR_Y less the status area's place): the lander's gauges.</summary>
    public const int RadarX = 4, RadarY = 10 + IpGeometry.ScreenHeight - 53;

    /// <summary>
    /// A battle's marker (stage 4a item 6): a red ring at its place (the
    /// window's pixels), and the race it's against (stage 4b item 10: the
    /// enemy fleet's first race, <see cref="BattleMarkerSnapshot.EnemyShip"/>):
    /// its ship's icon in the ring and its name beside it; without them a
    /// cross and the word.
    /// </summary>
    public static void BattleMarker(CanvasItem c, Vector2 at, SpriteTextures? textures = null,
        (SpriteImage Icon, string Name)? race = null)
    {
        var red = new Color(1f, 0.25f, 0.2f);
        c.DrawArc(at, 14, 0, Mathf.Tau, 24, red, 2);
        if (race is { } r && textures is not null)
        {
            var size = new Vector2(r.Icon.Width, r.Icon.Height) * 1.5f;
            c.DrawTextureRect(textures.Texture(r.Icon), new Rect2(at - size / 2, size), false);
            c.DrawString(ThemeDB.FallbackFont, at + new Vector2(17, 5), $"battle: {r.Name}", HorizontalAlignment.Left, -1, 13, red);
            return;
        }
        c.DrawLine(at + new Vector2(-6, -6), at + new Vector2(6, 6), red, 2);
        c.DrawLine(at + new Vector2(-6, 6), at + new Vector2(6, -6), red, 2);
        c.DrawString(ThemeDB.FallbackFont, at + new Vector2(17, 5), "battle", HorizontalAlignment.Left, -1, 13, red);
    }

    public static Color ShipColor(ShipSnapshot s, string me) =>
        s.Id == me ? Colors.Cyan : (s.IsHost ? Colors.Gold : Colors.LightGreen);

    /// <summary>
    /// An edge marker's colour by what it points at (a battle's on the star
    /// map: stage 6b item 7): <see cref="Crateris.Presentation.EdgeMarkers.ColorOf"/>,
    /// which the radar's blips have too (stage 6b item 8), a wreck's a little see-through.
    /// </summary>
    public static Color MarkerColor(MarkerKind kind) =>
        kind == MarkerKind.Wreck ? SystemView.WreckTint : ToColor(Crateris.Presentation.EdgeMarkers.ColorOf(kind));

    /// <summary>A leaver's container's colour (stage 3c item 5).</summary>
    public static readonly Color ContainerColor = ToColor(Crateris.Presentation.EdgeMarkers.ColorOf(MarkerKind.Container));

    /// <summary>A leaver's container (stage 3c item 5): a small box at its place (pixels), with its words beside it.</summary>
    public static void Container(CanvasItem c, Vector2 at, string label)
    {
        c.DrawRect(new Rect2(at - new Vector2(5, 4), new Vector2(10, 8)), ContainerColor, false, 2);
        c.DrawLine(at - new Vector2(5, 0), at + new Vector2(5, 0), ContainerColor, 1);
        c.DrawString(ThemeDB.FallbackFont, at + new Vector2(9, 5), label, HorizontalAlignment.Left, -1, 13, ContainerColor);
    }

    /// <summary>
    /// The markers to other players, wrecks and containers (stage 3c item
    /// 5; question 12), each placed on the screen (<see cref="EdgeMarkers.Place"/>):
    /// an arrow on the edge, its words beside it inside the screen, or the
    /// words alone at a target on the screen the view doesn't draw.
    /// </summary>
    public static void EdgeMarkers(CanvasItem c, IEnumerable<MarkerTarget> targets)
    {
        var font = ThemeDB.FallbackFont;
        foreach (var t in targets)
        {
            if (Crateris.Presentation.EdgeMarkers.Place(t, IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4) is not { } m)
                continue;
            var color = MarkerColor(m.Kind);
            var at = new Vector2((float)m.X, (float)m.Y) * Scale;
            float width = font.GetStringSize(m.Label, HorizontalAlignment.Left, -1, 12).X;
            if (!m.AtEdge)
            {
                c.DrawString(font, at + new Vector2(8, -6), m.Label, HorizontalAlignment.Left, -1, 12, color);
                continue;
            }
            var dir = new Vector2((float)m.DirX, (float)m.DirY);
            var side = new Vector2(-dir.Y, dir.X);
            c.DrawColoredPolygon(new[] { at + dir * 7, at - dir * 5 + side * 6, at - dir * 5 - side * 6 }, color);
            // The words inside the screen, beside the arrow.
            var text = at - dir * 12 + new Vector2(dir.X > 0.3f ? -width : dir.X < -0.3f ? 0 : -width / 2, dir.Y > 0.3f ? -4 : 12);
            text.X = Mathf.Clamp(text.X, 2, Size.X - width - 2);
            text.Y = Mathf.Clamp(text.Y, 12, Size.Y - 4);
            c.DrawString(font, text, m.Label, HorizontalAlignment.Left, -1, 12, color);
        }
    }
}

/// <summary>
/// The outer system view (sun, orbits and planets at the ship's zoom) and
/// the inner system view (the planet, its moons and the arc of its own
/// orbit), as UQM lays them out (<see cref="SystemLayout"/>), with the
/// ships in the same view and markers for players orbiting a world shown
/// (stage 2, decisions 3 and 8).
/// </summary>
public partial class SystemView : Control
{
    private readonly SystemCatalog _systems;
    private readonly Dictionary<string, SmoothedMotion> _motion = new();
    private WorldSnapshot? _snapshot;
    private long _lastFrame = -1;
    private string _me = "";
    private readonly PlaybackClock _clock = new();

    private (int Star, List<SystemStamp> Stamps)? _background;

    // Each view's stamps, made once a view and the systems' story (audit finding F12).
    private readonly SystemStampCache _views = new();

    /// <summary>The names of stars and worlds (set once the content is open, before the game starts).</summary>
    public Names Names { get; set; } = null!;

    /// <summary>The sprites (set once the content is open, before the game starts).</summary>
    public SpriteTextures? Sprites { get; set; }

    /// <summary>A race ship's icon and name for a battle's marker (<see cref="BattleScreenView.RaceLook"/>).</summary>
    public Func<string, (SpriteImage Icon, string Name)?>? RaceLook { get; set; }

    /// <summary>A group's look by its race (races.h's number): its ship's melee icon, frame 1; null if it can't be drawn.</summary>
    public Func<int, SpriteImage?>? GroupLook { get; set; }

    /// <summary>The story's ARILOU_SPACE_COUNTER in a snapshot, for the markers to QuasiSpace (stage 3c item 9).</summary>
    public Func<WorldSnapshot?, int>? ArilouCounter { get; set; }

    public SystemView(SystemCatalog systems)
    {
        _systems = systems;
        ClipContents = true;
        Size = SisScreen.Size;
        TextureFilter = TextureFilterEnum.Nearest;   // UQM's sprites, pixel for pixel
    }

    public SystemView() : this(null!)
    {
    }

    /// <summary>A new snapshot (once a world frame).</summary>
    public void Show(WorldSnapshot snapshot, string me)
    {
        _snapshot = snapshot;
        _me = me;
        if (snapshot.Frame == _lastFrame)
            return;
        _lastFrame = snapshot.Frame;
        _clock.Observe(snapshot.Frame);
        foreach (var s in snapshot.Ships.Where(s => s.Activity is Activity.OuterSystem or Activity.InnerSystem or Activity.Talk or Activity.Starbase or Activity.Battle))
        {
            if (!_motion.TryGetValue(s.Id, out var m))
                _motion[s.Id] = m = new SmoothedMotion();
            m.Add(snapshot.Frame, s.ScreenX, s.ScreenY, (s.SystemStar, s.InnerPlanet, s.InnerPlanet is null ? s.ZoomRadius : 0));
        }
        foreach (var gone in _motion.Keys.Where(id => !snapshot.Ships.Any(s => s.Id == id)).ToList())
            _motion.Remove(gone);
    }

    /// <summary>
    /// Local time passes: ships are drawn at a steady time on the local
    /// clock, so unevenly arriving snapshots still draw evenly.
    /// </summary>
    public void Advance(double seconds)
    {
        _clock.Advance(seconds);
        if (Visible)
            QueueRedraw();
    }

    /// <summary>
    /// The old game's frames forgotten (the host's load in the session,
    /// stage 6a item 4): the loaded game's start again from the save's,
    /// which the clock and the ships' smoothing would otherwise drop as late.
    /// </summary>
    public void Reset()
    {
        _snapshot = null;
        _lastFrame = -1;
        _clock.Reset();
        _motion.Clear();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        var me = _snapshot?.Ships.FirstOrDefault(s => s.Id == _me);
        if (Sprites == null || me?.SystemStar is not int star || me.Activity is not (Activity.OuterSystem or Activity.InnerSystem or Activity.Talk or Activity.Starbase or Activity.Battle))
            return;
        // The system as the host's story makes it (stage 3c item 11: Procyon's world once the Chmmr are free).
        var story = SystemStoryState.Of(_snapshot!.Story, _systems.StoryRules?.Table);
        SolarSystem system = _systems.ForStory(story)[star];
        var font = ThemeDB.FallbackFont;

        // DrawSystem: the star background, the orbits, then the sun and worlds.
        if (_background?.Star != star)
            _background = (star, SystemSprites.StarBackground(system.Star));
        foreach (var stamp in _background.Value.Stamps)
            Sprites.Draw(this, stamp);

        // Players orbiting a world of this system, by world.
        var orbiting = _snapshot!.Ships.Where(s => s.Activity is Activity.Orbit or Activity.Planetside && s.SystemStar == star).ToList();

        if (me.InnerPlanet is int planet)
        {
            WorldDesc pl = system.Planets[planet];
            Color orbitColor = SisScreen.ToColor(SystemLayout.OrbitColors[system.OrbitColor(planet)]);
            SisScreen.Ellipse(this, SystemLayout.InnerPlanetOrbit(pl), orbitColor);
            var (stamps, moons) = _views.Inner(story, star, system, planet);
            foreach (var moon in moons)
                SisScreen.Ellipse(this, SystemLayout.InnerMoonOrbit(moon), orbitColor);

            foreach (var stamp in stamps)
                Sprites.Draw(this, stamp);
            foreach (var stamp in stamps)
            {
                int? moon = stamp.World < 0 ? null : stamp.World;
                Markers(orbiting.Where(s => s.OrbitPlanet == planet && s.OrbitMoon == moon), stamp);
            }
            // UQM's title over the inner system is the planet's name, its message line the star's.
            if (SisScreen.DebugText)
                DrawString(font, new Vector2(8, 18), $"{Names.PlanetName(system.Star, planet)}, {Names.Cluster(system.Star)}"
                    + (moons.Length > 0 ? $" ({moons.Length} moons)" : ""),
                    HorizontalAlignment.Left, -1, 15, Colors.LightBlue);
        }
        else if (me.ZoomRadius > 0)   // (none: a bad snapshot's, not drawn: audit finding F59)
        {
            int zoom = me.ZoomRadius;
            for (int p = 0; p < system.Planets.Count; ++p)
                SisScreen.Ellipse(this, SystemLayout.OuterOrbit(system.Planets[p], zoom),
                    SisScreen.ToColor(SystemLayout.OrbitColors[system.OrbitColor(p)]));

            var outer = _views.Outer(story, star, system, zoom);
            foreach (var stamp in outer)
                Sprites.Draw(this, stamp);
            foreach (var stamp in outer.Where(s => s.World >= 0))
                Markers(orbiting.Where(s => s.OrbitPlanet == stamp.World), stamp);
            // UQM's message line is the star's name, its title the star's coordinates.
            if (SisScreen.DebugText)
            {
                DrawString(font, new Vector2(8, 18), $"{Names.Cluster(system.Star)}   {system.Star.X / 10.0:0.0} : {system.Star.Y / 10.0:0.0}",
                    HorizontalAlignment.Left, -1, 15, Colors.LightBlue);
                DrawString(font, new Vector2(8, 36), $"zoom {IpGeometry.MaxZoomRadius / zoom}x",
                    HorizontalAlignment.Left, -1, 13, Colors.Gray);
            }
        }

        // The groups of alien ships in this view (stage 3b-1 item 11): each its race's ship's melee icon where
        // ip_group_preprocess puts it at this view's zoom, a re-forming one flashing.
        int groupView = me.InnerPlanet is int gp ? gp + 1 : 0;
        foreach (var g in GroupSnapshot.SeenBy(_snapshot, me.Id))
            if (SystemSprites.Group(g, groupView, me.ZoomRadius) is { } at && GroupLook?.Invoke(g.Race) is { } icon)
                Sprites.Draw(this, icon, at.X, at.Y);

        // Ships in this same view (flying or waiting in a battle; otherwise
        // in the same activity): the flagship's image by facing, with the
        // player's name. As in UQM, no thrust shows outside battle.
        // A ship whose entry into the star still plays is shown in hyperspace until it ends.
        // In the outer system a ship at another zoom (another player's: a ship waiting in a battle, a wreck) is
        // put at this view's (an inner system has one zoom, its own); a wreck lies still, dimmed, and a ship in a
        // battle is said to be.
        foreach (var s in _snapshot.Ships.Where(s => (InFlightOrBattle(me.Activity) ? InFlightOrBattle(s.Activity) : s.Activity == me.Activity)
                     && s.SystemStar == star
                     && s.InnerPlanet == me.InnerPlanet && s.Entry is null))
        {
            double x, y;
            if (me.InnerPlanet is null && s.Id != me.Id && s.ZoomRadius != me.ZoomRadius && me.ZoomRadius > 0)
                (x, y) = At(s.IpX, s.IpY, me.ZoomRadius);
            else
                (x, y) = _motion.TryGetValue(s.Id, out var m) && !s.Wrecked ? m.AtTime(_clock.Time) : (s.ScreenX, s.ScreenY);
            var image = Sprites.Sprites.Image(SystemSheet.Flagship, s.IpFacing);
            if (s.Wrecked)
            {
                var at = new Vector2((float)x - image.HotSpotX, (float)y - image.HotSpotY) * SisScreen.Scale;
                DrawTextureRect(Sprites.Texture(image), new Rect2(at, new Vector2(image.Width, image.Height) * SisScreen.Scale), false, WreckTint);
            }
            else
                Sprites.Draw(this, image, (float)x, (float)y);
            string label = s.Wrecked ? s.Name + " (wreck)" : s.Activity == Activity.Battle ? s.Name + " (battle)" : s.Name;
            DrawString(font, new Vector2((float)x + 6, (float)y - 4) * SisScreen.Scale, label,
                HorizontalAlignment.Left, -1, 14, s.Wrecked ? WreckTint : SisScreen.ShipColor(s, _me));
        }

        // The battles fought in this view, each at its marker (stage 4a item 6), at this view's zoom (an inner
        // system's its own, as InReach measures it).
        int markerZoom = me.InnerPlanet is null ? me.ZoomRadius : IpGeometry.MaxZoomRadius;
        foreach (var b in _snapshot.Markers ?? Array.Empty<BattleMarkerSnapshot>())
        {
            if (b.Star != star || b.InnerPlanet != me.InnerPlanet || markerZoom <= 0)
                continue;
            var (x, y) = At(b.X, b.Y, markerZoom);
            SisScreen.BattleMarker(this, new Vector2((float)x, (float)y) * SisScreen.Scale, Sprites, RaceLook?.Invoke(b.EnemyShip));
        }

        // The leavers' containers in this view (stage 3c item 5), at this view's zoom, as the battles' markers.
        foreach (var c in _snapshot.Containers ?? Array.Empty<ContainerSnapshot>())
        {
            if (c.Star != star || c.InnerPlanet != me.InnerPlanet || markerZoom <= 0)
                continue;
            var (x, y) = At(c.X, c.Y, markerZoom);
            SisScreen.Container(this, new Vector2((float)x, (float)y) * SisScreen.Scale, EdgeMarkers.ContainerName(c));
        }

        // The markers to the other players, wrecks and containers not drawn on this screen (question 12).
        if (me.ZoomRadius > 0 || me.InnerPlanet is not null)
            SisScreen.EdgeMarkers(this, EdgeMarkers.InSystem(_snapshot, me.Id, system, me.InnerPlanet, me.ZoomRadius, _systems.Map,
                Names.Cluster, p => Names.PlanetName(system.Star, p), ArilouCounter?.Invoke(_snapshot) ?? 0));
    }

    /// <summary>A ship's dimmed look once it's a wreck.</summary>
    public static readonly Color WreckTint = new(0.55f, 0.55f, 0.55f, 0.8f);

    // A place in the system (IP units) on this view's screen at its zoom.
    private static (double X, double Y) At(int ipX, int ipY, int zoomRadius)
    {
        var p = IpGeometry.LocationToDisplay(new IpPoint((short)ipX, (short)ipY), zoomRadius);
        return (p.X, p.Y);
    }

    // Flying in the system, or in a battle there at its marker (its own player sees the battle screen):
    // ships flying and ships in a battle see each other.
    private static bool InFlightOrBattle(Activity a) => a is Activity.OuterSystem or Activity.InnerSystem or Activity.Battle;

    /// <summary>Markers for players orbiting a world, beside its image.</summary>
    private void Markers(IEnumerable<ShipSnapshot> ships, SystemStamp world)
    {
        var image = Sprites!.Sprites.Image(world);
        var at = new Vector2(world.X - image.HotSpotX + image.Width / 2f, world.Y - image.HotSpotY + image.Height / 2f) * SisScreen.Scale;
        float radius = image.Width / 2f * SisScreen.Scale;
        int i = 0;
        foreach (var s in ships)
            SisScreen.OrbitMarker(this, at, radius, SisScreen.ShipColor(s, _me), s.Name, i++);
    }
}

/// <summary>
/// The orbit screen: the world (a placeholder circle), the orbit menu, and
/// in the scan menu the planet report and the scan map with its dots.
/// </summary>
public partial class OrbitView : Control
{
    private readonly SystemCatalog _systems;
    private OrbitMenu? _menu;
    private WorldDesc _world;   // the orbited world, worked out once per visit
    private Func<ScanType, uint> _taken = _ => 0;
    private WorldSnapshot? _snapshot;
    private string _me = "";

    // The layouts in UQM's fonts, made again only when what they show changes.
    private (string Words, DrawnText Text)? _title;
    private (PlanetReport Report, IReadOnlyList<DrawnText> Text)? _report;
    private (IReadOnlyList<OrbitMenuItem> Items, OrbitMenuItem Selected, DrawnMenu Menu)? _menuLayout;

    /// <summary>The names of stars and worlds (set once the content is open, before the game starts).</summary>
    public Names Names { get; set; } = null!;

    /// <summary>UQM's words and fonts for the orbit screen (set with <see cref="Names"/>).</summary>
    public OrbitScreenText? Text { get; set; }

    /// <summary>The worlds' surfaces (set with <see cref="Names"/>).</summary>
    public PlanetSurfaces? Surfaces { get; set; }

    /// <summary>The scan map's dots and cursor, and the lander's gauges (set with <see cref="Names"/>).</summary>
    public PlanetsideSprites? Sprites { get; set; }

    /// <summary>The system's sheets, for the stars behind the world (set with <see cref="Names"/>).</summary>
    public SpriteTextures? SystemSheets { get; set; }

    private (int Star, List<SystemStamp> Stamps)? _background;

    /// <summary>
    /// Whether the giving screen is open over the status area: the menu, which
    /// hasn't the keys meanwhile, isn't drawn (nor its message and keys), so
    /// the giving screen's text has its room; the lander's gauges, while the
    /// site is picked, still are.
    /// </summary>
    public bool MenuCovered { get; set; }

    /// <summary>The roster's status area (stage 4b item 10; set once the content is open): drawn while the Manifest's Roster is open.</summary>
    public RosterPanel? Roster { get; set; }

    private readonly StampTextures _stamps = new();
    private DrawnMenu? _systemMenu;   // the system's menu, nothing lit

    private PlanetSurface? _surface;     // the orbited world's surface, made once per visit
    private ImageTexture? _surfaceMap;
    private readonly Dictionary<ScanType, ImageTexture> _tintedMaps = new();
    private PlanetSphere? _sphere;       // the rotating planet
    private ImageTexture? _sphereTexture;
    private long _sphereStep = -1;
    private Task<OrbitedWorld>? _building;   // the surface and sphere, being made off the main thread
    private static ImageTexture? _shieldHalo;
    private static Image? _shieldImage;
    private Image? _sphereImage;
    private readonly PlaybackClock _clock = new();   // the shared world time the planet turns by
    private long _lastFrame = -1;

    // The planet coming in (PlanetZoom) as the ship enters orbit: the corner it comes from, and the seconds since it
    // was ready to be drawn; null once it's in its place.
    private (int Dx, int Dy, double Seconds)? _zoom;

    /// <summary>
    /// Whether the ship is still coming into orbit: its world being made, or
    /// flying in. UQM's LoadPlanet runs meanwhile: its orbit menu isn't up
    /// yet (the system's menu stays, nothing lit), and "Entering planetary
    /// orbit" stands where the world's map goes.
    /// </summary>
    public bool Arriving => _zoom is not null && (_building is not null || _sphere is not null);

    private bool _flew;   // whether the ship has been seen in flight since the game was started or loaded
    private ImageTexture? _zoomedSphere, _zoomedHalo;

    private readonly FlightClock _flight = new();   // the lander's way there or back
    private LanderSnapshot? _lander;

    public OrbitView(SystemCatalog systems)
    {
        _systems = systems;
        ClipContents = false;
        TextureFilter = TextureFilterEnum.Nearest;   // UQM's fonts, pixel for pixel
        Size = SisScreen.Size;
    }

    public OrbitView() : this(null!)
    {
    }

    /// <summary>
    /// The player's lander while it flies from its ship to the planet or
    /// back (<see cref="LanderPhase.Launching"/>, <see cref="LanderPhase.Returning"/>):
    /// drawn over the planet with its gauges in the menu's place, the scan
    /// not shown, as UQM's PlanetSide draws them; null otherwise.
    /// </summary>
    public LanderSnapshot? Lander
    {
        get => _lander;
        set
        {
            _lander = value;
            if (_snapshot is not null)
                _flight.Follow(value?.Phase, _snapshot);
        }
    }

    /// <summary>The lander's crew still to board it as it warms up: AnimateLanderWarmup takes each from the ship's as they do (DeltaSISGauges (-1, 0, 0)).</summary>
    public int CrewToBoard => _flight.Phase == LanderPhase.Launching && _lander is { } lander && MyHold is { } hold
        ? lander.CrewTaken - LanderFlight.WarmUpAt(_flight.Ticks, lander.CrewTaken, hold.Upgrades).Crew : 0;

    private HoldSnapshot? MyHold => _snapshot?.Ships.FirstOrDefault(s => s.Id == _me)?.Hold;

    /// <summary>Whether a lander flies in <paramref name="phase"/>, seen from orbit.</summary>
    public static bool Flies(LanderPhase? phase) => phase is LanderPhase.Launching or LanderPhase.Returning;

    public void Show(OrbitMenu? menu, Func<ScanType, uint> taken, WorldSnapshot? snapshot, string me)
    {
        // The systems as the host's story makes them (stage 3c item 11: Spathiwa's shield, Procyon's world).
        var systems = _systems.ForStory(SystemStoryState.Of(snapshot?.Story, _systems.StoryRules?.Table));
        if (menu != null && menu != _menu)
        {
            WorldId w = menu.World;
            _world = w.Moon is int m ? systems[w.Star].Moons(w.Planet)[m] : systems[w.Star].Planets[w.Planet];
            _surface = null;
            _sphere = null;
            _sphereStep = -1;
            _surfaceMap = null;
            _tintedMaps.Clear();
            _building = null;
            // From a corner chosen at random; a game loaded in orbit has the planet in its place (LoadPlanet's WaitMode).
            int corner = Random.Shared.Next();
            _zoom = _flew ? (1 - (corner & 1) * 2, 1 - (corner & 2), 0) : null;
            if (menu.Orbit.Report is { } report && Surfaces != null)
            {
                // Made off the main thread (some milliseconds), so entering orbit
                // doesn't hold up a frame; the placeholder shows until it's ready.
                var (system, surfaces, planet, moon) = (systems[w.Star], Surfaces, w.Planet, w.Moon);
                _building = Task.Run(() => surfaces!.Orbited(system, planet, moon, report));
            }
        }
        if (_building is { IsCompleted: true } built)
        {
            _building = null;
            var orbited = built.GetAwaiter().GetResult();   // a failure is thrown here, on the main thread
            _surface = orbited.Surface;
            _sphere = orbited.Sphere;
            _surfaceMap = SurfaceTexture(_surface.Colors);
        }
        if (snapshot != null && snapshot.Frame != _lastFrame)
        {
            _lastFrame = snapshot.Frame;
            _clock.Observe(snapshot.Frame);
        }
        _menu = menu;
        _taken = taken;
        _snapshot = snapshot;
        _me = me;
        _flew |= snapshot?.Ships.FirstOrDefault(s => s.Id == me)?.Activity is Activity.Hyperspace or Activity.OuterSystem or Activity.InnerSystem;
        if (Roster is not null && _systems.StoryRules is { } rules)
            Roster.Update(menu?.Roster, menu?.Fleet, snapshot?.Ships.FirstOrDefault(s => s.Id == me), rules.RaceIndex,
                (long)(Time.GetTicksMsec() * 840 / 1000));
        QueueRedraw();
    }

    // Placeholder colours for the mineral categories (COMMON .. EXOTIC);
    // UQM's come from its content images.
    private static readonly Color[] MineralColors =
    {
        new(0.55f, 0.55f, 1f), new(1f, 0.3f, 0.3f), new(0.7f, 0.7f, 0.7f), new(0.4f, 0.9f, 1f),
        new(0.4f, 1f, 0.4f), new(1f, 0.85f, 0.2f), new(1f, 0.55f, 0.1f), new(0.9f, 0.4f, 1f),
    };

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        DrawRect(new Rect2(Vector2.Zero, Size), Colors.Black);
        if (_menu is null || Text is null)
            return;   // not in orbit, or nothing to draw with (a headless run)
        WorldId w = _menu.World;
        SolarSystem system = _systems.ForStory(SystemStoryState.Of(_snapshot?.Story, _systems.StoryRules?.Table))[w.Star];
        WorldDesc desc = _world;
        OrbitData orbit = _menu.Orbit;

        // The system's stars behind the world, the bar over the map (DrawOrbitalDisplay).
        if (SystemSheets is { } sheets)
        {
            if (_background?.Star != w.Star)
                _background = (w.Star, SystemSprites.StarBackground(system.Star));
            foreach (var stamp in _background.Value.Stamps)
            {
                // Cut at the space's edges: this view isn't clipped, its menu standing beside it.
                var image = sheets.Sprites.Image(stamp);
                var whole = new Rect2(stamp.X - image.HotSpotX, stamp.Y - image.HotSpotY, image.Width, image.Height);
                var seen = whole.Intersection(new Rect2(0, 0, IpGeometry.ScreenWidth, PlanetZoom.ScreenHeight));
                if (seen.HasArea())
                    DrawTextureRectRegion(sheets.Texture(image), new Rect2(seen.Position * SisScreen.Scale, seen.Size * SisScreen.Scale),
                        new Rect2(seen.Position - whole.Position, seen.Size));
            }
        }
        SisScreen.MapBorder(this);

        // The world, above the scan map.
        float mapTop = (IpGeometry.ScreenHeight - Surface.MapHeight) * SisScreen.Scale;
        var centre = new Vector2(PlanetSphere.CenterX, PlanetSphere.CenterY) * SisScreen.Scale;
        float radius = PlanetSphere.Radius * SisScreen.Scale;
        if (_sphere != null)
            DrawSphere();
        else if (_building is null)
            DrawCircle(centre, radius, SisScreen.World(system, desc));
        if (SisScreen.DebugText)
            DrawString(font, new Vector2(8, 60), $"{Names.PlanetOrMoon(system.Star, w.Planet, w.Moon)}, {Names.Cluster(system.Star)}",
                HorizontalAlignment.Left, -1, 13, Colors.Gray);

        // Others orbiting the same world.
        int i = 0;
        foreach (var s in _snapshot?.Ships.Where(s => s.Id != _me && s.Activity is Activity.Orbit or Activity.Planetside && s.SystemStar == w.Star
                     && s.OrbitPlanet == w.Planet && s.OrbitMoon == w.Moon) ?? Enumerable.Empty<ShipSnapshot>())
            SisScreen.OrbitMarker(this, centre, radius, SisScreen.ShipColor(s, _me), s.Name, i++);

        // The lander on its way: over the planet, the scan and the menu not shown.
        if (_flight.Phase is { } phase && _lander is { } lander && Sprites is not null)
        {
            DrawMap(font, mapTop, false);
            DrawFlight(phase, _flight.Ticks, lander);
            return;
        }

        if (_menu.Scan.Visible)
        {
            // PrintCoarseScanPC: the world's title (GetPlanetTitle, in MicroFont) and its readings, while the scan menu's up.
            string titleWords = Names.Title(system, w.Planet, w.Moon);
            if (_title?.Words != titleWords)
                _title = (titleWords, Text.Title(titleWords));
            UqmText.Draw(this, _title.Value.Text, Vector2.Zero, SisScreen.Scale);
            if (orbit.Scan is { } report)
            {
                if (!ReferenceEquals(_report?.Report, report))
                    _report = (report, Text.Report(report));
                foreach (var t in _report.Value.Text)
                    UqmText.Draw(this, t, Vector2.Zero, SisScreen.Scale);
            }
        }
        // UQM shows the surface map below the planet throughout orbit; scans draw over it.
        if (Arriving && Sprites is not null)
        {
            // DrawOrbitalDisplay (DRAW_ORBITAL_WAIT): the picture in the map's place till the world has come in.
            _stamps.Draw(this, Sprites.Image(PlanetsideSheet.OrbitEnter, 0), new Vector2(0, mapTop), 0, 0);
            UqmText.Draw(this, _systemMenu ??= Text.Menu(FlightMenu.FirstPage, 0, highlight: false), SisScreen.StatusOrigin(this), SisScreen.Scale);
            return;
        }
        DrawMap(font, mapTop, _menu.Scan.Visible);
        DrawRoster();
        DrawMenu();
    }

    // AnimateLanderWarmup and AnimateLaunch, or the return's pictures: each over the planet from the space window's
    // corner, and the lander's gauges, its crew boarding one by one before it leaves.
    private void DrawFlight(LanderPhase phase, int ticks, LanderSnapshot lander)
    {
        if (MyHold is not { } hold)
            return;
        bool out_ = phase == LanderPhase.Launching;
        if ((out_ ? LanderFlight.LaunchPicture(ticks, lander.CrewTaken, hold.Upgrades) : LanderFlight.ReturnPicture(ticks)) is int picture)
            _stamps.Draw(this, Sprites!.Image(out_ ? PlanetsideSheet.Launch : PlanetsideSheet.Return, picture), Vector2.Zero, 0, 0);
        DrawGauges(out_ ? LanderGauges.WarmingUp(hold, LanderFlight.WarmUpAt(ticks, lander.CrewTaken, hold.Upgrades))
            : LanderGauges.Draw(lander, hold));
    }

    // The lander's gauges, in the radar's place.
    private void DrawGauges(IEnumerable<SurfaceDraw> gauges)
    {
        var radar = SisScreen.StatusOrigin(this) + new Vector2(SisScreen.RadarX, SisScreen.RadarY) * SisScreen.Scale;
        foreach (var d in gauges)
        {
            if (d.Kind == SurfaceDrawKind.Rectangle)
                DrawRect(new Rect2(radar + new Vector2(d.X, d.Y) * SisScreen.Scale, new Vector2(d.Width, d.Height) * SisScreen.Scale),
                    UqmText.ToColor(d.Color));
            else
                _stamps.Draw(this, Sprites!.Image(d.Sheet, d.Frame), radar, d.X, d.Y);
        }
    }

    // The roster's status area (stage 4b item 10), above the menu box where the status area is, its highlight flashing.
    private void DrawRoster()
    {
        if (Roster?.Texture is not { } texture)
            return;
        var origin = SisScreen.StatusOrigin(this);
        int height = StarbaseScreens.StatusMessageRect.Y + StarbaseScreens.StatusMessageRect.H;
        var region = new Rect2(UqmCanvas.SpaceWidth, 0, UqmCanvas.StatusWidth, height);
        DrawTextureRectRegion(texture, new Rect2(origin, region.Size * SisScreen.Scale), region);
        if (Roster.Flash is { } f && (long)(Time.GetTicksMsec() * 16 / 1000) % 2 == 0)
        {
            var r = new Rect2(f.X, f.Y, f.W, f.H);
            DrawTextureRectRegion(texture, new Rect2(origin + (r.Position - region.Position) * SisScreen.Scale, r.Size * SisScreen.Scale), r,
                new Color(1.5f, 1.5f, 1.5f));
        }
    }

    private void DrawMap(Font font, float mapTop, bool scanning)
    {
        var scan = _menu!.Scan;
        var map = new Rect2(0, mapTop, Size.X, Surface.MapHeight * SisScreen.Scale);
        // The world's surface, as UQM generates and colours it.
        if (_surfaceMap != null)
            DrawTextureRect(_surfaceMap, map, false);
        else
            DrawRect(map, _building is null ? new Color(0.12f, 0.1f, 0.08f) : Colors.Black);
        if (!scanning)
            return;
        if (scan.Tint is ScanType tint)
        {
            // The map is redrawn tinted down to the scan line, as UQM's DrawPlanet
            // does: the tint colour added at half strength (renderTintFrame).
            Color c = SisScreen.ToColor(OrbitScan.TintColors[(int)tint]);
            int line = Math.Min(scan.Line, Surface.MapHeight - 1);
            float lineY = line * SisScreen.Scale;
            if (scan.Line >= 0 && _surface != null)
            {
                if (!_tintedMaps.TryGetValue(tint, out var tinted))
                    _tintedMaps[tint] = tinted = SurfaceTexture(PlanetSurfaces.Tinted(_surface.Colors, OrbitScan.TintColors[(int)tint]));
                DrawTextureRectRegion(tinted,
                    new Rect2(map.Position, new Vector2(map.Size.X, (line + 1) * SisScreen.Scale)),
                    new Rect2(0, 0, SurfaceMap.Width, line + 1));
            }
            if (scan.Sweeping && scan.Line >= 0 && scan.Line < Surface.MapHeight)
                DrawLine(new Vector2(0, mapTop + lineY), new Vector2(Size.X, mapTop + lineY), c, 2);
            // Which scan is drawn, in the scan menu's words (UQM shows only the tint).
            var label = Text!.StarCon.Layout(Text.MenuEntry(tint switch
            {
                ScanType.Mineral => OrbitMenuItem.MineralScan,
                ScanType.Energy => OrbitMenuItem.EnergyScan,
                _ => OrbitMenuItem.BiologicalScan,
            }), IpGeometry.ScreenWidth >> 1, IpGeometry.ScreenHeight - Surface.MapHeight - 3, TextAlign.Center);
            UqmText.Draw(this, new DrawnText(Text.StarCon, label, OrbitScan.TextColors[(int)tint]), Vector2.Zero, SisScreen.Scale);
        }

        foreach (var dot in scan.Dots(_taken))
        {
            if (Sprites != null)
            {
                // UQM's dot images (MiscDataFrame), filled with the sweep's flash.
                int frame = PlanetsideScreen.DotFrame(dot.Scan, dot.Info, dot.Frame, _systems.Generator.Types.ElementCategory);
                _stamps.Draw(this, Sprites.Image(PlanetsideSheet.MiscData, frame), map.Position, dot.Info.X, dot.Info.Y, dot.Flash);
                continue;
            }
            var at = map.Position + new Vector2(dot.Info.X + 0.5f, dot.Info.Y + 0.5f) * SisScreen.Scale;
            float r = (1f + dot.Frame) * SisScreen.Scale * 0.6f;
            Color c = dot.Flash is { } f ? SisScreen.ToColor(f) : dot.Scan switch
            {
                ScanType.Mineral => MineralColors[_systems.Generator.Types.ElementCategory(dot.Info.Type)],
                ScanType.Energy => new Color(1f, 0.35f, 0.35f),
                _ => new Color(0.4f, 1f, 0.4f),
            };
            DrawCircle(at, r, c);
        }
        // Picking the landing site: its cursor, flashing (flashPlanetLocation).
        if (_menu.Picking && _menu.Site is { } site && Sprites != null)
        {
            var (cx, cy) = site.Cursor;
            _stamps.Draw(this, Sprites.Image(PlanetsideSheet.MiscData, PlanetsideScreen.CursorFrame), map.Position, cx, cy,
                site.FlashColor);
        }
    }

    private void DrawMenu()
    {
        // UQM's PC menu box (DrawPCMenu, in the status area's coordinates).
        if (MenuCovered && !_menu!.Picking)
            return;
        var items = _menu!.Items;
        if (!ReferenceEquals(_menuLayout?.Items, items) || _menuLayout.Value.Selected != _menu.Selected)
            _menuLayout = (items, _menu.Selected, Text!.Menu(items, items.ToList().IndexOf(_menu.Selected)));
        var menu = _menuLayout.Value.Menu;
        var origin = SisScreen.StatusOrigin(this);
        if (_menu.CargoOpen && Sprites != null && MyHold is { } cargo)
        {
            // The Manifest's cargo display, in the status area (DrawCargoStrings),
            // the selected category's description in the status message box (DrawStatusMessage).
            var icon = Sprites.Image(PlanetsideSheet.MiscData, Crateris.Core.Content.ContactShapes.FirstMineralFrame + 3);
            foreach (var d in CargoDisplay.Draw(cargo, _menu.CargoSelected, _systems.Generator.Types.CategoryWorth,
                         (icon.Width, icon.Height), Text!.Cargo(0), Text.Cargo(1)))
                _stamps.Draw(this, origin, d, Sprites, Text);
            UqmText.Draw(this, menu, origin, SisScreen.Scale);
            UqmText.Draw(this, Text.StatusMessage(Text.Cargo(2 + _menu.CargoSelected)), origin, SisScreen.Scale);
        }
        else if (_menu.Picking && Sprites != null && MyHold is { } hold)
        {   // while the site is picked: the gauges in the menu's place (InitLander), the landing's fuel in the date's (drawLandingFuelUsage)
            DrawGauges(LanderGauges.Idle(hold));
            if (!MenuCovered)
                UqmText.Draw(this, Text.LandingFuel(_menu.LandingFuel), origin, SisScreen.Scale);
        }
        else
            UqmText.Draw(this, menu, origin, SisScreen.Scale);
    }

    /// <summary>Local time passes: the planet turns by the shared world time, smoothed as the ships are.</summary>
    public void Advance(double seconds)
    {
        _clock.Advance(seconds);
        if (_zoom is { } z && _sphere is not null && Visible)
            _zoom = PlanetZoom.At(z.Seconds + seconds, z.Dx, z.Dy) is null ? null : z with { Seconds = z.Seconds + seconds };
        _flight.Advance(seconds);
    }

    /// <summary>
    /// The old game's frames forgotten (the host's load in the session,
    /// stage 6a item 4): the planet's clock takes the loaded game's frames,
    /// which start again from the save's.
    /// </summary>
    public void Reset()
    {
        _lastFrame = -1;
        _clock.Reset();
        _sphereStep = -1;
        _flew = false;
    }

    // The rotating planet as UQM draws it (DrawPlanetSphere): the sphere, then the
    // shield's halo over it, centred at (SIS_SCREEN_WIDTH / 2, PLANET_ORG_Y), each
    // frame's hot spot one pixel past its radius. It turns one map column every
    // PLANET_ROTATION_RATE, by the shared world time (PlanetSphere.StepAt), so every
    // player at the world sees the same face.
    private void DrawSphere()
    {
        long steps = PlanetSphere.StepAt(_clock.Time);
        if (steps != _sphereStep)
        {
            _sphereImage = Image.CreateFromData(PlanetSphere.Diameter, PlanetSphere.Diameter, false, Image.Format.Rgba8,
                _sphere!.Render(_sphere.Offset(steps)));
            if (_sphereTexture == null)
                _sphereTexture = ImageTexture.CreateFromImage(_sphereImage);
            else
                _sphereTexture.Update(_sphereImage);
            _sphereStep = steps;
        }
        // Coming in as the ship enters orbit (ZoomInPlanetSphere): made smaller at UQM's own resolution, as UQM does.
        var zoomed = _zoom is { } z ? PlanetZoom.At(z.Seconds, z.Dx, z.Dy) : null;
        var (scale, x, y) = zoomed ?? (1.0, PlanetSphere.CenterX, PlanetSphere.CenterY);
        DrawBall(zoomed is null ? _sphereTexture! : _zoomedSphere = Smaller(_sphereImage!), PlanetSphere.Radius + 1, PlanetSphere.Diameter);
        if (_menu!.Shielded)
        {
            _shieldImage ??= Image.CreateFromData(PlanetSphere.ShieldDiameter, PlanetSphere.ShieldDiameter,
                false, Image.Format.Rgba8, PlanetSphere.ShieldHalo());
            _shieldHalo ??= ImageTexture.CreateFromImage(_shieldImage);
            DrawBall(zoomed is null ? _shieldHalo : _zoomedHalo = Smaller(_shieldImage), PlanetSphere.ShieldRadius + 1, PlanetSphere.ShieldDiameter);
        }

        // The picture at the zoom's scale (kept in a field till the next is drawn: the drawing refers to it).
        ImageTexture Smaller(Image image)
        {
            using var small = (Image)image.Duplicate();
            int size = Math.Max(1, (int)Math.Round(image.GetWidth() * scale));
            small.Resize(size, size, Image.Interpolation.Trilinear);
            return ImageTexture.CreateFromImage(small);
        }

        // A square picture about the planet's middle, what's off the scan screen (PlanetContext) cut away.
        void DrawBall(ImageTexture texture, int hotSpot, int size)
        {
            int side = zoomed is null ? size : texture.GetWidth();
            var whole = new Rect2(x - (int)Math.Round(hotSpot * scale), y - (int)Math.Round(hotSpot * scale), side, side);
            var seen = whole.Intersection(new Rect2(0, 0, IpGeometry.ScreenWidth, zoomed is null ? IpGeometry.ScreenHeight : PlanetZoom.ScreenHeight));
            if (!seen.HasArea())
                return;
            DrawTextureRectRegion(texture, new Rect2(seen.Position * SisScreen.Scale, seen.Size * SisScreen.Scale),
                new Rect2(seen.Position - whole.Position, seen.Size));
        }
    }

    private static ImageTexture SurfaceTexture(Rgb[] colors)
    {
        var data = new byte[colors.Length * 3];
        for (int i = 0; i < colors.Length; ++i)
        {
            data[i * 3] = colors[i].R;
            data[i * 3 + 1] = colors[i].G;
            data[i * 3 + 2] = colors[i].B;
        }
        return ImageTexture.CreateFromImage(Image.CreateFromData(SurfaceMap.Width, SurfaceMap.Height, false, Image.Format.Rgb8, data));
    }
}
