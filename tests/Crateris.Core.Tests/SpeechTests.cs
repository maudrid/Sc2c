// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json;
using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The speech (stage 6c item 8, docs/plans/stage-6.md): UQM's track player's
/// cutting of the voice clips into pages against UQM's own code
/// (tests/golden/speech-cases.json, speech.json), a talk's lines' pages and
/// clips from it, the communication screen's playing of them, and the
/// oscilloscope.
/// </summary>
[Trait("Topic", "audio")]
public class SpeechTests
{
    private static readonly ConversationScripts Scripts = ConversationScripts.Load(Path.Combine(AppContext.BaseDirectory, "data"));

    private static uint Bits(float f) => BitConverter.SingleToUInt32Bits(f);

    // A chunk as tools/extract/golden/speech.c writes it.
    private static string Line(SpeechChunk c, int rate = 11025) => string.Join(' ', Bits(c.Start), Bits(c.Length), c.EndTicks, c.Tagged ? 1 : 0, c.Track,
        c.Callback ? 1 : 0, c.Clip is null ? 1 : 0, (uint)(c.ClipFrom * rate), c.Text is null ? "-" : Convert.ToHexString(c.Text.ToArray()).ToLowerInvariant());

    private static VoiceClip Clip(string name, float length) => new(name, name, length);

    // ------------------------------------------------------------ UQM's cutting

    public static IEnumerable<object[]> Cases() =>
        Golden.Load("speech-cases").GetProperty("cases").EnumerateArray().Select(c => new object[] { c.GetProperty("name").GetString()! });

    [Theory]
    [MemberData(nameof(Cases))]
    public void TracksAreCutAsUqmsTrackPlayerCutsThem(string name)
    {
        var golden = Golden.Load("speech-cases");
        var clips = golden.GetProperty("clips").EnumerateObject().ToDictionary(c => c.Name,
            c => Clip(c.Name, BitConverter.UInt32BitsToSingle(c.Value.GetUInt32())));
        var c = golden.GetProperty("cases").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);
        var splicer = new SpeechSplicer();
        foreach (var call in c.GetProperty("calls").EnumerateArray())
        {
            if (call[0].GetString() == "M")
                splicer.SpliceMultiTrack(call[1].EnumerateArray().Select(t => clips.GetValueOrDefault(t.GetString()!)).ToList(), Encoding.UTF8.GetBytes(call[2].GetString()!));
            else if (call[1].GetString() is not { } clip)
                splicer.Append(Encoding.UTF8.GetBytes(call[4].GetString()!), call[2].GetInt32() != 0);
            else
                splicer.SpliceTrack(clips.GetValueOrDefault(clip), Encoding.UTF8.GetBytes(call[4].GetString()!),
                    call[3].GetString() is { } stamps ? Conversation.ParseTimeStamps(stamps) : null, call[2].GetInt32() != 0);
        }
        Assert.Equal(c.GetProperty("chunks").EnumerateArray().Select(k => string.Join(' ', Enumerable.Range(0, 8).Select(i => k[i].GetUInt32()))
            + " " + (k[8].GetString() is { } text ? Convert.ToHexString(Encoding.UTF8.GetBytes(text)).ToLowerInvariant() : "-")),
            splicer.Chunks.Select(k => Line(k)));
    }

    [VoiceFact]
    public void EveryLineOfTheVoiceAddonIsCutAsUqmCutsIt()
    {
        var golden = Golden.Load("speech").GetProperty("conversations");
        TestAddons.WithVoice(package =>
        {
            var voices = new VoiceClips(package);
            Assert.Equal(27, golden.EnumerateObject().Count());
            foreach (var (id, want) in golden.EnumerateObject().Select(p => (p.Name, p.Value)).Sample())
            {
                var conversation = Conversation.Load(package, id);
                var shown = conversation.Entries;
                VoiceClip? Find(string? clip) => clip is null ? null : voices.Find(clip);
                byte[] Text(int i) => TextOf(shown[i]);

                var splicer = new SpeechSplicer();
                for (int i = 0; i < shown.Count; ++i)
                    if (shown[i].Clip is { } clip)
                        splicer.SpliceTrack(Find(clip), Text(i), Conversation.ParseTimeStamps(shown[i].TimeStamps), (i & 1) != 0);
                Same(want.GetProperty("base_text"), new[] { splicer }, id);

                var queues = new List<SpeechSplicer>();
                foreach (var script in Scripts.All.Where(s => s.Description.Phrases == id).Select(s => s.Name).OrderBy(n => n, StringComparer.Ordinal))
                    foreach (var queue in TalkQueues(script))
                    {
                        var s = new SpeechSplicer();
                        foreach (var e in queue)
                        {
                            if (e.TryGetProperty("track", out var track))
                                s.SpliceTrack(Find(e.GetProperty("clip").GetString()), Text(track.GetInt32() - 1),
                                    Conversation.ParseTimeStamps(shown[track.GetInt32() - 1].TimeStamps), e.TryGetProperty("callback", out _));
                            else if (e.TryGetProperty("append", out var phrase))
                                s.Append(phrase.GetInt32() > 0 ? Text(phrase.GetInt32() - 1) : "Zelnick"u8);
                            else
                                s.SpliceMultiTrack(e.GetProperty("clips").EnumerateArray().Select(c => Find(c.GetString())).ToList(), "12"u8);
                        }
                        queues.Add(s);
                    }
                Same(want.GetProperty("talks"), queues, id);
            }
            return 0;
        });

        static void Same(JsonElement want, IReadOnlyList<SpeechSplicer> queues, string id)
        {
            Assert.Equal((id, want.GetProperty("queues").GetInt32(), want.GetProperty("chunks").GetInt32()), (id, queues.Count, queues.Sum(q => q.Chunks.Count)));
            string all = string.Concat(queues.Select(q => string.Join('\n', q.Chunks.Select(c => Line(c))) + "\n\n"));
            Assert.Equal((id, want.GetProperty("sha256").GetString()), (id, Golden.Sha256(Encoding.ASCII.GetBytes(all))));
        }
    }

    // The entry's text without its NUL.
    private static byte[] TextOf(ConversationEntry e) => Encoding.UTF8.GetBytes(e.Text);

    // The different queues of tracks a script's recording has for a reply, in the order first met (golden_uqm.py's talk_queues).
    private static List<List<JsonElement>> TalkQueues(string script)
    {
        var seen = new HashSet<string>();
        var queues = new List<List<JsonElement>>();
        foreach (var start in Golden.Load("talks-" + script).GetProperty("starts").EnumerateArray())
            foreach (var step in start.GetProperty("steps").EnumerateArray())
            {
                var queue = step.GetProperty("events").EnumerateArray().Where(e => e.TryGetProperty("track", out _) || e.TryGetProperty("append", out _)
                    || (e.TryGetProperty("multi", out _) && e.GetProperty("clips").GetArrayLength() > 0)).ToList();
                string key = string.Join('|', queue.Select(e => e.TryGetProperty("track", out var t) ? $"{t} {e.GetProperty("clip")} {e.TryGetProperty("callback", out _)}"
                    : e.TryGetProperty("append", out var a) ? $"+{a}" : $"m{e.GetProperty("clips")}"));
                if (queue.Count > 0 && seen.Add(key))
                    queues.Add(queue);
            }
        return queues;
    }

    // ------------------------------------------------------------ the lines' pages

    private sealed class Voices : IVoiceClips
    {
        private readonly Dictionary<string, (string Name, VoiceClip? Clip, int[] Stamps)> _clips;
        public Dictionary<(string Clip, string Text), string> Said { get; } = new();
        public string? Words(string clip, string text) => Said.GetValueOrDefault((clip, text));
        public Voices(params (string Name, VoiceClip? Clip, int[] Stamps)[] clips) => _clips = clips.ToDictionary(c => c.Name);
        public VoiceClip? Find(string clip) => _clips.GetValueOrDefault(clip).Clip;
        public IReadOnlyList<int> TimeStamps(string clip) => _clips.GetValueOrDefault(clip).Stamps ?? Array.Empty<int>();
    }

    // A clip the add-on has, and one it only names, each with its timestamps.
    private static (string, VoiceClip?, int[]) Voice(string name, float length, params int[] stamps) => (name, Clip(name, length), stamps);
    private static (string, VoiceClip?, int[]) Named(string name, params int[] stamps) => (name, null, stamps);

    private static byte[] Utf8(string s) => Encoding.UTF8.GetBytes(s);

    private static SpeechTrack Track(IVoiceClips? voices, params LinePart[][] parts)
    {
        // The lines "a line" as long as their parts say, cut where Words does.
        return SpeechTrack.Of(parts.Select(p => Utf8(string.Concat(p.Select(x => _words[x])))).ToList(), parts, voices);
    }

    [ThreadStatic] private static Dictionary<LinePart, string> _words = null!;

    private static LinePart Say(string clip, string text) => Keep(LinePart.Track(clip, text), text);
    private static LinePart Add(string text) => Keep(LinePart.Appended(text), text);
    private static LinePart Splice(string text, params string[] clips) => Keep(LinePart.SplicedOn(clips, text), text);
    private static LinePart Keep(LinePart p, string text)
    {
        (_words ??= new())[p] = text;
        return p;
    }

    private static IEnumerable<(string, int, int)> Pages(SpeechTrack t) => t.Pages.Select(p => (Encoding.UTF8.GetString(p.Text), p.Ticks, p.Line));

    [Fact]
    public void ALineIsPagedByItsTimestampsItsLastPageToTheClipsEnd()
    {
        var t = Track(new Voices(Voice("a.ogg", 10, 2000, 3500), Voice("b.ogg", 1.5f)),
            new[] { Say("a.ogg", "One\ntwo\nthree") }, new[] { Say("b.ogg", "Next.") });
        Assert.Equal(new[] { ("One...", 1680, 0), ("..two...", 2940, 0), ("..three", 8400 - 1680 - 2940, 0), ("Next.", 1260, 1) }, Pages(t));
        Assert.Equal(new[] { ("a.ogg", 0L, 8400L, 0.0), ("b.ogg", 8400L, 9660L, 0.0) }, t.Speech!.Pieces.Select(p => (p.Clip.Name, p.Start, p.End, p.From)));
        Assert.Equal(9660, t.Speech.Ticks);
    }

    [Fact]
    public void WithNoVoicesOrNoneOfItsClipsALineIsAtItsTextsPace()
    {
        var parts = new[] { new[] { Say("a.ogg", "A line of some length here\ntwo") }, new[] { Say("b.ogg", "Next.") } };
        var text = new[] { ("A line of some length here...", 26 * 80 * 840 / 1000, 0), ("..two", 840, 0), ("Next.", 840, 1) };
        foreach (IVoiceClips? voices in new IVoiceClips?[] { null, new Voices() })
        {
            var t = Track(voices, parts);
            Assert.Equal(text, Pages(t));
            Assert.Null(t.Speech);
        }
        // A view without its parts (or whose parts don't fit it) too.
        var plain = SpeechTrack.Of(new[] { Utf8("Next.") }, null, new Voices(Voice("b.ogg", 3)));
        Assert.Equal(new[] { ("Next.", 840, 0) }, Pages(plain));
        Assert.Null(SpeechTrack.Of(new[] { Utf8("Next. ") }, new[] { new[] { Say("b.ogg", "Next.") } }, new Voices(Voice("b.ogg", 3))).Speech);
        // One line's clip here and not the other's: the other at its text's pace, silent, the clip at its own time.
        var mixed = Track(new Voices(Voice("b.ogg", 3)), parts);
        Assert.Equal(text.Take(2).Append(("Next.", 2520, 1)), Pages(mixed));
        int before = text[0].Item2 + 840;
        Assert.Equal(new[] { ("b.ogg", (long)before, before + 2520L) }, mixed.Speech!.Pieces.Select(p => (p.Clip.Name, p.Start, p.End)));
        Assert.Equal(before + 2520, mixed.Speech.Ticks);
    }

    [Fact]
    public void ANumbersClipsPlayUnderThePageItIsOnWithTheTrackJoinedToIt()
    {
        var t = Track(new Voices(Voice("a.ogg", 2), Voice("5.ogg", 0.5f), Voice("6.ogg", 1), Voice("b.ogg", 4, 1000)),
            new[] { Say("a.ogg", "We have "), Splice("56", "5.ogg", "6.ogg"), Say("b.ogg", " of them.\nAnd more.") });
        Assert.Equal(new[] { ("We have 56 of them.", 840 * 9 / 2, 0), ("And more.", 840 * 3, 0) }, Pages(t));
        Assert.Equal(new[] { ("a.ogg", 0L, 1680L), ("5.ogg", 1680L, 2100L), ("6.ogg", 2100L, 2940L), ("b.ogg", 2940L, 6300L) },
            t.Speech!.Pieces.Select(p => (p.Clip.Name, p.Start, p.End)));
        // A number's word the client hasn't got: a quarter of a second's silence (3 * TEXT_SPEED), as UQM's.
        var gone = Track(new Voices(Voice("a.ogg", 2), Voice("6.ogg", 1)), new[] { Say("a.ogg", "We have "), Splice("56", "5.ogg", "6.ogg") });
        Assert.Equal(new[] { ("a.ogg", 0L, 1680L), ("6.ogg", 1881L, 2721L) }, gone.Speech!.Pieces.Select(p => (p.Clip.Name, p.Start, p.End)));
        Assert.Equal(new[] { ("We have 56", 2721, 0) }, Pages(gone));
    }

    [Fact]
    public void ANameAppendedJoinsThePageAndItsPagesTakeTheTimestampsLeft()
    {
        var t = Track(new Voices(Voice("a.ogg", 10, 2000, 3000)), new[] { Say("a.ogg", "I am "), Add("Zelnick"), Add(", captain\nof the ship\nhere.") });
        Assert.Equal(new[] { ("I am Zelnick, captain...", 1680, 0), ("..of the ship...", 2520, 0), ("..here.", 4200, 0) }, Pages(t));
        Assert.Single(t.Speech!.Pieces);
    }

    [Fact]
    public void WhereTheAddonsTextDiffersThePagesAreOfWhatsSaid()
    {
        // The clip and the timestamps are for the add-on's words: they're the pages, with what's added to the line after.
        var voices = new Voices(Voice("a.ogg", 10, 2000)) { Said = { [("a.ogg", "One.\nTwo.\nThree.")] = "First.\nLast." } };
        var said = Track(voices, new[] { Say("a.ogg", "One.\nTwo.\nThree."), Add(" Bye.") }, new[] { Say("b.ogg", "Next.") });
        Assert.Equal(new[] { ("First.", 1680, 0), ("Last. Bye.", 6720, 0), ("Next.", 840, 1) }, Pages(said));
        // The other line that has the clip (two clips are two lines' each), and a clip that isn't here: the base text.
        Assert.Equal(new[] { "Other.", "Words." }, Pages(Track(voices, new[] { Say("a.ogg", "Other.\nWords.") })).Select(p => p.Item1));
        var gone = new Voices(Named("a.ogg", 2000)) { Said = { [("a.ogg", "One.\nTwo.")] = "Said." } };
        Assert.Equal(new[] { ("One.", 1680, 0), ("Two.", 840, 0) }, Pages(Track(gone, new[] { Say("a.ogg", "One.\nTwo.") })));
    }

    [Fact]
    public void PagesAreUqmsWithTooFewTimestampsOrTooMany()
    {
        // Pages past the timestamps' and one are dropped with their sound (SpliceTrack's warning); no line of the
        // add-on's has them (EveryLinesPagesAreItsTextsAndItsClipPlaysToItsEnd).
        string text = "One.\n" + new string('b', 25) + ".\n" + new string('c', 51) + ".\nd.";
        var few = Track(new Voices(Voice("a.ogg", 9.24f, 2000)), new[] { Say("a.ogg", text) });
        Assert.Equal(new[] { "One.", new string('b', 25) + "." }, few.Pages.Select(p => Encoding.UTF8.GetString(p.Text)));
        // With no timestamps, each at its text's pace, the last to the clip's end.
        var none = Track(new Voices(Voice("a.ogg", 9.24f)), new[] { Say("a.ogg", text) });
        Assert.Equal(new[] { 840, 26 * 80 * 840 / 1000, 52 * 80 * 840 / 1000, 7761 - 840 - 1747 - 3494 }, none.Pages.Select(p => p.Ticks));
        // More timestamps than pages: a page of no words to the end, as UQM's.
        var more = Track(new Voices(Voice("a.ogg", 10, 2000, 3000)), new[] { Say("a.ogg", "One.\nTwo.") });
        Assert.Equal(new[] { ("One.", 1680, 0), ("Two.", 2520, 0), ("", 4200, 0) }, Pages(more));
    }

    [Fact]
    public void AClipTheAddonNamesButHasNotGotIsSilenceItsPagesAtItsTimestamps()
    {
        // UQM's null decoder (speech-cases.json's the_clip_gone_timestamps): the last page its text's length.
        var t = Track(new Voices(Named("a.ogg", 3000, 2500)), new[] { Say("a.ogg", "One.\n" + new string('b', 25) + ".\n" + new string('c', 23) + ".") });
        Assert.Equal(new[] { 2520, 2100, 24 * 80 * 840 / 1000 }, t.Pages.Select(p => p.Ticks));
        Assert.Null(t.Speech);
        // Fewer timestamps than pages: those past them at their text's pace, none dropped.
        var few = Track(new Voices(Named("a.ogg", 3000)), new[] { Say("a.ogg", "One.\n" + new string('b', 25) + ".\nd.") });
        Assert.Equal(new[] { ("One.", 2520, 0), (new string('b', 25) + ".", 1747, 0), ("d.", 840, 0) }, Pages(few));
        // Beside a line whose clip is here: the silence in the speech, at its own length.
        var mixed = Track(new Voices(Named("a.ogg", 3000), Voice("b.ogg", 2)), new[] { Say("a.ogg", "One.\nTwo.") }, new[] { Say("b.ogg", "Next.") });
        Assert.Equal(new[] { 2520, 840, 1680 }, mixed.Pages.Select(p => p.Ticks));
        Assert.Equal(new[] { ("b.ogg", 3360L, 5040L) }, mixed.Speech!.Pieces.Select(p => (p.Clip.Name, p.Start, p.End)));
        Assert.Equal((false, false, true, true, false), (mixed.Speech.Voiced(0), mixed.Speech.Voiced(3359), mixed.Speech.Voiced(3360), mixed.Speech.Voiced(5039), mixed.Speech.Voiced(5040)));
    }

    [VoiceFact]
    public void EveryLinesPagesAreItsTextsAndItsClipPlaysToItsEnd()
    {
        TestAddons.WithVoice(package =>
        {
            var voices = new VoiceClips(package);
            Assert.Equal(2217, voices.Count);
            int voiced = 0, silent = 0;
            var reworded = new List<string>();
            foreach (string id in Golden.Load("speech").GetProperty("conversations").EnumerateObject().Select(p => p.Name).Sample())
                foreach (var e in Conversation.Load(package, id).Entries.Where(e => e.Clip is not null && e.Text.Length > 0))
                {
                    var t = SpeechTrack.Of(new[] { TextOf(e) }, new[] { new[] { LinePart.Track(e.Clip!, e.Text) } }, voices);
                    string? words = voices.Words(e.Clip!, e.Text);   // what's said, where it isn't the base text
                    if (words is not null)
                        reworded.Add(e.Clip!);
                    var texts = CommText.SplitPages(words is null ? TextOf(e) : Utf8(words));
                    var pages = texts.Select(p => Encoding.UTF8.GetString(p.Page)).ToList();
                    var stamps = Conversation.ParseTimeStamps(e.TimeStamps);
                    Assert.Equal(stamps, voices.TimeStamps(e.Clip!));
                    Assert.Equal(pages, t.Pages.Select(p => Encoding.UTF8.GetString(p.Text)).Take(pages.Count));
                    Assert.All(t.Pages.Skip(pages.Count), p => Assert.Empty(p.Text));   // pages for text appended
                    if (voices.Find(e.Clip!) is not { } clip)
                    {
                        // The file isn't there: silence, at the timestamps and then its text's length past them.
                        ++silent;
                        Assert.Null(t.Speech);
                        int ticks = (stamps.Sum() + texts.Skip(stamps.Length).Sum(p => p.Millis)) * 840 / 1000;
                        Assert.InRange(t.Pages.Sum(p => p.Ticks), ticks - 1, ticks + 1);
                        continue;
                    }
                    ++voiced;
                    Assert.True(pages.Count <= stamps.Length + 1, $"{id} {e.Name}: {pages.Count} pages, {stamps.Length} timestamps");   // none dropped
                    var piece = Assert.Single(t.Speech!.Pieces);
                    Assert.Equal((0L, 0.0, t.Speech.Ticks), (piece.Start, piece.From, piece.End));
                    Assert.InRange(piece.End, (long)(clip.Length * 840) - 1, (long)(clip.Length * 840) + 1);
                    // Every page is shown for a time.
                    Assert.All(t.Pages, p => Assert.True(p.Ticks > 0, $"{id} {e.Name}: a page of {p.Ticks} ticks"));
                }
            if (!Golden.Mapping)
                {
                Assert.Equal((2219, 30), (voiced, silent));   // two clips are two lines' each
                Assert.Equal(new[] { "arilou-043", "melnorme-013", "mycon-043", "mycon-051", "mycon-056", "mycon-062", "mycon-066", "syreen-022",
                    "syreen-069", "utwig-033", "utwig-040", "utwig-042", "utwig-074" }, reworded.Select(c => c.Replace(".ogg", "")).Order(StringComparer.Ordinal));
            }
            return 0;
        });
    }

    // ------------------------------------------------------------ the communication screen

    private static CommScreen Screen(string script, IVoiceClips? voices)
    {
        var d = Scripts[script].Description;
        return TestContent.With(package =>
        {
            var sheets = new AnimationSheets(package);
            var maps = new ColorMaps();
            maps.Set(BinaryTable.Load(package, "colortable.main")[0]);
            return new CommScreen(new AlienWindow(sheets, package, d, 1, 0), d, UqmFont.Load(package, d.Font), UqmFont.Load(package, "font.player"),
                UqmFont.Load(package, "font.tiny"), SpriteSheet.Load(sheets, "graphics.activity").Render(CommScreen.SliderButtonFrame, maps).Width,
                CommSpeakers.For(script), null, voices);
        });
    }

    private static readonly string[] TwoLines = { "One\ntwo", "Three." };

    private static readonly LinePart[][] TwoParts = { new[] { LinePart.Track("a.ogg", TwoLines[0]) }, new[] { LinePart.Track("b.ogg", TwoLines[1]) } };

    // Two lines: the first two pages, of 2 and 3 seconds, the second one of 4.
    private static Voices TwoVoices() => new(Voice("a.ogg", 5, 2000), Voice("b.ogg", 4));

    private static void Show(CommScreen screen, long now, int round = 1, string[]? speakers = null) =>
        screen.Show(TwoLines, "", new[] { "Bye" }, round, now, speakers, null, TwoParts);

    // The screen updated until its lines start, a frame at a time: when they did.
    private static long Started(CommScreen screen, long now)
    {
        for (long t = now; t < now + 840 * 5; t += 14)
        {
            screen.Update(t);
            if (screen.Speech is not null)
                return t;
            Assert.True(screen.Talking);
            Assert.Equal(-1, screen.PageShown);
            Assert.Equal(0, screen.SliderOffset);
        }
        throw new InvalidOperationException("the lines never started");
    }

    public static IEnumerable<object[]> Races() => Scripts.All.Select(s => new object[] { s.Name });

    [ContentTheory]
    [MemberData(nameof(Races))]
    public void VoicedLinesStartOnceTheAliensIntroIntoTalkingIsOver(string script)
    {
        if (TestContent.With(p => !p.Resources.ContainsKey(Scripts[script].Description.Frames)))
            return;   // a race whose pictures UQM never loads
        var screen = Screen(script, TwoVoices());
        bool intro = Scripts[script].Description.Transition.NumFrames > 0 && Scripts[script].Description.Talk.NumFrames > 0;
        Show(screen, 100);
        Assert.Null(screen.Speech);
        long start = Started(screen, 100);
        Assert.Equal(intro, start > 100);
        Assert.False(screen.Window.Animation.Intro);
        Assert.Equal((0, 0L), (screen.PageShown, screen.Speech!.Value.At));
        // The next lines too, once the last ones' talking has stopped.
        long t = start;
        for (; screen.Talking; t += 14)
            screen.Update(t);
        Assert.InRange(t - start, 9 * 840, 9 * 840 + 28);
        Show(screen, t, round: 2);
        long again = Started(screen, t);
        Assert.False(screen.Window.Animation.Intro);
        Assert.Equal(0, (int)(screen.Window.Animation.TalkFlags & CommAnimationFlags.TalkDone));
        Assert.Equal((0, 0L), (screen.PageShown, screen.Speech!.Value.At));
        Assert.True(again >= t);
        // Without a voice the lines start at once, as ever.
        var quiet = Screen(script, new Voices());
        Show(quiet, 100);
        quiet.Update(100);
        Assert.Equal((0, (SpeechNow?)null), (quiet.PageShown, quiet.Speech));
    }

    [ContentFact]
    public void ThePagesTurnWithTheClipsAndTheSpeechEndsWithTheLines()
    {
        var screen = Screen("urquan", TwoVoices());
        Show(screen, 0);
        long start = Started(screen, 0);
        int run = screen.Speech!.Value.Run;
        foreach (var (at, page) in new[] { (1679, 0), (1680, 1), (4199, 1), (4200, 2), (7559, 2) })
        {
            screen.Update(start + at);
            Assert.Equal((page, run, (long)at), (screen.PageShown, screen.Speech!.Value.Run, screen.Speech.Value.At));
        }
        screen.Update(start + 7560);
        Assert.False(screen.Talking);
        // Ended by itself: at its end, for the last of the clip to play out.
        Assert.Equal((run, 7560L), (screen.Speech!.Value.Run, screen.Speech.Value.At));
    }

    /// <summary>
    /// What the oscilloscope draws (GraphForegroundStream's choice), through
    /// a talk's lines: nothing while they wait for the alien's intro, nor
    /// before the speech plays; the speech in a clip, the music in a line
    /// without one; nothing after a skip or once a clip has ended them.
    /// </summary>
    [ContentFact]
    public void TheOscilloscopeDrawsTheSpeechOrTheMusicOfALineWithoutOneOrNothing()
    {
        // The first line voiced (5 s), the second not here (a second's text).
        var screen = Screen("urquan", new Voices(Voice("a.ogg", 5, 2000)));
        Assert.Equal(ScopeSource.Blank, screen.Scope(null));   // no lines yet
        Show(screen, 0);
        screen.Update(14);
        Assert.Equal((true, ScopeSource.Blank), (screen.Talking, screen.Scope(null)));
        Assert.Equal(ScopeSource.Blank, screen.Scope((-1, 100)));   // the last lines' stream, still at its end
        long start = Started(screen, 14);
        int run = screen.Speech!.Value.Run;
        Assert.Equal(ScopeSource.Blank, screen.Scope(null));        // the sound hasn't seen it yet
        Assert.Equal(ScopeSource.Blank, screen.Scope((run - 1, 100)));
        Assert.Equal(ScopeSource.Speech, screen.Scope((run, 0)));
        screen.Update(start + 4210);
        Assert.Equal(ScopeSource.Speech, screen.Scope((run, 4199)));   // where the stream is, not the screen
        Assert.Equal(ScopeSource.Music, screen.Scope((run, 4200)));
        screen.Update(start + 5040);
        Assert.False(screen.Talking);
        Assert.Equal(ScopeSource.Music, screen.Scope(null));   // ended by a line without a clip: UQM's keeps its null decoder
        screen.Page(TalkPage.Last);
        Assert.Equal(ScopeSource.Blank, screen.Scope(null));
        screen.Page(TalkPage.Skip);
        Assert.Equal(ScopeSource.Blank, screen.Scope(null));
        // Ended by a clip: the speech as long as it sounds, then nothing.
        var voiced = Screen("urquan", TwoVoices());
        Show(voiced, 0);
        start = Started(voiced, 0);
        run = voiced.Speech!.Value.Run;
        voiced.Update(start + 7550);
        Assert.Equal(ScopeSource.Blank, voiced.Scope(null));   // the stream done a moment before the screen
        voiced.Update(start + 7560);
        Assert.Equal((false, ScopeSource.Speech), (voiced.Talking, voiced.Scope((run, 7500))));
        Assert.Equal(ScopeSource.Blank, voiced.Scope((run, 7560)));
        Assert.Equal(ScopeSource.Blank, voiced.Scope(null));
        // None of the lines voiced here: the music, but not after a skip. Without the voices always the music.
        var silent = Screen("urquan", new Voices());
        Show(silent, 0);
        silent.Update(0);
        Assert.Equal(ScopeSource.Music, silent.Scope(null));
        silent.Page(TalkPage.Skip);
        Assert.Equal(ScopeSource.Blank, silent.Scope(null));
        var off = Screen("urquan", null);
        Assert.Equal(ScopeSource.Music, off.Scope(null));
        Show(off, 0);
        off.Page(TalkPage.Skip);
        Assert.Equal(ScopeSource.Music, off.Scope(null));
    }

    /// <summary>
    /// A slow frame as the lines start (the sound sees them well into them,
    /// even past their end): the speech plays from its first word, and the
    /// screen's lines go back to where it is.
    /// </summary>
    [ContentTheory]
    [InlineData(200)]
    [InlineData(3000)]
    [InlineData(9000)]
    public void AFrameHoweverSlowCutsNoFirstWord(int late)
    {
        var output = new NoSounds();
        var audio = new ClientAudio(output, output, output);
        var screen = Screen("urquan", TwoVoices());
        Show(screen, 0);
        long start = Started(screen, 0);
        Show(screen, start + late);   // the next frame: the talk shown, then the sound, then the screen's update
        audio.Speak(start + late, screen.Speech);
        int run = screen.Speech!.Value.Run;
        Assert.Equal(new[] { $"play {run} at 0" }, output.Take());
        Assert.Equal(new[] { "a.ogg" }, audio.Log.SpeechClips);
        screen.FollowStream(start + late, run, 0);
        screen.Update(start + late);
        Assert.Equal((true, 0, 0L), (screen.Talking, screen.PageShown, screen.Speech!.Value.At));
        screen.Update(start + late + 1680);
        audio.Speak(start + late + 1680, screen.Speech);
        Assert.Equal((1, 1680L), (screen.PageShown, screen.Speech!.Value.At));
        Assert.Empty(output.Take());
        // A page back or on mid-lines, seen late: from its page's start too, and the page stays with the voice.
        long now = start + late + 1680;
        foreach (var (page, shown, from) in new[] { (TalkPage.Back, 0, 0L), (TalkPage.Forward, 1, 1680L), (TalkPage.Forward, 2, 4200L), (TalkPage.Back, 1, 1680L) })
        {
            screen.Page(page);
            Show(screen, now += late);
            audio.Speak(now, screen.Speech);
            run = screen.Speech!.Value.Run;
            Assert.Equal(new[] { "stop", $"play {run} at {from}" }, output.Take());
            screen.FollowStream(now, run, Math.Max(from - 1, 0));   // (a tick short: the sound's place in its own frames, floored)
            screen.Update(now);
            Assert.Equal((shown, from), (screen.PageShown, screen.Speech!.Value.At));
        }
    }

    [ContentFact]
    public void ASkipStopsTheSpeechAndAPageBackStartsItAgain()
    {
        var screen = Screen("urquan", TwoVoices());
        Show(screen, 0);
        long start = Started(screen, 0);
        int run = screen.Speech!.Value.Run;
        screen.Update(start + 3000);
        // Left while they play: the page before, at once (UQM's moves the stream), its clip again.
        screen.Page(TalkPage.Back);
        screen.Update(start + 3010);
        var again = screen.Speech!.Value;
        Assert.NotEqual(run, again.Run);
        Assert.Equal((0, 10L), (screen.PageShown, again.At));
        // Skipped: the lines over, the speech gone.
        screen.Page(TalkPage.Skip);
        Assert.False(screen.Talking);
        Assert.Null(screen.Speech);
        // Left once they're over: the last page, after the alien's intro again, during which Left and Right do nothing
        // (TalkSegue reads no key before its track plays) and no page shows.
        long over = start + 3010;
        screen.Page(TalkPage.Last);
        Assert.Null(screen.Speech);
        screen.Update(over + 14);
        Assert.Equal((true, -1), (screen.Talking, screen.PageShown));
        Assert.Equal((null, null, TalkPage.Skip), (screen.PageFor(MenuKey.Left), screen.PageFor(MenuKey.Right), screen.PageFor(MenuKey.Cancel)));
        long t = over + 14;
        while (screen.Speech is null)
            screen.Update(t += 14);
        Assert.True(t > over + 14);
        Assert.NotEqual(again.Run, screen.Speech!.Value.Run);
        Assert.Equal((2, 4200L, 4200L), (screen.PageShown, screen.Speech.Value.At, screen.Speech.Value.From));
        // A watcher whose lines wait for the intro as the replier pages back or on: from that page, once it's over.
        var watcher = Screen("urquan", TwoVoices());
        Show(watcher, 0);
        watcher.Update(14);
        watcher.Page(TalkPage.Forward);
        Assert.Null(watcher.Speech);
        for (t = 14; watcher.Speech is null; t += 14)
            watcher.Update(t);
        Assert.Equal((1, 1680L), (watcher.PageShown, watcher.Speech!.Value.At));
        // The summary ends them too, and a skip while they wait.
        screen.Page(TalkPage.Summary);
        Assert.Null(screen.Speech);
        Show(screen, over + 5000, round: 2);
        screen.Update(over + 5000);
        screen.Page(TalkPage.Skip);
        Assert.False(screen.Talking);
        screen.Update(over + 9000);
        Assert.Null(screen.Speech);
        // Another screen's playing never has this one's number.
        var other = Screen("urquan", TwoVoices());
        Show(other, 0);
        Started(other, 0);
        Assert.True(other.Speech!.Value.Run > screen.Speech.GetValueOrDefault().Run && other.Speech.Value.Run > again.Run);
    }

    [ContentFact]
    public void ThePagesKeepToAStreamThatFellBehind()
    {
        var screen = Screen("urquan", TwoVoices());
        Show(screen, 0);
        long start = Started(screen, 0);
        int run = screen.Speech!.Value.Run;
        // A little off (its buffers): the lines keep their own time.
        screen.FollowStream(start + 1000, run, 1000 - CommScreen.MostDrift);
        screen.Update(start + 1000);
        Assert.Equal(1000, screen.Speech!.Value.At);
        // A second behind (the client stalled): the lines go where the clip is, their page with them.
        screen.Update(start + 2000);
        Assert.Equal(1, screen.PageShown);
        screen.FollowStream(start + 2000, run, 1160);
        screen.Update(start + 2000);
        Assert.Equal((0, 1160L), (screen.PageShown, screen.Speech!.Value.At));
        screen.Update(start + 2520);
        Assert.Equal((1, 1680L), (screen.PageShown, screen.Speech!.Value.At));
        // Another playing's stream (the one just stopped) moves nothing.
        screen.FollowStream(start + 2520, run - 1, 0);
        screen.Update(start + 2520);
        Assert.Equal(1680, screen.Speech!.Value.At);
    }

    [ContentFact]
    public void TheZoqFotPiksSpeakersChangeAsTheirClipsStart()
    {
        var screen = Screen("zoqfot", TwoVoices());
        Show(screen, 0, speakers: new[] { "SelectAlienZOQ", "SelectAlienPIK" });
        long start = Started(screen, 0);
        screen.Update(start + 4199);
        Assert.Equal(ZoqFotPikSpeakers.ZoqBaseX, screen.TextPlace.X);
        screen.Update(start + 4200);
        Assert.Equal(ZoqFotPikSpeakers.PikBaseX, screen.TextPlace.X);
    }

    [Fact]
    public void TheScreensClockStandsStillWhileTheHostHasTheGamePaused()
    {
        var clock = new HeldClock();
        Assert.Equal(1000, clock.At(1000, false));
        Assert.Equal(1500, clock.At(1500, true));
        Assert.Equal(1500, clock.At(1900, true));
        Assert.Equal(1500, clock.At(2010, false));   // on from where it stood
        Assert.Equal(1510, clock.At(2020, false));
        Assert.Equal(1520, clock.At(2030, true));
        Assert.Equal(1520, clock.At(2130, false));
        Assert.Equal(1390, clock.Of(2000));   // less both pauses
    }

    // ------------------------------------------------------------ the client's sound

    private sealed class NoSounds : IMusicTracks, IEffectBanks, IAudioOutput
    {
        public List<string> Calls { get; } = new();
        public bool Has(string track) => false;
        public long? Ticks(string track) => null;
        public int? Count(string bank) => null;
        public long Ticks(SoundRef sound) => 0;
        public void PlayMusic(MusicVoice voice, string track, bool loop) { }
        public void StopMusic(MusicVoice voice) { }
        public void PauseMusic(MusicVoice voice) { }
        public void ResumeMusic(MusicVoice voice) { }
        public void MusicGain(MusicVoice voice, float gain) { }
        public void Volumes(AudioVolumes volumes) { }
        public void PlayEffect(int channel, SoundRef sound, EffectMix mix) { }
        public void MoveEffect(int channel, EffectMix mix) { }
        public void StopEffect(int channel) { }
        public void PlaySpeech(SpeechStream speech, int run, long at) => Calls.Add($"play {run} at {at}");
        public void StopSpeech() => Calls.Add("stop");
        public void PauseSpeech() => Calls.Add("pause");
        public void ResumeSpeech() => Calls.Add("resume");

        public string[] Take()
        {
            var taken = Calls.ToArray();
            Calls.Clear();
            return taken;
        }
    }

    [Fact]
    public void TheSoundPlaysTheSpeechAsTheScreenHasIt()
    {
        var output = new NoSounds();
        var audio = new ClientAudio(output, output, output);
        var stream = new SpeechStream(new[] { new SpeechPiece(Clip("a.ogg", 1), 0, 840), new SpeechPiece(Clip("b.ogg", 1), 1000, 1840) }, 2000);
        audio.Speak(0, null);
        Assert.Empty(output.Take());
        audio.Speak(10, new SpeechNow(stream, 1, 0));
        audio.Speak(999, new SpeechNow(stream, 1, 999));
        Assert.Equal(new[] { "play 1 at 0" }, output.Take());
        Assert.Equal(new[] { "a.ogg" }, audio.Log.SpeechClips);
        // The host's pause, and its end.
        audio.Speak(1000, new SpeechNow(stream, 1, 999), paused: true);
        audio.Speak(1100, new SpeechNow(stream, 1, 999), paused: true);
        audio.Speak(1200, new SpeechNow(stream, 1, 999));
        Assert.Equal(new[] { "pause", "resume" }, output.Take());
        audio.Speak(1201, new SpeechNow(stream, 1, 1000));
        Assert.Equal(new[] { "a.ogg", "b.ogg" }, audio.Log.SpeechClips);
        // Played again before its end: stopped and started from its start.
        // (Well on when the sound first has it: from its start all the same, no word cut.)
        audio.Speak(1300, new SpeechNow(stream, 2, 900));
        Assert.Equal(new[] { "stop", "play 2 at 0" }, output.Take());
        // Skipped.
        audio.Speak(1400, null);
        Assert.Equal(new[] { "stop" }, output.Take());
        Assert.Equal((2, 2), (audio.Log.SpeechStarts, audio.Log.SpeechStops));
        // To its end: left to play out, then nothing to stop.
        audio.Speak(2000, new SpeechNow(stream, 3, 0));
        audio.Speak(4000, new SpeechNow(stream, 3, 2000));
        audio.Speak(4100, null);
        Assert.Equal(new[] { "play 3 at 0" }, output.Take());
        Assert.Equal(new[] { "a.ogg", "b.ogg", "a.ogg", "a.ogg", "b.ogg" }, audio.Log.SpeechClips);
        // Heard before and hidden meanwhile (the talk's screen behind another): on from where it is, a clip behind it
        // not logged again; and one paused as it starts.
        audio.Speak(4900, new SpeechNow(stream, 4, 10));
        audio.Speak(4910, null);
        audio.Speak(4920, new SpeechNow(stream, 4, 900));
        Assert.Equal(new[] { "play 4 at 0", "stop", "play 4 at 900" }, output.Take());
        audio.Speak(4950, null);
        Assert.Equal(new[] { "stop" }, output.Take());
        Assert.Equal(6, audio.Log.SpeechClips.Count);
        audio.Speak(5000, new SpeechNow(stream, 5, 900), paused: true);
        Assert.Equal(new[] { "play 5 at 0", "pause" }, output.Take());
        Assert.Equal(7, audio.Log.SpeechClips.Count);
        // One already over isn't played.
        audio.Speak(5050, new SpeechNow(stream, 6, 2000));
        Assert.Equal(new[] { "stop" }, output.Take());
        audio.Speak(5060, new SpeechNow(stream, 7, 0));
        Assert.Equal(new[] { "play 7 at 0" }, output.Take());
        // Closing the game stops it.
        audio.NewGame(5100);
        Assert.Contains("stop", output.Take());
        // A headless run's: every clip at once, nothing played.
        audio.SpeakAtOnce(6000, stream);
        Assert.Equal((8, 10), (audio.Log.SpeechStarts, audio.Log.SpeechClips.Count));
        Assert.Empty(output.Take());
    }

    // ------------------------------------------------------------ the oscilloscope

    [Fact]
    public void TheOscilloscopesCurveIsUqms()
    {
        var golden = Golden.Load("speech-cases");
        var size = golden.GetProperty("size").Ints();
        int[] loud = { 28000, 9000, 12000, 200, 3000, 32000, 60, 16000 };
        foreach (var run in golden.GetProperty("scopes").EnumerateArray())
        {
            int channels = run.GetProperty("channels").GetInt32(), calls = run.GetProperty("calls").GetInt32(), every = run.GetProperty("every").GetInt32();
            bool wide = run.GetProperty("bytes").GetInt32() == 2;
            int step = Oscilloscope.Step(run.GetProperty("rate").GetInt32(), run.GetProperty("speech").GetBoolean());
            var kept = run.GetProperty("curves").EnumerateArray().Select(c => c.GetString()).ToList();
            var scope = new Oscilloscope();
            var all = new StringBuilder();
            for (int call = 0; call < calls; ++call)
            {
                // golden/speech.c's sample ().
                int amp = loud[call / 24 % 8] / (1 + call % 3);
                int Sample(int frame, int channel)
                {
                    int s = (int)((uint)(frame * 7919 + channel * 104729 + call * 31 + 1) % (uint)(2 * amp + 1)) - amp;
                    return wide ? s : (s >> 8) << 8;
                }
                var samples = Enumerable.Range(0, size[0]).Select(i => Enumerable.Range(0, channels).Sum(c => Sample(i * step, c))).ToArray();
                string curve = Convert.ToHexString(scope.Graph(samples, size[1])).ToLowerInvariant();
                if (call % every == 0)
                    Assert.Equal((run.GetProperty("name").GetString(), call, kept[call / every]), (run.GetProperty("name").GetString(), call, curve));
                all.Append(curve).Append('\n');
            }
            Assert.Equal(run.GetProperty("sha256").GetString(), Golden.Sha256(Encoding.ASCII.GetBytes(all.ToString())));
        }
    }

    [ContentFact]
    public void TheOscilloscopeIsDrawnInTheRadarsBox()
    {
        var picture = TestContent.With(package =>
        {
            var maps = new ColorMaps();
            maps.Set(BinaryTable.Load(package, "colortable.main")[0]);
            return SpriteSheet.Load(new AnimationSheets(package), OscilloscopeDrawing.Sheet).Render(OscilloscopeDrawing.Frame, maps);
        });
        // The picture fills the box: the radar's, 56 by 53.
        Assert.Equal((UqmCanvas.RadarWidth, UqmCanvas.RadarHeight), (picture.Width, picture.Height));
        Assert.Equal((54, 51), OscilloscopeDrawing.SizeOf(picture));
        var color = OscilloscopeDrawing.ColorOf(picture);
        var canvas = new UqmCanvas(_ => OscilloscopeDrawing.Frame + 1, (_, _) => new URect(0, 0, picture.Width, picture.Height), new Dictionary<string, int>());
        var raster = new ScreenRaster((_, _) => picture, _ => throw new InvalidOperationException());
        Rgb At(int x, int y)
        {
            int at = ((UqmCanvas.RadarY + y) * ScreenRaster.Width + UqmCanvas.RadarX + x) * 4;
            return new Rgb(raster.Rgba[at], raster.Rgba[at + 1], raster.Rgba[at + 2]);
        }
        Rgb Of(int x, int y) => new(picture.Rgba[(y * picture.Width + x) * 4], picture.Rgba[(y * picture.Width + x) * 4 + 1], picture.Rgba[(y * picture.Width + x) * 4 + 2]);
        // Nothing playing: the picture.
        OscilloscopeDrawing.Draw(canvas, null, color);
        raster.Paint(canvas.Drawn);
        Assert.All(Enumerable.Range(0, 53 * 56), i => Assert.Equal(Of(i % 56, i / 56), At(i % 56, i / 56)));
        // A curve: each column's height a pixel in from the picture's edge, in the line's colour.
        canvas.Drawn.Clear();
        var curve = Enumerable.Range(0, 54).Select(i => (byte)(i % 10 + 20)).ToArray();
        OscilloscopeDrawing.Draw(canvas, curve, color);
        Assert.Equal(53, canvas.Drawn.Count(d => d.Kind == UqmDrawKind.Line));
        raster.Paint(canvas.Drawn);
        Assert.All(Enumerable.Range(0, 54), i => Assert.Equal(color, At(i + 1, curve[i] + 1)));
        Assert.Equal(Of(3, 40), At(3, 40));
        Assert.NotEqual(color, Of(3, curve[2] + 1));
    }
}
