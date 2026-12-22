// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/supermelee/melee.c Melee,
// LoadMeleeConfig, WriteMeleeConfig; src/uqm/intel.h), Copyright Paul
// Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Content;

namespace Crateris.Core.Melee;

/// <summary>Who has a side of a melee (UQM's PlayerControl): a player here, the computer at one of its ratings, or a guest.</summary>
public enum MeleeControl
{
    /// <summary>HUMAN_CONTROL.</summary>
    Human,
    /// <summary>COMPUTER_CONTROL at STANDARD_RATING.</summary>
    Standard,
    /// <summary>COMPUTER_CONTROL at GOOD_RATING.</summary>
    Good,
    /// <summary>COMPUTER_CONTROL at AWESOME_RATING.</summary>
    Awesome,
    /// <summary>NETWORK_CONTROL: a guest's side.</summary>
    Guest,
}

/// <summary>One side of a melee's setup: who has it, and its team.</summary>
public sealed record MeleeSide(MeleeControl Control, MeleeTeam Team)
{
    /// <summary>A computer has it (PSYTRON_CONTROL).</summary>
    public bool IsComputer => Control is MeleeControl.Standard or MeleeControl.Good or MeleeControl.Awesome;
}

/// <summary>A side by its place on the setup screen, numbered as UQM's setup numbers the teams (pMS->side), not as the battle numbers the players.</summary>
public enum MeleePlace { Top, Bottom }

/// <summary>
/// One change to a melee's setup, as the setup screen makes them (UQM's
/// Melee_LocalChange_*, and its netmelee's messages): what it changes and
/// what to, so it can be sent, checked and done elsewhere.
/// </summary>
public abstract record MeleeEdit(MeleePlace Side)
{
    /// <summary>The setup with the change made (an equal one if it changes nothing).</summary>
    public MeleeSetup Of(MeleeSetup setup) => setup.With(Side, Of(setup[Side]));

    private protected abstract MeleeSide Of(MeleeSide side);

    /// <summary>A slot's ship (<see cref="MeleeShip.None"/>: emptied).</summary>
    public sealed record Ship(MeleePlace Side, int Slot, MeleeShip To) : MeleeEdit(Side)
    {
        private protected override MeleeSide Of(MeleeSide side) => side with { Team = side.Team.With(Slot, To) };
    }

    /// <summary>The team's name.</summary>
    public sealed record Name(MeleePlace Side, string To) : MeleeEdit(Side)
    {
        private protected override MeleeSide Of(MeleeSide side) => side with { Team = side.Team.Named(To) };
    }

    /// <summary>The whole team: one loaded.</summary>
    public sealed record Team(MeleePlace Side, MeleeTeam To) : MeleeEdit(Side)
    {
        private protected override MeleeSide Of(MeleeSide side) => side with { Team = To };
    }

    /// <summary>Who has the side.</summary>
    public sealed record Control(MeleePlace Side, MeleeControl To) : MeleeEdit(Side)
    {
        private protected override MeleeSide Of(MeleeSide side) => side with { Control = To };
    }
}

/// <summary>
/// The setup screen's two sides (MeleeSetup and PlayerControl), by their
/// places on it. UQM numbers them two ways: the teams (setup->teams) from
/// the top, the controls and the battle's players (PlayerControl, playerNr)
/// from the bottom, so the top side is team 0 and player 1. Each client
/// keeps its last setup in its settings (<see cref="Session.ClientSettings.Melee"/>).
/// </summary>
public sealed record MeleeSetup(MeleeSide Top, MeleeSide Bottom)
{
    public MeleeSide this[MeleePlace place] => place == MeleePlace.Top ? Top : Bottom;

    public MeleeSetup With(MeleePlace place, MeleeSide side) => place == MeleePlace.Top ? this with { Top = side } : this with { Bottom = side };

    /// <summary>
    /// The setup with none kept (Melee): the computer at Standard at the
    /// top with the first prebuilt team, a player at the bottom with the second.
    /// </summary>
    public static MeleeSetup Default(GameStrings strings)
    {
        var teams = PrebuiltTeams.All(strings);
        return new MeleeSetup(new MeleeSide(MeleeControl.Standard, teams[0]), new MeleeSide(MeleeControl.Human, teams[1]));
    }

    /// <summary>
    /// The setup as the settings file has it (WriteMeleeConfig's fields, in
    /// words): each side's control, its team's name, and its 14 slots' ships
    /// by their ids in data/ships.json, null for an empty one.
    /// </summary>
    public JsonObject ToJson() => new() { ["top"] = SideToJson(Top), ["bottom"] = SideToJson(Bottom) };

    private static JsonObject SideToJson(MeleeSide side) => new()
    {
        ["control"] = ControlName(side.Control),
        ["name"] = side.Team.Name,
        ["ships"] = new JsonArray(side.Team.Ships.Select(s => s == MeleeShip.None ? null : (JsonNode)JsonValue.Create(s.Id())!).ToArray()),
    };

    private static string ControlName(MeleeControl control) => control.ToString().ToLowerInvariant();

    /// <summary>
    /// The setup the settings file has (LoadMeleeConfig): a guest's side
    /// comes back as a player's, a ship that isn't one as an empty slot,
    /// said in <paramref name="warnings"/>, and a name is cut at
    /// <see cref="MeleeTeam.MaxNameBytes"/>. An <see cref="ArgumentException"/>
    /// says what's wrong with one that isn't a setup.
    /// </summary>
    public static MeleeSetup FromJson(JsonNode? node, ICollection<string>? warnings = null)
    {
        if (node is not JsonObject o)
            throw new ArgumentException("melee is an object of the two sides");
        return new MeleeSetup(SideFromJson(o, "top", warnings), SideFromJson(o, "bottom", warnings));
    }

    private static MeleeSide SideFromJson(JsonObject setup, string side, ICollection<string>? warnings)
    {
        if (setup[side] is not JsonObject o)
            throw new ArgumentException($"melee.{side} is an object of a side's control, name and ships");
        string? control = Text(o["control"]);
        if (Enum.GetValues<MeleeControl>().Where(c => ControlName(c) == control).Select(c => (MeleeControl?)c).FirstOrDefault() is not MeleeControl who)
            throw new ArgumentException($"melee.{side}.control is one of {string.Join(", ", Enum.GetValues<MeleeControl>().Select(ControlName))}");
        if (Text(o["name"]) is not { } name)
            throw new ArgumentException($"melee.{side}.name is a string");
        if (o["ships"] is not JsonArray { Count: MeleeTeam.Slots } ships)
            throw new ArgumentException($"melee.{side}.ships is a list of {MeleeTeam.Slots} ships");
        var team = MeleeTeam.Empty.Named(name);
        for (int i = 0; i < MeleeTeam.Slots; ++i)
        {
            if (ships[i] is not { } item)
                continue;
            if (Text(item) is { } id && MeleeShips.Of(id) is MeleeShip ship)
                team = team.With(i, ship);
            else
                warnings?.Add($"melee.{side}.ships has no ship {Shown(item)}: the slot is empty");
        }
        return new MeleeSide(who == MeleeControl.Guest ? MeleeControl.Human : who, team);
    }

    private static string Shown(JsonNode item)
    {
        try
        {
            return item.ToJsonString();
        }
        catch (InvalidOperationException)
        {
            return "that is text";   // as in Text
        }
    }

    private static string? Text(JsonNode? node)
    {
        try
        {
            return node is JsonValue v && v.TryGetValue(out string? text) ? text : null;
        }
        catch (InvalidOperationException)
        {
            return null;   // half a surrogate pair, escaped
        }
    }
}
