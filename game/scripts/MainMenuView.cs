// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The title and the main menu (stage 6a item 5) on UQM's 320 by 240
/// screen, as large as the window lets it be in whole pixels, black
/// round it: the title (graphics.title), or the menu's picture
/// (graphics.newgame frame 0) with the lit entry pulsing
/// (<see cref="MainMenuDrawing.PulseStep"/>), the version, and New Game's choice, the join screen (stage 6a
/// item 6, with its popup) or a popup over it; the host screen over black;
/// Super Melee's last picture fading out under it as it's left (stage 6d
/// item 7); the fades as the flow (<see cref="MainMenu"/>) has them. A headless run
/// draws nothing.
/// </summary>
public partial class MainMenuView : Node2D
{
    private ImageTexture? _title;
    private (ImageTexture Texture, Vector2 At)? _picture;
    private readonly List<(ImageTexture[] Steps, Vector2 At)> _lit = new();   // each entry's, by the pulse's step
    private long _menuSince = -1;   // UQM's ticks as the menu came up
    private int _step;              // the pulse's, held under a box (Flash_pause)
    private MainMenuDrawing? _drawing;
    private JoinScreenDrawing? _join;
    private MainMenu? _menu;

    public MainMenuView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>Whether to draw (not on a headless client).</summary>
    public bool Drawing { get; set; } = true;

    /// <summary>Reads the pictures and fonts; a failure is the content's (<see cref="ContentPackageException"/>).</summary>
    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        if (!Drawing)
            return;
        var maps = new ColorMaps();
        maps.Set(BinaryTable.Load(content, "colortable.main")[0]);
        _title = Texture(SpriteSheet.Load(sheets, MainMenuDrawing.TitleResource).Render(0, maps));
        var picture = SpriteSheet.Load(sheets, MainMenuDrawing.PictureResource);
        _lit.Clear();
        // Frame 0 centred on the screen (DrawRestartMenuGraphic); the lit frames at the screen's origin less their
        // hot spots (DrawRestartMenu's Flash_setOverlay at (0, 0)).
        var back = picture.Render(0, maps);
        _picture = (Texture(back), new Vector2((UqmCanvas.ScreenWidth - back.Width) >> 1, (UqmCanvas.ScreenHeight - back.Height) >> 1)
            - new Vector2(back.HotSpotX, back.HotSpotY));
        for (int i = 1; i < picture.Count; ++i)
        {
            var lit = picture.Render(i, maps);
            var steps = new ImageTexture[MainMenuDrawing.PulseSteps];
            for (int s = 0; s < steps.Length; ++s)
                steps[s] = Texture(MainMenuDrawing.Lit(back, lit, s));
            _lit.Add((steps, new Vector2(-lit.HotSpotX, -lit.HotSpotY)));
        }
        var starCon = UqmFont.Load(content, "font.starcon");
        _drawing = new MainMenuDrawing(starCon, UqmFont.Load(content, "font.tiny"));
        var strings = GameStrings.Load(content);
        _join = new JoinScreenDrawing(UqmFont.Load(content, "font.player"), starCon, i => strings[i]);
    }

    private static ImageTexture Texture(SpriteImage image) =>
        ImageTexture.CreateFromImage(Image.CreateFromData(image.Width, image.Height, false, Image.Format.Rgba8, image.Rgba));

    /// <summary>Shows the flow as it stands (null: nothing, a game being played).</summary>
    public void Show(MainMenu? menu)
    {
        _menu = menu;
        Visible = Drawing && menu is not null && menu.Phase is not (MainMenuPhase.Load or MainMenuPhase.Credits or MainMenuPhase.Done);
        long now = (long)(Time.GetTicksMsec() * 840 / 1000);
        if (menu is not { ShowsMenu: true })
            _menuSince = -1;
        else
        {
            if (_menuSince < 0)
                (_menuSince, _step) = (now, MainMenuDrawing.PulseStep(0));
            if (menu.Box == MainMenuBox.None)
                _step = MainMenuDrawing.PulseStep(now - _menuSince);
        }
        if (Visible)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (_menu is not { } menu)
            return;
        var size = GetViewportRect().Size;
        if (menu.OverMelee)
        {
            // Super Melee's last picture, the view under this one, fades out (stage 6d item 7).
            DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, (float)menu.Black));
            return;
        }
        float px = Mathf.Max(1, Mathf.Floor(Mathf.Min(size.X / UqmCanvas.ScreenWidth, size.Y / UqmCanvas.ScreenHeight)));
        var origin = ((size - new Vector2(UqmCanvas.ScreenWidth, UqmCanvas.ScreenHeight) * px) / 2).Floor();
        DrawRect(new Rect2(Vector2.Zero, size), Colors.Black);
        DrawSetTransform(origin, 0, new Vector2(px, px));
        if (menu.Phase == MainMenuPhase.Host)
        {
            // The host screen over black (stage 6a item 6), once the game hosted under it has said where it listens.
            if (_drawing is { } d && menu.Hosting is { } host)
                UqmText.Draw(this, d.Popup(host.Text()), Vector2.Zero, 1);
            DrawSetTransform(Vector2.Zero, 0, Vector2.One);
            return;
        }
        if (menu.ShowsTitle && _title is not null)
            DrawTexture(_title, Vector2.Zero);
        else if (menu.ShowsMenu && _picture is { } picture)
        {
            DrawTexture(picture.Texture, picture.At);
            int lit = MainMenuDrawing.LitFrame(menu.Selected) - 1;
            if (lit < _lit.Count)
                DrawTexture(_lit[lit].Steps[_step], _lit[lit].At);
            if (_drawing is { } d)
            {
                UqmText.Draw(this, d.VersionText(), Vector2.Zero, 1);
                if (menu.Box == MainMenuBox.NewGame)
                    UqmText.Draw(this, d.NewGameChoice(menu.JoinLit), Vector2.Zero, 1);
                else if (menu.Box == MainMenuBox.Popup && menu.PopupText is { } text)
                    UqmText.Draw(this, d.Popup(text), Vector2.Zero, 1);
                else if (menu.Box == MainMenuBox.Join && menu.Join is { } join && _join is { } j)
                {
                    UqmText.Draw(this, j.Dialog(join), Vector2.Zero, 1);
                    if (join.Message is { } said)
                        UqmText.Draw(this, d.Popup(said), Vector2.Zero, 1);
                }
            }
        }
        float black = (float)menu.Black;
        if (black > 0)
            DrawRect(new Rect2(0, 0, UqmCanvas.ScreenWidth, UqmCanvas.ScreenHeight), new Color(0, 0, 0, black));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
