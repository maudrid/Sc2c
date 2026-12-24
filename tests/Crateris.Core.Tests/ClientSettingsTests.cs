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

namespace Crateris.Core.Tests;

/// <summary>
/// The client's settings (stage 6a item 7): the file's round trip, a
/// partial file, a bad file's defaults and what it says, the bad file kept
/// beside on the first save, and the key mapping (the flight and battle
/// controls' keys to the ship's input, rebinding and clearing them).
/// </summary>
[Trait("Topic", "world")]
public sealed class ClientSettingsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "crateris-settings-" + Guid.NewGuid().ToString("N"));

    public ClientSettingsTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    // The keys a keyboard knows, for these tests (Godot's names, case aside).
    private static readonly string[] Known = { "Up", "Down", "Left", "Right", "Enter", "Space", "Ctrl", "Shift", "Escape", "W", "A", "S", "D", "V", "B", "Kp 8", "Kp 0", "F10", "T" };

    private static bool KnownKey(string name) => Known.Contains(name, StringComparer.OrdinalIgnoreCase);

    // ------------------------------------------------------------ the file

    [Fact]
    public void TheDefaultsAreThePortsAsBeforeSetup()
    {
        var s = new ClientSettings();
        Assert.Equal((false, 100, false, (string?)null, (string?)null, Protocol.DefaultPort, true, "", (int?)null),
            (s.Fullscreen, s.WindowScale, s.ShowFps, s.Name, s.PlayerId, s.Port, s.Upnp, s.JoinAddress, s.JoinPort));
        // The sound's (stage 6c item 9): uqm.c's, positional sound off (question 33), the 3DO music and speech on.
        Assert.Equal((100, 100, 100, false, true, true, true, true),
            (s.MusicVolume, s.EffectsVolume, s.SpeechVolume, s.PositionalSound, s.Music3do, s.Speech, s.SoundOn, s.MusicOn));
        Assert.Equal(new[] { "Up" }, s.Keys[FlightControl.Thrust]);
        Assert.Equal(new[] { "Down" }, s.Keys[FlightControl.Down]);   // uqm.key's, for Super Melee's picks (stage 6d item 5)
        Assert.Equal(new[] { "Left" }, s.Keys[FlightControl.Left]);
        Assert.Equal(new[] { "Right" }, s.Keys[FlightControl.Right]);
        Assert.Equal(new[] { "Enter", "Space", "Ctrl" }, s.Keys[FlightControl.Weapon]);
        Assert.Equal(new[] { "Shift" }, s.Keys[FlightControl.Special]);
        Assert.Equal(new[] { "Escape" }, s.Keys[FlightControl.Escape]);
    }

    [Fact]
    public void ANewGameHasSoundAndMusicOnAndNothingElseChanged()
    {
        var left = new ClientSettings { SoundOn = false, MusicOn = false, EffectsVolume = 35, Port = 24700 };
        Assert.Equal(left with { SoundOn = true, MusicOn = true }, left.ForNewGame());
        Assert.True((left with { MusicOn = true }).ForNewGame().SoundOn);
        Assert.True((left with { SoundOn = true }).ForNewGame().MusicOn);
        var on = new ClientSettings { EffectsVolume = 35 };
        Assert.Same(on, on.ForNewGame());
    }

    [Fact]
    public void EverySettingMakesTheRoundTripThroughTheFile()
    {
        var keys = FlightKeys.Defaults.With(FlightControl.Thrust, 0, "W").With(FlightControl.Weapon, 1, "Kp 0")
            .Without(FlightControl.Escape, 0);
        var s = new ClientSettings
        {
            Fullscreen = true, WindowScale = 175, ShowFps = true, Name = "Zoë \"Z\" Ann", PlayerId = "abc-123", Port = 30000,
            Upnp = false, JoinAddress = "[::1]:4000", JoinPort = 4000, Keys = keys,
            MusicVolume = 85, EffectsVolume = 0, SpeechVolume = 43, PositionalSound = true, Music3do = false, Speech = false,
            SoundOn = false, MusicOn = false,
            SecondName = "Eve", SecondKeys = FlightKeys.SecondDefaults.With(FlightControl.Weapon, 1, "Up").Without(FlightControl.Down, 0),
        };
        var back = ClientSettings.Parse(s.ToJson(), KnownKey);
        Assert.Equal(s, back);
        Assert.Equal(new[] { "Enter", "Kp 0", "Ctrl" }, back.Keys[FlightControl.Weapon]);
        Assert.Empty(back.Keys[FlightControl.Escape]);
        Assert.Equal(("Eve", "V/Up", 0), (back.SecondName, string.Join("/", back.SecondKeys[FlightControl.Weapon]), back.SecondKeys[FlightControl.Down].Count));
        // The defaults too, and a file written and read back.
        Assert.Equal(new ClientSettings(), ClientSettings.Parse(new ClientSettings().ToJson(), KnownKey));
        string path = Path.Combine(_dir, "settings.json");
        var file = ClientSettingsFile.Load(path, KnownKey);
        Assert.True(file.Save(s, DateTime.Now, out string? error), error);
        Assert.Equal(s, ClientSettingsFile.Load(path, KnownKey).Settings);
    }

    [Fact]
    public void AFieldLeftOutHasItsDefaultAndAFieldThatIsntOneIsIgnored()
    {
        var s = ClientSettings.Parse("{ \"port\": 25000, \"colour\": \"blue\", \"keys\": { \"special\": [\"B\"] } }", KnownKey);
        Assert.Equal(new ClientSettings { Port = 25000, Keys = FlightKeys.Defaults.With(FlightControl.Special, 0, "B") }, s);
        Assert.Equal(new[] { "Up" }, s.Keys[FlightControl.Thrust]);   // a control the file doesn't name keeps its keys
        Assert.Equal(new ClientSettings(), ClientSettings.Parse("{}", KnownKey));
        Assert.Equal(new ClientSettings(), ClientSettings.Parse("{ \"name\": null, \"id\": null, \"join_port\": null }", KnownKey));
        // A key's name kept as the file writes it.
        Assert.Equal(new[] { "w" }, ClientSettings.Parse("{ \"keys\": { \"thrust\": [\"w\"] } }", KnownKey).Keys[FlightControl.Thrust]);
    }

    [Fact]
    public void AFileFromBeforeTheSoundPageKeepsItsSettingsWithTheSoundsDefaults()
    {
        // Each of the sound's fields read by its own name, the others' defaults kept.
        const string old = "{ \"fullscreen\": true, \"id\": \"me\", \"port\": 25000, \"upnp\": false";
        var before = new ClientSettings { Fullscreen = true, PlayerId = "me", Port = 25000, Upnp = false };
        Assert.Equal(before, ClientSettings.Parse(old + " }", KnownKey));
        foreach (var (field, with) in new (string, ClientSettings)[]
                 {
                     ("\"music_volume\": 0", before with { MusicVolume = 0 }), ("\"effects_volume\": 55", before with { EffectsVolume = 55 }),
                     ("\"speech_volume\": 7", before with { SpeechVolume = 7 }), ("\"positional_sound\": true", before with { PositionalSound = true }),
                     ("\"music_3do\": false", before with { Music3do = false }), ("\"speech\": false", before with { Speech = false }),
                     ("\"sound_on\": false", before with { SoundOn = false }), ("\"music_on\": false", before with { MusicOn = false }),
                 })
            Assert.Equal(with, ClientSettings.Parse($"{old}, {field} }}", KnownKey));
    }

    [Fact]
    public void AnEmptyNameIsNoNameTheSystems()
    {
        // Review round 1: an empty name (or spaces) is the system's, as Setup shows it, not an empty player name.
        Assert.Null(ClientSettings.Parse("{ \"name\": \"\" }", KnownKey).Name);
        Assert.Null(ClientSettings.Parse("{ \"name\": \"   \" }", KnownKey).Name);
        Assert.Equal("Ann", ClientSettings.Parse("{ \"name\": \"Ann\" }", KnownKey).Name);
    }

    [Fact]
    public void AKeyTheFileCantTakeIsLeftOutSaidAndTheRestKept()
    {
        // Review round 1: a key unknown, the game's own or another control's is left out, not the whole file (the player id kept).
        var warnings = new List<string>();
        var s = ClientSettings.Parse("{ \"id\": \"me\", \"port\": 25000, \"keys\": { \"thrust\": [\"Kp8\", \"W\", \"F10\"], "
                                     + "\"left\": [\"w\", \"A\", \"a\"], \"special\": [\"Enter\"] } }", KnownKey, warnings);
        Assert.Equal(("me", 25000), (s.PlayerId, s.Port));
        Assert.Equal(new[] { "W" }, s.Keys[FlightControl.Thrust]);
        Assert.Equal(new[] { "A" }, s.Keys[FlightControl.Left]);   // W was thrust's
        // A control the file doesn't name keeps its defaults but for a key the file gave another (Enter, special's here).
        Assert.Equal(new[] { "Space", "Ctrl" }, s.Keys[FlightControl.Weapon]);
        Assert.Equal(new[] { "Enter" }, s.Keys[FlightControl.Special]);
        Assert.Equal(new[] { "Right" }, s.Keys[FlightControl.Right]);
        Assert.Equal(new[]
        {
            "keys.thrust's \"Kp8\" isn't a key: left out",
            "keys.thrust's \"F10\" is the game's own key: left out",
            "keys.left's \"w\" is another control's: left out",
            "keys.left's \"a\" is there twice: left out",   // review round 2: the control's own first
        }, warnings);
        // As the file reads it: not bad, the warnings kept to say, nothing written.
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"id\": \"me\", \"keys\": { \"thrust\": [\"t\", \"Hyperdrive\"] } }");
        var file = ClientSettingsFile.Load(path, KnownKey);
        Assert.False(file.Bad);
        Assert.Equal("me", file.Settings.PlayerId);
        Assert.Empty(file.Settings.Keys[FlightControl.Thrust]);
        Assert.Equal(new[] { "keys.thrust's \"t\" is the game's own key: left out", "keys.thrust's \"Hyperdrive\" isn't a key: left out" }, file.Warnings);
        Assert.False(file.Written);
        Assert.Equal(new[] { "Up" }, ClientSettings.Parse("{}", KnownKey).Keys[FlightControl.Thrust]);
    }

    [Theory]
    [InlineData("not json", "isn't JSON")]
    [InlineData("[1, 2]", "isn't a JSON object")]
    [InlineData("{ \"fullscreen\": \"yes\" }", "fullscreen is true or false")]
    [InlineData("{ \"window_scale\": 130 }", "window_scale is one of 100, 125, 150, 175, 200, not 130")]
    [InlineData("{ \"window_scale\": 1.5 }", "window_scale is a whole number")]
    [InlineData("{ \"show_fps\": 1 }", "show_fps is true or false")]
    [InlineData("{ \"port\": 0 }", "port is a port, 1 to 65535, not 0")]
    [InlineData("{ \"port\": 70000 }", "port is a port, 1 to 65535, not 70000")]
    [InlineData("{ \"port\": \"24642\" }", "port is a whole number")]
    [InlineData("{ \"join_port\": -1 }", "join_port is a port")]
    [InlineData("{ \"upnp\": null }", "upnp is true or false")]
    [InlineData("{ \"music_volume\": 101 }", "music_volume is a volume, 0 to 100, not 101")]
    [InlineData("{ \"effects_volume\": -5 }", "effects_volume is a volume, 0 to 100, not -5")]
    [InlineData("{ \"speech_volume\": \"loud\" }", "speech_volume is a whole number")]
    [InlineData("{ \"music_volume\": 0.5 }", "music_volume is a whole number")]
    [InlineData("{ \"positional_sound\": 1 }", "positional_sound is true or false")]
    [InlineData("{ \"music_3do\": \"yes\" }", "music_3do is true or false")]
    [InlineData("{ \"speech\": null }", "speech is true or false")]
    [InlineData("{ \"sound_on\": 0 }", "sound_on is true or false")]
    [InlineData("{ \"music_on\": \"off\" }", "music_on is true or false")]
    [InlineData("{ \"id\": \"\" }", "id: A player id has 1 to 64 characters, not 0.")]
    [InlineData("{ \"id\": 5 }", "id is a string or null")]
    [InlineData("{ \"name\": \"a\\u0007b\" }", "name: A player id or name has a control character.")]
    [InlineData("{ \"join_address\": [] }", "join_address is a string or null")]
    [InlineData("{ \"keys\": [] }", "keys is an object of the controls' keys")]
    [InlineData("{ \"keys\": { \"jump\": [\"Up\"] } }", "keys has no control \"jump\"")]
    [InlineData("{ \"keys\": { \"thrust\": \"Up\" } }", "keys.thrust is a list of up to 3 key names")]
    [InlineData("{ \"keys\": { \"thrust\": [\"Up\", \"W\", \"Kp 8\", \"S\"] } }", "keys.thrust is a list of up to 3 key names")]
    [InlineData("{ \"keys\": { \"thrust\": [7] } }", "keys.thrust is a list of key names")]
    [InlineData("{ \"second_name\": 5 }", "second_name is a string or null")]
    [InlineData("{ \"second_name\": \"a\\u0007b\" }", "second_name: A player id or name has a control character.")]
    [InlineData("{ \"second_keys\": 5 }", "second_keys is an object of the controls' keys")]
    [InlineData("{ \"second_keys\": { \"jump\": [\"Up\"] } }", "second_keys has no control \"jump\"")]
    [InlineData("{ \"second_keys\": { \"thrust\": \"Up\" } }", "second_keys.thrust is a list of up to 3 key names")]
    [InlineData("{ \"second_keys\": { \"thrust\": [7] } }", "second_keys.thrust is a list of key names")]
    public void AFileThatIsntSettingsSaysWhy(string text, string said)
    {
        var e = Assert.Throws<ArgumentException>(() => ClientSettings.Parse(text, KnownKey));
        Assert.Contains(said, e.Message);
    }

    // ------------------------------------------------------------ the second player's (stage 6d item 9)

    /// <summary>
    /// UQM's own second set of keys (uqm.key's "2.": WASD), by its names: the port's defaults for a second player,
    /// all but one of which are none of the first's.
    /// </summary>
    [ContentFact]
    public void TheSecondPlayersDefaultsAreUqmsSecondSet()
    {
        using var package = System.IO.Compression.ZipFile.OpenRead(TestContent.Package);
        using var reader = new StreamReader(package.GetEntry("uqm.key")!.Open());
        var uqm = reader.ReadToEnd().Split('\n').Select(l => l.Trim().Split(" = STRING:key ")).Where(l => l.Length == 2 && l[0].StartsWith("2.", StringComparison.Ordinal))
            .ToDictionary(l => l[0], l => l[1]);
        Assert.Equal(7, uqm.Count);
        Assert.Equal(new[] { "up", "down", "left", "right", "weapon", "special", "escape" }.Select(k => uqm[$"2.{k}.1"]),
            FlightKeys.Controls.Select(c => Assert.Single(new ClientSettings().SecondKeys[c])), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheSecondPlayersKeysAreTheirOwnAndMayBeTheFirstsToo()
    {
        var d = new ClientSettings();
        Assert.Null(d.SecondName);
        Assert.Equal("thrust W, down S, left A, right D, weapon V, special B, escape Escape", d.SecondKeys.ToString());
        // Read as the first's are, a control left out having its own default but for a key given away; the first's as they were.
        var warnings = new List<string>();
        var s = ClientSettings.Parse("{ \"second_name\": \" \", \"second_keys\": { \"thrust\": [\"Up\"], \"special\": [\"v\", \"T\", \"up\"], \"escape\": [\"Hyperdrive\", \"Escape\"] } }", KnownKey, warnings);
        Assert.Equal("thrust Up, down S, left A, right D, weapon -, special v, escape Escape", s.SecondKeys.ToString());
        Assert.Equal(new ClientSettings { SecondKeys = s.SecondKeys }, s);
        Assert.Equal(new[]
        {
            "second_keys.special's \"T\" is the game's own key: left out", "second_keys.special's \"up\" is another control's: left out",
            "second_keys.escape's \"Hyperdrive\" isn't a key: left out",
        }, warnings);
        Assert.NotEqual(s, d);
        Assert.NotEqual(d with { SecondName = "Eve" }, d);
        // And the first's alone change the first's.
        Assert.Equal(d with { Keys = FlightKeys.Defaults.With(FlightControl.Thrust, 0, "W") }, ClientSettings.Parse("{ \"keys\": { \"thrust\": [\"W\"] } }", KnownKey, warnings));
    }

    [Fact]
    public void AKeyIsTheBattleKeysOfEachPlayerWhoHasIt()
    {
        static BattleInput Of(FlightKeys keys, string pressed) => keys.BattleKeysOf(name => string.Equals(name, pressed, StringComparison.OrdinalIgnoreCase));
        foreach (var (key, first, second) in new[]
                 {
                     ("Up", BattleInput.Thrust, BattleInput.None), ("Down", BattleInput.Down, BattleInput.None),
                     ("Left", BattleInput.Left, BattleInput.None), ("Right", BattleInput.Right, BattleInput.None),
                     ("Enter", BattleInput.Weapon, BattleInput.None), ("Space", BattleInput.Weapon, BattleInput.None),
                     ("Ctrl", BattleInput.Weapon, BattleInput.None), ("Shift", BattleInput.Special, BattleInput.None),
                     ("W", BattleInput.None, BattleInput.Thrust), ("S", BattleInput.None, BattleInput.Down),
                     ("A", BattleInput.None, BattleInput.Left), ("D", BattleInput.None, BattleInput.Right),
                     ("V", BattleInput.None, BattleInput.Weapon), ("B", BattleInput.None, BattleInput.Special),
                     ("Escape", BattleInput.Escape, BattleInput.Escape), ("Q", BattleInput.None, BattleInput.None),
                 })
            Assert.Equal((first, second), (Of(FlightKeys.Defaults, key), Of(FlightKeys.SecondDefaults, key)));
        // The name another way (a key can be found by more than one), and a key bound to both.
        Assert.Equal(BattleInput.Weapon, FlightKeys.Defaults.BattleKeysOf(name => name is "Enter" or "Ctrl"));
        var shared = FlightKeys.SecondDefaults.With(FlightControl.Left, 1, "Up");
        Assert.Equal((BattleInput.Thrust, BattleInput.Left), (Of(FlightKeys.Defaults, "Up"), Of(shared, "Up")));
    }

    [Fact]
    public void AMissingFileGivesTheDefaultsSayingNothing()
    {
        var file = ClientSettingsFile.Load(Path.Combine(_dir, "none.json"), KnownKey);
        Assert.Equal((new ClientSettings(), (string?)null, false, false), (file.Settings, file.Problem, file.Existed, file.Bad));
    }

    [Fact]
    public void ABadFileLeavesTheDefaultsAndSaysSoAndItsFirstSaveKeepsItBeside()
    {
        string path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, "{ \"port\": 99999, \"name\": \"Kept\" }");
        var file = ClientSettingsFile.Load(path, KnownKey);
        Assert.True(file.Bad && file.Existed && file.StillBad && !file.Written);
        Assert.Equal(new ClientSettings(), file.Settings);   // the defaults, not the file's good fields
        Assert.Equal($"The settings in {path} aren't settings (port is a port, 1 to 65535, not 99999): the defaults are used.", file.Problem);
        Assert.Equal("{ \"port\": 99999, \"name\": \"Kept\" }", File.ReadAllText(path));   // read, not written over
        // The first save keeps the bad file beside, stamped; the next writes over the new one alone.
        var now = new DateTime(2026, 12, 13, 10, 20, 30);
        Assert.True(file.Save(new ClientSettings { Port = 30000 }, now, out string? error), error);
        string kept = $"{path}.20261213-102030.bad";
        Assert.Equal(kept, file.KeptAs);
        Assert.True(file.Bad && file.Written && !file.StillBad);   // written over: no longer the bad file read
        Assert.Equal("{ \"port\": 99999, \"name\": \"Kept\" }", File.ReadAllText(kept));
        Assert.Equal(new ClientSettings { Port = 30000 }, ClientSettingsFile.Load(path, KnownKey).Settings);
        Assert.True(file.Save(new ClientSettings { Port = 30001 }, now.AddSeconds(5), out error), error);
        Assert.Equal(new[] { kept }, Directory.GetFiles(_dir, "*.bad"));
        Assert.Equal(30001, file.Settings.Port);
        // A good file's save keeps nothing beside.
        string good = Path.Combine(_dir, "good.json");
        var goodFile = ClientSettingsFile.Load(good, KnownKey);
        Assert.True(goodFile.Save(new ClientSettings { ShowFps = true }, now, out error), error);
        Assert.Null(goodFile.KeptAs);
        Assert.Single(Directory.GetFiles(_dir, "*.bad"));
    }

    [Fact]
    public void AFileThatCantBeReadIsBadToo()
    {
        // A folder where the file should be: there, but not readable as a file.
        string path = Path.Combine(_dir, "folder.json");
        Directory.CreateDirectory(path);
        var file = ClientSettingsFile.Load(path, KnownKey);
        Assert.True(file.Bad);
        Assert.Equal(new ClientSettings(), file.Settings);
        Assert.Contains("couldn't be read", file.Problem);
    }

    [Fact]
    public void ASaveThatFailsSaysWhyAndKeepsTheSettingsAsTheyWere()
    {
        string blocked = Path.Combine(_dir, "file");
        File.WriteAllText(blocked, "x");
        var file = ClientSettingsFile.Load(Path.Combine(blocked, "settings.json"), KnownKey);   // its folder is a file
        Assert.False(file.Save(new ClientSettings { Port = 30000 }, DateTime.Now, out string? error));
        Assert.NotNull(error);
        Assert.Equal(new ClientSettings(), file.Settings);
    }

    // ------------------------------------------------------------ the key mapping

    private static ShipInput Read(FlightKeys keys, bool onSurface, bool inBattle, params string[] held) =>
        keys.Read(k => held.Contains(k, StringComparer.OrdinalIgnoreCase), onSurface, inBattle);

    [Fact]
    public void TheDefaultKeysGiveTheShipsInputAsBefore()
    {
        var d = FlightKeys.Defaults;
        foreach (var (surface, battle) in new[] { (false, false), (true, false), (false, true) })
        {
            Assert.Equal(ShipInput.Thrust, Read(d, surface, battle, "Up"));
            Assert.Equal(ShipInput.Left | ShipInput.Right, Read(d, surface, battle, "Left", "Right"));
            Assert.Equal(ShipInput.None, Read(d, surface, battle, "Down", "W", "Kp 8"));   // the picks' alone (Down), or no control's
        }
        // In flight the weapon's keys are the action key; Shift and Escape nothing.
        foreach (var key in new[] { "Enter", "Space", "Ctrl" })
            Assert.Equal(ShipInput.Action, Read(d, false, false, key));
        Assert.Equal(ShipInput.None, Read(d, false, false, "Shift", "Escape"));
        // On a planet's surface: the weapon fires, Escape takes off, Shift nothing.
        foreach (var key in new[] { "Enter", "Space", "Ctrl" })
            Assert.Equal(ShipInput.Fire, Read(d, true, false, key));
        Assert.Equal(ShipInput.TakeOff, Read(d, true, false, "Escape"));
        Assert.Equal(ShipInput.None, Read(d, true, false, "Shift"));
        // In a battle: fire, the special, the retreat.
        Assert.Equal(ShipInput.Fire | ShipInput.Special | ShipInput.TakeOff | ShipInput.Thrust,
            Read(d, false, true, "Ctrl", "Shift", "Escape", "Up"));
    }

    [Fact]
    public void AFileFromBeforeThePicksDownKeyHasItsDefaultUnlessThePlayerGaveThatKeyAway()
    {
        // Stage 6d item 5: a file written before "down" was a control names the six others.
        string Older(string special) => "{ \"keys\": { \"thrust\": [\"W\"], \"left\": [\"A\"], \"right\": [\"D\"], \"weapon\": [\"Space\"], "
            + $"\"special\": [\"{special}\"], \"escape\": [\"Escape\"] }} }}";
        var warnings = new List<string>();
        var s = ClientSettings.Parse(Older("Shift"), KnownKey, warnings);
        Assert.Equal(new[] { "Down" }, s.Keys[FlightControl.Down]);
        Assert.Equal(new[] { "W" }, s.Keys[FlightControl.Thrust]);
        // The player's own binding stays theirs, "down" then without a key, nothing said: nothing in the file is wrong.
        s = ClientSettings.Parse(Older("down"), KnownKey, warnings);
        Assert.Equal(new[] { "down" }, s.Keys[FlightControl.Special]);
        Assert.Empty(s.Keys[FlightControl.Down]);
        Assert.Empty(warnings);
        // Written back, it says so: no key taken from the special at the next start.
        Assert.Equal(s, ClientSettings.Parse(s.ToJson(), KnownKey, warnings));
        Assert.Contains("\"down\": []", s.ToJson());
        // A file that gives "down" a key of its own.
        Assert.Equal(new[] { "S" }, ClientSettings.Parse("{ \"keys\": { \"down\": [\"S\"] } }", KnownKey).Keys[FlightControl.Down]);
    }

    [Fact]
    public void EachControlHasItsBattleKeyAndTheControlsAreInTheirOwnOrder()
    {
        Assert.Equal(new[]
        {
            BattleInput.Thrust, BattleInput.Down, BattleInput.Left, BattleInput.Right, BattleInput.Weapon, BattleInput.Special, BattleInput.Escape,
        }, FlightKeys.Controls.Select(FlightKeys.BattleKeyOf));
        // The view keeps the keys in the list's order and finds them by the control's number.
        Assert.Equal(Enum.GetValues<FlightControl>(), FlightKeys.Controls);
    }

    [Fact]
    public void ReboundKeysDriveTheShipAndTheOldOnesDont()
    {
        var keys = FlightKeys.Defaults.With(FlightControl.Thrust, 0, "W").With(FlightControl.Left, 0, "A")
            .With(FlightControl.Right, 1, "D").With(FlightControl.Weapon, 0, "V").With(FlightControl.Special, 0, "B");
        Assert.Equal(ShipInput.Thrust | ShipInput.Left | ShipInput.Right, Read(keys, false, false, "w", "a", "d"));
        Assert.Equal(ShipInput.Right, Read(keys, false, false, "Right"));   // Right's first key kept, D its second
        Assert.Equal(ShipInput.None, Read(keys, false, false, "Up", "Left"));
        Assert.Equal(ShipInput.Fire | ShipInput.Special, Read(keys, false, true, "V", "B"));
        Assert.Equal(ShipInput.None, Read(keys, false, true, "Shift"));
        Assert.Equal(ShipInput.Fire, Read(keys, false, true, "Space"));   // the weapon's other keys kept
        // A control with no keys does nothing.
        Assert.Equal(ShipInput.None, Read(FlightKeys.Defaults.Without(FlightControl.Thrust, 0), false, false, "Up"));
    }

    [Fact]
    public void BindingAKeyPutsItInTheSlotAndTakesItFromAnyOtherControl()
    {
        var d = FlightKeys.Defaults;
        // A slot past the control's keys adds the key after them; a slot it has replaces that key.
        Assert.Equal(new[] { "Up", "Kp 8" }, d.With(FlightControl.Thrust, 2, "Kp 8")[FlightControl.Thrust]);
        Assert.Equal(new[] { "Enter", "V", "Ctrl" }, d.With(FlightControl.Weapon, 1, "V")[FlightControl.Weapon]);
        // Space bound to the special leaves the weapon (its later keys moving up), case aside.
        var moved = d.With(FlightControl.Special, 1, "space");
        Assert.Equal(new[] { "Shift", "space" }, moved[FlightControl.Special]);
        Assert.Equal(new[] { "Enter", "Ctrl" }, moved[FlightControl.Weapon]);
        Assert.Equal(FlightControl.Special, moved.ControlOf("SPACE"));
        // Within a control: Ctrl moved from the weapon's third slot to its first.
        Assert.Equal(new[] { "Ctrl", "Space" }, d.With(FlightControl.Weapon, 0, "Ctrl")[FlightControl.Weapon]);
        // The same key in its own slot changes nothing.
        Assert.Equal(d, d.With(FlightControl.Thrust, 0, "Up"));
        // The port's own keys are refused, and slots past the three.
        foreach (var key in FlightKeys.Reserved.Append("f10").Append("pause"))
            Assert.Throws<ArgumentException>(() => d.With(FlightControl.Thrust, 0, key));
        Assert.Throws<ArgumentOutOfRangeException>(() => d.With(FlightControl.Thrust, FlightKeys.Slots, "W"));
        Assert.Throws<ArgumentException>(() => d.With(FlightControl.Thrust, 0, " "));
    }

    [Fact]
    public void ClearingASlotMovesTheKeysAfterItUp()
    {
        var d = FlightKeys.Defaults;
        Assert.Equal(new[] { "Enter", "Ctrl" }, d.Without(FlightControl.Weapon, 1)[FlightControl.Weapon]);
        Assert.Equal((string?)null, d.Without(FlightControl.Weapon, 1).At(FlightControl.Weapon, 2));
        Assert.Same(d, d.Without(FlightControl.Thrust, 2));   // an empty slot: nothing
        Assert.Empty(d.Without(FlightControl.Thrust, 0)[FlightControl.Thrust]);
        // The keys compare by value, case aside.
        Assert.Equal(d, ClientSettings.Parse("{ \"keys\": { \"thrust\": [\"UP\"] } }", KnownKey).Keys);
        Assert.NotEqual(d, d.Without(FlightControl.Thrust, 0));
        Assert.Equal("thrust Up, down Down, left Left, right Right, weapon Enter/Space/Ctrl, special Shift, escape -",
            d.Without(FlightControl.Escape, 0).ToString());
    }
}
