// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// Super Melee in the program (stage 6d items 6 and 7): --melee's, or the
/// main menu's, hosted by a <see cref="MeleeHost"/> where a story game has a <see cref="HostSession"/>
/// (its port open as a game's is, a guest who joins told that they can't
/// yet), run a battle frame each physics frame, the player's keys or a
/// --melee-script's given to it, drawn by <see cref="MeleeView"/> and heard
/// by <see cref="MeleeAudio"/>. It ends as a game does, back at the main
/// menu, the cursor on Super Melee, the last setup kept in the settings.
/// </summary>
public partial class Main
{
    private MeleeHost? _melee;
    private MeleeView _meleeView = null!;
    private MeleeAudio? _meleeAudio;
    private MeleeScript? _meleeScript;
    private bool _meleeSetupGiven;   // --melee-setup's: a testing setup, never kept

    // The keys down in a melee, each with what it was bound to as it went down.
    private readonly Dictionary<Key, (MenuKeys Menu, BattleInput Ship)> _meleeKeys = new();

    /// <summary>Whatever this program hosts, for the connections that come to it: a story game or a melee; null for neither.</summary>
    private IHosted? Hosting => (IHosted?)_host ?? _melee;

    /// <summary>
    /// --melee, or the main menu's Super Melee, whose host screen is then up
    /// until its key: the setup screen opens with --melee-setup's setup, the
    /// last one kept, or UQM's own first one.
    /// </summary>
    private void StartMelee(bool fromMenu)
    {
        _menuGame = fromMenu;
        _playerId = _ownPlayerId;
        MeleeSetup setup;
        if (_options.MeleeSetupPath is { } path)
        {
            if (ReadMeleeSetup(path, out string? problem) is not { } given)
            {
                GD.PrintErr(problem);
                _log.Add($"[{_frames}] {problem}");
                Quit(5);
                return;
            }
            setup = given;
            _meleeSetupGiven = true;
        }
        else
            setup = _settings.Melee ?? MeleeSetup.Default(_nameText!.Strings);
        ++_gamesStarted;
        HideGameViews();
        // The player's own teams: in the user folder, or beside a testing run's --settings file.
        string teams = Path.Combine(_options.SettingsPath is { } settings
            ? Path.GetDirectoryName(Path.GetFullPath(settings)) ?? "/" : ProjectSettings.GlobalizePath("user://"), TeamFiles.FolderName);
        var screen = new MeleeSetupScreen(setup, PrebuiltTeams.All(_nameText!.Strings), new TeamFiles(teams), _saveView.Joystick,
            MeleeSetupDrawing.NameWidth(_nameText.Micro), 0);
        _melee = new MeleeHost(screen, _battleKit!) { Version = _handshakeVersion };
        _melee.Logged += Log;
        _meleeView.Open(_melee);   // before the sound, which asks it where a turn's sounds are
        _meleeAudio = new MeleeAudio(_melee, _audio, () => AudioNow, _soundTally)
        {
            SoundPlace = cue => _meleeView.Screen?.SoundPlace(cue),
            ElementPlace = id => _meleeView.Screen?.ElementPlace(id),
        };
        _meleeScript = _options.MeleeScript?.Afresh();
        int port = HostPort;
        var err = OpenServer(port, GameSettings.DefaultMaxPlayers);
        if (_menu is { Phase: MainMenuPhase.Host } menu)
        {
            menu.Hosting = new HostScreen(port, err != Error.Ok ? err.ToString() : null, IP.GetLocalAddresses(),
                err == Error.Ok && UseUpnp, melee: true);
            ++_hostScreens;
            Log($"The host screen: {menu.Describe()}");
        }
        if (err == Error.Ok && UseUpnp)
            OpenPortWithUpnp(port);
        Log($"Super Melee: {MeleeSetupWords(setup)}");
        _melee.Advance(0);   // the screen's first turn, which takes no key
    }

    // --melee-setup's file: the settings' "melee" alone (MeleeSetup.ToJson); null, with why, for anything not whole.
    private static MeleeSetup? ReadMeleeSetup(string path, out string? problem)
    {
        try
        {
            var warnings = new List<string>();
            var setup = MeleeSetup.FromJson(JsonNode.Parse(File.ReadAllText(path)), warnings);
            problem = warnings.Count > 0 ? $"--melee-setup {path}: {string.Join("; ", warnings)}" : null;
            return problem is null ? setup : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException or InvalidOperationException)
        {
            problem = $"--melee-setup {path} isn't a melee's setup: {e.Message}";
            return null;
        }
    }

    /// <summary>
    /// A physics frame of the melee: the connections to let go; then, the
    /// host screen not up over it, the script's keys, a battle frame's time
    /// and its screen; left, the main menu, once its last sound is over
    /// (Melee's WaitForSoundEnd).
    /// </summary>
    private void FollowMelee(MeleeHost melee)
    {
        DropConnections(melee);
        if (_menu is not null)
            return;
        _meleeScript?.Next(melee);
        melee.Advance(MeleeHost.FrameTicks);
        _meleeView.Follow();
        if (melee.Phase == MeleePhase.Closed && _meleeAudio?.Playing(all: true) != true)
            EndGame(null, 0);
    }

    /// <summary>
    /// The last setup kept in the settings (WriteMeleeConfig), as Super Melee
    /// is left or the program ends in it: only if it has changed, never a
    /// testing one, and not over a settings file that isn't settings. What to
    /// tell the player if it couldn't be written.
    /// </summary>
    private string? KeepMeleeSetup()
    {
        if (_melee is not { SetupChanged: true } melee || _meleeSetupGiven || _settings.Melee == melee.Setup.Setup)
            return null;
        _settings = _settings with { Melee = melee.Setup.Setup };
        return KeepSettings("the melee's setup") ? null : $"The melee's setup couldn't be saved: {_settingsSaveError}";
    }

    // ------------------------------------------------------------ the keys

    /// <summary>
    /// A key going down in a melee: UQM's menu keys by its menu.key, the
    /// player's flight keys, F10 and the pause, and the text it types. A
    /// scripted melee has none.
    /// </summary>
    private void MeleeKey(MeleeHost melee, InputEventKey k)
    {
        if (_meleeScript is not null)
            return;
        if (!k.Echo)
        {
            if (k.Keycode == Key.F10)
            {
                melee.AskQuit();
                return;
            }
            if (k.Keycode is Key.P or Key.Pause)
                melee.TogglePause();
            else if (!_meleeKeys.ContainsKey(k.PhysicalKeycode))
            {
                var ship = BattleInput.None;
                for (int i = 0; i < FlightKeys.Controls.Count; ++i)
                    if (Array.IndexOf(_controlKeys[i], k.Keycode) >= 0)
                        ship |= FlightKeys.BattleKeyOf(FlightKeys.Controls[i]);
                var bound = (Menu: MenuKeyBindings.Of(UqmKeyName(k) ?? ""), Ship: ship);
                _meleeKeys[k.PhysicalKeycode] = bound;
                melee.Input.KeyDown(bound.Menu);
                melee.Input.BattleKeyDown(0, bound.Ship);
            }
        }
        if (k.Unicode >= 32 && k.Unicode != 127)
            melee.Input.Type(char.ConvertFromUtf32((int)k.Unicode));
    }

    private void MeleeKeyUp(Key physical)
    {
        if (!_meleeKeys.Remove(physical, out var bound) || _melee is not { } melee)
            return;
        melee.Input.KeyUp(bound.Menu);
        melee.Input.BattleKeyUp(0, bound.Ship);
    }

    // The window's focus gone: the keys held come up elsewhere.
    private void MeleeLetGo()
    {
        foreach (var key in _meleeKeys.Keys.ToList())
            MeleeKeyUp(key);
    }

    // ------------------------------------------------------------ the report

    private static string MeleeSetupWords(MeleeSetup s) =>
        $"\"{s.Top.Team.Name}\" ({s.Top.Control}) against \"{s.Bottom.Team.Name}\" ({s.Bottom.Control})";

    /// <summary>The report's account of the melee, as it stands.</summary>
    private object? MeleeReport() => _melee is not { } m ? null : new
    {
        phase = m.Phase.ToString(),
        paused = m.Paused,
        quit_asked = m.Quit is not null,
        setup = m.Setup.Setup.ToJson(),
        setup_state = m.Setup.State.ToString(),
        setup_kept = _settingsFile.Settings.Melee == m.Setup.Setup,   // the file's, as last read or written
        script_done = _meleeScript?.Played,
        battles = m.BattlesOver,
        battle = m.Battle is { } b ? new
        {
            state = m.Pick!.State.ToString(),
            seed = m.BattleSoFar.Seed,
            frames = m.BattleSoFar.Frames,
            top = new { value = b.Sides[MeleeBattle.Top].Value, ship = b.Sides[MeleeBattle.Top].Flying?.Kind.Id() },
            bottom = new { value = b.Sides[MeleeBattle.Bottom].Value, ship = b.Sides[MeleeBattle.Bottom].Flying?.Kind.Id() },
        } : null,
        results = m.Results.Select(r => new
        {
            seed = r.Seed,
            frames = r.Frames,
            outcome = r.Outcome.ToString(),
            winner = r.Winner switch { MeleeBattle.Top => "top", MeleeBattle.Bottom => "bottom", _ => null },
            top = SideReport(r.Sides[MeleeBattle.Top]),
            bottom = SideReport(r.Sides[MeleeBattle.Bottom]),
        }).ToList(),
    };

    private static object SideReport(MeleeSideResult s) => new
    {
        control = s.Control.ToString(),
        team = s.Team,
        starting_value = s.StartingValue,
        value = s.Value,
        left = s.Left.Select(k => k.Id()).ToList(),
        lost = s.Lost.Select(k => k.Id()).ToList(),
    };
}
