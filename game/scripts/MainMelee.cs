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
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// Super Melee in the program (stage 6d items 6 and 7): --melee's, or the
/// main menu's, hosted by a <see cref="MeleeHost"/> where a story game has a <see cref="HostSession"/>
/// (its port open as a game's is), or a guest's, joined as a game is
/// (stage 6d item 8: <see cref="MeleeGuest"/>), run a battle frame each
/// physics frame, the player's keys or a --melee-script's given to it, drawn
/// by <see cref="MeleeView"/> and heard by <see cref="MeleeAudio"/>. It ends
/// as a game does, back at the main menu, the cursor on Super Melee, the
/// last setup kept in the settings.
/// </summary>
public partial class Main
{
    private MeleeSession? _melee;
    private MeleeView _meleeView = null!;
    private MeleeAudio? _meleeAudio;
    private MeleeScript? _meleeScript, _meleeScript2;
    private bool _meleeSetupGiven;   // --melee-setup's: a testing setup, never kept

    // The keys down in a melee, each with what it was bound to as it went down.
    private readonly Dictionary<(Key Key, KeyLocation Side), (MenuKeys Menu, BattleInput First, BattleInput Second)> _meleeKeys = new();

    /// <summary>Whatever this program hosts, for the connections that come to it: a story game or a melee; null for neither.</summary>
    private IHosted? Hosting => (IHosted?)_host ?? _melee as MeleeHost;

    /// <summary>Whether this program is a guest in a game elsewhere, a story's or a melee, or joining one.</summary>
    private bool GuestGame => Hosting is null && (_player is not null || _melee is not null);

    /// <summary>
    /// --melee, or the main menu's Super Melee, whose host screen is then up
    /// until its key: the setup screen opens with --melee-setup's setup, the
    /// last one kept, or UQM's own first one.
    /// </summary>
    private void StartMelee(bool fromMenu)
    {
        _menuGame = fromMenu;
        _playerId = _ownPlayerId;
        if (NewMeleeScreen() is not { } screen)
            return;
        ++_gamesStarted;
        var host = new MeleeHost(screen, _battleKit!) { Version = _handshakeVersion, HostId = _ownPlayerId, HostName = _name, SecondName = _settings.SecondName, MaxPlayers = GameSettings.DefaultMaxPlayers };
        OpenMelee(host);
        int port = HostPort;
        var err = OpenServer(port, host.MaxPlayers);
        if (_menu is { Phase: MainMenuPhase.Host } menu)
        {
            menu.Hosting = new HostScreen(port, err != Error.Ok ? err.ToString() : null, IP.GetLocalAddresses(),
                err == Error.Ok && UseUpnp);
            ++_hostScreens;
            Log($"The host screen: {menu.Describe()}");
        }
        else if (err != Error.Ok)
            host.Notify($"Could not open port {port} ({err}): friends can't join.", 20);   // no host screen says it
        if (err == Error.Ok && UseUpnp)
            OpenPortWithUpnp(port);
        Log($"Super Melee: {MeleeSetupWords(screen.Setup)}");
        host.Advance(0);   // the screen's first turn, which takes no key
    }

    // The player's setup screen: --melee-setup's setup, the last one kept, or UQM's own first one; null, the program
    // ending, for a --melee-setup file that isn't one.
    private MeleeSetupScreen? NewMeleeScreen()
    {
        MeleeSetup setup;
        if (_options.MeleeSetupPath is { } path)
        {
            if (ReadMeleeSetup(path, out string? problem) is not { } given)
            {
                GD.PrintErr(problem);
                _log.Add($"[{_frames}] {problem}");
                Quit(5);
                return null;
            }
            setup = given;
            _meleeSetupGiven = true;
        }
        else
            setup = _settings.Melee ?? MeleeSetup.Default(_nameText!.Strings);
        // The player's own teams: in the user folder, or beside a testing run's --settings file.
        string teams = Path.Combine(_options.SettingsPath is { } settings
            ? Path.GetDirectoryName(Path.GetFullPath(settings)) ?? "/" : ProjectSettings.GlobalizePath("user://"), TeamFiles.FolderName);
        return new MeleeSetupScreen(setup, PrebuiltTeams.All(_nameText!.Strings), new TeamFiles(teams), _saveView.Joystick,
            MeleeSetupDrawing.NameWidth(_nameText.Micro), 0);
    }

    // A melee on this screen, a host's or a guest's: its picture, its sound and its script.
    private void OpenMelee(MeleeSession melee)
    {
        HideGameViews();
        _melee = melee;
        _melee.Logged += Log;
        _meleeView.Open(_melee);   // before the sound, which asks it where a turn's sounds are
        _meleeAudio = new MeleeAudio(_melee, _audio, () => AudioNow, _soundTally)
        {
            SoundPlace = cue => _meleeView.Screen?.SoundPlace(cue),
            ElementPlace = id => _meleeView.Screen?.ElementPlace(id),
        };
        _meleeScript = _options.MeleeScript?.Afresh();
        _meleeScript2 = _options.MeleeScript2?.Afresh();
    }

    /// <summary>
    /// The host this client joined plays Super Melee (its welcome says so:
    /// stage 6d item 8): the client's game is a guest's melee from here, black
    /// until the host's messages say how it stands.
    /// </summary>
    private void JoinMelee(Protocol.Welcome welcome)
    {
        bool own = _options.MeleeSetupPath is not null || _settings.Melee is not null;
        if (NewMeleeScreen() is not { } screen)
            return;
        TakeSoundCues();
        ResetViews();
        _player = null;   // the story's session, made to join with
        _playerId = welcome.PlayerId;
        var guest = new MeleeGuest(screen, _ships!, own) { SecondName = _settings.SecondName };
        OpenMelee(guest);
        guest.Welcomed(welcome.Message);
    }

    // ------------------------------------------------------------ the messages (protocols 57 and 58)

    /// <summary>What a melee's guest asks of the host (<see cref="MeleeRequest"/>).</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void AskMelee(byte[] request) => (_melee as MeleeHost)?.GuestRequest(Multiplayer.GetRemoteSenderId(), request);

    /// <summary>A melee guest's keys, each frame (<see cref="MeleeKeys"/>).</summary>
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void SendMeleeKeys(byte[] keys) => (_melee as MeleeHost)?.GuestKeys(Multiplayer.GetRemoteSenderId(), keys);

    /// <summary>The melee as it stands, for a guest (<see cref="MeleeState"/>).</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReceiveMelee(byte[] state) => FromMeleeHost(g => g.ReceiveState(state));

    /// <summary>A frame of the melee's battle, for a guest (<see cref="MeleeFrame"/>).</summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ReceiveMeleeFrame(byte[] frame)
    {
        _snapshotBytes += frame.Length;
        _mostBattleBytes = Math.Max(_mostBattleBytes, frame.Length);
        FromMeleeHost(g => g.ReceiveFrame(frame));
    }

    private void FromMeleeHost(Action<MeleeGuest> take)
    {
        if (_melee is not MeleeGuest guest)
            return;
        try
        {
            take(guest);
        }
        catch (InvalidDataException e)
        {
            _badSnapshots++;
            GD.PushWarning($"Dropped a bad message: {e.Message}");
        }
    }

    // What the frame has for the other computers, under the host screen too: a host's to each guest, a guest's to the host.
    private void SendMelee(MeleeSession melee)
    {
        if (melee is MeleeHost host)
        {
            foreach (var (peer, state) in host.StateUpdates())
                RpcId(peer, MethodName.ReceiveMelee, state);
            foreach (var (peer, frame) in host.FrameUpdates())
                RpcId(peer, MethodName.ReceiveMeleeFrame, frame);
        }
        else if (melee is MeleeGuest guest && _connected)
        {
            foreach (byte[] request in guest.TakeRequests())
                RpcId(1, MethodName.AskMelee, request);
            RpcId(1, MethodName.SendMeleeKeys, guest.Keys());
        }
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
    /// A physics frame of the melee: a host's connections to let go; then,
    /// the host screen not up over it, the script's keys, a battle frame's
    /// time and its screen; what there is to send; left, the main menu, once
    /// its last sound is over (Melee's WaitForSoundEnd).
    /// </summary>
    private void FollowMelee(MeleeSession melee)
    {
        if (melee is MeleeHost host)
            DropConnections(host);
        if (_menu is not null)
        {
            SendMelee(melee);
            return;
        }
        _meleeScript?.Next(melee);
        _meleeScript2?.Next(melee);
        melee.Advance(MeleeSession.FrameTicks);
        _meleeView.Follow();
        SendMelee(melee);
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
        if (_melee is not { SetupChanged: true } melee || _meleeSetupGiven || _settings.Melee == melee.Kept)
            return null;
        _settings = _settings with { Melee = melee.Kept };
        return KeepSettings("the melee's setup") ? null : $"The melee's setup couldn't be saved: {_settingsSaveError}";
    }

    // ------------------------------------------------------------ the keys

    /// <summary>
    /// A key going down in a melee: UQM's menu keys by its menu.key, the
    /// player's flight keys and a second player's (one key can be both's), F10 and the pause, and the text it types. A
    /// scripted melee has none.
    /// </summary>
    private void MeleeKey(MeleeSession melee, InputEventKey k)
    {
        if (_meleeScript is not null || _meleeScript2 is not null)
            return;
        // (Godot calls the second of the two Shifts, or Ctrls, to go down a repeat of the first.)
        bool other = k.Echo && k.Location != KeyLocation.Unspecified && !_meleeKeys.ContainsKey((k.PhysicalKeycode, k.Location))
            && _meleeKeys.Keys.Any(held => held.Key == k.PhysicalKeycode);
        if (!k.Echo || other)
        {
            if (k.Keycode == Key.F10)
            {
                melee.AskQuit();
                return;
            }
            if (k.Keycode is Key.P or Key.Pause)
                melee.TogglePause();
            else if (!_meleeKeys.ContainsKey((k.PhysicalKeycode, k.Location)))
            {
                BattleInput Ship(FlightKeys keys) => keys.BattleKeysOf(name => OS.FindKeycodeFromString(name) == k.Keycode);
                var bound = (Menu: MenuKeyBindings.Of(UqmKeyName(k) ?? ""), First: Ship(_settings.Keys), Second: Ship(_settings.SecondKeys));
                _meleeKeys[(k.PhysicalKeycode, k.Location)] = bound;
                melee.Input.KeyDown(bound.Menu);
                melee.Input.BattleKeyDown(0, bound.First);
                melee.Input.BattleKeyDown(1, bound.Second);
            }
        }
        if (k.Unicode >= 32 && k.Unicode != 127)
            melee.Input.Type(char.ConvertFromUtf32((int)k.Unicode));
    }

    // (The two Shifts are one key to Godot, told apart by their side of the keyboard, as the Ctrls are: one let go leaves the
    // other held. One that comes up with no side told is whichever was down.)
    private void MeleeKeyUp((Key Key, KeyLocation Side) up)
    {
        if (!_meleeKeys.ContainsKey(up))
            up = _meleeKeys.Keys.FirstOrDefault(k => k.Key == up.Key && (k.Side == KeyLocation.Unspecified || up.Side == KeyLocation.Unspecified), up);
        if (!_meleeKeys.Remove(up, out var bound) || _melee is not { } melee)
            return;
        melee.Input.KeyUp(bound.Menu);
        melee.Input.BattleKeyUp(0, bound.First);
        melee.Input.BattleKeyUp(1, bound.Second);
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
        hosting = m is MeleeHost,
        you = m.You,
        players = m.Table.Players.Select(p => p.Name).ToList(),
        sides = new { top = m.Table.Top.Players.Select(p => m.Table.NameOn(MeleePlace.Top, p)).ToList(), bottom = m.Table.Bottom.Players.Select(m.Table.NameOf).ToList() },
        line = m.Line,
        setup_status = m.Setup.Status,
        phase = m.Phase.ToString(),
        paused = m.Paused,
        quit_asked = m.Quit is not null,
        setup = m.Setup.Setup.ToJson(),
        setup_state = m.Setup.State.ToString(),
        setup_kept = _settingsFile.Settings.Melee == m.Kept,   // the file's, as last read or written
        script_done = _meleeScript?.Played,
        script2_done = _meleeScript2?.Played,
        battles = m.BattlesOver,
        battle = m.Pick is { } pick ? new
        {
            state = pick.State.ToString(),
            seed = m.BattleSoFar.Seed,
            frames = m.BattleSoFar.Frames,
            top = new { value = pick.Value(MeleeBattle.Top), ship = m.Shown?.Enemy.Ship },
            bottom = new { value = pick.Value(MeleeBattle.Bottom), ship = m.Shown?.FighterOf(MeleeBattleView.Viewer)?.Status.Ship },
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
