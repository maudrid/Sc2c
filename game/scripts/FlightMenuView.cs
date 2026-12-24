// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Linq;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The hyperspace and system menus (stage 3c item 8; the plan's question
/// 4), over the hyperspace and system views while they're open, and the
/// system's with nothing lit while it isn't, as UQM keeps it there all
/// through a system's flight (<see cref="PlayerSession.SystemMenuIdle"/>): UQM's PC
/// menu box in the status area (DrawPCMenu, where the radar is: Starmap,
/// Manifest, Game menu, Navigate, or the Manifest's Cargo, Devices,
/// Roster, Exit), drawn as the orbit menu's is (<see cref="OrbitView"/>),
/// with the Manifest's cargo display and the host's Roster in the status
/// area above it; the Devices list is <see cref="DevicesView"/>'s. The
/// menu's message is in the message strip (<see cref="MessageStrip"/>).
/// </summary>
public partial class FlightMenuView : Control
{
    private FlightMenu? _menu;
    private bool _idle;            // the system's menu shown with nothing lit
    private DrawnMenu? _idleMenu;
    private WorldSnapshot? _snapshot;
    private string _me = "";
    private (System.Collections.Generic.IReadOnlyList<OrbitMenuItem> Items, OrbitMenuItem Selected, DrawnMenu Menu)? _layout;
    private readonly StampTextures _stamps = new();

    public FlightMenuView()
    {
        ClipContents = false;
        TextureFilter = TextureFilterEnum.Nearest;
        Size = SisScreen.Size;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>UQM's words and fonts for the menus (set once the content is open).</summary>
    public OrbitScreenText? Text { get; set; }

    /// <summary>The cargo display's icons (set with <see cref="Text"/>).</summary>
    public PlanetsideSprites? Sprites { get; set; }

    /// <summary>The roster's status area (set once the content is open): drawn while the Manifest's Roster is open.</summary>
    public RosterPanel? Roster { get; set; }

    /// <summary>The worths of the element categories, for the cargo display.</summary>
    public System.Collections.Generic.IReadOnlyList<int>? CategoryWorth { get; set; }

    /// <summary>Whether the giving screen covers the status area: the menu, which hasn't the keys meanwhile, isn't drawn.</summary>
    public bool MenuCovered { get; set; }

    /// <summary>Shows the player's hyperspace or system menu as it stands, or nothing: whether it's shown.</summary>
    public bool Show(PlayerSession player, Crateris.Core.Story.StoryRules? rules)
    {
        _menu = player.FlightMenu;
        _idle = player.SystemMenuIdle;
        _snapshot = player.Snapshot;
        _me = player.PlayerId;
        if (Roster is not null && rules is not null)
            Roster.Update(_menu?.Roster, _menu?.Fleet, player.Me, rules.RaceIndex, (long)(Time.GetTicksMsec() * 840 / 1000));
        QueueRedraw();
        return (_menu is not null || _idle) && Text is not null;
    }

    public override void _Draw()
    {
        if (Text is null || MenuCovered)
            return;
        if (_menu is not { } menu)
        {
            if (_idle)
                UqmText.Draw(this, _idleMenu ??= Text.Menu(FlightMenu.FirstPage, 0, highlight: false), SisScreen.StatusOrigin(this), SisScreen.Scale);
            return;
        }
        var items = menu.Items;
        if (!ReferenceEquals(_layout?.Items, items) || _layout.Value.Selected != menu.Selected)
            _layout = (items, menu.Selected, Text.Menu(items, items.ToList().IndexOf(menu.Selected)));
        var drawn = _layout.Value.Menu;
        var origin = SisScreen.StatusOrigin(this);
        if (Roster?.Texture is { } texture)
        {
            // The roster's status area, above the menu box, its highlight flashing (as orbit's).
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
        var hold = _snapshot?.Ships.FirstOrDefault(s => s.Id == _me)?.Hold;
        if (menu.CargoOpen && Sprites is not null && hold is { } cargo && CategoryWorth is not null)
        {
            // The Manifest's cargo display (DrawCargoStrings), the category's description in the status message box.
            var icon = Sprites.Image(PlanetsideSheet.MiscData, Crateris.Core.Content.ContactShapes.FirstMineralFrame + 3);
            foreach (var d in CargoDisplay.Draw(cargo, menu.CargoSelected, CategoryWorth, (icon.Width, icon.Height),
                         Text.Cargo(0), Text.Cargo(1)))
                _stamps.Draw(this, origin, d, Sprites, Text);
            UqmText.Draw(this, Text.StatusMessage(Text.Cargo(2 + menu.CargoSelected)), origin, SisScreen.Scale);
        }
        UqmText.Draw(this, drawn, origin, SisScreen.Scale);
    }
}
