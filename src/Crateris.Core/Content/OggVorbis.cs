// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Gives an Ogg Vorbis file's length as The Ur-Quan Masters 0.8.0's
// decoder takes it (src/libs/sound/decoders/oggaud.c ova_Open:
// libvorbisfile's ov_time_total), Copyright Paul Reiche, Fred Ford and
// Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Buffers.Binary;

namespace Crateris.Core.Content;

/// <summary>
/// An Ogg Vorbis file's channels, rate and length, read from its pages
/// without decoding it (Godot decodes the sound itself).
/// </summary>
public sealed record OggInfo(int Channels, int SampleRate, long Samples, double Seconds)
{
    /// <summary>The length UQM's decoder gives a clip or track: <c>(float) ov_time_total (vf, -1)</c>.</summary>
    public float Length => (float)Seconds;
}

/// <summary>Reads an Ogg Vorbis file's pages for its length.</summary>
public static class OggVorbis
{
    /// <summary>
    /// The file's channels and rate (its first Vorbis identification
    /// header's) and its length as libvorbisfile's <c>ov_pcm_total</c> and
    /// <c>ov_time_total</c> give them for a seekable file: each chained
    /// link's end granule position, its Vorbis stream's last page's
    /// whatever it is (<c>_get_prev_page_serial</c>), as 0 if that's -1 or
    /// less (<c>_bisect_forward_serialno</c>'s <c>endgran&lt;0?0:endgran</c>),
    /// summed, and each over its own rate for the seconds. Pages
    /// are found as libogg finds them: by their capture pattern, with a
    /// page whose CRC doesn't match skipped. libvorbisfile also takes off a
    /// link's initial PCM offset (<c>_initial_pcmoffset</c>: samples a
    /// stream trimmed off its start), which needs every packet's block
    /// size; that is taken as 0 here (every Ogg file of both official
    /// add-ons has none: their lengths here match libvorbisfile's, as a
    /// test checks). Null if it isn't an Ogg Vorbis file (no page, or no
    /// Vorbis stream among its first link's), as <c>ov_open</c> refuses it.
    /// </summary>
    public static OggInfo? ReadInfo(ReadOnlySpan<byte> file)
    {
        int channels = 0, firstRate = 0;
        long samples = 0;
        double seconds = 0;
        // The link being read: its Vorbis stream's serial and rate, its last granule.
        uint? serial = null;
        int rate = 0;
        long lastGranule = -1;
        bool inHeaders = false;   // between a link's BOS pages
        bool any = false;

        void EndLink()
        {
            if (serial is null)
                return;
            long pcm = Math.Max(0, lastGranule);
            samples += pcm;
            seconds += rate > 0 ? (double)pcm / rate : 0;
            serial = null;
            lastGranule = -1;
        }

        int pos = 0;
        while (NextPage(file, ref pos, out var page))
        {
            bool bos = (page.HeaderType & 0x02) != 0;
            if (bos && !inHeaders)
            {
                // A new link starts (the first, or a chained one).
                EndLink();
                inHeaders = true;
            }
            if (!bos)
            {
                if (!any)
                    return null;   // the first link has no Vorbis stream
                inHeaders = false;
            }
            if (bos && serial is null && IdentificationHeader(page.Body, out int ch, out int r))
            {
                serial = page.Serial;
                rate = r;
                if (!any)
                {
                    channels = ch;
                    firstRate = r;
                    any = true;
                }
            }
            if (serial == page.Serial)
                lastGranule = page.Granule;   // the last page's, even -1 (counted as 0)
        }
        EndLink();
        return any ? new OggInfo(channels, firstRate, samples, seconds) : null;
    }

    private readonly ref struct Page
    {
        public Page(byte headerType, long granule, uint serial, ReadOnlySpan<byte> body)
        {
            HeaderType = headerType;
            Granule = granule;
            Serial = serial;
            Body = body;
        }

        public byte HeaderType { get; }
        public long Granule { get; }
        public uint Serial { get; }
        public ReadOnlySpan<byte> Body { get; }
    }

    // The next whole page with a good CRC from pos on (ogg_sync_pageseek:
    // at a capture pattern; otherwise, or on a bad CRC, it looks again from
    // the next byte).
    private static bool NextPage(ReadOnlySpan<byte> file, ref int pos, out Page page)
    {
        page = default;
        while (pos + 27 <= file.Length)
        {
            int at = file[pos..].IndexOf("OggS"u8);
            if (at < 0)
            {
                pos = file.Length;
                return false;
            }
            pos += at;
            if (pos + 27 > file.Length)
                return false;
            int segments = file[pos + 26];
            int headerLength = 27 + segments;
            if (pos + headerLength > file.Length)
                return false;
            int bodyLength = 0;
            for (int i = 0; i < segments; ++i)
                bodyLength += file[pos + 27 + i];
            if (pos + headerLength + bodyLength > file.Length)
                return false;
            var whole = file.Slice(pos, headerLength + bodyLength);
            if (file[pos + 4] != 0 || BinaryPrimitives.ReadUInt32LittleEndian(whole[22..]) != Crc(whole))
            {
                pos += 1;
                continue;
            }
            page = new Page(whole[5], BinaryPrimitives.ReadInt64LittleEndian(whole[6..]),
                BinaryPrimitives.ReadUInt32LittleEndian(whole[14..]), whole[headerLength..]);
            pos += headerLength + bodyLength;
            return true;
        }
        return false;
    }

    // The Vorbis identification header (packet type 1, "vorbis", version 0,
    // channels, rate), the BOS page's first packet.
    private static bool IdentificationHeader(ReadOnlySpan<byte> body, out int channels, out int rate)
    {
        channels = rate = 0;
        if (body.Length < 16 || body[0] != 1 || !body[1..7].SequenceEqual("vorbis"u8))
            return false;
        if (BinaryPrimitives.ReadUInt32LittleEndian(body[7..]) != 0)
            return false;
        channels = body[11];
        uint r = BinaryPrimitives.ReadUInt32LittleEndian(body[12..]);
        if (channels < 1 || r < 1 || r > int.MaxValue)
            return false;
        rate = (int)r;
        return true;
    }

    // libogg's page checksum: CRC-32 with polynomial 0x04c11db7, not
    // reflected, initial 0, over the page with its CRC field as zeros.
    private static readonly uint[] CrcTable = MakeCrcTable();

    private static uint[] MakeCrcTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; ++i)
        {
            uint r = i << 24;
            for (int j = 0; j < 8; ++j)
                r = (r & 0x80000000) != 0 ? (r << 1) ^ 0x04c11db7 : r << 1;
            t[i] = r;
        }
        return t;
    }

    private static uint Crc(ReadOnlySpan<byte> page)
    {
        uint crc = 0;
        for (int i = 0; i < page.Length; ++i)
        {
            byte b = i is >= 22 and < 26 ? (byte)0 : page[i];
            crc = (crc << 8) ^ CrcTable[(crc >> 24) ^ b];
        }
        return crc;
    }
}
