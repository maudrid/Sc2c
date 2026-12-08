// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using System.Text.Json.Nodes;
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
        public void StartLines(long now) => Replay(now);
        public bool Talking(long now) => now < _linesEnd;
        public void Skip(long now) => _linesEnd = now;
        public void Replay(long now) => (_linesStart, _linesEnd) = (now, now + _list[_index].Pages.Sum());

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
    /// The client's out-takes (<see cref="OutTakePlayer"/>) over the credits:
    /// every one begun, its lines started and ended, in UQM's order, each
    /// lasting as long as the communication screen plays them (a
    /// <see cref="CommScreen"/> of its view, talking until then and no
    /// longer), the window as tall as its race's picture; a right goes a page
    /// on (the Zoq-Fot-Pik's, the screen's pages and the player's agreeing),
    /// a cancel skips the lines, a left plays them again, and a left in a
    /// last replay plays them again to their end before the out-take ends;
    /// then the credits run through and a select ends them.
    /// </summary>
    [ContentFact]
    public void TheClientsOutTakesPlayOverTheCredits()
    {
        var list = Enumerable.Range(0, OutTakes.Count).Select(i => OutTakes.Run(Library.Value, Rules, i)).ToList();
        var scripts = ConversationScripts.Load(DataDir);
        var heights = Root.GetProperty("outtakes").EnumerateArray().Select(o => o.GetProperty("height").GetInt32()).ToList();
        var player = new OutTakePlayer(list, i => heights[i]);
        var credits = new Credits(Content.Value, player);
        // A right a second into the first's lines (the Zoq-Fot-Pik's, a page on); run to the third's lines, skip
        // them; run to the fourth's lines, play them again a second in; a left in the fifth's last replay.
        long LinesAt(int index)
        {
            while (!player.Events.Any(e => e.Kind == "lines" && e.Index == index))
                credits.Advance(credits.Now + 1);
            return player.Events.Single(e => e.Kind == "lines" && e.Index == index).Time;
        }
        long first = LinesAt(0);
        credits.Press(CreditsKey.Right, first + Credits.OneSecond);
        long third = LinesAt(2);
        credits.Press(CreditsKey.Cancel, third + 100);
        long fourth = LinesAt(3);
        credits.Press(CreditsKey.Left, fourth + Credits.OneSecond);
        while (credits.Calls.Count(c => c.Name == "talked") < 5)
            credits.Advance(credits.Now + 1);
        long fifthTalked = credits.Calls.Last(c => c.Name == "talked").Time;
        credits.Press(CreditsKey.Left, fifthTalked + 100);
        while (!credits.OutTakesOver)
            credits.Advance(credits.Now + 1);
        var begun = player.Events.Where(e => e.Kind == "begin").Select(e => e.Index).ToList();
        Assert.Equal(Enumerable.Range(0, OutTakes.Count), begun);
        Assert.Equal(new[] { 0 }, player.Events.Where(e => e.Kind == "forward").Select(e => e.Index));
        Assert.Equal(new[] { 2 }, player.Events.Where(e => e.Kind == "skip").Select(e => e.Index));
        Assert.Equal(new[] { 3, 4 }, player.Events.Where(e => e.Kind == "replay").Select(e => e.Index));
        // The fifth's last replay: its lines played again to their end (the window not left partway), then two
        // seconds more.
        long fifthReplay = player.Events.Single(e => e.Kind == "replay" && e.Index == 4).Time;
        long fifthReplayed = credits.Calls.Single(c => c.Name == "replayed").Time;
        long fifthTicks = OutTakePlayer.LinesTicks(list[4].View.Lines);
        Assert.InRange(fifthReplayed - (fifthReplay + fifthTicks), 0, Credits.OneSecond / 60 * 3);
        long fifthEnd = player.Events.Single(e => e.Kind == "end" && e.Index == 4).Time;
        Assert.InRange(fifthEnd - fifthReplayed, Credits.OneSecond * 2, Credits.OneSecond * 2 + Credits.OneSecond / 10);
        // The Zoq-Fot-Pik's right: the next page from its start, the lines ending as the screen's do after it.
        var zfpPages = OutTakePlayer.PageTicks(list[0].View.Lines);
        Assert.True(zfpPages.Length > 1, "the Zoq-Fot-Pik's lines have one page");
        long passed = 0;
        int k = 0;
        while (Credits.OneSecond >= (passed += zfpPages[k]))
            ++k;
        long firstEnd = first + Credits.OneSecond + zfpPages.Skip(k + 1).Sum();
        var talked = credits.Calls.Where(c => c.Name == "talked").Select(c => c.Time).ToList();
        var lines = player.Events.Where(e => e.Kind == "lines").ToList();
        Assert.Equal(OutTakes.Count, lines.Count);
        var windows = new Dictionary<string, AlienWindow>();
        var sheets = TestContent.With(p => new AnimationSheets(p));
        for (int i = 0; i < lines.Count; ++i)
        {
            long ticks = OutTakePlayer.LinesTicks(list[i].View.Lines);
            Assert.True(ticks > 0, $"{list[i].Script}: no time");
            long end = i == 0 ? firstEnd : i == 2 ? third + 100 : i == 3 ? fourth + Credits.OneSecond + ticks : lines[i].Time + ticks;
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
            if (i == 0)
            {
                // The screen's Forward a second in: talking till the player's end and no longer.
                screen.Page(TalkPage.Replay);
                screen.Update(1000 + ticks + Credits.OneSecond);
                screen.Forward();
                long left = firstEnd - (first + Credits.OneSecond);
                screen.Update(1000 + ticks + Credits.OneSecond + left - 1);
                Assert.True(screen.Talking, "zoqfot: the screen's lines over before the player's after a right");
                screen.Update(1000 + ticks + Credits.OneSecond + left);
                Assert.False(screen.Talking, "zoqfot: the screen's lines still on after the player's after a right");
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
