// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/sounds.c: PlaySound,
// PlayMenuSound; src/libs/sound/sound.c: StopSound; src/libs/sound/sfx.c:
// PlayChannel, ChannelPlaying; src/libs/sndlib.h: the channels), Copyright
// Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;

namespace Crateris.Core.Audio;

/// <summary>
/// UQM's sound channels (stage 6c item 6): five, channel 0 the menus'
/// (PlayMenuSound's, FIRST_SFX_CHANNEL) and 1 to 4 the game's
/// (MIN_FX_CHANNEL, NUM_FX_CHANNELS). A game sound (sounds.c's PlaySound)
/// goes to the game channel that last played that very sound, whether or
/// not it still plays (the sound starting again there), else to the first
/// game channel not playing, else to the least recently used one, the
/// sound playing there cut off; the channel is then the most recently
/// used. A sound is a bank's entry by its index taken round the bank's
/// count (<see cref="SoundRef"/>: UQM's SOUND, one string table entry; the
/// resources are loaded once and shared, so the same bank and index are
/// the same sound whoever plays it). Whether a channel plays is when its
/// sound ends on the clock (UQM asks OpenAL or its mixer: ChannelPlaying).
/// <see cref="StopAll"/> is StopSound: every channel, the menus' too.
/// </summary>
public sealed class EffectChannels
{
    /// <summary>NUM_SFX_CHANNELS: the menus' channel and the game's four.</summary>
    public const int Count = MinGameChannel + GameChannels;

    /// <summary>FIRST_SFX_CHANNEL: the menus' channel (PlayMenuSound, DoInput's sounds).</summary>
    public const int MenuChannel = 0;

    /// <summary>MIN_FX_CHANNEL: the first of the game's channels.</summary>
    public const int MinGameChannel = 1;

    /// <summary>NUM_FX_CHANNELS: the game's channels.</summary>
    public const int GameChannels = 4;

    // PlaySound's statics: the game channels from least to most recently used, and the sound each last played.
    private readonly int[] _lru = { 0, 1, 2, 3 };
    private readonly SoundRef?[] _last = new SoundRef?[GameChannels];

    // When each channel's sound ends (on the caller's clock); a channel not playing has ended.
    private readonly long[] _endsAt = new long[Count];

    /// <summary>
    /// PlaySound: the game channel <paramref name="sound"/> plays on from
    /// <paramref name="now"/> for <paramref name="ticks"/>, what played
    /// there cut off.
    /// </summary>
    public int Play(SoundRef sound, long now, long ticks)
    {
        int chan;
        for (chan = 0; chan < GameChannels; ++chan)
        {
            if (_last[chan] == sound)
                break;
        }
        if (chan == GameChannels)
        {
            for (chan = 0; chan < GameChannels; ++chan)
            {
                if (!Playing(chan + MinGameChannel, now))
                    break;
            }
            if (chan == GameChannels)
                chan = _lru[0];
        }
        _last[chan] = sound;
        for (int c = 0; c < GameChannels - 1; ++c)
        {
            if (_lru[c] == chan)
            {
                Array.Copy(_lru, c + 1, _lru, c, GameChannels - 1 - c);
                break;
            }
        }
        _lru[GameChannels - 1] = chan;
        Start(chan + MinGameChannel, now, ticks);
        return chan + MinGameChannel;
    }

    /// <summary>PlayMenuSound: the menus' channel, what played there cut off.</summary>
    public int PlayMenu(long now, long ticks)
    {
        Start(MenuChannel, now, ticks);
        return MenuChannel;
    }

    /// <summary>ChannelPlaying: whether the channel's sound still plays at <paramref name="now"/>.</summary>
    public bool Playing(int channel, long now) => now < _endsAt[channel];

    /// <summary>StopChannel: the channel's sound stops.</summary>
    public void Stop(int channel) => _endsAt[channel] = long.MinValue;

    /// <summary>StopSound: every channel's sound stops (the menus' too), each game channel still remembering its last sound.</summary>
    public void StopAll()
    {
        for (int i = 0; i < Count; ++i)
            Stop(i);
    }

    /// <summary>The game channels from least to most recently used (for the tests).</summary>
    public IReadOnlyList<int> LeastRecentlyUsed => _lru.Select(c => c + MinGameChannel).ToArray();

    // PlayChannel: StopSource, then the sound from its start.
    private void Start(int channel, long now, long ticks) => _endsAt[channel] = now + Math.Max(0, ticks);
}
