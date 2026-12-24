// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Melee;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>
/// Guests in a melee (stage 6d item 8), the host's session and theirs
/// together over the messages they'd send, some late or lost: joining, the
/// sides, the setup's edits and confirmations, the picks and turns, the
/// battle as each sees it, its end, leaving and joining in every phase, F10
/// and the pause, and what a guest who doesn't play fair gets.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeGuestTests
{
    private const int Bottom = MeleeBattle.Bottom, Top = MeleeBattle.Top;
    private const int Frame = MeleeSession.FrameTicks;

    private static MeleeTeam Team(string name, params MeleeShip[] ships) => MeleeTeam.Of(name, ships);

    private static readonly MeleeSetup Opened = new(
        new MeleeSide(MeleeControl.Standard, Team("Tops", MeleeShip.Shofixti, MeleeShip.Vux, MeleeShip.Shofixti)),
        new MeleeSide(MeleeControl.Human, Team("Bottoms", MeleeShip.UrQuan, MeleeShip.Orz)));

    private sealed class Friend
    {
        public required long Peer;
        public required MeleeGuest Melee;
        public required List<string> Log;
        public readonly Queue<(int At, byte[] Data)> States = new(), Frames = new(), Requests = new(), Keys = new();
        public MeleeScript? Script;
        public Func<int, bool>? Lost;      // whether a frame's unreliable messages are
        public bool Gone;
    }

    /// <summary>A host and guests, 24 frames a second, each message a given number of frames on its way.</summary>
    private sealed class Table
    {
        public readonly MeleeHost Host;
        public readonly List<Friend> Guests = new();
        public readonly List<string> Log = new();
        public MeleeScript? Script;
        public int Delay = 1;
        public int Now;
        public double Clock;

        public Table(MeleeSetup? setup = null, uint seed = 77)
        {
            Host = new MeleeHost(Screen(setup ?? Opened), WorldBattleTests.Kit(), () => seed) { HostId = "the-host", HostName = "Hal", SecondName = "Hera" };
            Host.Clock = () => Clock;
            Host.Logged += Log.Add;
            Host.Advance(0);
        }

        public static MeleeSetupScreen Screen(MeleeSetup setup) =>
            new(setup, MeleeSetupScreenTests.Prebuilt, null, MeleeSetupScreenTests.Joystick, MeleeSetupScreenTests.Width, 0);

        public Protocol.Welcome Hello(long peer, string id, string name) =>
            Host.Hello(peer, Protocol.EncodeHandshake(new Protocol.Hello(id, name, false)))!;

        public Friend Join(string name, MeleeSetup? own = null, string? second = null)
        {
            long peer = 100 + Guests.Count;
            var welcome = Hello(peer, name.ToLowerInvariant(), name);
            Assert.Equal((JoinResult.Joined, GameMode.Melee), (welcome.Result, welcome.Mode));
            var friend = new Friend
            {
                Peer = peer, Log = new(),
                Melee = new MeleeGuest(Screen(own ?? MeleeSetup.FromJson(Opened.ToJson())), WorldBattleTests.Kit().Ships, own is not null) { SecondName = second },
            };
            friend.Melee.Logged += friend.Log.Add;
            Guests.Add(friend);
            return friend;
        }

        public void Step()
        {
            ++Now;
            Clock += 1.0 / 24;
            foreach (var g in Guests.Where(g => !g.Gone))
            {
                while (g.Requests.TryPeek(out var r) && r.At <= Now)
                    Host.GuestRequest(g.Peer, g.Requests.Dequeue().Data);
                while (g.Keys.TryPeek(out var k) && k.At <= Now)
                    Host.GuestKeys(g.Peer, g.Keys.Dequeue().Data);
            }
            Script?.Next(Host);
            Host.Advance(Frame);
            foreach (var (peer, state) in Host.StateUpdates())
                Of(peer).States.Enqueue((Now + Delay, state));
            foreach (var (peer, frame) in Host.FrameUpdates())
            {
                if (Of(peer) is { } g && g.Lost?.Invoke(Now) != true)
                    g.Frames.Enqueue((Now + Delay, frame));
            }
            foreach (var g in Guests.Where(g => !g.Gone))
            {
                while (g.States.TryPeek(out var s) && s.At <= Now)
                    g.Melee.ReceiveState(g.States.Dequeue().Data);
                while (g.Frames.TryPeek(out var f) && f.At <= Now)
                    g.Melee.ReceiveFrame(g.Frames.Dequeue().Data);
                g.Script?.Next(g.Melee);
                g.Melee.Advance(Frame);
                foreach (byte[] r in g.Melee.TakeRequests())
                    g.Requests.Enqueue((Now + Delay, r));
                byte[] keys = g.Melee.Keys();
                if (g.Lost?.Invoke(Now) != true)
                    g.Keys.Enqueue((Now + Delay, keys));
                if (g.Melee.Phase == MeleePhase.Closed)
                    Leave(g);
            }
        }

        private Friend Of(long peer) => Guests.Single(g => g.Peer == peer && !g.Gone);

        public void Leave(Friend g)
        {
            g.Gone = true;
            Host.GuestLeft(g.Peer);
        }

        public void Run(int frames)
        {
            for (int i = 0; i < frames; ++i)
                Step();
        }

        public int Until(Func<bool> done, int limit = 4000)
        {
            int frames = 0;
            for (; !done(); ++frames)
            {
                Assert.True(frames < limit, $"not there in {limit} frames: the host {Host.Phase}, {Host.Setup.State}, {Host.Pick?.State}, at {Host.Pick?.CursorOf(Bottom)} {Host.Pick?.CursorOf(Top)}, frame {Host.BattleSoFar.Frames}; "
                    + string.Join("; ", Guests.Select(g => $"{g.Melee.Phase}, {g.Melee.Setup.State}, {g.Melee.Setup.Option}, {g.Melee.Pick?.State}, on {string.Join(",", g.Melee.Table.Playing)}"))
                    + "\n" + string.Join("\n", Log.TakeLast(6)));
                Step();
            }
            return frames;
        }

        /// <summary>Scripts for the host and the guests in turn, played side by side to their ends.</summary>
        public void Play(string? host, params string?[] guests)
        {
            MeleeScript? Parse(string? s) => s is null ? null : MeleeScript.Parse(s);
            Script = Parse(host);
            for (int i = 0; i < guests.Length; ++i)
                Guests[i].Script = Parse(guests[i]);
            Until(() => Script?.Done != false && Guests.All(g => g.Gone || g.Script?.Done != false), 20000);
            Step();   // the last keys let go
            Script = null;
            foreach (var g in Guests)
                g.Script = null;
        }

        /// <summary>Messages on their way come.</summary>
        public void Settle() => Run(2 * Delay + 3);

        // The side's ship dies in the next frame, as damage leaves one.
        public void Kill(int side)
        {
            var ship = Host.Battle!.Sides[side].Flying!.Ship;
            ship.RaceDesc!.CrewLevel = 0;
            ship.Ship!.LifeSpan = 0;
            ship.Ship.StateFlags |= ElementFlags.NonSolid;
        }
    }

    // The keys from Battle!, where the screen opens, to a side's control and its Select, and back on Battle!.
    private const string TakeTop = "up,up,up,select,down,down,down", TakeBottom = "down,down,down,select,up,up,up";

    /// <summary>A host at the bottom and Ann at the top, both confirming, at the first picks.</summary>
    private static (Table Table, Friend Ann) InPick(MeleeSetup? setup = null, int delay = 1)
    {
        var t = new Table(setup) { Delay = delay };
        var ann = t.Join("Ann");
        t.Play("until:ready,select,until:pick", TakeTop + ",until:playing,select,until:pick");
        Assert.Equal((MeleePickState.Pick, MeleePickState.Pick), (t.Host.Pick!.State, ann.Melee.Pick!.State));
        return (t, ann);
    }

    private static (Table Table, Friend Ann) InBattle(MeleeSetup? setup = null, int delay = 1)
    {
        var (t, ann) = InPick(setup, delay);
        t.Play("fire,until:battle,none:20", "right,fire,until:battle,none:20");
        return (t, ann);
    }

    // ------------------------------------------------------------ joining and the sides

    [Fact]
    public void AGuestJoinsWatchingAndSeesTheHostsSetup()
    {
        var t = new Table();
        var ann = t.Join("Ann", own: new MeleeSetup(new MeleeSide(MeleeControl.Human, Team("Mine", MeleeShip.Orz)), Opened.Bottom));
        Assert.Equal((1.0, false), (ann.Melee.Black, ann.Melee.Open));   // nothing's known yet
        t.Settle();
        Assert.True(ann.Melee.Open);
        Assert.Equal(1, ann.Melee.You);
        Assert.Equal(new[] { "Hal", "Ann" }, ann.Melee.Table.Players.Select(p => p.Name));
        // The host's side is the network's to her, the computer's the computer's.
        Assert.Equal(new MeleeSetup(Opened.Top, Opened.Bottom with { Control = MeleeControl.Guest }), ann.Melee.Setup.Setup);
        Assert.Equal("Top: the computer (Standard)    Bottom: Hal    Watching: Ann", ann.Melee.Line);
        Assert.Contains("Ann has joined.", t.Host.Line);
        t.Run(24 * 7);
        Assert.Equal(ann.Melee.Line, t.Host.Line);
        Assert.Equal(0.0, ann.Melee.Black);
        // Watching, she can neither change a team, nor load one, nor start: each with the failure's sound, and why.
        foreach (string keys in new[] { "menuleft,select", "menuleft,delete", "up,select", "select" })
        {
            t.Play(null, keys);
            Assert.Equal(MeleeSession.Watching, ann.Melee.Setup.Status);
            Assert.Contains(ann.Melee.Setup.State, new[] { MeleeSetupState.Menu, MeleeSetupState.Grid });
            t.Play(null, "cancel,none:2" + (keys == "select" ? ",cancel" : ""));
            if (ann.Melee.Setup.State == MeleeSetupState.Grid)
                t.Play(null, "cancel");
        }
        Assert.Equal(Opened, t.Host.Setup.Setup);
        // Alone again, the host's line goes.
        t.Leave(ann);
        Assert.Contains("Ann has left.", t.Host.Line);
        t.Run(24 * 7);
        Assert.Null(t.Host.Line);
    }

    [Fact]
    public void AGuestTakesASideAndLeavesItAndEachScreenShowsWhoHasIt()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        foreach (var g in t.Guests)
            g.Melee.Welcomed(Protocol.MeleeWelcome);
        t.Settle();
        Assert.Contains(Protocol.MeleeWelcome, ann.Melee.Line);
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        Assert.DoesNotContain(Protocol.MeleeWelcome, ann.Melee.Line);   // said till she has a side
        Assert.Contains(Protocol.MeleeWelcome, bob.Melee.Line);
        Assert.Equal((MeleeControl.Guest, MeleeControl.Human), (t.Host.Setup.Setup.Top.Control, t.Host.Setup.Setup.Bottom.Control));
        Assert.Equal((MeleeControl.Human, MeleeControl.Guest), (ann.Melee.Setup.Setup.Top.Control, ann.Melee.Setup.Setup.Bottom.Control));
        Assert.Equal((MeleeControl.Guest, MeleeControl.Guest), (bob.Melee.Setup.Setup.Top.Control, bob.Melee.Setup.Setup.Bottom.Control));
        // Bob joins the host's side, after him; then Ann's; Ann then leaves hers.
        t.Play(null, null, TakeBottom);
        t.Settle();
        Assert.Equal(new[] { 0, 2 }, bob.Melee.Table.Bottom.Players);
        Assert.Equal(MeleeControl.Human, t.Host.Setup.Setup.Bottom.Control);
        t.Play(null, null, TakeTop + "," + TakeBottom);   // (the one he had, left)
        t.Settle();
        Assert.Equal(new[] { 0 }, ann.Melee.Table.Bottom.Players);
        Assert.Equal(new[] { 1, 2 }, ann.Melee.Table.Top.Players);
        t.Play(null, TakeTop);
        t.Settle();
        Assert.Equal(new[] { 2 }, t.Host.Table.Top.Players);
        // Nobody left on it, it's the computer's as it was before them.
        t.Play(null, null, TakeTop);
        t.Settle();
        Assert.Equal(MeleeControl.Standard, bob.Melee.Setup.Setup.Top.Control);
        Assert.Equal(Opened, t.Host.Setup.Setup);
    }

    [Fact]
    public void TheHostsControlsGoRoundThoseWhoWatchAndPutASidesPlayersOff()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Settle();
        t.Play("up,up,up");
        var seen = new List<(MeleeControl, string)>();
        for (int i = 0; i < 6; ++i)
        {
            t.Play("select");
            t.Settle();
            seen.Add((t.Host.Setup.Setup.Top.Control, string.Join(",", t.Host.Table.Top.Players)));
            Assert.Equal(t.Host.Table.Top.SeenBy(1), ann.Melee.Setup.Setup.Top.Control);
        }
        Assert.Equal(new[]
        {
            (MeleeControl.Good, ""), (MeleeControl.Awesome, ""), (MeleeControl.Guest, "1"), (MeleeControl.Human, "0"), (MeleeControl.Standard, ""),
            (MeleeControl.Good, ""),
        }, seen);
        // Bob on the host's side: the host's Select puts both off it. A side guests have the host takes alone.
        t.Play(null, null, TakeBottom);
        t.Settle();
        Assert.Equal(new[] { 0, 2 }, t.Host.Table.Bottom.Players);
        t.Play("down:200,up,select");
        t.Settle();
        Assert.Equal((MeleeControl.Standard, 0), (bob.Melee.Setup.Setup.Bottom.Control, bob.Melee.Table.Bottom.Players.Count));
    }

    [Fact]
    public void ASideTakenFromTheComputerHasTheGuestsOwnLastTeamAndThatIsKept()
    {
        var t = new Table();
        var mine = Team("Mine", MeleeShip.Orz, MeleeShip.Chmmr);
        var ann = t.Join("Ann", own: new MeleeSetup(new MeleeSide(MeleeControl.Good, mine), new MeleeSide(MeleeControl.Human, Team("Other", MeleeShip.Umgah))));
        t.Play(null, TakeTop);
        t.Settle();
        Assert.Equal(mine, t.Host.Setup.Setup.Top.Team);
        Assert.False(ann.Melee.SetupChanged);
        // What she changes on a side of hers is kept, with her own controls; beside the host it's the host's team that stays, and hers is as it was.
        t.Play(null, "menuleft,select,menuright,select,cancel,none:2");
        t.Settle();
        var changed = t.Host.Setup.Setup.Top.Team;
        Assert.NotEqual(mine, changed);
        t.Play(null, TakeBottom + "," + TakeTop);
        t.Settle();
        Assert.Equal(Opened.Bottom.Team, t.Host.Setup.Setup.Bottom.Team);
        Assert.True(ann.Melee.SetupChanged);
        Assert.Equal(new MeleeSetup(new MeleeSide(MeleeControl.Good, changed), new MeleeSide(MeleeControl.Human, Team("Other", MeleeShip.Umgah))), ann.Melee.Kept);
        // The host keeps the computer's control where a guest is.
        Assert.Equal(MeleeControl.Standard, t.Host.Kept.Top.Control);
        // One who has no setup of their own brings none.
        var bob = t.Join("Bob");
        t.Play(null, null, TakeTop);
        t.Settle();
        Assert.Equal(new[] { 2 }, t.Host.Table.Top.Players);
        Assert.Equal(changed, t.Host.Setup.Setup.Top.Team);
        Assert.Equal(MeleeControl.Standard, bob.Melee.Kept.Top.Control);
    }

    /// <summary>A guest keeps as their own only the teams of a side they had alone, as the host took them.</summary>
    [Fact]
    public void ATeamSharedOrAChangeRefusedIsntKept()
    {
        var mine = new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("Mine", MeleeShip.Orz, MeleeShip.Chmmr)), new MeleeSide(MeleeControl.Human, Team("Other", MeleeShip.Umgah)));
        // Beside Bob on the top side, which he had first: its team stays, and isn't Ann's to keep.
        var t = new Table();
        var ann = t.Join("Ann", mine);
        t.Join("Bob");
        t.Play(null, null, TakeTop);
        t.Settle();
        t.Play(null, TakeTop + ",until:playing,cancel,delete,none:2");
        t.Settle();
        Assert.Equal(MeleeShip.None, t.Host.Setup.Setup.Top.Team[0]);
        Assert.False(ann.Melee.SetupChanged);
        Assert.Equal(mine, ann.Melee.Kept);
        // Alone on it, a change counts as it's made; not once the host, who put her off meanwhile, has refused it.
        t = new Table { Delay = 6 };
        ann = t.Join("Ann", mine);
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        t.Play("up,up,up,select", "cancel,none:2,delete");
        Assert.True(ann.Melee.SetupChanged);
        Assert.Equal(MeleeShip.None, ann.Melee.Kept.Top.Team[0]);
        t.Settle();
        Assert.False(t.Host.Table.Top.Has(ann.Melee.You));
        Assert.False(ann.Melee.SetupChanged);
        Assert.Equal(mine, ann.Melee.Kept);
    }

    /// <summary>A change the host took is the guest's to keep though she left the side before word of it came.</summary>
    [Fact]
    public void AChangeTakenWithHerLeavingIsKept()
    {
        var t = new Table();
        var ann = t.Join("Ann", new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("Mine", MeleeShip.Orz, MeleeShip.Chmmr)), Opened.Bottom));
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        t.Delay = 100;
        t.Play(null, "cancel,delete,none:2,cancel,none:2,up,up,up,select");
        var held = ann.Requests.ToArray();
        Assert.Equal(2, held.Length);
        ann.Requests.Clear();
        t.Delay = 1;
        foreach (var (_, data) in held)
            ann.Requests.Enqueue((t.Now + 1, data));
        ann.States.Clear();
        t.Settle();
        Assert.False(ann.Melee.Table.Plays(ann.Melee.You));
        Assert.Equal(MeleeShip.None, t.Host.Setup.Setup.Top.Team[0]);
        Assert.Equal(t.Host.Setup.Setup.Top.Team, ann.Melee.Kept.Top.Team);
    }

    /// <summary>So is one taken as another came to the side, though a later one is still on its way.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]   // and he has changed the team by the same message: it isn't hers any more
    public void AChangeTakenWithAnothersComingIsKeptWithOneMoreOnItsWay(bool changed)
    {
        var t = new Table();
        var mine = Team("Mine", MeleeShip.Orz, MeleeShip.Chmmr);
        var ann = t.Join("Ann", new MeleeSetup(new MeleeSide(MeleeControl.Good, mine), Opened.Bottom));
        t.Join("Bob");
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        t.Delay = 100;
        t.Play(null, "cancel,delete,none:2,delete,none:2", TakeTop);
        var held = ann.Requests.ToArray();
        Assert.Equal(2, held.Length);
        ann.Requests.Clear();
        t.Delay = 1;
        ann.Requests.Enqueue((t.Now + 1, held[0].Data));
        ann.Requests.Enqueue((t.Now + 8, held[1].Data));
        var sit = Assert.Single(t.Guests[1].Requests).Data;
        t.Guests[1].Requests.Clear();
        t.Guests[1].Requests.Enqueue((t.Now + 1, sit));
        if (changed)
            t.Guests[1].Requests.Enqueue((t.Now + 1, MeleeCodec.Encode(new MeleeRequest.Edit(new MeleeEdit.Ship(MeleePlace.Top, 5, MeleeShip.Vux)))));
        ann.States.Clear();
        t.Guests[1].States.Clear();
        t.Run(20);
        Assert.Equal(new[] { 1, 2 }, t.Host.Table.Top.Players);
        Assert.Equal((MeleeShip.None, MeleeShip.None), (t.Host.Setup.Setup.Top.Team[0], t.Host.Setup.Setup.Top.Team[1]));
        Assert.Equal(changed ? MeleeShip.Vux : MeleeShip.None, t.Host.Setup.Setup.Top.Team[5]);
        Assert.Equal(changed ? mine : mine.With(0, MeleeShip.None), ann.Melee.Kept.Top.Team);   // the second was of a side shared
    }

    /// <summary>A team the host loads is theirs to keep, whoever changed the one before it or sits beside them.</summary>
    [Fact]
    public void ATeamTheHostLoadsBesideAGuestIsKept()
    {
        var t = new Table();
        t.Join("Ann");
        t.Play(null, TakeBottom);
        t.Settle();
        t.Play(null, "cancel,down,down,down,delete,none:2");
        t.Settle();
        Assert.Equal(Opened, t.Host.Kept);
        t.Play("down,select,none:3,select,none:2");
        Assert.NotEqual(Opened.Bottom.Team, t.Host.Kept.Bottom.Team);
        Assert.Equal(t.Host.Setup.Setup.Bottom.Team, t.Host.Kept.Bottom.Team);
    }

    /// <summary>The host's settings never take on a team a guest brought or changed, until the host changes it with no guest there.</summary>
    [Fact]
    public void TheHostKeepsTheirOwnTeamsNotAGuests()
    {
        var t = new Table();
        var mine = Team("Mine", MeleeShip.Orz, MeleeShip.Chmmr);
        var ann = t.Join("Ann", new MeleeSetup(new MeleeSide(MeleeControl.Good, mine), new MeleeSide(MeleeControl.Human, Team("Other", MeleeShip.Umgah))));
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        Assert.Equal(mine, t.Host.Setup.Setup.Top.Team);
        Assert.Equal(Opened, t.Host.Kept);
        Assert.False(t.Host.SetupChanged);
        // Beside the host, a ship of the host's team taken out.
        t.Play(null, TakeBottom);
        t.Settle();
        t.Play(null, "cancel,down,down,down,delete,none:2");
        t.Settle();
        Assert.NotEqual(Opened.Bottom.Team, t.Host.Setup.Setup.Bottom.Team);
        Assert.Equal(Opened, t.Host.Kept);
        // She's gone: her teams stay on the screen, not the host's to keep by a change of control, only of the team.
        t.Leave(ann);
        t.Play("up,up,up,select,none:2");
        Assert.Equal(mine, t.Host.Setup.Setup.Top.Team);
        Assert.Equal((MeleeControl.Good, Opened.Top.Team), (t.Host.Kept.Top.Control, t.Host.Kept.Top.Team));
        Assert.Equal(Opened.Bottom, t.Host.Kept.Bottom);
        t.Play("cancel,delete,none:2");
        Assert.Equal((mine.With(0, MeleeShip.None), Opened.Bottom), (t.Host.Kept.Top.Team, t.Host.Kept.Bottom));
    }

    // ------------------------------------------------------------ the setup's changes and the confirmations

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public void EachSidesPlayersChangeTheirOwnTeamAndTheOthersSeeIt(int delay)
    {
        var t = new Table { Delay = delay };
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        // A name typed, ships picked one after another, faster than the host answers: hers show at once and stay.
        t.Play(null, "cancel,select,menuright,select,select,down,select,delete,none:2,down,down,down,select,type:Z,select,none:2,cancel");
        var hers = ann.Melee.Setup.Setup.Top.Team;
        Assert.NotEqual(Opened.Top.Team, hers);
        for (int i = 0; i < 2 * delay + 4; ++i)
        {
            t.Step();
            Assert.Equal(hers, ann.Melee.Setup.Setup.Top.Team);
        }
        Assert.Equal(hers, t.Host.Setup.Setup.Top.Team);
        Assert.Equal(hers, bob.Melee.Setup.Setup.Top.Team);
        // The host may not change it, nor she the host's; their own he may.
        t.Play("cancel,delete");
        Assert.Equal(MeleeSession.NotYours, t.Host.Setup.Status);
        t.Play("down,down,down,delete", "cancel,down,down,down,select");
        Assert.Equal(MeleeSession.NotYours, ann.Melee.Setup.Status);
        t.Settle();
        Assert.Equal(hers, t.Host.Setup.Setup.Top.Team);
        Assert.NotEqual(Opened.Bottom.Team, t.Host.Setup.Setup.Bottom.Team);
        Assert.Equal(t.Host.Setup.Setup.Bottom.Team, ann.Melee.Setup.Setup.Bottom.Team);
    }

    /// <summary>What a guest has changed since the state they're sent stays over it; what the host has dealt with doesn't, so a teammate's later change shows.</summary>
    [Fact]
    public void AGuestsChangesStayUntilTheHostHasDealtWithThem()
    {
        var t = new Table { Delay = 6 };
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing", TakeTop + ",until:playing");
        t.Settle();
        t.Play(null, "cancel,delete,none:4,delete");   // the second on its way as the first's answer comes
        for (int i = 0; i < 30; ++i)
        {
            Assert.Equal((MeleeShip.None, MeleeShip.None), (ann.Melee.Setup.Setup.Top.Team[0], ann.Melee.Setup.Setup.Top.Team[1]));
            t.Step();
        }
        t.Play(null, null, "cancel,select,menuright,select");
        t.Settle();
        Assert.NotEqual(MeleeShip.None, t.Host.Setup.Setup.Top.Team[0]);
        Assert.Equal(t.Host.Setup.Setup.Top.Team, ann.Melee.Setup.Setup.Top.Team);
    }

    [Fact]
    public void AGuestLoadsATeamFromTheirOwnList()
    {
        var t = new Table();
        t.Join("Ann");
        t.Play(null, TakeTop + ",until:playing,up,select,down,select,none:2");
        t.Settle();
        Assert.Equal(MeleeSetupScreenTests.Prebuilt[1], t.Host.Setup.Setup.Top.Team);
    }

    [Fact]
    public void TheBattleStartsOnceEveryPlayerOnTheSidesHasConfirmed()
    {
        var t = new Table();
        var (ann, bob, cid) = (t.Join("Ann"), t.Join("Bob"), t.Join("Cid"));
        t.Play(null, TakeTop + ",until:playing", TakeTop + ",until:playing");
        t.Settle();
        Assert.Equal(("", false), (t.Host.Setup.Status, t.Host.OneRow));
        Assert.Contains('\n', t.Host.Line!);   // several things said, a row each
        string newest = t.Host.Line!.Split('\n')[^1];
        t.Play("select");
        t.Settle();
        Assert.Equal(MeleeSetupState.Confirm, t.Host.Setup.State);
        Assert.Equal("Waiting for Ann and Bob to confirm.", t.Host.Setup.Status);
        Assert.Equal((true, newest), (t.Host.OneRow, t.Host.Line));   // the setup's own message up: one row under it
        Assert.Equal("Hal is ready for the battle.", ann.Melee.Setup.Status);
        t.Play(null, "select");
        t.Settle();
        Assert.Equal("Waiting for Bob to confirm.", t.Host.Setup.Status);
        Assert.Equal("Waiting for Bob to confirm.", ann.Melee.Setup.Status);
        Assert.Equal("Hal and Ann are ready for the battle.", bob.Melee.Setup.Status);
        Assert.Equal("Hal and Ann are ready for the battle.", cid.Melee.Setup.Status);
        // Taken back by a key, and given again; a guest who watches isn't waited for, and one who joins changes nothing.
        t.Play(null, "cancel");
        Assert.Equal(MeleeSession.Cancelled, ann.Melee.Setup.Status);
        t.Settle();
        Assert.Equal("Waiting for Ann and Bob to confirm.", t.Host.Setup.Status);
        t.Play(null, "select");
        t.Settle();
        Assert.Equal(MeleePhase.Setup, t.Host.Phase);
        t.Play(null, null, "select");
        t.Until(() => t.Host.Phase == MeleePhase.ToBattle && cid.Melee.Phase == MeleePhase.ToBattle, 20);
        Assert.True(t.Host.OneRow && ann.Melee.OneRow && cid.Melee.OneRow);   // the setup's last message fades with it
        t.Until(() => new MeleeSession[] { t.Host, ann.Melee, bob.Melee, cid.Melee }.All(m => m.Pick?.State == MeleePickState.Pick), 60);
    }

    [Theory]
    [InlineData("a ship")]
    [InlineData("a side")]
    [InlineData("a leaver")]
    [InlineData("the host's control")]
    [InlineData("the host's team")]
    public void AnyChangeTakesTheConfirmationsBack(string change)
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing", TakeTop + ",until:playing");
        t.Settle();
        bool host = change.StartsWith("the host", StringComparison.Ordinal);
        t.Play(host ? null : "select", "select");
        t.Settle();
        Assert.Equal(MeleeSetupState.Confirm, ann.Melee.Setup.State);
        switch (change)
        {
            case "a ship": t.Play(null, null, "cancel,delete"); break;
            case "a side": t.Play(null, null, TakeTop); break;
            case "a leaver": t.Leave(bob); break;
            case "the host's control": t.Play("down,down,down,select"); break;
            default: t.Play("cancel,down,down,down,delete"); break;
        }
        t.Settle();
        string who = change == "a leaver" ? "A player has left." : $"{(host ? "Hal" : "Bob")} changed something.";
        Assert.Equal((MeleeSetupState.Menu, $"{who} Choose Battle! to confirm again."), (ann.Melee.Setup.State, ann.Melee.Setup.Status));
        if (!host)
            Assert.Equal((MeleeSetupState.Menu, $"{who} Choose Battle! to confirm again."), (t.Host.Setup.State, t.Host.Setup.Status));
        Assert.Empty(t.Host.Table.Confirmed);
        t.Run(50);
        Assert.Equal(MeleePhase.Setup, t.Host.Phase);
    }

    /// <summary>A confirmation that crosses the host's change on the way is of a setup nobody has any more.</summary>
    [Fact]
    public void AConfirmationThatCrossesAChangeIsTakenBack()
    {
        var t = new Table { Delay = 6 };
        var ann = t.Join("Ann");
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        t.Play("cancel,down,down,down,menuright,none:2");
        // The host's Delete as Ann confirms.
        t.Play("delete,cancel,none:3,select", "select");
        t.Settle();
        Assert.Equal((MeleeSetupState.Menu, MeleeSetupState.Confirm), (ann.Melee.Setup.State, t.Host.Setup.State));
        Assert.Equal(MeleePhase.Setup, t.Host.Phase);
        Assert.NotEqual(Opened.Bottom.Team, ann.Melee.Setup.Setup.Bottom.Team);
        // Her own change just before doesn't take hers back.
        t.Play(null, "cancel,delete,cancel,select");
        t.Settle();
        Assert.Equal((MeleeSetupState.Confirm, MeleeSetupState.Menu), (ann.Melee.Setup.State, t.Host.Setup.State));
        t.Play("select");
        t.Until(() => ann.Melee.Phase == MeleePhase.ToBattle, 40);
    }

    /// <summary>A battle's confirmations are over with it: the next waits for everyone's again.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheNextBattleIsConfirmedAnew(bool hostPlays)
    {
        var t = new Table();
        var ann = t.Join("Ann");
        if (hostPlays)
            t.Play("until:ready,select,until:pick", TakeTop + ",until:playing,select,until:pick");
        else
        {
            t.Join("Bob");
            t.Play("down,down,down,select,none:2,up,up,up", TakeTop + ",until:playing", TakeBottom + ",until:playing");
            t.Settle();
            t.Play(null, "select,until:pick", "select,until:pick");
        }
        t.Play(null, "f10,none:3,menuleft,select");   // Ann gives it up
        t.Until(() => t.Host.Phase == MeleePhase.Setup && t.Guests.All(g => g.Melee.Phase == MeleePhase.Setup), 100);
        t.Run(100);
        Assert.Equal((MeleePhase.Setup, MeleeSetupState.Menu), (t.Host.Phase, ann.Melee.Setup.State));
        Assert.Empty(t.Host.Table.Confirmed);
        Assert.Equal("", t.Host.Setup.Status);
        if (hostPlays)
        {
            t.Play("select");
            t.Run(50);
            Assert.Equal((MeleePhase.Setup, "Waiting for Ann to confirm."), (t.Host.Phase, t.Host.Setup.Status));
        }
        t.Play(null, "select");
        if (!hostPlays)
        {
            t.Run(50);
            Assert.Equal((MeleePhase.Setup, "Waiting for Bob to confirm."), (t.Host.Phase, ann.Melee.Setup.Status));
            t.Play(null, null, "select");
        }
        t.Until(() => t.Host.Phase == MeleePhase.Battle && ann.Melee.Phase == MeleePhase.Battle, 100);
        Assert.Equal(2, ann.Melee.BattleNumber);
    }

    /// <summary>A battle given up in a pick leaves nothing of it to the next: whoever goes in the fade to it is followed by the computer.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AfterABattleGivenUpInAPickTheNextOnesFirstPickIsAskedAnew(bool leaves)
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing");
        if (!leaves)
            t.Play(null, null, TakeTop + ",until:playing");
        t.Settle();
        string confirm = leaves ? "none:1" : "select";
        t.Play("until:ready,select,until:pick", "select", confirm);
        t.Play("f10,none:3,menuleft,select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && t.Guests.All(g => g.Melee.Phase == MeleePhase.Setup), 100);
        t.Run(10);
        t.Play(null, "select", confirm);
        t.Settle();
        t.Play("select");
        if (leaves)
        {
            t.Until(() => t.Host.Phase == MeleePhase.ToBattle, 20);
            t.Leave(ann);
            t.Until(() => t.Host.Pick?.State == MeleePickState.Pick, 100);
            Assert.Equal(MeleeControl.Good, t.Host.Battle!.Sides[Top].Control);
            t.Play("fire,until:battle");
            Assert.True(t.Host.Fighting);
            return;
        }
        t.Until(() => t.Guests.All(g => g.Melee.Pick?.State == MeleePickState.Pick), 100);
        t.Settle();
        Assert.Equal((MeleePicker.Here, MeleePicker.Elsewhere), (ann.Melee.Pick!.PickerOf(Top), bob.Melee.Pick!.PickerOf(Top)));
        t.Play("fire,until:battle", "fire,until:battle", "until:battle");
        t.Kill(Top);
        t.Until(() => t.Host.Battle!.Picking.Count > 0);
        t.Settle();
        Assert.Equal((MeleePicker.Elsewhere, MeleePicker.Here), (ann.Melee.Pick!.PickerOf(Top), bob.Melee.Pick!.PickerOf(Top)));
    }

    /// <summary>A host who only watches has a key at the game over too: the players on the sides are waited for 10 seconds more at most.</summary>
    [Fact]
    public void AHostWhoWatchesDoesntWaitForeverAtAGameOver()
    {
        var t = new Table(new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("One", MeleeShip.Vux)), Opened.Bottom));
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play("down,down,down,select,none:2,up,up,up", TakeTop + ",until:playing", TakeBottom + ",until:playing");
        t.Settle();
        t.Play(null, "select,until:pick,fire,until:battle", "select,until:pick,fire,until:battle");
        t.Kill(Top);
        t.Until(() => t.Host.Pick?.State == MeleePickState.Over);
        t.Run(500);
        Assert.Equal(MeleePhase.Battle, t.Host.Phase);
        t.Play("select");
        int frames = t.Until(() => t.Host.Phase != MeleePhase.Battle, 400);
        Assert.InRange(frames, MeleeHost.OverWait / Frame - 5, MeleeHost.OverWait / Frame + 5);
    }

    /// <summary>A confirmation from before a battle, come only after it, isn't one for the next.</summary>
    [Fact]
    public void AConfirmationLateByABattleDoesntCount()
    {
        var t = new Table();
        var ann = t.Join("Ann");
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        // Confirmed, taken back and confirmed again, the last two stuck on their way till the battle's over.
        t.Delay = 1000;
        t.Play(null, "select,none:2,cancel,none:2,select");
        var held = ann.Requests.Select(r => r.Data).ToArray();
        Assert.Equal(new[] { typeof(MeleeRequest.Confirm), typeof(MeleeRequest.Unconfirm), typeof(MeleeRequest.Confirm) },
            held.Select(r => MeleeCodec.DecodeRequest(r).GetType()));
        t.Delay = 1;
        ann.Requests.Clear();
        ann.Frames.Clear();
        ann.States.Clear();
        ann.Requests.Enqueue((t.Now + 1, held[0]));
        ann.Requests.Enqueue((t.Now + 5000, held[1]));
        ann.Requests.Enqueue((t.Now + 5000, held[2]));
        t.Play("until:ready,select,until:pick,f10,none:3,menuleft,select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && ann.Melee.Phase == MeleePhase.Setup, 100);
        t.Settle();
        Assert.Equal(2, ann.Requests.Count);
        ann.Requests.Clear();
        ann.Requests.Enqueue((t.Now, held[1]));
        ann.Requests.Enqueue((t.Now, held[2]));
        t.Settle();
        Assert.Empty(t.Host.Table.Confirmed);
        Assert.Equal(MeleeSetupState.Menu, ann.Melee.Setup.State);
        t.Play(null, "select");
        t.Settle();
        Assert.Equal(new[] { ann.Melee.You }, t.Host.Table.Confirmed);
    }

    /// <summary>What the setup screen's line said to one who had no part in starting a battle is gone after it.</summary>
    [Fact]
    public void WhatWasSaidBeforeABattleIsntSaidAfterIt()
    {
        var t = new Table();
        t.Join("Ann");
        var cid = t.Join("Cid");
        t.Play(null, TakeTop + ",until:playing", "select");
        t.Settle();
        Assert.Equal(MeleeSession.Watching, cid.Melee.Setup.Status);
        t.Play("until:ready,select,until:pick,f10,none:3,menuleft,select", "select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && t.Guests.All(g => g.Melee.Phase == MeleePhase.Setup), 100);
        t.Settle();
        Assert.Equal("", cid.Melee.Setup.Status);
    }

    [Fact]
    public void TheLastToConfirmIsToldEveryoneIsReady()
    {
        var t = new Table { Delay = 6 };
        var ann = t.Join("Ann");
        t.Play(null, TakeTop + ",until:playing");
        t.Play("select");
        t.Settle();
        t.Play(null, "select");
        Assert.Equal((MeleeSetupState.Confirm, MeleeSession.EveryoneReady), (ann.Melee.Setup.State, ann.Melee.Setup.Status));
    }

    [Fact]
    public void GuestsAloneOnTheSidesStartTheirBattleWhateverTheHostIsDoing()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play("down,down,down,select,none:2,up,up,up", TakeTop + ",until:playing", TakeBottom + ",until:playing");
        t.Settle();
        t.Play("menuleft,none:2", "select", "select");   // the host at the fleets' grid
        t.Until(() => t.Host.Pick?.State == MeleePickState.Pick && ann.Melee.Pick?.State == MeleePickState.Pick, 100);
        Assert.Equal((MeleePicker.Elsewhere, MeleePicker.Elsewhere), (t.Host.Pick!.PickerOf(Top), t.Host.Pick.PickerOf(Bottom)));
        Assert.Equal((MeleePicker.Here, MeleePicker.Elsewhere), (ann.Melee.Pick!.PickerOf(Top), ann.Melee.Pick.PickerOf(Bottom)));
        t.Play(null, "fire,until:battle,none:5", "fire,until:battle,none:5");
        Assert.True(t.Host.Fighting);
        t.Kill(Top);
        t.Until(() => t.Host.Battle!.Picking.Count > 0);
        t.Settle();
        Assert.Equal("Top: Ann picks    Bottom: Bob", bob.Melee.Line);
    }

    [Fact]
    public void TwoComputersDontStartByThemselvesWithAGuestThere()
    {
        var t = new Table(Opened with { Bottom = Opened.Bottom with { Control = MeleeControl.Good } });
        var ann = t.Join("Ann");
        t.Run(24 * 12);
        Assert.Equal(MeleePhase.Setup, t.Host.Phase);
        // The host's Battle! starts it, and everyone sees it to its end.
        t.Play("select,until:battle");
        t.Settle();
        Assert.Equal((MeleePicker.ComputerElsewhere, MeleePhase.Battle), (ann.Melee.Pick!.PickerOf(Top), ann.Melee.Phase));
        t.Until(() => ann.Melee.BattlesOver == 1, 60000);
        Assert.Equal(t.Host.Results[0].Winner, ann.Melee.Results[0].Winner);
    }

    // ------------------------------------------------------------ the battle

    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 0)]
    [InlineData(2, 3)]
    public void ABattleIsFoughtToItsEndEachPlayerWithTheirOwnKeys(int delay, int lost)
    {
        // Ann's two scouts are lost one after the other (without the content no Glory Device goes off: the network test's do).
        var t = new Table(new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("Scouts", MeleeShip.Shofixti, MeleeShip.Shofixti)),
            new MeleeSide(MeleeControl.Human, Team("Dread", MeleeShip.Orz, MeleeShip.UrQuan)))) { Delay = delay };
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        if (lost > 0)
            ann.Lost = bob.Lost = frame => frame % lost != 0;   // two of three gone
        t.Play("until:ready,select,until:pick,right,right,fire,until:battle,none:30",
            TakeTop + ",until:playing,select,until:pick,right,none:8,fire,until:battle,none:30");
        t.Kill(Top);
        t.Until(() => t.Host.Battle!.Picking.Count > 0);
        t.Play("until:battle,none:30", "until:pick,fire,until:battle,none:30");
        t.Kill(Top);
        t.Play("until:over,none:10,select,until:setup", "until:over,none:5,select,until:setup", "until:over,until:setup");
        foreach (var m in new MeleeSession[] { t.Host, ann.Melee, bob.Melee })
        {
            var r = Assert.Single(m.Results);
            Assert.Equal((MeleePickOutcome.Finished, (int?)Bottom), (r.Outcome, r.Winner));
            Assert.Equal((2, "Scouts"), (r.Sides[Top].Lost.Count, r.Sides[Top].Team));
            Assert.Equal(new[] { MeleeShip.Orz, MeleeShip.UrQuan }, r.Sides[Bottom].Left);
            Assert.Equal((MeleePhase.Setup, MeleeSetupState.Menu), (m.Phase, m.Setup.State));
        }
        Assert.Equal(MeleeControl.Guest, t.Host.Results[0].Sides[Top].Control);
        Assert.Equal((MeleeControl.Human, MeleeControl.Guest), (ann.Melee.Results[0].Sides[Top].Control, bob.Melee.Results[0].Sides[Top].Control));
        Assert.Equal(t.Host.Results[0].Frames, ann.Melee.Results[0].Frames);
        // Another goes the same way.
        t.Play("until:ready,select,until:pick", "select,until:pick");
        Assert.Equal((2, 2), (t.Host.BattleNumber, ann.Melee.BattleNumber));
    }

    [Fact]
    public void AGuestSeesTheHostsBattleFrameByFrameAndHearsIt()
    {
        var (t, ann) = InBattle(delay: 0);
        var kinds = new List<SoundCueKind>();
        ann.Melee.Heard.Take();
        t.Host.Heard.Take();
        t.Host.Input.BattleKeyDown(0, BattleInput.Weapon);
        for (int i = 0; i < 100; ++i)
        {
            t.Step();
            Assert.Equal(t.Host.BattleSoFar.Frames, ann.Melee.BattleSoFar.Frames);
            Assert.Equal(t.Host.Shown!.Elements, ann.Melee.Shown!.Elements);
            Assert.Equal((t.Host.Shown.Camera, t.Host.Shown.Enemy.Crew, t.Host.Shown.Fighters[0].X), (ann.Melee.Shown.Camera, ann.Melee.Shown.Enemy.Crew, ann.Melee.Shown.Fighters[0].X));
            var cues = ann.Melee.Heard.Take();
            Assert.Equal(t.Host.Heard.Take(), cues);
            kinds.AddRange(cues.Select(c => c.Kind));
        }
        Assert.Contains(SoundCueKind.Sound, kinds);
        // Three frames of four lost: their sounds come with the fourth.
        ann.Lost = frame => frame % 4 != 0;
        t.Until(() => t.Now % 4 == 0);
        t.Host.Heard.Take();
        ann.Melee.Heard.Take();
        var (his, hers) = (new List<SoundCue>(), new List<SoundCue>());
        for (int i = 0; i < 25; ++i)
        {
            t.Run(4);
            his.AddRange(t.Host.Heard.Take());
            hers.AddRange(ann.Melee.Heard.Take());
        }
        Assert.InRange(his.Count, 3, 1000);
        Assert.Equal(his, hers);
        ann.Lost = null;
        Assert.Equal(t.Host.MusicScene, ann.Melee.MusicScene);
    }

    [Fact]
    public void AGuestsKeysFlyTheirShipAndNobodyElses()
    {
        var (t, ann) = InBattle();
        var bob = t.Join("Bob");
        t.Settle();
        bob.Melee.Input.BattleKeyDown(0, BattleInput.Thrust | BattleInput.Weapon);
        t.Run(10);
        Assert.Equal(StatusFlags.None, Current(t, Top) & (StatusFlags.Thrust | StatusFlags.Weapon));
        Assert.Equal(StatusFlags.None, Current(t, Bottom) & (StatusFlags.Thrust | StatusFlags.Weapon));
        ann.Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
        // Frames: hers a key, a message on its way, and the input delay.
        int frames = t.Until(() => (Current(t, Top) & StatusFlags.Thrust) != 0, 10);
        Assert.InRange(frames, 2, 5);
        Assert.Equal(StatusFlags.None, Current(t, Bottom) & StatusFlags.Thrust);
        ann.Melee.Input.BattleKeyUp(0, BattleInput.Thrust);
        t.Until(() => (Current(t, Top) & StatusFlags.Thrust) == 0, 10);
        // Held as her messages stop coming, a key is let go after half a second.
        ann.Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
        t.Run(8);
        ann.Lost = _ => true;
        t.Run(8);
        Assert.NotEqual(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
        t.Run(12);
        Assert.Equal(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
    }

    /// <summary>A pick made isn't offered again while it's on its way, nor the host's frames sent whole to one who has them.</summary>
    [Fact]
    public void APickOnItsWayIsNotAskedForAgain()
    {
        var (t, ann) = InPick(delay: 6);
        t.Settle();
        Assert.InRange(t.Host.FrameUpdates().Single().Frame.Length, 1, 40);
        t.Play("fire", "none:20,right,fire");
        bool picked = false;
        for (int i = 0; ann.Melee.BattleSoFar.Frames == 0; ++i)
        {
            Assert.True(i < 100, "no battle");
            picked |= ann.Melee.Pick!.State == MeleePickState.Battle;
            Assert.Equal(picked ? MeleePickState.Battle : MeleePickState.Pick, ann.Melee.Pick.State);
            t.Step();
        }
        Assert.True(picked);
        // The next pick, the battle standing on its last frame: what she has isn't sent her again.
        t.Kill(Top);
        t.Until(() => ann.Melee.Pick!.State == MeleePickState.Pick);
        t.Run(20);
        Assert.InRange(t.Host.FrameUpdates().Single().Frame.Length, 1, 40);
        ann.Lost = _ => true;
        var bob = t.Join("Bob");
        t.Run(1);
        Assert.InRange(t.Host.FrameUpdates().Single(f => f.Peer == bob.Peer).Frame.Length, 100, 1200);
    }

    private static StatusFlags Current(Table t, int side) => t.Host.Battle!.Sides[side].Flying!.Ship.CurStatusFlags;

    [Fact]
    public void EachSeesTheOthersCursorAndPick()
    {
        var (t, ann) = InPick();
        var bob = t.Join("Bob");
        t.Run(20);   // Bob's boxes faded in
        t.Play("left", "left,left,thrust");
        t.Settle();
        foreach (var m in new MeleeSession[] { t.Host, ann.Melee, bob.Melee })
        {
            Assert.Equal((1, 5, false), m.Pick!.CursorOf(Top));
            Assert.Equal((0, 6, false), m.Pick.CursorOf(Bottom));
        }
        // A pick of hers shows made on every screen, the battle still waiting for the host's.
        t.Play(null, "thrust,right,right,right,fire");
        t.Settle();
        foreach (var m in new MeleeSession[] { t.Host, ann.Melee, bob.Melee })
            Assert.Equal((0, 0, true), m.Pick!.CursorOf(Top));
        Assert.False(ann.Melee.Fighting);
        Assert.Equal(0, t.Host.BattleSoFar.Frames);
        t.Play("right,fire,until:battle", "until:battle", "until:battle");
        Assert.Equal(MeleeShip.Shofixti, t.Host.Battle!.Sides[Top].Flying!.Kind);
        Assert.Equal(0, t.Host.Battle.Sides[Top].Flying!.Slot);
    }

    [Fact]
    public void ASidesPlayersTakeTurnsShipByShip()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing");
        t.Play(null, null, TakeTop + ",until:playing");
        t.Play("until:ready,select,until:pick", "select,until:pick", "select,until:pick");
        var picked = new List<string>();
        t.Run(24 * 7);   // what was said is over
        for (int ship = 0; ship < 3; ++ship)
        {
            t.Settle();
            picked.Add($"{ann.Melee.Pick!.PickerOf(Top)} {bob.Melee.Pick!.PickerOf(Top)}");
            Assert.Equal($"Top: {(ship == 1 ? "Bob" : "Ann")} picks    Bottom: Hal{(ship == 0 ? " picks" : "")}", LineOf(t.Host));
            t.Play(ship == 0 ? "fire,until:battle" : "until:battle", "fire,until:battle", "fire,until:battle");
            // Only the one whose turn it is flies it.
            (ship == 1 ? ann : bob).Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
            t.Run(10);
            Assert.Equal(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
            (ship == 1 ? bob : ann).Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
            t.Run(10);
            Assert.NotEqual(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
            foreach (var g in t.Guests)
                g.Melee.Input.BattleKeyUp(0, BattleInput.Thrust);
            t.Kill(Top);
            t.Until(() => t.Host.Battle!.Picking.Count > 0 || t.Host.Battle.Over);
        }
        Assert.Equal(new[] { "Here Elsewhere", "Elsewhere Here", "Here Elsewhere" }, picked);
    }

    // The line without what was said lately.
    private static string LineOf(MeleeSession m) => m.Line!.Split('\n') is var lines && lines[^1].StartsWith("Top:", StringComparison.Ordinal) ? lines[^1]
        : throw new Xunit.Sdk.XunitException($"only said things: {m.Line}");

    // ------------------------------------------------------------ the game over

    [Fact]
    public void TheGameOverWaitsForEveryPlayerOnTheSides()
    {
        var (t, ann) = InBattle(new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("One", MeleeShip.Vux)), Opened.Bottom));
        var bob = t.Join("Bob");
        t.Settle();
        t.Kill(Top);
        t.Until(() => bob.Melee.Pick?.State == MeleePickState.Over && t.Host.Pick!.State == MeleePickState.Over);
        t.Run(24 * 6);   // no four seconds for players
        t.Play(null, null, "select");   // one who watches doesn't count
        t.Play("select");
        t.Run(24);
        Assert.Equal(MeleePhase.Battle, t.Host.Phase);
        t.Play(null, "select");
        t.Settle();
        Assert.Equal((MeleePhase.FromBattle, MeleePhase.FromBattle, MeleePhase.FromBattle), (t.Host.Phase, ann.Melee.Phase, bob.Melee.Phase));
        t.Until(() => ann.Melee.Phase == MeleePhase.Setup && t.Host.Phase == MeleePhase.Setup, 40);
    }

    [Fact]
    public void AGameOverDoesntWaitForeverForOneWhoIsAway()
    {
        var (t, ann) = InBattle(new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("One", MeleeShip.Vux)), Opened.Bottom));
        t.Kill(Top);
        t.Until(() => ann.Melee.Pick?.State == MeleePickState.Over);
        t.Play(null, "select");
        int frames = t.Until(() => t.Host.Phase != MeleePhase.Battle, 400);
        Assert.InRange(frames, MeleeHost.OverWait / Frame - 5, MeleeHost.OverWait / Frame + 5);
    }

    // ------------------------------------------------------------ leaving, joining

    [Theory]
    [InlineData("setup")]
    [InlineData("confirmed")]
    [InlineData("to the battle")]
    [InlineData("fade in")]
    [InlineData("pick")]
    [InlineData("picked")]
    [InlineData("battle")]
    [InlineData("really quit")]
    [InlineData("over")]
    [InlineData("from the battle")]
    public void AGuestGoneInAnyPhaseLeavesTheSideToTheComputer(string when)
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        bool battle = false;
        switch (when)
        {
            case "setup":
                break;
            case "confirmed":
                t.Play(null, "select");
                break;
            default:
                t.Play("until:ready,select", "select");
                t.Until(() => t.Host.Phase == MeleePhase.ToBattle);
                battle = true;
                break;
        }
        if (when == "fade in")
            t.Until(() => t.Host.Pick?.State == MeleePickState.FadeIn);
        if (when is "pick" or "picked" or "battle" or "really quit" or "over" or "from the battle")
            t.Play("until:pick", "until:pick" + (when == "pick" ? "" : ",fire"));
        if (when is "battle" or "really quit" or "over" or "from the battle")
            t.Play("fire,until:battle,none:5" + (when == "really quit" ? ",f10,none:3" : ""), "until:battle");
        if (when is "over" or "from the battle")
        {
            for (int i = 0; i < 3; ++i)
            {
                t.Kill(Top);
                t.Until(() => t.Host.Battle!.Picking.Count > 0 || t.Host.Pick!.State == MeleePickState.Over);
                if (i < 2)
                    t.Play("until:battle", "until:pick,fire,until:battle");
            }
            if (when == "from the battle")
                t.Play("select,until:setup", "until:over,select");
        }
        t.Leave(ann);
        Assert.Contains("Ann has left.", t.Host.Line);
        t.Settle();
        Assert.Contains("Ann has left.", bob.Melee.Line);
        Assert.Equal(MeleeControl.Standard, t.Host.Setup.Setup.Top.Control);   // as before her, for the next battle
        Assert.DoesNotContain(t.Host.Table.Players, p => p.Name == "Ann");
        if (!battle)
        {
            Assert.Equal((MeleePhase.Setup, MeleeSetupState.Menu), (t.Host.Phase, t.Host.Setup.State));
            t.Play("select,until:pick");   // against the computer now
            Assert.Equal(MeleePicker.Computer, t.Host.Pick!.PickerOf(Top));
            return;
        }
        if (when is not ("over" or "from the battle"))
        {
            Assert.Contains("The computer plays the top side now.", bob.Melee.Line);
            if (when == "really quit")
                t.Play("cancel");
            t.Play((when is "battle" or "really quit" ? "" : "until:pick,fire,") + "until:battle,none:5", null, "until:battle");
            Assert.Equal(MeleeControl.Good, t.Host.Battle!.Sides[Top].Control);
            Assert.StartsWith("Top: the computer", Line7(t, bob));
            // It picks its next ship, and flies it.
            t.Kill(Top);
            t.Until(() => t.Host.Battle!.Sides[Top].Value < t.Host.Battle.Sides[Top].StartingValue);
            t.Until(() => t.Host.Fighting);
            t.Until(() => Current(t, Top) != 0);
            t.Play("f10,none:3,menuleft,select");
        }
        else if (t.Host.Phase == MeleePhase.Battle)
            t.Play("select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && bob.Melee.Phase == MeleePhase.Setup);
        Assert.Single(t.Host.Results);
    }

    // The line once what's said is over.
    private static string Line7(Table t, Friend g)
    {
        t.Run(24 * 7);
        return g.Melee.Line!;
    }

    [Fact]
    public void ASidesNextPlayerTakesOverFromOneGoneAtOnce()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play("down,down,down,select,none:2,select,none:2,select,none:2", TakeTop + ",until:playing");   // the bottom side the computer's, at Awesome
        t.Play(null, null, TakeTop + ",until:playing");
        t.Settle();
        t.Play(null, "select,until:pick", "select,until:pick");
        t.Settle();
        Assert.Equal(MeleePicker.Elsewhere, bob.Melee.Pick!.PickerOf(Top));
        t.Leave(ann);
        t.Settle();
        Assert.Contains("Ann has left. Bob plays the top side now.", t.Host.Line);
        Assert.Equal(MeleePicker.Here, bob.Melee.Pick.PickerOf(Top));
        t.Play(null, null, "fire,until:battle");
        bob.Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
        t.Until(() => (Current(t, Top) & StatusFlags.Thrust) != 0, 100);   // once it's warped in
        // Alone on it now, every ship is his.
        t.Kill(Top);
        t.Until(() => bob.Melee.Pick.CursorOf(Top) is not null);
        Assert.Equal(MeleePicker.Here, bob.Melee.Pick.PickerOf(Top));
    }

    [Fact]
    public void TurnsGoOnInTheirOrderWhoeverLeaves()
    {
        var turns = new MeleeTurns(new[] { 3, 1, 2 });
        Assert.Equal((3, 0), (turns.Player, turns.Picks));   // before the first pick, the first's
        turns.Next();
        Assert.Equal((3, 1), (turns.Player, turns.Picks));
        turns.Next();
        Assert.Equal(1, turns.Player);
        Assert.False(turns.Leave(3));   // not their turn
        Assert.False(turns.Leave(9));
        Assert.Equal(1, turns.Player);
        turns.Next();
        Assert.Equal(2, turns.Player);
        Assert.True(turns.Leave(2));    // the last's: the first is next
        Assert.Equal(1, turns.Player);
        turns.Next();
        Assert.Equal((1, 4), (turns.Player, turns.Picks));
        Assert.True(turns.Leave(1));
        Assert.Null(turns.Player);
        turns.Next();
        Assert.Null(turns.Player);
        // One gone before the first pick isn't asked for it.
        turns = new MeleeTurns(new[] { 3, 1 });
        Assert.True(turns.Leave(3));
        turns.Next();
        Assert.Equal(1, turns.Player);
    }

    [Theory]
    [InlineData("the fade to it")]
    [InlineData("the first picks")]
    [InlineData("the battle")]
    [InlineData("a later pick")]
    [InlineData("the game over")]
    [InlineData("the fade from it")]
    [InlineData("the pause")]
    public void AGuestWhoJoinsInABattleWatchesItAndTakesASideAtTheNextSetup(string when)
    {
        var t = new Table(Opened with { Top = new MeleeSide(MeleeControl.Good, Team("Two", MeleeShip.Vux, MeleeShip.Orz)) });
        t.Play("select" + when switch
        {
            "the fade to it" => ",none:3",
            "the first picks" => ",until:pick,left",
            _ => ",until:pick,fire,until:battle,none:10",
        });
        if (when is "a later pick" or "the game over" or "the fade from it")
        {
            t.Host.Pick!.Input.BattleKeyDown(0, BattleInput.None);
            t.Kill(Bottom);
            t.Until(() => t.Host.Pick.CursorOf(Bottom) is not null);
        }
        if (when is "the game over" or "the fade from it")
        {
            t.Play("fire,until:battle");
            t.Kill(Bottom);
            t.Until(() => t.Host.Pick!.State == MeleePickState.Over);
        }
        if (when == "the fade from it")
            t.Play("select,none:2");
        if (when == "the pause")
            t.Play("pause");
        var ann = t.Join("Ann");
        t.Run(20);
        Assert.True(ann.Melee.Open);
        Assert.Equal(when == "the fade to it" ? MeleePhase.Battle : t.Host.Phase, when == "the fade to it" ? t.Host.Phase : ann.Melee.Phase);
        if (when is "the first picks" or "a later pick")
        {
            Assert.Equal(when == "the first picks" ? (0, 6, false) : (0, 7, false), ann.Melee.Pick!.CursorOf(Bottom));
            Assert.Equal(when == "a later pick", ann.Melee.Shown is not null);
        }
        Assert.Equal(when == "the pause", ann.Melee.Paused);
        if (when is "the battle" or "the pause")
            Assert.Equal(t.Host.Shown!.Id, ann.Melee.Shown!.Id);
        // A side asked for now is refused; to the setup screen, where it's hers to take.
        t.Host.GuestRequest(ann.Peer, MeleeCodec.Encode(new MeleeRequest.Sit(MeleePlace.Top)));
        Assert.Equal(t.Host.Phase == MeleePhase.Setup, t.Host.Table.Plays(1));
        t.Host.GuestRequest(ann.Peer, MeleeCodec.Encode(new MeleeRequest.Stand(MeleePlace.Top)));
        if (when == "the pause")
            t.Play("pause,none:2");
        if (when == "the game over")
            t.Play("select");
        else if (when != "the fade from it")
            t.Play("until:pick".Replace("until:pick", when == "the fade to it" ? "until:pick" : "none:1") + ",f10,none:3,menuleft,select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && ann.Melee.Phase == MeleePhase.Setup, 200);
        t.Play(null, TakeTop + ",until:playing");
        Assert.Equal((MeleeControl.Human, "Two"), (ann.Melee.Setup.Setup.Top.Control, ann.Melee.Setup.Setup.Top.Team.Name));
    }

    // ------------------------------------------------------------ F10 and the pause

    [Fact]
    public void F10OfOneOnASideEndsTheBattleForEveryoneAndOfOneWhoWatchesLeaves()
    {
        var (t, ann) = InBattle();
        var bob = t.Join("Bob");
        t.Settle();
        // The question is one player's: the others' battle goes on, her ship without keys.
        ann.Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
        t.Run(8);
        t.Play(null, "f10,none:3");
        Assert.NotNull(ann.Melee.Quit);
        Assert.Null(t.Host.Quit);
        int frames = t.Host.BattleSoFar.Frames, seen = ann.Melee.BattleSoFar.Frames;
        t.Run(20);
        Assert.Equal(frames + 20, t.Host.BattleSoFar.Frames);
        Assert.Equal(seen, ann.Melee.BattleSoFar.Frames);   // behind the box the picture stands
        Assert.Equal(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
        t.Play(null, "cancel,none:3");
        Assert.Null(ann.Melee.Quit);
        Assert.InRange(ann.Melee.BattleSoFar.Frames, t.Host.BattleSoFar.Frames - 2, t.Host.BattleSoFar.Frames);
        // One who watches leaves, the battle going on.
        t.Play(null, null, "f10,none:3,menuleft,select");
        Assert.Equal((MeleePhase.Closed, true), (bob.Melee.Phase, bob.Gone));
        Assert.True(t.Host.Fighting);
        // Her Yes ends it, and everyone's back at the setup screen.
        t.Play(null, "f10,none:3,menuleft,select");
        t.Settle();
        Assert.Contains("Ann gave up the battle.", t.Host.Line);
        t.Until(() => t.Host.Phase == MeleePhase.Setup && ann.Melee.Phase == MeleePhase.Setup, 60);
        Assert.Equal((MeleePickOutcome.GivenUp, MeleePickOutcome.GivenUp), (t.Host.Results[0].Outcome, ann.Melee.Results[0].Outcome));
        Assert.Equal(0, ann.Melee.Results[0].Sides[Top].Lost.Count + (ann.Melee.Results[0].Winner ?? 0));
        // On the setup screen it's her own leaving.
        t.Play(null, "f10,none:3,menuleft,select");
        Assert.Equal((MeleePhase.Closed, MeleePhase.Setup), (ann.Melee.Phase, t.Host.Phase));
        Assert.Equal(MeleeControl.Standard, t.Host.Setup.Setup.Top.Control);
    }

    [Fact]
    public void ThePicksExitGivesTheBattleUpToo()
    {
        var (t, ann) = InPick();
        t.Play(null, "thrust,fire,none:3,menuleft,select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && ann.Melee.Phase == MeleePhase.Setup, 80);
        Assert.Equal(MeleePickOutcome.GivenUp, t.Host.Results[0].Outcome);
        // The host's ends it for her.
        t.Play("until:ready,select,until:pick,thrust,fire,none:3,menuleft,select", "select,until:pick");
        t.Settle();
        Assert.Contains("Hal gave up the battle.", ann.Melee.Line);
        t.Until(() => ann.Melee.Phase == MeleePhase.Setup, 80);
    }

    [Fact]
    public void AGuestsYesAtTheGameOverLeavesTheirsAlone()
    {
        var (t, ann) = InBattle(new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("One", MeleeShip.Vux)), Opened.Bottom));
        t.Kill(Top);
        t.Until(() => ann.Melee.Pick?.State == MeleePickState.Over && t.Host.Pick!.State == MeleePickState.Over);
        t.Play(null, "f10,none:3,menuleft,select");
        Assert.Equal((MeleePhase.Closed, MeleePhase.Battle), (ann.Melee.Phase, t.Host.Phase));
        t.Play("select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup, 40);
    }

    /// <summary>F10 in a pause whose battle is over before its question is up leaves the next battle's pause to be seen.</summary>
    [Fact]
    public void F10InTheLastPauseDoesntHideTheNextBattles()
    {
        var (t, ann) = InBattle(delay: 4);
        t.Play("pause");
        t.Settle();
        t.Play(null, "f10,none:3,menuleft,select,none:2,f10");   // given up, and asked again before the host has heard
        t.Until(() => t.Host.Phase == MeleePhase.Setup && ann.Melee.Phase == MeleePhase.Setup, 200);
        t.Run(20);
        t.Play("until:ready,select,until:pick,fire,until:battle,none:10,pause", "select,until:pick,fire,until:battle");
        t.Settle();
        Assert.Equal((true, true), (t.Host.Paused, ann.Melee.Paused));
    }

    [Fact]
    public void OnlyTheHostPausesAndEveryoneSeesIt()
    {
        var (t, ann) = InBattle();
        Assert.False(ann.Melee.TogglePause());
        t.Play("none:3,pause", "thrust:20");
        t.Settle();
        Assert.True(ann.Melee.Paused);
        int frames = t.Host.BattleSoFar.Frames;
        t.Run(24 * 8);   // longer than a silent guest is kept
        Assert.Empty(t.Host.TakePeersToDrop());
        Assert.Equal(frames, t.Host.BattleSoFar.Frames);
        // The keys she held as it began fly nothing in it.
        Assert.NotEqual(BattleInput.None, ann.Melee.Input.BattleCurrent(0));
        Assert.Equal(BattleInput.None, MeleeCodec.DecodeKeys(ann.Melee.Keys())[Top].Keys);
        t.Run(2);
        // She can leave all the same; No, and it's paused still.
        t.Play(null, "f10,none:3");
        Assert.NotNull(ann.Melee.Quit);
        t.Play(null, "cancel,none:3");
        Assert.True(ann.Melee.Paused);
        t.Play("pause,none:5");
        t.Settle();
        Assert.False(ann.Melee.Paused);
        Assert.InRange(t.Host.BattleSoFar.Frames, frames + 2, frames + 20);
        // Given up in the pause, the battle ends for the host too.
        t.Play("pause");
        t.Play(null, "none:3,f10,none:3,menuleft,select");
        t.Until(() => t.Host.Phase == MeleePhase.Setup && ann.Melee.Phase == MeleePhase.Setup, 80);
    }

    [Fact]
    public void TheHostsReallyQuitHoldsTheBattle()
    {
        var (t, ann) = InBattle();
        t.Play("f10,none:3");
        int frames = t.Host.BattleSoFar.Frames;
        t.Run(20);
        Assert.Equal((frames, frames), (t.Host.BattleSoFar.Frames, ann.Melee.BattleSoFar.Frames));
        t.Play("cancel,none:3");
        t.Settle();
        Assert.True(ann.Melee.BattleSoFar.Frames > frames);
    }

    // ------------------------------------------------------------ the connections

    [Fact]
    public void AMeleeSeatsAsManyAsAGameAndAPlayerOnce()
    {
        var t = new Table();
        foreach (string name in new[] { "Ann", "Bob", "Cid" })
            t.Join(name);
        var full = t.Hello(200, "dan", "Dan");
        Assert.Equal((JoinResult.Full, Protocol.Full(4), GameMode.Melee), (full.Result, full.Message, full.Mode));
        Assert.Equal(JoinResult.AlreadyPresent, t.Hello(201, "ann", "Ann").Result);
        Assert.Equal(JoinResult.AlreadyPresent, t.Hello(100, "ann", "Ann").Result);   // again on her own connection
        Assert.True(t.Host.InGame(100));
        Assert.Null(t.Host.Hello(100, new byte[] { 1 }));   // (not dropped for it)
        Assert.Empty(t.Host.TakePeersToDrop());
        t.Run(24 * 11);
        Assert.Equal(4, t.Host.Table.Players.Count);
        // Her connection dead a second, a new one takes over; dead five, she's let go.
        var ann = t.Guests[0];
        ann.Gone = true;
        t.Clock += 1.5;
        foreach (var g in t.Guests.Skip(1))
            t.Host.GuestKeys(g.Peer, g.Melee.Keys());
        Assert.Equal(JoinResult.Joined, t.Hello(300, "ann", "Ann").Result);
        Assert.Equal(new long[] { 100 }, t.Host.TakePeersToDrop());
        Assert.Equal(new[] { 0, 2, 3, 4 }, t.Host.Table.Players.Select(p => p.Number));
        t.Clock += 6;
        Assert.Equal(new long[] { 101, 102, 300 }, t.Host.TakePeersToDrop().Order());
        Assert.Single(t.Host.Table.Players);
    }

    [Fact]
    public void ALongNameIsCutOnTheLine()
    {
        var t = new Table();
        t.Join(new string('W', 64));
        t.Run(24 * 7);
        Assert.Equal($"Top: the computer (Standard)    Bottom: Hal    Watching: {new string('W', 17)}...", t.Host.Line);
    }

    // ------------------------------------------------------------ two players at one keyboard (stage 6d item 9)

    private static readonly MeleeSetup BothHosts = new(Opened.Top with { Control = MeleeControl.Human }, Opened.Bottom);

    /// <summary>Two at a guest's keyboard: both sides taken by her one cursor and confirmed once, each picked for and flown by its own keys, both at once.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(4, 5)]
    public void TwoPlayersAtAGuestsKeyboardHaveASideEach(int delay, int lost)
    {
        var t = new Table(new MeleeSetup(Opened.Top, Opened.Bottom with { Control = MeleeControl.Good })) { Delay = delay };
        var mine = new MeleeSetup(new MeleeSide(MeleeControl.Good, Team("MyTops", MeleeShip.Vux, MeleeShip.Spathi)),
            new MeleeSide(MeleeControl.Human, Team("MyBottoms", MeleeShip.Orz, MeleeShip.Syreen)));
        var ann = t.Join("Ann", own: mine, second: "Eve");
        if (lost > 0)
            ann.Lost = now => now % lost == 0;
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        t.Run(24 * 7);
        // One side hers, she's its player, with the first keys; with both, the bottom is hers and the top the second player's.
        Assert.Equal("Top: Ann    Bottom: the computer (Good)    Watching: Hal", t.Host.Line);
        Assert.Equal(0, ann.Melee.KeySetOf(Top));
        t.Play(null, TakeBottom);
        t.Settle();
        Assert.Equal((0, 1), (ann.Melee.KeySetOf(Bottom), ann.Melee.KeySetOf(Top)));
        foreach (var melee in new MeleeSession[] { t.Host, ann.Melee })
            Assert.Equal("Top: Eve    Bottom: Ann    Watching: Hal", melee.Line);
        Assert.Equal((mine.Top.Team, mine.Bottom.Team), (t.Host.Setup.Setup.Top.Team, t.Host.Setup.Setup.Bottom.Team));
        // The one cursor changes both teams.
        t.Play(null, "menuleft,select,menuright,select,down,down,down,select,menuright,select,cancel,none:2");
        t.Settle();
        Assert.Equal((3, 3), (t.Host.Setup.Setup.Top.Team.Ships.Count(s => s != MeleeShip.None), t.Host.Setup.Setup.Bottom.Team.Ships.Count(s => s != MeleeShip.None)));
        t.Play(null, "select,until:pick");   // one confirmation, and the host only watches
        t.Settle();
        void Hold(BattleInput first, BattleInput second, int frames)
        {
            ann.Melee.Input.BattleKeyDown(0, first);
            ann.Melee.Input.BattleKeyDown(1, second);
            t.Run(frames);
            ann.Melee.Input.BattleKeyUp(0, first);
            ann.Melee.Input.BattleKeyUp(1, second);
        }
        Hold(BattleInput.Left, BattleInput.Down, 1);
        t.Run(2 * delay + lost);
        Assert.Equal(((0, 6, false), (1, 7, false)), (t.Host.Pick!.CursorOf(Bottom)!.Value, t.Host.Pick.CursorOf(Top)!.Value));
        Hold(BattleInput.Right, BattleInput.Thrust, 1);
        t.Run(1);
        Hold(BattleInput.Weapon, BattleInput.Weapon, 1);   // both in one frame
        t.Until(() => t.Host.Fighting && ann.Melee.Fighting, 60);
        Assert.Contains("Top: Eve    Bottom: Ann", t.Host.Line);
        var ships = t.Host.Battle!.Sides.Select(s => s.Flying!.Ship).ToArray();
        StatusFlags Held(int side) => ships[side].ShipInputState & (StatusFlags.Left | StatusFlags.Right | StatusFlags.Thrust);
        ann.Melee.Input.BattleKeyDown(0, BattleInput.Left);
        ann.Melee.Input.BattleKeyDown(1, BattleInput.Thrust);
        t.Until(() => (Held(Bottom), Held(Top)) == (StatusFlags.Left, StatusFlags.Thrust), 40);
        ann.Melee.Input.BattleKeyUp(0, BattleInput.Left);
        ann.Melee.Input.BattleKeyUp(1, BattleInput.Thrust);
        ann.Melee.Input.BattleKeyDown(1, BattleInput.Right);
        t.Until(() => (Held(Bottom), Held(Top)) == (default, StatusFlags.Right), 40);
        ann.Melee.Input.BattleKeyUp(1, BattleInput.Right);
        // The top's ships lost one by one, the next is the second player's to pick, by their keys alone.
        for (int left = 2; left > 0; --left)
        {
            t.Kill(Top);
            t.Until(() => ann.Melee.Pick!.State == MeleePickState.Pick);
            Hold(BattleInput.Weapon, BattleInput.None, 3);
            t.Run(2 * delay + 3);
            Assert.Equal(new[] { Top }, t.Host.Battle.Picking);
            Hold(BattleInput.None, BattleInput.Weapon, 3);
            t.Until(() => t.Host.Fighting && ann.Melee.Fighting, 60);
        }
        // The game over, which one key ends for them both.
        t.Kill(Top);
        t.Until(() => ann.Melee.Pick!.State == MeleePickState.Over);
        t.Play(null, "none:12,select,until:setup");
        Assert.Equal((MeleePickOutcome.Finished, Bottom), (t.Host.Results[^1].Outcome, t.Host.Results[^1].Winner));
        Assert.Equal(new[] { MeleeControl.Human, MeleeControl.Human }, ann.Melee.Results[^1].Sides.Select(s => s.Control));
        // The top left, she's the bottom's alone, as before.
        t.Play(null, TakeTop);
        t.Settle();
        t.Run(24 * 7);
        Assert.Equal("Top: the computer (Standard)    Bottom: Ann    Watching: Hal", t.Host.Line);
        Assert.Equal(new[] { 1 }, t.Host.Table.Bottom.Players);
    }

    /// <summary>Two at the host's keyboard with a guest on the second one's side: turns ship by ship, everyone's name where they play, nobody's keys another's.</summary>
    [Fact]
    public void AGuestSharesASideWithTheHostsSecondPlayer()
    {
        var t = new Table(BothHosts with { Top = new(MeleeControl.Human, Team("Four", MeleeShip.Shofixti, MeleeShip.Vux, MeleeShip.Shofixti, MeleeShip.Spathi)) });
        var ann = t.Join("Ann");
        t.Settle();
        t.Run(24 * 7);
        Assert.Equal("Top: Hera    Bottom: Hal    Watching: Ann", ann.Melee.Line);
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        Assert.Equal(new[] { 0, 1 }, t.Host.Table.Top.Players);
        t.Run(24 * 7);
        foreach (var melee in new MeleeSession[] { t.Host, ann.Melee })
            Assert.Equal("Top: Hera and Ann    Bottom: Hal", melee.Line);
        t.Play("select");
        t.Settle();
        Assert.Equal("Waiting for Ann to confirm.", t.Host.Setup.Status);
        Assert.Equal("Hal is ready for the battle.", ann.Melee.Setup.Status);
        t.Play("until:pick", "select,until:pick");
        // The host's two pick; the guest's keys do nothing in the second player's turn.
        t.Run(24 * 7);
        Assert.Equal("Top: Hera picks    Bottom: Hal picks", ann.Melee.Line);
        t.Play(null, "fire,none:5");
        Assert.Equal(new[] { Bottom, Top }, t.Host.Battle!.Picking.Order());
        t.Host.Input.BattleKeyDown(1, BattleInput.Weapon);
        t.Step();
        t.Host.Input.BattleKeyUp(1, BattleInput.Weapon);
        Assert.Equal(new[] { Bottom }, t.Host.Battle.Picking);
        t.Play("fire,until:battle");
        t.Host.Input.BattleKeyDown(1, BattleInput.Left);
        t.Run(5);
        StatusFlags Turning(int side) => t.Host.Battle.Sides[side].Flying!.Ship.ShipInputState & (StatusFlags.Left | StatusFlags.Right);
        Assert.Equal((StatusFlags.Left, default), (Turning(Top), Turning(Bottom)));
        // The next of the top's ships is the guest's to pick and fly, the second player's keys nobody's; the one after is theirs again.
        t.Kill(Top);
        t.Until(() => ann.Melee.Pick?.State == MeleePickState.Pick);
        t.Host.Input.BattleKeyUp(1, BattleInput.Left);
        t.Host.Input.BattleKeyDown(1, BattleInput.Weapon);
        t.Run(4);
        t.Host.Input.BattleKeyUp(1, BattleInput.Weapon);
        Assert.Equal(new[] { Top }, t.Host.Battle.Picking);
        Assert.Contains("Top: Ann picks    Bottom: Hal", t.Host.Line);
        t.Play(null, "fire,until:battle");
        t.Host.Input.BattleKeyDown(1, BattleInput.Left);
        ann.Melee.Input.BattleKeyDown(0, BattleInput.Right);
        t.Run(12);
        Assert.Equal((StatusFlags.Right, default), (Turning(Top), Turning(Bottom)));
        ann.Melee.Input.BattleKeyUp(0, BattleInput.Right);
        t.Host.Input.BattleKeyUp(1, BattleInput.Left);
        t.Kill(Top);
        t.Until(() => t.Host.Pick!.State == MeleePickState.Pick);
        Assert.Contains("Top: Hera picks", t.Host.Line);
        // The guest gone in a turn of hers, the sides are the host's two's as before.
        t.Host.Input.BattleKeyDown(1, BattleInput.Weapon);
        t.Until(() => t.Host.Fighting);
        t.Host.Input.BattleKeyUp(1, BattleInput.Weapon);
        t.Kill(Top);
        t.Until(() => t.Host.Pick!.State == MeleePickState.Pick);
        Assert.Contains("Top: Ann picks", t.Host.Line);
        t.Leave(ann);
        t.Settle();
        Assert.Contains("Ann has left. Hera plays the top side now.", t.Host.Line);
        Assert.Equal((0, 1), (t.Host.KeySetOf(Bottom), t.Host.KeySetOf(Top)));
    }

    /// <summary>A guest with both sides gone in a battle: the computer has them both; one with a teammate leaves that side to them.</summary>
    [Fact]
    public void AGuestsTwoPlayersGoneLeaveBothTheirSides()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob", second: new string('Q', 30)));
        t.Play(null, null, TakeTop + "," + TakeBottom);
        t.Settle();
        t.Play(null, TakeTop);
        t.Settle();
        Assert.Equal(new[] { 2, 1 }, t.Host.Table.Top.Players);
        t.Run(24 * 7);
        Assert.Equal($"Top: {new string('Q', 17)}... and Ann    Bottom: Hal and Bob", ann.Melee.Line);
        t.Play("until:ready,select,until:pick", "select,until:pick", "select,until:pick");
        t.Leave(bob);
        Assert.Contains("Bob has left. Ann plays the top side now.", t.Host.Line);
        t.Settle();
        Assert.Equal((0, 0), (ann.Melee.KeySetOf(Top), t.Host.KeySetOf(Bottom)));
        t.Play("fire,until:battle", "fire,until:battle");
        Assert.Equal((MeleeControl.Human, MeleeControl.Guest), (t.Host.Battle!.Sides[Bottom].Control, t.Host.Battle.Sides[Top].Control));

        t = new Table(new MeleeSetup(Opened.Top, Opened.Bottom with { Control = MeleeControl.Awesome }));
        ann = t.Join("Ann");
        t.Play(null, TakeTop + "," + TakeBottom + ",none:3,select,until:pick,none:5");
        t.Run(24 * 7);
        Assert.Equal("Top: Player 2 picks    Bottom: Ann picks", t.Host.Line);   // no name given
        t.Leave(ann);
        Assert.Contains("Ann has left. The computer plays the top side now. The computer plays the bottom side now.", t.Host.Line);
        t.Until(() => t.Host.Fighting);
        Assert.All(t.Host.Battle!.Sides, s => Assert.Equal(MeleeControl.Good, s.Control));
    }

    // ------------------------------------------------------------ what doesn't play fair

    [Fact]
    public void RequestsThatArentTheirsOrOutOfPlaceAreePassedOver()
    {
        var t = new Table();
        var (ann, bob) = (t.Join("Ann"), t.Join("Bob"));
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        void Ask(Friend who, MeleeRequest r) => t.Host.GuestRequest(who.Peer, MeleeCodec.Encode(r));
        var setup = t.Host.Setup.Setup;
        // Not on that side, or on none.
        Ask(ann, new MeleeRequest.Edit(new MeleeEdit.Ship(MeleePlace.Bottom, 0, MeleeShip.None)));
        Ask(bob, new MeleeRequest.Edit(new MeleeEdit.Team(MeleePlace.Top, MeleeTeam.Empty)));
        Ask(bob, new MeleeRequest.Edit(new MeleeEdit.Name(MeleePlace.Bottom, "Bob's")));
        Assert.Equal(setup, t.Host.Setup.Setup);
        for (int revision = 0; revision < 10; ++revision)
            Ask(bob, new MeleeRequest.Confirm(revision));   // on no side
        Assert.Empty(t.Host.Table.Confirmed);
        Ask(ann, new MeleeRequest.Confirm(100));   // of a setup that isn't yet
        Ask(bob, new MeleeRequest.Sit(MeleePlace.Bottom));
        Ask(bob, new MeleeRequest.Stand(MeleePlace.Bottom));
        Ask(bob, new MeleeRequest.Stand(MeleePlace.Bottom));   // on it no more
        Ask(ann, new MeleeRequest.Stand(MeleePlace.Bottom));   // on the other
        Assert.Equal("1", string.Join(",", t.Host.Table.Playing.Where(p => p != 0)));
        Ask(ann, new MeleeRequest.Confirm(2));     // nor any more, Bob having changed it
        Assert.Empty(t.Host.Table.Confirmed);
        // Nothing of a battle that isn't on.
        Ask(ann, new MeleeRequest.Pick(1, Top, 1, null));
        Ask(ann, new MeleeRequest.GiveUp(1));
        Ask(ann, new MeleeRequest.Seen(1));
        // An empty team starts nothing.
        Ask(ann, new MeleeRequest.Edit(new MeleeEdit.Team(MeleePlace.Top, MeleeTeam.Empty)));
        t.Settle();
        t.Play(null, "select");
        t.Settle();
        Assert.Empty(t.Host.Table.Confirmed);
        for (int revision = 0; revision < 10; ++revision)
            Ask(ann, new MeleeRequest.Confirm(revision));
        Assert.Empty(t.Host.Table.Confirmed);
        Ask(ann, new MeleeRequest.Edit(new MeleeEdit.Team(MeleePlace.Top, Opened.Top.Team)));
        t.Settle();
        // Leaving a side that isn't theirs changes nothing, so it takes no confirmation back.
        t.Play("until:ready", "select");
        Ask(bob, new MeleeRequest.Stand(MeleePlace.Top));
        Ask(ann, new MeleeRequest.Stand(MeleePlace.Bottom));
        Assert.Equal(new[] { 1 }, t.Host.Table.Confirmed);
        t.Play("select,until:pick", "until:pick");
        // In the battle: the setup stands, and a pick is for whoever's turn it is, for a ship that's there, once.
        Ask(ann, new MeleeRequest.Edit(new MeleeEdit.Ship(MeleePlace.Top, 0, MeleeShip.Chmmr)));
        Ask(ann, new MeleeRequest.Stand(MeleePlace.Top));
        Assert.Equal(Opened.Top.Team, t.Host.Setup.Setup.Top.Team);
        Ask(ann, new MeleeRequest.Pick(1, Bottom, 1, null));
        Ask(bob, new MeleeRequest.Pick(1, Top, 1, null));
        Ask(ann, new MeleeRequest.Pick(2, Top, 1, null));
        Ask(ann, new MeleeRequest.Pick(1, Top, 2, null));
        Ask(ann, new MeleeRequest.Pick(1, Top, 1, 9));
        Assert.Equal(new[] { Bottom, Top }, t.Host.Battle!.Picking.Order());
        Ask(ann, new MeleeRequest.Pick(1, Top, 1, 1));
        Assert.Equal(new[] { Bottom }, t.Host.Battle.Picking);
        Ask(ann, new MeleeRequest.Pick(1, Top, 1, 2));
        t.Play("fire,until:battle");
        Assert.Equal(1, t.Host.Battle.Sides[Top].Flying!.Slot);
        // One who watches can't give it up; its end isn't there to be seen.
        Ask(bob, new MeleeRequest.GiveUp(1));
        Ask(ann, new MeleeRequest.GiveUp(7));
        Ask(ann, new MeleeRequest.Seen(1));
        t.Run(10);
        Assert.True(t.Host.Fighting);
        Assert.Contains(t.Log, l => l.Contains("passed over", StringComparison.Ordinal));
    }

    [Fact]
    public void AFloodOfRequestsIsPassedOverAndCounted()
    {
        var t = new Table();
        var ann = t.Join("Ann");
        t.Play(null, TakeTop + ",until:playing");
        t.Settle();
        t.Clock += 2;
        int revisions = 0;
        for (int i = 0; i < 5000; ++i)
            t.Host.GuestRequest(ann.Peer, MeleeCodec.Encode(new MeleeRequest.Edit(new MeleeEdit.Ship(MeleePlace.Top, 0, i % 2 == 0 ? MeleeShip.Orz : MeleeShip.Vux))));
        for (int i = 0; i < 1000; ++i)
            t.Host.GuestRequest(ann.Peer, new byte[2000]);
        revisions = MeleeCodec.DecodeState(t.Host.StateUpdates().Single().State).Revision;
        Assert.InRange(revisions, MeleeHost.MostRequests, MeleeHost.MostRequests + 10);
        Assert.InRange(t.Log.Count(l => l.Contains("passed over", StringComparison.Ordinal)), 1, 25);
        // A second on she's heard again.
        t.Clock += 1;
        t.Host.GuestRequest(ann.Peer, MeleeCodec.Encode(new MeleeRequest.Edit(new MeleeEdit.Name(MeleePlace.Top, "Again"))));
        Assert.Equal("Again", t.Host.Setup.Setup.Top.Team.Name);
        // Whoever isn't in the melee isn't heard at all.
        t.Host.GuestRequest(999, MeleeCodec.Encode(new MeleeRequest.Stand(MeleePlace.Top)));
        t.Host.GuestKeys(999, ann.Melee.Keys());
    }

    [Fact]
    public void KeysThatArentTheirsOrStaleOrBrokenDoNothing()
    {
        var (t, ann) = InBattle();
        var bob = t.Join("Bob");
        t.Settle();
        int number = 100000;
        void Send(Friend who, int battle, int has, BattleInput bottom, BattleInput top, int? n = null) => t.Host.GuestKeys(who.Peer,
            MeleeCodec.Encode(new MeleeKeys(n ?? ++number, battle, has, new MeleeSideKeys(bottom, (1, 7)), new MeleeSideKeys(top, (1, 7)))));
        ann.Lost = bob.Lost = _ => true;
        t.Run(3);
        var thrust = BattleInput.Thrust;
        Send(ann, 1, t.Host.BattleSoFar.Frames, thrust, BattleInput.None);          // the host's side
        Send(bob, 1, t.Host.BattleSoFar.Frames, thrust, thrust);                    // on none
        Send(ann, 2, t.Host.BattleSoFar.Frames, thrust, thrust);                    // no such battle
        Send(ann, 1, t.Host.BattleSoFar.Frames + 3, thrust, thrust);                // no such frame yet
        Send(ann, 1, t.Host.BattleSoFar.Frames, thrust, thrust, n: 5);              // an old message
        t.Host.GuestKeys(ann.Peer, new byte[] { 1, 2, 3 });
        t.Host.GuestKeys(ann.Peer, new byte[500]);
        for (int i = 0; i < 8; ++i)
        {
            t.Step();
            Assert.Equal(StatusFlags.None, (Current(t, Top) | Current(t, Bottom)) & StatusFlags.Thrust);
        }
        // Hers, from the frame the input delay after the one she had.
        Send(ann, 1, t.Host.BattleSoFar.Frames, BattleInput.None, thrust);
        t.Run(MeleeSession.InputDelayFrames);
        Assert.Equal(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
        t.Run(1);
        Assert.NotEqual(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
        t.Run(20);
        Assert.Equal(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
        // However old that was.
        Send(ann, 1, 0, BattleInput.None, thrust);
        t.Run(3);
        Assert.NotEqual(StatusFlags.None, Current(t, Top) & StatusFlags.Thrust);
    }

    [Fact]
    public void OnlyWhoeverPicksMovesASidesCursor()
    {
        var (t, ann) = InPick();
        var bob = t.Join("Bob");
        t.Settle();
        foreach (var g in t.Guests)
            g.Lost = _ => true;
        void Move(Friend who, int number, int column) => t.Host.GuestKeys(who.Peer, MeleeCodec.Encode(
            new MeleeKeys(number, 1, 0, new MeleeSideKeys(BattleInput.None, (0, column)), new MeleeSideKeys(BattleInput.None, (0, column)))));
        Move(bob, 100000, 3);
        t.Run(2);
        Assert.Equal(((0, 7, false), (0, 7, false)), (t.Host.Pick!.CursorOf(Bottom)!.Value, t.Host.Pick.CursorOf(Top)!.Value));
        Move(ann, 100000, 4);
        t.Run(2);
        Assert.Equal(((0, 7, false), (0, 4, false)), (t.Host.Pick.CursorOf(Bottom)!.Value, t.Host.Pick.CursorOf(Top)!.Value));
        Move(bob, 100001, 3);   // (Ann's own messages are older than her last, so none puts it right)
        t.Run(2);
        Assert.Equal(((0, 7, false), (0, 4, false)), (t.Host.Pick.CursorOf(Bottom)!.Value, t.Host.Pick.CursorOf(Top)!.Value));
    }

    [Fact]
    public void ALateOrDamagedMessageFromTheHostChangesNothing()
    {
        var (t, ann) = InBattle(delay: 0);
        t.Run(1);
        byte[] old = t.Host.FrameUpdates().Single().Frame;
        t.Run(5);
        int frames = ann.Melee.BattleSoFar.Frames;
        ann.Melee.ReceiveFrame(old);
        ann.Melee.Advance(0);
        Assert.Equal(frames, ann.Melee.BattleSoFar.Frames);
        // (From before the pause too.)
        t.Play("pause,none:3");
        Assert.True(ann.Melee.Paused);
        ann.Melee.ReceiveFrame(old);
        ann.Melee.Advance(0);
        Assert.True(ann.Melee.Paused);
        t.Play("pause,none:10");
        frames = ann.Melee.BattleSoFar.Frames;
        Assert.Throws<InvalidDataException>(() => ann.Melee.ReceiveFrame(old[..^3]));
        Assert.Throws<InvalidDataException>(() => ann.Melee.ReceiveState(new byte[] { 1, 2, 3 }));
        t.Run(5);
        Assert.Equal(frames + 5, ann.Melee.BattleSoFar.Frames);
        // Left, it hears nothing more.
        ann.Melee.Close();
        ann.Melee.ReceiveFrame(t.Host.FrameUpdates().Single().Frame);
        Assert.Equal(MeleePhase.Closed, ann.Melee.Phase);
    }
}
