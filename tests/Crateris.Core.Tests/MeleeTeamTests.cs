// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Session;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee's teams and their files (stage 6d item 1), against UQM's own
/// Melee () run over folders of the recorder's (tests/golden/melee-teams.json,
/// tools/extract/golden/melee.c): the ships and their costs, the prebuilt
/// teams, the team files listed, read and written byte for byte, and the
/// last setup, kept in the client's settings where UQM has melee.cfg.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeTeamTests : IDisposable
{
    private static readonly JsonElement Recorded = Golden.Load("melee-teams");
    private static readonly ShipDescriptions Ships = ShipDescriptions.Load(Path.Combine(AppContext.BaseDirectory, "data"));

    // The game strings with the recorder's stand-ins for the first five prebuilt teams' names (the real ones are content).
    private static readonly GameStrings Strings = StandIns();

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "crateris-melee-" + Guid.NewGuid().ToString("N"));

    public MeleeTeamTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private static GameStrings StandIns()
    {
        var names = Recorded.GetProperty("stand_ins").EnumerateArray().Select(n => Encoding.UTF8.GetString(Bytes(n))).ToArray();
        var text = new StringBuilder();
        for (int i = 0; i < GameStrings.Count; ++i)
            text.Append($"#(S{i})\n{(i - GameStrings.MeleeBase - 4 is >= 0 and < 5 and var n ? names[n] : $"string {i}")}\n");
        return new GameStrings(StringTable.Parse(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static byte[] Bytes(JsonElement hex) => Convert.FromHexString(hex.GetString()!);

    private static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes).ToLowerInvariant();

    /// <summary>A team as the recording has one: [name in hex, [14 ships], value].</summary>
    private static string Words(MeleeTeam team) =>
        $"[\"{Hex(team.NameBytes)}\",[{string.Join(",", team.Ships.Select(s => (int)s))}],{team.Value(Ships)}]";

    // UQM's PlayerControl bytes (intel.h): the kind's bits and the rating's.
    private static readonly (int Byte, MeleeControl Control)[] Controls =
    {
        (0x11, MeleeControl.Human), (0x16, MeleeControl.Standard), (0x26, MeleeControl.Good), (0x46, MeleeControl.Awesome), (0x18, MeleeControl.Guest),
    };

    private static MeleeControl ControlOf(int b) => Controls.Single(c => c.Byte == b).Control;

    private static int ByteOf(MeleeControl control) => Controls.Single(c => c.Control == control).Byte;

    /// <summary>A setup as the recording has one: PlayerControl[0] is the bottom side's, team 0 the top's.</summary>
    private static string Words(MeleeSetup s) =>
        $"[{ByteOf(s.Bottom.Control)},{ByteOf(s.Top.Control)},{Words(s.Top.Team)},{Words(s.Bottom.Team)}]";

    // ------------------------------------------------------------ the ships and the prebuilt teams

    [Fact]
    public void TheShipsAreUqmsInItsOrderWithTheirCosts()
    {
        var recorded = Recorded.GetProperty("ships").EnumerateArray().Select(s => (s[0].GetString()!, s[1].GetInt32())).ToArray();
        Assert.Equal(MeleeShips.Count, recorded.Length);
        Assert.Equal(recorded, MeleeShips.All.Select(s => (Ships[s.Id()].Species!, s.Cost(Ships))));
        foreach (var ship in MeleeShips.All)
        {
            Assert.Equal(ship, MeleeShips.Of(ship.Id()));
            Assert.True(MeleeShips.IsValid(ship));
        }
        Assert.Equal(0, MeleeShip.None.Cost(Ships));
        Assert.Throws<ArgumentOutOfRangeException>(() => MeleeShip.None.Id());
        // Not in Super Melee: the flagship, the Sa-Matra, the probe.
        foreach (string id in new[] { ShipDescriptions.Flagship, "lastbat", "probe", "", "Androsyn" })
            Assert.Null(MeleeShips.Of(id));
        Assert.False(MeleeShips.IsValid((MeleeShip)25));
        Assert.False(MeleeShips.IsValid((MeleeShip)254));   // MELEE_UNSET
        Assert.True(MeleeShips.IsValid(MeleeShip.None));
    }

    [Fact]
    public void ThePrebuiltTeamsAreUqms()
    {
        var recorded = Recorded.GetProperty("prebuilt").EnumerateArray().ToArray();
        var teams = PrebuiltTeams.All(Strings);
        Assert.Equal(PrebuiltTeams.Count, teams.Count);
        Assert.Equal(PrebuiltTeams.Count, recorded.Length);
        for (int i = 0; i < teams.Count; ++i)
        {
            string name = i < 5 ? Recorded.GetProperty("stand_ins")[i].GetString()! : recorded[i][0].GetString()!;
            Assert.Equal($"[\"{name}\",{recorded[i][1].GetRawText()},{recorded[i][2].GetRawText()}]", Words(teams[i]));
        }
        Assert.Equal("Little Dudes with Attitudes", teams[9].Name);
    }

    [ContentFact]
    public void TheFirstFivePrebuiltTeamsHaveTheContentsNames()
    {
        TestContent.With(p =>
        {
            var teams = PrebuiltTeams.All(GameStrings.Load(p));
            for (int i = 0; i < 5; ++i)
                Assert.Equal(Recorded.GetProperty("prebuilt")[i][0].GetProperty("sha256").GetString(),
                    Convert.ToHexString(SHA256.HashData(teams[i].NameBytes)).ToLowerInvariant());
        });
    }

    // ------------------------------------------------------------ UQM's runs

    public static IEnumerable<object[]> Cases() => Recorded.GetProperty("cases").EnumerateArray().Select(c => new object[] { c.GetProperty("name").GetString()! });

    /// <summary>
    /// Each of the recorder's folders: the setup as it opens, Load's list,
    /// each team taken, edited and saved, the files left (byte for byte) and
    /// the setup kept at the end. UQM's melee.cfg goes through the port's
    /// settings file.
    /// </summary>
    [Theory]
    [MemberData(nameof(Cases))]
    public void EachRunGoesAsUqms(string name)
    {
        var c = Recorded.GetProperty("cases").EnumerateArray().Single(x => x.GetProperty("name").GetString() == name);
        foreach (var file in c.GetProperty("files").EnumerateObject())
        {
            string path = Path.Combine(_dir, FileName(file.Name));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllBytes(path, Bytes(file.Value));
        }
        var before = Contents();
        var files = new TeamFiles(_dir);

        var setup = Opened(c.GetProperty("config"));
        Assert.Equal(c.GetProperty("opened").GetRawText(), Words(setup));
        Assert.Equal(c.GetProperty("list").EnumerateArray().Select(e => (FileName(e[0].GetString()!), e[1].GetRawText())),
            files.List().Select(f => (f.FileName, Words(f.Team))));

        foreach (var step in c.GetProperty("steps").EnumerateArray())
        {
            var (result, after) = Step(setup, files, step[0].GetString()!);
            Assert.Equal((step[0].GetString(), step[1].GetInt32(), step[2].GetRawText()), (step[0].GetString(), result, Words(after)));
            setup = after;
        }

        var left = before.ToDictionary(f => f.Key, f => f.Value);
        foreach (var file in c.GetProperty("files_after").EnumerateObject())
            left[FileName(file.Name)] = file.Value.GetString()!;
        Assert.Equal(left.OrderBy(f => f.Key, StringComparer.Ordinal), Contents().OrderBy(f => f.Key, StringComparer.Ordinal));
        // WriteMeleeConfig's bytes, from the setup as it stands. (UQM keeps what follows a name's NUL in melee.cfg's own
        // teams, and in a team file saved from one of those. The port has no melee.cfg to keep it in.)
        const int side = 1 + MeleeTeam.FileSize;
        var config = Bytes(c.GetProperty("config_after"));
        if (name == "invalid ships and long names")
            foreach (int at in new[] { 1, side + 1 })
                config.AsSpan(at + MeleeTeam.Slots + MeleeTeam.MaxNameBytes, MeleeTeam.FileSize - MeleeTeam.Slots - MeleeTeam.MaxNameBytes).Clear();
        Assert.Equal(Hex(config), Hex(new[] { (byte)ByteOf(setup.Bottom.Control) }.Concat(setup.Top.Team.ToFile())
            .Append((byte)ByteOf(setup.Top.Control)).Concat(setup.Bottom.Team.ToFile()).ToArray()));
    }

    // A file's name from the recording: bytes that aren't UTF-8 are U+FFFD here, as the port saves such a name (TeamFiles.FileNameOf).
    private static string FileName(string hex) => Encoding.UTF8.GetString(Convert.FromHexString(hex));

    private Dictionary<string, string> Contents() =>
        Directory.GetFiles(_dir).ToDictionary(f => Path.GetFileName(f), f => Hex(File.ReadAllBytes(f)));

    // The setup screen's setup as it opens: melee.cfg's through the settings file, or the default without one it takes.
    private static MeleeSetup Opened(JsonElement config)
    {
        const int side = 1 + MeleeTeam.FileSize;
        if (config.ValueKind == JsonValueKind.Null || Bytes(config) is not { Length: 2 * side } data)
            return new ClientSettings().Melee ?? MeleeSetup.Default(Strings);
        var kept = new MeleeSetup(new MeleeSide(ControlOf(data[side]), MeleeTeam.Read(data.AsSpan(1, MeleeTeam.FileSize))!),
            new MeleeSide(ControlOf(data[0]), MeleeTeam.Read(data.AsSpan(side + 1, MeleeTeam.FileSize))!));
        var warnings = new List<string>();
        var back = ClientSettings.Parse(new ClientSettings { Melee = kept }.ToJson(), _ => true, warnings).Melee;
        Assert.Empty(warnings);
        return back!;
    }

    // A step of the recording's, as the setup screen's keys do it: its result as UQM's calls give it, and the setup after.
    private static (int Result, MeleeSetup After) Step(MeleeSetup setup, TeamFiles files, string step)
    {
        string[] words = step.Split(':');
        bool top = words[1] == "0";
        var team = (top ? setup.Top : setup.Bottom).Team;
        MeleeTeam? to;
        switch (words[0])
        {
            case "load":
                to = PrebuiltTeams.All(Strings)[int.Parse(words[2])];
                break;
            case "file":
                to = files.List().SingleOrDefault(f => f.FileName == FileName(words[2]))?.Team;
                break;
            case "ship":
                to = team.With(int.Parse(words[2]), (MeleeShip)int.Parse(words[3]));
                break;
            case "name":
                to = team.Named(FileName(words[2]));
                break;
            case "save":
                return (team.IsEmpty ? -1 : files.TrySave(team, out _) ? 1 : 0, setup);
            default:
                throw new InvalidOperationException(step);
        }
        if (to is null)
            return (-1, setup);
        return (to.Equals(team) ? 0 : 1, top ? setup with { Top = setup.Top with { Team = to } } : setup with { Bottom = setup.Bottom with { Team = to } });
    }

    // ------------------------------------------------------------ the port's own

    [Fact]
    public void ANameSetIsCutOnAWholeCharacterAndOneReadIsShownUpToWhatIsntUtf8()
    {
        Assert.Equal("aéééééééééééééé", MeleeTeam.Of("a" + new string('é', 20)).Name);   // 29 bytes: another é would make 31
        Assert.Equal(new string('é', 15), MeleeTeam.Of(new string('é', 20)).Name);
        Assert.Equal("ab", MeleeTeam.Of("ab\0cd").Name);
        Assert.Equal("", MeleeTeam.Of("").Name);
        // Read, the bytes are kept (a character cut in two, another encoding) and the text ends before them.
        var file = MeleeTeam.Of("", MeleeShip.Orz).ToFile();
        Encoding.UTF8.GetBytes("a" + new string('é', 16)).CopyTo(file, MeleeTeam.Slots);
        var cut = MeleeTeam.Read(file)!;
        Assert.Equal("a" + new string('é', 14), cut.Name);
        Assert.Equal(MeleeTeam.MaxNameBytes, cut.NameBytes.Length);
        var latin = MeleeTeam.Of("", MeleeShip.Orz).ToFile();
        Encoding.Latin1.GetBytes("Café Noir").CopyTo(latin, MeleeTeam.Slots);
        var cafe = MeleeTeam.Read(latin)!;
        Assert.Equal("Caf", cafe.Name);
        Assert.Equal(latin, cafe.ToFile());
        Assert.Equal("Caf\uFFFD Noir.mle", TeamFiles.FileNameOf(cafe));
        Assert.NotEqual(MeleeTeam.Of("Caf", MeleeShip.Orz), cafe);
        // The settings file keeps what's shown.
        var side = new MeleeSide(MeleeControl.Human, cafe);
        Assert.Equal(MeleeTeam.Of("Caf", MeleeShip.Orz), MeleeSetup.FromJson(new MeleeSetup(side, side).ToJson()).Top.Team);
    }

    [Fact]
    public void TeamsAreComparedByValueAndDontChange()
    {
        var team = MeleeTeam.Of("One", MeleeShip.Orz, MeleeShip.Vux);
        var other = team.With(1, MeleeShip.None).With(1, MeleeShip.Vux).Named("Two").Named("One");
        Assert.Equal(team, other);
        Assert.Equal(team.GetHashCode(), other.GetHashCode());
        Assert.NotEqual(team, team.Named("Two"));
        Assert.NotEqual(team, team.With(13, MeleeShip.Orz));
        Assert.Equal(("One", MeleeShip.Vux, false), (team.Name, team[1], team.IsEmpty));
        Assert.True(MeleeTeam.Of("Nobody").IsEmpty);
        Assert.False(MeleeTeam.Empty.With(13, MeleeShip.Orz).IsEmpty);
        Assert.Throws<ArgumentOutOfRangeException>(() => team.With(14, MeleeShip.Orz));
        Assert.Throws<ArgumentOutOfRangeException>(() => team.With(-1, MeleeShip.Orz));
        Assert.Throws<ArgumentOutOfRangeException>(() => team.With(0, (MeleeShip)25));
        Assert.Throws<ArgumentException>(() => MeleeTeam.Of("Fifteen", Enumerable.Repeat(MeleeShip.Orz, 15).ToArray()));
    }

    [Fact]
    public void AFolderSaysWhichFilesArentTeams()
    {
        var problems = new List<string>();
        var files = new TeamFiles(Path.Combine(_dir, "teams"));
        Assert.Empty(files.List(problems));   // not there yet
        Assert.Empty(problems);
        // The folder is made with the first team saved, which leaves nothing else there.
        Assert.True(files.TrySave(MeleeTeam.Of("Mine", MeleeShip.Orz), out string? error), error);
        Assert.Equal(new[] { "Mine.mle" }, Directory.GetFileSystemEntries(files.Folder).Select(f => Path.GetFileName(f)));
        File.WriteAllBytes(Path.Combine(files.Folder, "a.mle"), new byte[MeleeTeam.FileSize - 1]);
        var bad = MeleeTeam.Of("Bad slot", MeleeShip.Orz).ToFile();
        bad[3] = 25;
        File.WriteAllBytes(Path.Combine(files.Folder, "b.mle"), bad);
        Assert.Equal(new[] { "Mine.mle", "b.mle" }, files.List(problems).Select(f => f.FileName));
        Assert.Equal(new[] { "a.mle: it isn't a team (68 bytes, fewer than 69)", "b.mle: slot 4 has no ship's number (25): empty" }, problems);
        // One that isn't there, or is a folder.
        var why = new List<string>();
        Assert.Null(TeamFiles.Read(Path.Combine(files.Folder, "none.mle"), why));
        Assert.Null(TeamFiles.Read(files.Folder, why));
        Assert.Equal(2, why.Count);
        Assert.All(why, w => Assert.StartsWith("it couldn't be read (", w));
    }

    [DllImport("libc", SetLastError = true)]
    private static extern int mkfifo(byte[] path, uint mode);

    [DllImport("libc", SetLastError = true)]
    private static extern int link(byte[] from, byte[] to);

    [DllImport("libc", SetLastError = true)]
    private static extern int symlink(byte[] to, byte[] path);

    [DllImport("libc", SetLastError = true)]
    private static extern int unlink(byte[] path);

    [Fact]
    public async Task APipeALinkAndANameThatIsntUtf8()
    {
        if (OperatingSystem.IsWindows())
            return;
        // The folder is reached through a link, as one to UQM's own could be: a link in it goes from where it really is.
        string real = Directory.CreateDirectory(Path.Combine(_dir, "uqm", "teams")).FullName, teams = Path.Combine(_dir, "teams");
        Directory.CreateSymbolicLink(teams, real);
        var files = new TeamFiles(teams);
        MeleeTeam mine = MeleeTeam.Of("Mine", MeleeShip.Orz), uqms = MeleeTeam.Of("UQM's", MeleeShip.Vux);
        string outside = Path.Combine(_dir, "uqm", "shared.team");
        File.WriteAllBytes(outside, uqms.ToFile());
        byte[] In(string latin) => Encoding.UTF8.GetBytes(real + "/").Concat(Encoding.Latin1.GetBytes(latin)).Append((byte)0).ToArray();
        string[] odd = { "Caf\u00e9.mle", "Th\u00e9.mle", "Th\u00e9.team" };   // not UTF-8, as UQM names a team's file that isn't
        var problems = new List<string>();
        IReadOnlyList<TeamFile> list;
        try
        {
            foreach (string name in odd)
                Assert.Equal(0, link(Encoding.UTF8.GetBytes(outside + "\0"), In(name)));
            Assert.Equal(0, mkfifo(In("a pipe.mle"), 0x180));
            Assert.Equal(0, symlink(Encoding.Latin1.GetBytes("Th\u00e9.team\0"), In("to odd.mle")));
            File.CreateSymbolicLink(Path.Combine(real, "link.mle"), outside);
            File.CreateSymbolicLink(Path.Combine(real, "nowhere.mle"), Path.Combine(_dir, "gone"));
            File.CreateSymbolicLink(Path.Combine(real, "pipe link.mle"), "a pipe.mle");
            File.CreateSymbolicLink(Path.Combine(real, "up.mle"), "../shared.team");
            // A name that has U+FFFD itself is a file like any other (the second odd one's twin, as the port would save it),
            // and names go by their bytes: U+FF21 before U+1F680.
            foreach (string name in new[] { "Th\uFFFD.mle", "\U0001F680.mle", "\uFF21.mle" })
                File.WriteAllBytes(Path.Combine(real, name), mine.ToFile());
            var listing = Task.Run(() => files.List(problems));
            Assert.True(await Task.WhenAny(listing, Task.Delay(TimeSpan.FromSeconds(20))) == listing, "a pipe was waited for");
            list = await listing;
        }
        finally
        {
            foreach (string name in odd)
                unlink(In(name));   // (.NET can't delete them, with the folder)
        }
        Assert.Equal(new[] { ("Th\uFFFD.mle", mine), ("link.mle", uqms), ("to odd.mle", uqms), ("up.mle", uqms), ("\uFF21.mle", mine), ("\U0001F680.mle", mine) },
            list.Select(f => (f.FileName, f.Team)));
        Assert.Equal(new[]
        {
            "Caf\uFFFD.mle: its file name isn't UTF-8, so it can't be opened: rename it",
            "Th\uFFFD.mle: its file name isn't UTF-8, so it can't be opened: rename it",
            "a pipe.mle: it isn't a team (0 bytes, fewer than 69)",
        }, problems.Take(3));
        Assert.StartsWith("nowhere.mle: it couldn't be read (", problems[3]);
        Assert.Equal("pipe link.mle: it isn't a team (0 bytes, fewer than 69)", problems[4]);
        Assert.Equal(5, problems.Count);
    }

    [Fact]
    public void ATeamIsntSavedOutsideItsFolderNorHalfWritten()
    {
        // UQM writes these beside its teams folder, where Load never lists them; here they can't be saved.
        var files = new TeamFiles(Path.Combine(_dir, "teams"));
        foreach (string name in new[] { "../up", "/abs", "a/b", "/" })
        {
            Assert.False(files.TrySave(MeleeTeam.Of(name, MeleeShip.Orz), out string? error));
            Assert.Equal($"no file can be named \"{name}\"", error);
        }
        Assert.Empty(Directory.GetFileSystemEntries(_dir));
        // A save that fails leaves no part of a file (here a folder has the name).
        Directory.CreateDirectory(Path.Combine(files.Folder, "Taken.mle"));
        Assert.False(files.TrySave(MeleeTeam.Of("Taken", MeleeShip.Orz), out string? why));
        Assert.NotNull(why);
        Assert.Equal(new[] { "Taken.mle" }, Directory.GetFileSystemEntries(files.Folder).Select(f => Path.GetFileName(f)));
        Assert.Empty(files.List());
    }

    // ------------------------------------------------------------ the last setup, in the settings file

    private static readonly MeleeSetup Kept = new(
        new MeleeSide(MeleeControl.Awesome, MeleeTeam.Of("Zoë's \"Best\"", MeleeShip.Orz).With(13, MeleeShip.ZoqFotPik)),
        new MeleeSide(MeleeControl.Good, MeleeTeam.Of("", MeleeShips.All.Take(14).ToArray())));

    [Fact]
    public void TheLastSetupMakesTheRoundTripThroughTheSettingsFile()
    {
        string path = Path.Combine(_dir, "settings.json");
        var settings = new ClientSettings { Port = 25000, Melee = Kept };
        Assert.True(ClientSettingsFile.Load(path, _ => true).Save(settings, DateTime.Now, out string? error), error);
        var file = ClientSettingsFile.Load(path, _ => true);
        Assert.Empty(file.Warnings);
        Assert.Equal(settings, file.Settings);
        Assert.Equal(Kept, file.Settings.Melee);
        // In words, by the ships' ids.
        var top = JsonNode.Parse(File.ReadAllText(path))!["melee"]!["top"]!;
        Assert.Equal(("awesome", "Zoë's \"Best\"", "orz", null, "zoqfot"),
            ((string?)top["control"], (string?)top["name"], (string?)top["ships"]![0], (string?)top["ships"]![1], (string?)top["ships"]![13]));
    }

    [Fact]
    public void AGuestsSideComesBackAsAPlayers()
    {
        var guests = new MeleeSetup(Kept.Top with { Control = MeleeControl.Guest }, Kept.Bottom with { Control = MeleeControl.Guest });
        var back = ClientSettings.Parse(new ClientSettings { Melee = guests }.ToJson(), _ => true).Melee!;
        Assert.Equal(new MeleeSetup(Kept.Top with { Control = MeleeControl.Human }, Kept.Bottom with { Control = MeleeControl.Human }), back);
    }

    [Fact]
    public void AnOlderSettingsFileHasNoSetupAndSaysNothing()
    {
        foreach (string text in new[] { "{ \"port\": 25000 }", "{ \"port\": 25000, \"melee\": null }" })
        {
            var warnings = new List<string>();
            Assert.Equal(new ClientSettings { Port = 25000 }, ClientSettings.Parse(text, _ => true, warnings));
            Assert.Empty(warnings);
        }
        Assert.Null(new ClientSettings().Melee);
        // The default then: the computer at Standard at the top, a player at the bottom, UQM's first two teams.
        var teams = PrebuiltTeams.All(Strings);
        Assert.Equal(new MeleeSetup(new MeleeSide(MeleeControl.Standard, teams[0]), new MeleeSide(MeleeControl.Human, teams[1])), MeleeSetup.Default(Strings));
    }

    [Theory]
    [InlineData("top", null, null, "melee.top is an object of a side's control, name and ships")]
    [InlineData("bottom", null, "\"human\"", "melee.bottom is an object of a side's control, name and ships")]
    [InlineData("top", "control", null, "melee.top.control is one of human, standard, good, awesome, guest")]
    [InlineData("top", "control", "\"Human\"", "melee.top.control is one of human, standard, good, awesome, guest")]
    [InlineData("top", "control", "1", "melee.top.control is one of human, standard, good, awesome, guest")]
    [InlineData("bottom", "name", null, "melee.bottom.name is a string")]
    [InlineData("bottom", "name", "7", "melee.bottom.name is a string")]
    [InlineData("bottom", "name", "\"\\ud800\"", "melee.bottom.name is a string")]
    [InlineData("top", "ships", null, "melee.top.ships is a list of 14 ships")]
    [InlineData("top", "ships", "\"orz\"", "melee.top.ships is a list of 14 ships")]
    [InlineData("top", "ships", "[\"orz\"]", "melee.top.ships is a list of 14 ships")]
    [InlineData("top", "ships", "[null,null,null,null,null,null,null,null,null,null,null,null,null,null,null]", "melee.top.ships is a list of 14 ships")]
    public void ABadSetupIsSaidAndTheRestOfTheSettingsKept(string side, string? field, string? json, string problem)
    {
        var o = JsonNode.Parse(new ClientSettings { PlayerId = "me", Port = 25000, Melee = Kept }.ToJson())!.AsObject();
        var at = field is null ? o["melee"]!.AsObject() : o["melee"]![side]!.AsObject();
        at.Remove(field ?? side);
        string text = o.ToJsonString();
        if (json is not null)
        {
            at[field ?? side] = "PUT HERE";
            text = o.ToJsonString().Replace("\"PUT HERE\"", json);
        }
        var warnings = new List<string>();
        Assert.Equal(new ClientSettings { PlayerId = "me", Port = 25000 }, ClientSettings.Parse(text, _ => true, warnings));
        Assert.Equal(new[] { $"the last melee setup isn't one ({problem}): the default setup is used" }, warnings);
    }

    [Fact]
    public void HalfASurrogatePairInTheFileIsSaidAsTheRestIs()
    {
        // In the setup: the setup alone is lost.
        foreach (string melee in new[]
        {
            "{ \"\\ud800\": 1 }",
            "{ \"top\": { \"\\ud800\": 1 } }",
        })
        {
            var warnings = new List<string>();
            Assert.Equal(new ClientSettings { Port = 25000 }, ClientSettings.Parse("{ \"port\": 25000, \"melee\": " + melee + " }", _ => true, warnings));
            Assert.StartsWith("the last melee setup isn't one (", Assert.Single(warnings));
        }
        // For a ship: its slot alone.
        foreach (string ship in new[] { "\"\\ud800\"", "{ \"a\": \"\\ud800\" }" })
        {
            var o = Kept.ToJson();
            o["top"]!["ships"]![0] = "PUT HERE";
            var warnings = new List<string>();
            var back = ClientSettings.Parse("{ \"melee\": " + o.ToJsonString().Replace("\"PUT HERE\"", ship) + " }", _ => true, warnings).Melee!;
            Assert.Equal(Kept.Top.Team.With(0, MeleeShip.None), back.Top.Team);
            Assert.Equal(Kept.Bottom, back.Bottom);
            Assert.Equal(new[] { "melee.top.ships has no ship that is text: the slot is empty" }, warnings);
        }
        // Anywhere else: the file isn't settings.
        foreach (string text in new[] { "{ \"name\": \"\\ud800\" }", "{ \"keys\": { \"thrust\": [\"\\ud800\"] } }", "{ \"\\ud800\": 1 }" })
            Assert.Throws<ArgumentException>(() => ClientSettings.Parse(text, _ => true));
    }

    [Fact]
    public void ASetupThatIsntAnObjectIsSaidToo()
    {
        var warnings = new List<string>();
        Assert.Null(ClientSettings.Parse("{ \"melee\": [] }", _ => true, warnings).Melee);
        Assert.Equal(new[] { "the last melee setup isn't one (melee is an object of the two sides): the default setup is used" }, warnings);
    }

    [Fact]
    public void AShipThatIsntOneIsAnEmptySlotAndALongNameIsCut()
    {
        var o = Kept.ToJson();
        o["top"]!["ships"]![0] = "sis_ship";
        o["top"]!["ships"]![2] = 3;
        o["top"]!["ships"]![3] = "chmmr";
        o["bottom"]!["name"] = new string('é', 20);
        var warnings = new List<string>();
        var back = MeleeSetup.FromJson(o, warnings);
        Assert.Equal(new[] { "melee.top.ships has no ship \"sis_ship\": the slot is empty", "melee.top.ships has no ship 3: the slot is empty" }, warnings);
        Assert.Equal(Kept.Top.Team.With(0, MeleeShip.None).With(3, MeleeShip.Chmmr), back.Top.Team);
        Assert.Equal(new string('é', 15), back.Bottom.Team.Name);
    }
}
