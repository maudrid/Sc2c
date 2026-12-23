// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// The music's rules are The Ur-Quan Masters 0.8.0's (src/uqm: battle.c's
// BattleSong, tactrans.c's ditty, planets/solarsys.c, planets/planets.c and
// lander.c's orbit themes, encount.c's red alert, comm.c's talk music,
// starbase.c, outfit.c, shipyard.c, gameopt.c's save screen, intro.c's
// slide shows, credits.c, restart.c's main menu; libs/sound: settings.c,
// music.c, sound.c's FadeMusic), Copyright Paul Reiche, Fred Ford and Toys
// for Bob, Inc. 1992-2002, and the UQM contributors, under the GNU GPL 2
// or later.

using Crateris.Core.Session;

namespace Crateris.Core.Audio;

/// <summary>The two music voices: UQM's one music stream, and a second for the ditty over the lowered battle music (question 30).</summary>
public enum MusicVoice : byte
{
    /// <summary>The screen's music, the red alert, a talk's song, a slide show's track: UQM's music stream.</summary>
    Music,

    /// <summary>A victory ditty: over the battle music, or on its own once the battle is over.</summary>
    Ditty,
}

/// <summary>What a <see cref="MusicCue"/> asks of a voice.</summary>
public enum MusicCueKind : byte
{
    /// <summary>The track from its start (<see cref="MusicCue.Track"/>, looping or not), in place of what the voice played (PlayMusic).</summary>
    Play,

    /// <summary>The voice stops (StopMusic).</summary>
    Stop,

    /// <summary>The voice's volume set at once (<see cref="MusicCue.Volume"/>: SetMusicVolume, or FadeMusic over no time).</summary>
    Volume,

    /// <summary>
    /// The voice's volume going from what it is to <see cref="MusicCue.Volume"/>
    /// over <see cref="MusicCue.Ticks"/> (FadeMusic: a fade started over
    /// another goes from where that one had got to).
    /// </summary>
    Fade,

    /// <summary>The voice held where it is (PauseMusic).</summary>
    Pause,

    /// <summary>The voice going on from where it was held (ResumeMusic).</summary>
    Resume,
}

/// <summary>
/// One thing for the client's music to do (stage 6c item 5; item 6 plays
/// them), at <see cref="Time"/> (UQM's ticks, 840 a second, on the
/// director's clock), in order: cues at the same time apply in turn.
/// Volumes are UQM's, 0 to 255 (<see cref="MusicDirector.NormalVolume"/> 160).
/// <see cref="Track"/> is a MUSICRES resource (<c>music.battle</c>, a
/// talk's song, a ditty) or, for a slide show's MUSIC command, the content
/// file it names (<c>base/cutscene/intro/introx.mod</c>).
/// </summary>
public sealed record MusicCue(long Time, MusicVoice Voice, MusicCueKind Kind, string? Track = null, bool Loop = false,
    int Volume = 0, int Ticks = 0)
{
    public override string ToString() => Kind switch
    {
        MusicCueKind.Play => $"{Time} {Voice} play {Track}{(Loop ? " looping" : "")}",
        MusicCueKind.Volume => $"{Time} {Voice} volume {Volume}",
        MusicCueKind.Fade => $"{Time} {Voice} fade to {Volume} over {Ticks}",
        _ => $"{Time} {Voice} {Kind.ToString().ToLowerInvariant()}",
    };
}

/// <summary>Where the player is, for the music (<see cref="MusicScene"/>).</summary>
public enum MusicPlace : byte
{
    /// <summary>A screen with no music of its own: the encounter screen's after the red alert, the battle won, the game over, the captain's log, the title, the main menu's fades and Load screen, the host screen.</summary>
    Silent,

    /// <summary>The main menu, its boxes (Setup, joining) over it (<c>music.mainmenu</c>, which no package has).</summary>
    MainMenu,

    /// <summary>The main menu's music fading out over a second as its idle time runs out (DoRestart's timeout).</summary>
    MainMenuFading,

    Hyperspace,
    QuasiSpace,

    /// <summary>A system (IP flight), <see cref="MusicScene.Key"/> its star.</summary>
    System,

    /// <summary>Orbit, and the surface under it (the lander keeps the orbit's music): <see cref="MusicScene.PlanetType"/>, <see cref="MusicScene.Key"/> the world.</summary>
    Orbit,

    /// <summary>The starbase's menu.</summary>
    Starbase,

    /// <summary>Outfitting.</summary>
    Outfit,

    /// <summary>The shipyard.</summary>
    Shipyard,

    /// <summary>The communication screen: <see cref="MusicScene.Song"/>, <see cref="MusicScene.Speaking"/>, <see cref="MusicScene.Closing"/>.</summary>
    Comm,

    /// <summary>A meeting's encounter screen (<see cref="MusicScene.Key"/> the meeting): the red alert once, then silence.</summary>
    Encounter,

    /// <summary>A battle (<see cref="MusicScene.Key"/> its id).</summary>
    Battle,

    /// <summary>A slide show (the intro, the ending): its calls give the music (<see cref="MusicDirector.Slide"/>).</summary>
    Slides,

    /// <summary>The credits (and the out-takes over them): their calls give the music (<see cref="MusicDirector.CreditsCall"/>).</summary>
    Credits,

    /// <summary>Super Melee's setup screen (<c>music.meleemenu</c>, which no package has), <see cref="MusicScene.Key"/> another each time it opens.</summary>
    MeleeSetup,

    /// <summary>Its music fading out with it over half a second, a battle about to start (StartMelee).</summary>
    MeleeSetupFading,
}

/// <summary>
/// What the client shows, as the music sees it (stage 6c item 5): the
/// place; its <see cref="Key"/>, which tells one visit from the next (a
/// battle's id, a world, a talk, a meeting, a star: the music starts from
/// the top when the place or its key changes, and carries on while they
/// stay); orbit's <see cref="PlanetType"/> (its world's data_index); a
/// talk's <see cref="Song"/>, whether its lines are playing
/// (<see cref="Speaking"/>: the lines played or played again, or waiting
/// for the minerals' count-down, or in the
/// closing lines' last replay the summary open, PlayerSession.FollowClosing's
/// busy; the song starts as they first play, AlienTalkSegue's first
/// pass), whether its lines are over or it has none (<see cref="LinesOver"/>:
/// as the session knows from the talk's view, none the screen makes pages of, or skipped or
/// summarised after their last replay, so the screen never plays them:
/// TalkSegue returns at once, the song starting with the talk's screen,
/// raised at once; the director keeps the song due once either has been
/// seen, for a start put off by a ditty played on or the save screen) and whether it's at its closing
/// lines (<see cref="Closing"/>:
/// no reply to choose, the talk ending once the last replay's time runs
/// out); whether a meeting's encounter screen is at its choice
/// (<see cref="Alert"/>: its red alert due); and whether the host's save
/// screen is up over it (<see cref="SaveScreen"/>). Made by
/// <see cref="PlayerSession.MusicScene"/>, <see cref="MainMenu.MusicScene"/> and <see cref="Melee.MeleeHost.MusicScene"/>.
/// </summary>
public sealed record MusicScene(MusicPlace Place, string Key = "", int PlanetType = 0, string? Song = null,
    bool Speaking = false, bool Closing = false, bool Alert = false, bool SaveScreen = false, bool LinesOver = false)
{
    /// <summary>No music of the screen's own.</summary>
    public static readonly MusicScene Silence = new(MusicPlace.Silent);
}

/// <summary>
/// The client's music (stage 6c item 5, the stage 6 plan's rule 15: chosen
/// on the client from what it knows), as pure logic: fed what the client
/// shows (<see cref="Show"/>, every frame), the sounds it hears
/// (<see cref="Hear"/>: a battle's ditty and its end) and the slide shows'
/// and credits' calls (<see cref="Slide"/>, <see cref="CreditsCall"/>), on
/// a clock of UQM's ticks, it gives <see cref="MusicCue"/>s
/// (<see cref="Take"/>) for the backend to play (item 6), and says how long
/// the encounter screen is held for the red alert (<see cref="HoldsEncounter"/>).
/// UQM's rules: every screen's music from the top as the screen comes
/// (PlayMusic), looping, and stopped as it goes; the hyperspace's and
/// QuasiSpace's (battle.c's BattleSong), a system's (<c>music.space</c>,
/// solarsys.c, only if no music plays), orbit's by the world's type
/// (lander.c's SetPlanetMusic: <c>music.orbit</c> 1 to 5 by
/// <c>(data_index &amp; ~PLANET_SHIELDED) % 5</c>, kept on the surface),
/// the starbase's, outfitting's and the shipyard's, the main menu's; the
/// battle's (<c>music.battle</c>); the red alert before a meeting's
/// encounter screen, once, the screen held until it ends, then silence
/// (encount.c); a talk's song at BACKGROUND_VOL (half with speech) while
/// the alien speaks, raised to full over a second when it stops and
/// lowered over a second when it speaks again, faded out over 3 s at the
/// closing lines (2 s after a replay or the summary), stopped as the talk
/// ends (comm.c); the save screen's half-second fade and pause (gameopt.c);
/// a slide show's tracks (intro.c: not looping; each show's end fading
/// over a second, then stopped); the credits' (credits.c) and the
/// out-takes' songs as comm.c plays them. The port's own (questions 29,
/// 30): the battle music is never stopped at a death: it's lowered under
/// the ditty (on its own voice) at once and raised again over a second
/// when the ditty ends (UQM stops it and starts it again from the top with
/// the next ship, or a Pkunk's rebirth); at a battle's end (which the port
/// doesn't hold beyond UQM's 72 frames for the ditty) the battle music
/// stops and the ditty plays on to its end over whatever comes next (the
/// battle won, hyperspace, the game over), that screen's music starting
/// only when it ends; the red alert and a slide show's track, which are
/// timed (the encounter screen waits for one, the slides keep step with
/// theirs), cut it short instead. Super Melee's (stage 6d item 7): its
/// setup's (<c>music.meleemenu</c>, which no package has), and its battles',
/// a ditty playing on over the game over and the setup screen as after any
/// battle.
/// </summary>
public sealed class MusicDirector
{
    /// <summary>ONE_SECOND: the ticks a second.</summary>
    public const int OneSecond = 840;

    /// <summary>NORMAL_VOLUME: every voice's volume but where the rules say otherwise.</summary>
    public const int NormalVolume = 160;

    /// <summary>The battle music's volume under a ditty (question 30): comm.c's BACKGROUND_VOL with speech, half.</summary>
    public const int UnderDittyVolume = NormalVolume / 2;

    /// <summary>How long the battle music takes to come back up after a ditty: comm.c's rise after the alien's lines, a second.</summary>
    public const int RaiseTicks = OneSecond;

    /// <summary>A talk's fades (comm.c): the duck's either way, a second; the closing lines' last replay, 3 s, or 2 s after a replay or the summary.</summary>
    public const int TalkDuckTicks = OneSecond, ClosingTicks = OneSecond * 3, AfterReplayTicks = OneSecond * 2;

    /// <summary>The save screen's fade before its pause (gameopt.c: FadeMusic (0, ONE_SECOND / 2)).</summary>
    public const int SaveFadeTicks = OneSecond / 2;

    /// <summary>A slide show's fade at its end (intro.c: FadeMusic (0, ONE_SECOND)).</summary>
    public const int SlidesFadeTicks = OneSecond;

    /// <summary>The credits' fade at their end (credits.c: FadeMusic (0, ONE_SECOND / 2)); the main menu's as its idle time runs out, a second.</summary>
    public const int CreditsFadeTicks = OneSecond / 2, MainMenuFadeTicks = OneSecond;

    /// <summary>Super Melee's setup's fade as a battle starts (melee.c: FadeMusic (0, ONE_SECOND / 2)).</summary>
    public const int MeleeFadeTicks = OneSecond / 2;

    /// <summary>The resources: the hyperspace's, QuasiSpace's, a system's, the battle's, the red alert, the starbase's, outfitting's, the shipyard's, the main menu's, Super Melee's setup's.</summary>
    public const string HyperspaceMusic = "music.hyperspace", QuasiSpaceMusic = "music.quasispace", SystemMusic = "music.space",
        BattleMusic = "music.battle", RedAlertMusic = "music.redalert", StarbaseMusic = "music.starbase",
        OutfitMusic = "music.outfit", ShipyardMusic = "music.shipyard", MainMenuMusic = "music.mainmenu",
        MeleeSetupMusic = "music.meleemenu";

    /// <summary>
    /// The longest the red alert holds the encounter screen and a ditty
    /// plays (10 s, twice UQM's longest: the red alert 4.3 s, the ditties
    /// 1.9 to 5.5 s): a modded track that runs longer, or never ends, is cut
    /// there, rather than holding the screen or the next screen's music for good.
    /// </summary>
    public const int MostTimedTicks = OneSecond * 10;

    /// <summary>NUM_ORBIT_THEMES.</summary>
    public const int OrbitThemes = 5;

    private readonly IMusicTracks _tracks;
    private readonly List<MusicCue> _cues = new();
    private readonly List<(long Time, int Seq, Action Run)> _timers = new();
    private int _timerSeq;
    private long _now;

    private MusicScene _scene = MusicScene.Silence;
    private string _identity = "";

    // The music voice: its track (null: nothing on it), its volume (the last set or faded to, and the fade under way).
    private string? _track;
    private int _volume = NormalVolume, _fadeFrom = NormalVolume;
    private long _fadeStart, _fadeEnd;
    private bool _paused;

    // The scene's music waits for a ditty played on over it, or for the save screen to close.
    private bool _pending;

    // The ditty voice: its track, when it ends, whether it's played on over what came after its battle, the battle
    // music lowered under it; the timer that ends it (a newer one makes it stale).
    private string? _ditty;
    private long _dittyEnd, _dittyLeft;
    private bool _dittyCarried, _lowered, _dittyLong;
    private int _dittyToken;

    // The battle whose end was heard (its music stopped though the screen may still show it).
    private string? _endedBattle;

    // The red alert: the meeting it last played for, when the encounter screen is held until.
    private string? _alerted;
    private long _holdUntil;
    private int _alertToken;

    // The save screen: open, its pause's timer, the ditty held by it.
    private bool _saveOpen, _dittyHeld, _dittyFaded;
    private int _saveToken;

    // A talk's song due: its lines seen playing, or over (or none), since it was shown (AlienTalkSegue's first pass).
    private bool _songDue;

    // A talk's closing lines: the last replay's first fade done (the next is 2 s).
    private bool _closingHeard;

    // The slide shows (each nested show's whether it played a track), the credits' track and out-take.
    private readonly List<bool> _shows = new();
    private int _showsToken;
    private Action? _showOver;   // a show's end, its music still to stop once its fade is over
    private string? _creditsTrack, _outTakeSong;
    private bool _lastReplay, _replaying;

    /// <summary>
    /// A director over the client's content (<see cref="MusicLengths"/>):
    /// a track it hasn't got (UQM's LoadMusic giving none) plays nothing;
    /// only the timed tracks' lengths are asked for (the red alert's and the
    /// ditties'), the looping ones' never.
    /// </summary>
    public MusicDirector(IMusicTracks tracks) => _tracks = tracks;

    /// <summary>
    /// Whether speech is on (UQM's usingSpeech, the voice add-on loaded):
    /// a talk's song then sits at half volume while the alien speaks
    /// (BACKGROUND_VOL); without it, at full.
    /// </summary>
    public bool Speech { get; set; }

    /// <summary>
    /// Whether the player's music plays (stage 6c item 9: the in-game
    /// Settings' Music, UQM's MUSIC_DISABLED not set). Off, no track plays on
    /// either voice, and nothing waits for one (settings.c's PlayMusic plays
    /// nothing, so encount.c's WaitForSoundEnd has no red alert to wait for).
    /// </summary>
    public bool MusicOn { get; private set; } = true;

    /// <summary>
    /// The player's music turned on or off at <paramref name="now"/>
    /// (settings.c's ToggleMusic): off, what plays stops, a ditty played on
    /// too; on, the screen's own music starts from the top (PLRPlaySong of
    /// the last PlayMusic's), but a red alert or ditty missed meanwhile, or
    /// a battle's already over.
    /// </summary>
    public void Switch(long now, bool on)
    {
        Advance(now);
        if (on == MusicOn)
            return;
        if (on)
        {
            MusicOn = true;
            if (_scene.Place != MusicPlace.Battle || _scene.Key != _endedBattle)
                StartScreenMusic();
            return;
        }
        if (_ditty is not null)
        {
            Cue(MusicVoice.Ditty, MusicCueKind.Stop);
            _ditty = null;
            _dittyCarried = _dittyHeld = false;
            _dittyToken++;
        }
        StopMusic();
        _pending = false;
        _alertToken++;
        _holdUntil = 0;
        MusicOn = false;
    }

    // The content's track, if the player's music is on.
    private bool Has(string track) => MusicOn && _tracks.Has(track);

    private long? TimedTicks(string track) => MusicOn ? _tracks.Ticks(track) : null;

    /// <summary>The song of an out-take over the credits, by its conversation (the "outtake" call's): its talk's (TalkView.Song).</summary>
    public Func<string, string?>? OutTakeSong { get; set; }

    /// <summary>comm.c's BACKGROUND_VOL: half with speech, else full.</summary>
    public int BackgroundVolume => Speech ? NormalVolume / 2 : NormalVolume;

    /// <summary>What the music voice plays (null: nothing).</summary>
    public string? Playing => _track;

    /// <summary>What the ditty voice plays (null: nothing).</summary>
    public string? DittyPlaying => _ditty;

    /// <summary>Whether a ditty plays on over what came after its battle, the screen's music waiting for it.</summary>
    public bool DittyPlayedOn => _ditty is not null && _dittyCarried;

    /// <summary>The music voice's volume at <paramref name="now"/>, its fade's arithmetic as sound.c's processMusicFade.</summary>
    public int VolumeAt(long now)
    {
        if (now >= _fadeEnd || _fadeEnd <= _fadeStart)
            return _volume;
        long elapsed = Math.Max(0, now - _fadeStart);
        return (int)(_fadeFrom + (long)(_volume - _fadeFrom) * elapsed / (_fadeEnd - _fadeStart));
    }

    /// <summary>
    /// Whether the encounter screen is held for the red alert at
    /// <paramref name="now"/> (rule 18: its drawing and its choice wait, as
    /// encount.c's InitEncounter waits for the sting to end); only while it
    /// plays (not without the track).
    /// </summary>
    public bool HoldsEncounter(long now) => now < _holdUntil;

    /// <summary>The cues given since the last take, in order.</summary>
    public IReadOnlyList<MusicCue> Take()
    {
        var taken = _cues.ToArray();
        _cues.Clear();
        return taken;
    }

    /// <summary>The clock at <paramref name="now"/>: what was due by then (a ditty's end, the red alert's, a fade's step) given at its own time.</summary>
    public void Advance(long now)
    {
        while (true)
        {
            int next = -1;
            for (int i = 0; i < _timers.Count; ++i)
                if (_timers[i].Time <= now && (next < 0 || _timers[i].Time < _timers[next].Time
                        || _timers[i].Time == _timers[next].Time && _timers[i].Seq < _timers[next].Seq))
                    next = i;
            if (next < 0)
                break;
            var t = _timers[next];
            _timers.RemoveAt(next);
            _now = Math.Max(_now, t.Time);
            t.Run();
        }
        _now = Math.Max(_now, now);
    }

    /// <summary>
    /// A game over for this client (its end, back to the main menu, or a
    /// load in the session, the host's or a guest's rejoin): what the old
    /// game played stops (as UQM's every screen's exit and the load's
    /// stop it) and what told one game's meetings and battles apart is
    /// forgotten, since the next game numbers its own from 1 again (a
    /// meeting 1's red alert played in the last game plays in this one).
    /// The music voice is back at its volume, whatever faded it (the
    /// credits fade it with nothing playing too). A game ended under the
    /// main menu (a join that failed or was given up, the menu staying up)
    /// was never on screen: the menu's music carries on.
    /// </summary>
    public void NewGame(long now)
    {
        if (_scene.Place is MusicPlace.MainMenu or MusicPlace.MainMenuFading)
            Advance(now);
        else
        {
            Show(now, MusicScene.Silence);   // (a battle's own ditty is let play on as its battle is left, then cut)
            CutDitty();
            if (_volume != NormalVolume || _fadeEnd > _now)
                SetVolume(NormalVolume, literal: true);
        }
        _alerted = null;
        _endedBattle = null;
    }

    /// <summary>What the client shows at <paramref name="now"/> (call it every frame, or whenever it changes).</summary>
    public void Show(long now, MusicScene scene)
    {
        Advance(now);
        var old = _scene;
        _scene = scene;
        string identity = IdentityOf(scene);
        bool songWasDue = _songDue;
        if (identity != _identity)
        {
            Leave(old);
            _identity = identity;
            // A new talk's song due only once its own lines play (or are over).
            _songDue = scene.Place == MusicPlace.Comm && (scene.Speaking || scene.LinesOver);
            Enter(scene);
        }
        else if (scene.Place == MusicPlace.Comm && !songWasDue && (scene.Speaking || scene.LinesOver))
        {
            // The talk's lines beginning (or over, or none): AlienTalkSegue's first pass plays its song, now or once
            // a ditty played on or the save screen lets it (the song due from now on).
            _songDue = true;
            if (_track is null && !_pending)
                StartScreenMusic();
        }
        else if (scene.Place == MusicPlace.Comm)
            TalkChanged(old, scene);
        else if (scene.Place == MusicPlace.MainMenuFading && old.Place == MusicPlace.MainMenu)
            // DoRestart's idle timeout: FadeMusic (0, ONE_SECOND); the stop comes as the menu goes.
            Fade(0, MainMenuFadeTicks);
        else if (scene.Place == MusicPlace.MeleeSetupFading && old.Place == MusicPlace.MeleeSetup)
            Fade(0, MeleeFadeTicks);
        if (scene.SaveScreen != old.SaveScreen)
        {
            if (scene.SaveScreen)
                OpenSaveScreen();
            else
                CloseSaveScreen();
        }
    }

    /// <summary>
    /// A sound cue the client heard (stage 6c item 4's
    /// <see cref="HeardSounds"/>): a battle's ditty (played, the battle
    /// music lowered under it) and the player's battle's end (its music
    /// stopped, a ditty playing on); the rest are the effects' (item 6).
    /// </summary>
    public void Hear(long now, SoundCue cue)
    {
        Advance(now);
        switch (cue.Kind)
        {
            case SoundCueKind.Ditty when cue.Ditty is { } ditty:
                PlayDitty(ditty);
                break;
            case SoundCueKind.BattleOver when _scene.Place == MusicPlace.Battle && _scene.Key == BattleKey(cue.Battle):
                _endedBattle = _scene.Key;
                StopMusic();
                ReleaseDitty();
                break;
        }
    }

    /// <summary>The battle's <see cref="MusicScene.Key"/> for its id.</summary>
    public static string BattleKey(int battle) => battle.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// A slide show's call (the presentation player's, SlidePresentation.Calls:
    /// its name and first argument) at <paramref name="now"/>: a show
    /// beginning, a MUSIC command (its file: played, not looping, in place
    /// of the show's last; a ditty played on cut short) and a show's end
    /// (intro.c's ShowSlidePresentation: the music faded out over a second,
    /// then stopped and its volume set back to normal, at the latest as the
    /// next show begins: called at a frame's time that can be a tick early);
    /// the rest change nothing.
    /// </summary>
    public void Slide(long now, string name, string? arg = null)
    {
        Advance(now);
        if (name is "begin" or "music" or "end")
            _showOver?.Invoke();
        switch (name)
        {
            case "begin":
                _shows.Add(false);
                break;
            case "music" when arg is not null:
                if (_shows.Count > 0 && _shows[^1])
                    StopMusic(literal: true);
                CutDitty();
                bool played = Play(arg, loop: false);
                if (_shows.Count > 0)
                    _shows[^1] = played;
                break;
            case "end":
                if (_shows.Count > 0)
                    _shows.RemoveAt(_shows.Count - 1);
                Fade(0, SlidesFadeTicks, literal: true);
                int token = _showsToken;
                Action over = null!;
                over = () =>
                {
                    if (_showOver != over)
                        return;   // stopped already
                    _showOver = null;
                    // (Gone from the slides by then: what came next has its own music.)
                    if (token != _showsToken)
                        return;
                    StopMusic(literal: true);
                    SetVolume(NormalVolume, literal: true);
                };
                _showOver = over;
                At(_now + SlidesFadeTicks + 1, over);
                break;
        }
    }

    /// <summary>
    /// A credits' call (the credits' player's, Credits.Calls: its name and
    /// first argument) at <paramref name="now"/>: the credits' music loaded
    /// ("music") and played ("playmusic", looping, if the content has it:
    /// only the 3DO music does), faded over half a second as they end (the
    /// screen's "fade" to black) and stopped ("over"); each out-take's song
    /// (<see cref="OutTakeSong"/>) as comm.c plays it: from its lines'
    /// start ("lines") at BACKGROUND_VOL, raised over a second as they end
    /// ("talked") and faded out over 3 s for the last replay, lowered over a
    /// second by a replay there ("replay") and faded out over 2 s after it
    /// ("replayed"), stopped and set back to normal as the talk ends
    /// (DoCommunication's, a 60th of a second before the "outtakeend" call,
    /// which comes after its last wait).
    /// </summary>
    public void CreditsCall(long now, string name, string? arg = null)
    {
        Advance(now);
        switch (name)
        {
            case "music":
                _creditsTrack = arg is not null && Has(arg) ? arg : null;
                break;
            case "outtake":
                _outTakeSong = arg is null ? null : OutTakeSong?.Invoke(arg);
                _lastReplay = _replaying = false;
                break;
            case "lines" when !_lastReplay:
                if (_outTakeSong is { } song)
                    Play(song, loop: true);
                SetVolume(BackgroundVolume, literal: true);
                break;
            case "talked":
                Fade(NormalVolume, TalkDuckTicks, literal: true);
                _lastReplay = true;
                Fade(0, ClosingTicks, literal: true);
                break;
            case "replay" when _lastReplay && !_replaying:
                _replaying = true;
                Fade(BackgroundVolume, TalkDuckTicks, literal: true);
                break;
            case "replayed":
                _replaying = false;
                Fade(0, AfterReplayTicks, literal: true);
                break;
            case "outtakeend":
            {
                long at = _now;
                _now = Math.Max(0, now - OneSecond / 60);
                StopMusic(literal: true);
                SetVolume(NormalVolume, literal: true);
                _now = at;
                _lastReplay = false;
                _outTakeSong = null;
                break;
            }
            case "playmusic" when _creditsTrack is { } credits:
                Play(credits, loop: true);
                break;
            case "fade" when arg == "black":
                Fade(0, CreditsFadeTicks, literal: true);
                break;
            case "over":
                if (_creditsTrack is not null)
                    StopMusic(literal: true);
                SetVolume(NormalVolume, literal: true);
                _creditsTrack = null;
                break;
        }
    }

    // ------------------------------------------------------------ places

    // The music a place plays, and what tells one of its visits from the next (the music from the top when it changes).
    private static string IdentityOf(MusicScene s) => s.Place switch
    {
        MusicPlace.Silent => "",
        // The main menu's fade is its music going out: the same music.
        MusicPlace.MainMenuFading => MusicPlace.MainMenu + "\u0001" + s.Key,
        MusicPlace.MeleeSetupFading => MusicPlace.MeleeSetup + "\u0001" + s.Key,
        MusicPlace.Comm => s.Place + "\u0001" + s.Key + "\u0001" + s.Song,
        MusicPlace.Orbit => s.Place + "\u0001" + s.Key + "\u0001" + OrbitTrack(s.PlanetType),
        _ => s.Place + "\u0001" + s.Key,
    };

    /// <summary>lander.c's SetPlanetMusic: the orbit's theme by the world's type, the shield bit taken off (load_orbit_theme's <c>music.orbitN</c>, from 1).</summary>
    public static string OrbitTrack(int planetType) => $"music.orbit{(planetType & 0x7F) % OrbitThemes + 1}";

    // The looping music a place plays as it comes (null: none of its own; the red alert, the slides and the credits
    // are their own).
    private string? TrackOf(MusicScene s) => s.Place switch
    {
        MusicPlace.MainMenu => MainMenuMusic,
        MusicPlace.Hyperspace => HyperspaceMusic,
        MusicPlace.QuasiSpace => QuasiSpaceMusic,
        MusicPlace.System => SystemMusic,
        MusicPlace.Orbit => OrbitTrack(s.PlanetType),
        MusicPlace.Starbase => StarbaseMusic,
        MusicPlace.Outfit => OutfitMusic,
        MusicPlace.Shipyard => ShipyardMusic,
        MusicPlace.Comm => _songDue ? s.Song : null,
        MusicPlace.Battle => BattleMusic,
        MusicPlace.MeleeSetup => MeleeSetupMusic,
        _ => null,
    };

    // A place going: its music stopped (each screen's exit stops it) and the volume back to normal; a battle's ditty
    // plays on over what comes next.
    private void Leave(MusicScene old)
    {
        _pending = false;
        _alertToken++;
        _holdUntil = 0;
        if (old.Place == MusicPlace.Comm && _track is not null)
        {
            // DoCommunication's end: StopMusic, then FadeMusic (NORMAL_VOLUME, 0).
            StopMusic(literal: true);
            SetVolume(NormalVolume, literal: true);
        }
        else
            StopMusic();
        if (old.Place == MusicPlace.Battle)
        {
            ReleaseDitty();
            _endedBattle = null;
        }
        _closingHeard = false;
        _shows.Clear();
        _showsToken++;
        _lastReplay = _replaying = false;
    }

    private void Enter(MusicScene s)
    {
        switch (s.Place)
        {
            case MusicPlace.MainMenuFading or MusicPlace.MeleeSetupFading:
                // The menu's music going out, the menu not up before: nothing to fade.
                return;
            case MusicPlace.Encounter:
                if (s.Alert && s.Key != _alerted)
                {
                    _alerted = s.Key;
                    RedAlert();
                }
                return;
            case MusicPlace.Battle when s.Key == _endedBattle:
                return;
            case MusicPlace.Slides or MusicPlace.Credits:
                _creditsTrack = _outTakeSong = null;
                return;
        }
        StartScreenMusic();
    }

    // The scene's own music from the top, unless a ditty played on over it or the save screen holds it (then once
    // they're done).
    private void StartScreenMusic()
    {
        if (TrackOf(_scene) is not { } track || !Has(track))
            return;
        if (_dittyCarried && _ditty is not null || _paused || _saveOpen)
        {
            _pending = true;
            return;
        }
        _pending = false;
        Play(track, loop: true);
        if (_scene.Place == MusicPlace.Comm)
        {
            // AlienTalkSegue's first pass, after the intro's transition (CommIntroTransition): PlayMusic, then
            // SetMusicVolume (BACKGROUND_VOL) as the lines start; with the lines not playing (over or none, or over
            // by the time a start put off comes) TalkSegue returns at once: raised over a second, and at the
            // closing lines faded out.
            SetVolume(BackgroundVolume, literal: true);
            if (!_scene.Speaking)
            {
                Fade(NormalVolume, TalkDuckTicks, literal: true);
                if (_scene.Closing)
                    ClosingFade();
            }
        }
    }

    // ------------------------------------------------------------ the talk

    // comm.c: SelectResponse and SelectReplay lower the song over a second as the alien speaks again (the summary in
    // the last replay too); AlienTalkSegue raises it over a second as the lines end; DoCommunication with no reply
    // left fades it out over 3 s (DoLastReplay: 2 s after a replay or the summary).
    private void TalkChanged(MusicScene old, MusicScene s)
    {
        if (_track is null)
            return;
        if (s.Speaking && !old.Speaking)
            Fade(BackgroundVolume, TalkDuckTicks, literal: true);
        else if (!s.Speaking && old.Speaking)
        {
            if (!s.Closing)
                Fade(NormalVolume, TalkDuckTicks, literal: true);
            else if (!_closingHeard)
            {
                Fade(NormalVolume, TalkDuckTicks, literal: true);
                ClosingFade();
            }
            else
                Fade(0, AfterReplayTicks, literal: true);
        }
        else if (s.Closing && !old.Closing && !s.Speaking)
            ClosingFade();
        if (!s.Closing)
            _closingHeard = false;
    }

    private void ClosingFade()
    {
        Fade(0, _closingHeard ? AfterReplayTicks : ClosingTicks, literal: true);
        _closingHeard = true;
    }

    // ------------------------------------------------------------ the red alert

    // encount.c's InitEncounter: the red alert, once, not looping, the screen held until it ends (WaitForSoundEnd),
    // then StopMusic: silence. It cuts short a ditty played on.
    private void RedAlert()
    {
        if (TimedTicks(RedAlertMusic) is not { } ticks)
            return;
        CutDitty();
        Play(RedAlertMusic, loop: false);
        _holdUntil = _now + Math.Min(ticks, MostTimedTicks);
        int token = ++_alertToken;
        At(_holdUntil, () =>
        {
            if (token == _alertToken)
                StopMusic();
        });
    }

    // ------------------------------------------------------------ the ditty

    // tactrans.c's PlayDitty, on its own voice (question 30): in a battle, the battle music lowered under it at once
    // and raised over a second when it ends; with the battle over (or heard after it), played on, the screen's music
    // after it. A ditty played over another takes its place (PlayMusic).
    private void PlayDitty(string ditty)
    {
        if (TimedTicks(ditty) is not { } ticks)
            return;
        Cue(MusicVoice.Ditty, MusicCueKind.Play, ditty);
        _ditty = ditty;
        _dittyLong = ticks > MostTimedTicks;
        int token = ++_dittyToken;
        bool inBattle = _scene.Place == MusicPlace.Battle && _scene.Key != _endedBattle;
        _dittyCarried = !inBattle;
        // A battle come while an earlier battle's ditty played on: its music was waiting for that one, which this
        // one has replaced. It starts now, under this one.
        if (inBattle && _pending && !_paused && !_saveOpen)
            StartScreenMusic();
        if (inBattle && _track is not null && !_lowered)
        {
            // (Raising after an earlier one: down again at once.)
            _lowered = true;
            SetVolume(UnderDittyVolume);
        }
        ScheduleDittyEnd(_now + Math.Min(ticks, MostTimedTicks), token);
    }

    private void ScheduleDittyEnd(long end, int token)
    {
        _dittyEnd = end;
        At(end, () =>
        {
            if (token == _dittyToken)
                DittyOver();
        });
    }

    // The ditty ended by itself (or cut at MostTimedTicks): the battle music raised again; one played on lets the
    // screen's music start.
    private void DittyOver()
    {
        if (_dittyLong)
            Cue(MusicVoice.Ditty, MusicCueKind.Stop);
        _ditty = null;
        if (_lowered)
        {
            _lowered = false;
            if (_track is not null)
                Fade(NormalVolume, RaiseTicks);
        }
        if (_dittyCarried)
        {
            _dittyCarried = false;
            if (_pending && !_paused && !_saveOpen)
                StartScreenMusic();
        }
    }

    // Its battle over for the player: a ditty playing plays on over what comes next.
    private void ReleaseDitty()
    {
        _lowered = false;
        if (_ditty is not null)
            _dittyCarried = true;
    }

    // A timed track (the red alert, a slide show's) cuts short a ditty played on.
    private void CutDitty()
    {
        if (_ditty is null || !_dittyCarried)
            return;
        Cue(MusicVoice.Ditty, MusicCueKind.Stop);
        _ditty = null;
        _dittyCarried = false;
        _dittyToken++;
    }

    // ------------------------------------------------------------ the save screen

    // gameopt.c's PickGame: FadeMusic (0, ONE_SECOND / 2), then (once it's done) PauseMusic and FadeMusic
    // (NORMAL_VOLUME, 0); ResumeMusic as it closes. A ditty playing on is held with it.
    private void OpenSaveScreen()
    {
        _saveOpen = true;
        int token = ++_saveToken;
        if (_track is not null)
            Fade(0, SaveFadeTicks);
        if (_ditty is not null)
        {
            Cue(MusicVoice.Ditty, MusicCueKind.Fade, volume: 0, ticks: SaveFadeTicks);
            _dittyFaded = true;
        }
        At(_now + SaveFadeTicks + 1, () =>
        {
            if (token != _saveToken || !_saveOpen)
                return;
            _paused = true;
            if (_track is not null)
            {
                Cue(MusicVoice.Music, MusicCueKind.Pause);
                SetVolume(NormalVolume);
            }
            if (_ditty is not null)
            {
                Cue(MusicVoice.Ditty, MusicCueKind.Pause);
                _dittyLeft = Math.Max(0, _dittyEnd - _now);
                _dittyToken++;
                _dittyHeld = true;
            }
            // The ditty voice's volume back (one that ended under the fade too), for the next.
            if (_dittyFaded)
                Cue(MusicVoice.Ditty, MusicCueKind.Volume, volume: NormalVolume);
            _dittyFaded = false;
        });
    }

    private void CloseSaveScreen()
    {
        _saveOpen = false;
        _saveToken++;
        if (_paused)
        {
            _paused = false;
            if (_track is not null)
                Cue(MusicVoice.Music, MusicCueKind.Resume);
            if (_dittyHeld && _ditty is not null)
            {
                Cue(MusicVoice.Ditty, MusicCueKind.Resume);
                ScheduleDittyEnd(_now + _dittyLeft, _dittyToken);
            }
            _dittyHeld = false;
        }
        else
        {
            // Closed before its fade was done: the volumes back.
            if (_track is not null)
                SetVolume(NormalVolume);
            if (_dittyFaded)
                Cue(MusicVoice.Ditty, MusicCueKind.Volume, volume: NormalVolume);
        }
        _dittyFaded = false;
        if (_pending && !(_dittyCarried && _ditty is not null))
            StartScreenMusic();
    }

    // ------------------------------------------------------------ the music voice

    // PlayMusic: the track from the top in place of the voice's; nothing if the content hasn't got it.
    private bool Play(string track, bool loop)
    {
        if (!Has(track))
            return false;
        Cue(MusicVoice.Music, MusicCueKind.Play, track, loop);
        _track = track;
        _paused = false;
        return true;
    }

    // StopMusic: the screens' only with a track on the voice, the volume back to normal if a rule changed it (the
    // port's: the battle music lowered, the main menu's fade); literal, as the slides', credits' and talk's code
    // call it, whatever plays.
    private void StopMusic(bool literal = false)
    {
        if (_track is null && !literal)
            return;
        Cue(MusicVoice.Music, MusicCueKind.Stop);
        _track = null;
        _paused = false;
        _lowered = false;
        if (!literal && (_volume != NormalVolume || _fadeEnd > _now))
            SetVolume(NormalVolume, literal: true);
    }

    // SetMusicVolume (or FadeMusic over no time): only with a track on the voice unless literal.
    private void SetVolume(int volume, bool literal = false)
    {
        if (_track is null && !literal)
            return;
        Cue(MusicVoice.Music, MusicCueKind.Volume, volume: volume);
        _volume = _fadeFrom = volume;
        _fadeStart = _fadeEnd = _now;
    }

    // FadeMusic: from the volume now over the ticks (none: at once).
    private void Fade(int volume, int ticks, bool literal = false)
    {
        if (ticks <= 0)
        {
            SetVolume(volume, literal);
            return;
        }
        if (_track is null && !literal)
            return;
        _fadeFrom = VolumeAt(_now);
        Cue(MusicVoice.Music, MusicCueKind.Fade, volume: volume, ticks: ticks);
        _volume = volume;
        _fadeStart = _now;
        _fadeEnd = _now + ticks;
    }

    private void Cue(MusicVoice voice, MusicCueKind kind, string? track = null, bool loop = false, int volume = 0,
        int ticks = 0) =>
        _cues.Add(new MusicCue(_now, voice, kind, track, loop, volume, ticks));

    private void At(long time, Action run) => _timers.Add((time, ++_timerSeq, run));
}
