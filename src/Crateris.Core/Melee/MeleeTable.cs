// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.Melee;

/// <summary>Someone in a hosted melee, at a computer of their own: a number of their own in it (the host's is <see cref="MeleeTable.Host"/>), and their name.</summary>
/// <param name="Second">
/// The name of a second player at their keyboard (stage 6d item 9), null for <see cref="SecondPlayer"/>: whoever has the
/// top side when both sides are this computer's (<see cref="MeleeTable.NameOn"/>). They have no number of their own.
/// </param>
public sealed record MeleePlayer(int Number, string Name, string? Second = null)
{
    /// <summary>What a second player without a name is called.</summary>
    public const string SecondPlayer = "Player 2";

    /// <summary>The most of a name the screen's lines show.</summary>
    public const int MostShown = 20;

    /// <summary>The name as the screen's lines say it: cut if it's long.</summary>
    public string Shown => Cut(Name);

    /// <summary>The second player's.</summary>
    public string SecondShown => Cut(Second ?? SecondPlayer);

    private static string Cut(string name) => name.Length <= MostShown ? name
        : string.Concat(name.EnumerateRunes().Take(MostShown - 3).Select(r => r.ToString())) + "...";
}

/// <summary>Who has a side: its players in the order they took it, or with none the computer, at a rating.</summary>
/// <param name="Computer">The computer's rating: what the side goes back to once its players have all left it.</param>
/// <param name="Players">Their numbers.</param>
public sealed record MeleeSeats(MeleeControl Computer, IReadOnlyList<int> Players)
{
    public bool Has(int player) => Players.Contains(player);

    /// <summary>The side's control as one player's setup screen shows it: a player's own as theirs, others' as the network's (UQM's "Network Control").</summary>
    public MeleeControl SeenBy(int player) => Players.Count == 0 ? Computer : Has(player) ? MeleeControl.Human : MeleeControl.Guest;

    public MeleeSeats With(int player) => Has(player) ? this : this with { Players = Players.Append(player).ToArray() };

    public MeleeSeats Without(int player) => Has(player) ? this with { Players = Players.Where(p => p != player).ToArray() } : this;
}

/// <summary>
/// The players of a hosted melee and what each does (stage 6d item 8, the
/// stage 6 plan's rules 22 and 23): who is on which side, who watches, and
/// who has confirmed the battle. The host's; each guest has a copy.
/// </summary>
/// <param name="Players">Everyone in it, the host first, then by when they joined.</param>
/// <param name="Confirmed">The numbers of those who have chosen Battle! as the setup stands.</param>
public sealed record MeleeTable(IReadOnlyList<MeleePlayer> Players, MeleeSeats Top, MeleeSeats Bottom, IReadOnlyList<int> Confirmed)
{
    /// <summary>The host's number.</summary>
    public const int Host = 0;

    public MeleeSeats this[MeleePlace place] => place == MeleePlace.Top ? Top : Bottom;

    public MeleeTable With(MeleePlace place, MeleeSeats seats) => place == MeleePlace.Top ? this with { Top = seats } : this with { Bottom = seats };

    /// <summary>A battle side's place on the setup screen.</summary>
    public static MeleePlace PlaceOf(int side) => side == MeleeBattle.Top ? MeleePlace.Top : MeleePlace.Bottom;

    public MeleePlayer? Player(int number) => Players.FirstOrDefault(p => p.Number == number);

    /// <summary>A player's name as the screen's lines say it.</summary>
    public string NameOf(int number) => Player(number)?.Shown ?? "Someone";

    /// <summary>
    /// The name of whoever has a side at a player's computer: the player, but
    /// for the top side with the bottom theirs too, which is the second player's at
    /// their keyboard (rule 22; UQM's players: the first at the bottom, the second at the top).
    /// </summary>
    public string NameOn(MeleePlace place, int number) =>
        place == MeleePlace.Top && Top.Has(number) && Bottom.Has(number) && Player(number) is { } p ? p.SecondShown : NameOf(number);

    /// <summary>Whether a player is on either side; one who isn't watches.</summary>
    public bool Plays(int number) => Top.Has(number) || Bottom.Has(number);

    /// <summary>The players on the sides, each once: Battle! waits for all of them (rule 23).</summary>
    public IEnumerable<int> Playing => Top.Players.Concat(Bottom.Players).Distinct();

    /// <summary>Those of them who haven't confirmed, but for one.</summary>
    public IReadOnlyList<int> WaitedFor(int but) => Playing.Where(p => p != but && !Confirmed.Contains(p)).ToArray();

    /// <summary>The first player to have joined of those who watch, the host left out.</summary>
    public int? Watcher => Players.Where(p => p.Number != Host && !Plays(p.Number)).Select(p => (int?)p.Number).FirstOrDefault();

    /// <summary>Names in a line: "Ann", "Ann and Bob", "Ann, Bob and Cid".</summary>
    public string NamesOf(IReadOnlyList<int> numbers) => Words(numbers.Select(NameOf).ToArray());

    /// <summary>A side's players in a line (<see cref="NameOn"/>).</summary>
    public string NamesOn(MeleePlace place) => Words(this[place].Players.Select(p => NameOn(place, p)).ToArray());

    private static string Words(string[] names) => names.Length switch
    {
        0 => "nobody",
        1 => names[0],
        _ => $"{string.Join(", ", names[..^1])} and {names[^1]}",
    };

    /// <summary>The computer at a rating, in words.</summary>
    public static string ComputerWords(MeleeControl rating) => $"the computer ({rating})";
}

/// <summary>
/// A side's players in a battle (question 37): they take turns ship by ship,
/// in the order they took the side, and one who leaves is followed at once
/// by the next (question 40).
/// </summary>
public sealed class MeleeTurns
{
    private readonly List<int> _players;
    private int _at = -1;

    public MeleeTurns(IEnumerable<int> players) => _players = players.ToList();

    /// <summary>The players still there, in their order.</summary>
    public IReadOnlyList<int> Players => _players;

    /// <summary>How many ships the side has been asked for: which of its picks a pick is for.</summary>
    public int Picks { get; private set; }

    /// <summary>Whose turn it is, to pick and to fly what they picked; null for the computer's.</summary>
    public int? Player => _players.Count == 0 ? null : _players[Math.Max(_at, 0)];

    /// <summary>The side must pick its next ship: the next player's turn.</summary>
    public void Next()
    {
        ++Picks;
        if (_players.Count > 0)
            _at = (_at + 1) % _players.Count;
    }

    /// <summary>A player gone: whether it was their turn, which is the next one's then.</summary>
    public bool Leave(int player)
    {
        int i = _players.IndexOf(player);
        if (i < 0)
            return false;
        bool theirs = i == Math.Max(_at, 0);
        _players.RemoveAt(i);
        if (i < _at)
            --_at;
        else if (_at >= _players.Count)
            _at = _players.Count == 0 ? -1 : 0;
        return theirs;
    }
}
