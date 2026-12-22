// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
// Follows The Ur-Quan Masters 0.8.0 (src/uqm/cnctdlg.c MeleeConnectDialog,
// its widgets and OnTextEntryEvent; src/libs/graphics/widgets.c
// Widget_HandleEventMenuScreen), Copyright Michael Martin 2006 and the UQM
// contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text;
using Crateris.Core.Net;
using Crateris.Core.World;

namespace Crateris.Core.Session;

/// <summary>The join screen's lines, top to bottom: three text entries, then two buttons.</summary>
public enum JoinWidget { Host, Port, Name, Connect, Cancel }

/// <summary>Where the join screen is.</summary>
public enum JoinState
{
    /// <summary>The lines, the focus on one (Up and Down move it, Select acts on it).</summary>
    Lines,
    /// <summary>A text entry being typed in (<see cref="JoinScreen.Entry"/>).</summary>
    Editing,
    /// <summary>What's wrong with what was typed, in a popup: Select or Cancel goes back to the lines.</summary>
    Problem,
    /// <summary>"Connecting to ..." in a popup, the guest's game started: Cancel gives it up, back to the lines.</summary>
    Connecting,
    /// <summary>The join refused or failed, said in a popup: Select or Cancel goes back to the main menu.</summary>
    Refused,
}

/// <summary>What a key did on the join screen.</summary>
public enum JoinPress
{
    None,
    /// <summary>The screen changed (the focus, the text, a popup opened or closed).</summary>
    Changed,
    /// <summary>Connect: the guest's game is to start, to <see cref="JoinScreen.Target"/>.</summary>
    Connect,
    /// <summary>Cancel while connecting: the guest's game is to end; the screen is back on its lines.</summary>
    GaveUp,
    /// <summary>The screen is left (Cancel, or a refusal said): back to the main menu.</summary>
    Leave,
}

/// <summary>Where a join goes: the host's address and port, and the player's name.</summary>
public sealed record JoinTarget(string Address, int Port, string Name)
{
    /// <summary>The address and port as the messages say them (an IPv6 address in brackets).</summary>
    public override string ToString() => $"{Protocol.AddressText(Address)}:{Port}";
}

/// <summary>
/// The join screen (stage 6a item 6, the stage 6 plan's rule 7): the main
/// menu's New Game, Join, without drawing. The port's, in the look and
/// keys of UQM's netplay connect dialog (cnctdlg.c, Super Melee's "Net..."):
/// its lines are three text entries, the host's address ("Host"), its port
/// ("Port") and the player's name ("Name", the port's), then the buttons
/// "Connect to remote host" and "Cancel"; the focus starts on the first
/// line and Up and Down move it, wrapping (Widget_HandleEventMenuScreen);
/// Cancel goes to the last line and selects it (leaving the screen). Select
/// on a text entry types in it (OnTextEntryEvent: DoTextEntry with the
/// cursor at the text's end, Select keeping the text, Cancel putting it back
/// as it was; <see cref="MaxSize"/> its buffer, WIDGET_TEXTENTRY_WIDTH - 1).
/// Connect checks what was typed (an address, ADDRESS[:PORT] as --join takes
/// it, its port taking the Port line's place; a port 1 to 65535; a name a
/// player may have), saying a problem in a popup, else opens "Connecting to
/// ADDRESS:PORT..." while the client's game connects: Cancel gives it up,
/// the host's welcome closes the screen (the game shows), and a refusal or
/// a failure (<see cref="Failed"/>) is said in a popup whose Select or
/// Cancel goes back to the main menu. A name given longer than the buffer
/// (--name's or the system's, up to a player's 64 characters) shows cut to
/// it, but goes whole to Connect and <see cref="NameKept"/> unless its line
/// is changed (review round 1).
/// </summary>
public sealed class JoinScreen
{
    /// <summary>The lines' words (UQM's game strings NETMELEE_STRING_BASE + 22, 23, 19 and 21; "Name" the port's).</summary>
    public const string HostLabel = "Host", PortLabel = "Port", NameLabel = "Name",
        ConnectLabel = "Connect to remote host", CancelLabel = "Cancel";

    /// <summary>A text entry's buffer (tes.MaxSize: the widget's maxlen, WIDGET_TEXTENTRY_WIDTH - 1): the text stays under it in UTF-8 bytes.</summary>
    public const int MaxSize = 49;

    /// <summary>The problems Connect says (the port's words).</summary>
    public const string NoAddress = "Type the host's address.", NoName = "Type your name.";

    /// <summary>What the connecting popup says after "Connecting to ADDRESS:PORT..." (as UQM's "Press SPACE to cancel").</summary>
    public const string CancelHint = "Press Esc to cancel.";

    /// <summary>The lines, in order.</summary>
    public static readonly IReadOnlyList<JoinWidget> Widgets =
        new[] { JoinWidget.Host, JoinWidget.Port, JoinWidget.Name, JoinWidget.Connect, JoinWidget.Cancel };

    private readonly string[] _values = new string[3];
    private readonly JoystickAlphabet? _joystick;
    // The name given (whole) and its line's text as it started (cut to the buffer).
    private readonly string _givenName, _fittedName;

    /// <param name="address">The Host line's text (the last typed, or empty).</param>
    /// <param name="port">The Port line's text.</param>
    /// <param name="name">The Name line's text (the player's name).</param>
    /// <param name="joystick">The joystick alphabet for the text entries (text.joyalpha; none: Up and Down do nothing in them).</param>
    public JoinScreen(string address, string port, string name, JoystickAlphabet? joystick = null)
    {
        _values[0] = Fit(address);
        _values[1] = Fit(port);
        _values[2] = _fittedName = Fit(name);
        _givenName = name ?? "";
        _joystick = joystick;
    }

    // strncpy into the widget's buffer: cut to what a text entry holds (whole characters).
    private static string Fit(string text)
    {
        var sb = new StringBuilder();
        int bytes = 0;
        foreach (var r in (text ?? "").EnumerateRunes())
        {
            if (bytes + r.Utf8SequenceLength >= MaxSize)
                break;
            bytes += r.Utf8SequenceLength;
            sb.Append(r.ToString());
        }
        return sb.ToString();
    }

    public JoinState State { get; private set; } = JoinState.Lines;

    /// <summary>The line with the focus (the menu screen's first as it opens).</summary>
    public JoinWidget Focus { get; private set; } = JoinWidget.Host;

    /// <summary>The text entry being typed in (with <see cref="JoinState.Editing"/>), on the line with the focus.</summary>
    public TextEntry? Entry { get; private set; }

    /// <summary>The popup's words (a problem, "Connecting to ...", a refusal), else null.</summary>
    public string? Message { get; private set; }

    /// <summary>Where Connect went (from Connect on: the guest's game's target).</summary>
    public JoinTarget? Target { get; private set; }

    /// <summary>The Host line's text.</summary>
    public string Address => _values[0];

    /// <summary>The Port line's text.</summary>
    public string PortText => _values[1];

    /// <summary>The Name line's text.</summary>
    public string Name => _values[2];

    /// <summary>
    /// The player's name as the screen leaves it: the name given, whole,
    /// while its line is as it started (a name longer than the buffer shows
    /// cut), else the line's text.
    /// </summary>
    public string NameKept => Name == _fittedName ? _givenName : Name;

    /// <summary>A text entry's line's text as it stands (the entry's while it's typed in), or null for a button.</summary>
    public string? Value(JoinWidget widget) => widget switch
    {
        JoinWidget.Host or JoinWidget.Port or JoinWidget.Name =>
            State == JoinState.Editing && Focus == widget && Entry is { } e ? e.Text : _values[(int)widget],
        _ => null,
    };

    /// <summary>The words on a line (its label: a text entry's category, a button's name).</summary>
    public static string Label(JoinWidget widget) => widget switch
    {
        JoinWidget.Host => HostLabel,
        JoinWidget.Port => PortLabel,
        JoinWidget.Name => NameLabel,
        JoinWidget.Connect => ConnectLabel,
        _ => CancelLabel,
    };

    /// <summary>Whether the screen waits for the host's answer (the guest's game connecting).</summary>
    public bool Connecting => State == JoinState.Connecting;

    /// <summary>
    /// The menu sounds in force (stage 6c item 7), as Setup's
    /// (<see cref="SetupScreen.SoundPair"/>), whose widgets these are: the
    /// lines', select alone while one is typed in, none under a popup.
    /// </summary>
    public MenuPair SoundPair => State switch
    {
        JoinState.Lines => MenuPair.Menu,
        JoinState.Editing => MenuPair.SelectOnly,
        _ => MenuPair.None,
    };

    /// <summary>
    /// A key (UQM's menu keys and the text entry's, as <see cref="TextKey"/>;
    /// null for none) and the characters typed with it (only a text entry
    /// being typed in takes them).
    /// </summary>
    public JoinPress Press(TextKey? key, string? typed = null)
    {
        switch (State)
        {
            case JoinState.Editing:
                return Type(key, typed);
            case JoinState.Problem:
                if (key is not (TextKey.Select or TextKey.Cancel))
                    return JoinPress.None;
                (State, Message) = (JoinState.Lines, null);
                return JoinPress.Changed;
            case JoinState.Connecting:
                if (key != TextKey.Cancel)
                    return JoinPress.None;
                (State, Message) = (JoinState.Lines, null);
                return JoinPress.GaveUp;
            case JoinState.Refused:
                return key is TextKey.Select or TextKey.Cancel ? JoinPress.Leave : JoinPress.None;
        }
        switch (key)
        {
            case TextKey.Up:
                Focus = (JoinWidget)(((int)Focus + Widgets.Count - 1) % Widgets.Count);
                return JoinPress.Changed;
            case TextKey.Down:
                Focus = (JoinWidget)(((int)Focus + 1) % Widgets.Count);
                return JoinPress.Changed;
            case TextKey.Cancel:
                // Widget_HandleEventMenuScreen's cancel: the focus to the last line, Cancel, which is selected.
                Focus = JoinWidget.Cancel;
                return JoinPress.Leave;
            case TextKey.Select:
                switch (Focus)
                {
                    case JoinWidget.Connect:
                        return TryConnect();
                    case JoinWidget.Cancel:
                        return JoinPress.Leave;
                    default:
                        // OnTextEntryEvent: typed in from the text's end; Cancel puts it back.
                        Entry = new TextEntry(_values[(int)Focus], MaxSize, _joystick);
                        State = JoinState.Editing;
                        return JoinPress.Changed;
                }
        }
        return JoinPress.None;   // Left, Right and the rest: the menu screen has nothing for them
    }

    private JoinPress Type(TextKey? key, string? typed)
    {
        var step = Entry!.Step(typed, key);
        if ((step & TextEntryStep.Done) != 0)
            _values[(int)Focus] = Entry.Text;
        if ((step & (TextEntryStep.Done | TextEntryStep.Cancelled)) != 0)
        {
            (State, Entry) = (JoinState.Lines, null);
            return JoinPress.Changed;
        }
        return (step & TextEntryStep.Changed) != 0 ? JoinPress.Changed : JoinPress.None;
    }

    // Connect: what was typed checked, then "Connecting to ...".
    private JoinPress TryConnect()
    {
        string text = Address.Trim();
        if (text.Length == 0)
            return Problem(NoAddress);
        string address;
        int port;
        try
        {
            var (a, p) = Protocol.ParseJoinTarget(text, "The host");
            address = a;
            if (p is int given)
            {
                port = given;
                _values[1] = given.ToString(System.Globalization.CultureInfo.InvariantCulture);   // the port the address named
            }
            else
                port = Protocol.ParsePort(PortText.Trim(), "The host");
        }
        catch (ArgumentException e)
        {
            return Problem(e.Message);
        }
        string name = NameKept.Trim();
        if (name.Length == 0)
            return Problem(NoName);
        if (Protocol.PlayerProblem("x", name) is { } problem)
            return Problem(problem);
        Target = new JoinTarget(address, port, name);
        (State, Message) = (JoinState.Connecting, ConnectingText(Target));
        return JoinPress.Connect;
    }

    private JoinPress Problem(string message)
    {
        (State, Message) = (JoinState.Problem, message);
        return JoinPress.Changed;
    }

    /// <summary>The connecting popup's words.</summary>
    public static string ConnectingText(JoinTarget target) => $"Connecting to {target}...\n{CancelHint}";

    /// <summary>
    /// The join refused or failed (a refusal's words, the host unreachable
    /// or gone): said in a popup whose Select or Cancel goes back to the
    /// main menu. Only while connecting (false otherwise: nothing changes).
    /// </summary>
    public bool Failed(string why)
    {
        if (State != JoinState.Connecting)
            return false;
        (State, Message) = (JoinState.Refused, why);
        return true;
    }

    /// <summary>The screen as words, for the status lines and the log.</summary>
    public string Describe() => State switch
    {
        JoinState.Problem or JoinState.Connecting or JoinState.Refused => (Message ?? "").Replace('\n', ' '),
        _ => string.Join("  ", Widgets.Select(w =>
        {
            string line = Value(w) is { } v ? $"{Label(w)}: {v}{(State == JoinState.Editing && w == Focus ? "_" : "")}" : Label(w);
            return w == Focus ? $"> {line} <" : line;
        })),
    };
}
