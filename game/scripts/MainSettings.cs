// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.Linq;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.World;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The client's settings (stage 6a item 7, the stage 6 plan's rule 8):
/// read from <c>user://settings.json</c> (or --settings FILE) as the program
/// starts, a bad file leaving the defaults for the run and saying so (the
/// log, and a popup as the main menu first shows); the player's id made and
/// kept there the first time (no id file of its own since item 7). The
/// command line's --name, --id, --port and --no-upnp hold for the run over
/// the settings, which they don't change. Setup, from the main menu, edits a
/// copy, given back as it's left: written if changed, and applied (the
/// display, the FPS shown, the keys, the sound's volumes and positional
/// effects, and the name, id, port and UPnP for the next game where the
/// command line doesn't hold; the 3DO music and speech from the program's
/// next start). The in-game Settings' Sound and Music are kept as they're
/// switched. F11 toggles fullscreen for the run anywhere (UQM's, not saved; Setup shows the window as it is,
/// and its leaving with a change keeps what it shows). The join screen's
/// Connect keeps the join, not over a bad file. The ship's keys are read through
/// the settings' <see cref="FlightKeys"/>.
/// </summary>
public partial class Main
{
    private ClientSettingsFile _settingsFile = null!;
    private ClientSettings _settings = new();   // the settings as applied (the file's, or the defaults, then Setup's)
    private Key[][] _controlKeys = Array.Empty<Key[]>();
    private Label _fps = null!;
    private SetupView _setupView = null!;
    private readonly SaveScreenKeys _setupKeys = new();
    private int _setupVisits, _settingsSaves;
    private string? _settingsSaveError;
    private bool _setupSaved;   // whether Setup has written the settings (its note about the file said until then)

    /// <summary>Whether the window is fullscreen now (F11's or the settings'); never in a headless run.</summary>
    private bool WindowFullscreen => !Headless && GetWindow().Mode is Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen;

    /// <summary>The main menu's popup as it first shows when the settings file wasn't taken (Setup says why).</summary>
    private const string SettingsNotTaken = "The settings couldn't be read: the defaults are used. Setup says why.";

    /// <summary>The window's size at 100% (the project's), which the window's scale multiplies; the views fit themselves to the window, as when it's maximised.</summary>
    private static readonly Vector2I BaseWindow = new((int)SisScreen.Window.X, (int)SisScreen.Window.Y);

    /// <summary>The system's user name (the name an empty setting stands for), without control characters, cut to a player name's length.</summary>
    private static string SystemName() =>
        new(System.Environment.UserName.Where(c => !char.IsControl(c)).Take(Protocol.MostNameChars).ToArray());

    /// <summary>The port a hosted game listens on: --port's, else the settings'.</summary>
    private int HostPort => _options.Port ?? _settings.Port;

    /// <summary>The join screen's Port line as it first opens: --port's, else the last join's, else the settings' port.</summary>
    private string JoinLinePort => (_options.Port ?? _settings.JoinPort ?? _settings.Port).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Whether a hosted game asks the router to forward its port: not with --no-upnp, else the settings'.</summary>
    private bool UseUpnp => _options.UseUpnp && _settings.Upnp;

    /// <summary>Whether Godot knows a key by this name (the settings file's keys).</summary>
    private static bool KnownKey(string name) => OS.FindKeycodeFromString(name) != Key.None;

    /// <summary>
    /// The settings read (before the name and id are taken), the window and
    /// the FPS label made to them; the player's id made and kept if the
    /// settings have none (unless --id gives the run's, or the file was bad:
    /// then this run's alone, the file not written over).
    /// </summary>
    private void LoadSettings(CanvasLayer fpsLayer)
    {
        string path = _options.SettingsPath ?? ProjectSettings.GlobalizePath("user://settings.json");
        _settingsFile = ClientSettingsFile.Load(path, KnownKey);
        _settings = _settingsFile.Settings;
        if (_settingsFile.Problem is { } problem)
        {
            GD.PrintErr(problem);
            _log.Add($"[{_frames}] {problem}");
        }
        else
            Log($"Settings: {(_settingsFile.Existed ? path : $"{path} (not there yet: the defaults)")}");
        foreach (var warning in _settingsFile.Warnings)
        {
            GD.PrintErr($"The settings in {path}: {warning}");
            _log.Add($"[{_frames}] The settings: {warning}");
        }
        // The window's top right corner.
        _fps = new Label
        {
            Visible = false, HorizontalAlignment = HorizontalAlignment.Right,
            AnchorLeft = 1, AnchorRight = 1, OffsetLeft = -160, OffsetRight = -10, OffsetTop = 4, OffsetBottom = 28,
        };
        _fps.AddThemeColorOverride("font_color", Colors.White);
        _fps.AddThemeColorOverride("font_outline_color", Colors.Black);
        _fps.AddThemeConstantOverride("outline_size", 4);
        fpsLayer.AddChild(_fps);
        _setupView = new SetupView { Visible = false };
        _screens.AddChild(_setupView);
        ApplySettings(null);
    }

    /// <summary>The player's id: --id's, else the settings', else one made and kept in the settings (not over a bad file).</summary>
    private string SettingsPlayerId()
    {
        if (_options.PlayerId is { } given)
            return given;
        if (_settings.PlayerId is { } kept)
            return kept;
        string id = Guid.NewGuid().ToString("N");
        _settings = _settings with { PlayerId = id };
        if (_settingsFile.StillBad)
            Log("The player id: a new one for this run only (the settings file isn't settings, and isn't written over unasked).");
        else
            SaveSettings("the player id made");
        return id;
    }

    /// <summary>The settings written (a bad file kept beside first); a failure logged and kept for the report.</summary>
    private bool SaveSettings(string why)
    {
        if (_settingsFile.Save(_settings, DateTime.Now, out string? error))
        {
            ++_settingsSaves;
            _settingsSaveError = null;
            Log($"Settings saved ({why}): {_settingsFile.Path}{(_settingsFile.KeptAs is { } kept && _settingsSaves == 1 ? $", the bad file kept as {kept}" : "")}");
            return true;
        }
        _settingsSaveError = error;
        string said = $"The settings couldn't be saved ({error}).";
        GD.PrintErr(said);
        _log.Add($"[{_frames}] {said}");
        return false;
    }

    /// <summary>
    /// The settings applied: the keys always, the display and the FPS label
    /// (the window only when its settings changed from <paramref name="before"/>,
    /// or at the start), the name and id where the command line doesn't hold.
    /// </summary>
    private void ApplySettings(ClientSettings? before)
    {
        _controlKeys = FlightKeys.Controls.Select(c => _settings.Keys[c].Select(OS.FindKeycodeFromString).Where(k => k != Key.None).ToArray()).ToArray();
        _fps.Visible = _settings.ShowFps && !Headless;
        if (before is null || before.Fullscreen != _settings.Fullscreen || before.WindowScale != _settings.WindowScale)
            ApplyWindow(_settings.Fullscreen);
        ApplySound();
        if (before is not null)
        {
            _name = _options.Name ?? _settings.Name ?? SystemName();
            if (_options.PlayerId is null && _settings.PlayerId is { } id)
                _ownPlayerId = id;
        }
    }

    /// <summary>The window fullscreen, or windowed at the settings' scale of the game's 960 by 720 (as the screen has room for), centred; the game fills it (project.godot's stretch), black only beside it on a screen of another shape.</summary>
    private void ApplyWindow(bool fullscreen)
    {
        if (Headless)
            return;
        var window = GetWindow();
        if (fullscreen)
        {
            if (window.Mode != Window.ModeEnum.Fullscreen)
                window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }
        if (window.Mode != Window.ModeEnum.Windowed)
            window.Mode = Window.ModeEnum.Windowed;
        var size = new Vector2I(BaseWindow.X * _settings.WindowScale / 100, BaseWindow.Y * _settings.WindowScale / 100);
        var room = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        if (room.Size.X > 0 && room.Size.Y > 0 && (size.X > room.Size.X || size.Y > room.Size.Y))
        {
            // Too big for the screen: the largest that fits, in the game's shape.
            float fit = Mathf.Min((float)room.Size.X / BaseWindow.X, (float)room.Size.Y / BaseWindow.Y);
            size = new Vector2I((int)(BaseWindow.X * fit), (int)(BaseWindow.Y * fit));
        }
        if (window.Size == size)
            return;
        window.Size = size;
        if (room.Size.X > 0)
            window.Position = room.Position + (room.Size - size) / 2;
        Log($"The window: {size.X} by {size.Y} ({_settings.WindowScale}% asked)");
    }

    /// <summary>F11 (UQM's KEY_FULLSCREEN): fullscreen toggled for the run, not saved; Setup, if up, shows it.</summary>
    private void ToggleFullscreen()
    {
        if (Headless)
            return;
        bool fullscreen = GetWindow().Mode is not (Window.ModeEnum.Fullscreen or Window.ModeEnum.ExclusiveFullscreen);
        ApplyWindow(fullscreen);
        _menu?.Setup?.FullscreenChanged(fullscreen);
        Log($"F11: {(fullscreen ? "fullscreen" : "windowed")}");
    }

    /// <summary>The FPS label's text, each frame it's shown.</summary>
    private void FollowFps()
    {
        if (_fps.Visible)
            _fps.Text = $"{Engine.GetFramesPerSecond()} FPS";
    }

    /// <summary>The ship's keys held, through the settings' flight keys (on a planet's surface, in a battle, or in flight).</summary>
    private ShipInput ReadKeys(bool onSurface, bool inBattle) =>
        FlightKeys.Read(c => (int)c < _controlKeys.Length && _controlKeys[(int)c].Any(Held), onSurface, inBattle);

    /// <summary>Setup as the main menu's Setup entry opens it: the settings as they stand, the window as it is.</summary>
    private SetupScreen NewSetupScreen()
    {
        ++_setupVisits;
        bool fullscreen = WindowFullscreen;
        var overrides = new Dictionary<SetupLine, string>();
        if (_options.Name is { } name)
            overrides[SetupLine.Name] = $"--name {name}";
        if (_options.PlayerId is { } id)
            overrides[SetupLine.PlayerId] = $"--id {id}";
        if (_options.Port is { } port)
            overrides[SetupLine.Port] = $"--port {port}";
        if (!_options.UseUpnp)
            overrides[SetupLine.Upnp] = "--no-upnp";
        if (_options.PositionalSound)
            overrides[SetupLine.PositionalSound] = "--positional-sound";
        // What's wrong with the file, until Setup has written it (review rounds 1 and 2: the keys left out are said
        // until then, though the player id's or the join's save has written the file without them).
        string? note = _setupSaved ? null
            : _settingsFile.Problem ?? (_settingsFile.Warnings.Count > 0
                ? $"The settings in {_settingsFile.Path}: {string.Join("; ", _settingsFile.Warnings)} (the settings saved leave them out)." : null);
        return new SetupScreen(Headless ? _settings : _settings with { Fullscreen = fullscreen }, SystemName(), overrides,
            note, _saveView.Joystick, KnownKey, AddonStateOf);
    }

    /// <summary>
    /// Setup left: its settings written if changed, and applied; the join
    /// screen's lines (kept for the run) given the new name, and the new
    /// port if they had the old.
    /// </summary>
    private void SetupLeft(MainMenu menu, SetupScreen setup)
    {
        var before = _settings;
        string oldPort = JoinLinePort, oldName = _name;
        // Left unchanged, the settings stay as they were: not the window's fullscreen Setup showed (F11's, for the run only).
        if (setup.Changed)
            _settings = setup.Settings;
        Log($"Setup left{(setup.Changed ? "" : ", nothing changed")}: {SettingsWords(_settings)}");
        if (setup.Changed)
        {
            if (SaveSettings("Setup"))
                _setupSaved = true;
            else
                menu.Tell($"The settings couldn't be saved: {_settingsSaveError}");
        }
        // The window set to what Setup shows, compared with what it really is (F11's fullscreen isn't in the settings:
        // review round 2). Left unchanged too (review round 4: a Display choice, F11 and a choice back are no change),
        // for the run only.
        ApplySettings(setup.Changed && !Headless ? before with { Fullscreen = WindowFullscreen } : before);
        if (!setup.Changed && !Headless && setup.Settings.Fullscreen != WindowFullscreen)
            ApplyWindow(setup.Settings.Fullscreen);
        var lines = menu.JoinLines;
        menu.JoinLines = (lines.Address, lines.Port == oldPort ? JoinLinePort : lines.Port, lines.Name == oldName ? _name : lines.Name);
        _joinLines = menu.JoinLines;
    }

    /// <summary>
    /// The join screen's Connect: the join kept in the settings (its address
    /// and port for the next time, and the name if it was changed on the
    /// screen, which is the player's from then on).
    /// </summary>
    private void KeepJoin(JoinScreen join, JoinTarget target)
    {
        var kept = _settings with { JoinAddress = join.Address, JoinPort = target.Port };
        if (target.Name != _name)
            kept = kept with { Name = target.Name };
        if (kept == _settings)
            return;
        _settings = kept;
        KeepSettings("the join");
    }

    /// <summary>The settings changed outside Setup written, but not over a file that isn't settings (only Setup writes over that). False if they couldn't be.</summary>
    private bool KeepSettings(string what)
    {
        if (!_settingsFile.StillBad)
            return SaveSettings(what);
        Log($"Kept for this run only: {what} (the settings file isn't settings, and isn't written over unasked: Setup writes it).");
        return true;
    }

    /// <summary>The sound's settings as words, for the log.</summary>
    private static string SoundWords(ClientSettings s) =>
        $"volumes music {s.MusicVolume}% effects {s.EffectsVolume}% speech {s.SpeechVolume}%, 3DO music {(s.Music3do ? "on" : "off")}, "
        + $"speech {(s.Speech ? "on" : "off")}{(s.SoundOn ? "" : ", Sound OFF")}{(s.MusicOn ? "" : ", Music OFF")}";

    /// <summary>The settings as words, for the log.</summary>
    private static string SettingsWords(ClientSettings s) =>
        $"{(s.Fullscreen ? "fullscreen" : "windowed")} {s.WindowScale}%, FPS {(s.ShowFps ? "shown" : "hidden")}, "
        + $"name {(s.Name is { } n ? $"\"{n}\"" : "(the system's)")}, id {s.PlayerId ?? "(none)"}, port {s.Port}, "
        + $"UPnP {(s.Upnp ? "on" : "off")}, {SoundWords(s)}, positional sound {(s.PositionalSound ? "on" : "off")}, keys {s.Keys}; "
        + $"second player {(s.SecondName is { } second ? $"\"{second}\"" : "(no name)")}, keys {s.SecondKeys}";

    /// <summary>
    /// A key (and the characters typed with it, or the key a slot waits for
    /// by name) to Setup, logged with what it did; leaving it applies and
    /// keeps its settings.
    /// </summary>
    private void PressSetupScreen(MainMenu menu, TextKey? key, string? typed, string? bind = null)
    {
        var setup = menu.Setup!;
        var before = setup.State;
        var did = bind is not null ? menu.BindSetup(bind) : menu.PressSetup(key, typed);
        HearMenu(menu.TakeSounds());
        if (did == SetupPress.Leave)
            SetupLeft(menu, setup);
        else if (did == SetupPress.Changed && (setup.State != SetupState.Editing || before != SetupState.Editing))
            Log(setup.Describe());
    }

    /// <summary>A key going down on Setup: the key a slot waits for (by Godot's name for it), else as the save screen's keyboard takes it.</summary>
    private void SetupScreenKey(MainMenu menu, InputEventKey k)
    {
        var setup = menu.Setup!;
        if (setup.State == SetupState.Binding)
        {
            if (!k.Echo && k.Keycode != Key.None)
                PressSetupScreen(menu, null, null, OS.GetKeycodeString(k.Keycode));
            return;
        }
        var state = setup.State == SetupState.Editing ? SaveScreenState.Naming : SaveScreenState.List;
        if (_setupKeys.Down(SaveInput(k.Keycode), (int)k.Unicode, k.Echo, state) is not var (saveKey, typed))
            return;
        PressSetupScreen(menu, TextKeyOf(saveKey), typed);
    }

    // The save screen keyboard's key as a text entry's (the join screen's and Setup's).
    private static TextKey? TextKeyOf(SaveKey? key) => key switch
    {
        SaveKey.Up => TextKey.Up,
        SaveKey.Down => TextKey.Down,
        SaveKey.Left => TextKey.Left,
        SaveKey.Right => TextKey.Right,
        SaveKey.PageUp => TextKey.PageUp,
        SaveKey.PageDown => TextKey.PageDown,
        SaveKey.Select => TextKey.Select,
        SaveKey.Cancel or SaveKey.Escape => TextKey.Cancel,
        SaveKey.Home => TextKey.Home,
        SaveKey.End => TextKey.End,
        SaveKey.Delete => TextKey.Delete,
        SaveKey.Backspace => TextKey.Backspace,
        _ => null,
    };

    /// <summary>The report's account of the settings.</summary>
    private object SettingsReport() => new
    {
        file = _settingsFile.Path,
        existed = _settingsFile.Existed,
        problem = _settingsFile.Problem,
        warnings = _settingsFile.Warnings,
        kept_bad_as = _settingsFile.KeptAs,
        saves = _settingsSaves,
        save_error = _settingsSaveError,
        setup_visits = _setupVisits,
        // As applied, and what the run uses (the command line holding over them).
        fullscreen = _settings.Fullscreen,
        window_scale = _settings.WindowScale,
        show_fps = _settings.ShowFps,
        name = _settings.Name,
        id = _settings.PlayerId,
        port = _settings.Port,
        upnp = _settings.Upnp,
        join_address = _settings.JoinAddress,
        join_port = _settings.JoinPort,
        music_volume = _settings.MusicVolume,
        effects_volume = _settings.EffectsVolume,
        speech_volume = _settings.SpeechVolume,
        positional_sound = _settings.PositionalSound,
        music_3do = _settings.Music3do,
        speech = _settings.Speech,
        sound_on = _settings.SoundOn,
        music_on = _settings.MusicOn,
        keys = FlightKeys.Controls.ToDictionary(FlightKeys.ControlName, c => _settings.Keys[c].ToArray()),
        second_name = _settings.SecondName,
        second_keys = FlightKeys.Controls.ToDictionary(FlightKeys.ControlName, c => _settings.SecondKeys[c].ToArray()),
        run = new { name = _name, id = _ownPlayerId, port = HostPort, upnp = UseUpnp },
        // Setup, if it's up.
        setup = _menu?.Setup is { } s
            ? new { page = s.Page.ToString(), focus = s.Focus.ToString(), state = s.State.ToString(), message = s.Message, said = s.Describe() }
            : null,
    };
}
