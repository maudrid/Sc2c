// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.
//
// Ported from The Ur-Quan Masters 0.8.0 (src/uqm/credits.c: OutTakes),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors, under the GNU GPL 2 or later.

using Crateris.Core.Story;
using Crateris.Core.World;

namespace Crateris.Core.Comm;

/// <summary>
/// One out-take run (the endgame plan's item 10): its conversation and
/// script, the talk as it ran, and what the communication screen is given
/// of it (its lines, each line's speaker, its screen).
/// </summary>
public sealed record OutTake(string Conversation, string Script, Talk Talk, TalkView View)
{
    /// <summary>
    /// Whether the script's Intro plays its lines itself (an AlienTalkSegue
    /// before the talk's input loop: the Zoq-Fot-Pik's ZFPTalkSegue), so the
    /// loop's first pass is its last replay (credits.c's out-takes' timing).
    /// </summary>
    public bool SeguesInIntro => Talk.Events.Any(e => e is TalkWait);
}

/// <summary>
/// The fifteen out-takes over the credits (credits.c's OutTakes): each
/// race's script run on the client with <see cref="TalkActivity.WonLastBattle"/>
/// against a blank story made for it and thrown away after (the endgame
/// plan's Co-op rules: each init picks peace on WON_LAST_BATTLE and its
/// Intro says its out-take lines and returns before reading anything else,
/// so no story is needed; what it writes goes nowhere). Subtitles are
/// always on here: the out-takes have no voices.
/// </summary>
public static class OutTakes
{
    /// <summary>credits.c's outtake_list, in its order: each conversation and the script that runs it.</summary>
    public static readonly IReadOnlyList<(string Conversation, string Script)> List = new[]
    {
        ("ZOQFOTPIK_CONVERSATION", "zoqfot"),
        ("TALKING_PET_CONVERSATION", "talkpet"),
        ("ORZ_CONVERSATION", "orz"),
        ("UTWIG_CONVERSATION", "utwig"),
        ("THRADD_CONVERSATION", "thradd"),
        ("SUPOX_CONVERSATION", "supox"),
        ("SYREEN_CONVERSATION", "syreen"),
        ("SHOFIXTI_CONVERSATION", "shofixt"),
        ("PKUNK_CONVERSATION", "pkunk"),
        ("YEHAT_CONVERSATION", "yehat"),
        ("DRUUGE_CONVERSATION", "druuge"),
        ("URQUAN_CONVERSATION", "urquan"),
        ("VUX_CONVERSATION", "vux"),
        ("BLACKURQ_CONVERSATION", "blackur"),
        ("ARILOU_CONVERSATION", "arilou"),
    };

    /// <summary>NUM_OUTTAKES.</summary>
    public static int Count => List.Count;

    /// <summary>
    /// Runs out-take <paramref name="index"/> (0 to 14): its script on a
    /// new talk against a new game's story on the game's first day (thrown
    /// away after), a blank ship, no fields of its own, where the talk is
    /// <see cref="TalkActivity.WonLastBattle"/>. Its lines are said at once;
    /// the talk has ended, in peace.
    /// </summary>
    public static OutTake Run(TalkLibrary library, StoryRules rules, int index, uint seed = 12345)
    {
        var (conversation, script) = List[index];
        var clock = new GameClock(2155, 2, 17);
        var story = StoryState.NewGame(rules, clock);
        var talk = library.Create(script, story, new Dictionary<string, int>(), new BlankShip(), clock, seed);
        talk.Activity = TalkActivity.WonLastBattle;
        talk.Start();
        return new OutTake(conversation, script, talk, TalkView.OfOutTake(talk));
    }

    /// <summary>The ship an out-take's talk is given: nothing aboard (the out-takes read none of it).</summary>
    private sealed class BlankShip : ITalkShip
    {
        public string CaptainName => "";
        public string ShipName => "";
        public int Crew { get; set; }
        public int CrewCapacity => 0;
        public uint Fuel { get; set; }
        public uint FuelCapacity => 0;
        public int Landers { get; set; }
        public uint ResourceUnits { get; set; }
        public IList<int> Minerals { get; } = new int[8];
        public int BioData { get; set; }
        public int Thrusters => 0;
        public int Jets => 0;
        public IReadOnlyList<string?> ModuleSlots { get; } = new string?[16];
        public int EscortsWorth => 0;
        public IReadOnlyList<int> EscortRaces { get; } = Array.Empty<int>();
        public int EscortRoom => 0;
        public int AddEscorts(int race, int count, Func<uint> random) => 0;
        public int RemoveEscorts(int race, int count) => 0;
        public void SetEscortCrewComplement(int race, int crew, int captain) { }
        public int Device(string field) => 0;
        public void SetDevice(string field, int value) { }
        public bool IsHost => true;
    }
}
