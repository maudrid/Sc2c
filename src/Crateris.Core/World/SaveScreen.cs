// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/gameopt.c PickGame,
// DoPickGame, SaveLoadGame and NameSaveGame; save.c SaveProblem),
// Copyright Paul Reiche, Fred Ford and Toys for Bob, Inc. 1992-2002, and
// the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Session;
using Crateris.Core.Systems;

namespace Crateris.Core.World;

/// <summary>
/// The keys the save/load screen takes: the menu keys, and the text
/// entry's while a save is named. <see cref="Cancel"/> is KEY_MENU_CANCEL
/// alone (it leaves the list; naming, nothing), <see cref="Escape"/> is
/// Escape (KEY_MENU_CANCEL and KEY_MENU_EDIT_CANCEL: it leaves the list,
/// and gives up the naming).
/// </summary>
public enum SaveKey { Up, Down, Left, Right, PageUp, PageDown, Select, Cancel, Escape, Home, End, Delete, Backspace }

/// <summary>Where the save/load screen is.</summary>
public enum SaveScreenState
{
    /// <summary>The list of slots (DoPickGame).</summary>
    List,
    /// <summary>The slot's name being typed (NameSaveGame).</summary>
    Naming,
    /// <summary>"Saving . . ." up: the save is to be written (<see cref="SaveScreen.Saved"/> says how it went).</summary>
    Saving,
    /// <summary>"Loading . . ." up: the save is to be loaded (<see cref="SaveScreen.Loaded"/> says how it went).</summary>
    Loading,
    /// <summary>"Unable to save game!" up, until a key (SaveProblem).</summary>
    Problem,
    /// <summary>The screen is gone (<see cref="SaveScreen.Success"/>: a save made or a game loaded).</summary>
    Closed,
}

/// <summary>What a key, or a save's or load's end, did on the save/load screen.</summary>
public enum SaveScreenResult
{
    /// <summary>Nothing.</summary>
    None,
    /// <summary>The cursor moved to another slot (the summary and the list drawn afresh).</summary>
    Moved,
    /// <summary>MENU_SOUND_FAILURE: loading an empty slot; a character that doesn't fit the name or its box.</summary>
    Refused,
    /// <summary>A slot picked to save in: its name is being typed, from its old one.</summary>
    Naming,
    /// <summary>The name changed (its line drawn afresh).</summary>
    NameChanged,
    /// <summary>The name is done: "Saving . . ." is up and the save is to be written (<see cref="SaveScreen.Saved"/>).</summary>
    Save,
    /// <summary>A save picked to load: "Loading . . ." is up and it's to be loaded (<see cref="SaveScreen.Loaded"/>).</summary>
    Load,
    /// <summary>The save failed: "Unable to save game!" is up until a key.</summary>
    Problem,
    /// <summary>Back to the list, the slots read again (a naming given up, the save problem's key, a failed load).</summary>
    BackToList,
    /// <summary>The screen is gone: given up, or the save or load done (<see cref="SaveScreen.Success"/>).</summary>
    Closed,
}

/// <summary>
/// The save/load screen (stage 6a item 2): UQM's PickGame (gameopt.c),
/// what it does with each key, without its drawing. It opens on the last
/// slot used, or at the top of its list; Up, Down, Left, Right, PageUp and PageDown move as DoPickGame
/// moves (<see cref="SaveCursor"/>, the Load screen's list with the autosaves
/// above slot 0); Select on a slot to save in, or on a save to load,
/// makes it the last slot used and goes on (loading an empty slot is
/// refused, nothing drawn); Cancel and Escape leave. Saving, the slot's
/// name is typed in place from its old one (<see cref="TextEntry"/>, at
/// most <see cref="SaveSummary.MaxNameBytes"/> bytes, and no wider than
/// its box: <see cref="NameChanged"/>); Escape gives it up, back to the
/// list; Select puts "Saving . . ." up for the save to be written. A save
/// that fails puts "Unable to save game!" up until a key, then the list
/// again, read afresh; a failed load goes back to the list too.
/// </summary>
public sealed class SaveScreen
{
    /// <summary>SAVE_NAME_SIZE: the name's buffer, with its NUL (tes.MaxSize).</summary>
    public const int NameSize = SaveSummary.MaxNameBytes + 1;

    private IReadOnlyList<SaveSummary?> _slots;
    private IReadOnlyList<SaveSummary> _autosaves;

    /// <param name="saving">The Save screen; else the Load screen.</param>
    /// <param name="lastUsed">The last slot used (lastUsedSlot): where the cursor starts. None picked yet, or an autosave that isn't in the list (the Save screen's has none): the list's top, slot 0 or the newest autosave.</param>
    /// <param name="slots">The 50 slots' summaries (null an empty slot).</param>
    /// <param name="autosaves">The autosaves, newest first: the top of the Load screen's list (none on the Save screen).</param>
    /// <param name="joystick">The joystick alphabet for naming.</param>
    /// <param name="lastUsedGame">The game of the autosave last used (<see cref="LastUsedGame"/>), which finds it in a list it has moved in since; null goes by its place.</param>
    public SaveScreen(bool saving, SavePick? lastUsed, IReadOnlyList<SaveSummary?> slots, IReadOnlyList<SaveSummary>? autosaves,
        JoystickAlphabet? joystick, string? lastUsedGame = null)
    {
        Saving = saving;
        _slots = Check(slots);
        _autosaves = saving ? Array.Empty<SaveSummary>() : autosaves ?? Array.Empty<SaveSummary>();
        Joystick = joystick;
        if (lastUsed is { Autosave: true } && lastUsedGame is not null)
            lastUsed = EntryOf(lastUsedGame) is int entry ? SavePick.AutosaveEntry(entry) : null;
        LastUsed = lastUsed is { } last && Valid(last) ? last : null;
        LastUsedGame = LastUsed is { Autosave: true } auto ? _autosaves[auto.Index].GameId : null;
        Cursor = LastUsed ?? SaveCursor.At(0, _autosaves.Count);
    }

    private static IReadOnlyList<SaveSummary?> Check(IReadOnlyList<SaveSummary?> slots) =>
        slots.Count == SaveSlots.SlotCount ? slots
        : throw new ArgumentException($"{slots.Count} slots, not {SaveSlots.SlotCount}", nameof(slots));

    // Where a game's autosave is in the list, or null.
    private int? EntryOf(string game)
    {
        int entry = _autosaves.TakeWhile(a => a.GameId != game).Count();
        return entry < _autosaves.Count ? entry : null;
    }

    private bool Valid(SavePick p) =>
        p.Autosave ? p.Index >= 0 && p.Index < _autosaves.Count : p.Index is >= 0 and < SaveSlots.SlotCount;

    public bool Saving { get; }

    public JoystickAlphabet? Joystick { get; }

    public SaveScreenState State { get; private set; } = SaveScreenState.List;

    /// <summary>Where the cursor is (MenuState.CurState).</summary>
    public SavePick Cursor { get; private set; }

    /// <summary>lastUsedSlot: the slot last picked (to save in or load), where the next screen opens; null for none.</summary>
    public SavePick? LastUsed { get; private set; }

    /// <summary>The game of the autosave last used, null for a slot: the autosaves are listed newest first, so an autosave's place changes as games are saved.</summary>
    public string? LastUsedGame { get; private set; }

    /// <summary>The slots' summaries as last read (null an empty slot).</summary>
    public IReadOnlyList<SaveSummary?> Slots => _slots;

    /// <summary>The autosaves as last read, newest first (none on the Save screen).</summary>
    public IReadOnlyList<SaveSummary> Autosaves => _autosaves;

    /// <summary>The summary at <paramref name="pick"/> (null an empty slot).</summary>
    public SaveSummary? At(SavePick pick) => pick.Autosave ? _autosaves[pick.Index] : _slots[pick.Index];

    /// <summary>The summary at the cursor.</summary>
    public SaveSummary? Selected => At(Cursor);

    /// <summary>The name being typed, while <see cref="SaveScreenState.Naming"/> (and as it was typed after).</summary>
    public TextEntry? Name { get; private set; }

    /// <summary>
    /// The name's change callback (DrawSaveNameString in its editing state):
    /// false refuses the change (wider than the slot's box). Set before a
    /// slot is picked to save in.
    /// </summary>
    public Func<TextEntry, bool>? NameChanged { get; set; }

    /// <summary>Whether the screen closed with a save made or a game to load (PickGame's success).</summary>
    public bool Success { get; private set; }

    private readonly List<MenuSound> _sounds = new();

    // The pair in force: PickGame's, set once as the screen opens (gameopt.c:1217), until a naming ends, given up or
    // done: NameSaveGame then sets the arrows' and select's (gameopt.c:524), and the page keys are silent till the
    // screen closes. Select's success is played by what it does either way (UQM's twice at once then: heard as one).
    private MenuPair _pair = MenuPair.SaveList;

    /// <summary>
    /// The menu sounds the last key played, in order (stage 6c item 7):
    /// the list's pair, which stays while a name is typed (the arrows and
    /// page keys move, <see cref="MenuPair.SaveList"/>; the arrows alone
    /// once a naming has ended on this screen); select's own:
    /// success on a slot to save in or a save to load, and once the name is
    /// done, failure on an empty slot; and one failure for each character
    /// or change the name refuses. "Unable to save game!" and the waits have none.
    /// </summary>
    public IReadOnlyList<MenuSound> Sounds => _sounds;

    /// <summary>A key (and the characters typed with it, for the name), as UQM's input takes a frame's.</summary>
    public SaveScreenResult Press(SaveKey? key, string? typed = null)
    {
        _sounds.Clear();
        if (State is SaveScreenState.List or SaveScreenState.Naming && _pair.Of(TextKeyOf(key)) is { } moved)
            _sounds.Add(moved);
        switch (State)
        {
            case SaveScreenState.List:
                return key is SaveKey k ? ListKey(k) : SaveScreenResult.None;
            case SaveScreenState.Naming:
                return NameKey(key, typed);
            case SaveScreenState.Problem:
                // WaitForAnyButton: any key takes the message down, and the list is read and drawn afresh.
                if (key is null && string.IsNullOrEmpty(typed))
                    return SaveScreenResult.None;
                State = SaveScreenState.List;
                return SaveScreenResult.BackToList;
            default:
                return SaveScreenResult.None;
        }
    }

    private SaveScreenResult ListKey(SaveKey key)
    {
        switch (key)
        {
            case SaveKey.Cancel or SaveKey.Escape:
                Success = false;
                State = SaveScreenState.Closed;
                return SaveScreenResult.Closed;
            case SaveKey.Select:
                if (!Saving && Selected is null)
                {
                    _sounds.Add(MenuSound.Failure);
                    return SaveScreenResult.Refused;   // an empty slot: MENU_SOUND_FAILURE, nothing drawn
                }
                _sounds.Add(MenuSound.Success);
                LastUsed = Cursor;
                LastUsedGame = Cursor.Autosave ? Selected?.GameId : null;
                if (!Saving)
                {
                    State = SaveScreenState.Loading;
                    return SaveScreenResult.Load;
                }
                // Initialize the save name with whatever name is there already.
                Name = new TextEntry(SaveSummary.FitName(Selected?.Name ?? ""), NameSize, Joystick) { Changed = NameChanged };
                State = SaveScreenState.Naming;
                return SaveScreenResult.Naming;
        }
        MenuKey? menu = key switch
        {
            SaveKey.Up => MenuKey.Up,
            SaveKey.Down => MenuKey.Down,
            SaveKey.Left => MenuKey.Left,
            SaveKey.Right => MenuKey.Right,
            SaveKey.PageUp => MenuKey.PageUp,
            SaveKey.PageDown => MenuKey.PageDown,
            _ => null,
        };
        if (menu is not MenuKey m)
            return SaveScreenResult.None;
        var to = SaveCursor.Move(Cursor, m, _autosaves.Count);
        if (to == Cursor)
            return SaveScreenResult.None;
        Cursor = to;
        return SaveScreenResult.Moved;
    }

    private SaveScreenResult NameKey(SaveKey? key, string? typed)
    {
        var step = Name!.Step(typed, TextKeyOf(key));
        for (int i = 0; i < Name.Refusals; ++i)
            _sounds.Add(MenuSound.Failure);
        if ((step & (TextEntryStep.Done | TextEntryStep.Cancelled)) != 0)
            _pair = MenuPair.Menu with { Success = MenuKeys.None };
        if ((step & TextEntryStep.Done) != 0)
        {
            _sounds.Add(MenuSound.Success);   // SaveLoadGame, NameSaveGame's name taken
            State = SaveScreenState.Saving;
            return SaveScreenResult.Save;
        }
        if ((step & TextEntryStep.Cancelled) != 0)
        {   // the naming given up: no save problem, the list read and drawn afresh
            State = SaveScreenState.List;
            return SaveScreenResult.BackToList;
        }
        if ((step & TextEntryStep.Changed) != 0)
            return SaveScreenResult.NameChanged;
        return (step & TextEntryStep.Refused) != 0 ? SaveScreenResult.Refused : SaveScreenResult.None;
    }

    private static TextKey? TextKeyOf(SaveKey? key) => key switch
    {
        SaveKey.Up => TextKey.Up,
        SaveKey.Down => TextKey.Down,
        SaveKey.Left => TextKey.Left,
        SaveKey.Right => TextKey.Right,
        SaveKey.PageUp => TextKey.PageUp,
        SaveKey.PageDown => TextKey.PageDown,
        SaveKey.Home => TextKey.Home,
        SaveKey.End => TextKey.End,
        SaveKey.Delete => TextKey.Delete,
        SaveKey.Backspace => TextKey.Backspace,
        SaveKey.Select => TextKey.Select,
        SaveKey.Escape => TextKey.Cancel,
        _ => null,   // KEY_MENU_CANCEL alone does nothing while a name is typed
    };

    /// <summary>The slot being saved in or loaded, and the name typed for a save.</summary>
    public (SavePick Pick, string Name) Pending => (LastUsed ?? Cursor, Name?.Text ?? "");

    /// <summary>
    /// How the save went: written, the screen closes; failed, "Unable to save
    /// game!" is up until a key (<see cref="Press"/>), then the list, read
    /// afresh (<see cref="Reload"/>).
    /// </summary>
    public SaveScreenResult Saved(bool ok)
    {
        if (State != SaveScreenState.Saving)
            throw new InvalidOperationException($"no save going ({State})");
        if (ok)
        {
            Success = true;
            State = SaveScreenState.Closed;
            return SaveScreenResult.Closed;
        }
        State = SaveScreenState.Problem;
        return SaveScreenResult.Problem;
    }

    /// <summary>How the load went: loaded, the screen closes; failed, back to the list, read afresh.</summary>
    public SaveScreenResult Loaded(bool ok)
    {
        if (State != SaveScreenState.Loading)
            throw new InvalidOperationException($"no load going ({State})");
        if (ok)
        {
            Success = true;
            State = SaveScreenState.Closed;
            return SaveScreenResult.Closed;
        }
        State = SaveScreenState.List;
        return SaveScreenResult.BackToList;
    }

    /// <summary>
    /// LoadGameDescriptions: the slots (and the autosaves) read afresh. The
    /// cursor stays on its slot, or on its game's autosave wherever that is
    /// now; that gone, where it was among the autosaves (on the last of them
    /// at most; with none left, on slot 0).
    /// </summary>
    public void Reload(IReadOnlyList<SaveSummary?> slots, IReadOnlyList<SaveSummary>? autosaves)
    {
        string? game = Cursor.Autosave ? Selected!.GameId : null;
        _slots = Check(slots);
        _autosaves = Saving ? Array.Empty<SaveSummary>() : autosaves ?? Array.Empty<SaveSummary>();
        if (game is not null && EntryOf(game) is int entry)
            Cursor = SavePick.AutosaveEntry(entry);
        else if (Cursor.Autosave && !Valid(Cursor))
            Cursor = _autosaves.Count > 0 ? SavePick.AutosaveEntry(_autosaves.Count - 1) : SavePick.Slot(0);
    }
}
