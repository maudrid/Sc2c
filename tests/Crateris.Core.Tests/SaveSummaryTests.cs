// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using System.Text.Json.Nodes;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// A save's summary (stage 6a item 1): PrepareSummary's fields from the
/// host's ship as the save has it (save.c:435-495), at the save's head, read
/// alone without the world; and the game's id kept through saves and loads.
/// </summary>
[Trait("Topic", "world")]
public class SaveSummaryTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly DateTime Noon = new(2026, 12, 12, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Lazy<Names> Names = new(() => TestContent.With(Content.Names.Load));

    private static StarMap Map => SystemGroupTests.Systems.Value.Map;

    private static SaveSummary Summary(GameWorld world, string name = "")
    {
        string json = HostSave.ToJson(world, null, name, Noon);
        return HostSave.ReadSummary(new MemoryStream(Encoding.UTF8.GetBytes(json)))!;
    }

    private static int Star(string special) => Map.Stars.Single(s => s.Special == special).Number;

    private static string PlanetName(SaveSummary s) => s.PlanetName(Names.Value, Map);

    [ContentFact]
    public void InHyperspaceTheSummaryIsTheHostsShipAsSaved()
    {
        var world = SystemGroupTests.NewWorld();
        Assert.Equal(JoinResult.Joined, world.Join("g", "Guest"));
        var host = world.Host.Ship;
        host.Hold.Restore(new HoldState(31, 2, new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, 9, ResourceUnits: 1234, Credits: 567));
        host.Flight.Fuel = 4321;
        world.Rename("h", "Starling", "Kat");
        var s = Summary(world, "First flight");
        Assert.Equal(world.GameId, s.GameId);
        Assert.Equal("First flight", s.Name);
        Assert.Equal(Noon, s.SavedAt);
        Assert.Equal(new[] { "Host", "Guest" }, s.Players);
        Assert.Equal(SaveActivity.Hyperspace, s.Activity);
        Assert.Equal((null, null, null), (s.Star, s.Planet, s.Moon));
        Assert.Equal((host.Flight.LogX, host.Flight.LogY), (s.LogX, s.LogY));
        Assert.Equal(("Starling", "Kat"), (s.ShipName, s.CaptainName));
        Assert.Equal((31, 4321u, 1234u, 2, 9, 567u), (s.Crew, s.Fuel, s.ResourceUnits, s.Landers, s.BioData, s.Credits));
        Assert.Equal(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }, s.ElementAmounts);
        Assert.Equal(36, s.ElementMass);
        Assert.Equal(host.Modules.Save(), s.Modules);
        Assert.Equal((world.Clock.Year, world.Clock.Month, world.Clock.Day), (s.Year, s.Month, s.Day));
        Assert.Equal("", PlanetName(s));
        // A flagship never renamed keeps UQM's names, drawn from the strings (null here).
        var fresh = Summary(SystemGroupTests.NewWorld());
        Assert.Equal((null, null), (fresh.ShipName, fresh.CaptainName));
    }

    [ContentFact]
    public void InQuasiSpaceTheActivityIsQuasiSpace()
    {
        var world = SystemGroupTests.NewWorld();
        world.PutInQuasiSpace("h", 6134, 5860);
        var s = Summary(world);
        Assert.Equal(SaveActivity.QuasiSpace, s.Activity);
        Assert.Equal((world.Host.Ship.Flight.LogX, world.Host.Ship.Flight.LogY), (s.LogX, s.LogY));
        Assert.Equal("", PlanetName(s));
    }

    [ContentFact]
    public void InASystemTheSummaryNamesThePlanetOrMoonAsGetPlanetOrMoonName()
    {
        var world = SystemGroupTests.NewWorld();
        int sol = Star("SOL_DEFINED");
        // The outer view: interplanetary, no world (UQM leaves its last inner system's name, never drawn).
        world.PutInSystem("h", sol);
        var outer = Summary(world);
        Assert.Equal((SaveActivity.Interplanetary, sol, (int?)null, (int?)null), (outer.Activity, outer.Star, outer.Planet, outer.Moon));
        Assert.Equal((world.Host.Ship.Flight.LogX, world.Host.Ship.Flight.LogY), (outer.LogX, outer.LogY));   // the star's place
        Assert.Equal("", PlanetName(outer));
        // Jupiter's inner system: interplanetary, the planet's name.
        world.PutInOrbit("h", sol, 4);
        world.Host.Ship.Ip!.ReturnFromOrbit();
        var inner = Summary(world);
        Assert.Equal((SaveActivity.Interplanetary, sol, (int?)4, (int?)null), (inner.Activity, inner.Star, inner.Planet, inner.Moon));
        Assert.Equal("Jupiter", PlanetName(inner));
        // In orbit: IN_PLANET_ORBIT, the planet's or the moon's own name.
        world.PutInOrbit("h", sol, 4);
        var jupiter = Summary(world);
        Assert.Equal((SaveActivity.PlanetOrbit, (int?)4, (int?)null), (jupiter.Activity, jupiter.Planet, jupiter.Moon));
        Assert.Equal("Jupiter", PlanetName(jupiter));
        world.PutInOrbit("h", sol, 4, 0);
        var io = Summary(world);
        Assert.Equal((SaveActivity.PlanetOrbit, (int?)4, (int?)0), (io.Activity, io.Planet, io.Moon));
        Assert.Equal("Io", PlanetName(io));
        // An unnamed moon elsewhere: its planet's name and "-B" for the second moon.
        (int star, int planet) = Map.Stars.Where(s => s.Special is null).SelectMany(s =>
                Enumerable.Range(0, world.Systems![s.Number].Planets.Count).Select(p => (Star: s.Number, Planet: p)))
            .First(x => world.Systems![x.Star].Moons(x.Planet).Length >= 2);
        world.PutInOrbit("h", star, planet, 1);
        var moon = Summary(world);
        Assert.Equal((SaveActivity.PlanetOrbit, star, (int?)planet, (int?)1), (moon.Activity, moon.Star, moon.Planet, moon.Moon));
        string planetName = Names.Value.PlanetName(Map.Stars[star], planet);
        Assert.StartsWith("Planet", planetName);
        Assert.Equal(planetName + "-B", PlanetName(moon));
    }

    [ContentFact]
    public void DockedAtTheStarbaseItsStarbaseAndDuringTheOpeningInterplanetary()
    {
        var session = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Map), "h", "Host",
            SystemGroupTests.Systems.Value, TestContent.Shapes);
        session.World.TalkLibrary = UrquanMeetingTests.Library.Value;
        session.World.DialogueLocks = DialogueLocks.Load(DataDir);
        Assert.Contains("docked", session.StartDocked());
        var docked = Read(session.SaveJson("At the starbase", Noon)!);
        Assert.Equal((SaveActivity.Starbase, Star("SOL_DEFINED"), (int?)2), (docked.Activity, docked.Star, docked.Planet));
        Assert.Equal(Noon, docked.SavedAt);
        Assert.Equal("At the starbase", docked.Name);

        // The opening's visit: a save is of the game without it (row 46), the ship in flight by the starbase.
        var opening = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, Map), "h", "Host",
            SystemGroupTests.Systems.Value, TestContent.Shapes);
        opening.World.TalkLibrary = UrquanMeetingTests.Library.Value;
        opening.StartVisit();
        Assert.NotNull(opening.World.Visit);
        var visit = Read(opening.SaveJson()!);
        Assert.Equal((SaveActivity.Interplanetary, (int?)2), (visit.Activity, visit.Planet));
        Assert.Equal("Earth", PlanetName(visit));
        Assert.Equal("", visit.Name);
    }

    [ContentFact]
    public void TheEncounterScreenAndItsBattleAreWhereTheShipWaitsAndTheFinaleIsTheSaMatra()
    {
        var world = LastBattleTests.AtTheSaMatra(civilWar: false);
        int samatra = LastBattleTests.SaMatra(world);
        var before = Summary(world);
        Assert.Equal((SaveActivity.Interplanetary, samatra), (before.Activity, before.Star));
        // The six's encounter screen at the Sa-Matra: the ship waits by the world, LOBYTE (CurrentActivity) still
        // IN_INTERPLANETARY (START_ENCOUNTER is its high byte); its battle, as joined, the same.
        if (world.Host.Ship.Ip is { } ip)
            ip.EscapeCounter = 0;
        world.PutInOrbit("h", samatra, 4, 0);
        var m = world.MeetingOf("h")!;
        Assert.Equal(MeetingStep.Encounter, m.Step);
        var screen = Summary(world);
        Assert.Equal(samatra, screen.Star);
        Assert.Contains(screen.Activity, new[] { SaveActivity.Interplanetary, SaveActivity.PlanetOrbit });
        var saved = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes).Host.Ship;
        Assert.Equal(saved.Ip!.Orbit is null ? SaveActivity.Interplanetary : SaveActivity.PlanetOrbit, screen.Activity);
        Assert.True(world.EncounterChoice("h", EncounterAction.Attack));
        Assert.NotNull(world.Host.Ship.Battle);
        var battle = Summary(world);
        Assert.Equal((screen.Activity, screen.Star, screen.Planet), (battle.Activity, battle.Star, battle.Planet));
        // The six destroyed: IN_LAST_BATTLE (gensam.c:216), "Sa-Matra" its name.
        if (m.Battle!.FighterOf("h")?.Pick is { } menu)
        {
            while (menu.Column != PickShipMenu.FlagshipColumn)
                world.PickShipKey("h", menu.Column < PickShipMenu.FlagshipColumn ? MenuKey.Right : MenuKey.Left);
            world.PickShipKey("h", MenuKey.Select);
        }
        WorldTalkTests.WinTheBattle(world, m);
        Assert.NotNull(world.LastBattle);
        var finale = Summary(world);
        Assert.Equal((SaveActivity.LastBattle, samatra), (finale.Activity, finale.Star));
        Assert.Equal("Sa-Matra", PlanetName(finale));
    }

    [ContentFact]
    public void TheDevicesAreInInventoryDevicesOrderSixteenAtMost()
    {
        var world = SystemGroupTests.NewWorld();
        var story = world.Story!;
        // The shared ones (the spawner, the Lunar base) by the story; the rest held, given in no order.
        story.Set("PORTAL_SPAWNER_ON_SHIP", 1);
        story.Set("MOONBASE_ON_SHIP", 1);
        var held = new[] { 26, 25, 24, 22, 21, 20, 19, 18, 17, 13, 12, 11, 7, 6, 5, 4, 3, 2, 1 };
        world.Host.Ship.Hold.Restore(world.Host.Ship.Hold.Save() with { Devices = held });
        var s = Summary(world);
        // globdata.h's order (the data plates and the destruct code never listed), cut at MAX_EXCLUSIVE_DEVICES.
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 17, 18, 19, 20, 21 }, s.Devices);
        // Fewer: all of them, in order; a guest's aren't the host's.
        Assert.Equal(JoinResult.Joined, world.Join("g", "Guest"));
        world.Find("g")!.Ship.Hold.Restore(world.Find("g")!.Ship.Hold.Save() with { Devices = new[] { 9 } });
        world.Host.Ship.Hold.Restore(world.Host.Ship.Hold.Save() with { Devices = new[] { 25, 3 } });
        Assert.Equal(new[] { 0, 3, 25, 27 }, Summary(world).Devices);
    }

    [ContentFact]
    public void TheFlagsPackTheLanderAndTheBombAsPrepareSummary()
    {
        var world = SystemGroupTests.NewWorld();
        var hold = world.Host.Ship.Hold;
        hold.Restore(hold.Save() with { Upgrades = LanderUpgrades.QuakeShield | LanderUpgrades.LavaShield | LanderUpgrades.Cargo });
        Assert.Equal(0b0010_1010, Summary(world).Flags);
        hold.Restore(hold.Save() with { Upgrades = LanderUpgrades.All });
        Assert.Equal(0x7F, Summary(world).Flags);
        // AFTER_BOMB_INSTALLED once CHMMR_BOMB_STATE is 2 or more.
        foreach (var (state, bit) in new[] { (1, 0), (2, SaveSummary.AfterBombInstalled), (3, SaveSummary.AfterBombInstalled) })
        {
            world.Story!.Set("CHMMR_BOMB_STATE", state);
            Assert.Equal(0x7F | bit, Summary(world).Flags);
        }
        hold.Restore(hold.Save() with { Upgrades = LanderUpgrades.None });
        Assert.Equal(0x80, Summary(world).Flags);
    }

    [ContentFact]
    public void TheEscortsAreTheHostsFleetInItsOrder()
    {
        var world = SystemGroupTests.NewWorld();
        Assert.Empty(Summary(world).Fleet);
        var rules = world.Story!.Rules;
        uint draws = 0;
        Func<uint> random = () => draws++;   // a captain's name each, none twice
        world.Fleet.Add(rules, "SPATHI_SHIP", 2, random);
        world.Fleet.Add(rules, "ARILOU_SHIP", 1, random);
        world.Fleet.Add(rules, "ORZ_SHIP", 1, random);
        Assert.Equal(new[] { "SPATHI_SHIP", "SPATHI_SHIP", "ARILOU_SHIP", "ORZ_SHIP" }, Summary(world).Fleet);
        // In the order of their slots (built_ship_q's): a ship gone leaves its slot free, the next one made fills it.
        world.Fleet.Remove("SPATHI_SHIP");
        world.Fleet.Add(rules, "ORZ_SHIP", 1, random);
        Assert.Equal(new[] { "ORZ_SHIP", "ARILOU_SHIP", "ORZ_SHIP" }, Summary(world).Fleet);
    }

    [ContentFact]
    public void TheCreditsAreTheHostShipsOwnAndTheDateTheClocks()
    {
        var world = SystemGroupTests.NewWorld();
        Assert.Equal(JoinResult.Joined, world.Join("g", "Guest"));
        world.Host.Ship.Hold.Credits = 4321;
        world.Find("g")!.Ship.Hold.Credits = 99;
        var s = Summary(world);
        Assert.Equal(4321u, s.Credits);
        Assert.Equal((2155, 2, 17), (s.Year, s.Month, s.Day));   // a new game's date
        (world.Clock.Year, world.Clock.Month, world.Clock.Day) = (2157, 11, 30);
        var later = Summary(world);
        Assert.Equal((2157, 11, 30), (later.Year, later.Month, later.Day));
    }

    [ContentFact]
    public void TheGameIdIsKeptThroughSavesAndLoadsAndANewGamesDiffers()
    {
        var world = SystemGroupTests.NewWorld();
        Assert.True(SaveSummary.IsGameId(world.GameId));
        var other = SystemGroupTests.NewWorld();
        Assert.NotEqual(world.GameId, other.GameId);
        var loaded = HostSave.FromJson(HostSave.ToJson(world), world.Systems!, TestContent.Shapes);
        Assert.Equal(world.GameId, loaded.GameId);
        var again = HostSave.FromJson(HostSave.ToJson(loaded), world.Systems!, TestContent.Shapes);
        Assert.Equal(world.GameId, again.GameId);
        Assert.Equal(world.GameId, Summary(again).GameId);
    }

    // --- the summary read alone (these need no content)

    private static string ContentFreeSave(string name = "")
    {
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir), "h", "Host");
        world.Join("g", "Guest");
        return HostSave.ToJson(world, null, name, Noon);
    }

    private static SaveSummary? Read(string text) => HostSave.ReadSummary(new MemoryStream(Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void TheSummaryIsTheSavesSecondFieldAfterTheVersion()
    {
        var node = JsonNode.Parse(ContentFreeSave())!.AsObject();
        Assert.Equal(new[] { "version", "summary", "settings" }, node.Select(p => p.Key).Take(3));
    }

    [Fact]
    public void TheSummaryIsReadWithoutTheWorldAfterIt()
    {
        string json = ContentFreeSave("Cut");
        var whole = Read(json)!;
        Assert.Equal("Cut", whole.Name);
        Assert.Equal(new[] { "Host", "Guest" }, whole.Players);
        // The world after the summary is garbage: the summary still reads, the save doesn't load.
        int settings = json.IndexOf("\"settings\"", StringComparison.Ordinal);
        string garbage = json[..settings] + "\u0001 not a world {{{";
        Assert.Equal(whole.GameId, Read(garbage)?.GameId);
        Assert.Throws<InvalidDataException>(() => HostSave.FromJson(garbage));
        // Nor is the world read: a stream that never ends after the summary still gives it.
        var endless = new EndlessAfter(Encoding.UTF8.GetBytes(json[..settings]), chunk: 7);
        Assert.Equal(whole.GameId, HostSave.ReadSummary(endless)?.GameId);
        Assert.True(endless.Position < 64 * 1024, $"read {endless.Position} bytes");
    }

    [Fact]
    public void ASummaryLongerThanTheFirstReadIsReadWhole()
    {
        var node = JsonNode.Parse(ContentFreeSave())!;
        var players = new JsonArray();
        for (int i = 0; i < 400; ++i)
            players.Add(new string('x', 100) + i);
        node["summary"]!["players"] = players;
        var s = Read(node.ToJsonString());
        Assert.Equal(400, s?.Players.Count);
        Assert.Equal(400, HostSave.ReadSummary(new EndlessAfter(Encoding.UTF8.GetBytes(node.ToJsonString()), chunk: 1000))?.Players.Count);
    }

    [Fact]
    public void ASummaryThatNeverEndsIsNoneOnceItPassesTheCap()
    {
        // An edited file whose summary never closes: the reading gives up at 1 MiB, not reading on without end.
        var endless = new EndlessAfter(Encoding.UTF8.GetBytes("{\"version\":21,\"summary\":{\"players\":[\""), chunk: 64 * 1024);
        Assert.Null(HostSave.ReadSummary(endless));
        Assert.Equal(1024 * 1024, endless.Position);   // 16 KiB doubled to 1 MiB, then given up: never past it
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("{\"version\":21}")]
    [InlineData("{\"version\":\"21\",\"summary\":{}}")]
    [InlineData("{\"summary\":{},\"version\":21}")]
    [InlineData("{\"version\":21,\"summary\":{}}")]
    [InlineData("{\"version\":21,\"summary\":[]}")]
    [InlineData("\u0000\u0001\u0002")]
    public void AnEmptyOrDamagedFileHasNoSummary(string text) => Assert.Null(Read(text));

    [Fact]
    public void ACutOrOtherVersionOrUnsoundSummaryIsNone()
    {
        string json = ContentFreeSave();
        int summaryEnd = json.IndexOf("\"settings\"", StringComparison.Ordinal);
        foreach (int cut in new[] { 1, 10, summaryEnd / 2, summaryEnd - 10 })
            Assert.Null(Read(json[..cut]));
        Assert.NotNull(Read(json[..summaryEnd]));   // cut after the summary: still whole
        foreach (int version in new[] { 20, 22 })
        {
            var node = JsonNode.Parse(json)!;
            node["version"] = version;
            Assert.Null(Read(node.ToJsonString()));
        }
        foreach (var (field, value) in new (string, JsonNode?)[]
                 {
                     ("game_id", "../x"), ("game_id", ""), ("game_id", null), ("name", new string('n', 64)), ("players", null),
                     ("activity", "elsewhere"), ("month", 13), ("day", 0), ("element_amounts", new JsonArray(1, 2)),
                     ("devices", new JsonArray(Enumerable.Range(0, 17).Select(i => (JsonNode?)i).ToArray())), ("crew", "many"),
                 })
        {
            var node = JsonNode.Parse(json)!;
            node["summary"]![field] = value;
            Assert.Null(Read(node.ToJsonString()));
            Assert.Throws<InvalidDataException>(() => HostSave.FromJson(node.ToJsonString()));
        }
        var none = JsonNode.Parse(json)!.AsObject();
        none.Remove("summary");
        Assert.Null(Read(none.ToJsonString()));
        Assert.Contains("no summary", Assert.Throws<InvalidDataException>(() => HostSave.FromJson(none.ToJsonString())).Message);
        // A byte-order mark first is read past.
        Assert.NotNull(Read("﻿" + json));
    }

    [Fact]
    public void AFileThatIsntThereOrCantBeReadHasNoSummary()
    {
        string dir = Path.Combine(Path.GetTempPath(), "crateris-summary-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            Assert.Null(HostSave.ReadSummary(Path.Combine(dir, "missing.json")));
            Assert.Null(HostSave.ReadSummary(dir));   // a folder
            string path = Path.Combine(dir, "save.json");
            File.WriteAllText(path, ContentFreeSave("On disk"));
            Assert.Equal("On disk", HostSave.ReadSummary(path)?.Name);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void TheNameIsCutToSixtyThreeBytesOnWholeCharacters()
    {
        Assert.Equal(new string('a', 63), SaveSummary.FitName(new string('a', 70)));
        Assert.Equal(new string('a', 61) + "é", SaveSummary.FitName(new string('a', 61) + "é"));   // é is two bytes: 63 fits
        Assert.Equal(new string('a', 61) + "é", SaveSummary.FitName(new string('a', 61) + "éé"));
        Assert.Equal(new string('a', 62), SaveSummary.FitName(new string('a', 62) + "é"));
        Assert.Equal(new string('a', 62), Read(ContentFreeSave(new string('a', 62) + "é"))?.Name);
    }

    /// <summary>A stream of some bytes, then 'x' for ever, read at most <c>chunk</c> bytes a time.</summary>
    private sealed class EndlessAfter(byte[] start, int chunk) : Stream
    {
        private long _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => _position;
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            int n = Math.Min(count, chunk);
            for (int i = 0; i < n; ++i, ++_position)
                buffer[offset + i] = _position < start.Length ? start[_position] : (byte)'x';
            return n;
        }

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
