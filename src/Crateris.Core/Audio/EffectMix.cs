// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/libs/sound/sfx.c:
// UpdateSoundPosition, SetChannelVolume; src/uqm/settings.c:
// PlaySoundEffect's half volume; src/libs/sound/openal/audiodrv_openal.c:
// the listener and AL_INVERSE_DISTANCE), Copyright Paul Reiche, Fred Ford
// and Toys for Bob, Inc. 1992-2002, and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Audio;

/// <summary>
/// How loud an effect plays and where (stage 6c item 6): its gain (0 to
/// 1, before the Effects bus's volume) and its pan (-1 left to 1 right).
/// Every effect plays at half volume (settings.c's PlaySoundEffect:
/// SetChannelVolume (MAX_VOLUME &gt;&gt; 1), 127/255). Without positional
/// effects (UQM's default, rule 19) it plays from straight ahead at
/// OpenAL's distance 1 (sfx.c's notPositional (0, 0, -1)): that gain,
/// centred. With them, from its place (<see cref="Of"/>: display pixels
/// from the space window's centre, CalcSoundPosition's), as sfx.c's
/// UpdateSoundPosition puts it for OpenAL (the only driver that places
/// sounds): x and y over 160 (ATTENUATION) as OpenAL's x and z, the
/// listener at the origin facing -z, a place nearer than 0.5 (MIN_DISTANCE)
/// moved out to 0.5 along its line; OpenAL's inverse distance model
/// (AL_INVERSE_DISTANCE, its reference distance and rolloff 1) scales the
/// gain by 1 over the distance, so a sound at 0.5 plays twice as loud as
/// one from the centre (the gain then 0.996, under OpenAL's AL_MAX_GAIN of
/// 1), and panned by the sine of its bearing from straight ahead (x over
/// the distance: a stereo output can't tell in front from behind).
/// </summary>
public readonly record struct EffectMix(float Gain, float Pan)
{
    /// <summary>SetChannelVolume (MAX_VOLUME &gt;&gt; 1): every effect's gain.</summary>
    public const float HalfVolume = (VoiceVolume.MaxVolume >> 1) / (float)VoiceVolume.MaxVolume;

    /// <summary>sfx.c's ATTENUATION: display pixels to OpenAL's units.</summary>
    public const float Attenuation = 160f;

    /// <summary>sfx.c's MIN_DISTANCE: the nearest a placed sound is to the listener.</summary>
    public const float MinDistance = 0.5f;

    /// <summary>An effect from straight ahead (not positional): half volume, centred.</summary>
    public static readonly EffectMix Centre = new(HalfVolume, 0);

    /// <summary>
    /// An effect at a place (display pixels from the space window's
    /// centre, x right and y down), or from straight ahead without one.
    /// A place at the centre itself (whose direction UQM's sum divides by
    /// zero to find) is taken as straight ahead at the nearest distance.
    /// </summary>
    public static EffectMix Of((int X, int Y)? place)
    {
        if (place is not var (px, py))
            return Centre;
        float x = px / Attenuation, z = py / Attenuation;
        float dist = MathF.Sqrt(x * x + z * z);
        if (dist == 0)
            return new EffectMix(HalfVolume / MinDistance, 0);
        float pan = x / dist;
        if (dist < MinDistance)
            dist = MinDistance;
        return new EffectMix(HalfVolume / dist, pan);
    }
}
