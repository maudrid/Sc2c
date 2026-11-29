# Endgame plan: the Sa-Matra, the last battle and the ending

**Status:** drafted 2026-11-29 (the owner's go-ahead of 2026-11-29: "start drafting the end game plan"); not yet reviewed; questions waiting on the owner. Nothing is built before an item has its go-ahead.

Build order item: the last stage `docs/design.md` lists: "The Sa-Matra and the final battle go with the endgame, after 3c" (stage 4's decision 1 left the Sa-Matra to it). Stage 3c built everything that reaches it: the bomb ship (the host's flagship, rebuilt by the Chmmr and fitted at Earth), the Talking Pet's talk at the Sa-Matra, the Kohr-Ah's victory and its gate at the Sa-Matra, every race's script with its endgame branches recorded but not reachable. Its "Left for the endgame" section (`docs/plans/stage-3c.md`) is this plan's starting list. The endgame makes the Sa-Matra's system real, fights the last battle, and ends the game in victory with UQM's slides, credits and out-takes.

The decisions of stages 3a, 4, 4b, 3b-1, 3b-2 and 3c hold here unless a question below changes one. Terms are 3b-1's (`docs/plans/stage-3b.md`): a hyperspace encounter, a system group, meeting a group. "The bomb ship" is the host's flagship once the Chmmr have rebuilt it and the bomb is installed (`CHMMR_BOMB_STATE` 3; 3c's question 9).

## Goal

1. **The Sa-Matra's system.** Delta Crateris has the Ur-Quan's (or in the frenzy the Kohr-Ah's) sixteen guard groups on station around its fifth planet, as `gensam.c` builds them. They greet with their Sa-Matra lines, and fight. The Talking Pet used in the system compels them: they flee, and next time the system is made they're gone.
2. **The Sa-Matra itself.** Touching it starts the Ur-Quan's talk there: against an endless fleet before the Pet's compulsion, against three Ur-Quan and three Kohr-Ah ships after it. Destroying those six opens the last battle.
3. **The last battle.** The Yehat rebels' cavalry (if the civil war has them), the encounter screen with the Sa-Matra, the Talking Pet's pep talk, then the battle against the Sa-Matra as `lastbat.c` has it: its eight generators, its comets and sentinels, and its gate, which only the bomb ship can fly into once the generators are gone.
4. **The ending.** Flying the bomb ship into the gate wins: UQM's ending slides (the bomb positioned, the Sa-Matra blown up, the closing slides), the credits with the fifteen out-takes over them, then the game ends. Losing the bomb ship is the game over, as any flagship loss is.

### What the owner will be able to try when it's done

- Fly to Delta Crateris and see the guards ringing the fifth planet; meet one and hear the Ur-Quan's (or the Kohr-Ah's) greeting there; fight it, and be put back outside the ring.
- Touch the Sa-Matra without the Pet's help and meet its endless fleet.
- With the bomb ship built, use the Talking Pet in the system: the guards flee. Touch the Sa-Matra, fight the six ships left, hear the Yehat rebels arrive (with the civil war on and room in the host's fleet), and the Pet's pep talk.
- Fight the last battle: send fleet ships first if you like, destroy the eight generators, dodge the comets and sentinels, and fly the bomb ship into the gate. Friends fly in to help (question 2).
- Watch the ending on every screen: the slides, the credits and the out-takes (question 4). Or lose the bomb ship and see the game over.
- Reach every part with set-up flags: a new `--start-bomb-ship` (the host's flagship as the bomb ship, at once), `--start-orbit` at the Sa-Matra, `--start-state URQUAN_MESSED_UP=1`, `--start-battle lastbat` for the battle alone, and a new `--start-ending` for the ending's screens alone.

## What the research found

One research pass over UQM's source and the port (2026-11-29): the Sa-Matra's system and talks, the last battle, the victory and its screens, and what the port has. Paths are relative to `sc2/src/uqm/` for UQM, to the repo for the port.

### The Sa-Matra's system (`planets/generate/gensam.c`)

The system is Delta Crateris at hyperspace (6200, 5935) (`plandata.c:345`). The Sa-Matra is the fifth planet's only moon (`generatePlanets` sets one moon, `gensam.c:133-139`; `generateMoons` makes it `SA_MATRA`, `:141-162`). The port already makes and draws it (`Systems/SystemGenerator.cs:164-165`, `Systems/WorldImages.cs:39, 62`) and names it (`Content/Names.cs:144`).

**The guards** (`BuildUrquanGuard`, `gensam.c:230-323`), built by `initNpcs` whenever the system is made afresh and the Ur-Quan haven't been compelled (`:58-73`; a fresh making resets `BattleGroupRef` first, `planets/solarsys.c:1356-1365`):
- Sixteen groups under one battle group, `SAMATRA_GRPOFFS0`: twelve of `MAX_SHIPS_PER_SIDE` (14, `races.h:41`) Ur-Quan and four of 14 Kohr-Ah; in the frenzy (`KOHR_AH_FRENZY`) the races swap (`:240-249`). Every group is written whole at each making (`:262-275`), so guards destroyed on one visit are back on the next.
- Each is `ON_STATION | IGNORE_FLAGSHIP` at `STATION_RADIUS` (1600, `grpinfo.h:74`) around the fifth planet in the outer view, spread round the circle (`:279-320`). They don't chase; touching one meets it.
- Met, the Ur-Quan and the Kohr-Ah both read their group as the Sa-Matra's (`BattleGroupRef == SAMATRA_GRPOFFS0`) and say `HELLO_SAMATRA`, set `AWARE_OF_SAMATRA` and turn hostile (`comm/urquan/urquanc.c:452-464`, `comm/blackur/blackurc.c:469-478`). The port's scripts have these branches (`UrquanScript.cs:340`, `BlackUrquanScript.cs:284`) and the system's offset field already names `SAMATRA_GRPOFFS0` (`Systems/SystemGroups.cs:167`), but the system has no groups (`SystemGroups.cs:346-348`).
- After a meeting (`reinitNpcs`, `:75-131`): the group that touched the flagship re-forms (its `REFORM_GROUP` cleared) and the flagship is put 3000 units out from the fifth planet along the line it came in on (`:115-127`), outside the ring. Nothing chases (`EncounterGroup` and `EncounterRace` cleared, `:82-85`).
- Once compelled (`URQUAN_MESSED_UP`): on re-entry every group flees, ignoring the flagship (`:96-101`); at the next fresh making none are built and the saved ones are wiped ("Exorcise Ur-Quan ghosts", `:61-69`).

**Touching the Sa-Matra** (`generateOrbital`, `:164-228`). It never puts the ship in orbit. It puts the system's groups aside, then clones:
- before the compulsion, one ship as an endless fleet (`INFINITE_FLEET`): an Ur-Quan, or in the frenzy a Kohr-Ah (`:174-179`);
- after it, three Ur-Quan and three Kohr-Ah, alternating, with full crews (`URQUAN_REMNANTS`, `:180-192`).

It then sets `GLOBAL_FLAGS_AND_DATA` 1 << 7 and `URQUAN_PROTECTING_SAMATRA`, and starts the Ur-Quan's conversation (`:194-197`), whatever the fleet's race (in the frenzy the Ur-Quan talk in front of a Kohr-Ah fleet). The talk's greeting depends on `BattleGroupRef`: the Sa-Matra's while this making built guards (`HELLO_SAMATRA`, hostile); 0 on a making after the compulsion, so the Ur-Quan greet as anywhere else (their visit lines, or in the frenzy `INIT_FLEE_HUMAN` and `SUBSEQUENT_FLEE_HUMAN`, the second ending in peace, `urquanc.c:466-507`). The visit counter is reset at the frenzy (`gameev.c:390-395`). The encounter screen's Attack fights whatever the talk would have said. After the talk or its battle:
- ships left: `URQUAN_PROTECTING_SAMATRA` back to 0, the groups back, and the ship flies on (`:203-211`);
- none left: `IN_LAST_BATTLE | START_ENCOUNTER`, and the Yehat rebels' cavalry talk if the civil war is on, the Yehat live (`StartSphereTracking` answers 0 for an extinct race, `build.c:240-268`) and the fleet has room (`EscortFeasibilityStudy`, `MAX_BUILT_SHIPS` 12 less the escorts, `build.c:319-328`, `sis.h:112`) (`:212-221`).

While `URQUAN_PROTECTING_SAMATRA` is set, a battle won pays nothing (`VictoryState` 0, `encount.c:535-538`). It's a global field that only this fight sets and only the battle's end reads. The port reads it shared today, for an instant victory only (`World/GameWorld.Meetings.cs:724`).

### The Talking Pet's compulsion

Used in a system, the Pet's device sets `SHIP_TO_COMPEL` if there are groups (putting them aside), and at the Sa-Matra `READY_TO_CONFUSE_URQUAN` (`planets/devices.c:386-400`). The port does both (`Story/DeviceUses.cs:207-208`). The Pet's talk then reads (`comm/talkpet/talkpet.c:669-695`):
- without the bomb installed (`CHMMR_BOMB_STATE` not 3): "haven't got everything", with what's missing;
- already compelled: `HELLO_AFTER_COMPEL_URQUAN`;
- otherwise `I_SENSE_MY_SLAVES` and three replies, of which `compel_urquan` is the only way out (`:251-271`). It sets `URQUAN_MESSED_UP` (`:213-224`).

Every path is recorded (`tests/golden/talks-talkpet.json`'s `samatra-*` starts) and reached in play since 3c item 10. Nothing but the Pet's own talk reads `URQUAN_MESSED_UP` yet, because the guards don't exist. The bomb state it reads is shared, so whoever holds the Pet can compel the guards once the bomb ship exists.

### The last battle

UQM's main loop picks up `START_ENCOUNTER` in `IN_LAST_BATTLE` (`starcon.c:243-266`). `RaceCommunication` then puts the Sa-Matra (`SAMATRA_SHIP`) alone in the enemy's queue and starts the Talking Pet's conversation (`comm.c:1455-1467`):
- **The encounter screen** shows the Sa-Matra's big picture (`planet.samatra.large`, loaded by `load_gravity_well (NUMBER_OF_PLANET_TYPES)`, `encount.c:122-123, 333`; `cons_res.c:57-62`) and no ship icons (`:336`). Hail and Attack both hail (`:73-74`).
- **The Pet's pep talk** (`talkpet.c:656-666`): `HUMAN_PEP_TALK` (`CYBORG_PEP_TALK` with UQM's cyborg option), hostile. The battle is built whether or not the Pet is aboard (`comm.c:1366-1372`). Recorded (`talks-talkpet.json`'s `last-battle-*`).
- **The cavalry** (`comm/rebel/rebel.c:380-389`), before it: `YEHAT_CAVALRY`, then up to 8 ships by the fleet's room, half rounded up Yehat rebels and half Pkunk (`AddEscortShips`). Recorded (`talks-rebel.json`'s `cavalry-room-*`).
- **The battle** (`EncounterBattle`, `encount.c:785-786`, kept `IN_LAST_BATTLE`):
  - No planet and no asteroids (`init.c:224-235`).
  - The camera never zooms fully in (`process.c:246-247, 272-274`).
  - The computer flies nothing (`intel.c:35-36`).
  - The Sa-Matra's crew can't change (`DeltaCrew`, `status.c:339-341`; `CREW_IMMUNE`).
  - It has no captain's name (`build.c:478-479`). It's built as `SA_MATRA_ID` (`encount.c:146-148`) at the arena's centre facing 0 (`ship.c:443-451`), its captain's window stamped into the status area (`ship.c:171-184`).
  - The player picks ships as in any battle: the escorts, the flagship last.
  - Retreat follows `RunAwayAllowed`, allowed in the last battle once the starbase is available, but never for the bomb's carrier (`battle.c:64-70`). The flagship sets `BOMB_CARRIER` as it comes in with the bomb installed (`ships/sis_ship/sis_ship.c:960-961`).
- **The Sa-Matra** (`ships/lastbat/lastbat.c`; its numbers are in `data/ships.json` already, every `#define` included):
  - It can't move (`MAX_THRUST` 0) and has 1 crew.
  - On its first frame it places eight generators (15 hits each) at fixed offsets round the centre, the turret (its furnace animation) and the gate (`samatra_preprocess`, `:760-911`).
  - While any generator lives it launches yellow comets (up to 3, 2 damage, homing; `spawn_comet`, `:230-299`) and green sentinels (up to 4, 1 damage, chasing and knocking a ship back; `:466-696`) (`samatra_postprocess`, `:705-758`).
  - The gate soaks hits while generators live (`:340-359`). Once all eight are gone it turns black and solid (`gate_preprocess`, `:363-397`). Only a player ship touching it while `BOMB_CARRIER` is set ends the battle (`gate_collision`, `:317-338`).
  - Its intelligence is the ordinary one (`:698-703`), but `computer_intelligence` gives it no input there.
- **After it:** `UninitEncounter` does nothing in the last battle: no tally, no salvage, no battle-won screen (`encount.c:484-488`). If the flagship lived, the activity becomes `WON_LAST_BATTLE` (`comm.c:1460-1465`). If it died, the crew is ~0 and it's the game over as any flagship loss. With UQM's cyborg option the battle is skipped (`comm.c:1414-1420`); the port has no such option.

The port has the engine for every piece around it: battles with fleets of several ships (stage 4b's `EnemyFleet`, of any ships in order, `World/WorldBattle.cs:161-182`), the host's pick with the flagship last, per-ship retreat with only the flagship carrying the bomb barred (`World/GameWorld.Battles.cs:519-532`, `differences.md` row 52), the AI's "nothing in the last battle" (`Combat/Battle.Cyborg.cs:72-83`), the Sa-Matra's exception in `PostProcessStatus` (`Combat/Battle.Ship.cs:338-341`). It has no `lastbat` ship: `WorldBattle.NotFought` lists it (`World/WorldBattle.cs:52-57`), and the battle recorder leaves it out (`tools/extract/golden_uqm.py:2070-2072`).

### The victory and what follows

`starcon.c:290-301` leaves the game loop on `WON_LAST_BATTLE`. `RestartMenu` then runs, on `WON_LAST_BATTLE`, `Victory ()` and `Credits (TRUE)`, frees the game and returns to UQM's main menu (`restart.c:262-289`). Nothing is saved: the last save is whatever the player made before.

- **The slides** (`Victory`, `fmv.c:122-131`): `ShowPresentation (FINALPRES_STRTAB)`, the content's `slides.ending` (`istrtab.h:46`, `uqm.rmp:936`). It's a script of opcodes that `ShowSlidePresentation` steps through (`intro.c:727-772`; the opcodes `:349-717`). The ending's script (`cutscene/ending/ending.txt`) calls three sequences: positioning the bomb (`victory1.txt`), blowing it up (`victory2.txt`) and the closing slides with their text (`final.txt`). They use `DIMS`, `FONT`, `ANI`, `MUSIC`, `WAIT`, `SYNC`, `RESYNC`, `DSYNC`, `TC`, `TBC`, `TFC`, `TVA`, `TE`, `TFI`, `TFO`, `SAVEBG`, `RESTBG`, `DRAW`, `BATCH`, `UNBATCH`, `FTC`, `FTB`, `FTW`, `CLS` and `CALL`, but no `MOVIE`. `DRAW SIS` draws the player's own flagship from its drive, jet and module slots on the flagship skeleton (`Present_GenerateSIS`, `intro.c:178-268`, used at `:560-620`). The bomb ship is drawn with what it carries.
  - Esc ends the presentation at any point (`:293-295`). Enter, the special key or right skips a wait marked skippable (`:318-325`).
  - The timings are the script's own, written against the music (`final.txt`'s warning), so they play right without it.
  - With UQM's 3DO video add-on the ending is a video instead (`ShowPresentation`, `:851-875`); the port doesn't download that add-on, so it's always the slides.
  - The intro is the same player on `slides.intro` (`fmv.c:114-118`), shown at a new game (`restart.c:390-393`). It uses a subset of the ending's opcodes.
- **The credits** (`credits.c:768-838`): `credits.txt` (`uqm.rmp:133-137`: a background, three fonts, lines of "size, columns, text") scrolls up at 9 pixel lines a second, drawn at up to 36 frames a second (`:34-40`); up and down change the rate (`:695-760`).
  - With out-takes (`OutTakes`, `:640-679`), the communication screen sits at the screen's top over the scrolling credits, and fifteen talks run one after another with subtitles forced on and no voices: the Zoq-Fot-Pik, the Talking Pet, the Orz, the Utwig, the Thraddash, the Supox, the Syreen, the Shofixti, the Pkunk, the Yehat, the Druuge, the Ur-Quan, the VUX, the Kohr-Ah, the Arilou. Each script's `Intro` says `OUT_TAKES` and ends in peace when the activity is `WON_LAST_BATTLE` (for example `urquanc.c:412-417`, `blackurc.c:446-452`, `talkpet.c:648-653`, `utwigc.c:744`). That activity also hides the flagship's frame and the summary key on the communication screen (`comm.c:383, 985, 1061, 1234`).
  - Then the credits' music (`music.credits`, `imusicre.h:6`) plays, the credits can't be cancelled until they've run through, and then Enter or Esc ends them (`:695-760`).
  - Every script's `won-last-battle` start is recorded (the `talks-*.json`), and the port's scripts read `TalkActivity.WonLastBattle` (`Comm/TalkEvent.cs:31-39`), which nothing in the world sets yet.
  - UQM also runs the credits without out-takes when its main menu sits idle (`restart.c:381-384`); the port has no main menu.

### The defeats

All four of UQM's defeats are built: the flagship lost, its surrender, the Kohr-Ah's genocide and the Utwig bomb (`GameLoss`, `World/GameWorld.Battles.cs:894-910`; `game/scripts/GameOverView.cs`; `differences.md` row 50). The bomb ship lost in the last battle is the first of them, unchanged. When the game over's words are up, Enter or Esc ends the program (`game/scripts/Main.cs:1205-1210`), the host's save left as it was. The port has no main menu to return to: a game starts from the command line.

### The clock

UQM's clock stops in talks and battles, so nothing on the calendar happens during the Sa-Matra's talk, the remnants' fight or the last battle. The genocide waits 7 days at a time only while the player is in the Sa-Matra's system in interplanetary flight before the frenzy (`gameev.c:76-81`). The port's clock runs everywhere (row 1). 3c item 4 built that gate for any player in the system (`Story/StoryState.cs:833-834`). After the frenzy, though, a genocide step could still kill the last race and end the game in the middle of the last battle, which UQM's stopped clock never allows.

### What else the port has and lacks

- **Saving:** the host's game saves every 60 seconds and on quitting (`game/scripts/Main.cs:830-837, 1081-1086`). Battles and talks aren't saved: a player in one is saved where it started (stage 4, decision 14). Nothing is saved once the game is lost.
- **World talks:** a world whose touch starts a talk is a `TalkWorld` (`World/GameWorld.WorldTalks.cs:28-68`). Its fleet is one race's, and its talk is its race's own or a named conversation. The Sa-Matra is left out (`:173`).
- **Missing:** the port has no presentation player, no credits screen and no Sa-Matra battle ship.

## Scope

**In the endgame:**
- **The Sa-Matra's system** (`gensam.c` whole): the guards, their talks, their re-forming and the push back, their flight once compelled and their absence after; the Pet's compulsion reaching them.
- **The Sa-Matra's touch:** the Ur-Quan's talk against the endless fleet or the six remnants, and the start of the last battle (question 1 says whose).
- **The last battle:** the cavalry, the last battle's encounter screen, the pep talk, `lastbat.c` ported and recorded, the last battle's rules (arena, camera, AI, no salvage, retreat, the gate) and joining it (questions 2 and 3).
- **The victory:** the game's end for everyone (question 4), the ending's slides (UQM's presentation player), the credits with the out-takes.
- **The intro**, if the owner wants it (question 5): the same player at a new game.
- **Set-up flags:** `--start-bomb-ship` (the Chmmr's rebuild and the bomb installed on the host's flagship at once), `--start-battle lastbat`, `--start-ending`.
- **Rows closed or changed** in `differences.md`: 27 (the Sa-Matra's touch, its last world) and 72 (the Sa-Matra's groups), both temporary until now; 36 (`URQUAN_PROTECTING_SAMATRA` made the meeting's own); 52 (the gate, only the bomb ship); 88 (the genocide held through the last battle); 2 (the finale's story talks, question 3); 50 (the bomb ship lost in the last battle is the flagship's loss). New rows for approaching the Sa-Matra, the last battle and the ending with several players.

**Not in the endgame:**
- **Audio** (the audio stage): the ending's three tunes (`victory1.mod`, `victory2.mod`, `victoryf.mod`), the credits' music, the Sa-Matra's sounds (`ship.samatra.sounds`), the red-alert sting before the encounter screen, the rebels' alternate song (`REBEL_MUSIC`). The slides keep their script's timings without the music.
- **Visual fidelity** (that pass): the out-takes' window crossfade (`CIM_CROSSFADE_WINDOW`; the talks' crossfades are sent but cut since 3c item 2), the smooth zoom's trilinear scaling in the last battle (the handoff's "Left for later"), the alien window's animation pacing. The slides' fades, the credits' scroll, the Sa-Matra's sprites and the gate's black fill are the endgame's, since without them nothing is shown.
- **The star map, the radar and the game menu:** their own stages. Delta Crateris is found by its coordinates, as now.
- **The 3DO video ending:** the port doesn't download that add-on.
- **A main menu** to return to after the end: the port has none, and the end leaves the program as the game over does.

## Co-op rules

Decided already:
- **A talk is the answerer's ship's** (2026-11-12). Ships a talk gives go to the host's fleet, whoever answers (2026-11-15).
- **The bomb ship is the host's flagship** (3c question 9), and only it can be the bomb's carrier (row 52). The host's flagship lost is the game over for everyone (row 50, stage 4 decision 12).
- **Any player can join a battle** by flying into its marker, and leave only by retreat, disconnecting or death (stage 4, decision 6). Several players fight one enemy at a time (`design.md`).
- **Retreat is per ship** (row 52): only the flagship carrying the bomb can't. A disconnect is a retreat (row 4).
- **A story pause freezes every battle** (stage 4, decision 11). Only battle salvage is split, and the last battle pays none.
- **Devices are held by ships** (3c question 5): whoever holds the Pet uses it, and its talk reads the shared story.
- **The location gate** waits while any player is in the system (3c question 1); the genocide's at the Sa-Matra is built.

New in this plan (each with its question below, written as recommended):
- **Only the host's ship approaches the Sa-Matra** (question 1).
- **The last battle is joined by its marker, as any battle** (question 2).
- **The cavalry and the pep talk are everyone's story talk** (question 3).
- **The ending is everyone's, and the game ends after it with nothing saved** (question 4).

Read so for building (small things with a default; the owner can change any):
- **The guards are the system's groups**, shared by everyone there as every group is (`differences.md` row 86), made when the system is made (with the frenzy's races as they are then) and kept while any player is there. A guard is met by one player at a time. Only the player whose meeting it was is put 3000 units out. `URQUAN_MESSED_UP` turns every guard to flee at once, for everyone in the system. None are made once the system is next made.
- **The orbit talk's battle group**, which decides its greeting, is the Sa-Matra's while the system's present making built guards, and 0 otherwise, as UQM's `BattleGroupRef` is.
- **`URQUAN_PROTECTING_SAMATRA` becomes the Sa-Matra meeting's own** (row 36's kind), so another player's battle elsewhere, meanwhile, still pays its salvage. Only the fight at the Sa-Matra pays nothing, as UQM's does.
- **The cavalry's ships** join the host's fleet, by its room, as every talk's ships do. The Yehat's sphere tracked and their extinction read from the shared fleets.
- **The pep talk plays whoever holds the Pet**, as UQM's builds it whether or not the Pet is aboard.
- **The gate takes only the host's flagship flown as itself** while it carries the bomb (not a fleet ship of the host's, not a guest). For any other ship the black gate is solid, as for UQM's ship without `BOMB_CARRIER`.
- **The last battle's arena** is stage 4's (UQM's times the setting). The Sa-Matra sits at its centre, the generators at UQM's offsets from it. The recordings run at a setting of 1.
- **The genocide waits while the last battle goes on** (from the remnants destroyed to the battle's end), queued again a day on, so the calendar can't end the game in the middle of it, as UQM's stopped clock never could (row 88).
- **The ending's flagship drawing** is the host's flagship's slots, sent with the victory.
- **Each player's ending is their own**, played by their client from the content (the out-takes' scripts are in `Crateris.Core`, which every client has). Esc ends the slides on that screen only, and the credits follow UQM's keys.
- **Late guests** are refused once the victory has begun, as after a game over.

## Work, in order

Each item is ported, recorded from UQM where UQM has the code, and reviewed as 3c's were. Each carries its own wire, view, save and doc pieces. The protocol (43) and the save version (18) go up where an item changes them.

1. **The Sa-Matra's guards.**
   - `gensam.c`'s `initNpcs` and `reinitNpcs` in `SystemGroups`:
     - the sixteen groups by the frenzy, on station, ignoring players, each met with its race's Sa-Matra talk (the battle group `SAMATRA_GRPOFFS0`, already the system's offset field);
     - after a meeting, the group re-formed and its player put out from the fifth planet;
     - once compelled, the guards fleeing and none made on the next making;
     - the Yehat's rebellion check left out there, as UQM's own `reinitNpcs` has none (row 72).
   - The Pet's use in the system putting the guards aside and bringing them back fleeing.
   - The guards saved and loaded as the special systems' own groups are.
   - Recorded: the groups' recorder (`system-groups.json`) extended with `gensam.c`, its making by the frenzy and the compulsion, and its re-entry after a meeting and after the compulsion.
   - Tests: a new `SaMatraTests` (topic `world`); `SystemGroupTests`.
2. **The Sa-Matra's touch.**
   - The Sa-Matra a `TalkWorld`: the Ur-Quan's conversation at bit 7, the ship never put in orbit, the system's groups put aside.
   - Its fleet: the endless one (the Ur-Quan's, or the Kohr-Ah's in the frenzy, under the Ur-Quan's talk) or the six remnants of two races. `TalkWorld` widened for a fleet of two races and a fleet whose race isn't the talk's.
   - The talk's battle group as read above. `URQUAN_PROTECTING_SAMATRA` the meeting's own, its fight paying nothing.
   - With ships left the ship flies on. With none left and the host's bomb ship the answerer, the last battle's start, which item 4 picks up; until then the ship flies on, told so.
   - Who may touch it (question 1).
   - `--start-bomb-ship`.
   - Recorded: a new `samatra-world.json`, `gensam.c`'s `generateOrbital` by state (compelled or not, the frenzy, survivors or none, the civil war, the Yehat alive, the fleet's room), as `chmmr-world.json` records `genchmmr.c`'s.
   - Tests: `SaMatraTests`, `WorldTalkTests`.
3. **The Sa-Matra in battle.**
   - `lastbat.c` ported as a ship: its first frame's generators, turret and gate; the comets and sentinels; the generators' deaths; the gate soaking hits, then black and solid; the gate ending the battle for the bomb's carrier.
   - The last battle's rules in the engine:
     - no planet or asteroids;
     - the camera's zoom limit;
     - no input from the computer;
     - the Sa-Matra's crew unchanged by every race ship's crew weapons (`DeltaCrew`, `CREW_IMMUNE`);
     - no captain's name, and its captain's window stamped into the status area.
   - The Sa-Matra's graphics loaded with the other ships' (its three sprite sheets and its captain), and its elements sent and drawn, the gate's black fill among them.
   - `lastbat` taken off `NotFought`; `--start-battle lastbat` fights it headless, with the host's flagship as the bomb's carrier or not.
   - Recorded: a new `battle-samatra.json`, UQM's battle program with `lastbat.c` linked, `IN_LAST_BATTLE` set and `BOMB_CARRIER` as each case needs. Frame by frame: the flagship destroying the generators, a fleet ship against it, the gate reached with and without the bomb, a ship hit by comets and knocked by sentinels.
   - Tests: a new `SaMatraBattleTests` (topic `combat`), `BattleDrawTests`.
4. **The last battle in the world.**
   - The sequence after the remnants: the cavalry's talk (if its three tests pass); the encounter screen with the Sa-Matra's picture, no ships and Hail only; the Pet's pep talk; the battle at the Sa-Matra's place.
   - The host picking ships, the flagship last. No salvage, no tally, no battle-won screen.
   - Joining (question 2) and the story talks (question 3).
   - The genocide held through it.
   - The bomb ship lost: the game over as now.
   - The gate reached: the victory, which item 5 carries to everyone; until then the host's log and a notice.
   - Recorded: `encounter-screens.json` extended with the last battle's screen. The talks are recorded already.
   - Tests: a new `LastBattleTests` (topic `world`); `MeetingWireTests` and `BattleWireTests` (the protocol); `KohrAhTests` (the held genocide).
5. **The victory.**
   - `WON_LAST_BATTLE` as the game's end for everyone (question 4): the world stops; every player, wherever they are, is sent the victory and the host's flagship's slots; nothing is saved from then on; late guests are refused.
   - Each client goes to the ending's screens (items 6 and 7; until they're built, the victory's words on the game over's screen).
   - The host's game ends when its player has finished, and the guests are let go, their own ending playing on.
   - `--start-ending`.
   - Tests: a new `VictoryTests` (topic `net`); `tools/test_network.py` gains a victory check with a guest.
6. **The ending's slides.**
   - UQM's presentation player (`intro.c`'s `ShowSlidePresentation` and `DoPresentation`) in `Crateris.Presentation`, with a Godot view. Every opcode the ending and the intro use: the script's string table, its animation frames, the slides' font, the text colours, placement and traced effect, the fades, the saved background, `CALL`, and `DRAW SIS` from the host's flagship's slots on the skeleton. `MUSIC` is noted and left for the audio stage. Esc and the skip keys work as UQM's.
   - The intro at a new game (question 5).
   - Recorded: a new `presentation.json`, `intro.c` run with the drawing stubbed: each opcode's drawing calls and fades with their times, for `slides.ending` (with a flagship of each kind of slot) and `slides.intro`.
   - Tests: a new `PresentationTests` (topic `drawing`).
7. **The credits and the out-takes.**
   - `credits.c` in `Crateris.Presentation`, with a Godot view: `credits.txt`'s lines in their fonts and columns, the background, the scroll and its keys, the end's keys.
   - The fifteen out-takes over it in UQM's order: each race's script run on the client with `TalkActivity.WonLastBattle`, subtitles on, the communication window at the top without the flagship's frame or the summary key.
   - Then the program ends.
   - Recorded: a new `credits.json`, `credits.c`'s layout of `credits.txt` (each line's place, font and columns) and the scroll over time. The out-takes are the talks' recordings.
   - Tests: a new `CreditsTests` (topic `drawing`); `TalkTests` (the out-takes replayed).
8. **Docs.**
   - `docs/how-to-try/endgame.md`.
   - `design.md`: the build order's endgame built; a co-op row for the endgame; the story pauses' row with the finale's talks.
   - `porting-inventory.md`: the endgame, the cutscenes and intro, the special systems, the main loop, the ship stats and the battle start rows.
   - `differences.md`: the rows the Scope lists.
   - `uqm-data.md`: the new recordings.
   - `Options.cs`'s usage for the new flags.
   - What the endgame leaves gathered for the later stages, as 3c's "Left for the endgame" was.

No new extraction into `data/` is expected:
- the Sa-Matra's numbers are in `data/ships.json` already (its 35 `#define`s);
- `gensam.c`'s counts and places and `lastbat.c`'s generator offsets are code, checked by the recordings;
- the slides, the credits and their fonts are content read at run time.

## Progress

| Item | State | Notes |
| --- | --- | --- |
| 1. The Sa-Matra's guards | Not started | |
| 2. The Sa-Matra's touch | Not started | |
| 3. The Sa-Matra in battle | Not started | |
| 4. The last battle in the world | Not started | |
| 5. The victory | Not started | |
| 6. The ending's slides | Not started | |
| 7. The credits and the out-takes | Not started | |
| 8. Docs | Not started | |

## Risks

- **The Sa-Matra with several cameras.** UQM's last battle has one camera that never zooms fully in, the Sa-Matra fixed at the centre and a gate one ship can enter. Several players, each with a camera, in an arena 1.5 times UQM's, may see the Sa-Matra off their screen or fight across the seam with comets homing on the nearest. The recordings run at UQM's size; the bigger arena needs its own tests.
- **Shared fields that read as one player's.** `URQUAN_PROTECTING_SAMATRA` is UQM's one battle's, and is made the meeting's own here. Each item looks for more (`READY_TO_CONFUSE_URQUAN` and `SHIP_TO_COMPEL` are one Pet's, so they stay shared).
- **The clock through the finale.** The genocide is held through the last battle. But the Sa-Matra's talk and the remnants' fight run on the clock as every talk does (3c question 2), so a genocide step can land while they go on.
- **A new kind of screen.** The presentation player and the credits are new drawing: the slides' font and traced text, the animation frames, the fades and their timing, a flagship drawn from slots. They're checked call by call against `intro.c` and `credits.c` run headless, as the encounter screens were, but how they look needs the owner's eye windowed.
- **The out-takes on the client.** Talks have always run on the host. Running fifteen scripts on each client is new, though their paths are recorded and each says one line.
- **Size.** Eight items, items 3 and 6 each a new engine piece. 3c's items took two to five review rounds each.

## Questions

Each question has a recommendation (first). Small points have a "Read so for building" default in the Co-op rules instead.

1. **Who may approach the Sa-Matra?** UQM's one ship touches the Sa-Matra and meets the endless fleet, or (once the Pet has compelled the guards) six ships, then the last battle at once. Only the bomb ship can win that battle, and in UQM the one ship is the bomb ship by then.
   - **Only the host's ship (recommended).** Touching the Sa-Matra starts its talk for the host alone. A guest's ship stays out of orbit, touching it, as at a world whose talk doesn't start (row 27), told that only the flagship can approach it. Others join the host's battles there by their marker. Why: the sequence's end is the last battle, which only the host's bomb ship can win. It keeps a guest from fighting the six remnants for nothing (they're cloned afresh at every touch), or starting the cavalry and the pep talk without the host. Guests still meet the guards and hear their Sa-Matra lines.
   - Anyone, as any world's talk is the answerer's. The last battle follows only when the answerer is the host's bomb ship. A guest who destroys the six is put back out, and the six are there whole at the next touch. More like UQM for the guests, but a guest can spend the six before the host arrives, and the host then fights six more.
   - Anyone, and whoever destroys the six starts the last battle, waiting for the bomb ship to fly in. A battle nobody but the host can end, possibly far from the host.
2. **Who fights the last battle?** Battles are joined by flying into their marker (stage 4, decision 6). The porting inventory's early note says "final battle with the whole group". The last battle always ends the game: won, or the bomb ship lost.
   - **As any battle: whoever flies into its marker (recommended).** Players near the Sa-Matra, those in the remnants' fight among them, fly in. They destroy generators, comets and sentinels, and can retreat; only the bomb ship enters the gate. Why: it's the joining every battle has, nothing new to build. The pep talk's story pause (question 3) tells everyone it's begun and where.
   - Everyone present brought in as it starts, each ship not wrecked warping in wherever it is. The whole group gets the finale, and since the game ends either way, nobody needs putting back. But every place a ship can be needs a rule: a lander down, docked, in a talk or battle of its own, on the hypnotised journey. Ships would jump across the map, unlike anything in UQM.
3. **What do the others see of the finale's start?** The Ur-Quan's talk at the Sa-Matra is an ordinary talk, the host's under the Ur-Quan's lock, as every Ur-Quan talk is (`TalkRules`). After it come the cavalry's one line and the Pet's pep talk.
   - **The cavalry and the pep talk as one story talk for everyone (recommended):** a story pause, everyone watching, the host replying (neither has replies). Why: everyone learns the last battle is starting, and where. The pause is short. Battles elsewhere freeze for it as for any story talk (stage 4, decision 11).
   - All the host's own, as ordinary talks, the others told by a notice.
4. **The victory with several players.** UQM shows its one player the slides, the credits and the out-takes, then returns to its main menu with nothing saved.
   - **Everyone connected sees the whole ending on their own screen, then the game ends with nothing saved (recommended).** Whatever each is doing (flying, landed, in a talk or battle elsewhere, on the hypnotised journey), the world stops. Each client plays the slides, the credits and the out-takes from its own content, and can end its own slides with Esc. The host's game ends when the host's player has finished (or ended it), and the guests are let go, their screens playing on to their own end, as the game over's screen stays after the host has gone. Nothing is saved after the victory. The host's save is the last one before it (the autosave, every minute), so loading it puts the group back before the last battle. Why: UQM's ending is the whole group's game ending, and the game over already ends this way.
   - Only the host sees the ending. The guests are told the game is won and let go.
   - The game goes on after the ending, the world kept as it is (the Sa-Matra gone). UQM has no game after the victory, and every talk would have to say something.
5. **The intro.** UQM shows its intro slides at a new game (`restart.c:390-393`). The port shows none. The ending's presentation player plays them too, with nothing more than a subset of its opcodes.
   - **Yes, in item 6: at a new game (not a loaded one) on the host's screen, Esc ending it (recommended).** Guests join a game already going and don't see it. Why: it costs a few lines once the player exists, and the porting inventory's cutscenes row asks for it ("intro on host start").
   - Not now. The intro waits for a later stage (the game menu or the visual-fidelity pass).
