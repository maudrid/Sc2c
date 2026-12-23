// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (gameopt.c SettingsMenu, DoSettings,
// FeedbackSetting, NameCaptainOrShip and DrawNameString; getchar.c
// DoTextEntry), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// The in-game Settings (stage 6a item 8), the local player's own: their
/// sound and music on or off (stage 6c item 9), and renaming their captain
/// and flagship.
/// </summary>
public sealed partial class PlayerSession
{
    /// <summary>
    /// The in-game Settings while they're up (<see cref="SettingsMenu"/>),
    /// opened by the game menu's Settings, over it; null otherwise. They
    /// take the menu keys; Cancel or Exit goes back to the game menu, its
    /// cursor on Settings. They close with the game menu (what it was
    /// opened from going).
    /// </summary>
    public SettingsMenu? Settings { get; private set; }

    /// <summary>
    /// The name being typed (NameCaptainOrShip's text entry: the buffer
    /// starts empty, at most <see cref="ShipNames.MaxBytes"/> bytes, and no
    /// wider than its box: <see cref="NameFits"/>) while Change Captain or
    /// Change Ship is chosen; null otherwise. It takes the keys as
    /// <see cref="PressName"/> gives them.
    /// </summary>
    public TextEntry? NameEntry { get; private set; }

    /// <summary>Whether <see cref="NameEntry"/> is the captain's name (else the flagship's).</summary>
    public bool NamingCaptain { get; private set; }

    /// <summary>
    /// Whether a name fits its box in the status area (DrawNameString's
    /// check: the captain's in TinyFont, the flagship's in StarConFont, its
    /// width and 2 less than the box's), set by the game from UQM's fonts;
    /// none: only the bytes count.
    /// </summary>
    public Func<bool, string, bool>? NameFits { get; set; }

    /// <summary>The joystick alphabet for naming (Up, Down, PageUp and PageDown at the cursor), set by the game from the content.</summary>
    public JoystickAlphabet? Joystick { get; set; }

    /// <summary>
    /// Whether the player's sound effects play (SOUND_DISABLED not set),
    /// set by the game from their settings as the session starts, changed by
    /// the Settings' Sound; the game keeps it in their settings. Never sent.
    /// </summary>
    public bool SoundOn { get; set; } = true;

    /// <summary>Whether the player's music plays (MUSIC_DISABLED not set), as <see cref="SoundOn"/>.</summary>
    public bool MusicOn { get; set; } = true;

    /// <summary>What the Settings last said that isn't UQM's status message (a name refused under the host's pause).</summary>
    public string SettingsMessage { get; private set; } = "";

    /// <summary>
    /// The status message the Settings put up (FeedbackSetting): "Sound ON"
    /// or "Sound OFF" while Sound is lit, and Music's the same
    /// (OPTION_STRING_BASE's words); "Enter name" (NAMING_STRING_BASE + 0)
    /// while Change Captain or Change Ship is lit or a name is typed; none
    /// otherwise (null).
    /// </summary>
    public string? SettingsFeedback =>
        NameEntry is not null || Settings is { SaysEnterName: true } ? "Enter name"
        : Settings?.Selected switch
        {
            SettingsItem.Sound => $"Sound {(SoundOn ? "ON" : "OFF")}",
            SettingsItem.Music => $"Music {(MusicOn ? "ON" : "OFF")}",
            _ => null,
        };

    private void OpenSettings()
    {
        Settings = new SettingsMenu();
        SettingsMessage = "";
        Log("Settings");
    }

    // Closes the Settings and the name typed (with the game menu, or left back to it).
    private void CloseSettings()
    {
        Settings = null;
        NameEntry = null;
        SettingsMessage = "";
    }

    // A key for the Settings (DoSettings): a held Select's or Cancel's repeats do nothing (one press, one choice).
    private void PressSettings(SettingsMenu menu, MenuKey key, bool repeat)
    {
        if (repeat && key is MenuKey.Select or MenuKey.Cancel)
            return;
        Sound(MenuPair.Menu.Of(key));   // the game menu's still
        var outcome = menu.Press(key);
        if (outcome != SettingsOutcome.None)
            SettingsMessage = "";
        switch (outcome)
        {
            case SettingsOutcome.Closed:
                CloseSettings();
                Log("Settings left");
                break;
            case SettingsOutcome.ToggleSound:
                SoundOn = !SoundOn;
                Heard.Switch(sound: true, SoundOn);
                Log($"Settings: {SettingsFeedback}");
                break;
            case SettingsOutcome.ToggleMusic:
                MusicOn = !MusicOn;
                Heard.Switch(sound: false, MusicOn);
                Log($"Settings: {SettingsFeedback}");
                break;
            case SettingsOutcome.NameCaptain:
            case SettingsOutcome.NameShip:
                bool captain = outcome == SettingsOutcome.NameCaptain;
                // NameCaptainOrShip: the buffer starts empty (tes.MaxSize: SIS_NAME_SIZE, with its NUL), each change
                // drawn in its box or refused (DrawNameString's width check).
                NameEntry = new TextEntry("", ShipNames.MaxBytes + 1, Joystick)
                {
                    Changed = e => NameFits?.Invoke(captain, e.Text) ?? true,
                };
                NamingCaptain = captain;
                Log(captain ? "Naming the captain" : "Naming the flagship");
                break;
        }
    }

    /// <summary>
    /// A key (and the characters typed with it) for the name typed
    /// (DoTextEntry): Enter keeps the text as the new name, sent to the host
    /// once (an empty name too, as UQM's; not while the host's own pause or
    /// a story pause is on, which refuse renaming: said, nothing sent); Esc leaves the old
    /// name; either goes back to the Settings, their cursor where it was.
    /// What the key did; nothing without a name being typed.
    /// </summary>
    public TextEntryStep PressName(TextKey? key, string? typed)
    {
        if (NameEntry is not { } entry)
            return TextEntryStep.None;
        Sound(MenuPair.Menu.Of(key));   // the game menu's still: the cursor's keys and Enter
        var step = entry.Step(typed, key);
        for (int i = 0; i < entry.Refusals; ++i)
            Sound(MenuSound.Failure);   // one for each character or change refused (DoTextEntry)
        string what = NamingCaptain ? "captain" : "flagship";
        if ((step & TextEntryStep.Done) != 0)
        {
            NameEntry = null;
            if (HostPaused && !WorldHeldForMenu || StoryPaused)
            {
                // The host refuses both (review round 1: a talkless time skip keeps the menu up, and a story pause's
                // snapshot can come before its talk): said here, nothing sent.
                SettingsMessage = StoryPaused ? "The story is paused: the name stays as it was."
                    : "The game is paused: the name stays as it was.";
                Sound(MenuSound.Failure);
                Log($"The {what}'s name \"{entry.Text}\" refused: the {(StoryPaused ? "story" : "game")} is paused");
            }
            else
            {
                _renames.Enqueue((NamingCaptain, entry.Text));
                Log($"The {what} renamed \"{entry.Text}\"");
            }
        }
        else if ((step & TextEntryStep.Cancelled) != 0)
        {
            NameEntry = null;
            Log($"The {what}'s naming given up");
        }
        return step;
    }

    // A menu key for the name typed (a script's: the game gives the keyboard's through PressName).
    private void PressNameMenuKey(MenuKey key, bool repeat)
    {
        if (repeat && key is MenuKey.Select or MenuKey.Cancel)
            return;
        PressName(key switch
        {
            MenuKey.Up => TextKey.Up,
            MenuKey.Down => TextKey.Down,
            MenuKey.Left => TextKey.Left,
            MenuKey.Right => TextKey.Right,
            MenuKey.PageUp => TextKey.PageUp,
            MenuKey.PageDown => TextKey.PageDown,
            MenuKey.Select => TextKey.Select,
            _ => TextKey.Cancel,
        }, null);
    }

    /// <summary>The Settings and the name typed, in words, for the status lines.</summary>
    private IEnumerable<string> SettingsLines()
    {
        if (NameEntry is { } entry)
        {
            var runes = entry.Text.EnumerateRunes().ToList();
            string Part(int from, int to) => string.Concat(runes.Skip(from).Take(to - from).Select(r => r.ToString()));
            yield return $"Settings: the {(NamingCaptain ? "captain's" : "flagship's")} name: "
                + Part(0, entry.Cursor) + "|" + Part(entry.Cursor, runes.Count);
            yield return NameEntryKeys;
        }
        else if (Settings is { } menu)
        {
            yield return "Settings: " + string.Join("  ", SettingsMenu.Shown.Select(i =>
                i == menu.Selected ? $"> {SettingsLabel(i)} <" : SettingsLabel(i)));
            yield return "Arrows: choose; Enter: select; Esc: back";
        }
        if (SettingsFeedback is { } feedback)
            yield return feedback;
        if (SettingsMessage != "")
            yield return SettingsMessage;
    }

    private const string NameEntryKeys = "Type the name; Enter: keep it; Esc: leave it as it was";

    /// <summary>A Settings entry's label, in messages.</summary>
    public static string SettingsLabel(SettingsItem item) => item switch
    {
        SettingsItem.Sound => "Sound",
        SettingsItem.Music => "Music",
        SettingsItem.ChangeCaptain => "Change Captain",
        SettingsItem.ChangeShip => "Change Ship",
        _ => "Exit",
    };
}
