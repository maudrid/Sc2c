# Endgame plan: the Sa-Matra, the last battle and the ending

**Status:** drafted 2026-11-29 (the owner's go-ahead of 2026-11-29: "start drafting the end game plan"); reviewed in five rounds (2026-11-29), each round's findings fixed (round 5's two nits not reviewed again, the rounds having reached five, `CLAUDE.md`). Every question answered by the owner on 2026-11-29: 2, 3, 4 and 7 as recommended; 1 by a rule of the owner's own (the bomb ship must be there); 5 yes, with the intro on a player's first join (confirmed); 6 the hold, its extent the whole finale (from the six's destruction to the last battle's end), confirmed by the owner, only the genocide held and the clock ticking on for everyone (the owner, 2026-11-29: players travelling to the finale see time pass; only the genocide waits). The answers written in are reviewed in three rounds, each's findings fixed; round 3 found no error, its four nits fixed and not reviewed again. Nothing is built before an item has its go-ahead.

Build order item: the last stage `docs/design.md` lists: "The Sa-Matra and the final battle go with the endgame, after 3c" (stage 4's decision 1 left the Sa-Matra to it). Stage 3c built everything that reaches it: the bomb ship (the host's flagship, rebuilt by the Chmmr and fitted at Earth), the Talking Pet's talk at the Sa-Matra, the Kohr-Ah's victory and its gate at the Sa-Matra, every race's script with its endgame branches recorded but not reachable. Its "Left for the endgame" section (`docs/plans/stage-3c.md`) is this plan's starting list. The endgame makes the Sa-Matra's system real, fights the last battle, and ends the game in victory with UQM's slides, credits and out-takes.

The decisions of stages 3a, 4, 4b, 3b-1, 3b-2 and 3c hold here unless a question below changes one. Terms are 3b-1's (`docs/plans/stage-3b.md`): a hyperspace encounter, a system group, meeting a group. "The bomb ship" is the host's flagship once the Chmmr have rebuilt it and the bomb is installed (`CHMMR_BOMB_STATE` 3; 3c's question 9).

## Goal

1. **The Sa-Matra's system.** Delta Crateris has the Ur-Quan's (or in the frenzy the Kohr-Ah's) sixteen guard groups on station around its fifth planet, as `gensam.c` builds them. They greet with their Sa-Matra lines, and fight. The Talking Pet used in the system compels them while the host's bomb ship is in the system (question 1): they flee, and next time the system is made they're gone.
2. **The Sa-Matra itself.** Touching it starts the Ur-Quan's talk there, any player's ship at any time (question 1). Before the Pet's compulsion every touch meets an endless fleet. After it, the bomb ship's touch meets three Ur-Quan and three Kohr-Ah ships, and destroying those six opens the last battle; any other ship's touch still meets the endless fleet.
3. **The last battle.** The Yehat rebels' cavalry (if the civil war has them), the encounter screen with the Sa-Matra, the Talking Pet's pep talk, then the battle against the Sa-Matra as `lastbat.c` has it: its eight generators, its comets and sentinels, and its gate, which only the bomb ship can fly into once the generators are gone.
4. **The ending.** Flying the bomb ship into the gate wins: UQM's ending slides (the bomb positioned, the Sa-Matra blown up, the closing slides), the credits with the fifteen out-takes over them, then the game ends. Losing the bomb ship is the game over, as any flagship loss is.

### What the owner will be able to try when it's done

- Fly to Delta Crateris and see the guards ringing the fifth planet; meet one and hear the Ur-Quan's (or the Kohr-Ah's) greeting there; fight it, and be put back outside the ring, the guard back on station at once.
- Touch the Sa-Matra without the Pet's help and meet its endless fleet (in a guest's ship, retreat; the bomb ship can't, and dies there, as UQM's).
- Use the Talking Pet in the system with the bomb ship elsewhere: "You still need a weapon of sufficient destructive force...", nothing compelled. With the bomb ship in the system, use it again: the guards flee. A guest touching the Sa-Matra after that still meets the endless fleet. Touch the Sa-Matra in the bomb ship, fight the six ships left (friends fly in to help), hear the Yehat rebels arrive (with the civil war on and room in the host's fleet), and the Pet's pep talk. In the frenzy, on a making of the system after the compulsion, the Ur-Quan's greeting there always ends in peace if hailed (`INIT_FLEE_HUMAN`, or `SUBSEQUENT_FLEE_HUMAN` once an Ur-Quan talk has been hailed in the frenzy): pick Attack on the encounter screen to fight the six.
- Fight the last battle: send fleet ships first if you like, destroy the eight generators, dodge the comets and sentinels, and fly the bomb ship into the gate. Friends fly in to help (question 2).
- Watch the ending on every screen: the slides, the credits and the out-takes (question 4). Esc ends the slide sequence playing (the ending has three, so up to three presses). Or lose the bomb ship and see the game over.
- Start a new game and see the intro on the host's screen; have a friend join for the first time and see it on their screen alone, their ship appearing when it ends; a rejoin shows none (question 5).
- Quit mid-finale and load the save (question 7): back at the cavalry's talk or at the Sa-Matra's encounter screen, whichever step it was made at, with no ships doubled.
- Reach every part with set-up flags: a new `--start-bomb-ship` (the host's flagship as the bomb ship, at once), `--start-orbit` at the Sa-Matra, `--start-state URQUAN_MESSED_UP=1`, `--start-battle lastbat` for the battle alone, and a new `--start-ending` for the ending's screens alone.

## What the research found

One research pass over UQM's source and the port (2026-11-29): the Sa-Matra's system and talks, the last battle, the victory and its screens, and what the port has. Paths are relative to `sc2/src/uqm/` for UQM, to the repo for the port.

### The Sa-Matra's system (`planets/generate/gensam.c`)

The system is Delta Crateris at hyperspace (6200, 5935) (`plandata.c:345`). The Sa-Matra is the fifth planet's only moon (`generatePlanets` sets one moon, `gensam.c:133-139`; `generateMoons` makes it `SA_MATRA`, `:141-162`). The port already makes and draws it (`Systems/SystemGenerator.cs:164-165`, `Systems/WorldImages.cs:39, 62`) and names it (`Content/Names.cs:144`).

**The guards** (`BuildUrquanGuard`, `gensam.c:230-323`), built by `initNpcs` whenever the system is made afresh and the Ur-Quan haven't been compelled (`:58-73`; a fresh making resets `BattleGroupRef` first, `planets/solarsys.c:1356-1365`):
- Sixteen groups under one battle group, `SAMATRA_GRPOFFS0`: twelve of `MAX_SHIPS_PER_SIDE` (14, `races.h:41`) Ur-Quan and four of 14 Kohr-Ah; in the frenzy (`KOHR_AH_FRENZY`) the races swap (`:240-249`). Every group is written whole at each making (`:262-275`), so guards destroyed on one visit are back on the next.
- Each is `ON_STATION | IGNORE_FLAGSHIP` at `STATION_RADIUS` (1600, `grpinfo.h:74`) around the fifth planet in the outer view, spread round the circle (`:279-320`). They don't chase; touching one meets it.
- Met, the Ur-Quan and the Kohr-Ah both read their group as the Sa-Matra's (`BattleGroupRef == SAMATRA_GRPOFFS0`) and say `HELLO_SAMATRA`, set `AWARE_OF_SAMATRA` and turn hostile (`comm/urquan/urquanc.c:452-464`, `comm/blackur/blackurc.c:469-478`). The port's scripts have these branches (`UrquanScript.cs:340`, `BlackUrquanScript.cs:284`) and the system's offset field already names `SAMATRA_GRPOFFS0` (`Systems/SystemGroups.cs:167`), but the system has no groups (`SystemGroups.cs:346-348`).
- After a meeting (`reinitNpcs`, `:75-131`): touching a group sets its `REFORM_GROUP` with a 100-frame counter (`ipdisp.c:538-541`), which anywhere else leaves it flashing and untouchable while it re-forms (`ipdisp.c:466-479`). The Sa-Matra's `reinitNpcs` clears that flag and zeroes the counter (`:102-110`), cancelling the re-form: the guard is solid on station at once. Instead the flagship is put 3000 units out from the fifth planet along the line it came in on (`:115-127`), outside the ring, which keeps it clear. Nothing chases (`EncounterGroup` and `EncounterRace` cleared, `:82-85`).
- Once compelled (`URQUAN_MESSED_UP`): on re-entry every group flees, ignoring the flagship (`:96-101`); at the next fresh making none are built and the saved ones are wiped ("Exorcise Ur-Quan ghosts", `:61-69`).

**Touching the Sa-Matra** (`generateOrbital`, `:164-228`). It never puts the ship in orbit. It puts the system's groups aside, then clones:
- before the compulsion, one ship as an endless fleet (`INFINITE_FLEET`): an Ur-Quan, or in the frenzy a Kohr-Ah (`:174-179`);
- after it, three Ur-Quan and three Kohr-Ah, alternating, with full crews (`URQUAN_REMNANTS`, `:180-192`).

It then sets `GLOBAL_FLAGS_AND_DATA` 1 << 7 and `URQUAN_PROTECTING_SAMATRA`, and starts the Ur-Quan's conversation (`:194-197`), whatever the fleet's race (in the frenzy the Ur-Quan talk in front of a Kohr-Ah fleet). The talk's greeting depends on `BattleGroupRef`: the Sa-Matra's while this making built guards (`HELLO_SAMATRA`, hostile); 0 on a making after the compulsion, so the Ur-Quan greet as anywhere else (their visit lines, or in the frenzy `INIT_FLEE_HUMAN` and `SUBSEQUENT_FLEE_HUMAN`, `urquanc.c:466-507`, both ending in peace: the first through `LoserUrquan`, whose only way out is `bye_wars_over`, `GOODBYE_WARS_OVER`, `:377-404, 166-171`, the second at once; the visit counter is 0 or 1 there, so in the frenzy, after the compulsion, a hailed talk always ends in peace). The visit counter is reset at the frenzy (`gameev.c:390-395`). The encounter screen's Attack fights whatever the talk would have said. After the talk or its battle:
- ships left: `URQUAN_PROTECTING_SAMATRA` back to 0, the groups back, and the ship flies on (`:203-211`);
- none left: `IN_LAST_BATTLE | START_ENCOUNTER`, and the Yehat rebels' cavalry talk if the civil war is on, the Yehat live (`StartSphereTracking` answers 0 for an extinct race, `build.c:240-268`) and the fleet has room (`EscortFeasibilityStudy`, `MAX_BUILT_SHIPS` 12 less the escorts, `build.c:319-328`, `sis.h:112`) (`:212-221`).

While `URQUAN_PROTECTING_SAMATRA` is set, a battle won pays nothing (`VictoryState` 0, `encount.c:535-538`). It's a global field that only this fight sets and only the battle's end reads. The port reads it shared today, for an instant victory only (`World/GameWorld.Meetings.cs:724`).

### The Talking Pet's compulsion

Used in a system, the Pet's device sets `SHIP_TO_COMPEL` if there are groups (putting them aside), and at the Sa-Matra `READY_TO_CONFUSE_URQUAN` (`planets/devices.c:386-400`). The port does both (`Story/DeviceUses.cs:207-208`). The Pet's talk then reads (`comm/talkpet/talkpet.c:669-695`):
- without the bomb installed (`CHMMR_BOMB_STATE` not 3): "haven't got everything", with what's missing;
- already compelled: `HELLO_AFTER_COMPEL_URQUAN`;
- otherwise `I_SENSE_MY_SLAVES` and three replies, of which `compel_urquan` is the only way out (`:251-271`). It sets `URQUAN_MESSED_UP` (`:213-224`).

Every path is recorded (`tests/golden/talks-talkpet.json`'s `samatra-*` starts) and reached in play since 3c item 10. Nothing but the Pet's own talk reads `URQUAN_MESSED_UP` yet, because the guards don't exist. The bomb state it reads is shared, so as built whoever holds the Pet can compel the guards once the bomb ship exists, wherever it is. Question 1's answer adds that the bomb ship must be in the system: a new place check (the port's Pet talk reads only the shared field today, `Story/DeviceUses.cs:207-208`, `TalkingPetScript.cs:438-458`).

### The last battle

UQM's main loop picks up `START_ENCOUNTER` in `IN_LAST_BATTLE` (`starcon.c:243-266`). `RaceCommunication` then puts the Sa-Matra (`SAMATRA_SHIP`) alone in the enemy's queue and starts the Talking Pet's conversation (`comm.c:1455-1467`):
- **The encounter screen** shows the Sa-Matra's big picture (`planet.samatra.large`, loaded by `load_gravity_well (NUMBER_OF_PLANET_TYPES)`, `encount.c:122-123, 333`; `cons_res.c:57-62`) and no ship icons (`:336`). It offers Hail, Attack and the game menu as any encounter screen does, but Attack hails (`:71-75`).
- **The Pet's pep talk** (`talkpet.c:656-666`): `HUMAN_PEP_TALK` (`CYBORG_PEP_TALK` with UQM's cyborg option), hostile. The battle is built whether or not the Pet is aboard (`comm.c:1366-1372`). Recorded (`talks-talkpet.json`'s `last-battle-*`).
- **The cavalry** (`comm/rebel/rebel.c:380-389`), before it: `YEHAT_CAVALRY`, then up to 8 ships by the fleet's room, half rounded up Yehat rebels and half Pkunk (`AddEscortShips`). UQM always starts it when its three tests pass. Recorded (`talks-rebel.json`'s `cavalry-room-*`).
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
  - On its first frame it places eight generators (15 hits each) at fixed offsets round the centre, the turret (its furnace animation, the ship sheet's frames 1 to 10) and the gate (the ship sheet's frames from 11) (`samatra_preprocess`, `:760-911`).
  - While any generator lives it launches yellow comets (up to 3, 2 damage, homing, drawn on the weapon sheet's frames 24 to 29, solid only on 24 (from 25 a comet is non-solid and spawns the next, `comet_preprocess`, `:156-187`); `spawn_comet`, `:230-299`) and green sentinels (up to 4, 1 damage, chasing and knocking a ship back, the weapon sheet's frames 0 to 5, their deaths on its frames 6 to 11, `:687-691`; `:466-696`) (`samatra_postprocess`, `:705-758`).
  - The gate touches only the players' elements. While generators live it deals 1 damage to a player ship touching it, destroys players' shots (mass 50), and keeps its own hits (`:340-359`). Once all eight are gone it turns black and solid (`gate_preprocess`, `:363-397`). Only a player ship touching it while `BOMB_CARRIER` is set ends the battle (`gate_collision`, `:317-338`).
  - Its intelligence is the ordinary one (`:698-703`), but `computer_intelligence` gives it no input there.
  - It isn't a ship of 16 facings: one frame for the hull, the turret's and gate's frames on the same sheet, the generators on the special sheet.
- **After it:** `UninitEncounter` does nothing in the last battle: no tally, no salvage, no battle-won screen (`encount.c:484-488`). If the flagship lived, the activity becomes `WON_LAST_BATTLE` (`comm.c:1460-1465`). If it died, the crew is ~0 and it's the game over as any flagship loss. With UQM's cyborg option the battle is skipped (`comm.c:1414-1420`); the port has no such option.
- **Saving:** UQM's only save in the finale is the game menu on the last battle's encounter screen (`encount.c:76-81`). The save says "Sa-Matra" (`save.c:455-458`). Loading it shows the last battle's encounter screen again, then the pep talk and the battle (`comm.c:1455-1467, 1383-1402`), the cavalry's ships already in the fleet. UQM has no save point between the six's destruction and the cavalry's ships, which its talk gives after its line (`rebel.c:380-389`).

The port has the engine for every piece around it: battles with fleets of several ships (stage 4b's `EnemyFleet`, of any ships in order, `World/WorldBattle.cs:161-182`), the host's pick with the flagship last, per-ship retreat with only the flagship carrying the bomb barred (`World/GameWorld.Battles.cs:519-532`, `differences.md` row 52), the AI's "nothing in the last battle" (`Combat/Battle.Cyborg.cs:72-83`), the Sa-Matra's exception in `PostProcessStatus` (`Combat/Battle.Ship.cs:338-341`). It has no `lastbat` ship: `WorldBattle.NotFought` lists it (`World/WorldBattle.cs:52-57`), the battle recorder leaves it out (`tools/extract/golden_uqm.py:2070-2072`), and the battle's shapes require 16 facings of every ship (`Combat/BattleContent.cs:111-117`; stage 4's plan, item 6, foresaw the exception).

### The victory and what follows

`starcon.c:290-301` leaves the game loop on `WON_LAST_BATTLE`. `RestartMenu` then runs, on `WON_LAST_BATTLE`, `Victory ()` and `Credits (TRUE)`, frees the game and returns to UQM's main menu (`restart.c:262-289`). Nothing is saved at the victory.

- **The slides** (`Victory`, `fmv.c:122-131`): `ShowPresentation (FINALPRES_STRTAB)`, the content's `slides.ending` (`istrtab.h:46`, `uqm.rmp:936`). It's a script of opcodes that `ShowSlidePresentation` steps through (`intro.c:727-772`; the opcodes `:349-717`). The ending's script (`cutscene/ending/ending.txt`) calls three sequences: positioning the bomb (`victory1.txt`), blowing it up (`victory2.txt`) and the closing slides with their text (`final.txt`). Together they use 25 opcodes: `DIMS`, `FONT`, `ANI`, `MUSIC`, `WAIT`, `SYNC`, `RESYNC`, `DSYNC`, `TC`, `TBC`, `TFC`, `TVA`, `TE`, `TFI`, `TFO`, `SAVEBG`, `RESTBG`, `DRAW`, `BATCH`, `UNBATCH`, `FTC`, `FTB`, `FTW`, `CLS` and `CALL`. They use no `MOVIE`.
  - `DRAW` takes an optional scale and angle (125 of the scripts' `DRAW`s do). A numbered frame is scaled bilinearly; the flagship (`DRAW SIS`, as in `victory1.txt`'s `DRAW SIS 202 310 256 270`) is scaled by nearest pixels; any angle rotates the frame (`RotateFrame`, `sc2/src/libs/graphics/drawable.c:243`) (`intro.c:560-638`).
  - `DRAW SIS` draws the player's own flagship from its drive, jet and module slots on the flagship skeleton (`Present_GenerateSIS`, `intro.c:178-268`). The bomb ship is drawn with what it carries.
  - **Esc** makes `DoPresentation` return (`intro.c:291-295`), which ends only the script playing: `CALL` ignores the called script's result and the caller goes on (`:668-674`, `ShowPresentationFile`, `:278-286`), and each script's input loop starts by flushing input (`DoInput`, `gameinp.c:360-363`). So the ending takes up to three presses of Esc, one for each sequence it calls. The intro calls nothing, and one press ends it.
  - Enter, the special key or right skips a wait marked skippable (`:318-325`).
  - The timings are the script's own, written against the music (`final.txt`'s warning), so they play right without it.
  - With UQM's 3DO video add-on the ending is a video instead (`ShowPresentation`, `:851-875`); the port doesn't download that add-on, so it's always the slides.
  - The intro is the same player on `slides.intro` (`fmv.c:114-118`), shown at a new game (`restart.c:390-393`). Its 18 opcodes are a subset of the ending's.
- **The credits** (`credits.c:768-838`): `credits.txt` (`uqm.rmp:133-137`: a background, three fonts, lines of "size, columns, text") scrolls up at 9 pixel lines a second, drawn at up to 36 frames a second (`:34-40`); up and down change the rate (`:695-760`).
  - With out-takes (`OutTakes`, `:640-679`), the communication screen sits at the screen's top over the scrolling credits, and fifteen talks run one after another with subtitles forced on and no voices: the Zoq-Fot-Pik, the Talking Pet, the Orz, the Utwig, the Thraddash, the Supox, the Syreen, the Shofixti, the Pkunk, the Yehat, the Druuge, the Ur-Quan, the VUX, the Kohr-Ah, the Arilou.
  - Each of the fifteen scripts' `init_*_comm` picks peace when the activity is `WON_LAST_BATTLE`, and its `Intro` says its out-take lines and returns before reading anything else: most say one line (`OUT_TAKES`), the Zoq-Fot-Pik fourteen, their two speakers in turn (`OUT_TAKES0` to `OUT_TAKES13`, `zoqfotc.c:763-782`) (for example `urquanc.c:412-417`, `blackurc.c:446-452`, `talkpet.c:648-653`, `pkunkc.c:852-858, 1133-1137`, `arilouc.c:643-649`). The Utwig's init also reads `UTWIG_HAVE_ULTRON` to choose its song (`utwigc.c:974-983`): the audio stage will need that one field sent with the victory, which a blank story wouldn't have. `InitCommunication` tracks the race's sphere (`comm.c:1363`) and the post-encounter functions write story fields, but nothing reads them after the ending.
  - That activity also hides the flagship's frame and the summary key on the communication screen (`comm.c:383, 985, 1061, 1234`).
  - Then the credits' music (`music.credits`, `imusicre.h:6`) plays, the credits can't be cancelled until they've run through, and then Enter or Esc ends them (`:695-760`).
  - Every script's `won-last-battle` start is recorded (the `talks-*.json`), and the port's scripts read `TalkActivity.WonLastBattle` (`Comm/TalkEvent.cs:31-39`), which nothing in the world sets yet.
  - UQM also runs the credits without out-takes when its main menu sits idle (`restart.c:381-384`); the port has no main menu.

### The defeats

All four of UQM's defeats are built: the flagship lost, its surrender, the Kohr-Ah's genocide and the Utwig bomb (`GameLoss`, `World/GameWorld.Battles.cs:894-910`; `game/scripts/GameOverView.cs`; `differences.md` row 50). The bomb ship lost in the last battle is the first of them, unchanged. When the game over's words are up, Enter or Esc ends the program (`game/scripts/Main.cs:1205-1210`), the host's save left as it was. The port has no main menu to return to: a game starts from the command line.

### The clock

UQM's clock stops in talks and battles, so nothing on the calendar happens during the Sa-Matra's talk, the remnants' fight or the last battle. The genocide waits 7 days at a time only while the player is in the Sa-Matra's system in interplanetary flight before the frenzy (`gameev.c:76-81`).

The port's clock runs everywhere (row 1). The owner decided that the calendar runs on time and that nobody can stall it (3c question 2, `design.md`'s "Story events with several players" row). 3c item 4 built the Sa-Matra's gate for any player in the system (`Story/StoryState.cs:833-834`). After the frenzy, though, a genocide step can kill the last race in the middle of the last battle, which UQM's stopped clock never allows. The port already ends the game then, from `KOHR_AH_KILLED_ALL`: the Black Ur-Quan's last talk takes over and freezes every battle (row 50). Question 6's answer holds the genocide through the finale instead (read as the whole finale, from the six's destruction to the last battle's end, Co-op rules; the owner to confirm).

### What else the port has and lacks

- **Saving:** the host's game saves every 60 seconds and on quitting (`SaveGame`, `game/scripts/Main.cs:830-837`; the autosave `:1081-1086`; on quitting `:1497, 1525`); the host can also save from the starbase's menu (`Session/HostSession.cs:874-880`). Battles and talks aren't saved: a player in one is saved where it started (stage 4, decision 14). Nothing is saved once the game is lost. The encounter screen's game menu entry says it comes later (3b-1, question 9).
- **World talks:** a world whose touch starts a talk is a `TalkWorld` (`World/GameWorld.WorldTalks.cs:28-68`). Its fleet is one race's, and its talk is its race's own or a named conversation. By default its talk needs the race alive (`Guarded`, `:54`) and the race's groups stand down for it (`StandDown`, `:65`). The Sa-Matra is left out (`:173`).
- **Talks run on the host.** Clients hold no story state: they get the snapshot's story fields for drawing the systems (`Session/PlayerSession.cs:2077`).
- **Missing:** the port has no presentation player, no credits screen and no Sa-Matra battle ship.

### The recorders

- **Groups:** the groups' recorder already links every generator (`groups_link`, `tools/extract/golden_uqm.py:8565-8569`, through `systems_link`). What it lacks is input: `golden/groups.c` sets only four story fields (`golden_uqm.py:8583-8584`) and needs `KOHR_AH_FRENZY` and `URQUAN_MESSED_UP`. It also needs a step for the Pet's use (the groups put aside, `devices.c:386-394`, then the re-entry); today its meetings model only the return from a talk or a battle.
- **World talks:** the systems program's talk stubs do nothing (`golden_uqm.py:994-1001`). The Sa-Matra's "none left" case needs the stub to empty the enemy's queue, and `EscortFeasibilityStudy` a stub fed the fleet's room.

## Scope

**In the endgame:**
- **The Sa-Matra's system** (`gensam.c` whole): the guards, their talks, the push back after a meeting with the guard on station at once, their flight once compelled and their absence after; the Pet's compulsion reaching them.
- **The Sa-Matra's touch:** the Ur-Quan's talk against the endless fleet or (the bomb ship's, after the compulsion) the six remnants, and the start of the last battle (question 1); the Pet's compulsion only with the bomb ship in the system (question 1).
- **The last battle:** the cavalry, the last battle's encounter screen, the pep talk, `lastbat.c` ported and recorded with its shapes, the last battle's rules (arena, camera, AI, no salvage, retreat, the gate) and joining it (questions 2 and 3); the calendar held through the finale (question 6, read as the whole finale, Co-op rules).
- **The victory:** the game's end for everyone (question 4), the ending's slides (UQM's presentation player), the credits with the out-takes.
- **The intro** (question 5): the same player at a new game, and on a player's first join.
- **Set-up flags:** `--start-bomb-ship` (the Chmmr's rebuild and the bomb installed on the host's flagship at once), `--start-battle lastbat`, `--start-ending`.
- **Rows closed or changed** in `differences.md`:
  - 27 (the Sa-Matra's touch, its last world) and 72 (the Sa-Matra's groups), both temporary until now;
  - 36 (`URQUAN_PROTECTING_SAMATRA` made the meeting's own);
  - 69 (a save from an encounter screen's menu an ordinary save, the meeting not in it: the finale's exception, question 7);
  - 51 (a save during the last battle loads the host at its encounter screen, a guest outside it: the finale's exception, question 7);
  - 52 (the gate, only the bomb ship);
  - 14 (a first-joining guest's undocking scene and escort at the host's position: the intro plays before it, question 5, and the ship then appears at the host's position as now, by where the host is when the intro ends; or row 94's, with the host hypnotised: the intro, then the host's log);
  - 2 (the finale's story talks, question 3: two short story pauses with the host's encounter screen between them; they take no lock; under question 7's answer the finale's step is saved, not the pause, so a load replays the step's story pause: the cavalry's talk, or the pep talk after the encounter screen);
  - 50 (the bomb ship lost in the last battle is the flagship's loss);
  - 88 (question 6: the genocide held through the finale, from the six's destruction to the last battle's end (confirmed by the owner; only the genocide held, the clock ticking on), queued again 7 days on).
  - New rows, with several players, for: the Pet's compulsion needing the bomb ship in the system (question 1; UQM's one ship is always there); what a touch of the Sa-Matra brings, fixed at the touch by the toucher (question 1); the last battle; saving in the finale; the intro on a first join (question 5); and the ending (its Esc per sequence, the out-takes on the clients).

**Not in the endgame:**
- **Audio** (the audio stage): the ending's three tunes (`victory1.mod`, `victory2.mod`, `victoryf.mod`), the credits' music, the Sa-Matra's sounds (`ship.samatra.sounds`), the red-alert sting before the encounter screen, the rebels' alternate song (`REBEL_MUSIC`), the Utwig's out-take song. The slides keep their script's timings without the music.
- **Visual fidelity** (that pass):
  - the out-takes' window crossfade (`CIM_CROSSFADE_WINDOW`; the talks' crossfades are sent but cut since 3c item 2);
  - the slides' exact bilinear scaling, as the battle's smooth zoom waits for its scaler (the handoff's "Left for later");
  - the smooth zoom in the last battle;
  - the alien window's animation pacing.
  - The slides' fades, rotation and text, the credits' scroll, the Sa-Matra's sprites and the gate's black fill are the endgame's, since without them nothing is shown.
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
- **The calendar runs on time; nobody can stall it** (3c question 2), except question 6's hold, below. The location gate waits while any player is in the system (3c question 1); the genocide's at the Sa-Matra is built.

New in this plan (each with its question below, as the owner answered it on 2026-11-29):
- **The Pet's compulsion needs the bomb ship there** (question 1). Whoever holds the Pet may use it in the Sa-Matra's system, but the guards are compelled only if the host's bomb ship is in that system at the time (flying, orbiting, landed, or in a meeting, talk or battle there, as the location gates count, 3c question 1, row 88). The check gates only the compulsion (`I_SENSE_MY_SLAVES` and its replies): once compelled, the Pet's talk says `HELLO_AFTER_COMPEL_URQUAN` wherever the bomb ship is (`talkpet.c:684-688`). Otherwise the Pet's talk says what UQM's says without a finished bomb (`talkpet.c:674-682`): `HAVENT_GOT_EVERYTHING`, then `NEED_BOMB` ("You still need a weapon of sufficient destructive force to destroy the Sa-Matra") when the bomb ship exists but is elsewhere, or as UQM's before it (`SOUP_UP_BOMB` for the Utwig bomb aboard but not yet built in); peace, nothing compelled, `READY_TO_CONFUSE_URQUAN` cleared so the Pet can be used again, `AWARE_OF_SAMATRA` set.
- **What a touch of the Sa-Matra brings is fixed at the touch** (question 1). Anyone may touch it at any time. Before the compulsion every touch meets the endless fleet, the bomb ship's too (it can't retreat, so that's UQM's certain game over, kept). After it, the bomb ship's touch meets the six remnants (it can't retreat: win or die, as UQM's; others join by the marker, question 2; the six destroyed start the finale with the host there), and any other ship's touch meets the endless fleet (it pays nothing and can't be won; a guest can retreat), greeted as the talk gives it after the compulsion. In the frenzy, on a making of the system after the compulsion, a hailed talk always ends in peace (`INIT_FLEE_HUMAN` through `LoserUrquan`, or `SUBSEQUENT_FLEE_HUMAN`): no fight unless the encounter screen's Attack is picked, the six left untouched and cloned afresh at the next touch. So a guest can never start the finale, no partly destroyed six is ever left (only a game over, the host's death or the Kohr-Ah's victory, ends that fight unwon), and question 6's hold only ever runs with the bomb ship in the finale. "At the touch" means when the Sa-Matra's talk starts and its meeting is made: a bomb ship that touches while a guest holds the Ur-Quan's lock anywhere (an endless-fleet talk, an Ur-Quan guard, any Ur-Quan group; a Kohr-Ah guard holds the Kohr-Ah's lock instead) starts nothing and stays by the world, told who's talking (row 74's held-lock rule), and gets the six at its next touch once the lock is free.
- **The last battle is joined by its marker, as any battle** (question 2).
- **The cavalry and the pep talk are everyone's story talks, two short pauses with the host's encounter screen between them** (question 3).
- **The intro at a new game, on the host's screen, and on a player's first join, on theirs alone** (question 5): one Esc ends it; the joiner's ship appears when it ends, at the host's position as `differences.md` row 14 has a first-joining guest's (by where the host is then), or as row 94 has it with the host hypnotised (aboard the flagship, the host's log shown, undocking beside the host at the Ur-Quan); a rejoin shows none.
- **The ending is everyone's, and the game ends after it with nothing saved** (question 4).
- **The genocide is held through the finale**, queued again 7 days on as UQM's gate at the Sa-Matra is (question 6): an exception to 3c question 2, the owner taking the cost that the host can hold it by keeping the battle going. Confirmed by the owner (2026-11-29), with the clock ticking on for everyone (the owner, 2026-11-29: players travelling to the finale see time pass; only the genocide waits): the hold covers the whole finale, from the six's destruction to the last battle's end, as UQM's clock never runs there: both story pauses, the cavalry's and the pep talk's (the clock stopped in them anyway), the host's encounter screen (after a question 7 load too) and the battle. The cost is the same as the battle's: the host can stall on the screen as in the battle. The hold stops only the genocide: the world, its clock and everyone else run on. Only the finale holds it: a guest's endless-fleet fight, the guards' fights and the six's fight hold nothing.
- **A save made in the finale loads into the finale's step it was made at: the cavalry's talk or the last battle's encounter screen** (question 7).

Read so for building (small things with a default; the owner can change any):
- **The guards are the system's groups**, shared by everyone there as every system's groups are (`differences.md` row 70), made when the system is made (with the frenzy's races as they are then) and kept while any player is there. A guard is met by one player at a time. After its meeting it's on station and solid at once, as UQM's `reinitNpcs` cancels the re-form that any other system's groups go through (row 71). Only the player whose meeting it was is put 3000 units out. `URQUAN_MESSED_UP` turns every guard to flee at once, for everyone in the system. None are made once the system is next made.
- **The orbit talk's battle group**, which decides its greeting, is the Sa-Matra's while the system's present making built guards, and 0 otherwise, as UQM's `BattleGroupRef` is.
- **`URQUAN_PROTECTING_SAMATRA` becomes the Sa-Matra meeting's own** (row 36's kind), so another player's battle elsewhere, meanwhile, still pays its salvage and shows its tally. Only the fight at the Sa-Matra pays nothing and shows no tally, as UQM's does.
- **The finale's story talks take no lock.** The cavalry's talk is under the Yehat's lock and the pep talk under the Umgah's in ordinary play (`TalkRules`; the porting inventory's `rebel` and `talkpet` rows). UQM always starts them, they have no replies, and every other talk waits under their story pauses, so they neither take the lock nor wait for it. A player already talking with the Yehat or the Pet goes on after that talk's pause.
- **The last battle's encounter screen stays outside the story pauses.** UQM's order is the cavalry, then the encounter screen (the pep talk's init is hostile in the last battle, `talkpet.c:829-836`, so `InitCommunication` shows the screen before hailing, `comm.c:1383-1402`), then the pep talk. The screen is the host's own, as any meeting's, the world running meanwhile; so the cavalry and the pep talk are two short story pauses with the screen between them. A pause over the screen would let the host hold everyone for as long as they leave it up, which the owner's "nobody can stall" rule (3c question 2) rules out. (Question 6's hold, read as the whole finale, does let the host stall the genocide on the screen, but only the genocide: the world and everyone else run on.)
- **The cavalry's ships** join the host's fleet, by its room, as every talk's ships do. The Yehat's sphere tracked and their extinction read from the shared fleets.
- **The pep talk plays whoever holds the Pet**, as UQM's builds it whether or not the Pet is aboard.
- **The gate takes only the host's flagship flown as itself** while it carries the bomb (not a fleet ship of the host's, not a guest). For any other player ship the black gate is solid, as for UQM's ship without `BOMB_CARRIER`. Before that, while generators live, the gate is a short-lived element a ship doesn't collide with (`lastbat.c:883-884`, `ship.c:353-358`; `gate_collision` clears its own collision, `:350-351`): a player ship passes through it taking 1 damage each frame it touches, and players' shots (mass 50) are destroyed.
- **The last battle's arena** is stage 4's (UQM's times the setting). The Sa-Matra sits at its centre, the generators at UQM's offsets from it. The recordings run at a setting of 1.
- **The ending's flagship drawing** is the host's flagship's slots, sent with the victory.
- **Each player's ending is their own**, played by their client from the content. Esc ends the slide sequence playing on that screen, as UQM's (up to three in the ending), and the credits follow UQM's keys.
- **The out-takes run on each client against a blank story** made for them and thrown away. Each of the fifteen inits picks peace on `WonLastBattle` and its `Intro` returns before reading anything else, so no story is needed (except the Utwig's song field, for the audio stage). What they write (the sphere tracked, the post-encounter fields) goes nowhere.
- **Late guests** are refused once the victory has begun, as after a game over.

## Work, in order

Each item is ported, recorded from UQM where UQM has the code, and reviewed as 3c's were. Each carries its own wire, view, save and doc pieces. The protocol (43) and the save version (18) go up where an item changes them.

1. **The Sa-Matra's guards.**
   - `gensam.c`'s `initNpcs` and `reinitNpcs` in `SystemGroups`:
     - the sixteen groups by the frenzy, on station, ignoring players, each met with its race's Sa-Matra talk (the battle group `SAMATRA_GRPOFFS0`, already the system's offset field);
     - after a meeting, the group's re-form cancelled (on station and touchable at once) and its player put out from the fifth planet;
     - once compelled, the guards fleeing and none made on the next making;
     - the Yehat's rebellion check left out there, as UQM's own `reinitNpcs` has none (row 72).
   - The Pet's use in the system putting the guards aside and bringing them back, fleeing if they were compelled.
   - The compulsion's place check (question 1): the Pet's talk given whether the host's bomb ship is in the Sa-Matra's system, as a field the talk is given as its own (as 3c item 11's `Talk.HostAnswering`), its compulsion branch (`I_SENSE_MY_SLAVES`) reached only with the bomb installed and the bomb ship there (the already-compelled branch, `HELLO_AFTER_COMPEL_URQUAN`, not gated); otherwise `HAVENT_GOT_EVERYTHING` and `NEED_BOMB` (or UQM's lines before the bomb), nothing compelled, `READY_TO_CONFUSE_URQUAN` cleared. The talk's paths are recorded already (`talks-talkpet.json`'s `samatra-*`: the not-ready path is UQM's bomb-not-installed one, the bomb not aboard).
   - The guards saved and loaded as the special systems' own groups are.
   - Recorded: the groups' recorder (`system-groups.json`) extended with `gensam.c`'s cases:
     - `golden/groups.c` given `KOHR_AH_FRENZY` and `URQUAN_MESSED_UP` to set;
     - a step for the Pet's use (the groups put aside, then the re-entry);
     - the making by the frenzy and the compulsion;
     - the re-entry after a meeting and after the compulsion.
   - Tests: a new `SaMatraTests` (topic `world`), including a guard touchable again the frame after its meeting and its player outside the ring; the Pet used by a guest with the bomb ship elsewhere (`NEED_BOMB`, nothing compelled, the Pet usable again), then with the bomb ship flying in the system, landed there and in a meeting there (compelled); the Pet used again after the compulsion with the bomb ship elsewhere (`HELLO_AFTER_COMPEL_URQUAN`); `SystemGroupTests`; `TalkingPetTests`.
2. **The Sa-Matra's touch.**
   - The Sa-Matra a `TalkWorld`, as `gensam.c` has it:
     - the Ur-Quan's conversation at bit 7;
     - always guarded (no `StartSphereTracking` test: `Guarded` always true);
     - no groups stand down (no `NotifyOthers`: `StandDown` false);
     - the system's groups put aside;
     - the ship never put in orbit (`Stays` null).
   - Its fleet, fixed at the touch by the toucher (question 1): the endless one (the Ur-Quan's, or the Kohr-Ah's in the frenzy, under the Ur-Quan's talk) for every touch before the compulsion and for any ship but the bomb ship after it; the six remnants of two races for the bomb ship's touch after it. `TalkWorld` widened for a fleet of two races and a fleet whose race isn't the talk's.
   - The talk's battle group as read above. `URQUAN_PROTECTING_SAMATRA` the meeting's own: its fight pays nothing and shows no tally (the battle's start not paying salvage, as UQM's `VictoryState` 0).
   - With ships left the ship flies on (a guest after retreating from the endless fleet, or after a hailed frenzy talk ending in peace on a making after the compulsion; the bomb ship's fight after the compulsion ends only won or lost, or with no fight at all in the frenzy, on a making after the compulsion, where a hailed talk always ends in peace, `INIT_FLEE_HUMAN` through `LoserUrquan` or `SUBSEQUENT_FLEE_HUMAN`: the six left, the ship flying on, and six afresh at its next touch, unless Attack is picked on the encounter screen). With none left (only the bomb ship's six can be), the last battle's start, which item 5 picks up; until then the ship flies on, told so, and saving goes on as now (question 7's rule comes with item 5).
   - `--start-bomb-ship`.
   - Recorded:
     - a new `samatra-world.json`, `gensam.c`'s `generateOrbital` by state (compelled or not, the frenzy, survivors or none, the civil war, the Yehat alive, the fleet's room), as `chmmr-world.json` records `genchmmr.c`'s. The systems program's talk stub empties the enemy's queue for "none left", and `EscortFeasibilityStudy` gets a stub fed the room.
     - `encounter-screens.json` extended with the remnants' encounter screen (Ur-Quan and Kohr-Ah icons mixed).
   - Tests: `SaMatraTests` (a guest's touch before and after the compulsion meeting the endless fleet and retreating; the bomb ship's touch before it meeting the endless fleet, no retreat; the bomb ship's touch after it meeting the six, a guest joining by the marker, the six destroyed; a compulsion made during a guest's endless-fleet meeting leaving that meeting as it began; the bomb ship's touch waiting on a guest's Ur-Quan lock, then meeting the six at its next touch; a guest's talk with a Kohr-Ah guard not keeping the bomb ship's touch waiting; in the frenzy, on a later making after the compulsion, the bomb ship hailing through `INIT_FLEE_HUMAN`, `LoserUrquan` and `bye_wars_over` to peace and through `SUBSEQUENT_FLEE_HUMAN` to peace, the six left, then Attack fighting them). A non-bomb ship's touch after the compulsion is tested, not recorded: UQM has no such case for `samatra-world.json`. `WorldTalkTests`, `EncounterScreenTests`, `MeetingWireTests`.
3. **The Sa-Matra as a ship.**
   - `lastbat.c` ported:
     - its first frame's generators, turret and gate;
     - the comets and sentinels;
     - the generators' deaths;
     - the gate damaging player ships and destroying their shots, then black and solid;
     - the gate ending the battle for the bomb's carrier.
   - The last battle's rules in the engine:
     - no planet or asteroids;
     - the camera's zoom limit;
     - no input from the computer;
     - the Sa-Matra's crew unchanged by every race ship's crew weapons (`DeltaCrew`, `CREW_IMMUNE`);
     - no captain's name.
   - Its collision shapes:
     - `BattleShapes`' facing check given its exception;
     - the masks of every frame on which its elements are solid: the hull (frame 0) and the gate's frames from 11 on the ship sheet, the living generators' frames 0 to 9 on the special sheet, the comet's frame 24 and the sentinels' 0 to 5 on the weapon sheet. The turret, the dying generators, the comets from frame 25 and the blasts are non-solid and need none.
   - `lastbat` taken off `NotFought`; `--start-battle lastbat` fights it headless, with the host's flagship as the bomb's carrier or not.
   - Recorded:
     - those masks in `battle-masks.json`;
     - a new `battle-samatra.json`, UQM's battle program with `lastbat.c` linked, `IN_LAST_BATTLE` set and `BOMB_CARRIER` as each case needs. Frame by frame: the flagship destroying the generators, a fleet ship against it, the gate reached with and without the bomb and touched while generators live, a ship hit by comets and knocked by sentinels.
   - Tests: a new `SaMatraBattleTests` (topic `combat`), `BattleContentTests`.
4. **The Sa-Matra drawn.**
   - Its graphics loaded with the other ships' (its three sprite sheets at three sizes and its captain).
   - Its elements sent and drawn at each player's camera: the hull, the turret's frames 1 to 10 and the gate's from 11 (with its black fill), the generators' frames 0 to 9 and their deaths' 9 to 21 (`lastbat.c:399-436`), the comets' frames 24 to 29, the sentinels' 0 to 5 and their deaths' 6 to 11, and the blasts of hits on the weapon sheet's frames 16 to 29 (a sheet of more than 16 frames, `weapon.c:210-232`).
   - Its captain's window stamped into the status area in place of a crew and energy display.
   - Recorded: `battle-draw.json` extended with a last-battle case drawing each of those.
   - Tests: `BattleDrawTests`, `BattleScreenTests`, `BattleWireTests`.
5. **The last battle in the world.**
   - The sequence after the remnants: the cavalry's talk (if its three tests pass); the encounter screen with the Sa-Matra's picture and no ships, its Attack hailing (and the host's menu entry, as on any encounter screen), outside the story pauses; the Pet's pep talk; the battle at the Sa-Matra's place.
   - The host picking ships, the flagship last. No salvage, no tally, no battle-won screen.
   - Joining (question 2); the cavalry and the pep talk as two story pauses with the host's encounter screen between them, outside any pause, and their locks (question 3); the genocide held through the finale, from the six's destruction to the battle's end, queued again 7 days on (question 6); saving in the finale (question 7).
   - The bomb ship lost: the game over as now.
   - The gate reached: the victory, which item 6 carries to everyone; until then the host's log and a notice.
   - Recorded: `encounter-screens.json` extended with the last battle's screen. The talks are recorded already.
   - Tests: a new `LastBattleTests` (topic `world`), including a guest holding the Yehat's lock as the remnants die, the world running while the host's encounter screen is up, and question 7's save and load (a save before the cavalry's ships going on from the cavalry's talk, one after them from the encounter screen, no ships given twice; a save during the last battle, the host at its encounter screen, a guest outside it, fleet ships destroyed before the save gone as row 51 has them; a save with no cavalry due, its step the last battle); `EncounterScreenTests`; `MeetingWireTests` and `BattleWireTests` (the protocol); `KohrAhTests` (a genocide step falling while the host's encounter screen is up, after a question 7 load and during the last battle, each queued again 7 days on; one during a guest's endless-fleet fight and one during the six's fight just before their destruction, neither held; the gate's hold before the frenzy unchanged).
6. **The victory.**
   - `WON_LAST_BATTLE` as the game's end for everyone (question 4): the world stops; every player, wherever they are, is sent the victory and the host's flagship's slots; nothing is saved; late guests are refused.
   - Each client goes to the ending's screens (items 7, 8 and 10; until they're built, the victory's words on the game over's screen).
   - The host's game ends when its player has finished, and the guests are let go, their own ending playing on.
   - `--start-ending`.
   - Tests: a new `VictoryTests` (topic `net`); `tools/test_network.py` gains a victory check with a guest.
7. **The presentation player and the ending's pictures.**
   - UQM's presentation player (`intro.c`'s `ShowSlidePresentation` and `DoPresentation`) in `Crateris.Presentation`, with a Godot view. Every opcode but the text's:
     - the script's string table, `DIMS`, `ANI`'s frames;
     - `DRAW` by index and `DRAW SIS` (from the host's flagship's slots on the skeleton), with their scale, angle and scaling mode;
     - `SAVEBG`, `RESTBG`, `BATCH`, `UNBATCH`, `CLS`;
     - the fades (`FTC`, `FTB`, `FTW`);
     - the waits and syncs;
     - `CALL`.
   - `MUSIC` noted and left for the audio stage.
   - Esc ending the sequence playing, `CALL` going on after it, and the skip keys as UQM's.
   - Recorded: a new `presentation.json`, `intro.c` run headless with the drawing stubbed, the stubs logging every opcode's calls with their times: each stamp's frame, place, scale, angle and scaling mode, the fades, and the input steps for Esc and the skips. Recorded for `slides.ending` with a flagship of each kind of slot.
   - What the stubs can't check: the rotated pixels are checked against UQM's own `RotateFrame` run on the flagship's image at the angles the scripts use (pixels recorded). The bilinear and nearest scaling are checked by eye windowed; exact scaling waits for the visual-fidelity pass with the smooth zoom's.
   - Tests: a new `PresentationTests` (topic `drawing`), including three Escs through the ending.
8. **The slides' text.**
   - `FONT` (the slides' font from the content), the text colours and placement (`TC`, `TBC`, `TFC`, `TVA`), the traced effect (`TE`), the text lines and their fades in and out (`TFI`, `TFO`).
   - Recorded: `presentation.json`'s text calls (each line's text, place, colours and effect, the fade's steps).
   - Tests: `PresentationTests`.
9. **The intro** (question 5). `slides.intro` at a new game, not a loaded one, on the host's screen, one Esc ending it; and the first time a player joins this game, on their screen alone, their ship joining when it ends at the host's position as row 14 has a first-joining guest's, by where the host is then, or with the host hypnotised as row 94 has it, the intro first and then the host's log (not on a rejoin). Its edges, read so: a disconnect mid-intro makes no ship, so the next join is a first join again and the intro plays again; a join during a story pause plays the intro first, then the joiner watches the pause as row 2 has a joiner do; a first join while the host is hypnotised plays the intro, then the host's log (row 94); the victory beginning during someone's intro takes over their screen with the ending.
   - Recorded: `presentation.json` for `slides.intro`.
   - Tests: `PresentationTests`; the new-game start; a first join, a rejoin, a disconnect mid-intro, a join during a story pause, a first join with the host hypnotised and the victory during an intro (`SessionTests`, topic `world`).
10. **The credits and the out-takes.**
    - `credits.c` in `Crateris.Presentation`, with a Godot view: `credits.txt`'s lines in their fonts and columns, the background, the scroll and its keys, the end's keys.
    - The fifteen out-takes over it in UQM's order: each race's script run on the client with `TalkActivity.WonLastBattle` against a blank story thrown away after, subtitles on, the communication window at the top without the flagship's frame or the summary key.
    - Then the program ends.
    - Recorded: a new `credits.json`, `credits.c`'s layout of `credits.txt` (each line's place, font and columns) and the scroll over time. The out-takes are the talks' recordings.
    - Tests: a new `CreditsTests` (topic `drawing`), including every out-take run against a blank story with nothing thrown and its own lines said (the Zoq-Fot-Pik's fourteen, their speakers in turn); `TalkTests` (the out-takes replayed).
11. **Docs.**
    - `docs/how-to-try/endgame.md`, with the frenzy's step (Attack, not Hail, to fight the six after a peaceful greeting) and the ending's three Escs.
    - `design.md`: the build order's endgame built; a co-op row for the endgame; the story pauses' row with the finale's talks.
    - `porting-inventory.md`: the endgame, the cutscenes and intro, the special systems, the main loop, the ship stats and the battle start rows.
    - `differences.md`: the rows the Scope lists.
    - `uqm-data.md`: the new recordings.
    - `Options.cs`'s usage for the new flags.
    - `docs/handoff.md`: the stage's end, the next step.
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
| 3. The Sa-Matra as a ship | Not started | |
| 4. The Sa-Matra drawn | Not started | |
| 5. The last battle in the world | Not started | |
| 6. The victory | Not started | |
| 7. The presentation player and the ending's pictures | Not started | |
| 8. The slides' text | Not started | |
| 9. The intro | Not started | |
| 10. The credits and the out-takes | Not started | |
| 11. Docs | Not started | |

## Risks

- **The Sa-Matra with several cameras.** UQM's last battle has one camera that never zooms fully in, the Sa-Matra fixed at the centre and a gate one ship can enter. Several players, each with a camera, in an arena 1.5 times UQM's, may see the Sa-Matra off their screen or fight across the seam with comets homing on the nearest. The recordings run at UQM's size; the bigger arena needs its own tests.
- **Shared fields that read as one player's.** `URQUAN_PROTECTING_SAMATRA` is UQM's one battle's, and is made the meeting's own here. Each item looks for more (`READY_TO_CONFUSE_URQUAN` and `SHIP_TO_COMPEL` are one Pet's, so they stay shared).
- **The clock through the finale.** The genocide is held through the finale (question 6), so the host can hold it for as long as they keep the battle going, a cost the owner took. As the owner confirmed (2026-11-29), the hold covers the whole finale (both story pauses, which stop the clock anyway, the host's encounter screen and the battle), so the host can stall the genocide on the screen too; only the genocide, the world running on. Before it, the Sa-Matra's talk and the six's fight run on the clock as every talk and battle does (3c question 2), so a genocide step can land then. Between the six's destruction and the battle the clock would run only while the host's encounter screen is up: both story pauses stop it (`GameWorld.Step` returns before the clock's tick while a story pause is on, `World/GameWorld.cs:655-684`, `GameWorld.Encounters.cs:196`; row 2).
- **A touch fixed at the touch** (question 1). Which fleet a touch brings depends on who touched and on the compulsion as it stood then; a compulsion made while a guest's endless-fleet meeting goes on mustn't change that meeting.
- **A new kind of screen.** The presentation player and the credits are new drawing: the slides' font and traced text, the animation frames, the fades and their timing, scaled and rotated frames, a flagship drawn from slots. They're checked call by call against `intro.c` and `credits.c` run headless, as the encounter screens were, the rotation against UQM's own pixels. The scaling and how they look need the owner's eye windowed.
- **The out-takes on the client.** Talks have always run on the host. Running fifteen scripts on each client, against a blank story, is new, though their paths are recorded and each says only its out-take lines.
- **The finale's saved step** (question 7). A new saved state and a load path into the middle of a sequence, with guests coming back around it: each step's save and load needs testing, a save made during the cavalry's pause among them, so no ships are given twice or lost.
- **Size.** Eleven items. Item 3 is a new ship with new rules in the engine; items 7 and 8 are a new engine piece split in two.

## Questions

Each question has a recommendation (first). The owner's answers of 2026-11-29 are marked on each. Small points have a "Read so for building" default in the Co-op rules instead.

1. **Who may approach the Sa-Matra?** **Answered (the owner, 2026-11-29): by a rule of the owner's own, not one of the options: the bomb ship must be there.** Anyone may touch the Sa-Matra at any time, and what a touch brings is fixed at the touch: before the compulsion the endless fleet for every ship (the bomb ship too, which can't retreat: UQM's certain game over, kept); after it the six remnants for the bomb ship (win or die, others joining by the marker; the six destroyed start the finale with the host there) and the endless fleet for any other ship (it pays nothing and can't be won; a guest can retreat), greeted as the talk gives it. And the Pet's compulsion needs the bomb ship in the Sa-Matra's system at the time; otherwise the Pet's talk says `HAVENT_GOT_EVERYTHING` and `NEED_BOMB`, compels nothing, and clears `READY_TO_CONFUSE_URQUAN` so it can be tried again. So a guest can never start the finale and no partly destroyed six is ever left. It rests on UQM's own rules: no ship runs once the flagship carrying the bomb has come into the battle (`battle.c:64-70`; `BOMB_CARRIER` set as the flagship comes in, `sis_ship.c:959-961`, cleared at each battle's end, `encount.c:533`); the escorts can run one by one, but the flagship must come in last (`pickship.c:328-336`); and survivors are thrown away and six cloned afresh at each touch (`gensam.c:180-211`). It replaces the recommended rule below: no ship is kept out of orbit, and no notice says only the flagship may approach. The options put were: UQM's one ship touches the Sa-Matra and meets the endless fleet, or (once the Pet has compelled the guards) six ships, then the last battle at once. Only the bomb ship can win that battle, and in UQM the one ship is the bomb ship by then.
   - **Anyone before the compulsion, only the host's ship after it (recommended).** Before the compulsion the touch is a talk like any world's, the answerer's: `HELLO_SAMATRA` and an endless fleet, nothing at stake (it pays nothing and can't be won). After it, touching the Sa-Matra starts its talk for the host alone. A guest's ship then stays out of orbit, touching it, as at a world whose talk doesn't start (row 27), told that only the flagship can approach it, and the others join the host's battles there by their marker. Why: after the compulsion the sequence's end is the last battle, which only the host's bomb ship can win. This keeps a guest from fighting the six remnants for nothing (they're cloned afresh at every touch), or starting the cavalry and the pep talk without the host. Before it, nothing is lost by letting guests have UQM's talk.
   - Only the host's ship, always. Simpler, but guests lose a talk that costs nothing.
   - Anyone, always, as any world's talk is the answerer's. The last battle follows only when the answerer is the host's bomb ship. A guest who destroys the six is put back out, and the six are there whole at the next touch. Closest to UQM for the guests, but a guest can spend the six before the host arrives, and the host then fights six more.
2. **Who fights the last battle?** **Answered (the owner, 2026-11-29): as recommended.** Battles are joined by flying into their marker (stage 4, decision 6). The porting inventory's early note says "final battle with the whole group". The last battle always ends the game: won, or the bomb ship lost.
   - **As any battle: whoever flies into its marker (recommended).** Players near the Sa-Matra, those in the remnants' fight among them, fly in. They destroy generators, comets and sentinels, and can retreat; only the bomb ship enters the gate. Why: it's the joining every battle has, nothing new to build. The pep talk's story pause (question 3) tells everyone it's begun and where.
   - Everyone present brought in as it starts, each ship not wrecked warping in wherever it is. The whole group gets the finale, and since the game ends either way, nobody needs putting back. But every place a ship can be needs a rule: a lander down, docked, in a talk or battle of its own, on the hypnotised journey. Ships would jump across the map, unlike anything in UQM.
3. **What do the others see of the finale's start?** **Answered (the owner, 2026-11-29): as recommended.** The Ur-Quan's talk at the Sa-Matra is an ordinary talk, the host's under the Ur-Quan's lock, as every Ur-Quan talk is (`TalkRules`). After it come the cavalry's one line, the host's encounter screen with the Sa-Matra, and the Pet's pep talk, in that order; the talks take no lock either way, and the screen is outside any pause (Read so).
   - **The cavalry and the pep talk each a story talk for everyone (recommended):** two short story pauses, everyone watching, the host replying (neither has replies), with the host's encounter screen between them and the world running while it's up. Why: everyone learns the last battle is starting, and where. Each pause is one talk's length and nobody can hold it open. Battles and talks elsewhere wait for them as for any story talk (stage 4, decision 11).
   - All the host's own, as ordinary talks, the others told by a notice.
4. **The victory with several players.** **Answered (the owner, 2026-11-29): as recommended.** UQM shows its one player the slides, the credits and the out-takes, then returns to its main menu with nothing saved.
   - **Everyone connected sees the whole ending on their own screen, then the game ends with nothing saved (recommended).**
     - Whatever each is doing (flying, landed, in a talk or battle elsewhere, on the hypnotised journey), the world stops.
     - Each client plays the slides, the credits and the out-takes from its own content, and can skip its own slide sequences with Esc.
     - The host's game ends when the host's player has finished (or skipped through), and the guests are let go, their screens playing on to their own end, as the game over's screen stays after the host has gone.
     - Nothing is saved after the victory. The host's save is the last one before it, which loads as question 7 says.
     - Why: UQM's ending is the whole group's game ending, and the game over already ends this way.
   - Only the host sees the ending. The guests are told the game is won and let go.
   - The game goes on after the ending, the world kept as it is (the Sa-Matra gone). UQM has no game after the victory, and every talk would have to say something.
5. **The intro.** **Answered (the owner, 2026-11-29): yes, and also when a player joins the first time.** Read so for building, confirmed by the owner (2026-11-29): the first time a player joins this game (no ship of theirs in the host's world yet), the intro plays on their screen alone, one Esc ending it, and their ship joins when it ends; a player rejoining doesn't see it. UQM shows its intro slides at a new game (`restart.c:390-393`). The port shows none. The ending's presentation player plays them too: the intro's 18 opcodes are a subset of the ending's.
   - **Yes, as item 9: at a new game (not a loaded one) on the host's screen, Esc ending it (recommended).** Guests join a game already going and don't see it. Why: it costs little once the player exists, and the porting inventory's cutscenes row asks for it ("intro on host start").
   - Not now. The intro waits for a later stage (the game menu or the visual-fidelity pass), and item 9 is dropped.
6. **The calendar during the last battle.** **Answered (the owner, 2026-11-29): hold the calendar (the second option).** The genocide is held while the last battle goes on, queued again 7 days on as UQM's gate at the Sa-Matra is; the owner takes the cost that the host can hold it by keeping the battle going, an exception to 3c question 2 for the last battle (read as the whole finale, from the six's destruction to the last battle's end: Co-op rules; confirmed by the owner, 2026-11-29: "hold covers the whole finale, but it basically just stops the genocide", the calendar ticking on for players travelling to the finale, acceptable as the host can't leave it); row 88 changes. UQM's clock stops in battles, so the Kohr-Ah can't finish their genocide while the last battle is fought. The port's clock runs, and the owner decided the calendar runs on time and nobody can stall it (3c question 2). Very late in a frenzy, the genocide's last step could kill the last race mid-battle.
   - **Run on time, as decided for everything else (recommended).** If the genocide completes mid-battle, the game ends as `KOHR_AH_KILLED_ALL` already makes it: the Black Ur-Quan's last talk takes over, freezes the battle, and the game over follows (row 50). Why: it keeps the owner's rule, so no one can stall the calendar, and needs nothing built. The case needs the frenzy down to its last race exactly while the battle goes on, and a player that late has already let the Kohr-Ah kill everyone else. The cost is that the finale can be lost to the calendar, which UQM never allows.
   - Hold the genocide while the last battle goes on, queued again 7 days on, as UQM's own gate at the Sa-Matra waits (`gameev.c:76-81`). The finale is never interrupted, as in UQM. But it breaks the owner's rule: the host can hold the calendar for as long as they keep the battle going without entering the gate, while guests play on elsewhere with the Kohr-Ah stopped. It changes row 88.
7. **Saving in the finale.** **Answered (the owner, 2026-11-29): as recommended.** From the frame the six remnants are destroyed the finale's writes are made, and once the cavalry's talk has said its line its ships are in the host's fleet (`rebel.c:380-389`; that talk is a story pause, which may wait behind another, and a save during a pause is of the game as it stands, row 2). The host's game goes on autosaving every minute and on quitting (`game/scripts/Main.cs:1081-1086, 1497, 1525`); a save made then and loaded as an ordinary save would have the host touch the Sa-Matra again, fight six new remnants and take the cavalry's ships a second time (up to 8 more). UQM's only save in the finale is its game menu on the last battle's encounter screen (`encount.c:76-81`; the save says "Sa-Matra", `save.c:455-458`), whose load shows that encounter screen again, then the pep talk and the battle (`comm.c:1455-1467, 1383-1402`), the cavalry's ships kept. The owner's rule for the encounter screen's menu (3b-1 question 9, `differences.md` row 69) is that a save from it is an ordinary save, the meeting not in it, which here would be the doubling above; `design.md` has the host's save keep everyone's progress.
   - **A save made from the remnants' destruction to the victory loads into the finale where it stood (recommended), an exception to the ordinary-save rule (row 69, stage 4 decision 14) for the finale.** The save records the finale's step: the cavalry due (its ships not yet given) or the last battle due. Whether the cavalry comes is settled at the six's destruction (the civil war, the Yehat alive, the fleet's room), not checked again on load; with no cavalry the step is the last battle due. Loading it puts the host's flagship by the Sa-Matra and goes on from that step: from the cavalry's talk, its ships given then; or from the last battle's encounter screen (then the pep talk and the battle), the cavalry's ships already in the fleet kept and not given again. Guests come back where the save has them (a guest in the last battle at its start, outside it, as stage 4's decision 14 has every battle). Every save works so: the autosave, the save on quitting, and the encounter screen's menu once the game menu stage gives it saving. Why: it's UQM's own load point (with the cavalry's step added, which UQM can't save at), the host's save keeps the group's progress, and a crash or a quit mid-finale costs only the last battle, not the six's fight. Cost: an exception to the owner's ordinary-save rule (row 69, stage 4 decision 14), one more saved state with its step and its load path, and a group can replay the last battle from such a save as often as UQM's player can.
   - No save from the remnants' destruction to the game's end. The host's save refuses (`SaveJson` returning none), which covers the autosave and the save on quitting. The host's save stays the last one before, the Sa-Matra's talk and the remnants' fight saved as before them as every talk and battle is; loading it puts the group back before the touch, with the six and the cavalry again, so no ships are ever doubled. Simpler, but its cost is wider than the host's. Nothing is saved for anyone for the whole finale while guests play on elsewhere: through the cavalry's pause, an encounter screen the host can leave up as long as they like (question 3 keeps the world running), and the last battle however long it lasts. A crash then loses every guest's progress since the six's destruction, against `design.md`'s "the host's save keeps their progress". It needs no exception for the autosave and the save on quitting only narrowly: the encounter screen's menu save, once the game menu stage brings it, would have to refuse on the last battle's encounter screen, unlike UQM's and the ordinary-save rule. A crash or a quit also costs the six's fight, and it differs from UQM, whose save on that screen resumes there.
