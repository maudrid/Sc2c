// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/meleesetup.c, .h),
// Copyright the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Combat;
using Crateris.Core.World;

namespace Crateris.Core.Melee;

/// <summary>
/// A Super Melee team (MeleeTeam): <see cref="Slots"/> slots, each a ship
/// or empty, and a name of at most <see cref="MaxNameBytes"/> bytes.
/// Immutable; compared by value.
///
/// UQM's text is UTF-8 and its limit counts bytes, as its other names' do.
/// A name set here is cut on a whole character; one read from a file is cut
/// where UQM cuts it, which can split one, and needn't be UTF-8 at all, so
/// the name's bytes are kept as the file has them, to be written back the
/// same, and <see cref="Name"/> is what UQM shows of them.
/// </summary>
public sealed class MeleeTeam : IEquatable<MeleeTeam>
{
    /// <summary>MELEE_FLEET_SIZE: 2 rows of 7.</summary>
    public const int Slots = 14;

    /// <summary>MAX_TEAM_CHARS: a name's longest, in bytes.</summary>
    public const int MaxNameBytes = 30;

    /// <summary>A team's name in a file: MAX_TEAM_CHARS, its NUL, and the 24 bytes UQM has spare.</summary>
    private const int NameField = MaxNameBytes + 1 + 24;

    /// <summary>MeleeTeam_serialSize: a team file's bytes, the slots' and the name's.</summary>
    public const int FileSize = Slots + NameField;

    /// <summary>MeleeTeam_init: no ships and no name.</summary>
    public static readonly MeleeTeam Empty = new(Enumerable.Repeat(MeleeShip.None, Slots).ToArray(), Array.Empty<byte>());

    private readonly MeleeShip[] _ships;
    private readonly byte[] _name;   // at most MaxNameBytes, no NUL

    private MeleeTeam(MeleeShip[] ships, byte[] name)
    {
        _ships = ships;
        _name = name;
        Name = Shown(name);
    }

    /// <summary>A team of <paramref name="ships"/> from the first slot on, the rest empty.</summary>
    public static MeleeTeam Of(string name, params MeleeShip[] ships)
    {
        if (ships.Length > Slots)
            throw new ArgumentException($"{ships.Length} ships, more than the {Slots} slots", nameof(ships));
        var team = Empty.Named(name);
        for (int i = 0; i < ships.Length; ++i)
            team = team.With(i, ships[i]);
        return team;
    }

    /// <summary>The slots' ships, the first row's 7 then the second's.</summary>
    public IReadOnlyList<MeleeShip> Ships => _ships;

    public MeleeShip this[int slot] => _ships[slot];

    /// <summary>The name, as UQM shows it: up to the first bytes that aren't UTF-8 (getCharFromString's 0 ends a text drawn; it takes surrogates and codes past U+10FFFF, which end it here).</summary>
    public string Name { get; }

    /// <summary>The name's bytes, as a file has them (without the NUL).</summary>
    public ReadOnlySpan<byte> NameBytes => _name;

    /// <summary>Whether every slot is empty: UQM saves no such team and starts no battle with one (its value 0).</summary>
    public bool IsEmpty => _ships.All(s => s == MeleeShip.None);

    /// <summary>MeleeTeam_getValue: the ships' costs together.</summary>
    public int Value(ShipDescriptions ships) => _ships.Sum(s => s.Cost(ships));

    /// <summary>The team with a slot's ship changed (<see cref="MeleeShip.None"/> empties it).</summary>
    public MeleeTeam With(int slot, MeleeShip ship)
    {
        if (slot is < 0 or >= Slots)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"a slot is 0 to {Slots - 1}");
        if (!MeleeShips.IsValid(ship))
            throw new ArgumentOutOfRangeException(nameof(ship), ship, "not a ship");
        var ships = (MeleeShip[])_ships.Clone();
        ships[slot] = ship;
        return new MeleeTeam(ships, _name);
    }

    /// <summary>The team with another name: as much of it as fits in <see cref="MaxNameBytes"/> bytes, on a whole character, up to any NUL.</summary>
    public MeleeTeam Named(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int nul = name.IndexOf('\0');
        return new MeleeTeam(_ships, Encoding.UTF8.GetBytes(SaveSummary.FitName(nul < 0 ? name : name[..nul], MaxNameBytes)));
    }

    private static string Shown(ReadOnlySpan<byte> name)
    {
        var text = new StringBuilder(name.Length);
        while (Rune.DecodeFromUtf8(name, out var rune, out int used) == System.Buffers.OperationStatus.Done)
        {
            text.Append(rune.ToString());
            name = name[used..];
        }
        return text.ToString();
    }

    /// <summary>
    /// MeleeTeam_deserialize: the team in a team file's bytes, or null if
    /// there are fewer than <see cref="FileSize"/> (any after them aren't
    /// read). A slot with a number no ship has is empty, said in
    /// <paramref name="warnings"/>; the name is cut at its NUL, or at
    /// <see cref="MaxNameBytes"/>.
    /// </summary>
    public static MeleeTeam? Read(ReadOnlySpan<byte> data, ICollection<string>? warnings = null)
    {
        if (data.Length < FileSize)
            return null;
        var ships = new MeleeShip[Slots];
        for (int i = 0; i < Slots; ++i)
        {
            ships[i] = (MeleeShip)data[i];
            if (MeleeShips.IsValid(ships[i]))
                continue;
            warnings?.Add($"slot {i + 1} has no ship's number ({data[i]}): empty");
            ships[i] = MeleeShip.None;
        }
        var name = data.Slice(Slots, MaxNameBytes);
        int nul = name.IndexOf((byte)0);
        return new MeleeTeam(ships, (nul < 0 ? name : name[..nul]).ToArray());
    }

    /// <summary>MeleeTeam_serialize: the team as a team file has it, <see cref="FileSize"/> bytes, the name's field filled with zeros.</summary>
    public byte[] ToFile()
    {
        var data = new byte[FileSize];
        for (int i = 0; i < Slots; ++i)
            data[i] = (byte)_ships[i];
        _name.CopyTo(data, Slots);
        return data;
    }

    public bool Equals(MeleeTeam? other) =>
        other is not null && _ships.AsSpan().SequenceEqual(other._ships) && _name.AsSpan().SequenceEqual(other._name);

    public override bool Equals(object? obj) => obj is MeleeTeam t && Equals(t);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var ship in _ships)
            hash.Add(ship);
        hash.AddBytes(_name);
        return hash.ToHashCode();
    }

    /// <summary>The name and the ships as words, for the log and the report.</summary>
    public override string ToString() =>
        $"\"{Name}\" ({(IsEmpty ? "no ships" : string.Join(", ", _ships.Where(s => s != MeleeShip.None)))})";
}
