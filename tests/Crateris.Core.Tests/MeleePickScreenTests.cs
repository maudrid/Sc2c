// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Globalization;
using System.Text.Json;
using Crateris.Core.Combat;
using Crateris.Core.Melee;
using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Core.Tests;

/// <summary>A melee of only what its picks see: who picks, the teams, the dead, the sides picking.</summary>
internal sealed class PickBoard : IMeleePicks
{
    public readonly MeleePicker[] Pickers = { MeleePicker.Here, MeleePicker.Here };
    public readonly MeleeTeam[] Teams = new MeleeTeam[2];
    public readonly HashSet<(int Side, int Slot)> Dead = new();
    public readonly List<int> Waiting = new();

    /// <summary>The slot of each side's last pick, -1 for none.</summary>
    public readonly int[] Taken = { -1, -1 };

    /// <summary>The ship "?" gives a side.</summary>
    public Func<int, int>? AtRandom;

    public PickBoard(MeleeTeam bottom, MeleeTeam top) => (Teams[MeleeBattle.Bottom], Teams[MeleeBattle.Top]) = (bottom, top);

    public bool Has(int side, int slot) => slot is >= 0 and < MeleeTeam.Slots && Teams[side][slot] != MeleeShip.None && !Dead.Contains((side, slot));

    /// <summary>Both sides asked for a ship, or one.</summary>
    public void Ask(params int[] sides)
    {
        Waiting.Clear();
        Waiting.AddRange(sides);
        foreach (int side in sides)
            Taken[side] = -1;
    }

    /// <summary>A ship dies: its side asked for the next, or the battle over.</summary>
    public void Die(int side, int slot)
    {
        Assert.True(Dead.Add((side, slot)));
        if (Enumerable.Range(0, MeleeTeam.Slots).Any(s => Has(side, s)))
            Ask(side);
        else
            Over = true;
    }

    public IReadOnlyList<int> Picking => Waiting;
    public MeleePicker Picker(int side) => Pickers[side];
    public MeleeTeam Team(int side) => Teams[side];
    public int StartingValue(int side) => Enumerable.Range(0, MeleeTeam.Slots).Where(s => Teams[side][s] != MeleeShip.None).Sum(s => Cost(side, s));
    public int Value(int side) => Enumerable.Range(0, MeleeTeam.Slots).Where(s => Has(side, s)).Sum(s => Cost(side, s));
    private int Cost(int side, int slot) => MeleeSetupScreenTests.Ships[Teams[side][slot].Id()].Cost;
    public bool CrossedOut(int side, int slot) => Dead.Contains((side, slot));
    public bool Over { get; set; }

    public bool Pick(int side, int? slot)
    {
        Assert.Contains(side, Waiting);
        int ship = slot ?? AtRandom?.Invoke(side) ?? Enumerable.Range(0, MeleeTeam.Slots).First(s => Has(side, s));
        if (!Has(side, ship))
        {
            Assert.NotNull(slot);
            return false;
        }
        Taken[side] = ship;
        Waiting.Remove(side);
        return true;
    }
}

/// <summary>
/// A run of tests/golden/melee-pick.json (UQM's own pickmele.c driven by
/// keys) given to the port's pick screen, turn by turn.
/// </summary>
internal sealed class PickReplay
{
    public static readonly JsonElement Recorded = Golden.Load("melee-pick");

    public static IEnumerable<object[]> Names() =>
        Recorded.GetProperty("cases").EnumerateArray().Select(c => new object[] { c.GetProperty("name").GetString()! });

    /// <summary>A turn: when it is, its events, and what it left.</summary>
    public sealed record Row(long Time, bool Turn, string[] Events, string State, (int Row, int Column, bool Done, int Slot)?[] Sides,
        string[] Sounds, int Slept, int[] Draw);

    public readonly string Name;
    public readonly PickBoard Board;
    public readonly MeleePickScreen Screen;
    public readonly IReadOnlyList<Row> Rows;
    public int At { get; private set; }

    private readonly int[] _dying = { -1, -1 };
    private MeleePickState _over = MeleePickState.Battle;   // what "Really Quit?" is over

    private static readonly Dictionary<string, MeleePickState> States = new()
    {
        ["fade"] = MeleePickState.FadeIn, ["pick"] = MeleePickState.Pick, ["battle"] = MeleePickState.Battle,
        ["confirm"] = MeleePickState.Confirm, ["over"] = MeleePickState.Over, ["setup"] = MeleePickState.Ended, ["quit"] = MeleePickState.Ended,
    };

    public PickReplay(string name)
    {
        Name = name;
        var run = Recorded.GetProperty("cases").EnumerateArray().Single(c => c.GetProperty("name").GetString() == name);
        var sides = run.GetProperty("sides").EnumerateArray().ToArray();
        MeleeTeam Team(JsonElement side) => MeleeTeam.Of(side[1].GetString()!, side[2].Ints().Select(s => (MeleeShip)s).ToArray());
        Board = new PickBoard(Team(sides[0]), Team(sides[1])) { AtRandom = side => Rows![At].Sides[side]!.Value.Slot };
        for (int side = 0; side < 2; ++side)
            Board.Pickers[side] = sides[side][0].GetString() switch
            {
                "human" => MeleePicker.Here,
                "computer" => MeleePicker.Computer,
                _ => MeleePicker.Elsewhere,
            };
        Board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
        Rows = Read(run.GetProperty("rows"));
        Screen = new MeleePickScreen(Board, Rows[0].Time);
    }

    private static List<Row> Read(JsonElement rows)
    {
        var read = new List<Row>();
        long clock = 434;   // StartMelee's fade, before the first
        foreach (var r in rows.EnumerateArray())
        {
            if (r.ValueKind == JsonValueKind.Number)
            {
                for (int n = r.GetInt32(); n > 0; --n)
                {
                    read.Add(read[^1] with { Time = clock, Turn = true, Events = Array.Empty<string>(), Sounds = Array.Empty<string>(), Draw = Array.Empty<int>() });
                    clock += read[^1].Slept;
                }
                continue;
            }
            bool turn = r[0].ValueKind != JsonValueKind.Null;
            clock += turn ? r[0].GetInt32() : 0;
            var sides = r[3].ValueKind == JsonValueKind.Null ? new (int, int, bool, int)?[] { null, null }
                : r[3].EnumerateArray().Select(s => s.ValueKind == JsonValueKind.Null ? ((int, int, bool, int)?)null
                    : (s[0].GetInt32(), s[1].GetInt32(), s[2].GetBoolean(), s[3].GetInt32())).ToArray();
            read.Add(new Row(clock, turn, r[1].EnumerateArray().Select(e => e.GetString()!).ToArray(), r[2].GetString()!, sides,
                r[4].EnumerateArray().Select(s => s.GetString()!).ToArray(), r[5].GetInt32(), r[6].Ints()));
            clock += turn ? read[^1].Slept : 0;
            if (!turn)
                clock += read[^1].Slept;
        }
        return read;
    }

    /// <summary>A key event: "P:Key" a side's battle key, "Key" a menu key by UQM's name; + down, - up, else both.</summary>
    public static void Send(MenuInput input, string ev)
    {
        char kind = ev[0] is '+' or '-' ? ev[0] : '=';
        string key = kind == '=' ? ev : ev[1..];
        if (key.Length > 2 && key[1] == ':')
        {
            var bit = Enum.Parse<BattleInput>(key[2..]);
            if (kind != '-')
                input.BattleKeyDown(key[0] - '0', bit);
            if (kind != '+')
                input.BattleKeyUp(key[0] - '0', bit);
            return;
        }
        var menu = MenuKeyBindings.Of(key);
        Assert.NotEqual(MenuKeys.None, menu);
        if (kind != '-')
            input.KeyDown(menu);
        if (kind != '+')
            input.KeyUp(menu);
    }

    private static int[] Numbers(string ev) => ev.Split(':').Skip(1).Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToArray();

    /// <summary>The next turn given to the screen: false at the end.</summary>
    public bool Next(out Row row, out string where)
    {
        row = Rows[Math.Min(At, Rows.Count - 1)];
        where = $"{Name}, turn {At} (at {row.Time}, [{string.Join(" ", row.Events)}])";
        if (At == Rows.Count)
            return false;
        foreach (string ev in row.Events)
        {
            if (ev == "F10")
                Screen.AskQuit();
            else if (ev.StartsWith("die:", StringComparison.Ordinal))
                _dying[Numbers(ev)[0]] = Numbers(ev)[1];
            else if (ev.StartsWith("from:", StringComparison.Ordinal))
            {
                var (side, slot) = (Numbers(ev)[0], Numbers(ev)[1]);
                if (slot == 65535)   // which it was: as UQM has it once it's heard
                    slot = Rows.Skip(At).First(r => r.Sides[side] is { Done: true }).Sides[side]!.Value.Slot;
                Assert.True(Board.Pick(side, slot), where);
            }
            else
                Send(Screen.Input, ev);
        }
        var before = _over;
        Screen.Step(row.Time);
        if (Screen.State != MeleePickState.Confirm)
            _over = Screen.State;
        // The battle's own turn, after the screen's: a ship dies, one a turn, the bottom's first.
        if (before == MeleePickState.Battle && Screen.State == MeleePickState.Battle && At > 0)
        {
            for (int side = 0; side < 2; ++side)
            {
                int slot = _dying[side];
                _dying[side] = -1;
                if (slot < 0 || !Board.Has(side, slot))
                    continue;
                Board.Die(side, slot);
                break;
            }
        }
        return ++At <= Rows.Count;
    }

    /// <summary>The run's turns up to the next, all given to the screen and compared.</summary>
    public void Check(Row row, string where)
    {
        Assert.True(States[row.State] == Screen.State, $"{where}: {Screen.State}, UQM's {row.State}");
        Assert.True(row.Sounds.SequenceEqual(Screen.Sounds.Select(s => s.ToString().ToLowerInvariant())),
            $"{where}: sounds [{string.Join(" ", Screen.Sounds)}], UQM's [{string.Join(" ", row.Sounds)}]");
        // The battle's own frame, a 24th of a second, is the battle's to wait.
        int slept = row.State == "battle" && row.Slept >= 35 ? row.Slept - 35 : row.Slept;
        Assert.True(row.Time + slept == Screen.Due, $"{where}: the next is due at {Screen.Due}, UQM's at {row.Time + slept}");
        for (int side = 0; side < 2; ++side)
        {
            var want = row.Sides[side];
            if (row.State is "pick" or "confirm" or "fade")
            {
                if (row.State == "fade")
                {   // UQM hasn't begun it: here "?" already, for the others to see
                    Assert.Null(want);
                    Assert.Equal((0, 7, false), Screen.CursorOf(side));
                    Assert.Equal(Board.Pickers[side], Screen.PickerOf(side));
                    continue;
                }
                Assert.True((want is { } w ? (w.Row, w.Column, w.Done) : ((int, int, bool)?)null) == Screen.CursorOf(side),
                    $"{where}: side {side} at {Screen.CursorOf(side)}, UQM's {want}");
            }
            else
                Assert.Null(Screen.CursorOf(side));
            if (want is { Done: true, Slot: >= 0 } picked)
                Assert.True(picked.Slot == Board.Taken[side], $"{where}: side {side} took {Board.Taken[side]}, UQM's {picked.Slot}");
        }
        if (row.State is "setup" or "quit")
            Assert.Equal(row.State == "quit" ? MeleePickOutcome.Quit : Board.Over ? MeleePickOutcome.Finished : MeleePickOutcome.GivenUp, Screen.Outcome);
        else
            Assert.Equal(MeleePickOutcome.None, Screen.Outcome);
    }
}

/// <summary>
/// Super Melee's picks and its game over (stage 6d item 5) against UQM's own
/// pickmele.c driven by keys (tests/golden/melee-pick.json,
/// tools/extract/golden/meleepick.c): each turn's cursors, picks, sounds and
/// waits. Then what UQM has no case of: another player's cursor, a side
/// whose player changes as it picks, two sides picking later at once.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleePickScreenTests
{
    public static IEnumerable<object[]> Runs() => PickReplay.Names();

    [Theory]
    [MemberData(nameof(Runs))]
    public void EachTurnGoesAsUqmsDoes(string name)
    {
        var run = new PickReplay(name);
        while (run.Next(out var row, out string where))
            run.Check(row, where);
    }

    [Fact]
    public void TheRunsPutEachSidesCursorEverywhereAndEndEachWay()
    {
        var seen = new HashSet<(int, int, int)>();
        var moves = new HashSet<(int, int)>();
        var ends = new HashSet<string>();
        int refused = 0, random = 0;
        foreach (string name in Runs().Select(r => (string)r[0]))
        {
            var rows = new PickReplay(name).Rows;
            for (int i = 1; i < rows.Count; ++i)
            {
                for (int side = 0; side < 2; ++side)
                {
                    if (rows[i].State != "pick" || rows[i].Sides[side] is not { } at || rows[i - 1].Sides[side] is not { } was)
                        continue;
                    seen.Add((side, at.Row, at.Column));
                    if (at.Column != was.Column && Math.Abs(at.Column - was.Column) > 1)
                        moves.Add((side, Math.Sign(at.Column - was.Column)));
                    if (rows[i].Events.Contains($"{side}:Weapon") && !at.Done && at.Column < 7)
                        ++refused;
                    if (at.Done && !was.Done && at.Column == 7)
                        ++random;
                }
            }
            ends.Add($"{rows[^2].State}-{rows[^1].State}");
        }
        Assert.Equal(2 * 2 * 8, seen.Count);
        Assert.Equal(4, moves.Count);   // the wraps, both ways, for each side
        Assert.True(refused > 10 && random > 5, $"{refused} refused, {random} at random");
        Assert.Superset(new HashSet<string> { "confirm-setup", "over-setup", "confirm-quit" }, ends);
    }

    // ------------------------------------------------------------ the port's own

    private static readonly MeleeTeam Three = MeleeTeam.Of("Three", (MeleeShip)1, (MeleeShip)2, (MeleeShip)3);

    /// <summary>A screen past its first pick's fade and its first turn, both sides picking.</summary>
    private static MeleePickScreen Open(PickBoard board, List<(MeleePickDraw, int)>? drawn = null)
    {
        board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
        var screen = new MeleePickScreen(board, 0);
        if (drawn is not null)
            screen.Drawing = (what, side) => drawn.Add((what, side));
        screen.Step(0);
        Assert.Equal((MeleePickState.FadeIn, (long)MeleePickScreen.FadeTime), (screen.State, screen.Due));
        screen.Step(screen.Due);
        Assert.Equal(MeleePickState.Pick, screen.State);
        return screen;
    }

    private static void Turn(MeleePickScreen screen, params string[] events)
    {
        foreach (string ev in events)
            PickReplay.Send(screen.Input, ev);
        screen.Step(screen.Due);
    }

    [Fact]
    public void AnotherPlayersCursorMovesWithoutASoundAndOnlyForASidePickedForElsewhere()
    {
        var board = new PickBoard(Three, Three) { Pickers = { [MeleeBattle.Top] = MeleePicker.Elsewhere } };
        var drawn = new List<(MeleePickDraw, int)>();
        var screen = Open(board, drawn);
        drawn.Clear();
        screen.MoveCursor(MeleeBattle.Top, 1, 2);
        screen.MoveCursor(MeleeBattle.Bottom, 1, 2);   // this computer's own
        Assert.Equal((0, 7, false), screen.CursorOf(MeleeBattle.Top));   // at the next turn
        Assert.Empty(drawn);
        Turn(screen);
        Assert.Equal((1, 2, false), screen.CursorOf(MeleeBattle.Top));
        Assert.Equal((0, 7, false), screen.CursorOf(MeleeBattle.Bottom));
        Assert.Empty(screen.Sounds);
        Assert.Contains((MeleePickDraw.FlashMoved, MeleeBattle.Top), drawn);
        // Nowhere there is, or where it is: nothing. Its own keys here nothing either.
        drawn.Clear();
        foreach (var (row, column) in new[] { (2, 0), (-1, 0), (0, 8), (0, -1), (1, 2) })
        {
            screen.MoveCursor(MeleeBattle.Top, row, column);
            Turn(screen, "1:Left");
            Turn(screen);
        }
        Assert.Equal((1, 2, false), screen.CursorOf(MeleeBattle.Top));
        Assert.DoesNotContain((MeleePickDraw.FlashMoved, MeleeBattle.Top), drawn);
        // Under "Really Quit?" it waits.
        screen.AskQuit();
        Turn(screen);
        Turn(screen);
        screen.MoveCursor(MeleeBattle.Top, 0, 0);
        Turn(screen);
        Assert.Equal((MeleePickState.Confirm, (1, 2, false)), (screen.State, screen.CursorOf(MeleeBattle.Top)!.Value));
        Turn(screen, "Space");
        Assert.Equal((MeleePickState.Pick, (0, 0, false)), (screen.State, screen.CursorOf(MeleeBattle.Top)!.Value));
        // Its pick made: heard at the next turn, and its cursor stays.
        Assert.True(board.Pick(MeleeBattle.Top, 0));
        Assert.Equal((0, 0, false), screen.CursorOf(MeleeBattle.Top));
        Turn(screen);
        Assert.Equal((0, 0, true), screen.CursorOf(MeleeBattle.Top));
        Assert.Equal(new[] { MenuSound.Success }, screen.Sounds);
        screen.MoveCursor(MeleeBattle.Top, 1, 1);
        Turn(screen);
        Assert.Equal((0, 0, true), screen.CursorOf(MeleeBattle.Top));
        Assert.Empty(screen.Sounds);
        Turn(screen, "0:Weapon");
        Assert.Equal(MeleePickState.Battle, screen.State);
        screen.MoveCursor(MeleeBattle.Top, 1, 1);   // nobody picks: nothing
        Assert.Null(screen.CursorOf(MeleeBattle.Top));
    }

    [Fact]
    public void AnotherPlayersCursorMovedAsTheScreenFadesInIsShownOnceItHas()
    {
        var board = new PickBoard(Three, Three) { Pickers = { [MeleeBattle.Top] = MeleePicker.Elsewhere, [MeleeBattle.Bottom] = MeleePicker.Elsewhere } };
        board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
        var screen = new MeleePickScreen(board, 0);
        screen.MoveCursor(MeleeBattle.Bottom, 1, 4);   // before it's up
        screen.Step(0);
        screen.MoveCursor(MeleeBattle.Top, 1, 3);
        Assert.Equal((MeleePickState.FadeIn, (0, 7, false)), (screen.State, screen.CursorOf(MeleeBattle.Top)!.Value));
        Assert.Equal(MeleePicker.Elsewhere, screen.PickerOf(MeleeBattle.Top));
        screen.Step(screen.Due);
        Turn(screen);
        Assert.Equal(((1, 3, false), (1, 4, false)), (screen.CursorOf(MeleeBattle.Top)!.Value, screen.CursorOf(MeleeBattle.Bottom)!.Value));
        // Its player gone in the fade: the computer's, its half second from the fade's end.
        screen = new MeleePickScreen(board, 0);
        screen.Step(0);
        screen.MoveCursor(MeleeBattle.Top, 1, 3);
        board.Pickers[MeleeBattle.Top] = MeleePicker.Computer;
        screen.Step(screen.Due);
        Assert.Equal(MeleePicker.Computer, screen.PickerOf(MeleeBattle.Top));
        for (int turn = 0; screen.CursorOf(MeleeBattle.Top) is { Done: false } at; ++turn)
        {
            Assert.True(turn < 200, "the computer never picks");
            Assert.Equal((0, 7, false), at);
            Turn(screen);
        }
        Assert.InRange(screen.Now, MeleePickScreen.FadeTime + MeleePickScreen.ComputerDelay, MeleePickScreen.FadeTime + MeleePickScreen.ComputerDelay + 16);
    }

    [Fact]
    public void ASideAskedAgainUnderReallyQuitPicksAnew()
    {
        // Watching two players elsewhere: "Really Quit?" here doesn't stop the host's battle.
        var board = new PickBoard(Three, Three) { Pickers = { [MeleeBattle.Top] = MeleePicker.Elsewhere, [MeleeBattle.Bottom] = MeleePicker.Elsewhere } };
        var drawn = new List<(MeleePickDraw, int)>();
        var screen = Open(board, drawn);
        screen.MoveCursor(MeleeBattle.Top, 0, 0);
        Turn(screen);
        screen.AskQuit();
        Turn(screen);
        Turn(screen);
        Assert.Equal(MeleePickState.Confirm, screen.State);
        screen.MoveCursor(MeleeBattle.Top, 0, 1);   // the first pick's
        Assert.True(board.Pick(MeleeBattle.Top, 1) && board.Pick(MeleeBattle.Bottom, 0));
        board.Die(MeleeBattle.Top, 1);
        board.Die(MeleeBattle.Bottom, 0);
        board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
        screen.MoveCursor(MeleeBattle.Bottom, 0, 2);   // the second's
        drawn.Clear();
        Turn(screen, "Space");
        Assert.Equal(MeleePickState.Battle, screen.State);   // the first picks heard
        Assert.Equal(MenuSound.Success, screen.Sounds[^1]);
        Turn(screen);
        Assert.Equal(new[] { (MeleePickDraw.Box, 0), (MeleePickDraw.Box, 1), (MeleePickDraw.FlashStart, 1), (MeleePickDraw.FlashStart, 0) },
            drawn.Where(d => d.Item1 is MeleePickDraw.Box or MeleePickDraw.FlashStart));
        Turn(screen);
        Assert.Equal((MeleePickState.Pick, (0, 7, false), (0, 2, false)),
            (screen.State, screen.CursorOf(MeleeBattle.Top)!.Value, screen.CursorOf(MeleeBattle.Bottom)!.Value));
    }

    [Fact]
    public void AGuestLeavesTheHostsComputerToPickAndItsGameOverEndsByItself()
    {
        var board = new PickBoard(Three, MeleeTeam.Of("One", (MeleeShip)5))
            { Pickers = { [MeleeBattle.Top] = MeleePicker.ComputerElsewhere, [MeleeBattle.Bottom] = MeleePicker.Elsewhere } };
        var screen = Open(board);
        screen.MoveCursor(MeleeBattle.Top, 1, 1);      // nobody's
        screen.MoveCursor(MeleeBattle.Bottom, 1, 1);
        for (int i = 0; i < 200; ++i)
            Turn(screen);
        Assert.Equal(((0, 7, false), (1, 1, false)), (screen.CursorOf(MeleeBattle.Top)!.Value, screen.CursorOf(MeleeBattle.Bottom)!.Value));
        Assert.Equal(2, board.Picking.Count);
        board.Pickers[MeleeBattle.Bottom] = MeleePicker.ComputerElsewhere;   // its player gone: the host's computer has it
        Turn(screen);
        Assert.Equal((0, 7, false), screen.CursorOf(MeleeBattle.Bottom));
        Assert.True(board.Pick(MeleeBattle.Top, 0) && board.Pick(MeleeBattle.Bottom, 0));
        Turn(screen);
        Assert.Equal(MeleePickState.Battle, screen.State);
        board.Die(MeleeBattle.Top, 0);
        screen.Step(screen.Due);
        long over = screen.Now;
        while (screen.State == MeleePickState.Over && screen.Now <= over + 2 * MeleePickScreen.OverTime)
            screen.Step(screen.Due + 10);
        Assert.Equal((MeleePickState.Ended, MeleePickOutcome.Finished), (screen.State, screen.Outcome));
        Assert.InRange(screen.Now - over, MeleePickScreen.OverTime, MeleePickScreen.OverTime + 10);
    }

    [Fact]
    public void ASideWhosePlayerGoesAsItPicksIsPickedForByTheComputerAfterItsHalfSecond()
    {
        var board = new PickBoard(Three, Three) { Pickers = { [MeleeBattle.Top] = MeleePicker.Elsewhere } };
        var drawn = new List<(MeleePickDraw, int)>();
        var screen = Open(board, drawn);
        screen.MoveCursor(MeleeBattle.Top, 1, 3);
        for (int i = 0; i < 100; ++i)
            Turn(screen);
        Assert.Equal((1, 3, false), screen.CursorOf(MeleeBattle.Top));
        Assert.Equal(MeleePicker.Elsewhere, screen.PickerOf(MeleeBattle.Top));
        drawn.Clear();
        board.Pickers[MeleeBattle.Top] = MeleePicker.Computer;
        screen.MoveCursor(MeleeBattle.Top, 0, 0);   // on its way as they went
        Turn(screen);
        long since = screen.Now;
        // Its cursor on "?" from now, flashing as the computer's does; the other side's as it was.
        Assert.Equal((0, 7, false), screen.CursorOf(MeleeBattle.Top));
        Assert.Equal(MeleePicker.Computer, screen.PickerOf(MeleeBattle.Top));
        Assert.Equal(new[] { (MeleePickDraw.FlashEnd, MeleeBattle.Top), (MeleePickDraw.FlashStart, MeleeBattle.Top) },
            drawn.Where(d => d.Item1 != MeleePickDraw.Flash));
        for (int turn = 0; screen.CursorOf(MeleeBattle.Top) is { Done: false }; ++turn)
        {
            Assert.True(turn < 200, "the computer never picks");
            Turn(screen);
        }
        Assert.InRange(screen.Now - since, MeleePickScreen.ComputerDelay, MeleePickScreen.ComputerDelay + 7);
        Assert.Equal((0, 7, true), screen.CursorOf(MeleeBattle.Top));
        Assert.Equal(new[] { MeleeBattle.Bottom }, board.Picking);
        // One taken over by a player here keeps its cursor.
        board.Pickers[MeleeBattle.Bottom] = MeleePicker.Elsewhere;
        Turn(screen);
        screen.MoveCursor(MeleeBattle.Bottom, 0, 2);
        Turn(screen, "0:Left");
        board.Pickers[MeleeBattle.Bottom] = MeleePicker.Here;
        Turn(screen);
        Assert.Equal((0, 2, false), screen.CursorOf(MeleeBattle.Bottom));
        Turn(screen, "0:Weapon");
        Assert.Equal((MeleePickState.Battle, 2), (screen.State, board.Taken[MeleeBattle.Bottom]));
    }

    [Fact]
    public void TwoShipsDeadInOneFrameArePickedForAtOnceWithoutTheScreenCleared()
    {
        var board = new PickBoard(Three, Three);
        var drawn = new List<(MeleePickDraw, int)>();
        var screen = Open(board, drawn);
        Turn(screen, "0:Weapon", "1:Weapon");
        Assert.Equal(MeleePickState.Battle, screen.State);
        screen.Step(screen.Due + 35);
        board.Die(MeleeBattle.Bottom, 0);
        board.Die(MeleeBattle.Top, 0);
        board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
        drawn.Clear();
        screen.Step(screen.Due + 35);
        Assert.Equal(new[]
        {
            (MeleePickDraw.Box, MeleeBattle.Bottom), (MeleePickDraw.Box, MeleeBattle.Top),
            (MeleePickDraw.FlashStart, MeleeBattle.Top), (MeleePickDraw.FlashStart, MeleeBattle.Bottom),
        }, drawn);
        Turn(screen, "1:Right");
        Turn(screen, "1:Weapon", "0:Left");   // slot 0: dead
        Assert.Equal((0, 0, false), screen.CursorOf(MeleeBattle.Top));
        Turn(screen, "1:Right", "0:Weapon");  // slot 6: empty
        Turn(screen, "1:Weapon");
        Assert.Equal(((0, 1, true), (0, 6, false)), (screen.CursorOf(MeleeBattle.Top)!.Value, screen.CursorOf(MeleeBattle.Bottom)!.Value));
        Assert.Equal(1, board.Taken[MeleeBattle.Top]);
    }

    [Fact]
    public void ABattleSeenFromItsMiddleDrawsOnlyWhoPicks()
    {
        var board = new PickBoard(Three, Three);
        board.Dead.Add((MeleeBattle.Top, 1));
        var screen = new MeleePickScreen(board, 1000, underway: true);
        var drawn = new List<(MeleePickDraw, int)>();
        screen.Drawing = (what, side) => drawn.Add((what, side));
        PickReplay.Send(screen.Input, "Return");
        screen.Step(1000);
        Assert.Empty(drawn);
        board.Ask(MeleeBattle.Top);
        PickReplay.Send(screen.Input, "Up");
        screen.Step(1035);
        Assert.Equal(new[] { (MeleePickDraw.Box, MeleeBattle.Top), (MeleePickDraw.FlashStart, MeleeBattle.Top) }, drawn);
        Assert.Empty(screen.Sounds);   // the setup screen's sounds are the first pick's alone
        Assert.Equal((MeleePickState.Pick, null), (screen.State, screen.CursorOf(MeleeBattle.Bottom)));
        // One seen from the middle of a pick, the first: no fade, no setup screen's sounds either.
        board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
        screen = new MeleePickScreen(board, 0, underway: true);
        PickReplay.Send(screen.Input, "Up");
        screen.Step(0);
        Assert.Equal(MeleePickState.Pick, screen.State);
        Assert.Empty(screen.Sounds);
    }

    [Fact]
    public void AMeleeEndedFromOutsideIsGivenUpWhereverItIsAndItsGameOverSeen()
    {
        // In the battle, in a pick, under "Really Quit?", as it fades in.
        foreach (string where in new[] { "battle", "pick", "confirm", "fade" })
        {
            var board = new PickBoard(Three, Three);
            MeleePickScreen screen;
            if (where == "fade")
            {
                board.Ask(MeleeBattle.Top, MeleeBattle.Bottom);
                screen = new MeleePickScreen(board, 0);
                screen.Step(0);
            }
            else
                screen = Open(board);
            if (where == "battle")
                Turn(screen, "0:Weapon", "1:Weapon");
            if (where == "confirm")
            {
                screen.AskQuit();
                Turn(screen);
                Turn(screen);
                Assert.Equal(MeleePickState.Confirm, screen.State);
            }
            screen.GiveUp();
            board.Waiting.Clear();   // the melee's own end leaves nobody picking
            for (int i = 0; i < 3 && screen.State != MeleePickState.Ended; ++i)
            {
                Turn(screen);
                Assert.Empty(screen.Sounds);
            }
            Assert.Equal((where, MeleePickState.Ended, MeleePickOutcome.GivenUp), (where, screen.State, screen.Outcome));
            Assert.Null(screen.Quit);
        }
        MeleePickScreen AtItsEnd(List<(MeleePickDraw, int)>? drawn = null)
        {
            var last = new PickBoard(Three, MeleeTeam.Of("One", (MeleeShip)5));
            var over = Open(last, drawn);
            Turn(over, "0:Weapon", "1:Weapon");
            over.Step(over.Due + 35);
            last.Die(MeleeBattle.Top, 0);
            return over;
        }
        // As its last ship dies: no game over.
        var drawn = new List<(MeleePickDraw, int)>();
        var ending = AtItsEnd(drawn);
        drawn.Clear();
        ending.GiveUp();
        Turn(ending);
        Assert.Equal((MeleePickState.Ended, MeleePickOutcome.GivenUp), (ending.State, ending.Outcome));
        Assert.Empty(drawn);
        var over = AtItsEnd();
        over.Step(over.Due);
        Assert.Equal(MeleePickState.Over, over.State);
        over.GiveUp();
        Turn(over);
        Assert.Equal((MeleePickState.Ended, MeleePickOutcome.Finished), (over.State, over.Outcome));
        // Over: nothing more.
        Turn(over, "Return", "0:Weapon");
        Assert.Empty(over.Sounds);
        Assert.Equal(MeleePickOutcome.Finished, over.Outcome);
    }

    // ------------------------------------------------------------ over a real battle

    [ContentFact]
    public void OnTheHostAGuestsSideIsPickedForElsewhere()
    {
        MeleePicker[] Pickers(MeleeControl top, MeleeControl bottom)
        {
            IMeleePicks melee = MeleeBattle.Start(new MeleeSetup(new MeleeSide(top, Three), new MeleeSide(bottom, Three)), BattleReplay.Kit.Value, 1);
            Assert.Equal((melee.StartingValue(0), Three), (melee.Value(0), melee.Team(0)));
            return new[] { melee.Picker(MeleeBattle.Bottom), melee.Picker(MeleeBattle.Top) };
        }
        Assert.Equal(new[] { MeleePicker.Elsewhere, MeleePicker.Here }, Pickers(MeleeControl.Human, MeleeControl.Guest));
        Assert.Equal(new[] { MeleePicker.Computer, MeleePicker.Computer }, Pickers(MeleeControl.Standard, MeleeControl.Good));
        Assert.Equal(new[] { MeleePicker.Here, MeleePicker.Computer }, Pickers(MeleeControl.Awesome, MeleeControl.Human));
    }

    /// <summary>
    /// Item 2's recorded battles (battle-melee.json) with their picks made on
    /// this screen: each side's cursor taken by its keys to the slots UQM's
    /// players tried, the computer's left to itself. The ships and the frames
    /// are UQM's, and a pick takes the turns UQM's took: a key there for each,
    /// here for every other, as a key must come up to be pressed again.
    /// </summary>
    [ContentTheory]
    [InlineData("standard-1")]
    [InlineData("picks-bottom")]
    [InlineData("picks-top")]
    [InlineData("picks-both")]
    public void ARecordedBattlesPicksAreMadeByKeys(string name)
    {
        MeleePickScreen? screen = null;
        var tried = new int[2];
        int picked = 0;
        var melee = MeleeReplay.Run(name, byKeys: (battle, want, ticks) =>
        {
            screen ??= new MeleePickScreen(battle, 0);
            screen.Step(screen.Due + (picked > 0 ? 35 : 0));
            if (want.Count == 0)
            {
                Assert.Equal(MeleePickState.Battle, screen.State);
                return;
            }
            if (picked++ == 0)
                screen.Step(screen.Due);
            Assert.Equal(MeleePickState.Pick, screen.State);
            long began = screen.Now;
            Array.Clear(tried);
            for (int turn = 0; screen.State == MeleePickState.Pick; ++turn)
            {
                Assert.True(turn < 2000, "the pick never ends");
                foreach (var (side, tries) in turn % 2 == 0 ? want : Array.Empty<(int Side, int[] Tries)>())
                {
                    if (screen.PickerOf(side) != MeleePicker.Here || screen.CursorOf(side) is not { Done: false } at)
                        continue;
                    int slot = tries[tried[side]];
                    var (row, column) = slot < 0 ? (0, MeleePickScreen.Columns) : (slot / MeleePickScreen.Columns, slot % MeleePickScreen.Columns);
                    var key = at.Column != column ? (at.Column > column ? BattleInput.Left : BattleInput.Right)
                        : at.Row != row ? (at.Row > row ? BattleInput.Thrust : BattleInput.Down) : BattleInput.Weapon;
                    if (key == BattleInput.Weapon)
                        ++tried[side];
                    screen.Input.BattleKeyDown(side, key);
                    screen.Input.BattleKeyUp(side, key);
                }
                screen.Step(screen.Due);
            }
            const int sleep = MenuInput.OneSecond / 120;
            Assert.Equal(want.Any(w => screen.PickerOf(w.Side) == MeleePicker.Computer) ? ticks : 2 * ticks - sleep, screen.Now - began);
            Assert.All(want, w => Assert.True(screen.PickerOf(w.Side) == MeleePicker.Computer || tried[w.Side] == w.Tries.Length));
        });
        Assert.True(picked > 2);
        Assert.All(new[] { 0, 1 }, side => Assert.Equal(melee.Sides[side].Fleet.Where(f => f.CrossedOut).Select(f => f.Slot),
            Enumerable.Range(0, MeleeTeam.Slots).Where(slot => screen!.CrossedOut(side, slot))));
        screen!.Step(screen.Due + 35);
        Assert.Equal(melee.Over ? MeleePickState.Over : MeleePickState.Battle, screen.State);
        if (!melee.Over)
            return;
        Turn(screen, "Return");
        Assert.Equal((MeleePickState.Ended, MeleePickOutcome.Finished), (screen.State, screen.Outcome));
        Assert.Contains(0, new[] { screen.Value(0), screen.Value(1) });
    }
}
