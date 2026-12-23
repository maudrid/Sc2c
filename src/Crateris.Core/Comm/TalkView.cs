// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Net;
using Crateris.Core.World;

namespace Crateris.Core.Comm;

/// <summary>
/// What the player in a talk is shown, in words, until the communication
/// screen (stage 3a, item 11): who is talking (the script), the alien's
/// lines since the player's last reply (each track with what was spliced
/// into it; the visit's last talk's alone, each talk's closing lines held
/// on its own screen until they're heard: <see cref="VisitStep.StoryClosing"/>), the replies offered, and which set of replies
/// this is (<see cref="Round"/>, which a reply is sent with, so one meant
/// for a set already answered can't answer the next). Once the visit is
/// over, its closing lines with no replies (<see cref="VisitStep.Done"/>).
/// <see cref="Replier"/> is the player who answers it: everyone is shown a
/// story talk, and only they reply (decision 7); <see cref="Said"/> is the
/// reply they last chose, which the lines answer ("" before any).
/// <see cref="Sale"/> is the replier's minerals, if that reply sold them
/// (SellMinerals): the replier's client counts the hold down before the
/// lines play; everyone else's shows nothing of it. A talk sells its
/// answerer's hold, so once the replies pass to another player the sale
/// is nobody's to count.
/// <see cref="Credits"/> is the replier's Melnorme credits while the talk
/// shows them in the status area (the Melnorme's, SMM_CREDITS; null
/// otherwise), and <see cref="BioSale"/> the bio data their reply sold to
/// the Melnorme, for their cargo display to count down (stage 3b-2 item 4).
/// Sent to them by the host when it changes, as a reliable message;
/// <see cref="Protocol.NoView"/> means no talk.
/// </summary>
/// <see cref="Speakers"/> is each line's speaker (stage 3b-2 item 5): the
/// callback its NPCPhrase_cb named (the Zoq-Fot-Pik's SelectAlienZOQ and
/// SelectAlienPIK), "" for a line without one, or null when no line has
/// one; the client runs it as the line's pages play, switching the speaker
/// on the communication screen.
/// <see cref="Screen"/> is the communication screen as the talk's script
/// leaves it (the screen-change fix, protocol 31): its colour map, ambient
/// animations and talking animation as the lines start, which a screen
/// opened afresh is opened in and an open one's new lines start from
/// (what a view it never showed changed), and what the script changes on it as they play (the
/// commander's power coming back, the colours' fades, the allied
/// commander's mouth still through the scientist's report, and since
/// protocol 32 the Talking Pet's mind-control strobe, a one-shot
/// animation started); null before the talk's screen is loaded.
/// Since stage 6c item 4 (protocol 55), for the client's music and speech
/// (stage 6c items 5 and 8): <see cref="Song"/>, the music the talk whose
/// screen it is plays (<see cref="SongChosen"/>, HailAlien's: a MUSICRES
/// resource; null before its hail), and <see cref="Parts"/>, how each line
/// was put together (since protocol 56, stage 6c item 8; before, its clips
/// alone): the pieces of its text in order, each with its voice clips
/// (<see cref="LinePart"/>), from which a client with the voices works out
/// what UQM's track player would play and when; one list a line, null
/// with no lines.
public sealed record TalkView(VisitStep Step, string Script, IReadOnlyList<string> Lines, IReadOnlyList<string> Replies,
    int Round = 0, string Replier = "", string Said = "", IReadOnlyList<TalkPage>? Paging = null, MineralSale? Sale = null,
    uint? Credits = null, BioSale? BioSale = null, IReadOnlyList<string>? Speakers = null, TalkScreen? Screen = null,
    int LinesRound = -1, string? Song = null, IReadOnlyList<IReadOnlyList<LinePart>>? Parts = null)
{
    /// <summary>The most voice clips a line's part has on the wire (a number's spoken words are a handful).</summary>
    public const int MostLineClips = 64;

    /// <summary>The most parts a line has on the wire (the starbase's, with the names appended, a dozen).</summary>
    public const int MostLineParts = 256;

    /// <summary>The longest name a song or clip has on the wire.</summary>
    public const int MostSoundName = 256;

    /// <summary>The longest name a speaker's callback has on the wire.</summary>
    public const int MostSpeakerName = 64;

    /// <summary>The most paging a view carries (<see cref="Paging"/>): past it, the replier's paging isn't followed (Left's and Right's sooner: <see cref="Takes"/>).</summary>
    public const int MostPaging = 256;

    /// <summary>
    /// Whether the host takes <paramref name="page"/> after
    /// <paramref name="kept"/> of them for these lines: Left and Right
    /// repeat while held, so the last quarter is kept for the skips and
    /// the summary, which watchers then still follow.
    /// </summary>
    public static bool Takes(TalkPage page, int kept) =>
        kept < (page is TalkPage.Back or TalkPage.Forward or TalkPage.Last ? MostPaging * 3 / 4 : MostPaging);

    /// <summary>
    /// How the replier has paged these lines and their replies so far, in
    /// order, for everyone watching a story talk to follow (decision 7):
    /// empty for new lines.
    /// </summary>
    public IReadOnlyList<TalkPage> PagingSoFar => Paging ?? Array.Empty<TalkPage>();

    /// <summary>
    /// The round of the first set of replies offered after these lines (the
    /// talk's answer to the last reply said): the same while a set is
    /// offered afresh under the lines (<see cref="Talk.Reoffer"/>, audit
    /// finding F18), so they aren't played again. <see cref="Round"/> when
    /// not given.
    /// </summary>
    public int LinesSet => LinesRound < 0 ? Round : LinesRound;

    /// <summary>What the lines are: a view with other lines (or another reply said, or another reply's answer) is paged afresh.</summary>
    public string LinesKey => $"{LinesSet}\u0001{Said}\u0001{string.Join("\u0002", Lines)}";

    /// <summary>
    /// <see cref="LinesKey"/> as a number the same on every machine
    /// (FNV-1a over its UTF-8): a page is sent with the lines it was for,
    /// so one meant for lines just replaced can't page the new ones.
    /// </summary>
    public int LinesHash
    {
        get
        {
            uint h = 2166136261;
            foreach (byte b in System.Text.Encoding.UTF8.GetBytes(LinesKey))
                h = (h ^ b) * 16777619;
            return unchecked((int)h);
        }
    }

    /// <summary>
    /// The visit's end shown with no lines (a docked player leaving: they
    /// saw its closing lines on the menu): <see cref="VisitStep.Done"/>, no
    /// lines, so no speakers for them and none of the script's changes at
    /// them, the screen as its changes leave it (<see cref="TalkScreen.AfterChanges"/>).
    /// </summary>
    public TalkView Over() => this with
    {
        Step = VisitStep.Done, Lines = Array.Empty<string>(), Speakers = null, Screen = Screen?.AfterChanges(), Parts = null,
    };

    /// <summary>
    /// The view of a visit, or a story pause (stage 3c item 2), as it
    /// stands (its closing lines once it's over), or null without one.
    /// </summary>
    public static TalkView? Of(TalkSequence? visit)
    {
        if (visit is null)
            return null;
        // The last talk's, from the player's last reply in it: an earlier talk's closing lines were heard on its own screen.
        int last = visit.Talks.Count - 1;
        int eventFrom = 0, round = visit.FirstRound, before = 0;
        string said = "";
        RepliesOffered? offered = null;
        int linesRound = -1;
        bool answer = true;   // the next set offered is the answer to the last reply (not a set offered afresh)
        for (int t = 0; t < visit.Talks.Count; ++t)
        {
            var events = visit.Talks[t].Events;
            int k = 0;
            for (int i = 0; i < events.Count; ++i)
            {
                if (events[i] is ReplyChosen chosen)
                {
                    answer = true;
                    if (t != last)
                        continue;
                    eventFrom = i + 1;
                    said = offered?.Replies[chosen.Index].Text ?? "";
                }
                else if (events[i] is RepliesOffered o)
                {
                    offered = o;
                    round = visit.Talks[t].RoundOf(k++, visit.FirstRound + before);   // the game's number for the set
                    if (answer)
                        (linesRound, answer) = (round, false);
                }
            }
            before += k;
        }
        if (visit.ClosingRound is int closing)
            (round, linesRound) = (closing, linesRound < 0 || answer ? closing : linesRound);   // its closing lines' own
        var lines = new List<string>();
        var speakers = new List<string>();
        var parts = new List<List<LinePart>>();
        MineralSale? sale = null;
        World.Player? seller = null;
        if (last >= 0)
        {
            foreach (var (at, sold) in visit.Talks[last].Sales)
                if (at >= eventFrom)
                    (sale, seller) = (sold, visit.SellerOf(last, at));
            bool join = false;
            foreach (var e in visit.Talks[last].Events.Skip(eventFrom))
                AddLine(lines, speakers, parts, e, ref join);
        }
        var talk = visit.Talk;
        string script = (talk ?? visit.Talks.LastOrDefault())?.Script.Phrases.Name ?? "";
        var view = new TalkView(visit.Step, script, lines, talk?.Replies.Select(r => r.Text).ToList() ?? new List<string>(), round,
            visit.Replier.Id, said,
            // The talk sells its answerer's hold: counted down on their screen while they reply (the
            // replies passed on to another player since, nobody's).
            Sale: seller is not null && seller == visit.Replier ? sale : null, Speakers: SpeakersOf(speakers),
            Screen: last >= 0 ? TalkScreen.Of(visit.Talks[last], eventFrom, 0) : null,
            LinesRound: linesRound < 0 ? round : linesRound,
            Song: last >= 0 ? SongOf(visit.Talks[last]) : null, Parts: PartsOf(parts));
        return visit.Paging is { } paging && paging.Key == view.LinesKey ? view with { Paging = paging.Pages.ToList() } : view;
    }

    // A talk's event into the lines: a track (with its callback, its
    // speaker), or what's spliced into the last (its speaker the track's:
    // what's spliced on plays as the track's pages, the callback a line
    // without a clip names left to the track's own, as every script that
    // has callbacks gives each line a clip). A track after voiced words
    // spliced on (SpliceMultiTrack's no_page_break: the Melnorme's
    // NPCNumber between SOLD_LIFE_DATA1 and 2) joins the last line, its
    // first page appended to the last subtitle (trackplayer.c's last_sub,
    // audit finding F30); <paramref name="join"/> carries that between events.
    // Each line's parts (stage 6c items 4 and 8): its track, then what's spliced onto it and a track joined to it.
    private static void AddLine(List<string> lines, List<string> speakers, List<List<LinePart>> parts, TalkEvent e, ref bool join)
    {
        switch (e)
        {
            case LineQueued { Clip: not null } l when join && lines.Count > 0:
                lines[^1] += l.Text;
                parts[^1].Add(LinePart.Track(l.Clip, l.Text));
                join = false;
                break;
            case LineQueued { Clip: not null } l:
                lines.Add(l.Text);
                speakers.Add(l.Callback ?? "");
                parts.Add(new List<LinePart> { LinePart.Track(l.Clip, l.Text) });
                join = false;
                break;
            case LineQueued l when lines.Count > 0:
                lines[^1] += l.Text;
                parts[^1].Add(LinePart.Appended(l.Text));
                break;
            case MultiTrackQueued m when lines.Count > 0:
                string text = System.Text.Encoding.UTF8.GetString(m.TextBytes);
                lines[^1] += text;
                parts[^1].Add(LinePart.SplicedOn(m.ClipNames, text));
                join |= m.ClipNames.Count > 0;
                break;
        }
    }

    // The song a talk plays (its hail's), or null before it's hailed.
    private static string? SongOf(Talk talk)
    {
        string? song = null;
        foreach (var e in talk.Events)
            if (e is SongChosen chosen)
                song = chosen.Resource;
        return song;
    }

    // The lines' parts, or null with no lines.
    private static IReadOnlyList<IReadOnlyList<LinePart>>? PartsOf(List<List<LinePart>> parts) => parts.Count == 0 ? null : parts;

    // The lines' speakers, or null when none has one.
    private static IReadOnlyList<string>? SpeakersOf(List<string> speakers) =>
        speakers.Any(s => s.Length > 0) ? speakers : null;

    /// <summary>
    /// The view of a meeting's talk as it stands (stage 3b-1 item 10): the
    /// race's lines since its player's last reply, the replies offered (none
    /// once it's over), the round (<see cref="Meeting.Round"/>) and the reply
    /// said, its player replying (<see cref="VisitStep.Meeting"/>; an
    /// ordinary talk: nobody else is shown it). Null without a talk (a race
    /// whose talk isn't ported).
    /// </summary>
    public static TalkView? Of(Meeting? meeting)
    {
        if (meeting?.Talk is not { } talk)
            return null;
        var events = talk.Events;
        int from = 0, round = meeting.FirstRound, offers = 0;
        string said = "";
        RepliesOffered? offered = null;
        int linesRound = -1;
        bool answer = true;   // the next set offered is the answer to the last reply (not a set offered afresh)
        for (int i = 0; i < events.Count; ++i)
        {
            if (events[i] is ReplyChosen chosen)
            {
                from = i + 1;
                said = offered?.Replies[chosen.Index].Text ?? "";
                answer = true;
            }
            else if (events[i] is RepliesOffered o)
            {
                offered = o;
                round = talk.RoundOf(offers++, meeting.FirstRound);   // the game's number for the set
                if (answer)
                    (linesRound, answer) = (round, false);
            }
        }
        var lines = new List<string>();
        var speakers = new List<string>();
        var parts = new List<List<LinePart>>();
        bool join = false;
        for (int i = from; i < events.Count; ++i)
            AddLine(lines, speakers, parts, events[i], ref join);
        // The bio data the player's last reply sold (the Melnorme's), counted down on their screen.
        BioSale? bioSale = null;
        foreach (var (at, sold) in talk.BioSales)
            if (at >= from)
                bioSale = sold;
        return new TalkView(VisitStep.Meeting, talk.Script.Phrases.Name, lines,
            talk.Ended ? new List<string>() : talk.Replies.Select(r => r.Text).ToList(), round, meeting.Player.Id, said,
            Credits: talk.ShowsCredits ? meeting.Player.Ship.Hold.Credits : null, BioSale: bioSale,
            Speakers: SpeakersOf(speakers), Screen: TalkScreen.Of(talk, from), LinesRound: linesRound < 0 ? round : linesRound,
            Song: SongOf(talk), Parts: PartsOf(parts));
    }

    /// <summary>
    /// The view of an out-take's talk (the endgame plan's item 10), run on
    /// the client alone and never sent: every line it said, each line's
    /// speaker, its screen from its start, no replies.
    /// </summary>
    public static TalkView OfOutTake(Talk talk)
    {
        var lines = new List<string>();
        var speakers = new List<string>();
        var parts = new List<List<LinePart>>();
        bool join = false;
        foreach (var e in talk.Events)
            AddLine(lines, speakers, parts, e, ref join);
        return new TalkView(VisitStep.Meeting, talk.Script.Phrases.Name, lines, new List<string>(),
            Speakers: SpeakersOf(speakers), Screen: TalkScreen.Of(talk, 0), Song: SongOf(talk), Parts: PartsOf(parts));
    }

    public byte[] Encode()
    {
        var w = new WireWriter();
        w.UInt((ulong)Step + 1);
        w.String(Script);
        w.UInt((ulong)Round);
        w.String(Replier);
        w.String(Said);
        w.UInt((ulong)Lines.Count);
        foreach (var l in Lines)
            w.String(l);
        w.UInt((ulong)Replies.Count);
        foreach (var r in Replies)
            w.String(r);
        w.UInt((ulong)Math.Max(0, Round - LinesSet));   // the lines' set, rounds back (protocol 48)
        w.UInt((ulong)PagingSoFar.Count);
        foreach (var p in PagingSoFar)
            w.Byte((byte)p);
        w.Byte(Sale is null ? (byte)0 : (byte)1);
        Sale?.Encode(w);
        w.Byte(Credits is null ? (byte)0 : (byte)1);
        if (Credits is uint credits)
            w.UInt(credits);
        w.Byte(BioSale is null ? (byte)0 : (byte)1);
        BioSale?.Encode(w);
        // Each line's speaker (0 for none: every line's ""), as many as the lines.
        w.Byte(Speakers is null ? (byte)0 : (byte)1);
        if (Speakers is { } speakers)
        {
            if (speakers.Count != Lines.Count)
                throw new InvalidOperationException("a talk's view has a speaker for each line");
            foreach (var sp in speakers)
                w.String(sp);
        }
        // The screen (0 for none), its changes at the lines.
        w.Byte(Screen is null ? (byte)0 : (byte)1);
        Screen?.Encode(w, Lines.Count);
        // The song (0 for none, else 1 and its name), protocol 55, and each line's parts (0 for none, else 1 and for
        // each line its parts' count and each part's length in the line's text, whether it's spliced on, its clips'
        // count and names), protocol 56.
        w.Byte(Song is null ? (byte)0 : (byte)1);
        if (Song is { } song)
            w.String(song);
        w.Byte(Parts is null ? (byte)0 : (byte)1);
        if (Parts is { } parts)
        {
            if (parts.Count != Lines.Count)
                throw new InvalidOperationException("a talk's view has parts for each line");
            foreach (var line in parts)
            {
                w.UInt((ulong)line.Count);
                foreach (var part in line)
                {
                    w.UInt((ulong)part.Length);
                    w.Byte(part.Spliced ? (byte)1 : (byte)0);
                    w.UInt((ulong)part.Clips.Count);
                    foreach (var clip in part.Clips)
                        w.String(clip);
                }
            }
        }
        return w.Written.ToArray();
    }

    /// <summary>A view from the host; null for none (empty). A bad one is an <see cref="InvalidDataException"/>.</summary>
    public static TalkView? Decode(ReadOnlySpan<byte> data)
    {
        if (Protocol.IsNoView(data))
            return null;
        var r = new WireReader(data);
        ulong step = r.UInt();
        // Any step but the Ilwrath's fight, which is never sent.
        if (step == 0 || step - 1 > (ulong)VisitStep.StoryClosing || step - 1 == (ulong)VisitStep.IlwrathFight)
            throw new InvalidDataException("Bad talk step.");
        string script = r.String() ?? "";
        ulong round = r.UInt();
        if (round > int.MaxValue)
            throw new InvalidDataException("Bad talk round.");
        string replier = r.String() ?? "";
        string said = r.String() ?? "";
        var lines = new List<string>();
        for (ulong n = Count(r.UInt(), 1000); n > 0; --n)
            lines.Add(r.String() ?? "");
        var replies = new List<string>();
        for (ulong n = Count(r.UInt(), Talk.MaxReplies); n > 0; --n)
            replies.Add(r.String() ?? "");
        // How many rounds before this one the lines' set was (protocol 48).
        ulong linesBack = r.UInt();
        if (linesBack > round)
            throw new InvalidDataException("Bad talk lines' round.");
        ulong linesRound = round - linesBack;
        var paging = new List<TalkPage>();
        for (ulong n = Count(r.UInt(), MostPaging); n > 0; --n)
            paging.Add(r.Byte() is var p && p <= (byte)TalkPage.Last ? (TalkPage)p
                : throw new InvalidDataException($"Bad talk paging {p}."));
        var sale = r.Byte() switch
        {
            0 => null,
            1 => MineralSale.Decode(ref r),
            var b => throw new InvalidDataException($"Bad talk sale {b}."),
        };
        uint? credits = r.Byte() switch
        {
            0 => null,
            1 => r.UInt() is var c && c <= uint.MaxValue ? (uint)c : throw new InvalidDataException("Bad talk credits."),
            var b => throw new InvalidDataException($"Bad talk credits {b}."),
        };
        var bioSale = r.Byte() switch
        {
            0 => null,
            1 => BioSale.Decode(ref r),
            var b => throw new InvalidDataException($"Bad talk bio sale {b}."),
        };
        List<string>? speakers = null;
        switch (r.Byte())
        {
            case 0:
                break;
            case 1:
                speakers = new List<string>();
                for (int n = 0; n < lines.Count; ++n)
                    speakers.Add(r.String() is { Length: <= MostSpeakerName } sp ? sp
                        : throw new InvalidDataException("Bad talk speaker."));
                break;
            case var b:
                throw new InvalidDataException($"Bad talk speakers {b}.");
        }
        var screen = r.Byte() switch
        {
            0 => null,
            1 => TalkScreen.Decode(ref r, lines.Count),
            var b => throw new InvalidDataException($"Bad talk screen {b}."),
        };
        string? song = r.Byte() switch
        {
            0 => null,
            1 => SoundName(r.String()),
            var b => throw new InvalidDataException($"Bad talk song {b}."),
        };
        List<IReadOnlyList<LinePart>>? parts = null;
        switch (r.Byte())
        {
            case 0:
                break;
            case 1:
                parts = new List<IReadOnlyList<LinePart>>();
                foreach (string text in lines)
                {
                    var line = new List<LinePart>();
                    long left = System.Text.Encoding.UTF8.GetByteCount(text);
                    for (ulong k = Count(r.UInt(), MostLineParts); k > 0; --k)
                    {
                        ulong length = r.UInt();
                        if (length > (ulong)left)
                            throw new InvalidDataException("A talk's line has parts longer than it.");
                        left -= (long)length;
                        bool spliced = r.Byte() switch
                        {
                            0 => false,
                            1 => true,
                            var b => throw new InvalidDataException($"Bad talk line part {b}."),
                        };
                        var clips = new List<string>();
                        for (ulong n = Count(r.UInt(), spliced ? MostLineClips : 1); n > 0; --n)
                            clips.Add(SoundName(r.String()));
                        line.Add(new LinePart(clips, (int)length, spliced));
                    }
                    if (left != 0)
                        throw new InvalidDataException("A talk's line has parts shorter than it.");
                    parts.Add(line);
                }
                break;
            case var b:
                throw new InvalidDataException($"Bad talk line parts {b}.");
        }
        if (!r.AtEnd)
            throw new InvalidDataException("A talk has bytes after its end.");
        return new TalkView((VisitStep)(int)(step - 1), script, lines, replies, (int)round, replier, said,
            paging.Count == 0 ? null : paging, sale, credits, bioSale, speakers, screen, (int)linesRound, song, parts);
    }

    private static string SoundName(string? name) =>
        name is { Length: > 0 and <= MostSoundName } ? name : throw new InvalidDataException("Bad talk song or clip name.");

    private static ulong Count(ulong n, int most) =>
        n <= (ulong)most ? n : throw new InvalidDataException($"A talk has {n} of what it has at most {most} of.");

    public bool Same(TalkView? other) =>
        other is not null && Step == other.Step && Script == other.Script && Round == other.Round && Replier == other.Replier && Said == other.Said
        && Lines.SequenceEqual(other.Lines) && Replies.SequenceEqual(other.Replies) && PagingSoFar.SequenceEqual(other.PagingSoFar)
        && Equals(Sale, other.Sale) && Credits == other.Credits && Equals(BioSale, other.BioSale)
        && (Speakers ?? Array.Empty<string>()).SequenceEqual(other.Speakers ?? Array.Empty<string>())
        && (Screen is null ? other.Screen is null : Screen.Same(other.Screen))
        && Song == other.Song && SameParts(Parts, other.Parts);

    private static bool SameParts(IReadOnlyList<IReadOnlyList<LinePart>>? a, IReadOnlyList<IReadOnlyList<LinePart>>? b) =>
        a is null || b is null ? a is null && b is null : a.Count == b.Count && a.Zip(b).All(p => p.First.SequenceEqual(p.Second));
}
