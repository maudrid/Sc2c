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
using Crateris.Core.World;
using Xunit;

namespace Crateris.Core.Tests;

/// <summary>A hosted melee's messages as bytes (stage 6d item 8): each comes back as it was, and one that's damaged, too long or holds what it can't is refused.</summary>
[Trait("Topic", "melee")]
public sealed class MeleeCodecTests
{
    private static readonly MeleeTeam Odd = MeleeTeam.Of("Ödd", MeleeShip.Chmmr, MeleeShip.None, MeleeShip.ZoqFotPik);

    private static MeleeState State() => new(3, MeleePhase.Battle, 7, MeleePickOutcome.GivenUp, 900, 1, 41,
        new MeleeTable(new[] { new MeleePlayer(0, "Hal"), new MeleePlayer(1, "Ann", "Eve Ø"), new MeleePlayer(3, "Bob Ø") },
            new MeleeSeats(MeleeControl.Awesome, new[] { 3, 1 }), new MeleeSeats(MeleeControl.Good, Array.Empty<int>()), new[] { 1 }),
        Odd, MeleeTeam.Empty, new[] { MeleeTeam.Of("B", MeleeShip.Orz), MeleeTeam.Of("T", MeleeShip.Vux) },
        new[] { new MeleeNotice(4, "Ann has joined."), new MeleeNotice(6, "") });

    private static MeleeFrame Frame(bool shown)
    {
        BattleSnapshot? battle = null;
        if (shown)
        {
            var melee = MeleeBattle.Start(new MeleeSetup(new MeleeSide(MeleeControl.Good, MeleeTeam.Of("T", MeleeShip.Vux)),
                new MeleeSide(MeleeControl.Good, MeleeTeam.Of("B", MeleeShip.Orz))), WorldBattleTests.Kit(), 5);
            foreach (int side in melee.Picking.ToArray())
                ((IMeleePicks)melee).Pick(side, null);
            var view = new MeleeBattleView(melee, 7);
            for (int i = 0; i < 200; ++i)
            {
                melee.Step(_ => BattleInput.None);
                battle = view.Snapshot();
            }
        }
        return new MeleeFrame(500, 7, 200, true, false, new MeleeFrameSide(null, 3, false, null, 0b101), new MeleeFrameSide(3, 1, true, (1, 7), 1 << 13), battle);
    }

    public static readonly MeleeRequest[] Requests =
    {
        new MeleeRequest.Edit(new MeleeEdit.Ship(MeleePlace.Bottom, 13, MeleeShip.Orz)),
        new MeleeRequest.Edit(new MeleeEdit.Ship(MeleePlace.Top, 0, MeleeShip.None)),
        new MeleeRequest.Edit(new MeleeEdit.Name(MeleePlace.Top, "Ünder")),
        new MeleeRequest.Edit(new MeleeEdit.Name(MeleePlace.Bottom, "")),
        new MeleeRequest.Edit(new MeleeEdit.Team(MeleePlace.Bottom, Odd)),
        new MeleeRequest.Sit(MeleePlace.Top), new MeleeRequest.Sit(MeleePlace.Bottom, "Eve Ø"), new MeleeRequest.Stand(MeleePlace.Bottom),
        new MeleeRequest.Confirm(int.MaxValue), new MeleeRequest.Unconfirm(),
        new MeleeRequest.Pick(3, 1, 9, 13), new MeleeRequest.Pick(3, 0, 9, 0), new MeleeRequest.Pick(3, 0, 9, null),
        new MeleeRequest.GiveUp(300), new MeleeRequest.Seen(300),
    };

    private static readonly MeleeKeys Held = new(70000, 7, 200, new MeleeSideKeys(BattleInput.Thrust | BattleInput.Down, (1, 7)), new MeleeSideKeys(BattleInput.None, null));

    [Fact]
    public void EachComesBackAsItWas()
    {
        foreach (var request in Requests)
            Assert.Equal(request, MeleeCodec.DecodeRequest(MeleeCodec.Encode(request)));
        Assert.Equal(Held, MeleeCodec.DecodeKeys(MeleeCodec.Encode(Held)));

        var (state, back) = (State(), MeleeCodec.DecodeState(MeleeCodec.Encode(State())));
        Assert.Equal((state.You, state.Phase, state.Battle, state.Outcome, state.Revision, state.ChangedBy, state.Handled),
            (back.You, back.Phase, back.Battle, back.Outcome, back.Revision, back.ChangedBy, back.Handled));
        Assert.Equal((state.Top, state.Bottom), (back.Top, back.Bottom));
        Assert.Equal(state.Fighting!, back.Fighting!);
        Assert.Equal(state.Notices, back.Notices);
        Assert.Equal(state.Table.Players, back.Table.Players);
        Assert.Equal(state.Table.Top.Players, back.Table.Top.Players);
        Assert.Equal((MeleeControl.Awesome, MeleeControl.Good), (back.Table.Top.Computer, back.Table.Bottom.Computer));
        Assert.Empty(back.Table.Bottom.Players);
        Assert.Equal(state.Table.Confirmed, back.Table.Confirmed);
        Assert.Equal(new MeleeSetup(new MeleeSide(MeleeControl.Human, Odd), new MeleeSide(MeleeControl.Good, MeleeTeam.Empty)), back.Setup);
        Assert.Null(MeleeCodec.DecodeState(MeleeCodec.Encode(state with { Phase = MeleePhase.Setup, Fighting = null })).Fighting);

        foreach (bool shown in new[] { false, true })
        {
            var frame = Frame(shown);
            var got = MeleeCodec.DecodeFrame(MeleeCodec.Encode(frame));
            Assert.Equal(frame with { Shown = null }, got with { Shown = null });
            Assert.Equal(frame.Shown?.Elements, got.Shown?.Elements);
            Assert.Equal(frame.Shown?.Enemy.Ship, got.Shown?.Enemy.Ship);
        }
        // A team file's name needn't be UTF-8: its bytes come as they are.
        var file = Odd.ToFile();
        (file[MeleeTeam.Slots], file[MeleeTeam.Slots + 1]) = (0xff, 0xfe);
        var raw = new MeleeRequest.Edit(new MeleeEdit.Team(MeleePlace.Top, MeleeTeam.Read(file)!));
        Assert.Equal(raw, MeleeCodec.DecodeRequest(MeleeCodec.Encode(raw)));
    }

    [Fact]
    public void AGuestsMessagesAreShortAndALongOneIsRefusedUnread()
    {
        string name = new('m', MeleeTeam.MaxNameBytes);
        var longest = new MeleeRequest.Edit(new MeleeEdit.Team(MeleePlace.Top, MeleeTeam.Of(name, Enumerable.Repeat(MeleeShip.Orz, MeleeTeam.Slots).ToArray())));
        Assert.All(Requests.Append(longest), r => Assert.InRange(MeleeCodec.Encode(r).Length, 1, 60));
        // A side taken with the longest second player's name there can be; one longer is refused.
        var named = new MeleeRequest.Sit(MeleePlace.Top, new string('\u20ac', Protocol.MostNameChars));
        Assert.Equal(named, MeleeCodec.DecodeRequest(MeleeCodec.Encode(named)));
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeRequest(MeleeCodec.Encode(new MeleeRequest.Sit(MeleePlace.Top, new string('a', Protocol.MostNameChars + 1)))));
        Assert.InRange(MeleeCodec.Encode(Held with { Number = int.MaxValue, Has = int.MaxValue, Battle = int.MaxValue }).Length, 1, 24);
        Assert.InRange(MeleeCodec.Encode(Frame(false)).Length, 1, 40);
        Assert.InRange(MeleeCodec.Encode(Frame(true)).Length, 40, 1200);
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeRequest(new byte[MeleeCodec.MostRequestBytes + 1]));
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeKeys(new byte[MeleeCodec.MostKeysBytes + 1]));
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeState(new byte[MeleeCodec.MostStateBytes + 1]));
        // A full melee of the longest names is well within a state's length.
        var players = Enumerable.Range(0, 32).Select(i => new MeleePlayer(i, new string('\u20ac', Protocol.MostNameChars), new string('\u20ac', Protocol.MostNameChars))).ToArray();
        var full = State() with { Table = new MeleeTable(players, new MeleeSeats(MeleeControl.Good, players.Select(p => p.Number).ToArray()), new MeleeSeats(MeleeControl.Good, Array.Empty<int>()), Array.Empty<int>()) };
        Assert.Equal(32, MeleeCodec.DecodeState(MeleeCodec.Encode(full)).Table.Players.Count);
    }

    /// <summary>Cut short at any byte or with more after it, it's refused; with any byte another, it's refused or a message still, never anything else.</summary>
    [Fact]
    public void DamagedOnesAreRefused()
    {
        var all = Requests.Select(r => (MeleeCodec.Encode(r), (Action<byte[]>)(d => MeleeCodec.DecodeRequest(d))))
            .Append((MeleeCodec.Encode(Held), d => MeleeCodec.DecodeKeys(d)))
            .Append((MeleeCodec.Encode(State()), d => MeleeCodec.DecodeState(d)))
            .Append((MeleeCodec.Encode(Frame(false)), d => MeleeCodec.DecodeFrame(d)))
            .Append((MeleeCodec.Encode(Frame(true)), d => MeleeCodec.DecodeFrame(d)));
        foreach (var (data, decode) in all)
        {
            decode(data);
            for (int cut = 0; cut < data.Length; ++cut)
                Assert.Throws<InvalidDataException>(() => decode(data[..cut]));
            Assert.Throws<InvalidDataException>(() => decode(data.Append((byte)0).ToArray()));
            for (int at = 0; at < data.Length; ++at)
            {
                foreach (byte b in new byte[] { 0, 1, 0x7f, 0x80, 0xff, (byte)(data[at] + 1), (byte)(data[at] ^ 0x40) })
                {
                    var damaged = data.ToArray();
                    damaged[at] = b;
                    try
                    {
                        decode(damaged);
                    }
                    catch (InvalidDataException)
                    {
                    }
                }
            }
        }
    }

    [Theory]
    [InlineData("0800")]                       // no such kind... (Kind 8 is a pick, cut short)
    [InlineData("63")]                         // no such kind
    [InlineData("010200" + "01")]              // a third side
    [InlineData("01000E" + "01")]              // slot 15
    [InlineData("010000" + "FE")]              // no such ship
    [InlineData("0400" + "00" + "00")]         // more after its end
    [InlineData("0400" + "0207")]              // a second player's name with a control character
    [InlineData("0502")]                       // a third side left
    [InlineData("06FFFFFFFFFFFFFFFFFF01")]     // a revision past an int
    [InlineData("0801020100")]                 // a pick for a third side
    [InlineData("080101010F")]                 // of slot 15
    public void RequestsOfWhatThereIsntAreRefused(string hex) =>
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeRequest(Convert.FromHexString(hex)));

    [Fact]
    public void AStateThatContradictsItselfIsRefused()
    {
        void Bad(MeleeState s) => Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeState(MeleeCodec.Encode(s)));
        var state = State();
        Bad(state with { You = 2 });                                                        // nobody
        Bad(state with { Fighting = null });                                                // a battle of no teams
        Bad(state with { Table = state.Table with { Confirmed = new[] { 2 } } });           // confirmed by nobody
        Bad(state with { Table = state.Table with { Confirmed = new[] { 1, 1 } } });        // twice
        Bad(state with { Table = state.Table with { Top = new MeleeSeats(MeleeControl.Human, Array.Empty<int>()) } });   // no rating
        Bad(state with { Table = state.Table with { Players = state.Table.Players.Append(new MeleePlayer(0, "Hal")).ToArray() } });
        Bad(state with { Table = state.Table with { Players = state.Table.Players.Append(new MeleePlayer(9, "Bo", new string('a', Protocol.MostNameChars + 1))).ToArray() } });
        Bad(state with { Notices = new[] { new MeleeNotice(5, "a"), new MeleeNotice(5, "b") } });
        Bad(state with { Notices = new[] { new MeleeNotice(5, new string('a', MeleeCodec.MostNoticeChars + 1)) } });
        // A frame's battle is this one, with a melee's ships.
        var frame = Frame(true);
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeFrame(MeleeCodec.Encode(frame with { Battle = 8 })));
        Assert.Throws<InvalidDataException>(() => MeleeCodec.DecodeFrame(MeleeCodec.Encode(frame with { Shown = frame.Shown! with { Enemy = frame.Shown.Enemy with { Ship = "samatra" } } })));
    }

    /// <summary>A welcome says what's played (protocol 57): a story game's says nothing new, and what isn't known is refused.</summary>
    [Fact]
    public void AWelcomeSaysWhatIsPlayed()
    {
        var welcome = new Protocol.Welcome(JoinResult.Joined, "ann", 2, "", Mode: GameMode.Melee);
        Assert.Equal(GameMode.Melee, Protocol.ReadWelcome(Protocol.EncodeHandshake(welcome)).Mode);
        Assert.Equal(GameMode.Story, Protocol.ReadWelcome(Protocol.EncodeHandshake(welcome with { Mode = GameMode.Story })).Mode);
        Assert.Throws<InvalidDataException>(() => Protocol.ReadWelcome(Protocol.EncodeHandshake(welcome with { Mode = (GameMode)2 })));
    }
}
