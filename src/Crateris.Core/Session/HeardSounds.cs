// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Planetside;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>What a <see cref="SoundCue"/> asks of the player's sounds.</summary>
public enum SoundCueKind
{
    /// <summary>A battle's sound played (<see cref="SoundCue.Sound"/>).</summary>
    Sound,

    /// <summary>Every battle sound playing stops (<see cref="Battle.SoundStops"/>), the ditty and the music aside.</summary>
    Stop,

    /// <summary>A victory ditty started (<see cref="SoundCue.Ditty"/>, a MUSICRES resource), heard by everyone in the battle.</summary>
    Ditty,

    /// <summary>
    /// The player's battle is over for them (it ended, however it came: in a
    /// frame, between frames, the game over; or they left it): a stop of
    /// every battle sound, as UQM's end of a battle stops them.
    /// </summary>
    BattleOver,

    /// <summary>The player's lander played a sound (<see cref="SoundCue.Lander"/>, not placed).</summary>
    Lander,

    /// <summary>A menu sound (<see cref="SoundCue.Menu"/>) of the player's own keys, or of a refusal of theirs (stage 6c item 7).</summary>
    Menu,

    /// <summary>A lander report's click as a letter is typed (stage 6c item 7: PlaySound with MenuSounds' first).</summary>
    ReportClick,

    /// <summary>The player turned their sound effects on or off (<see cref="SoundCue.On"/>; stage 6c item 9: gameopt.c's ToggleSoundEffect), in its place among the sounds.</summary>
    SoundSwitch,

    /// <summary>The player turned their music on or off (<see cref="SoundCue.On"/>; gameopt.c's ToggleMusic).</summary>
    MusicSwitch,
}

/// <summary>
/// One thing for the player's sounds to do (stage 6c item 4; stage 6c item 6
/// plays them), in order: for a battle (<see cref="Battle"/>, its id) its
/// frame's number (<see cref="Frame"/>, the battle's <see cref="BattleCamera.Frame"/>;
/// a lander's sound's, the world frame's); the sound (its bank and index,
/// and the number and place of the element UQM places it at, 0 for none),
/// and whether it was played at once (<see cref="AtOnce"/>: placed by the
/// player's view of the frame before <see cref="Frame"/>, a flushed one by
/// its view of <see cref="Frame"/> itself: the presentation's
/// <c>BattleView.SoundPlace</c>); a ditty's resource; a lander's sound; a menu
/// sound (the client's own, never sent: rule 14); whether a switch turns it on.
/// </summary>
public sealed record SoundCue(SoundCueKind Kind, int Battle = 0, long Frame = 0, BattleSoundSnapshot Sound = default,
    bool AtOnce = false, string? Ditty = null, LanderSound Lander = default, MenuSound Menu = default,
    bool On = false)
{
    public override string ToString() => Kind switch
    {
        SoundCueKind.Sound => $"battle {Battle} frame {Frame}: {Sound.Sound}{(Sound.Placed ? $" at element {Sound.Element} ({Sound.X}, {Sound.Y})" : "")}{(AtOnce ? " at once" : "")}",
        SoundCueKind.Stop => $"battle {Battle} frame {Frame}: stop",
        SoundCueKind.Ditty => $"battle {Battle} frame {Frame}: ditty {Ditty}",
        SoundCueKind.BattleOver => $"battle {Battle} over",
        SoundCueKind.Menu => $"menu {Menu}",
        SoundCueKind.ReportClick => "report click",
        SoundCueKind.SoundSwitch => $"sound {(On ? "on" : "off")}",
        SoundCueKind.MusicSwitch => $"music {(On ? "on" : "off")}",
        _ => $"lander frame {Frame}: {Lander}",
    };
}

/// <summary>
/// The sounds a client hears of what the snapshots carry (stage 6c item 4):
/// its battle's frames' sounds, stops and ditties, and its lander's sounds,
/// each once though each snapshot repeats the last few frames' (by their
/// frames' numbers: a frame's are heard with the first snapshot that
/// carries it, so a lost snapshot's come with the next), in order, as
/// <see cref="SoundCue"/>s waiting to be taken (<see cref="Take"/>). The
/// battle's sounds are the player's view's (<see cref="BattleSnapshot.SoundsSeenBy"/>,
/// as a guest is sent them; the host's own snapshot has every one). The
/// battle's end for the player, however it comes (the battle gone from
/// their snapshot, another in its place, the game over, the host loading
/// another game in the session or the game ending to the main menu:
/// <see cref="PlayerSession.HearTheGameEnd"/>), is a cue of its own,
/// <see cref="SoundCueKind.BattleOver"/>, so nothing waits on the battle's
/// last stops reaching the client. The player's menu sounds and their
/// lander report's clicks (stage 6c item 7), which no snapshot carries, go
/// in the same line (<see cref="Menu"/>, <see cref="ReportClick"/>).
/// </summary>
public sealed class HeardSounds
{
    /// <summary>The most cues kept waiting to be taken: past it the oldest go (nothing takes them in a run without sound).</summary>
    public const int MostWaiting = 1024;

    private readonly List<SoundCue> _waiting = new();
    private int? _battle;
    private int _battleFrame;
    private long _landerFrame = -1;

    /// <summary>The battle the player is in, as last observed (null for none).</summary>
    public int? Battle => _battle;

    /// <summary>The last battle frame whose sounds were heard (-1 before any).</summary>
    public int BattleFrame => _battle is null ? -1 : _battleFrame;

    /// <summary>
    /// How many battle frames' sounds were first heard from a later frame's
    /// snapshot (their own lost, or never sent): what the repeats are for.
    /// </summary>
    public int LateFrames { get; private set; }

    /// <summary>
    /// The player's battle in a snapshot (null for none: they're in none, or
    /// the game is over): its frames' sounds not yet heard, and the end of
    /// the battle they were in if this isn't it.
    /// </summary>
    public void Observe(BattleSnapshot? battle, string viewer)
    {
        if (battle?.Id != _battle)
        {
            if (_battle is int over)
                Add(new SoundCue(SoundCueKind.BattleOver, over, _battleFrame));
            _battle = battle?.Id;
            _battleFrame = -1;
        }
        if (battle is null)
            return;
        foreach (var f in battle.SoundsSeenBy(viewer))
        {
            if (f.Frame <= _battleFrame)
                continue;
            _battleFrame = f.Frame;
            if (f.Frame < battle.Camera.Frame)
                LateFrames++;
            int played = 0;
            foreach (int stop in f.Stops)
            {
                for (; played < stop && played < f.Sounds.Count; ++played)
                    Add(new SoundCue(SoundCueKind.Sound, battle.Id, f.Frame, f.Sounds[played], played < f.AtOnce));
                Add(new SoundCue(SoundCueKind.Stop, battle.Id, f.Frame));
            }
            for (; played < f.Sounds.Count; ++played)
                Add(new SoundCue(SoundCueKind.Sound, battle.Id, f.Frame, f.Sounds[played], played < f.AtOnce));
            foreach (var ditty in f.Ditties)
                Add(new SoundCue(SoundCueKind.Ditty, battle.Id, f.Frame, Ditty: ditty));
        }
    }

    /// <summary>The surface the player's lander is on (null for none): its sounds not yet heard.</summary>
    public void Observe(SurfaceSnapshot? surface, string viewer)
    {
        if (surface is null)
        {
            _landerFrame = -1;
            return;
        }
        long heard = _landerFrame;
        foreach (var s in surface.LanderSounds)
            if (s.PlayerId == viewer && s.Frame > _landerFrame)
            {
                Add(new SoundCue(SoundCueKind.Lander, Frame: s.Frame, Lander: s.Sound));
                heard = Math.Max(heard, s.Frame);
            }
        _landerFrame = heard;
    }

    /// <summary>
    /// A menu sound of the player's own (stage 6c item 7): their key's on a
    /// screen of theirs (<see cref="MenuPair"/>), or a refusal of theirs
    /// (PlayMenuSound). Local, whoever hosts: another player's never sounds here.
    /// </summary>
    public void Menu(MenuSound sound) => Add(new SoundCue(SoundCueKind.Menu, Menu: sound));

    /// <summary>The player's own lander report typed a letter (stage 6c item 7).</summary>
    public void ReportClick() => Add(new SoundCue(SoundCueKind.ReportClick));

    /// <summary>
    /// The player's Sound (else their Music) switched on or off (stage 6c
    /// item 9), in its place in the line: the sound of the key that switched
    /// it, before it, is still heard as it goes off, and not as it comes on.
    /// </summary>
    public void Switch(bool sound, bool on) => Add(new SoundCue(sound ? SoundCueKind.SoundSwitch : SoundCueKind.MusicSwitch, On: on));

    /// <summary>The cues waiting, oldest first, taken (none wait after).</summary>
    public IReadOnlyList<SoundCue> Take()
    {
        if (_waiting.Count == 0)
            return Array.Empty<SoundCue>();
        var taken = _waiting.ToArray();
        _waiting.Clear();
        return taken;
    }

    private void Add(SoundCue cue)
    {
        if (_waiting.Count >= MostWaiting)
            _waiting.RemoveAt(0);
        _waiting.Add(cue);
    }
}

/// <summary>
/// The cues a client took, counted for its report (stage 6c item 4; stage
/// 6c item 6 plays them): by kind (a sound played at once
/// <c>at_once</c>, a flushed one <c>flushed</c>, the rest by their kind's
/// name, and <c>placed</c> for the sounds at an element), the banks heard,
/// and the battle sounds heard out of their battle's frames' order (none
/// should be). A battle's end starts the order afresh: the next battle's
/// numbers and frames are its own (a loaded game's start again from 1).
/// </summary>
public sealed class SoundCueTally
{
    private readonly Dictionary<string, int> _cues = new();
    private readonly SortedSet<string> _banks = new();
    private (int Battle, long Frame) _last = (-1, -1);

    /// <summary>Each kind's count.</summary>
    public IReadOnlyDictionary<string, int> Cues => _cues;

    /// <summary>The banks of the sounds heard, in order.</summary>
    public IReadOnlyCollection<string> Banks => _banks;

    /// <summary>How many battle cues came before the last one's frame in the same battle.</summary>
    public int OutOfOrder { get; private set; }

    /// <summary>The cues taken, counted.</summary>
    public void Count(IEnumerable<SoundCue> cues)
    {
        foreach (var cue in cues)
        {
            string kind = cue.Kind switch
            {
                SoundCueKind.Sound when cue.AtOnce => "at_once",
                SoundCueKind.Sound => "flushed",
                _ => cue.Kind.ToString(),
            };
            _cues[kind] = _cues.GetValueOrDefault(kind) + 1;
            if (cue.Kind == SoundCueKind.Sound)
            {
                _banks.Add(cue.Sound.Sound.Bank);
                if (cue.Sound.Placed)
                    _cues["placed"] = _cues.GetValueOrDefault("placed") + 1;
            }
            if (cue.Kind is SoundCueKind.Sound or SoundCueKind.Stop or SoundCueKind.Ditty)
            {
                if (cue.Battle == _last.Battle && cue.Frame < _last.Frame)
                    OutOfOrder++;
                _last = (cue.Battle, cue.Frame);
            }
            else if (cue.Kind == SoundCueKind.BattleOver)
                _last = (-1, -1);
        }
    }

    /// <summary>Every count back to none (a game ended).</summary>
    public void Reset()
    {
        _cues.Clear();
        _banks.Clear();
        OutOfOrder = 0;
        _last = (-1, -1);
    }
}
