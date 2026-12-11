// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.World;

namespace Crateris.Core.Tests;

/// <summary>
/// The game's own files written whole or not at all, a failed write told
/// and not thrown (audit finding F08: <see cref="SaveFiles"/>, the host's
/// save, the player id and a run's report).
/// </summary>
[Trait("Topic", "world")]
public class SaveFilesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "crateris-savefiles-" + Guid.NewGuid().ToString("N"));

    public SaveFilesTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        foreach (var f in Directory.EnumerateFiles(_dir, "*", SearchOption.AllDirectories))
            File.SetAttributes(f, FileAttributes.Normal);
        if (!OperatingSystem.IsWindows())
            foreach (var d in Directory.EnumerateDirectories(_dir, "*", SearchOption.AllDirectories))
                File.SetUnixFileMode(d, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void AWriteReplacesTheFileWholeAndLeavesNoTemporaryFile()
    {
        string path = Path.Combine(_dir, "a", "b", "save.json");   // the folders made
        Assert.True(SaveFiles.TryWrite(path, "first", out string? error));
        Assert.Null(error);
        Assert.True(SaveFiles.TryWrite(path, "second", out _));
        Assert.Equal("second", File.ReadAllText(path));
        Assert.Equal(new[] { "save.json" }, Directory.GetFiles(Path.GetDirectoryName(path)!).Select(Path.GetFileName));
    }

    [Fact]
    public void ABareFileNameIsWrittenInTheWorkingFolder()
    {
        // --save name.json: Path.GetDirectoryName gives "", which Directory.CreateDirectory refused. (The working
        // folder isn't changed: tests run in parallel.)
        string name = "crateris-bare-" + Guid.NewGuid().ToString("N") + ".json";
        Assert.Equal("", Path.GetDirectoryName(name));
        try
        {
            Assert.True(SaveFiles.TryWrite(name, "{}", out string? error), error);
            Assert.Equal("{}", File.ReadAllText(Path.Combine(Environment.CurrentDirectory, name)));
        }
        finally
        {
            File.Delete(name);
        }
    }

    [Fact]
    public void AWriteThatFailsIsToldAndLeavesTheOldFileAsItWas()
    {
        if (OperatingSystem.IsWindows())
            return;
        string folder = Path.Combine(_dir, "locked");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "save.json");
        Assert.True(SaveFiles.TryWrite(path, "old", out _));
        File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);   // read-only folder
        if (Environment.UserName == "root")
            return;   // root writes anyway
        Assert.False(SaveFiles.TryWrite(path, "new", out string? error));
        Assert.False(string.IsNullOrEmpty(error));
        Assert.Equal("old", File.ReadAllText(path));
        Assert.Equal(new[] { "save.json" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        // A path that's a folder fails the same way, told.
        Assert.False(SaveFiles.TryWrite(_dir, "x", out error));
        Assert.NotNull(error);
    }

    [Fact]
    public void AnEmptyOrMissingFileReadsAsNothingAndAnUnreadableOneSaysSo()
    {
        string path = Path.Combine(_dir, "player-id.txt");
        Assert.True(SaveFiles.TryRead(path, out string? text));
        Assert.Null(text);
        File.WriteAllText(path, "  \n");
        Assert.True(SaveFiles.TryRead(path, out text));
        Assert.Null(text);   // an empty player id is never used: a new one is made
        File.WriteAllText(path, " abc \n");
        Assert.True(SaveFiles.TryRead(path, out text));
        Assert.Equal("abc", text);
        // There but unreadable (here no permission to read it): false, so the caller doesn't write over it.
        if (OperatingSystem.IsWindows() || Environment.UserName == "root")
            return;
        File.SetUnixFileMode(path, UnixFileMode.None);
        Assert.False(SaveFiles.TryRead(path, out text));
        Assert.Null(text);
        File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }
}
