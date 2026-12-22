// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Plays a module as The Ur-Quan Masters 0.8.0's MikMod decoder streams it
// (src/libs/sound/decoders/modaud.c: moda_InitModule, moda_Open,
// moda_Decode, moda_Seek; decoder.c: SoundDecoder_Decode), Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, through the port of
// UQM's bundled libmikmod (ModModule.cs, ModPlayer.cs, ModMixer.cs, under
// the GNU Library General Public License version 2 or later).
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Audio;

/// <summary>
/// A ProTracker module (UQM's 63 music files) decoded as UQM's music
/// stream decodes it, sample for sample: 44,100 Hz 16-bit stereo, a
/// buffer of <see cref="BufferFrames"/> frames at a time. The song ends
/// when the player runs past its last position (a module whose patterns
/// jump back never does); the buffer it ends in is filled on (its voices
/// sounding on, unchanged), and the next gives nothing, or, with
/// <see cref="Looping"/>, the song from its start again (libmikmod's
/// Player_SetPosition (0): the voices stopped, the channels' effect
/// memories and the mixer's voices and tick kept). Each decoder has its
/// own player and mixer and starts as UQM's first module in a freshly
/// started program does: a whole tick, new voices, the tempo 125 until a
/// note sets it, rand () seeded 1. (In UQM they are the program's, so what
/// a song starts from depends on the loads and decodes before it:
/// differences.md row 120.)
/// </summary>
public sealed class ModDecoder
{
    /// <summary>The frames a buffer holds: UQM's music streams decode 4,096 bytes at a time.</summary>
    public const int BufferFrames = 4096 / 4;

    /// <summary>The output's rate (md_mixfreq).</summary>
    public const int Frequency = ModMixer.MixFrequency;

    readonly ModMixer mixer;
    readonly ModPlayer player;
    readonly Action tick;
    long frames;

    ModDecoder(ModModule mod)
    {
        mixer = new ModMixer(mod.NumChannels);
        player = new ModPlayer(mod, mixer, new GlibcRandom());
        tick = Tick;
        // PlayStream rewinds the stream before its first buffer.
        player.Rewind();
    }

    /// <summary>
    /// The module in <paramref name="file"/> as UQM's moda_Open loads it,
    /// or null where it gives none (not a MOD, a header cut short, no
    /// positions; also a MOD of more than 8 channels, which libmikmod
    /// plays through its New Note Actions, not ported).
    /// </summary>
    public static ModDecoder? Load(byte[] file)
    {
        var mod = ModModule.Load(file);
        return mod == null ? null : new ModDecoder(mod);
    }

    /// <summary>Whether the song starts again when it ends (the decoder's looping).</summary>
    public bool Looping { get; set; }

    /// <summary>The frames decoded so far.</summary>
    public long FramesDecoded => frames;

    /// <summary>How many times the song has ended (the player ran past its last position).</summary>
    public int Ends { get; private set; }

    /// <summary>The frame the tick that last found the song over starts at, or -1.</summary>
    public long LastEndFrame { get; private set; } = -1;

    /// <summary>How many times the song has been started again by <see cref="Looping"/>.</summary>
    public int Restarts { get; private set; }

    /// <summary>The frame the last restart is at (a buffer's start, or within one), or -1.</summary>
    public long LastRestartFrame { get; private set; } = -1;

    /// <summary>
    /// SoundDecoder_Decode: the next buffer, <see cref="BufferFrames"/>
    /// stereo frames (left then right) into <paramref name="stereo"/>, or
    /// 0 frames once the song has ended and the decoder doesn't loop.
    /// </summary>
    public int Decode(Span<short> stereo)
    {
        if (stereo.Length < BufferFrames * 2)
            throw new ArgumentException($"a buffer holds {BufferFrames} stereo frames", nameof(stereo));
        int decoded = 0;
        int rc = 1;
        while (rc > 0 && decoded < BufferFrames)
        {
            rc = DecodeSome(stereo[(decoded * 2)..], BufferFrames - decoded);
            if (rc == 0)
            {
                if (Looping)
                {
                    Rewind();
                    Restarts++;
                    LastRestartFrame = frames + decoded;
                    // (A song over as soon as it starts would loop here for
                    // ever in UQM; Player_SetPosition (0) always starts it.)
                    if (!player.Active)
                        break;
                    rc = 1;
                }
            }
            else
                decoded += rc;
        }
        frames += decoded;
        return decoded;
    }

    /// <summary>moda_Seek: the song from its start (UQM's SoundDecoder_Rewind).</summary>
    public void Rewind() => player.Rewind();

    // moda_Decode: nothing once the song is over, else the whole request.
    int DecodeSome(Span<short> into, int count)
    {
        if (!player.Active)
            return 0;
        mixer.WriteSamples(into, count, tick);
        return count;
    }

    void Tick()
    {
        bool was = player.Active;
        player.HandleTick();
        if (was && !player.Active)
        {
            Ends++;
            LastEndFrame = mixer.TickFrame;
        }
    }
}
