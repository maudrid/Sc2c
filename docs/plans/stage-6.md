# Stage 6 plan: the menus, the star map and radar, and audio

**Status:** drafted 2026-12-12 (the owner's request of 2026-12-12: "write the plan for the remaining items. Audio, map/radar, menus"). Its questions wait on the owner (*Questions*, each with a recommendation). Nothing is built before an item has its go-ahead, one item at a time.

Build order item: `docs/design.md`'s build order names no stage after the endgame (5); the plans left four (`docs/plans/endgame.md`, "Left for the later stages"): the star map and the hyperspace radar, the game menu (with the main menu the endgame's "No main menu" leaves), the audio stage, and the visual-fidelity pass. This plan takes the first three, as the owner asked, as stage 6 in three parts: **6a the menus, 6b the star map and radar, 6c audio**. The visual-fidelity pass stays a later stage of its own.

The decisions of the earlier stages hold here unless a question below changes one. The research behind this plan was one pass over UQM 0.8.0's source and the port at `daccc35` (2026-12-12), an agent per part; this file keeps what the plan needs, with UQM paths relative to `sc2/src/uqm/` and the port's to the repo.

## Goal

1. **6a, the menus.** The game starts at UQM's title and main menu, where a player starts a new game, loads one, joins a friend's, changes their settings or quits, and every game ends back there. In play, the Game menu (from the hyperspace, system and orbit menus, the encounter screen and the starbase) saves to and loads from UQM's 50 named slots with their summaries, quits with "Really Quit?", and opens the settings.
2. **6b, the star map and radar.** The flight and orbit menus' Starmap opens UQM's map: the stars, the fuel range, the grid, the races' spheres of influence as each player has seen them, the cursor with its readout and the star search, and the other players, wrecks and containers. Choosing a place sets the ship's autopilot, which flies it there as UQM's does. In hyperspace the radar shows the stars, encounters and portals round the ship.
3. **6c, audio.** UQM's music everywhere it plays (hyperspace, QuasiSpace, systems, orbit, the starbase, talks, battles, the red alert, the intro, the ending and the credits), its sound effects (battle, menus, the lander, the report's read-out), and, with the voice add-on, the conversations' speech with the subtitles paced by it. Each player hears their own screen.

### What the owner will be able to try when it's done

- Start the game with no options: the title, then the main menu. Start a new game (the intro), or load one, or join a friend's by address; a refused join says why on the join screen.
- In flight, open the Game menu: save to a named slot and see its summary (the ship, devices, cargo, the date and place); load another save, with friends connected (they come along); quit with "Really Quit?" back to the main menu. Lose the game, or win it and watch the credits: back to the main menu.
- Open Setup: windowed or fullscreen, the window's scale, the keys, the player's name; later the volumes.
- Open the star map from the hyperspace, system or orbit menu: zoom, move the cursor onto a star and read its name and the fuel it needs, search for "Sol", choose a star and watch the autopilot fly there, passing other stars. See a friend on the map and fly to them. Meet a race and see its sphere appear and grow the next time the map opens.
- In hyperspace, watch the radar: stars and encounters coming into it.
- Hear it: the hyperspace music, a system's, an orbit's, the starbase's; a talk's song, quieter while the alien speaks with the voice pack; the red alert before a meeting; the battle music, every weapon's sound, the ditty of the winner; the lander's sounds; the intro's and the ending's music; with the 3DO music add-on, its tracks.

## What the research found

### 6a: the menus (UQM's `restart.c`, `gameopt.c`, `confirm.c`, `setupmenu.c`, `save.c`)

**UQM.**
- **Start.** The title (`graphics.title`, 3 s or a key, `fmv.c:76-111`), then the main menu. `starcon.c:209` loops `while (StartGame ())`: every game ends back at the main menu, and only the main menu ends the program. The intro plays for a new game only (`restart.c:391-394`).
- **The main menu** (`restart.c:45-250`): New Game, Load Game, Super Melee!, Setup, Quit, painted into one picture (`graphics.newgame` frame 0, with frames 1-5 the lit words laid over it by the flash overlay), so a new entry can't be had in UQM's art. The version "v0.8.0" in the tiny font at the bottom right. Up and Down wrap round the five; Quit fades out with no question. After 120 s idle (20 s without music) it plays the title and the idle credits, `Credits (FALSE)`, and comes back. After a game (`RestartMenu`, `:252-337`): the victory's slides and `Credits (TRUE)`, or the game over, or a quit, then the menu.
- **Load from the main menu** opens the system menu's game menu straight on the load screen (`solarsys.c:1393`, `gameopt.c:1320-1331`); cancelling goes back to the main menu.
- **The game menu** (`gameopt.c:1276-1347`): Save, Load, Quit, Settings, Exit, the cursor on Save. Reached from the hyperspace, system and orbit menus, the encounter screen's third entry (`encount.c:76-81`) and the starbase's Save/Load (`outfit.c:761`, `shipyard.c:1482`: the whole game menu, not a direct save); not on a surface, in a talk or a battle. Quit asks **"Really Quit?"** with No lit (`confirm.c:79-160`); F10 asks it anywhere. Settings: Sound and Music on/off, Cyborg, and renaming the captain and the flagship.
- **The save/load screen** (`PickGame`, `gameopt.c:618-1274`): 50 slots, 5 a page, the cursor on the last slot used; Up/Down wrap, Left/Right and PageUp/PageDown jump 5 by UQM's edge rules; loading an empty slot is refused. Each slot is named in place (up to 64 characters); its summary (`PrepareSummary`, `save.c:435-495`; `DrawSavegameSummary`, `gameopt.c:732-938`) is the status area (ship, captain, crew, fuel, the fleet), up to 16 devices, the cargo or the bomb, the lander, RU, credits, the date and the place ("HyperSpace", "QuasiSpace", a cluster's name, orbit, starbase, Sa-Matra). "Saving . . .", "Loading . . .", and "Unable to save game!" with the list again.
- **Setup** (`setupmenu.c`): graphics, sound, PC/3DO styles, advanced and control pages, written to `uqm.cfg` when it closes. Only from the main menu.
- **Every menu stops UQM's world** (one thread); the pause key (Pause or F1) stalls it too.

**The port today.**
- No menus. A game starts from the command line (`game/scripts/Options.cs`): with no options a solo host loading `user://host-save.json`; `--host`, `--join ADDRESS`, `--load FILE`, and many testing options. The first-run screen when there's no content, then straight into the game.
- **One save, the host's** (`HostSave`, save version 19): the 60 s autosave, the save on quitting, and the starbase's Save/Load, which saves at once (`differences.md` row 46). Loading only when the host starts. No slots, names or summaries.
- The hyperspace, system and orbit menus' Game menu entries and the host's encounter screen's third entry say it "comes in a later stage" (`ShipMenu.cs:44-49`, `PlayerSession.cs:1038-1061, 1588, 1656`). The owner's rule for an encounter-screen save (stage 3b-1's question 9): an ordinary save, the meeting not in it; the last battle's screen is the exception (endgame question 7).
- **The program ends** after the victory's credits and after the game over's words (`Main.cs:1622-1623, 1880-1894`); `Credits (FALSE)` is ported and tested but unused (endgame reading (by)).
- Join refusals exist (version, full, already connected, game over or won, a bad id or name); "The game is full" says 4 players whatever the setting. No settings file anywhere. F1 is the about screen; F2/F3 rename at the starbase.

### 6b: the star map and radar (UQM's `planets/pstarmap.c`, `hyper.c`, `ships/sis_ship/sis_ship.c`, `sis.c`)

**UQM.**
- **Opening.** Starmap in the hyperspace, system and orbit menus. Single-player is paused while it's open (the clock runs only in flight). From orbit, setting an autopilot leaves orbit (`planets.c:430-438`).
- **What it draws** (`DrawStarMap`, `pstarmap.c:279-559`): a grid every 500 universe units; a filled circle of the fuel's reach (radius the fuel on board in hundredths, which is exactly the reach); the spheres of influence of the races the player knows, as outline ovals in the race's colour with its name in the tiny font; all 502 stars from `graphics.miscdata` frames 50-67 (no names on the map); the Arilou portal while it's open; the autopilot as a dotted line; the cursor; the ship's place, flashing. QuasiSpace's map is green with its 16 stars. Five zoom levels.
- **The cursor** moves a display pixel at a time with an accelerating repeat, snaps to the biggest star under it, and the readout gives its name (`GetClusterName`), its coordinates in the title box, and the fuel needed (distance + 5). **Search** (`/` or F6, Tab for the next match; hyperspace only) completes star names. **Enter sets the autopilot** and stays in the map; on leaving, an autopilot set to the ship's own place is cleared.
- **The autopilot** (`sis_ship.c:220-321`): it turns the ship toward the point, zeroes its speed when it faces it, then thrusts; Left, Right or Thrust cancel it, so does arriving within a unit, or the point falling more than 90° behind at full speed. Stars on the way aren't entered (`hyper.c:694-705`). In a system the ship flies straight ahead through the planets until it leaves (`solarsys.c:837-888, 995`). It's cleared on entering a system and between hyperspace and QuasiSpace. "AUTO-PILOT" (or "OUT OF FUEL") blinks in the message box (`sis.c:1528-1584`).
- **Spheres** (`UpdateMap`, `pstarmap.c:1375-1564`): each race has actual values (the story's, moved by the calendar) and known ones (what the map last showed). `StartSphereTracking` (on every talk, at many worlds, by the caster, two events and three scripts) starts a race at strength 1 at its centre. Opening the map walks each known sphere to the actual one, redrawn as it goes (the moving one white); any key skips to the end. A sphere shrunk to 0 stops being tracked. Nothing but the map reads the known values.
- **The radar** (`SeedUniverse`, `hyper.c:1350-1620`): a 56×53 box at (260, 184), about ±378 × ±300 universe units round the ship, redrawn every frame: a green ground, a grid every 200 units, star blips by size (ambient frames 92-94), encounters (91, off-screen ones too), portals (95), the ship (90), a bevelled border. The flight menus are drawn in the same box. Around it, the status area's title box (the coordinates), message box (AUTO-PILOT) and status line.

**The port today.**
- **There:** the 502 stars and names (`Data/StarMap.cs`, `Names.Cluster`), the race colours (`races.json`), the tiny font, the miscdata and ambient sprites, `UqmCanvas` with the radar's constants; the sphere fields and every `StartSphereTracking` call; the encounters within radar range already sent to every client (`GroupSnapshot.SeenBy`); edge markers to players, wrecks and containers (`EdgeMarkers.cs`, 3c item 5); the SIS title, message and status line drawn on the starbase's screens only (`StarbaseScreens.cs`).
- **Missing:** Starmap is "(later)" (`ShipMenu.cs:49-50`); no autopilot anywhere (`HyperFlight.cs:52`, `IpFlight`, `StarContact`); spheres only as the status panel's "Spheres:" line with the actual values (row 89, temporary); no radar; no title or message box outside the starbase; UQM's oval drawing (`planets/oval.c`) not ported.
- **Recorders:** `flight.c` and `systems.c` already link UQM's flight code with the autopilot off, `hyperspace.c` calls the real `SeedUniverse`, and a `RECORD_DRAW` build records drawing calls (as `battle-draw.json`): the same patterns record the autopilot, the map and the radar.

### 6c: audio (UQM's `libs/sound/`, `uqm/sounds.c`, `settings.c`, `comm.c`, the ship files)

**UQM.**
- **The engine:** one music stream, one speech stream, five sound channels (channel 0 the menus', 1-4 the game's: a sound already playing replaces itself, else the first free, else the least recently used, `sounds.c:30-73`). Music at `NORMAL_VOLUME` (160 of 255), effects at half volume. In battle at most 8 sounds a frame are queued and played at the frame's end; a ship's death clears the queue. **No panning by default**: positional sound needs an option that's off and the OpenAL driver (`mixer.c:465-470`).
- **Music** (one place per screen; each `PlayMusic` starts from the top): hyperspace and QuasiSpace (`battle.c:235-249`), battle (restarted after a pick, `tactrans.c:470-524`), each ship's **victory ditty** (the next pick waits for it to end and at least 72 frames, `tactrans.c:255-364`), a system's (only if none is playing, `solarsys.c:1246`), orbit's (`OrbitMusic[planet type % 5]`, kept on the surface), the **red alert** before an encounter screen (played once; the screen waits for it, then silence, `encount.c:275-280`), each race's talk song (with alternate songs), the starbase's, outfitting's and shipyard's, the intro's and ending's (the slides' `MUSIC` opcode), the credits' (`music.credits`, which **only the 3DO music add-on has**: with the base content UQM's credits are silent), and the out-takes' (each race's song).
- **Talks:** the music sits at half volume while the alien speaks, **only when speech is on**, rising over 1 s when it stops (`comm.c:50-51, 771-781`); a talk's end fades over 3 s (2 s if cut short).
- **Effects:** battle (`sounds.battle`: crew pick-up, the explosion, damage by points; each ship's own bank, `ship.<race>.sounds`, played from about 25 ship files: the primary from `ship.c`, the rest at each special's own call), menus (move, success, failure, invoked; each screen sets its pair), the report's per-character click (`report.c:155-172`), and the lander's 13 (`planets/lander.c`).
- **Speech** (the 3DO voice add-on: 2,218 clips, `.ts` timestamps a phrase): each line's subtitles paged by the timestamps, the last page to the clip's end (`trackplayer.c:427-600`); without voice, 80 ms a character (the port's pace already). With speech on, the starbase's and Syreen's scripts drop the captain's and ship's names from their lines (the recordings can't say them; `starbas.c:216…`, `syreenc.c:655`). Six races take reworded text from the voice pack (about 80 lines). No voice in the intro, ending or out-takes. The comm screen's oscilloscope draws the playing waveform.
- **Formats:** all 63 base tracks are 4-channel ProTracker MODs (UQM's bundled libmikmod, 44.1 kHz stereo, interpolated, `pansep` 64); effects are 8-bit unsigned mono WAVs at odd rates; the add-ons' music (13 tracks: battle, hyperspace, quasispace, space, five distinct orbit tracks, outfit, shipyard, starbase, credits) and voices are Ogg Vorbis. **The 3DO music pack has no talk songs, alternate songs, ditties, red alert, intro or ending music**: `docs/uqm-data.md:242`'s note that it has the commander's, the rebels' and the starbase's alternate songs is wrong (to be corrected).
- **Options** (`uqm.c`, `setupmenu.c`): music, effects and speech volumes; speech on/off; prefer the 3DO music; positional effects (off); subtitles. UQM keeps Sound and Music on/off in the save.

**Godot and decoding.** Godot decodes Ogg (`AudioStreamOggVorbis.LoadFromBuffer`) and plays PCM (`AudioStreamWav`; 8-bit data signed, so each WAV byte less 128), and a managed decoder can feed `AudioStreamGenerator`. It has no MOD player. The options: **a C# port of the subset of UQM's own libmikmod** the MODs need (LGPL-2-or-later, carried into the port's GPL with its notices; about 2,000-3,000 lines; pure managed, cross-platform, and deterministic, so it can be **checked sample for sample against UQM's libmikmod** in a recorder); SharpMik (a C# MikMod, but with no licence, so not usable); libopenmpt (native builds per platform, and its playback can't be matched to UQM's). Recommended: the libmikmod port, decoded in `Crateris.Core` so tests run headless.

**The port today.** No audio at all (no `AudioStreamPlayer` anywhere); the add-ons download but aren't read (`ContentPackage` opens one zip; `Conversation.Load` drops the voice part). But much is ready: talks record each line's clip and the song (`LineQueued.Clip`, `SongChosen`), though `TalkView` doesn't send them; the slides and credits already emit their `music` calls (golden-tested); the starbase counts refusals "for the client to sound"; device outcomes record the invoked or failure sound; the ship files mark each sound's place in comments; the battle recorder stubs UQM's sound calls, ready to become recorders. `BattleSnapshot` carries no sound events, and it goes unreliable, so events need frame stamps and repeating. Headless Godot uses a dummy audio driver: nothing may depend on audio playing.

## Scope

**In:** the three parts above, each item with its tests, wire, save and docs.

**Not in this stage:**
- **Super Melee** (question 3): UQM's `supermelee/` is about 5,100 lines of menus plus a side-against-side mode on one shared screen, a stage of its own (6 to 10 items). The main menu's entry says it comes later.
- **The visual-fidelity pass** (its own later stage): the flash overlay's exact fade on the main menu's lit entry (a plain lit frame meanwhile), the smooth zoom's scaling, the talks' crossfades, the alien's animation pacing, UQM's scalers and scanlines.
- UQM's 3DO videos (the ending is the slides), the Cyborg option, UQM's PC/3DO style choices.

## Co-op rules (proposed; the questions ask where there's a choice)

**6a.**
1. **Only the host saves and loads.** The world is the host's. A guest's game menu has Settings and Quit, with Save and Load shown and refused in words ("Only the host saves the game."), as the starbase refuses a guest's save today.
2. **A slot holds the world** at the frame the host confirms the slot's name, by the existing save rules (battles as joined, talks left with their writes, the starbase opening without its visit, the finale's step). An encounter screen's save is ordinary, the meeting not in it; the last battle's screen keeps its exception. Nothing is saved once the game is lost or won: "Unable to save game!".
3. **50 named slots** as UQM's, each with UQM's summary of the host's ship plus one line of the port's: the players in the save. The autosave (every 60 s and on quitting) is its own entry, loadable. `--save`/`--load` stay for tests; `--saves DIR` keeps headless runs out of the user folder.
4. **Loading in a session** replaces the world; the connected guests are told and rejoin it at once (their ships where the save has them; a guest the save doesn't hold joins as a first join, without the intro). With guests present the host is asked first.
5. **Quitting** asks "Really Quit?" (No lit). The host's quit saves the autosave and lets everyone go ("The host closed the game."); a guest's quit is a disconnect (the ship waits in the host's save). Both go back to the main menu. F10 asks it anywhere, for anyone.
6. **One player's menu doesn't stop the world** (row 92's rule): the game menu, the save screen and the settings hold nothing for a guest; a solo host's world is held while in the game menu (question 6).
7. **The main menu** is where every run starts and every game ends: New Game, Load Game, **Join Game** (the port's own entry), Super Melee (comes later), Setup, Quit. Every hosted game is open to guests as now. The game over, the victory's credits, a quit, the host gone or a refused join come back to it. `--host`, `--join`, `--load` and the testing options skip it, so the tests and the network test run as now.
8. **Settings are each client's own** (`user://settings.json`); nothing is sent but the name at join. The host's game rules stay in the save.

**6b.**
9. **The world doesn't pause** for a player's map: the ship gets no keys meanwhile, as with the flight menus; the map closes when the ship leaves flight (a meeting, a star, a portal). The ship's flashing place follows the live snapshot.
10. **The autopilot is the ship's, run by the host**, set by a reliable message the host checks (in flight or orbit, nothing in the way), cleared where UQM clears it, saved with the ship, and flying while the map is open (question 16).
11. **Others on the map:** the other players, wrecks, containers and battle markers, labelled as the edge markers are; choosing one sets the autopilot to its place at that moment.
12. **Spheres:** each player's known values are their own (kept by the host, saved with the player, sent only to them); tracking stays shared story (row 89). A new player starts at the tracked values (question 15).
13. **The radar** in UQM's box (where the menu box is), in hyperspace and QuasiSpace while the menu's closed, with the encounters as UQM's and the other players, wrecks and containers as blips of the edge markers' colours.

**6c.**
14. **Each player hears their own screen** (question 26): their flight's music, their own talk, battle or lander; another player's are silent.
15. **Music is chosen on the client** from what it already knows (its screen, QuasiSpace, the orbit's planet, the starbase screen, the slides' and credits' calls); only what it can't know goes on the wire: battle sound events (frame-stamped, the last few frames repeated, filtered by view), the ditty, a talk's song and each line's clips, the lander's events, `UTWIG_HAVE_ULTRON` with the victory.
16. **The scripts run without speech on the host** (`usingSpeech` off, as now), so the lines and the recordings don't change with one player's add-on; a voiced client plays each line's clip and paces its subtitles by the timestamps; the base content's text is shown (questions 27, 28).
17. **The host's pause** stops battle sounds (no frames) and pauses speech and paging; music plays on, as UQM's pause leaves it.
18. **Options are each client's** (rule 8): volumes, sound and music on/off, speech, the 3DO music preference; not in the save (UQM keeps the on/off switches in its save).

## Work, in order

Each item carries its code, wire, save, view, tests and docs, is built by a builder agent and reviewed in rounds, and gets the owner's go-ahead alone. Sizes are rough: S about a day of agent work, M two or three, L four or more. The parts' order is question 1's; the items' order within a part is fixed by what they need.

### 6a: the menus

1. **Save slots and summaries (M).** A `SaveSlots` store (50 slot files and the autosave in a folder: list, read a summary, write whole through `SaveFiles`); a summary at the head of `HostSave` (save version 20) with `PrepareSummary`'s fields from the host's ship and the save's name and players, read without loading the world; the autosave and the save on quitting to the autosave entry; `--saves DIR`. *Tests:* the summary for each place against `save.c`'s rules; empty, damaged and other-version slots listed as empty without throwing.
2. **The save/load screen (L).** Core: `DoPickGame`'s cursor (the wrap and page-jump rules, the last slot used), the refusals, the in-place naming (64 characters, from the old name, Esc cancels), "Saving . . .", "Loading . . .", "Unable to save game!" and back to the list. Presentation: `DrawGameSelection` and `DrawSavegameSummary` (the status area as the port draws it, the device grid, cargo, lander, RU, credits, place, title box) and the Save/Load title. *Tests:* a new UQM recorder (`golden/gameopt.c`, a `gameopt` step in `golden_uqm.py`: empty slots, hyperspace, QuasiSpace, orbit, starbase, the Sa-Matra, after the bomb, named and unnamed), checked as `screens.json` checks the starbase.
3. **The game menu (M).** `DoGameOptions` (Save, Load, Quit, Settings, Exit; the cursor on Save), "Really Quit?" (No lit, Left/Right, F10), from the hyperspace, system and orbit menus, the host's encounter screen and the starbase's Save/Load (now the game menu, as UQM's: row 46 changes). The host all; a guest Settings and Quit. The solo host's hold (question 6). Load waits for item 4 (meanwhile only with no guest present); Quit ends the program until item 5. *Tests:* menu keys through `PlayerSession`; headless runs saving from each entry point to `--saves DIR`; the tests that pin "comes in a later stage" changed.
4. **Loading in a session (M-L).** The host's world replaced with the server kept open; the guests told (a protocol bump) and rejoined through the join path; the views reset; a finale save's step; no intro. *Tests:* `HostSession` tests of the replacement; a `tools/test_network.py` flow: a connected guest rejoins at the saved place, a guest not in the save joins as new.
5. **The main menu and the program's flow (L).** The title (3 s or a key); the menu picture with the lit entry (a plain lit frame until the visual-fidelity pass), the version, Up/Down wrapping, the idle timeout to the title and `Credits (FALSE)`; New Game (host, intro), Load Game (item 2's screen, cancel back), Join Game (item 6), Super Melee (comes later), Setup (item 7), Quit; the game over, the victory's credits, a quit and the host gone back to the menu. The command-line options skip it. *Tests:* the menu's model (cursor, timeout, outcomes); headless runs driving it; the endgame's and the game over's tests changed to "back to the menu" (rows 50, 97, 99; readings (bt) and (by) answered by it).
6. **Join and host screens (M).** Join: the address (and port), the name, "Connecting to..."; every refusal said on that screen, back to the main menu; the "full" text from the host's `MaxPlayers`. Host: the address to share and UPnP's result. *Tests:* the screen's model; the network test's version-mismatch and full-game guests reported back at the menu with the reason. (`Main.Fail`'s open round-5 finding from endgame item 9 is in this path: fixed here.)
7. **Setup and the client's settings (M).** `ClientSettings` in `user://settings.json` (a bad file leaves the defaults and says so); the pages: display (windowed or fullscreen, F11, the window's scale), controls (rebinding the flight and battle keys), the player's name and id, the network port and UPnP, show FPS; the sound page waits for 6c (question 11). *Tests:* round trip, a bad file, the key mapping.
8. **The in-game Settings (S).** `SettingsMenu`: renaming the player's own captain and flagship through the host (as F2/F3 at the starbase do today), Sound and Music (question 12). *Tests:* through `PlayerSession`; a guest's rename on the wire.
9. **Docs (S).** `differences.md` (rows 12, 13, 46, 50, 92, 97-99, and new rows: the slots, loading in a session, quitting, the main menu, the settings), `docs/how-to-try/menus.md`, `design.md`, `README.md` and `stage-1.md`'s "Play it", the handoff.

### 6b: the star map and radar

1. **The autopilot on the host (M).** `HyperFlight`: `sis_hyper_preprocess`'s autopilot branch; `StarContact`: only the destination star entered; `IpFlight`: straight ahead through the planets; the clearing points; the ship's save field; `--start-autopilot X:Y` for testing. *Tests:* new scenarios in the `flight.c`, `hyperspace.c` and `systems.c` recorders (turning and stopping, arriving, cancelled by keys, behind at full speed, out of fuel, QuasiSpace, passing a star, flying out of a system), replayed against the port.
2. **The autopilot on the wire (S).** The set/clear message (a protocol bump) and the host's checks; from orbit, leaving orbit (refused with a lander down); AUTO-PILOT / OUT OF FUEL on the client (in the status panel's words until item 6). *Tests:* wire and world tests; a guest's autopilot in the network test.
3. **The star map's model (M).** The display-to-universe maps, zoom and origin, the cursor's steps and clamping, re-centring, the readout (the snap, `GetClusterName`, the portal's name), the fuel needed, opening and closing (the cursor's start, clearing an autopilot at the ship's own place), and the search (sort, split, match, Tab and wrap). *Tests:* a new recorder (`golden/starmap.c` including `pstarmap.c`) fed key scripts, recording the cursor, origin, zoom, autopilot and the readout's words after each key.
4. **The spheres (M).** Known and actual values on the wire (replacing `KnownFleet`) per question 15; the update when the map opens; "shrunk to 0 stops tracking"; the save; the walk's steps as data for the drawing. *Tests:* the recorder running `UpdateMap` with a key at step N or none, recording the known values at each redraw; row 89 closed.
5. **The map's drawing (L).** `oval.c` ported (`DrawOval`, `DrawFilledOval`); `DrawStarMap` through `UqmCanvas`: the ground, the fuel circle, the grid, the spheres with their labels, the stars, the portal, the autopilot's dotted line, the cursor, the flashing place; QuasiSpace's map. *Tests:* a `RECORD_DRAW` build of the map's recorder compared call by call; the ovals' pixels against UQM's rasteriser.
6. **The title, message and status boxes in hyperspace and systems (S).** `StarbaseScreens`' drawing reused: the coordinates, the AUTO-PILOT blink (its colour table, 9/120 s), the map's readout and fuel line (question 20). *Tests:* against `sis.c`'s output, as the starbase's are.
7. **The map in the game (M).** Starmap enabled in the flight and orbit menus; a map view with UQM's keys (the accelerating repeat, zoom, Enter, Esc, search, Tab); closed as the ship leaves flight; the spheres' walk on opening; the other players, wrecks, containers and markers drawn and choosable. *Tests:* menu and screen tests; a headless run setting a guest's autopilot from the map.
8. **The radar (S-M).** `SeedUniverse`'s radar: the grid, star blips, encounters (hidden ones too), portals, the centre, the border; QuasiSpace's; drawn in its box while the menu's closed; the co-op blips. *Tests:* a `RECORD_DRAW` mode of the `hyperspace.c` recorder on the existing encounter and QuasiSpace scenarios.
9. **Docs (S).** `differences.md` rows 89 (closed), 90, 92 and new rows for the map's and the autopilot's co-op rules; `design.md`, `porting-inventory.md`, `docs/how-to-try/star-map.md`, the handoff.

### 6c: audio

1. **The add-ons and the sound data (M).** The voice and music add-ons opened beside the base, their `.rmp` files overriding as UQM's do, with the 3DO music preference; `MUSICRES`, `SNDRES` (`.snd` lists) and `CONVERSATION`'s voice folder and `.ts`; a WAV reader and an Ogg length reader; `uqm-data.md:242` corrected. *Tests:* overrides resolve (`music.orbit3` the base's or the 3DO's; `music.credits` absent in the base); every `.snd` loads with its count; `.ts` parsing; the add-on tests skipped without their packages, as the content tests are.
2. **The MOD decoder (L).** A C# port of libmikmod's subset (`load_mod`, `mloader`, `munitrk`, `mplayer`'s ProTracker effects, `virtch`'s interpolated mixer) with UQM's settings. *Tests:* a new recorder (`golden/music.c`) linking UQM's libmikmod renders every one of the 63 modules and records the PCM's hashes (content-derived results are kept as hashes, content-stage decision 5), the songs' ends and lengths; every module matches; looping restarts; the ditties' lengths are known.
3. **The battle's sound events (M-L).** `ProcessSound`, `FlushSounds` and `PlaySound` in `Battle`: the 8-a-frame queue, its clearing at a death, the explosion's own sound, and every ship's call site; the ditty as an event; the ditty's wait per question 29. *Tests:* the battle recorder's sound stubs turned into recorders and the battles re-recorded; the port's per-frame sounds equal UQM's on every recorded battle.
4. **The wire (M).** Frame-stamped sound events in the battle snapshot (the last few frames repeated, filtered by view) and the ditty; the talk's song and each line's clips in `TalkView`; `UTWIG_HAVE_ULTRON` with the victory; the lander's events in `SurfaceCodec`. A protocol bump. *Tests:* codec round trips and sizes; a lost frame's events arriving with the next; the view filter.
5. **The music director (M).** Pure logic: from the client's state, the track, whether it loops, and when it restarts or carries on, with UQM's rules (from the top each time; a system's music only if none plays; orbit's by planet type; the red alert once, then silence; the talk's duck with speech; the 3 s, 2 s, 1 s and 0.5 s fades; the save screen's fade and pause). *Tests:* screen sequences in, cue lists out (tracks, volumes, times), with the slides' and credits' recorded calls fed unchanged.
6. **The Godot audio backend (M).** Music, Effects and Speech buses; the music player (the MOD decoder through `AudioStreamGenerator`, Ogg tracks natively); the effects mixer with UQM's channel model at half volume; fades; a logging backend for headless runs so `--report` and the network test can check cues. The first audible milestone: with items 1, 2 and 5, music everywhere. *Tests:* the channel allocator and fades in Core; a headless network run logging the expected cues (battle music, a ditty, the red alert, a talk's song).
7. **Menu, refusal, device, report and lander sounds (M).** Each screen's move and select pair; failure on every refusal (the starbase's counted refusals, notices, a refused landing, devices); invoked on a device used; the report's click a character; the lander's sounds. *Tests:* screen keys giving their cues in the logging backend; the lander recorder's sound stub turned into a recorder.
8. **Speech (M-L).** Each line's clip, paged by its `.ts` (the last page to the clip's end); number speech's joined clips; callbacks at a page's start (the Zoq-Fot-Pik's speakers); replay and skip on the stream; the duck; paused on the host's pause; watchers following the replier's paging. The oscilloscope per question 32. *Tests:* page times from `.ts` and clip lengths; with the voice pack, a recorder of `SpliceTrack`'s page and callback times (skipped without it).
9. **Options and docs (S).** The sound page of Setup (6a item 7) and the in-game Sound and Music; the add-on screens' "kept for when the game has sound" changed; `docs/how-to-try/audio.md`, `differences.md` rows (the rules above, the ditty), `porting-inventory.md`, the handoff.

## Progress

| Item | State | Notes |
|---|---|---|
| (none yet) | | |

## Risks

- **The MOD decoder** is the stage's largest single piece, and only a sample-exact match shows it right; MikMod's mixer has rounding and interpolation quirks to carry over exactly. If matching stalls, a decoder that plays every track can ship first and the exact match follow.
- **The ditty's wait** (question 29) changes battle timing and every battle recording's assumption that nothing waits; it needs the recorders to model the ditty's length.
- **Loading in a session** touches every client view's reset and the join path; the network test's flaky "host's flagship is where the save left it" check involves save and load too.
- **Fifty full saves** read to draw the slot list could be slow: the summary goes first in each file, read alone.
- **Changing how the program starts** (the main menu at a no-option start) changes `README.md`, the how-to-try pages and every test that pins "the program ends after the credits"; the command-line options keep the tests' and the network test's starts as they are.
- **The voice pack's reworded text** (six races) and `usingSpeech`'s missing names make voiced lines differ a little from what's shown (questions 27, 28).
- **The 3DO add-ons** were read unpacked beside the UQM source, not checked against the port's pinned packages: item 6c-1 checks them.

## Questions

Each has a recommendation; "as recommended" answers them all.

**The stage**
1. **The parts' order.** Recommended: **6a the menus first** (the game can be started, saved, loaded and joined without the command line, which playtesting needs most, and Setup gives 6c its options), then **6b** (finding stars and flying there), then **6c** (the largest).
2. **One plan, three parts** (as stage 3 was), with each item's go-ahead alone? Recommended: yes.

**6a, the menus**
3. **Super Melee:** out of this stage (recommended; the main menu's entry says it comes later), or a part of its own after?
4. **The autosave:** one entry for all games, or one per game (recommended: one per game, the newest three kept)?
5. **Loading in a session:** carry the connected guests over (recommended), or let them go to join again by hand? Ask the host first when guests are present (recommended)?
6. **The host in the game menu:** the world held for a solo host only (recommended), always for the host (guests see "PAUSED by the host"), or never?
7. **A guest's game menu:** Save and Load shown and refused (recommended), or hidden? A guest's starbase Save/Load then opens it too.
8. **Keys:** F10 "Really Quit?" everywhere as UQM's (recommended); F1 stays the about screen (UQM's F1 pauses); F11 fullscreen (recommended)?
9. **The Join entry:** the port's own entry in the menu's list, drawn in UQM's font and lit the same way (recommended), or hosting and joining as a second screen under New Game and Load Game?
10. **The host's game rules** (the clock's 45 s a day, the encounter roll, the escorts' caps, the player count, all placeholders): a host-only page at New Game, or kept out until playtesting sets them (recommended)?
11. **Setup's pages:** display, controls with rebinding, the player's name and id, the network port and UPnP, show FPS now; sound with 6c; UQM's scalers, scanlines and PC/3DO styles left out or to the visual-fidelity pass (recommended)?
12. **The in-game Settings:** renaming the captain and flagship for each player's own ship (recommended); Sound and Music hidden until 6c (recommended) or shown inert; no Cyborg?
13. **Naming a save:** UQM's in-place text entry, recorded from UQM (recommended), or a Godot line edit as the starbase's renaming uses?
14. **The no-option start** becomes the main menu, `--host`/`--join`/`--load` skipping it (recommended)?

**6b, the star map and radar**
15. **Spheres:** each player's own known values (recommended: each player's map shows what they've seen, as UQM's does), or one shared set (everyone sees a sphere move once anyone opens the map)?
16. **The autopilot with the map open:** flying the ship (recommended: a player can watch it go), or holding until the map closes (UQM's world is paused meanwhile)?
17. **Others on the map and radar:** players, wrecks, containers and battle markers on the map (recommended, as 3c said) and on the radar too, in the edge markers' colours (recommended)?
18. **The autopilot to a player:** their place when chosen (recommended, UQM's autopilot is a point), or following them (new; the full-speed facing lock would cancel it often)?
19. **Other players' autopilot lines** on your map: not shown (recommended), or shown in their colours?
20. **UQM's title and message boxes** in hyperspace and systems now (recommended: the AUTO-PILOT blink and the map's readout need them), or left to the visual-fidelity pass with the words in the status panel?
21. **The map drawn pixel for pixel** through the port's 320×240 canvas with `oval.c` ported, checked against UQM (recommended), or with Godot's shapes at the window's scale (sharper, not checkable)?
22. **An autopilot set from orbit leaves orbit** as UQM's, refused while a lander is down (recommended)?
23. **The radar's place:** UQM's, where the menu box is, the menu covering it while open (recommended)?
24. **The edge markers** kept alongside the map and radar (recommended), or retired?
25. **The status panel's "Spheres:" line** retired once the map draws them (recommended)?

**6c, audio**
26. **Each player hears only their own screen** (recommended), or also nearby battles?
27. **Speech and the scripts:** the scripts run without speech for everyone, names kept in the lines (recommended), or with speech on when the host has the voice pack (UQM's voiced lines, which drop the captain's and ship's names)?
28. **The voice pack's reworded text** (six races, about 80 lines): the base text shown for everyone (recommended), or the pack's for voiced players (a larger change: the host sends text)?
29. **The victory ditty:** the next pick waits for it as UQM's does, the host using the ditty's length from the decoder (recommended: UQM's timing, at the cost of re-recording the battles with the wait modelled), or the pick doesn't wait and the ditty plays over it?
30. **Which ditty** when several players' ships are in at the win: each player hears their own ship's, and a player with no ship in hears the killer's (recommended)?
31. **The 3DO music** preferred when its add-on is there (recommended, UQM's default), and the add-ons offered as now from the first-run and about screens?
32. **The comm screen's oscilloscope** (the waveform under the alien): this stage, with speech (recommended), or the visual-fidelity pass?
33. **Positional sound** (panning by the sound's place on the player's own screen): offered as an option, off by default as UQM's (recommended), or left out?
