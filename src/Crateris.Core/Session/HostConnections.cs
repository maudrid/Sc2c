// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Net;

namespace Crateris.Core.Session;

/// <summary>
/// What the Godot layer asks of whatever this program hosts, a story game
/// (<see cref="HostSession"/>) or a melee (<see cref="Melee.MeleeHost"/>),
/// for the connections that come to it: their hellos answered, and those to
/// close.
/// </summary>
public interface IHosted
{
    /// <summary>The protocol version hellos are checked against and welcomes sent with (<see cref="Protocol.Version"/>, but for testing: --hello-version).</summary>
    int Version { get; set; }

    /// <summary>A connection opened: it has <see cref="HostConnections.HelloSeconds"/> to say a hello that puts it in the game.</summary>
    void Connected(long peer);

    /// <summary>A packet that should be a hello (<see cref="Protocol.EncodeHandshake{T}"/>): the welcome to send back, or null for nothing.</summary>
    Protocol.Welcome? Hello(long peer, byte[] packet);

    /// <summary>Whether a peer is in the game: a refused hello from one that isn't closes its connection.</summary>
    bool InGame(long peer);

    /// <summary>A connection has gone, and its player with it.</summary>
    void GuestLeft(long peer);

    /// <summary>The host was held up this long, reading nothing: not to be taken for the connections' silence.</summary>
    void HeldUp(double seconds);

    /// <summary>The connections to close now, each once.</summary>
    IReadOnlyList<long> TakePeersToDrop();
}

/// <summary>
/// The connections of whatever this program hosts, by their network peer:
/// the players on them, when each was last heard, those whose hello is
/// awaited and those to close (audit findings F10 and F11). A story game's
/// and a melee's alike (stage 6d item 6); who joins, and what they're told,
/// is theirs.
/// </summary>
public sealed class HostConnections
{
    /// <summary>
    /// How long a connection may go without a hello that puts it in the
    /// game (joined, or watching the intro) before it's closed: a client
    /// that stalls, one too old to send a raw hello (before protocol 47) or
    /// anything else that connects and says nothing holds one of the
    /// game's connection slots only that long (audit finding F10).
    /// </summary>
    public const double HelloSeconds = 10;

    /// <summary>
    /// How long a guest's connection must have sent no input for a hello
    /// of the same player from a new connection to replace it: a client
    /// sends its input every frame it has a snapshot, so a connection
    /// silent that long is one that died without closing (a crash, a
    /// dropped network), which ENet would only time out later; a live one
    /// keeps its player (audit finding F11).
    /// </summary>
    public const double SilentSeconds = 1;

    /// <summary>
    /// How long a guest's connection may send no input before the host
    /// lets it go on its own (its player leaves, as at a disconnect: out of
    /// a battle, its ship waiting): a live client sends every frame, so it's
    /// a connection that died without closing, let go well before ENet's
    /// own timeout (up to 30 s), freeing its slot for the player's rejoin in
    /// a full game (audit finding F11).
    /// </summary>
    public const double DeadSeconds = 5;

    private readonly IHosted _hosted;
    private readonly Action<string> _log;
    // The connections not yet in the game, by when they connected (seconds by Clock), and when each connection last
    // sent input; the connections to close.
    private readonly Dictionary<long, double> _connected = new();
    private readonly Dictionary<long, double> _heard = new();
    private readonly List<long> _toDrop = new();

    /// <param name="hosted">What's hosted: asked whether a peer is in the game, and told of a silent one leaving.</param>
    /// <param name="log">Its log.</param>
    public HostConnections(IHosted hosted, Action<string> log)
    {
        _hosted = hosted;
        _log = log;
    }

    /// <summary>The time in seconds the connections' limits are measured in (tests set their own).</summary>
    public Func<double> Clock { get; set; } = () => Environment.TickCount64 / 1000.0;

    /// <summary>The guests in the game: each one's player id, by its peer.</summary>
    public Dictionary<long, string> Players { get; } = new();

    /// <summary>A connection's hello is awaited, from now: a new one, or one told to say it again.</summary>
    public void Await(long peer) => _connected[peer] = Clock();

    /// <summary>Its hello isn't awaited any more: it's in the game, or watching the intro first.</summary>
    public void Welcomed(long peer) => _connected.Remove(peer);

    /// <summary>A guest's in the game: no longer waiting for its hello, and heard from as it joins.</summary>
    public void Admit(long peer, string playerId)
    {
        Players[peer] = playerId;
        Heard(peer);
        _connected.Remove(peer);
    }

    /// <summary>A guest's input came: it's alive (F11: <see cref="SilentPeerOf"/>).</summary>
    public void Heard(long peer) => _heard[peer] = Clock();

    /// <summary>A connection's silence isn't counted any more: it's out of the game.</summary>
    public void Unheard(long peer) => _heard.Remove(peer);

    /// <summary>A connection has gone (closed already: a drop for it is added after this when it's let go).</summary>
    public void Forget(long peer)
    {
        _connected.Remove(peer);
        _heard.Remove(peer);
        _toDrop.Remove(peer);
    }

    /// <summary>
    /// The host's own game was held up <paramref name="seconds"/> (a
    /// stall: a slow disk, a debugger), reading nothing meanwhile: the
    /// stall's time is left out of the connections' silences and hello
    /// waits, so input still unread isn't taken for a dead guest (review of
    /// audit finding F11).
    /// </summary>
    public void HeldUp(double seconds)
    {
        foreach (var peer in _heard.Keys.ToList())
            _heard[peer] += seconds;
        foreach (var peer in _connected.Keys.ToList())
            _connected[peer] += seconds;
    }

    /// <summary>
    /// The connections to close now (each once): those that said something
    /// that isn't a hello, or no hello that put them in the game within
    /// <see cref="HelloSeconds"/> (audit finding F10), a player's old
    /// connection a new one replaced, and a guest's that has sent no input
    /// for <see cref="DeadSeconds"/> (F11). Their players, if any, have
    /// already left; their closing (ENet's peer disconnected) finds nothing more to do.
    /// </summary>
    public IReadOnlyList<long> TakePeersToDrop()
    {
        double now = Clock();
        foreach (var (peer, id) in Players.ToList())
        {
            if (now - _heard.GetValueOrDefault(peer, double.NegativeInfinity) >= DeadSeconds)
            {
                _log($"{id}: peer {peer} silent {DeadSeconds} s, let go");
                _hosted.GuestLeft(peer);
                Drop(peer);
            }
        }
        foreach (var (peer, since) in _connected.ToList())
        {
            if (_hosted.InGame(peer))
                _connected.Remove(peer);
            else if (now - since >= HelloSeconds)
            {
                _log($"Peer {peer}: no hello in {HelloSeconds} s, closed");
                Drop(peer);
            }
        }
        var drop = _toDrop.ToList();
        _toDrop.Clear();
        return drop;
    }

    /// <summary>A connection to close (<see cref="TakePeersToDrop"/>).</summary>
    public void Drop(long peer)
    {
        _connected.Remove(peer);
        if (!_toDrop.Contains(peer))
            _toDrop.Add(peer);
    }

    /// <summary>Not a hello, from a connection not in the game: closed (audit finding F10), not left holding a slot.</summary>
    public void NotAHello(long peer)
    {
        _log($"Peer {peer}: not a hello, closed");
        Drop(peer);
    }

    /// <summary>The connection of a player in the game, other than this one, that has sent no input for <see cref="SilentSeconds"/>.</summary>
    public long? SilentPeerOf(string playerId, long peer)
    {
        double now = Clock();
        foreach (var (other, id) in Players)
            if (other != peer && id == playerId && now - _heard.GetValueOrDefault(other, double.NegativeInfinity) >= SilentSeconds)
                return other;
        return null;
    }

    /// <summary>The body of a hello of the host's own version, or null for a malformed one.</summary>
    public Protocol.Hello? TryReadHello(byte[] packet)
    {
        try
        {
            return Protocol.DecodeHandshake<Protocol.Hello>(packet, _hosted.Version);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>The refusal of a hello of another version, said and logged: a welcome with why.</summary>
    public Protocol.Welcome RefuseVersion(long peer, int version, int inputDelayFrames, int game)
    {
        string mismatch = Protocol.VersionMismatch(_hosted.Version, version);
        _log($"Peer {peer}: refused, protocol {version} ({mismatch})");
        return new Protocol.Welcome(World.JoinResult.Full, "", inputDelayFrames, mismatch, game);
    }

    /// <summary>The refusal of a hello whose id or name no player may have (neither echoed nor logged, audit finding F62), or null for one a player may.</summary>
    public Protocol.Welcome? RefusePlayer(long peer, string playerId, string name, int inputDelayFrames, int game)
    {
        if (Protocol.PlayerProblem(playerId, name) is not { } problem)
            return null;
        _log($"Peer {peer}: refused ({problem})");
        return new Protocol.Welcome(World.JoinResult.Full, "", inputDelayFrames, problem, game);
    }
}
