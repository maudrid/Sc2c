// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (planets/planets.c DoPlanetOrbit and
// PlanetOrbitMenu; planets/scan.c ScanSystem, DoScan, ScanPlanet,
// DrawScannedStuff and GeneratePlanetSide; menu.c DoMenuChooser,
// NextMenuState, PreviousMenuState and the PC menu layout),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.World;

namespace Crateris.Core.Systems;

/// <summary>An entry of the orbit screen's menus, in UQM's PC menu order.</summary>
public enum OrbitMenuItem
{
    // The orbit menu (PM_ALT_SCAN .. PM_ALT_NAVIGATE).
    Scan, Starmap, Manifest, GameMenu, Navigate,
    // The manifest (PM_ALT_CARGO .. PM_ALT_EXIT_MANIFEST).
    Cargo, Devices, Roster, ExitManifest,
    // The scan menu (PM_ALT_MSCAN .. PM_ALT_EXIT_SCAN).
    MineralScan, EnergyScan, BiologicalScan, AutoScan, DispatchLander, ExitScan,
}

/// <summary>The menu keys (UQM's KEY_MENU_*).</summary>
public enum MenuKey { Up, Down, Left, Right, Select, Cancel, PageUp, PageDown }

/// <summary>What a key did.</summary>
public enum MenuOutcome
{
    /// <summary>Nothing (a key the menu ignores here).</summary>
    None,
    /// <summary>The cursor moved, or a menu opened or closed.</summary>
    Moved,
    /// <summary>UQM refuses this here (MENU_SOUND_FAILURE): scanning a shielded world, landing on a gas giant.</summary>
    Refused,
    /// <summary>The entry works in a later stage (a guest's roster).</summary>
    NotYet,
    /// <summary>A scan started (see <see cref="OrbitMenu.Scan"/>).</summary>
    ScanStarted,
    /// <summary>A key during a scan finished the scan type being drawn.</summary>
    ScanSkipped,
    /// <summary>Navigate: leave orbit. The client tells the host.</summary>
    LeaveOrbit,
    /// <summary>Dispatch lander: the landing site picker opened (<see cref="OrbitMenu.Site"/>).</summary>
    PickingSite,
    /// <summary>A landing site was picked: the lander goes down at <see cref="OrbitMenu.Site"/>. The client tells the host.</summary>
    Dispatch,
    /// <summary>In the cargo display, select: a unit of the selected category goes overboard (<see cref="ShipMenu.CargoSelected"/>). The client tells the host.</summary>
    DiscardCargo,

    /// <summary>In the Devices list, select: the device lit is used (<see cref="ShipMenu.DeviceList"/>, <see cref="ShipMenu.DeviceCursor"/>; stage 3c item 8). The client asks the host, which says what came of it.</summary>
    UseDevice,

    /// <summary>The hyperspace or system menu's Navigate: the menu closes, back to flight (<see cref="FlightMenu"/>).</summary>
    CloseMenu,

    /// <summary>Game menu: the game menu opens over the menu (stage 6a item 3: <see cref="Systems.GameMenu"/>).</summary>
    GameMenu,

    /// <summary>Starmap: the star map opens over the menu (stage 6b item 7: the session's map, <see cref="Hyperspace.StarMapScreen"/>).</summary>
    StarMap,
}

/// <summary>
/// The orbit screen's menus and scans for one visit to a world, as UQM's
/// PC menus work them: the orbit menu (Scan, Starmap, Manifest, Game menu,
/// Navigate), the manifest (Cargo, Devices, Roster, Exit) and the scan menu
/// (Mineral, Energy, Biological, Auto, Dispatch lander, Exit). The cursor
/// wraps round. Entries for later stages are there and say so. The
/// Manifest is <see cref="ShipMenu"/>'s, shared with the hyperspace and
/// system menus (<see cref="FlightMenu"/>, stage 3c item 8).
///
/// This is the player's own screen: nothing here goes to the host except
/// leaving orbit. Scans aren't stored (as in UQM): a scan shows the nodes
/// left at that moment, given by the host's taken-node masks, and shown
/// nodes another player takes disappear (<see cref="Dots"/>).
/// </summary>
public sealed class OrbitMenu : ShipMenu
{
    private static readonly OrbitMenuItem[] OrbitPage =
        { OrbitMenuItem.Scan, OrbitMenuItem.Starmap, OrbitMenuItem.Manifest, OrbitMenuItem.GameMenu, OrbitMenuItem.Navigate };
    private static readonly OrbitMenuItem[] ScanPage =
    {
        OrbitMenuItem.MineralScan, OrbitMenuItem.EnergyScan, OrbitMenuItem.BiologicalScan,
        OrbitMenuItem.AutoScan, OrbitMenuItem.DispatchLander, OrbitMenuItem.ExitScan,
    };

    private readonly OrbitData _orbit;
    private LandingSite? _site;

    public OrbitMenu(WorldId world, OrbitData orbit)
    {
        if (!orbit.Entered)
            throw new ArgumentException($"{world} can't be orbited", nameof(orbit));
        World = world;
        _orbit = orbit;
        Scan = new OrbitScan(orbit.Nodes);
    }

    /// <summary>The world orbited.</summary>
    public WorldId World { get; }

    /// <summary>Where the landing site starts on the scan map, the middle if null (testing: --start-site).</summary>
    public (int X, int Y)? SiteStart { get; init; }

    /// <summary>What entering orbit gave: the planet report and the nodes.</summary>
    public OrbitData Orbit => _orbit;

    /// <summary>The entries of the open menu, in order.</summary>
    public override IReadOnlyList<OrbitMenuItem> Items => Page switch
    {
        MenuPage.Orbit => OrbitPage,
        MenuPage.Manifest => ManifestPage,
        _ => ScanPage,
    };

    /// <summary>The scan display (shown while the scan menu is open).</summary>
    public OrbitScan Scan { get; }

    /// <summary>A shielded world can't be scanned (PLANET_SHIELDED).</summary>
    public bool Shielded => _orbit.Nodes is null;

    /// <summary>The lander can't go down to a gas giant (GAS_GIANT_ATMOSPHERE).</summary>
    public bool GasGiant => _orbit.Report?.AtmoDensity == PlanetInfo.GasGiantAtmosphere;

    /// <summary>
    /// The landing site, from opening the scan menu (ScanSystem puts it in
    /// the middle of the map) until it closes; null while the scan menu is
    /// shut, and on a world the lander can't go down to.
    /// </summary>
    public LandingSite? Site => _site;

    /// <summary>Whether the landing site is being picked: the scan map shows the cursor and the fuel the landing costs.</summary>
    public bool Picking { get; private set; }

    /// <summary>The fuel a landing here costs, in 1/100 units (shown while picking).</summary>
    public uint LandingFuel => _orbit.Report is { } r ? Landing.FuelNeeded(r) : 0;

    /// <summary>Why Dispatch lander was last refused, for the message (<see cref="MenuOutcome.Refused"/>).</summary>
    public DispatchRefusal LastRefusal { get; private set; }

    /// <summary>
    /// The menu sounds in force (stage 6c item 7): select alone while a
    /// landing site is picked (scan.c's PickPlanetSide), none for the key
    /// that cuts a scan's sweep short (WaitForAnyButtonUntil), else as any
    /// ship menu's.
    /// </summary>
    public override Session.MenuPair SoundPair =>
        Picking ? Session.MenuPair.SelectOnly : Scan.Sweeping ? Session.MenuPair.None : base.SoundPair;

    /// <summary>
    /// One key press. <paramref name="taken"/> gives the host's current
    /// taken-node mask for a scan type of this world; it's read when a scan
    /// starts. <paramref name="kit"/> gives the ship's fuel, landers and
    /// crew as the host last said, for Dispatch lander's checks; without
    /// it only the world is checked.
    /// </summary>
    public MenuOutcome Press(MenuKey key, Func<ScanType, uint> taken, Func<(uint Fuel, int Landers, int Crew)?>? kit = null)
    {
        if (Picking)
        {
            // DoPickPlanetSide: select lands, cancel goes back to the scan
            // menu with the site kept; the direction keys move the site
            // while held (Advance), not by presses.
            if (key is MenuKey.Select or MenuKey.Cancel)
            {
                Picking = false;
                return key == MenuKey.Select ? MenuOutcome.Dispatch : MenuOutcome.Moved;
            }
            return MenuOutcome.None;
        }
        if (PressManifest(key) is { } manifest)
            return manifest;
        if (Scan.Sweeping)
        {
            // WaitForAnyButtonUntil: any key finishes the scan being drawn.
            Scan.Skip();
            AfterScan();
            return MenuOutcome.ScanSkipped;
        }
        switch (key)
        {
            case MenuKey.Up:
            case MenuKey.Left:
            case MenuKey.Down:
            case MenuKey.Right:
                return Step(key);
            case MenuKey.Cancel:
                return Cancel();
            case MenuKey.Select:
                return Choose(taken, kit);
        }
        return MenuOutcome.None;
    }

    /// <summary>Time passes (draws the scan line by line; while picking, moves the landing site by the keys held).</summary>
    public void Advance(double seconds, HeldKeys held = HeldKeys.None)
    {
        if (Picking)
            _site!.Advance(seconds, held);
        Scan.Advance(seconds);
        AfterScan();
    }

    // DoScan: once an auto scan is done, the cursor moves to Dispatch lander.
    private void AfterScan()
    {
        if (!Scan.AutoFinished)
            return;
        Scan.AutoFinished = false;
        if (Page == MenuPage.Scan)
            Cursor = IndexOf(ScanPage, OrbitMenuItem.DispatchLander);
    }

    private MenuOutcome Cancel()
    {
        switch (Page)
        {
            case MenuPage.Scan:
                CloseScan();
                return MenuOutcome.Moved;
            case MenuPage.Manifest:
                Open(MenuPage.Orbit, OrbitMenuItem.Manifest);
                return MenuOutcome.Moved;
            default:
                return MenuOutcome.None;   // DoPlanetOrbit ignores cancel
        }
    }

    private MenuOutcome Choose(Func<ScanType, uint> taken, Func<(uint Fuel, int Landers, int Crew)?>? kit)
    {
        OrbitMenuItem item = Selected;
        if (ChooseManifest(item) is { } manifest)
            return manifest;
        switch (item)
        {
            case OrbitMenuItem.Scan:
                // ScanSystem: the cursor starts on Auto, and what was found
                // earlier in this visit is shown again.
                Open(MenuPage.Scan, OrbitMenuItem.AutoScan);
                Scan.ShowFound();
                _site = Landing.World(_orbit) == DispatchRefusal.None ? new LandingSite(SiteStart) : null;
                return MenuOutcome.Moved;
            case OrbitMenuItem.Navigate:
                return MenuOutcome.LeaveOrbit;
            case OrbitMenuItem.GameMenu:
                return MenuOutcome.GameMenu;   // GameOptions (stage 6a item 3)
            case OrbitMenuItem.Starmap:
                return MenuOutcome.StarMap;   // planets.c's STARMAP (stage 6b item 7)
            case OrbitMenuItem.ExitScan:
                CloseScan();
                return MenuOutcome.Moved;
            case OrbitMenuItem.DispatchLander:
            {
                // DoScan: the world first, then the fuel, a lander and crew.
                LastRefusal = kit?.Invoke() is { } k
                    ? Landing.Check(_orbit, k.Fuel, k.Landers, k.Crew)
                    : Landing.World(_orbit);
                if (LastRefusal != DispatchRefusal.None)
                    return MenuOutcome.Refused;
                Picking = true;
                Scan.ShowFound();   // PickPlanetSide: the plain map (DrawPlanet (0, BLACK_COLOR)) with everything found
                _site!.BeginPick();
                return MenuOutcome.PickingSite;
            }
            case OrbitMenuItem.MineralScan:
            case OrbitMenuItem.EnergyScan:
            case OrbitMenuItem.BiologicalScan:
            case OrbitMenuItem.AutoScan:
                if (Shielded)
                    return MenuOutcome.Refused;
                Scan.Start(item == OrbitMenuItem.AutoScan ? null : (ScanType)(item - OrbitMenuItem.MineralScan), taken);
                return MenuOutcome.ScanStarted;
            default:
                return MenuOutcome.NotYet;
        }
    }

    private void CloseScan()
    {
        Scan.Hide();
        _site = null;
        Open(MenuPage.Orbit, OrbitMenuItem.Scan);
    }
}

/// <summary>A node as drawn on the scan map.</summary>
/// <param name="Frame">
/// The dot's image: for minerals 0..4 within its category's five sizes,
/// for energy and life 0..3 (UQM's NUM_SCANDOT_TRANSITIONS images).
/// </param>
/// <param name="Flash">While the scan line has just passed it, the flash colour; null once drawn normally.</param>
public readonly record struct ScanDot(ScanType Scan, int Node, SurfaceNode Info, int Frame, Rgb? Flash);

/// <summary>
/// The scan map for one visit to a world: which scan types have been done
/// (and what they found), the line-by-line sweep of the scan being drawn,
/// and the dots to draw (ScanPlanet and DrawScannedStuff).
/// </summary>
public sealed class OrbitScan
{
    /// <summary>NUM_FLASH_COLORS: lines a dot flashes for after the scan line reaches it.</summary>
    public const int FlashLines = 8;

    /// <summary>SCAN_LINES: the map's lines, then the flashing, then the final frame.</summary>
    public const int Lines = Surface.MapHeight + FlashLines + 1;

    /// <summary>UQM's clock ticks a second (ONE_SECOND).</summary>
    public const int TicksPerSecond = 840;

    /// <summary>SCAN_LINE_WAIT: ticks a line (SCAN_DURATION, 7/4 of a second, over SCAN_LINES).</summary>
    public const int TicksPerLine = TicksPerSecond * 7 / 4 / Lines;

    /// <summary>NUM_SCANDOT_TRANSITIONS: images in an energy or life dot's flash and animation.</summary>
    public const int DotTransitions = 4;

    /// <summary>The scan line colours of the map, by scan type (SCAN_*_TINT_COLOR).</summary>
    public static readonly IReadOnlyList<Rgb> TintColors = new[]
    {
        Rgb.From15(0x1F, 0x00, 0x00),                                         // BRIGHT_RED_COLOR
        Rgb.From15(0x1F, 0x1F, 0x1F),                                         // WHITE_COLOR
        Rgb.From15(0x00, 0x1F, 0x00),                                         // BRIGHT_GREEN_COLOR
    };

    /// <summary>The scan names' colours, by scan type (SCAN_*_TEXT_COLOR).</summary>
    public static readonly IReadOnlyList<Rgb> TextColors = new[]
    {
        Rgb.From15(0x13, 0x00, 0x00),
        Rgb.From15(0x0C, 0x0C, 0x0C),
        Rgb.From15(0x00, 0x0E, 0x00),
    };

    private readonly SurfaceNodes? _nodes;
    private readonly IReadOnlyList<(int Node, SurfaceNode Info)>?[] _found = new IReadOnlyList<(int, SurfaceNode)>?[3];
    private readonly Queue<ScanType> _queue = new();
    private bool _auto;
    private int _ticks;
    private double _carry;
    private Func<ScanType, uint>? _takenAt;

    public OrbitScan(SurfaceNodes? nodes) => _nodes = nodes;

    /// <summary>Whether the map is showing (the scan menu is open).</summary>
    public bool Visible { get; private set; }

    /// <summary>The scan type being drawn or last drawn; null for the plain map (after an auto scan, or none yet).</summary>
    public ScanType? Tint { get; private set; }

    /// <summary>Whether a scan is being drawn line by line.</summary>
    public bool Sweeping => Current is not null;

    /// <summary>The scan type being drawn line by line.</summary>
    public ScanType? Current { get; private set; }

    /// <summary>
    /// The last line drawn (0 to <see cref="Lines"/> - 1), -1 before the
    /// first wait of a scan; the last line once a scan is done.
    /// </summary>
    public int Line { get; private set; } = Lines - 1;

    /// <summary>Whether the auto scan has just finished all three types (the menu then moves to Dispatch lander).</summary>
    internal bool AutoFinished { get; set; }

    /// <summary>Whether a scan type has been done this visit.</summary>
    public bool Found(ScanType scan) => _found[(int)scan] is not null;

    internal void ShowFound()
    {
        Visible = true;
        Tint = null;
    }

    internal void Hide()
    {
        Visible = false;
        Tint = null;
    }

    /// <summary>
    /// Starts one scan type, or all three in turn (auto scan, null). Each
    /// type finds the nodes left when its sweep starts.
    /// </summary>
    internal void Start(ScanType? scan, Func<ScanType, uint> taken)
    {
        if (_nodes is null)
            throw new InvalidOperationException("a shielded world can't be scanned");
        _queue.Clear();
        _auto = scan is null;
        if (scan is ScanType one)
            _queue.Enqueue(one);
        else
        {
            _queue.Enqueue(ScanType.Mineral);
            _queue.Enqueue(ScanType.Energy);
            _queue.Enqueue(ScanType.Biological);
        }
        _takenAt = taken;
        Visible = true;
        Next();
    }

    private void Next()
    {
        if (_queue.Count == 0)
        {
            Current = null;
            Line = Lines - 1;
            if (_auto)
            {
                Tint = null;   // the auto scan ends on the plain map with everything found
                AutoFinished = true;
                _auto = false;
            }
            return;
        }
        ScanType scan = _queue.Dequeue();
        _found[(int)scan] = PlanetWorldState.Remaining(_takenAt!(scan), NodesOf(scan));
        Current = scan;
        Tint = scan;
        Line = -1;   // ScanPlanet draws line i after (i + 1) waits
        _ticks = 0;
        _carry = 0;
    }

    /// <summary>A key during the sweep: the scan type being drawn is drawn finished, and the next starts.</summary>
    internal void Skip()
    {
        if (Current is null)
            return;
        Next();
    }

    internal void Advance(double seconds)
    {
        if (Current is null)
            return;
        _carry += seconds * TicksPerSecond;
        int whole = (int)_carry;
        _carry -= whole;
        _ticks += whole;
        // Line i is drawn once (i + 1) line waits have passed; the scan
        // type ends as its last line is drawn.
        while (Current is not null && _ticks >= (Line + 2) * TicksPerLine)
        {
            Line++;
            if (Line == Lines - 1)
            {
                int over = _ticks - Lines * TicksPerLine;
                Next();
                _ticks = Current is null ? 0 : over;
            }
        }
    }

    private IReadOnlyList<SurfaceNode> NodesOf(ScanType scan) => scan switch
    {
        ScanType.Mineral => _nodes!.Minerals,
        ScanType.Energy => _nodes!.Energy,
        _ => _nodes!.Life,
    };

    /// <summary>
    /// The dots to draw now. Only found nodes still on the surface are
    /// drawn (<paramref name="taken"/> is the host's current mask, so a
    /// node taken since the scan disappears). While a scan type is drawn
    /// or shown tinted, only its dots are; otherwise all found ones.
    /// </summary>
    public IEnumerable<ScanDot> Dots(Func<ScanType, uint> taken)
    {
        if (!Visible)
            yield break;
        for (int s = 0; s < 3; ++s)
        {
            var scan = (ScanType)s;
            if (_found[s] is not { } found || (Tint is { } t && t != scan))
                continue;
            uint mask = taken(scan);
            foreach (var (node, info) in found)
            {
                if (node < PlanetWorldState.MaxNodes && (mask & (1u << node)) != 0)
                    continue;
                int final = FinalFrame(scan, info);
                if (Current != scan)
                {
                    yield return new ScanDot(scan, node, info, final, null);
                    continue;
                }
                int dy = Line - info.Y;
                if (dy < 0)
                    continue;   // the line hasn't reached it
                if (dy >= FlashLines)
                {
                    yield return new ScanDot(scan, node, info, final, null);
                    continue;
                }
                // Flash from white towards the scan's contrast colour,
                // growing from the smallest image to the node's size.
                byte grad = (byte)(0xFF - 0xFF * dy / (FlashLines - 1));
                Rgb c = scan switch
                {
                    ScanType.Mineral => new Rgb(grad, 0xFF, 0xFF),
                    ScanType.Energy => new Rgb(0xFF, grad, grad),
                    _ => new Rgb(0xFF, grad, 0xFF),
                };
                yield return new ScanDot(scan, node, info, Math.Min(dy, final), c);
            }
        }
    }

    /// <summary>
    /// A dot's normal image. Minerals: the deposit's size class plus one
    /// (GeneratePlanetSide: LOBYTE (density) + 1) within the category's
    /// five images; energy and life: the last transition.
    /// </summary>
    public static int FinalFrame(ScanType scan, SurfaceNode info) =>
        scan == ScanType.Mineral ? (info.Density & 0xFF) + 1 : DotTransitions - 1;
}

/// <summary>
/// The Manifest's Devices list (devices.c's DevicesMenu and
/// DoManipulateDevices): the player's own ship's devices and the shared
/// ones (stage 3c item 5), the one lit
/// (CurState) and the first of the five rows shown (topIndex). Up and
/// left go back one, down and right on one, page up and down by a screen,
/// within the list; the rows shown follow the cursor a page at a time.
/// Select uses the device lit (<see cref="MenuOutcome.UseDevice"/>: the
/// host says what came of it, stage 3c item 8); cancel closes it.
/// </summary>
public sealed class DevicesMenu
{
    public DevicesMenu(IReadOnlyList<int> list)
    {
        if (list.Count == 0)
            throw new ArgumentException("DevicesMenu opens only with a device aboard", nameof(list));
        List = list;
    }

    public IReadOnlyList<int> List { get; }

    public int Cursor { get; private set; }

    public int Top { get; private set; }

    /// <summary>The list with other devices: the cursor on the same device if it's there, else where it was, within the list; its page shown.</summary>
    public DevicesMenu With(IReadOnlyList<int> list)
    {
        int at = list.ToList().IndexOf(List[Cursor]);
        int cursor = at >= 0 ? at : Math.Min(Cursor, list.Count - 1);
        return new DevicesMenu(list) { Cursor = cursor, Top = cursor - cursor % Story.DeviceTable.VisibleRows };
    }

    /// <summary>Whether cancel closed it.</summary>
    public bool Left { get; private set; }

    public MenuOutcome Press(MenuKey key)
    {
        switch (key)
        {
            case MenuKey.Cancel:
                Left = true;
                return MenuOutcome.Moved;
            case MenuKey.Select:
                return MenuOutcome.UseDevice;
        }
        int state = Cursor + key switch
        {
            MenuKey.Up or MenuKey.Left => -1,
            MenuKey.Down or MenuKey.Right => 1,
            MenuKey.PageDown => Story.DeviceTable.VisibleRows,
            MenuKey.PageUp => -Story.DeviceTable.VisibleRows,
            _ => 0,
        };
        state = Math.Clamp(state, 0, List.Count - 1);
        int top = Top;
        if (state < top || state >= top + Story.DeviceTable.VisibleRows)
            top = state - state % Story.DeviceTable.VisibleRows;
        if (state == Cursor)
            return MenuOutcome.None;
        (Cursor, Top) = (state, top);
        return MenuOutcome.Moved;
    }
}
