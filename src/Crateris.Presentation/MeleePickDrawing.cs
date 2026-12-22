// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/pickmele.c:
// BuildPickMeleeFrame, FillPickMeleeFrame, CrossOutShip,
// UpdatePickMeleeFleetValue, DrawPickMeleeFrame, PickMelee_ChangedSelection,
// GetMeleeStarShips' flashes; src/uqm/confirm.c DrawConfirmationWindow;
// src/libs/graphics/widgets.c DrawShadowedBox), Copyright Paul Reiche, Fred
// Ford and Toys for Bob, Inc. 1992-2002, and the UQM contributors, under the
// GNU GPL 2 or later.

using System.Globalization;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>
/// Super Melee's picks and its game over as UQM draws them (stage 6d item
/// 5), over the battle: a side's box (its ships' icons, the dead crossed
/// out, the team's name, what the fleet cost and what's left of that), its
/// cursor's flash, and "Really Quit?". It draws what <see cref="Screen"/>
/// asks for as its turns go (<see cref="MeleePickScreen.Drawing"/>, taken
/// over here) onto the canvas, by changes as UQM does: a view paints what
/// each turn adds to <see cref="UqmCanvas.Drawn"/> over a raster it keeps
/// (<see cref="ScreenRaster"/>), which must hold the battle's last picture
/// as a pick or the game over begins.
///
/// UQM draws each side's box into a picture of its own as things change and
/// stamps that; here it's drawn in place, whole, each time it's shown.
/// </summary>
public sealed class MeleePickDrawing
{
    public const string BoxSheet = "graphics.meleepickship", StatusSheet = "graphics.status";

    // PICK_X_OFFS and so on: a side's slots, and its box round them.
    private const int SlotsX = 57, SlotsY = 24, SideSpace = 100, SlotSize = 18;
    private const int BoxWidth = 149, BoxHeight = 55;   // MELEE_WIDTH, MELEE_HEIGHT
    private const int CrossFrame = 3;                   // graphics.status'

    private const int ConfirmX = (UqmCanvas.ScreenWidth - OrbitScreenText.ConfirmWidth) >> 1,
        ConfirmY = (UqmCanvas.ScreenHeight - OrbitScreenText.ConfirmHeight) >> 1;

    private static Rgb C(int r, int g, int b) => Rgb.From15((byte)r, (byte)g, (byte)b);

    // PICK_BG_COLOR, PICK_VALUE_COLOR, PICKSHIP_TEAM_NAME_TEXT_COLOR, PICKSHIP_TEAM_START_VALUE_COLOR.
    private static readonly Rgb Black = C(0, 0, 0), Back = C(0x00, 0x01, 0x0F), ValueText = C(0x13, 0x00, 0x00),
        NameText = C(0x0A, 0x0A, 0x1F), StartingValueText = C(0x04, 0x05, 0x1F);

    private readonly UqmCanvas _c;
    private readonly ShipDescriptions _ships;
    private readonly Func<int, string> _gs;
    private readonly UqmFlash?[] _flashes = new UqmFlash?[2];
    private URect? _confirm;   // what's kept under "Really Quit?"

    /// <param name="canvas">What it's drawn on: its own.</param>
    /// <param name="screen">The picks; their <see cref="MeleePickScreen.Drawing"/> is set here, before their first <see cref="MeleePickScreen.Step"/>.</param>
    /// <param name="ships">The ships: their icons.</param>
    /// <param name="gameString">The game's strings.</param>
    public MeleePickDrawing(UqmCanvas canvas, MeleePickScreen screen, ShipDescriptions ships, Func<int, string> gameString)
    {
        _c = canvas;
        Screen = screen;
        _ships = ships;
        _gs = gameString;
        screen.Drawing = Draw;
    }

    public MeleePickScreen Screen { get; }

    /// <summary>What's been drawn, in order (the canvas's).</summary>
    public List<UqmDraw> Drawn => _c.Drawn;

    /// <summary>A side's box on the screen: the top side's above.</summary>
    public static URect BoxOf(int side) => new(SlotsX - 3, SlotsY - 9 + (MeleeBattle.Top - side) * SideSpace, BoxWidth, BoxHeight);

    /// <summary>What a side's cursor lights at a row and column, on the screen (<see cref="MeleePickScreen.Columns"/>: "?" and Exit).</summary>
    public static URect CursorRect(int side, int row, int column) =>
        new(SlotsX + SlotSize * column, SlotsY + SlotSize * row + (MeleeBattle.Top - side) * SideSpace, SlotSize, SlotSize);

    private URect CursorRect(int side) =>
        Screen.CursorOf(side) is { } at ? CursorRect(side, at.Row, at.Column) : throw new InvalidOperationException($"side {side} isn't picking");

    private void Draw(MeleePickDraw what, int side)
    {
        var old = _c.SetContext(_c.Screen);
        switch (what)
        {
            case MeleePickDraw.Screen:
                _c.SetBackground(Black);
                _c.Clear();
                break;
            case MeleePickDraw.Box:
                DrawBox(side);
                break;
            case MeleePickDraw.FlashStart:
                // Half again as bright and as it was in turn, a sixteenth of a second each; a player's elsewhere slowly fading.
                const long quick = MenuInput.OneSecond / 16, slow = MenuInput.OneSecond / 2;
                _flashes[side] = Screen.PickerOf(side) == MeleePicker.Elsewhere
                    ? new UqmFlash(_c, 2, 3, 2, slow, 0, slow, 0)
                    : new UqmFlash(_c, 2, 3, 2, 0, quick, 0, quick);
                _flashes[side]!.Start(CursorRect(side), Screen.Now);
                break;
            case MeleePickDraw.Flash:
                _flashes[side]?.Process(Screen.Now);
                break;
            case MeleePickDraw.FlashMoved:
                _flashes[side]?.Move(CursorRect(side), Screen.Now);
                break;
            case MeleePickDraw.FlashEnd:
                _flashes[side]?.End();
                _flashes[side] = null;
                break;
            case MeleePickDraw.Confirm:
                // SaveContextFrame, round the box and its shadow.
                _confirm = _c.SaveRect(new URect(ConfirmX - 2, ConfirmY - 2, OrbitScreenText.ConfirmWidth + 4, OrbitScreenText.ConfirmHeight + 4));
                DrawConfirm();
                break;
            case MeleePickDraw.ConfirmAnswer:
                DrawConfirm();
                break;
            case MeleePickDraw.ConfirmLeft:
                if (_confirm is { } kept)
                    _c.Restore(kept);
                _confirm = null;
                break;
        }
        _c.SetContext(old);
    }

    // FillPickMeleeFrame's box for a side as it stands, in the space context, whose corner is the box's here.
    private void DrawBox(int side)
    {
        var old = _c.SetContext(_c.Space);
        var clip = _c.ClipRect;
        _c.SetClipRect(BoxOf(side));
        // UQM's own picture is black where the frame's leaves it (its corners and round Exit's letters), whatever is under it.
        _c.SetForeground(Black);
        _c.FillRect(new URect(0, 0, BoxWidth, BoxHeight));
        _c.Stamp(BoxSheet, side, 0, 0);
        _c.SetForeground(Back);
        _c.FillRect(new URect(2, 2, BoxWidth - 23, BoxHeight - 11));
        _c.FillRect(new URect(4, BoxHeight - 9, BoxWidth - 9, 7));
        _c.SetFont("tiny");
        var team = Screen.Team(side);
        _c.SetForeground(NameText);
        _c.Text(BoxWidth >> 1, BoxHeight - 3, TextAlign.Center, team.Name);
        _c.SetForeground(StartingValueText);
        _c.Text(4, 7, TextAlign.Left, Number(Screen.StartingValue(side)));
        for (int slot = 0; slot < MeleeTeam.Slots; ++slot)
        {
            if (team[slot] != MeleeShip.None)
                _c.Stamp(_ships[team[slot].Id()].Graphics.Icons!, 0, 4 + SlotSize * (slot % MeleePickScreen.Columns),
                    10 + SlotSize * (slot / MeleePickScreen.Columns));
        }
        for (int slot = 0; slot < MeleeTeam.Slots; ++slot)
        {
            if (Screen.CrossedOut(side, slot))   // CrossOutShip
                _c.Stamp(StatusSheet, CrossFrame, 3 + SlotSize * (slot % MeleePickScreen.Columns), 9 + SlotSize * (slot / MeleePickScreen.Columns));
        }
        // UpdatePickMeleeFleetValue, over what the corner had: three digits' room.
        _c.SetForeground(Back);
        _c.FillRect(new URect(BoxWidth - 4 - 6 * 3, 2, 6 * 3, 5));
        _c.SetForeground(ValueText);
        _c.Text(BoxWidth - 4, 7, TextAlign.Right, Number(Screen.Value(side)));
        _c.SetClipRect(clip);
        _c.SetContext(old);
    }

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    // DrawConfirmationWindow.
    private void DrawConfirm()
    {
        const int w = OrbitScreenText.ConfirmWidth, h = OrbitScreenText.ConfirmHeight;
        bool yes = Screen.Quit is { Yes: true };
        foreach (var r in OrbitScreenText.ShadowedBox(ConfirmX, ConfirmY, w, h, OrbitScreenText.ShadowBoxBackground,
                     OrbitScreenText.ShadowBoxDark, OrbitScreenText.ShadowBoxMedium))
        {
            _c.SetForeground(r.Color);
            _c.FillRect(new URect(r.X, r.Y, r.Width, r.Height));
        }
        _c.SetFont("starcon");
        _c.SetForeground(OrbitScreenText.ConfirmText);
        _c.Text(ConfirmX + (w >> 1), ConfirmY + 8, TextAlign.Center, _gs(GameStrings.QuitMenuBase));   // "Really Quit?"
        _c.SetForeground(yes ? OrbitScreenText.ConfirmHighlight : OrbitScreenText.ConfirmText);
        _c.Text(ConfirmX + (w >> 2), ConfirmY + 18, TextAlign.Center, _gs(GameStrings.QuitMenuBase + 1));   // "Yes"
        _c.SetForeground(yes ? OrbitScreenText.ConfirmText : OrbitScreenText.ConfirmHighlight);
        _c.Text(ConfirmX + (w >> 2) + (w >> 1), ConfirmY + 18, TextAlign.Center, _gs(GameStrings.QuitMenuBase + 2));   // "No"
    }
}
