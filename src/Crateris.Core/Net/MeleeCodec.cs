// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Melee;

namespace Crateris.Core.Net;

/// <summary>
/// A hosted melee's messages as bytes (stage 6d item 8, protocols 57 and 58):
/// <see cref="MeleeState"/> and <see cref="MeleeFrame"/> from the host,
/// <see cref="MeleeRequest"/> and <see cref="MeleeKeys"/> from a guest. Each
/// ends where its bytes do, and one that doesn't, ends early or holds a
/// value out of its range is an <see cref="InvalidDataException"/>; one longer
/// than it can be is refused unread.
/// </summary>
public static class MeleeCodec
{
    /// <summary>The longest a guest's messages get, in bytes: the longest request is a side taken, with the longest of names, about 200.</summary>
    public const int MostRequestBytes = 256, MostKeysBytes = 64;

    /// <summary>The longest a state gets, in bytes.</summary>
    public const int MostStateBytes = 16384;

    /// <summary>The most players and notices a state holds.</summary>
    public const int MostPlayers = 64, MostNotices = 8;

    /// <summary>The longest a notice gets, in characters.</summary>
    public const int MostNoticeChars = 300;

    private static InvalidDataException Bad(string what) => new($"A melee's message has a bad {what}.");

    private static int Number(ulong v, int most, string what) => v <= (ulong)most ? (int)v : throw Bad(what);

    private static int Any(ref WireReader r, string what) => Number(r.UInt(), int.MaxValue, what);

    private static bool Flag(ref WireReader r) => r.Byte() switch { 0 => false, 1 => true, _ => throw Bad("flag") };

    private static void Flag(WireWriter w, bool v) => w.Byte(v ? (byte)1 : (byte)0);

    private static void End(ref WireReader r)
    {
        if (!r.AtEnd)
            throw new InvalidDataException("A melee's message has more after its end.");
    }

    private static MeleePlace Place(ref WireReader r) => (MeleePlace)Number(r.Byte(), 1, "side");

    // ------------------------------------------------------------ the host's state

    public static byte[] Encode(MeleeState s)
    {
        var w = new WireWriter(512);
        w.UInt((ulong)s.You);
        w.Byte((byte)s.Phase);
        w.UInt((ulong)s.Battle);
        w.Byte((byte)s.Outcome);
        w.UInt((ulong)s.Revision);
        w.UInt((ulong)s.ChangedBy);
        w.UInt((ulong)s.Handled);
        var players = s.Table.Players;
        w.UInt((ulong)players.Count);
        foreach (var p in players)
        {
            w.UInt((ulong)p.Number);
            w.String(p.Name);
            w.String(p.Second);
        }
        foreach (var seats in new[] { s.Table.Top, s.Table.Bottom })
        {
            w.Byte((byte)seats.Computer);
            Numbers(w, seats.Players);
        }
        Numbers(w, s.Table.Confirmed);
        Team(w, s.Top);
        Team(w, s.Bottom);
        Flag(w, s.Fighting is not null);
        if (s.Fighting is { } fighting)
        {
            Team(w, fighting[MeleeBattle.Bottom]);
            Team(w, fighting[MeleeBattle.Top]);
        }
        w.UInt((ulong)s.Notices.Count);
        foreach (var n in s.Notices)
        {
            w.UInt((ulong)n.Number);
            w.String(n.Text);
        }
        return w.Written.ToArray();
    }

    public static MeleeState DecodeState(byte[] data)
    {
        if (data.Length > MostStateBytes)
            throw Bad("length");
        var r = new WireReader(data);
        int you = Any(ref r, "number");
        var phase = (MeleePhase)Number(r.Byte(), (int)MeleePhase.Closed, "phase");
        int battle = Any(ref r, "battle");
        var outcome = (MeleePickOutcome)Number(r.Byte(), (int)MeleePickOutcome.Quit, "outcome");
        int revision = Any(ref r, "revision"), by = Any(ref r, "player"), handled = Any(ref r, "count");
        var players = new MeleePlayer[Number(r.UInt(), MostPlayers, "number of players")];
        for (int i = 0; i < players.Length; ++i)
        {
            int number = Any(ref r, "player");
            string name = r.String() ?? throw Bad("name");
            string? second = r.String();
            if (name.Length > Protocol.MostNameChars || second?.Length > Protocol.MostNameChars || players.Take(i).Any(p => p.Number == number))
                throw Bad("player");
            players[i] = new MeleePlayer(number, name, second);
        }
        var top = Seats(ref r, players);
        var bottom = Seats(ref r, players);
        var table = new MeleeTable(players, top, bottom, Numbers(ref r, players));
        if (table.Player(you) is null)
            throw Bad("number");
        MeleeTeam topTeam = Team(ref r), bottomTeam = Team(ref r);
        MeleeTeam[]? fighting = Flag(ref r) ? new[] { Team(ref r), Team(ref r) } : null;
        if (phase == MeleePhase.Battle && fighting is null)
            throw Bad("battle");
        var notices = new MeleeNotice[Number(r.UInt(), MostNotices, "number of notices")];
        for (int i = 0; i < notices.Length; ++i)
        {
            notices[i] = new MeleeNotice(Any(ref r, "notice"), r.String() ?? throw Bad("notice"));
            if (notices[i].Text.Length > MostNoticeChars || i > 0 && notices[i].Number <= notices[i - 1].Number)
                throw Bad("notice");
        }
        End(ref r);
        return new MeleeState(you, phase, battle, outcome, revision, by, handled, table, topTeam, bottomTeam, fighting, notices);
    }

    private static MeleeSeats Seats(ref WireReader r, MeleePlayer[] players)
    {
        var computer = (MeleeControl)r.Byte();
        if (computer is not (MeleeControl.Standard or MeleeControl.Good or MeleeControl.Awesome))
            throw Bad("rating");
        return new MeleeSeats(computer, Numbers(ref r, players));
    }

    private static void Numbers(WireWriter w, IReadOnlyList<int> numbers)
    {
        w.UInt((ulong)numbers.Count);
        foreach (int n in numbers)
            w.UInt((ulong)n);
    }

    // Players' numbers: of those there, each once.
    private static int[] Numbers(ref WireReader r, MeleePlayer[] players)
    {
        var numbers = new int[Number(r.UInt(), players.Length, "number of players")];
        for (int i = 0; i < numbers.Length; ++i)
        {
            int n = numbers[i] = Any(ref r, "player");
            if (players.All(p => p.Number != n) || numbers.Take(i).Contains(n))
                throw Bad("player");
        }
        return numbers;
    }

    private static void Team(WireWriter w, MeleeTeam team)
    {
        foreach (var ship in team.Ships)
            w.Byte((byte)ship);
        w.Byte((byte)team.NameBytes.Length);
        foreach (byte b in team.NameBytes)
            w.Byte(b);
    }

    // A team, its name's bytes as they are (a file's needn't be UTF-8).
    private static MeleeTeam Team(ref WireReader r)
    {
        var file = new byte[MeleeTeam.FileSize];
        for (int i = 0; i < MeleeTeam.Slots; ++i)
        {
            file[i] = r.Byte();
            if (!MeleeShips.IsValid((MeleeShip)file[i]))
                throw Bad("ship");
        }
        int name = Number(r.Byte(), MeleeTeam.MaxNameBytes, "team's name");
        for (int i = 0; i < name; ++i)
        {
            if ((file[MeleeTeam.Slots + i] = r.Byte()) == 0)
                throw Bad("team's name");
        }
        return MeleeTeam.Read(file)!;
    }

    // ------------------------------------------------------------ the battle's frames

    public static byte[] Encode(MeleeFrame f)
    {
        var w = new WireWriter(f.Shown is null ? 64 : 2048);
        w.UInt((ulong)f.Number);
        w.UInt((ulong)f.Battle);
        w.UInt((ulong)f.Frames);
        w.Byte((byte)((f.Paused ? 1 : 0) | (f.Over ? 2 : 0)));
        foreach (var side in new[] { f.Bottom, f.Top })
        {
            w.Byte((byte)((side.Player is null ? 0 : 1) | (side.Picking ? 2 : 0) | (side.Cursor is null ? 0 : 4)));
            if (side.Player is int player)
                w.UInt((ulong)player);
            w.UInt((ulong)side.Picks);
            Cursor(w, side.Cursor);
            w.UInt((ulong)side.Crossed);
        }
        SnapshotCodec.WriteBattle(w, f.Shown);
        return w.Written.ToArray();
    }

    public static MeleeFrame DecodeFrame(byte[] data)
    {
        var r = new WireReader(data);
        int number = Any(ref r, "number"), battle = Any(ref r, "battle"), frames = Any(ref r, "frame");
        int flags = Number(r.Byte(), 3, "flags");
        var bottom = Side(ref r);
        var top = Side(ref r);
        var shown = SnapshotCodec.ReadBattle(ref r) is [var battleShown] ? battleShown : null;
        End(ref r);
        // A melee's battle has its two ships, each a melee's (what draws it goes by them).
        if (shown is not null && (shown.Id != battle || shown.Fighters is not [{ PlayerId: MeleeBattleView.Viewer } one]
                                  || MeleeShips.Of(one.Status.Ship) is null || MeleeShips.Of(shown.Enemy.Ship) is null))
            throw Bad("battle");
        return new MeleeFrame(number, battle, frames, (flags & 1) != 0, (flags & 2) != 0, bottom, top, shown);
    }

    private static MeleeFrameSide Side(ref WireReader r)
    {
        int flags = Number(r.Byte(), 7, "flags");
        int? player = (flags & 1) != 0 ? Any(ref r, "player") : null;
        int picks = Any(ref r, "pick");
        var cursor = (flags & 4) != 0 ? Cursor(ref r) : null;
        return new MeleeFrameSide(player, picks, (flags & 2) != 0, cursor, Number(r.UInt(), (1 << MeleeTeam.Slots) - 1, "crosses"));
    }

    private static void Cursor(WireWriter w, (int Row, int Column)? cursor)
    {
        if (cursor is not var (row, column))
            return;
        w.Byte((byte)row);
        w.Byte((byte)column);
    }

    private static (int Row, int Column)? Cursor(ref WireReader r) =>
        (Number(r.Byte(), MeleePickScreen.Rows - 1, "row"), Number(r.Byte(), MeleePickScreen.Columns, "column"));

    // ------------------------------------------------------------ a guest's keys

    public static byte[] Encode(MeleeKeys k)
    {
        var w = new WireWriter(MostKeysBytes);
        w.UInt((ulong)k.Number);
        w.UInt((ulong)k.Battle);
        w.UInt((ulong)k.Has);
        foreach (var side in new[] { k.Bottom, k.Top })
        {
            w.Byte((byte)((int)side.Keys & 127 | (side.Cursor is null ? 0 : 128)));
            Cursor(w, side.Cursor);
        }
        return w.Written.ToArray();
    }

    public static MeleeKeys DecodeKeys(byte[] data)
    {
        if (data.Length > MostKeysBytes)
            throw Bad("length");
        var r = new WireReader(data);
        int number = Any(ref r, "number"), battle = Any(ref r, "battle"), has = Any(ref r, "frame");
        var bottom = Keys(ref r);
        var top = Keys(ref r);
        End(ref r);
        return new MeleeKeys(number, battle, has, bottom, top);
    }

    private static MeleeSideKeys Keys(ref WireReader r)
    {
        byte b = r.Byte();
        return new MeleeSideKeys((BattleInput)(b & 127), (b & 128) != 0 ? Cursor(ref r) : null);
    }

    // ------------------------------------------------------------ a guest's requests

    private enum Kind : byte { Ship = 1, Name, Team, Sit, Stand, Confirm, Unconfirm, Pick, GiveUp, Seen }

    public static byte[] Encode(MeleeRequest request)
    {
        var w = new WireWriter(MostRequestBytes);
        switch (request)
        {
            case MeleeRequest.Edit(MeleeEdit.Ship ship):
                w.Byte((byte)Kind.Ship);
                w.Byte((byte)ship.Side);
                w.Byte((byte)ship.Slot);
                w.Byte((byte)ship.To);
                break;
            case MeleeRequest.Edit(MeleeEdit.Name name):
                w.Byte((byte)Kind.Name);
                w.Byte((byte)name.Side);
                w.String(MeleeTeam.Empty.Named(name.To).Name);   // as much of it as a team takes
                break;
            case MeleeRequest.Edit(MeleeEdit.Team team):
                w.Byte((byte)Kind.Team);
                w.Byte((byte)team.Side);
                Team(w, team.To);
                break;
            case MeleeRequest.Sit sit:
                w.Byte((byte)Kind.Sit);
                w.Byte((byte)sit.Side);
                w.String(sit.Second);
                break;
            case MeleeRequest.Stand stand:
                w.Byte((byte)Kind.Stand);
                w.Byte((byte)stand.Side);
                break;
            case MeleeRequest.Confirm confirm:
                w.Byte((byte)Kind.Confirm);
                w.UInt((ulong)confirm.Revision);
                break;
            case MeleeRequest.Unconfirm:
                w.Byte((byte)Kind.Unconfirm);
                break;
            case MeleeRequest.Pick pick:
                w.Byte((byte)Kind.Pick);
                w.UInt((ulong)pick.Battle);
                w.Byte((byte)pick.Side);
                w.UInt((ulong)pick.Number);
                w.Byte((byte)(pick.Slot + 1 ?? 0));
                break;
            case MeleeRequest.GiveUp giveUp:
                w.Byte((byte)Kind.GiveUp);
                w.UInt((ulong)giveUp.Battle);
                break;
            case MeleeRequest.Seen seen:
                w.Byte((byte)Kind.Seen);
                w.UInt((ulong)seen.Battle);
                break;
            default:
                throw new ArgumentException($"no message for {request}", nameof(request));
        }
        return w.Written.ToArray();
    }

    public static MeleeRequest DecodeRequest(byte[] data)
    {
        if (data.Length > MostRequestBytes)
            throw Bad("length");
        var r = new WireReader(data);
        MeleeRequest request = (Kind)r.Byte() switch
        {
            Kind.Ship => new MeleeRequest.Edit(new MeleeEdit.Ship(Place(ref r), Number(r.Byte(), MeleeTeam.Slots - 1, "slot"), Ship(ref r))),
            Kind.Name => new MeleeRequest.Edit(new MeleeEdit.Name(Place(ref r), TeamName(ref r))),
            Kind.Team => new MeleeRequest.Edit(new MeleeEdit.Team(Place(ref r), Team(ref r))),
            Kind.Sit => new MeleeRequest.Sit(Place(ref r), SecondName(ref r)),
            Kind.Stand => new MeleeRequest.Stand(Place(ref r)),
            Kind.Confirm => new MeleeRequest.Confirm(Any(ref r, "revision")),
            Kind.Unconfirm => new MeleeRequest.Unconfirm(),
            Kind.Pick => new MeleeRequest.Pick(Any(ref r, "battle"), Number(r.Byte(), 1, "side"), Any(ref r, "pick"),
                Number(r.Byte(), MeleeTeam.Slots, "slot") is > 0 and var slot ? slot - 1 : null),
            Kind.GiveUp => new MeleeRequest.GiveUp(Any(ref r, "battle")),
            Kind.Seen => new MeleeRequest.Seen(Any(ref r, "battle")),
            _ => throw Bad("kind"),
        };
        End(ref r);
        return request;
    }

    private static MeleeShip Ship(ref WireReader r) => (MeleeShip)r.Byte() is var ship && MeleeShips.IsValid(ship) ? ship : throw Bad("ship");

    // A second player's name, as a hello's is checked (HostConnections.RefusePlayer).
    private static string? SecondName(ref WireReader r) =>
        r.String() is not { } name ? null : Protocol.PlayerProblem("x", name) is null ? name : throw Bad("name");

    private static string TeamName(ref WireReader r) =>
        r.String() is { } name && System.Text.Encoding.UTF8.GetByteCount(name) <= MeleeTeam.MaxNameBytes && !name.Contains('\0')
            ? name : throw Bad("team's name");
}
