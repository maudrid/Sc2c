// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using Crateris.Core.Content;

namespace Crateris.Core.Tests;

/// <summary>
/// The official 3DO add-ons, for tests that need them: the packages named
/// by CRATERIS_VOICE and CRATERIS_MUSIC (a file, or a folder holding it),
/// over the content (<see cref="TestContent"/>). Tests marked
/// <see cref="VoiceFactAttribute"/> or <see cref="MusicFactAttribute"/> are
/// skipped without them. The add-ons are content: never part of the repository.
/// </summary>
internal static class TestAddons
{
    public const string VoiceVariable = "CRATERIS_VOICE";
    public const string MusicVariable = "CRATERIS_MUSIC";

    /// <summary>The voice add-on's path, or null if CRATERIS_VOICE isn't set (a path that isn't there fails the tests).</summary>
    public static readonly string? VoicePath = Find(VoiceVariable, OfficialPackages.Voice);

    /// <summary>The music add-on's path, or null if CRATERIS_MUSIC isn't set.</summary>
    public static readonly string? MusicPath = Find(MusicVariable, OfficialPackages.Music);

    private static string? Find(string variable, OfficialPackage package)
    {
        string? given = Environment.GetEnvironmentVariable(variable);
        if (string.IsNullOrEmpty(given))
            return null;
        return Directory.Exists(given) ? Path.Combine(given, package.FileName) : given;
    }

    public static string? SkipReason(string variable, OfficialPackage package, string? path)
    {
        if (TestContent.PackagePath is null && TestContent.Problem is null)
            return $"needs the UQM 0.8.0 content: set {ContentLocation.EnvironmentVariable} to {ContentPackage.FileName}";
        return path is null ? $"needs the {package.Title} add-on: set {variable} to {package.FileName}" : null;
    }

    // The content with each add-on loaded (as the player's options would
    // load it), opened once for every test and used under a lock.
    private static readonly Lazy<ContentPackage> WithMusicPackage = new(() => Open(new AddonOptions(MusicPath, true, null, false)));
    private static readonly Lazy<ContentPackage> WithVoicePackage = new(() => Open(new AddonOptions(null, false, VoicePath, true)));
    private static readonly object Gate = new();

    /// <summary>The content opened afresh with these add-on options; the caller disposes it.</summary>
    public static ContentPackage Open(AddonOptions options)
    {
        foreach (string? path in new[] { options.MusicPackage, options.VoicePackage })
        {
            if (path is not null && !File.Exists(path))
                throw new InvalidOperationException($"{path} doesn't exist");
        }
        var package = ContentPackage.Open(TestContent.Package);
        package.LoadAddons(options);
        return package;
    }

    public static T WithMusic<T>(Func<ContentPackage, T> use)
    {
        lock (Gate)
            return use(WithMusicPackage.Value);
    }

    public static T WithVoice<T>(Func<ContentPackage, T> use)
    {
        lock (Gate)
            return use(WithVoicePackage.Value);
    }
}

/// <summary>A test that needs the content and the 3DO music add-on (CRATERIS_MUSIC); skipped without them.</summary>
public sealed class MusicFactAttribute : FactAttribute
{
    public MusicFactAttribute() =>
        Skip = TestAddons.SkipReason(TestAddons.MusicVariable, OfficialPackages.Music, TestAddons.MusicPath);
}

/// <summary>A test that needs the content and the 3DO voice add-on (CRATERIS_VOICE); skipped without them.</summary>
public sealed class VoiceFactAttribute : FactAttribute
{
    public VoiceFactAttribute() =>
        Skip = TestAddons.SkipReason(TestAddons.VoiceVariable, OfficialPackages.Voice, TestAddons.VoicePath);
}

/// <summary>Packages and files the tests make themselves, with nothing from UQM in them.</summary>
internal static class TestPackages
{
    public static string Make(Action<ZipArchive> fill)
    {
        string path = Path.Combine(Path.GetTempPath(), $"crateris-test-{Guid.NewGuid():N}.uqm");
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Create))
            fill(zip);
        return path;
    }

    public static void Add(this ZipArchive zip, string name, string text) => zip.Add(name, Encoding.UTF8.GetBytes(text));

    public static void Add(this ZipArchive zip, string name, byte[] bytes)
    {
        using var w = zip.CreateEntry(name).Open();
        w.Write(bytes);
    }

    /// <summary>A WAVE file: RIFF, then the chunks given, the RIFF size the file's less 8 unless given.</summary>
    public static byte[] Riff(uint? riffSize, params (string Id, byte[] Body, uint? Size)[] chunks)
    {
        var m = new MemoryStream();
        var w = new BinaryWriter(m);
        w.Write("RIFF"u8);
        w.Write(0u);
        w.Write("WAVE"u8);
        foreach (var (id, body, size) in chunks)
        {
            w.Write(Encoding.ASCII.GetBytes(id));
            w.Write(size ?? (uint)body.Length);
            w.Write(body);
        }
        var bytes = m.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), riffSize ?? (uint)(bytes.Length - 8));
        return bytes;
    }

    public static byte[] Fmt(ushort format, ushort channels, uint rate, ushort blockAlign, ushort bits, int extra = 0)
    {
        var b = new byte[16 + extra];
        BinaryPrimitives.WriteUInt16LittleEndian(b, format);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(2), channels);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(4), rate);
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(8), rate * blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(12), blockAlign);
        BinaryPrimitives.WriteUInt16LittleEndian(b.AsSpan(14), bits);
        return b;
    }

    /// <summary>A mono 8-bit WAVE of these samples at this rate.</summary>
    public static byte[] Wav(byte[] samples, uint rate = 8000) =>
        Riff(null, ("fmt ", Fmt(1, 1, rate, 1, 8), null), ("data", samples, null));
}

[Trait("Topic", "audio")]
public class AddonPackageTests
{
    private static string BasePackage() => TestPackages.Make(zip =>
    {
        zip.Add("uqm.rmp", "music.orbit3 = MUSICRES:base/nav/orbit.mod\nmusic.battle = MUSICRES:base/battle/battle.mod\n"
            + "comm.x.dialogue = CONVERSATION:base/comm/x/x.txt\n");
        zip.Add("base/nav/orbit.mod", "base orbit");
        zip.Add("base/battle/battle.mod", "base battle");
        zip.Add("base/comm/x/x.txt", "#(A) x-000.ogg\nbase text\n");
    });

    private static string MusicPackage(string index = "music.orbit3 = MUSICRES:addons/3domusic/orbit3.ogg\nmusic.credits = MUSICRES:addons/3domusic/credits.ogg\n")
        => TestPackages.Make(zip =>
        {
            zip.Add("3domusic/3domusic.rmp", index);
            zip.Add("3domusic/orbit3.ogg", "3do orbit");
            zip.Add("3domusic/credits.ogg", "3do credits");
        });

    private static string VoicePackage(string index, params (string Name, string Text)[] more) => TestPackages.Make(zip =>
    {
        zip.Add("3dovoice/3dovoice.rmp", index);
        zip.Add("3dovoice/x/x.txt", "#(A) x-000.ogg\nreworded text\n");
        zip.Add("3dovoice/x/x.ts", "#(A) 1500,700\n");
        zip.Add("3dovoice/x/x-000.ogg", "a clip");
        foreach (var (name, text) in more)
            zip.Add(name, text);
    });

    private static void Cleanup(params string[] paths)
    {
        foreach (string p in paths)
            File.Delete(p);
    }

    [Fact]
    public void AnAddonsEntriesReplaceTheBasesAndItsFilesAreUnderAddons()
    {
        string basePath = BasePackage(), music = MusicPackage();
        try
        {
            using var package = ContentPackage.Open(basePath, null);
            package.Load(AddonPackage.Open(music, OfficialPackages.Music, checkOfficial: false));
            // As loadAddon: the add-on's entry replaces the base's with the same id; the others stay.
            Assert.Equal("addons/3domusic/orbit3.ogg", package.Resource("music.orbit3").Value);
            Assert.Equal("base/battle/battle.mod", package.Resource("music.battle").Value);
            Assert.Equal("addons/3domusic/credits.ogg", package.Resource("music.credits").Value);
            Assert.Equal("base/nav/orbit.mod", package.BaseResources["music.orbit3"].Value);
            Assert.False(package.BaseResources.ContainsKey("music.credits"));
            // Its files where UQM mounts it, the base's where they were.
            Assert.Equal("3do orbit", Encoding.UTF8.GetString(package.ReadResource("music.orbit3")));
            Assert.Equal("base orbit", Encoding.UTF8.GetString(package.ReadFile("base/nav/orbit.mod")));
            Assert.True(package.HasFile("addons/3domusic/credits.ogg"));
            Assert.False(package.HasFile("3domusic/credits.ogg"));
            Assert.False(package.HasFile("addons/3dovoice/x.ogg"));
            Assert.Contains("addons/3domusic/orbit3.ogg", package.Addons.Single().Files);
            Assert.Equal("3domusic", package.Addons.Single().Name);
            Assert.Contains("has no file addons/3domusic/none.ogg",
                Assert.Throws<ContentPackageException>(() => package.ReadFile("addons/3domusic/none.ogg")).Message);
        }
        finally
        {
            Cleanup(basePath, music);
        }
    }

    [Fact]
    public void AnAddonsIndexFilesAreItsFoldersRmpsReadInNameOrder()
    {
        // loadIndices: the add-on folder's files ending in .rmp (any case), sorted by strcmp.
        string path = TestPackages.Make(zip =>
        {
            zip.Add("3domusic/b.rmp", "music.a = MUSICRES:from-b\nmusic.b = MUSICRES:from-b\n");
            zip.Add("3domusic/A.RMP", "music.a = MUSICRES:from-A\nmusic.c = MUSICRES:from-A\n");
            zip.Add("3domusic/sub/c.rmp", "music.c = MUSICRES:from-sub\n");
            zip.Add("3domusic/d.rmpx", "music.d = MUSICRES:from-d\n");
            zip.Add("other/e.rmp", "music.e = MUSICRES:from-e\n");
        });
        try
        {
            using var addon = AddonPackage.Open(path, "3domusic", null);
            Assert.Equal(new[] { "3domusic/A.RMP", "3domusic/b.rmp" }, addon.IndexFiles);
            Assert.Equal("from-b", addon.Resources["music.a"].Value);   // b.rmp is read after A.RMP
            Assert.Equal("from-A", addon.Resources["music.c"].Value);
            Assert.False(addon.Resources.ContainsKey("music.d"));
            Assert.False(addon.Resources.ContainsKey("music.e"));
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public void TheAddonsLoadAsUqmsDoTheMusicIfPreferredThenTheVoices()
    {
        string basePath = BasePackage();
        // Both add-ons name music.orbit3: the voices, loaded after the music, win.
        string music = MusicPackage();
        string voice = VoicePackage("music.orbit3 = MUSICRES:addons/3dovoice/x/x-000.ogg\n");
        string missing = music + ".gone";
        string noIndex = TestPackages.Make(zip => zip.Add("other/3dovoice.rmp", ""));
        try
        {
            ContentPackage Open(AddonOptions options, out AddonsLoaded loaded)
            {
                var p = ContentPackage.Open(basePath, null);
                loaded = p.LoadAddons(options with { CheckOfficial = false });
                return p;
            }

            using (var p = Open(new AddonOptions(music, true, voice, true), out var loaded))
            {
                Assert.Equal(new AddonsLoaded(true, true), loaded);
                Assert.Equal(new[] { "3domusic", "3dovoice" }, p.Addons.Select(a => a.Name));
                Assert.Equal("addons/3dovoice/x/x-000.ogg", p.Resource("music.orbit3").Value);
                Assert.Equal("addons/3domusic/credits.ogg", p.Resource("music.credits").Value);
            }
            // The 3DO music not preferred: the base's music, whatever the add-on.
            using (var p = Open(new AddonOptions(music, false, null, false), out var loaded))
            {
                Assert.Equal(new AddonsLoaded(false, false), loaded);
                Assert.Equal("base/nav/orbit.mod", p.Resource("music.orbit3").Value);
                Assert.False(p.Resources.ContainsKey("music.credits"));
            }
            // Preferred but not there; speech on without the voices: neither loads, and speech isn't used.
            using (var p = Open(new AddonOptions(missing, true, missing, true), out var loaded))
            {
                Assert.Equal(new AddonsLoaded(false, false), loaded);
                Assert.Empty(p.Addons);
                Assert.Equal("base/nav/orbit.mod", p.Resource("music.orbit3").Value);
            }
            // A voice package that's refused after the music opened: neither is loaded.
            using (var p = ContentPackage.Open(basePath, null))
            {
                Assert.Throws<ContentPackageException>(() => p.LoadAddons(new AddonOptions(music, true, noIndex, true, CheckOfficial: false)));
                Assert.Empty(p.Addons);
                Assert.Equal("base/nav/orbit.mod", p.Resource("music.orbit3").Value);
            }
            // The voices already loaded: LoadAddons refuses before loading the music, so nothing new is loaded.
            using (var p = ContentPackage.Open(basePath, null))
            {
                p.Load(AddonPackage.Open(voice, "3dovoice", null));
                Assert.Contains("already loaded", Assert.Throws<ContentPackageException>(
                    () => p.LoadAddons(new AddonOptions(music, true, voice, true, CheckOfficial: false))).Message);
                Assert.Equal(new[] { "3dovoice" }, p.Addons.Select(a => a.Name));
                Assert.False(p.Resources.ContainsKey("music.credits"));
            }
            // The voices there but speech off.
            using (var p = Open(new AddonOptions(music, true, voice, false), out var loaded))
            {
                Assert.Equal(new AddonsLoaded(true, false), loaded);
                Assert.Equal("addons/3domusic/orbit3.ogg", p.Resource("music.orbit3").Value);
            }
        }
        finally
        {
            Cleanup(basePath, music, voice, noIndex);
        }
    }

    [Fact]
    public void OnlyTheOfficialAddonsAreAcceptedAndEachOnce()
    {
        string music = MusicPackage();
        string noIndex = TestPackages.Make(zip => zip.Add("music/3domusic.rmp", ""));
        string basePath = BasePackage();
        try
        {
            var e = Assert.Throws<ContentPackageException>(() => AddonPackage.Open(music, OfficialPackages.Music));
            Assert.Contains("isn't the official UQM 0.8.0 3domusic add-on", e.Message);
            Assert.Contains(ContentPackage.Sha256Of(music), e.Message);
            // LoadAddons checks too.
            using (var p = ContentPackage.Open(basePath, null))
                Assert.Throws<ContentPackageException>(() => p.LoadAddons(new AddonOptions(music, true, null, false)));
            Assert.Contains("no resource index in 3domusic/",
                Assert.Throws<ContentPackageException>(() => AddonPackage.Open(noIndex, "3domusic", null)).Message);
            Assert.Throws<ArgumentException>(() => AddonPackage.Open(music, OfficialPackages.Content, checkOfficial: false));
            using var package = ContentPackage.Open(basePath, null);
            package.Load(AddonPackage.Open(music, "3domusic", null));
            using var again = AddonPackage.Open(music, "3domusic", null);
            Assert.Contains("already loaded", Assert.Throws<ContentPackageException>(() => package.Load(again)).Message);
        }
        finally
        {
            Cleanup(music, noIndex, basePath);
        }
    }

    [Fact]
    public void AMusicResourceIsATrackOnlyIfItsFileIsThereAndDecodable()
    {
        string path = TestPackages.Make(zip =>
        {
            zip.Add("uqm.rmp", "music.a = MUSICRES:base/a.mod\nmusic.b = MUSICRES:base/b.ogg\nmusic.gone = MUSICRES:base/gone.mod\n"
                + "music.upper = MUSICRES:base/c.MOD\nmusic.none = MUSICRES:base/nodot\nnot.music = STRTAB:base/a.mod\n"
                + "music.empty = MUSICRES:base/empty.mod\n");
            zip.Add("base/empty.mod", "");
            zip.Add("base/a.mod", "m");
            zip.Add("base/b.ogg", "o");
            zip.Add("base/c.MOD", "m");
            zip.Add("base/nodot", "m");
        });
        try
        {
            using var package = ContentPackage.Open(path, null);
            Assert.Equal(new MusicTrack("music.a", "base/a.mod", SoundFileFormat.Mod), SoundData.Music(package, "music.a"));
            Assert.Equal(SoundFileFormat.Ogg, SoundData.Music(package, "music.b")!.Format);
            Assert.Null(SoundData.Music(package, "music.gone"));
            Assert.Null(SoundData.Music(package, "music.upper"));   // the extension matched exactly, as SoundDecoder_Load does
            Assert.Null(SoundData.Music(package, "music.none"));
            Assert.Null(SoundData.Music(package, "not.music"));
            Assert.Null(SoundData.Music(package, "music.missing"));
            Assert.Null(SoundData.Music(package, "music.empty"));   // LoadResourceFromPath refuses an empty file
            Assert.Equal(SoundFileFormat.Wav, SoundData.FormatOf("a/b.c/d.wav"));
            Assert.Equal(SoundFileFormat.Unsupported, SoundData.FormatOf("a.wav/b"));
            Assert.Equal(SoundFileFormat.Duk, SoundData.FormatOf("x.duk"));
            Assert.Equal(SoundFileFormat.Aif, SoundData.FormatOf("x.aif"));
        }
        finally
        {
            Cleanup(path);
        }
    }

    [Fact]
    public void AConversationTakesTheBaseTextAndTheVoicesFolderAndTimestamps()
    {
        string basePath = BasePackage();
        // The voice add-on names its own reworded text, its folder and its timestamps.
        string voice = VoicePackage("comm.x.dialogue = CONVERSATION:addons/3dovoice/x/x.txt:addons/3dovoice/x/:addons/3dovoice/x/x.ts\n");
        string noStamps = VoicePackage("comm.x.dialogue = CONVERSATION:base/comm/x/x.txt:addons/3dovoice/x/:addons/3dovoice/x/none.ts\n");
        // A timestamp path with a ':' in it: UQM keeps all after the second ':'.
        string colon = VoicePackage("comm.x.dialogue = CONVERSATION:base/comm/x/x.txt:addons/3dovoice/x/:addons/3dovoice/x/odd:name.ts\n",
            ("3dovoice/x/odd:name.ts", "#(A) 42\n"));
        try
        {
            using (var plain = ContentPackage.Open(basePath, null))
            {
                var c = Conversation.Load(plain, "comm.x.dialogue");
                Assert.Null(c.VoiceFolder);
                Assert.Equal("x-000.ogg", c[0].ClipPath);
                Assert.Null(c[0].TimeStamps);
                Assert.False(c.HasTimeStamps);
            }
            using (var voiced = ContentPackage.Open(basePath, null))
            {
                voiced.LoadAddons(new AddonOptions(null, false, voice, true, CheckOfficial: false));
                var c = Conversation.Load(voiced, "comm.x.dialogue");
                Assert.Equal("base text", c[0].Text);   // question 28: the base's text
                Assert.Equal("x-000.ogg", c[0].Clip);
                Assert.Equal("addons/3dovoice/x/x-000.ogg", c[0].ClipPath);
                Assert.True(voiced.HasFile(c[0].ClipPath!));
                Assert.Equal("addons/3dovoice/x/", c.VoiceFolder);
                Assert.True(c.HasTimeStamps);
                Assert.Equal("1500,700\n", c[0].TimeStamps);
                Assert.Equal(new[] { 1500, 700 }, Conversation.ParseTimeStamps(c[0].TimeStamps));
            }
            using (var voiced = ContentPackage.Open(basePath, null))
            {
                // A timestamp file that isn't there: none, as uio_fopen failing gives.
                voiced.LoadAddons(new AddonOptions(null, false, noStamps, true, CheckOfficial: false));
                var c = Conversation.Load(voiced, "comm.x.dialogue");
                Assert.Equal("addons/3dovoice/x/x-000.ogg", c[0].ClipPath);
                Assert.False(c.HasTimeStamps);
                Assert.Null(c[0].TimeStamps);
            }
            using (var voiced = ContentPackage.Open(basePath, null))
            {
                voiced.LoadAddons(new AddonOptions(null, false, colon, true, CheckOfficial: false));
                var c = Conversation.Load(voiced, "comm.x.dialogue");
                Assert.Equal("addons/3dovoice/x/", c.VoiceFolder);
                Assert.Equal("42\n", c[0].TimeStamps);
            }
        }
        finally
        {
            Cleanup(basePath, voice, noStamps, colon);
        }
    }
}

[Trait("Topic", "audio")]
public class TimeStampTests
{
    private static string? Text(JsonElement e) =>
        e.ValueKind == JsonValueKind.Null ? null : Encoding.UTF8.GetString(Convert.FromHexString(e.GetString()!));

    [Fact]
    public void EveryVoiceCaseReadsAsUqmsGetConversationDataReadsIt()
    {
        foreach (var c in Golden.Load("conversation-voice-cases").GetProperty("cases").EnumerateArray())
        {
            string name = c.GetProperty("name").GetString()!;
            var ts = c.GetProperty("timestamps");
            byte[]? stamps = ts.ValueKind == JsonValueKind.Null || ts.GetString() == "missing" ? null : Convert.FromHexString(ts.GetString()!);
            var folder = c.GetProperty("folder");
            var got = Conversation.Parse(Convert.FromHexString(c.GetProperty("text").GetString()!),
                folder.ValueKind == JsonValueKind.Null ? null : folder.GetString(), stamps);
            var want = c.GetProperty("entries").EnumerateArray().ToList();
            Assert.True(want.Count == got.Count, $"{name}: {got.Count} entries, UQM has {want.Count}");
            Assert.True(c.GetProperty("has_timestamps").GetBoolean() == got.HasTimeStamps, $"{name}: HAS_TIMESTAMP");
            Assert.True(c.GetProperty("has_clips").GetBoolean() == got.Entries.Any(e => e.ClipPath is not null), $"{name}: HAS_SOUND_CLIPS");
            for (int i = 0; i < want.Count; ++i)
            {
                var w = want[i].EnumerateArray().ToList();
                Assert.True(Text(w[0]) == got[i].Name, $"{name} {i}: name {got[i].Name}");
                Assert.True(Text(w[1]) == got[i].ClipPath, $"{name} {i}: clip {got[i].ClipPath}, UQM's {Text(w[1])}");
                Assert.True(Text(w[2]) == got[i].TimeStamps, $"{name} {i}: timestamps {got[i].TimeStamps}, UQM's {Text(w[2])}");
            }
        }
    }

    [Fact]
    public void TimestampsThatRunOutOrSitPastTheirLineAreTakenAsUqmCantReadThem()
    {
        // Fewer lines than headers: UQM reads an uninitialised buffer; the port drops them all.
        var c = Conversation.Parse("#(A)\na\n#(B)\nb\n"u8, "v/", "#(A) 1\n"u8.ToArray());
        Assert.False(c.HasTimeStamps);
        Assert.All(c.Entries, e => Assert.Null(e.TimeStamps));
        // An empty file: the same.
        Assert.False(Conversation.Parse("#(A)\na\n"u8, "v/", Array.Empty<byte>()).HasTimeStamps);
        // A '#' line that ends at its newline is an entry named "\n", whose
        // timestamps UQM reads from past its line: none, and they stay on.
        c = Conversation.Parse("#(A)\na\n#\n#(B)\nb\n"u8, "v/", "#(A) 1\n#\n#(B) 2\n"u8.ToArray());
        Assert.Equal(new[] { "A", "\n", "B" }, c.Entries.Select(e => e.Name));
        Assert.True(c.HasTimeStamps);
        Assert.Equal(new[] { "1\n", null, "2\n" }, c.Entries.Select(e => e.TimeStamps));
    }

    [Fact]
    public void TimeStampsAreReadAsGetTimeStampsReadsThem()
    {
        Assert.Empty(Conversation.ParseTimeStamps(null));
        Assert.Equal(new[] { 100, 200 }, Conversation.ParseTimeStamps("100,200\n"));
        Assert.Equal(new[] { 1, 2 }, Conversation.ParseTimeStamps("1,2\r\n"));
        Assert.Equal(new[] { 5, 6 }, Conversation.ParseTimeStamps("5,6 \n"));
        Assert.Equal(new[] { 2 }, Conversation.ParseTimeStamps("2"));
        // A leading comma ends the reading at once (strcspn finds nothing before it).
        Assert.Empty(Conversation.ParseTimeStamps(",5,,6\n"));
        // strtoul's reading: a field that isn't a number is 0 and dropped, as 0 is;
        // a sign, spaces; a negative wraps; 2^32 + 1 keeps its low 32 bits.
        Assert.Equal(new[] { -3, 4, 7, 1 }, Conversation.ParseTimeStamps("x,-3,+4, 7 ,0,4294967297\n"));
        // Digits up to the first non-digit; past an unsigned long's top, ULONG_MAX.
        Assert.Equal(new[] { 12, -1 }, Conversation.ParseTimeStamps("12abc,99999999999999999999999\n"));
        // Several line ends and commas between fields are skipped together.
        Assert.Equal(new[] { 3, 4 }, Conversation.ParseTimeStamps("3,\r\n,4"));
    }
}

[Trait("Topic", "audio")]
public class WavTests
{
    [Fact]
    public void AWavesHeaderAndSamplesAreRead()
    {
        var samples = new byte[] { 0x80, 0xFF, 0x00, 0x7F, 0x81 };   // an odd size, no pad byte after it
        var s = WavSound.Read(TestPackages.Wav(samples, 8363))!;
        Assert.Equal((1, 8, 1, 8363), (s.Channels, s.BitsPerSample, s.BlockAlign, s.Frequency));
        Assert.True(s.Is8Bit);
        Assert.Equal(samples, s.Data);
        Assert.Equal(5, s.Frames);
        Assert.Equal(5f / 8363, s.Length);

        // 16-bit stereo, a fmt chunk with extra bytes (skipped), a LIST chunk after the data.
        var pcm = new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 };
        var stereo = WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 2, 22050, 4, 16, extra: 2), null),
            ("data", pcm, null), ("LIST", "INFOabcd"u8.ToArray(), null)))!;
        Assert.Equal((2, 16, 4, 22050), (stereo.Channels, stereo.BitsPerSample, stereo.BlockAlign, stereo.Frequency));
        Assert.False(stereo.Is8Bit);
        Assert.Equal(pcm, stereo.Data);
        Assert.Equal(2, stereo.Frames);
    }

    [Fact]
    public void TheDataIsReadInWholeFramesToTheChunksOrTheFilesEnd()
    {
        // A size that isn't whole frames: the whole frames.
        var odd = WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 2, 8000, 4, 16), null),
            ("data", new byte[] { 1, 2, 3, 4, 5, 6 }, null)))!;
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, odd.Data);
        // A data chunk that says it's longer than the file (and the RIFF size
        // ending with it): what's there, in whole frames; the length by the header.
        var data = new byte[] { 9, 8, 7 };
        var file = TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 1, 1000, 1, 8), null), ("data", data, 100u));
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), 36 + 100);
        var cut = WavSound.Read(file)!;
        Assert.Equal(data, cut.Data);
        Assert.Equal(100f / 1000, cut.Length);
        // Two data chunks: the last one's.
        var two = WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 1, 1000, 1, 8), null),
            ("data", new byte[] { 1, 1 }, null), ("data", new byte[] { 2, 3 }, null)))!;
        Assert.Equal(new byte[] { 2, 3 }, two.Data);
        // An odd chunk before another is followed by a pad byte, which is skipped.
        var padded = WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 1, 1000, 1, 8), null),
            ("odd ", new byte[] { 7, 0 }, 1u), ("data", new byte[] { 4, 5 }, null)))!;
        Assert.Equal(new byte[] { 4, 5 }, padded.Data);
    }

    [Fact]
    public void DecodeAllKeepsWhatFitsItsBufferWhenTheBlockAlignDoesntDivideIt()
    {
        // SoundDecoder_DecodeAll's 4,096-byte buffer grows only when full: a
        // block align that divides 4,096 reads on to the end ...
        var data = Enumerable.Range(0, 9000).Select(i => (byte)i).ToArray();
        WavSound Read(ushort blockAlign) => WavSound.Read(TestPackages.Riff(null,
            ("fmt ", TestPackages.Fmt(1, 1, 1000, blockAlign, 8), null), ("data", data, null)))!;
        Assert.Equal(9000 / 4, Read(4).Frames);
        Assert.Equal(data[..9000], Read(4).Data);
        // ... one that doesn't stops when the next frame doesn't fit the first buffer.
        Assert.Equal(4096 / 3, Read(3).Frames);
        Assert.Equal(data[..(4096 / 3 * 3)], Read(3).Data);
        Assert.Equal(4096 / 6, Read(6).Frames);
        Assert.Equal(0, Read(5000).Frames);   // over 4,096: none
        // The length is still the header's.
        Assert.Equal(3000f / 1000, Read(3).Length);
    }

    [Fact]
    public void WhatUqmsDecoderRefusesIsRefused()
    {
        var fmt = TestPackages.Fmt(1, 1, 8000, 1, 8);
        var data = new byte[] { 1, 2 };
        Assert.Null(WavSound.Read("RIFF"u8));
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("fmt ", fmt, null), ("data", data, null)).Select((b, i) => i == 8 ? (byte)'X' : b).ToArray()));
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("fmt ", fmt, null))));                       // no data
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("fmt ", fmt, null), ("data", Array.Empty<byte>(), null))));   // empty data
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("data", data, null))));                      // no format
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(3, 1, 8000, 4, 32), null), ("data", data, null))));   // not PCM
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 3, 8000, 3, 8), null), ("data", new byte[] { 1, 2, 3 }, null))));
        Assert.Null(WavSound.Read(TestPackages.Riff(null, ("fmt ", TestPackages.Fmt(1, 1, 8000, 0, 8), null), ("data", data, null))));   // block align 0
        // A RIFF size past the file's end: the next chunk header can't be read.
        Assert.Null(WavSound.Read(TestPackages.Riff(1000, ("fmt ", fmt, null), ("data", data, null))));
        // A RIFF size that ends before the data chunk: it's never reached.
        Assert.Null(WavSound.Read(TestPackages.Riff(4 + 24, ("fmt ", fmt, null), ("data", data, null))));
        // A fmt chunk shorter than 16 bytes: the seek back wraps far past the end.
        var shortFmt = TestPackages.Riff(null, ("fmt ", fmt, 14u), ("data", data, null));
        Assert.Null(WavSound.Read(shortFmt));
    }
}

[Trait("Topic", "audio")]
public class OggVorbisTests
{
    // An Ogg page, its checksum worked out bit by bit (libogg's CRC: 0x04c11db7, not reflected).
    private static byte[] Page(byte type, long granule, uint serial, uint sequence, byte[] body)
    {
        var segments = new List<byte>();
        int left = body.Length;
        while (left >= 255)
        {
            segments.Add(255);
            left -= 255;
        }
        segments.Add((byte)left);
        var page = new byte[27 + segments.Count + body.Length];
        "OggS"u8.CopyTo(page);
        page[5] = type;
        BinaryPrimitives.WriteInt64LittleEndian(page.AsSpan(6), granule);
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(14), serial);
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(18), sequence);
        page[26] = (byte)segments.Count;
        segments.ToArray().CopyTo(page, 27);
        body.CopyTo(page, 27 + segments.Count);
        uint crc = 0;
        foreach (byte b in page)
        {
            crc ^= (uint)b << 24;
            for (int i = 0; i < 8; ++i)
                crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04c11db7 : crc << 1;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(page.AsSpan(22), crc);
        return page;
    }

    private static byte[] Ident(byte channels, uint rate, string codec = "vorbis")
    {
        var b = new byte[30];
        b[0] = 1;
        Encoding.ASCII.GetBytes(codec).CopyTo(b, 1);
        b[11] = channels;
        BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(12), rate);
        b[29] = 1;
        return b;
    }

    private static byte[] Link(uint serial, byte channels, uint rate, params long[] granules)
    {
        var pages = new List<byte[]> { Page(2, 0, serial, 0, Ident(channels, rate)), Page(0, 0, serial, 1, new byte[300]) };
        uint seq = 2;
        foreach (long g in granules)
            pages.Add(Page(0, g, serial, seq++, new byte[40]));
        return pages.SelectMany(p => p).ToArray();
    }

    [Fact]
    public void ALinksLengthIsItsLastPagesGranulePosition()
    {
        var info = OggVorbis.ReadInfo(Link(7, 2, 44100, 1000, 5000))!;
        Assert.Equal(new OggInfo(2, 44100, 5000, 5000.0 / 44100), info);
        Assert.Equal((float)(5000.0 / 44100), info.Length);
        // The last page's granule whatever it is (_get_prev_page_serial): -1
        // there makes the link's length 0 (endgran<0?0:endgran), as
        // libvorbisfile 1.3.7 gives it, not an earlier page's.
        Assert.Equal(new OggInfo(2, 44100, 0, 0), OggVorbis.ReadInfo(Link(7, 2, 44100, 1000, 5000, -1)));
    }

    [Fact]
    public void PagesAreFoundAsLiboggFindsThem()
    {
        var good = Link(7, 1, 11025, 1000, 2000);
        // Garbage between pages is skipped; a page whose checksum doesn't match is too.
        var bad = Page(0, 9000, 7, 4, new byte[10]);
        bad[^1] ^= 0xFF;
        var file = good.Concat("junk OggS junk"u8.ToArray()).Concat(bad).ToArray();
        Assert.Equal(2000, OggVorbis.ReadInfo(file)!.Samples);
        // A page cut short at the file's end isn't read.
        var cut = Page(0, 7000, 7, 5, new byte[100]);
        Assert.Equal(2000, OggVorbis.ReadInfo(good.Concat(cut[..^10]).ToArray())!.Samples);
    }

    [Fact]
    public void ChainedLinksAddUpEachAtItsOwnRate()
    {
        var file = Link(1, 2, 44100, 44100).Concat(Link(2, 1, 22050, 11025)).ToArray();
        var info = OggVorbis.ReadInfo(file)!;
        Assert.Equal(2, info.Channels);
        Assert.Equal(44100, info.SampleRate);
        Assert.Equal(44100 + 11025, info.Samples);
        Assert.Equal(1.5, info.Seconds);
    }

    [Fact]
    public void OnlyTheVorbisStreamCountsAndAFileWithoutOneIsRefused()
    {
        // Another stream's BOS first, then the Vorbis stream's: the other's granules don't count.
        var file = Page(2, 0, 9, 0, Ident(1, 8000, "theora")).Concat(Page(2, 0, 3, 0, Ident(1, 8000)))
            .Concat(Page(0, 800, 3, 1, new byte[20])).Concat(Page(0, 99999, 9, 1, new byte[20])).ToArray();
        Assert.Equal(800, OggVorbis.ReadInfo(file)!.Samples);
        // The Vorbis stream's BOS first and another's after it: still one link, the Vorbis stream's.
        file = Page(2, 0, 3, 0, Ident(1, 8000)).Concat(Page(2, 0, 9, 0, Ident(1, 8000, "theora")))
            .Concat(Page(0, 800, 3, 1, new byte[20])).Concat(Page(0, 99999, 9, 1, new byte[20])).ToArray();
        Assert.Equal(800, OggVorbis.ReadInfo(file)!.Samples);
        // A first link without a Vorbis stream is refused (ov_open fails), whatever links follow.
        file = Page(2, 0, 9, 0, Ident(1, 8000, "theora")).Concat(Page(0, 10, 9, 1, new byte[5])).Concat(Link(3, 1, 8000, 800)).ToArray();
        Assert.Null(OggVorbis.ReadInfo(file));
        Assert.Null(OggVorbis.ReadInfo(Page(2, 0, 9, 0, Ident(1, 8000, "theora")).Concat(Page(0, 10, 9, 1, new byte[5])).ToArray()));
        Assert.Null(OggVorbis.ReadInfo("not an ogg file"u8));
        Assert.Null(OggVorbis.ReadInfo(Array.Empty<byte>()));
        Assert.Null(OggVorbis.ReadInfo(Page(2, 0, 1, 0, Ident(0, 8000))));   // no channels
    }
}

[Trait("Topic", "audio")]
public class SoundListTests
{
    [Fact]
    public void ASoundListIsReadAsGetSoundBankDataReadsIt()
    {
        // Each line's first word, in the list's folder; lines without one skipped.
        var files = SoundData.SoundList("primary.wav\n\n  \t\nsecond.wav trailing words\r\n\tthird.wav"u8, "base/ships/x/x.snd");
        Assert.Equal(new[] { "base/ships/x/primary.wav", "base/ships/x/second.wav", "base/ships/x/third.wav" }, files);
        // A '\' folder only without a '/'; none: the name alone.
        Assert.Equal(new[] { "a\\b\\s.wav" }, SoundData.SoundList("s.wav\n"u8, "a\\b\\x.snd"));
        Assert.Equal(new[] { "a/s.wav" }, SoundData.SoundList("s.wav\n"u8, "a/b\\x.snd"));
        Assert.Equal(new[] { "s.wav" }, SoundData.SoundList("s.wav\n"u8, "x.snd"));
        // isspace's vertical tab and form feed are spaces too.
        Assert.Equal(new[] { "f/a.wav" }, SoundData.SoundList("\v\fa.wav\f\vb.wav\n\v\f\n"u8, "f/x.snd"));
        // A NUL ends a line; fgets reads a long line in 1,023-byte pieces, each a line.
        Assert.Equal(new[] { "f/a.wav" }, SoundData.SoundList("a.wav\0b.wav\n"u8, "f/x.snd"));
        var longLine = Encoding.ASCII.GetBytes(new string('x', 1020) + " y.wav\n");
        Assert.Equal(new[] { "f/" + new string('x', 1020), "f/wav" }, SoundData.SoundList(longLine, "f/x.snd"));
    }

    [Fact]
    public void ABanksSoundsThatDontLoadAreLeftOutAndTheRestMoveUp()
    {
        string path = TestPackages.Make(zip =>
        {
            zip.Add("uqm.rmp", "test.sounds = SNDRES:base/x/x.snd\nempty.sounds = SNDRES:base/x/none.snd\n"
                + "many.sounds = SNDRES:base/x/many.snd\nogg.sounds = SNDRES:base/x/ogg.snd\ngone.sounds = SNDRES:base/x/gone.snd\n"
                + "not.sounds = STRTAB:base/x/x.snd\n");
            zip.Add("base/x/x.snd", "one.wav\nmissing.wav\nbroken.wav\nupper.WAV\ntwo.wav\n");
            zip.Add("base/x/one.wav", TestPackages.Wav(new byte[] { 1 }));
            zip.Add("base/x/two.wav", TestPackages.Wav(new byte[] { 2, 2 }, 4000));
            zip.Add("base/x/broken.wav", "not a wave");
            zip.Add("base/x/upper.WAV", TestPackages.Wav(new byte[] { 3 }));
            zip.Add("base/x/none.snd", "missing.wav\n");
            zip.Add("base/x/many.snd", string.Concat(Enumerable.Repeat("one.wav\n", 300)));
            zip.Add("base/x/ogg.snd", "one.wav\nclip.ogg\n");
            zip.Add("base/x/clip.ogg", "o");
        });
        try
        {
            using var package = ContentPackage.Open(path, null);
            var bank = SoundData.SoundBank(package, "test.sounds")!;
            Assert.Equal(2, bank.Count);
            Assert.Equal(new byte[] { 1 }, bank[0].Data);
            Assert.Equal(new byte[] { 2, 2 }, bank[1].Data);
            Assert.Equal(4000, bank[1].Frequency);
            Assert.Null(SoundData.SoundBank(package, "empty.sounds"));   // no sound decoded
            Assert.Null(SoundData.SoundBank(package, "gone.sounds"));
            Assert.Null(SoundData.SoundBank(package, "not.sounds"));
            Assert.Null(SoundData.SoundBank(package, "no.such.id"));
            Assert.Equal(SoundData.MaxSounds, SoundData.SoundBank(package, "many.sounds")!.Count);
            Assert.Contains("only WAV", Assert.Throws<ContentPackageException>(() => SoundData.SoundBank(package, "ogg.sounds")).Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

/// <summary>The base content's sound data: its sound banks, its WAVs and its music.</summary>
[Trait("Topic", "audio")]
public class SoundContentTests
{
    // Each sound bank of the content and how many sounds it holds (its .snd's lines; all load).
    private static readonly Dictionary<string, int> BankCounts = new()
    {
        ["ship.androsynth.sounds"] = 2, ["ship.arilou.sounds"] = 2, ["ship.chenjesu.sounds"] = 5, ["ship.chmmr.sounds"] = 2,
        ["ship.druuge.sounds"] = 2, ["ship.earthling.sounds"] = 2, ["ship.flagship.sounds"] = 2, ["ship.ilwrath.sounds"] = 3,
        ["ship.kohrah.sounds"] = 2, ["ship.melnorme.sounds"] = 2, ["ship.mmrnmhrm.sounds"] = 3, ["ship.mycon.sounds"] = 2,
        ["ship.orz.sounds"] = 5, ["ship.pkunk.sounds"] = 14, ["ship.samatra.sounds"] = 2, ["ship.shofixti.sounds"] = 2,
        ["ship.slylandro.sounds"] = 2, ["ship.spathi.sounds"] = 2, ["ship.supox.sounds"] = 1, ["ship.syreen.sounds"] = 2,
        ["ship.thraddash.sounds"] = 2, ["ship.umgah.sounds"] = 2, ["ship.urquan.sounds"] = 4, ["ship.utwig.sounds"] = 3,
        ["ship.vux.sounds"] = 3, ["ship.yehat.sounds"] = 2, ["ship.zoqfotpik.sounds"] = 2,
        ["sounds.battle"] = 6, ["sounds.lander"] = 13, ["sounds.menu"] = 4,
    };

    [ContentFact]
    public void EverySoundBankLoadsWithItsCount()
    {
        TestContent.With(package =>
        {
            var ids = package.Resources.Values.Where(r => r.Type == "SNDRES").Select(r => r.Id).OrderBy(i => i, StringComparer.Ordinal);
            Assert.Equal(BankCounts.Keys.OrderBy(i => i, StringComparer.Ordinal), ids);
            foreach (var (id, count) in BankCounts)
            {
                var bank = SoundData.SoundBank(package, id);
                Assert.True(bank is not null, $"{id} doesn't load");
                Assert.True(count == bank.Count, $"{id}: {bank.Count} sounds, its list has {count}");
                // As many as its list names: none was left out.
                Assert.Equal(count, SoundData.SoundList(package.ReadResource(id), package.Resource(id).Value).Count);
                Assert.All(bank, s => Assert.True(s.Frames > 0 && s.Length > 0, $"{id}: an empty sound"));
            }
        });
    }

    [ContentFact]
    public void EveryWavReadsAsPythonsWaveModuleReadsIt()
    {
        // The SHA-256 of a line for each WAV of the content, in path order:
        // "path\tchannels\tbits\trate\tframes\tSHA-256 of the frames' bytes\n",
        // as Python's wave module reads them (worked out once, 2026-12-21).
        const string Expected = "c72156140742c12045005d8294f71c8686f1043dfbe4a9a65c8f8d6ab63c177b";
        TestContent.With(package =>
        {
            var lines = new StringBuilder();
            int count = 0;
            foreach (string file in package.Files.Where(f => f.EndsWith(".wav", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
            {
                var s = WavSound.Read(package.ReadFile(file));
                Assert.True(s is not null, $"{file} doesn't read");
                lines.Append($"{file}\t{s.Channels}\t{s.BitsPerSample}\t{s.Frequency}\t{s.Frames}\t{Golden.Sha256(s.Data)}\n");
                ++count;
            }
            Assert.Equal(102, count);
            Assert.Equal(Expected, Golden.Sha256(Encoding.UTF8.GetBytes(lines.ToString())));
        });
    }

    [ContentFact]
    public void TheBaseContentsMusicIsItsModulesAndHasNoCredits()
    {
        TestContent.With(package =>
        {
            Assert.Empty(package.Addons);
            var tracks = package.Resources.Values.Where(r => r.Type == "MUSICRES").Select(r => SoundData.Music(package, r.Id)).ToList();
            Assert.Equal(64, tracks.Count);
            Assert.All(tracks, t => Assert.True(t is { Format: SoundFileFormat.Mod }, $"{t?.Id}"));
            Assert.Equal("base/nav/orbit.mod", SoundData.Music(package, "music.orbit3")!.Path);
            // The credits' music is the 3DO music's only.
            Assert.Null(SoundData.Music(package, "music.credits"));
        });
    }
}

/// <summary>The official add-ons (CRATERIS_MUSIC, CRATERIS_VOICE) over the content.</summary>
[Trait("Topic", "audio")]
public class AddonContentTests
{
    // The alternate talk songs UQM's scripts ask for: in neither the base content nor the 3DO music.
    private static readonly string[] AlternateSongs =
    {
        "comm.commander.lowpower.music", "comm.starbase.music", "comm.yehat.rebel.music", "comm.fwiffo.music", "comm.utwig.ultron.music",
    };

    [MusicFact]
    public void TheThreeDoMusicReplacesThirteenTracks()
    {
        TestAddons.WithMusic(package =>
        {
            var addon = package.Addons.Single();
            Assert.Equal("3domusic", addon.Name);
            var ids = addon.Resources.Keys.OrderBy(i => i, StringComparer.Ordinal).ToList();
            Assert.Equal(new[]
            {
                "music.battle", "music.credits", "music.hyperspace", "music.orbit1", "music.orbit2", "music.orbit3", "music.orbit4",
                "music.orbit5", "music.outfit", "music.quasispace", "music.shipyard", "music.space", "music.starbase",
            }, ids);
            foreach (string id in ids)
            {
                var track = SoundData.Music(package, id);
                Assert.True(track is { Format: SoundFileFormat.Ogg } && track.Path.StartsWith("addons/3domusic/", StringComparison.Ordinal), id);
            }
            Assert.Equal("addons/3domusic/orbit3.ogg", SoundData.Music(package, "music.orbit3")!.Path);
            Assert.NotNull(SoundData.Music(package, "music.credits"));
            // What it doesn't have stays the base's: the red alert, the talks' songs, the ditties.
            Assert.Equal(SoundFileFormat.Mod, SoundData.Music(package, "music.redalert")!.Format);
            Assert.Equal(SoundFileFormat.Mod, SoundData.Music(package, "comm.commander.music")!.Format);
            Assert.Equal(SoundFileFormat.Mod, SoundData.Music(package, "ship.vux.ditty")!.Format);
            // No alternate song (uqm-data.md's correction): those talks fall back to the race's own
            // song; the Safe Ones' is the Spathi's song file.
            Assert.All(AlternateSongs, id => Assert.Null(SoundData.Music(package, id)));
            Assert.Equal(package.Resource("comm.spathi.music").Value, package.Resource("comm.safeones.music").Value);
            return true;
        });
    }

    [MusicFact]
    public void WithoutThePreferenceTheBaseMusicPlays()
    {
        using var package = TestAddons.Open(new AddonOptions(TestAddons.MusicPath, false, null, false));
        Assert.Empty(package.Addons);
        Assert.Equal(new MusicTrack("music.orbit3", "base/nav/orbit.mod", SoundFileFormat.Mod), SoundData.Music(package, "music.orbit3"));
        Assert.Null(SoundData.Music(package, "music.credits"));
    }

    // The SHA-256 of a line for each Ogg file of an add-on, in path order:
    // "path\tchannels\trate\tsamples\tthe float length's bits\n", as
    // libvorbisfile gives them (ov_info, ov_pcm_total, (float) ov_time_total;
    // worked out once with libvorbisfile 1.3.7, 2026-12-21).
    private static string OggLengths(ContentPackage package, AddonPackage addon, out int count)
    {
        var lines = new StringBuilder();
        count = 0;
        foreach (string file in addon.Files.Where(f => f.EndsWith(".ogg", StringComparison.Ordinal)).OrderBy(f => f, StringComparer.Ordinal))
        {
            var info = OggVorbis.ReadInfo(package.ReadFile(file));
            Assert.True(info is not null, $"{file} doesn't read");
            lines.Append($"{file}\t{info.Channels}\t{info.SampleRate}\t{info.Samples}\t{BitConverter.SingleToUInt32Bits(info.Length)}\n");
            ++count;
        }
        return Golden.Sha256(Encoding.UTF8.GetBytes(lines.ToString()));
    }

    [MusicFact]
    public void TheMusicsLengthsAreLibvorbisfiles()
    {
        TestAddons.WithMusic(package =>
        {
            Assert.Equal("a9a595cc39adfba5a4746ffe3459706b109e5e25dffe2139bcca1ce4050a3102", OggLengths(package, package.Addons[0], out int count));
            Assert.Equal(13, count);
            return true;
        });
    }

    [VoiceFact]
    public void TheVoicesLengthsAreLibvorbisfiles()
    {
        TestAddons.WithVoice(package =>
        {
            Assert.Equal("76f5a61bfe52abfe7eced12ca79f5332aa5cf0d513ada05521e0aed3dd442935", OggLengths(package, package.Addons[0], out int count));
            Assert.Equal(2_218, count);
            return true;
        });
    }

    private static string Digest(IEnumerable<string?> values) =>
        Golden.Sha256(Encoding.UTF8.GetBytes(string.Join("\n", values.Select(v => v ?? ""))));

    [VoiceFact]
    public void EveryVoicedConversationReadsAsUqmReadsIt()
    {
        var recorded = Golden.Load("conversations-voiced").GetProperty("conversations");
        TestAddons.WithVoice(package =>
        {
            Assert.Equal("3dovoice", package.Addons.Single().Name);
            var ids = package.Addons[0].Resources.Values.Where(r => r.Type == "CONVERSATION").Select(r => r.Id).ToList();
            Assert.Equal(27, ids.Count);
            Assert.Equal(ids.Order(StringComparer.Ordinal), recorded.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal));
            foreach (string id in ids)
            {
                var want = recorded.GetProperty(id);
                Assert.Equal(want.GetProperty("value").GetString(), package.Resource(id).Value);
                var c = Conversation.Load(package, id);
                Assert.True(want.GetProperty("entries").GetInt32() == c.Count, $"{id}: {c.Count} entries");
                Assert.True(want.GetProperty("has_timestamps").GetBoolean() == c.HasTimeStamps, $"{id}: timestamps");
                Assert.True(want.GetProperty("has_clips").GetBoolean() == c.Entries.Any(e => e.ClipPath is not null), $"{id}: clips");
                Assert.True(want.GetProperty("clips").GetInt32() == c.Entries.Count(e => e.ClipPath is not null), $"{id}: clips");
                Assert.True(want.GetProperty("timestamped").GetInt32() == c.Entries.Count(e => e.TimeStamps is not null), $"{id}: timestamped");
                Assert.True(want.GetProperty("names_sha256").GetString() == Digest(c.Entries.Select(e => e.Name)), $"{id}: names");
                Assert.True(want.GetProperty("clips_sha256").GetString() == Digest(c.Entries.Select(e => e.ClipPath)), $"{id}: clip paths");
                Assert.True(want.GetProperty("timestamps_sha256").GetString() == Digest(c.Entries.Select(e => e.TimeStamps)), $"{id}: the timestamps");
            }
            return true;
        });
    }

    [VoiceFact]
    public void TheVoicedConversationsKeepTheBaseText()
    {
        // Question 28: the base content's text for everyone, though six
        // races' resources name the voice add-on's own reworded text.
        TestAddons.WithVoice(package =>
        {
            var ids = package.Addons[0].Resources.Values.Where(r => r.Type == "CONVERSATION").ToList();
            Assert.Equal(6, ids.Count(r => r.Value.StartsWith("addons/", StringComparison.Ordinal)));
            TestContent.With(plain =>
            {
                foreach (var r in ids)
                {
                    var voiced = Conversation.Load(package, r.Id);
                    var baseText = Conversation.Load(plain, r.Id);
                    Assert.Null(baseText.VoiceFolder);
                    Assert.Equal(baseText.Entries.Select(e => Convert.ToHexString(e.Raw)), voiced.Entries.Select(e => Convert.ToHexString(e.Raw)));
                    Assert.Equal(baseText.Entries.Select(e => e.Clip), voiced.Entries.Select(e => e.Clip));
                }
            });
            return true;
        });
    }

    [VoiceFact]
    public void TheClipsAreTheVoicePacksButTwenty()
    {
        TestAddons.WithVoice(package =>
        {
            var clips = package.Addons[0].Resources.Values.Where(r => r.Type == "CONVERSATION")
                .SelectMany(r => Conversation.Load(package, r.Id).Entries)
                .Select(e => e.ClipPath).OfType<string>().ToList();
            Assert.Equal(2_249, clips.Count);
            var distinct = clips.ToHashSet();
            Assert.Equal(2_237, distinct.Count);
            // Twenty lines name a clip the pack hasn't (SoundDecoder_Load stands a silent
            // decoder in for a missing file when it's given a length); one clip of the
            // pack's 2,218 no line names.
            Assert.Equal(20, distinct.Count(c => !package.HasFile(c)));
            var oggs = package.Addons[0].Files.Where(f => f.EndsWith(".ogg", StringComparison.Ordinal)).ToList();
            Assert.Equal(2_218, oggs.Count);
            Assert.Single(oggs, f => !distinct.Contains(f));
            return true;
        });
    }
}
