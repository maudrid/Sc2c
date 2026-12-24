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
using Crateris.Core.Audio;
using Crateris.Core.Content;
using Crateris.Core.Session;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The game's sound (stage 6c item 6): the 3DO add-ons loaded with the
/// content, as UQM's setup loads them; the client's <see cref="ClientAudio"/>
/// fed every frame with what the player sees and hears; the Godot backend
/// playing it, or in a headless run only the logging backend
/// (<see cref="AudioLog"/>), which the report gives.
/// </summary>
public partial class Main
{
    private ClientAudio? _audio;
    private AudioBackend? _audioBackend;
    private bool _encounterUp;   // (the log's: whether the encounter screen was last shown, not held)
    private AddonsLoaded _addons;   // the add-ons loaded
    private FileStamp? _musicFailed, _voiceFailed;   // the files there as the program started that wouldn't open
    // A headless run's talk lines taken as spoken once, on the frame they're first shown (no screen plays them).
    private string? _spokenLines;
    private VoiceClips? _voices;   // the voice add-on's clips (stage 6c item 8), null without it

    /// <summary>
    /// The audio's clock: UQM's ticks (840 a second), as the slide shows', credits' and talks' screens count them.
    /// Headless, where nobody listens, the game's frames count it instead (the slide shows' and credits' calls come
    /// at it too, not at their screens' time): with Godot's --fixed-fps they go by faster than time does, and what
    /// waits for a sound to end (a melee: stage 6d item 7) waits as many as at a game's own pace.
    /// </summary>
    private long AudioNow => Headless ? _frames * MusicDirector.OneSecond / Engine.PhysicsTicksPerSecond
        : (long)(Time.GetTicksMsec() * (ulong)MusicDirector.OneSecond / 1000);

    /// <summary>
    /// The 3DO add-ons, as UQM's LoadKernel loads them (setup.c), as the
    /// player's settings have them (stage 6c item 9: the 3DO music
    /// preferred, speech on; both on by default, as uqm.c's), once, as the
    /// program starts, each from where the game keeps it beside the content
    /// in the user folder, only if it's there. One that won't open (not the
    /// official file, or damaged) is said and left out, the game going on
    /// with the other and the base content.
    /// </summary>
    private void LoadAddons(ContentPackage content, string userFolder)
    {
        _addons = default;
        _musicFailed = _voiceFailed = null;
        foreach (var addon in new[] { OfficialPackages.Music, OfficialPackages.Voice })   // LoadKernel's order
        {
            bool music = addon == OfficialPackages.Music;
            bool wanted = music ? _settings.Music3do : _settings.Speech, failed = false;
            var file = OfficialPackages.StampOf(userFolder, addon);
            try
            {
                var loaded = content.LoadAddons(new AddonOptions(
                    OfficialPackages.StoredPath(userFolder, OfficialPackages.Music), Prefer3doMusic: music && wanted,
                    OfficialPackages.StoredPath(userFolder, OfficialPackages.Voice), Speech: !music && wanted));
                _addons = music ? _addons with { Music = loaded.Music } : _addons with { Speech = loaded.Speech };
            }
            catch (ContentPackageException e)
            {
                failed = true;
                if (music)
                    _musicFailed = file;
                else
                    _voiceFailed = file;
                Log($"{addon.Title} couldn't be loaded, so the game plays without: {e.Message}");
                GD.PrintErr(e.Message);
            }
            bool here = OfficialPackages.IsInstalled(userFolder, addon);
            Log($"{addon.Title}: {((music ? _addons.Music : _addons.Speech) ? "loaded" : failed ? "here, not loaded" : !here ? "not here" : "here, turned off in Setup")}");
        }
    }

    /// <summary>Where a Sound line's add-on stands in this run (Setup's notes: a change waits for the next start).</summary>
    private AddonState AddonStateOf(SetupLine line)
    {
        bool music = line == SetupLine.Music3do;
        return AddonStates.Of(ProjectSettings.GlobalizePath("user://"), music ? OfficialPackages.Music : OfficialPackages.Voice,
            music ? _addons.Music : _addons.Speech, music ? _musicFailed : _voiceFailed);
    }

    /// <summary>
    /// The player's sound settings taken up (stage 6c item 9), as the
    /// program starts and as Setup is left: --positional-sound holding for
    /// the run over theirs. The in-game Settings' Sound and Music are a
    /// game's: till the program's first one starts, its menus are heard with
    /// both on, as UQM's, whatever the last game was left with.
    /// </summary>
    private void ApplySound()
    {
        _audio?.Use(AudioNow, _gameSounds ? _settings : _settings.ForNewGame(), _options.PositionalSound || _settings.PositionalSound);
    }

    private bool _gameSounds;   // whether a game has been started in this run: its Sound and Music hold

    /// <summary>
    /// A game starting on the player's settings: a new one with Sound and
    /// Music on (<see cref="ClientSettings.ForNewGame"/>), a loaded or
    /// joined one with them as they were left.
    /// </summary>
    private void UseGameSounds(bool newGame)
    {
        _gameSounds = true;
        if (newGame && _settings.ForNewGame() is var fresh && fresh != _settings)
        {
            _settings = fresh;
            Log("A new game: Sound and Music on");
            KeepSettings("a new game");
        }
        if (_player is not null)
            (_player.SoundOn, _player.MusicOn) = (_settings.SoundOn, _settings.MusicOn);
        ApplySound();
    }

    /// <summary>
    /// The in-game Settings' Sound and Music (heard by their cues,
    /// <see cref="TakeSoundCues"/>) kept in the settings as they're
    /// switched, for the games loaded and joined from then on: UQM keeps
    /// them in its save; here each player's own (rule 19).
    /// </summary>
    private void KeepSoundSwitches(PlayerSession player)
    {
        if (player.SoundOn == _settings.SoundOn && player.MusicOn == _settings.MusicOn)
            return;
        _settings = _settings with { SoundOn = player.SoundOn, MusicOn = player.MusicOn };
        KeepSettings("the game's Settings");
    }

    /// <summary>The client's sound over the content (once it's read), and the views' calls to its music.</summary>
    private void UseAudio(ContentPackage content)
    {
        var banks = new SoundBanks(content);
        if (!Headless)
        {
            _audioBackend = new AudioBackend(content, banks);
            _audioBackend.Problem += message => Log(message);
            AddChild(_audioBackend);
        }
        _audio = new ClientAudio(new MusicLengths(content), banks, _audioBackend);
        ApplySound();
        _audio.Music.Speech = _addons.Speech;
        _creditsView.Voices = _commView.Voices = _voices = _addons.Speech ? new VoiceClips(content) : null;
        if (_audioBackend is { } backend)
            _commView.SpeechAt = () => backend.SpeechAt;
        _scopeView.Source = Scope;
        _audio.Music.OutTakeSong = _creditsView.OutTakeSong;
        _introView.Called = _endingView.Called = (time, name, arg) => _audio.Music.Slide(Headless ? AudioNow : time, name, arg);
        _creditsView.Called = (time, name, arg) => _audio.Music.CreditsCall(Headless ? AudioNow : time, name, arg);
        Log($"Sound: {(_audioBackend is null ? "logged only (headless)" : "played")}, {SoundWords(_settings)}, positional effects {(_audio.Positional ? "on" : "off")}");
    }

    /// <summary>
    /// The sounds the snapshots carried (stage 6c item 4), taken and counted
    /// for the report, and heard (stage 6c item 6): each battle sound placed
    /// by the player's view of its frame when positional effects are on.
    /// </summary>
    private void TakeSoundCues()
    {
        if (_player is null)
            return;
        var cues = _player.Heard.Take();
        _soundTally.Count(cues);
        KeepSoundSwitches(_player);   // before a game's end drops the session, as its cues
        if (_audio is null)
            return;
        long now = AudioNow;
        foreach (var cue in cues)
            _audio.Hear(now, cue, _audio.Positional && cue.Kind == SoundCueKind.Sound ? _battleView.SoundPlace(cue) : null);
    }

    /// <summary>
    /// Menu sounds of the client's own screens that belong to no game
    /// (stage 6c item 7: the main menu, Setup, the join screen, the
    /// save/load screen, up between games too), played at once.
    /// </summary>
    private void HearMenu(IEnumerable<MenuSound> sounds)
    {
        foreach (var sound in sounds)
            _audio?.Hear(AudioNow, new SoundCue(SoundCueKind.Menu, Menu: sound));
    }

    /// <summary>
    /// The frame's sound (from <c>_Process</c>, after the cues): the screen
    /// shown, as the music sees it (the main menu's, Super Melee's, or the player's:
    /// whether a talk's lines are playing, the save screen, the ending's
    /// credits), the placed effects following their elements; the
    /// encounter screen held while the red alert plays (rule 18).
    /// </summary>
    private void FollowAudio()
    {
        if (_audio is null)
            return;
        if (_menu is null && _meleeAudio is not null)
        {
            _meleeAudio.Frame();   // Super Melee's own (stage 6d item 7)
            return;
        }
        long now = AudioNow;
        MusicScene scene;
        if (_menu is not null)
            scene = _menu.MusicScene;
        else if (_player is { } player)
            scene = player.MusicScene(Speaking(player), SaveScreenUp, _endingView.Over);
        else
            scene = MusicScene.Silence;
        _audio.Speak(now, !Headless && _menu is null && _commView.Visible ? _commView.Speech : null, _commView.Paused);
        _audio.Frame(now, scene, _audio.Positional ? _battleView.ElementPlace : null);
        if (_player is { } p)
            FollowHold(p, now);
    }

    // The oscilloscope's samples (stage 6c item 8): the talk's speech or its music, as they play.
    private bool Scope(Span<int> samples) => _audioBackend?.Scope(samples, _commView.Scope()) == true;

    /// <summary>
    /// The red alert's hold as the views are shown (from <c>ShowViews</c>,
    /// in the physics frame, before the encounter screen is drawn): a
    /// meeting the player was shown since the last frame's sound
    /// (<c>_Process</c>'s <see cref="FollowAudio"/>) told to the music now,
    /// so its screen is held from its first frame.
    /// </summary>
    private void HoldEncounter(PlayerSession player)
    {
        if (_audio is null || _menu is not null || player.Screen != PlayerScreen.Encounter)
            return;
        long now = AudioNow;
        // (Not the communication screen: whether its lines are spoken doesn't matter here.)
        _audio.Frame(now, player.MusicScene(false, SaveScreenUp, _endingView.Over), _audio.Positional ? _battleView.ElementPlace : null);
        FollowHold(player, now);
    }

    private void FollowHold(PlayerSession p, long now)
    {
        bool held = _audio!.HoldsEncounter(now);
        if (held != p.EncounterHeld && p.Screen == PlayerScreen.Encounter)
            Log(held ? "The red alert holds the encounter screen" : "The red alert is over: the encounter screen");
        p.EncounterHeld = held;
    }

    // Whether the talk's lines play on the player's screen (MusicScene.Speaking): the communication screen's lines
    // talking, or waiting for the minerals' count-down (SelectResponse lowers the song first), or at the closing lines (a story talk's for those watching too) the summary open (the last replay's); headless (no screen plays them) on the
    // frame its lines are first shown, as though said at once.
    private bool Speaking(PlayerSession player)
    {
        if (player.Screen != PlayerScreen.Comm || player.ShownTalk is not { } talk)
        {
            _spokenLines = null;
            return false;
        }
        if (Headless)
        {
            if (talk.LinesKey == _spokenLines)
                return false;
            _spokenLines = talk.LinesKey;
            if (_voices is not null && SpeechTrack.Of(talk.Lines.Select(l => System.Text.Encoding.UTF8.GetBytes(l)).ToList(), talk.Parts, _voices).Speech is { } said)
                _audio?.SpeakAtOnce(AudioNow, said);
            return true;
        }
        return _commView.Visible && (_commView.Talking || _commView.CountingDown
                                     || (_commView.SummaryOpen && (player.AtClosingLines || talk.Step == Crateris.Core.World.VisitStep.StoryClosing)));
    }

    /// <summary>What the sound played, for the report (the logging backend's account).</summary>
    private Dictionary<string, object?>? AudioReport() => _audio is not { } a ? null : new()
    {
        ["backend"] = _audioBackend is null ? "log" : "godot",
        ["positional"] = a.Positional,
        ["volumes"] = new { music = a.Volumes.Music, effects = a.Volumes.Effects, speech = a.Volumes.Speech },
        ["sound_on"] = a.SoundOn,
        ["music_on"] = a.Music.MusicOn,
        ["effects_off"] = a.Log.EffectsOff,
        ["music_3do"] = _addons.Music,
        ["speech"] = _addons.Speech,
        ["music"] = a.Log.MusicTracks.ToList(),
        ["ditties"] = a.Log.Ditties.ToList(),
        ["music_cues"] = new Dictionary<string, int>(a.Log.MusicCues),
        ["effects"] = a.Log.Effects,
        ["effects_by_channel"] = a.Log.ByChannel.ToList(),
        ["placed_effects"] = a.Log.PlacedEffects,
        ["menu_sounds"] = new Dictionary<string, int>(a.Log.MenuSounds),
        ["lander_sounds"] = new Dictionary<string, int>(a.Log.LanderSounds),
        ["report_clicks"] = a.Log.ReportClicks,
        ["speech_clips"] = a.Log.SpeechClips.ToList(),
        ["speech_starts"] = a.Log.SpeechStarts,
        ["speech_stops"] = a.Log.SpeechStops,
        ["speech_pages"] = _commView.PagesTurned,
        ["scope"] = _commView.ScopeShown,
        ["moves"] = a.Log.Moves,
        ["stops"] = a.Log.Stops,
        ["lines"] = a.Log.Lines.TakeLast(80).ToList(),
        ["godot"] = _audioBackend?.Report(),
    };
}
