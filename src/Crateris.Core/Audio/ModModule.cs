// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Loads ProTracker modules as The Ur-Quan Masters 0.8.0's bundled
// libmikmod does (src/libs/mikmod: load_mod.c, mloader.c's
// Player_LoadGeneric, munitrk.c, mlutil.c's UniEffect and UniPTEffect,
// npertab.c, sloader.c, virtch_common.c's VC1_SampleLoad). Ported from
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
/// A sample of a module as libmikmod's software mixer holds it: signed
/// 16-bit data with the 16 "unclick" samples VC1_SampleLoad writes after
/// the loop's end (or zeros after a sample that doesn't loop).
/// </summary>
internal sealed class ModSample
{
    public uint Speed;          // the finetune's frequency (finetune[])
    public byte Volume;         // 0-64
    public ushort Flags;        // SF_* as the mixer holds it
    public uint Length;         // in samples
    public uint LoopStart;
    public uint LoopEnd;
    public short[]? Data;       // Length + 20 words, as VC1_SampleLoad allocates
}

/// <summary>
/// A module loaded as libmikmod's MOD loader and Player_LoadGeneric leave
/// it (UQM's moda_Open: up to 8 voices, not "curious"): its order list,
/// its patterns as unitrk tracks and its samples.
/// </summary>
internal sealed class ModModule
{
    // mikmod.h's sample and module flags (only those a MOD uses).
    public const ushort SF_16BITS = 0x0001;
    public const ushort SF_SIGNED = 0x0004;
    public const ushort SF_FORMATMASK = 0x003F;
    public const ushort SF_LOOP = 0x0100;
    public const ushort SF_BIDI = 0x0200;
    public const ushort SF_UST_LOOP = 0x2000;
    public const ushort UF_PANNING = 0x0400;
    public const ushort UF_NNA = 0x0008;

    public const int PAN_LEFT = 0, PAN_HALFLEFT = 64, PAN_CENTER = 128, PAN_HALFRIGHT = 192, PAN_RIGHT = 255;
    public const int PAN_SURROUND = 512;
    public const int UF_MAXCHAN = 64;
    const int OCTAVE = 12;
    const int MaxSampleHandles = 384;   // MAXSAMPLEHANDLES

    public string SongName = "";
    public ushort Flags;
    public byte NumChannels;
    public ushort NumPositions;
    public ushort NumPatterns;
    public ushort NumTracks;
    public ushort NumInstruments;
    public ushort NumSamples;
    public ushort RepeatPosition;   // reppos
    public byte InitSpeed;
    public ushort InitTempo;
    public byte InitVolume;
    public ushort BpmLimit;
    public readonly ushort[] Panning = new ushort[UF_MAXCHAN];
    public readonly byte[] ChannelVolume = new byte[UF_MAXCHAN];
    public ushort[] Positions = Array.Empty<ushort>();
    public ushort[] Patterns = Array.Empty<ushort>();     // track of each pattern's channel
    public ushort[] PatternRows = Array.Empty<ushort>();
    public byte[]?[] Tracks = Array.Empty<byte[]?>();
    public ModSample[] Samples = Array.Empty<ModSample>();

    /// <summary>finetune[] (mloader.c): each finetune's frequency.</summary>
    internal static readonly ushort[] FineTune =
    {
        8363, 8413, 8463, 8529, 8581, 8651, 8723, 8757,
        7895, 7941, 7985, 8046, 8107, 8169, 8232, 8280,
    };

    /// <summary>npertab[] (npertab.c): the MOD periods, octaves 6 to 0.</summary>
    static readonly ushort[] NotePeriods =
    {
        0x6b0, 0x650, 0x5f4, 0x5a0, 0x54c, 0x500, 0x4b8, 0x474, 0x434, 0x3f8, 0x3c0, 0x38a,
        0x358, 0x328, 0x2fa, 0x2d0, 0x2a6, 0x280, 0x25c, 0x23a, 0x21a, 0x1fc, 0x1e0, 0x1c5,
        0x1ac, 0x194, 0x17d, 0x168, 0x153, 0x140, 0x12e, 0x11d, 0x10d, 0x0fe, 0x0f0, 0x0e2,
        0x0d6, 0x0ca, 0x0be, 0x0b4, 0x0aa, 0x0a0, 0x097, 0x08f, 0x087, 0x07f, 0x078, 0x071,
        0x06b, 0x065, 0x05f, 0x05a, 0x055, 0x050, 0x04b, 0x047, 0x043, 0x03f, 0x03c, 0x038,
        0x035, 0x032, 0x02f, 0x02d, 0x02a, 0x028, 0x025, 0x023, 0x021, 0x01f, 0x01e, 0x01c,
        0x01b, 0x019, 0x018, 0x016, 0x015, 0x014, 0x013, 0x012, 0x011, 0x010, 0x00f, 0x00e,
    };

    /// <summary>
    /// Loads a module as UQM's moda_Open does (Player_LoadGeneric (reader,
    /// 8, 0)), or null where libmikmod gives none: not a MOD by its
    /// signature (or an Impulse Tracker module, which its first loader
    /// takes), a header cut short, no positions or channels. A MOD of more
    /// than 8 channels, which libmikmod plays with its New Note Actions on
    /// 8 voices, isn't supported here (null too).
    /// </summary>
    public static ModModule? Load(byte[] file)
    {
        var reader = new ModReader(file);
        // The loaders in MikMod_RegisterAllLoaders' order: load_it's test
        // comes first and takes "IMPM"; then load_mod's.
        var id = new byte[4];
        if (reader.Read(id) && id.AsSpan().SequenceEqual("IMPM"u8))
            return null;
        reader.Seek(0x438);
        if (!reader.Read(id) || !CheckType(id, out _, out _, out _))
            return null;
        reader.Seek(0);
        var mod = new ModModule
        {
            BpmLimit = 33,
            InitVolume = 128,
        };
        for (int t = 0; t < UF_MAXCHAN; t++)
        {
            mod.ChannelVolume[t] = 64;
            mod.Panning[t] = (ushort)(((t + 1) & 2) != 0 ? PAN_RIGHT : PAN_LEFT);
        }
        if (!mod.LoadMod(reader))
            return null;
        // Player_LoadGeneric: a module without panning effects gets
        // half-separated MOD panning.
        if ((mod.Flags & UF_PANNING) == 0)
            for (int t = 0; t < mod.NumChannels; t++)
                mod.Panning[t] = (ushort)(((t + 1) & 2) != 0 ? PAN_HALFRIGHT : PAN_HALFLEFT);
        if (!mod.LoadSamples(reader))
            return null;
        return mod;
    }

    // MOD_CheckType: the channels and the loader's kind by the signature.
    static bool CheckType(ReadOnlySpan<byte> id, out byte numchn, out int modtype, out bool trekker)
    {
        static bool Digit(byte b) => b >= '0' && b <= '9';
        modtype = 0;
        trekker = false;
        numchn = 0;
        if (id.SequenceEqual("M.K."u8) || id.SequenceEqual("M!K!"u8))
        {
            numchn = 4;
            return true;
        }
        if ((id[..3].SequenceEqual("FLT"u8) || id[..3].SequenceEqual("EXO"u8)) && Digit(id[3]))
        {
            modtype = 1;
            trekker = true;
            numchn = (byte)(id[3] - '0');
            return numchn == 4 || numchn == 8;
        }
        if (id.SequenceEqual("OKTA"u8) || id.SequenceEqual("CD81"u8))
        {
            modtype = 1;
            numchn = 8;
            return true;
        }
        if (id[1..].SequenceEqual("CHN"u8) && Digit(id[0]))
        {
            modtype = 1;
            numchn = (byte)(id[0] - '0');
            return true;
        }
        if ((id[2..].SequenceEqual("CH"u8) || id[2..].SequenceEqual("CN"u8)) && Digit(id[0]) && Digit(id[1]))
        {
            modtype = id[3] == 'H' ? 2 : 1;
            numchn = (byte)((id[0] - '0') * 10 + (id[1] - '0'));
            return true;
        }
        return false;
    }

    // The header as load_mod.c reads it.
    struct SampleInfo
    {
        public byte[] Name;
        public ushort Length;
        public byte FineTune;
        public byte Volume;
        public ushort RepPos;
        public ushort RepLen;
    }

    int modtype;
    bool trekker;
    SampleInfo[] sampleInfo = Array.Empty<SampleInfo>();

    // MOD_Load
    bool LoadMod(ModReader reader)
    {
        var songname = new byte[20];
        reader.Read(songname);
        sampleInfo = new SampleInfo[31];
        for (int t = 0; t < 31; t++)
        {
            var name = new byte[22];
            reader.Read(name);
            sampleInfo[t] = new SampleInfo
            {
                Name = name,
                Length = reader.ReadBigUWord(),
                FineTune = reader.ReadUByte(),
                Volume = reader.ReadUByte(),
                RepPos = reader.ReadBigUWord(),
                RepLen = reader.ReadBigUWord(),
            };
        }
        int songlength = reader.ReadUByte();
        if (songlength > 128)
            songlength = 128;
        reader.ReadUByte();   // magic1
        var positions = new byte[128];
        reader.Read(positions);
        var magic2 = new byte[4];
        reader.Read(magic2);
        if (reader.Eof)
            return false;

        InitSpeed = 6;
        InitTempo = 125;
        if (!CheckType(magic2, out NumChannels, out modtype, out trekker))
            return false;
        // maxchan 8: fewer channels than that are as many voices; more
        // would play through the New Note Actions, not ported. (Refused
        // here, before anything is sized by them: a two-digit "xxCH" says
        // up to 99, past the 64 channels libmikmod's tables hold.)
        if (NumChannels > 8)
            return false;
        if (trekker && NumChannels == 8)
            for (int t = 0; t < 128; t++)
                // a module that says FLT8 with odd orders is likely an FLT4
                if ((positions[t] & 1) != 0)
                {
                    NumChannels = 4;
                    break;
                }
        if (trekker && NumChannels == 8)
            for (int t = 0; t < 128; t++)
                positions[t] >>= 1;

        SongName = DupStr(songname, 21);
        NumPositions = (ushort)songlength;
        RepeatPosition = 0;
        NumPatterns = 0;
        for (int t = 0; t < NumPositions; t++)
            if (positions[t] > NumPatterns)
                NumPatterns = positions[t];
        // Old modules embed extra patterns: the whole list counts unless it
        // holds garbage (anything from 0x80).
        bool scan = true;
        for (int t = NumPositions; t < 128; t++)
            if (positions[t] >= 0x80)
                scan = false;
        if (scan)
            for (int t = NumPositions; t < 128; t++)
                if (positions[t] > NumPatterns)
                    NumPatterns = positions[t];
        NumPatterns++;
        NumTracks = (ushort)(NumPatterns * NumChannels);

        if (NumPositions == 0)   // AllocPositions
            return false;
        Positions = new ushort[NumPositions];
        for (int t = 0; t < NumPositions; t++)
            Positions[t] = positions[t];

        NumInstruments = NumSamples = 31;
        Samples = new ModSample[NumSamples];
        for (int t = 0; t < NumSamples; t++)
        {
            var s = sampleInfo[t];
            var q = new ModSample
            {
                Speed = FineTune[s.FineTune & 0xf],
                Volume = (byte)(s.Volume & 0x7f),
                LoopStart = (uint)s.RepPos << 1,
                Length = (uint)s.Length << 1,
                Flags = SF_SIGNED,
            };
            q.LoopEnd = q.LoopStart + ((uint)s.RepLen << 1);
            // Imago Orpheus writes MODs with 16-bit samples
            if (modtype == 2 && (s.Volume & 0x80) != 0)
                q.Flags |= SF_16BITS;
            if (s.RepLen > 2)
                q.Flags |= SF_LOOP;
            Samples[t] = q;
        }
        return LoadPatterns(reader);
    }

    // DupStr (mloader.c), strict: the name without trailing blanks, cut at
    // a NUL, control characters as '.'.
    static string DupStr(byte[] s, int len)
    {
        len = Math.Min(len, s.Length);
        while (len > 0 && (sbyte)s[len - 1] <= 0x20)
            len--;
        int t;
        for (t = 0; t < len; t++)
            if (s[t] == 0)
                break;
        len = t;
        var chars = new char[len];
        for (t = 0; t < len; t++)
            chars[t] = (sbyte)s[t] < 32 ? '.' : (char)s[t];
        return new string(chars);
    }

    // ML_LoadPatterns
    bool LoadPatterns(ModReader reader)
    {
        // AllocPatterns: numpat + 1 patterns of 64 rows (the last's tracks
        // past numtrk, so it plays nothing).
        if (NumPatterns == 0 || NumChannels == 0)
            return false;
        Patterns = new ushort[(NumPatterns + 1) * NumChannels];
        PatternRows = new ushort[NumPatterns + 1];
        int tracks = 0;
        for (int t = 0; t <= NumPatterns; t++)
        {
            PatternRows[t] = 64;
            for (int s = 0; s < NumChannels; s++)
                Patterns[t * NumChannels + s] = (ushort)tracks++;
        }
        if (NumTracks == 0)
            return false;
        Tracks = new byte[]?[NumTracks];

        var uni = new UniTrackWriter();
        int done = 0;
        if (trekker && NumChannels == 8)
        {
            // Startrekker's dual patterns: two 4-channel halves
            var patbuf = new byte[64 * 4 * 4];
            for (int t = 0; t < NumPatterns; t++)
                for (int half = 0; half < 2; half++)
                {
                    for (int s = 0; s < patbuf.Length; s++)
                        patbuf[s] = reader.ReadUByte();
                    for (int s = 0; s < 4; s++)
                        Tracks[done++] = ConvertTrack(uni, patbuf, s, 4);
                }
        }
        else
        {
            var patbuf = new byte[64 * NumChannels * 4];
            for (int t = 0; t < NumPatterns; t++)
            {
                for (int s = 0; s < patbuf.Length; s++)
                    patbuf[s] = reader.ReadUByte();
                for (int s = 0; s < NumChannels; s++)
                    Tracks[done++] = ConvertTrack(uni, patbuf, s, NumChannels);
            }
        }
        return true;
    }

    byte[] ConvertTrack(UniTrackWriter uni, byte[] patbuf, int channel, int numchn)
    {
        byte lasteffect = 0x10;   // no such effect
        uni.Reset();
        for (int t = 0; t < 64; t++)
        {
            int o = (t * numchn + channel) * 4;
            lasteffect = ConvertNote(uni, patbuf[o], patbuf[o + 1], patbuf[o + 2], patbuf[o + 3], lasteffect);
            uni.NewLine();
        }
        return uni.Dup();
    }

    // ConvertNote: a pattern cell into unitrk opcodes.
    byte ConvertNote(UniTrackWriter uni, byte a, byte b, byte c, byte d, byte lasteffect)
    {
        byte instrument = (byte)((a & 0x10) | (c >> 4));
        int period = ((a & 0xf) << 8) + b;
        byte effect = (byte)(c & 0xf);
        byte effdat = d;
        byte lastnote = 0;   // reset each call, as load_mod.c has it

        byte note = 0;
        if (period != 0)
        {
            for (note = 0; note < 7 * OCTAVE; note++)
                if (period >= NotePeriods[note])
                    break;
            if (note == 7 * OCTAVE)
                note = 0;
            else
                note++;
        }

        if (instrument != 0)
        {
            // an instrument that doesn't exist cuts the note
            if (instrument > 31 || sampleInfo[instrument - 1].Length == 0)
            {
                PtEffect(uni, 0xc, 0);
                if (effect == 0xc)
                    effect = effdat = 0;
            }
            else if (modtype == 0)
            {
                // ProTracker: a note changes the instrument...
                if (note != 0)
                    uni.Effect(UniOp.Instrument, (ushort)(instrument - 1));
                // ...an effect forces a new note...
                else if (effect != 0 || effdat != 0)
                {
                    uni.Effect(UniOp.Instrument, (ushort)(instrument - 1));
                    note = lastnote;
                }
                // ...else only the volume is set
                else
                    PtEffect(uni, 0xc, (byte)(sampleInfo[instrument - 1].Volume & 0x7f));
            }
            else
            {
                // FastTracker
                uni.Effect(UniOp.Instrument, (ushort)(instrument - 1));
                if (note == 0)
                    note = lastnote;
            }
        }
        if (note != 0)
            uni.Effect(UniOp.Note, (ushort)(note + 2 * OCTAVE - 1));

        // pattern jumps' rows are decimal
        if (effect == 0xd)
            effdat = (byte)(((effdat & 0xf0) >> 4) * 10 + (effdat & 0xf));
        // volume slides: up has priority
        if (effect == 0xa && (effdat & 0xf) != 0 && (effdat & 0xf0) != 0)
            effdat &= 0xf0;
        if (effect == 0xc && effdat > 0x40)
            effdat = 0x40;
        // an isolated 100, 200 or 300 is ignored (no porta memory in MODs)
        if (effdat == 0 && (effect == 1 || effect == 2 || effect == 3) && lasteffect < 0x10 && effect != lasteffect)
            effect = 0;

        PtEffect(uni, effect, effdat);
        if (effect == 8)
            Flags |= UF_PANNING;
        return effect;
    }

    // UniPTEffect: written only if there's an effect or data (UF_ARPMEM is
    // never set for a MOD).
    static void PtEffect(UniTrackWriter uni, byte eff, byte dat)
    {
        if (eff != 0 || dat != 0)
            uni.Effect((byte)(UniOp.PtEffect0 + eff), dat);
    }

    // ML_LoadSamples, SL_LoadSamples and VC1_SampleLoad: the samples in
    // order from where the patterns end.
    bool LoadSamples(ModReader reader)
    {
        int handles = 0;
        // SL_Load's buffer: freed after each sample and allocated again, so
        // a read cut short in a sample's first block leaves what that memory
        // held (UQM's malloc), here zeros; in a later block, the block
        // before's converted words.
        var slBuffer = new byte[2048 * 2];
        foreach (var s in Samples)
        {
            if (s.Length == 0)
                continue;
            if (handles == MaxSampleHandles)
                return false;
            handles++;
            ushort infmt = (ushort)(s.Flags & SF_FORMATMASK);
            // SL_Init
            long slRLength = s.Length;
            if ((infmt & SF_16BITS) != 0)
                slRLength >>= 1;
            // VC1_SampleLoad's reality check of the loop
            if (s.LoopEnd > s.Length)
                s.LoopEnd = s.Length;
            if (s.LoopStart >= s.LoopEnd)
                s.Flags = (ushort)(s.Flags & ~SF_LOOP);
            uint length = s.Length, loopstart = s.LoopStart, loopend = s.LoopEnd;
            var data = new short[length + 20];
            Array.Clear(slBuffer);
            // SL_LoadInternal: signed 8 or 16-bit in, signed 16-bit out
            uint left = length;
            int w = 0;
            while (left > 0)
            {
                int stodo = (int)Math.Min(left, 2048u);
                if ((infmt & SF_16BITS) != 0)
                {
                    // _mm_read_I_SWORDS: byte by byte, 0xFF past the end
                    for (int t = 0; t < stodo; t++)
                    {
                        int lo = reader.ReadUByte();
                        int hi = reader.ReadUByte();
                        slBuffer[2 * t] = (byte)lo;
                        slBuffer[2 * t + 1] = (byte)hi;
                    }
                }
                else
                {
                    reader.Read(slBuffer.AsSpan(0, stodo));
                    // widened in place from the end: each byte the high byte
                    for (int t = stodo - 1; t >= 0; t--)
                    {
                        byte v = slBuffer[t];
                        slBuffer[2 * t] = 0;
                        slBuffer[2 * t + 1] = v;
                    }
                }
                slRLength -= stodo;
                left -= (uint)stodo;
                for (int t = 0; t < stodo; t++)
                    data[w++] = (short)(slBuffer[2 * t] | (slBuffer[2 * t + 1] << 8));
            }
            // Unclick the sample: the loop's start after its end, or zeros
            if ((s.Flags & SF_LOOP) != 0)
            {
                if ((s.Flags & SF_BIDI) != 0)
                    for (int t = 0; t < 16; t++)
                        data[loopend + t] = data[loopend - t - 1];
                else
                    for (int t = 0; t < 16; t++)
                        data[loopend + t] = data[t + loopstart];
            }
            else
                for (int t = 0; t < 16; t++)
                    data[t + length] = 0;
            s.Data = data;
            s.Flags = (ushort)((s.Flags & ~SF_FORMATMASK) | infmt | SF_SIGNED | SF_16BITS);
            // SL_Exit: past what wasn't read
            if (slRLength > 0)
                reader.Seek(reader.Tell + slRLength);
        }
        return true;
    }
}

/// <summary>unitrk's opcodes (mikmod_internals.h) a MOD uses.</summary>
internal static class UniOp
{
    public const byte Note = 1;
    public const byte Instrument = 2;
    public const byte PtEffect0 = 3;   // ... PtEffect0 + 0xF = 18
    public const byte Last = 63;       // UNI_LAST (operands of anything past the MOD's are 1 or 2)
}

/// <summary>
/// munitrk.c's writing routines: a track as rows of opcodes, each row led
/// by its rep/len byte, a row equal to the one before folded into its
/// repeat count.
/// </summary>
internal sealed class UniTrackWriter
{
    byte[] buf = new byte[128];   // BUFPAGE
    int pc, tt, lastp;

    public void Reset()
    {
        tt = 0;
        pc = 1;
        lastp = 0;
        buf[0] = 0;
    }

    void Expand(int wanted)
    {
        if (pc + wanted >= buf.Length)
            Array.Resize(ref buf, buf.Length + 128);
    }

    void WriteByte(byte data)
    {
        Expand(1);
        buf[pc++] = data;
    }

    // UniEffect: an opcode and its operand (two bytes for the two-operand
    // opcodes, none of which a MOD writes).
    public void Effect(byte eff, ushort dat)
    {
        if (eff == 0 || eff >= UniOp.Last)
            return;
        WriteByte(eff);
        WriteByte((byte)dat);
    }

    public void NewLine()
    {
        int n = (buf[lastp] >> 5) + 1;
        int l = buf[lastp] & 0x1f;
        int len = pc - tt;
        if (n < 8 && len == l && buf.AsSpan(lastp + 1, len - 1).SequenceEqual(buf.AsSpan(tt + 1, len - 1)))
        {
            buf[lastp] += 0x20;
            pc = tt + 1;
        }
        else
        {
            buf[tt] = (byte)len;
            lastp = tt;
            tt = pc++;
            Expand(0);
        }
    }

    public byte[] Dup()
    {
        Expand(0);
        buf[tt] = 0;
        return buf.AsSpan(0, pc).ToArray();
    }
}

/// <summary>munitrk.c's reading routines.</summary>
internal struct UniTrackReader
{
    byte[]? track;
    int pc, end;

    /// <summary>UniFindRow: where row <paramref name="row"/> starts, or -1 past the track's end.</summary>
    public static int FindRow(byte[]? t, int row)
    {
        if (t == null)
            return -1;
        int i = 0;
        while (true)
        {
            byte c = t[i];
            if (c == 0)
                return -1;
            int l = (c >> 5) + 1;
            if (l > row)
                return i;
            row -= l;
            i += c & 0x1f;
        }
    }

    public void SetRow(byte[] t, int start)
    {
        track = t;
        pc = start + 1;
        end = start + (t[start] & 0x1f);
    }

    public byte GetByte() => pc < end ? track![pc++] : (byte)0;
}

/// <summary>
/// The module as UQM's moda_Open reads it, through uio's stdio-like calls:
/// fread's partial reads, fgetc's EOF (read as 0xFF), feof set by a read
/// past the end and cleared by a seek.
/// </summary>
internal sealed class ModReader
{
    readonly byte[] data;
    long pos;

    public ModReader(byte[] data) => this.data = data;

    public bool Eof { get; private set; }
    public long Tell => pos;

    public void Seek(long to)
    {
        pos = to;
        Eof = false;
    }

    /// <summary>fread (ptr, n, 1): copies what there is; true if all of it.</summary>
    public bool Read(Span<byte> into)
    {
        long avail = Math.Max(0, data.Length - pos);
        int n = (int)Math.Min(into.Length, avail);
        if (n > 0)
            data.AsSpan((int)pos, n).CopyTo(into);
        pos += n;
        if (n < into.Length)
        {
            Eof = true;
            return false;
        }
        return true;
    }

    /// <summary>_mm_read_UBYTE: fgetc as a byte (EOF is 0xFF).</summary>
    public byte ReadUByte()
    {
        if (pos >= data.Length || pos < 0)
        {
            Eof = true;
            return 0xFF;
        }
        return data[pos++];
    }

    public ushort ReadBigUWord()
    {
        int hi = ReadUByte();
        return (ushort)((hi << 8) | ReadUByte());
    }
}
