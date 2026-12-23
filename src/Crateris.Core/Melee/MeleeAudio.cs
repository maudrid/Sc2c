// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/battle.c,
// src/uqm/supermelee/melee.c), Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Audio;
using Crateris.Core.Session;

namespace Crateris.Core.Melee;

/// <summary>
/// A melee's sound on this computer (stage 6d item 7): what it hears of each
/// turn (<see cref="MeleeSession.Heard"/>) played as the turn ends, so the waits
/// for a sound's end (<see cref="MeleeSession.SoundPlaying"/>) find it playing,
/// and its music (<see cref="MeleeSession.MusicScene"/>) followed each frame of
/// the screen. A battle given up, or Super Melee left at a game over, is cut
/// short, its ditty with it (Battle's StopDitty and StopSound).
/// </summary>
public sealed class MeleeAudio
{
    private readonly MeleeSession _melee;
    private readonly ClientAudio? _audio;
    private readonly Func<long> _now;
    private readonly SoundCueTally _tally;
    private int _over;

    /// <param name="melee">The melee, before its first turn.</param>
    /// <param name="audio">The client's sound (none: only counted).</param>
    /// <param name="now">Its clock.</param>
    /// <param name="tally">What's heard is counted here.</param>
    public MeleeAudio(MeleeSession melee, ClientAudio? audio, Func<long> now, SoundCueTally tally)
    {
        (_melee, _audio, _now, _tally) = (melee, audio, now, tally);
        melee.SoundPlaying = Playing;
        melee.Turned += Turned;
    }

    /// <summary>Where a battle's sound is on the screen, for positional effects: null for one straight ahead.</summary>
    public Func<SoundCue, (int X, int Y)?>? SoundPlace { get; set; }

    /// <summary>Where an element of the battle is now, by its number: null if it's gone.</summary>
    public Func<int, (int X, int Y)?>? ElementPlace { get; set; }

    /// <summary>Whether an effect plays: any (<paramref name="all"/>), or on the menus' channel.</summary>
    public bool Playing(bool all) => _audio is { } a
        && (a.Channels.Playing(EffectChannels.MenuChannel, _now())
            || all && Enumerable.Range(0, EffectChannels.Count).Any(c => a.Channels.Playing(c, _now())));

    private void Turned()
    {
        var cues = _melee.Heard.Take();
        _tally.Count(cues);
        if (_audio is null)
            return;
        long now = _now();
        foreach (var cue in cues)
            _audio.Hear(now, cue, _audio.Positional && cue.Kind == SoundCueKind.Sound ? SoundPlace?.Invoke(cue) : null);
        if (_melee.BattlesOver == _over)
            return;
        _over = _melee.BattlesOver;
        if (_melee.Results[^1].Outcome != MeleePickOutcome.Finished)
            _audio.NewGame(now);
    }

    /// <summary>A frame of the screen: the music, and the placed effects moved with their elements.</summary>
    public void Frame() => _audio?.Frame(_now(), _melee.MusicScene, _audio.Positional ? ElementPlace : null);
}
