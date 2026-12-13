// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The join screen's drawing (stage 6a item 6), as UQM draws its netplay
/// connect dialog (cnctdlg.c): the box, the lines' places, fonts, words
/// (UQM's game strings) and colours, a text entry typed in with its lit
/// box and cursor; and the host screen as a popup.
/// </summary>
[Trait("Topic", "content")]
public class JoinScreenDrawingTests
{
    private static JoinScreenDrawing Drawing() => TestContent.With(p =>
    {
        var strings = GameStrings.Load(p);
        return new JoinScreenDrawing(UqmFont.Load(p, "font.player"), UqmFont.Load(p, "font.starcon"), i => strings[i]);
    });

    private static string Words(DrawnText d) => string.Concat(d.Layout.Glyphs.Select(g => char.ConvertFromUtf32(g.Glyph.Char)));

    [ContentFact]
    public void UqmsWordsAreItsNetplayDialogsGameStringsButTheNameLine()
    {
        var d = Drawing();
        Assert.Equal(new[] { JoinScreen.HostLabel, JoinScreen.PortLabel, JoinScreen.NameLabel, JoinScreen.ConnectLabel, JoinScreen.CancelLabel },
            JoinScreen.Widgets.Select(d.Label));
        // Without the strings, the model's copies of them.
        var bare = new JoinScreenDrawing(d.Player, d.StarCon);
        Assert.Equal(JoinScreen.Widgets.Select(JoinScreen.Label), JoinScreen.Widgets.Select(bare.Label));
    }

    [ContentFact]
    public void TheDialogIsTheShadowedBoxInTheMiddleItsLinesSixteenApartTheFocusLit()
    {
        var d = Drawing();
        var s = new JoinScreen("10.0.0.2", "24642", "Ann");
        var dialog = d.Dialog(s);
        Assert.Equal(OrbitScreenText.ShadowedBox(30, 65, 260, 110, OrbitScreenText.ShadowBoxBackground, OrbitScreenText.ShadowBoxDark,
            OrbitScreenText.ShadowBoxMedium), dialog.Rects);
        // Three text entries (a category and a text each), then two buttons.
        Assert.Equal(8, dialog.Texts.Count);
        int Baseline(DrawnText t) => t.Layout.Glyphs.Max(g => g.Y);
        var host = dialog.Texts[0];
        Assert.Equal((d.Player, 40, 83), (host.Font, host.Layout.Glyphs.Min(g => g.X), Baseline(host)));
        Assert.Equal(OrbitScreenText.ConfirmHighlight, host.Color);   // the focus
        Assert.Equal("HOST", Words(host).ToUpperInvariant());
        var value = dialog.Texts[1];
        Assert.Equal(("10.0.0.2", d.Player, OrbitScreenText.ConfirmHighlight), (Words(value), value.Font, value.Color));
        Assert.InRange(value.Layout.X + value.Layout.Width / 2, 159, 161);   // centred at 160
        var port = dialog.Texts[2];
        Assert.Equal((OrbitScreenText.ConfirmText, 99), (port.Color, Baseline(port)));
        Assert.Equal("24642", Words(dialog.Texts[3]));
        Assert.Equal(115, Baseline(dialog.Texts[4]));
        var connect = dialog.Texts[6];
        Assert.Equal((d.StarCon, 131, OrbitScreenText.ConfirmText), (connect.Font, Baseline(connect), connect.Color));
        Assert.Equal("CONNECT TO REMOTE HOST", Words(connect).ToUpperInvariant());
        Assert.InRange(connect.Layout.X + connect.Layout.Width / 2, 159, 161);
        Assert.Equal(147, Baseline(dialog.Texts[7]));
        // The focus moved: the button lit, the Host line not.
        s.Press(TextKey.Up);
        var moved = d.Dialog(s);
        Assert.Equal((OrbitScreenText.ConfirmText, OrbitScreenText.ConfirmHighlight), (moved.Texts[0].Color, moved.Texts[^1].Color));
        // An empty line draws only its category.
        Assert.Equal(7, d.Dialog(new JoinScreen("", "24642", "Ann")).Texts.Count);
    }

    [ContentFact]
    public void ALineTypedInIsMcdDrawTextEntrysLitBoxWithTheTextAtNinetyInAndAWhiteCursor()
    {
        var d = Drawing();
        var s = new JoinScreen("10.0.0.2", "24642", "Ann");
        s.Press(TextKey.Select);
        var dialog = d.Dialog(s);
        int lead = d.Player.Leading;
        var box = dialog.Rects[^2];
        Assert.Equal(new DrawnRect(129, 83 - lead + 2, 260 - 129 - 10, lead + 2, OrbitScreenText.ConfirmHighlight), box);
        var text = dialog.Texts[1];
        Assert.Equal(("10.0.0.2", 130, OrbitScreenText.ConfirmText), (Words(text), text.Layout.Glyphs.Min(g => g.X), text.Color));
        // The cursor at the text's end: a line a pixel wide, the text's advances (its width, the last spacing off) on
        // from the box's left, and a pixel in.
        var cursor = dialog.Rects[^1];
        var (_, width, _, _, _, _) = d.Player.TextRectDeltas("10.0.0.2");
        Assert.Equal(new DrawnRect(129 + width + 1, box.Y + 1, 1, box.Height - 2, JoinScreenDrawing.Cursor), cursor);
        // Mid-line, a pixel back from the character's start.
        s.Press(TextKey.Home);
        Assert.Equal(new DrawnRect(129 - 1 + 1, box.Y + 1, 1, box.Height - 2, JoinScreenDrawing.Cursor), d.Dialog(s).Rects[^1]);
        s.Press(TextKey.Right);
        var (_, _, _, _, _, deltas) = d.Player.TextRectDeltas("10.0.0.2");
        Assert.Equal(129 + deltas[0] - 1 + 1, d.Dialog(s).Rects[^1].X);
    }

    [ContentFact]
    public void TheHostScreenIsAPopupOfItsLines()
    {
        var popup = TestContent.With(p => new MainMenuDrawing(UqmFont.Load(p, "font.starcon"), UqmFont.Load(p, "font.tiny")))
            .Popup(new HostScreen(24642, null, new[] { "192.168.1.5" }, upnp: true).Text());
        // Each of its seven lines, the two empty ones drawing nothing, 8 apart.
        Assert.Equal(7, popup.Texts.Count);
        Assert.Equal(5, popup.Texts.Count(t => t.Layout.Glyphs.Count > 0));
        Assert.Equal(7 * 8 + 16, popup.Rects[^1].Height);
    }
}
