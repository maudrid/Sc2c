// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.World;

namespace Crateris.Game;

/// <summary>
/// Command line, given after "--":
///   godot --path game -- --host [--port N] [--name NAME] [--load FILE]
///   godot --path game -- --join ADDRESS[:PORT] [--name NAME]
/// (an IPv6 ADDRESS bare, or in brackets with a port: [::1]:24642; a port
/// is 1 to 65535)
/// Both take --content PATH: the UQM content package (or its folder), if
/// not the game's own downloaded copy.
/// --name, --id, --port and --no-upnp hold for the run over the player's settings (stage 6a item 7: the name, the id,
/// the port and UPnP Setup keeps in user://settings.json), which they don't change; --settings FILE (testing) reads and
/// writes the settings in FILE instead (one that isn't there gives the defaults), so a testing run leaves the player's own alone.
/// Testing options: --id ID (player id instead of the saved one),
/// --script "thrust:40,right:10,none:20" (scripted input instead of keys; left, right, thrust, action, fire, takeoff
/// (Escape: in a battle, a retreat), special (a battle's special) and none are held for their frames;
/// up, down, select, cancel, pageup, pagedown, menuleft and menuright press a menu key once as their step starts (the orbit
/// menu's and its Manifest's roster's, the hyperspace and system menus' (cancel opens them in flight; stage 3c item 8), the starbase's and its shipyard's, the host's pick screen's in a battle with fleet
/// ships, the game menu's and "Really Quit?"'s (stage 6a item 3); menuleft and menuright are the menus' left and
/// right), give opens or closes the giving screen, pause is the host's pause key, f10 asks "Really Quit?", guests:N (the host's) waits until the game has exactly N guests,
/// intro:N holds nothing for N frames then waits until the intro plays on this screen: stage 6a item 4; type:TEXT types
/// TEXT into the name the game menu's Settings have up, select keeping it and cancel leaving it: stage 6a item 8;
/// starmap:open, starmap:close, autopilot:X:Y (universe units) and autopilot:clear send the star map's messages to the
/// host, a frame each, the map itself not opened: stage 6b item 2; mapkey:NAME:N holds a key down on the player's own
/// star map for N frames, NAME a key as UQM's menu.key names it (Up, Down, Left, Right, Return, Escape, Tab, PageUp,
/// PageDown, /, F6...), and maptype:TEXT types TEXT on it (its search): stage 6b item 7),
/// --first-run-use FILE (the first-run screen acts as if the player chose
/// that file), --quit-after FRAMES, --quit-after-join FRAMES (host), --report FILE (write what happened as JSON),
/// --save FILE (the game saved to this file, not to an autosave; a relative path, a bare name too, is from Godot's
/// working folder: the project's under --path; written whole or not at all, a failed write logged: audit finding F08),
/// --saves DIR (the saves' folder, its slots and each game's autosave, instead of the user folder's saves/: stage 6a
/// item 1), --no-upnp, --skip-intro (the endgame plan's item 9: a new game, not a loaded one nor a testing start
/// such as --start-at, starts with UQM's intro on the host's screen, the game waiting under the host's pause until it
/// ends, and a player's first join in a game plays it on their screen alone before their ship joins, a rejoin not;
/// Esc ends it; with --skip-intro a host starts without it, and a guest's first join is at once, as before the intro),
/// --positional-sound (the battle's effects placed by where they are on the player's screen, UQM's positional sound,
/// for this run over the player's settings, where Setup's Sound page has it off by default: stage 6c items 6 and 9),
/// --seconds-per-day N, --start-orbit STAR:PLANET[:MOON] (at a world whose orbit starts a
/// race's talk, the Ilwrath homeworld 220:0, the talk starts instead, the ship by the world),
/// --start-visit [STEP] (host: a new game starts in the commander's talk at Earth's starbase: his first, or with base-report
/// the one where the Lunar base is reported, the errands done, whose replies bring the Ilwrath and its fight),
/// --start-docked (host: a new game starts docked at Earth's starbase's menu, the opening over),
/// --start-battle RACE[,RACE...] (host: a new game starts after the opening, the host's ship in flight by Earth in a
/// battle against a fleet of ported races' ships, by data/ships.json's id: ilwrath, arilou, spathi, supox, druuge, yehat,
/// zoqfot, thradd, umgah, utwig, mycon, androsyn, mmrnmhrm, chenjesu, slylandr, urquan, blackurq (the Kohr-Ah), human
/// (the Earthling), chmmr, shofixti, syreen, orz, melnorme, vux or pkunk; up to 14 ships, each warping in when the one
/// before it dies, and a win pays the first ship's race's bounty for each; Escape retreats; with fleet ships (the
/// Earthling cruiser every new game starts with, or --start-fleet's; none with --start-fleet ""), the host chooses each ship to send in on the pick screen, the flagship the last choice; or lastbat alone:
/// the last battle against the Sa-Matra (endgame item 3), paying nothing, its black gate ending it for the host's flagship
/// as the bomb's carrier with --start-bomb-ship (won: the victory, as --start-ending's; endgame item 6), solid to any
/// other ship),
/// --start-encounter SHIP[:SHIPS] (host: a group of that ship's race, by data/ships.json's id as --start-battle's or a
/// race by races.h's name, YEHAT_REBEL_SHIP for the Yehat rebels, of SHIPS ships or the race's fewest in a group, appears by the host and flies at it: in hyperspace with --start-at, else a
/// new game after the opening, in flight by Earth, in Sol's inner system; touching it meets it: the encounter screen, chosen
/// on it or by --encounter-choice; every race's talk (stage 3b-2 item 11), logged as it goes (in Earth's system an
/// Ur-Quan group is among Sol's own groups and gives the drone's message, as UQM's talk reads it: --start-at meets them in
/// hyperspace; a Chmmr group is emptied after its talk, with no battle; the Talking Pet has no ship or race to name: its
/// talk is its world's, or its own as a device used, stage 3c item 10's); an attack, or a talk ending hostile, fights its ships; the Syreen and the humans,
/// who have no talk in space, are refused), --encounter-choice
/// hail|attack (host: the choice at a meeting's encounter screen, made as it comes up), --meeting-replies I[,I...] (host:
/// the replies chosen in the host's meetings' talks, each by its place among those offered from 0, one a set in turn
/// as each set comes, none while the host has paused; past the
/// last the host waits, and a place past those offered is logged and the rest dropped),
/// --start-minerals N,N,N,N,N,N,N,N (host: the hold starts with these minerals, by element category, to sell at the starbase),
/// --start-units N (host: the wallet starts with N resource units),
/// --start-credits N (host: the host starts with N Melnorme credits, to give or trade with), --start-fuel N (host: the
/// host's ship starts with N units of fuel, up to its tanks; 0 strands it, for the Melnorme's rescue),
/// --start-devices DEVICE[,DEVICE] (host: these devices are had, by data/devices.json's name or number: the portal
/// spawner and the Lunar base by everyone, every other one aboard the host's ship, as devices are held by ships since
/// stage 3c item 5),
/// --start-state NAME=VALUE[,NAME=VALUE] (host: these story fields set, by data/game-state.json's name, to reach a
/// story state without playing to it; repeatable; a field that isn't one, a value past what its bits hold, or a
/// field each talk, ship or player keeps of its own (StoryState.NotShared: GLOBAL_FLAGS_AND_DATA, the Melnorme's
/// credits, ...) is refused, but USED_BROADCASTER, PLAYER_HYPNOTIZED (the Talking Pet's hypnosis: the host's ship, in
/// hyperspace, meets the Ur-Quan's hypnosis talk at once; stage 3c item 10) and the devices held by ships, which are set
/// on the host's ship; set
/// before the other --start options, so --start-orbit's world sees them),
/// --start-bomb-ship (host: the host's flagship is the bomb ship at once, where it is: rebuilt as the Chmmr's
/// "proceed" rebuilds it without the starbase, the modules compressed to the back and the bomb's ten in front, its crew,
/// fuel and minerals kept to what it holds, and the bomb installed, CHMMR_BOMB_STATE 3, the Chmmr allied; the endgame
/// plan's item 2; set after --start-state and --start-devices and before the others, so --start-orbit's world, the
/// Sa-Matra's touch, sees it),
/// --start-ending [FRAMES] (host: the victory, as the bomb's carrier flying into the Sa-Matra's gate brings it, the endgame
/// plan's item 6: at once, or once the world has run FRAMES frames more (so guests can join first: 120 is 5 s), wherever
/// the host and guests are then; the game over for everyone, won: every screen fades to black over half a second and
/// plays the ending's slides (items 7 and 8), then the credits and the out-takes (item 10), whose end ends the game, back at the main menu (stage 6a item 5)
/// (the victory's words only if those can't be played), late guests are
/// refused and nothing is saved after it; the host's flagship as it is, whose slots go with the victory for the
/// ending's flagship (with --start-bomb-ship, the bomb ship's, as UQM's ending always has); set last, after the place),
/// (a --start option refused, with a notice, stops the ones after it: --start-state, then --start-devices, then
/// --start-bomb-ship, then --start-allied, then --start-extinct, then --start-tracked, then --start-fleet, then --start-date, then the others in the order Main.ApplyStartOptions applies them; --encounter-choice, --meeting-replies, --guests-in-orbit
/// and --guests-in-battle are set before them all, so a refused one doesn't drop those),
/// --start-fleet SHIP[:CREW][,SHIP[:CREW]] (host: the host's fleet is these ships, up to 12, by data/ships.json's id,
/// each with that crew or its race's starting crew; not androsyn, chenjesu or mmrnmhrm, races with no fleet; set
/// before --start-at and --start-orbit, so --start-orbit's world sees it and what its talk gives stays),
/// --start-allied SHIP[,SHIP] (host: these ships' races are allied, so the shipyard builds their ships, by
/// data/ships.json's id, as --start-fleet's; set before --start-fleet, --start-at and --start-orbit, so
/// --start-orbit's world sees them),
/// --start-extinct SHIP[,SHIP] (host: these ships' races are extinct, their fleets gone, by data/ships.json's id, as
/// --start-allied's, so their homeworlds' ruins can be reached; set after --start-allied and before --start-fleet,
/// --start-at and --start-orbit, so --start-orbit's world sees them),
/// --start-tracked SHIP[,SHIP] (host: these ships' races' spheres tracked, as a talk with them tracks them
/// (StartSphereTracking): every player's copy of the known spheres starts them at strength 1 at their centre, a guest
/// joining later getting them too, by data/ships.json's id, as --start-allied's; set after --start-extinct, and before
/// --start-date, so the days move the fleets from where the tracking found them; stage 6b item 4),
/// --start-date YYYY-MM-DD (host: the clock moved on to that day, no earlier than the game's, each day passing as
/// the starbase's two weeks pass, its events run and the fleets moved, but no hyperspace encounters rolled; set after
/// --start-state, --start-devices, --start-allied, --start-extinct and --start-fleet, so the events see them, and before
/// the place),
/// --guests-in-orbit (host: guests joining for the first time start in
/// orbit where the host is), --guests-in-battle (host: guests joining for the first time join the battle by the host,
/// as if they'd flown into its marker), --start-at X:Y (in hyperspace, universe units), --start-quasispace X:Y (host: in
/// QuasiSpace at those coordinates, at rest, on the portal home only if put on it while it's open; stage 3c item 9),
/// --start-autopilot X:Y (host: the ship's autopilot set to that point of its space, universe units, as the star map's
/// Enter and closing set it, the ship's own place clearing it; set after the place (--start-at, --start-quasispace,
/// --start-orbit), from orbit leaving it as the map's closing does (stage 6b item 2), and refused as the host refuses a
/// star map's autopilot (not in flight or orbit, the lander down); stage 6b item 1), --screenshot FILE.png
/// (save the last frame on quit; needs a display, not --headless), --debug-text (the status lines over the space window, as F3 shows them), --show-about (start with the about screen open; a new game's intro, on top, closes it
/// at once, so use it with --skip-intro or a testing start),
/// --hello-version N (testing only: the handshake says this build is protocol N, to try a version mismatch),
/// --first-run-tick FILE[,FILE] (the first-run screen ticks these add-ons, by file name, before --first-run-use),
/// --bad-save-new-game (a save that can't be loaded: the save error screen acts as if the player chose a new game,
/// which it offers for the newest autosave only; a headless host quits with code 5 instead, as it does without it),
/// --start-site X:Y (the landing site starts at this scan map pixel, not the middle: a script can't move it),
/// --save-screen save|load[:FRAME] (host: the Save or Load screen opens at that frame, 48 if not given, as the game
/// menu opens it; stage 6a item 2), --save-screen-keys KEYS (host: the keys of the save/load screen up, opened by
/// --save-screen or by the game menu, stage 6a item 3, which a --script drives: one a frame from the frame after it
/// opens, through each screen opened in turn: up, down, left, right, pageup, pagedown, select, cancel, escape, home,
/// end, delete, backspace and type:TEXT, TEXT's characters typed one a frame, separated by commas; a save goes to the
/// --saves folder's slot, or fails as UQM's does, "Unable to save game!", from a testing start without --saves),
/// --show-report RESOURCE[:ENTRY] (shows that lander report, its first entry or the one given, as if the player's lander had found it: on the screen when the game starts in orbit, with --start-orbit; else a notice).
/// --start-at, --start-quasispace, --start-orbit, --start-visit, --start-docked, --start-battle, --start-encounter and --start-ending never load an autosave:
/// a new game unless --load names one (then they apply to it), saved only to a --save file or a --saves folder (none in the user folder);
/// --start-minerals, --start-units, --start-credits, --start-fuel, --start-devices, --start-state, --start-bomb-ship,
/// --start-fleet, --start-allied, --start-extinct, --start-tracked, --start-date and --start-autopilot alone change whatever game is loaded,
/// and are saved with it.
/// --menu-script KEYS (the main menu's keys at a start that shows it, one a frame while it takes keys, going on each
/// time a game ends back at it: up, down, left, right, select, cancel, key (any other key, which the title takes) and
/// wait:N (N frames with no key); the join screen's text entries take pageup, pagedown, home, end, delete, backspace and
/// type:TEXT too (TEXT's characters one a frame; stage 6a item 6), the script waiting while the join screen connects
/// unless its next step is cancel, which gives the connection up (wait:N still counts its frames meanwhile);
/// Setup (stage 6a item 7) takes the menu keys, delete, the text entries' keys and bind:NAME, the key a control's slot
/// waits for by the keyboard's name for it (bind:W, "bind:Kp 8");
/// the host screen takes select or cancel; the Load screen it opens takes --save-screen-keys'; a headless run, or one
/// with --report, at the menu, its Load screen or the host screen with no key left to press ends there (a windowed
/// --quit-after run without --report stays to its frame limit, the exit code the same), with code 1 if the last game
/// ended in a failure (the host gone, a refused join), else 0: stage 6a item 5), --credits-speed N (the credits' and the
/// out-takes' clock N times as fast, 1 to 100).
/// --melee starts Super Melee at once instead of a story game (stage 6d item 6): its setup screen, the
/// battle, and back, until it's quit to the main menu. It hosts on the port as a game does, and a friend joins it as a game (--join or the join
/// screen, which find out it's a melee: stage 6d item 8), watching until they take a side. It comes to the same as the main menu's Super Melee, without the host screen. It opens with the
/// last setup, kept in the settings as it's left; the player's teams are in user://teams (beside --settings' FILE with
/// that). --melee-setup FILE (testing) opens with FILE's setup instead, never kept: JSON as the settings' "melee",
/// {"top": SIDE, "bottom": SIDE}, a SIDE {"control": human, standard, good or awesome (the computer's), "name": the team's,
/// "ships": 14 of data/ships.json's ids or null}; a file that isn't one stops the program, code 5.
/// --melee-script KEYS (testing: the melee's keys instead of the keyboard's, a step after another by commas): keys joined
/// by +, tapped, or with :N held for N frames (24 a second; one the next step holds too stays down): the menu's up, down, menuleft,
/// menuright, select, cancel, delete, pageup, pagedown, home, end, backspace, and the ship's, which the picks go by too, left, right,
/// thrust, back, fire, special, escape; none:N, nothing for N frames; until:STATE, nothing until the melee is at its setup, a pick,
/// the battle or its game over; f10; pause; type:TEXT (a team's name). A headless run, or one with --report, ends as the melee is
/// quit, or at --quit-after's frame. With guests its states are also joined (someone else is in the melee), playing (this player has a side),
/// alone (nobody else has) and ready (another player has one, and all but this one have confirmed the battle).
/// --melee-script2 KEYS plays beside it, its ship's keys the second player's at this keyboard (stage 6d item 9: with both
/// sides played here, the top side's). They all go with --join (a guest's own setup, and keys, if the game there is a melee) and a start at the main menu too, for its Super Melee (the script afresh each time it's opened); the report's "melee" has each battle's result (seed, frames, outcome, winner, each side's ships left and lost).
/// With no options naming a game (Options.ShowsMenu: not --host, --join, --melee, --load, --save nor an option of the host's
/// game) the program starts at the title and the main menu (stage 6a item 5): New Game hosts a new game with the intro
/// or opens the join screen (the host's address and port, the player's name; stage 6a item 6), Load Game opens the
/// Load screen, Setup opens Setup (the display, the keys, the player's name and id, the port and UPnP, kept in
/// user://settings.json; stage 6a item 7), Super Melee opens its setup screen (stage 6d item 7), Quit ends the program; a game hosted from it shows the host screen first (the port, the addresses to
/// share, UPnP's answer); every game ends back at the menu (the game over, the credits, a quit, the host gone, a join
/// refused), however it started. --host alone hosts at once, loading the newest autosave in
/// the saves' folder (user://saves/, or --saves DIR) if there is one; the host saves every minute and on quitting to
/// its game's autosave there (each game one, by the game id in its save; the newest three games' kept), or to the
/// --save file. --load FILE without --save goes on saving to the loaded game's autosave in the saves' folder.
/// </summary>
public sealed class Options
{
    public bool Join { get; private set; }

    /// <summary>--host: a host's game started at once, the main menu skipped.</summary>
    public bool Host { get; private set; }

    /// <summary>--melee: Super Melee started at once, the main menu skipped (stage 6d item 6).</summary>
    public bool Melee { get; private set; }

    /// <summary>--melee-setup FILE: the setup Super Melee opens with, not kept (testing).</summary>
    public string? MeleeSetupPath { get; private set; }

    /// <summary>--melee-script: the melee's keys (testing: <see cref="Crateris.Core.Melee.MeleeScript"/>).</summary>
    public Crateris.Core.Melee.MeleeScript? MeleeScript { get; private set; }

    /// <summary>--melee-script2: a second player's at the same keyboard, beside it (testing).</summary>
    public Crateris.Core.Melee.MeleeScript? MeleeScript2 { get; private set; }

    public string Address { get; private set; } = "127.0.0.1";
    /// <summary>
    /// --port: the port a host listens on, and a join's when <c>--join</c> names none, over the settings' (null:
    /// the settings' port, stage 6a item 7).
    /// </summary>
    public int? Port { get; private set; }

    /// <summary>The port <c>--join ADDRESS:PORT</c> names: the join's only, never a game the main menu hosts later.</summary>
    public int? JoinPort { get; private set; }

    /// <summary>--settings FILE: the settings file instead of user://settings.json (testing; stage 6a item 7).</summary>
    public string? SettingsPath { get; private set; }
    public string? Name { get; private set; }
    public string? PlayerId { get; private set; }
    public string? LoadPath { get; private set; }
    public string? SavePath { get; private set; }
    public string? SavesPath { get; private set; }
    public string? ReportPath { get; private set; }
    public string? ScreenshotPath { get; private set; }
    public long QuitAfterFrames { get; private set; }

    /// <summary>--content PATH: the UQM content package (or its folder) to use.</summary>
    public string? ContentPath { get; private set; }

    /// <summary>--first-run-tick FILE[,FILE]: add-ons (by file name) the first-run screen ticks (testing).</summary>
    public string[] FirstRunTick { get; private set; } = Array.Empty<string>();

    /// <summary>--debug-text: the status lines are over the space window from the start, as F3 shows them.</summary>
    public bool DebugText { get; private set; }

    /// <summary>--show-about: the about screen is open from the start (testing, screenshots).</summary>
    public bool ShowAbout { get; private set; }

    /// <summary>--first-run-use FILE: the first-run screen acts as if the player chose this file (testing).</summary>
    public string? FirstRunUse { get; private set; }

    /// <summary>--bad-save-new-game: the save error screen acts as if the player chose a new game (testing).</summary>
    public bool BadSaveNewGame { get; private set; }

    /// <summary>--quit-after-join FRAMES: a host quits this many frames after the first guest joins (testing).</summary>
    public long QuitAfterJoinFrames { get; private set; }
    /// <summary>False with --no-upnp, which holds for the run over the settings' UPnP (stage 6a item 7).</summary>
    public bool UseUpnp { get; private set; } = true;

    /// <summary>--skip-intro: no intro, at a new game's start (host) or at a first join (guest) (testing; the endgame plan's item 9).</summary>
    public bool SkipIntro { get; private set; }

    /// <summary>--positional-sound: the battle's effects placed on the player's screen for the run, over the settings (UQM's positional sound: stage 6c items 6 and 9).</summary>
    public bool PositionalSound { get; private set; }

    /// <summary>
    /// --hello-version N (testing only): the protocol version this build's handshake says it is (a guest's hello, a
    /// host's welcomes and what it checks hellos against), not its own, to try a version mismatch; never for play.
    /// </summary>
    public int? HelloVersion { get; private set; }
    public double? SecondsPerDay { get; private set; }
    /// <summary>--script: scripted input instead of keys (<see cref="InputScript"/>).</summary>
    public InputScript? Script { get; private set; }

    /// <summary>--save-screen and --save-screen-keys: the host's save/load screen opened and given keys (testing; stage 6a item 2).</summary>
    public SaveScreenScript? SaveScreen { get; private set; }

    /// <summary>--menu-script KEYS: the main menu's keys (testing; stage 6a item 5: <see cref="MainMenuScript"/>).</summary>
    public MainMenuScript? MenuScript { get; private set; }

    /// <summary>--credits-speed N: the credits' and the out-takes' clock N times as fast (testing; stage 6a item 5).</summary>
    public int CreditsSpeed { get; private set; } = 1;

    /// <summary>--start-orbit star:planet[:moon]: a new game starts in orbit there (testing and debugging).</summary>
    public (int Star, int Planet, int? Moon)? StartOrbit { get; private set; }

    /// <summary>--start-site X:Y: the landing site starts at this scan map pixel, not the middle (testing: a script can't move it; stage 3c item 5).</summary>
    public (int X, int Y)? StartSite { get; private set; }

    /// <summary>--start-visit: a new game starts at Earth's starbase, in the commander's talk (testing).</summary>
    public bool StartVisit { get; private set; }

    /// <summary>--start-visit STEP: the talk it starts in (<see cref="HostSession.VisitSteps"/>: base-report); null for his first.</summary>
    public string? StartVisitStep { get; private set; }

    /// <summary>--start-docked: a new game starts docked at Earth's starbase's menu, as after the opening (testing).</summary>
    public bool StartDocked { get; private set; }

    /// <summary>--start-battle RACE[,RACE...]: a new game starts after the opening, in a battle by Earth against a fleet of these races' ships (up to 14), one at a time, or with lastbat alone in the last battle against the Sa-Matra (testing).</summary>
    public string? StartBattle { get; private set; }

    /// <summary>--start-encounter SHIP[:SHIPS]: a group of that ship's race appears by the host (in hyperspace with --start-at, else after the opening by Earth) and flies at it (testing, stage 3b-1 item 5).</summary>
    public string? StartEncounter { get; private set; }

    /// <summary>--encounter-choice hail|attack: the host's choice at a meeting's encounter screen, made as it comes up (testing: headless runs, which have no keys).</summary>
    public EncounterAction? EncounterChoice { get; private set; }

    /// <summary>--meeting-replies I[,I...]: the host's replies in its meetings' talks, by place among those offered, one a set in turn as each comes, none while the host has paused (testing: headless runs); past the last the host waits, and a place past those offered is logged and the rest dropped.</summary>
    public int[]? MeetingReplies { get; private set; }

    /// <summary>--start-minerals N,N,N,N,N,N,N,N: the host's hold starts with these minerals, by element category (testing: selling them).</summary>
    public int[]? StartMinerals { get; private set; }

    /// <summary>--start-units N: the host's wallet starts with N resource units (testing: giving them).</summary>
    public uint? StartUnits { get; private set; }

    /// <summary>--start-credits N: the host starts with N Melnorme credits (testing: giving them).</summary>
    public uint? StartCredits { get; private set; }

    /// <summary>--start-fuel N: the host's ship starts with N units of fuel (testing: the Melnorme's rescue).</summary>
    public uint? StartFuel { get; private set; }

    /// <summary>
    /// --start-devices DEVICE[,DEVICE]: these devices are had, by name (ROSY_SPHERE_DEVICE) or number (testing: the
    /// Manifest's Devices list): the portal spawner and the Lunar base shared, every other one aboard the host's ship
    /// (stage 3c item 5).
    /// </summary>
    public string[]? StartDevices { get; private set; }

    /// <summary>--start-ending [FRAMES]: the victory at once (0) or once the world has run FRAMES frames more (testing: the ending, the endgame plan's item 6); null for none.</summary>
    public long? StartEnding { get; private set; }

    /// <summary>--start-bomb-ship: the host's flagship is the bomb ship at once (testing: the Sa-Matra's touch, the endgame plan's item 2).</summary>
    public bool StartBombShip { get; private set; }

    /// <summary>--start-state NAME=VALUE[,...], repeatable: these story fields set at the start (testing: a story state without playing to it).</summary>
    public List<string>? StartState { get; private set; }

    /// <summary>--start-fleet SHIP[:CREW][,...]: the host's fleet is these ships (testing).</summary>
    public string[]? StartFleet { get; private set; }

    /// <summary>--start-allied SHIP[,...]: these ships' races are allied (testing: the shipyard builds their ships).</summary>
    public string[]? StartAllied { get; private set; }

    /// <summary>--start-extinct SHIP[,...]: these ships' races are extinct (testing: their homeworlds' ruins).</summary>
    public string[]? StartExtinct { get; private set; }

    /// <summary>--start-tracked SHIP[,...]: these ships' races' spheres tracked (testing: the star map's spheres, stage 6b item 4).</summary>
    public string[]? StartTracked { get; private set; }

    /// <summary>--start-date YYYY-MM-DD: the clock moved on to that day, each day's events run (testing: the calendar's events).</summary>
    public string? StartDate { get; private set; }

    /// <summary>--guests-in-orbit: guests joining for the first time are put in orbit where the host is (testing).</summary>
    public bool GuestsInOrbit { get; private set; }

    /// <summary>--guests-in-battle: guests joining for the first time join the battle by the host, as if they'd flown into its marker (testing).</summary>
    public bool GuestsInBattle { get; private set; }

    /// <summary>--show-report RESOURCE[:ENTRY]: the lander report (a string table, text.moonbase; its first entry, or the one given: text.umgahcaster:1) shown as the finder's at start: on the screen in orbit (--start-orbit), else a notice (testing).</summary>
    public (string Resource, int Entry)? ShowReport { get; private set; }

    /// <summary>--start-at X:Y: the host starts in hyperspace at these universe coordinates (testing and debugging).</summary>
    public (short X, short Y)? StartAt { get; private set; }

    /// <summary>--start-quasispace X:Y: the host starts in QuasiSpace at these coordinates, at rest, on the portal home only if put on it while it's open (testing, stage 3c item 9).</summary>
    public (short X, short Y)? StartQuasiSpace { get; private set; }

    /// <summary>--start-autopilot X:Y: the host's ship's autopilot set to these universe coordinates after the place (testing, stage 6b item 1).</summary>
    public (short X, short Y)? StartAutopilot { get; private set; }

    /// <summary>
    /// Whether an option puts the host somewhere (--start-at, --start-quasispace,
    /// --start-orbit, --start-visit, --start-docked, --start-battle,
    /// --start-encounter), or brings the victory (--start-ending): a testing start, which
    /// never loads an autosave; a new game unless --load names one, saved only
    /// to a --save file or the --saves folder's autosave.
    /// </summary>
    public bool StartsNewGame => PlacesHost || StartEnding != null;

    /// <summary>
    /// Whether an option puts the host somewhere, from hyperspace at Sol
    /// (every one of <see cref="StartsNewGame"/>'s but --start-ending);
    /// without one a new game starts in the Sol system, as UQM's.
    /// </summary>
    public bool PlacesHost => StartAt != null || StartOrbit != null || StartVisit || StartDocked || StartBattle != null
                              || StartEncounter != null || StartQuasiSpace != null;

    /// <summary>
    /// Whether the program starts at the title and the main menu (stage 6a
    /// item 5): unless the command line names a game, --host, --join, --load,
    /// --save or --melee (stage 6d item 6), or an option of the host's game (a --start option,
    /// --save-screen, --show-report, --encounter-choice, --meeting-replies,
    /// --guests-in-orbit, --guests-in-battle, --quit-after-join,
    /// --bad-save-new-game) or --hello-version, all of which start the game
    /// at once as before. The run's own options (--content, --name, --id,
    /// --port, --saves, --settings, --no-upnp, --skip-intro, --seconds-per-day, --script,
    /// --save-screen-keys, --report, --quit-after, --screenshot, --debug-text, --show-about,
    /// --first-run-tick, --first-run-use, --credits-speed, --menu-script,
    /// --melee-setup, --melee-script, --melee-script2)
    /// leave it.
    /// </summary>
    public bool ShowsMenu => !Melee && !NamesStory && HelloVersion == null;

    // Whether an option names a story game, or is its host's.
    private bool NamesStory => Host || Join || LoadPath != null || SavePath != null || SaveScreen?.Saving != null || StartsNewGame
                               || StartMinerals != null || StartUnits != null || StartCredits != null || StartFuel != null
                               || StartAutopilot != null || StartDevices != null || StartState != null || StartBombShip
                               || StartFleet != null || StartAllied != null || StartExtinct != null || StartTracked != null
                               || StartDate != null || StartSite != null || ShowReport != null || EncounterChoice != null
                               || MeetingReplies != null || GuestsInOrbit || GuestsInBattle || QuitAfterJoinFrames != 0
                               || BadSaveNewGame;

    public static Options Parse(string[] args)
    {
        var o = new Options();
        string? saveScreen = null, saveScreenKeys = null;
        for (int i = 0; i < args.Length; i++)
        {
            string Next() => i + 1 < args.Length ? args[++i] : throw new ArgumentException($"{args[i]} needs a value");
            switch (args[i])
            {
                case "--host":
                    o.Join = false;
                    o.Host = true;
                    break;
                case "--join":
                    o.Join = true;
                    o.Host = false;
                    var (address, joinPort) = Protocol.ParseJoinTarget(Next());
                    o.Address = address;
                    o.JoinPort = joinPort;
                    break;
                case "--melee": o.Melee = true; break;
                case "--melee-setup": o.MeleeSetupPath = Next(); break;
                case "--melee-script": o.MeleeScript = Crateris.Core.Melee.MeleeScript.Parse(Next()); break;
                case "--melee-script2": o.MeleeScript2 = Crateris.Core.Melee.MeleeScript.Parse(Next(), keySet: 1); break;
                case "--port": o.Port = Protocol.ParsePort(Next(), "--port"); break;
                case "--name": o.Name = Next(); break;
                case "--id": o.PlayerId = Next(); break;
                case "--load": o.LoadPath = Next(); break;
                case "--save": o.SavePath = Next(); break;
                case "--settings": o.SettingsPath = Next(); break;
                case "--saves": o.SavesPath = Next(); break;
                case "--report": o.ReportPath = Next(); break;
                case "--screenshot": o.ScreenshotPath = Next(); break;
                case "--quit-after": o.QuitAfterFrames = long.Parse(Next()); break;
                case "--content": o.ContentPath = Next(); break;
                case "--first-run-use": o.FirstRunUse = Next(); break;
                case "--bad-save-new-game": o.BadSaveNewGame = true; break;
                case "--show-about": o.ShowAbout = true; break;
                case "--first-run-tick": o.FirstRunTick = Next().Split(','); break;
                case "--quit-after-join": o.QuitAfterJoinFrames = long.Parse(Next()); break;
                case "--no-upnp": o.UseUpnp = false; break;
                case "--debug-text": o.DebugText = true; break;
                case "--skip-intro": o.SkipIntro = true; break;
                case "--positional-sound": o.PositionalSound = true; break;
                case "--hello-version": o.HelloVersion = int.Parse(Next()); break;
                case "--guests-in-orbit": o.GuestsInOrbit = true; break;
                case "--guests-in-battle": o.GuestsInBattle = true; break;
                case "--seconds-per-day":
                    o.SecondsPerDay = double.TryParse(Next(), System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out double spd) && double.IsFinite(spd) && spd > 0 && spd <= GameSettings.MostSeconds
                        ? spd : throw new ArgumentException($"--seconds-per-day is a number of seconds above 0 and at most {GameSettings.MostSeconds}, not {args[i]}");
                    break;
                case "--script": o.Script = InputScript.Parse(Next()); break;
                case "--menu-script": o.MenuScript = MainMenuScript.Parse(Next()); break;
                case "--credits-speed":
                    o.CreditsSpeed = int.Parse(Next(), System.Globalization.CultureInfo.InvariantCulture);
                    if (o.CreditsSpeed < 1 || o.CreditsSpeed > 100)
                        throw new ArgumentException("--credits-speed is 1 to 100");
                    break;
                case "--save-screen": saveScreen = Next(); break;
                case "--save-screen-keys": saveScreenKeys = Next(); break;
                case "--start-visit":
                    o.StartVisit = true;
                    // An optional step: the next argument, unless it's an option.
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        o.StartVisitStep = args[++i];
                        if (!HostSession.VisitSteps.Contains(o.StartVisitStep))
                            throw new ArgumentException($"--start-visit has no step {o.StartVisitStep} (steps: {string.Join(", ", HostSession.VisitSteps)})");
                    }
                    break;
                case "--start-docked": o.StartDocked = true; break;
                case "--start-battle": o.StartBattle = Next(); break;
                case "--start-encounter": o.StartEncounter = Next(); break;
                case "--encounter-choice":
                    o.EncounterChoice = Next() switch
                    {
                        "hail" => EncounterAction.Hail,
                        "attack" => EncounterAction.Attack,
                        var c => throw new ArgumentException($"--encounter-choice is hail or attack, not {c}"),
                    };
                    break;
                case "--meeting-replies":
                    o.MeetingReplies = Array.ConvertAll(Next().Split(','), int.Parse);
                    if (Array.Exists(o.MeetingReplies, r => r < 0))
                        throw new ArgumentException("--meeting-replies are places among the replies offered, from 0");
                    break;
                case "--start-minerals":
                    o.StartMinerals = Array.ConvertAll(Next().Split(','), int.Parse);
                    break;
                case "--start-units": o.StartUnits = uint.Parse(Next()); break;
                case "--start-credits": o.StartCredits = uint.Parse(Next()); break;
                case "--start-fuel": o.StartFuel = uint.Parse(Next()); break;
                case "--start-devices": o.StartDevices = Next().Split(',', StringSplitOptions.TrimEntries); break;
                case "--start-bomb-ship": o.StartBombShip = true; break;
                case "--start-ending":
                    o.StartEnding = 0;
                    // An optional FRAMES: the next argument, if it's a number (not another option).
                    if (i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal))
                    {
                        if (!long.TryParse(args[++i], out long frames) || frames < 0)
                            throw new ArgumentException($"--start-ending's FRAMES is a number of frames from 0, not {args[i]}");
                        o.StartEnding = frames;
                    }
                    break;
                case "--start-state":
                    (o.StartState ??= new()).AddRange(Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
                    break;
                case "--start-fleet": o.StartFleet = Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); break;
                case "--start-allied": o.StartAllied = Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); break;
                case "--start-extinct": o.StartExtinct = Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); break;
                case "--start-tracked": o.StartTracked = Next().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries); break;
                case "--start-date": o.StartDate = Next(); break;
                case "--show-report": o.ShowReport = ReportArg(Next()); break;
                case "--start-orbit":
                {
                    var parts = Parts("--start-orbit", Next(), 2, 3, "STAR:PLANET[:MOON]");
                    o.StartOrbit = (int.Parse(parts[0]), int.Parse(parts[1]), parts.Length > 2 ? int.Parse(parts[2]) : null);
                    break;
                }
                case "--start-site":
                {
                    var parts = Parts("--start-site", Next(), 2, 2, "X:Y");
                    o.StartSite = (int.Parse(parts[0]), int.Parse(parts[1]));
                    if (o.StartSite.Value.X is < 0 or >= Crateris.Core.Systems.SurfaceMap.Width
                            || o.StartSite.Value.Y is < 0 or >= Crateris.Core.Systems.SurfaceMap.Height)
                        throw new ArgumentException($"--start-site is a scan map pixel, X from 0 to {Crateris.Core.Systems.SurfaceMap.Width - 1} "
                            + $"and Y from 0 to {Crateris.Core.Systems.SurfaceMap.Height - 1}");
                    break;
                }
                case "--start-at":
                {
                    var parts = Parts("--start-at", Next(), 2, 2, "X:Y");
                    o.StartAt = (short.Parse(parts[0]), short.Parse(parts[1]));
                    break;
                }
                case "--start-quasispace":
                {
                    var parts = Parts("--start-quasispace", Next(), 2, 2, "X:Y");
                    o.StartQuasiSpace = (short.Parse(parts[0]), short.Parse(parts[1]));
                    break;
                }
                case "--start-autopilot":
                {
                    var parts = Parts("--start-autopilot", Next(), 2, 2, "X:Y");
                    o.StartAutopilot = (short.Parse(parts[0]), short.Parse(parts[1]));
                    break;
                }
                default: throw new ArgumentException($"Unknown option {args[i]}");
            }
        }
        if (saveScreen is not null || saveScreenKeys is not null)
        {
            if (o.Join)
                throw new ArgumentException("--save-screen and --save-screen-keys are the host's");
            o.SaveScreen = SaveScreenScript.Parse(saveScreen, saveScreenKeys);
        }
        if (o.Melee && (o.NamesStory || o.Script != null || o.SaveScreen != null))
            throw new ArgumentException("--melee is a game of its own: not with --host, --join, --load, --save, --script or the host's game's options");
        if (!o.Melee && !o.Join && !o.ShowsMenu && (o.MeleeSetupPath != null || o.MeleeScript != null || o.MeleeScript2 != null))
            throw new ArgumentException("--melee-setup, --melee-script and --melee-script2 go with --melee, --join, or a start at the main menu");
        if (o.MenuScript != null && !o.ShowsMenu)
            throw new ArgumentException("--menu-script is for a start at the main menu, which --host, --join, --melee, --load, --save and the host's game's options skip");
        if (o.StartAt != null && o.StartOrbit != null)
            throw new ArgumentException("--start-at and --start-orbit can't be used together");
        if (o.StartQuasiSpace != null && (o.StartAt != null || o.StartOrbit != null || o.StartVisit || o.StartDocked
                                          || o.StartBattle != null || o.StartEncounter != null))
            throw new ArgumentException("--start-quasispace can't be used with --start-at, --start-orbit, --start-visit, --start-docked, "
                                        + "--start-battle or --start-encounter");
        if (o.StartBattle != null && (o.StartAt != null || o.StartOrbit != null || o.StartVisit || o.StartDocked))
            throw new ArgumentException("--start-battle can't be used with --start-at, --start-orbit, --start-visit or --start-docked");
        if (o.StartEncounter != null && (o.StartBattle != null || o.StartOrbit != null || o.StartVisit || o.StartDocked))
            throw new ArgumentException("--start-encounter can't be used with --start-battle, --start-orbit, --start-visit or --start-docked");
        // An id or name no host would take (audit finding F62).
        if ((o.PlayerId is not null || o.Name is not null) && Protocol.PlayerProblem(o.PlayerId ?? "x", o.Name ?? "") is { } problem)
            throw new ArgumentException($"--id or --name: {problem}");
        if (o.SettingsPath is not null)
        {
            try
            {
                if (o.SettingsPath.Trim().Length == 0)
                    throw new ArgumentException("it's empty");
                Path.GetFullPath(o.SettingsPath);
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new ArgumentException($"--settings \"{o.SettingsPath}\" isn't a file: {e.Message}");
            }
        }
        // A saves folder that's empty or blank, or one .NET won't take is a command-line error, not a throw from Main's _Ready.
        if (o.SavesPath is not null)
        {
            try
            {
                if (o.SavesPath.Trim().Length == 0)
                    throw new ArgumentException("it's empty");
                Path.GetFullPath(o.SavesPath);
            }
            catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new ArgumentException($"--saves \"{o.SavesPath}\" isn't a folder: {e.Message}");
            }
        }
        return o;
    }

    // An option's colon-separated value, between min and max parts (audit finding F37: not indexed past its end).
    private static string[] Parts(string option, string value, int min, int max, string form)
    {
        var parts = value.Split(':');
        return parts.Length >= min && parts.Length <= max ? parts
            : throw new ArgumentException($"{option} is {form}, not {value}");
    }

    // --show-report's RESOURCE[:ENTRY].
    private static (string, int) ReportArg(string value)
    {
        int colon = value.LastIndexOf(':');
        if (colon < 0)
            return (value, 0);
        return int.TryParse(value[(colon + 1)..], out int entry) && entry >= 0
            ? (value[..colon], entry)
            : throw new ArgumentException($"--show-report's entry is a number from 0, not {value[(colon + 1)..]}");
    }
}
