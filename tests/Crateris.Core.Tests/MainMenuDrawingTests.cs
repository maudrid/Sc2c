// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Content;
using Crateris.Core.Session;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The main menu's drawing (stage 6a item 5): the content's title and menu
/// picture with its five lit frames at their hot spots, the version as
/// DrawRestartMenuGraphic draws it, a popup as DoPopupWindow's
/// DrawLabelAsWindow, and New Game's choice as DrawConfirmationWindow.
/// </summary>
[Trait("Topic", "content")]
public class MainMenuDrawingTests
{
    private static MainMenuDrawing Drawing() =>
        TestContent.With(p => new MainMenuDrawing(UqmFont.Load(p, "font.starcon"), UqmFont.Load(p, "font.tiny")));

    private static string Words(DrawnText d) => string.Concat(d.Layout.Glyphs.Select(g => char.ConvertFromUtf32(g.Glyph.Char)));

    [ContentFact]
    public void ThePicturesAreTheTitleAndTheMenuWithItsFiveLitEntries()
    {
        var (title, menu) = TestContent.With(p =>
        {
            var sheets = new AnimationSheets(p);
            return (sheets[MainMenuDrawing.TitleResource], sheets[MainMenuDrawing.PictureResource]);
        });
        Assert.Single(title);
        Assert.Equal((320, 240), (title[0].Image.Width, title[0].Image.Height));
        Assert.Equal(6, menu.Count);
        Assert.Equal((320, 240, 0, 0), (menu[0].Image.Width, menu[0].Image.Height, menu[0].Frame.HotSpotX, menu[0].Frame.HotSpotY));
        // newgame.ani's hot spots: each lit entry over its words in the picture.
        Assert.Equal(new[] { (-105, -45), (-104, -77), (-91, -109), (-130, -141), (-139, -173) },
            menu.Skip(1).Select(f => (f.Frame.HotSpotX, f.Frame.HotSpotY)));
        Assert.Equal(MainMenu.Items.Count, menu.Count - 1);
    }

    [ContentFact]
    public void TheVersionIsUqmsInTinyFontAtTheBottomRightInWhite()
    {
        var v = Drawing().VersionText();
        Assert.Equal("v0.8.0", Words(v).ToLowerInvariant());
        Assert.Equal(MainMenuDrawing.White, v.Color);
        Assert.Equal(320 - 3, v.Layout.X + v.Layout.Width);   // ALIGN_RIGHT at SCREEN_WIDTH - 3
        Assert.Equal(240 - 2, v.Layout.Glyphs.Max(g => g.Y));   // the baseline at SCREEN_HEIGHT - 2
    }

    private const string Said = "The host closed the game. Too bad..";

    [ContentFact]
    public void APopupIsDrawLabelAsWindowsBoxInTheMiddleBlackOnTheShadowedBox()
    {
        var popup = Drawing().Popup(Said);
        // 35 characters: 35 * 6 + 16 wide, one line: 8 + 16 high, in the screen's middle.
        int w = Said.Length * 6 + 16, h = 24;
        int x = (320 - w) >> 1, y = (240 - h) >> 1;
        Assert.Equal(OrbitScreenText.ShadowedBox(x, y, w, h, OrbitScreenText.ShadowBoxBackground, OrbitScreenText.ShadowBoxDark,
            OrbitScreenText.ShadowBoxMedium), popup.Rects);
        var line = Assert.Single(popup.Texts);
        Assert.Equal(Said.ToUpperInvariant(), Words(line).ToUpperInvariant());
        Assert.Equal(MainMenuDrawing.DialogText, line.Color);
        Assert.InRange(line.Layout.X + line.Layout.Width / 2, 159, 161);
        Assert.Equal(y + 16, line.Layout.Glyphs.Max(g => g.Y));   // the first baseline 16 below the top
    }

    [ContentFact]
    public void TheMousesMessageIsUqms()
    {
        string message = MainMenuDrawing.MouseMessage(TestContent.With(GameStrings.Load));
        Assert.StartsWith("Mouse input is not supported in UQM.\n", message);
        Assert.Equal(message.Split('\n'), MainMenuDrawing.PopupLines(message));   // on UQM's own lines
    }

    [ContentFact]
    public void ALongPopupIsWrappedAtSpacesEachLineEightBelowTheLast()
    {
        string message = "The saved game couldn't be loaded: There's no such file, and nothing was started.";
        var lines = MainMenuDrawing.PopupLines(message);
        Assert.True(lines.Count == 2 && lines.All(l => l.Length <= MainMenuDrawing.PopupLineChars), string.Join("|", lines));
        Assert.Equal(message, string.Join(" ", lines));
        Assert.Equal(new[] { "one", "two" }, MainMenuDrawing.PopupLines("one\ntwo"));
        var popup = Drawing().Popup(message);
        Assert.Equal(2, popup.Texts.Count);
        Assert.Equal(8, popup.Texts[1].Layout.Glyphs.Max(g => g.Y) - popup.Texts[0].Layout.Glyphs.Max(g => g.Y));
        Assert.Equal(2 * 8 + 16, popup.Rects[^1].Height);
        Assert.Equal(lines.Max(l => l.Length) * 6 + 16, popup.Rects[^1].Width);
    }

    [ContentFact]
    public void NewGamesChoiceIsDrawnAsReallyQuitIsTheAnswerLit()
    {
        var d = Drawing();
        var host = d.NewGameChoice(joinLit: false);
        var box = host.Rects[^1];
        Assert.Equal(OrbitScreenText.ShadowBoxBackground, box.Color);
        Assert.Equal(OrbitScreenText.ConfirmHeight, box.Height);
        Assert.Equal(Math.Max(OrbitScreenText.ConfirmWidth, d.StarCon.Width(MainMenu.ChoiceQuestion) + 16), box.Width);
        Assert.Equal(((320 - box.Width) >> 1, (240 - box.Height) >> 1), (box.X, box.Y));
        Assert.Equal(new[] { MainMenu.ChoiceQuestion, MainMenu.ChoiceHost, MainMenu.ChoiceJoin }.Select(t => t.ToUpperInvariant()),
            host.Texts.Select(t => Words(t).ToUpperInvariant()));
        Assert.Equal((OrbitScreenText.ConfirmText, OrbitScreenText.ConfirmHighlight, OrbitScreenText.ConfirmText),
            (host.Texts[0].Color, host.Texts[1].Color, host.Texts[2].Color));
        var join = d.NewGameChoice(joinLit: true);
        Assert.Equal((OrbitScreenText.ConfirmText, OrbitScreenText.ConfirmHighlight), (join.Texts[1].Color, join.Texts[2].Color));
        // The answers 10 below the question, at the box's quarter and three quarters.
        int Middle(TextLayout l) => l.X + l.Width / 2;
        Assert.Equal(10, host.Texts[1].Layout.Glyphs.Max(g => g.Y) - host.Texts[0].Layout.Glyphs.Max(g => g.Y));
        Assert.InRange(Middle(host.Texts[1].Layout), box.X + box.Width / 4 - 1, box.X + box.Width / 4 + 1);
        Assert.InRange(Middle(host.Texts[2].Layout), box.X + box.Width * 3 / 4 - 1, box.X + box.Width * 3 / 4 + 1);
    }

    // DoRestart's flash: (6 * ONE_SECOND) / 16 up, as long down, begun 3/16 in, in flash.c's nine steps.
    [Fact]
    public void TheLitEntryPulsesAsDoRestartsFlash()
    {
        Assert.Equal(4, MainMenuDrawing.PulseStep(0));
        Assert.Equal(8, MainMenuDrawing.PulseStep(158));
        Assert.Equal(4, MainMenuDrawing.PulseStep(158 + 157));
        Assert.Equal(0, MainMenuDrawing.PulseStep(158 + 315));
        Assert.Equal(MainMenuDrawing.PulseStep(0), MainMenuDrawing.PulseStep(630));
        Assert.Equal((-47, 0, 47), (MainMenuDrawing.PulseStrength(0), MainMenuDrawing.PulseStrength(4), MainMenuDrawing.PulseStrength(8)));
    }

    [Fact]
    public void ThePulseAddsTheLitFrameToThePictureUnderIt()
    {
        // A 3 x 1 picture of (100, 10, 250); a 2 x 1 lit frame at (1, 0): white, then black.
        var picture = new SpriteImage(3, 1, 0, 0, new byte[] { 1, 1, 1, 255, 100, 10, 250, 255, 100, 10, 250, 255 });
        var lit = new SpriteImage(2, 1, -1, 0, new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 });
        Assert.Equal(new byte[] { 146, 56, 255, 255, 100, 10, 250, 255 }, MainMenuDrawing.Lit(picture, lit, 8).Rgba);   // (255 * 47) >> 8 = 46
        Assert.Equal(new byte[] { 100, 10, 250, 255, 100, 10, 250, 255 }, MainMenuDrawing.Lit(picture, lit, 4).Rgba);
        Assert.Equal(new byte[] { 53, 0, 203, 255, 100, 10, 250, 255 }, MainMenuDrawing.Lit(picture, lit, 0).Rgba);     // (255 * -47) >> 8 = -47
    }
}
