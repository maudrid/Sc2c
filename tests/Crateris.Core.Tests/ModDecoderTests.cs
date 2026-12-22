// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Crateris.Core.Audio;

namespace Crateris.Core.Tests;

/// <summary>
/// A module played by <see cref="ModDecoder"/> as golden/music.c plays it
/// with UQM's libmikmod (music.json, music-cases.json): the PCM's hashes,
/// where the song ends and where looping starts it again. PCM is hashed
/// as it is decoded, a buffer at a time, so no module is held whole.
/// </summary>
internal static class MusicRecording
{
    private const int SegmentFrames = 10 * ModDecoder.Frequency;

    /// <summary>
    /// Plays <paramref name="file"/> as the recording says and returns what
    /// differs from it (empty: nothing).
    /// </summary>
    public static List<string> Check(string name, byte[] file, JsonElement expected)
    {
        var problems = new List<string>();
        var decoder = ModDecoder.Load(file);
        bool loaded = expected.GetProperty("loaded").GetBoolean();
        if (!loaded || decoder is null)
        {
            if (loaded != (decoder is not null))
                problems.Add($"{name}: loads {decoder is not null}, UQM's {loaded}");
            return problems;
        }
        long? eof = expected.GetProperty("eof").ValueKind == JsonValueKind.Null ? null : expected.GetProperty("eof").GetInt64();
        long frames = expected.GetProperty("frames").GetInt64();
        var buffer = new short[ModDecoder.BufferFrames * 2];

        // Not looping: the song gives eof frames, then nothing.
        if (eof is { } end)
        {
            using var first = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long done = 0;
            int n;
            while ((n = decoder.Decode(buffer)) > 0)
            {
                first.AppendData(MemoryMarshal.AsBytes(buffer.AsSpan(0, n * 2)));
                done += n;
                if (done > end)
                    break;
            }
            if (done != end)
                problems.Add($"{name}: not looping, {(done > end ? "more than" : "")} {done} frames, UQM's {end}");
            else
            {
                if (Hex(first.GetHashAndReset()) != expected.GetProperty("first_pass_sha256").GetString())
                    problems.Add($"{name}: not looping, its PCM differs from UQM's");
                if (decoder.Decode(buffer) != 0)
                    problems.Add($"{name}: after its end the stream gives more");
                if (decoder.Ends != 1)
                    problems.Add($"{name}: not looping, {decoder.Ends} ends");
            }
        }

        // Looping: the recording's frames, with its ends and restarts.
        decoder = ModDecoder.Load(file)!;
        decoder.Looping = true;
        using var whole = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var segment = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var segments = new List<string>();
        var ends = new List<long>();
        var restarts = new List<long>();
        long played = 0, inSegment = 0;
        while (played < frames)
        {
            int got = decoder.Decode(buffer);
            if (decoder.Ends > ends.Count)
                ends.Add(decoder.LastEndFrame);
            if (decoder.Restarts > restarts.Count)
                restarts.Add(decoder.LastRestartFrame);
            if (got != ModDecoder.BufferFrames)
            {
                problems.Add($"{name}: looping, a buffer of {got} frames at {played}");
                return problems;
            }
            int take = (int)Math.Min(got, frames - played);
            for (int at = 0; at < take;)
            {
                int part = (int)Math.Min(take - at, SegmentFrames - inSegment);
                var bytes = MemoryMarshal.AsBytes(buffer.AsSpan(at * 2, part * 2));
                whole.AppendData(bytes);
                segment.AppendData(bytes);
                inSegment += part;
                at += part;
                if (inSegment == SegmentFrames)
                {
                    segments.Add(Hex(segment.GetHashAndReset())[..16]);
                    inSegment = 0;
                }
            }
            played += take;
        }
        if (inSegment > 0)
            segments.Add(Hex(segment.GetHashAndReset())[..16]);
        // (The recorder keeps the first 64 ends and 256 restarts.)
        var wantEnds = expected.GetProperty("ends").Longs();
        var wantRestarts = expected.GetProperty("restarts").Longs();
        if (!ends.Take(64).SequenceEqual(wantEnds))
            problems.Add($"{name}: ends at {string.Join(",", ends.Take(8))}, UQM's {string.Join(",", wantEnds.Take(8))}");
        if (!restarts.Take(256).SequenceEqual(wantRestarts))
            problems.Add($"{name}: restarts at {string.Join(",", restarts.Take(8))}, UQM's {string.Join(",", wantRestarts.Take(8))}");
        if (Hex(whole.GetHashAndReset()) != expected.GetProperty("sha256").GetString())
        {
            var want = expected.GetProperty("segments").EnumerateArray().Select(s => s.GetString()).ToList();
            int firstBad = Enumerable.Range(0, Math.Min(want.Count, segments.Count)).FirstOrDefault(i => want[i] != segments[i], -1);
            problems.Add($"{name}: looping, its PCM differs from UQM's, first in the 10 s from {firstBad * 10} s");
        }
        return problems;
    }

    private static string Hex(byte[] hash) => Convert.ToHexString(hash).ToLowerInvariant();
}

/// <summary>The MOD decoder (stage 6c item 2) on modules of the recorder's own (music-cases.json).</summary>
[Trait("Topic", "music")]
public class ModDecoderTests
{
    private static readonly JsonElement Cases = Golden.Load("music-cases").GetProperty("cases");

    private static byte[] Module(string name) => Convert.FromBase64String(
        Cases.EnumerateArray().Single(c => c.GetProperty("name").GetString() == name).GetProperty("module").GetString()!);

    public static IEnumerable<object[]> CaseNames() =>
        Golden.Load("music-cases").GetProperty("cases").EnumerateArray().Select(c => new object[] { c.GetProperty("name").GetString()! });

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void EachCasePlaysAsUqmsLibmikmodPlaysIt(string name)
    {
        var expected = Cases.EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);
        var problems = MusicRecording.Check(name, Module(name), expected);
        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    [Fact]
    public void TheCasesCoverWhatTheyAreFor()
    {
        // Every ProTracker effect and every extended one is in the effects case.
        byte[] mod = Module("effects");
        var effects = new HashSet<int>();
        var extended = new HashSet<int>();
        int patterns = mod.AsSpan(952, 128).ToArray().Max() + 1;
        for (int i = 0; i < patterns * 64 * 4; i++)
        {
            int at = 1084 + i * 4;
            int effect = mod[at + 2] & 0xF, param = mod[at + 3];
            effects.Add(effect);
            if (effect == 0xE)
                extended.Add(param >> 4);
        }
        Assert.Equal(Enumerable.Range(0, 16), effects.Order());
        // Every extended one but EFx (invert loop, which libmikmod ignores).
        Assert.Superset(Enumerable.Range(0, 15).ToHashSet(), extended);
        // Some songs never end, some loop.
        Assert.Contains(Cases.EnumerateArray(), c => c.GetProperty("loaded").GetBoolean() && c.GetProperty("eof").ValueKind == JsonValueKind.Null);
        Assert.Contains(Cases.EnumerateArray(), c => c.GetProperty("loaded").GetBoolean() && c.GetProperty("restarts").GetArrayLength() > 1);
    }

    [Fact]
    public void ABufferHoldsAThousandAndTwentyFourFrames()
    {
        var decoder = ModDecoder.Load(Module("mk_bang"))!;
        Assert.Throws<ArgumentException>(() => decoder.Decode(new short[ModDecoder.BufferFrames * 2 - 1]));
        Assert.Equal(ModDecoder.BufferFrames, decoder.Decode(new short[ModDecoder.BufferFrames * 2 + 6]));
        Assert.Equal(ModDecoder.BufferFrames, decoder.FramesDecoded);
    }

    [Fact]
    public void WhatIsntAModuleLoadsAsNothing()
    {
        Assert.Null(ModDecoder.Load(Array.Empty<byte>()));
        Assert.Null(ModDecoder.Load(new byte[1083]));
        var it = new byte[2000];
        "IMPM"u8.CopyTo(it);
        Assert.Null(ModDecoder.Load(it));
        // More than 8 channels (libmikmod's New Note Actions, not ported),
        // up to the 99 a two-digit signature says, with or without patterns.
        foreach (string signature in new[] { "9CHN", "10CH", "65CH", "99CH", "16CN" })
        {
            var header = new byte[1084];
            header[950] = 1;
            System.Text.Encoding.ASCII.GetBytes(signature).CopyTo(header, 1080);
            Assert.Null(ModDecoder.Load(header));
            Assert.Null(ModDecoder.Load(header.Concat(new byte[64 * 4 * 99 * 2]).ToArray()));
        }
        // A module cut anywhere loads or doesn't, but never throws.
        byte[] mod = Module("effects");
        for (int length = 0; length < mod.Length; length += 97)
            ModDecoder.Load(mod[..length])?.Decode(new short[ModDecoder.BufferFrames * 2]);
    }
}

/// <summary>The MOD decoder on every module of the UQM content (music.json).</summary>
[Trait("Topic", "music")]
public class ModContentTests
{
    [ContentFact]
    public void EveryModulePlaysAsUqmsLibmikmodPlaysIt()
    {
        var expected = Golden.Load("music").GetProperty("modules");
        var modules = TestContent.With(package => package.Files
            .Where(f => f.EndsWith(".mod", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => (Path: f, Bytes: package.ReadFile(f))).ToList());
        Assert.Equal(63, modules.Count);
        Assert.Equal(expected.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal), modules.Select(m => m.Path));
        var problems = new System.Collections.Concurrent.ConcurrentBag<string>();
        Parallel.ForEach(modules.Sample(), new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount / 2) }, m =>
        {
            foreach (string p in MusicRecording.Check(m.Path, m.Bytes, expected.GetProperty(m.Path)))
                problems.Add(p);
        });
        Assert.True(problems.IsEmpty, string.Join("\n", problems.Order(StringComparer.Ordinal)));
    }

    // The modules whose songs jump back before they end: they never do
    // (in ten minutes, golden/music.c), so they never loop either.
    private static readonly string[] NeverEnding =
    {
        "base/comm/melnorme/melnorme.mod", "base/comm/orz/orz.mod", "base/comm/pkunk/pkunk.mod",
        "base/comm/shofixti/shofixti.mod", "base/comm/slylandro/slylandro.mod", "base/comm/supox/supox.mod",
        "base/comm/syreen/syreen.mod", "base/comm/umgah/umgah.mod", "base/comm/urquan/urquan.mod",
        "base/cutscene/ending/victoryf.mod", "base/cutscene/intro/introx.mod", "base/nav/orbit.mod",
    };

    [Fact]
    public void TwelveModulesNeverEndAndTheRestLoopFromTheirEnd()
    {
        var modules = Golden.Load("music").GetProperty("modules").EnumerateObject().ToList();
        Assert.Equal(NeverEnding, modules.Where(m => m.Value.GetProperty("eof").ValueKind == JsonValueKind.Null).Select(m => m.Name));
        Assert.All(modules, m =>
        {
            var restarts = m.Value.GetProperty("restarts").Longs();
            if (NeverEnding.Contains(m.Name))
                Assert.Empty(restarts);
            else
                Assert.Equal(m.Value.GetProperty("eof").GetInt64(), restarts[0]);
        });
    }
}
