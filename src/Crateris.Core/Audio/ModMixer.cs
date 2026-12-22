// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// The software mixer of The Ur-Quan Masters 0.8.0's bundled libmikmod
// (src/libs/mikmod: virtch.c's VC1 mixer with interpolation, 16-bit
// stereo output and no reverb or surround, as UQM's medium sound quality
// sets it up; virtch_common.c; mdriver.c's Voice_* calls). Ported from
// that libmikmod (based on libmikmod 3.1.11a), (c) 1998-2002 Miodrag
// Vallat and others (see its AUTHORS file), under the GNU Library General
// Public License version 2 or later, which lets it be distributed under
// the GNU General Public License as this port is.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Audio;

/// <summary>
/// libmikmod's VC1 software mixer as UQM's MikMod decoder sets it up
/// (moda_InitModule at the medium quality: 44,100 Hz, 16-bit stereo,
/// interpolated, no reverb; md_pansep 64): each voice's sample stepped
/// in 11-bit fixed point, mixed into 32-bit sums, shifted down by 9 and
/// clipped. The player runs between ticks of
/// <c>44100 * 125 / (bpm * 50)</c> frames.
/// </summary>
internal sealed class ModMixer
{
    public const int MixFrequency = 44100;   // md_mixfreq
    const int PanSeparation = 64;             // md_pansep
    const int FracBits = 11;
    const long FracMask = (1L << FracBits) - 1;
    const int TickLSize = 8192;
    const int ClickShift = 6;
    const int ClickBuffer = 1 << ClickShift;
    const int BitShift = 9;

    struct Voice
    {
        public bool Kick;
        public bool Active;
        public ushort Flags;
        public ModSample? Sample;   // the handle
        public uint Start;
        public uint Size;
        public uint RepPos;
        public uint RepEnd;
        public uint Frq;
        public int Vol;
        public int Pan;
        public int RampVol;
        public int LVolSel, RVolSel;
        public int OldLVol, OldRVol;
        public long Current;
        public long Increment;
    }

    readonly Voice[] voices;
    readonly int[] tickBuffer = new int[TickLSize + 32];
    long tickLeft;
    readonly long samplesThatFit = TickLSize >> 1;   // stereo

    /// <summary>md_bpm: the tempo the ticks are timed by, set by the player.</summary>
    public ushort Bpm = 125;

    /// <summary>The frames written since the mixer started (the next frame's index).</summary>
    public long Position { get; private set; }

    /// <summary>The frame the tick the player is running starts at.</summary>
    public long TickFrame { get; private set; }

    public ModMixer(int numVoices)
    {
        // VC1_SetNumVoices
        voices = new Voice[numVoices];
        for (int t = 0; t < numVoices; t++)
        {
            voices[t].Frq = 10000;
            voices[t].Pan = (t & 1) != 0 ? ModModule.PAN_LEFT : ModModule.PAN_RIGHT;
        }
    }

    public int NumVoices => voices.Length;

    // mdriver.c's Voice_*_internal over virtch's VC1_Voice*.

    public void SetVolume(int voice, ushort vol)
    {
        // md_volume, md_musicvolume 128: tmp / 16384 is vol
        uint tmp = (uint)vol * 128u * 128u;
        ushort v = (ushort)(tmp / 16384u);
        ref var vi = ref voices[voice];
        if (Math.Abs(vi.Vol - v) > 32)
            vi.RampVol = ClickBuffer;
        vi.Vol = v;
    }

    public void SetFrequency(int voice, uint frq)
    {
        // no divfactor: no sample is halved
        voices[voice].Frq = frq;
    }

    public void SetPanning(int voice, uint pan)
    {
        if (pan != ModModule.PAN_SURROUND)
            pan = (uint)((short)(pan - 128) * PanSeparation / 128 + 128);
        ref var vi = ref voices[voice];
        if (Math.Abs(vi.Pan - (int)pan) > 48)
            vi.RampVol = ClickBuffer;
        vi.Pan = (int)pan;
    }

    public void Play(int voice, ModSample s, uint start)
    {
        uint repend = s.LoopEnd;
        if ((s.Flags & ModModule.SF_LOOP) != 0 && repend > s.Length)
            repend = s.Length;
        ref var vi = ref voices[voice];
        vi.Flags = s.Flags;
        vi.Sample = s;
        vi.Start = start;
        vi.Size = s.Length;
        vi.RepPos = s.LoopStart;
        vi.RepEnd = repend;
        vi.Kick = true;
    }

    public void Stop(int voice) => voices[voice].Active = false;

    public bool Stopped(int voice) => !voices[voice].Active;

    /// <summary>
    /// VC1_WriteSamples: <paramref name="todo"/> stereo frames into
    /// <paramref name="buf"/>, running <paramref name="tick"/> (the
    /// player) whenever a tick's frames are used up.
    /// </summary>
    public void WriteSamples(Span<short> buf, int todo, Action tick)
    {
        int at = 0;
        while (todo > 0)
        {
            if (tickLeft == 0)
            {
                TickFrame = Position + at;
                tick();
                tickLeft = MixFrequency * 125L / (Bpm * 50L);
            }
            int left = (int)Math.Min(tickLeft, todo);
            int bufferAt = at;
            tickLeft -= left;
            todo -= left;
            at += left;

            while (left > 0)
            {
                int portion = (int)Math.Min(left, samplesThatFit);
                int count = portion << 1;
                Array.Clear(tickBuffer, 0, count);
                for (int t = 0; t < voices.Length; t++)
                {
                    ref var vnf = ref voices[t];
                    if (vnf.Kick)
                    {
                        vnf.Current = (long)vnf.Start << FracBits;
                        vnf.Kick = false;
                        vnf.Active = true;
                    }
                    if (vnf.Frq == 0)
                        vnf.Active = false;
                    if (vnf.Active)
                    {
                        // (frq << FRACBITS) in 32 bits, as virtch.c has it
                        vnf.Increment = (long)(vnf.Frq << FracBits) / MixFrequency;
                        int vol = vnf.Vol, pan = vnf.Pan;
                        vnf.OldLVol = vnf.LVolSel;
                        vnf.OldRVol = vnf.RVolSel;
                        if (pan != ModModule.PAN_SURROUND)
                        {
                            vnf.LVolSel = (vol * (ModModule.PAN_RIGHT - pan)) >> 8;
                            vnf.RVolSel = (vol * pan) >> 8;
                        }
                        else
                            vnf.LVolSel = vnf.RVolSel = vol / 2;
                        long idxsize = vnf.Size != 0 ? ((long)vnf.Size << FracBits) - 1 : 0;
                        long idxlend = vnf.RepEnd != 0 ? ((long)vnf.RepEnd << FracBits) - 1 : 0;
                        long idxlpos = (long)vnf.RepPos << FracBits;
                        AddChannel(ref vnf, portion, idxsize, idxlend, idxlpos);
                    }
                }
                Mix32To16(buf.Slice(bufferAt * 2, count), count);
                bufferAt += portion;
                left -= portion;
            }
        }
        Position += at;
    }

    // AddChannel: loops the voice's place or stops it at the sample's end,
    // mixing as far as each stretch goes (no bidirectional or reversed
    // samples in a MOD).
    void AddChannel(ref Voice vnf, int todo, long idxsize, long idxlend, long idxlpos)
    {
        var s = vnf.Sample?.Data;
        if (s == null)
        {
            vnf.Current = 0;
            vnf.Active = false;
            return;
        }
        int ptr = 0;
        while (todo > 0)
        {
            bool loop = (vnf.Flags & ModModule.SF_LOOP) != 0;
            if (loop && vnf.Current >= idxlend)
                vnf.Current = idxlpos + (vnf.Current - idxlend);
            else if (vnf.Current >= idxsize)
            {
                vnf.Current = 0;
                vnf.Active = false;
                break;
            }
            long end = loop ? idxlend : idxsize;
            long done;
            if (end == vnf.Current || vnf.Increment == 0)
                done = 0;
            else
            {
                done = Math.Min((end - vnf.Current) / vnf.Increment + 1, todo);
                if (done < 0)
                    done = 0;
            }
            if (done == 0)
            {
                vnf.Active = false;
                break;
            }
            long endpos = vnf.Current + done * vnf.Increment;
            if (vnf.Vol != 0)
                vnf.Current = MixStereoInterp(ref vnf, s, ptr, vnf.Current, vnf.Increment, (int)done);
            else
                vnf.Current = endpos;
            todo -= (int)done;
            ptr += (int)done << 1;
        }
    }

    long MixStereoInterp(ref Voice vnf, short[] srce, int dest, long index, long increment, int todo)
    {
        int lvolsel = vnf.LVolSel;
        int rvolsel = vnf.RVolSel;
        int rampvol = vnf.RampVol;
        var buf = tickBuffer;
        if (rampvol != 0)
        {
            int oldlvol = vnf.OldLVol - lvolsel;
            int oldrvol = vnf.OldRVol - rvolsel;
            while (todo-- > 0)
            {
                int i = (int)(index >> FracBits);
                int sample = srce[i] + (int)((srce[i + 1] - srce[i]) * (index & FracMask) >> FracBits);
                index += increment;
                buf[dest++] += ((lvolsel << ClickShift) + oldlvol * rampvol) * sample >> ClickShift;
                buf[dest++] += ((rvolsel << ClickShift) + oldrvol * rampvol) * sample >> ClickShift;
                if (--rampvol == 0)
                    break;
            }
            vnf.RampVol = rampvol;
            if (todo < 0)
                return index;
        }
        while (todo-- > 0)
        {
            int i = (int)(index >> FracBits);
            int sample = srce[i] + (int)((srce[i + 1] - srce[i]) * (index & FracMask) >> FracBits);
            index += increment;
            buf[dest++] += lvolsel * sample;
            buf[dest++] += rvolsel * sample;
        }
        return index;
    }

    void Mix32To16(Span<short> dste, int count)
    {
        var srce = tickBuffer;
        for (int i = 0; i < count; i++)
        {
            int x = srce[i] >> (BitShift + 16 - 16);
            dste[i] = (short)(x >= 32768 ? 32767 : x < -32768 ? -32768 : x);
        }
    }
}
