#!/usr/bin/env python3
# Attack on Crateris: end-to-end network test with real Godot processes.
#
# Copyright (C) 2026 Attack on Crateris contributors.
#
# This program is free software; you can redistribute it and/or modify
# it under the terms of the GNU General Public License as published by
# the Free Software Foundation; either version 2 of the License, or
# (at your option) any later version.
"""Run a host and guests headless on this machine and check what happened.

    dotnet build game/Crateris.Game.csproj
    godot --headless --import --path game
    python3 tools/test_network.py

It's made of scenarios, each a host with its guests (or a program at its
main menu) with ports, saves, settings and user folders of its own, run
side by side, the longest first: --list names them, --only NAME[,NAME]
runs some alone, --jobs N sets how many Godot processes run at once.
Most of a run is waiting on games at 24 frames a second, so more at once
cost memory (120 MB each on average) rather than time.

Needs the UQM 0.8.0 content: CRATERIS_CONTENT, or the game's own
downloaded copy. Every process is given it with --content; one more
checks a host without it stops and says so.

The rejoin scenario's timeline (24 frames a second):
  0 s   host starts, thrusting north
  1 s   guest A joins (first time), turns and thrusts, quits at ~4 s
  2 s   guest B joins and coasts
  6 s   guest A rejoins with the same id and does nothing
  12 s  host quits and saves
  13 s  host restarts from the save; A rejoins once more

Checks: A is Joined then Rejoined and comes back where it left; B is
Joined; both saw the undocking scene; everyone sees everyone; the save
holds all three players. The restart loads a copy of the save without
its hyperspace encounters (a probe rolled meanwhile would meet a player
and move it). On its own, a --join to an address that doesn't resolve
ends a second after saying so.

A host quits while a guest is still undocking: the guest says the
host closed the game and does nothing more.

In another (stage 2) a host starts in orbit round Earth's Moon, guest C joins
and undocks in Earth's inner system, the host does an auto scan from the
orbit menu (finding the Moon's nodes) and leaves orbit with the menu's
Navigate, and both are in the Sol system, also in the save.

Snapshots (stage 2b, item 4): guests A, B and C each got one full
snapshot or a few, then deltas.

Landing (stage 2b, item 9): the host and guest F, both in orbit round
Luna, send their landers down, see each other's on the one surface,
drive and fire, take off and are back in orbit with their crew. Then guest E joins a host through a
relay that loses a fifth of the packets each way: it joins, turns by its
own input, sees the host fly, and rebuilds the snapshots from deltas
with none bad.

The host's fleet (stage 4b, item 9): a host in a battle with fleet ships
picks one, which retreats while guest R fights; R sees the host's fleet,
the marker's race and the host's pick screen.

The victory (the endgame plan's item 6): a host with the bomb ship and
--start-ending 96; guest V joins before it and is sent the victory with
the host's flagship's slots, and stays on its screen once the host has
gone; guest W, coming after it, is refused; nothing is saved.

The credits (the endgame plan's item 10): the host and guest V2 each
play the credits and the out-takes after their own endings; V2's play on
once the host has gone, its script's keys still reaching them.

The intro (the endgame plan's item 9): every other run is given
--skip-intro. A new game's host plays it, the game waiting until its
scripted Esc; guest X's first join plays it on X's screen, X's Esc ending
it, then X undocks; X back plays none (a rejoin); guest Y leaves
mid-intro, and its next join plays it again, no ship of Y's saved.

The handshake's version: guest Z, claiming protocol 1 (--hello-version),
is refused with the mismatch's words on both sides, and Z's screen keeps
them once the host lets it go; Z's game ends at its main menu, which says
the mismatch (stage 6a item 6).

A full game: with three guests in, a fifth player, joining from the main
menu's join screen (stage 6a item 6: the address typed, Connect), is
told the game is full on the join screen and let go (the host keeps a
connection spare for telling it); its Select goes back to the main menu.
A guest connecting from the join screen while nothing answers on the
port gives the connection up with its script's cancel and connects
again; the host, started only then, sees one join (item 6, review
round 1).

The save/load screen (stage 6a item 2): a host docked at the starbase
opens the Save screen (--save-screen), names slot 2 and saves to it in a
--saves folder, whose summary reads back; then the Load screen refuses an
empty slot and, on slot 2, loads it into the running game (item 4); a
testing start without --saves (with or without --save) can't save to a slot ("Unable to
save game!"), writing nothing.

The game menu (stage 6a item 3): five hosts, each in a --saves folder of
its own, open the game menu with a --script from the hyperspace menu, the
system menu, the orbit menu, the encounter screen and the starbase's
Save/Load, choose Save and name a slot (--save-screen-keys), the solo
host's world held meanwhile; each slot's summary reads back with its
place. Then a host and guests G and H, the host's script waiting on them
(guests:N): G's Save and Load are refused in words, G names its captain
through the game menu's Settings (stage 6a item 8), the host's game menu
holds nothing with guests in, G's "Really Quit?" answered Yes ends its
game (a disconnect), and once G has gone the host's F10 "Really Quit?"
answered Yes ends the game, saving the autosave, H told the host closed it.

Loading in a session (stage 6a item 4): a host with guest A saves to slot 0
from its game menu; a second host, A and guest B (playing the intro) in
its game, loads that slot from its game menu (its --script waiting on its
guests, --save-screen-keys picking the slot) with the server kept open: A
rejoins where the save has its ship, B, new to the save, is shown the
intro again (its script's intro:N step waiting on it) and joins after it;
guest C, connecting once the host's output says the load is made, joins
the loaded game, its welcome naming the load, and plays in it; the host
plays no intro, and its autosave is the loaded game's.

The main menu (stage 6a item 5): starts with no option (a scratch
XDG_DATA_HOME, a --saves folder, --menu-script for the keys) show the
title and the main menu: a new game hosted from it (the host screen
first, its Select closing it, item 6; then the intro played),
quit back to the menu and a second one started in the same process, then
the menu's Quit; the Load screen cancelled and an autosave loaded from it;
Quit at once, nothing saved; 20 s idle, the title and the credits, back to
the menu. A host's lost game left by its script's Select comes back to
the menu; a guest's credits (--credits-speed) run on once the host's game
has ended at its menu, then the guest's game ends at its own.

The sound (stage 6c item 6): every run logs what its sound plays (the
logging backend: headless runs play nothing), in its report. Q plays its
battle's music and effects (on the game's channels, unplaced: positional
sound off by default); the host and G the commander's talk's song; the
game menu's encounter host the red alert once, the encounter screen held
while it plays; and a host and guest D, both burnt down by the Ilwrath,
the battle music, each death's ditty over it lowered, and every effect
and the music stopped at the battle's end. A load in the session silences
the old game's sound on the host and guest A, and a game's end does before
the next game in the same process.

Setup (stage 6a item 7): every run reads and writes a settings file of its
own (--settings), never the player's. A start at the menu opens Setup,
rebinds a key and sets the name, the port and UPnP off, written to its
file; its game hosted from the menu listens on that port, UPnP off, under
that name; a --host run with that file and --port, --no-upnp and --name
uses the command line's, the file unchanged.

The autopilot on the wire (stage 6b item 2): a host in QuasiSpace (no
groups there to meet anyone) and guest J, whose script sends the star
map's messages (the map opened, the autopilot set to a point nearby, the
map closed: until 6b item 7's map); J flies to the point and its
autopilot ends there, J and the host both seeing it come and go; J sets
one far off and leaves on its way, AUTO-PILOT in its report, the host
saving it with J's ship.

The spheres (stage 6b item 4): a host in hyperspace with the Ilwrath's
sphere tracked (--start-tracked) and guest K, whose copy of the known
spheres starts it at strength 1 as K joins; K's script opens the star map,
the host takes the opening and updates K's copy alone to the sphere's
actual strength, which K is sent; the save keeps each player's copy. The
map is the game's own (stage 6b item 7): K's script opens it from the
hyperspace menu (Esc, Enter on Starmap), its spheres walk, then the map's
own keys move its cursor, Enter sets the autopilot there (sent to the
host, who sets it, K seeing it come back) and Escape closes it, back to
flight.
"""

import argparse
import functools
import json
import os
import queue
import random
import re
import select
import shutil
import signal
import socket
import subprocess
import sys
import tempfile
import threading
import time
import traceback

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GAME = os.path.join(REPO, "game")
FIRST_PORT = 24700        # each scenario's ports: ten from here on, by its place in SCENARIOS
GODOT = os.environ.get("GODOT", "godot")
USER_FOLDER = os.path.join("godot", "app_userdata", "Attack on Crateris")   # in XDG_DATA_HOME: Godot's user://
PACKAGE = "uqm-0.8.0-content.uqm"
INNER, ORBIT = 2, 3       # Activity values in the reports
MOST_JOBS = 20            # Godot processes at once by default, with the memory for them
PROCESS_MB = 150          # what one takes (measured 2026-12-22: 120 on average, 216 the most)
SPARE_MB = 1500           # memory left to the rest of the machine
STAGGER = 0.5             # seconds between two scenarios' starts: a Godot process's start is its heaviest part


def find_content():
    """The UQM content package: CRATERIS_CONTENT (a file or its folder), or
    the game's own downloaded copy. Hosting and joining need it."""
    given = os.environ.get("CRATERIS_CONTENT")
    if given:
        path = os.path.join(given, PACKAGE) if os.path.isdir(given) else given
        if not os.path.isfile(path):
            sys.exit(f"CRATERIS_CONTENT names {path}, which doesn't exist")
        return path
    data = os.environ.get("XDG_DATA_HOME") or os.path.expanduser("~/.local/share")
    stored = os.path.join(data, USER_FOLDER, "content", PACKAGE)
    if os.path.isfile(stored):
        return stored
    sys.exit("The network test needs the UQM 0.8.0 content: set CRATERIS_CONTENT to "
             f"{PACKAGE}, or start the game once with a window to download it.")


CONTENT = None


def kill_session(process):
    """Kills a process started and all it started (GODOT may be a script
    that starts Godot): each has a session of its own."""
    try:
        os.killpg(process.pid, signal.SIGKILL)
    except ProcessLookupError:
        pass   # ended, and reaped by its scenario's wait meanwhile


class Processes:
    """Every Godot process started, by its scenario's folder, so none
    outlives its scenario or the test."""

    def __init__(self):
        self.lock = threading.Lock()
        self.started = {}
        self.stopping = False

    def start(self, out, command, **options):
        with self.lock:
            if self.stopping:
                raise RuntimeError("the test is stopping")
            # A session of its own: a Ctrl-C reaches this script alone, which then kills it.
            process = subprocess.Popen(command, start_new_session=True, **options)
            self.started.setdefault(out, []).append(process)
            return process

    def kill(self, out=None):
        """Kills what still runs of OUT's scenario; of every scenario, with no more to start, without one."""
        with self.lock:
            if out is None:
                self.stopping = True
            left = [p for folder, processes in self.started.items() if out in (None, folder)
                    for p in processes if p.poll() is None]
            for p in left:
                kill_session(p)
        for p in left:
            p.wait()


PROCESSES = Processes()


def own_user_folder(out, name):
    """The environment with a user:// folder (settings, logs) of NAME's own
    in OUT, holding only the player's content folder, for the add-ons in it."""
    home = os.path.join(out, "user-" + name)
    os.makedirs(os.path.join(home, USER_FOLDER), exist_ok=True)
    players = os.path.join(os.environ.get("XDG_DATA_HOME") or os.path.expanduser("~/.local/share"), USER_FOLDER, "content")
    link = os.path.join(home, USER_FOLDER, "content")
    if os.path.isdir(players) and not os.path.lexists(link):
        os.symlink(players, link)
    return dict(os.environ, XDG_DATA_HOME=home)


def start(out, name, *args, content=True, env=None, intro=False):
    """A headless game. Without INTRO it's given --skip-intro (the endgame
    plan's item 9), so a new game and a first join start at once, as the
    checks before the intro expect. Unless ARGS name one, its settings are
    a file of its own in OUT (--settings, stage 6a item 7: none there, the
    defaults), never the player's own user://settings.json; unless ENV
    gives one, so is its user folder."""
    extra = ["--content", CONTENT] if content else []
    if not intro:
        extra.append("--skip-intro")
    if "--settings" not in args:
        extra += ["--settings", os.path.join(out, name + "-settings.json")]
    with open(os.path.join(out, name + ".log"), "w") as log:
        return PROCESSES.start(out, [GODOT, "--headless", "--path", GAME, "--", *args, *extra,
                                     "--report", os.path.join(out, name + ".json")],
                               stdout=log, stderr=subprocess.STDOUT, env=env or own_user_folder(out, name))


def wait_for_log(out, name, text, timeout=60, count=1):
    """Waits until NAME's output (its .log, written as it goes) has COUNT
    lines with TEXT: a step waiting on an event, not on time. False if they
    don't come within TIMEOUT seconds."""
    path = os.path.join(out, name + ".log")
    end = time.time() + timeout
    while time.time() < end:
        with open(path, errors="replace") as f:
            if sum(text in line for line in f) >= count:
                return True
        time.sleep(0.2)
    return False


def report(out, name):
    with open(os.path.join(out, name + ".json")) as f:
        return json.load(f)


def ship(snapshot, pid):
    return next((s for s in snapshot["Ships"] if s["Id"] == pid), None)


class LossyRelay:
    """A UDP relay between guests and the host that loses a share of the
    datagrams each way, at random (seeded): ENet's reliable messages are
    sent again, the snapshot stream has to cope (stage 2b, item 4)."""

    def __init__(self, listen_port, target_port, loss, seed=1):
        self.target = ("127.0.0.1", int(target_port))
        self.loss = loss
        self.random = random.Random(seed)
        self.sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.sock.bind(("127.0.0.1", int(listen_port)))
        self.upstream = {}   # guest address -> socket to the host
        self.back = {}       # socket to the host -> guest address
        self.passed = self.dropped = 0
        self.running = True
        self.thread = threading.Thread(target=self.run, daemon=True)
        self.thread.start()

    def forward(self, sock, data, to):
        if self.random.random() < self.loss:
            self.dropped += 1
        else:
            self.passed += 1
            sock.sendto(data, to)

    def run(self):
        while self.running:
            ready, _, _ = select.select([self.sock, *self.back], [], [], 0.1)
            for s in ready:
                data, frm = s.recvfrom(65536)
                if s is self.sock:
                    up = self.upstream.get(frm)
                    if up is None:
                        up = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
                        up.bind(("127.0.0.1", 0))
                        self.upstream[frm] = up
                        self.back[up] = frm
                    self.forward(up, data, self.target)
                else:
                    self.forward(self.sock, data, self.back[s])

    def close(self):
        self.running = False
        self.thread.join()
        for s in [self.sock, *self.back]:
            s.close()


def report_or_none(out, name):
    try:
        r = report(out, name)
    except (OSError, ValueError):
        return {}
    return r if isinstance(r, dict) else {}


def index_in(lines, line):
    """Where LINE is in LINES, or None."""
    return lines.index(line) if line in lines else None


def in_order(lines, *wanted):
    """Whether every one of WANTED is in LINES, in that order."""
    at = [index_in(lines, w) for w in wanted]
    return None not in at and at == sorted(at)


def place_in(lines, what):
    """The ship's place in the first line starting with WHAT ("..., the ship at X:Y"), or None."""
    line = next((l for l in lines if l.startswith(what)), None)
    try:
        place = tuple(int(n) for n in line.rsplit(" ", 1)[1].split(":")) if line else None
    except (IndexError, ValueError):
        return None
    return place if place is not None and len(place) == 2 else None


def silenced_between_songs(audio):
    """Whether AUDIO's lines (a report's) have the effects stopped after a song's start and before a later one's:
    an old game's sound over, then the new game's."""
    lines = audio.get("lines") or []
    songs = [i for i, l in enumerate(lines) if " Music play " in l]
    return any(songs[0] < i < songs[-1] for i, l in enumerate(lines) if l.endswith(" effects stop")) if songs else False


SCENARIOS = {}


class Scenario:
    """One part of the test, on its own: its ports, its folder (each run's
    log, report, save and settings), its checks' lines, kept until it ends.
    PROCS is the most Godot processes it has at once, SECONDS about how long
    it takes (the longest start first), CALM for how many seconds from its
    start no other scenario may start (such a one starts before the rest)."""

    def __init__(self, name, procs, seconds, calm, run):
        self.name, self.procs, self.seconds, self.calm, self.run = name, procs, seconds, calm, run
        first = FIRST_PORT + 10 * len(SCENARIOS)
        self.port, self.relay_port, self.setup_port = str(first + 1), str(first + 2), str(first + 3)
        self.out = None
        self.lines, self.passed, self.failures, self.took = [], 0, [], 0.0

    def say(self, line):
        self.lines.append(line)

    def check(self, cond, what):
        self.say(("ok   " if cond else "FAIL ") + what)
        if cond:
            self.passed += 1
        else:
            self.failures.append(what)

    def play(self, folder):
        """Runs it, its files in FOLDER's folder of its name. Whatever stops it is a failure of its own."""
        began = time.time()
        try:
            self.out = os.path.join(folder, self.name)
            os.makedirs(self.out)
            self.run(self)
        except Exception as e:
            self.check(False, f"{self.name} stopped short: {type(e).__name__}: {e}")
            self.say(traceback.format_exc().rstrip())
        finally:
            PROCESSES.kill(self.out)
            self.took = time.time() - began


def scenario(name, procs, seconds, calm=0):
    """Makes the function it decorates, given its Scenario, one of SCENARIOS."""
    def add(run):
        SCENARIOS[name] = Scenario(name, procs, seconds, calm, run)
        return run
    return add


# A --script that ends the intro (Esc, 5 s in), flies a little and quits the game (F10, Yes).
QUIT_GAME = "none:120,cancel:2,none:48,f10:2,menuleft:2,select:2"


@scenario("no-content", procs=1, seconds=1)
def scenario_no_content(t):
    out, PORT, check = t.out, t.port, t.check
    # Without the content, a headless host stops at once and says how to
    # give it one (content stage, decision 4).
    bare = dict(os.environ, XDG_DATA_HOME=os.path.join(out, "no-content"))
    bare.pop("CRATERIS_CONTENT", None)
    nocontent = start(out, "nocontent", "--host", "--no-upnp", "--port", PORT,
                      "--quit-after", "48", content=False, env=bare)
    nocontent.wait(timeout=60)
    with open(os.path.join(out, "nocontent.log")) as f:
        said = f.read()
    check(nocontent.returncode == 3 and "--content PATH" in said,
          "a host without the content stops and says how to give it")


@scenario("bad-load", procs=1, seconds=3)
def scenario_bad_load(t):
    out, PORT, check = t.out, t.port, t.check
    # A --load file that's missing or won't load (another version's save, a
    # damaged one): a headless host says why and quits (5), saving nothing
    # (audit findings F03 and F09).
    for name, text, what in (("missing", None, "a missing file"),
                             ("oldsave", '{"version": 1}', "another version's save"),
                             ("damaged", '{"vers', "a damaged save")):
        bad = os.path.join(out, name + "-save.json")
        if text is not None:
            with open(bad, "w") as f:
                f.write(text)
        kept = os.path.join(out, name + "-out.json")
        run = start(out, name, "--host", "--no-upnp", "--port", PORT, "--load", bad, "--save", kept,
                    "--quit-after", "48")
        run.wait(timeout=60)
        with open(os.path.join(out, name + ".log")) as f:
            said = f.read()
        check(run.returncode == 5 and "can't be loaded" in said and not os.path.exists(kept),
              f"{what} given to --load: the host quits saying why, saving nothing")


@scenario("no-address", procs=1, seconds=2)
def scenario_no_address(t):
    out, check = t.out, t.check
    # A --join whose client can't be made (an address that doesn't resolve)
    # ends the game a second (24 frames) after saying so, not five (120):
    # only a host's refusal waits to be let go (endgame item 9's review
    # round 5). Counted in the log's frames, not the wall clock, which
    # holds Godot's start and the name lookup. A failure stops --quit-after
    # (Main's _failing), so a client that never ends is killed and fails
    # the check rather than stopping the test.
    nojoin = start(out, "nojoin", "--join", "nosuch.invalid:7777", "--name", "N", "--id", "guest-n")
    try:
        nojoin.wait(timeout=60)
    except subprocess.TimeoutExpired:
        kill_session(nojoin)
        nojoin.wait()
    rn = report(out, "nojoin") if os.path.exists(os.path.join(out, "nojoin.json")) else {"log": []}
    def frame_of(text):
        line = next((l for l in rn["log"] if text in l), None)
        return int(line[1:line.index("]")]) if line else None
    failed, over = frame_of("] Could not connect to nosuch.invalid:7777"), frame_of("] The game is over")
    check(failed is not None and over is not None and over - failed <= 48,
          f"a --join to an address that doesn't resolve says so and ends a second later "
          f"(frames {failed} to {over})")


@scenario("rejoin", procs=3, seconds=17)
def scenario_rejoin(t):
    out, PORT, check = t.out, t.port, t.check
    save = os.path.join(out, "save.json")
    host = start(out, "host", "--host", "--no-upnp", "--port", PORT,
                 "--name", "Host", "--id", "host", "--save", save,
                 "--start-at", "1752:1450", "--script", "thrust:200,none:500", "--quit-after", "288")
    time.sleep(1)
    a1 = start(out, "a1", "--join", f"127.0.0.1:{PORT}", "--name", "A",
               "--id", "guest-a", "--script", "right:12,thrust:40,none:100",
               "--quit-after", "72")
    time.sleep(1)
    b = start(out, "b", "--join", f"127.0.0.1:{PORT}", "--name", "B",
              "--id", "guest-b", "--script", "none:500", "--quit-after", "150")
    a1.wait(timeout=60)
    time.sleep(6 - 2 - 72 / 24 + 1)
    a2 = start(out, "a2", "--join", f"127.0.0.1:{PORT}", "--name", "A",
               "--id", "guest-a", "--script", "none:500", "--quit-after", "72")
    for p in (b, a2, host):
        p.wait(timeout=60)

    h, ra1, ra2, rb = (report(out, n) for n in ("host", "a1", "a2", "b"))
    check(host.returncode == 0, "host exited cleanly")
    check(ra1["welcome"] == "Joined", "A's first join is Joined")
    check(ra2["welcome"] == "Rejoined", "A's second join is Rejoined")
    check(rb["welcome"] == "Joined", "B is Joined")
    check(any("Undocking" in line for line in ra1["log"]), "A saw the undocking scene")
    check(any("Undocking" in line for line in rb["log"]), "B saw the undocking scene")
    check(not any("Undocking" in line for line in ra2["log"]), "A doesn't undock again on rejoin")
    # Once undocked, nothing still says the escort is undocking.
    for r, n in ((ra1, "A"), (rb, "B")):
        check(any("] Undocked." in line for line in r["log"])
              and "undocking" not in (r["status"] + r["notice"]).lower(),
              f"{n} was told it undocked, and the undocking message is gone")

    for r, n in ((ra1, "A"), (rb, "B")):
        ids = {s["Id"] for s in r["snapshot"]["Ships"]}
        check({"host", "guest-a", "guest-b"} <= ids or {"host", "guest-b"} <= ids,
              f"{n} sees the other players")
        check(ship(r["snapshot"], "host") is not None, f"{n} sees the host's flagship")

    a_first = ship(ra1["snapshot"], "guest-a")
    a_back = ship(ra2["snapshot"], "guest-a")
    check(a_first is not None and a_first["Facing"] != 0, "A turned during the first visit")
    check(a_back is not None and abs(a_back["UniverseX"] - a_first["UniverseX"]) <= 2
          and abs(a_back["UniverseY"] - a_first["UniverseY"]) <= 2,
          "A came back where it left")

    host_ship = ship(h["snapshot"], "host")
    check(host_ship["UniverseY"] > 1450 + 50, "host flew north")
    with open(save) as f:
        saved = json.load(f)
    ids = {p["id"] for p in saved["players"]}
    check(ids == {"host", "guest-a", "guest-b"}, "save holds all three players")
    check(all(not p["undock_pending"] for p in saved["players"]),
          "undocking recorded as shown")

    # The host restarts from the save; A rejoins the restored game. The
    # save keeps the hyperspace encounters rolled meanwhile (two Slylandro
    # probes, flying at the players), and whoever one reaches after the
    # load is moved by the meeting (the host's flagship 84 to 88 units off
    # in about one run in three), so the load is given a copy without them:
    # these checks are of the players' places, the encounters' reload is
    # HostSave's tests'.
    with open(save) as f:
        unmet = json.load(f)
    unmet.pop("encounters", None)   # left out, as a save with none has it
    save_unmet = os.path.join(out, "save-unmet.json")
    with open(save_unmet, "w") as f:
        json.dump(unmet, f)
    save2 = os.path.join(out, "save2.json")
    host2 = start(out, "host2", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--load", save_unmet, "--save", save2,
                  "--script", "none:500", "--quit-after", "96")
    time.sleep(1)
    a3 = start(out, "a3", "--join", f"127.0.0.1:{PORT}", "--name", "A",
               "--id", "guest-a", "--script", "none:500", "--quit-after", "36")
    for p in (a3, host2):
        p.wait(timeout=60)
    h2, ra3 = report(out, "host2"), report(out, "a3")
    saved_a = next(p for p in saved["players"] if p["id"] == "guest-a")
    a_restored = ship(ra3["snapshot"], "guest-a")
    check(ra3["welcome"] == "Rejoined", "A rejoins a game the host loaded from its save")
    check(a_restored is not None
          and (a_restored["LogX"], a_restored["LogY"]) ==
          (saved_a["flight"]["log_x"], saved_a["flight"]["log_y"]),
          "A is exactly where the save left it")
    check(ship(h2["snapshot"], "host")["LogY"] == next(
        p for p in saved["players"] if p["id"] == "host")["flight"]["log_y"],
        "host's flagship is where the save left it")

    # Snapshots are deltas from what each guest has (stage 2b, item 4).
    for name, r in (("A", ra1), ("B", rb)):
        n = r["snapshots"]
        check(n["full"] >= 1 and n["deltas"] > 10 * n["full"] and n["bad"] == 0,
              f"{name} got deltas after a full snapshot ({n['full']} full, {n['deltas']} deltas)")


@scenario("orbit", procs=2, seconds=18)
def scenario_orbit(t):
    out, PORT, check = t.out, t.port, t.check
    # Stage 2: the host starts in orbit round Earth's Moon; guest C joins
    # and undocks in Earth's inner system; the host scans from the orbit
    # menu (Scan, Auto scan; 5.1 s for the three scans), closes the scan
    # menu, chooses Navigate to leave orbit, and both fly in the Sol system.
    save3 = os.path.join(out, "save3.json")
    host3 = start(out, "host3", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", save3,
                  "--start-orbit", "82:2:1",
                  "--script", "none:40,select:2,select:2,none:150,cancel:2,up:2,select:2,none:500",
                  "--quit-after", "420")
    time.sleep(1)
    c = start(out, "c", "--join", f"127.0.0.1:{PORT}", "--name", "C",
              "--id", "guest-c", "--script", "none:500", "--quit-after", "330")
    for p in (c, host3):
        p.wait(timeout=60)
    h3, rc = report(out, "host3"), report(out, "c")
    check(any("Starting in orbit" in line for line in h3["log"]),
          "host 3 started in orbit round Earth's Moon")
    check(any("Scan started: AutoScan" in line for line in h3["log"]),
          "the host started an auto scan from the orbit menu")
    # The Moon's nodes, as UQM generates them: 9 mineral deposits, 1
    # energy source and the 10 Brainbox Bulldozers.
    check(any("Scan done: 9 mineral, 1 energy, 10 life shown" in line for line in h3["log"]),
          "the auto scan showed the Moon's 9 mineral, 1 energy and 10 life nodes")
    check(any("Leaving orbit" in line for line in h3["log"]),
          "the host chose Navigate to leave orbit")
    check(rc["welcome"] == "Joined", "C is Joined while the host is in a system")
    check(any("Undocking" in line for line in rc["log"]), "C saw the undocking scene")
    c_ship, c_host = ship(rc["snapshot"], "guest-c"), ship(rc["snapshot"], "host")
    check(c_ship is not None and c_ship["Activity"] == INNER
          and c_ship["SystemStar"] == 82 and c_ship["InnerPlanet"] == 2,
          "C is in Earth's inner system (it undocked next to the host's world)")
    # Order of what C saw, from its log, not from when the processes ran.
    seen = [line.split("] ", 1)[1] for line in rc["log"] if "] Saw host " in line]
    check(len(seen) >= 2 and seen[0].startswith("Saw host Orbit")
          and seen[1].startswith("Saw host InnerSystem"),
          "C saw the host in orbit, then flying after it left orbit")
    check(c_host is not None and c_host["SystemStar"] == 82,
          "C sees the host in the same system")
    h3_host = ship(h3["snapshot"], "host")
    check(h3_host is not None and h3_host["Activity"] == INNER,
          "host left orbit and flies in Earth's inner system")
    with open(save3) as f:
        saved3 = json.load(f)
    check(saved3["version"] >= 4 and all(p.get("system_star") == 82
                                         for p in saved3["players"]),
          "the save keeps both ships in the Sol system")

    # Snapshots are deltas from what each guest has (stage 2b, item 4).
    for name, r in (("C", rc),):
        n = r["snapshots"]
        check(n["full"] >= 1 and n["deltas"] > 10 * n["full"] and n["bad"] == 0,
              f"{name} got deltas after a full snapshot ({n['full']} full, {n['deltas']} deltas)")


@scenario("host-quits", procs=2, seconds=5)
def scenario_host_quits(t):
    out, PORT, check = t.out, t.port, t.check
    # The host quits while guest D is still undocking: D says the host
    # closed the game, and doesn't go on to undock or send to the host.
    save4 = os.path.join(out, "save4.json")
    host4 = start(out, "host4", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", save4,
                  "--quit-after-join", "24", "--quit-after", "600")
    time.sleep(1)
    d = start(out, "d", "--join", f"127.0.0.1:{PORT}", "--name", "D",
              "--id", "guest-d", "--script", "none:500", "--quit-after", "600")
    for p in (d, host4):
        p.wait(timeout=60)
    rd = report(out, "d")
    lines = [line.split("] ", 1)[1] for line in rd["log"]]
    closed = lines.index("The host closed the game.") if "The host closed the game." in lines else -1
    check(rd["welcome"] == "Joined" and "Undocking" in lines, "D joined and started undocking")
    check(closed >= 0 and not any(l.startswith("Undocked") for l in lines),
          "D was told the host closed the game before it finished undocking")
    # (Since stage 6a item 5 its game then ends at the main menu, where a headless run with no key ends.)
    check(closed >= 0 and rd["status"] == "The host closed the game."
          and lines[closed + 1:] == ["The game is over: the main menu (The host closed the game.)",
                                     "The main menu, with no key to press (a testing run): the program ends"],
          "nothing happened on D after the host closed the game but its going back to the main menu")


@scenario("lossy", procs=2, seconds=16)
def scenario_lossy(t):
    out, PORT, RELAY_PORT, check, say = t.out, t.port, t.relay_port, t.check, t.say
    # Through a relay that loses a fifth of the packets each way, guest E
    # still joins, flies by its own input, and rebuilds the host's
    # snapshots from deltas.
    relay = LossyRelay(RELAY_PORT, PORT, 0.2)
    host5 = start(out, "host5", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", os.path.join(out, "save5.json"),
                  "--start-at", "1752:1450", "--script", "thrust:60,left:6,thrust:60,none:500",
                  "--quit-after", "360")
    time.sleep(1)
    e = start(out, "e", "--join", f"127.0.0.1:{RELAY_PORT}", "--name", "E",
              "--id", "guest-e", "--script", "right:12,thrust:60,none:500", "--quit-after", "240")
    for p in (e, host5):
        p.wait(timeout=90)
    relay.close()
    re_ = report(out, "e")
    n = re_["snapshots"]
    say(f"     relay: {relay.dropped} of {relay.dropped + relay.passed} datagrams lost; "
          f"E: {n['full']} full, {n['deltas']} deltas, {n['without_base']} without a base, {n['bad']} bad")
    check(relay.dropped > 50, "the relay lost packets")
    check(re_["welcome"] == "Joined", "E joined through the lossy relay")
    check(n["deltas"] > 100 and n["deltas"] > 10 * n["full"] and n["bad"] == 0,
          "E rebuilt the host's snapshots from deltas")
    # E's own ship, as the host's snapshots give it.
    e_ship, e_host = ship(re_["snapshot"], "guest-e"), ship(re_["snapshot"], "host")
    check(e_ship is not None and e_ship["Facing"] != 0,
          "E turned by its own input, sent through the relay")
    check(e_host is not None and e_host["UniverseY"] > 1450 + 20 and e_host["Facing"] != 0,
          "E saw the host fly north and turn")


@scenario("landing", procs=2, seconds=26)
def scenario_landing(t):
    out, PORT, check, say = t.out, t.port, t.check, t.say
    # Stage 2b, item 9: the host and guest F both orbit Luna (F put there as
    # it joins); each opens the scan menu, chooses Dispatch lander and picks
    # the site in the middle of the map; both land on Luna's one surface and
    # see each other's lander, drive and fire, take off and are back in
    # orbit with their crew. The save keeps them in orbit. The long wait is
    # the lander's flight from its ship (about 50 frames) and its landing.
    lander_script = ("none:40,select:2,down:2,select:2,select:2,none:110,thrust:30,right:8,"
                     "thrust+fire:40,left:6,thrust:30,takeoff:4,none:400")
    save6 = os.path.join(out, "save6.json")
    host6 = start(out, "host6", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", save6,
                  "--start-orbit", "82:2:1", "--guests-in-orbit",
                  "--script", lander_script, "--quit-after", "560")
    time.sleep(1)
    f = start(out, "f", "--join", f"127.0.0.1:{PORT}", "--name", "F",
              "--id", "guest-f", "--script", lander_script, "--quit-after", "480")
    for p in (f, host6):
        p.wait(timeout=90)
    h6, rf = report(out, "host6"), report(out, "f")
    hl = [line.split("] ", 1)[1] for line in h6["log"]]
    fl = [line.split("] ", 1)[1] for line in rf["log"]]
    check(rf["welcome"] == "Joined", "F joined the host in orbit round Luna")
    check("host: lander down at 484, 148" in hl and "guest-f: lander down at 484, 148" in hl,
          "the host sent both landers down where they picked")
    for name, lines in (("host", hl), ("F", fl)):
        check("Landed" in lines, f"{name}'s lander landed on Luna")
        check(any(l.startswith("Back in orbit: crew") for l in lines), f"{name}'s lander took off and is back in orbit")
    check("Saw guest-f's lander" in hl and "Saw host's lander" in fl,
          "the host and F each saw the other's lander on the one surface")
    check(any(l.startswith("Saw guest-f Planetside") for l in fl) and any(l.startswith("Saw host Planetside") for l in fl),
          "F saw both ships on the surface")
    back_f = next((l for l in fl if l.startswith("Back in orbit")), "")
    back_h = next((l for l in hl if l.startswith("Back in orbit")), "")
    check("crew 10, landers 1" in back_f and "crew 50, landers 1" in back_h,
          "both came back with their crew and lander")
    f_ship, f_host = ship(rf["snapshot"], "guest-f"), ship(rf["snapshot"], "host")
    check(f_ship is not None and f_ship["Activity"] == ORBIT and f_host is not None and f_host["Activity"] == ORBIT,
          "F's last snapshot has both ships back in orbit")
    with open(save6) as fh:
        saved6 = json.load(fh)
    check(all(p.get("system", {}).get("orbit_moon") == 1 for p in saved6["players"]),
          "the save keeps both ships in orbit round Luna")
    n = rf["snapshots"]
    check(n["bad"] == 0 and n["deltas"] > 10 * n["full"], f"F got deltas with its surface ({n['full']} full, {n['deltas']} deltas)")
    # Stage 6c item 7: each heard its own lander from the wire, once (a departure, a return, its few shots: the
    # other's, landed beside it with the same keys, would double them), and its own menu's keys on the menus' channel.
    for name, r in (("the host", h6), ("F", rf)):
        a = r.get("audio") or {}
        lander, menu = a.get("lander_sounds") or {}, a.get("menu_sounds") or {}
        say(f"     audio: {name}'s lander {lander}, menus {menu}, by channel {a.get('effects_by_channel')}")
        check(lander.get("Departs") == 1 and lander.get("Returns") == 1 and 2 <= lander.get("Shoots", 0) <= 5,
              f"{name} heard its own lander's departure, shots and return, not the other's ({lander})")
        check(menu == {"Success": 3, "Move": 1} and (a.get("effects_by_channel") or [0])[0] == 4,
              f"{name}'s orbit menu sounded its own four keys on the menus' channel ({menu})")


@scenario("talk", procs=2, seconds=20)
def scenario_talk(t):
    out, PORT, check = t.out, t.port, t.check
    # Stage 3a, item 6: the host starts in the commander's talk at Earth's
    # starbase, a story talk; guest G joins and watches it while the game
    # waits. The host replies once (Enter); G sees the next set of
    # replies, and that the host is the one replying.
    host7 = start(out, "host7", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", os.path.join(out, "save7.json"),
                  "--start-visit", "--script", "none:150,select:1,none:400", "--quit-after", "420")
    time.sleep(1)
    g = start(out, "g", "--join", f"127.0.0.1:{PORT}", "--name", "G",
              "--id", "guest-g", "--quit-after", "330")
    for p in (g, host7):
        p.wait(timeout=90)
    h7, rg = report(out, "host7"), report(out, "g")
    hl7 = [line.split("] ", 1)[1] for line in h7["log"]]
    check(rg["welcome"] == "Joined", "G joined the host in its talk with the commander")
    check(any(l.startswith("Starting in the Commander talk") for l in hl7), "the host started in the commander's talk")
    check("host: reply 0" in hl7, "the host replied")
    talk = rg.get("talk")
    check(rg.get("story_pause") == "host", "G's last snapshot says the game waits for the host's talk")
    check(talk is not None and talk["Replier"] == "host" and talk["Script"] == "comandr"
          and talk["Round"] >= 2 and len(talk["Replies"]) > 0 and len(talk["Lines"]) > 0,
          "G watched the talk: the commander's lines and the replies after the host's, which the host answers")
    g_host = ship(rg["snapshot"], "host")
    check(g_host is not None and g_host["Activity"] == 5, "G saw the host's ship in its talk")
    # Stage 6c item 6: the talk's song, on each client's own screen (logged: headless runs play nothing).
    for name, r in (("the host", h7), ("G", rg)):
        a = r.get("audio") or {}
        check(a.get("backend") == "log" and "comm.commander.music" in (a.get("music") or []),
              f"{name} played the commander's talk's song (logged: {a.get('music')})")
    # Stage 6c item 8: each client's own voices, if it has the voice add-on: the clips of the lines its screen showed, in
    # order: the host's hail, then those after its reply; G's those after it, and what it saw of the hail before it.
    last = [c for line in (talk or {}).get("Parts") or [] for part in line for c in part["Clips"]]
    heard = {name: (r.get("audio") or {}).get("speech_clips") or [] for name, r in (("host", h7), ("G", rg))}
    if all((r.get("audio") or {}).get("speech") for r in (h7, rg)):
        hail = heard["host"][:-len(last)] if last else []
        check(len(last) > 0 and len(hail) > 0 and heard["host"][-len(last):] == last,
              f"the host heard its hail's clips, then the last lines' ({heard['host']}; the last lines' {last})")
        check(len(last) > 0 and heard["G"] in (last, hail + last), f"G, watching, heard the lines it was shown ({heard['G']})")
    else:
        check(heard == {"host": [], "G": []}, "without the voice add-on no clip is played")


@scenario("pause", procs=2, seconds=14)
def scenario_pause(t):
    out, PORT, check = t.out, t.port, t.check
    # Stage 4a, item 10: the host flies, then presses its pause key; guest
    # P joins and is shown the pause; the host's ship stays where it
    # stopped, in the host's last snapshot and in P's.
    host8 = start(out, "host8", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", os.path.join(out, "save8.json"),
                  "--start-at", "1752:1450", "--script", "thrust:60,pause:1,thrust:500", "--quit-after", "300")
    time.sleep(1)
    gp = start(out, "p", "--join", f"127.0.0.1:{PORT}", "--name", "P",
               "--id", "guest-p", "--script", "thrust:500", "--quit-after", "200")
    for proc in (gp, host8):
        proc.wait(timeout=90)
    h8, rp = report(out, "host8"), report(out, "p")
    hl8 = [line.split("] ", 1)[1] for line in h8["log"]]
    check("The host paused the game" in hl8, "the host's pause key paused the game")
    check(h8.get("host_paused") is True and rp.get("host_paused") is True, "the host and guest P were shown the pause")
    p_host = ship(rp["snapshot"], "host")
    h_host = ship(h8["snapshot"], "host")
    check(p_host is not None and h_host is not None and (p_host["LogX"], p_host["LogY"]) == (h_host["LogX"], h_host["LogY"]),
          "the host's ship stayed where it stopped, for P as for the host")


@scenario("battle", procs=2, seconds=23)
def scenario_battle(t):
    out, PORT, RELAY_PORT, check, say = t.out, t.port, t.relay_port, t.check, t.say
    # Stage 4a, item 11: the host starts in a battle by Earth; guest Q
    # joins through the lossy relay, into the battle (put by the marker as
    # it joins, --guests-in-battle), and fires and uses its special. Q is
    # told it joined, sees its battle every frame (its own ship, the
    # enemy's status), and what that costs is measured. The battle
    # is the same every run but for the host's frame Q joins at (its seed is
    # the frame it starts at), and Q stays long enough to hear the enemy
    # whichever that is: joining at 46 it's heard from 478, at 45 to 52 not
    # by 260 or so. No battle was over before 565.
    relay = LossyRelay(RELAY_PORT, PORT, 0.2)
    host9 = start(out, "host9", "--host", "--no-upnp", "--port", PORT,
                  "--name", "Host", "--id", "host", "--save", os.path.join(out, "save9.json"),
                  "--start-fleet", "", "--start-battle", "ilwrath", "--guests-in-battle",
                  "--script", "left:4,thrust:640", "--quit-after", "540")
    time.sleep(1)
    q = start(out, "q", "--join", f"127.0.0.1:{RELAY_PORT}", "--name", "Q",
              "--id", "guest-q", "--script", "special+fire:640", "--quit-after", "480")
    for proc in (q, host9):
        proc.wait(timeout=90)
    relay.close()
    rq = report(out, "q")
    n = rq["snapshots"]
    per = n["bytes"] / max(1, n["full"] + n["deltas"])
    say(f"     battle over the relay: {relay.dropped} of {relay.dropped + relay.passed} datagrams lost; "
          f"Q: {n['full']} full, {n['deltas']} deltas, {n['in_battle']} with its battle, {n['bytes']} bytes "
          f"({per:.0f} a snapshot)")
    check(rq["welcome"] == "Joined", "Q joined through the lossy relay")
    check("Joined" in (rq.get("battle_notices") or []), "Q was told it joined the battle")
    check(n["in_battle"] > 100 and n["bad"] == 0, "Q was sent its battle, frame after frame")
    battle = rq.get("battle")
    check(battle is not None and battle["enemy"] == "ilwrath" and battle["ships"] >= 2 and battle["elements"] > 0,
          "Q's battle has the enemy, both ships and their elements")
    check(per < 1500, f"a battle's snapshot costs under 1,500 bytes ({per:.0f})")
    # Stage 6c item 4: the battle's sounds on the wire. Q hears what its snapshots carried, each frame's once and in
    # order (a lost snapshot's with a later one: the last few frames repeated), placed at their elements.
    snd = rq.get("sounds") or {}
    cues = snd.get("cues") or {}
    played = cues.get("flushed", 0) + cues.get("at_once", 0)
    say(f"     sounds: Q heard {played} ({cues.get('placed', 0)} placed, {cues.get('Stop', 0)} stops), "
          f"{snd.get('late_frames')} frames from a later snapshot, banks {', '.join(snd.get('banks') or [])}")
    check(played > 20 and cues.get("placed", 0) > 0 and snd.get("banks") and snd.get("out_of_order") == 0,
          f"Q heard its battle's sounds, placed, in order ({played} played)")
    check((snd.get("late_frames") or 0) > 0, f"Q heard a lost snapshot's sounds with a later one ({snd.get('late_frames')} frames)")
    # Stage 6c item 6: Q's sound played them (logged): the battle music on the music voice, the effects on UQM's four
    # game channels at half volume, none on the menus' channel, none placed (positional sound off by default).
    qa = rq.get("audio") or {}
    by_channel = qa.get("effects_by_channel") or [0] * 5
    say(f"     audio: Q played {qa.get('effects')} effects by channel {by_channel}, music {qa.get('music')}")
    check(qa.get("music") == ["music.battle"] and qa.get("effects") == played and by_channel[0] == 0
          and sum(1 for c in by_channel[1:] if c > 0) >= 2,
          f"Q's sound played the battle music and every sound it heard on the game's channels ({qa.get('effects')} of {played})")
    check(qa.get("positional") is False and qa.get("placed_effects") == 0
          and any(" gain 0.498 pan 0" in l for l in qa.get("lines") or []),
          "Q's effects played unplaced at half volume (positional sound off by default)")


@scenario("fleet", procs=2, seconds=18)
def scenario_fleet(t):
    out, PORT, check = t.out, t.port, t.check
    # Stage 4b, item 9: the host starts in a battle with two fleet ships
    # and picks the Arilou; guest R joins into the battle (once the host
    # has chosen) and fights on while the Arilou retreats and the host is
    # on the pick screen again. R sees the host's fleet in the host's ship,
    # the battle's marker with its race, and the host's fleet ships and
    # pick screen in its battle.
    host10 = start(out, "host10", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", os.path.join(out, "save10.json"),
                   "--start-fleet", "spathi:5,arilou", "--start-battle", "ilwrath", "--guests-in-battle",
                   "--script", "none:60,menuleft:1,menuleft:1,select:1,none:40,takeoff:150,none:400", "--quit-after", "420")
    time.sleep(1)
    gr = start(out, "r", "--join", f"127.0.0.1:{PORT}", "--name", "R",
               "--id", "guest-r", "--quit-after", "330")
    for proc in (gr, host10):
        proc.wait(timeout=90)
    h10, rr = report(out, "host10"), report(out, "r")
    hl10 = [line.split("] ", 1)[1] for line in h10["log"]]
    check(any(l.startswith("Picked the arilou") for l in hl10), "the host picked the Arilou")
    check(rr["welcome"] == "Joined" and "Joined" in (rr.get("battle_notices") or []), "R joined the host's battle")
    r_host = ship(rr["snapshot"], "host")
    r_fleet = [(s["Race"], s["Crew"], s["Slot"]) for s in ((r_host or {}).get("Fleet") or {}).get("Ships", [])]
    check(r_fleet == [("SPATHI_SHIP", 5, 0), ("ARILOU_SHIP", 6, 1)], f"R saw the host's fleet in the host's ship ({r_fleet})")
    r_markers = [m.get("EnemyShip") for m in (rr["snapshot"] or {}).get("Markers") or []]
    check(r_markers == ["ilwrath"], f"R saw the battle's marker with its race ({r_markers})")
    armadas = ((rr.get("battle") or {}).get("armadas")) or []
    a = armadas[0] if len(armadas) == 1 else {}
    a_ships = [(s["ship"], s["exit"], s["flown"], s["can_pick"]) for s in a.get("ships", [])]
    check(a.get("player") == "host" and a.get("picking") is True
          and a_ships == [("spathi", None, False, True), ("arilou", "Retreated", True, False)],
          f"R saw the host on the pick screen, the Arilou retreated and the Spathi to pick ({a.get('picking')}, {a_ships})")


@scenario("limpets", procs=2, seconds=30, calm=4)
def scenario_limpets(t):
    out, PORT, RELAY_PORT, check, say = t.out, t.port, t.relay_port, t.check, t.say
    # Stage 4b, item 10: the VUX's limpets' marks on the wire (they grow as
    # they stick: item 9's note). The host starts in a battle against a VUX;
    # guest S joins through the lossy relay and thrusts. The VUX's limpets
    # go on whichever ship they hit (in the runs so far the host's flagship,
    # none on S's own, but that depends on the run): what S's snapshots cost
    # is measured, with the most marks one ship's captain's window carried
    # in them and the most on S's own. A run reaches a few limpets; 50 on
    # one ship are measured by FleetWireTests'
    # FiftyLimpetsOnOneShipFitASnapshotsBudget. The battle is real-time and
    # its course turns on the host's frame at S's join: joining by frame 44
    # the VUX limpets the host's flagship (4 to 6 marks in every run seen),
    # from 45 it closes and lasers it to death without one (2026-12-08,
    # endgame item 9's review round 4). So S starts half a second after the
    # host, joining at about frame 24 to 37, not a second after (about 36 to
    # 52, the limpets check failing whenever it was 45 or more), and no other
    # scenario starts until S is in (calm).
    relay = LossyRelay(RELAY_PORT, PORT, 0.2)
    host11 = start(out, "host11", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", os.path.join(out, "save11.json"),
                   "--start-fleet", "", "--start-battle", "vux", "--guests-in-battle",
                   "--script", "none:700", "--quit-after", "700")
    time.sleep(0.5)
    gs = start(out, "s", "--join", f"127.0.0.1:{RELAY_PORT}", "--name", "S",
               "--id", "guest-s", "--script", "thrust:600", "--quit-after", "620")
    for proc in (gs, host11):
        proc.wait(timeout=120)
    relay.close()
    rs = report(out, "s")
    joined11 = [line.split("]", 1)[0][1:] for line in report(out, "host11")["log"] if "S (guest-s): Joined" in line]
    n = rs["snapshots"]
    per = n["bytes"] / max(1, n["full"] + n["deltas"])
    say(f"     limpets: up to {n['most_marks']} marks on one ship in a snapshot S was sent ({n['most_own_marks']} on S's own); "
          f"{n['in_battle']} with its battle, {per:.0f} bytes a snapshot, {n['most_battle_bytes']} the most")
    check(rs["welcome"] == "Joined" and n["in_battle"] > 100, "S joined the VUX's battle and was sent it")
    check(n["most_marks"] > 0, f"the VUX's limpets went on the wire ({n['most_marks']} marks on one ship at most; S joined at host frame {', '.join(joined11) or 'none'})")
    check(per < 1500 and n["most_battle_bytes"] < 1500,
          f"a battle with limpets costs under 1,500 bytes a snapshot ({per:.0f}, {n['most_battle_bytes']} at most)")


@scenario("ditties", procs=2, seconds=26)
def scenario_ditties(t):
    out, PORT, check, say = t.out, t.port, t.check, t.say
    # Stage 6c item 6: the battle's music and ditties as each client plays them (logged). The host starts in a battle
    # against the Ilwrath, guest D joining it (with positional sound on, which a headless run can't place: no view);
    # the Ilwrath burns both flagships down (at about frame 500), each death's ditty heard by both, the battle music
    # lowered under it, and the battle's end stopping every effect and the battle music.
    host_d = start(out, "host-ditty", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", os.path.join(out, "save-ditty.json"),
                   "--start-fleet", "", "--start-battle", "ilwrath", "--guests-in-battle", "--script", "fire:700", "--quit-after", "600")
    time.sleep(1)
    gd = start(out, "d", "--join", f"127.0.0.1:{PORT}", "--name", "D", "--id", "guest-d", "--positional-sound",
               "--quit-after", "540")
    for proc in (gd, host_d):
        proc.wait(timeout=120)
    for name, r in (("the host", report(out, "host-ditty")), ("D", report(out, "d"))):
        a = r.get("audio") or {}
        cues = a.get("music_cues") or {}
        say(f"     audio: {name} played music {a.get('music')}, ditties {a.get('ditties')}, {a.get('effects')} effects, "
              f"{a.get('stops')} stops; cues {cues}")
        check(a.get("music") == ["music.battle"] and (a.get("ditties") or [])[:1] == ["ship.ilwrath.ditty"]
              and cues.get("Music volume", 0) >= 1 and cues.get("Music stop", 0) >= 1 and (a.get("stops") or 0) >= 1,
              f"{name} played the battle music, the Ilwrath's ditty over it lowered, and stopped it all at the battle's end")
        check(a.get("positional") is (name == "D") and a.get("placed_effects") == 0,
              f"{name}'s positional sound is {'on (--positional-sound)' if name == 'D' else 'off, the default'}")


@scenario("victory", procs=3, seconds=17)
def scenario_victory(t):
    out, PORT, check = t.out, t.port, t.check
    # The endgame plan's item 6: the victory. The host, its flagship the bomb
    # ship, brings the victory at world frame 96 (--start-ending 96, 4 s);
    # guest V joins at 1 s and is sent it with the host's flagship's slots
    # (the bomb's ten modules among them), and stays on its screen once the
    # host has quit at 10 s, let go, not "closed"; guest W joins at 6 s, after
    # it, and is refused with the victory's words; nothing is saved, so the
    # new game's save file is never written.
    save12 = os.path.join(out, "save12.json")
    host12 = start(out, "host12", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", save12,
                   "--start-bomb-ship", "--start-ending", "96", "--script", "thrust:300", "--quit-after", "240")
    time.sleep(1)
    gv = start(out, "v", "--join", f"127.0.0.1:{PORT}", "--name", "V",
               "--id", "guest-v", "--script", "right:400", "--quit-after", "360")
    time.sleep(5)
    gw = start(out, "w", "--join", f"127.0.0.1:{PORT}", "--name", "W",
               "--id", "guest-w", "--quit-after", "120")
    for proc in (gw, host12, gv):
        proc.wait(timeout=90)
    h12, rv, rw = report(out, "host12"), report(out, "v"), report(out, "w")
    hl12 = [line.split("] ", 1)[1] for line in h12["log"]]
    vl = [line.split("] ", 1)[1] for line in rv["log"]]
    wl = [line.split("] ", 1)[1] for line in rw["log"]]
    check(host12.returncode == 0 and h12.get("won") is True
          and any(l.startswith("Victory: the Sa-Matra is destroyed and the war is won") for l in hl12),
          "the host brought the victory (--start-ending) and is shown it")
    check(rv["welcome"] == "Joined" and rv.get("won") is True and "Victory" in (rv.get("battle_notices") or []),
          "V joined before the victory and was sent it")
    vf, hf = rv.get("victory_flagship"), h12.get("victory_flagship")
    check(vf is not None and vf == hf and sum(1 for m in vf["modules"] if 14 <= m < 20) == 10,
          "V was sent the host's flagship's slots, the bomb ship's, with the victory")
    check(gv.returncode == 0 and rv["status"] != "The host closed the game." and "The host closed the game." not in vl,
          "V stayed on the victory's screen once the host had gone, let go")
    check(any("The game is over: the Sa-Matra is destroyed and the war is won." in l for l in wl)
          and "W (guest-w): GameOver" in hl12, "W, coming after the victory, was refused, saying why")
    check(not os.path.exists(save12), "nothing was saved after the victory")


@scenario("credits", procs=2, seconds=47)
def scenario_credits(t):
    out, PORT, check = t.out, t.port, t.check
    # The endgame plan's item 10: the credits and the out-takes, after each
    # client's own ending. The host brings the victory at 4 s; it and guest
    # V2 (joined at 1 s) each end their ending's sequences with Escs, and
    # each plays the credits with the out-takes on its own screen; the host
    # quits at 35 s, and V2's credits play on, let go, till it quits, its
    # script's Left (at about 39 s) still reaching them (an out-take's
    # lines played again).
    save14 = os.path.join(out, "save14.json")
    endings = "none:120,cancel:120,cancel:120,cancel:120,cancel:120,none:600"
    host14 = start(out, "host14", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", save14,
                   "--start-bomb-ship", "--start-ending", "96", "--script", endings, "--quit-after", "840")
    time.sleep(1)
    gv2 = start(out, "v2", "--join", f"127.0.0.1:{PORT}", "--name", "V", "--id", "guest-v",
                "--script", "none:120,cancel:120,cancel:120,cancel:120,cancel:120,none:300,menuleft:120,none:600",
                "--quit-after", "1080")
    for proc in (host14, gv2):
        proc.wait(timeout=90)
    h14, rv2 = report(out, "host14"), report(out, "v2")
    hl14 = [line.split("] ", 1)[1] for line in h14["log"]]
    v2l = [line.split("] ", 1)[1] for line in rv2["log"]]
    hc, vc = h14.get("credits") or {}, rv2.get("credits") or {}
    check(host14.returncode == 0 and "Ending: over" in hl14 and "Credits: begin" in hl14
          and "Credits: out-take zoqfot" in hl14 and not hc.get("broken") and hc.get("outtakes"),
          "the host played the credits and the out-takes after its ending")
    gone = v2l.index("The host has gone; the game's end stays") if "The host has gone; the game's end stays" in v2l else None
    replayed = [i for i, l in enumerate(v2l) if l.startswith("Credits: out-take ") and l.endswith("(replay)")]
    check(gv2.returncode == 0 and "Ending: over" in v2l and "Credits: begin" in v2l
          and not vc.get("broken") and not vc.get("over") and vc.get("outtakes")
          and rv2["status"] != "The host closed the game." and "The host closed the game." not in v2l
          and gone is not None and gone > v2l.index("Credits: begin")
          and vc.get("ticks", 0) > hc.get("ticks", 0) + 5 * 840,
          "V2 played its own credits after its ending, and they played on once the host had gone "
          f"(its credits' clock {vc.get('ticks')}, the host's at its quit {hc.get('ticks')})")
    check(gone is not None and len(replayed) == 1 and replayed[0] > gone,
          "V2's script's keys reached its credits once the host had gone (its Left paged an out-take's lines back)")
    check(not os.path.exists(save14), "nothing was saved after the victory and the credits")


@scenario("intro", procs=3, seconds=26)
def scenario_intro(t):
    out, PORT, check = t.out, t.port, t.check
    # The endgame plan's item 9: the intro. A new game's host plays it (its
    # script's Esc at 2 s ends it), the game waiting meanwhile under the
    # host's pause, then thrusts; guest X joins at 1 s for the first time:
    # its intro, ended by its Esc 2 s in, then its ship joins and undocks; X
    # comes back and plays none; guest Y joins and quits 2 s into its intro,
    # no ship made, then joins again and plays it again.
    save13 = os.path.join(out, "save13.json")
    host13 = start(out, "host13", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", save13,
                   "--script", "none:48,cancel:1,thrust:600", "--quit-after", "600", intro=True)
    time.sleep(1)
    gx = start(out, "x", "--join", f"127.0.0.1:{PORT}", "--name", "X", "--id", "guest-x",
               "--script", "none:48,cancel:1,none:400", "--quit-after", "144", intro=True)
    gy = start(out, "y", "--join", f"127.0.0.1:{PORT}", "--name", "Y", "--id", "guest-y",
               "--script", "none:400", "--quit-after", "48", intro=True)
    for proc in (gx, gy):
        proc.wait(timeout=60)
    time.sleep(1)
    gx2 = start(out, "x2", "--join", f"127.0.0.1:{PORT}", "--name", "X", "--id", "guest-x",
                "--script", "none:400", "--quit-after", "72", intro=True)
    gy2 = start(out, "y2", "--join", f"127.0.0.1:{PORT}", "--name", "Y", "--id", "guest-y",
                "--script", "none:48,cancel:1,none:400", "--quit-after", "120", intro=True)
    for proc in (gx2, gy2, host13):
        proc.wait(timeout=90)
    h13, rx, rx2, ry, ry2 = (report(out, n) for n in ("host13", "x", "x2", "y", "y2"))
    hl13 = [line.split("] ", 1)[1] for line in h13["log"]]
    xl, x2l, yl, y2l = ([line.split("] ", 1)[1] for line in r["log"]] for r in (rx, rx2, ry, ry2))
    hi = h13.get("intro") or {}
    check(host13.returncode == 0 and "New game: the intro plays on the host's screen, the game waiting for it" in hl13
          and "The host's intro is over: the game starts" in hl13
          and hi.get("over") and any(s.endswith("cancel") for s in hi.get("shows", [])),
          "a new game's host played the intro, ended by its Esc, and the game started")
    x_host = ship(h13["snapshot"], "host")
    check(x_host["SystemStar"] == 82 and (x_host["IpVelocityX"], x_host["IpVelocityY"]) != (0, 0),
          "the new game started in the Sol system, and the host flew there once its intro was over")
    check(rx["welcome"] == "Joined" and "Intro: base/cutscene/intro/intro.txt ends (cancelled)" in xl
          and "Undocking" in xl and xl.index("The intro is over") < xl.index("Undocking"),
          "X's first join played the intro on X's screen, ended by X's Esc, then X undocked")
    check("X (guest-x): Intro" in hl13 and "X (guest-x): the intro is over, Joined" in hl13,
          "the host made X's ship only as X's intro ended")
    check(rx2["welcome"] == "Rejoined" and "The intro begins" not in x2l, "X back played no intro")
    check("The intro begins" in yl and "guest-y left during the intro, before their ship joined" in hl13,
          "Y left mid-intro, its ship never made")
    check("The intro begins" in y2l and "Y (guest-y): Intro" in hl13 and hl13.count("Y (guest-y): Intro") == 2,
          "Y's next join was a first join again, the intro again")
    with open(save13) as f:
        saved13 = json.load(f)
    check({p["id"] for p in saved13["players"]} == {"host", "guest-x", "guest-y"},
          "the save holds X and Y once their intros were over")


@scenario("version", procs=2, seconds=6)
def scenario_version(t):
    out, PORT, check = t.out, t.port, t.check
    # The handshake's version (protocol 47, the endgame plan's item 9, review
    # round 2): guest Z says it is protocol 1 (--hello-version, testing
    # only); the host refuses it saying the mismatch, and Z, reading the
    # host's welcome as another version's, says the same and keeps saying it
    # once the host lets it go, not "The host closed the game." (logged, so
    # the host is seen to have let it go before it quit: a refused client
    # quits a second after it's let go, not a second after the refusal,
    # endgame item 9's review round 4).
    save14 = os.path.join(out, "save14.json")
    host14 = start(out, "host14", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", save14, "--quit-after", "120")
    time.sleep(1)
    gz = start(out, "z", "--join", f"127.0.0.1:{PORT}", "--name", "Z", "--id", "guest-z",
               "--hello-version", "1", "--quit-after", "240")
    for proc in (gz, host14):
        proc.wait(timeout=60)
    h14, rz = report(out, "host14"), report(out, "z")
    hl14 = [line.split("] ", 1)[1] for line in h14["log"]]
    zl = [line.split("] ", 1)[1] for line in rz["log"]]
    said = [l for l in hl14 if "refused, protocol 1 (Version mismatch: host " in l and l.endswith(", you 1.)")]
    check(len(said) == 1 and not any("Z (guest-z)" in l for l in hl14),
          "the host refused a guest of another protocol version, saying the mismatch")
    zsaid = rz["status"]
    check(gz.returncode == 1 and zsaid.startswith("Version mismatch: host ") and zsaid.endswith(", you 1.")
          and zsaid in zl and rz.get("welcome") is None and "The host closed the game." in zl,
          "the guest of another version said the mismatch and kept saying it once let go")
    check(rz["menu"]["popup"] == zsaid and f"The game is over: the main menu ({zsaid})" in zl
          and zl[-1] == "The main menu, with no key to press (a testing run): the program ends",
          "Z's game ended back at its main menu, which said the mismatch")


@scenario("full-game", procs=5, seconds=16)
def scenario_full_game(t):
    out, PORT, check = t.out, t.port, t.check
    # A full game (audit finding F35): with the host and three guests in,
    # a fifth player connects (the host keeps a connection spare for it),
    # is told the game is full, and is let go; the four play on.
    # The first guest and the fifth have Sound off in their settings: the guest's holds once it's in, the fifth,
    # let into no game, hears its menus.
    for name in ("seat1", "fifth"):
        with open(os.path.join(out, name + "-settings.json"), "w") as f:
            json.dump({"sound_on": False}, f)
    save15 = os.path.join(out, "save15.json")
    host15 = start(out, "host15", "--host", "--no-upnp", "--port", PORT,
                   "--name", "Host", "--id", "host", "--save", save15, "--quit-after", "360")
    time.sleep(1)
    seated = [start(out, f"seat{i}", "--join", f"127.0.0.1:{PORT}", "--name", f"S{i}", "--id", f"guest-s{i}",
                    "--quit-after", "300") for i in range(1, 4)]
    time.sleep(4)
    # The fifth joins from the main menu's join screen (stage 6a item 6): New Game, Join, the address typed in the Host
    # line (the Port line --port's), Up twice to Connect; the script waits for the host's answer, then its Select
    # closes the refusal, back at the main menu, where it ends with no key left.
    fifth = start(out, "fifth", "--port", PORT, "--name", "Fifth", "--id", "guest-fifth",
                  "--menu-script", "key,select,right,select,select,type:127.0.0.1,select,up,up,select,select",
                  "--quit-after", "240", env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-fifth")))
    for proc in (fifth, *seated, host15):
        proc.wait(timeout=90)
    h15, r5 = report(out, "host15"), report(out, "fifth")
    hl15 = [line.split("] ", 1)[1] for line in h15["log"]]
    fl = [line.split("] ", 1)[1] for line in r5["log"]]
    check(all(report(out, f"seat{i}").get("welcome") == "Joined" for i in range(1, 4)),
          "three guests joined the host")
    check(r5.get("welcome") is None and r5["status"] == "The game is full (4 players)." and fifth.returncode == 1,
          "a fifth player was told the game is full, not that the host couldn't be reached")
    full_said = fl.index("The join screen: The game is full (4 players).") \
        if "The join screen: The game is full (4 players)." in fl else None
    check(f"The join screen: connecting to 127.0.0.1:{PORT} as Fifth" in fl and full_said is not None
          and fl[full_said + 1:] == ["The join screen closed: back to the main menu", "The game is over: the main menu",
                                     "The main menu, with no key to press (a testing run): the program ends"]
          and r5["menu"]["join_said"] == "The game is full (4 players)." and r5["menu"]["phase"] == "Menu"
          and r5["menu"]["box"] == "None",
          "the fifth, joining from the join screen, was told there the game is full, and its Select went back to the main menu")
    check(any("Fifth (guest-fifth): Full" in l for l in hl15), "the host refused the fifth player as full")
    sound = {name: (r.get("audio") or {}).get("sound_on") for name, r in
             (("seat1", report(out, "seat1")), ("seat2", report(out, "seat2")), ("fifth", r5))}
    check(sound == {"seat1": False, "seat2": True, "fifth": True} and not r5["settings"]["sound_on"],
          f"Sound off in the settings held for the guest who joined, not for the refused one's menus ({sound})")


@scenario("save-screen", procs=1, seconds=18)
def scenario_save_screen(t):
    out, PORT, check = t.out, t.port, t.check
    # The save/load screen (stage 6a item 2): the host's, opened by the
    # testing entry; a save to slot 2 of a --saves folder, named in place
    # (a Backspace and a character typed after), its summary read back; the
    # Load screen on it.
    saves = os.path.join(out, "saves16")
    host16 = start(out, "host16", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--start-docked", "--saves", saves, "--save-screen", "save:30",
                   "--save-screen-keys", "down,down,select,type:My first save,backspace,type:E,select",
                   "--quit-after", "120")
    host16.wait(timeout=90)
    hl16 = [line.split("] ", 1)[1] for line in report(out, "host16")["log"]]
    slot2 = os.path.join(saves, "slot-02.json")
    summary16 = None
    if os.path.exists(slot2):
        with open(slot2) as f:
            summary16 = json.load(f).get("summary")
    check(host16.returncode == 0 and 'Saved the game in slot 2, named "My first savE"' in hl16
          and "The Save screen closed, the game saved" in hl16,
          "the host saved to slot 2 from the Save screen, the name typed in place")
    check(summary16 is not None and summary16["name"] == "My first savE" and summary16["activity"] == "starbase"
          and summary16["players"] == ["Host"],
          "slot 2's summary reads back: its name, the starbase, the host")
    host17 = start(out, "host17", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--start-docked", "--saves", saves, "--save-screen", "load:30",
                   "--save-screen-keys", "down,select,down,down,select", "--quit-after", "120")
    host17.wait(timeout=90)
    r17 = report(out, "host17")
    hl17 = [line.split("] ", 1)[1] for line in r17["log"]]
    check(host17.returncode == 0 and "The Load screen opened on autosave 1" in hl17
          and "Loading slot 2" in hl17 and not any("Loading slot 0" in l for l in hl17)
          and any(l.startswith('Loaded slot 2 ("My first savE") into the running game: game ') for l in hl17)
          and "The Load screen closed, the game loaded" in hl17,
          "the Load screen opened on the autosave, refused the empty slot 0 under it and loaded slot 2 into the running game")
    # A slot that lists but won't load (its summary whole, the rest cut short) is UQM's failed load: back to the
    # list, the problem said, the game as it was.
    saves17b = os.path.join(out, "saves17b")
    os.makedirs(saves17b, exist_ok=True)
    if os.path.exists(slot2):
        with open(slot2) as f:
            text = f.read()
        with open(os.path.join(saves17b, "slot-03.json"), "w") as f:
            f.write(text[:len(text) * 2 // 3])
    host17b = start(out, "host17b", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                    "--start-docked", "--saves", saves17b, "--save-screen", "load:30",
                    "--save-screen-keys", "down,down,down,select,escape", "--quit-after", "120")
    host17b.wait(timeout=90)
    hl17b = [line.split("] ", 1)[1] for line in report(out, "host17b")["log"]]
    check(host17b.returncode == 0 and "Loading slot 3" in hl17b
          and any(l.startswith("The game in slot 3 couldn't be loaded: ") for l in hl17b)
          and "The Load screen closed" in hl17b and not any(l.startswith("Loaded ") for l in hl17b),
          "a slot that won't load sent the Load screen back to its list, saying so, the game as it was")


@scenario("no-slots", procs=1, seconds=11)
def scenario_no_slots(t):
    # A testing start with nowhere to save, the save screen refused.
    out, PORT, check = t.out, t.port, t.check
    xdg = os.path.join(out, "xdg18")
    host18 = start(out, "host18", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--start-docked", "--save-screen", "save:30", "--save-screen-keys", "select,select,escape,escape",
                   "--quit-after", "120", env=dict(os.environ, XDG_DATA_HOME=xdg))
    host18.wait(timeout=90)
    hl18 = [line.split("] ", 1)[1] for line in report(out, "host18")["log"]]
    check(host18.returncode == 0 and any(l.startswith("The game couldn't be saved in slot 0: a testing start") for l in hl18)
          and not any(os.path.exists(os.path.join(root, f)) for root, _, files in os.walk(xdg) for f in files
                      if f.startswith("slot-")),
          "a testing start without --saves can't save to a slot, and writes none")
    xdg = os.path.join(out, "xdg19")
    host19 = start(out, "host19", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--start-docked", "--save", os.path.join(out, "host19-save.json"), "--save-screen", "save:30",
                   "--save-screen-keys", "select,select,escape,escape", "--quit-after", "120",
                   env=dict(os.environ, XDG_DATA_HOME=xdg))
    host19.wait(timeout=90)
    hl19 = [line.split("] ", 1)[1] for line in report(out, "host19")["log"]]
    check(host19.returncode == 0 and any(l.startswith("The game couldn't be saved in slot 0: a testing start") for l in hl19)
          and not any(os.path.exists(os.path.join(root, f)) for root, _, files in os.walk(xdg) for f in files
                      if f.startswith("slot-")),
          "a testing start with --save but no --saves can't save to a slot either, and writes none")


# The game menu (stage 6a item 3): saving from each way to it, a solo
# host's world held while it's up; each slot's summary read back. A
# scenario each.
MENU_RUNS = [
    # name, start options, the script to the Save screen, the slot (the cursor moved down from slot 0),
    # the summary's activity and star
    ("menu-hyper", ["--start-at", "1752:1450"], "none:24,cancel:2,down:2,down:2,select:2,select:2", 0,
     "hyperspace", None),
    ("menu-system", ["--start-orbit", "82:3"],
     "none:24,up:2,select:2,none:60,cancel:2,down:2,down:2,select:2,select:2", 1, "interplanetary", 82),
    ("menu-orbit", ["--start-orbit", "82:3"], "none:24,down:2,down:2,down:2,select:2,select:2", 2,
     "planet_orbit", 82),
    # (Since stage 6c item 6 the encounter screen takes no key while the red alert holds it, 104 frames from about
    # frame 82: the script presses Select in it, not taken, then waits it out.)
    ("menu-encounter", ["--start-encounter", "spathi", "--start-at", "1752:1450"],
     "none:100,select:2,none:140,up:2,select:2,select:2", 3, "hyperspace", None),
    ("menu-starbase", ["--start-docked"],
     "none:24,down:2,select:2,none:24,down:2,down:2,select:2,select:2", 4, "starbase", 82),
]


def scenario_game_menu(run, t):
    out, PORT, check = t.out, t.port, t.check
    name, opts, script, slot, activity, star = run
    keys = ",".join(["down"] * slot + ["select", "type:" + name, "select"])
    p = start(out, name, "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
              *opts, "--saves", os.path.join(out, name), "--script", script,
              "--save-screen-keys", keys, "--quit-after", "360",
              env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-" + name)))
    p.wait(timeout=120)
    hl = [line.split("] ", 1)[1] for line in report(out, name)["log"]]
    path = os.path.join(out, name, f"slot-{slot:02d}.json")
    summary = None
    if os.path.exists(path):
        with open(path) as f:
            summary = json.load(f).get("summary")
    check(p.returncode == 0 and any(l.startswith("The game menu, from ") for l in hl)
          and f'Saved the game in slot {slot}, named "{name}"' in hl and "The game menu closed, the game saved" in hl
          and 'The game waits while the host has the game menu or "Really Quit?" up' in hl and "The game goes on" in hl,
          f"{name}: the host saved to slot {slot} from the game menu, the world held meanwhile")
    check(summary is not None and summary["name"] == name and summary["activity"] == activity
          and summary["star"] == star and summary["players"] == ["Host"],
          f"{name}: slot {slot}'s summary reads back: {activity}" + (f" at star {star}" if star is not None else ""))
    if name == "menu-encounter":
        red_alert(out, check)


def red_alert(out, check):
    # Stage 6c item 6: the meeting's red alert, once, the encounter screen held while it plays (rule 18), then silence.
    re_report = report(out, "menu-encounter")
    re_log = [line.split("] ", 1)[1] for line in re_report["log"]]
    re_audio = re_report.get("audio") or {}
    check(re_audio.get("music") == ["music.hyperspace", "music.redalert"]
          and (re_audio.get("music_cues") or {}).get("Music stop") == 2
          and "The red alert holds the encounter screen" in re_log and "The red alert is over: the encounter screen" in re_log,
          f"menu-encounter: the red alert played once at the meeting, holding the encounter screen (music {re_audio.get('music')})")

    def frame_of(lines, text):
        return next((int(line[1:].split("]", 1)[0]) for line in lines if line.split("] ", 1)[1].startswith(text)), None)

    held_at = frame_of(re_report["log"], "The red alert holds the encounter screen")
    over_at = frame_of(re_report["log"], "The red alert is over: the encounter screen")
    up_at = frame_of(re_report["log"], "The encounter screen is up")
    check("Encounter: Select while the red alert holds the screen, not taken" in re_log
          and held_at is not None and over_at is not None and up_at is not None and up_at >= over_at,
          f"menu-encounter: the encounter screen came up only once the red alert was over (held at frame {held_at}, "
          f"over at {over_at}, up at {up_at}), a key pressed meanwhile not taken")


for menu_run in MENU_RUNS:
    scenario(menu_run[0], procs=1, seconds=16)(functools.partial(scenario_game_menu, menu_run))


@scenario("menu-guests", procs=3, seconds=11)
def scenario_menu_guests(t):
    out, PORT, check, say = t.out, t.port, t.check, t.say
    # A host and guests G and H: G's refusals, no hold with guests in, G's
    # quit (a disconnect), the host's F10 quit. The host's script waits on
    # its guests (guests:N), not on time: its game menu opens once both have
    # joined, and its quit comes once G has gone.
    menu_saves = os.path.join(out, "menu-quit")
    hostq = start(out, "menu-host", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                  "--start-at", "1752:1450", "--saves", menu_saves,
                  "--script", "guests:2,cancel:2,down:2,down:2,select:2,none:24,cancel:2,guests:1,none:2,"
                              "f10:2,menuleft:2,select:2",
                  "--quit-after", "2400", env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-menu-quit")))
    time.sleep(1.5)
    # H (no script) first, so it has joined before G, whose script quits about 5 s after its own join: else the
    # host's guests:2 could miss them both in at once.
    guesth = start(out, "menu-guest-h", "--join", "127.0.0.1", "--port", PORT, "--name", "H", "--id", "guest-h",
                   "--quit-after", "2400")
    time.sleep(1.5)
    # G's script starts as it joins; its escort undocks for 48 frames first. After its refusals it names its
    # captain through the game menu's Settings (stage 6a item 8), in hyperspace, their first entry, Sound, turned off on
    # the way (stage 6c item 9), then leaves them and the menu.
    guestg = start(out, "menu-guest", "--join", "127.0.0.1", "--port", PORT, "--name", "G", "--id", "guest-g",
                   "--script", "none:96,cancel:2,down:2,down:2,select:2,select:2,down:2,select:2,"
                               "down:2,down:2,select:2,select:2,down:2,down:2,select:2,type:Gee,select:2,cancel:2,cancel:2,"
                               "f10:2,menuleft:2,select:2",
                   "--quit-after", "2400")
    hostq.wait(timeout=180)
    guestg.wait(timeout=180)
    guesth.wait(timeout=180)
    hq = [line.split("] ", 1)[1] for line in report(out, "menu-host")["log"]]
    rg = report(out, "menu-guest")
    gq = [line.split("] ", 1)[1] for line in rg["log"]]
    rh = report(out, "menu-guest-h")
    check("Game menu: Save: Only the host saves the game." in gq and "Game menu: Load: Only the host loads a game." in gq,
          "G's game menu refused its Save and Load in words")
    # Stage 6c item 7: each refusal of G's sounds for G, and for nobody else (rule 14).
    menus = {name: (r.get("audio") or {}).get("menu_sounds") for name, r in
             (("host", report(out, "menu-host")), ("G", rg), ("H", rh))}
    say(f"     audio: menus {menus}")
    check((menus["G"] or {}).get("Failure") == 2 and menus["host"] and "Failure" not in menus["host"] and menus["H"] == {},
          f"G's refused Save and Load sounded their failure to G alone ({menus})")
    # Stage 6c item 9: G's Settings' Sound off silences G alone from there on, kept in G's settings file.
    sound = {name: ((r.get("audio") or {}).get("sound_on"), (r.get("audio") or {}).get("effects_off"), r["settings"]["sound_on"])
             for name, r in (("host", report(out, "menu-host")), ("G", rg), ("H", rh))}
    with open(os.path.join(out, "menu-guest-settings.json")) as f:
        g_kept = json.load(f)
    check("Settings: Sound OFF" in gq and sound["G"][0] is False and sound["G"][1] > 0 and g_kept["sound_on"] is False
          and g_kept["music_on"] is True and sound["host"] == (True, 0, True) and sound["H"] == (True, 0, True),
          f"G turned its Sound off in the game menu's Settings: its later keys silent, kept in its settings, the others' "
          f"sound on ({sound})")
    check(any(l.startswith("The game menu, from ") for l in hq) and not any(l.startswith("The game waits while the host has") for l in hq),
          "the host's game menu held nothing with guests in")
    menu_autosaves = [f for f in os.listdir(menu_saves) if f.startswith("auto-")] if os.path.isdir(menu_saves) else []
    g_saved = None
    if menu_autosaves:
        with open(os.path.join(menu_saves, menu_autosaves[0])) as f:
            g_saved = next((p for p in json.load(f).get("players", []) if p.get("id") == "guest-g"), None)
    check("Settings" in gq and "Naming the captain" in gq and 'The captain renamed "Gee"' in gq
          and 'guest-g renamed: captain "Gee"' in hq and g_saved is not None and g_saved.get("captain_name") == "Gee",
          "G renamed its captain in hyperspace through the game menu's Settings, the host taking it (in its save)")
    check(guestg.returncode == 0 and "Really Quit? Yes: the game ends" in gq and "Quitting: the game ends" in gq
          and any("guest-g" in l and "left" in l for l in hq),
          "G's Really Quit? answered Yes ended its game, the host seeing it leave")
    check(hostq.returncode == 0 and "Really Quit? (F10)" in hq and "The host quits: the game ends" in hq
          and os.path.isdir(menu_saves) and any(f.startswith("auto-") for f in os.listdir(menu_saves)),
          "the host's F10 Really Quit? answered Yes ended the game, the autosave saved")
    check(rh["status"] == "The host closed the game.", "H was told the host closed the game")


@scenario("load", procs=4, seconds=46)
def scenario_load(t):
    out, PORT, check = t.out, t.port, t.check
    # Loading in a session (stage 6a item 4). First a game with guest A in
    # it, saved to slot 0 from the host's game menu once A has flown a little.
    load_saves = os.path.join(out, "load-first")
    hostl1 = start(out, "load-host1", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--start-at", "1752:1450", "--saves", load_saves,
                   "--script", "guests:1,none:120,cancel:2,down:2,down:2,select:2,select:2",
                   "--save-screen-keys", "select,type:With A,select", "--quit-after-join", "240",
                   env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-load-first")))
    time.sleep(1.5)
    guestl1 = start(out, "load-a1", "--join", "127.0.0.1", "--port", PORT, "--name", "A", "--id", "guest-a",
                    "--script", "none:24,right:6,thrust:40,none:2000", "--quit-after", "2400")
    hostl1.wait(timeout=120)
    guestl1.wait(timeout=120)
    hl1 = [line.split("] ", 1)[1] for line in report(out, "load-host1")["log"]]
    slot0 = os.path.join(load_saves, "slot-00.json")
    saved_l = None
    if os.path.exists(slot0):
        with open(slot0) as f:
            saved_l = json.load(f)
    check(hostl1.returncode == 0 and 'Saved the game in slot 0, named "With A"' in hl1 and saved_l is not None
          and {p["id"] for p in saved_l["players"]} == {"host", "guest-a"},
          "a host with guest A in its game saved it to slot 0")
    # Then another game, A and B (playing the intro, new to the save) in it; the host loads slot 0 from its game
    # menu once both are in (guests:2: B counts while it watches its intro), the server kept open. The load comes
    # during B's first intro, which it resets: B's script, paused while it rejoins, goes on in the intro the load
    # brings, ending it. Should the load come after B ended its first intro, the script's intro:N step waits for
    # the one the load brings and ends that.
    load_saves2 = os.path.join(out, "load-second")
    os.makedirs(load_saves2, exist_ok=True)
    if saved_l is not None:
        shutil.copy(slot0, os.path.join(load_saves2, "slot-00.json"))
    # To slot 0 from the list's end, whether or not the game has an autosave above it by then: slot 49, nine times five
    # back (slot 4), four up.
    to_slot0 = ",".join(["up"] + ["left"] * 9 + ["up"] * 4 + ["select"])
    hostl2 = start(out, "load-host2", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--start-orbit", "82:3", "--saves", load_saves2,
                   "--script", "guests:2,none:24,down:2,down:2,down:2,select:2,down:2,select:2",
                   "--save-screen-keys", to_slot0, "--quit-after-join", "720",
                   env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-load-second")))
    time.sleep(1.5)
    guestl2 = start(out, "load-a2", "--join", "127.0.0.1", "--port", PORT, "--name", "A", "--id", "guest-a",
                    "--script", "none:2000", "--quit-after", "600")
    time.sleep(1.5)
    guestb = start(out, "load-b", "--join", "127.0.0.1", "--port", PORT, "--name", "B", "--id", "guest-b",
                   "--script", "none:120,cancel:1,intro:24,none:48,cancel:1,none:2000", "--quit-after", "600",
                   intro=True)
    # Guest C connects once the load is made (waiting on the host's saying so): a first join of the loaded game,
    # its welcome naming the load, so it takes the game's snapshots and its keys turn its ship.
    loaded_seen = wait_for_log(out, "load-host2", "Loaded a saved game into the session", timeout=120)
    guestc = start(out, "load-c", "--join", "127.0.0.1", "--port", PORT, "--name", "C", "--id", "guest-c",
                   "--script", "none:72,right:12,thrust:24,none:2000", "--quit-after", "360")
    for p in (guestl2, guestb, guestc, hostl2):
        p.wait(timeout=180)
    rl2, ra, rb, rc = (report(out, n) for n in ("load-host2", "load-a2", "load-b", "load-c"))
    hl2, al, bl, cl = ([line.split("] ", 1)[1] for line in r["log"]] for r in (rl2, ra, rb, rc))
    game_l = (saved_l or {}).get("summary", {}).get("game_id")
    saved_la = next((p for p in (saved_l or {}).get("players", []) if p["id"] == "guest-a"), None)
    place = f'log {saved_la["flight"]["log_x"]}:{saved_la["flight"]["log_y"]}' if saved_la else None
    check(hostl2.returncode == 0 and game_l is not None
          and any(l.startswith('Loaded slot 0 ("With A") into the running game: game ' + game_l) for l in hl2)
          and any(l.startswith(f"Loaded a saved game into the session (load 1, game {game_l}): 2 guests told") for l in hl2)
          and "The game menu closed, the game loaded" in hl2,
          "the host loaded slot 0 from its game menu with A and B in its game, both told")
    # (The host's log says where A rejoined: the save went on moving A, which still drifts once back.)
    check(place is not None and any(l.startswith("A (guest-a): Rejoined, in the loaded game, ") and l.endswith(place)
                                    for l in hl2)
          and ra["welcome"] == "Rejoined" and "The host loaded a saved game. (load 1): rejoining it" in al,
          "A, in the save, rejoined the loaded game where the save has its ship")
    told_b = bl.index("The host loaded a saved game. (load 1): rejoining it") \
        if "The host loaded a saved game. (load 1): rejoining it" in bl else len(bl)
    b_intro = hl2.index("B (guest-b): Intro, in the loaded game") if "B (guest-b): Intro, in the loaded game" in hl2 else None
    check(b_intro is not None and "B (guest-b): the intro is over, Joined" in hl2[b_intro:]
          and "The intro begins" in bl[told_b:] and "The intro is over" in bl[told_b:]
          and rb["welcome"] == "Joined" and ship(rb["snapshot"], "guest-b") is not None,
          "B, new to the save, joined the loaded game as a first join, the intro on its screen first")
    c_ship = ship(rc["snapshot"], "guest-c") if rc.get("snapshot") else None
    loaded_at = next((i for i, l in enumerate(hl2) if l.startswith("Loaded a saved game into the session")), None)
    check(loaded_seen and loaded_at is not None and "C (guest-c): Joined" in hl2[loaded_at:]
          and guestc.returncode == 0 and rc["welcome"] == "Joined" and "The host's game is load 1" in cl
          and rc["snapshots"]["full"] + rc["snapshots"]["deltas"] > 24 and c_ship is not None and c_ship["Facing"] != 0,
          "C, connecting after the load, joined the loaded game, its snapshots taken and its keys turning its ship")
    check(not any("intro plays on the host's screen" in l for l in hl2)
          and sorted(f for f in os.listdir(load_saves2) if f.startswith("auto-")) == [f"auto-{game_l}.json"],
          "the host played no intro, and its autosave is the loaded game's")
    # Stage 6c item 6: the load silenced the old game's sound, on the host and on A (each hears both games' songs).
    for name, r in (("the host", rl2), ("A", ra)):
        audio = r.get("audio") or {}
        check((audio.get("stops") or 0) >= 1 and silenced_between_songs(audio),
              f"the load silenced the old game's sound on {name} ({audio.get('stops')} stops)")


@scenario("main-menu", procs=1, seconds=33)
def scenario_main_menu(t):
    out, PORT, check = t.out, t.port, t.check
    # The main menu (stage 6a item 5): a start with no option shows the title
    # and the menu, driven by --menu-script, each run in a scratch
    # XDG_DATA_HOME with a --saves folder. menu-new: New Game, Host (the
    # intro played, its Esc ending it), the game quit by its --script (F10,
    # Yes), back at the menu; New Game and Host again in the same process (a
    # game of its own, the --script afresh), quit again; then the menu's
    # Quit. menu-load, in the same saves folder: Load Game, the Load screen
    # cancelled (back on New Game), Load Game again and an autosave loaded
    # (--save-screen-keys), the game quit; then Quit.
    menu_saves = os.path.join(out, "main-menu-saves")
    menu_env = dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-main-menu"))
    # Both start with Sound and Music off, as an earlier game left them: a new game sets them on, a loaded one doesn't.
    for name in ("menu-new", "menu-load"):
        with open(os.path.join(out, name + "-settings.json"), "w") as f:
            json.dump({"sound_on": False, "music_on": False}, f)

    def switches(name):
        with open(os.path.join(out, name + "-settings.json")) as f:
            kept = json.load(f)
        return kept["sound_on"], kept["music_on"]

    menu_new = start(out, "menu-new", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host", "--saves", menu_saves,
                     "--menu-script", "key,select,select,select,select,select,select,up,select", "--script", QUIT_GAME,
                     "--quit-after", "2400", env=menu_env, intro=True)
    menu_new.wait(timeout=180)
    rn = report(out, "menu-new")
    nl = [line.split("] ", 1)[1] for line in rn["log"]]
    autos = sorted(f for f in os.listdir(menu_saves) if f.startswith("auto-")) if os.path.isdir(menu_saves) else []
    check(menu_new.returncode == 0 and "The title" in nl and "New Game: Host: a new game" in nl
          and nl.index("The title") < nl.index("New Game: Host: a new game") and nl.count("New Game: Host: a new game") == 2
          and nl.count("New game: the intro plays on the host's screen, the game waiting for it") == 2
          and nl.count("The host quits: the game ends") == 2
          and nl.count("The host's game is over: the main menu") == 2 and nl[-1] == "Main menu: Quit: the program ends"
          and rn["menu"]["games"] == 2 and rn["menu"]["visits"] == 3 and len(autos) == 2,
          "menu-new: the title, then a new game hosted from the main menu (its intro played), quit back to the menu, "
          f"a second one in the same process, then Quit ({len(autos)} autosaves)")
    # The host screen (stage 6a item 6) before each game's intro: the port and UPnP off (--no-upnp), its Select closing it.
    screens = [l for l in nl if l.startswith("The host screen: ")]
    hosted_at = [i for i, l in enumerate(nl) if l == "New Game: Host: a new game"]
    shut_at = [i for i, l in enumerate(nl) if l == "The host screen closed: the game goes on"]
    first_intro = [next((i for i, l in enumerate(nl) if i > h and l.startswith("Intro: ") and l.endswith(" begins")), None)
                   for h in hosted_at]
    check(rn["menu"]["host_screens"] == 2 and len(screens) == 2
          and all(l.startswith(f"The host screen: Hosting on port {PORT}. / ") and " / UPnP is off: " in l for l in screens)
          and len(shut_at) == 2 and len(hosted_at) == 2
          and all(i is not None and h < s < i for h, s, i in zip(hosted_at, shut_at, first_intro)),
          "menu-new: each game hosted from the menu showed the host screen (its port, UPnP off), the intro after it closed")
    # Stage 6c item 6: the first game's end silenced its sound before the second's. (The report's account is taken as
    # the second ends, before that end's own stop: EndGame's _lastGameReport.)
    audio = rn.get("audio") or {}
    check((audio.get("stops") or 0) >= 1 and silenced_between_songs(audio),
          f"menu-new: the first game's end silenced its sound before the second game ({audio.get('stops')} stops)")
    # Stage 6c item 7: New Game and Host, twice, and "Really Quit?"'s Left and Enter in each game (the title's key, the
    # host screen's and the intro's have no sound).
    check(audio.get("menu_sounds") == {"Success": 6, "Move": 2},
          f"menu-new: the menus' keys sounded, by each menu's own ({audio.get('menu_sounds')})")
    check(nl.count("A new game: Sound and Music on") == 1 and switches("menu-new") == (True, True) and audio.get("sound_on") is True,
          f"menu-new: the first new game set Sound and Music on again, kept in the settings {switches('menu-new')}")
    menu_load = start(out, "menu-load", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host", "--saves", menu_saves,
                      "--menu-script", "key,down,select,down,select,select,up,select", "--save-screen-keys", "cancel,select",
                      "--script", QUIT_GAME, "--quit-after", "2400", env=menu_env)
    menu_load.wait(timeout=180)
    rl = report(out, "menu-load")
    ll = [line.split("] ", 1)[1] for line in rl["log"]]
    closed = ll.index("The Load screen closed") if "The Load screen closed" in ll else None
    loaded = next((l for l in ll if l.startswith("Load Game: ") and " loaded: game " in l), None)
    loaded_id = loaded.rsplit(" ", 1)[1] if loaded else None
    check(menu_load.returncode == 0 and closed is not None
          and ll[closed + 1] == "The main menu: > New Game <  Load Game  Super Melee  Setup  Quit"
          and loaded_id is not None and f"auto-{loaded_id}.json" in autos
          and "The Load screen closed, the game loaded" in ll and not any("intro plays" in l for l in ll)
          and "The host quits: the game ends" in ll and ll[-1] == "Main menu: Quit: the program ends"
          and rl["menu"]["games"] == 1 and rl["menu"]["host_screens"] == 1
          and "The game waits while the host has the host screen up" in ll
          and "The host screen closed: the game goes on" in ll,
          f"menu-load: the Load screen cancelled back to the menu on New Game, then an autosave loaded "
          f"(game {loaded_id}) and hosted, quit back to the menu, then Quit")
    check("A new game: Sound and Music on" not in ll and switches("menu-load") == (False, False)
          and (rl.get("audio") or {}).get("sound_on") is False,
          f"menu-load: the loaded game kept Sound and Music off, as they were left {switches('menu-load')}")


@scenario("menu-quit", procs=1, seconds=3)
def scenario_menu_quit(t):
    # The main menu's Quit at once, nothing saved.
    out, PORT, check = t.out, t.port, t.check
    quit_saves = os.path.join(out, "menu-quit-saves")
    menu_quit = start(out, "menu-quit", "--no-upnp", "--port", PORT, "--saves", quit_saves, "--menu-script", "key,up,select",
                      "--quit-after", "600", env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-menu-quit-at-once")))
    menu_quit.wait(timeout=60)
    rq = report(out, "menu-quit")
    ql = [line.split("] ", 1)[1] for line in rq["log"]]
    check(menu_quit.returncode == 0 and "Main menu: Quit" in ql and ql[-1] == "Main menu: Quit: the program ends"
          and rq["menu"]["games"] == 0 and rq["mode"] == "none"
          and not (os.path.isdir(quit_saves) and os.listdir(quit_saves)),
          "menu-quit: the main menu's Quit ends the program, no game started, nothing saved")


@scenario("menu-idle", procs=1, seconds=26)
def scenario_menu_idle(t):
    # 20 s idle at the main menu: the title and Credits (FALSE), their
    # Select ending them, back at the menu.
    out, PORT, check = t.out, t.port, t.check
    menu_idle = start(out, "menu-idle", "--no-upnp", "--port", PORT, "--saves", os.path.join(out, "menu-idle-saves"),
                      "--menu-script", "key,wait:520,key,wait:24,select", "--quit-after", "2400",
                      env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-menu-idle")))
    menu_idle.wait(timeout=120)
    ri = report(out, "menu-idle")
    il = [line.split("] ", 1)[1] for line in ri["log"]]
    idle = il.index("The main menu idle 20 s: the title and the credits") \
        if "The main menu idle 20 s: the title and the credits" in il else None
    check(menu_idle.returncode == 0 and idle is not None and il[idle + 1] == "The main menu idle: the title"
          and "Credits: begin (the main menu's, without the out-takes)" in il[idle:] and "Credits: over" in il[idle:]
          and not any(l.startswith("Credits: out-take") for l in il)
          and il[il.index("Credits: over") + 1] == "The main menu: > New Game <  Load Game  Super Melee  Setup  Quit",
          "menu-idle: 20 s idle at the main menu, the title and the credits (no out-takes), their Select back to the menu")


@scenario("setup", procs=1, seconds=16)
def scenario_setup(t):
    out, PORT, SETUP_PORT, check = t.out, t.port, t.setup_port, t.check
    # Setup (stage 6a item 7): menu-setup, a start at the menu with no --port,
    # --no-upnp, --name or --id, opens Setup from the main menu and changes the
    # sound (stage 6c item 9: the music at 90%, the effects at 95%, positional
    # sound on, the 3DO music off), a control's key (Thrust to W), the second
    # player's name and thrust key (stage 6d item 9), the name,
    # the port and UPnP (off); leaving it writes its settings file (the player id made at the start kept in
    # it), and New Game's Host then listens on the port set, UPnP off, under
    # the name set; the game quit, then Quit. setup-cli hosts with that file
    # and --port, --no-upnp and --name: the command line holds for its run,
    # the file unchanged, its id the player's.
    setup_settings = os.path.join(out, "menu-setup-settings.json")
    menu_setup = start(out, "menu-setup", "--saves", os.path.join(out, "menu-setup-saves"), "--menu-script",
                       "key,down,down,down,select,down,select,left,left,down,left,down,down,right,select,down,left,select,"
                       "cancel,down,select,select,bind:W,up,up,select,select,type:Second,select,down,select,bind:I,cancel,cancel,down,select,select,type:Setter,select,"
                       "cancel,down,select,select,backspace,backspace,backspace,backspace,backspace,type:" + SETUP_PORT
                       + ",select,down,left,select,cancel,cancel,up,up,up,select,select,select,up,select",
                       "--script", QUIT_GAME, "--quit-after", "2400",
                       env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-menu-setup")))
    menu_setup.wait(timeout=180)
    rs = report(out, "menu-setup")
    sl = [line.split("] ", 1)[1] for line in rs["log"]]
    with open(setup_settings) as f:
        saved = json.load(f)
    check(menu_setup.returncode == 0 and "Settings saved (the player id made): " + setup_settings in sl
          and "Settings saved (Setup): " + setup_settings in sl
          and "Setup: Controls: Press the new key for Thrust (now Up)." in sl
          and saved["port"] == int(SETUP_PORT) and saved["name"] == "Setter" and saved["upnp"] is False
          and saved["keys"]["thrust"] == ["W"] and saved["keys"]["weapon"] == ["Enter", "Space", "Ctrl"]
          and saved["second_name"] == "Second" and saved["second_keys"]["thrust"] == ["I"] and saved["second_keys"]["weapon"] == ["V"]
          and len(saved["id"] or "") == 32 and rs["settings"]["setup_visits"] == 1 and rs["settings"]["saves"] == 2,
          "menu-setup: Setup from the main menu changed both players' thrust keys and names, the port and UPnP, written to its "
          "settings file with the player id made")
    # Stage 6c item 9: Setup's Sound page, heard as Setup is left, and by setup-cli's from its start.
    volumes = {"music": 90, "effects": 95, "speech": 100}
    check((saved["music_volume"], saved["effects_volume"], saved["speech_volume"], saved["positional_sound"], saved["music_3do"],
           saved["speech"]) == (90, 95, 100, True, False, True)
          and rs["audio"]["volumes"] == volumes and rs["audio"]["positional"] is True,
          f"menu-setup: the Sound page's volumes, positional sound and 3DO music written, the sound taking them up "
          f"({rs['audio']['volumes']})")
    setup_screen = next((l for l in sl if l.startswith("The host screen: ")), "")
    check(setup_screen.startswith(f"The host screen: Hosting on port {SETUP_PORT}. / ") and " / UPnP is off: " in setup_screen
          and rs["settings"]["run"] == {"name": "Setter", "id": saved["id"], "port": int(SETUP_PORT), "upnp": False}
          and "The host quits: the game ends" in sl and sl[-1] == "Main menu: Quit: the program ends",
          f"menu-setup: New Game's Host listened on Setup's port ({SETUP_PORT}), UPnP off, as Setter; quit, then Quit")
    with open(setup_settings, "rb") as f:
        before = f.read()
    setup_cli = start(out, "setup-cli", "--host", "--no-upnp", "--port", PORT, "--name", "Cli", "--settings", setup_settings,
                      "--save", os.path.join(out, "save-setup-cli.json"), "--quit-after", "48")
    setup_cli.wait(timeout=60)
    rc = report(out, "setup-cli")
    with open(setup_settings, "rb") as f:
        after = f.read()
    check(setup_cli.returncode == 0 and f"Hosting on port {PORT}." in [l.split("] ", 1)[1] for l in rc["log"]]
          and rc["settings"]["run"] == {"name": "Cli", "id": saved["id"], "port": int(PORT), "upnp": False}
          and rc["player_id"] == saved["id"] and before == after,
          "setup-cli: --port, --no-upnp and --name held for the run over the settings, the file unchanged, its id the player's")
    check(rc["audio"]["volumes"] == volumes and rc["audio"]["positional"] is True and rc["audio"]["music_3do"] is False,
          "setup-cli: the settings' volumes and positional sound held from the start, the 3DO music not loaded")


@scenario("join-cancel", procs=2, seconds=67)
def scenario_join_cancel(t):
    out, PORT, check = t.out, t.port, t.check
    # The join screen's Cancel while connecting (stage 6a item 6, review round
    # 1): a guest connects from the join screen to the port while nothing
    # answers there (a socket swallowing what comes), its script's cancel
    # gives the connection up, back on the join screen's lines, and its
    # Select connects again; only then (the guest's log says so) does the
    # host start on that port, and it welcomes the guest's second connection:
    # one join, and no connection from the one given up.
    swallowed = []
    hole = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    hole.bind(("127.0.0.1", int(PORT)))
    hole.settimeout(0.1)
    hole_open = [True]

    def swallow():
        while hole_open[0]:
            try:
                swallowed.append(hole.recvfrom(65536)[1])
            except socket.timeout:
                pass

    hole_thread = threading.Thread(target=swallow, daemon=True)
    hole_thread.start()
    gave_up = start(out, "gave-up", "--port", PORT, "--name", "Gave", "--id", "guest-gave-up",
                    "--menu-script", "key,select,right,select,select,type:127.0.0.1,select,up,up,select,wait:30,cancel,select",
                    "--script", "none:48,f10:1,menuleft:1,select:1", "--quit-after", "3000",
                    env=dict(os.environ, XDG_DATA_HOME=os.path.join(out, "xdg-gave-up")))
    again = wait_for_log(out, "gave-up", "The join screen: connecting to", count=2)
    hole_open[0] = False
    hole_thread.join()
    hole.close()
    tried = len(swallowed)
    host_gu = start(out, "host-gave-up", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                    "--save", os.path.join(out, "save-gave-up.json"), "--quit-after", "1500")
    for proc in (gave_up, host_gu):
        proc.wait(timeout=120)
    rgu, hgu = report(out, "gave-up"), report(out, "host-gave-up")
    gul = [line.split("] ", 1)[1] for line in rgu["log"]]
    hgul = [line.split("] ", 1)[1] for line in hgu["log"]]
    connecting = [i for i, l in enumerate(gul) if l == f"The join screen: connecting to 127.0.0.1:{PORT} as Gave"]
    given_up = gul.index("The join screen: the connection given up") if "The join screen: the connection given up" in gul else None
    check(again and tried > 0 and len(connecting) == 2 and given_up is not None and connecting[0] < given_up < connecting[1]
          and gul[given_up + 1] == "The game is over: the main menu"   # the given-up game torn down, its connection closed
          and any(l.startswith("The join screen: welcomed: ") for l in gul[connecting[1]:])
          and rgu["menu"]["games"] == 2 and rgu.get("welcome") == "Joined" and gave_up.returncode == 0,
          f"the join screen's Cancel gave up a connection nothing answered ({tried} datagrams swallowed), its game torn "
          "down, and its Connect again was welcomed by the host started after")
    check(host_gu.returncode == 0 and sum("(guest-gave-up): " in l for l in hgul) == 1
          and "Gave (guest-gave-up): Joined" in hgul and not any(l.startswith("Peer ") for l in hgul),
          "the host saw one join from that guest and no connection from the one given up")
    # Its Connect kept the join in its settings file (stage 6a item 7): the address typed and the port, for next time.
    with open(os.path.join(out, "gave-up-settings.json")) as f:
        gave_settings = json.load(f)
    check(gave_settings["join_address"] == "127.0.0.1" and gave_settings["join_port"] == int(PORT)
          and rgu["settings"]["saves"] == 1,   # once (its --id: no id made; the second Connect the same join)
          "the join screen's Connect kept the address and the port in the guest's settings file")


@scenario("lost", procs=1, seconds=6)
def scenario_lost(t):
    out, PORT, check = t.out, t.port, t.check
    # Back to the main menu at a game's end (stage 6a item 5): a host whose
    # game is lost (--start-state KOHR_AH_KILLED_ALL=1: the Black Ur-Quan's
    # last talk, then the game over), its script's Select leaving the game
    # over screen once its words are shown, as Enter does: the game ends at
    # the menu.
    lost = start(out, "lost", "--host", "--no-upnp", "--port", PORT, "--save", os.path.join(out, "lost.json"),
                 "--start-state", "KOHR_AH_KILLED_ALL=1", "--script", ",".join(["select:24"] * 40),
                 "--quit-after", "2400")
    lost.wait(timeout=120)
    rlo = report(out, "lost")
    lol = [line.split("] ", 1)[1] for line in rlo["log"]]
    over = lol.index("Game over: the Kohr-Ah have destroyed every race.") \
        if "Game over: the Kohr-Ah have destroyed every race." in lol else None
    check(lost.returncode == 0 and over is not None and lol[over:].count("The game over left: the game ends") == 1
          and "The host's game is over: the main menu" in lol[over:] and rlo["menu"]["visits"] == 1
          and rlo.get("game_over") is True,
          "a lost game's game over left by the host's script's Select: back at the main menu")


@scenario("credits-end", procs=2, seconds=56)
def scenario_credits_end(t):
    out, PORT, check = t.out, t.port, t.check
    # A guest's credits run on to the main menu after the host's end (stage
    # 6a item 5): the host brings the victory and its credits run fast
    # (--credits-speed, testing); its script's Escs end the ending's
    # sequences and its Selects end the credits once they've run through, so
    # the host's game ends at the menu, which lets guest V3 go. V3, joined
    # once the host is hosting, plays its own credits slower; they run on
    # once the host has gone, its Selects ending them, and then V3's game
    # ends at the menu too.
    endings = "none:120,cancel:120,cancel:120,cancel:120,cancel:120"
    selects = ",".join(["select:24"] * 400)
    host15 = start(out, "host15", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--save", os.path.join(out, "save15.json"), "--start-bomb-ship", "--start-ending", "96",
                   "--credits-speed", "60", "--script", endings + "," + selects, "--quit-after", "20000")
    hosting = wait_for_log(out, "host15", "Hosting on port")
    gv3 = start(out, "v3", "--join", f"127.0.0.1:{PORT}", "--name", "V", "--id", "guest-v", "--credits-speed", "20",
                "--script", endings + "," + selects, "--quit-after", "20000")
    for proc in (host15, gv3):
        proc.wait(timeout=240)
    h15, rv3 = report(out, "host15"), report(out, "v3")
    hl15 = [line.split("] ", 1)[1] for line in h15["log"]]
    v3l = [line.split("] ", 1)[1] for line in rv3["log"]]
    check(hosting and host15.returncode == 0 and "Credits: run through" in hl15
          and "The credits are over: the game ends" in hl15 and hl15[-1] == "The main menu, with no key to press (a testing run): the program ends"
          and "The host's game is over: the main menu" in hl15,
          "the host's credits ended by its Select once run through: back at the main menu")
    gone3 = v3l.index("The host has gone; the game's end stays") if "The host has gone; the game's end stays" in v3l else None
    check(gv3.returncode == 0 and rv3["welcome"] == "Joined" and gone3 is not None
          and v3l.index("Credits: begin") < gone3 < v3l.index("Credits: run through") < v3l.index("Credits: over")
          and v3l.index("Credits: over") < v3l.index("The credits are over: the game ends")
          < v3l.index("The game is over: the main menu")
          and "The host closed the game." not in v3l and rv3["menu"]["visits"] == 1,
          "V3's credits ran on once the host had gone back to its menu, then its Select ended them: back at its main menu")


@scenario("autopilot", procs=2, seconds=31)
def scenario_autopilot(t):
    out, PORT, check = t.out, t.port, t.check
    # The autopilot on the wire (stage 6b item 2): in QuasiSpace, where no
    # group comes to meet anyone, guest J's script sends its star map's
    # messages (the map opened, the autopilot set to a point nearby, the map
    # closed), and J flies there and the autopilot ends; then J sets one far
    # off and leaves on its way. The host takes each message, and both see
    # the autopilot come and go; the host's save keeps J's last.
    # A missing line, report or save fails its check rather than stopping
    # the scenario.
    save20 = os.path.join(out, "save20.json")
    host20 = start(out, "host20", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--save", save20, "--start-quasispace", "4300:4300", "--quit-after", "720")
    hosting20 = wait_for_log(out, "host20", "Hosting on port")
    guestj = start(out, "guest-j", "--join", f"127.0.0.1:{PORT}", "--name", "J", "--id", "guest-j",
                   "--script", "none:96,starmap:open,autopilot:4320:4280,starmap:close,none:200,autopilot:4300:3900,none:48",
                   "--quit-after", "540")
    for proc in (host20, guestj):
        try:
            proc.wait(timeout=120)
        except subprocess.TimeoutExpired:
            kill_session(proc)
            proc.wait()

    h20, rj = report_or_none(out, "host20"), report_or_none(out, "guest-j")
    hl20 = [line.split("] ", 1)[-1] for line in h20.get("log") or []]
    jl = [line.split("] ", 1)[-1] for line in rj.get("log") or []]

    check(hosting20 and rj.get("welcome") == "Joined"
          and in_order(jl, "Star map: the star map opened", "Star map: the autopilot set to 4320:4280",
                       "Star map: the star map closed")
          and in_order(hl20, "guest-j opened the star map", "guest-j set the autopilot to 4320:4280",
                       "guest-j closed the star map")
          and "guest-j set the autopilot to 4300:3900" in hl20
          and not any("star map refused" in l or "message is bad" in l for l in hl20),
          "J's star map messages reached the host in order and were taken")
    j_off, h_off = place_in(jl, "Saw guest-j's autopilot off"), place_in(hl20, "Saw guest-j's autopilot off")
    check(place_in(jl, "Saw guest-j's autopilot set to 4320:4280") is not None
          and place_in(hl20, "Saw guest-j's autopilot set to 4320:4280") is not None
          and j_off is not None and h_off is not None and abs(j_off[0] - 4320) <= 2 and abs(j_off[1] - 4280) <= 2,
          f"J flew to its autopilot's point and the autopilot ended there, both J and the host seeing it (J at {j_off})")
    try:
        with open(save20) as f:
            saved = json.load(f)
    except (OSError, ValueError):
        saved = {}
    if not isinstance(saved, dict):
        saved = {}
    j_saved = next((p for p in saved.get("players") or [] if p.get("id") == "guest-j"), None)
    check(guestj.returncode == 0 and rj.get("autopilot_words") == "AUTO-PILOT"
          and (rj.get("autopilots") or {}).get("guest-j") == [4300, 3900]
          and place_in(hl20, "Saw guest-j's autopilot set to 4300:3900") is not None
          and j_saved is not None and (j_saved.get("flight") or {}).get("autopilot") == [4300, 3900],
          "J's second autopilot was on as it left (AUTO-PILOT in its report), the host saw it and saved it")


@scenario("spheres", procs=2, seconds=21)
def scenario_spheres(t):
    out, PORT, check = t.out, t.port, t.check
    # The spheres (stage 6b item 4): the host starts with the Ilwrath's
    # sphere tracked (as their talk tracks it), so guest K's copy starts at
    # strength 1 where tracking found it as K joins; K's map opening in
    # hyperspace updates K's copy to the sphere's actual strength (the host
    # taking its Opened), which K is sent back; the host's own copy, its map
    # never opened, stays at 1. The save keeps each player's copy. (J's map,
    # above, opened in QuasiSpace, where nothing is updated: J was tracking
    # nothing.) K's map is the game's own (stage 6b item 7): opened from the
    # hyperspace menu (Esc, then Enter on Starmap), the spheres' walk, Right
    # held on the map, Enter (the autopilot set at the cursor, sent to the
    # host), Escape (closed, back to flight).
    save21 = os.path.join(out, "save21.json")
    host21 = start(out, "host21", "--host", "--no-upnp", "--port", PORT, "--name", "Host", "--id", "host",
                   "--save", save21, "--start-at", "1752:1450", "--start-tracked", "ilwrath", "--quit-after", "480")
    hosting21 = wait_for_log(out, "host21", "Hosting on port")
    guestk = start(out, "guest-k", "--join", f"127.0.0.1:{PORT}", "--name", "K", "--id", "guest-k",
                   "--script", "none:96,cancel:1,select:1,none:72,mapkey:Right:6,none:2,mapkey:Return:1,none:4,mapkey:Escape:1,none:48",
                   "--quit-after", "300")
    for proc in (host21, guestk):
        try:
            proc.wait(timeout=120)
        except subprocess.TimeoutExpired:
            kill_session(proc)
            proc.wait()
    h21, rk = report_or_none(out, "host21"), report_or_none(out, "guest-k")
    hl21 = [line.split("] ", 1)[-1] for line in h21.get("log") or []]
    kl = [line.split("] ", 1)[-1] for line in rk.get("log") or []]
    known_k = [l for l in kl if l.startswith("Known spheres: ")]
    started = next((i for i, l in enumerate(known_k) if re.match(r"Known spheres: race \d+ 1 at 48:1700 at frame", l)), None)
    updated = next((i for i, l in enumerate(known_k) if re.match(r"Known spheres: race \d+ 256 at 48:1700 at frame", l)), None)
    check(hosting21 and rk.get("welcome") == "Joined"
          and any(l.startswith("Starting with the spheres of ilwrath tracked") for l in hl21)
          and "guest-k opened the star map" in hl21
          and started is not None and updated is not None and started < updated
          and not any("star map refused" in l for l in hl21),
          f"K's copy started the Ilwrath's sphere at 1 and K's map opening updated it to their actual 256 ({known_k})")
    # The map's own Enter: the autopilot set at the cursor, moved right of K's place by the map's keys, the host taking
    # it and K seeing it back; then its Escape, closing it (the host told) and back to flight.
    k_set = next((m for m in (re.match(r"Star map: the autopilot set to (\d+):(\d+)$", l) for l in kl) if m), None)
    k_point = f"{k_set.group(1)}:{k_set.group(2)}" if k_set else None
    check(k_set is not None
          and in_order(kl, "Star map: the star map opened", "The star map opened, its spheres walking",
                       f"Star map: the autopilot set to {k_point}", "Star map: the star map closed", "The star map closed",
                       "Back to flight")
          and f"guest-k set the autopilot to {k_point}" in hl21
          and any(l.startswith(f"Saw guest-k's autopilot set to {k_point}") for l in hl21)
          and any(l.startswith(f"Saw guest-k's autopilot set to {k_point}") for l in kl)
          and "guest-k closed the star map" in hl21,
          f"K's own map set its autopilot to {k_point} with its keys, the host took it and both saw it; its Escape closed it")
    try:
        with open(save21) as f:
            saved21 = json.load(f)
    except (OSError, ValueError):
        saved21 = {}
    if not isinstance(saved21, dict):
        saved21 = {}

    def spheres_of(player_id):
        player = next((p for p in saved21.get("players") or [] if isinstance(p, dict) and p.get("id") == player_id), None)
        return ((player or {}).get("spheres") or {}).get("ILWRATH_SHIP") or {}

    check(guestk.returncode == 0 and spheres_of("guest-k").get("strength") == 256 and spheres_of("host").get("strength") == 1
          and (((saved21.get("story") or {}).get("fleets") or {}).get("ILWRATH_SHIP") or {}).get("tracked") is True,
          f"the save kept each player's own copy (K's at 256, the host's at 1) and the story's mark "
          f"(K {spheres_of('guest-k')}, host {spheres_of('host')})")


@scenario("melee", procs=3, seconds=20)
def scenario_melee(t):
    # Super Melee's session on the host (stage 6d item 6): melee, with a
    # settings file of its own, changes the top side's control on the setup
    # screen, fights a little and gives the battle up, and leaves. Then the same settings again:
    # opened as it was left, and left unchanged, not written. Then a file that
    # isn't settings, and one that can't be written. Beside the first, two
    # players at one keyboard (stage 6d item 9), a script each: the second's two
    # scouts at the top blow themselves up, to the battle's end.
    out, PORT, check = t.out, t.port, t.check
    leave = "f10,none:3,menuleft,select"
    change = "up,up,up,select,none:2,"
    settings = os.path.join(out, "melee-settings.json")

    def read(path):
        with open(path, "rb") as f:
            return f.read()

    def melee(name, script, path, port):
        return start(out, name, "--melee", "--melee-script", script, "--settings", path, "--no-upnp", "--port", port,
                     "--quit-after", "2400")

    first = melee("melee", change + "down,down,down,select,until:pick,fire,until:battle,thrust:12," + leave
                  + ",until:setup,none:3," + leave, settings, PORT)
    both = {side: dict(MELEE_GUEST_SETUP["melee"]["top"] if side == "top" else MELEE_HOST_SETUP["melee"]["bottom"], control="human")
            for side in ("top", "bottom")}
    two = start(out, "melee-two", "--melee", "--melee-setup", melee_settings(out, "melee-two-setup", both),
                "--settings", os.path.join(out, "melee-two-settings.json"), "--no-upnp", "--port", t.relay_port, "--quit-after", "2400",
                "--melee-script", "select,until:pick,fire,until:over,none:20,select,until:setup,none:3," + leave,
                "--melee-script2", f"until:pick,fire,until:battle,{GLORY},until:pick,fire,until:battle,{GLORY}")
    first.wait(timeout=60)
    two.wait(timeout=120)
    m2 = report(out, "melee-two")["melee"]
    r2 = m2["results"][0] if m2["results"] else {}
    check(two.returncode == 0 and m2["phase"] == "Closed" and m2["script_done"] and m2["script2_done"] and len(m2["results"]) == 1
          and (r2["outcome"], r2["winner"]) == ("Finished", "bottom") and r2["top"]["lost"] == ["shofixti"] * 2
          and (r2["top"]["control"], r2["bottom"]["control"]) == ("Human", "Human") and r2["bottom"]["left"] == ["urquan"],
          f"melee: two players at one keyboard, each with a side and their own keys, to a battle's end ({r2.get('frames')} frames)")
    m = report(out, "melee")["melee"]
    with open(settings) as f:
        saved = json.load(f)
    check(first.returncode == 0 and m["phase"] == "Closed" and m["script_done"] and m["battles"] == 1
          and m["results"][0]["outcome"] == "GivenUp" and m["results"][0]["frames"] >= 12 and m["results"][0]["winner"] is None,
          f"melee: a battle begun, given up and Super Melee left ({m['phase']}, {[x['outcome'] for x in m['results']]})")
    check(m["setup"]["top"]["control"] == "good" and saved["melee"] == m["setup"] and m["setup_kept"] is True
          and len(m["setup"]["top"]["ships"]) == 14, "melee: the setup it was left with is in the settings file, the top side's control changed")

    before = read(settings)
    bad = os.path.join(out, "melee-bad.json")
    with open(bad, "w") as f:
        f.write("not settings")
    shut = os.path.join(out, "a-file")   # a file where the settings' folder would be: nobody can write there, root neither
    with open(shut, "w") as f:
        f.write("a file")
    again = melee("melee-again", "none:5," + leave, settings, PORT)
    damaged = melee("melee-damaged", change + leave, bad, t.relay_port)
    unwritable = melee("melee-shut", change + leave, os.path.join(shut, "settings.json"), t.setup_port)
    for proc in (again, damaged, unwritable):
        proc.wait(timeout=60)

    def left(name):
        r = report(out, name)
        return r, r["melee"]

    (ra, ma), (rd, md), (rs, ms) = left("melee-again"), left("melee-damaged"), left("melee-shut")
    check(again.returncode == 0 and ma["setup"] == m["setup"] and read(settings) == before and ra["settings"]["saves"] == 0,
          "melee: opened again with the setup it was left with; left unchanged, the settings not written")
    check(damaged.returncode == 0 and md["setup"]["top"]["control"] == "good" and md["setup_kept"] is False
          and read(bad) == b"not settings", "melee: a file that isn't settings wasn't written over")
    check(unwritable.returncode == 0 and ms["setup_kept"] is False and rs["settings"]["save_error"] is not None and read(shut) == b"a file"
          and (rs["menu"]["popup"] or "").startswith("The melee's setup couldn't be saved: "),
          f"melee: a setup that couldn't be written, and the player told ({rs['menu']['popup']})")


@scenario("melee-menu", procs=1, seconds=30)
def scenario_melee_menu(t):
    # Super Melee from the main menu (stage 6d item 7): its host screen, a
    # setup from the settings (an Ur-Quan, whom the blast can't kill, against a
    # Shofixti) with the top side's control changed, the picks, the player's
    # Glory Device, the game over, and out;
    # then the menu's cursor still on Super Melee, the same again in the same
    # program, the setup as it was left, then Quit.
    out, PORT, check = t.out, t.port, t.check
    settings = os.path.join(out, "melee-menu-settings.json")
    side = lambda control, name, ship: {"control": control, "name": name, "ships": [ship] + [None] * 13}
    with open(settings, "w") as f:
        json.dump({"melee": {"top": side("standard", "Tops", "urquan"), "bottom": side("human", "Bottoms", "shofixti")}}, f)
    glory = "special:3,none:3,special:3,none:3,special:3"
    run = start(out, "melee-menu", "--no-upnp", "--port", PORT, "--settings", settings,
                "--menu-script", "key,down,down,select,select,select,select,down,down,select",
                "--melee-script", "none:14,up,up,up,select,none:2,down,down,down,select,until:pick,fire,until:battle,none:30,"
                                  + glory + ",until:over,none:14,select,until:setup,none:14,f10,none:3,menuleft,select",
                "--quit-after", "3600", env=own_user_folder(out, "melee-menu"))
    run.wait(timeout=180)
    r = report(out, "melee-menu")
    log = [line.split("] ", 1)[1] for line in r["log"]]
    m = r["melee"]
    # Twice each, in this order.
    want = ["Main menu: Super Melee", "The host screen: ", "Super Melee: ", "The host screen closed: the game goes on",
            "Melee: \"Tops\" (", "Melee: \"Tops\" (top) wins", "The main menu: "] * 2 + ["Main menu: Quit: the program ends"]
    seen = []
    for line in log:
        if len(seen) < len(want) and line.startswith(want[len(seen)]):
            seen.append(line)
    check(run.returncode == 0 and len(seen) == len(want),
          f"melee-menu: from the main menu to a battle's end and back, twice, then Quit ({len(seen)} of {len(want)} steps)")
    screens = [l for l in log if l.startswith("The host screen: ")]
    check(all(l.startswith(f"The host screen: Hosting on port {PORT}. / ") and l.endswith(" / Press Enter to play.") and "UPnP is off" in l
              for l in screens) and r["menu"]["host_screens"] == 2,
          f"melee-menu: the host screen says how friends join, as a game's ({screens[:1]})")
    back = [log[i + 1] for i, l in enumerate(log[:-1]) if l == "Super Melee is over: the main menu"]
    check(back == ["The main menu: New Game  Load Game  > Super Melee <  Setup  Quit"] * 2 and r["menu"]["popup"] is None,
          "melee-menu: back at the main menu on Super Melee, nothing to tell")
    results = m["results"] if m else []
    with open(settings) as f:
        saved = json.load(f)
    check(m is not None and m["phase"] == "Closed" and m["script_done"] and len(results) == 1 and results[0]["outcome"] == "Finished"
          and results[0]["winner"] == "top" and results[0]["bottom"]["lost"] == ["shofixti"] and results[0]["top"]["control"] == "Awesome"
          and [l.split("(")[1].split(",")[0] for l in log if l.startswith('Melee: "Tops" (') and " against " in l] == ["Good", "Awesome"]
          and saved["melee"]["top"]["control"] == "awesome",
          f"melee-menu: each battle fought to its end, the second with the setup the first left ({[x['outcome'] for x in results]})")
    # The keys' sounds, as the second visit ends: the main menu's two Downs and two Super Melees (the host screen's Enter has
    # none); in each melee the control's three Ups and its Select, three Downs and Battle!, both picks, "Really Quit?"'s two.
    audio = r.get("audio") or {}
    check(audio.get("menu_sounds") == {"Move": 16, "Success": 12}, f"melee-menu: the menus' keys sounded ({audio.get('menu_sounds')})")
    check(audio.get("music") == ["music.battle"] * 2 and audio.get("ditties") == ["ship.urquan.ditty"] * 2
          and (audio.get("effects") or 0) > 28 and (audio.get("stops") or 0) >= 2,
          f"melee-menu: each battle's music, its winner's ditty and the effects ({audio.get('music')}, {audio.get('ditties')}, "
          f"{audio.get('effects')} effects)")


# A Shofixti's Glory Device, its keys held long enough that a lost message or two change nothing: it kills itself alone
# (an Ur-Quan outlives the blast), so a battle of these can't be a draw, whatever its seed.
GLORY = "none:30,special:12,none:12,special:12,none:12,special:12"
MELEE_HOST_SETUP = {"melee": {"top": {"control": "standard", "name": "Tops", "ships": ["vux"] + [None] * 13},
                              "bottom": {"control": "human", "name": "Dreads", "ships": ["urquan"] + [None] * 13}}}
MELEE_GUEST_SETUP = {"melee": {"top": {"control": "good", "name": "Scouts", "ships": ["shofixti"] * 2 + [None] * 12},
                               "bottom": {"control": "human", "name": "Unused", "ships": ["orz"] + [None] * 13}}}
MELEE_TAKE_TOP = "up,up,up,select,down,down,down,until:playing,none:12,select"
MELEE_LEAVE = "f10,none:3,menuleft,select"


def melee_settings(out, name, settings):
    path = os.path.join(out, name + "-settings.json")
    with open(path, "w") as f:
        json.dump(settings, f)
    return path


def lines_of(r):
    return [line.split("] ", 1)[1] for line in r.get("log") or []]


@scenario("melee-guests", procs=3, seconds=45)
def scenario_melee_guests(t):
    # Guests in Super Melee (stage 6d item 8): Bob joins the host's melee and
    # watches; Ann takes the top side, which has her own last team then, and
    # confirms; the host's Battle!. Each picks, Ann's two scouts blow themselves
    # up one after the other, and all three see the host win and press on. In the
    # second battle Ann's program is killed: the host lets her go, the computer takes
    # her side, and the host, a while on, gives the battle up and leaves.
    out, PORT, check = t.out, t.port, t.check
    host = start(out, "melee-host", "--melee", "--no-upnp", "--port", PORT, "--name", "Hal", "--id", "host",
                 "--settings", melee_settings(out, "melee-host", MELEE_HOST_SETUP), "--quit-after", "4800",
                 "--melee-script", "until:ready,select,until:pick,fire,until:over,none:24,select,until:setup,"
                                   "until:ready,select,until:pick,fire,until:battle,until:alone,none:72," + MELEE_LEAVE
                                   + ",until:setup,none:48," + MELEE_LEAVE)
    wait_for_log(out, "melee-host", "Super Melee: ")
    bob = start(out, "melee-bob", "--join", f"127.0.0.1:{PORT}", "--name", "Bob", "--id", "bob", "--quit-after", "4800",
                "--melee-script", "none:1")
    wait_for_log(out, "melee-host", "Bob (bob): in the melee as player 1")
    ann = start(out, "melee-ann", "--join", f"127.0.0.1:{PORT}", "--name", "Ann", "--id", "ann", "--quit-after", "4800",
                "--settings", melee_settings(out, "melee-ann", MELEE_GUEST_SETUP),
                "--melee-script", f"{MELEE_TAKE_TOP},until:pick,fire,until:battle,{GLORY},until:pick,fire,until:battle,{GLORY},"
                                  "until:over,none:12,select,until:setup,none:24,select,until:pick,fire,until:battle,none:2400")
    fought = wait_for_log(out, "melee-ann", "Melee: battle 2: ", timeout=120)
    time.sleep(1.5)
    kill_session(ann)
    ann.wait()
    for proc in (host, bob):
        proc.wait(timeout=120)
    rh, rb = report(out, "melee-host"), report(out, "melee-bob")
    hl, bl = lines_of(rh), lines_of(rb)
    mh, mb = rh["melee"], rb["melee"]
    with open(os.path.join(out, "melee-ann.log"), errors="replace") as f:
        al = f.read()
    check(fought and host.returncode == 0 and mh["battles"] == 2 and mh["script_done"],
          f"melee-guests: the host's script played, two battles over ({mh['battles']})")
    first = [m["results"][0] if m["results"] else {} for m in (mh, mb)]
    check(all(r.get("outcome") == "Finished" and r.get("winner") == "bottom" and r["top"]["lost"] == ["shofixti"] * 2
              and r["top"]["team"] == "Scouts" and r["bottom"]["left"] == ["urquan"] and r["frames"] == first[0]["frames"] for r in first)
          and '"Dreads" (bottom) wins' in al,
          f"melee-guests: the first battle fought to its end on every screen, Ann with her own team ({first[0]})")
    check((first[0]["top"]["control"], first[0]["bottom"]["control"], first[1]["bottom"]["control"]) == ("Guest", "Human", "Guest"),
          "melee-guests: Ann's side a guest's to the host, the host's the network's to Bob")
    check(all("Ann has left. The computer plays the top side now." in l for l in (hl, bl)),
          "melee-guests: Ann's program killed in the second battle, the host and Bob told the computer has her side")
    second = [m["results"][-1] if m["results"] else {} for m in (mh, mb)]
    check(all(r.get("outcome") == "GivenUp" for r in second) and second[0]["top"]["control"] == "Good" and second[0]["frames"] > 72
          and "Hal gave up the battle." in bl,
          f"melee-guests: the computer flew it on at Good till the host gave the battle up ({second[0].get('frames')} frames)")
    check(rb["welcome"] == "Joined" and rb["snapshots"]["bad"] == 0 and mb["you"] == 1 and rb["status"] == "The host closed the game."
          and bob.returncode == 1 and rb["menu"]["popup"] == "The host closed the game.",
          f"melee-guests: Bob, who watched, was told the host closed the game ({rb['status']})")
    audio = {name: r.get("audio") or {} for name, r in (("host", rh), ("Bob", rb))}
    # (A ditty for each scout lost; in the second battle the computer may lose one too.)
    check(all(a.get("music") == ["music.battle"] * 2 and (a.get("ditties") or [])[:2] == ["ship.urquan.ditty"] * 2 and (a.get("effects") or 0) > 5
              for a in audio.values()),
          "melee-guests: the host and Bob heard both battles' music, the winner's ditties and the effects "
          f"({[(a.get('music'), a.get('ditties'), a.get('effects')) for a in audio.values()]})")


@scenario("melee-lossy", procs=2, seconds=30)
def scenario_melee_lossy(t):
    # The same battle with a fifth of the packets lost each way, the guest from
    # the main menu's join screen; then the guest leaves by F10 on the setup screen.
    out, PORT, RELAY_PORT, check, say = t.out, t.port, t.relay_port, t.check, t.say
    relay = LossyRelay(RELAY_PORT, PORT, 0.2)
    host = start(out, "melee-lossy-host", "--melee", "--no-upnp", "--port", PORT, "--name", "Hal", "--id", "host",
                 "--settings", melee_settings(out, "melee-lossy-host", MELEE_HOST_SETUP), "--quit-after", "4800",
                 "--melee-script", "until:ready,select,until:pick,fire,until:over,none:24,select,until:setup,until:alone,none:24," + MELEE_LEAVE)
    wait_for_log(out, "melee-lossy-host", "Super Melee: ")
    settings = dict(MELEE_GUEST_SETUP, join_address="127.0.0.1", join_port=int(RELAY_PORT), name="Ann")
    ann = start(out, "melee-lossy-ann", "--settings", melee_settings(out, "melee-lossy-ann", settings), "--quit-after", "4800",
                "--menu-script", "key,select,right,select,up,up,select",
                "--melee-script", f"{MELEE_TAKE_TOP},until:pick,fire,until:battle,{GLORY},until:pick,fire,until:battle,{GLORY},"
                                  "until:over,none:12,select,until:setup,none:24," + MELEE_LEAVE)
    for proc in (ann, host):
        proc.wait(timeout=150)
    relay.close()
    rh, ra = report(out, "melee-lossy-host"), report(out, "melee-lossy-ann")
    mh, ma = rh["melee"], ra["melee"]
    say(f"     relay: {relay.dropped} of {relay.dropped + relay.passed} datagrams lost")
    results = [m["results"] if m else [] for m in (mh, ma)]
    check(relay.dropped > 100 and all(len(r) == 1 and r[0]["outcome"] == "Finished" and r[0]["winner"] == "bottom"
                                      and r[0]["top"]["lost"] == ["shofixti"] * 2 for r in results) and results[0][0]["frames"] == results[1][0]["frames"],
          f"melee-lossy: a battle fought to its end through a relay losing packets ({[len(r) for r in results]})")
    check(ann.returncode == 0 and host.returncode == 0 and ma["phase"] == "Closed" and ra["snapshots"]["bad"] == 0
          and "Super Melee is over: the main menu" in lines_of(ra) and "Ann has left." in lines_of(rh),
          "melee-lossy: Ann, who joined from the join screen, left by F10, back at her main menu, the host told")


def memory_available():
    """The memory free for more processes, in MB; None where the system doesn't say (not Linux)."""
    try:
        with open("/proc/meminfo") as f:
            return next(int(line.split()[1]) // 1024 for line in f if line.startswith("MemAvailable:"))
    except (OSError, StopIteration):
        return None


def default_jobs():
    """As many Godot processes as the memory and the processor take without a game falling behind its 24 frames a second."""
    free = memory_available()
    by_memory = MOST_JOBS if free is None else (free - SPARE_MB) // PROCESS_MB
    return max(1, min(MOST_JOBS, (os.cpu_count() or 1) * 5 // 4, by_memory))   # (one takes a tenth of a core once started)


def run_all(chosen, jobs, folder):
    """Runs the CHOSEN scenarios, the longest first (after any wanting calm
    at its start: the machine is quietest then), with at most JOBS Godot
    processes at once (one that needs more runs by itself), and prints each
    one's lines as it ends."""
    waiting = sorted(chosen, key=lambda s: (-s.calm, -s.seconds))
    running, ended = [], queue.Queue()
    next_start = 0.0

    def play(s):
        try:
            s.play(folder)
        finally:
            ended.put(s)

    while waiting or running:
        if waiting and time.time() >= next_start:
            room = jobs - sum(s.procs for s in running)
            free = memory_available()
            if free is not None:   # those just started haven't taken theirs yet, but the spare covers them
                room = min(room, (free - SPARE_MB) // PROCESS_MB)
            s = next((s for s in waiting if s.procs <= room), None if running else waiting[0])
            if s is not None:
                waiting.remove(s)
                running.append(s)
                next_start = time.time() + max(STAGGER, s.calm)
                threading.Thread(target=play, args=(s,), daemon=True).start()
        try:
            s = ended.get(timeout=0.1)
        except queue.Empty:
            continue
        running.remove(s)
        print(f"{s.name} ({s.took:.0f} s)")
        print("\n".join(s.lines) + "\n", flush=True)


def interrupted(signum, frame):
    raise KeyboardInterrupt


def main():
    global CONTENT
    parser = argparse.ArgumentParser(description="The end-to-end network test: headless hosts and guests on this machine.")
    parser.add_argument("--only", metavar="NAME[,NAME]", help="run these scenarios alone (--list names them)")
    parser.add_argument("--jobs", type=int, metavar="N",
                        help=f"the most Godot processes at once (default: {MOST_JOBS}, fewer on a small machine or with little memory free)")
    parser.add_argument("--list", action="store_true", help="list the scenarios, their most processes at once and about how long each takes")
    options = parser.parse_args()
    if options.list:
        for s in SCENARIOS.values():
            print(f"{s.name:<16}{s.procs} process{'es' if s.procs > 1 else '  '}  {s.seconds:>3} s")
        return
    names = [n.strip() for n in options.only.split(",") if n.strip()] if options.only is not None else list(SCENARIOS)
    unknown = [n for n in names if n not in SCENARIOS]
    if unknown or not names:
        parser.error(f"no scenario {', '.join(unknown) or 'named'} (--list names them)")
    if options.jobs is not None and options.jobs < 1:
        parser.error("--jobs takes 1 or more")
    chosen = [SCENARIOS[n] for n in dict.fromkeys(names)]
    CONTENT = find_content()
    jobs = options.jobs or default_jobs()
    out = tempfile.mkdtemp(prefix="crateris-net-")
    for s in (signal.SIGTERM, signal.SIGHUP):   # as a Ctrl-C: the games killed (unless ignored, as under nohup)
        if signal.getsignal(s) != signal.SIG_IGN:
            signal.signal(s, interrupted)
    print(f"{len(chosen)} scenario(s), at most {jobs} Godot processes at once\n", flush=True)
    began = time.time()
    try:
        run_all(chosen, jobs, out)
    except KeyboardInterrupt:
        print(f"\nstopped; logs and reports in {out}")
        sys.exit(130)
    finally:
        PROCESSES.kill()
    failures = [f"{s.name}: {what}" for s in chosen for what in s.failures]
    print(f"{sum(s.passed for s in chosen)} check(s) passed in {time.time() - began:.0f} s; logs and reports in {out}")
    if failures:
        print(f"{len(failures)} check(s) failed:")
        for what in failures:
            print("  " + what)
        sys.exit(1)
    shutil.rmtree(out, ignore_errors=True)
    print("all network checks passed" if len(chosen) == len(SCENARIOS) else "the chosen scenarios' checks passed")


if __name__ == "__main__":
    main()
