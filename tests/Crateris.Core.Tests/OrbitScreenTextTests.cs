// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>The orbit screen's words: UQM's menu numbering, and the report and menus laid out as UQM's PC version does.</summary>
[Trait("Topic", "content")]
public class OrbitScreenTextTests
{
    private static readonly SystemCatalog Systems = SystemCatalog.Load(Path.Combine(AppContext.BaseDirectory, "data"));

    [Fact]
    public void MenuEntriesAreNumberedAsInMenustatH()
    {
        var menu = Golden.Load("string-numbering").GetProperty("menu");
        int Pm(string name) => menu.GetProperty(name).GetInt32();
        Assert.Equal(OrbitScreenText.PmAltScan, Pm("PM_ALT_SCAN"));
        Assert.Equal((int)OrbitMenuItem.Navigate, Pm("PM_ALT_NAVIGATE") - Pm("PM_ALT_SCAN"));
        Assert.Equal((int)OrbitMenuItem.Cargo, Pm("PM_ALT_CARGO") - Pm("PM_ALT_SCAN"));
        Assert.Equal((int)OrbitMenuItem.ExitManifest, Pm("PM_ALT_EXIT_MANIFEST") - Pm("PM_ALT_SCAN"));
        Assert.Equal((int)OrbitMenuItem.MineralScan, Pm("PM_ALT_MSCAN") - Pm("PM_ALT_SCAN"));
        Assert.Equal((int)OrbitMenuItem.ExitScan, Pm("PM_ALT_EXIT_SCAN") - Pm("PM_ALT_SCAN"));
    }

    [ContentFact]
    public void TheMenusAreInUqmsWords()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        Assert.Equal("scan", text.MenuEntry(OrbitMenuItem.Scan));
        Assert.Equal("starmap", text.MenuEntry(OrbitMenuItem.Starmap));
        Assert.Equal("navigate", text.MenuEntry(OrbitMenuItem.Navigate));
        foreach (OrbitMenuItem item in Enum.GetValues<OrbitMenuItem>())
            Assert.False(string.IsNullOrEmpty(text.MenuEntry(item)), $"{item} has no words");
    }

    [ContentFact]
    public void AScansNameStandsOverTheBarAboveTheMapInUqmsWords()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        string Name(ScanType scan) => string.Concat(text.ScanName(scan).Layout.Glyphs.Select(g => char.ConvertFromUtf32(g.Glyph.Char)));
        Assert.Equal(new[] { "MINERAL SCAN", "ENERGY SCAN", "BIOLOGICAL SCAN" }, Enum.GetValues<ScanType>().Select(Name));
        foreach (var scan in Enum.GetValues<ScanType>())
        {
            var name = text.ScanName(scan);
            Assert.Equal(OrbitScan.TextColors[(int)scan], name.Color);
            // ScanPlanet's t.baseline.y, above the bar.
            Assert.All(name.Layout.Glyphs, g => Assert.Equal(IpGeometry.ScreenHeight - SurfaceMap.Height - 7, g.Y));
            Assert.True(name.Layout.Glyphs[0].Y < OrbitScreenText.MapBorder[0].Y);
        }
    }

    [ContentFact]
    public void TheReportIsLaidOutAsPrintCoarseScanPc()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        var sol = Systems[Systems.Map.Stars.First(s => s.Special == "SOL_DEFINED").Number];
        var report = sol.EnterOrbit(2, 1).Scan!;   // Luna
        var drawn = text.Report(report);
        Assert.Equal(20, drawn.Count);
        string Words(DrawnText d) => string.Concat(d.Layout.Glyphs.Select(g => char.ConvertFromUtf32(g.Glyph.Char)));
        Assert.Equal("Orbit:", Words(drawn[0]).TrimEnd());
        Assert.Equal("1.00 a.u.", Words(drawn[1]).Trim());
        Assert.Equal("Vacuum", Words(drawn[3]));
        Assert.Equal(OrbitScreenText.TitleColor, drawn[0].Color);
        Assert.Equal(OrbitScreenText.InfoColor, drawn[1].Color);
        // Each value starts where its label's TextRect ends; lines are SCAN_LEADING_PC apart; the right column at 167.
        Assert.Equal(OrbitScreenText.LeftSideX + drawn[0].Layout.Width, drawn[1].Layout.X);
        Assert.Equal(OrbitScreenText.ScanBaselineY + OrbitScreenText.ScanLeading, drawn[2].Layout.Glyphs[0].Y);
        Assert.Equal(167, drawn[10].Layout.X);
        Assert.Equal(OrbitScreenText.ScanBaselineY, drawn[10].Layout.Glyphs[0].Y);
    }

    [ContentFact]
    public void NumbersAreWrittenAsUqmWritesThemInAnyLocale()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        var sol = Systems[Systems.Map.Stars.First(s => s.Special == "SOL_DEFINED").Number];
        var report = sol.EnterOrbit(2, 1).Scan!;   // Luna: -18 degrees
        var before = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            // Swedish writes minus as U+2212 and decimals with a comma.
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("sv-SE");
            Assert.Equal("\u2212", System.Globalization.CultureInfo.CurrentCulture.NumberFormat.NegativeSign);
            var drawn = text.Report(report);
            string Words(DrawnText d) => string.Concat(d.Layout.Glyphs.Select(g => char.ConvertFromUtf32(g.Glyph.Char)));
            Assert.Equal("-18\u00b0 c", Words(drawn[5]));
            Assert.Equal("1.00 a.u.", Words(drawn[1]).Trim());
            Assert.Equal("0.25 e.s.", Words(drawn[13]).Trim());
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = before;
        }
    }

    [ContentFact]
    public void TheMenuBoxIsDrawnAsDrawPcMenu()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        var items = new[] { OrbitMenuItem.Scan, OrbitMenuItem.Starmap, OrbitMenuItem.Manifest, OrbitMenuItem.GameMenu, OrbitMenuItem.Navigate };
        var menu = text.Menu(items, 1);
        // The area, two borders, the background, the selection bar.
        Assert.Equal(5, menu.Rects.Count);
        Assert.Equal(new DrawnRect(2, 173, 59, 64, OrbitScreenText.MenuAreaColor), menu.Rects[0]);
        // Five entries of 8 pixels, centred in 64: (64 - 40) / 2 = 12 down; the box is 44 high.
        Assert.Equal(new DrawnRect(2, 185, 59, 44, OrbitScreenText.MenuTopLeftBorder, true), menu.Rects[1]);
        Assert.Equal(new DrawnRect(3, 186, 57, 42, OrbitScreenText.MenuBackground), menu.Rects[3]);
        Assert.Equal(new DrawnRect(4, 186 + 7 + 8 - 8 + 2, 55, 7, OrbitScreenText.MenuSelectedBackground), menu.Rects[4]);
        Assert.Equal(5, menu.Texts.Count);
        Assert.Equal(5, menu.Texts[0].Layout.Glyphs[0].X);
        Assert.Equal(186 + 7, menu.Texts[0].Layout.Glyphs[0].Y);
        Assert.Equal(OrbitScreenText.MenuSelectedText, menu.Texts[1].Color);
        Assert.Equal(OrbitScreenText.MenuText, menu.Texts[0].Color);
    }

    [ContentFact]
    public void TheGameMenuIsDrawnAsDrawPcMenuWithUqmsWordsTheCursorsEntryLit()
    {
        // DoGameOptions' DrawMenuStateStrings (PM_SAVE_GAME, ...): MAINMENU_STRING_BASE + PM_SAVE_GAME (13) on.
        var text = TestContent.With(OrbitScreenText.Load);
        Assert.Equal(new[] { "save game", "load game", "quit game", "settings", "exit menu" },
            GameMenu.Items.Select(text.GameMenuEntry).Select(w => w.ToLowerInvariant()));
        var menu = text.GameMenu(GameMenuItem.Quit);
        // As the orbit menu's five: the area, two borders, the background, the bar behind the third entry.
        Assert.Equal(5, menu.Rects.Count);
        Assert.Equal(new DrawnRect(2, 185, 59, 44, OrbitScreenText.MenuTopLeftBorder, true), menu.Rects[1]);
        Assert.Equal(new DrawnRect(4, 186 + 7 + 16 - 8 + 2, 55, 7, OrbitScreenText.MenuSelectedBackground), menu.Rects[4]);
        Assert.Equal(5, menu.Texts.Count);
        Assert.Equal(OrbitScreenText.MenuSelectedText, menu.Texts[2].Color);
        Assert.All(new[] { 0, 1, 3, 4 }, i => Assert.Equal(OrbitScreenText.MenuText, menu.Texts[i].Color));
        Assert.Equal(186 + 7 + 16, menu.Texts[2].Layout.Glyphs[0].Y);
    }

    [ContentFact]
    public void ReallyQuitIsDrawnAsDrawConfirmationWindowTheAnswerLit()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        Assert.Equal(("Really Quit?", "Yes", "No"), (text.QuitMenu(0), text.QuitMenu(1), text.QuitMenu(2)));
        var no = text.ConfirmQuit(yes: false);
        // DrawShadowedBox round CONFIRM_WIN_WIDTH by CONFIRM_WIN_HEIGHT at the screen's middle: (320 - 80) / 2, (240 - 22) / 2.
        Assert.Equal(new[]
        {
            new DrawnRect(118, 107, 84, 26, OrbitScreenText.ShadowBoxDark),
            new DrawnRect(120, 109, 82, 24, OrbitScreenText.ShadowBoxMedium),
            new DrawnRect(119, 132, 82, 1, OrbitScreenText.ShadowBoxMedium),
            new DrawnRect(201, 108, 1, 1, OrbitScreenText.ShadowBoxMedium),
            new DrawnRect(120, 109, 80, 22, OrbitScreenText.ShadowBoxBackground),
        }, no.Rects);
        // The question centred at the box's middle, 8 below its top; Yes and No 10 below, at a quarter and three.
        Assert.Equal(OrbitScreenText.ConfirmText, no.Texts[0].Color);
        Assert.Equal((OrbitScreenText.ConfirmText, OrbitScreenText.ConfirmHighlight), (no.Texts[1].Color, no.Texts[2].Color));
        var yes = text.ConfirmQuit(yes: true);
        Assert.Equal((OrbitScreenText.ConfirmHighlight, OrbitScreenText.ConfirmText), (yes.Texts[1].Color, yes.Texts[2].Color));
        int Middle(TextLayout l) => l.X + l.Width / 2;
        Assert.InRange(Middle(no.Texts[0].Layout), 159, 161);
        Assert.Equal(117, no.Texts[0].Layout.Glyphs.Max(g => g.Y));
        Assert.Equal(127, no.Texts[1].Layout.Glyphs.Max(g => g.Y));
        Assert.InRange(Middle(no.Texts[1].Layout), 139, 141);
        Assert.InRange(Middle(no.Texts[2].Layout), 179, 181);
    }

    // The in-game Settings (stage 6a item 8): their menu and the name typed in its box.

    [ContentFact]
    public void TheSettingsAreDrawnAsDrawPcMenuWithUqmsPcWordsForTheEntriesShown()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        // DrawMenuStateStrings (PM_SOUND_ON, ...) draws the strings from PM_SOUND_ON on at the states' places 0 to 5.
        Assert.Equal(new[] { "sound", "music", "captain", "flagship", "exit menu" },
            new[] { SettingsItem.Sound, SettingsItem.Music, SettingsItem.ChangeCaptain, SettingsItem.ChangeShip, SettingsItem.Exit }
                .Select(text.SettingsEntry).Select(w => w.ToLowerInvariant()));
        var menu = text.SettingsMenu(SettingsItem.ChangeCaptain);
        // Five entries centred in the menu area: (64 - 40) / 2 down, 5 * 8 + 4 high.
        Assert.Equal(new DrawnRect(2, 185, 59, 44, OrbitScreenText.MenuTopLeftBorder, true), menu.Rects[1]);
        Assert.Equal(new DrawnRect(4, 187 + 16, 55, 7, OrbitScreenText.MenuSelectedBackground), menu.Rects[4]);
        Assert.Equal(5, menu.Texts.Count);
        Assert.Equal(OrbitScreenText.MenuSelectedText, menu.Texts[2].Color);
        Assert.Equal(193 + 16, menu.Texts[2].Layout.Glyphs[0].Y);
        Assert.Equal(OrbitScreenText.MenuSelectedText, text.SettingsMenu(SettingsItem.Sound).Texts[0].Color);
        var exit = text.SettingsMenu(SettingsItem.Exit);
        Assert.Equal(OrbitScreenText.MenuSelectedText, exit.Texts[4].Color);
        Assert.Equal(new DrawnRect(4, 187 + 32, 55, 7, OrbitScreenText.MenuSelectedBackground), exit.Rects[4]);
    }

    [ContentFact]
    public void ANameFitsItsBoxAsDrawNameStringMeasuresItAndIsDrawnInItsColoursWithItsCursor()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        // The captain's box 58 wide in TinyFont, the flagship's 60 in StarConFont: refused when the width and 2 reach it.
        foreach (var name in new[] { "", "Zelnick", "Vindicator", "WWWWWWWWWWWWWWW", "Mmmmmmmmmmm", "iiiiiiiiiiiiiii" })
        {
            Assert.Equal(text.Tiny.TextRectDeltas(name).Width + 2 < 58, text.NameFits(true, name));
            Assert.Equal(text.StarCon.TextRectDeltas(name).Width + 2 < 60, text.NameFits(false, name));
        }
        Assert.True(text.NameFits(true, "Zelnick"));
        Assert.True(text.NameFits(false, "Vindicator"));
        Assert.False(text.NameFits(true, "WWWWWWWWWWWWWWW"));
        Assert.False(text.NameFits(false, "WWWWWWWWWWWWWWW"));
        // The empty buffer: the box filled, the cursor a pixel left of the centre (TextRect leaves CharCount at ~0).
        var empty = text.NameEntry(true, "", 0, false);
        Assert.Equal(new DrawnRect(3, 10, 58, 7, OrbitScreenText.CaptainNameEditBack), empty.Rects[0]);
        Assert.Equal(new DrawnRect(30, 10, 1, 7, Rgb.From15(0, 0, 0)), empty.Rects[1]);
        var ship = text.NameEntry(false, "", 0, false);
        Assert.Equal(new DrawnRect(2, 20, 60, 7, OrbitScreenText.ShipNameEditBack), ship.Rects[0]);
        Assert.Equal(new DrawnRect(31, 20, 1, 7, Rgb.From15(0, 0, 0)), ship.Rects[1]);
        // A name: centred on its baseline, the cursor at its end past its width, at its start a pixel before it.
        var named = text.NameEntry(true, "Zelnick", 7, false);
        var layout = named.Texts[0].Layout;
        Assert.Equal(OrbitScreenText.CaptainNameEditText, named.Texts[0].Color);
        Assert.Equal(31 - (layout.Width >> 1), layout.X);
        Assert.Equal(layout.X + layout.Width, named.Rects[1].X);
        Assert.Equal(layout.X - 1, text.NameEntry(true, "Zelnick", 0, false).Rects[1].X);
        // After a joystick alphabet change, a block over the character at the cursor.
        var deltas = text.Tiny.TextRectDeltas("Zelnick").Deltas;
        Assert.Equal(deltas[0] + 1, text.NameEntry(true, "Zelnick", 0, true).Rects[1].Width);
        Assert.Equal(deltas[6] + 2, text.NameEntry(true, "Zelnick", 6, true).Rects[1].Width);
        Assert.Equal(1, text.NameEntry(true, "Zelnick", 7, true).Rects[1].Width);
        Assert.Equal(OrbitScreenText.ShipNameEditText, text.NameEntry(false, "Vindicator", 3, false).Texts[0].Color);
    }
}
