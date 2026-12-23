// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

// The host's side of a melee's guests (stage 6d item 8, the stage 6 plan's rules 20 to 26): who's in it and on which
// side, what each asks for, checked, their turns in a battle, and what they're sent. The sides' controls on the setup
// screen are what the host's own shows of the table (MeleeSeats.SeenBy).
public sealed partial class MeleeHost
{
    /// <summary>The most requests a guest's are heard in a second: more than any keys make; those past it are passed over.</summary>
    public const int MostRequests = 120;

    /// <summary>How long the game over waits for the rest of the sides' players once one has pressed a key on it, in ticks.</summary>
    public const int OverWait = 10 * MenuInput.OneSecond;

    // The most of a guest's messages passed over that the log says.
    private const int MostLogged = 20;

    // The most notices a guest is sent at a time.
    private const int NoticesSent = 4;

    private sealed class Guest
    {
        public Guest(int number, string id, string name) => (Number, Id, Name) = (number, id, name);

        public readonly int Number;
        public readonly string Id, Name;
        public int Handled;                  // its requests dealt with
        public int Others;                   // the setup's last revision someone else made: its confirmation must have seen it
        public int KeysNumber = -1;          // its last keys' message
        public (int Battle, int Frames) Has; // the battle's frame it has
        public readonly InputBuffer[] Keys = { new(), new() };   // by the battle's sides
        public byte[]? Sent;                 // the state it was last sent
        public int Notices;                  // the last notice before it joined
        public double Second;                // a second's start, and its requests heard in it
        public int InSecond;
        public int Logged;
    }

    private readonly Dictionary<long, Guest> _guests = new();   // by their peers
    private MeleeTable _table = null!;
    private int _nextNumber = MeleeTable.Host + 1;
    private readonly HashSet<int> _ready = new();   // the guests who have confirmed
    private int _revision, _changedBy;
    private readonly Dictionary<MeleePlace, MeleeTeam> _hostsTeams = new();   // the teams guests have changed, as the host had them
    private readonly List<MeleeNotice> _told = new();
    private int _toldNumber;
    private MeleeTurns[] _turns = { new(Array.Empty<int>()), new(Array.Empty<int>()) };   // the battle's, by its sides
    private readonly bool[] _asked = new bool[2];   // the sides asked to pick as last seen
    private readonly List<BattleSoundFrame> _heard = new();   // the battle's last few frames'
    private int _frameNumber;
    private int? _givenUpBy;                        // the guest who ended the battle
    private readonly HashSet<int> _seen = new();    // the players done with the game over
    private long? _overSince;                       // since the first of them was

    /// <summary>The host's player id: nobody else joins with it.</summary>
    public string HostId { get; init; } = "";

    private readonly string _hostName = "The host";

    /// <summary>The host's name, as the guests see it.</summary>
    public string HostName
    {
        get => _hostName;
        init
        {
            _hostName = value;
            _table = _table with { Players = _table.Players.Select(p => p.Number == MeleeTable.Host ? p with { Name = value } : p).ToArray() };
        }
    }

    /// <summary>The name of a second player at the host's keyboard, or null (<see cref="MeleePlayer.Second"/>).</summary>
    public string? SecondName
    {
        get => _table.Player(MeleeTable.Host)!.Second;
        init => _table = _table with { Players = _table.Players.Select(p => p.Number == MeleeTable.Host ? p with { Second = value } : p).ToArray() };
    }

    /// <summary>The most players in a melee, the host with them.</summary>
    public int MaxPlayers { get; init; } = GameSettings.DefaultMaxPlayers;

    public override int You => MeleeTable.Host;

    public override MeleeTable Table => _table with
    {
        Confirmed = (Setup.State == MeleeSetupState.Confirm && _table.Plays(MeleeTable.Host) ? new[] { MeleeTable.Host } : Array.Empty<int>())
            .Concat(_ready).ToArray(),
    };

    protected override int? PlayerOf(int side) => _turns[side].Player;

    // The table as the setup screen opens: the host on each side a player has.
    private void OpenTable()
    {
        static MeleeSeats Seats(MeleeSide side) => side.IsComputer ? new MeleeSeats(side.Control, Array.Empty<int>())
            : new MeleeSeats(MeleeControl.Standard, new[] { MeleeTable.Host });
        _table = new MeleeTable(new[] { new MeleePlayer(MeleeTable.Host, _hostName) }, Seats(Setup.Setup.Top), Seats(Setup.Setup.Bottom), Array.Empty<int>());
        Setup.MayEdit = place => _table[place].Players.Count == 0 || _table[place].Has(MeleeTable.Host);
        Setup.Controls = HostControl;
        Setup.Held = () => Table.WaitedFor(MeleeTable.Host).Count > 0;
        Setup.Attract = () => _guests.Count == 0;
    }

    // nextControlType, with guests: Human (the host), Standard, Good, Awesome, then the first guest who watches, if one
    // does, and the host again. A side the host changes so is left by whoever had it.
    private MeleeControl? HostControl(MeleePlace place)
    {
        var seats = _table[place];
        var next = seats.SeenBy(MeleeTable.Host) switch
        {
            MeleeControl.Human => new MeleeSeats(MeleeControl.Standard, Array.Empty<int>()),
            MeleeControl.Standard => new MeleeSeats(MeleeControl.Good, Array.Empty<int>()),
            MeleeControl.Good => new MeleeSeats(MeleeControl.Awesome, Array.Empty<int>()),
            MeleeControl.Awesome when _table.Watcher is int guest => seats with { Players = new[] { guest } },
            _ => seats with { Players = new[] { MeleeTable.Host } },
        };
        _table = _table.With(place, next);
        return next.SeenBy(MeleeTable.Host);
    }

    // The setup screen's turn over: the host's changes counted, and the battle the guests alone confirm begun.
    private void FollowSetup()
    {
        if (Setup.Edits.Count > 0)
            Changed(MeleeTable.Host, () => { });
        foreach (var edit in Setup.Edits)
        {
            // The host's own again: a team of theirs loaded, or one changed with no guest beside them.
            if (edit is MeleeEdit.Team || edit is not MeleeEdit.Control && _table[edit.Side].Players.All(p => p == MeleeTable.Host))
                _hostsTeams.Remove(edit.Side);
        }
        if (Setup.Refused)
            Say(NotYours);
        if (Setup.State != MeleeSetupState.Battle && _table.Playing.Any() && !_table.Plays(MeleeTable.Host)
            && Table.WaitedFor(MeleeTable.Host).Count == 0 && !Setup.Setup.Top.Team.IsEmpty && !Setup.Setup.Bottom.Team.IsEmpty)
            Setup.Begin();
    }

    // A change to the setup or the sides: every confirmation is taken back (rule 23).
    private void Changed(int by, Action change)
    {
        bool confirming = Setup.State == MeleeSetupState.Confirm;
        change();
        ++_revision;
        _changedBy = by;
        _ready.Clear();
        foreach (var guest in _guests.Values)
        {
            if (guest.Number != by)
                guest.Others = _revision;
        }
        if (confirming)
        {
            Setup.TakeBack();
            SayChanged(by);
        }
    }

    // The battle begun: its confirmations were for it alone, one still on its way too. The next is confirmed anew.
    private void EndConfirmations()
    {
        _ready.Clear();
        ++_revision;
        foreach (var guest in _guests.Values)
            guest.Others = _revision;
    }

    private void Reseat(int by, MeleeTable table) => Changed(by, () =>
    {
        _table = table;
        foreach (var place in new[] { MeleePlace.Top, MeleePlace.Bottom })
            Setup.Apply(new MeleeEdit.Control(place, table[place].SeenBy(MeleeTable.Host)));
    });

    // Something said to everyone: here, and to the guests with their next state.
    private void Tell(string text)
    {
        _told.Add(new MeleeNotice(++_toldNumber, text));
        if (_told.Count > NoticesSent)
            _told.RemoveAt(0);
        Notify(text);
    }

    // ------------------------------------------------------------ the battle's turns

    private static MeleeTurns[] TurnsOf(MeleeTable table) => new[] { new MeleeTurns(table.Bottom.Players), new MeleeTurns(table.Top.Players) };

    // Each side asked for its next ship is its next player's (question 37).
    private void TakeTurns()
    {
        for (int side = 0; side < _asked.Length; ++side)
        {
            bool asked = Battle!.Picking.Contains(side);
            if (asked && !_asked[side])
            {
                _turns[side].Next();
                Control(side);
            }
            _asked[side] = asked;
        }
    }

    // Who has a side of the battle now: whoever's turn it is, or once its players are all gone the computer at Good (question 40).
    private void Control(int side)
    {
        if (_turns[side].Player is not int player)
        {
            if (!Battle!.Sides[side].Computer)
                Battle.Sides[side].Control = MeleeControl.Good;
            return;
        }
        Battle!.Sides[side].Control = player == MeleeTable.Host ? MeleeControl.Human : MeleeControl.Guest;
        if (GuestOf(player) is { } guest)
            guest.Keys[side].Clear();
    }

    private Guest? GuestOf(int number) => _guests.Values.FirstOrDefault(g => g.Number == number);

    private BattleInput KeysOf(int side) => Battle!.Sides[side].Control switch
    {
        MeleeControl.Human => Input.BattleCurrent(KeySetOf(side)),
        MeleeControl.Guest when _turns[side].Player is int player && GuestOf(player) is { } guest => (BattleInput)guest.Keys[side].Take(_frames),
        _ => BattleInput.None,
    };

    // The last few frames' sounds, for the guests: a frame's message can be lost.
    private void KeepSounds()
    {
        if (Shown?.SoundFrames is { Count: > 0 } sounds)
            _heard.AddRange(sounds);
        if (Shown is { } battle)
            _heard.RemoveAll(s => battle.Camera.Frame - s.Frame >= BattleSoundFrame.RepeatFrames);
    }

    // Whether the game over is over (UQM's wait for the other side too): every player of the sides has pressed a key on
    // it, or one has and the others were waited for long enough; with no guest on a side, the host's own key.
    private bool OverDone(bool pressed)
    {
        var players = _turns.SelectMany(t => t.Players).Distinct().ToArray();
        if (players.All(p => p == MeleeTable.Host))
            return pressed;
        if (pressed)
            _seen.Add(MeleeTable.Host);
        if (pressed || players.Any(_seen.Contains))
            _overSince ??= Now;   // (the host's key too when they only watch)
        return players.All(_seen.Contains) || _overSince is long since && Now - since >= OverWait;
    }

    // ------------------------------------------------------------ the connections

    public int Version { get; set; } = Protocol.Version;

    /// <summary><see cref="HostConnections.Clock"/>.</summary>
    public Func<double> Clock
    {
        get => _connections.Clock;
        set => _connections.Clock = value;
    }

    public void Connected(long peer) => _connections.Await(peer);

    /// <summary>
    /// A guest says hello: into the melee, watching (rule 25), whatever
    /// phase it's in; or refused, for its version, its id or name, a player
    /// already here or a full melee, as a story game's host does. Null for a
    /// packet that isn't a hello.
    /// </summary>
    public Protocol.Welcome? Hello(long peer, byte[] packet)
    {
        if (Protocol.HandshakeVersion(packet) is int version)
        {
            if (InGame(peer))
                return Refusal(JoinResult.AlreadyPresent);
            if (version != Version)
                return _connections.RefuseVersion(peer, version, 0, 0) with { Mode = GameMode.Melee };
            if (_connections.TryReadHello(packet) is { PlayerId: not null, Name: not null } hello)
                return _connections.RefusePlayer(peer, hello.PlayerId, hello.Name, 0, 0) is { } refused
                    ? refused with { Mode = GameMode.Melee } : Join(peer, hello.PlayerId, hello.Name);
        }
        if (!InGame(peer))
            _connections.NotAHello(peer);
        return null;
    }

    private Protocol.Welcome Refusal(JoinResult why) =>
        new(why, "", InputDelayFrames, Protocol.Describe(why, maxPlayers: MaxPlayers), Mode: GameMode.Melee);

    private Protocol.Welcome Join(long peer, string id, string name)
    {
        if (_connections.SilentPeerOf(id, peer) is long dead)
        {   // the player's old connection died without closing: gone now, as in a story game (audit finding F11)
            Log($"{id}: peer {dead} silent, let go for the new connection");
            GuestLeft(dead);
            _connections.Drop(dead);
        }
        JoinResult? no = id == HostId || _connections.Players.ContainsValue(id) ? JoinResult.AlreadyPresent
            : _guests.Count + 1 >= MaxPlayers ? JoinResult.Full : null;
        if (no is { } why)
        {
            Log($"{name} ({id}): refused ({why})");
            return Refusal(why);
        }
        var guest = new Guest(_nextNumber++, id, name) { Others = _revision };
        _guests[peer] = guest;
        _connections.Admit(peer, id);
        var player = new MeleePlayer(guest.Number, name);
        _table = _table with { Players = _table.Players.Append(player).ToArray() };
        Log($"{name} ({id}): in the melee as player {guest.Number}");
        Tell($"{player.Shown} has joined.");
        guest.Notices = _toldNumber;
        return new Protocol.Welcome(JoinResult.Joined, id, InputDelayFrames, Protocol.MeleeWelcome, Mode: GameMode.Melee);
    }

    public bool InGame(long peer) => _guests.ContainsKey(peer);

    /// <summary>
    /// A guest's gone (rule 25): off the sides, any confirmation taken back
    /// if they were on one; and in a battle their side the next of its
    /// players', or with none left the computer's at Good, to its end.
    /// Everyone's told.
    /// </summary>
    public void GuestLeft(long peer)
    {
        _connections.Players.Remove(peer);
        _connections.Forget(peer);
        if (!_guests.Remove(peer, out var guest))
            return;
        int number = guest.Number;
        string words = $"{_table.NameOf(number)} has left.";
        bool played = _table.Plays(number);
        var table = _table with
        {
            Players = _table.Players.Where(p => p.Number != number).ToArray(),
            Top = _table.Top.Without(number),
            Bottom = _table.Bottom.Without(number),
        };
        _ready.Remove(number);
        if (played)
            Reseat(number, table);
        else
            _table = table;
        if (Phase is MeleePhase.ToBattle or MeleePhase.Battle && Battle?.Over != true)
        {
            for (int side = _turns.Length - 1; side >= 0; --side)
            {
                if (!_turns[side].Leave(number))
                    continue;
                if (Battle is not null)
                    Control(side);
                words += $" {(_turns[side].Player is int next ? _table.NameOn(MeleeTable.PlaceOf(side), next) : "The computer")} plays the {(side == MeleeBattle.Top ? "top" : "bottom")} side now.";
            }
        }
        else
            foreach (var turns in _turns)
                turns.Leave(number);
        Log($"{guest.Name} ({guest.Id}): out of the melee");
        Tell(words);
    }

    public void HeldUp(double seconds) => _connections.HeldUp(seconds);

    public IReadOnlyList<long> TakePeersToDrop() => _connections.TakePeersToDrop();

    // ------------------------------------------------------------ what guests ask

    /// <summary>A guest's request (<see cref="MeleeRequest"/>, reliable), checked: done, or passed over, and counted either way.</summary>
    public void GuestRequest(long peer, byte[] data)
    {
        if (!_guests.TryGetValue(peer, out var guest))
            return;
        ++guest.Handled;
        double now = Clock();
        if (now - guest.Second is >= 1 or < 0)
            (guest.Second, guest.InSecond) = (now, 0);
        if (++guest.InSecond > MostRequests)
        {
            PassedOver(guest, "too many at once");
            return;
        }
        try
        {
            var request = MeleeCodec.DecodeRequest(data);
            if (Refused(guest, request) is { } why)
                PassedOver(guest, $"{request.GetType().Name}: {why}");
        }
        catch (InvalidDataException e)
        {
            PassedOver(guest, e.Message);
        }
    }

    private void PassedOver(Guest guest, string why)
    {
        if (++guest.Logged <= MostLogged)
            Log($"{guest.Id}: passed over ({why}){(guest.Logged == MostLogged ? "; no more of theirs is said" : "")}");
    }

    // A guest's request done, or why not.
    private string? Refused(Guest guest, MeleeRequest request)
    {
        int number = guest.Number;
        if (request is MeleeRequest.Edit or MeleeRequest.Sit or MeleeRequest.Stand or MeleeRequest.Confirm or MeleeRequest.Unconfirm
            && Phase != MeleePhase.Setup)
            return "not on the setup screen";
        switch (request)
        {
            case MeleeRequest.Edit(var edit):
                if (edit is MeleeEdit.Control || !_table[edit.Side].Has(number))
                    return "not theirs to change";
                if (edit.Of(Setup.Setup) != Setup.Setup)
                {
                    _hostsTeams.TryAdd(edit.Side, Setup.Setup[edit.Side].Team);
                    Changed(number, () => Setup.Apply(edit));
                }
                return null;
            case MeleeRequest.Sit(var place, var second):
                if (_table[place].Has(number))
                    return "there already";
                Reseat(number, _table.With(place, _table[place].With(number)) with
                {
                    Players = _table.Players.Select(p => p.Number == number ? p with { Second = second } : p).ToArray(),
                });
                return null;
            case MeleeRequest.Stand(var place):
                if (!_table[place].Has(number))
                    return "not on that side";
                Reseat(number, _table.With(place, _table[place].Without(number)));
                return null;
            case MeleeRequest.Confirm(var revision):
                if (!_table.Plays(number))
                    return "on no side";
                if (revision < guest.Others || revision > _revision)
                    return "of another setup";
                if (Setup.Setup.Top.Team.IsEmpty || Setup.Setup.Bottom.Team.IsEmpty)
                    return "a team has no ships";
                _ready.Add(number);
                return null;
            case MeleeRequest.Unconfirm:
                _ready.Remove(number);
                return null;
            case MeleeRequest.Pick(var battle, var side, var pick, var slot):
                if (Phase != MeleePhase.Battle || battle != BattleNumber || _turns[side].Player != number || pick != _turns[side].Picks)
                    return "not their turn";
                return ((IMeleePicks)Battle!).Pick(side, slot) ? null : "no such ship to pick";
            case MeleeRequest.GiveUp(var battle):
                if (!InBattle(number, battle))
                    return "in no such battle";
                if (Battle!.Over)
                    _seen.Add(number);
                else if (_givenUpBy is null && Pick!.State != MeleePickState.Ended)
                {
                    _givenUpBy = number;
                    Tell($"{_table.NameOf(number)} gave up the battle.");
                    Pick.GiveUp();
                    Paused = false;   // it ends in the host's pause too
                }
                return null;
            case MeleeRequest.Seen(var battle):
                if (!InBattle(number, battle) || !Battle!.Over)
                    return "no such game over";
                _seen.Add(number);
                return null;
            default:
                return "unknown";
        }
    }

    // Whether a guest is on a side of the battle on, by its number.
    private bool InBattle(int number, int battle) =>
        Phase == MeleePhase.Battle && battle == BattleNumber && _turns.Any(t => t.Players.Contains(number));

    /// <summary>
    /// A guest's keys (<see cref="MeleeKeys"/>, unreliable), wherever the
    /// melee is: it's alive. Those of a side whose turn is theirs fly its
    /// ship from the frame they're for, the input delay after the last the
    /// guest had, as a story game's (one that comes late, from the next frame),
    /// and move its cursor.
    /// </summary>
    public void GuestKeys(long peer, byte[] data)
    {
        if (!_guests.TryGetValue(peer, out var guest))
            return;
        MeleeKeys keys;
        try
        {
            keys = MeleeCodec.DecodeKeys(data);
        }
        catch (InvalidDataException e)
        {
            PassedOver(guest, e.Message);
            return;
        }
        _connections.Heard(peer);
        if (keys.Number <= guest.KeysNumber)
            return;
        guest.KeysNumber = keys.Number;
        if (Phase != MeleePhase.Battle || keys.Battle != BattleNumber || keys.Has > _frames)
            return;
        guest.Has = (keys.Battle, keys.Has);
        long frame = Math.Max(keys.Has, _frames - InputBuffer.RepeatFrames) + InputDelayFrames;
        for (int side = 0; side < _turns.Length; ++side)
        {
            if (_turns[side].Player != guest.Number)
                continue;
            guest.Keys[side].Submit(frame, (ShipInput)keys[side].Keys);
            if (keys[side].Cursor is var (row, column))
                Pick!.MoveCursor(side, row, column);
        }
    }

    // ------------------------------------------------------------ what guests are sent

    /// <summary>The melee as it stands for each guest it has changed for since they were last sent it (<see cref="MeleeState"/>): to go reliably, in order.</summary>
    public IReadOnlyList<(long Peer, byte[] State)> StateUpdates()
    {
        var updates = new List<(long, byte[])>();
        if (_guests.Count == 0 || Phase == MeleePhase.Closed)
            return updates;
        var table = Table;
        var fighting = Phase == MeleePhase.Setup ? null : new[] { _confirmed!.Bottom.Team, _confirmed.Top.Team };
        var outcome = Results.Count > 0 ? Results[^1].Outcome : MeleePickOutcome.None;
        foreach (var (peer, guest) in _guests)
        {
            byte[] state = MeleeCodec.Encode(new MeleeState(guest.Number, Phase, BattleNumber, outcome, _revision, _changedBy, guest.Handled, table,
                Setup.Setup.Top.Team, Setup.Setup.Bottom.Team, fighting, _told.Where(n => n.Number > guest.Notices).ToArray()));
            if (guest.Sent is { } sent && sent.AsSpan().SequenceEqual(state))
                continue;
            guest.Sent = state;
            updates.Add((peer, state));
        }
        return updates;
    }

    /// <summary>The battle for each guest, each frame it's on (<see cref="MeleeFrame"/>): to go unreliably. One who has its last frame already is sent the rest without it.</summary>
    public IReadOnlyList<(long Peer, byte[] Frame)> FrameUpdates()
    {
        var updates = new List<(long, byte[])>();
        if (_guests.Count == 0 || Phase != MeleePhase.Battle)
            return updates;
        int crosses(int side) => Battle!.Sides[side].Fleet.Where(f => f.CrossedOut).Sum(f => 1 << f.Slot);
        MeleeFrameSide Side(int side) => new(_turns[side].Player, _turns[side].Picks, Battle!.Picking.Contains(side),
            Pick!.CursorOf(side) is var (row, column, _) ? (row, column) : null, crosses(side));
        var frame = new MeleeFrame(++_frameNumber, BattleNumber, _frames, Paused, Battle!.Over, Side(MeleeBattle.Bottom), Side(MeleeBattle.Top),
            Shown is null ? null : Shown with { Sounds = _heard.ToArray() });
        byte[]? whole = null, rest = null;
        foreach (var (peer, guest) in _guests)
            updates.Add((peer, guest.Has == (BattleNumber, _frames) ? rest ??= MeleeCodec.Encode(frame with { Shown = null }) : whole ??= MeleeCodec.Encode(frame)));
        return updates;
    }
}
