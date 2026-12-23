// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c,
// src/uqm/util.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Presentation;

/// <summary>
/// Super Melee's screen (stage 6d item 7): the setup screen
/// (<see cref="MeleeSetupDrawing"/>), the picks and the game over
/// (<see cref="MeleePickDrawing"/>) and the battle between them
/// (<see cref="BattleScreen"/>, everyone's view the battle's own camera, the
/// top side's ship in the upper slot), painted turn by turn on one screen, as
/// UQM draws all of them, each over what the last left. "Really Quit?" over
/// the setup screen and the pause's picture (PauseGame) are its own.
/// How black it is over that is the melee's (<see cref="MeleeSession.Black"/>).
/// </summary>
public sealed class MeleeScreen
{
    /// <summary>ActivityFrame, whose first frame says the game is paused.</summary>
    public const string PauseSheet = "graphics.activity";

    private readonly MeleeSession _melee;
    private readonly Func<UqmCanvas> _canvas;
    private readonly ShipDescriptions _ships;
    private readonly GameStrings _strings;
    private readonly BattleLooks _looks;
    private readonly MeleeSetupDrawing _setup;
    private readonly UqmCanvas _over;   // "Really Quit?" and the pause
    private MeleePickDrawing? _pick;
    private BattleScreen? _battle;
    private BattleSnapshot? _shown;     // the battle's frame last drawn
    private (URect Kept, bool Yes)? _quit;
    private URect? _pause;

    /// <param name="melee">The melee, before its first turn.</param>
    /// <param name="canvas">Makes a canvas over the content's sheets and fonts (starcon, tiny, micro).</param>
    /// <param name="raster">What it's painted on.</param>
    /// <param name="ships">The ships.</param>
    /// <param name="strings">The game's strings.</param>
    /// <param name="font">A font by its name.</param>
    /// <param name="raceString">A ship's race's string by its index.</param>
    public MeleeScreen(MeleeSession melee, Func<UqmCanvas> canvas, ScreenRaster raster, ShipDescriptions ships, GameStrings strings,
        Func<string, UqmFont> font, Func<ShipDescription, int, string> raceString)
    {
        (_melee, _canvas, _ships, _strings) = (melee, canvas, ships, strings);
        Raster = raster;
        _looks = new BattleLooks(ships, strings, raceString);
        _setup = new MeleeSetupDrawing(canvas(), melee.Setup, ships, i => strings[i], font, raceString);
        _over = canvas();
        melee.BattleStarted += BattleStarted;
        melee.Turned += Turned;
    }

    /// <summary>The screen as it stands.</summary>
    public ScreenRaster Raster { get; }

    /// <summary>Counts what's been painted: another number, another picture.</summary>
    public int Painted { get; private set; }

    /// <summary>The battle's camera, for where its sounds are (<see cref="BattleView.SoundPlace(SoundCue, int, int)"/>).</summary>
    public (int X, int Y)? SoundPlace(SoundCue cue) =>
        _shown is { } b && b.Id == cue.Battle ? _battle!.View.SoundPlace(cue, b.Width, b.Height) : null;

    /// <summary>Where an element of the battle is on the screen now, by its number; null if it isn't in it.</summary>
    public (int X, int Y)? ElementPlace(int id)
    {
        if (_shown is { } b && id != 0)
        {
            foreach (var e in b.Elements)
                if (e.Id == id)
                    return _battle!.View.ElementPlace(e, b.Width, b.Height);
        }
        return null;
    }

    private void BattleStarted()
    {
        _pick = new MeleePickDrawing(_canvas(), _melee.Pick!, _ships, i => _strings[i]);
        _battle = new BattleScreen(_canvas(), _looks.StatusShip, minimap: false);
        _shown = null;
    }

    private void Turned()
    {
        FollowPause();   // the picture's gone before anything is drawn again
        Paint(_setup.Drawn);
        if (_pick is not null)
            Paint(_pick.Drawn);   // before the frame it let through
        if (_melee.Shown is { } b && !ReferenceEquals(b, _shown))
        {
            var space = _battle!.Frame(b, MeleeBattleView.Viewer, BattleSpace.SizeOf);
            _shown = b;
            if (space is not null)
                Paint(space);
            Paint(_battle.Status);
        }
        SetupQuit();
    }

    // DoConfirmExit's box over the setup screen (in a battle it's the picks').
    private void SetupQuit()
    {
        bool? yes = _melee.Phase == MeleePhase.Setup ? _melee.Quit?.Yes : null;
        if (yes == _quit?.Yes)
            return;
        var old = _over.SetContext(_over.Screen);
        if (yes is bool lit)
        {
            _quit = (_quit?.Kept ?? _over.SaveRect(QuitConfirmDrawing.Kept), lit);
            QuitConfirmDrawing.Draw(_over, i => _strings[i], lit);
        }
        else
        {
            _over.Restore(_quit!.Value.Kept);
            _quit = null;
        }
        _over.SetContext(old);
        Paint(_over.Drawn);
    }

    /// <summary>The pause's picture put up in the middle of the screen, or taken away, as the melee is paused or goes on: called after either, and each frame.</summary>
    public void FollowPause()
    {
        if (_melee.Paused == _pause is not null)
            return;
        var old = _over.SetContext(_over.Screen);
        if (_melee.Paused)
        {
            var r = _over.FrameRect(PauseSheet, 0);
            r = new URect((UqmCanvas.ScreenWidth - r.W) >> 1, (UqmCanvas.ScreenHeight - r.H) >> 1, r.W, r.H);
            _pause = _over.SaveRect(r);
            _over.Stamp(PauseSheet, 0, r.X, r.Y);
        }
        else
        {
            _over.Restore(_pause!.Value);
            _pause = null;
        }
        _over.SetContext(old);
        Paint(_over.Drawn);
    }

    private void Paint(List<UqmDraw> drawn)
    {
        if (drawn.Count == 0)
            return;
        Raster.Paint(drawn);
        drawn.Clear();
        ++Painted;
    }
}
