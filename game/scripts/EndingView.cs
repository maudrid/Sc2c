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
using Crateris.Core.Content;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The victory's ending (the endgame plan's items 7 and 8): UQM's
/// Victory, its fade to black and slides.ending's pictures and words
/// (<see cref="SlidePresentation"/>, drawn by <see cref="SlideScreen"/>,
/// the words fading in and out over their transitions), with the host's
/// flagship as the victory sent it, on every player's screen; then the
/// credits and the out-takes (item 10, <see cref="CreditsView"/>), or the
/// victory's words (<see cref="GameOverView"/>) if those can't be played. The player runs on the
/// client's clock in UQM's ticks, so its waits, fades and transitions take
/// UQM's time; the menu keys reach it (Esc ends the sequence playing,
/// Enter, Alt and Right skip a WAIT). A headless client runs it too (its
/// log says each sequence's start and end and the words each puts up) but
/// draws nothing. An ending that can't be played (a picture or ANI file that won't load, or
/// no flagship to draw) is given up, logged, and the credits come at
/// once, in the same frame, whenever it's given up (before Victory's fade,
/// as it starts, too: no fade then) (<see cref="Broken"/>); before item
/// 10 the victory's words came.
/// The intro (the endgame plan's item 9) is a second one of these
/// (<see cref="StartIntro"/>, <see cref="Label"/> "Intro"): fmv.c's
/// Introduction, slides.intro and its fade after, with no flagship; one
/// that can't be played is given up as the ending is, and counts as over.
/// </summary>
public partial class EndingView : Node2D
{
    private ContentPackage? _content;
    private AnimationSheets? _sheets;
    private SlidePresentation? _player;
    private SlideScreen? _screen;
    private ImageTexture? _texture;
    private long _start;
    private int _logged, _words;
    private bool _begun;

    public EndingView() => TextureFilter = TextureFilterEnum.Nearest;

    /// <summary>Whether to draw (not on a headless client).</summary>
    public bool Drawing { get; set; } = true;

    /// <summary>Each show's start and end, and the ending's, for the client's log.</summary>
    public Action<string>? Log { get; set; }

    /// <summary>
    /// Each call the slide show makes, as it's made (stage 6c item 6: the
    /// music's, <see cref="Crateris.Core.Audio.MusicDirector.Slide"/>): its
    /// time on the game's clock of UQM's ticks (840 a second, from
    /// <c>Time.GetTicksMsec</c>), its name and its first argument if a string.
    /// </summary>
    public Action<long, string, string?>? Called { get; set; }

    /// <summary>What the log and the errors call it: "Ending", or "Intro" for the intro (the endgame plan's item 9).</summary>
    public string Label { get; init; } = "Ending";

    public void UseContent(ContentPackage content, AnimationSheets sheets)
    {
        _content = content;
        _sheets = sheets;
    }

    /// <summary>Whether the ending has started.</summary>
    public bool Started => _player != null || _report != null;

    /// <summary>Whether it has played to its end (Victory, or Introduction, returned), or can't play (no content, or <see cref="Broken"/>).</summary>
    public bool Over => Broken || _report is { Over: true } || (_player?.Done ?? _content == null);

    /// <summary>
    /// Whether the ending was given up: the slide show threw (a bad PNG or
    /// ANI file in the content), or the victory came without the host's
    /// flagship. It isn't tried again; the credits come instead (item 10).
    /// </summary>
    public bool Broken { get; private set; }

    /// <summary>The client's clock, in UQM's ticks (ONE_SECOND 840).</summary>
    private static long Clock => (long)(Time.GetTicksMsec() * (ulong)SlidePresentation.OneSecond / 1000);

    private long Now => Clock - _start;

    /// <summary>
    /// Starts Victory with the flagship the victory was sent with; without
    /// one (the victory's notice always carries it) the ending is given up.
    /// </summary>
    public void Start(ModulesState? flagship)
    {
        if (_content == null || _sheets == null || Started || Broken)
            return;
        if (flagship == null)
        {
            GiveUp("the victory came without the host's flagship");
            return;
        }
        try
        {
            var slides = new SlideContent(_content, _sheets, flagship);
            _player = new SlidePresentation(slides, slides.EndingFile);
            _screen = Drawing ? new SlideScreen(slides.AniFrame) : null;
            _start = Clock;
            Visible = Drawing;
        }
        catch (Exception e)
        {
            GiveUp(e.Message);
        }
    }

    /// <summary>
    /// Starts the intro (the endgame plan's item 9): Introduction with
    /// slides.intro, drawing no flagship. One that can't start is given up
    /// (<see cref="Over"/>), as the ending is.
    /// </summary>
    public void StartIntro()
    {
        if (_content == null || _sheets == null || Started || Broken)
            return;
        try
        {
            var slides = new SlideContent(_content, _sheets, null);
            _player = SlidePresentation.Introduction(slides, slides.IntroFile);
            _screen = Drawing ? new SlideScreen(slides.AniFrame) : null;
            _start = Clock;
            _begun = true;   // no fade before its first show
            Visible = Drawing;
        }
        catch (Exception e)
        {
            GiveUp(e.Message);
        }
    }

    /// <summary>Stops it where it is, unseen (the game's end taking over the intro's screen).</summary>
    public void Stop()
    {
        Visible = false;
        _screen = null;
        Release(over: false);
    }

    /// <summary>
    /// Stops it and forgets it, its report too, so it can start again (the
    /// host's load in the session, stage 6a item 4: a guest new to the
    /// loaded game is shown the intro again). One given up stays given up.
    /// </summary>
    public void Reset()
    {
        Stop();
        _report = null;
        _logged = _words = 0;
        _begun = false;
    }

    // What the report says of a show let go: kept, and nothing else of it.
    private sealed record Finished(bool Over, long Ticks, List<string> Shows, List<string> Words);

    private Finished? _report;

    // The show let go once it's over or stopped (audit finding F57): its slides' frames, screen and texture aren't
    // held for the rest of the game (the intro's view lives as long as the game); only its report is kept.
    private void Release(bool over)
    {
        if (_player is not { } player)
            return;
        _report = new Finished(over, player.Now, Shows(player), WordsOf(player));
        _player = null;
        _screen = null;
        _texture?.Dispose();
        _texture = null;
    }

    private static List<string> Shows(SlidePresentation player) =>
        player.Calls.Where(c => c.Name is "begin" or "end").Select(c => $"{c.Time} {c.Name} {string.Join(' ', c.Args)}").ToList();

    private static List<string> WordsOf(SlidePresentation player) => player.Words.Select(w => $"{w.Time} {w.Text}").ToList();

    // As RescueView and DevicesView do with what they can't draw: logged, and not tried again.
    private void GiveUp(string why)
    {
        GD.PrintErr($"The {Label.ToLowerInvariant()} couldn't be played: {why}");
        Log?.Invoke($"{Label}: given up ({why})");
        Broken = true;
        Visible = false;
    }

    /// <summary>A menu key, now.</summary>
    public void Press(SlideKey key)
    {
        if (!Broken)
            _player?.Press(key, Now);
    }

    /// <summary>Runs the ending up to now (each physics frame); one that throws is given up.</summary>
    public void Follow()
    {
        if (_player is not { } player || Broken)
            return;
        try
        {
            Follow(player);
        }
        catch (Exception e)
        {
            GiveUp(e.Message);
        }
    }

    private void Follow(SlidePresentation player)
    {
        player.Advance(Now);
        for (; _logged < player.Calls.Count; ++_logged)
        {
            var c = player.Calls[_logged];
            Called?.Invoke(_start + c.Time, c.Name, c.Args.Length > 0 ? c.Args[0] as string : null);
            if (c.Name == "begin")
            {
                _begun = true;
                Log?.Invoke($"{Label}: {c.Args[0]} begins");
            }
            else if (c.Name == "end")
                Log?.Invoke($"{Label}: {c.Args[0]} ends{((string)c.Args[1] == "cancel" ? " (cancelled)" : "")}");
            else if (c.Name == "over")
                Log?.Invoke($"{Label}: over");
        }
        for (; _words < player.Words.Count; ++_words)
            Log?.Invoke($"{Label}: \"{player.Words[_words].Text}\"");
        if (_screen != null)
        {
            _screen.Follow(player.Calls);
            Visible = !player.Done;
            QueueRedraw();
        }
        if (player.Done)
            Release(over: true);
    }

    public override void _Draw()
    {
        if (_screen == null || _player == null || Broken)
            return;
        var size = GetViewportRect().Size;
        int amount = _screen.FadeAmount(Now);
        if (!_begun)
        {
            // Victory's fade to black over the game, before the first slide.
            DrawRect(new Rect2(Vector2.Zero, size), new Color(0, 0, 0, 1 - amount / 255f));
            return;
        }
        if (_screen.Changed || _texture == null)
        {
            using var image = Image.CreateFromData(ScreenRaster.Width, ScreenRaster.Height, false, Image.Format.Rgba8, _screen.Displayed);
            if (_texture == null)
                _texture = ImageTexture.CreateFromImage(image);
            else
                _texture.Update(image);
            _screen.Changed = false;
        }
        // The 320 by 240 screen as large as the window lets it be, whole pixels, in the middle, black around.
        float px = Mathf.Max(1, Mathf.Floor(Mathf.Min(size.X / ScreenRaster.Width, size.Y / ScreenRaster.Height)));
        var drawn = new Vector2(ScreenRaster.Width, ScreenRaster.Height) * px;
        var at = ((size - drawn) / 2).Floor();
        DrawRect(new Rect2(Vector2.Zero, size), Colors.Black);
        DrawTextureRect(_texture, new Rect2(at, drawn), false);
        // The fade: black over it below 255, white above.
        if (amount < SlideScreen.Normal)
            DrawRect(new Rect2(at, drawn), new Color(0, 0, 0, (SlideScreen.Normal - amount) / 255f));
        else if (amount > SlideScreen.Normal)
            DrawRect(new Rect2(at, drawn), new Color(1, 1, 1, (amount - SlideScreen.Normal) / 255f));
    }

    /// <summary>
    /// The report's account of the ending: whether it's over and whether it
    /// was given up, its clock, each show's start and end as logged, and
    /// the words put up (each TFI's lines and TEXT's, with their ticks);
    /// null before it starts (or is given up).
    /// </summary>
    public object? Report() => _player == null && _report == null && !Broken ? null : new
    {
        over = Over,
        broken = Broken,
        ticks = _player?.Now ?? _report?.Ticks ?? 0,
        shows = _player is { } p ? Shows(p) : _report?.Shows ?? new List<string>(),
        words = _player is { } q ? WordsOf(q) : _report?.Words ?? new List<string>(),
    };
}
