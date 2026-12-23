// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/libs/strings/getstr.c
// _GetConversationData, src/libs/sound/trackplayer.c GetTimeStamps),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;

namespace Crateris.Core.Content;

/// <summary>One entry of a conversation: its name (the script's phrase id), its text, its voice clip's file name, if any, and its timestamps.</summary>
public sealed class ConversationEntry
{
    private readonly byte[] _text;

    internal ConversationEntry(string name, byte[] text, string? clip, string? clipPath, string? timeStamps)
    {
        Name = name;
        _text = text;
        Clip = clip;
        ClipPath = clipPath;
        TimeStamps = timeStamps;
    }

    /// <summary>The name in its <c>#(NAME)</c> header: an alien's line in capitals, a player's phrase in lower case.</summary>
    public string Name { get; }

    /// <summary>The text's bytes as UQM keeps them: with a terminating NUL, or nothing for an entry with no lines.</summary>
    public ReadOnlySpan<byte> Raw => _text;

    /// <summary>The text (UTF-8, without the NUL).</summary>
    public string Text => _text.Length == 0 ? "" : Encoding.UTF8.GetString(_text, 0, _text.Length - 1);

    /// <summary>The voice clip named after the header (<c>commander-000.ogg</c>).</summary>
    public string? Clip { get; }

    /// <summary>
    /// The clip's path as UQM keeps it: the conversation's voice folder
    /// (<c>addons/3dovoice/commander/</c>, with the voices loaded) and the
    /// clip's name, or the name alone with no voice folder; null with no clip.
    /// </summary>
    public string? ClipPath { get; }

    /// <summary>
    /// The entry's timestamps as UQM keeps them (<c>"3304,3255\n"</c>: the
    /// rest of its line in the timestamp file, from the first character
    /// that isn't a space, tab or line end); null with none, as
    /// <c>GetStringTimeStamp</c> gives it. <see cref="Conversation.ParseTimeStamps"/> reads them.
    /// </summary>
    public string? TimeStamps { get; }
}

/// <summary>
/// A race's conversation (a CONVERSATION resource such as
/// <c>base/comm/commander/commander.txt</c>), read exactly as UQM's
/// <c>_GetConversationData</c> reads it. Entry <c>n</c> is the script's
/// phrase <c>n + 1</c> (its strings.h enum, which starts with NULL_PHRASE
/// at 0); data/conversations.json lists each script's phrases in that
/// order.
/// </summary>
public sealed class Conversation
{
    /// <summary>MAX_STRINGS: UQM stops reading at this many entries.</summary>
    public const int MaxStrings = StringTable.MaxStrings;

    private const int LineBuffer = 1024;

    private readonly ConversationEntry[] _entries;
    private readonly Dictionary<string, int> _byName = new(StringComparer.Ordinal);

    private Conversation(ConversationEntry[] entries)
    {
        _entries = entries;
        // UQM's name index keeps the first entry of a name (StringHashTable_add refuses a second).
        for (int i = 0; i < entries.Length; ++i)
            _byName.TryAdd(entries[i].Name, i);
    }

    public int Count => _entries.Length;

    /// <summary>The voice clips' folder (the CONVERSATION resource's second part), or null with none.</summary>
    public string? VoiceFolder { get; private init; }

    /// <summary>
    /// Whether it has timestamps (UQM's HAS_TIMESTAMP): a timestamp file
    /// was read, it matched every header (else UQM drops them all), and
    /// some entry has some.
    /// </summary>
    public bool HasTimeStamps { get; private init; }

    public ConversationEntry this[int index] => _entries[index];

    public IReadOnlyList<ConversationEntry> Entries => _entries;

    /// <summary>The entry with this name (GetStringByName), or -1.</summary>
    public int IndexOf(string name) => _byName.TryGetValue(name, out int i) ? i : -1;

    /// <summary>
    /// Reads a conversation as _GetConversationData does. Lines are read as
    /// fgets reads them (at most 1,023 bytes at a time, up to and including
    /// a newline). A line starting with '#' whose text after it (to any NUL)
    /// has a token between '(' and ')' delimiters (strtok) starts the next
    /// entry, named by it; the next token, up to a space, tab, newline or
    /// ')', is its voice clip; other '#' lines are dropped. Other lines are
    /// added to the current entry up to any NUL in them (lines before the
    /// first entry are dropped). Newlines and carriage returns at the end of
    /// each entry are trimmed. Reading stops at <see cref="MaxStrings"/>.
    ///
    /// With a <paramref name="voiceFolder"/>, each clip's path is the
    /// folder and the clip's name. With <paramref name="timeStamps"/> (a
    /// timestamp file's bytes), each header that starts an entry reads the
    /// file's next line (as fgets reads it); a line that starts with '#'
    /// and has the entry's name in it (the first place it's found, as
    /// strstr finds it, up to any NUL) gives the entry what follows the
    /// name and one more character (even past a NUL), from the first
    /// character that isn't a space, tab or line end, up to a NUL or the
    /// line's end (none if nothing is left, or if that place is past the
    /// line, where UQM reads past it). Any other line, or none left (where
    /// UQM reads an uninitialised buffer), drops every timestamp, and no
    /// more lines are read.
    /// </summary>
    public static Conversation Parse(ReadOnlySpan<byte> data, string? voiceFolder = null, byte[]? timeStamps = null)
    {
        var names = new List<string>();
        var clips = new List<string?>();
        var texts = new List<List<byte>?>();
        var stamps = new List<string?>();
        bool readingStamps = timeStamps is not null;
        int stampPos = 0;
        int pos = 0;
        while (pos < data.Length)
        {
            int max = Math.Min(LineBuffer - 1, data.Length - pos);
            int nl = data.Slice(pos, max).IndexOf((byte)'\n');
            int take = nl >= 0 ? nl + 1 : max;
            ReadOnlySpan<byte> chunk = data.Slice(pos, take);
            pos += take;

            if (texts.Count - 1 >= MaxStrings - 1)
                break;   // too many strings

            int nul = chunk.IndexOf((byte)0);
            ReadOnlySpan<byte> line = nul >= 0 ? chunk[..nul] : chunk;

            if (chunk[0] == '#')
            {
                // strcpy (CopyLine, CurrentLine); name = strtok (&CopyLine[1], "()");
                int at = 1;
                var name = Token(line, ref at, "()"u8);
                if (name is null)
                    continue;
                if (texts.Count > 0)
                    Trim(texts[^1]);
                names.Add(Encoding.UTF8.GetString(name.Value.Span));
                texts.Add(null);
                string? stamp = null;
                if (readingStamps)
                {
                    if (TimeStampOf(timeStamps!, ref stampPos, name.Value.Span, out stamp))
                    {
                        stamps.Add(stamp);
                    }
                    else
                    {
                        // Invalid timestamp data: all of it dropped, none read again.
                        readingStamps = false;
                        stamps.Clear();
                    }
                }
                // ts = strtok (NULL, " \t\r\n)");
                var clip = Token(line, ref at, " \t\r\n)"u8);
                clips.Add(clip is { } c ? Encoding.UTF8.GetString(c.Span) : null);
            }
            else if (texts.Count > 0)
            {
                var s = texts[^1] ??= new List<byte>();
                if (s.Count > 0)
                    s.RemoveAt(s.Count - 1);
                foreach (byte b in line)
                    s.Add(b);
                s.Add(0);
            }
        }
        if (texts.Count > 0)
            Trim(texts[^1]);
        // HAS_TIMESTAMP: the stamps were read to the end and some entry has some.
        bool hasStamps = readingStamps && stamps.Any(t => t is not null);
        return new Conversation(names.Select((n, i) =>
            new ConversationEntry(n, texts[i]?.ToArray() ?? Array.Empty<byte>(), clips[i],
                clips[i] is { } c ? (voiceFolder ?? "") + c : null,
                hasStamps ? stamps[i] : null)).ToArray())
        {
            VoiceFolder = voiceFolder,
            HasTimeStamps = hasStamps,
        };
    }

    // One header's line of the timestamp file (the "now lets check for
    // timestamp data" block): false if it's invalid or there's none left.
    private static bool TimeStampOf(byte[] file, ref int pos, ReadOnlySpan<byte> name, out string? stamp)
    {
        stamp = null;
        if (pos >= file.Length)
            return false;   // UQM reads an uninitialised buffer: taken as invalid
        // uio_fgets (TimeStampLine, sizeof (TimeStampLine), timestamp_fp):
        // the buffer holds the piece read, then a NUL.
        int max = Math.Min(LineBuffer - 1, file.Length - pos);
        int nl = Array.IndexOf(file, (byte)'\n', pos, max);
        int take = nl >= 0 ? nl - pos + 1 : max;
        ReadOnlySpan<byte> buffer = file.AsSpan(pos, take);
        pos += take;
        if (buffer[0] != '#')
            return false;
        // tsptr = strstr (TimeStampLine, name), over the C string (to a NUL).
        int nul = buffer.IndexOf((byte)0);
        int at = (nul >= 0 ? buffer[..nul] : buffer).IndexOf(name);
        if (at < 0)
            return false;
        // tsptr += strlen (name) + 1: it may pass a NUL in the line, and
        // reads on in the buffer; at the buffer's end it's the NUL fgets
        // put there (past it UQM reads what the buffer held before: taken
        // as nothing).
        int p = at + name.Length + 1;
        if (p >= buffer.Length)
            return true;
        // Past spaces, tabs and line ends; then to the next NUL.
        while (p < buffer.Length && buffer[p] is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n')
            ++p;
        var rest = buffer[p..];
        int end = rest.IndexOf((byte)0);
        if (end >= 0)
            rest = rest[..end];
        if (rest.Length > 0)
            stamp = Encoding.UTF8.GetString(rest);
        return true;
    }

    /// <summary>
    /// An entry's timestamps as numbers, as <c>GetTimeStamps</c>
    /// (<c>trackplayer.c</c>) reads them: fields between commas and line
    /// ends, each read as strtoul reads it (leading spaces, a sign, the
    /// digits; anything else ends it) and kept as a 32-bit value unless 0.
    /// A string that starts with a comma or line end has none.
    /// </summary>
    public static int[] ParseTimeStamps(string? timeStamps)
    {
        if (timeStamps is null)
            return Array.Empty<int>();
        var values = new List<int>();
        int i = 0, n = timeStamps.Length;
        static bool Delimiter(char c) => c is ',' or '\r' or '\n';
        while (i < n && !Delimiter(timeStamps[i]))
        {
            int end = i;
            while (end < n && !Delimiter(timeStamps[end]))
                ++end;
            uint value = StrToUl(timeStamps.AsSpan(i, end - i));
            if (value != 0)
                values.Add(unchecked((int)value));
            i = end;
            while (i < n && Delimiter(timeStamps[i]))
                ++i;
        }
        return values.ToArray();
    }

    // strtoul (s, NULL, 10) into a uint32: spaces, a sign, digits (saturating
    // at the unsigned long's top), negated if '-'; the low 32 bits.
    private static uint StrToUl(ReadOnlySpan<char> s)
    {
        int i = 0;
        while (i < s.Length && s[i] is ' ' or '\t' or '\n' or '\v' or '\f' or '\r')
            ++i;
        bool negative = false;
        if (i < s.Length && s[i] is '+' or '-')
        {
            negative = s[i] == '-';
            ++i;
        }
        ulong value = 0;
        bool overflow = false;
        for (; i < s.Length && s[i] is >= '0' and <= '9'; ++i)
        {
            ulong digit = (ulong)(s[i] - '0');
            if (value > (ulong.MaxValue - digit) / 10)
                overflow = true;
            else
                value = value * 10 + digit;
        }
        if (overflow)
            return uint.MaxValue;   // ULONG_MAX, its low 32 bits (the sign isn't applied)
        if (negative)
            value = unchecked(0 - value);
        return unchecked((uint)value);
    }

    /// <summary>
    /// strtok over a line: skips the delimiters at <paramref name="at"/>,
    /// takes what follows up to the next delimiter (or the end), and moves
    /// past that delimiter, as strtok overwrites it and resumes after it.
    /// </summary>
    private static ReadOnlyMemory<byte>? Token(ReadOnlySpan<byte> line, ref int at, ReadOnlySpan<byte> delimiters)
    {
        while (at < line.Length && delimiters.IndexOf(line[at]) >= 0)
            ++at;
        if (at >= line.Length)
            return null;
        int start = at;
        while (at < line.Length && delimiters.IndexOf(line[at]) < 0)
            ++at;
        var token = line[start..at].ToArray();
        if (at < line.Length)
            ++at;
        return token;
    }

    private static void Trim(List<byte>? s)
    {
        if (s is null)
            return;
        while (s.Count > 1 && s[^2] is (byte)'\n' or (byte)'\r')
            s.RemoveAt(s.Count - 2);
    }

    /// <summary>
    /// Reads a CONVERSATION resource (<c>file[:voice folder[:timestamps]]</c>,
    /// split at its first two ':'s as <c>_GetConversationData</c> splits it).
    /// The text is the base content's (stage 6 question 28: the talks are
    /// the same for everyone, with the voices or without), or with
    /// <paramref name="addonText"/> the resource's as the add-ons leave it
    /// (the voice add-on's own for six races, reworded in places to match
    /// their recordings: <see cref="Audio.VoiceClips.Words"/>); the voice
    /// folder and the timestamps are always the latter's. A timestamp file that isn't there gives none, as
    /// UQM's <c>uio_fopen</c> failing does.
    /// </summary>
    public static Conversation Load(ContentPackage package, string resourceId, bool addonText = false)
    {
        var entry = package.Resource(resourceId);
        if (entry.Type != "CONVERSATION")
            throw new ContentPackageException($"{resourceId} is {entry.Type}, not a conversation");
        string[] parts = entry.Value.Split(':', 3);
        string file = !addonText && package.BaseResources.TryGetValue(resourceId, out var baseEntry) && baseEntry.Type == "CONVERSATION"
            ? baseEntry.Value.Split(':')[0]
            : parts[0];
        string? folder = parts.Length > 1 ? parts[1] : null;
        byte[]? stamps = parts.Length > 2 && package.HasFile(parts[2]) ? package.ReadFile(parts[2]) : null;
        return Parse(package.ReadFile(file), folder, stamps);
    }
}
