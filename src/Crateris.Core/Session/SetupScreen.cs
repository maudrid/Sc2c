// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/setupmenu.c SetupMenu,
// DoSetupMenu, quit_sub_menu, rebind_control and clear_control;
// src/libs/graphics/widgets.c Widget_HandleEventMenuScreen,
// Widget_HandleEventChoice, Widget_ReceiveFocusChoice,
// Widget_HandleEventSlider and Widget_HandleEventControlEntry), Copyright Michael Martin 2004 and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Globalization;
using System.Text;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Net;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>Setup's pages: the first (the others' buttons), then one a part of the settings.</summary>
public enum SetupPage { Main, Display, Sound, Controls, SecondPlayer, Player, Network }

/// <summary>Setup's lines, page by page (<see cref="SetupScreen.Lines"/>).</summary>
public enum SetupLine
{
    // The first page: a button a page, then Quit Setup.
    Display, Sound, Controls, Player, Network, Quit,
    // Display: choices.
    Fullscreen, WindowScale, ShowFps,
    // Sound: sliders, then choices.
    MusicVolume, EffectsVolume, SpeechVolume, PositionalSound, Music3do, Speech,
    // Controls: a control entry a flight control, then the defaults' button and the second player's page's.
    Thrust, Down, Left, Right, Weapon, Special, Escape, DefaultKeys, SecondPlayer,
    // The second player's: a text entry, then the controls' lines as the Controls page has them.
    SecondName,
    // Player: text entries.
    Name, PlayerId,
    // Network: a text entry and a choice.
    Port, Upnp,
    // Every page but the first: back to it.
    Done,
}

/// <summary>Where Setup is.</summary>
public enum SetupState
{
    /// <summary>The lines, the focus on one.</summary>
    Lines,
    /// <summary>A text entry being typed in (<see cref="SetupScreen.Entry"/>).</summary>
    Editing,
    /// <summary>A control's slot waiting for its new key (<see cref="SetupScreen.Bind"/>).</summary>
    Binding,
    /// <summary>A message in a popup (a value refused, a key that can't be bound): Select or Cancel closes it.</summary>
    Message,
}

/// <summary>Where a 3DO add-on stands in this run (stage 6c item 9), for the notes on its Sound line (<see cref="SetupScreen.NoteOf"/>).</summary>
public enum AddonState
{
    /// <summary>Not in the user folder.</summary>
    Missing,
    /// <summary>There, not loaded: turned off as the program started, or got since.</summary>
    NotLoaded,
    /// <summary>Loaded as the program started.</summary>
    Loaded,
    /// <summary>There as the program started, but it wouldn't open, and the same file still is.</summary>
    Failed,
}

/// <summary>Finds an add-on's <see cref="AddonState"/>.</summary>
public static class AddonStates
{
    /// <summary>
    /// Where an add-on stands now: whether it was loaded as the program
    /// started, and the file that wouldn't open then (null: none). Another
    /// file put in its place since (F1's download) is one for the next start.
    /// </summary>
    public static AddonState Of(string userFolder, OfficialPackage package, bool loaded, FileStamp? failed) =>
        loaded ? AddonState.Loaded
        : failed is not null && OfficialPackages.StampOf(userFolder, package) == failed ? AddonState.Failed
        : OfficialPackages.IsInstalled(userFolder, package) ? AddonState.NotLoaded
        : AddonState.Missing;
}

/// <summary>What a key did on Setup.</summary>
public enum SetupPress { None, Changed, Leave }

/// <summary>
/// Setup (stage 6a item 7, the stage 6 plan's question 11), without
/// drawing: the main menu's Setup entry opens it over the menu, and leaving
/// it gives back <see cref="Settings"/>, which the client applies and keeps.
/// UQM's setup menu's keys and widgets (setupmenu.c), its pages the port's:
/// the first page's buttons open Display, Sound, Controls, Player and
/// Network, and Quit Setup leaves. On a page Up and
/// Down move the focus, wrapping (Widget_HandleEventMenuScreen), and Cancel
/// goes to the page's last line and selects it: Done, back to the first page
/// with its focus where it was (quit_sub_menu), or, on the first, Quit Setup.
/// The Controls page's Player 2 opens a page of its own (stage 6d item 9:
/// UQM's "Edit Controls", its control sets): the name and the keys of a
/// second player at this keyboard, in Super Melee; its Done is back on Controls.
/// A choice (fullscreen, the window's scale, FPS shown, UPnP): Left and
/// Right move its highlight, wrapping, and Select chooses it; the highlight
/// starts on the choice each time the focus comes to it
/// (Widget_HandleEventChoice, Widget_ReceiveFocusChoice). A volume
/// (stage 6c item 9): Left and Right turn it down and up by 5, to 0 and to
/// 100, at once (Widget_HandleEventSlider), Select nothing. A control entry
/// (a flight control's keys, <see cref="FlightKeys.Slots"/> slots): Left
/// and Right move between its slots (the slot kept as the focus moves to
/// another control), Select waits for the slot's new key
/// (<see cref="Bind"/>: rebind_control; a reserved key refused, said),
/// Delete clears it (clear_control); Default keys puts back the port's
/// keys. A text entry (the name, the id, the port): Select types in it
/// (DoTextEntry, the cursor at its end), Select keeping what was typed if
/// it's a value the setting takes (else said, and put back), Cancel
/// putting it back. An empty name is the system's user name.
/// </summary>
public sealed class SetupScreen
{
    /// <summary>The pages' and lines' words (the port's; UQM's own "Quit Setup" and "Done").</summary>
    public const string Title = "Setup", QuitLabel = "Quit Setup", DoneLabel = "Done", DefaultKeysLabel = "Default keys";

    /// <summary>The binding popup's words (the port's, as UQM's "Press the key you wish to use"), before the control's name.</summary>
    public const string BindPrompt = "Press the new key for";

    /// <summary>A text entry's buffer in UTF-8 bytes (a name or id's 64 characters of ASCII, with the terminator).</summary>
    public const int MaxSize = Protocol.MostNameChars + 1;

    private readonly JoystickAlphabet? _joystick;
    private readonly Func<SetupLine, AddonState>? _addons;
    private readonly Func<string, bool> _knownKey;   // whether a key's name can be bound (the settings file can name it again)
    private readonly Dictionary<SetupPage, SetupLine> _lastFocus = new();

    /// <param name="settings">The settings as Setup opens (the client's, with the window as it is).</param>
    /// <param name="systemName">The system's user name, which an empty name stands for.</param>
    /// <param name="overrides">The command line's options that hold for this run over a setting, by line (--name, --id, --port, --no-upnp).</param>
    /// <param name="problem">Why the settings file wasn't taken, if it wasn't.</param>
    /// <param name="addons">Where the 3DO music's add-on (<see cref="SetupLine.Music3do"/>) and the voices' (<see cref="SetupLine.Speech"/>) stand in this run, for their lines' notes (none: no notes).</param>
    /// <param name="joystick">The joystick alphabet for the text entries (text.joyalpha; none: Up and Down do nothing in them).</param>
    public SetupScreen(ClientSettings settings, string systemName = "", IReadOnlyDictionary<SetupLine, string>? overrides = null,
                       string? problem = null, JoystickAlphabet? joystick = null, Func<string, bool>? knownKey = null,
                       Func<SetupLine, AddonState>? addons = null)
    {
        Settings = Opened = settings;
        _knownKey = knownKey ?? (_ => true);
        SystemName = systemName;
        Overrides = overrides ?? new Dictionary<SetupLine, string>();
        FileProblem = problem;
        _joystick = joystick;
        _addons = addons;
    }

    /// <summary>The settings as Setup opened.</summary>
    public ClientSettings Opened { get; }

    /// <summary>The settings as they stand (what leaving gives back).</summary>
    public ClientSettings Settings { get; private set; }

    /// <summary>
    /// Whether anything was changed since Setup opened: the Display line only
    /// if its last choice in Setup was other than the opening (F11 alone is no change, review round 2) and
    /// stands apart from what Setup opened with, however many F11s came after
    /// (review rounds 3 and 4).
    /// </summary>
    public bool Changed => Settings with { Fullscreen = Opened.Fullscreen } != Opened
                           || (_displayChosen && Settings.Fullscreen != Opened.Fullscreen);

    private bool _displayChosen;   // whether the Display line's last choice in Setup was other than what Setup opened with

    /// <summary>The system's user name, which an empty Name stands for.</summary>
    public string SystemName { get; }

    /// <summary>The command line's options that hold for this run over a setting, by line.</summary>
    public IReadOnlyDictionary<SetupLine, string> Overrides { get; }

    /// <summary>Why the settings file wasn't taken, if it wasn't (shown at the top).</summary>
    public string? FileProblem { get; }

    public SetupPage Page { get; private set; } = SetupPage.Main;

    public SetupState State { get; private set; } = SetupState.Lines;

    /// <summary>The line with the focus (the page's first as it opens).</summary>
    public SetupLine Focus { get; private set; } = SetupLine.Display;

    /// <summary>On a choice with the focus: the option highlighted (its index in <see cref="Options"/>).</summary>
    public int Highlight { get; private set; }

    /// <summary>On a control entry with the focus: the slot highlighted.</summary>
    public int Slot { get; private set; }

    /// <summary>The text entry being typed in (with <see cref="SetupState.Editing"/>), on the line with the focus.</summary>
    public TextEntry? Entry { get; private set; }

    /// <summary>The popup's words (<see cref="SetupState.Message"/>, or the binding's prompt), else null.</summary>
    public string? Message { get; private set; }

    /// <summary>The lines of a page, top to bottom.</summary>
    public static IReadOnlyList<SetupLine> Lines(SetupPage page) => page switch
    {
        SetupPage.Main => new[] { SetupLine.Display, SetupLine.Sound, SetupLine.Controls, SetupLine.Player, SetupLine.Network, SetupLine.Quit },
        SetupPage.Display => new[] { SetupLine.Fullscreen, SetupLine.WindowScale, SetupLine.ShowFps, SetupLine.Done },
        // setupmenu.c's audio_widgets, without the sound driver (choice 15, on another page) and the UQM remixes (not offered).
        SetupPage.Sound => new[]
        {
            SetupLine.MusicVolume, SetupLine.EffectsVolume, SetupLine.SpeechVolume, SetupLine.PositionalSound,
            SetupLine.Music3do, SetupLine.Speech, SetupLine.Done,
        },
        SetupPage.Controls => new[]
        {
            SetupLine.Thrust, SetupLine.Down, SetupLine.Left, SetupLine.Right, SetupLine.Weapon, SetupLine.Special, SetupLine.Escape,
            SetupLine.DefaultKeys, SetupLine.SecondPlayer, SetupLine.Done,
        },
        SetupPage.SecondPlayer => new[]
        {
            SetupLine.SecondName, SetupLine.Thrust, SetupLine.Down, SetupLine.Left, SetupLine.Right, SetupLine.Weapon, SetupLine.Special,
            SetupLine.Escape, SetupLine.DefaultKeys, SetupLine.Done,
        },
        SetupPage.Player => new[] { SetupLine.Name, SetupLine.PlayerId, SetupLine.Done },
        _ => new[] { SetupLine.Port, SetupLine.Upnp, SetupLine.Done },
    };

    /// <summary>The page a page's Done goes back to.</summary>
    private static SetupPage PageBefore(SetupPage page) => page == SetupPage.SecondPlayer ? SetupPage.Controls : SetupPage.Main;

    /// <summary>The flight keys a page's controls are: the player's, or on its own page the second player's.</summary>
    public FlightKeys Keys => Page == SetupPage.SecondPlayer ? Settings.SecondKeys : Settings.Keys;

    private ClientSettings WithKeys(FlightKeys keys) =>
        Page == SetupPage.SecondPlayer ? Settings with { SecondKeys = keys } : Settings with { Keys = keys };

    /// <summary>The page a button opens.</summary>
    private static SetupPage? PageOf(SetupLine line) => line switch
    {
        SetupLine.Display => SetupPage.Display,
        SetupLine.Sound => SetupPage.Sound,
        SetupLine.Controls => SetupPage.Controls,
        SetupLine.SecondPlayer => SetupPage.SecondPlayer,
        SetupLine.Player => SetupPage.Player,
        SetupLine.Network => SetupPage.Network,
        _ => null,
    };

    /// <summary>A page's title.</summary>
    public static string PageTitle(SetupPage page) => page switch
    {
        SetupPage.Main => Title,
        SetupPage.Display => "Display",
        SetupPage.Sound => "Sound",
        SetupPage.Controls => "Controls",
        SetupPage.SecondPlayer => MeleePlayer.SecondPlayer,
        SetupPage.Player => "Player",
        _ => "Network",
    };

    /// <summary>A line's words (a button's name, a setting's label).</summary>
    public static string Label(SetupLine line) => line switch
    {
        SetupLine.Display => "Display",
        SetupLine.Sound => "Sound",
        SetupLine.Controls => "Controls",
        SetupLine.Player => "Player",
        SetupLine.Network => "Network",
        SetupLine.Quit => QuitLabel,
        SetupLine.Fullscreen => "Display",
        SetupLine.WindowScale => "Window scale",
        SetupLine.ShowFps => "Show FPS",
        SetupLine.MusicVolume => "Music volume",
        SetupLine.EffectsVolume => "Effects volume",
        SetupLine.SpeechVolume => "Speech volume",
        SetupLine.PositionalSound => "Positional sound",
        SetupLine.Music3do => "3DO music",
        SetupLine.Speech => "Speech",
        SetupLine.Thrust => "Thrust",
        SetupLine.Down => "Down",
        SetupLine.Left => "Turn left",
        SetupLine.Right => "Turn right",
        SetupLine.Weapon => "Weapon",
        SetupLine.Special => "Special",
        SetupLine.Escape => "Escape",
        SetupLine.DefaultKeys => DefaultKeysLabel,
        SetupLine.SecondPlayer => MeleePlayer.SecondPlayer,
        SetupLine.Name or SetupLine.SecondName => "Name",
        SetupLine.PlayerId => "Player id",
        SetupLine.Port => "Port",
        SetupLine.Upnp => "UPnP",
        _ => DoneLabel,
    };

    /// <summary>What a line is.</summary>
    public static bool IsChoice(SetupLine line) => line is SetupLine.Fullscreen or SetupLine.WindowScale or SetupLine.ShowFps or SetupLine.Upnp
        or SetupLine.PositionalSound or SetupLine.Music3do or SetupLine.Speech;

    /// <summary>Whether a line is a volume, a slider from 0 to <see cref="ClientSettings.MostVolume"/>.</summary>
    public static bool IsSlider(SetupLine line) => line is SetupLine.MusicVolume or SetupLine.EffectsVolume or SetupLine.SpeechVolume;

    /// <summary>A slider's volume as the settings stand (0 for a line that isn't one).</summary>
    public int Volume(SetupLine line) => line switch
    {
        SetupLine.MusicVolume => Settings.MusicVolume,
        SetupLine.EffectsVolume => Settings.EffectsVolume,
        SetupLine.SpeechVolume => Settings.SpeechVolume,
        _ => 0,
    };

    // Widget_HandleEventSlider: a step down or up, held at the ends, from the nearest step (GetGlobalOptions' rounding,
    // for a file's volume between two).
    private ClientSettings WithStep(SetupLine line, int d)
    {
        const int step = ClientSettings.VolumeStep;
        int volume = Math.Clamp((Volume(line) + step / 2) / step * step + d * step, 0, ClientSettings.MostVolume);
        return line switch
        {
            SetupLine.MusicVolume => Settings with { MusicVolume = volume },
            SetupLine.EffectsVolume => Settings with { EffectsVolume = volume },
            _ => Settings with { SpeechVolume = volume },
        };
    }

    /// <summary>
    /// What holds for this run over a line's setting, or what it waits for
    /// (stage 6c item 9), or null: the command line's option; on the
    /// 3DO music and the speech, which load as the program starts (as
    /// UQM's), the next start a change waits for, or their add-on missing;
    /// on the music's and effects' volumes, the in-game Settings' Music or
    /// Sound turned off; on a control, a key of it that the other player at
    /// this keyboard has too (in Super Melee it's both's; Escape does nothing there).
    /// </summary>
    public string? NoteOf(SetupLine line)
    {
        if (Overrides.TryGetValue(line, out string? option))
            return $"{option} holds for this run";
        switch (line)
        {
            case SetupLine.MusicVolume when !Settings.MusicOn:
                return "Music is OFF in the game's Settings";
            case SetupLine.EffectsVolume when !Settings.SoundOn:
                return "Sound is OFF in the game's Settings";
            case var _ when ControlOf(line) is { } control and not FlightControl.Escape:
                bool second = Page == SetupPage.SecondPlayer;
                var others = second ? Settings.Keys : Settings.SecondKeys;
                var shared = Keys[control].Where(key => others.ControlOf(key) is not (null or FlightControl.Escape)).ToArray();
                return shared.Length == 0 ? null : $"{string.Join(", ", shared)}: player {(second ? 1 : 2)}'s too";
            case SetupLine.Music3do or SetupLine.Speech when _addons is not null:
                bool on = Chosen(line) == 1;
                return _addons(line) switch
                {
                    AddonState.Loaded => on ? null : "from the game's next start",
                    AddonState.NotLoaded => on ? "from the game's next start" : null,
                    AddonState.Failed => on ? "its add-on couldn't be opened" : null,
                    _ => on ? "its add-on isn't here: F1" : null,
                };
        }
        return null;
    }

    public static bool IsText(SetupLine line) => line is SetupLine.Name or SetupLine.SecondName or SetupLine.PlayerId or SetupLine.Port;

    /// <summary>The flight control a control entry is, or null.</summary>
    public static FlightControl? ControlOf(SetupLine line) => line switch
    {
        SetupLine.Thrust => FlightControl.Thrust,
        SetupLine.Down => FlightControl.Down,
        SetupLine.Left => FlightControl.Left,
        SetupLine.Right => FlightControl.Right,
        SetupLine.Weapon => FlightControl.Weapon,
        SetupLine.Special => FlightControl.Special,
        SetupLine.Escape => FlightControl.Escape,
        _ => null,
    };

    /// <summary>A choice's options' words, in order (none for a line that isn't one).</summary>
    public static IReadOnlyList<string> Options(SetupLine line) => line switch
    {
        SetupLine.Fullscreen => new[] { "Windowed", "Fullscreen" },
        SetupLine.WindowScale => ClientSettings.Scales.Select(s => $"{s}%").ToArray(),
        SetupLine.ShowFps or SetupLine.Upnp => new[] { "No", "Yes" },
        SetupLine.PositionalSound or SetupLine.Music3do or SetupLine.Speech => new[] { "Off", "On" },
        _ => Array.Empty<string>(),
    };

    /// <summary>The option a choice has chosen (its index in <see cref="Options"/>), from the settings as they stand.</summary>
    public int Chosen(SetupLine line) => line switch
    {
        SetupLine.Fullscreen => Settings.Fullscreen ? 1 : 0,
        SetupLine.WindowScale => Math.Max(0, ClientSettings.Scales.ToList().IndexOf(Settings.WindowScale)),
        SetupLine.ShowFps => Settings.ShowFps ? 1 : 0,
        SetupLine.Upnp => Settings.Upnp ? 1 : 0,
        SetupLine.PositionalSound => Settings.PositionalSound ? 1 : 0,
        SetupLine.Music3do => Settings.Music3do ? 1 : 0,
        SetupLine.Speech => Settings.Speech ? 1 : 0,
        _ => 0,
    };

    private ClientSettings WithChoice(SetupLine line, int option) => line switch
    {
        SetupLine.Fullscreen => Settings with { Fullscreen = option == 1 },
        SetupLine.WindowScale => Settings with { WindowScale = ClientSettings.Scales[option] },
        SetupLine.ShowFps => Settings with { ShowFps = option == 1 },
        SetupLine.Upnp => Settings with { Upnp = option == 1 },
        SetupLine.PositionalSound => Settings with { PositionalSound = option == 1 },
        SetupLine.Music3do => Settings with { Music3do = option == 1 },
        SetupLine.Speech => Settings with { Speech = option == 1 },
        _ => Settings,
    };

    /// <summary>A text entry's line's text as it stands (the entry's while it's typed in), or null for another line.</summary>
    public string? Text(SetupLine line)
    {
        if (!IsText(line))
            return null;
        if (State == SetupState.Editing && Focus == line && Entry is { } e)
            return e.Text;
        return line switch
        {
            SetupLine.Name => Settings.Name ?? "",
            SetupLine.SecondName => Settings.SecondName ?? "",
            SetupLine.PlayerId => Settings.PlayerId ?? "",
            _ => Settings.Port.ToString(CultureInfo.InvariantCulture),
        };
    }

    /// <summary>
    /// The menu sounds in force (stage 6c item 7): DoSetupMenu's on the
    /// lines, select alone while a text entry is typed in
    /// (OnTextEntryEvent), none under a popup or while a slot waits for its key.
    /// </summary>
    public MenuPair SoundPair => State switch
    {
        SetupState.Lines => MenuPair.Menu,
        SetupState.Editing => MenuPair.SelectOnly,
        _ => MenuPair.None,
    };

    /// <summary>
    /// A key (UQM's menu keys and the text entry's, as <see cref="TextKey"/>;
    /// null for none) and the characters typed with it (only a text entry
    /// being typed in takes them). While a slot waits for its key, nothing
    /// but <see cref="Bind"/> does anything.
    /// </summary>
    public SetupPress Press(TextKey? key, string? typed = null)
    {
        switch (State)
        {
            case SetupState.Editing:
                return Type(key, typed);
            case SetupState.Message:
                if (key is not (TextKey.Select or TextKey.Cancel))
                    return SetupPress.None;
                (State, Message) = (SetupState.Lines, null);
                return SetupPress.Changed;
            case SetupState.Binding:
                return SetupPress.None;
        }
        var lines = Lines(Page);
        switch (key)
        {
            case TextKey.Up or TextKey.Down:
            {
                int at = lines.ToList().IndexOf(Focus), d = key == TextKey.Up ? -1 : 1;
                FocusOn(lines[(at + d + lines.Count) % lines.Count]);
                return SetupPress.Changed;
            }
            case TextKey.Left or TextKey.Right when IsChoice(Focus):
            {
                int n = Options(Focus).Count, d = key == TextKey.Left ? -1 : 1;
                Highlight = (Highlight + d + n) % n;
                return SetupPress.Changed;
            }
            case TextKey.Left or TextKey.Right when IsSlider(Focus):
            {
                var before = Settings;
                Settings = WithStep(Focus, key == TextKey.Left ? -1 : 1);
                return Settings == before ? SetupPress.None : SetupPress.Changed;
            }
            case TextKey.Left or TextKey.Right when ControlOf(Focus) is not null:
                // Widget_HandleEventControlEntry: between its slots (UQM's two), wrapping.
                Slot = (Slot + (key == TextKey.Left ? FlightKeys.Slots - 1 : 1)) % FlightKeys.Slots;
                return SetupPress.Changed;
            case TextKey.Delete when ControlOf(Focus) is FlightControl cleared:
            {
                var before = Keys;
                Settings = WithKeys(before.Without(cleared, Slot));
                return before.Equals(Keys) ? SetupPress.None : SetupPress.Changed;
            }
            case TextKey.Cancel:
                // Widget_HandleEventMenuScreen's cancel: the focus to the last line, which is selected.
                FocusOn(lines[^1]);
                return Select();
            case TextKey.Select:
                return Select();
        }
        return SetupPress.None;
    }

    private void FocusOn(SetupLine line)
    {
        Focus = line;
        if (IsChoice(line))
            Highlight = Chosen(line);   // Widget_ReceiveFocusChoice
    }

    private SetupPress Select()
    {
        if (Focus == SetupLine.Quit)
            return SetupPress.Leave;
        if (Focus == SetupLine.Done)
        {
            // quit_sub_menu: the page it was opened from, its focus where it was.
            Page = PageBefore(Page);
            FocusOn(_lastFocus[Page]);
            return SetupPress.Changed;
        }
        if (PageOf(Focus) is SetupPage page)
        {
            _lastFocus[Page] = Focus;
            Page = page;
            FocusOn(Lines(page)[0]);
            return SetupPress.Changed;
        }
        if (IsChoice(Focus))
        {
            Settings = WithChoice(Focus, Highlight);
            if (Focus == SetupLine.Fullscreen)
                _displayChosen = Settings.Fullscreen != Opened.Fullscreen;   // the last choice's (review round 5: one choosing the opening's is none)
            return SetupPress.Changed;
        }
        if (ControlOf(Focus) is FlightControl control)
        {
            (State, Message) = (SetupState.Binding, $"{BindPrompt} {Label(Focus)} ({ControlKeyText(control, Slot)}).");
            return SetupPress.Changed;
        }
        if (Focus == SetupLine.DefaultKeys)
        {
            Settings = WithKeys(Page == SetupPage.SecondPlayer ? FlightKeys.SecondDefaults : FlightKeys.Defaults);
            return SetupPress.Changed;
        }
        if (IsText(Focus))
        {
            Entry = new TextEntry(Fit(Text(Focus)!), MaxSize, _joystick);
            State = SetupState.Editing;
            return SetupPress.Changed;
        }
        return SetupPress.None;
    }

    // The slot's key as the binding prompt says it.
    private string ControlKeyText(FlightControl control, int slot) =>
        Keys.At(control, slot) is { } key ? $"now {key}" : "now none";

    /// <summary>
    /// The key pressed while a slot waits for one (by the keyboard's name for
    /// it): the slot's key (taken from any other control that had it), or, for
    /// a key of the port's own (<see cref="FlightKeys.Reserved"/>) or one the
    /// keyboard can't name again (the constructor's knownKey), said and the
    /// slot left as it was. Nothing when no slot waits.
    /// </summary>
    public SetupPress Bind(string key)
    {
        if (State != SetupState.Binding || ControlOf(Focus) is not FlightControl control || string.IsNullOrWhiteSpace(key))
            return SetupPress.None;
        if (FlightKeys.IsReserved(key))
        {
            (State, Message) = (SetupState.Message, $"{key} is the game's own key: {Label(Focus)} keeps its keys.");
            return SetupPress.Changed;
        }
        if (!_knownKey(key))
        {
            // A key the settings file couldn't name again (review round 1): not bound, as a reserved one.
            (State, Message) = (SetupState.Message, $"{key} can't be bound: {Label(Focus)} keeps its keys.");
            return SetupPress.Changed;
        }
        Settings = WithKeys(Keys.With(control, Slot, key));
        Slot = Keys[control].ToList().FindIndex(k => k == key);   // where it went (an empty slot's key after the control's others)
        (State, Message) = (SetupState.Lines, null);
        return SetupPress.Changed;
    }

    /// <summary>The window's fullscreen changed outside Setup (F11) while it's up: its Display line follows.</summary>
    public void FullscreenChanged(bool fullscreen)
    {
        // F11 alone is no change of Setup's (review round 2: Changed): it holds for the run, not saved unless something
        // else is, when what Setup shows is kept.
        Settings = Settings with { Fullscreen = fullscreen };
        if (Focus == SetupLine.Fullscreen)
            Highlight = Chosen(SetupLine.Fullscreen);
    }

    private SetupPress Type(TextKey? key, string? typed)
    {
        var step = Entry!.Step(typed, key);
        if ((step & TextEntryStep.Done) != 0)
        {
            string text = Entry.Text.Trim();
            (State, Entry) = (SetupState.Lines, null);
            string? problem = Take(Focus, text);
            if (problem is not null)
                (State, Message) = (SetupState.Message, problem);
            return SetupPress.Changed;
        }
        if ((step & TextEntryStep.Cancelled) != 0)
        {
            (State, Entry) = (SetupState.Lines, null);
            return SetupPress.Changed;
        }
        return (step & TextEntryStep.Changed) != 0 ? SetupPress.Changed : SetupPress.None;
    }

    // A text entry's text taken into the settings, or what's wrong with it (the setting as it was).
    private string? Take(SetupLine line, string text)
    {
        switch (line)
        {
            case SetupLine.Name or SetupLine.SecondName:
                if (Protocol.PlayerProblem("x", text) is { } nameProblem)
                    return nameProblem;
                string? name = text.Length == 0 ? null : text;
                Settings = line == SetupLine.Name ? Settings with { Name = name } : Settings with { SecondName = name };
                return null;
            case SetupLine.PlayerId:
                if (Protocol.PlayerProblem(text, "") is { } idProblem)
                    return idProblem;
                Settings = Settings with { PlayerId = text };
                return null;
            default:
                try
                {
                    Settings = Settings with { Port = Protocol.ParsePort(text, "The network") };
                    return null;
                }
                catch (ArgumentException e)
                {
                    return e.Message;
                }
        }
    }

    // Cut to what a text entry holds (whole characters), as the join screen's lines are.
    private static string Fit(string text)
    {
        var sb = new StringBuilder();
        int bytes = 0;
        foreach (var r in text.EnumerateRunes())
        {
            if (bytes + r.Utf8SequenceLength >= MaxSize)
                break;
            bytes += r.Utf8SequenceLength;
            sb.Append(r.ToString());
        }
        return sb.ToString();
    }

    /// <summary>The words a line shows after its label (a choice's chosen option, a slider's volume, a control's keys, a text's value), or null for a button.</summary>
    public string? ValueText(SetupLine line)
    {
        if (IsChoice(line))
            return Options(line)[Chosen(line)];
        if (IsSlider(line))
            return $"{Volume(line)}%";
        if (ControlOf(line) is FlightControl c)
            return Keys[c].Count == 0 ? "none" : string.Join(", ", Keys[c]);
        if (line is SetupLine.Name or SetupLine.SecondName && Text(line) is "" && !(State == SetupState.Editing && Focus == line))
            return $"({(line == SetupLine.Name ? SystemName : MeleePlayer.SecondPlayer)})";   // the name an empty one stands for
        return Text(line);
    }

    /// <summary>Setup as words, for the status lines and the log: "Setup", the page and its lines, the one with the focus marked, or the popup.</summary>
    public string Describe()
    {
        string page = Page == SetupPage.Main ? Title : $"{Title}: {PageTitle(Page)}";
        if (State is SetupState.Message or SetupState.Binding)
            return $"{page}: {Message}";
        return $"{page}: " + string.Join("  ", Lines(Page).Select(l =>
        {
            string line = ValueText(l) is { } v ? $"{Label(l)}: {v}{(State == SetupState.Editing && l == Focus ? "_" : "")}" : Label(l);
            if (l == Focus && IsChoice(l) && Highlight != Chosen(l))
                line += $" [{Options(l)[Highlight]}]";
            if (l == Focus && ControlOf(l) is not null)
                line += $" [slot {Slot + 1}]";
            return l == Focus ? $"> {line} <" : line;
        }));
    }
}
