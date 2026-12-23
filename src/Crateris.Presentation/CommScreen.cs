// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/comm.c: AlienTalkSegue,
// DoTalkSegue, PlayerResponseInput, FeedbackPlayerPhrase, DoConvSummary,
// UpdateAnimations; oscill.c: the slider; trackplayer.c: the subtitles'
// times and the speech), Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc.
// 1992-2002, and the UQM contributors, under the GNU GPL 2 or later.

using System.Text;
using Crateris.Core.Audio;
using Crateris.Core.Comm;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Presentation;

/// <summary>What the communication screen does with a key (UQM's keys in a talk).</summary>
public enum CommKeyResult
{
    /// <summary>The screen used it (skipping, the summary, the replay).</summary>
    Used,

    /// <summary>Not the screen's: the replies' (up, down, select), for the session.</summary>
    Replies,

    /// <summary>Nothing to do with it now.</summary>
    Ignored,
}

/// <summary>
/// The communication screen, as UQM's comm.c runs it, on the client's own
/// clock (ticks, ONE_SECOND 840). The alien's lines since the player's
/// last reply play as subtitles, page by page for each page's time
/// (SplitSubPages), with the slider showing how far they are and the
/// alien talking (its talking animation) until they end; over them, the
/// reply the player chose (FeedbackPlayerPhrase). Then the replies, the
/// lit one the replier's cursor (none lit for a player watching). As
/// UQM's keys, but for the replay's start and Right while the lines play
/// (below): while they play, Cancel skips to their end and Left plays
/// them again from the start; at the replies, Cancel shows the summary
/// of the lines (a page at a time; Select, Cancel or Right turns it, and
/// closes it after the last) and Left plays the lines again. The replay
/// from the first page is the port's (docs/differences.md row 77): UQM's
/// Left goes back one page while the lines play, and after them plays
/// only the last page with a subtitle (FastReverse_Page); and its Right
/// (FastForward_Page) goes on a page while they play, which the port
/// lacks; but the out-takes over the credits page back and on as UQM's
/// (<see cref="Back"/>, <see cref="Forward"/>).
/// With the voice add-on (<see cref="IVoiceClips"/>, stage 6c item 8) a
/// line with a clip is paged by it (<see cref="SpeechTrack"/>), and
/// <see cref="Speech"/> says what's to be heard, for the client's sound to
/// follow; the lines then start once the alien's intro into talking is
/// over (TalkSegue's wait), and keep to the stream as it really plays
/// (<see cref="FollowStream"/>). Any other line takes its subtitles' time.
/// The talk's script's changes to the screen (<see cref="TalkView.Screen"/>:
/// its colour fades, ambient animations turned on or off, a one-shot one
/// started, the talking stopped or started) are made as the line each is
/// at starts playing, once each: a skip makes the rest at once, a replay
/// none again (UQM's script has run); and new lines start from the screen
/// as their view has it (its colour map, ambient animations turned off,
/// talking), where the views shown here left it otherwise, so a view
/// never shown (two coming in one frame) loses none of its changes, but
/// a one-shot animation's start: that is a moment, not a state, and a
/// view never shown doesn't flash it later (it can't arise for the
/// Talking Pet's talk, which only its player sees). A one-shot animation
/// started (the Talking Pet's mind-control strobe) plays once and turns
/// itself off, here as in UQM, and each start plays it again; the views
/// have it off throughout, so new lines leave one that's playing alone,
/// and a screen opened afresh in a later view doesn't play one that has
/// played. A screen opened in the view that started it plays it with
/// that view's lines, as it does that view's fades.
/// </summary>
public sealed class CommScreen
{
    /// <summary>The slider's button (ActivityFrame 2), its stop icon (8) and its bar (5); the replies' arrows are 6 and 7.</summary>
    public const int SliderButtonFrame = 2, SliderFrame = 5, SliderStopFrame = 8;

    private readonly CommDescription _race;
    private readonly UqmFont _alienFont, _playerFont, _tiny;
    private readonly int _sliderSpace;
    private readonly CommSpeakers? _speakers;
    // Each page with its time, its line's callback (NPCPhrase_cb's, run as it plays) or null, and its line.
    private List<(byte[] Page, int Ticks, string? Callback, int Line)> _pages = new();
    // The script's changes to the screen for these lines, how many are made, and whether the talking waits to start again.
    private IReadOnlyList<ScreenChange> _changes = Array.Empty<ScreenChange>();
    private int _changesMade;
    private bool _restartTalking;
    // The screen as the host's views have left it here (not the client's own animations' doing): the colour map
    // last set or faded to, each ambient animation turned off or not, the talking on or not.
    private int _shownMap;
    private bool[] _ambientOff = Array.Empty<bool>();
    private bool _talkingOn = true;
    private List<byte[]> _lines = new();
    private byte[] _said = Array.Empty<byte>();
    private List<byte[]> _replies = new();
    private long _start;
    private int _shownPage = -1;
    private bool _talking;
    // The client's voices, the lines' speech (null: none of them voiced here), which playing of the lines this is, and
    // whether they wait for the alien's intro into talking, or were skipped.
    private readonly IVoiceClips? _voices;
    private SpeechStream? _speech;
    private static int _runs;   // of every screen, so the last talk's stream is never taken for this one's
    private int _run;
    private bool _waiting, _skipped;
    private List<List<CommTextDraw>>? _summary;
    private int _summaryPage;
    private long _now;
    private string _key = "";
    private string _repliesKey = "";
    private int _top, _lastCursor;

    /// <param name="buttonWidth">The slider button's width (ActivityFrame 2): the slider moves over the window less it.</param>
    /// <param name="speakers">The race's speakers, whose lines' callbacks switch them (<see cref="CommSpeakers.For"/>), or null.</param>
    /// <param name="screen">
    /// The talk's screen as its lines start (<see cref="TalkView.Screen"/>),
    /// the screen opened in it: its colour map, its ambient animations'
    /// flags, its talking; null for the race's description's.
    /// </param>
    /// <param name="voices">The client's voice clips, or null with no speech: the lines at their text's pace.</param>
    public CommScreen(AlienWindow window, CommDescription race, UqmFont alienFont, UqmFont playerFont, UqmFont tiny, int buttonWidth,
        CommSpeakers? speakers = null, TalkScreen? screen = null, IVoiceClips? voices = null)
    {
        _voices = voices;
        _speakers = speakers;
        Window = window;
        if (screen is not null)
        {
            window.SetColorMap(screen.ColorMap);
            for (int i = 0; i < Math.Min(screen.Ambient.Count, window.Animation.AmbientFlags.Count); ++i)
                window.Animation.SetAmbientFlags(i, screen.Ambient[i]);
            window.Animation.PauseTalking(!screen.Talking);
            _shownMap = screen.ColorMap;
            _talkingOn = screen.Talking;
        }
        _ambientOff = window.Animation.AmbientFlags.Select(f => (f & CommAnimationFlags.Disabled) != 0).ToArray();
        _race = race;
        _alienFont = alienFont;
        _playerFont = playerFont;
        _tiny = tiny;
        _sliderSpace = CommText.Width - buttonWidth;
    }

    public AlienWindow Window { get; }

    /// <summary>The lines are playing: the replies wait.</summary>
    public bool Talking => _talking;

    /// <summary>The page of the lines showing, or -1.</summary>
    public int PageShown => _talking ? _shownPage : -1;

    /// <summary>The summary is open.</summary>
    public bool SummaryOpen => _summary is not null;

    /// <summary>The replies shown (as the host sent them), each in UTF-8.</summary>
    public IReadOnlyList<byte[]> Replies => _replies;

    /// <summary>
    /// The talk as the host sent it, at <paramref name="now"/>: new lines,
    /// or a new reply said, play from their start; the same again changes
    /// nothing. The replies can change without the lines (they're shown
    /// once the lines end). <paramref name="speakers"/> is each line's
    /// callback (the view's <see cref="Core.Comm.TalkView.Speakers"/>), run
    /// as each of its pages plays; <paramref name="screen"/> the talk's
    /// screen (the view's <see cref="TalkView.Screen"/>): its changes at
    /// the lines are made as they play, those of lines replaced before
    /// they were all made at once; and new lines start from the screen as
    /// the view has it (a view this screen never showed, two coming in one
    /// frame, missed none of its changes: its colour map faded to at once,
    /// its ambient animations turned on or off, its talking; only a
    /// one-shot animation it started isn't flashed after the fact);
    /// <paramref name="parts"/> how each line was put together, for its
    /// voice (the view's <see cref="TalkView.Parts"/>).
    /// </summary>
    public void Show(IReadOnlyList<string> lines, string said, IReadOnlyList<string> replies, int round, long now,
        IReadOnlyList<string>? speakers = null, TalkScreen? screen = null, IReadOnlyList<IReadOnlyList<LinePart>>? parts = null)
    {
        var changes = screen?.Changes;
        _now = now;   // a page followed as it's shown (a replay) plays from now
        string repliesKey = $"{round}\u0001{string.Join("\u0002", replies)}";
        if (repliesKey != _repliesKey)
        {
            _repliesKey = repliesKey;
            _replies = replies.Select(r => Encoding.UTF8.GetBytes(r)).ToList();
            _top = _lastCursor = 0;   // DoResponsePhrase: top_response 0
        }
        string key = $"{round}\u0001{said}\u0001{string.Join("\u0002", lines)}";
        if (key == _key)
        {
            _changes = changes ?? Array.Empty<ScreenChange>();   // the same lines' (more, if the talk went on without new lines)
            return;
        }
        MakeChanges(int.MaxValue);   // the lines replaced: what they had left to change happens now
        if (screen is not null)
            Reconcile(screen);
        _changes = changes ?? Array.Empty<ScreenChange>();
        _changesMade = 0;
        _key = key;
        (_heldStopped, _heldOffset) = (Stopped, SliderOffset);
        _lines = lines.Select(l => Encoding.UTF8.GetBytes(l)).ToList();
        _said = Encoding.UTF8.GetBytes(said);
        var track = SpeechTrack.Of(_lines, parts, _voices);
        _speech = track.Speech;
        _pages = track.Pages.Select(p => (p.Text, p.Ticks,
            speakers is not null && p.Line < speakers.Count && speakers[p.Line].Length > 0 ? speakers[p.Line] : null, p.Line)).ToList();
        _summary = null;
        _replayed = false;
        Play(now, segue: true);
    }

    // The lines from their start: new lines after the script's segue (the
    // Zoq-Fot-Pik's ZFPTalkSegue), or a replay, which plays them again with
    // no segue of the script's: its speakers as the last page left them, each
    // page's callback running again as UQM's pages do. The replay's start
    // from the first page is the port's (UQM's Left goes back a page, or
    // after the lines plays only the last: docs/differences.md row 77).
    // With voices, new lines and a replay once they're over wait for the
    // alien's intro into talking (TalkSegue plays the track only then); a
    // replay while they play doesn't (UQM's moves the stream).
    private void Play(long now, bool segue = false, bool startTalking = true)
    {
        _waiting = _speech is not null && startTalking && (segue || !_talking || _waiting);
        _skipped = false;
        _run = Interlocked.Increment(ref _runs);
        _start = now;
        _shownPage = -1;
        _talking = _pages.Count > 0;
        // The script's segue before its lines (the Zoq-Fot-Pik's ZFPTalkSegue: Zoq speaks first).
        if (_talking && segue)
            _speakers?.Segue(Window.Animation);
        if (_talking && startTalking)
        {
            // The last lines' talking still stopping (through its transition back): started again once it has, as
            // TalkSegue starts only after the last one's wait for it. Started now, its stop would end it.
            var animation = Window.Animation;
            if (animation.Running && (animation.TalkFlags & CommAnimationFlags.TalkDone) != 0)
                _restartTalking = true;
            else
                animation.StartTalking();
        }
        Window.Clear();
    }

    private int TotalTicks => _pages.Sum(p => p.Ticks);

    /// <summary>
    /// The lines' speech now, for the client's sound to follow
    /// (<see cref="ClientAudio.Speak"/>): null while they wait to start,
    /// with none of them voiced here, and once they've been skipped; at its
    /// end once they've ended by themselves (what's still sounding of the
    /// last clip plays out), and never there before.
    /// </summary>
    public SpeechNow? Speech => _speech is null || _waiting || _skipped ? null
        : new SpeechNow(_speech, _run, _talking ? Math.Clamp(_now - _start, 0, _speech.Ticks - 1) : _speech.Ticks);

    /// <summary>
    /// What the oscilloscope draws now, as UQM's GraphForegroundStream
    /// chooses, <paramref name="stream"/> being the speech as it really
    /// plays (its run, and ticks from its lines' start; null for none). The
    /// music without the voices. With them the speech while a clip of these
    /// lines plays; the music inside a line without one, or with none of
    /// these lines voiced here (UQM's null decoder), once they're over too;
    /// and nothing otherwise: before the lines start (the alien's intro into
    /// talking, the speech not playing yet), once a clip has ended them, and
    /// after a skip (StopStream leaves no sample to choose the music by).
    /// </summary>
    public ScopeSource Scope((int Run, long At)? stream)
    {
        if (_voices is null)
            return ScopeSource.Music;
        if (_waiting || _skipped || _pages.Count == 0)
            return ScopeSource.Blank;
        if (_speech is null)
            return ScopeSource.Music;
        bool playing = stream is { } s && s.Run == _run && s.At < _speech.Ticks;
        long at = playing ? stream!.Value.At : Speech!.Value.At;
        // At the lines' end: the last of them, as UQM's source keeps its decoder.
        if (!_speech.Voiced(Math.Min(at, _speech.Ticks - 1)))
            return ScopeSource.Music;
        return playing ? ScopeSource.Speech : ScopeSource.Blank;
    }

    /// <summary>How far the lines may be from the stream before they're put where it is: a tenth of a second.</summary>
    public const int MostDrift = 84;

    /// <summary>
    /// The lines kept to the speech as it really plays (UQM's pages turn as
    /// the stream's buffers finish, OnBufferTag), call before
    /// <see cref="Update"/>: the stream of playing <paramref name="run"/>
    /// (<see cref="SpeechNow.Run"/>) is <paramref name="at"/> ticks from the
    /// lines' start at <paramref name="now"/>. Only a stream that has
    /// fallen behind (the client stalled longer than what was buffered) or
    /// ahead by more than <see cref="MostDrift"/> moves them.
    /// </summary>
    public void FollowStream(long now, int run, long at)
    {
        if (_talking && !_waiting && _speech is not null && run == _run && Math.Abs(now - _start - at) > MostDrift)
            _start = now - at;
    }

    private void EndLines()
    {
        _waiting = false;
        _skipped = true;
        _start = _now - TotalTicks;
        Update(_now);
    }

    /// <summary>The screen at <paramref name="now"/>: the pages turn, the lines end, the window animates. Whether anything changed.</summary>
    public bool Update(long now)
    {
        _now = now;
        bool changed = false;
        if (_waiting)
        {
            // TalkSegue's waits: the last lines' talking stopping, then the intro into these's; none if the script
            // has the talking off.
            var animation = Window.Animation;
            bool stopping = (animation.TalkFlags & CommAnimationFlags.TalkDone) != 0;
            bool off = (animation.TalkFlags & CommAnimationFlags.PauseTalking) != 0;
            _waiting = _talking && (_restartTalking ? stopping || !animation.Running : animation.Running && animation.Intro && !stopping && !off);
            _start = now;
        }
        if (_talking && !_waiting)
        {
            long t = now - _start;
            int page = 0;
            long end = 0;
            while (page < _pages.Count && t >= (end += _pages[page].Ticks))
                ++page;
            if (page >= _pages.Count)
            {
                _talking = false;
                Window.Animation.StopTalking();
                page = -1;
            }
            if (page != _shownPage)
            {
                // The pages from the last shown to this one start playing: their callbacks run (DoTrackTag).
                for (int p = Math.Max(_shownPage + 1, 0); page >= 0 && p <= page; ++p)
                    if (_pages[p].Callback is { } callback)
                        _speakers?.Run(callback, Window.Animation);
                _shownPage = page;
                Window.Clear();   // ClearSubtitles: the picture is drawn again under the next page
                changed = true;
            }
        }
        // The script's changes at the lines up to the one playing (all of them once the lines are over).
        MakeChanges(!_talking ? int.MaxValue : _waiting ? _pages[0].Line : _shownPage >= 0 ? _pages[_shownPage].Line : -1);
        // The talking started again (EnableTalkingAnim (TRUE)) at the next segue, once it has stopped.
        if (_restartTalking && (!_talking || !Window.Animation.Running))
        {
            if (_talking)
                Window.Animation.StartTalking();
            _restartTalking = false;
        }
        return Window.Update(now) | changed;
    }

    // The screen as a view's lines start, where the views shown here left it otherwise (one never shown): nothing
    // when they've shown every one.
    private void Reconcile(TalkScreen screen)
    {
        if (screen.ColorMap != _shownMap)
        {
            Window.FadeTo(screen.ColorMap, 0, _now);
            _shownMap = screen.ColorMap;
        }
        for (int i = 0; i < Math.Min(screen.Ambient.Count, _ambientOff.Length); ++i)
        {
            bool off = (screen.Ambient[i] & CommAnimationFlags.Disabled) != 0;
            if (off != _ambientOff[i])
                SetAmbient(i, off);
        }
        if (screen.Talking != _talkingOn)
            SetTalking(screen.Talking);
    }

    private void SetAmbient(int i, bool off)
    {
        var animation = Window.Animation;
        var flags = animation.AmbientFlags[i];
        animation.SetAmbientFlags(i, off ? flags | CommAnimationFlags.Disabled : flags & ~CommAnimationFlags.Disabled);
        _ambientOff[i] = off;
    }

    // A one-shot ambient animation started by the script (the Talking Pet's mind-control strobe): its
    // ANIM_DISABLED cleared, which the animation sets again itself as it ends (commanim.c), so the next
    // start plays it again. What the views have of it doesn't change (off, throughout: _ambientOff), so
    // the next lines' screen neither stops one that's playing nor starts it again.
    private void StartAmbient(int i)
    {
        var animation = Window.Animation;
        animation.SetAmbientFlags(i, animation.AmbientFlags[i] & ~CommAnimationFlags.Disabled);
    }

    private void SetTalking(bool on)
    {
        var animation = Window.Animation;
        _talkingOn = on;
        if (on)
        {
            animation.PauseTalking(false);
            _restartTalking = true;   // started again at the next segue, once it has stopped
        }
        else
        {
            // TalkSegue stops the talking at a segue's end, and the next doesn't start it.
            animation.PauseTalking(true);
            animation.StopTalking();
            _restartTalking = false;
        }
    }

    // The script's changes at lines up to <paramref name="line"/>, in order, each once.
    private void MakeChanges(int line)
    {
        for (; _changesMade < _changes.Count && _changes[_changesMade].Line <= line; ++_changesMade)
        {
            var c = _changes[_changesMade];
            switch (c.Kind)
            {
                case ScreenChangeKind.Fade:
                    Window.FadeTo(c.Value, c.Time, _now);
                    _shownMap = c.Value;
                    break;
                case ScreenChangeKind.AmbientOn or ScreenChangeKind.AmbientOff when c.Value < _ambientOff.Length:
                    SetAmbient(c.Value, c.Kind == ScreenChangeKind.AmbientOff);
                    break;
                case ScreenChangeKind.AmbientStart when c.Value < _ambientOff.Length:
                    StartAmbient(c.Value);
                    break;
                case ScreenChangeKind.TalkingOff or ScreenChangeKind.TalkingOn:
                    SetTalking(c.Kind == ScreenChangeKind.TalkingOn);
                    break;
            }
        }
    }

    /// <summary>A key, as UQM's talk takes it (see the class).</summary>
    public CommKeyResult Press(MenuKey key) => Press(key, out _);

    /// <summary>
    /// A key, as UQM's talk takes it (see the class); <paramref name="paged"/>
    /// what it did to the lines, for watchers to follow (null if nothing).
    /// </summary>
    public CommKeyResult Press(MenuKey key, out TalkPage? paged)
    {
        paged = PageFor(key);
        if (paged is { } p)
        {
            Page(p);
            // Applied here at once; the host's echo of it does nothing (Follow). Refused (an ordinary talk, past
            // the cap, or the replies passed on meanwhile: audit finding F47), no echo comes: another's page in its
            // place is followed.
            if (_pending.Count < TalkView.MostPaging)
                _pending.Add(p);
            return CommKeyResult.Used;
        }
        return _summary is null && !_talking && key is MenuKey.Up or MenuKey.Down or MenuKey.Select
            ? CommKeyResult.Replies : CommKeyResult.Ignored;
    }

    // Whether the lines have been played again once they were over (SelectReplay, whose TalkSegue sets no menu sounds;
    // DoCommunication sets them again only at the replies).
    private bool _replayed;

    /// <summary>
    /// The menu sound of a key the screen has (stage 6c item 7), as it is
    /// before the key does anything: DoCommunication's pair (up and down,
    /// and select) over the summary, and with the lines over at the
    /// <paramref name="closing"/> ones (DoLastReplay), but not once they've
    /// been played again there; none while the lines play (TalkSegue's
    /// NONE). At the replies the session sounds the replies' keys.
    /// </summary>
    public MenuSound? SoundOf(MenuKey key, bool closing) =>
        _talking || closing && _replayed || !closing && _summary is null ? null : MenuPair.Vertical.Of(key);

    /// <summary>
    /// What a key does to the lines now: while they play, Cancel skips and
    /// Left plays them again (UQM's Right, a page on, isn't ported: row
    /// 77); at the replies, Cancel opens the summary and
    /// Left plays the lines again; with the summary open, Select, Cancel
    /// and Right turn its page. Null for none.
    /// </summary>
    public TalkPage? PageFor(MenuKey key)
    {
        if (_summary is not null)
            return key is MenuKey.Select or MenuKey.Cancel or MenuKey.Right ? TalkPage.SummaryTurn : null;
        if (_talking)
            return key switch { MenuKey.Cancel => TalkPage.Skip, MenuKey.Left => TalkPage.Replay, _ => null };
        return key switch
        {
            MenuKey.Cancel => TalkPage.Summary,
            MenuKey.Left when _pages.Count > 0 => TalkPage.Replay,
            _ => null,
        };
    }

    /// <summary>
    /// The lines paged, by this player's key or as the replier paged them
    /// (a watcher following, whose screen may be a moment behind): a skip
    /// with the lines over does nothing; the summary opens over lines
    /// still playing as if they'd been skipped; a turn with no summary open
    /// does nothing.
    /// </summary>
    public void Page(TalkPage page)
    {
        switch (page)
        {
            case TalkPage.Skip when _talking:
                EndLines();
                break;
            case TalkPage.Replay when _pages.Count > 0:
                _summary = null;
                _replayed |= !_talking;
                Play(_now);
                break;
            case TalkPage.Summary:
                if (_talking)
                    EndLines();
                _summary = CommText.Summary(_tiny, _lines);
                _summaryPage = 0;
                break;
            case TalkPage.SummaryTurn when _summary is not null:
                if (++_summaryPage >= _summary.Count)
                {
                    _summary = null;
                    Window.Clear();
                }
                break;
        }
    }

    /// <summary>
    /// The lines a page back, as UQM's Left does (FastReverse_Page,
    /// find_prev_page (cur_sub_chunk)): while they play, the page before
    /// the one showing from its start (the first again from the first);
    /// once they're over (cur_sub_chunk NULL), the last page alone. The
    /// page's callback runs as it starts (DoTrackTag), with no segue of
    /// the script's. Only the out-takes over the credits take it (endgame
    /// item 10); a story talk's Left replays from the first page
    /// (<see cref="TalkPage.Replay"/>, docs/differences.md row 77).
    /// </summary>
    public void Back()
    {
        if (_pages.Count == 0)
            return;
        int page = _pages.Count - 1;
        if (_talking)
        {
            long t = _now - _start, end = 0;
            page = 0;
            while (page < _pages.Count && t >= (end += _pages[page].Ticks))
                ++page;
            page = Math.Max(Math.Min(page, _pages.Count - 1) - 1, 0);
        }
        long start = _pages.Take(page).Sum(p => (long)p.Ticks);
        _summary = null;
        // Mid-lines the alien talks on (FastReverse_Page only moves the
        // stream): no intro again. After them the talking starts as at
        // TalkSegue's start, through the intro (setRunIntroAnim).
        Play(_now, startTalking: !_talking);
        _start = _now - start;
        _shownPage = page - 1;   // so the page's callback runs as it shows
        Update(_now);
    }

    /// <summary>
    /// The lines a page on while they play, as UQM's Right does
    /// (FastForward_Page): the next page from its start (its callback run
    /// as it starts), or their end from the last page (no callback, as a
    /// skip). Only the out-takes over the credits take it (endgame item
    /// 10); a story talk's Right isn't ported (docs/differences.md row 77).
    /// </summary>
    public void Forward()
    {
        if (!_talking)
            return;
        long t = _now - _start, end = 0;
        int page = 0;
        while (page < _pages.Count && t >= (end += _pages[page].Ticks))
            ++page;
        if (page + 1 >= _pages.Count)
            EndLines();
        else
        {
            _start = _now - end;
            Update(_now);
        }
    }

    private string _followKey = "";
    private int _applied;   // the host's pages followed
    private readonly List<TalkPage> _pending = new();   // this screen's own pages, applied, their echo not yet seen

    /// <summary>
    /// The replier's paging of the lines shown (<paramref name="linesKey"/>,
    /// the talk's <see cref="TalkView.LinesKey"/>; call after
    /// <see cref="Show"/>), as the host keeps it: everyone's screen follows
    /// what it hasn't applied yet (decision 7). The replier's own pages
    /// (<see cref="Press(MenuKey, out TalkPage?)"/>) are applied as pressed,
    /// so the host's echo of them does nothing; a page of the host's that
    /// isn't the next of them says they were refused (the host keeps pages
    /// in order: the replies passed on to another meanwhile), and it's
    /// followed (audit finding F47). A screen opened afresh (a player
    /// joining, the replier's screen reopened) or a watcher who has just
    /// become the replier follows all that came before.
    /// </summary>
    public void Follow(string linesKey, IReadOnlyList<TalkPage> paging)
    {
        if (linesKey != _followKey)
        {
            (_followKey, _applied) = (linesKey, 0);
            _pending.Clear();
        }
        for (; _applied < paging.Count; ++_applied)
        {
            if (_pending.Count > 0 && _pending[0] == paging[_applied])
            {
                _pending.RemoveAt(0);   // this screen's own, already applied
                continue;
            }
            _pending.Clear();
            Page(paging[_applied]);
        }
    }

    /// <summary>Whether the lines have played to their end (or been skipped): the slider's button shows the stop icon (TalkSegue).</summary>
    public bool Stopped => TotalTicks == 0 ? _heldStopped : !_talking;

    // The slider as the lines before left it, shown while there are none (the minerals' count-down): only TalkSegue draws it.
    private bool _heldStopped;
    private int _heldOffset;

    /// <summary>GetTrackPosition (sliderSpace): how far the button is along the slider; at its end once the lines are over, until the next ones.</summary>
    public int SliderOffset
    {
        get
        {
            int total = TotalTicks;
            if (total == 0)
                return _heldOffset;
            if (!_talking)
                return _sliderSpace;
            return (int)(_sliderSpace * Math.Clamp(_now - _start, 0, total) / total);
        }
    }

    /// <summary>The text drawn, in the window's pixels, and the texts its <see cref="CommTextDraw.Source"/> numbers name.</summary>
    public sealed record Drawing(List<CommTextDraw> Over, IReadOnlyList<byte[]> OverTexts, UqmFont OverFont,
        List<CommTextDraw> Below, IReadOnlyList<byte[]> BelowTexts, UqmFont BelowFont);

    /// <summary>
    /// What is drawn as text now: over the alien's window, its subtitle
    /// page (in its font, traced) or the summary's page (the tiny font);
    /// below the slider, the reply said while the lines play, then the
    /// replies with <paramref name="cursor"/> lit (-1: none, a watcher's).
    /// </summary>
    public Drawing Draw(int cursor)
    {
        int top = TopFor(cursor);
        List<CommTextDraw> over;
        IReadOnlyList<byte[]> overTexts;
        UqmFont overFont;
        if (_summary is not null)
        {
            over = _summary[_summaryPage];
            overTexts = _lines;
            overFont = _tiny;
        }
        else if (_talking && _shownPage >= 0 && _pages[_shownPage].Page.Length > 0)
        {
            var page = _pages[_shownPage].Page;
            // The speaker's place and colours where the race's lines switch them (CommData's, as the callbacks set them).
            var place = TextPlace;
            over = CommText.Subtitle(_alienFont, page, place.X, place.Y, (TextAlign)_race.TextAlign,
                _race.TextValign, _race.TextWidth, place.Fore, place.Back);
            overTexts = new[] { page };
            overFont = _alienFont;
        }
        else
        {
            over = new List<CommTextDraw>();
            overTexts = Array.Empty<byte[]>();
            overFont = _alienFont;
        }
        List<CommTextDraw> below;
        IReadOnlyList<byte[]> belowTexts;
        if (_talking || _replies.Count == 0)
        {
            below = CommText.FeedbackPhrase(_playerFont, _said);
            belowTexts = new[] { _said };
        }
        else
        {
            below = CommText.Replies(_playerFont, _replies, top, cursor);
            belowTexts = _replies;
        }
        return new Drawing(over, overTexts, overFont, below, belowTexts, _playerFont);
    }

    /// <summary>Where the alien's text goes now: the speaker's (<see cref="CommSpeakers.Text"/>), else the race's description's.</summary>
    public CommTextPlace TextPlace => _speakers?.Text ?? new CommTextPlace(_race.TextBaselineX, _race.TextBaselineY,
        new Rgb(_race.TextFore.R, _race.TextFore.G, _race.TextFore.B), new Rgb(_race.TextBack.R, _race.TextBack.G, _race.TextBack.B));

    /// <summary>
    /// The first reply shown with <paramref name="cursor"/> lit, as
    /// PlayerResponseInput scrolls: a move above the first shown shows
    /// them from the start, and one to a reply that ends past the
    /// window's foot shows them from it.
    /// </summary>
    public int TopFor(int cursor)
    {
        if (cursor < 0 || cursor >= _replies.Count || cursor == _lastCursor)
            return _top;
        _lastCursor = cursor;
        if (cursor < _top)
            _top = 0;
        else if (CommText.ReplyEnd(_playerFont, _replies, _top, cursor) > CommText.Height)
            _top = cursor;
        return _top;
    }

    /// <summary>
    /// The bytes a text drawing call draws (its source's from its offset,
    /// its count of characters; -1 all). The game strings are
    /// FEEDBACK_STRING_BASE's: "(In response to your statement)" and MORE.
    /// </summary>
    public static byte[] TextOf(CommTextDraw d, IReadOnlyList<byte[]> texts, string feedback = "", string more = "")
    {
        byte[] source = d.Source switch
        {
            -1 => Encoding.UTF8.GetBytes(CommText.Bullet),
            -2 => Encoding.UTF8.GetBytes(CommText.MiddleDot + more + CommText.MiddleDot),
            -3 => Encoding.UTF8.GetBytes(feedback),
            var s => texts[s],
        };
        if (d.Source < 0)
            return source;
        int pos = d.Offset;
        if (d.Count >= 0)
            for (int n = 0; n < d.Count && pos < source.Length; ++n)
                UqmFont.NextChar(source, ref pos);
        else
            pos = source.Length;
        return source[d.Offset..pos];
    }
}
