// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;

namespace Crateris.Presentation;

/// <summary>How a piece of a Setup line is drawn.</summary>
public enum SetupInk
{
    /// <summary>A line's label, or a button's name.</summary>
    Label,
    /// <summary>The line with the focus's label (lit).</summary>
    Lit,
    /// <summary>A choice's option not chosen.</summary>
    Option,
    /// <summary>A choice's chosen option, a text's value, a control's key.</summary>
    Value,
    /// <summary>The option, slot or text the keys act on (on the line with the focus).</summary>
    Highlight,
    /// <summary>A line's note (the command line's option holding for the run), the file's problem, the keys' help.</summary>
    Note,
}

/// <summary>A piece of a Setup line: its words and how they're drawn.</summary>
public sealed record SetupPiece(string Text, SetupInk Ink);

/// <summary>A Setup line: its pieces left to right, and whether it has the focus.</summary>
public sealed record SetupRow(IReadOnlyList<SetupPiece> Pieces, bool Focused)
{
    /// <summary>The line's words.</summary>
    public string Text => string.Concat(Pieces.Select(p => p.Text));
}

/// <summary>
/// What Setup shows (stage 6a item 7), drawn as the port's content screens
/// are (the stage 6 plan's question 11: the first-run and about screens'
/// look, not UQM's setup widgets): the title and the page's, the settings
/// file's problem if it wasn't taken, a row a line (the label lit on the
/// line with the focus; a choice's options, the chosen one as a value and
/// the highlighted one marked; a volume's bar and its percent; a control's slots, its keys and the slot
/// highlighted; a text's value, with the cursor while it's typed in), each
/// setting's note (a command-line option holding for the run, the next start
/// it waits for: <see cref="SetupScreen.NoteOf"/>), what the Sound page's
/// lines do (<see cref="About"/>), the keys'
/// help, and the popup (a message, or the binding's prompt).
/// </summary>
public static class SetupDrawing
{
    /// <summary>The keys' help under the lines, by what the keys act on.</summary>
    public const string LinesHelp = "Up/Down: choose a line   Enter: select   Esc: back",
        ChoiceHelp = "Left/Right: an option   Enter: choose it   Esc: back",
        SliderHelp = "Left/Right: quieter, louder   Esc: back",
        ControlHelp = "Left/Right: a slot   Enter: a new key   Delete: clear the slot   Esc: back",
        TextHelp = "Enter: type in it   Esc: back",
        EditingHelp = "Type, then Enter to keep it or Esc to put it back",
        PopupHelp = "Enter or Esc: close";

    /// <summary>The marks round the highlighted option or slot.</summary>
    public const string HighlightOpen = "[", HighlightClose = "]";

    /// <summary>A volume's bar: a mark each step of 5, as many lit as it's at.</summary>
    public const char BarMark = '|';

    /// <summary>
    /// What a line of the Sound page does and when it's heard, what the
    /// Controls page's Down is for, and the second player (stage 6d item 9) (UQM's tooltips, Widget_DrawToolTips; the
    /// port's words), or null for a line that says enough by itself.
    /// </summary>
    public static string? About(SetupLine line) => line switch
    {
        SetupLine.MusicVolume => "The music's volume.\nHeard once Setup is left.",
        SetupLine.EffectsVolume => "The volume of the battles', the menus' and the landers' sounds.\nHeard once Setup is left.",
        SetupLine.SpeechVolume => "The volume of the aliens' voices.\nHeard once Setup is left.",
        SetupLine.PositionalSound => "Battle sounds to the left or right, louder near and quieter far, as they are on your screen.\nHeard once Setup is left.",
        SetupLine.Music3do => "The 3DO version's music in place of the original where it has a track. Needs its add-on (F1).\nTakes effect from the game's next start.",
        SetupLine.Speech => "The aliens' lines spoken, as in the 3DO version. Needs the voiceovers' add-on (F1).\nTakes effect from the game's next start.",
        SetupLine.SecondPlayer => "The name and keys of a second player at this keyboard, in Super Melee.\nWith both sides played here, the top one is theirs.",
        SetupLine.SecondName => "What friends in the same melee see the second player as.",
        SetupLine.Down => "Moves down as you pick a ship in Super Melee, where Thrust moves up.\nA ship in flight has no use for it.",
        _ => null,
    };

    /// <summary>The page's heading: Setup, and the page's title past the first.</summary>
    public static string Heading(SetupScreen s) =>
        s.Page == SetupPage.Main ? SetupScreen.Title : $"{SetupScreen.Title}: {SetupScreen.PageTitle(s.Page)}";

    /// <summary>The page's rows, top to bottom.</summary>
    public static IReadOnlyList<SetupRow> Rows(SetupScreen s) => SetupScreen.Lines(s.Page).Select(l => Row(s, l)).ToList();

    private static SetupRow Row(SetupScreen s, SetupLine line)
    {
        bool focused = line == s.Focus;
        var pieces = new List<SetupPiece>();
        bool button = s.ValueText(line) is null && !SetupScreen.IsChoice(line);
        pieces.Add(new SetupPiece(button ? SetupScreen.Label(line) : $"{SetupScreen.Label(line)}: ", focused ? SetupInk.Lit : SetupInk.Label));
        if (SetupScreen.IsChoice(line))
        {
            var options = SetupScreen.Options(line);
            for (int i = 0; i < options.Count; ++i)
            {
                if (i > 0)
                    pieces.Add(new SetupPiece("  ", SetupInk.Option));
                bool marked = focused && s.State == SetupState.Lines && i == s.Highlight;
                var ink = marked ? SetupInk.Highlight : i == s.Chosen(line) ? SetupInk.Value : SetupInk.Option;
                pieces.Add(new SetupPiece(marked ? $"{HighlightOpen}{options[i]}{HighlightClose}" : options[i], ink));
            }
        }
        else if (SetupScreen.IsSlider(line))
        {
            const int step = ClientSettings.VolumeStep;
            int lit = (s.Volume(line) + step / 2) / step;
            pieces.Add(new SetupPiece(new string(BarMark, lit), focused ? SetupInk.Highlight : SetupInk.Value));
            pieces.Add(new SetupPiece(new string(BarMark, ClientSettings.MostVolume / step - lit), SetupInk.Option));
            pieces.Add(new SetupPiece($"  {s.ValueText(line)}", focused ? SetupInk.Highlight : SetupInk.Value));
        }
        else if (SetupScreen.ControlOf(line) is FlightControl control)
        {
            for (int slot = 0; slot < FlightKeys.Slots; ++slot)
            {
                if (slot > 0)
                    pieces.Add(new SetupPiece("  ", SetupInk.Option));
                string key = s.Keys.At(control, slot) ?? "-";
                bool marked = focused && slot == s.Slot;
                pieces.Add(new SetupPiece(marked ? $"{HighlightOpen}{key}{HighlightClose}" : key, marked ? SetupInk.Highlight : SetupInk.Value));
            }
        }
        else if (s.ValueText(line) is { } value)
        {
            bool editing = focused && s.State == SetupState.Editing && s.Entry is not null;
            if (editing)
            {
                // The text with the cursor where it is.
                var e = s.Entry!;
                var runes = e.Text.EnumerateRunes().Select(r => r.ToString()).ToList();
                string before = string.Concat(runes.Take(e.Cursor)), after = string.Concat(runes.Skip(e.Cursor));
                pieces.Add(new SetupPiece(before + "_" + after, SetupInk.Highlight));
            }
            else
                pieces.Add(new SetupPiece(value, SetupInk.Value));
        }
        if (s.NoteOf(line) is { } note)
            pieces.Add(new SetupPiece($"   ({note})", SetupInk.Note));
        return new SetupRow(pieces, focused);
    }

    /// <summary>The keys' help for what has the focus.</summary>
    public static string Help(SetupScreen s) => s.State switch
    {
        SetupState.Editing => EditingHelp,
        SetupState.Message => PopupHelp,
        SetupState.Binding => "",
        _ when SetupScreen.IsChoice(s.Focus) => ChoiceHelp,
        _ when SetupScreen.IsSlider(s.Focus) => SliderHelp,
        _ when SetupScreen.ControlOf(s.Focus) is not null => ControlHelp,
        _ when SetupScreen.IsText(s.Focus) => TextHelp,
        _ => LinesHelp,
    };

    /// <summary>The popup's words (a message, or the binding's prompt), or null when none is up.</summary>
    public static string? Popup(SetupScreen s) => s.State is SetupState.Message or SetupState.Binding ? s.Message : null;
}
