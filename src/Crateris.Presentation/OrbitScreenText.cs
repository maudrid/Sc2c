// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/planets/scan.c
// PrintCoarseScanPC, PrintScanTitlePC; src/uqm/menu.c DrawPCMenu,
// DrawPCMenuFrame, DrawMenuStateStrings; src/uqm/colors.h; src/uqm/confirm.c
// DrawConfirmationWindow; src/libs/graphics/widgets.c DrawShadowedBox),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Globalization;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>Text to draw: laid out in a font, in a colour.</summary>
public sealed record DrawnText(UqmFont Font, TextLayout Layout, Rgb Color);

/// <summary>A filled rectangle (or, with <see cref="Outline"/>, its one-pixel outline) to draw.</summary>
public sealed record DrawnRect(int X, int Y, int Width, int Height, Rgb Color, bool Outline = false);

/// <summary>A PC menu as DrawPCMenu draws it: rectangles first, then the entries' text.</summary>
public sealed record DrawnMenu(IReadOnlyList<DrawnRect> Rects, IReadOnlyList<DrawnText> Texts);

/// <summary>
/// The orbit screen's words as UQM's PC version draws them, in UQM's
/// fonts and colours and at UQM's positions (in UQM pixels): the title and
/// the coarse scan report (PlanetContext, the space screen above the scan
/// map), and the PC menus (the status area's menu box).
/// </summary>
public sealed class OrbitScreenText
{
    /// <summary>SCAN_LEADING_PC: the report's line spacing.</summary>
    public const int ScanLeading = 14;
    public const int LeftSideX = 5;                             // LEFT_SIDE_BASELINE_X_PC
    public const int RightSideX = IpGeometry.ScreenWidth - 75;  // RIGHT_SIDE_BASELINE_X_PC
    public const int ScanBaselineY = 40;                        // SCAN_BASELINE_Y_PC

    /// <summary>PC_MENU_HEIGHT: one menu entry.</summary>
    public const int MenuEntryHeight = 8;

    /// <summary>The first PC menu entry for the orbit screen (PM_ALT_SCAN in menustat.h); the others follow it in <see cref="OrbitMenuItem"/>'s order.</summary>
    public const int PmAltScan = 39;

    public static readonly Rgb TitleColor = Rgb.From15(0x00, 0x00, 0x15);           // SCAN_PC_TITLE_COLOR
    public static readonly Rgb InfoColor = Rgb.From15(0x0F, 0x00, 0x19);            // SCAN_INFO_COLOR
    public static readonly Rgb MenuAreaColor = Rgb.From15(0x0A, 0x0A, 0x0A);        // DrawMenuStateStrings' fill
    public static readonly Rgb MenuBackground = Rgb.From15(0x00, 0x00, 0x15);       // PCMENU_BACKGROUND_COLOR
    public static readonly Rgb MenuTopLeftBorder = Rgb.From15(0x0F, 0x0F, 0x0F);    // PCMENU_TOP_LEFT_BORDER_COLOR
    public static readonly Rgb MenuBottomRightBorder = Rgb.From15(0x06, 0x06, 0x06); // PCMENU_BOTTOM_RIGHT_BORDER_COLOR
    public static readonly Rgb MenuText = Rgb.From15(0x00, 0x15, 0x15);             // PCMENU_TEXT_COLOR
    public static readonly Rgb MenuSelectedText = Rgb.From15(0x0A, 0x1F, 0x1F);     // PCMENU_SELECTION_TEXT_COLOR
    public static readonly Rgb MenuSelectedBackground = Rgb.From15(0x0A, 0x0A, 0x1F); // PCMENU_SELECTION_BACKGROUND_COLOR

    /// <summary>
    /// The bar between the space above and the scan map, in the space
    /// window's pixels (DrawPlanetSurfaceBorder): MAP_BORDER_HEIGHT high,
    /// its top line SIS_BOTTOM_RIGHT_BORDER_COLOR, its bottom one
    /// SIS_LEFT_BORDER_COLOR. (Its lines at the map's sides are the frame's own.)
    /// </summary>
    public static readonly IReadOnlyList<DrawnRect> MapBorder = new[]
    {
        new DrawnRect(0, MapTop - 5, IpGeometry.ScreenWidth, 1, Rgb.From15(0x08, 0x08, 0x08)),
        new DrawnRect(0, MapTop - 4, IpGeometry.ScreenWidth, 3, Rgb.From15(0x0A, 0x0A, 0x0A)),
        new DrawnRect(0, MapTop - 1, IpGeometry.ScreenWidth, 1, Rgb.From15(0x10, 0x10, 0x10)),
    };

    private const int MapTop = IpGeometry.ScreenHeight - SurfaceMap.Height;

    /// <summary>The menu box in the status area (DrawMenuStateStrings: RADAR_X, RADAR_Y and RADAR_WIDTH, relative to StatusContext).</summary>
    public const int MenuAreaX = 3, MenuAreaY = 173, MenuAreaWidth = 58, MenuAreaHeight = 64;

    private readonly GameStrings _strings;

    private static string Invariant(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    public OrbitScreenText(GameStrings strings, UqmFont starCon, UqmFont tiny, UqmFont micro)
    {
        _strings = strings;
        StarCon = starCon;
        Tiny = tiny;
        Micro = micro;
    }

    /// <summary>The game's strings.</summary>
    public GameStrings Strings => _strings;

    /// <summary>StarConFont (the menus), TinyFont (the report), MicroFont (the title).</summary>
    public UqmFont StarCon { get; }
    public UqmFont Tiny { get; }
    public UqmFont Micro { get; }

    public static OrbitScreenText Load(ContentPackage package) => new(GameStrings.Load(package),
        UqmFont.Load(package, "font.starcon"), UqmFont.Load(package, "font.tiny"), UqmFont.Load(package, "font.micro"));

    /// <summary>An element's name (ELEMENTS_STRING_BASE), as the mineral text shows it.</summary>
    public string ElementName(int element) => _strings[GameStrings.ElementsBase + element];

    /// <summary>A string of the cargo display (CARGO_STRING_BASE): 0 the title, 1 "free", 2 on each category's description.</summary>
    public string Cargo(int index) => _strings[GameStrings.CargoBase + index];

    /// <summary>A menu entry's words: GAME_STRING (MAINMENU_STRING_BASE + PM_ALT_...).</summary>
    public string MenuEntry(OrbitMenuItem item) => _strings[GameStrings.MainMenuBase + PmAltScan + (int)item];

    /// <summary>The game menu's first entry (PM_SAVE_GAME in menustat.h); the others follow it in <see cref="GameMenuItem"/>'s order.</summary>
    public const int PmSaveGame = 13;

    /// <summary>A game menu entry's words: GAME_STRING (MAINMENU_STRING_BASE + PM_SAVE_GAME + ...).</summary>
    public string GameMenuEntry(GameMenuItem item) => _strings[GameStrings.MainMenuBase + PmSaveGame + (int)item];

    /// <summary>The encounter menu's first entry (PM_CONVERSE in menustat.h); PM_ATTACK and PM_ENCOUNTER_GAME_MENU follow it.</summary>
    public const int PmConverse = 18;

    /// <summary>The encounter screen's menu (DoSelectAction's DrawMenuStateStrings (PM_CONVERSE, ...)), its entries as the player has them.</summary>
    public DrawnMenu EncounterMenu(IReadOnlyList<EncounterEntry> entries, int selected) =>
        Menu(entries.Select(e => _strings[GameStrings.MainMenuBase + PmConverse + (int)e]).ToList(), selected);

    /// <summary>The landing's fuel in the status message box while its site is picked (drawLandingFuelUsage: "Fuel Use:0.5"), <paramref name="fuel"/> in hundredths of a unit.</summary>
    public DrawnMenu LandingFuel(uint fuel) => StatusMessage(LandingFuelText(fuel));

    /// <summary>The words of <see cref="LandingFuel"/>.</summary>
    public string LandingFuelText(uint fuel) => _strings[GameStrings.NavigationBase + 5]
        + (fuel / 100.0).ToString("F1", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>DrawStatusMessage with a text, in the status area's coordinates: its message box filled and the text centred in it.</summary>
    public DrawnMenu StatusMessage(string text)
    {
        var r = StarbaseScreens.StatusMessageRect;
        var layout = Tiny.Layout(text, r.X + (r.W >> 1), r.Y + r.H - 1, TextAlign.Center);
        return new DrawnMenu(new[] { new DrawnRect(r.X, r.Y, r.W, r.H, StarbaseScreens.StatusMessageBack) },
            new[] { new DrawnText(Tiny, layout, StarbaseScreens.StatusMessageText) });
    }

    /// <summary>The in-game Settings' first entry (PM_SOUND_ON in menustat.h).</summary>
    public const int PmSoundOn = 28;

    /// <summary>
    /// A Settings entry's words: GAME_STRING (MAINMENU_STRING_BASE +
    /// PM_SOUND_ON + its place among UQM's six). DrawMenuStateStrings maps
    /// the settings' states to places 0 to 5 (Sound, Music, Cyborg, Change
    /// Captain, Change Ship, Exit) and DrawPCMenu draws the strings from
    /// PM_SOUND_ON on, so the PC menu's words for PM_CHANGE_CAPTAIN,
    /// PM_CHANGE_SHIP and PM_EXIT_SETTINGS are at places 3, 4 and 5
    /// ("captain", "flagship", "exit menu"), not at their own numbers (empty
    /// strings in the PC table).
    /// </summary>
    public string SettingsEntry(SettingsItem item) => _strings[GameStrings.MainMenuBase + PmSoundOn + item switch
    {
        SettingsItem.Sound => 0,
        SettingsItem.Music => 1,
        SettingsItem.ChangeCaptain => 3,
        SettingsItem.ChangeShip => 4,
        _ => 5,
    }];

    /// <summary>"Really Quit?", "Yes" and "No" (QUITMENU_STRING_BASE + 0, 1, 2).</summary>
    public string QuitMenu(int index) => _strings[GameStrings.QuitMenuBase + index];

    /// <summary>The title, centred at the top of the space screen in MicroFont (PrintCoarseScanPC).</summary>
    public DrawnText Title(string title) =>
        new(Micro, Micro.Layout(title, IpGeometry.ScreenWidth >> 1, 13, TextAlign.Center), TitleColor);

    /// <summary>The name of the scan being drawn, over the bar above the map (ScanPlanet: MicroFont, in the scan's colour).</summary>
    public DrawnText ScanName(ScanType scan) =>
        new(Micro, Micro.Layout(_strings[GameStrings.ScanBase + (int)scan], IpGeometry.ScreenWidth >> 1, MapTop - 7, TextAlign.Center),
            OrbitScan.TextColors[(int)scan]);

    /// <summary>
    /// The coarse scan report as PrintCoarseScanPC draws it: each label in
    /// the title colour, its value straight after it in the info colour, in
    /// TinyFont, five lines on each side.
    /// </summary>
    public IReadOnlyList<DrawnText> Report(PlanetReport r)
    {
        var drawn = new List<DrawnText>();
        string S(int n) => _strings[GameStrings.OrbitScanBase + n];
        string Value(long hundredths, int unit) => PlanetReport.ScanValue(hundredths) + S(unit);
        int y = ScanBaselineY;

        void Line(int x, int label, string value)
        {
            // PrintScanTitlePC: the label, then the value at the end of TextRect's width.
            var l = Tiny.Layout(S(label), x, y);
            drawn.Add(new DrawnText(Tiny, l, TitleColor));
            int valueX = x + (l.Drawn ? l.Width : 0);
            drawn.Add(new DrawnText(Tiny, Tiny.Layout(value, valueX, y), InfoColor));
            y += ScanLeading;
        }

        Line(LeftSideX, 0, Value(r.OrbitAu100, 1));                                    // "Orbit: ", " a.u."
        Line(LeftSideX, 2, r.Atmosphere switch
        {
            AtmosphereReading.SuperThick => S(3),                                      // "Super Thick"
            AtmosphereReading.Vacuum => S(4),                                          // "Vacuum"
            _ => Value(r.Atmospheres100, 5),                                           // " atm"
        });
        // Numbers as UQM's sprintf writes them, whatever the player's locale ('-', not U+2212).
        Line(LeftSideX, 6, Invariant($"{r.TemperatureC}\u00b0 c"));                    // "Temp: "
        Line(LeftSideX, 7, r.WeatherClass is int w ? Invariant($"{S(9)} {w}") : S(8)); // "Weather: ", "Class", "None"
        Line(LeftSideX, 10, r.TectonicsClass is int t ? Invariant($"{S(9)} {t}") : S(8)); // "Tectonics: "
        y = ScanBaselineY;
        Line(RightSideX, 11, Value(r.EarthMasses100, 12));                             // "Mass: ", " e.s."
        Line(RightSideX, 13, Value(r.EarthRadii100, 12));                              // "Radius: "
        Line(RightSideX, 14, Value(r.Gravity100, 15));                                 // "Gravity: ", " g."
        Line(RightSideX, 16, Value(r.Days100, 17));                                    // "Day: ", " days"
        Line(RightSideX, 18, Invariant($"{r.TiltDegrees}\u00b0"));                     // "Tilt: "
        return drawn;
    }

    /// <summary>
    /// A PC menu as DrawMenuStateStrings and DrawPCMenu draw it, in the
    /// status area's coordinates: the area filled, the framed box centred in
    /// it, a bar behind the selected entry, and each entry in StarConFont.
    /// </summary>
    public DrawnMenu Menu(IReadOnlyList<OrbitMenuItem> items, int selected, bool highlight = true) =>
        Menu(items.Select(MenuEntry).ToList(), selected, highlight);

    /// <summary>The game menu (DoGameOptions' DrawMenuStateStrings (PM_SAVE_GAME, ...)), drawn as every PC menu is.</summary>
    public DrawnMenu GameMenu(GameMenuItem selected) =>
        Menu(Core.Systems.GameMenu.Items.Select(GameMenuEntry).ToList(), (int)selected);

    /// <summary>The in-game Settings (DoSettings' DrawMenuStateStrings (PM_SOUND_ON, ...)) with the entries shown.</summary>
    public DrawnMenu SettingsMenu(SettingsItem selected) =>
        Menu(Core.Systems.SettingsMenu.Shown.Select(SettingsEntry).ToList(),
            Core.Systems.SettingsMenu.Shown.ToList().IndexOf(selected));

    /// <summary>SHIP_NAME_WIDTH (STATUS_WIDTH - 4) and SHIP_NAME_HEIGHT: the flagship's name's box.</summary>
    public const int ShipNameWidth = UqmCanvas.StatusWidth - 4, ShipNameHeight = 7;

    /// <summary>captainNameRect (the captain's name's box, TinyFont) and shipNameRect (the flagship's, StarConFont), in the status area (gameopt.c).</summary>
    public static (int X, int Y, int W, int H) NameBox(bool captain) =>
        captain ? (3, 10, ShipNameWidth - 2, ShipNameHeight) : (2, 20, ShipNameWidth, ShipNameHeight);

    public static readonly Rgb CaptainNameEditBack = Rgb.From15(0x0A, 0x0A, 0x1F), CaptainNameEditText = Rgb.From15(0x0A, 0x1F, 0x1F),
        ShipNameEditBack = Rgb.From15(0x0F, 0x00, 0x00), ShipNameEditText = Rgb.From15(0x1F, 0x0A, 0x00);

    private static readonly Rgb Black = Rgb.From15(0x00, 0x00, 0x00);

    // DrawNameString's font and the baseline its text is centred on.
    private (UqmFont Font, int X, int Y) NameText(bool captain)
    {
        var (x, y, w, h) = NameBox(captain);
        return (captain ? Tiny : StarCon, x + (w >> 1) - (captain ? 1 : 0), y + h - 1);
    }

    /// <summary>
    /// Whether a name fits its box (DrawNameString in its editing state: a
    /// name whose TextRect width and 2 reach the box's width wouldn't fit
    /// when drawn later, and is refused).
    /// </summary>
    public bool NameFits(bool captain, string name)
    {
        var (font, _, _) = NameText(captain);
        return font.TextRectDeltas(name).Width + 2 < NameBox(captain).W;
    }

    /// <summary>
    /// The name being typed as DrawNameString draws it in its editing
    /// state, in the status area's coordinates: the box filled in its
    /// colour, the cursor a black line (a block over the character at it
    /// after a joystick alphabet change, DDSHS_BLOCKCUR), and the text
    /// centred in the box's colour.
    /// </summary>
    public DrawnMenu NameEntry(bool captain, string name, int cursor, bool joystick)
    {
        var (font, bx, by) = NameText(captain);
        var (x, y, w, h) = NameBox(captain);
        var layout = font.Layout(name, bx, by, TextAlign.Center);
        var (drawn, _, _, _, count, deltas) = font.TextRectDeltas(name);
        // TextRect leaves the rectangle at the baseline, and an empty text's CharCount as it was given (~0).
        int cx = drawn ? layout.X : bx;
        if (name.Length == 0)
            count = int.MaxValue;
        int k = 0;
        for (int i = cursor; i > 0; --i)
            cx += k < deltas.Length ? deltas[k++] : 0;
        if (cursor < count)
            --cx;   // not at the line's end
        int cw = 1;
        if (joystick && cursor != count)
        {
            int delta = k < deltas.Length ? deltas[k] : 0;
            cw = cursor + 1 == count ? delta + 2 : delta + 1;
        }
        var rects = new List<DrawnRect>
        {
            new(x, y, w, h, captain ? CaptainNameEditBack : ShipNameEditBack),
            new(cx, y, cw, h, Black),
        };
        var texts = new List<DrawnText> { new(font, layout, captain ? CaptainNameEditText : ShipNameEditText) };
        return new DrawnMenu(rects, texts);
    }

    /// <summary>A PC menu of these words, as <see cref="Menu(IReadOnlyList{OrbitMenuItem}, int, bool)"/>.</summary>
    public DrawnMenu Menu(IReadOnlyList<string> items, int selected, bool highlight = true)
    {
        var rects = new List<DrawnRect>();
        var texts = new List<DrawnText>();
        // DrawMenuStateStrings' rectangle, then DrawPCMenu.
        int x = MenuAreaX - 1, y = MenuAreaY, w = MenuAreaWidth + 1, h = MenuAreaHeight;
        rects.Add(new DrawnRect(x, y, w, h, MenuAreaColor));
        if (items.Count * MenuEntryHeight <= h)
            y += (h - items.Count * MenuEntryHeight) / 2;
        h = items.Count * MenuEntryHeight + 4;

        // DrawPCMenuFrame: the top and left border, the bottom and right one a pixel in, the background.
        rects.Add(new DrawnRect(x, y, w, h, MenuTopLeftBorder, Outline: true));
        x++; y++; w--; h--;
        rects.Add(new DrawnRect(x, y, w, h, MenuBottomRightBorder, Outline: true));
        w--; h--;
        rects.Add(new DrawnRect(x, y, w, h, MenuBackground));

        int baseX = x + 2, baseY = y + MenuEntryHeight - 1;
        x++;
        w -= 2;
        for (int i = 0; i < items.Count; ++i)
        {
            bool isSelected = highlight && i == selected;
            if (isSelected)
                rects.Add(new DrawnRect(x, baseY - MenuEntryHeight + 2, w, MenuEntryHeight - 1, MenuSelectedBackground));
            texts.Add(new DrawnText(StarCon, StarCon.Layout(items[i], baseX, baseY),
                isSelected ? MenuSelectedText : MenuText));
            baseY += MenuEntryHeight;
        }
        return new DrawnMenu(rects, texts);
    }

    /// <summary>CONFIRM_WIN_WIDTH and CONFIRM_WIN_HEIGHT (confirm.c).</summary>
    public const int ConfirmWidth = 80, ConfirmHeight = 22;

    public static readonly Rgb ShadowBoxBackground = Rgb.From15(0x14, 0x14, 0x14);  // SHADOWBOX_BACKGROUND_COLOR (MENU_BACKGROUND_COLOR, LTGRAY_COLOR)
    public static readonly Rgb ShadowBoxMedium = Rgb.From15(0x10, 0x10, 0x10);      // SHADOWBOX_MEDIUM_COLOR
    public static readonly Rgb ShadowBoxDark = Rgb.From15(0x08, 0x08, 0x08);        // SHADOWBOX_DARK_COLOR
    public static readonly Rgb ConfirmText = Rgb.From15(0x06, 0x06, 0x06);          // MENU_TEXT_COLOR (VDKGRAY_COLOR)
    public static readonly Rgb ConfirmHighlight = Rgb.From15(0x1F, 0x1F, 0x00);     // MENU_HIGHLIGHT_COLOR

    /// <summary>
    /// "Really Quit?" as DrawConfirmationWindow draws it, in the whole
    /// screen's coordinates: DrawShadowedBox's box in the screen's middle,
    /// the question centred in StarConFont 8 pixels below its top, and Yes
    /// and No 10 below that at its width's quarter and three quarters, the
    /// answer lit (<paramref name="yes"/>) in the highlight colour.
    /// </summary>
    public DrawnMenu ConfirmQuit(bool yes)
    {
        int x = (UqmCanvas.ScreenWidth - ConfirmWidth) >> 1, y = (UqmCanvas.ScreenHeight - ConfirmHeight) >> 1;
        int w = ConfirmWidth, h = ConfirmHeight;
        var rects = ShadowedBox(x, y, w, h, ShadowBoxBackground, ShadowBoxDark, ShadowBoxMedium);
        int bx = x + (w >> 1), by = y + 8;
        var texts = new List<DrawnText>
        {
            new(StarCon, StarCon.Layout(QuitMenu(0), bx, by, TextAlign.Center), ConfirmText),
            new(StarCon, StarCon.Layout(QuitMenu(1), x + (w >> 2), by + 10, TextAlign.Center), yes ? ConfirmHighlight : ConfirmText),
            new(StarCon, StarCon.Layout(QuitMenu(2), x + (w >> 2) + (w >> 1), by + 10, TextAlign.Center), yes ? ConfirmText : ConfirmHighlight),
        };
        return new DrawnMenu(rects, texts);
    }

    /// <summary>How far the menu of what's at a wreck (<see cref="PlaceBox"/>) is from the space window's foot, clear of the port's messages there.</summary>
    public const int PlaceBoxFoot = 34;

    /// <summary>The widest a row of the menu of what's at a wreck is drawn.</summary>
    public const int PlaceRowWidth = 190;

    /// <summary>
    /// The menu of what's where a ship stopped at a wreck (the port's:
    /// <see cref="PlaceMenu"/>), as DrawConfirmationWindow draws "Really
    /// Quit?": the shadowed box, as wide as its widest row and 16 more, over
    /// the space window (in its coordinates), in its middle across and low
    /// in it, off the ship and what's by it; the title in StarConFont 8
    /// below its top, a row every 10 below that, the one the cursor is on in
    /// the highlight colour.
    /// </summary>
    public DrawnMenu PlaceBox(string title, IReadOnlyList<string> rows, int selected)
    {
        var words = rows.Prepend(title).Select(t => GivingScreen.Cut(t, PlaceRowWidth, StarCon.Width)).ToList();
        int w = Math.Max(ConfirmWidth, words.Max(StarCon.Width) + 16), h = 2 + 10 * words.Count;
        int x = (UqmCanvas.SpaceWidth - w) >> 1, y = Math.Max(4, UqmCanvas.SpaceHeight - PlaceBoxFoot - h);
        var texts = words.Select((text, i) => new DrawnText(StarCon,
            StarCon.Layout(text, x + (w >> 1), y + 8 + 10 * i, TextAlign.Center), i - 1 == selected ? ConfirmHighlight : ConfirmText)).ToList();
        return new DrawnMenu(ShadowedBox(x, y, w, h, ShadowBoxBackground, ShadowBoxDark, ShadowBoxMedium), texts);
    }

    /// <summary>
    /// DrawShadowedBox (widgets.c) round the box at (<paramref name="x"/>,
    /// <paramref name="y"/>): the dark box 2 out, the medium one from the
    /// corner, its bottom line a pixel out and a pixel at its top right,
    /// then the background.
    /// </summary>
    public static List<DrawnRect> ShadowedBox(int x, int y, int w, int h, Rgb background, Rgb dark, Rgb medium) => new()
    {
        new(x - 2, y - 2, w + 4, h + 4, dark),
        new(x, y, w + 2, h + 2, medium),
        new(x - 1, y + h + 1, w + 2, 1, medium),
        new(x + w + 1, y - 1, 1, 1, medium),   // its height still the line's 1, as widgets.c leaves it
        new(x, y, w, h, background),
    };
}
