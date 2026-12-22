// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// The module player of The Ur-Quan Masters 0.8.0's bundled libmikmod
// (src/libs/mikmod/mplayer.c: Player_HandleTick, pt_Notes,
// pt_EffectsPass1, pt_SetupVoices, pt_UpdateVoices, the ProTracker
// effects, Player_Init and Player_SetPosition), the part a MOD plays
// through: no instruments, envelopes or New Note Actions. Ported from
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
/// libmikmod's ProTracker player for one module, driving a
/// <see cref="ModMixer"/>'s voices tick by tick, with UQM's settings
/// (moda_Open: extended speed, panning, no wrap, looping allowed).
/// </summary>
internal sealed class ModPlayer
{
    const int OCTAVE = 12;
    const short POS_NONE = -2;
    const ushort LAST_PATTERN = 0xFFFF;
    const byte KICK_ABSENT = 0, KICK_NOTE = 1, KICK_KEYOFF = 2, KICK_ENV = 4;
    const byte KEY_KICK = 0, KEY_OFF = 1;

    // MP_CHANNEL: what a channel plays, copied whole to its voice.
    struct Channel
    {
        public ModSample? S;
        public byte Sample;
        public byte Note;
        public short OutVolume;
        public sbyte ChanVol;
        public ushort FadeVol;
        public short Panning;
        public byte Kick;
        public ushort Period;
        public byte Keyoff;
        public byte NoteDelay;
        public int Start;
    }

    // MP_CONTROL: a channel's effects state.
    sealed class Control
    {
        public Channel Main;
        public int Slave = -1;           // its voice
        public byte[]? Track;
        public int Row = -1;             // the row's place in the track, -1 none
        public byte ANote;
        public byte OldNote;
        public short OwnPer;
        public short OwnVol;
        public sbyte Retrig;
        public uint Speed;
        public short Volume;
        public short TmpVolume;
        public ushort TmpPeriod;
        public ushort WantedPeriod;
        public byte ArpMem;
        public ushort SlideSpeed;
        public ushort PortSpeed;
        public byte Glissando;
        public byte WaveControl;
        public sbyte VibPos;
        public byte VibSpd;
        public byte VibDepth;
        public sbyte TrmPos;
        public byte TrmSpd;
        public byte TrmDepth;
        public ushort SOffset;
        public ushort NewSamp;
        public short PatRepPos;
        public ushort PatRepCnt;
    }

    // MP_VOICE: what a mixer voice plays (no envelopes for a MOD).
    sealed class MpVoice
    {
        public Channel Main;
        public uint TotalVol;
        public bool MFlag;
        public short MasterChn;
        public int Master = -1;
    }

    readonly ModModule mod;
    readonly ModMixer mixer;
    readonly Control[] control;
    readonly MpVoice[] voice;
    readonly ushort[] panning;   // mod->panning, changed by the panning effects
    readonly GlibcRandom random;
    UniTrackReader uni;

    // the MODULE's playing state
    ushort bpm;
    ushort sngspd;
    short volume;
    const bool extspd = true, panflag = true, wrap = false, loop = true, fadeout = false;
    ushort patpos;
    short sngpos;
    const short relspd = 0;
    bool forbid;
    ushort numrow;
    ushort vbtick;
    byte patRepCrazy;
    ushort patbrk;
    byte patdly;
    byte patdly2;
    short posjmp;

    public ModPlayer(ModModule mod, ModMixer mixer, GlibcRandom random)
    {
        this.mod = mod;
        this.mixer = mixer;
        this.random = random;
        panning = (ushort[])mod.Panning.Clone();
        // Player_Init
        control = new Control[mod.NumChannels];
        for (int t = 0; t < control.Length; t++)
            control[t] = new Control();
        voice = new MpVoice[mixer.NumVoices];
        for (int t = 0; t < voice.Length; t++)
            voice[t] = new MpVoice();
        Init();
    }

    /// <summary>Player_Active: the song isn't over.</summary>
    public bool Active => sngpos < mod.NumPositions;

    // Player_Init_internal
    void Init()
    {
        for (int t = 0; t < mod.NumChannels; t++)
        {
            control[t].Main.ChanVol = (sbyte)mod.ChannelVolume[t];
            control[t].Main.Panning = (short)panning[t];
        }
        patRepCrazy = 0;
        sngpos = 0;
        sngspd = (ushort)(mod.InitSpeed != 0 ? (mod.InitSpeed < 32 ? mod.InitSpeed : 32) : 6);
        volume = (short)(mod.InitVolume > 128 ? 128 : mod.InitVolume);
        vbtick = sngspd;
        patdly = 0;
        patdly2 = 0;
        bpm = (ushort)(mod.InitTempo < 32 ? 32 : mod.InitTempo);
        patpos = 0;
        posjmp = 2;   // so the first tick fetches the first notes
        numrow = 0xFFFF;
        patbrk = 0;
    }

    /// <summary>
    /// Player_SetPosition (0), as UQM's moda_Seek rewinds: every voice
    /// stopped and its sample and the channels' dropped, the song set back
    /// to its start; the channels' effect memories and the mixer's voices
    /// and tick are left as they are.
    /// </summary>
    public void Rewind()
    {
        forbid = true;
        posjmp = 2;
        patbrk = 0;
        sngpos = 0;
        vbtick = sngspd;
        for (int t = 0; t < voice.Length; t++)
        {
            mixer.Stop(t);
            voice[t].Main.S = null;
        }
        for (int t = 0; t < control.Length; t++)
            control[t].Main.S = null;
        forbid = false;
        Init();
    }

    /// <summary>Player_HandleTick.</summary>
    public void HandleTick()
    {
        if (forbid || sngpos >= mod.NumPositions)
            return;

        if (++vbtick >= sngspd)
        {
            if (patRepCrazy != 0)
                patRepCrazy = 0;   // row 0 twice
            else
                patpos++;
            vbtick = 0;

            // the pattern delay: patdly2 counts, patdly is the command
            if (patdly != 0)
            {
                patdly2 = patdly;
                patdly = 0;
            }
            if (patdly2 != 0)
            {
                if (--patdly2 != 0)
                    if (patpos != 0)
                        patpos--;
            }

            if (patpos >= numrow && numrow > 0 && posjmp == 0)
                posjmp = 3;

            if (posjmp != 0)
            {
                patpos = (ushort)(numrow != 0 ? patbrk % numrow : 0);
                patRepCrazy = 0;
                sngpos = (short)(sngpos + (posjmp - 2));
                for (int channel = 0; channel < mod.NumChannels; channel++)
                    control[channel].PatRepPos = -1;
                patbrk = 0;
                posjmp = 0;
                if (sngpos >= mod.NumPositions || (sngpos >= 0 && mod.Positions[sngpos] == LAST_PATTERN))
                {
                    if (!wrap)
                        return;
                }
                if (sngpos < 0)
                    sngpos = (short)(mod.NumPositions - 1);
            }

            if (patdly2 == 0)
                Notes();
        }

        // no fade-out (fadeout is off)
        int maxVolume = 128;

        EffectsPass1();
        SetupVoices();
        UpdateVoices(maxVolume);
    }

    int PositionPattern(int pos) =>
        pos >= 0 && pos < mod.NumPositions ? mod.Positions[pos] : 0;

    // pt_Notes: new notes and instruments
    void Notes()
    {
        for (int channel = 0; channel < mod.NumChannels; channel++)
        {
            var a = control[channel];
            int tr;
            if (sngpos >= mod.NumPositions)
            {
                tr = mod.NumTracks;
                numrow = 0;
            }
            else
            {
                tr = mod.Patterns[mod.Positions[sngpos] * mod.NumChannels + channel];
                numrow = mod.PatternRows[mod.Positions[sngpos]];
            }
            a.Track = tr < mod.NumTracks ? mod.Tracks[tr] : null;
            a.Row = UniTrackReader.FindRow(a.Track, patpos);
            a.NewSamp = 0;
            if (vbtick == 0)
                a.Main.NoteDelay = 0;

            if (a.Row < 0)
                continue;
            uni.SetRow(a.Track!, a.Row);
            int funky = 0;
            byte c;
            while ((c = uni.GetByte()) != 0)
                switch (c)
                {
                    case UniOp.Note:
                        funky |= 1;
                        a.OldNote = a.ANote;
                        a.ANote = uni.GetByte();
                        a.Main.Kick = KICK_NOTE;
                        a.Main.Start = -1;
                        // retrig the tremolo and vibrato waves?
                        if ((a.WaveControl & 0x80) == 0)
                            a.TrmPos = 0;
                        if ((a.WaveControl & 0x08) == 0)
                            a.VibPos = 0;
                        break;
                    case UniOp.Instrument:
                        byte inst = uni.GetByte();
                        if (inst >= mod.NumInstruments)
                            break;
                        funky |= 2;
                        a.Retrig = 0;
                        a.Main.Sample = inst;
                        break;
                    default:
                        uni.GetByte();   // UniSkipOpcode: every other opcode a MOD writes has one operand
                        break;
                }

            if (funky != 0)
            {
                a.Main.Note = a.ANote;
                var s = mod.Samples[a.Main.Sample];
                if (a.Main.S != s)
                {
                    a.Main.S = s;
                    a.NewSamp = a.Main.Period;
                }
                a.Main.Panning = (short)panning[channel];
                a.Speed = s.Speed;
                if ((funky & 2) != 0)
                    a.Volume = a.TmpVolume = s.Volume;
                a.WantedPeriod = a.TmpPeriod = GetPeriod((ushort)(a.Main.Note << 1), a.Speed);
                a.Main.Keyoff = KEY_KICK;
            }
        }
    }

    // pt_EffectsPass1
    void EffectsPass1()
    {
        for (int channel = 0; channel < mod.NumChannels; channel++)
        {
            var a = control[channel];
            if (a.Slave >= 0)
            {
                var aout = voice[a.Slave];
                a.Main.FadeVol = aout.Main.FadeVol;
                a.Main.Period = aout.Main.Period;
                if (a.Main.Kick == KICK_KEYOFF)
                    a.Main.Keyoff = aout.Main.Keyoff;
            }
            if (a.Row < 0)
                continue;
            uni.SetRow(a.Track!, a.Row);
            a.OwnPer = a.OwnVol = 0;
            PlayEffects(channel, a);
            if (a.OwnPer == 0)
                a.Main.Period = a.TmpPeriod;
            if (a.OwnVol == 0)
                a.Volume = a.TmpVolume;
            if (a.Main.S != null)
            {
                // no instrument: the sample's global volume (64)
                int outvolume = (a.Volume * 64) >> 4;
                a.Main.OutVolume = (short)(outvolume > 256 ? 256 : outvolume < 0 ? 0 : outvolume);
            }
        }
    }

    // pt_SetupVoices: each channel on its own voice (no NNA).
    void SetupVoices()
    {
        for (int channel = 0; channel < mod.NumChannels; channel++)
        {
            var a = control[channel];
            if (a.Main.NoteDelay != 0)
                continue;
            int aout;
            if (a.Main.Kick == KICK_NOTE)
            {
                a.Slave = channel;
                var v = voice[channel];
                if (v.MFlag && v.Master >= 0)
                    control[v.Master].Slave = -1;
                v.Master = channel;
                a.Slave = channel;
                v.MasterChn = (short)channel;
                v.MFlag = true;
                aout = channel;
            }
            else
                aout = a.Slave;
            if (aout >= 0)
                voice[aout].Main = a.Main;
            a.Main.Kick = KICK_ABSENT;
        }
    }

    // pt_UpdateVoices: the mixer's voices from the player's.
    void UpdateVoices(int maxVolume)
    {
        for (int channel = 0; channel < voice.Length; channel++)
        {
            var aout = voice[channel];
            var s = aout.Main.S;
            if (s == null || s.Length == 0)
                continue;

            if (aout.Main.Period < 40)
                aout.Main.Period = 40;
            else if (aout.Main.Period > 50000)
                aout.Main.Period = 50000;

            if (aout.Main.Kick == KICK_NOTE || aout.Main.Kick == KICK_KEYOFF)
            {
                mixer.Play(channel, s, aout.Main.Start == -1
                    ? ((s.Flags & ModModule.SF_UST_LOOP) != 0 ? s.LoopStart : 0)
                    : (uint)aout.Main.Start);
                aout.Main.FadeVol = 32768;
            }
            const int envvol = 256;   // no envelopes
            aout.Main.Kick = KICK_ABSENT;

            uint tmpvol = aout.Main.FadeVol;
            tmpvol *= (uint)aout.Main.ChanVol;
            tmpvol *= (uint)aout.Main.OutVolume;
            tmpvol /= 256 * 64;
            aout.TotalVol = tmpvol >> 2;
            tmpvol *= envvol;
            tmpvol *= (uint)volume;
            tmpvol /= 128 * 256 * 128;

            if (sngpos >= mod.NumPositions)
                tmpvol = 0;
            else
                tmpvol = (uint)(tmpvol * maxVolume / 128);

            // no channel is muted
            mixer.SetVolume(channel, (ushort)tmpvol);

            if (aout.Main.Panning == ModModule.PAN_SURROUND)
                mixer.SetPanning(channel, ModModule.PAN_SURROUND);
            else
                mixer.SetPanning(channel, (uint)aout.Main.Panning);

            // (a MOD's samples have no auto-vibrato and there are no
            // pitch envelopes: the period plays as it is)
            ushort playperiod = aout.Main.Period;

            if (aout.Main.FadeVol == 0)
                mixer.Stop(channel);   // a dead note
            else
                mixer.SetFrequency(channel, GetFrequency(playperiod));

            int b = bpm + relspd;
            mixer.Bpm = (ushort)(b < 32 ? 32 : b > 255 ? 255 : b);
        }
    }

    // pt_playeffects: the row's effects for this tick.
    void PlayEffects(int channel, Control a)
    {
        ushort tick = vbtick;
        byte c;
        while ((c = uni.GetByte()) != 0)
        {
            if (c >= UniOp.PtEffect0 && c <= UniOp.PtEffect0 + 0xF)
                PtEffect(c - UniOp.PtEffect0, tick, a, channel);
            else
                uni.GetByte();   // DoNothing: UniSkipOpcode
        }
    }

    void PtEffect(int effect, ushort tick, Control a, int channel)
    {
        byte dat;
        switch (effect)
        {
            case 0x0:   // arpeggio
                dat = uni.GetByte();
                if (tick == 0)
                    a.ArpMem = dat;   // UF_ARPMEM is never set for a MOD
                if (a.Main.Period != 0)
                    DoArpeggio(tick, a);
                break;
            case 0x1:   // portamento up
                dat = uni.GetByte();
                if (tick == 0 && dat != 0)
                    a.SlideSpeed = (ushort)(dat << 2);
                if (a.Main.Period != 0 && tick != 0)
                    a.TmpPeriod -= a.SlideSpeed;
                break;
            case 0x2:   // portamento down
                dat = uni.GetByte();
                if (tick == 0 && dat != 0)
                    a.SlideSpeed = (ushort)(dat << 2);
                if (a.Main.Period != 0 && tick != 0)
                    a.TmpPeriod += a.SlideSpeed;
                break;
            case 0x3:   // tone portamento
                dat = uni.GetByte();
                if (tick == 0 && dat != 0)
                    a.PortSpeed = (ushort)(dat << 2);
                if (a.Main.Period != 0)
                    DoToneSlide(tick, a);
                break;
            case 0x4:   // vibrato
                dat = uni.GetByte();
                if (tick == 0)
                {
                    if ((dat & 0x0f) != 0)
                        a.VibDepth = (byte)(dat & 0xf);
                    if ((dat & 0xf0) != 0)
                        a.VibSpd = (byte)((dat & 0xf0) >> 2);
                }
                if (a.Main.Period != 0)
                    DoVibrato(tick, a);
                break;
            case 0x5:   // tone portamento and volume slide
                dat = uni.GetByte();
                if (a.Main.Period != 0)
                    DoToneSlide(tick, a);
                if (tick != 0)
                    DoVolSlide(a, dat);
                break;
            case 0x6:   // vibrato and volume slide
                if (a.Main.Period != 0)
                    DoVibrato(tick, a);
                dat = uni.GetByte();
                if (tick != 0)
                    DoVolSlide(a, dat);
                break;
            case 0x7:   // tremolo
                DoTremolo(tick, a);
                break;
            case 0x8:   // panning
                dat = uni.GetByte();
                if (panflag)
                    a.Main.Panning = (short)(panning[channel] = dat);
                break;
            case 0x9:   // sample offset
                dat = uni.GetByte();
                if (tick == 0)
                {
                    if (dat != 0)
                        a.SOffset = (ushort)(dat << 8);
                    a.Main.Start = a.SOffset;   // hioffset | soffset: no high offset in a MOD
                    if (a.Main.S != null && (uint)a.Main.Start > a.Main.S.Length)
                        a.Main.Start = (int)((a.Main.S.Flags & (ModModule.SF_LOOP | ModModule.SF_BIDI)) != 0
                            ? a.Main.S.LoopStart : a.Main.S.Length);
                }
                break;
            case 0xA:   // volume slide
                dat = uni.GetByte();
                if (tick != 0)
                    DoVolSlide(a, dat);
                break;
            case 0xB:   // position jump
                dat = uni.GetByte();
                DoPositionJump(tick, dat);
                break;
            case 0xC:   // set volume
                dat = uni.GetByte();
                if (tick != 0)
                    break;
                if (dat == 0xFF)
                    a.ANote = dat = 0;   // note cut
                else if (dat > 64)
                    dat = 64;
                a.TmpVolume = dat;
                break;
            case 0xD:   // pattern break
                dat = uni.GetByte();
                DoPatternBreak(tick, dat);
                break;
            case 0xE:
                DoEEffects(tick, a, channel, uni.GetByte());
                break;
            case 0xF:   // speed or tempo
                dat = uni.GetByte();
                if (tick != 0 || patdly2 != 0)
                    break;
                if (extspd && dat >= mod.BpmLimit)
                    bpm = dat;
                else if (dat != 0)
                {
                    sngspd = (ushort)(dat >= mod.BpmLimit ? mod.BpmLimit - 1 : dat);
                    vbtick = 0;
                }
                break;
        }
    }

    void DoArpeggio(ushort tick, Control a)
    {
        byte note = a.Main.Note;
        if (a.ArpMem != 0)
        {
            // MOD style: N, N+x, N+y
            switch (tick % 3)
            {
                case 1:
                    note += (byte)(a.ArpMem >> 4);
                    break;
                case 2:
                    note += (byte)(a.ArpMem & 0xf);
                    break;
            }
            a.Main.Period = GetPeriod((ushort)(note << 1), a.Speed);
            a.OwnPer = 1;
        }
    }

    void DoToneSlide(ushort tick, Control a)
    {
        if (a.Main.FadeVol == 0)
            a.Main.Kick = a.Main.Kick == KICK_NOTE ? KICK_NOTE : KICK_KEYOFF;
        else
            a.Main.Kick = a.Main.Kick == KICK_NOTE ? KICK_ENV : KICK_ABSENT;

        if (tick != 0)
        {
            int dist = a.Main.Period - a.WantedPeriod;
            if (dist == 0 || a.PortSpeed > Math.Abs(dist))
                a.TmpPeriod = a.Main.Period = a.WantedPeriod;
            else if (dist > 0)
            {
                a.TmpPeriod -= a.PortSpeed;
                a.Main.Period -= a.PortSpeed;
            }
            else
            {
                a.TmpPeriod += a.PortSpeed;
                a.Main.Period += a.PortSpeed;
            }
        }
        else
            a.TmpPeriod = a.Main.Period;
        a.OwnPer = 1;
    }

    static readonly byte[] VibratoTable =
    {
        0, 24, 49, 74, 97, 120, 141, 161, 180, 197, 212, 224, 235, 244, 250, 253,
        255, 253, 250, 244, 235, 224, 212, 197, 180, 161, 141, 120, 97, 74, 49, 24,
    };

    void DoVibrato(ushort tick, Control a)
    {
        if (tick == 0)
            return;
        byte q = (byte)((a.VibPos >> 2) & 0x1f);
        ushort temp = 0;
        switch (a.WaveControl & 3)
        {
            case 0:   // sine
                temp = VibratoTable[q];
                break;
            case 1:   // ramp down
                q <<= 3;
                if (a.VibPos < 0)
                    q = (byte)(255 - q);
                temp = q;
                break;
            case 2:   // square
                temp = 255;
                break;
            case 3:   // random
                temp = (ushort)random.GetRandom(256);
                break;
        }
        temp *= a.VibDepth;
        temp >>= 7;
        temp <<= 2;
        if (a.VibPos >= 0)
            a.Main.Period = (ushort)(a.TmpPeriod + temp);
        else
            a.Main.Period = (ushort)(a.TmpPeriod - temp);
        a.OwnPer = 1;
        a.VibPos += (sbyte)a.VibSpd;
    }

    void DoTremolo(ushort tick, Control a)
    {
        byte dat = uni.GetByte();
        if (tick == 0)
        {
            if ((dat & 0x0f) != 0)
                a.TrmDepth = (byte)(dat & 0xf);
            if ((dat & 0xf0) != 0)
                a.TrmSpd = (byte)((dat & 0xf0) >> 2);
        }
        if (a.Main.Period == 0)
            return;
        byte q = (byte)((a.TrmPos >> 2) & 0x1f);
        ushort temp = 0;
        switch ((a.WaveControl >> 4) & 3)
        {
            case 0:
                temp = VibratoTable[q];
                break;
            case 1:
                q <<= 3;
                if (a.TrmPos < 0)
                    q = (byte)(255 - q);
                temp = q;
                break;
            case 2:
                temp = 255;
                break;
            case 3:
                temp = (ushort)random.GetRandom(256);
                break;
        }
        temp *= a.TrmDepth;
        temp >>= 6;
        if (a.TrmPos >= 0)
        {
            a.Volume = (short)(a.TmpVolume + temp);
            if (a.Volume > 64)
                a.Volume = 64;
        }
        else
        {
            a.Volume = (short)(a.TmpVolume - temp);
            if (a.Volume < 0)
                a.Volume = 0;
        }
        a.OwnVol = 1;
        if (tick != 0)
            a.TrmPos += (sbyte)a.TrmSpd;
    }

    static void DoVolSlide(Control a, byte dat)
    {
        if ((dat & 0xf) != 0)
        {
            a.TmpVolume -= (short)(dat & 0x0f);
            if (a.TmpVolume < 0)
                a.TmpVolume = 0;
        }
        else
        {
            a.TmpVolume += (short)(dat >> 4);
            if (a.TmpVolume > 64)
                a.TmpVolume = 64;
        }
    }

    // DoPTEffectB (with looping allowed, as UQM sets it)
    void DoPositionJump(ushort tick, byte dat)
    {
        if (tick != 0 || patdly2 != 0)
            return;
        // Vincent Voois's trick in "Universal Bolero"
        if (dat == sngpos && patbrk == patpos)
            return;
        if (sngpos == mod.NumPositions - 1)
            volume = (short)(mod.InitVolume > 128 ? 128 : mod.InitVolume);
        sngpos = dat;
        posjmp = 2;
        patpos = 0;
    }

    // DoPTEffectD
    void DoPatternBreak(ushort tick, byte dat)
    {
        if (tick != 0 || patdly2 != 0)
            return;
        // UQM reads the order list past its end after a jump past the song
        // in the same row; every MOD pattern has 64 rows either way.
        int pattern = PositionPattern(sngpos);
        if (pattern != LAST_PATTERN && dat > mod.PatternRows[pattern])
            dat = (byte)mod.PatternRows[pattern];
        patbrk = dat;
        if (posjmp == 0)
        {
            if (sngpos == mod.NumPositions - 1 && dat != 0 && loop)
            {
                sngpos = 0;
                posjmp = 2;
            }
            else
                posjmp = 3;
        }
    }

    void DoEEffects(ushort tick, Control a, int channel, byte dat)
    {
        byte nib = (byte)(dat & 0xf);
        switch (dat >> 4)
        {
            case 0x0:   // the hardware filter: not supported
                break;
            case 0x1:   // fine portamento up
                if (a.Main.Period != 0 && tick == 0)
                    a.TmpPeriod -= (ushort)(nib << 2);
                break;
            case 0x2:   // fine portamento down
                if (a.Main.Period != 0 && tick == 0)
                    a.TmpPeriod += (ushort)(nib << 2);
                break;
            case 0x3:
                a.Glissando = nib;
                break;
            case 0x4:   // vibrato waveform
                a.WaveControl &= 0xf0;
                a.WaveControl |= nib;
                break;
            case 0x5:   // finetune
                if (a.Main.Period != 0)
                {
                    a.Speed = ModModule.FineTune[nib];
                    a.TmpPeriod = GetPeriod((ushort)(a.Main.Note << 1), a.Speed);
                }
                break;
            case 0x6:   // pattern loop
                if (tick != 0)
                    break;
                if (nib != 0)
                {
                    if (a.PatRepCnt != 0)
                        a.PatRepCnt--;   // looping: one fewer
                    else
                        a.PatRepCnt = nib;
                    if (a.PatRepCnt != 0)
                    {
                        if (a.PatRepPos == POS_NONE)
                            a.PatRepPos = (short)(patpos - 1);
                        if (a.PatRepPos == -1)
                        {
                            patRepCrazy = 1;
                            patpos = 0;
                        }
                        else
                            patpos = (ushort)a.PatRepPos;
                    }
                    else
                        a.PatRepPos = POS_NONE;
                }
                else
                    a.PatRepPos = (short)(patpos - 1);
                break;
            case 0x7:   // tremolo waveform
                a.WaveControl &= 0x0f;
                a.WaveControl |= (byte)(nib << 4);
                break;
            case 0x8:   // panning
                if (panflag)
                {
                    if (nib <= 8)
                        nib <<= 4;
                    else
                        nib *= 17;
                    a.Main.Panning = (short)(panning[channel] = nib);
                }
                break;
            case 0x9:   // retrig (not on tick 0: no FT2 quirks)
                if (tick == 0)
                    break;
                if (nib != 0)
                {
                    if (a.Retrig == 0)
                    {
                        if (a.Main.Period != 0)
                            a.Main.Kick = KICK_NOTE;
                        a.Retrig = (sbyte)nib;
                    }
                    a.Retrig--;
                }
                break;
            case 0xa:   // fine volume up
                if (tick != 0)
                    break;
                a.TmpVolume += nib;
                if (a.TmpVolume > 64)
                    a.TmpVolume = 64;
                break;
            case 0xb:   // fine volume down
                if (tick != 0)
                    break;
                a.TmpVolume -= nib;
                if (a.TmpVolume < 0)
                    a.TmpVolume = 0;
                break;
            case 0xc:   // note cut
                if (tick >= nib)
                    a.TmpVolume = 0;
                break;
            case 0xd:   // note delay
                if (tick == 0)
                    a.Main.NoteDelay = nib;
                else if (a.Main.NoteDelay != 0)
                    a.Main.NoteDelay--;
                break;
            case 0xe:   // pattern delay
                if (tick == 0 && patdly2 == 0)
                    patdly = (byte)(nib + 1);
                break;
            case 0xf:   // invert loop: not supported
                break;
        }
    }

    static readonly ushort[] OldPeriods =
    {
        0x6b00, 0x6800, 0x6500, 0x6220, 0x5f50, 0x5c80,
        0x5a00, 0x5740, 0x54d0, 0x5260, 0x5010, 0x4dc0,
        0x4b90, 0x4960, 0x4750, 0x4540, 0x4350, 0x4160,
        0x3f90, 0x3dc0, 0x3c10, 0x3a40, 0x38b0, 0x3700,
    };

    // GetPeriod for a MOD: getoldperiod (no XM periods).
    static ushort GetPeriod(ushort note, uint speed)
    {
        if (speed == 0)
            return 4242;   // libmikmod's guard against dividing by 0
        int n = note % (2 * OCTAVE);
        int o = note / (2 * OCTAVE);
        return (ushort)(((8363L * OldPeriods[n]) >> o) / speed);
    }

    // getfrequency, not linear
    static uint GetFrequency(ushort period) =>
        (uint)(8363L * 1712L / (period != 0 ? period : 1));
}

/// <summary>
/// glibc's rand () unseeded (srandom (1), the additive feedback
/// generator), which libmikmod's getrandom draws from for the random
/// vibrato and tremolo waveforms: <c>(rand () * ceil) / (RAND_MAX + 1.0)</c>,
/// the product in a 32-bit int as gcc computes it. In UQM the sequence is
/// the process's; a decoder here starts its own.
/// </summary>
internal sealed class GlibcRandom
{
    readonly int[] r = new int[31];
    int fptr = 3, rptr = 0;

    public GlibcRandom()
    {
        // srandom_r (1): TYPE_3, degree 31, separation 3
        var state = new int[31];
        state[0] = 1;
        for (int i = 1; i < 31; i++)
        {
            long word = 16807L * state[i - 1] % 2147483647L;
            if (word < 0)
                word += 2147483647;
            state[i] = (int)word;
        }
        Array.Copy(state, r, 31);
        fptr = 3;
        rptr = 0;
        for (int i = 0; i < 310; i++)
            Next();
    }

    int Next()
    {
        // random_r: *fptr += *rptr, the result the sum shifted down by one
        unchecked
        {
            r[fptr] += r[rptr];
            int result = (int)((uint)r[fptr] >> 1);
            if (++fptr >= 31)
            {
                fptr = 0;
                ++rptr;
            }
            else if (++rptr >= 31)
                rptr = 0;
            return result;
        }
    }

    public int GetRandom(int ceil)
    {
        int product = unchecked(Next() * ceil);
        return (int)(product / (2147483647 + 1.0));
    }
}
