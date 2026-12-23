// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Linq;
using Crateris.Core.Session;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// Setup (stage 6a item 7) drawn as the port's content screens are (the
/// stage 6 plan's question 11: the first-run and about screens' look): an
/// opaque panel over the main menu with the heading, the settings file's
/// problem, the page's lines as <see cref="SetupDrawing"/> has them (the
/// line with the focus lit, the highlighted option or slot marked), the
/// line's explanation where the page has any, the keys' help and a popup (a
/// message, or the binding's prompt). The keys are the main menu's
/// (<see cref="Main"/>); the view only shows.
/// </summary>
public partial class SetupView : PanelContainer
{
    private readonly Label _heading = NoticeLabels.Heading("");
    private readonly Label _problem = NoticeLabels.Paragraph("");
    private readonly VBoxContainer _rows = new();
    private readonly Label _about = NoticeLabels.Heading("");
    private readonly Label _help = NoticeLabels.Heading("");
    private readonly PanelContainer _popup = new() { Visible = false };
    private readonly Label _popupText = NoticeLabels.Heading("");
    private string? _shown;

    public SetupView()
    {
        NoticeLabels.Opaque(this);
        SetAnchorsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        AddChild(center);
        var box = new VBoxContainer { CustomMinimumSize = new Vector2(760, 0) };
        box.AddThemeConstantOverride("separation", 14);
        center.AddChild(box);
        _heading.AddThemeFontSizeOverride("font_size", 26);
        box.AddChild(_heading);
        _problem.AddThemeColorOverride("font_color", new Color(1f, 0.6f, 0.5f));
        box.AddChild(_problem);
        _rows.AddThemeConstantOverride("separation", 6);
        box.AddChild(_rows);
        // Two lines' room, so nothing moves as the focus goes to a line that has none.
        _about.CustomMinimumSize = new Vector2(760, 56);
        _about.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _about.AddThemeColorOverride("font_color", Ink(SetupInk.Label));
        box.AddChild(_about);
        _help.AddThemeColorOverride("font_color", Ink(SetupInk.Note));
        box.AddChild(_help);
        // The popup over the lines, centred.
        var popupCenter = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
        popupCenter.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(popupCenter);
        _popup.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.16f, 0.16f, 0.2f),
            BorderColor = new Color(0.7f, 0.7f, 0.8f),
            BorderWidthLeft = 2, BorderWidthTop = 2, BorderWidthRight = 2, BorderWidthBottom = 2,
            ContentMarginLeft = 24, ContentMarginRight = 24, ContentMarginTop = 16, ContentMarginBottom = 16,
        });
        _popupText.CustomMinimumSize = new Vector2(420, 0);
        _popup.AddChild(_popupText);
        popupCenter.AddChild(_popup);
    }

    /// <summary>The colour of each ink.</summary>
    public static Color Ink(SetupInk ink) => ink switch
    {
        SetupInk.Lit => new Color(1f, 0.85f, 0.35f),
        SetupInk.Option => new Color(0.5f, 0.5f, 0.55f),
        SetupInk.Value => Colors.White,
        SetupInk.Highlight => new Color(0.5f, 0.9f, 1f),
        SetupInk.Note => new Color(0.62f, 0.62f, 0.66f),
        _ => new Color(0.8f, 0.8f, 0.84f),
    };

    /// <summary>Shows Setup as it stands (null: hidden), redrawn only when it changed.</summary>
    public void Show(SetupScreen? setup)
    {
        Visible = setup is not null;
        if (setup is null)
        {
            _shown = null;
            return;
        }
        string key = $"{setup.Page}|{setup.State}|{setup.Focus}|{setup.Highlight}|{setup.Slot}|{setup.Describe()}|{setup.Entry?.Cursor}|"
            + string.Join("|", SetupScreen.Lines(setup.Page).Select(setup.NoteOf));
        if (key == _shown)
            return;
        _shown = key;
        _heading.Text = SetupDrawing.Heading(setup);
        _problem.Text = setup.FileProblem ?? "";
        _problem.Visible = setup.FileProblem is not null;
        foreach (var child in _rows.GetChildren())
            child.QueueFree();
        foreach (var row in SetupDrawing.Rows(setup))
        {
            var line = new RichTextLabel
            {
                BbcodeEnabled = true,
                FitContent = true,
                ScrollActive = false,
                AutowrapMode = TextServer.AutowrapMode.Off,
                CustomMinimumSize = new Vector2(760, 0),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            line.AddThemeFontSizeOverride("normal_font_size", 20);
            var text = new System.Text.StringBuilder(row.Focused ? "> " : "   ");
            foreach (var piece in row.Pieces)
                text.Append($"[color=#{Ink(piece.Ink).ToHtml(false)}]{Escape(piece.Text)}[/color]");
            line.Text = text.ToString();
            _rows.AddChild(line);
        }
        _about.Visible = SetupScreen.Lines(setup.Page).Any(l => SetupDrawing.About(l) is not null);
        _about.Text = SetupDrawing.About(setup.Focus) ?? "";
        _help.Text = SetupDrawing.Help(setup);
        _popupText.Text = SetupDrawing.Popup(setup) ?? "";
        _popup.Visible = SetupDrawing.Popup(setup) is not null;
    }

    // BBCode's brackets as text.
    private static string Escape(string text) =>
        string.Concat(text.Select(c => c switch { '[' => "[lb]", ']' => "[rb]", _ => c.ToString() }));
}
