// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Audio;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Story;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The credits and the out-takes (endgame item 10) against UQM's own
/// credits.c (tests/golden/credits.json): each scenario (the out-takes with
/// no key but the last, with keys in them and on the credits, the speeds
/// down to the most, back past the start and down again, scrolled back
/// once run through and run through again, the main menu's credits
/// cancelled and timed out, the recorder's own table for the layout's
/// edges, scrolled there and back, and its short table, stopped near its
/// start and resumed) replayed through
/// <see cref="Credits"/>, every call the same at the same tick
/// (credits.txt's lines laid out in their fonts and columns, each frame
/// made and freed, each step of the scroll with its offset, rate and the
/// out-takes' window); the fonts' leading and space; and every out-take
/// run on its own against a blank story, nothing thrown and its own lines
/// said (the Zoq-Fot-Pik's fourteen, its two speakers in turn).
/// </summary>
[Trait("Topic", "drawing")]
public class CreditsTests
{
    private static readonly JsonElement Root = Golden.Load("credits");
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");

    public static IEnumerable<object[]> Scenarios() =>
        Root.GetProperty("scenarios").EnumerateArray().Select(s => new object[] { s.GetProperty("name").GetString()! });

    private static readonly Lazy<CreditsContent> Content = new(() => TestContent.With(p =>
    {
        var bg = Root.GetProperty("background").Ints();
        return new CreditsContent(StringTable.Load(p, CreditsContent.TableResource), bg[0], bg[1],
            CreditsContent.FontResources.Select(f => UqmFont.Load(p, f.Resource)).ToList());
    }));

    // The recorder's own tables (the edges credits.txt doesn't reach; one short enough for the scroll's resumed
    // branch), with the package's fonts.
    private static CreditsContent Table(string name) => new(
        StringTable.Parse(System.Text.Encoding.UTF8.GetBytes(Root.GetProperty($"{name}_table").GetString()!)),
        Content.Value.BackgroundWidth, Content.Value.BackgroundHeight, Content.Value.Fonts);

    /// <summary>The recording's stand-in for the talks: each page of an out-take's lines takes the ticks it gives.</summary>
    private sealed class RecordedOutTakes : IOutTakes
    {
        private readonly List<(string Conversation, int[] Pages, int Height)> _list;
        private int _index;
        private long _linesStart, _linesEnd;

        public RecordedOutTakes(JsonElement outtakes) => _list = outtakes.EnumerateArray()
            .Select(o => (o.GetProperty("conversation").GetString()!, o.GetProperty("pages").Ints(), o.GetProperty("height").GetInt32()))
            .ToList();

        public int Count => _list.Count;
        public string Conversation(int index) => _list[index].Conversation;
        public int WindowHeight(int index) => _list[index].Height;

        // The stand-in's: the Zoq-Fot-Pik's Intro plays its lines (ZFPTalkSegue); the port's says so of its talk
        // (OutTakeLinesSaid checks they agree).
        public bool SeguesInIntro(int index) => _list[index].Conversation == "ZOQFOTPIK_CONVERSATION";
        public void Begin(int index, long now) => _index = index;
        public void StartLines(long now) => (_linesStart, _linesEnd) = (now, now + _list[_index].Pages.Sum());
        public bool Talking(long now) => now < _linesEnd;
        public void Skip(long now) => _linesEnd = now;

        // The stand-in's FastReverse_Page: the page before the one playing from its start, the first again from the
        // first, the last once they're over.
        public void Back(long now)
        {
            var pages = _list[_index].Pages;
            int k = pages.Length - 1;
            if (Talking(now))
            {
                long end = 0;
                for (k = 0; k < pages.Length; ++k)
                    if (now - _linesStart < (end += pages[k]))
                        break;
                k = Math.Max(k - 1, 0);
            }
            _linesStart = now - pages.Take(k).Sum();
            _linesEnd = _linesStart + pages.Sum();
        }

        // The stand-in's FastForward_Page: the next page from its start, or the end from the last.
        public void Forward(long now)
        {
            if (!Talking(now))
                return;
            var pages = _list[_index].Pages;
            long end = 0;
            int k = 0;
            for (; k < pages.Length; ++k)
                if (now - _linesStart < (end += pages[k]))
                    break;
            if (k + 1 >= pages.Length)
                _linesEnd = now;
            else
                (_linesStart, _linesEnd) = (now - end, now - end + pages.Sum());
        }
        public void End(long now) { }
    }

    private static JsonNode? Node(object? o) => o switch
    {
        null => null,
        int i => JsonValue.Create(i),
        long l => JsonValue.Create(l),
        string s => JsonValue.Create(s),
        int[][] a => new JsonArray(a.Select(Node).ToArray()),
        int[] a => new JsonArray(a.Select(v => (JsonNode?)JsonValue.Create(v)).ToArray()),
        _ => throw new InvalidOperationException($"an argument {o.GetType()}"),
    };

    private static string Json(CreditsCall c) =>
        new JsonArray(new JsonNode?[] { JsonValue.Create(c.Time), JsonValue.Create(c.Name) }.Concat(c.Args.Select(Node)).ToArray()).ToJsonString();

    [ContentTheory]
    [MemberData(nameof(Scenarios))]
    public void CallsMatchUqm(string name)
    {
        var s = Root.GetProperty("scenarios").EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        bool withOutTakes = s.GetProperty("outtakes").GetBoolean();
        string table = s.GetProperty("table").GetString()!;
        var content = table == "credits" ? Content.Value : Table(table);
        var credits = new Credits(content, withOutTakes ? new RecordedOutTakes(Root.GetProperty("outtakes")) : null);
        foreach (var k in s.GetProperty("keys").EnumerateArray())
            credits.Press(Enum.Parse<CreditsKey>(k[1].GetString()!, ignoreCase: true), k[0].GetInt64());
        credits.Finish();
        var want = s.GetProperty("calls").EnumerateArray().Select(c => JsonNode.Parse(c.GetRawText())!.ToJsonString()).ToList();
        var got = credits.Calls.Select(Json).ToList();
        for (int i = 0; i < Math.Min(want.Count, got.Count); ++i)
            Assert.True(want[i] == got[i], $"{name}: call {i}\n  UQM:  {want[i]}\n  port: {got[i]}\n  before: {(i > 0 ? got[i - 1] : "")}");
        Assert.Equal(want.Count, got.Count);
        Assert.True(credits.Done);
    }

    /// <summary>The credits step by step as the client runs them (Advance a little at a time) make the same calls as run through.</summary>
    [ContentFact]
    public void AdvancingStepByStepMatchesARunThrough()
    {
        var s = Root.GetProperty("scenarios").EnumerateArray().Single(x => x.GetProperty("name").GetString() == "outtakes-keys");
        Credits Make()
        {
            var c = new Credits(Content.Value, new RecordedOutTakes(Root.GetProperty("outtakes")));
            foreach (var k in s.GetProperty("keys").EnumerateArray())
                c.Press(Enum.Parse<CreditsKey>(k[1].GetString()!, ignoreCase: true), k[0].GetInt64());
            return c;
        }
        var whole = Make();
        whole.Finish();
        var stepped = Make();
        for (long t = 0; !stepped.Done; t += 14)
        {
            stepped.Advance(t);
            Assert.True(stepped.Done || stepped.Now > t, $"stopped at {stepped.Now} short of {t}");
        }
        Assert.Equal(whole.Calls.Select(Json), stepped.Calls.Select(Json));
    }

    [ContentFact]
    public void FontsMatchUqm()
    {
        var fonts = Content.Value.Fonts;
        var recorded = Root.GetProperty("fonts").EnumerateArray().Select(f => f.Ints()).ToList();
        Assert.Equal(CreditsContent.FontResources.Count, recorded.Count);
        for (int i = 0; i < recorded.Count; ++i)
        {
            Assert.Equal(recorded[i][0], CreditsContent.FontResources[i].Size);
            Assert.Equal(recorded[i][1], fonts[i].Leading);
            Assert.Equal(recorded[i][2], fonts[i].TextRect(" "u8, int.MaxValue).Width);
        }
    }

    private static readonly Lazy<TalkLibrary> Library = new(() =>
        TestContent.With(p => TalkLibrary.Load(p, ConversationScripts.Load(DataDir))));
    private static readonly StoryRules Rules = StoryRules.Load(DataDir);

    /// <summary>
    /// Every out-take, in UQM's order (the recording's), run against a blank
    /// story: nothing thrown, the talk over in peace, its lines said (each
    /// one subtitled), the Zoq-Fot-Pik's fourteen from its two speakers in
    /// turn, its Intro playing them itself (the stand-in's ZFPTalkSegue) and
    /// no other's.
    /// </summary>
    [ContentFact]
    public void OutTakeLinesSaid()
    {
        var recorded = Root.GetProperty("outtakes").EnumerateArray().ToList();
        Assert.Equal(recorded.Count, OutTakes.Count);
        for (int i = 0; i < OutTakes.Count; ++i)
        {
            var o = OutTakes.Run(Library.Value, Rules, i);
            Assert.Equal(recorded[i].GetProperty("conversation").GetString(), o.Conversation);
            Assert.Equal(recorded[i].GetProperty("script").GetString(), o.Script);
            Assert.True(o.Talk.Ended, $"{o.Script}: the talk isn't over");
            Assert.Equal(Segue.Peace, o.Talk.Segue);
            Assert.NotEmpty(o.View.Lines);
            Assert.All(o.View.Lines, l => Assert.False(string.IsNullOrWhiteSpace(l), $"{o.Script}: a line with no words"));
            Assert.Empty(o.View.Replies);
            Assert.Equal(o.Conversation == "ZOQFOTPIK_CONVERSATION", o.SeguesInIntro);
            if (o.Script == "zoqfot")
            {
                Assert.Equal(14, o.View.Lines.Count);
                Assert.Equal(Enumerable.Range(0, 14).Select(k => k % 2 == 0 ? "SelectAlienZOQ" : "SelectAlienPIK"), o.View.Speakers!);
            }
        }
    }

    /// <summary>
    /// The recording's stand-in gives each out-take as many pages as the
    /// port's has: its OUT_TAKES lines' subtitle pages, as the
    /// communication screen pages them.
    /// </summary>
    [ContentFact]
    public void RecordedPagesAreTheOutTakes()
    {
        var recorded = Root.GetProperty("outtakes").EnumerateArray().ToList();
        for (int i = 0; i < OutTakes.Count; ++i)
        {
            var o = OutTakes.Run(Library.Value, Rules, i);
            Assert.True(recorded[i].GetProperty("pages").GetArrayLength() == OutTakePlayer.PageTicks(o.View).Length,
                $"{o.Script}: {recorded[i].GetProperty("pages").GetArrayLength()} pages recorded, the port's {OutTakePlayer.PageTicks(o.View).Length}");
        }
    }

    /// <summary>
    /// With the voice add-on, which names the out-takes' clips but has no
    /// files for them, UQM plays them as silence with the pages at the
    /// add-on's timestamps (the last for its text's length): so do the
    /// player and the communication screen, silent.
    /// </summary>
    [VoiceFact]
    public void WithTheVoiceAddonTheOutTakesPagesTurnAtItsTimestamps()
    {
        var list = Enumerable.Range(0, OutTakes.Count).Select(i => OutTakes.Run(Library.Value, Rules, i)).ToList();
        var scripts = ConversationScripts.Load(DataDir);
        TestAddons.WithVoice(package =>
        {
            var voices = new VoiceClips(package);
            var sheets = new AnimationSheets(package);
            var heights = list.Select(_ => 100).ToList();
            var player = new OutTakePlayer(list, i => heights[i], voices);
            for (int i = 0; i < list.Count; ++i)
            {
                var o = list[i];
                var race = scripts[o.Script].Description;
                // Each line's own timestamps and its text's length past them (its last page's; the Kohr-Ah's, whose
                // timestamps are one short, its last two's, where UQM drops the last: differences.md row 133).
                var lines = Conversation.Load(package, race.Phrases).Entries.Where(e => e.Name.StartsWith("OUT_TAKES", StringComparison.Ordinal)).ToList();
                Assert.Equal(o.View.Lines.Count, lines.Count);
                long millis = lines.Sum(e => Conversation.ParseTimeStamps(e.TimeStamps).Sum() + CommText.SplitPages(Encoding.UTF8.GetBytes(e.Text)).Skip(Conversation.ParseTimeStamps(e.TimeStamps).Length).Sum(p => p.Millis));
                long ticks = OutTakePlayer.LinesTicks(o.View, voices);
                Assert.InRange(ticks, millis * 840 / 1000 - lines.Count, millis * 840 / 1000 + lines.Count);
                Assert.Equal(OutTakePlayer.PageTicks(o.View).Length, OutTakePlayer.PageTicks(o.View, voices).Length);
                Assert.True(ticks != OutTakePlayer.LinesTicks(o.View), $"{o.Script}: at its text's pace");
                player.Begin(i, 0);
                player.StartLines(0);
                Assert.True(player.Talking(ticks - 1), $"{o.Script}: over before {ticks}");
                Assert.False(player.Talking(ticks), $"{o.Script}: still talking at {ticks}");
                var screen = new CommScreen(new AlienWindow(sheets, package, race, 1, 0), race, UqmFont.Load(package, race.Font), UqmFont.Load(package, "font.player"),
                    UqmFont.Load(package, "font.tiny"), 0, CommSpeakers.For(o.Script), o.View.Screen, voices);
                screen.Show(o.View.Lines, "", Array.Empty<string>(), 0, 1000, o.View.Speakers, o.View.Screen, o.View.Parts);
                Assert.Null(screen.Speech);
                screen.Update(1000 + ticks - 1);
                Assert.True(screen.Talking, $"{o.Script}: the screen's over before {ticks}");
                screen.Update(1000 + ticks);
                Assert.False(screen.Talking, $"{o.Script}: the screen's still talking at {ticks}");
            }
            double Seconds(string script, IVoiceClips? v) => Math.Round(OutTakePlayer.LinesTicks(list.Single(o => o.Script == script).View, v) / 840.0, 1);
            Assert.Equal((58.2, 49.2), (Seconds("urquan", voices), Seconds("urquan", null)));
            Assert.Equal((42.4, 37.5), (Seconds("druuge", voices), Seconds("druuge", null)));
            return 0;
        });
    }

    // Where page k of these pages starts, from the lines' start.
    private static long StartOf(long[] pages, int k) => pages.Take(k).Sum();

    // The page playing t ticks into these pages.
    private static int PageAt(long[] pages, long t)
    {
        int k = 0;
        for (long end = 0; k < pages.Length - 1 && t >= (end += pages[k]); ++k)
        {
        }
        return k;
    }

    /// <summary>
    /// The client's out-takes (<see cref="OutTakePlayer"/>) over the credits:
    /// every one begun, its lines started and ended, in UQM's order, each
    /// lasting as long as the communication screen plays them (a
    /// <see cref="CommScreen"/> of its view, talking until then and no
    /// longer), the window as tall as its race's picture; a right goes a page
    /// on, from the last page but one to the last and from the last to the
    /// end (the Zoq-Fot-Pik's, the screen's pages and the player's
    /// agreeing), a cancel skips the lines, a left goes a page back, and a
    /// left in a last replay plays the last page again to its end before
    /// the out-take ends (a second one there a page back from it, on the
    /// screen); then the credits run through and a select ends them.
    /// </summary>
    [ContentFact]
    public void TheClientsOutTakesPlayOverTheCredits()
    {
        var list = Enumerable.Range(0, OutTakes.Count).Select(i => OutTakes.Run(Library.Value, Rules, i)).ToList();
        var scripts = ConversationScripts.Load(DataDir);
        var heights = Root.GetProperty("outtakes").EnumerateArray().Select(o => o.GetProperty("height").GetInt32()).ToList();
        var player = new OutTakePlayer(list, i => heights[i]);
        var credits = new Credits(Content.Value, player);
        var pages = list.Select(o => OutTakePlayer.PageTicks(o.View)).ToList();
        // Runs the credits on till DONE (failing, not hanging, if the out-takes end first).
        void RunTo(Func<bool> done)
        {
            while (!done())
            {
                Assert.False(credits.OutTakesOver, "the out-takes ended first");
                credits.Advance(credits.Now + 1);
            }
        }
        OutTakeEvent Event(string kind, int index, int nth = 0)
        {
            RunTo(() => player.Events.Count(e => e.Kind == kind && e.Index == index) > nth);
            return player.Events.Where(e => e.Kind == kind && e.Index == index).ElementAt(nth);
        }
        // The first's (the Zoq-Fot-Pik's) lines: a right halfway through their last page but one (to the last), and
        // one halfway through the last (they end).
        var zfp = pages[0];
        Assert.True(zfp.Length > 2, "the Zoq-Fot-Pik's lines have two pages or fewer");
        long first = Event("lines", 0).Time;
        credits.Press(CreditsKey.Right, first + StartOf(zfp, zfp.Length - 2) + zfp[^2] / 2);
        long toLast = Event("forward", 0).Time;
        credits.Press(CreditsKey.Right, toLast + zfp[^1] / 2);
        long firstEnd = Event("forward", 0, 1).Time;
        // Skip the third's lines; a left halfway through the fourth's third page (to the second); a left in the
        // fifth's last replay.
        long third = Event("lines", 2).Time;
        credits.Press(CreditsKey.Cancel, third + 100);
        long fourth = Event("lines", 3).Time;
        credits.Press(CreditsKey.Left, fourth + StartOf(pages[3], 2) + pages[3][2] / 2);
        long fourthBack = Event("replay", 3).Time;
        int fourthPage = Math.Max(PageAt(pages[3], fourthBack - fourth) - 1, 0);
        Assert.Equal(1, fourthPage);
        long fourthEnd = fourthBack + pages[3].Skip(fourthPage).Sum();
        RunTo(() => credits.Calls.Count(c => c.Name == "talked") >= 5);
        long fifthTalked = credits.Calls.Last(c => c.Name == "talked").Time;
        credits.Press(CreditsKey.Left, fifthTalked + 100);
        while (!credits.OutTakesOver)
            credits.Advance(credits.Now + 1);
        var begun = player.Events.Where(e => e.Kind == "begin").Select(e => e.Index).ToList();
        Assert.Equal(Enumerable.Range(0, OutTakes.Count), begun);
        Assert.Equal(new[] { 0, 0 }, player.Events.Where(e => e.Kind == "forward").Select(e => e.Index));
        Assert.Equal(new[] { 2 }, player.Events.Where(e => e.Kind == "skip").Select(e => e.Index));
        Assert.Equal(new[] { 3, 4 }, player.Events.Where(e => e.Kind == "replay").Select(e => e.Index));
        // The fifth's last replay: its last page played again to its end (the window not left partway), then two
        // seconds more.
        long fifthReplay = player.Events.Single(e => e.Kind == "replay" && e.Index == 4).Time;
        long fifthReplayed = credits.Calls.Single(c => c.Name == "replayed").Time;
        Assert.InRange(fifthReplayed - (fifthReplay + pages[4][^1]), 0, Credits.OneSecond / 60 * 3);
        long fifthEnd = player.Events.Single(e => e.Kind == "end" && e.Index == 4).Time;
        Assert.InRange(fifthEnd - fifthReplayed, Credits.OneSecond * 2, Credits.OneSecond * 2 + Credits.OneSecond / 10);
        var talked = credits.Calls.Where(c => c.Name == "talked").Select(c => c.Time).ToList();
        var lines = player.Events.Where(e => e.Kind == "lines").ToList();
        Assert.Equal(OutTakes.Count, lines.Count);
        var sheets = TestContent.With(p => new AnimationSheets(p));
        for (int i = 0; i < lines.Count; ++i)
        {
            long ticks = OutTakePlayer.LinesTicks(list[i].View);
            Assert.True(ticks > 0, $"{list[i].Script}: no time");
            long end = i == 0 ? firstEnd : i == 2 ? third + 100 : i == 3 ? fourthEnd : lines[i].Time + ticks;
            // The lines' loop ends on its first pass (ONE_SECOND / 60 apart) at or after the lines' end, its sleep done (a key
            // seen on the first pass after it).
            Assert.InRange(talked[i] - end, 0, Credits.OneSecond / 60 * 3);
            // The communication screen plays them for as long.
            var race = scripts[list[i].Script].Description;
            var window = TestContent.With(p => new AlienWindow(sheets, p, race, 1, 0));
            Assert.Equal(heights[i], window.Height);
            var font = TestContent.With(p => UqmFont.Load(p, race.Font));
            var player2 = TestContent.With(p => UqmFont.Load(p, "font.player"));
            var tiny = TestContent.With(p => UqmFont.Load(p, "font.tiny"));
            var screen = new CommScreen(window, race, font, player2, tiny, 0, CommSpeakers.For(list[i].Script), list[i].View.Screen);
            screen.Show(list[i].View.Lines, "", Array.Empty<string>(), 0, 1000, list[i].View.Speakers, list[i].View.Screen);
            screen.Update(1000 + ticks - 1);
            Assert.True(screen.Talking, $"{list[i].Script}: over before {ticks}");
            screen.Update(1000 + ticks);
            Assert.False(screen.Talking, $"{list[i].Script}: still talking at {ticks}");
            long now = 1000 + ticks + 100;
            // The lines again from their first page: the last page (Left once they're over), then lefts to the first.
            static void FromTheFirst(CommScreen on)
            {
                on.Page(TalkPage.Last);
                while (on.PageShown > 0)
                    on.Page(TalkPage.Back);
            }
            void TalksFor(long left, string what)
            {
                screen.Update(now + left - 1);
                Assert.True(screen.Talking, $"{list[i].Script}: the screen's lines over before the player's after {what}");
                screen.Update(now + left);
                Assert.False(screen.Talking, $"{list[i].Script}: the screen's lines still on after the player's after {what}");
            }
            if (i == 0)
            {
                // The screen's rights as the player's: from the last page but one to the last, then from the last to the
                // end at once.
                screen.Update(now);
                FromTheFirst(screen);
                now += StartOf(zfp, zfp.Length - 2) + zfp[^2] / 2;
                screen.Update(now);
                screen.Page(TalkPage.Forward);
                Assert.True(screen.Talking, "zoqfot: a right on the last page but one ended the lines");
                screen.Update(now + zfp[^1] / 2);
                Assert.True(screen.Talking, "zoqfot: the last page over before its time");
                screen.Page(TalkPage.Forward);
                Assert.False(screen.Talking, "zoqfot: a right on the last page didn't end the lines");
                now += zfp[^1] / 2;
                screen.Update(now);
                FromTheFirst(screen);
                now += zfp[0] / 2;
                screen.Update(now);
                screen.Page(TalkPage.Forward);
                TalksFor(zfp.Skip(1).Sum(), "a right on the first page");
                // The talk's intro (the Zoq-Fot-Pik's alone of the out-takes have one), on a screen without the
                // speakers' callbacks (their switches run it too): a replay started as the last lines' talking stops
                // talks once it has stopped; a left mid-lines doesn't run the intro again (FastReverse_Page only moves
                // the stream); one after the lines does (TalkSegue's setRunIntroAnim).
                var quietWindow = TestContent.With(p => new AlienWindow(sheets, p, race, 1, 0));
                var quiet = new CommScreen(quietWindow, race, font, player2, tiny, 0, null, list[i].View.Screen);
                long q = 1000;
                quiet.Show(list[i].View.Lines, "", Array.Empty<string>(), 0, q, list[i].View.Speakers, list[i].View.Screen);
                void Frames(long to)
                {
                    while (q < to)
                        quiet.Update(q = Math.Min(q + Credits.OneSecond / 60, to));
                }
                Frames(q + ticks);
                Assert.False(quiet.Talking, "zoqfot: the quiet screen's lines still on");
                FromTheFirst(quiet);
                Frames(q + zfp[0] + zfp[1] / 2);
                Assert.True(quiet.Window.Animation.Running, "zoqfot: a replay started as the talking stopped doesn't talk");
                Assert.False(quiet.Window.Animation.Intro, "zoqfot: the talk's intro still on halfway through the second page");
                quiet.Page(TalkPage.Back);
                Assert.False(quiet.Window.Animation.Intro, "zoqfot: a left mid-lines ran the talk's intro again");
                Frames(q + ticks + Credits.OneSecond);
                Assert.False(quiet.Talking || quiet.Window.Animation.Running, "zoqfot: the quiet screen still talking");
                quiet.Page(TalkPage.Back);
                Assert.True(quiet.Window.Animation.Intro, "zoqfot: a left after the lines didn't run the talk's intro");
            }
            else if (i == 3)
            {
                // The screen's left on the third page: the second from its start, talking till the player's end.
                screen.Update(now);
                FromTheFirst(screen);
                now += fourthBack - fourth;
                screen.Update(now);
                screen.Page(TalkPage.Back);
                TalksFor(fourthEnd - fourthBack, "a left");
            }
            else if (i == 4)
            {
                // The screen's left after the lines: the last page alone; another halfway through it, the page before.
                screen.Update(now);
                screen.Page(TalkPage.Back);
                TalksFor(pages[4][^1], "a left after the lines");
                now += pages[4][^1];
                screen.Page(TalkPage.Back);
                now += pages[4][^1] / 2;
                screen.Update(now);
                screen.Page(TalkPage.Back);
                TalksFor(pages[4][^2] + pages[4][^1], "a left on the last page");
                // And on the first page, that page again.
                now += pages[4][^2] + pages[4][^1];
                screen.Update(now);
                FromTheFirst(screen);
                now += pages[4][0] / 2;
                screen.Update(now);
                screen.Page(TalkPage.Back);
                TalksFor(pages[4].Sum(), "a left on the first page");
            }
        }
        // Then the credits roll on to their end, and a select ends them.
        while (!credits.RunThrough)
            credits.Advance(credits.Now + 1000);
        credits.Press(CreditsKey.Select, credits.Now + 100);
        credits.Finish();
        Assert.True(credits.Done);
        Assert.Equal(-1, player.Current);
        Assert.Equal("end", player.Events[^1].Kind);
    }
}
