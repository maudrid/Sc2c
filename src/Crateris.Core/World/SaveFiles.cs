// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.World;

/// <summary>
/// Writing the game's own files (the host's save, the settings, a melee
/// team): whole or not at all. The text goes to a temporary file beside the target, which
/// then replaces it, so a crash, a full disk or a power loss mid-write
/// leaves the old file as it was, never a part of the new one; the folder
/// is made first, from the full path (a bare file name is in the working
/// folder). A write that fails is caught and told, not thrown: the game
/// goes on (or quits) with the file unchanged (audit finding F08).
/// </summary>
public static class SaveFiles
{
    /// <summary>
    /// Writes <paramref name="text"/> to <paramref name="path"/> atomically;
    /// false, with the reason in <paramref name="error"/>, if it couldn't be
    /// written (the target then as it was, the temporary file removed).
    /// </summary>
    public static bool TryWrite(string path, string text, out string? error) => TryWrite(path, stream =>
    {
        using var writer = new StreamWriter(stream, leaveOpen: true);
        writer.Write(text);
    }, out error);

    /// <summary>The same with bytes (a melee team's file).</summary>
    public static bool TryWrite(string path, byte[] data, out string? error) => TryWrite(path, stream => stream.Write(data), out error);

    private static bool TryWrite(string path, Action<Stream> write, out string? error)
    {
        string? temp = null;
        try
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            temp = full + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temp, full, overwrite: true);
            error = null;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error = e.Message;
            try
            {
                if (temp is not null && File.Exists(temp))
                    File.Delete(temp);
            }
            catch (Exception e2) when (e2 is IOException or UnauthorizedAccessException)
            {
                // The temporary file stays; the target is as it was.
            }
            return false;
        }
    }

    /// <summary>
    /// The text of a file, trimmed, in <paramref name="text"/>: null if it's
    /// missing or empty (the player id: made again, never an empty id).
    /// False if it's there but can't be read (another program holding it):
    /// then it mustn't be written over, the player's id being in it.
    /// </summary>
    public static bool TryRead(string path, out string? text)
    {
        text = null;
        try
        {
            if (!File.Exists(path))
                return true;
            string read = File.ReadAllText(path).Trim();
            text = read.Length == 0 ? null : read;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
