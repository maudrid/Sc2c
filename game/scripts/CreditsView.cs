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
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Story;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The credits and the out-takes (the endgame plan's item 10), after the
/// victory's slides on every player's screen: UQM's <c>Credits (TRUE)</c>
/// (<see cref="Credits"/>, on the client's clock in UQM's ticks), the
/// background with credits.txt's lines scrolling over it in their fonts
/// and columns (<see cref="CreditsScreen"/>), and the fifteen out-takes
/// over the credits, each race's talk run on this client against a blank
/// story and thrown away after (<see cref="OutTakes.Run"/>), its window at
/// the top of the screen with its subtitles and without the flagship's
/// frame or the slider (<see cref="CommScreen"/>). The menu keys reach it
/// (Esc skips an out-take's lines, Left goes a page back, playing the
/// last page again once they're over, Right a page on, ending them from
/// the last; Up and Down
/// change the credits' speed once the out-takes are over; Enter or Esc
/// ends them once they've run through). A headless client runs it too
/// (its log says each out-take and the credits' end) but draws nothing.
/// Credits that can't be played (the content failing to load, or a talk
/// throwing) are given up and logged (<see cref="Broken"/>): the
/// victory's words come instead.
/// </summary>
public partial class CreditsView : Node2D
{
    private ContentPackage? _content;
    private AnimationSheets? _sheets;
    private ConversationScripts? _scripts;
    private TalkLibrary? _talks;
    private StoryRules? _rules;
    private Credits? _credits;
    private OutTakePlayer? _outTakes;
    private CreditsScreen? _screen;
    private ImageTexture? _texture, _window;
    private readonly Dictionary<int, AlienWindow> _windows = new();
    private readonly Dictionary<string, UqmFont> _fonts = new();
    private UqmFont? _player, _tiny;
    private CommScreen? _comm;
    private bool _commOver;
    private long _start;
    private int _events, _eventsLogged;
    private bool _runThroughLogged;
    private uint _seed = (uint)System.Environment.TickCount;

    public CreditsView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>Whether to draw (not on a headless client).</summary>
    public bool Drawing { get; set; } = true;

    /// <summary>
    /// The client's voice clips, or null with no speech: the out-takes have
    /// none, but the voice add-on's timestamps for them turn their pages.
    /// </summary>
    public IVoiceClips? Voices { get; set; }

    /// <summary>Each out-take and the credits' end, for the client's log.</summary>
    public Action<string>? Log { get; set; }

    /// <summary>
    /// Each call the credits make, as they're made (stage 6c item 6: the
    /// music's, <see cref="Crateris.Core.Audio.MusicDirector.CreditsCall"/>):
    /// its time on the game's clock of UQM's ticks (840 a second, from
    /// <c>Time.GetTicksMsec</c>, the credits' own speed taken out), its name
    /// and its first argument if a string.
    /// </summary>
    public Action<long, string, string?>? Called { get; set; }

    /// <summary>The song of an out-take by its conversation (its talk's, comm.c's), null if none is running by that name.</summary>
    public string? OutTakeSong(string conversation)
    {
        if (_outTakes is null)
            return null;
        foreach (var o in _outTakes.List)
            if (o.Conversation == conversation)
                return o.View.Song;
        return null;
    }

    public void UseContent(ContentPackage content, AnimationSheets sheets, ConversationScripts scripts, TalkLibrary talks,
        StoryRules? rules)
    {
        _content = content;
        _sheets = sheets;
        _scripts = scripts;
        _talks = talks;
        _rules = rules;
    }

    /// <summary>Whether the credits have started (or been given up).</summary>
    public bool Started => _credits != null || Broken;

    /// <summary>Whether Credits has returned: the game ends, back at the main menu (stage 6a item 5), or the menu's idle credits end.</summary>
    public bool Done => _credits?.Done == true && !Broken;

    /// <summary>Whether the credits were given up (they couldn't be played): the victory's words come instead.</summary>
    public bool Broken { get; private set; }

    /// <summary>How many times as fast as real time the credits' clock runs: 1, or --credits-speed's (testing).</summary>
    public int Speed { get; set; } = 1;

    /// <summary>The client's clock, in UQM's ticks (ONE_SECOND 840), <see cref="Speed"/> times as fast.</summary>
    private long Clock => (long)(Time.GetTicksMsec() * (ulong)Credits.OneSecond / 1000) * Speed;

    private long Now => Clock - _start;

    /// <summary>
    /// Starts the credits: with the out-takes, as RestartMenu runs them
    /// after the victory (<c>Credits (TRUE)</c>), or without, as the main
    /// menu's idle timeout runs them (<c>Credits (FALSE)</c>, stage 6a item 5:
    /// Enter or Esc ends them at once, or they end 5 s after running through).
    /// </summary>
    public void Start(bool withOutTakes = true)
    {
        if (_credits != null || Broken)
            return;
        if (_content == null || _sheets == null || _scripts == null || _talks == null || _rules == null)
        {
            GiveUp("no content");
            return;
        }
        try
        {
            var maps = new ColorMaps();
            maps.Set(BinaryTable.Load(_content, "colortable.main")[0]);
            var background = SpriteSheet.Load(_sheets, CreditsContent.BackgroundResource).Render(0, maps);
            var content = CreditsContent.Load(_content, background);
            if (withOutTakes)
            {
                var list = Enumerable.Range(0, OutTakes.Count).Select(i => OutTakes.Run(_talks, _rules, i)).ToList();
                _outTakes = new OutTakePlayer(list, i => Window(i).Height, Voices);
            }
            if (Drawing)
            {
                _screen = new CreditsScreen(background);
                _player = UqmFont.Load(_content, "font.player");
                _tiny = UqmFont.Load(_content, "font.tiny");
            }
            _credits = new Credits(content, _outTakes);
            _start = Clock;
            Visible = Drawing;
            Log?.Invoke(withOutTakes ? "Credits: begin" : "Credits: begin (the main menu's, without the out-takes)");
        }
        catch (Exception e)
        {
            GiveUp(e.Message);
        }
    }

    /// <summary>
    /// Back to before they started (a game ended, or the main menu's run
    /// over: stage 6a item 5), so they can be started again.
    /// </summary>
    public void Reset()
    {
        _credits = null;
        _outTakes = null;
        _screen = null;
        _comm = null;
        _commOver = false;
        _texture = _window = null;
        _windows.Clear();
        _events = _eventsLogged = 0;
        _runThroughLogged = false;
        Broken = false;
        Visible = false;
    }

    // Out-take i's race's window (its picture, its animations), made when first asked for.
    private AlienWindow Window(int index)
    {
        if (!_windows.TryGetValue(index, out var w))
        {
            var race = _scripts![_outTakes!.List[index].Script].Description;
            _windows[index] = w = new AlienWindow(_sheets!, _content!, race, _seed++, Clock);
        }
        return w;
    }

    private UqmFont Font(string id)
    {
        if (!_fonts.TryGetValue(id, out var f))
            _fonts[id] = f = UqmFont.Load(_content!, id);
        return f;
    }

    // As EndingView does with what it can't play: logged, and not tried again.
    private void GiveUp(string why)
    {
        GD.PrintErr($"The credits couldn't be played: {why}");
        Log?.Invoke($"Credits: given up ({why})");
        Broken = true;
        Visible = false;
    }

    /// <summary>A menu key, now.</summary>
    public void Press(CreditsKey key)
    {
        if (!Broken)
            _credits?.Press(key, Now);
    }

    /// <summary>Runs the credits up to now (each physics frame); credits that throw are given up.</summary>
    public void Follow()
    {
        if (_credits is not { } credits || Broken)
            return;
        try
        {
            Follow(credits);
        }
        catch (Exception e)
        {
            GiveUp(e.Message);
        }
    }

    private void Follow(Credits credits)
    {
        credits.Advance(Now);
        foreach (var c in credits.Calls)
        {
            Called?.Invoke((_start + c.Time) / Math.Max(1, Speed), c.Name, c.Args.Length > 0 ? c.Args[0] as string : null);
            if (c.Name == "playmusic" && _outTakes is not null)
                Log?.Invoke("Credits: the out-takes are over");
            else if (c.Name == "over")
                Log?.Invoke("Credits: over");
        }
        // Read: let go (the run-through credits wait for a key as long as the player likes, a record or two a
        // second: audit finding F57). Only the golden tests keep them all.
        credits.Calls.Clear();
        for (; _outTakes is not null && _eventsLogged < _outTakes.Events.Count; ++_eventsLogged)
        {
            var e = _outTakes.Events[_eventsLogged];
            if (e.Kind is "begin" or "skip" or "replay" or "forward")
                Log?.Invoke($"Credits: out-take {_outTakes.List[e.Index].Script}{(e.Kind == "begin" ? "" : $" ({e.Kind})")}");
        }
        if (credits.RunThrough && !_runThroughLogged)
        {
            _runThroughLogged = true;
            Log?.Invoke("Credits: run through");
        }
        if (!Drawing)
            return;
        // The out-takes' window: each talk's screen as the credits' loops played it (none in the main menu's).
        var events = _outTakes?.Events ?? new();
        for (; _events < events.Count; ++_events)
        {
            var e = events[_events];
            var o = _outTakes!.List[e.Index];
            long at = _start + e.Time;
            switch (e.Kind)
            {
                case "begin":
                    var race = _scripts![o.Script].Description;
                    _comm = new CommScreen(Window(e.Index), race, Font(race.Font), _player!, _tiny!, 0,
                        CommSpeakers.For(o.Script), o.View.Screen, Voices);
                    _commOver = false;
                    _window = null;
                    break;
                case "lines":
                    _comm?.Show(o.View.Lines, "", Array.Empty<string>(), 0, at, o.View.Speakers, o.View.Screen, o.View.Parts);
                    break;
                case "skip":
                    _comm?.Update(at);
                    _comm?.Page(TalkPage.Skip);
                    break;
                case "replay":
                    _comm?.Update(at);
                    _comm?.Page(TalkPage.Back);
                    break;
                case "forward":
                    _comm?.Update(at);
                    _comm?.Page(TalkPage.Forward);
                    break;
                case "end":
                    _commOver = true;   // its last picture stays in the window till the next
                    break;
            }
        }
        if (_comm != null && !_commOver && (_comm.Update(Clock) || _window == null))
        {
            var w = _comm.Window;
            using var image = Image.CreateFromData(AlienWindow.Width, w.Height, false, Image.Format.Rgba8, w.Pixels);
            if (_window == null)
                _window = ImageTexture.CreateFromImage(image);
            else
                _window.Update(image);
        }
        if (_screen!.Show(credits.Shown))
        {
            using var image = Image.CreateFromData(Credits.Width, Credits.Height, false, Image.Format.Rgba8, _screen.Rgba);
            if (_texture == null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
        }
        // Kept up once they're over (faded to black), so the frame before the main menu shows black, not the
        // game under them.
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_credits is not { } credits || Broken)
            return;
        var size = GetViewportRect().Size;
        // The 320 by 240 screen as large as the window lets it be, whole pixels, in the middle, black around.
        float px = Mathf.Max(1, Mathf.Floor(Mathf.Min(size.X / Credits.Width, size.Y / Credits.Height)));
        var at = ((size - new Vector2(Credits.Width, Credits.Height) * px) / 2).Floor();
        DrawRect(new Rect2(Vector2.Zero, size), Colors.Black);
        if (!credits.BackgroundShown || _texture == null)
            return;
        DrawSetTransform(at, 0, new Vector2(px, px));
        // The out-take's window under the credits' picture, showing through its hole, with its subtitles.
        if (credits.Shown.Hole is { } hole && _comm != null && _window != null)
        {
            var origin = new Vector2(hole.X, hole.Y);
            DrawTextureRect(_window, new Rect2(origin, new Vector2(AlienWindow.Width, _comm.Window.Height)), false);
            var drawn = _comm.Draw(-1);
            DrawTexts(drawn.Over, drawn.OverTexts, drawn.OverFont, origin);
        }
        DrawTextureRect(_texture, new Rect2(Vector2.Zero, new Vector2(Credits.Width, Credits.Height)), false);
        // The fades: in from black as it starts, out to black as it ends.
        int amount = credits.FadeAmount(Now);
        if (amount < 255)
            DrawRect(new Rect2(Vector2.Zero, new Vector2(Credits.Width, Credits.Height)), new Color(0, 0, 0, 1 - amount / 255f));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }

    private void Text(UqmFont font, byte[] text, CommTextDraw d, int dx, int dy, Crateris.Core.Systems.Rgb color, Vector2 origin)
    {
        var layout = font.Layout(text, d.X + dx, d.Y + dy, d.Align);
        UqmText.Draw(this, new DrawnText(font, layout, color), origin, 1);
    }

    // The subtitles as CommView draws them (the out-takes have no replies, slider or summary).
    private void DrawTexts(List<CommTextDraw> draws, IReadOnlyList<byte[]> texts, UqmFont font, Vector2 origin)
    {
        foreach (var d in draws)
        {
            switch (d.Kind)
            {
                case CommTextKind.Rectangle:
                    DrawRect(new Rect2(origin + new Vector2(d.X, d.Y), new Vector2(d.Count, d.Offset)), UqmText.ToColor(d.Color));
                    break;
                case CommTextKind.Stamp:
                    break;
                default:
                    var text = CommScreen.TextOf(d, texts);
                    if (d.Kind == CommTextKind.Traced)
                    {
                        Text(font, text, d, -1, 0, d.Trace, origin);
                        Text(font, text, d, 1, 0, d.Trace, origin);
                        Text(font, text, d, 0, -1, d.Trace, origin);
                        Text(font, text, d, 0, 1, d.Trace, origin);
                    }
                    Text(font, text, d, 0, 0, d.Color, origin);
                    break;
            }
        }
    }

    /// <summary>
    /// The report's account of the credits: whether they're over and
    /// whether they were given up, their clock and speed, whether the
    /// out-takes are over and the credits have run through, and each
    /// out-take's events (begin, lines, skip, replay, forward, end) with their
    /// ticks; null before they start (or are given up).
    /// </summary>
    public object? Report() => _credits == null && !Broken ? null : new
    {
        over = Done,
        broken = Broken,
        ticks = _credits?.Now ?? 0,
        rate = _credits?.Rate ?? 0,
        outtakes_over = _credits?.OutTakesOver ?? false,
        run_through = _credits?.RunThrough ?? false,
        outtakes = (_outTakes?.Events ?? new()).Select(e => $"{e.Time} {e.Kind} {_outTakes!.List[e.Index].Script}").ToList(),
    };
}
