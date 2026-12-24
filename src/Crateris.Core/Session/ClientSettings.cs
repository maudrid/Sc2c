// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// The keys follow The Ur-Quan Masters 0.8.0 (content/uqm.key's flight
// controls; src/libs/input/sdl/input.c RebindInputState), Copyright Paul
// Reiche, Fred Ford and the UQM contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Combat;
using Crateris.Core.Hyperspace;
using Crateris.Core.Melee;
using Crateris.Core.Net;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>
/// The flight and battle controls a player can rebind (UQM's flight controls,
/// uqm.key's up, down, left, right, weapon, special and escape). "Down" only
/// moves the cursor of Super Melee's picks (pickmele.c's BATTLE_DOWN, stage
/// 6d item 5); a ship has nothing for it, so <see cref="FlightKeys.Read(Func{FlightControl, bool}, bool, bool)"/> leaves it out.
/// </summary>
public enum FlightControl { Thrust, Down, Left, Right, Weapon, Special, Escape }

/// <summary>
/// The keys of the flight and battle controls (stage 6a item 7): up to
/// <see cref="Slots"/> keys a control, each by the name the client's
/// keyboard gives it (Godot's key names: "Up", "Enter", "Ctrl", "Kp 8", "W").
/// A key is one control's at most: binding it to one takes it from any
/// other. The port's own keys (<see cref="Reserved"/>) can't be bound.
/// A player has a set of them; the second player at a keyboard (Super Melee's,
/// stage 6d item 9) another, which may have the first one's keys too, as
/// UQM's templates may: such a key is both players'. Immutable; compared by value.
/// </summary>
public sealed class FlightKeys : IEquatable<FlightKeys>
{
    /// <summary>The keys a control may have (UQM's two, MAX_FLIGHT_ALTERNATES; the port's three: its weapon has Enter, Space and Ctrl).</summary>
    public const int Slots = 3;

    /// <summary>The controls, in the Setup page's order.</summary>
    public static readonly IReadOnlyList<FlightControl> Controls =
        new[]
        {
            FlightControl.Thrust, FlightControl.Down, FlightControl.Left, FlightControl.Right, FlightControl.Weapon,
            FlightControl.Special, FlightControl.Escape,
        };

    /// <summary>
    /// The keys the port keeps for itself, which no control may have: F1 (the
    /// about screen), F3 (the debug text), F10 ("Really Quit?"), F11 (fullscreen), P and Pause
    /// (the host's pause), T (the giving screen). (F2 and F3 renamed at the
    /// starbase until the in-game Settings took renaming over, stage 6a item 8.)
    /// </summary>
    public static readonly IReadOnlyList<string> Reserved = new[] { "F1", "F3", "F10", "F11", "P", "Pause", "T" };

    /// <summary>
    /// The port's keys as they were before Setup (stage 6a item 7): the
    /// arrows, Enter, Space and Ctrl the weapon (in flight the action key),
    /// Shift the special and Escape the retreat (a lander's take-off); the
    /// Down arrow the picks' "down" (stage 6d item 5, as uqm.key's).
    /// </summary>
    public static readonly FlightKeys Defaults = new(new[]
    {
        new[] { "Up" }, new[] { "Down" }, new[] { "Left" }, new[] { "Right" }, new[] { "Enter", "Space", "Ctrl" }, new[] { "Shift" }, new[] { "Escape" },
    });

    /// <summary>
    /// The second player's keys: UQM's second set (uqm.key's "WASD"), W, S, A
    /// and D, V the weapon and B the special, Escape as the first player's.
    /// </summary>
    public static readonly FlightKeys SecondDefaults = new(new[]
    {
        new[] { "W" }, new[] { "S" }, new[] { "A" }, new[] { "D" }, new[] { "V" }, new[] { "B" }, new[] { "Escape" },
    });

    private readonly string[][] _keys;   // by FlightControl; each a list of up to Slots names, no gaps

    private FlightKeys(string[][] keys) => _keys = keys;

    /// <summary>The keys of a control (none, or up to <see cref="Slots"/>), in their slots' order.</summary>
    public IReadOnlyList<string> this[FlightControl control] => _keys[(int)control];

    /// <summary>The key in a control's slot, or null for an empty slot.</summary>
    public string? At(FlightControl control, int slot) => slot < _keys[(int)control].Length ? _keys[(int)control][slot] : null;

    /// <summary>Whether a key is one of the port's own (<see cref="Reserved"/>; names compared as the keyboard's are, case aside).</summary>
    public static bool IsReserved(string key) => Reserved.Any(r => Same(r, key));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>The control a key is bound to, or null.</summary>
    public FlightControl? ControlOf(string key)
    {
        foreach (var c in Controls)
            if (_keys[(int)c].Any(k => Same(k, key)))
                return c;
        return null;
    }

    /// <summary>
    /// The keys with <paramref name="key"/> in a control's slot (a slot past
    /// the control's keys adds it after them), taken from any other slot or
    /// control that had it. A reserved key throws.
    /// </summary>
    public FlightKeys With(FlightControl control, int slot, string key)
    {
        if (slot is < 0 or >= Slots)
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"a slot is 0 to {Slots - 1}");
        if (string.IsNullOrWhiteSpace(key))
            throw new ArgumentException("a key has a name", nameof(key));
        if (IsReserved(key))
            throw new ArgumentException($"{key} is the game's own key", nameof(key));
        var keys = _keys.Select(k => k.ToList()).ToArray();
        var mine = keys[(int)control];
        // The slot marked, the key taken from every place it was, then put in the slot marked.
        const string mark = "\0";
        if (slot < mine.Count)
            mine[slot] = mark;
        else
            mine.Add(mark);
        foreach (var list in keys)
            list.RemoveAll(k => Same(k, key));
        mine[mine.IndexOf(mark)] = key;
        return new FlightKeys(keys.Select(k => k.ToArray()).ToArray());
    }

    /// <summary>The keys with a control's slot cleared (the keys after it move up); an empty slot changes nothing.</summary>
    public FlightKeys Without(FlightControl control, int slot)
    {
        if (slot < 0 || slot >= _keys[(int)control].Length)
            return this;
        var keys = _keys.Select(k => k.ToArray()).ToArray();
        keys[(int)control] = _keys[(int)control].Where((_, i) => i != slot).ToArray();
        return new FlightKeys(keys);
    }

    /// <summary>
    /// The ship's input from the controls held: Thrust, Left and Right; on a
    /// planet's surface and in a battle the weapon fires, Escape retreats (the
    /// lander takes off) and, in a battle, the special; elsewhere the weapon
    /// is the action key.
    /// </summary>
    public static ShipInput Read(Func<FlightControl, bool> held, bool onSurface, bool inBattle)
    {
        var input = ShipInput.None;
        if (held(FlightControl.Left))
            input |= ShipInput.Left;
        if (held(FlightControl.Right))
            input |= ShipInput.Right;
        if (held(FlightControl.Thrust))
            input |= ShipInput.Thrust;
        bool weapon = held(FlightControl.Weapon);
        if (onSurface || inBattle)
        {
            if (weapon)
                input |= ShipInput.Fire;
            if (held(FlightControl.Escape))
                input |= ShipInput.TakeOff;
            if (inBattle && held(FlightControl.Special))
                input |= ShipInput.Special;
        }
        else if (weapon)
            input |= ShipInput.Action;
        return input;
    }

    /// <summary>The ship's input from the keys held, by name (<see cref="Read(Func{FlightControl, bool}, bool, bool)"/>).</summary>
    public ShipInput Read(Func<string, bool> keyHeld, bool onSurface, bool inBattle) =>
        Read(c => _keys[(int)c].Any(keyHeld), onSurface, inBattle);

    /// <summary>
    /// A control's battle key (BATTLE_INPUT_STATE's bit): what a side's picks
    /// and its ship go by in Super Melee (stage 6d item 5).
    /// </summary>
    public static BattleInput BattleKeyOf(FlightControl control) => control switch
    {
        FlightControl.Thrust => BattleInput.Thrust,
        FlightControl.Down => BattleInput.Down,
        FlightControl.Left => BattleInput.Left,
        FlightControl.Right => BattleInput.Right,
        FlightControl.Weapon => BattleInput.Weapon,
        FlightControl.Special => BattleInput.Special,
        _ => BattleInput.Escape,
    };

    /// <summary>
    /// The battle keys a key going down or coming up is, in Super Melee: of
    /// the controls that have it by name (a name <paramref name="isIt"/> says is the key's).
    /// </summary>
    public BattleInput BattleKeysOf(Func<string, bool> isIt) =>
        Controls.Where(c => _keys[(int)c].Any(isIt)).Aggregate(BattleInput.None, (keys, c) => keys | BattleKeyOf(c));

    /// <summary>The keys as the settings file has them: each control's name and its keys.</summary>
    public JsonObject ToJson()
    {
        var o = new JsonObject();
        foreach (var c in Controls)
            o[ControlName(c)] = new JsonArray(_keys[(int)c].Select(k => (JsonNode)JsonValue.Create(k)!).ToArray());
        return o;
    }

    /// <summary>A control's name in the settings file.</summary>
    public static string ControlName(FlightControl control) => control.ToString().ToLowerInvariant();

    /// <summary>
    /// The keys from the settings file's <paramref name="field"/> (a control it doesn't name keeps its
    /// keys of <paramref name="defaults"/>, <see cref="Defaults"/> if null, but for any the file gives another control): an
    /// <see cref="ArgumentException"/> says what's wrong with their shape (not
    /// an object, a control unknown, not a list of names, more than
    /// <see cref="Slots"/>). A key itself that can't be taken is left out,
    /// said in <paramref name="warnings"/>, the rest of the file kept (review
    /// round 1): one the keyboard doesn't know by <paramref name="knownKey"/>,
    /// a reserved key, a key the control has already, a key an earlier control has.
    /// </summary>
    public static FlightKeys FromJson(JsonNode? node, Func<string, bool> knownKey, ICollection<string>? warnings = null,
                                      FlightKeys? defaults = null, string field = "keys")
    {
        if (node is not JsonObject o)
            throw new ArgumentException($"{field} is an object of the controls' keys");
        var given = new string[]?[Controls.Count];
        foreach (var (name, value) in o)
        {
            if (Controls.Where(c => ControlName(c) == name).Select(c => (FlightControl?)c).FirstOrDefault() is not FlightControl control)
                throw new ArgumentException($"{field} has no control \"{name}\" ({string.Join(", ", Controls.Select(ControlName))})");
            if (value is not JsonArray list || list.Count > Slots)
                throw new ArgumentException($"{field}.{name} is a list of up to {Slots} key names");
            var names = new List<string>();
            foreach (var item in list)
            {
                if (item is not JsonValue v || !v.TryGetValue(out string? key) || string.IsNullOrWhiteSpace(key))
                    throw new ArgumentException($"{field}.{name} is a list of key names");
                names.Add(key);
            }
            given[(int)control] = names.ToArray();
        }
        // The file's keys, in the controls' order, each taken once; then the defaults of the controls it doesn't name, but for keys taken.
        var taken = new List<string>();
        var keys = new string[Controls.Count][];
        foreach (var c in Controls)
        {
            if (given[(int)c] is not { } names)
                continue;
            var mine = new List<string>();
            foreach (var key in names)
            {
                string? why = !knownKey(key) ? "isn't a key"
                    : IsReserved(key) ? "is the game's own key"
                    : mine.Any(t => Same(t, key)) ? "is there twice"
                    : taken.Any(t => Same(t, key)) ? "is another control's"
                    : null;
                if (why is not null)
                {
                    warnings?.Add($"{field}.{ControlName(c)}'s \"{key}\" {why}: left out");
                    continue;
                }
                mine.Add(key);
                taken.Add(key);
            }
            keys[(int)c] = mine.ToArray();
        }
        foreach (var c in Controls)
            keys[(int)c] ??= (defaults ?? Defaults)._keys[(int)c].Where(k => !taken.Any(t => Same(t, k))).ToArray();
        return new FlightKeys(keys);
    }

    /// <summary>The controls and their keys as words, for the log and the report.</summary>
    public override string ToString() =>
        string.Join(", ", Controls.Select(c => $"{ControlName(c)} {(_keys[(int)c].Length == 0 ? "-" : string.Join("/", _keys[(int)c]))}"));

    public bool Equals(FlightKeys? other) =>
        other is not null && _keys.Length == other._keys.Length
        && _keys.Zip(other._keys).All(p => p.First.SequenceEqual(p.Second, StringComparer.OrdinalIgnoreCase));

    public override bool Equals(object? obj) => obj is FlightKeys k && Equals(k);

    public override int GetHashCode() => _keys.Sum(k => k.Length);
}

/// <summary>
/// The client's own settings (stage 6a item 7, the stage 6 plan's rule 8),
/// kept in <c>user://settings.json</c> (<see cref="ClientSettingsFile"/>),
/// never sent but the name at a join and the second player's as they take a side with friends there: the display (windowed or fullscreen,
/// the window's scale, the frames a second shown), the flight and battle
/// keys, the player's name and id, the name and keys of a second player at
/// the same keyboard (Super Melee's, stage 6d item 9), the network port and UPnP, the last
/// join's address and port, and the sound (stage 6c item 9, rule 19: UQM's
/// config.musicvol, sfxvol, speechvol, positionalsfx, 3domusic and speech with
/// uqm.c's defaults, and the in-game Settings' Sound and Music, which UQM
/// keeps in its save), and Super Melee's last setup (stage 6d item 1).
/// </summary>
public sealed record ClientSettings
{
    /// <summary>
    /// These settings as a new game starts on them: the in-game Settings'
    /// Sound and Music both on, as UQM's new game has them (globdata.c's
    /// InitGameStructures clears glob_flags); a game loaded or joined keeps
    /// them as they were left.
    /// </summary>
    public ClientSettings ForNewGame() => SoundOn && MusicOn ? this : this with { SoundOn = true, MusicOn = true };

    /// <summary>The window's scales offered, in percent of the game's 960 by 720 (UQM's 320 by 240 three times over).</summary>
    public static readonly IReadOnlyList<int> Scales = new[] { 100, 125, 150, 175, 200 };

    /// <summary>Fullscreen (else windowed).</summary>
    public bool Fullscreen { get; init; }

    /// <summary>The window's size when windowed, in percent of 960 by 720 (one of <see cref="Scales"/>).</summary>
    public int WindowScale { get; init; } = 100;

    /// <summary>The frames a second shown in the window's corner.</summary>
    public bool ShowFps { get; init; }

    /// <summary>The player's name, or null for the system's user name.</summary>
    public string? Name { get; init; }

    /// <summary>The player's id (hosts know a player by it), or null until one is made.</summary>
    public string? PlayerId { get; init; }

    /// <summary>The port a hosted game listens on, and a join's when none is given.</summary>
    public int Port { get; init; } = Protocol.DefaultPort;

    /// <summary>Whether a hosted game asks the router to forward its port (UPnP).</summary>
    public bool Upnp { get; init; } = true;

    /// <summary>The join screen's Host line as the last join left it.</summary>
    public string JoinAddress { get; init; } = "";

    /// <summary>The join screen's Port as the last join left it, or null for <see cref="Port"/>.</summary>
    public int? JoinPort { get; init; }

    /// <summary>A volume's highest, and the step Setup's sliders move by (setupmenu.c: 0 to 100 by 5).</summary>
    public const int MostVolume = 100, VolumeStep = 5;

    /// <summary>The music's volume in percent of UQM's (config.musicvol), 0 to <see cref="MostVolume"/>.</summary>
    public int MusicVolume { get; init; } = MostVolume;

    /// <summary>The effects' volume (config.sfxvol): the battle's, the menus', the lander's and the reports' sounds.</summary>
    public int EffectsVolume { get; init; } = MostVolume;

    /// <summary>The speech's volume (config.speechvol).</summary>
    public int SpeechVolume { get; init; } = MostVolume;

    /// <summary>Positional effects (config.positionalsfx, off by default: question 33).</summary>
    public bool PositionalSound { get; init; }

    /// <summary>The 3DO music preferred when its add-on is there (config.3domusic, on by default), as the program starts.</summary>
    public bool Music3do { get; init; } = true;

    /// <summary>The aliens' lines spoken when the voice add-on is there (config.speech, on by default), as the program starts.</summary>
    public bool Speech { get; init; } = true;

    /// <summary>The in-game Settings' Sound: the effects played (UQM's glob_flags without SOUND_DISABLED).</summary>
    public bool SoundOn { get; init; } = true;

    /// <summary>The in-game Settings' Music: the music played (UQM's glob_flags without MUSIC_DISABLED).</summary>
    public bool MusicOn { get; init; } = true;

    /// <summary>The flight and battle keys.</summary>
    public FlightKeys Keys { get; init; } = FlightKeys.Defaults;

    /// <summary>The name of a second player at this keyboard, in Super Melee, or null for <see cref="MeleePlayer.SecondPlayer"/>.</summary>
    public string? SecondName { get; init; }

    /// <summary>The second player's keys, for the picks and the battle of a melee both of whose sides are played here.</summary>
    public FlightKeys SecondKeys { get; init; } = FlightKeys.SecondDefaults;

    /// <summary>Super Melee's setup as it was last left (UQM's melee.cfg; question 42), or null for the default one (<see cref="MeleeSetup.Default"/>).</summary>
    public MeleeSetup? Melee { get; init; }

    /// <summary>The settings as the file has them.</summary>
    public string ToJson()
    {
        var o = new JsonObject
        {
            ["fullscreen"] = Fullscreen,
            ["window_scale"] = WindowScale,
            ["show_fps"] = ShowFps,
            ["name"] = Name,
            ["id"] = PlayerId,
            ["port"] = Port,
            ["upnp"] = Upnp,
            ["join_address"] = JoinAddress,
            ["join_port"] = JoinPort,
            ["music_volume"] = MusicVolume,
            ["effects_volume"] = EffectsVolume,
            ["speech_volume"] = SpeechVolume,
            ["positional_sound"] = PositionalSound,
            ["music_3do"] = Music3do,
            ["speech"] = Speech,
            ["sound_on"] = SoundOn,
            ["music_on"] = MusicOn,
            ["keys"] = Keys.ToJson(),
            ["second_name"] = SecondName,
            ["second_keys"] = SecondKeys.ToJson(),
            ["melee"] = Melee?.ToJson(),
        };
        return o.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n";
    }

    /// <summary>
    /// The settings a file holds: a field it leaves out has its default (a
    /// field it has that isn't one is ignored). An <see cref="ArgumentException"/>
    /// says what's wrong with a file that isn't settings (not JSON, not an
    /// object, a field of the wrong kind or out of its range, a name or id no
    /// host would take, keys as <see cref="FlightKeys.FromJson"/> refuses).
    /// A key left out is said in <paramref name="warnings"/>, as is a melee
    /// setup that isn't one (<see cref="MeleeSetup.FromJson"/>; none is kept
    /// then, the rest of the file is). An empty name (or only spaces) is no
    /// name: the system's.
    /// </summary>
    /// <param name="knownKey">Whether the keyboard knows a key by that name.</param>
    public static ClientSettings Parse(string text, Func<string, bool> knownKey, ICollection<string>? warnings = null)
    {
        try
        {
            return ParseFields(text, knownKey, warnings);
        }
        catch (InvalidOperationException e)
        {
            throw new ArgumentException($"a text in it isn't Unicode: {e.Message}");   // half a surrogate pair, escaped
        }
    }

    private static ClientSettings ParseFields(string text, Func<string, bool> knownKey, ICollection<string>? warnings)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(text, documentOptions: new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException e)
        {
            throw new ArgumentException($"it isn't JSON: {e.Message}");
        }
        if (root is not JsonObject o)
            throw new ArgumentException("it isn't a JSON object");
        var s = new ClientSettings();
        if (o.TryGetPropertyValue("fullscreen", out var fullscreen))
            s = s with { Fullscreen = Bool(fullscreen, "fullscreen") };
        if (o.TryGetPropertyValue("window_scale", out var scale))
        {
            int v = Int(scale, "window_scale");
            s = Scales.Contains(v) ? s with { WindowScale = v }
                : throw new ArgumentException($"window_scale is one of {string.Join(", ", Scales)}, not {v}");
        }
        if (o.TryGetPropertyValue("show_fps", out var fps))
            s = s with { ShowFps = Bool(fps, "show_fps") };
        if (o.TryGetPropertyValue("name", out var name))
            s = s with { Name = NameOf(name, "name") };
        if (o.TryGetPropertyValue("id", out var id) && id is not null)
        {
            string v = Text(id, "id");
            s = Protocol.PlayerProblem(v, "") is { } problem ? throw new ArgumentException($"id: {problem}") : s with { PlayerId = v };
        }
        if (o.TryGetPropertyValue("port", out var port))
            s = s with { Port = PortOf(port, "port") };
        if (o.TryGetPropertyValue("upnp", out var upnp))
            s = s with { Upnp = Bool(upnp, "upnp") };
        if (o.TryGetPropertyValue("join_address", out var address) && address is not null)
            s = s with { JoinAddress = Text(address, "join_address") };
        if (o.TryGetPropertyValue("join_port", out var joinPort) && joinPort is not null)
            s = s with { JoinPort = PortOf(joinPort, "join_port") };
        if (o.TryGetPropertyValue("music_volume", out var musicVolume))
            s = s with { MusicVolume = Volume(musicVolume, "music_volume") };
        if (o.TryGetPropertyValue("effects_volume", out var effectsVolume))
            s = s with { EffectsVolume = Volume(effectsVolume, "effects_volume") };
        if (o.TryGetPropertyValue("speech_volume", out var speechVolume))
            s = s with { SpeechVolume = Volume(speechVolume, "speech_volume") };
        if (o.TryGetPropertyValue("positional_sound", out var positional))
            s = s with { PositionalSound = Bool(positional, "positional_sound") };
        if (o.TryGetPropertyValue("music_3do", out var music3do))
            s = s with { Music3do = Bool(music3do, "music_3do") };
        if (o.TryGetPropertyValue("speech", out var speech))
            s = s with { Speech = Bool(speech, "speech") };
        if (o.TryGetPropertyValue("sound_on", out var soundOn))
            s = s with { SoundOn = Bool(soundOn, "sound_on") };
        if (o.TryGetPropertyValue("music_on", out var musicOn))
            s = s with { MusicOn = Bool(musicOn, "music_on") };
        if (o.TryGetPropertyValue("keys", out var keys))
            s = s with { Keys = FlightKeys.FromJson(keys, knownKey, warnings) };
        if (o.TryGetPropertyValue("second_name", out var secondName))
            s = s with { SecondName = NameOf(secondName, "second_name") };
        if (o.TryGetPropertyValue("second_keys", out var secondKeys))
            s = s with { SecondKeys = FlightKeys.FromJson(secondKeys, knownKey, warnings, FlightKeys.SecondDefaults, "second_keys") };
        if (o.TryGetPropertyValue("melee", out var melee) && melee is not null)
        {
            try
            {
                s = s with { Melee = MeleeSetup.FromJson(melee, warnings) };
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)   // (the second as in Parse)
            {
                warnings?.Add($"the last melee setup isn't one ({e.Message}): the default setup is used");
            }
        }
        return s;
    }

    private static bool Bool(JsonNode? node, string field) =>
        node is JsonValue v && v.TryGetValue(out bool b) ? b : throw new ArgumentException($"{field} is true or false");

    private static int Int(JsonNode? node, string field) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue(out int i) ? i
            : throw new ArgumentException($"{field} is a whole number");

    private static string Text(JsonNode node, string field) =>
        node is JsonValue v && v.TryGetValue(out string? t) ? t : throw new ArgumentException($"{field} is a string or null");

    // A player's name, or null for none: an empty one, or only spaces, is none.
    private static string? NameOf(JsonNode? node, string field)
    {
        string? name = node is null ? null : Text(node, field);
        if (string.IsNullOrWhiteSpace(name))
            return null;
        return Protocol.PlayerProblem("x", name) is { } problem ? throw new ArgumentException($"{field}: {problem}") : name;
    }

    private static int Volume(JsonNode? node, string field)
    {
        int v = Int(node, field);
        return v is >= 0 and <= MostVolume ? v : throw new ArgumentException($"{field} is a volume, 0 to {MostVolume}, not {v}");
    }

    private static int PortOf(JsonNode? node, string field)
    {
        int v = Int(node, field);
        return v is >= 1 and <= 65535 ? v : throw new ArgumentException($"{field} is a port, 1 to 65535, not {v}");
    }
}

/// <summary>
/// The settings file (<c>user://settings.json</c>, or --settings FILE): read
/// once as the program starts. A file that isn't there gives the defaults;
/// one that can't be read, or isn't settings, gives the defaults for the run
/// and says why (<see cref="Problem"/>), and isn't written over unasked: the
/// first save after it (Setup left with a change) keeps it beside, as
/// <c>settings.json.STAMP.bad</c>, before writing. Writes are whole or not
/// at all (<see cref="SaveFiles"/>).
/// </summary>
public sealed class ClientSettingsFile
{
    private bool _badKept;

    private ClientSettingsFile(string path, ClientSettings settings, string? problem, bool existed)
    {
        Path = path;
        Settings = settings;
        Problem = problem;
        Existed = existed;
    }

    /// <summary>The file's path.</summary>
    public string Path { get; }

    /// <summary>The settings as last read or written (the defaults if the file was missing or bad).</summary>
    public ClientSettings Settings { get; private set; }

    /// <summary>Why the file's settings weren't taken (it couldn't be read, or isn't settings), or null.</summary>
    public string? Problem { get; }

    /// <summary>Whether the file was there as the program started.</summary>
    public bool Existed { get; }

    /// <summary>Whether the file was there but its settings weren't taken (<see cref="Problem"/>).</summary>
    public bool Bad => Problem is not null;

    /// <summary>Whether the file is still the bad one read (<see cref="Bad"/>, and no save has written over it since).</summary>
    public bool StillBad => Bad && !Written;

    /// <summary>Whether a save has written the file since it was read.</summary>
    public bool Written { get; private set; }

    /// <summary>What was left out of the file's settings that were taken (keys it couldn't take, a melee setup that isn't one), each said; empty if nothing.</summary>
    public IReadOnlyList<string> Warnings { get; private init; } = Array.Empty<string>();

    /// <summary>The file read: its settings, or the defaults (and why, if it was there).</summary>
    public static ClientSettingsFile Load(string path, Func<string, bool> knownKey)
    {
        string? text;
        bool existed;
        try
        {
            existed = File.Exists(path) || Directory.Exists(path);   // a folder in its place is there, unreadable
            text = existed ? File.ReadAllText(path) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new ClientSettingsFile(path, new ClientSettings(), $"The settings in {path} couldn't be read ({e.Message}): the defaults are used.", true);
        }
        if (text is null)
            return new ClientSettingsFile(path, new ClientSettings(), null, false);
        try
        {
            var warnings = new List<string>();
            return new ClientSettingsFile(path, ClientSettings.Parse(text, knownKey, warnings), null, true) { Warnings = warnings };
        }
        catch (ArgumentException e)
        {
            return new ClientSettingsFile(path, new ClientSettings(), $"The settings in {path} aren't settings ({e.Message}): the defaults are used.", true);
        }
    }

    /// <summary>
    /// Writes <paramref name="settings"/> (a bad file kept beside first, as
    /// <c>.STAMP.bad</c>): false, with why, if it couldn't be (the file as it was).
    /// </summary>
    public bool Save(ClientSettings settings, DateTime now, out string? error)
    {
        if (Bad && !_badKept)
        {
            string kept = $"{Path}.{now:yyyyMMdd-HHmmss}.bad";
            try
            {
                if (File.Exists(Path))
                    File.Move(Path, kept);
                _badKept = true;
                KeptAs = kept;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                error = $"the bad settings file couldn't be kept as {kept}: {e.Message}";
                return false;
            }
        }
        if (!SaveFiles.TryWrite(Path, settings.ToJson(), out error))
            return false;
        Settings = settings;
        Written = true;
        return true;
    }

    /// <summary>Where the bad file was kept, once a save has kept it.</summary>
    public string? KeptAs { get; private set; }
}
