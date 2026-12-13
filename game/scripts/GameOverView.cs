// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The game over (stage 4a item 12, decision 12): UQM, its flagship lost
/// or surrendered to the Ur-Quan (stage 3b-1 item 6), or every race
/// destroyed by the Kohr-Ah (stage 3c item 4, after the Black Ur-Quan's
/// last talk), leaves the game and
/// fades back to its start (starcon.c leaves its loop with
/// <c>CrewEnlisted</c> ~0); here every player's screen fades to black over
/// a second (the Utwig bomb's, stage 3c item 8: white, then black, as
/// RestartMenu's flash), then says the game is over, which of the four ended it
/// (<c>Why</c>) and the key that ends it. The host's game then ends, its
/// save as it was before (nothing is saved once the game is lost), and the
/// guests are let go; each client goes back to its main menu (stage 6a
/// item 5). The victory (the endgame plan's item 6,
/// <see cref="Won"/>) shows here too, after the ending's slides (items 7 and 8,
/// <see cref="EndingView"/>, which fades to black as UQM's Victory does):
/// the words say the war is won and that nothing is saved after it, at
/// once (<see cref="Instant"/>). Since item 10 the credits and the
/// out-takes come after the slides instead (<see cref="CreditsView"/>), and
/// the game ends with them (back at the main menu since stage 6a item 5;
/// before, the program ended): the words come only when the credits can't
/// be played (<see cref="CreditsView.Broken"/>). An ending given up before
/// it starts (<see cref="EndingView.Broken"/>) has the victory's own
/// half-second fade before them instead.
/// </summary>
public partial class GameOverView : Node2D
{
    /// <summary>How long the fade to black takes, in seconds.</summary>
    public const double FadeSeconds = 1.0;

    public const string Title = "GAME OVER", Lost = "The flagship was lost.", Surrendered = "The flagship surrendered.",
        KilledAll = "The Kohr-Ah have destroyed every race.", Bomb = "The flagship set off the Utwig bomb.", Again = "The host's save is kept as it was: the loss isn't saved.",
        KeyLine = "Press Enter or Esc to leave.";

    /// <summary>The victory's words (the endgame plan's item 6), when the credits and the out-takes (item 10) can't be played.</summary>
    public const string VictoryTitle = "VICTORY", VictoryWhy = Crateris.Core.Session.BattleNotice.VictoryText,
        VictoryAgain = "Nothing is saved after the victory: the host's save is the last one before it.";

    /// <summary>The victory's fade to black, in seconds: Victory's FadeAllToBlack over ONE_SECOND / 2 (fmv.c).</summary>
    public const double VictoryFadeSeconds = 0.5;

    private double _shown = -1;

    /// <summary>Why the game is over: the flagship lost, its surrender, or the Kohr-Ah's victory (PlayerSession.Loss).</summary>
    public string Why { get; set; } = Lost;

    /// <summary>
    /// Whether the game over is the Utwig bomb's (stage 3c item 8): the
    /// screen goes white and then black as RestartMenu has it
    /// (<see cref="DeviceFlashes.Bomb"/>) before the words, not the second's fade.
    /// </summary>
    public bool BombFlash { get; set; }

    /// <summary>Whether the game over is the victory (PlayerSession.Won): its title, words and half-second fade.</summary>
    public bool Won { get; set; }

    /// <summary>Whether the words come at once, the screen already black (after the victory's ending, item 7).</summary>
    public bool Instant { get; set; }

    // The fade to black's length: the victory's half second, or the game over's second.
    private double Fade => Won ? VictoryFadeSeconds : FadeSeconds;

    /// <summary>The window's size, which the fade covers (as it is now: audit finding F38).</summary>
    public Vector2 Size => GetViewportRect().Size;

    public override void _Ready() => GetViewport().SizeChanged += QueueRedraw;

    /// <summary>Whether the fade is over and the words are up: a key now ends the game.</summary>
    public bool Shown => _shown >= (BombFlash ? DeviceFlashes.BombSeconds : Fade);

    /// <summary>Shown (the game is over) or not, as time passes.</summary>
    public void Follow(bool over, double seconds)
    {
        Visible = over;
        if (!over)
        {
            _shown = -1;
            return;
        }
        bool wasReady = Shown;
        _shown = _shown < 0 ? (Instant ? Fade : 0) : _shown + seconds;
        if (!Shown || !wasReady)
            QueueRedraw();
    }

    public override void _Draw()
    {
        if (BombFlash)
        {
            var (white, black, _) = DeviceFlashes.Bomb(_shown);
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(1, 1, 1, (float)white));
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, (float)black));
        }
        else
        {
            float fade = (float)System.Math.Clamp(_shown / Fade, 0, 1);
            DrawRect(new Rect2(Vector2.Zero, Size), new Color(0, 0, 0, fade));
        }
        if (!Shown)
            return;
        var font = ThemeDB.FallbackFont;
        float y = Size.Y / 2 - 60;
        DrawString(font, new Vector2(0, y), Won ? VictoryTitle : Title, HorizontalAlignment.Center, Size.X, 48, Won ? Colors.Gold : Colors.Red);
        DrawString(font, new Vector2(0, y + 50), Won ? VictoryWhy : Why, HorizontalAlignment.Center, Size.X, 20, Colors.White);
        DrawString(font, new Vector2(0, y + 80), Won ? VictoryAgain : Again, HorizontalAlignment.Center, Size.X, 16, Colors.Gray);
        DrawString(font, new Vector2(0, y + 120), KeyLine, HorizontalAlignment.Center, Size.X, 16, Colors.Gray);
    }
}
