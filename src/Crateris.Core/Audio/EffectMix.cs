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
/// How loud an effect plays in each ear (stage 6c item 6): its left and
/// right gains (0 to 1, before the Effects bus's volume), and as a player
/// with Godot's panner takes them (<see cref="Gain"/>, <see cref="Pan"/>).
/// Every effect plays at half volume (settings.c's PlaySoundEffect:
/// SetChannelVolume (MAX_VOLUME &gt;&gt; 1), 127/255). Without positional
/// effects (UQM's default, rule 19, with its default mixer, mixsdl, which
/// places nothing) it plays that gain in both ears. With them, from its
/// place (<see cref="Of"/>: display pixels from the space window's centre,
/// CalcSoundPosition's), as sfx.c's UpdateSoundPosition puts it for OpenAL
/// (the only driver that places sounds): x and y over 160 (ATTENUATION) as
/// OpenAL's x and z, the listener at the origin facing -z, a place nearer
/// than 0.5 (MIN_DISTANCE) moved out to 0.5 along its line; OpenAL's
/// inverse distance model (AL_INVERSE_DISTANCE, its reference distance
/// and rolloff 1) scales the gain by 1 over the distance, so a sound at
/// 0.5 plays twice as loud as one at distance 1 (0.996, under AL_MAX_GAIN's
/// 1); and OpenAL Soft pans a mono source between the stereo speakers
/// (at -90 and +90 degrees) by constant power, each speaker's gain the
/// square root of its share, the share linear in the angle (Alc/panning.c's
/// PanningLUT, OpenAL Soft 1.14): a sound behind is panned as its mirror in
/// front (a stereo output can't tell them apart), so the right ear's share
/// is asin (x over the distance) / pi + 1/2.
/// </summary>
public readonly record struct EffectMix(float Left, float Right)
{
    /// <summary>SetChannelVolume (MAX_VOLUME &gt;&gt; 1): every effect's gain.</summary>
    public const float HalfVolume = (VoiceVolume.MaxVolume >> 1) / (float)VoiceVolume.MaxVolume;

    /// <summary>sfx.c's ATTENUATION: display pixels to OpenAL's units.</summary>
    public const float Attenuation = 160f;

    /// <summary>sfx.c's MIN_DISTANCE: the nearest a placed sound is to the listener.</summary>
    public const float MinDistance = 0.5f;

    /// <summary>An effect with positional effects off: half volume in both ears (mixsdl's).</summary>
    public static readonly EffectMix Centre = new(HalfVolume, HalfVolume);

    /// <summary>
    /// An effect not placed with positional effects on: UQM puts it at
    /// (0, 0, -1) (NotPositional, UpdateSoundPosition), straight ahead at
    /// distance 1, which OpenAL pans like any other: half volume over the
    /// square root of 2 in each ear.
    /// </summary>
    public static readonly EffectMix Ahead = new(HalfVolume * MathF.Sqrt(0.5f), HalfVolume * MathF.Sqrt(0.5f));

    /// <summary>
    /// The player's volume for Godot's panner, which keeps the sum of the
    /// ears (a mono sound at volume v and pan p comes out v (1 - p) left
    /// and v (1 + p) right): the ears' mean.
    /// </summary>
    public float Gain => (Left + Right) / 2;

    /// <summary>The panner's pan (-1 left to 1 right) giving these ears at <see cref="Gain"/>.</summary>
    public float Pan => Left + Right == 0 ? 0 : (Right - Left) / (Left + Right);

    /// <summary>
    /// An effect at a place (display pixels from the space window's
    /// centre, x right and y down), or not placed (<see cref="Ahead"/>) without one. A place at
    /// the centre itself (whose direction UQM's sum divides by zero to
    /// find) is taken as straight ahead at the nearest distance.
    /// </summary>
    public static EffectMix Of((int X, int Y)? place)
    {
        if (place is not var (px, py))
            return Ahead;
        float x = px / Attenuation, z = py / Attenuation;
        float dist = MathF.Sqrt(x * x + z * z);
        float side = dist == 0 ? 0 : Math.Clamp(x / dist, -1f, 1f);
        float gain = HalfVolume / Math.Max(dist, MinDistance);
        float right = MathF.Asin(side) / MathF.PI + 0.5f;
        return new EffectMix(gain * MathF.Sqrt(1 - right), gain * MathF.Sqrt(right));
    }
}
