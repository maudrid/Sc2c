// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json.Nodes;
using Crateris.Core.Data;
using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The saves' folder (stage 6a item 1, <see cref="SaveSlots"/>): UQM's 50
/// slots listed by their summaries, a slot that won't read empty; the
/// autosaves one a game, the newest three games' kept.
/// </summary>
[Trait("Topic", "world")]
public class SaveSlotsTests : IDisposable
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "crateris-saveslots-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    private static GameWorld NewWorld() => GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir), "h", "Host");

    private static string Save(GameWorld world, string name = "", DateTime? at = null) => HostSave.ToJson(world, null, name, at);

    private static DateTime At(int minute) => new(2026, 12, 12, 10, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void TheFilesAreNamedBySlotAndGame()
    {
        var slots = new SaveSlots(_dir);
        Assert.Equal(Path.Combine(_dir, "slot-00.json"), slots.SlotPath(0));
        Assert.Equal(Path.Combine(_dir, "slot-49.json"), slots.SlotPath(49));
        Assert.Throws<ArgumentOutOfRangeException>(() => slots.SlotPath(50));
        Assert.Throws<ArgumentOutOfRangeException>(() => slots.SlotPath(-1));
        Assert.Equal(Path.Combine(_dir, "auto-abc_1-2.json"), slots.AutosavePath("abc_1-2"));
        foreach (string bad in new[] { "", "../x", "a b", "a.json", new string('a', 65) })
            Assert.Throws<ArgumentException>(() => slots.AutosavePath(bad));
    }

    [Fact]
    public void AMissingFolderHasFiftyEmptySlotsAndNoAutosaves()
    {
        var slots = new SaveSlots(Path.Combine(_dir, "none"));
        Assert.Equal(50, slots.ListSlots().Count);
        Assert.All(slots.ListSlots(), Assert.Null);
        Assert.Empty(slots.ListAutosaves());
        Assert.Null(slots.NewestAutosavePath());
    }

    [Fact]
    public void ASlotThatWontReadIsListedAsEmpty()
    {
        var slots = new SaveSlots(_dir);
        var world = NewWorld();
        string json = Save(world, "Kept");
        Assert.True(slots.TryWriteSlot(3, json, out string? error), error);
        // Damaged, empty, cut, of another version, not JSON at all: each listed empty, none throwing.
        Directory.CreateDirectory(_dir);
        File.WriteAllText(slots.SlotPath(7), "{ damaged");
        File.WriteAllText(slots.SlotPath(8), "");
        File.WriteAllText(slots.SlotPath(9), json[..(json.Length / 50)]);
        var node = JsonNode.Parse(json)!;
        node["version"] = HostSave.Version - 1;
        File.WriteAllText(slots.SlotPath(10), node.ToJsonString());
        File.WriteAllBytes(slots.SlotPath(11), new byte[] { 0xFF, 0xFE, 0x00, 0x01 });
        Directory.CreateDirectory(slots.SlotPath(12));   // a folder where the file would be
        var list = slots.ListSlots();
        Assert.Equal(50, list.Count);
        Assert.Equal(new[] { 3 }, Enumerable.Range(0, 50).Where(i => list[i] is not null));
        Assert.Equal(("Kept", world.GameId), (list[3]!.Name, list[3]!.GameId));
        Assert.Equal("Kept", slots.SlotSummary(3)?.Name);
        Assert.Null(slots.SlotSummary(7));
        // Read back whole, to load.
        Assert.True(SaveSlots.TryRead(slots.SlotPath(3), out string? text, out _));
        Assert.Equal(json, text);
        Assert.Equal(world.GameId, HostSave.FromJson(text!).GameId);
        Assert.False(SaveSlots.TryRead(slots.SlotPath(20), out text, out error));
        Assert.Null(text);
        Assert.Equal("There's no such file.", error);
        // A slot written again is replaced whole.
        Assert.True(slots.TryWriteSlot(3, Save(world, "Again"), out _));
        Assert.Equal("Again", slots.SlotSummary(3)?.Name);
        Assert.Equal(new[] { "slot-03.json", "slot-07.json", "slot-08.json", "slot-09.json", "slot-10.json", "slot-11.json", "slot-12.json" },
            Directory.GetFileSystemEntries(_dir).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheNewestThreeGamesAutosavesAreKept()
    {
        var slots = new SaveSlots(_dir);
        var games = Enumerable.Range(0, 5).Select(_ => NewWorld()).ToList();
        for (int i = 0; i < 5; ++i)
            Assert.True(slots.TryWriteAutosave(games[i].GameId, Save(games[i], at: At(i)), out string? error), error);
        // Games 2, 3 and 4 kept, newest first.
        Assert.Equal(new[] { 4, 3, 2 }.Select(i => games[i].GameId), slots.ListAutosaves().Select(a => a.GameId));
        Assert.Equal(new[] { 4, 3, 2 }.Select(i => games[i].GameId), slots.ListAutosaves().Select(a => a.Summary.GameId));
        Assert.Equal(slots.AutosavePath(games[4].GameId), slots.NewestAutosavePath());
        Assert.Equal(3, Directory.GetFiles(_dir).Length);
        // A game's next autosave replaces its own: still one file a game, and it's the newest now.
        Assert.True(slots.TryWriteAutosave(games[2].GameId, Save(games[2], at: At(10)), out _));
        Assert.Equal(new[] { 2, 4, 3 }.Select(i => games[i].GameId), slots.ListAutosaves().Select(a => a.GameId));
        Assert.Equal(3, Directory.GetFiles(_dir).Length);
    }

    [Fact]
    public void TheAutosaveJustWrittenIsNeverDeleted()
    {
        var slots = new SaveSlots(_dir);
        var games = Enumerable.Range(0, 4).Select(_ => NewWorld()).ToList();
        for (int i = 0; i < 3; ++i)
            slots.TryWriteAutosave(games[i].GameId, Save(games[i], at: At(20 + i)), out _);
        // Saved "before" every other (a clock set back): kept, with the newest two others.
        Assert.True(slots.TryWriteAutosave(games[3].GameId, Save(games[3], at: At(0)), out _));
        Assert.Equal(new[] { 2, 1, 3 }.Select(i => games[i].GameId), slots.ListAutosaves().Select(a => a.GameId));
        // One with no time (none given) is kept too, ordered by its file's time.
        var untimed = NewWorld();
        Assert.True(slots.TryWriteAutosave(untimed.GameId, Save(untimed), out _));
        Assert.Contains(untimed.GameId, slots.ListAutosaves().Select(a => a.GameId));
        Assert.Equal(3, slots.ListAutosaves().Count);
    }

    [Fact]
    public void AnAutosaveThatWontReadIsntListedButIsTheNewestToStartFromAndIsPrunedByItsFilesTime()
    {
        var slots = new SaveSlots(_dir);
        var world = NewWorld();
        slots.TryWriteAutosave(world.GameId, Save(world, at: At(0)), out _);
        Directory.CreateDirectory(_dir);
        string damaged = Path.Combine(_dir, "auto-damaged.json");
        File.WriteAllText(damaged, "{ damaged");
        File.SetLastWriteTimeUtc(damaged, At(30));
        File.WriteAllText(Path.Combine(_dir, "auto-x.json.20261212-101010.bad"), "kept aside");   // not an autosave
        File.WriteAllText(Path.Combine(_dir, "other.json"), Save(NewWorld(), at: At(40)));   // nor this
        Assert.Equal(new[] { world.GameId }, slots.ListAutosaves().Select(a => a.GameId));
        Assert.Equal(damaged, slots.NewestAutosavePath());   // the start's: its error flow says why it won't load
        // Older games come and go by the times: the damaged one is pruned when three newer are written.
        foreach (int minute in new[] { 31, 32, 33 })
        {
            var g = NewWorld();
            slots.TryWriteAutosave(g.GameId, Save(g, at: At(minute)), out _);
        }
        Assert.False(File.Exists(damaged));
        Assert.False(File.Exists(slots.AutosavePath(world.GameId)));
        Assert.True(File.Exists(Path.Combine(_dir, "auto-x.json.20261212-101010.bad")));
        Assert.True(File.Exists(Path.Combine(_dir, "other.json")));
    }

    [Fact]
    public void AnAutosaveThatCantBeWrittenSaysWhyAndDeletesNothing()
    {
        var slots = new SaveSlots(_dir);
        var games = Enumerable.Range(0, 4).Select(_ => NewWorld()).ToList();
        for (int i = 0; i < 3; ++i)
            slots.TryWriteAutosave(games[i].GameId, Save(games[i], at: At(i)), out _);
        Directory.CreateDirectory(slots.AutosavePath(games[3].GameId));   // a folder in the file's way
        Assert.False(slots.TryWriteAutosave(games[3].GameId, Save(games[3], at: At(9)), out string? error));
        Assert.NotNull(error);
        Assert.Equal(3, slots.ListAutosaves().Count);
    }
}
