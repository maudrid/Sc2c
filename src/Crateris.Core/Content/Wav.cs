// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Reads WAVE files as The Ur-Quan Masters 0.8.0's decoder does
// (src/libs/sound/decoders/wav.c wava_Open and wava_Decode;
// decoder.c SoundDecoder_DecodeAll), Copyright Paul Reiche, Fred Ford and
// Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Buffers.Binary;

namespace Crateris.Core.Content;

/// <summary>
/// A WAVE sound decoded whole, as UQM's sound banks hold them: its PCM
/// bytes as the file has them (8-bit samples unsigned, 16-bit signed
/// little-endian), mono or stereo, at its own rate.
/// </summary>
public sealed class WavSound
{
    internal WavSound(int channels, int bitsPerSample, int blockAlign, int frequency, byte[] data, float length)
    {
        Channels = channels;
        BitsPerSample = bitsPerSample;
        BlockAlign = blockAlign;
        Frequency = frequency;
        Data = data;
        Length = length;
    }

    /// <summary>1 or 2.</summary>
    public int Channels { get; }

    /// <summary>The header's bits a sample; UQM plays 8 as unsigned bytes and anything else as 16-bit samples.</summary>
    public int BitsPerSample { get; }

    /// <summary>Whether the samples are 8-bit (unsigned); else 16-bit, as UQM picks the format.</summary>
    public bool Is8Bit => BitsPerSample == 8;

    /// <summary>The bytes of one sample frame (every channel's sample), the header's block align.</summary>
    public int BlockAlign { get; }

    /// <summary>Sample frames a second.</summary>
    public int Frequency { get; }

    /// <summary>The PCM bytes, whole frames only.</summary>
    public byte[] Data { get; }

    /// <summary>How many sample frames it has.</summary>
    public int Frames => Data.Length / BlockAlign;

    /// <summary>Its length in seconds as UQM's decoder gives it: the data chunk's frames over the rate (by the header, even if the file ends sooner).</summary>
    public float Length { get; }

    private const uint RiffId = 0x46464952;   // "RIFF"
    private const uint WaveId = 0x45564157;   // "WAVE"
    private const uint FmtId = 0x20746D66;    // "fmt "
    private const uint DataId = 0x61746164;   // "data"

    // The decoder's buffer (_GetSoundBankData's SoundDecoder_Load (..., 4096, ...)) and DecodeAll's growth step.
    private const long DecodeBuffer = 4096;

    /// <summary>
    /// Reads a WAVE file as <c>wava_Open</c> and <c>SoundDecoder_DecodeAll</c>
    /// do, or returns null where UQM's decoder refuses it. The chunks are
    /// walked as long as the RIFF header's size (rounded up to even, less
    /// the 4 bytes of "WAVE") says there are more, each chunk's size
    /// rounded up to even (a chunk header that can't be read fails the
    /// file); "fmt " is read (its first 16 bytes), the last "data" chunk
    /// kept. With no data (or an empty one), a format other than PCM (1),
    /// or other than 1 or 2 channels, it's refused. The data is then read
    /// in whole frames up to the chunk's size or the file's end, whichever
    /// comes first, as <c>SoundDecoder_DecodeAll</c> reads it: into a
    /// 4,096-byte buffer grown only when full, so with a block align that
    /// doesn't divide 4,096 only the frames that fit in the first 4,096
    /// bytes (none with one over 4,096). A block align of 0, which would
    /// divide by zero in UQM, is refused too.
    /// </summary>
    public static WavSound? Read(ReadOnlySpan<byte> file)
    {
        long pos = 0;
        if (!ReadU32(file, ref pos, out uint id) || !ReadU32(file, ref pos, out uint size) || !ReadU32(file, ref pos, out uint type))
            return null;
        if (id != RiffId || type != WaveId)
            return null;

        bool haveFormat = false;
        ushort format = 0, channels = 0, blockAlign = 0, bits = 0;
        uint rate = 0, dataSize = 0;
        long dataOffset = 0;
        // dataLeft = ((fileHdr.size + 1) & ~1) - 4, in 32-bit unsigned sums, into a long.
        for (long dataLeft = unchecked(((size + 1) & ~1u) - 4); dataLeft > 0;)
        {
            if (!ReadU32(file, ref pos, out uint chunkId) || !ReadU32(file, ref pos, out uint chunkSize))
                return null;
            if (chunkId == FmtId)
            {
                if (!ReadU16(file, ref pos, out format) || !ReadU16(file, ref pos, out channels)
                    || !ReadU32(file, ref pos, out rate) || !ReadU32(file, ref pos, out _)
                    || !ReadU16(file, ref pos, out blockAlign) || !ReadU16(file, ref pos, out bits))
                    return null;
                haveFormat = true;
                pos += unchecked(chunkSize - 16);   // uio_fseek (fp, chunkHdr.size - 16, SEEK_CUR)
            }
            else
            {
                if (chunkId == DataId)
                {
                    dataSize = chunkSize;
                    dataOffset = pos;
                }
                pos += chunkSize;
            }
            pos += chunkSize & 1;   // the 2-align
            dataLeft -= unchecked(((chunkSize + 1) & ~1u) + 8);
        }

        if (dataSize == 0 || dataOffset == 0)
            return null;
        if (!haveFormat || format != 1)
            return null;
        if (channels != 1 && channels != 2)
            return null;
        if (blockAlign == 0)
            return null;

        uint maxFrames = dataSize / blockAlign;
        long available = Math.Max(0, file.Length - dataOffset) / blockAlign;
        // SoundDecoder_DecodeAll: a 4,096-byte buffer, grown by 4,096 only
        // once it's full; each wava_Decode reads as many whole frames as fit
        // in what's left of it (and the chunk and file have), and a read of
        // none ends it. So with a block align that doesn't divide 4,096 only
        // the first buffer's frames are kept (none if it's over 4,096).
        long bufferSize = DecodeBuffer, decoded = 0, frames = 0;
        while (true)
        {
            if (decoded >= bufferSize)
                bufferSize += DecodeBuffer;
            long n = Math.Min((bufferSize - decoded) / blockAlign, Math.Min(maxFrames, available) - frames);
            if (n <= 0)
                break;
            frames += n;
            decoded += n * blockAlign;
        }
        // Where the file ends before the data's start, uio's seek stops at the end and nothing is read.
        var data = frames == 0 ? Array.Empty<byte>() : file.Slice((int)dataOffset, (int)decoded).ToArray();
        return new WavSound(channels, bits, blockAlign, (int)rate, data, (float)maxFrames / rate);
    }

    private static bool ReadU32(ReadOnlySpan<byte> file, ref long pos, out uint value)
    {
        value = 0;
        if (pos < 0 || pos + 4 > file.Length)
            return false;
        value = BinaryPrimitives.ReadUInt32LittleEndian(file[(int)pos..]);
        pos += 4;
        return true;
    }

    private static bool ReadU16(ReadOnlySpan<byte> file, ref long pos, out ushort value)
    {
        value = 0;
        if (pos < 0 || pos + 2 > file.Length)
            return false;
        value = BinaryPrimitives.ReadUInt16LittleEndian(file[(int)pos..]);
        pos += 2;
        return true;
    }
}
