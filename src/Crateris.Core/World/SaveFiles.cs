// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

namespace Crateris.Core.World;

/// <summary>
/// Writing the game's own files (the host's save, the player id): whole or
/// not at all. The text goes to a temporary file beside the target, which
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
    public static bool TryWrite(string path, string text, out string? error)
    {
        string? temp = null;
        try
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            temp = full + ".tmp";
            using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream))
            {
                writer.Write(text);
                writer.Flush();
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
    /// The text of a file, trimmed; null if it's missing, empty or can't be
    /// read (the player id: an empty or unreadable file is made again, never
    /// an empty id).
    /// </summary>
    public static string? ReadTrimmed(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;
            string text = File.ReadAllText(path).Trim();
            return text.Length == 0 ? null : text;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
