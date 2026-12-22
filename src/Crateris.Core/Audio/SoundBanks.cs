// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;

namespace Crateris.Core.Audio;

/// <summary>
/// The effects' banks from the client's content (stage 6c item 6): each
/// SNDRES bank loaded as UQM loads it (<see cref="SoundData.SoundBank"/>)
/// the first time it's asked for, and kept; a bank the content hasn't got
/// (or whose sounds don't load, or aren't WAVs) plays nothing.
/// </summary>
public sealed class SoundBanks : IEffectBanks
{
    private readonly ContentPackage _package;
    private readonly Dictionary<string, IReadOnlyList<WavSound>?> _banks = new(StringComparer.Ordinal);

    public SoundBanks(ContentPackage package) => _package = package;

    /// <summary>The bank's sounds, or null if it has none.</summary>
    public IReadOnlyList<WavSound>? Bank(string bank)
    {
        if (!_banks.TryGetValue(bank, out var sounds))
        {
            try
            {
                sounds = SoundData.SoundBank(_package, bank);
            }
            catch (ContentPackageException)
            {
                sounds = null;   // a sound of a format the port doesn't decode: the bank plays nothing
            }
            _banks[bank] = sounds;
        }
        return sounds;
    }

    /// <summary>A sound of a bank (its index within the bank's count), or null.</summary>
    public WavSound? Sound(SoundRef sound) =>
        Bank(sound.Bank) is { } sounds && sound.Index >= 0 && sound.Index < sounds.Count ? sounds[sound.Index] : null;

    public int? Count(string bank) => Bank(bank)?.Count;

    public long Ticks(SoundRef sound) => Sound(sound) is { } wav ? TicksOf(wav) : 0;

    /// <summary>A sound's length in ticks (840 a second), rounded up.</summary>
    public static long TicksOf(WavSound wav) =>
        wav.Frequency <= 0 ? 0 : ((long)wav.Frames * MusicDirector.OneSecond + wav.Frequency - 1) / wav.Frequency;
}
