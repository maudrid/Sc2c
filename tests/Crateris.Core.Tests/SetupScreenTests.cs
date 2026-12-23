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
/// Setup's model and what it shows (stage 6a item 7): UQM's setup menu's
/// keys (setupmenu.c, widgets.c: the focus wrapping, Cancel to a page's last
/// line and selecting it, Done back to the first page with its focus kept,
/// a choice's highlight moved by Left and Right and chosen by Select, a
/// control entry's slots, its rebinding and clearing, the text entries),
/// the volumes' sliders, the port's pages (display, sound, controls, player, network), the values
/// checked as they're typed, and the rows, help and popup drawn.
/// </summary>
[Trait("Topic", "world")]
public class SetupScreenTests
{
    private static SetupScreen Screen(ClientSettings? settings = null, IReadOnlyDictionary<SetupLine, string>? overrides = null) =>
        new(settings ?? new ClientSettings(), "sysname", overrides);

    private static void To(SetupScreen s, SetupLine line)
    {
        for (int i = 0; i < 20 && s.Focus != line; ++i)
            s.Press(TextKey.Down);
        Assert.Equal(line, s.Focus);
    }

    private static SetupScreen OnPage(SetupLine button, ClientSettings? settings = null, IReadOnlyDictionary<SetupLine, string>? overrides = null)
    {
        var s = Screen(settings, overrides);
        To(s, button);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        return s;
    }

    private static void Type(SetupScreen s, string text)
    {
        foreach (var r in text.EnumerateRunes())
            s.Press(null, r.ToString());
    }

    // ------------------------------------------------------------ the pages

    [Fact]
    public void TheFirstPagesButtonsOpenThePagesAndDoneComesBackWithTheFocusKept()
    {
        var s = Screen();
        Assert.Equal((SetupPage.Main, SetupState.Lines, SetupLine.Display), (s.Page, s.State, s.Focus));
        Assert.Equal(new[] { SetupLine.Display, SetupLine.Sound, SetupLine.Controls, SetupLine.Player, SetupLine.Network, SetupLine.Quit },
            SetupScreen.Lines(SetupPage.Main));
        // Up and Down wrap round the page's lines.
        var seen = new List<SetupLine>();
        for (int i = 0; i < 6; ++i)
        {
            Assert.Equal(SetupPress.Changed, s.Press(TextKey.Down));
            seen.Add(s.Focus);
        }
        Assert.Equal(new[] { SetupLine.Sound, SetupLine.Controls, SetupLine.Player, SetupLine.Network, SetupLine.Quit, SetupLine.Display }, seen);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Up));
        Assert.Equal(SetupLine.Quit, s.Focus);
        // A button's page opens on its first line; its Done comes back on that button.
        foreach (var (button, page, first) in new[]
                 {
                     (SetupLine.Display, SetupPage.Display, SetupLine.Fullscreen), (SetupLine.Sound, SetupPage.Sound, SetupLine.MusicVolume),
                     (SetupLine.Controls, SetupPage.Controls, SetupLine.Thrust),
                     (SetupLine.Player, SetupPage.Player, SetupLine.Name), (SetupLine.Network, SetupPage.Network, SetupLine.Port),
                 })
        {
            To(s, button);
            Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
            Assert.Equal((page, first), (s.Page, s.Focus));
            Assert.Equal(SetupLine.Done, SetupScreen.Lines(page)[^1]);
            Assert.Equal(SetupPress.Changed, s.Press(TextKey.Up));   // wraps to Done
            Assert.Equal(SetupLine.Done, s.Focus);
            Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
            Assert.Equal((SetupPage.Main, button), (s.Page, s.Focus));
        }
        Assert.False(s.Changed);
    }

    [Fact]
    public void CancelGoesToThePagesLastLineAndSelectsIt()
    {
        var s = OnPage(SetupLine.Player);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Cancel));   // Done: back to the first page
        Assert.Equal((SetupPage.Main, SetupLine.Player), (s.Page, s.Focus));
        Assert.Equal(SetupPress.Leave, s.Press(TextKey.Cancel));   // Quit Setup
        Assert.Equal(SetupLine.Quit, s.Focus);
        var q = Screen();
        To(q, SetupLine.Quit);
        Assert.Equal(SetupPress.Leave, q.Press(TextKey.Select));
        // Left, Right, Delete and the text keys do nothing on buttons; nor characters typed.
        var b = Screen();
        foreach (var k in new[] { TextKey.Left, TextKey.Right, TextKey.Delete, TextKey.Backspace, TextKey.Home, TextKey.PageUp })
            Assert.Equal(SetupPress.None, b.Press(k));
        Assert.Equal(SetupPress.None, b.Press(null, "x"));
        Assert.Equal(SetupPress.None, b.Bind("W"));   // no slot waits
    }

    // ------------------------------------------------------------ choices

    [Fact]
    public void AChoicesLeftAndRightMoveItsHighlightAndSelectChoosesIt()
    {
        var s = OnPage(SetupLine.Display);
        Assert.Equal((SetupLine.Fullscreen, 0), (s.Focus, s.Highlight));
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Right));
        Assert.Equal(1, s.Highlight);
        Assert.False(s.Settings.Fullscreen);   // highlighted, not chosen
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        Assert.True(s.Settings.Fullscreen && s.Changed);
        // The scale's five, wrapping; the highlight starts on the choice each time the focus comes to it.
        s.Press(TextKey.Down);
        Assert.Equal((SetupLine.WindowScale, 0), (s.Focus, s.Highlight));
        s.Press(TextKey.Left);
        Assert.Equal(4, s.Highlight);
        s.Press(TextKey.Left);
        s.Press(TextKey.Down);   // moved away unchosen: 175% highlighted, nothing chosen
        s.Press(TextKey.Up);
        Assert.Equal((100, 0), (s.Settings.WindowScale, s.Highlight));
        s.Press(TextKey.Left);
        s.Press(TextKey.Left);
        s.Press(TextKey.Select);
        Assert.Equal(175, s.Settings.WindowScale);
        s.Press(TextKey.Down);
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        Assert.True(s.Settings.ShowFps);
        // UPnP, on the network page.
        var n = OnPage(SetupLine.Network);
        n.Press(TextKey.Down);
        Assert.Equal((SetupLine.Upnp, 1), (n.Focus, n.Highlight));
        n.Press(TextKey.Right);
        n.Press(TextKey.Select);
        Assert.False(n.Settings.Upnp);
        Assert.Equal(new ClientSettings { Upnp = false }, n.Settings);
    }

    [Fact]
    public void TheWindowsFullscreenChangedOutsideSetupShowsOnItsLine()
    {
        var s = OnPage(SetupLine.Display);
        s.FullscreenChanged(true);
        Assert.Equal((true, 1), (s.Settings.Fullscreen, s.Highlight));
        Assert.False(s.Changed);   // F11 alone is no change (review round 2): Esc after it saves nothing
        Assert.False(s.Opened.Fullscreen);
        s.FullscreenChanged(false);
        Assert.False(s.Settings.Fullscreen);
        Assert.False(s.Changed);
        // Chosen in Setup it's a change, F11 after it or not.
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        Assert.True(s.Changed && s.Settings.Fullscreen);
        s.FullscreenChanged(false);   // F11 back: Setup shows the window as it is, nothing changed
        Assert.False(s.Changed);
        // Review round 3: Fullscreen chosen, then F11 to fullscreen: still a change, saved on leaving.
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        Assert.True(s.Changed && s.Settings.Fullscreen && !s.Opened.Fullscreen);
        s.FullscreenChanged(true);
        Assert.True(s.Changed && s.Settings.Fullscreen && !s.Opened.Fullscreen);
        // Review round 4: however many F11s come after, it's a change while the line stands apart from the opening.
        s.FullscreenChanged(false);
        Assert.False(s.Changed);
        s.FullscreenChanged(true);
        Assert.True(s.Changed && s.Settings.Fullscreen);
        // A change elsewhere keeps what the Display line shows, F11's.
        var f = OnPage(SetupLine.Display);
        f.FullscreenChanged(true);
        f.Press(TextKey.Down);
        f.Press(TextKey.Right);
        f.Press(TextKey.Select);
        Assert.True(f.Changed && f.Settings.Fullscreen && f.Settings.WindowScale != f.Opened.WindowScale);
        // Review round 5: a choice of the opening's (what's shown, or a choice back to it), then F11: no change.
        var same = OnPage(SetupLine.Display);
        same.Press(TextKey.Select);   // Windowed, as it opened
        same.FullscreenChanged(true);
        Assert.False(same.Changed);
        var back = OnPage(SetupLine.Display);
        back.Press(TextKey.Right);
        back.Press(TextKey.Select);
        back.Press(TextKey.Left);
        back.Press(TextKey.Select);
        Assert.False(back.Changed);
        back.FullscreenChanged(true);
        Assert.False(back.Changed);
        // Review round 6: F11 first, then a choice of what F11 shows, other than the opening: a change, both ways.
        var after = OnPage(SetupLine.Display);
        after.FullscreenChanged(true);
        after.Press(TextKey.Select);   // Fullscreen, as F11 shows it
        Assert.True(after.Changed && after.Settings.Fullscreen);
        var afterFull = OnPage(SetupLine.Display, new ClientSettings { Fullscreen = true });
        afterFull.FullscreenChanged(false);
        afterFull.Press(TextKey.Select);   // Windowed, as F11 shows it
        Assert.True(afterFull.Changed && !afterFull.Settings.Fullscreen);
        // And the mirror: opened fullscreen, Windowed chosen, F11 to windowed.
        var m = OnPage(SetupLine.Display, new ClientSettings { Fullscreen = true });
        Assert.Equal(1, m.Highlight);
        m.Press(TextKey.Left);
        m.Press(TextKey.Select);
        Assert.True(m.Changed && !m.Settings.Fullscreen);
        m.FullscreenChanged(false);
        Assert.True(m.Changed && !m.Settings.Fullscreen && m.Opened.Fullscreen);
    }

    // ------------------------------------------------------------ the sound page (stage 6c item 9)

    [Fact]
    public void AVolumesLeftAndRightTurnItByFiveHeldAtZeroAndAHundred()
    {
        var s = OnPage(SetupLine.Sound);
        Assert.Equal(new[]
        {
            SetupLine.MusicVolume, SetupLine.EffectsVolume, SetupLine.SpeechVolume, SetupLine.PositionalSound, SetupLine.Music3do,
            SetupLine.Speech, SetupLine.Done,
        }, SetupScreen.Lines(SetupPage.Sound));
        Assert.Equal(SetupPress.None, s.Press(TextKey.Right));   // at 100
        Assert.False(s.Changed);
        Assert.Equal(SetupPress.None, s.Press(TextKey.Select));   // a slider takes no Select
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Left));
        Assert.Equal(new ClientSettings { MusicVolume = 95 }, s.Settings);   // at once, no Select
        Assert.True(s.Changed);
        for (int i = 0; i < 18; ++i)
            s.Press(TextKey.Left);
        Assert.Equal(5, s.Settings.MusicVolume);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Left));
        Assert.Equal(SetupPress.None, s.Press(TextKey.Left));
        Assert.Equal((0, 100, 100), (s.Settings.MusicVolume, s.Settings.EffectsVolume, s.Settings.SpeechVolume));
        s.Press(TextKey.Down);
        s.Press(TextKey.Left);
        s.Press(TextKey.Down);
        s.Press(TextKey.Left);
        s.Press(TextKey.Left);
        s.Press(TextKey.Right);
        Assert.Equal((0, 95, 95), (s.Settings.MusicVolume, s.Settings.EffectsVolume, s.Settings.SpeechVolume));
        // A file's volume between two steps goes on from the nearest (GetGlobalOptions' rounding).
        foreach (var (at, left, right) in new[] { (42, 35, 45), (43, 40, 50), (98, 95, 100), (1, 0, 5) })
        {
            var l = OnPage(SetupLine.Sound, new ClientSettings { MusicVolume = at });
            Assert.Equal($"{at}%", l.ValueText(SetupLine.MusicVolume));
            l.Press(TextKey.Left);
            var r = OnPage(SetupLine.Sound, new ClientSettings { MusicVolume = at });
            r.Press(TextKey.Right);
            Assert.Equal((left, right), (l.Settings.MusicVolume, r.Settings.MusicVolume));
        }
    }

    [Fact]
    public void PositionalSoundThe3doMusicAndSpeechAreChosenAsAnyChoice()
    {
        var s = OnPage(SetupLine.Sound);
        To(s, SetupLine.PositionalSound);
        Assert.Equal(0, s.Highlight);   // off by default (question 33)
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        s.Press(TextKey.Down);
        Assert.Equal((SetupLine.Music3do, 1), (s.Focus, s.Highlight));
        s.Press(TextKey.Left);
        s.Press(TextKey.Select);
        s.Press(TextKey.Down);
        Assert.Equal((SetupLine.Speech, 1), (s.Focus, s.Highlight));
        s.Press(TextKey.Left);
        s.Press(TextKey.Select);
        Assert.Equal(new ClientSettings { PositionalSound = true, Music3do = false, Speech = false }, s.Settings);
    }

    [Fact]
    public void TheSoundPageShowsBarsWhatEachLineDoesAndWhatWaitsForTheNextStart()
    {
        var states = new Dictionary<SetupLine, AddonState> { [SetupLine.Music3do] = AddonState.Loaded, [SetupLine.Speech] = AddonState.Missing };
        SetupScreen Page(ClientSettings settings, IReadOnlyDictionary<SetupLine, string>? overrides = null)
        {
            var p = new SetupScreen(settings, "sysname", overrides, addons: l => states[l]);
            p.Press(TextKey.Down);
            p.Press(TextKey.Select);
            return p;
        }
        var s = Page(new ClientSettings { EffectsVolume = 40, SpeechVolume = 0 });
        var rows = SetupDrawing.Rows(s);
        Assert.Equal(new[]
        {
            $"Music volume: {new string('|', 20)}  100%", $"Effects volume: {new string('|', 20)}  40%", $"Speech volume: {new string('|', 20)}  0%",
            "Positional sound: Off  On", "3DO music: Off  On", "Speech: Off  On   (its add-on isn't here: F1)", "Done",
        }, rows.Select(r => r.Text));
        Assert.Equal((SetupInk.Lit, SetupInk.Highlight), (rows[0].Pieces[0].Ink, rows[0].Pieces[1].Ink));
        Assert.Equal((new string('|', 8), SetupInk.Value), (rows[1].Pieces[1].Text, rows[1].Pieces[1].Ink));
        Assert.Equal((new string('|', 12), SetupInk.Option), (rows[1].Pieces[2].Text, rows[1].Pieces[2].Ink));
        // A file's volume between two steps lights the nearest's marks.
        foreach (var (at, lit) in new[] { (42, 8), (43, 9), (2, 0), (3, 1), (98, 20) })
            Assert.Equal(lit, SetupDrawing.Rows(Page(new ClientSettings { MusicVolume = at }))[0].Pieces[1].Text.Length);
        Assert.Equal(SetupDrawing.SliderHelp, SetupDrawing.Help(s));
        Assert.StartsWith("Setup: Sound: > Music volume: 100% <  Effects volume: 40%", s.Describe());
        // What each line does; those that load as the program starts say so. Another page's lines say enough.
        foreach (var line in SetupScreen.Lines(SetupPage.Sound))
            Assert.Equal(line switch
            {
                SetupLine.Done => null,
                SetupLine.Music3do or SetupLine.Speech => "Takes effect from the game's next start.",
                _ => "Heard once Setup is left.",
            }, SetupDrawing.About(line)?.Split('\n')[^1]);
        Assert.Null(SetupDrawing.About(SetupLine.Fullscreen));
        // The add-ons' notes: a change waits for the next start, both ways; missing or broken, said only while it's on.
        string? Note(SetupLine line, bool on, AddonState state)
        {
            states[line] = state;
            return Page(new ClientSettings { Music3do = on, Speech = on }).NoteOf(line);
        }
        foreach (var line in new[] { SetupLine.Music3do, SetupLine.Speech })
        {
            Assert.Null(Note(line, true, AddonState.Loaded));
            Assert.Equal("from the game's next start", Note(line, false, AddonState.Loaded));
            Assert.Equal("from the game's next start", Note(line, true, AddonState.NotLoaded));
            Assert.Null(Note(line, false, AddonState.NotLoaded));
            Assert.Equal("its add-on isn't here: F1", Note(line, true, AddonState.Missing));
            Assert.Null(Note(line, false, AddonState.Missing));
            Assert.Equal("its add-on couldn't be opened", Note(line, true, AddonState.Failed));
            Assert.Null(Note(line, false, AddonState.Failed));
        }
        // The in-game Settings' Sound and Music off, and the command line's positional sound.
        var off = Page(new ClientSettings { SoundOn = false, MusicOn = false },
            new Dictionary<SetupLine, string> { [SetupLine.PositionalSound] = "--positional-sound" });
        Assert.Equal(new[]
        {
            "Music is OFF in the game's Settings", "Sound is OFF in the game's Settings", null, "--positional-sound holds for this run",
        }, SetupScreen.Lines(SetupPage.Sound).Take(4).Select(off.NoteOf));
    }

    // ------------------------------------------------------------ controls

    [Fact]
    public void AControlsSlotsAreMovedBetweenAndKeptAsTheFocusMoves()
    {
        var s = OnPage(SetupLine.Controls);
        Assert.Equal(new[]
        {
            SetupLine.Thrust, SetupLine.Down, SetupLine.Left, SetupLine.Right, SetupLine.Weapon, SetupLine.Special, SetupLine.Escape,
            SetupLine.DefaultKeys, SetupLine.SecondPlayer, SetupLine.Done,
        }, SetupScreen.Lines(SetupPage.Controls));
        Assert.Equal(0, s.Slot);
        s.Press(TextKey.Left);
        Assert.Equal(2, s.Slot);   // wrapping
        s.Press(TextKey.Right);
        s.Press(TextKey.Right);
        Assert.Equal(1, s.Slot);
        To(s, SetupLine.Weapon);
        Assert.Equal(1, s.Slot);   // Widget_ReceiveFocusControlEntry: the slot kept
    }

    [Fact]
    public void SelectWaitsForTheSlotsNewKeyWhichIsBoundTakenFromItsOldControl()
    {
        var s = OnPage(SetupLine.Controls);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        Assert.Equal(SetupState.Binding, s.State);
        Assert.Equal($"{SetupScreen.BindPrompt} Thrust (now Up).", s.Message);
        // While it waits, only the key bound does anything.
        foreach (var k in new[] { TextKey.Up, TextKey.Select, TextKey.Cancel, TextKey.Delete })
            Assert.Equal(SetupPress.None, s.Press(k));
        Assert.Equal(SetupPress.Changed, s.Bind("Space"));
        Assert.Equal((SetupState.Lines, (string?)null), (s.State, s.Message));
        Assert.Equal(new[] { "Space" }, s.Settings.Keys[FlightControl.Thrust]);
        Assert.Equal(new[] { "Enter", "Ctrl" }, s.Settings.Keys[FlightControl.Weapon]);   // taken from the weapon
        // An empty slot: the key added after the control's keys.
        s.Press(TextKey.Right);
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        Assert.Equal($"{SetupScreen.BindPrompt} Thrust (now none).", s.Message);
        s.Bind("W");
        Assert.Equal(new[] { "Space", "W" }, s.Settings.Keys[FlightControl.Thrust]);
        Assert.Equal(1, s.Slot);   // the slot highlighted is where the key went
    }

    [Fact]
    public void ThePortsOwnKeysAreRefusedSaidAndTheSlotKeptAsItWas()
    {
        var s = OnPage(SetupLine.Controls);
        To(s, SetupLine.Special);
        s.Press(TextKey.Select);
        Assert.Equal(SetupPress.Changed, s.Bind("F10"));
        Assert.Equal((SetupState.Message, "F10 is the game's own key: Special keeps its keys."), (s.State, s.Message));
        Assert.Equal(new[] { "Shift" }, s.Settings.Keys[FlightControl.Special]);
        Assert.False(s.Changed);
        Assert.Equal(SetupPress.None, s.Press(TextKey.Up));   // the message takes Select or Cancel alone
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Cancel));
        Assert.Equal((SetupState.Lines, SetupLine.Special), (s.State, s.Focus));
        Assert.Equal(SetupPress.None, s.Bind("V"));   // nothing waits now
    }

    [Fact]
    public void AKeyTheKeyboardCantNameAgainIsRefusedSaidAndTheSlotKeptAsItWas()
    {
        // Review round 1: a name the settings file couldn't take back (a typo, or a key Godot names but can't find by that name).
        var s = new SetupScreen(new ClientSettings(), "sysname", knownKey: k => k != "Kp8" && k != "Ö");
        s.Press(TextKey.Down);
        s.Press(TextKey.Down);
        s.Press(TextKey.Select);   // Controls, on Thrust
        s.Press(TextKey.Select);
        Assert.Equal(SetupPress.Changed, s.Bind("Kp8"));
        Assert.Equal((SetupState.Message, "Kp8 can't be bound: Thrust keeps its keys."), (s.State, s.Message));
        Assert.Equal(new[] { "Up" }, s.Settings.Keys[FlightControl.Thrust]);
        Assert.False(s.Changed);
        s.Press(TextKey.Select);
        s.Press(TextKey.Select);
        s.Bind("Ö");
        Assert.Equal("Ö can't be bound: Thrust keeps its keys.", s.Message);
        s.Press(TextKey.Cancel);
        s.Press(TextKey.Select);
        Assert.Equal(SetupPress.Changed, s.Bind("Kp 8"));   // one it knows binds
        Assert.Equal(new[] { "Kp 8" }, s.Settings.Keys[FlightControl.Thrust]);
    }

    [Fact]
    public void DeleteClearsASlotAndDefaultKeysPutsThePortsBack()
    {
        var s = OnPage(SetupLine.Controls);
        To(s, SetupLine.Weapon);
        s.Press(TextKey.Right);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Delete));
        Assert.Equal(new[] { "Enter", "Ctrl" }, s.Settings.Keys[FlightControl.Weapon]);
        s.Press(TextKey.Right);
        Assert.Equal(SetupPress.None, s.Press(TextKey.Delete));   // the third slot is empty now
        s.Press(TextKey.Up);
        s.Press(TextKey.Up);
        s.Press(TextKey.Up);
        s.Press(TextKey.Up);   // Thrust, its third slot
        Assert.Equal(SetupPress.None, s.Press(TextKey.Delete));
        To(s, SetupLine.DefaultKeys);
        Assert.Equal(SetupPress.None, s.Press(TextKey.Delete));   // not a control
        Assert.True(s.Changed);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        Assert.Equal(FlightKeys.Defaults, s.Settings.Keys);
        Assert.False(s.Changed);
    }

    // ------------------------------------------------------------ the second player's page (stage 6d item 9)

    private static SetupScreen OnSecondPage(ClientSettings? settings = null)
    {
        var s = OnPage(SetupLine.Controls, settings);
        To(s, SetupLine.SecondPlayer);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        Assert.Equal((SetupPage.SecondPlayer, SetupLine.SecondName), (s.Page, s.Focus));
        return s;
    }

    [Fact]
    public void TheSecondPlayersPageIsOpenedFromTheControlsAndGoesBackThere()
    {
        var s = OnSecondPage();
        Assert.Equal(new[]
        {
            SetupLine.SecondName, SetupLine.Thrust, SetupLine.Down, SetupLine.Left, SetupLine.Right, SetupLine.Weapon, SetupLine.Special,
            SetupLine.Escape, SetupLine.DefaultKeys, SetupLine.Done,
        }, SetupScreen.Lines(s.Page));
        Assert.Equal("Setup: Player 2", SetupDrawing.Heading(s));
        s.Press(TextKey.Cancel);
        Assert.Equal((SetupPage.Controls, SetupLine.SecondPlayer), (s.Page, s.Focus));
        s.Press(TextKey.Select);
        To(s, SetupLine.Done);
        s.Press(TextKey.Select);
        Assert.Equal((SetupPage.Controls, SetupLine.SecondPlayer), (s.Page, s.Focus));
        // And from there to the first page, on its Controls.
        s.Press(TextKey.Cancel);
        Assert.Equal((SetupPage.Main, SetupLine.Controls), (s.Page, s.Focus));
        Assert.False(s.Changed);
    }

    [Fact]
    public void TheSecondPlayersKeysAreBoundClearedAndPutBackByThemselves()
    {
        var s = OnSecondPage();
        To(s, SetupLine.Thrust);
        s.Press(TextKey.Select);
        Assert.Equal($"{SetupScreen.BindPrompt} Thrust (now W).", s.Message);
        s.Bind("Kp 8");
        To(s, SetupLine.Weapon);
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        s.Bind("B");   // from their special
        Assert.Equal("thrust Kp 8, down S, left A, right D, weapon V/B, special -, escape Escape", s.Settings.SecondKeys.ToString());
        Assert.Equal(1, s.Slot);
        s.Press(TextKey.Left);
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Delete));
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Delete));   // B, moved up
        Assert.Equal(SetupPress.None, s.Press(TextKey.Delete));
        Assert.Empty(s.Settings.SecondKeys[FlightControl.Weapon]);
        s.Press(TextKey.Select);
        s.Bind("t");
        Assert.Equal((SetupState.Message, "t is the game's own key: Weapon keeps its keys."), (s.State, s.Message));
        s.Press(TextKey.Select);
        Assert.Equal(FlightKeys.Defaults, s.Settings.Keys);   // none of it the first player's
        Assert.True(s.Changed);
        To(s, SetupLine.DefaultKeys);
        s.Press(TextKey.Select);
        Assert.Equal(new ClientSettings(), s.Settings);
        // The first player's Default keys leave the second's.
        s = OnSecondPage(new ClientSettings { Keys = FlightKeys.Defaults.With(FlightControl.Thrust, 0, "Kp 8") });
        To(s, SetupLine.Special);
        s.Press(TextKey.Delete);
        s.Press(TextKey.Cancel);
        To(s, SetupLine.DefaultKeys);
        s.Press(TextKey.Select);
        Assert.Equal((FlightKeys.Defaults, 0), (s.Settings.Keys, s.Settings.SecondKeys[FlightControl.Special].Count));
    }

    /// <summary>A key may be both players', as UQM's sets have it: each one's page says so, but of Escape, which does nothing in a melee.</summary>
    [Fact]
    public void AKeyBothPlayersHaveIsSaidOnBothPages()
    {
        var s = OnSecondPage();
        Assert.All(SetupDrawing.Rows(s), r => Assert.DoesNotContain(r.Pieces, p => p.Ink == SetupInk.Note));
        To(s, SetupLine.Left);
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        s.Bind("Up");
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        s.Bind("space");
        Assert.Equal("Turn left: A  Up  [space]   (Up, space: player 1's too)", SetupDrawing.Rows(s)[3].Text);
        s.Press(TextKey.Cancel);
        var rows = SetupDrawing.Rows(s).Select(r => r.Text).ToArray();
        Assert.Equal(("Thrust: Up  -  -   (Up: player 2's too)", "Turn left: Left  -  -", "Weapon: Enter  Space  Ctrl   (Space: player 2's too)", "Escape: Escape  -  -"),
            (rows[0], rows[2], rows[4], rows[6]));
        Assert.Equal(new[] { "Up" }, s.Settings.Keys[FlightControl.Thrust]);   // and it's still the first player's
        // Escape does nothing in Super Melee: a key of the one's that's the other's Escape is said on neither page.
        s.Press(TextKey.Select);
        To(s, SetupLine.Escape);
        s.Press(TextKey.Select);
        s.Bind("Down");
        Assert.Equal("Escape: Escape  [Down]  -", SetupDrawing.Rows(s)[7].Text);
        s.Press(TextKey.Cancel);
        Assert.Equal("Down: Down  -  -", SetupDrawing.Rows(s)[1].Text);
    }

    [Fact]
    public void TheSecondPlayersNameIsTypedInAndIsPlayer2WithoutOne()
    {
        var s = OnSecondPage(new ClientSettings { Name = "Ann" });
        Assert.Equal("Name: (Player 2)", SetupDrawing.Rows(s)[0].Text);
        Assert.NotNull(SetupDrawing.About(s.Focus));
        Assert.Contains("Super Melee", SetupDrawing.About(SetupLine.SecondPlayer));
        Assert.Equal(SetupDrawing.TextHelp, SetupDrawing.Help(s));
        s.Press(TextKey.Select);
        Assert.Equal("Name: _", SetupDrawing.Rows(s)[0].Text);
        Type(s, " Eve ");
        s.Press(TextKey.Select);
        Assert.Equal(("Ann", "Eve", "Eve"), (s.Settings.Name, s.Settings.SecondName, s.ValueText(SetupLine.SecondName)));
        s.Press(TextKey.Select);
        for (int i = 0; i < 3; ++i)
            s.Press(TextKey.Backspace);
        s.Press(TextKey.Select);
        Assert.Null(s.Settings.SecondName);
        Assert.False(s.Changed);
    }

    // ------------------------------------------------------------ text entries

    [Fact]
    public void TheNameIsTypedInAndAnEmptyOneIsTheSystemsUserName()
    {
        var s = OnPage(SetupLine.Player);
        Assert.Equal("(sysname)", s.ValueText(SetupLine.Name));
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        Assert.Equal((SetupState.Editing, ""), (s.State, s.Entry!.Text));
        Type(s, " Ann ");
        Assert.Equal(" Ann ", s.Text(SetupLine.Name));
        Assert.Equal(SetupPress.Changed, s.Press(TextKey.Select));
        Assert.Equal((SetupState.Lines, "Ann"), (s.State, s.Settings.Name));   // trimmed
        Assert.Equal("Ann", s.ValueText(SetupLine.Name));
        // Cancel puts it back; emptied, it's the system's again.
        s.Press(TextKey.Select);
        s.Press(TextKey.Backspace);
        Assert.Equal("An", s.Text(SetupLine.Name));
        s.Press(TextKey.Cancel);
        Assert.Equal(("Ann", SetupState.Lines), (s.Settings.Name, s.State));
        s.Press(TextKey.Select);
        for (int i = 0; i < 3; ++i)
            s.Press(TextKey.Backspace);
        s.Press(TextKey.Select);
        Assert.Null(s.Settings.Name);
        Assert.False(s.Changed);
    }

    [Fact]
    public void AnIdOrPortThatIsntOneIsSaidAndTheSettingKept()
    {
        var s = OnPage(SetupLine.Player, new ClientSettings { PlayerId = "abc" });
        s.Press(TextKey.Down);
        s.Press(TextKey.Select);
        for (int i = 0; i < 3; ++i)
            s.Press(TextKey.Backspace);
        s.Press(TextKey.Select);
        Assert.Equal((SetupState.Message, "A player id has 1 to 64 characters, not 0."), (s.State, s.Message));
        Assert.Equal("abc", s.Settings.PlayerId);
        s.Press(TextKey.Select);
        s.Press(TextKey.Select);
        Type(s, "-2");
        s.Press(TextKey.Select);
        Assert.Equal("abc-2", s.Settings.PlayerId);
        // The port: digits, 1 to 65535.
        var n = OnPage(SetupLine.Network);
        Assert.Equal("24642", n.Text(SetupLine.Port));
        n.Press(TextKey.Select);
        Type(n, "0");
        n.Press(TextKey.Select);
        Assert.Equal((SetupState.Message, "The network's port is a number from 1 to 65535, not \"246420\""), (n.State, n.Message));
        Assert.Equal(24642, n.Settings.Port);
        n.Press(TextKey.Cancel);
        n.Press(TextKey.Select);
        for (int i = 0; i < 5; ++i)
            n.Press(TextKey.Backspace);
        Type(n, "30000");
        n.Press(TextKey.Select);
        Assert.Equal(30000, n.Settings.Port);
    }

    [Fact]
    public void ATextEntryHoldsANamesSixtyFourCharacters()
    {
        var s = OnPage(SetupLine.Player);
        s.Press(TextKey.Select);
        Type(s, new string('n', 70));
        Assert.Equal(64, s.Entry!.Length);   // the buffer's 65 bytes with the terminator
        s.Press(TextKey.Select);
        Assert.Equal(new string('n', 64), s.Settings.Name);
    }

    // ------------------------------------------------------------ what's shown

    [Fact]
    public void TheRowsShowEachLinesLabelValueAndHighlight()
    {
        var s = OnPage(SetupLine.Display, new ClientSettings { WindowScale = 150 }, new Dictionary<SetupLine, string>());
        Assert.Equal("Setup: Display", SetupDrawing.Heading(s));
        Assert.Equal("Setup", SetupDrawing.Heading(Screen()));
        var rows = SetupDrawing.Rows(s);
        Assert.Equal(new[]
        {
            "Display: [Windowed]  Fullscreen", "Window scale: 100%  125%  150%  175%  200%", "Show FPS: No  Yes", "Done",
        }, rows.Select(r => r.Text));
        Assert.Equal(new[] { true, false, false, false }, rows.Select(r => r.Focused));
        Assert.Equal(SetupInk.Lit, rows[0].Pieces[0].Ink);
        Assert.Equal(SetupInk.Highlight, rows[0].Pieces[1].Ink);
        Assert.Equal(SetupInk.Option, rows[0].Pieces[3].Ink);
        Assert.Equal(SetupInk.Label, rows[1].Pieces[0].Ink);
        Assert.Equal(new[] { SetupInk.Option, SetupInk.Option, SetupInk.Value, SetupInk.Option, SetupInk.Option },
            rows[1].Pieces.Where(p => p.Text.Trim().Length > 0).Skip(1).Select(p => p.Ink));   // 150% chosen
        Assert.Equal(SetupDrawing.ChoiceHelp, SetupDrawing.Help(s));
        Assert.Null(SetupDrawing.Popup(s));
        s.Press(TextKey.Down);
        Assert.Equal("Window scale: 100%  125%  [150%]  175%  200%", SetupDrawing.Rows(s)[1].Text);
    }

    [Fact]
    public void ControlsShowTheirSlotsAndTheBindingsPrompt()
    {
        var s = OnPage(SetupLine.Controls);
        s.Press(TextKey.Right);
        var rows = SetupDrawing.Rows(s);
        Assert.Equal("Thrust: Up  [-]  -", rows[0].Text);
        Assert.Equal("Down: Down  -  -", rows[1].Text);   // the picks' key (stage 6d item 5), and what it's for
        Assert.Contains("Super Melee", SetupDrawing.About(SetupLine.Down));
        Assert.Null(SetupDrawing.About(SetupLine.Thrust));
        Assert.Equal("Weapon: Enter  Space  Ctrl", rows[4].Text);
        Assert.Equal(SetupDefaultKeysAndDone, rows.Skip(7).Select(r => r.Text));
        Assert.Equal(SetupDrawing.ControlHelp, SetupDrawing.Help(s));
        s.Press(TextKey.Select);
        Assert.Equal($"{SetupScreen.BindPrompt} Thrust (now none).", SetupDrawing.Popup(s));
        Assert.Equal("", SetupDrawing.Help(s));
        Assert.Equal($"Setup: Controls: {s.Message}", s.Describe());
        s.Bind("Kp 8");
        Assert.Equal("Thrust: Up  [Kp 8]  -", SetupDrawing.Rows(s)[0].Text);
        s.Press(TextKey.Right);
        s.Press(TextKey.Select);
        s.Bind("Q");
        Assert.Equal("Thrust: Up  Kp 8  [Q]", SetupDrawing.Rows(s)[0].Text);
        Assert.Equal(SetupDrawing.LinesHelp, SetupDrawing.Help(Screen()));
    }

    private static readonly string[] SetupDefaultKeysAndDone = { SetupScreen.DefaultKeysLabel, "Player 2", SetupScreen.DoneLabel };

    [Fact]
    public void ATextShowsItsCursorWhileTypedInAndACommandLineOptionHoldingIsNoted()
    {
        var s = OnPage(SetupLine.Player, new ClientSettings { Name = "Ann", PlayerId = "abc" },
            new Dictionary<SetupLine, string> { [SetupLine.Name] = "--name Bob" });
        Assert.Equal("Name: Ann   (--name Bob holds for this run)", SetupDrawing.Rows(s)[0].Text);
        Assert.Equal(SetupInk.Note, SetupDrawing.Rows(s)[0].Pieces[^1].Ink);
        Assert.Equal("Player id: abc", SetupDrawing.Rows(s)[1].Text);
        Assert.Equal(SetupDrawing.TextHelp, SetupDrawing.Help(s));
        s.Press(TextKey.Select);
        s.Press(TextKey.Left);
        Assert.Equal("Name: An_n   (--name Bob holds for this run)", SetupDrawing.Rows(s)[0].Text);
        Assert.Equal(SetupInk.Highlight, SetupDrawing.Rows(s)[0].Pieces[1].Ink);
        Assert.Equal(SetupDrawing.EditingHelp, SetupDrawing.Help(s));
        Assert.Equal("Setup: Player: > Name: Ann_ <  Player id: abc  Done", s.Describe());
        s.Press(TextKey.Cancel);
        s.Press(TextKey.Down);
        s.Press(TextKey.Select);
        s.Press(TextKey.Home);
        for (int i = 0; i < 3; ++i)
            s.Press(TextKey.Delete);
        s.Press(TextKey.Select);
        Assert.Equal(SetupDrawing.PopupHelp, SetupDrawing.Help(s));
        Assert.Equal("A player id has 1 to 64 characters, not 0.", SetupDrawing.Popup(s));
    }

    [Fact]
    public void DescribeMarksTheFocusTheHighlightAndTheSlot()
    {
        var s = Screen(problem: "bad");
        Assert.Equal("Setup: > Display <  Sound  Controls  Player  Network  Quit Setup", s.Describe());
        Assert.Equal("bad", s.FileProblem);
        s.Press(TextKey.Select);
        s.Press(TextKey.Right);
        Assert.Equal("Setup: Display: > Display: Windowed [Fullscreen] <  Window scale: 100%  Show FPS: No  Done", s.Describe());
        var c = OnPage(SetupLine.Controls);
        Assert.StartsWith("Setup: Controls: > Thrust: Up [slot 1] <  Down: Down  Turn left: Left", c.Describe());
    }

    private static SetupScreen Screen(string problem) => new(new ClientSettings(), "sysname", null, problem);

    [Fact]
    public void AnAddonThatWouldNotOpenIsFailedOnlyWhileTheSameFileIsThere()
    {
        string dir = Directory.CreateTempSubdirectory("crateris-addon-state-").FullName;
        try
        {
            var addon = new OfficialPackage("test", "uqm-0.8.0-test.uqm", 10, "", "", "test");
            string where = OfficialPackages.StoredPath(dir, addon);
            Directory.CreateDirectory(Path.GetDirectoryName(where)!);
            AddonState State(FileStamp? failed, bool loaded = false) => AddonStates.Of(dir, addon, loaded, failed);
            Assert.Null(OfficialPackages.StampOf(dir, addon));
            Assert.Equal(AddonState.Missing, State(null));
            // Cut short as the program started: it failed, whether or not its size is the official one's.
            var start = new DateTime(2026, 12, 22, 8, 0, 0, DateTimeKind.Utc);
            File.WriteAllBytes(where, new byte[4]);
            File.SetLastWriteTimeUtc(where, start);
            var cut = OfficialPackages.StampOf(dir, addon);
            Assert.Equal(AddonState.Failed, State(cut));
            // The official file in its place (F1's download): the next start's.
            File.WriteAllBytes(where, new byte[10]);
            File.SetLastWriteTimeUtc(where, start);
            Assert.Equal(AddonState.NotLoaded, State(cut));
            // One of the right size that failed, then another of that size.
            var damaged = OfficialPackages.StampOf(dir, addon);
            Assert.Equal(AddonState.Failed, State(damaged));
            File.SetLastWriteTimeUtc(where, start.AddMinutes(1));
            Assert.Equal(AddonState.NotLoaded, State(damaged));
            Assert.Equal(AddonState.NotLoaded, State(null));   // turned off as the program started
            Assert.Equal(AddonState.Loaded, State(null, loaded: true));
            File.Delete(where);
            Assert.Equal(AddonState.Missing, State(damaged));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
