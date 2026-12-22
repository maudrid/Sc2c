// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;

namespace Crateris.Core.Comm;

/// <summary>
/// A piece of a talk's line, as the script gave it to UQM's track player
/// (stage 6c item 8; <see cref="TalkView.Parts"/>): with one clip and not
/// <see cref="Spliced"/>, a track (SpliceTrack with a name: the line's own,
/// or one joined to it after spliced words); with none, text appended to
/// the track before it (SpliceTrack without a name: a captain's name); if
/// <see cref="Spliced"/>, clips spliced onto it with their text, no page
/// break (SpliceMultiTrack: a number's words). <see cref="Length"/> is how
/// much of the line's text is its own, in UTF-8 bytes, the parts' texts
/// following one another through the line.
/// </summary>
public sealed record LinePart(IReadOnlyList<string> Clips, int Length, bool Spliced = false)
{
    /// <summary>A track with its text.</summary>
    public static LinePart Track(string clip, string text) => new(new[] { clip }, Encoding.UTF8.GetByteCount(text));

    /// <summary>Text appended to the last track.</summary>
    public static LinePart Appended(string text) => new(Array.Empty<string>(), Encoding.UTF8.GetByteCount(text));

    /// <summary>Clips spliced onto the last track, with their text.</summary>
    public static LinePart SplicedOn(IReadOnlyList<string> clips, string text) => new(clips, Encoding.UTF8.GetByteCount(text), true);

    public bool Equals(LinePart? other) =>
        other is not null && Length == other.Length && Spliced == other.Spliced && Clips.SequenceEqual(other.Clips);

    public override int GetHashCode() => HashCode.Combine(Clips.Count, Length, Spliced);
}
