# How to try it: the endgame

The endgame makes the Sa-Matra's system real, fights the last battle and ends the game in victory, with UQM's slides, credits and out-takes, and starts a new game with UQM's intro (`docs/plans/endgame.md`). It's built: ten items and the docs. What's left for the later stages is gathered in the plan's "Left for the later stages" and in short at the end of this page.

What you can try (the plan's "What the owner will be able to try"), each in its items' sections below:

- **The Sa-Matra's guards** (item 1). Fly to Delta Crateris (star 313, at 620.0 : 593.5 in hyperspace) and see sixteen groups of Ur-Quan and Kohr-Ah ringing its fifth planet, ignoring you. Meet one and hear the Ur-Quan's (or the Kohr-Ah's) Sa-Matra greeting; retreat, or fight and leave ships of it alive, and you're put back outside the ring, the guard on station at once; a guard destroyed whole puts nobody out.
- **The Sa-Matra without the Pet's help** (item 2). Touch the Sa-Matra (the fifth planet's only moon) and meet its endless fleet: in a guest's ship, retreat; the host's bomb ship can't, and dies there, as UQM's does.
- **The Talking Pet's compulsion and the six** (items 1, 2 and 5). Use the Talking Pet in the system with the host's bomb ship elsewhere: "You still need a weapon of sufficient destructive force to destroy the Sa-Matra", nothing compelled, and the Pet can be used again. With the bomb ship in the system, use it again: every guard flees. A guest touching the Sa-Matra after that still meets the endless fleet. Touch it in the bomb ship and fight the six ships left, three Ur-Quan and three Kohr-Ah (friends fly in by the battle's marker to help); destroy them and hear the Yehat rebels arrive (with the civil war on, the Yehat alive and room in the host's fleet), then the host's encounter screen with the Sa-Matra, then the Talking Pet's pep talk, each talk shown to everyone.
- **In the frenzy, Attack, not Hail** (item 2). Once the Kohr-Ah's frenzy has begun, on a making of the system after the compulsion, the Ur-Quan's greeting at the Sa-Matra always ends in peace if hailed ("So... it is the human slave. ... FLEE!", `INIT_FLEE_HUMAN`, or `SUBSEQUENT_FLEE_HUMAN` once an Ur-Quan talk has been hailed in the frenzy), the six left untouched: pick **Attack** on the encounter screen to fight them.
- **The last battle** (items 3, 4 and 5). The host sends fleet ships first if they like (the flagship the last choice), destroys the eight generators, dodges the yellow comets and green sentinels, and flies the bomb ship into the gate once it has turned black. Friends fly in by the battle's marker to help; only the bomb ship goes through the gate.
- **The ending on every screen** (items 6, 7, 8 and 10). Through the gate the game is won for everyone, wherever they are: each screen fades to black and plays UQM's ending slides (the bomb ship, drawn from its modules, flying out of the Sa-Matra; the captain at the window as it explodes; the closing slides with their words), then the credits with the fifteen races' out-takes over them, and the game ends; nothing is saved after it. **Esc ends the slide sequence playing, not the whole ending: the ending has three sequences, so it takes up to three Escs** (Enter, Space, Alt or Right skips a wait). In the credits, Esc skips an out-take's lines, Left goes a page back and Right a page on; then Up and Down change the speed, and Enter or Esc ends them once they've run through. Or lose the bomb ship and see the game over.
- **The intro** (item 9). Start a new game and see UQM's intro on the host's screen, the game waiting for it (one Esc ends it); have a friend join for the first time and see it on their screen alone, their ship appearing where the host is when it ends; a rejoin shows none.
- **A save in the finale** (item 5). Quit mid-finale and load the save: back at the cavalry's talk or at the Sa-Matra's encounter screen, whichever step it was made at, with no ships doubled. The Kohr-Ah's genocide waits through the finale meanwhile.
- **Every part by the set-up flags** (below): `--start-bomb-ship` (the host's flagship as the bomb ship, at once), `--start-orbit 313:4:0` (touching the Sa-Matra), `--start-state URQUAN_MESSED_UP=1` (the guards compelled; with `KOHR_AH_FRENZY=1` for the frenzy), `--start-battle lastbat` (the last battle alone), `--start-ending [FRAMES]` (the victory and the ending's screens alone) and `--skip-intro`.

Not every step can be played through headless: a headless script can't win the six's fight or fly the last battle to the gate, so those are run by the tests (`SaMatraTests`, `LastBattleTests`, `VictoryTests`) and are for the owner to try windowed (they weren't run by hand); the finale's runs below start from a save.

Each item says what to try, the headless runs that show it (each run as the item was built, its output as it came; where a later item changed a line, a note in brackets says so), what's different from UQM and what's left.

## Set up

As for stage 3c (`docs/how-to-try/stage-3c.md`): build the game (`dotnet build game/Crateris.Game.csproj`) and point `CRATERIS_CONTENT` (or `--content PATH`) at the UQM content package. The commands below are written `godot-mono --headless --path game -- ...`: the Godot 4 .NET (mono) build. Each run is a host: give it `--host --no-upnp --id host --name Host --save FILE`, the save a scratch file of its own (without a `--save`, `--start-state`, `--start-devices` and the like given with no `--start-*` place change the game the host loads: the newest autosave in the saves folder, `user://saves` or `--saves DIR`, or a new game if it has none, autosaved there). The runs below kept the default clock, 45 s a game day.

The testing options the endgame adds or uses (`game/scripts/Options.cs`'s summary lists them all):

- `--start-bomb-ship` (item 2): the host's flagship is the bomb ship at once, where it is: rebuilt as the Chmmr rebuild it without the starbase, the bomb installed (`CHMMR_BOMB_STATE` 3), the Chmmr allied. Set after `--start-state` and `--start-devices` and before the place, so `--start-orbit 313:4:0` touches the Sa-Matra as the bomb ship.
- `--start-orbit 313:4:0` (item 2): touches the Sa-Matra (star 313, the fifth planet's moon): its talk starts at once, the ship never in orbit. `--start-orbit 313:4` orbits the fifth planet, inside the guards' ring (item 1).
- `--start-state URQUAN_MESSED_UP=1` (the guards compelled: none made, the bomb ship's touch meeting the six) and `KOHR_AH_FRENZY=1` (the frenzy: the races of the guards and the endless fleet swapped, the frenzy's greetings), with `YEHAT_CIVIL_WAR=1` for the cavalry.
- `--start-battle lastbat` (item 3): a new game starts in the last battle against the Sa-Matra by Earth, paying nothing; with `--start-bomb-ship` the host's flagship is the bomb's carrier, and the gate reached is the victory (item 6).
- `--start-ending [FRAMES]` (item 6): the victory at once, or once the world has run FRAMES more frames (24 a second), so guests can join first; each screen then plays the ending, the credits and the out-takes. Add `--start-bomb-ship` for the bomb ship's slots in the ending's pictures.
- `--skip-intro` (item 9): a new game without the intro on the host, and a guest's first join without it on the guest. A new game's host and every guest's first join play the intro otherwise (a testing start, `--start-at`, `--start-orbit`, `--start-battle`, `--start-ending` (the victory), and the other place starts, `--start-visit`, `--start-docked`, `--start-encounter` and `--start-quasispace`, plays none on the host, nor does a loaded game), so add it to any run below written before item 9 whose script would run into the intro (the notes in brackets say which).
- `--hello-version N` (item 9's review round 2; testing only): the handshake says this build is protocol N, to try a version mismatch.

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/run_tests.py   # every topic
```

Item 1's tests: `SaMatraTests` (topic `world`: the guards by the frenzy, ignoring the players; a guard's meeting, its talk, its re-form cancelled, only its player put out, another player touching it at once; a Kohr-Ah guard's greeting; a guest leaving mid-battle put out all the same; a guard destroyed whole, the battle won or lost, putting nobody out; a guest retreating while the host fights on put out as they leave, staying so once the guard is destroyed; the Pet used by a guest with the bomb ship elsewhere, then flying there, landed there, in a guard's meeting there and in a guard's battle there; after the compulsion the guards fleeing for everyone, none made after, and the Pet's `HELLO_AFTER_COMPEL_URQUAN`; the guards saved, loaded and made whole again), `SystemGroupTests` (topic `systems`: UQM's own guards replayed frame by frame, below; the reinit with two players' meetings) and `TalkingPetTests` (topic `story`: the place check on the talk's field, every branch).

Item 2's tests: `SaMatraTests` (topic `world`: `gensam.c`'s touch by state against `tests/golden/samatra-world.json`; a guest's touch before and after the compulsion meeting the endless fleet and retreating; the bomb ship's touch before it meeting the endless fleet, unable to retreat; the bomb ship's touch after it meeting the six, a guest joining by the marker, the six destroyed, no salvage, the last battle due and told; a compulsion made during a guest's endless-fleet meeting leaving that meeting as it began; the bomb ship's touch waiting on a guest's Ur-Quan lock, then meeting the six; a guest's Kohr-Ah guard's talk not keeping it waiting, an Ur-Quan guard's doing so; in the frenzy after the compulsion, `INIT_FLEE_HUMAN`, `LoserUrquan` and `bye_wars_over` to peace, then `SUBSEQUENT_FLEE_HUMAN`, the six left each time, then Attack fighting them; `--start-bomb-ship`), `WorldTalkTests` (topic `world`: the Sa-Matra's entry and its fleets), `EncounterScreenTests` (topic `drawing`: the remnants' screen, icons mixed) and `MeetingWireTests` (topic `world`: a mixed fleet's meeting round-trips).

Item 3's tests: `SaMatraBattleTests` (topic `combat`: UQM's own last battle replayed frame by frame from `tests/golden/battle-samatra.json`, each frame also through the wire; with several players, only the carrier ending it at the black gate, sentinels chasing each player's ship, a sentinel's crewless target giving way to a player's ship with crew chosen at random (by the battle's generator, only with two or more to choose from), the knock's cap; the carrier dying as it reaches the gate losing it; the Sa-Matra only as the last battle's side 1, alone; no planet or asteroids, its parts placed on its first frame; its crew unchanged by damage, crew changes and the Syreen's song; no input from the computer; the camera's zoom limit; the world's last battle (no captain's name, refused elsewhere) won by the gate, paying nothing; `--start-battle lastbat` with and without the bomb) and `BattleContentTests` (topic `combat`: its sheets' frames and masks as UQM's loader makes them).

Item 4's tests: `BattleDrawTests` (topic `drawing`: `draw-last`, UQM's own last battle replayed from `tests/golden/battle-samatra.json`, each frame sent as the host sends it to the player the camera follows and drawn by `BattleScreen` as the game's client draws it: the status panel pixel for pixel every frame, the Sa-Matra's captain's window among it, and the space window's calls UQM's at every frame recorded, below; the camera the battle's, never fully in), `BattleScreenTests` (topic `drawing`: another player's own camera never fully in in the last battle, at either zoom, where it is elsewhere; the Sa-Matra's slot its captain's window alone, stamped after the player's slot, nothing more drawn there but an energy change's gauge) and `BattleWireTests` (topic `combat`: the last battle told by its enemy on the wire, to the host and a guest joined by its marker, its parts sent as elements of its own sheets).

Item 5's tests: `LastBattleTests` (topic `world`: the whole finale, the cavalry's lines on everyone's screen, no lock, eight ships given, the screen's view, Attack into the pep talk, each pause's closing lines on a round of its own, the battle with the host's armada (the flagship last), the host's pick, a guest told and joining by the marker, the gate reached, the notices, no salvage or tally; Hail as Attack with no cavalry; a guest holding the Yehat's lock as the six die; the world running while the host's screen is up, and the screen again for a host back; question 7's saves: before the cavalry's ships into their talk, after them into the screen, no ships given twice; one in the last battle, the host at the screen, a guest outside, a fleet ship lost gone; one with no cavalry due; finale saves refused without the bomb ship at the Sa-Matra, condition by condition; a cavalry with room for one giving one Terminator and no Fury; the battle waiting for the host's ship back in flight in the Sa-Matra's system; a guest's Pet talk frozen under the pep talk keeping its "compel that ship"), `KohrAhTests` (topic `story`: a genocide step held a week on at the screen, after a load and in the battle; one due in the cavalry's or the pep talk's pause waiting for its end, then held; none held in a guest's endless-fleet fight or the six's fight, held once they're destroyed; the win ending the hold), `SaMatraTests` (topic `world`: the six's destruction starting the finale, with or without the cavalry), `EncounterScreenTests` (topic `drawing`: the last battle's screen against UQM's, from its meeting), `MeetingWireTests` (topic `world`: its screen over the wire unchanged) and `BattleWireTests` (topic `combat`: its end told with no tally).

Item 6's tests: `VictoryTests` (topic `net`: the gate won with three guests, one in the last battle, one in a battle of its own and one in orbit: the victory in that frame, everyone sent it with the host's flagship's slots and each client showing it, the world stopped (no frame, no ship moving, the other battle frozen), told once, nothing saved, a late guest and a guest who left refused with the victory's words; the carrier dying at the gate the game over, not the victory; `--start-ending` at its frame with a guest in a battle, a story pause on and the host's pause on, at once, refused, and dropped once the game is lost or won at the gate first; the notice's slots on the wire, only the victory's, bad ones refused; the victory taking over the client's screen; every other battle taking no frame in the victory's), `LastBattleTests` (the gate's win the victory), `KohrAhTests` (the win ending the hold with the world), `SaMatraBattleTests` (the gate's win with the carrier alive the victory, dying the game over) and `MeetingWireTests` (protocol 45; `--start-ending` bringing no victory while the flagship waits at its surrender's closing lines). `tools/test_network.py` checks it with real processes (below).

Item 7's tests: `PresentationTests` (topic `drawing`: every scenario of `tests/golden/presentation.json` call for call at its tick: the ending with five flagships, three Escs (one in each sequence), Escs the flushes forget, the skips where they skip and where they don't, and the synthetic show's every opcode edge; three Escs through the ending, each ending only its sequence; the flagship's picture and each of its rotations the pixels UQM's `RotateFrame` made; the player run a frame at a time making the same calls; the screen painted, the flagship on it, and its fades; sscanf's numbers; bilinear scaling's size and hot spot) and `VictoryTests` (the menu keys, a script's too, going to the ending). The recording is made with `--only presentation` (needs the content; a few seconds: `tests/golden/presentation.json`, new; `docs/uqm-data.md`).

Item 8's tests: `PresentationTests` (topic `drawing`: the text's scenarios of `tests/golden/presentation.json` call for call with the others (an Esc in `final`'s first fade, and the synthetic text show reaching every text opcode's edge, without keys and with them); `final`'s 42 lines put up, each faded in and out over 440 ticks in 55 steps; the first words' pixels white and traced in black in `slides.fon`; a transition blending from its source to the new words within its rectangle only; an Esc in a text fade ending the show after it; a `TFO` drawing what its lines' places in the buffer read now; glibc's hex for the colours (14); a text with no font drawing nothing; a text drawn only within its clip) and `FontTests` (topic `content`: `slides.fon` and `base/fonts` loaded from their folders as UQM loads them, and `final`'s 87 lines laid out as UQM's `TextRect` and `_text_blt` lay them out, from `tests/golden/fonts.json`; without the content, which folders are a font and the characters file names give, as glibc's `sscanf` reads them). Both recordings are remade with `--only presentation` and `--only fonts` (needs the content; `docs/uqm-data.md`).

Item 9's tests: `PresentationTests` (topic `drawing`: the intro's five scenarios of `tests/golden/presentation.json` call for call with the others: the whole intro, an Esc in a wait, an Esc in a text fade, an Esc the first flush forgets, and skips where they shorten the intro and where its `SYNC`s make them up; one Esc ending the intro, its half-second fade to black after, the words it put up before; the intro run a frame at a time making the same calls, with no flagship and no flagship drawn), `SessionTests` (topic `world`: a new game starting with the intro on the host's screen, the game held under the host's pause and the pause key refused until it ends, and none for a loaded game, a testing start or `--skip-intro`; a first join watching the intro, its ship made at the host's place when it ends, the host having moved; a rejoin playing none; a disconnect mid-intro making no ship, the next join a first join with the intro again; a player watching the intro holding their place among the four; a join during a story pause playing the intro, then watching the pause; a first join with the host hypnotised playing the intro, then the host's log; the victory during an intro taking over the screen and making no ship; the intro taking the menu keys and the ship none). `tools/test_network.py` gained a new game's host playing its intro and a first join, a rejoin and a disconnect mid-intro over the wire. The recording: `--only presentation` (needs the content; about 30 seconds: the intro's five scenarios added, the earlier ones unchanged; `docs/uqm-data.md`).

Item 10's tests: `CreditsTests` (topic `drawing`: every scenario of `tests/golden/credits.json` call for call at its tick: the out-takes with no key but the last and with keys in them and on the credits, the speeds there and back, the credits scrolled back once run through and run through again, the main menu's credits cancelled and timed out, the recorder's synthetic table for the layout's edges, and its short table stopped near its start and resumed; the same credits a little at a time as the client runs them; the fonts' leading and space; every out-take run against a blank story, nothing thrown, over in peace, its own lines said, the Zoq-Fot-Pik's fourteen from its two speakers in turn; the client's out-takes over the credits, each lasting as long as the communication screen plays its lines, a page on, a skip, a Left a page back, a Left in a last replay playing only the last page and a second Left there the page before it, the Zoq-Fot-Pik's Rights from its last page but one (to the last) and from its last (the end), the screen's own `Back` (a page back, the last page alone after the lines, the talk's intro not run again mid-lines but run after them), the windows as tall as the races' pictures; and `RecordedPagesAreTheOutTakes`, the recording's stand-in giving each out-take as many pages as the port's communication screen pages its lines into) and `TalkTests` (topic `talk`: each out-take says what UQM's script said on its recorded won-last-battle start, event for event). The recording is remade with `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PACKAGE --only credits` (about four minutes, most of it building the other programs).

The recordings are remade with `golden_uqm.py`'s `--only`, item by item (each needs `--uqm`; most need `--content`). Item 1's: `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PACKAGE --only system-groups` (about 15 seconds; code and the masks of a system's sheets): `tests/golden/system-groups.json` gained three scenarios at Delta Crateris (`docs/uqm-data.md`). Item 2's: `--only system-groups` (its review round 1 added a fourth Delta Crateris scenario, the Sa-Matra touched after the compulsion, its battle fought), `--only samatra-world` (a few seconds, code only: `tests/golden/samatra-world.json`, new) and `--only encounter-screens` (needs the content: the remnants' screen added, the earlier scenarios unchanged). Item 3's: `--only battle-samatra,battle-masks` (needs the content; about a minute: `tests/golden/battle-samatra.json`, new, and the Sa-Matra's sheets added to `battle-masks.json`; the other battle recordings re-record as before). Item 4's: `--only battle-draw` (needs the content; about 20 seconds: `draw-last` added to `tests/golden/battle-draw.json`, replaying `battle-samatra.json`'s `samatra-bomb` in the draw build; the two earlier fights re-record unchanged). Item 5's: `--only encounter-screens` (needs the content: the last battle's screen added, `last-battle`, the earlier scenarios unchanged).

## Item 1: the Sa-Matra's guards

Delta Crateris is star 313 (620.0 : 593.5 in hyperspace); the Sa-Matra is its fifth planet's only moon. What there is to do:

1. **The guards.** Coming into the system with nobody there (a fresh making), while the Talking Pet hasn't compelled the Ur-Quan, makes sixteen guard groups of fourteen ships each, as `gensam.c`'s `BuildUrquanGuard` does: twelve Ur-Quan and four Kohr-Ah (in the frenzy, `KOHR_AH_FRENZY`, twelve Kohr-Ah and four Ur-Quan), on station 1600 units round the fifth planet, slowly circling it, ignoring every player. Every making writes them whole, so guards destroyed on one visit are back on the next (once everyone has left the system and someone comes in again). They're the system's groups, shared by everyone there, as any system's are.
2. **Meeting one.** Touching a guard meets it, under its race's lock, with its race's Sa-Matra talk: the Ur-Quan's "You may not approach the ancient Sa-Matra, the symbol of Ur-Quan dominance! ...", the Kohr-Ah's "FILTH! YOU may NOT approach the Sa-Matra. ...", hostile, so a battle follows. As the meeting's player comes back into flight with the guard still there (retreated from its battle, or the battle over with ships of the guard left) they're put 3000 units out from the fifth planet along the line to where they were, outside the ring, and the guard is on station and solid at once (its re-form cancelled, `reinitNpcs`); nobody else in the system is moved. A guard destroyed whole puts nobody out. A battle with a guard turns no race on the players (no group chases there).
3. **The Talking Pet there.** Used in the system (from the Devices list, in flight or in orbit), the Pet's talk:
   - **without the bomb installed**, what's missing, as stage 3c's;
   - **with the bomb installed but the host's bomb ship elsewhere** (the owner's rule, the plan's question 1): "You are not yet ready to face the Ur-Quan in a final confrontation, Captain" and "You still need a weapon of sufficient destructive force to destroy the Sa-Matra", peace, nothing compelled, and the Pet can be used again;
   - **with the bomb ship in the system** (flying, orbiting, landed, or in a meeting, talk or battle there): "I sense the presence of my ancient slaves. ...", three replies, "Employ your powers! Confuse the Ur-Quan!" the way out: "Okay. Now, whatever you do, once I've started DON'T LEAVE THE STAR SYSTEM! ...". As its talk ends (`URQUAN_MESSED_UP`; or as another player's meeting there ends first, during the Pet's closing lines) every guard flees the system, ignoring everyone, untouchable; a guard another player is meeting then flees once that meeting is over (that player isn't put out);
   - **once compelled**, wherever the bomb ship is: "WHAT ARE YOU DOING, IDIOT!! DON'T TALK TO ME! GO ATTACK THE SA-MATRA!!" (`HELLO_AFTER_COMPEL_URQUAN`).
4. **After the compulsion.** The next time the system is made (everyone gone, then someone back) no guard is made. The Sa-Matra's touch itself is item 2's (below).
5. **Saving.** The guards are saved with their system as the other special systems' own groups are (save version 18, unchanged), and a save loads them where they were.

Tried headless, each host with `--host --no-upnp --id host --name Host --save FILE` (a scratch file):

- The guards made: `--start-at 6200:5925 --script "thrust:40,none:100" --quit-after 160` (the ship just below the star in hyperspace, flying up into it): "Starting in hyperspace at 6200:5925", "Saw host OuterSystem at frame 20"; the save's `system_groups` has star 313 with `"defined": "SAMATRA_DEFINED"` and 16 groups, every one's task 7 (`ON_STATION | IGNORE_FLAGSHIP`), and the own groups `SAMATRA_DEFINED`'s 16, twelve `URQUAN_SHIP` and four `BLACK_URQUAN_SHIP`, 14 ships each. Loaded (`--load FILE --save OTHER --quit-after 30`): "Saw host OuterSystem at frame 160", the same 16 groups in star 313.
- In the frenzy: the same with `--start-state KOHR_AH_FRENZY=1`: "Starting with 1 story field set (KOHR_AH_FRENZY=1)"; the own groups twelve `BLACK_URQUAN_SHIP` and four `URQUAN_SHIP`, 14 ships each.
- After the compulsion: the same with `--start-state URQUAN_MESSED_UP=1`: star 313's draw with no own groups (`"defined": null`) and no groups, and no `SAMATRA_DEFINED` among the own groups.
- A guard met, fought and retreated from: `--start-orbit 313:4 --start-state STARBASE_AVAILABLE=1 --encounter-choice hail --script "none:10,up:1,none:3,select:1,none:5,thrust:290,none:60,takeoff:400" --quit-after 1000` (out of the fifth planet's orbit by the menu's Navigate, then straight out of its inner system into the ring; the starbase so a retreat is allowed):

  ```
  Saw host Orbit at frame 0
  Leaving orbit
  Saw host InnerSystem at frame 16
  Saw host OuterSystem at frame 265
  host at the encounter screen: 14 Ur-Quan ships, hail or attack
  host talks to the Ur-Quan
    Ur-Quan: You may not approach the ancient Sa-Matra, the symbol of Ur-Quan dominance!
  Your presence here is further violation of the slave laws
  which your species have already violated so flagrantly.
  We cannot tolerate such insubordination!
  Your species' penalty shall be annihilation!
    The talk with the Ur-Quan ends: hostile
  host hears the Ur-Quan's closing lines
  Saw host Talk at frame 303
  Closing lines heard
  host: the closing lines heard
  host fights the Ur-Quan
  Saw host Battle at frame 376
  In battle against the urquan.
  Battle notice: Joined In battle against the urquan.
  host's meeting with the Ur-Quan is over
  Battle 1 against the urquan lost: host retreated
  Saw host OuterSystem at frame 539
  You got away.
  Battle notice: Ended You got away.
  ```

  With the script's `takeoff:180,none:400` and `--quit-after 541` (a save two frames after the retreat): the host's flight at rest at (3218, 2924), zoom 2048, 2,987 units from the middle of the ring (the sixteen guards' mean place; the guards are 1525 to 1670 from it as they circle, so the ring's middle is a little off the planet's place, and the ship is 3000 out from the planet); every guard's task 7 and counter 0 (none re-forming), each with its 14 ships.
- The Pet with the bomb ship elsewhere, two players: the host `--port 24700 --start-at 6200:5925 --start-extinct urquan,blackurq --start-state CHMMR_BOMB_STATE=3,SLYLANDRO_MULTIPLIER=0 --start-devices TALKING_PET_DEVICE,ROSY_SPHERE_DEVICE --script "none:300,give:1,none:5,up:1,none:3,up:1,none:3,menuright:1,none:3,select:1,none:5,give:1,none:1200" --quit-after 1300` (the host's ship, the bomb ship, stays in hyperspace by the star and gives the guest the Pet; the Ur-Quan and the Kohr-Ah made extinct only so no hyperspace group meets the guest on the way in, the guards are made all the same), and four seconds later a guest `--join 127.0.0.1 --port 24700 --name Guest --id guest-1 --script "none:420,thrust:40,none:120,cancel:1,none:5,down:1,none:5,select:1,none:5,down:1,none:5,select:1,none:5,select:1,none:400" --quit-after 1100` (into the star, then the system menu's Manifest, Devices, the Pet) *[since item 9 the guest's first join plays the intro first, and its script, running meanwhile, would end it with its `cancel:1` and press the rest into the wrong screens: add `--skip-intro` to the guest to run it as written]*. The host's log:

  ```
  Guest (guest-1): Joined
  Saw guest-1 Hyperspace at frame 104
  host gave guest-1 the Talking Pet
  You gave Guest the Talking Pet.
  Gift from host to guest-1: the Talking Pet
  host meets a group of 1 Slylandro ship
  ...
  Saw guest-1 OuterSystem at frame 543
  guest-1 used the TALKING_PET_DEVICE: Used
  guest-1 talks to the Talking Pet
    Talking Pet: You are not yet ready to face the Ur-Quan in a final confrontation, Captain
    Talking Pet: You still need a weapon of sufficient destructive force to destroy the Sa-Matra
    The talk with the Talking Pet ends: peace
  guest-1 hears the Talking Pet's closing lines
  ...
  guest-1's meeting with the Umgah is over
  host: Guest made peace with the Umgah.
  ```

  (a Slylandro probe met the host in hyperspace all the same, its encounter screen left up, the host's ship still out of the system). The save: `CHMMR_BOMB_STATE` 3, `AWARE_OF_SAMATRA` 1, no `URQUAN_MESSED_UP` or `READY_TO_CONFUSE_URQUAN`; star 313's 16 guards all task 7.
- The Pet with the bomb ship there: `--start-orbit 313:4 --start-state CHMMR_BOMB_STATE=3 --start-devices TALKING_PET_DEVICE --script "none:10,down:1,none:3,down:1,none:3,select:1,none:5,down:1,none:5,select:1,none:5,select:1,none:100,up:1,none:3,select:1,none:1200" --meeting-replies 2 --quit-after 1400` (the orbit menu's Manifest, Devices, the Pet; then out of orbit):

  ```
  Saw host Orbit at frame 0
  Using device 1
  host used the TALKING_PET_DEVICE: Used
  Device used: Used
  host talks to the Talking Pet
    Talking Pet: I sense the presence of my ancient slaves.
  It is time, Captain.
    host's reply 0: What now, Dnyarri?
    host's reply 1: I'm scared, Dnyarri. What if this doesn't work?
    host's reply 2: Employ your powers! Confuse the Ur-Quan!
    host chose reply 2
    Talking Pet: Okay. Now, whatever you do, once I've started
  DON'T LEAVE THE STAR SYSTEM!
  We've only got one chance at this, let's make it good!
  Here I go...
    The talk with the Talking Pet ends: peace
  host hears the Talking Pet's closing lines
  Saw host Talk at frame 37
  Closing lines heard
  host: the closing lines heard
  host's meeting with the Umgah is over
  Saw host Orbit at frame 110
  Leaving orbit
  Saw host InnerSystem at frame 143
  ```

  The save: `URQUAN_MESSED_UP` 1, `AWARE_OF_SAMATRA` 1, `CHMMR_BOMB_STATE` 3; star 313's 16 guards each task 6 (`FLEE | IGNORE_FLAGSHIP`), destination 0, out of the system (`in_system` false).

Not tried by hand: a guest meeting a guard while others fly on, the bomb ship landed or in a guard's meeting there as the Pet compels, the Pet once compelled with the bomb ship elsewhere, a guest leaving mid-battle with a guard; `SaMatraTests` runs them all. Not run windowed (the guards are drawn as any system's groups are).

### What's different from UQM

Row 95 (new: the guards shared, only the meeting's player put out (not after a guard destroyed whole), any meeting's end but a touch of the Sa-Matra's cancelling the re-form of every guard nobody else is meeting, the compulsion only with the host's bomb ship in the system, every guard fleeing for everyone as the Pet's talk ends) and row 72 (closed: the special systems' groups all made).

### Known limits of item 1

- **The Sa-Matra's touch** did nothing when item 1 was built; item 2 (below) starts its talk.
- **The guards circle the ring** as UQM's do; a guard in a meeting stays where it met its player meanwhile, so the guard behind it on the ring can close up on it while the others fly on.
- **The place check is asked as the Pet's talk is made** (as it's used): the bomb ship leaving the system during the talk doesn't change what the Pet says.
- **A meeting in any system that ends without a battle** left the ship's velocity as it was when this item was built (UQM stops the flagship before and after every encounter); the guards' meetings always end in a battle, whose start stops the ship, so it was at rest where it's put out all the same. Since the owner's decision of 2026-11-30 every meeting's ship is stopped going in and coming out, as UQM's (`docs/differences.md` rows 69 and 71), so a talk with a guard leaves it at rest where it's put out too.

## Item 2: the Sa-Matra's touch

The Sa-Matra is Delta Crateris's fifth planet's only moon (star 313). Touching it (flying into it in the fifth planet's inner system) never orbits it: it starts the Ur-Quan's talk there, any player's ship at any time, with the system's groups put aside meanwhile. What the touch brings is fixed as it's made, by who touched it:

1. **Before the Talking Pet's compulsion** every touch meets the endless fleet: the Ur-Quan's, or the Kohr-Ah's in the frenzy (`KOHR_AH_FRENZY`), under the Ur-Quan's talk. While the guards are there it greets with "You may not approach the ancient Sa-Matra..." (hostile: the encounter screen, then a battle). A guest's ship can retreat; the host's bomb ship can't (UQM's certain game over, kept).
2. **After the compulsion** (`URQUAN_MESSED_UP`): the host's bomb ship (the host's flagship with the Chmmr's bomb installed) meets the six remnants, an Ur-Quan and a Kohr-Ah in turn, three of each with full crews; any other ship meets the endless fleet as before. With no guards made the greeting is the Ur-Quan's own visits' (in the frenzy "So... it is the human slave. ... FLEE!", `INIT_FLEE_HUMAN`, or `SUBSEQUENT_FLEE_HUMAN` once an Ur-Quan talk has been hailed in the frenzy, which ends in peace however it's answered: the six left, six afresh at the next touch). **So in the frenzy pick Attack, not Hail, on the encounter screen to fight the six** (headless, `--encounter-choice attack`; a run below).
3. **The fight there pays nothing** and shows no tally (`URQUAN_PROTECTING_SAMATRA`, the meeting's own: everyone else's battles meanwhile pay as ever). Others join by the battle's marker, at the Sa-Matra itself. Flying in, a ship may either enter the marker's reach and join, or touch the moon first (by its approach and speed: the marker sits a little off the moon's centre, its reach 8 pixels, a placeholder setting the game doesn't let the host change), which is a touch of its own, its fleet by the toucher. **Host, beware:** the bomb ship can't retreat from the endless fleet either way in: joining a guest's fight with it there (before the compulsion or after it), or touching the moon itself before the compulsion. The game is then lost: touching the moon too early is UQM's own; joining a guest's fight is the owner's decision (2026-12-04: the bomb ship flies into the same situation as UQM's, which can't escape). Keep the bomb ship clear of the Sa-Matra while a guest fights the endless fleet there.
4. **After a fight there that leaves ships** (the endless fleet retreated from: the bomb ship can't retreat, so the six's fight ends with them destroyed or the game lost), the race of the fleet's first ship turns its guards on the players as the ship comes back into flight, as UQM's do after any battle in a system: the Ur-Quan guards, or the Kohr-Ah ones in the frenzy (the endless fleet's race), the others in the system told they turn on them. A touch that ends without a fight, or with the six destroyed, turns nobody.
5. **The six destroyed**: the last battle is due (with the Yehat rebels' cavalry first, if the civil war has them, the Yehat live and the host's fleet has room). It comes with item 5; until then the ship flies on by the Sa-Matra and its player is told: "The Ur-Quan's last ships at the Sa-Matra are destroyed: the last battle comes in a later version, so the ship flies on." Saving goes on as before. *[Since item 5 the finale follows, below; the notice is gone.]*
6. **The Ur-Quan's lock.** A touch while another player holds the Ur-Quan's lock (talking with the Ur-Quan anywhere, an Ur-Quan guard, or the Sa-Matra's own talk) starts nothing: the ship stays by the moon and is told who's talking. A Kohr-Ah guard's talk holds the Kohr-Ah's lock, so it doesn't keep the touch waiting.
7. **`--start-bomb-ship`** (host): the host's flagship is the bomb ship at once, where it is, rebuilt as the Chmmr rebuild it without the starbase (its modules moved to the back, the bomb's ten in front, a thruster in every drive slot and jets in every jet slot; its crew kept as the pods allow, no landers, 1,000,000 RU) and the bomb installed (`CHMMR_BOMB_STATE` 3, the Chmmr allied). Set after `--start-state` and `--start-devices`, before the place, so `--start-orbit 313:4:0` touches the Sa-Matra as the bomb ship.

Tried headless, each host with `--host --no-upnp --port 24760 --id host --name Host --save FILE` (a scratch file):

- A touch before the compulsion, the host not the bomb ship, attacking and retreating: `--start-orbit 313:4:0 --start-state STARBASE_AVAILABLE=1 --encounter-choice attack --script "none:20,takeoff:400" --quit-after 600`:

  ```
  Starting with 1 story field set (STARBASE_AVAILABLE=1)
  Starting in orbit: star 313 planet 4 moon 0
  Hosting on port 24760.
  Saw host Talk at frame 0
  host at the encounter screen: an infinite fleet of Ur-Quan ships, hail or attack
    The talk with the Ur-Quan ends: hostile
  host fights the Ur-Quan
  Saw host Battle at frame 1
  In battle against the urquan.
  Battle notice: Joined In battle against the urquan.
  host's meeting with the Ur-Quan is over
  Battle 1 against the urquan lost: host retreated
  Saw host InnerSystem at frame 170
  You got away.
  Battle notice: Ended You got away.
  ```

  (Escape held from frame 20; with it held only from frame 120 the flagship was destroyed first, frame 298, and the game was over.) *[Since item 2's review round 1 a fight there that leaves ships turns the Ur-Quan guards on the players (point 4): run again for item 11, the log went on past the retreat with a guard of 14 Ur-Quan meeting the host at frame 380 ("host at the encounter screen: 14 Ur-Quan ships, hail or attack"), fought and retreated from ("Battle 2 against the urquan lost: host retreated", "Saw host InnerSystem at frame 544").]*
- The bomb ship after the compulsion meets the six and can't run: `--start-state URQUAN_MESSED_UP=1,STARBASE_AVAILABLE=1 --start-bomb-ship --start-orbit 313:4:0 --encounter-choice attack --script "none:20,takeoff:300" --quit-after 330`:

  ```
  Starting with 2 story fields set (URQUAN_MESSED_UP=1, STARBASE_AVAILABLE=1)
  The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)
  Starting in orbit: star 313 planet 4 moon 0
  Hosting on port 24760.
  Saw host Talk at frame 0
  host at the encounter screen: 6 Ur-Quan ships, hail or attack
  The Chmmr's bomb is installed in host's flagship (2155-02-17)
    The talk with the Ur-Quan ends: hostile
  host fights the Ur-Quan
  Saw host Battle at frame 1
  In battle against the urquan.
  Battle notice: Joined In battle against the urquan.
  host's meeting with the Ur-Quan is over
  Battle 1 against the urquan lost: host destroyed
  Game over: the flagship was lost
  ```

  (Escape held from frame 20 to the end: no retreat; the six are three Ur-Quan and three Kohr-Ah, the log naming the talk's race.)
- In the frenzy after the compulsion, the bomb ship hails: `--start-state URQUAN_MESSED_UP=1,KOHR_AH_FRENZY=1 --start-bomb-ship --start-orbit 313:4:0 --encounter-choice hail --meeting-replies 0,2 --quit-after 700`:

  ```
  host at the encounter screen: 6 Ur-Quan ships, hail or attack
  The Chmmr's bomb is installed in host's flagship (2155-02-17)
  host talks to the Ur-Quan
    Ur-Quan: So... it is the human slave.
  How strange. I would have thought your species was extinct by now.
  We have a suggestion for you.
  FLEE! Run as fast and as far as your ship will take you.
    host's reply 0: Why should we run away?
    host's reply 1: So what happens now?
    host's reply 2: So what happens to you?
    host's reply 3: Well, it's been less than uplifting. Bye.
    host chose reply 0
    Ur-Quan: Because you are doomed if you remain here!
  ...
    host chose reply 2
    Ur-Quan: Farewell human. I hope your species survives.
    The talk with the Ur-Quan ends: peace
  host hears the Ur-Quan's closing lines
  Closing lines heard
  host: the closing lines heard
  host's meeting with the Ur-Quan is over
  Saw host InnerSystem at frame 75
  ```
- In the frenzy after the compulsion, **Attack, not Hail**, fights the six (run for item 11): the same with `--encounter-choice attack` and no replies, `--quit-after 120`:

  ```
  Starting with 2 story fields set (URQUAN_MESSED_UP=1, KOHR_AH_FRENZY=1)
  The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)
  Starting in orbit: star 313 planet 4 moon 0
  Hosting on port 24760.
  Saw host Talk at frame 0
  host at the encounter screen: 6 Ur-Quan ships, hail or attack
  The Chmmr's bomb is installed in host's flagship (2155-02-17)
    The talk with the Ur-Quan ends: hostile
  host fights the Ur-Quan
  Saw host Battle at frame 1
  In battle against the urquan.
  Battle notice: Joined In battle against the urquan.
  ```

  Windowed, the encounter screen's choices are "> Hail <   Attack   Game menu", the cursor on Hail: Down, then Enter, picks Attack (a script's `down:1,none:3,select:1`).

Not tried by hand: destroying the six (a headless script can't win that fight; `SaMatraTests` destroys them with a guest joined by the marker), the lock cases, a guest's touch after the compulsion, the guards turning after a fight that leaves ships, and the bomb ship joining a guest's endless-fleet fight; `SaMatraTests` runs them all. Not run windowed.

### What's different from UQM

Row 96 (new: the touch with several players, its fleet fixed at the touch by the toucher, `URQUAN_PROTECTING_SAMATRA` the meeting's own, the last battle due but not yet started, the bomb ship joining a guest's endless-fleet fight), row 36 (`URQUAN_PROTECTING_SAMATRA` among the fields not shared) and row 27 (the Sa-Matra's talk started).

### Known limits of item 2

- **The last battle** (the cavalry, the Sa-Matra's encounter screen, the Pet's pep talk and the battle) is item 5's: the six destroyed only tell the bomb ship's player, and the ship flies on. Nothing of it is saved: a save afterwards loads as any, and the next touch meets six afresh. *[Built in item 5, below.]*
- **The talk's race names the log's lines**: a fleet of Kohr-Ah ships (in the frenzy, or the remnants) is "Ur-Quan ships" in the host's log and the notices, as UQM's talk is the Ur-Quan's (but the notice of a race turning on the players after the fight names the race that turns); the encounter screen shows each ship's own icon.
- **A guest flying in during the bomb ship's fight with the six** may join the six by the marker, or, by its approach and speed, touch the moon first: a touch of its own, meeting an endless fleet of its own (the Ur-Quan's lock is free once a talk's battle has begun).

## Item 3: the Sa-Matra as a ship

The Sa-Matra's battle code (`lastbat.c`) and the last battle's rules, in the engine: not reached through the game (item 5), and as item 3 was built not drawn as UQM draws it (item 4 draws it), so it's tried headless with `--start-battle lastbat` (host), which starts a new game after the opening in the last battle by Earth, paying nothing:

1. **The Sa-Matra** sits at the arena's centre, facing up, unmoving, its crew never changing whatever hits it (no weapon, crew-stealing or not, takes any). On its first frame it places eight generators round itself, its turret and its gate (below the hull). There is no planet and there are no asteroids, and the camera never zooms fully in.
2. **While any generator lives** it launches up to three yellow comets (homing, 2 damage each, each spawning the next as it fades) and up to four green sentinels, which chase a player's ship and knock it back; its gate hurts a player's ship touching it (1 a frame) and destroys players' shots. A generator takes 15 hits.
3. **With every generator gone** the gate turns black and solid. The bomb's carrier (the host's flagship with the Chmmr's bomb installed, `--start-bomb-ship` with `--start-battle lastbat`) touching it ends the battle, won if the flagship is still alive (its last crew lost in that frame, the game is over) *[since item 6, won is the victory, the game's end for everyone: item 6, below]*; any other ship, a guest's or the host's fleet ship, bounces off it and the battle goes on.
4. **No input from the computer**: the Sa-Matra's side does nothing but what `lastbat.c` does by itself.

Tried headless, each host with `--host --no-upnp --port 24760 --id host --name Host --save FILE` (a scratch file), the ship given no keys:

- Without the bomb: `--start-fleet "" --start-battle lastbat --quit-after 600`:

  ```
  New game
  Starting in the last battle against the Sa-Matra by Earth, without the bomb
  Hosting on port 24760.
  Saw host Battle at frame 0
  In battle against the lastbat.
  Battle notice: Joined In battle against the lastbat.
  Battle 1 against the lastbat lost: host destroyed
  Game over: the flagship was lost
  Saw host InnerSystem at frame 389
  Your ship was destroyed fighting the lastbat.
  ```

  (Sitting still, the new game's flagship is worn down by the comets and sentinels and the gate stays shut.) *[Since item 5 the logs name it "the Sa-Matra": run again for item 11, "In battle against the Sa-Matra.", "Battle 1 against the Sa-Matra lost: host destroyed" and "Your ship was destroyed fighting the Sa-Matra.", the frames the same.]*
- With the bomb: `--start-bomb-ship --start-fleet "" --start-battle lastbat --quit-after 1500`:

  ```
  New game
  The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)
  Starting in the last battle against the Sa-Matra by Earth, carrying the bomb
  Hosting on port 24760.
  Saw host Battle at frame 0
  The Chmmr's bomb is installed in host's flagship (2155-02-17)
  In battle against the lastbat.
  Battle notice: Joined In battle against the lastbat.
  Battle 1 against the lastbat lost: host destroyed
  Game over: the flagship was lost
  ```

  *[Since item 5 the logs name it "the Sa-Matra": run again for item 11's review, "In battle against the Sa-Matra.", "Battle 1 against the Sa-Matra lost: host destroyed", then, as the run above, "Saw host InnerSystem at frame 389" and "Your ship was destroyed fighting the Sa-Matra."]*

Not tried by hand: destroying the generators and flying into the gate (a headless script can't fly that fight; the recording's `samatra-bomb` does it in UQM's engine and `SaMatraBattleTests` replays it frame by frame, and tests the world's win by the gate). Not run windowed as item 3 was built (item 4's runs are).

### What's different from UQM

Row 52 (the gate ends the battle for the bomb's carrier, the host's flagship flown as itself) and row 48 (a sentinel's target whose crew is gone gives way to a player's ship with crew chosen at random, the owner's decision on reading (q); with only one left, that one). The comets, sentinels and gate touch every player's ship, as UQM's touch its one (all are side 0).

### Known limits of item 3

- **Not drawn as UQM draws it** *[drawn as UQM draws it since item 4, below]*: a windowed client stamps the Sa-Matra, its parts, comets and sentinels as it does any battle's elements (seen in a windowed run: a comet and a sentinel near the ship), but the status panel shows the Sa-Matra's captain's window over a crew and energy display, and the players' own cameras still zoom fully in; item 4 draws it as UQM does and checks it against UQM's drawing.
- **Not reached through the game**: only `--start-battle lastbat` starts it; the win ends the battle and nothing follows (item 5 brings the encounter screen, the pep talk and the victory). The logs call it "the lastbat". *[Reached through the game since item 5, and the logs call it "the Sa-Matra"; the victory is item 6's.]*

## Item 4: the Sa-Matra drawn

The last battle as UQM draws it, on each player's screen: the Sa-Matra's sprites were already loaded with every other ship's (its hull sheet, its weapon sheet of sentinels, comets and blasts, and its special sheet of generators, at the three sizes, and its captain's window), and its elements go to the clients as any battle's. What item 4 adds is checked against UQM's own drawing (`tests/golden/battle-draw.json`'s `draw-last`):

1. **The space window**: the Sa-Matra's hull at the arena's centre; its turret's furnace cycling (the hull sheet's frames 1 to 10) and its gate below it, a blue force field cycling (frames from 11) while generators live, then drawn as a black filled stamp; the eight red generators (the special sheet's frames 0 to 9) and their deaths (9 to 21); the yellow comets (the weapon sheet's 24 to 29); the green sentinels (0 to 5) and their deaths (6 to 11); and the blasts of their hits on the weapon sheet's frames 16 to 29 (a weapon whose sheet has more than 16 frames blasts on its own). Element by element, place, sheet, frame and colour, as UQM's `DrawBatch` draws them.
2. **The status panel**: the top slot is the Sa-Matra's captain's window alone, a picture of the whole slot (its name, "SA-MATRA", in it), stamped as the battle starts in place of a ship's crew and energy display; nothing more is drawn there (no keys, crew or explosion). Its last row is the player's slot's top row, drawn after the player's slot as UQM's is; a player's next ship coming in draws its panel over that row, as UQM's does.
3. **The cameras**: the battle's camera (the one the followed player sees) never zooms fully in, as item 3 made it; since item 4 every other player's own camera keeps the same limit (the smooth zoom at least 2x, the step zoom a step out). A client tells the last battle from its enemy, the Sa-Matra, which is fought nowhere else: nothing new on the wire (protocol 43).

Tried windowed (a host under `xvfb-run`, `--host --no-upnp --port 24761 --id host --name Host --save FILE`, a scratch file, the ship given no keys; `--screenshot FILE.png` taken as it quits):

- With the bomb: `--start-bomb-ship --start-fleet "" --start-battle lastbat --quit-after 260 --screenshot bomb.png`:

  ```
  New game
  The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)
  Starting in the last battle against the Sa-Matra by Earth, carrying the bomb
  Hosting on port 24761.
  Saw host Battle at frame 0
  The Chmmr's bomb is installed in host's flagship (2155-02-17)
  In battle against the lastbat.
  Battle notice: Joined In battle against the lastbat.
  ```

  The screenshot: the status panel's top half the Sa-Matra's captain's window, the flagship's panel below it (Vindicator, Zelnick, crew 44 of 51 by then); in the space window the stars and two green sentinels coming; the minimap shows the flagship and the Sa-Matra far apart.
- Without the bomb: `--start-fleet "" --start-battle lastbat --quit-after 260 --screenshot nobomb.png`: the same lines but "Starting in the last battle against the Sa-Matra by Earth, without the bomb" and no bomb line, and the same screen: nothing in the drawing tells the bomb's carrier (the black gate is drawn alike; only the carrier's touch ends the battle).

At the default arena (1.5 times UQM's each way, `differences.md` row 7) the flagship starts farther from the Sa-Matra than the widest view shows, so the camera, between them, shows neither until the ship closes in; the minimap shows both. The Sa-Matra itself, its parts and the black gate were seen by drawing the recorded `samatra-bomb` battle (UQM's arena) through `BattleScreen` frame by frame, as the client does: the generators round the hull with the gate's force field below at frame 200, the hull alone with the gate black once the generators are gone at frame 1,060.

### What's different from UQM

Row 6: another player's own camera in the last battle keeps the battle's zoom limit (UQM has one camera). The arena's size is row 7's, as in every battle.

### Known limits of item 4

- **Not reached through the game**: only `--start-battle lastbat` starts it (item 5 brings it from the world). The logs and status lines still call it "the lastbat". *[Both since item 5: reached from the world, and called "the Sa-Matra".]*
- **No sounds**: the Sa-Matra's sounds are the audio stage's, as every battle's. *[since stage 6c the game has its sound: `docs/how-to-try/audio.md`]*

## Item 5: the last battle in the world

The host's bomb ship destroying the six remnants at the Sa-Matra (item 2) starts the finale, as UQM's `gensam.c` starts `IN_LAST_BATTLE`. It goes, step by step, each once nothing else holds it (another story pause, the host's pause, the host away):

1. **The Yehat rebels' cavalry** (only if, as the six die, the civil war has them, the Yehat live and the host's fleet has room): their talk as a story pause for everyone, the host replying (it has no replies), taking no lock. As it begins their ships join the host's fleet, half Yehat Terminators (rounded up) and half Pkunk Furies, up to the fleet's room (a room of 1 gives one Terminator). Its closing line is held until the host has heard it.
2. **The host's encounter screen**: the Sa-Matra's picture, no ships, "Encounter at Delta Crateris Planet V"; Hail and Attack both go on (UQM's Attack hails there), and the host has the game menu entry as on any encounter screen. It's outside the story pauses: the world runs while it's up, and only the host's screen shows it. It comes up once the host's ship is in flight in the Sa-Matra's system (not in orbit, on a planet, in a talk or battle).
3. **The Talking Pet's pep talk**: a story pause for everyone again, its closing lines held for the host, whoever holds the Pet.
4. **The last battle** at the Sa-Matra's place (item 3's battle, item 4's drawing): the host picks from the pick screen, the fleet's ships with the flagship last in its armada; others join by the battle's marker once the host has picked, and everyone else is told "Host is fighting the Sa-Matra." No salvage, no tally, no battle-won screen.
5. **Its end.** The bomb ship lost: the game over, as before. The bomb ship through the gate: the host's log says "The bomb ship is through the Sa-Matra's gate.", and every player present is told "Host's bomb ship flew into the Sa-Matra's gate: the last battle is won. The victory comes in a later version, so the game goes on." (The victory, for everyone, is item 6.) *[Since item 6 the gate is the victory (below); that notice is gone.]*
6. **The genocide waits.** From the six's destruction to the battle's end a step of the Kohr-Ah's genocide falling due waits 7 days at a time, in the frenzy or not (UQM's clock never runs in the finale); one falling in the cavalry's or the pep talk's pause waits for the pause's end, as the clock does, and is held then. The world and its clock run on. Only the finale holds it: the six's fight, a guest's endless-fleet fight, the guards' fights hold nothing new.
7. **Saving.** The host's saves go on (the autosave, the save on quitting) and record the finale's step: before the cavalry's talk, `"finale": "cavalry"`; from it on, `"finale": "last_battle"` (save version 19). A cavalry save loads into the cavalry's talk (its ships given then); a last-battle save loads the host at the last battle's encounter screen, the cavalry's ships already in the fleet and not given again. A save made during the battle loads the same, the host's fleet ships destroyed before it gone, and a guest who was in it outside it. A finale save whose host isn't the bomb ship, with the Ur-Quan compelled, in flight in the Sa-Matra's system is refused.

Tried headless, each host with `--host --no-upnp --port 24760 --id host --name Host --save FILE` (a scratch file). A headless script can't win the six's fight, so the finale was entered from a save: a game with the bomb ship in flight by the Sa-Matra after the compulsion, `--start-state URQUAN_MESSED_UP=1,YEHAT_CIVIL_WAR=1,STARBASE_AVAILABLE=1 --start-bomb-ship --start-orbit 313:4 --script "none:5,action:1,none:20" --quit-after 60` (out of the fifth planet's orbit at once), its save given `"finale": "cavalry"` by hand.

- The finale from the cavalry: `--load FILE --encounter-choice attack --script "none:1700,select:1,none:300" --quit-after 2000` (the talks' lines cut here):

  ```
  Loaded FILE
  Hosting on port 24760.
  Saw host InnerSystem at frame 60
  A story pause for everyone: the Yehat rebels' cavalry
  The story's talk (rebel), host replying, shown to everyone
    rebel: Greetings human friend! We know ye are about to be attacking the Sa-Matra
  ...
  Now, Captain, together we can attack the Sa-Matra!
    The story's talk ends
  Closing lines heard
  host: the story's closing lines heard
  host at the last battle's encounter screen: the Sa-Matra; hail or attack, either brings the Talking Pet's pep talk
  host is done with the last battle's encounter screen
  The story pause is over: the Yehat rebels' cavalry
  A story pause for everyone: the Talking Pet's pep talk
  The story's talk (talkpet), host replying, shown to everyone
  ...
    The story's talk ends
  Closing lines heard
  host: the story's closing lines heard
  The story pause is over: the Talking Pet's pep talk
  Saw host Battle at frame 207
  In battle against the Sa-Matra.
  Battle notice: Joined In battle against the Sa-Matra.
  Picked the flagship, crew 50
  ```

  The screen's two lines come before "The story pause is over: the Yehat rebels' cavalry" only in the log's order: both come in one frame, the pause's end opening the screen (and `--encounter-choice attack` answering it at once) before that end is logged; the screen isn't shown under the pause. The save on quitting (in the battle): version 19, `"finale": "last_battle"`, the fleet four Yehat Terminators and four Pkunk Furies.
- That save loaded (port 24764): `--load FILE --quit-after 120`:

  ```
  Loaded FILE
  Hosting on port 24764.
  Saw host InnerSystem at frame 2060
  host at the last battle's encounter screen: the Sa-Matra; hail or attack, either brings the Talking Pet's pep talk
  Saw host Talk at frame 2061
  Encounter: the Sa-Matra, the last battle before it at Planet V, Delta Crateris
  ```

  Its save again `"finale": "last_battle"`, the same eight ships.
- With a guest: the cavalry save loaded as the first run (port 24762), and four seconds later a guest `--join 127.0.0.1 --port 24762 --name Guest --id guest-1 --quit-after 1800` *[since item 9 the guest's first join plays the intro first (`Guest (guest-1): Intro` in the host's log), its escort joining only when it ends, whatever game the host loaded: add `--skip-intro` to the guest to run it as written]*. The guest joined during the pep talk, was shown it, and was told of the battle; the host's log:

  ```
  ...
  A story pause for everyone: the Talking Pet's pep talk
  The story's talk (talkpet), host replying, shown to everyone
  ...
    The story's talk ends
  Guest (guest-1): Joined
  Saw guest-1 InnerSystem at frame 162
  Closing lines heard
  host: the story's closing lines heard
  guest-1: Host is fighting the Sa-Matra.
  The story pause is over: the Talking Pet's pep talk
  Saw host Battle at frame 207
  Picked the flagship, crew 50
  ```

  and the guest's: "Joined. Your escort is undocking from the flagship.", the pep talk's whole text, "Host is fighting the Sa-Matra.", "Battle notice: Told Host is fighting the Sa-Matra.", "Undocked. You're flying your escort."

Tried windowed (a host under `xvfb-run`, port 24765, `--screenshot FILE.png` taken as it quits): the save made in the battle loaded, `--load FILE --quit-after 200 --screenshot screen.png`, the log as the second run's. The screenshot: "ENCOUNTER AT Delta Crateris Planet V" over the Sa-Matra's picture (its ring of asteroids, the hull, the gate's force field below), no ships; the status lines "Encounter: the Sa-Matra, the last battle before it at Planet V, Delta Crateris" and "> Hail <   Attack   Game menu".

Not tried by hand: destroying the six and the finale following (`SaMatraTests` and `LastBattleTests` do), winning the last battle through the gate (`LastBattleTests` and `BattleWireTests` do, as item 3's tests), a guest flying into the battle's marker (`LastBattleTests`), and the genocide's hold (`KohrAhTests`).

### What's different from UQM

Row 2 (the cavalry and the pep talk as story pauses for everyone, their closing lines held for the host), row 69 (the last battle's encounter screen, the host's alone, the world running; the finale's saves loading into it or the cavalry's talk), row 51 (a save in the last battle loading the host at its screen, the guests outside), row 88 (the genocide held through the finale, the world running on), row 96 (the six's destruction starting the finale) and row 13 (save version 19).

### Known limits of item 5

- **The victory** is item 6's: through the gate the host's log and a notice say the battle is won, and the game goes on as before, nothing saved of the win; a later touch of the Sa-Matra by the bomb ship meets the six again, and destroying them starts the finale again. *[Since item 6 the gate is the victory, the game over for everyone, below.]*
- **The screen's game menu** opens the host's game menu, as on every encounter screen (since stage 6a item 3: `docs/how-to-try/menus.md`); a save made there is the finale's, loading back at this screen.
- **No sounds or music**: the finale's are the audio stage's. *[since stage 6c the game has its sound: `docs/how-to-try/audio.md`]*

## Item 6: the victory

The bomb ship through the Sa-Matra's gate, alive, is UQM's `WON_LAST_BATTLE`: the game's end, won, for everyone (the plan's question 4). What happens:

1. **At once.** In the frame the last battle ends won, the game is over for everyone: the world stops wherever each player is (flying, in orbit or on a planet, in a talk or a battle of their own, in a story pause, on the hypnotised journey), every other battle stopping unfinished with it, as at the flagship's loss. The finale is over (the genocide's hold with it), and the host's pause, if on, is lifted. A last battle started by `--start-battle lastbat --start-bomb-ship` and won is the victory too.
2. **Everyone told.** The host's log says "Victory: the Sa-Matra is destroyed and the war is won; the game is over for everyone, and nothing is saved after it". Every player present is sent the victory with the host's flagship's slots (its drive, jet and module slots, the bomb's ten among them), which the ending's slides will draw it from (item 7); a player in the last battle is told its end first ("The bomb ship is through the Sa-Matra's gate.").
3. **Every screen.** Each client fades to black over half a second (UQM's `Victory` fade) and shows "VICTORY", "The Sa-Matra is destroyed: the war is won.", "Nothing is saved after the victory: the host's save is the last one before it." and "Press Enter or Esc to leave." over whatever was on it. The ending's own screens (the slides, then the credits with the out-takes) take its place with items 7, 8 and 10. *[since item 10 the words come only if the credits can't be played]*
4. **The end.** The host's game ends when the host's player leaves the screen (Enter or Esc); the guests are let go, each staying on its own screen until its player leaves it, as after a game over. *[since item 10 the host's game ends when the host's credits end, and each guest's program when its own do, playing on once the host has gone; leaving the words' screen only when the credits can't be played; since stage 6a item 5 each client's game ends back at its main menu, not the program]*
5. **Nothing saved.** No save is made after the victory: not the autosave, not the save on quitting or closing the window. The host's save stays the last one before it (a finale save, which loads back into the finale: question 7).
6. **Late guests refused.** A guest joining after the victory, or one who'd left coming back, is refused: "The game is over: the Sa-Matra is destroyed and the war is won."

**`--start-ending [FRAMES]`** (host): the victory at once (no FRAMES, or 0), or once the world has run FRAMES more frames (24 a second: 120 is 5 s), so guests can join first; wherever the host and the guests are then. The host's flagship is as it is: add `--start-bomb-ship` for the bomb ship's slots, as UQM's ending always has. It's a testing start: a new game unless `--load` names one, and no autosave is loaded, nor written but to a `--saves` folder. If the game is over first (won already, or lost) or being lost (the flagship waiting at its surrender's closing lines), it brings nothing, the log saying which: "--start-ending: no victory to bring, the war won already", "--start-ending: no victory, the game over and lost already" or "--start-ending: no victory, the game being lost (its game over to come)".

Tried headless, each run with `--host --no-upnp --port 24770 --id host --name Host --save FILE` (a scratch file):

- With a guest, and a late one: the host `--start-bomb-ship --start-ending 120 --script "thrust:400" --quit-after 300`; a guest 1.5 s later, `--join 127.0.0.1 --port 24770 --id guest-v --name V --script "right:400" --quit-after 400`; another 8 s after that, `--join 127.0.0.1 --port 24770 --id guest-w --name W --quit-after 100` *[since item 9 V's first join plays the intro first (`V (guest-v): Intro`, no ship made), and the victory coming during it takes over V's screen (item 9's point 6), so V never undocks: add `--skip-intro` to V to run it as written (`tools/test_network.py` does). So run again in item 9's review round 2, with `--skip-intro` on V, the host's log was the one below (the frame in "Saw guest-v Hyperspace at frame 37" hangs on when V's join lands in real time, so it changes from run to run) but for the ending's lines after the victory's notice, item 7's ("Ending: base/cutscene/ending/ending.txt begins", "Ending: base/cutscene/ending/victory1.txt begins"); W's log ends "The host closed the game." after its refusal, logged only, the refusal staying on its screen]*. The host's log (since 2026-12-23 a new game starts inside Sol: "OuterSystem" for "Hyperspace"):

  ```
  New game
  The host's flagship is the bomb ship (the Chmmr's rebuild, the bomb installed)
  The victory comes in 120 frames (--start-ending)
  Hosting on port 24770.
  Saw host Hyperspace at frame 0
  The Chmmr's bomb is installed in host's flagship (2155-02-17)
  V (guest-v): Joined
  Saw guest-v Hyperspace at frame 37
  Victory: the Sa-Matra is destroyed and the war is won; the game is over for everyone, and nothing is saved after it
  The Sa-Matra is destroyed: the war is won.
  Battle notice: Victory The Sa-Matra is destroyed: the war is won.
  W (guest-w): GameOver
  ```

  The first guest's ends "Undocked. You're flying your escort.", "The Sa-Matra is destroyed: the war is won.", "Battle notice: Victory The Sa-Matra is destroyed: the war is won.", with no "The host closed the game." after the host quit (it was let go, its screen kept); its report's `victory_flagship` is the host's slots, the bomb's modules (14 to 19) in the first ten module slots. The late guest's: "The game is over: the Sa-Matra is destroyed and the war is won." The save file was never written.

Tried windowed (under `xvfb-run`, port 24771, `--screenshot FILE.png` as each quits): the host `--start-bomb-ship --start-ending 150 --quit-after 260`, a guest joining 3 s later with `--quit-after 400` *[since item 9 the guest's first join plays the intro until the victory takes its screen over, its ship never made: add `--skip-intro` to the guest to run it as written]*. Both screenshots: a black screen, "VICTORY" in gold, then the three lines above; the guest's taken some seconds after the host had gone.

`tools/test_network.py` checks the first run's case with real processes: the host's victory, the guest sent it with the bomb ship's slots and kept on its screen after the host has gone, the late guest refused, no save written.

Not tried by hand: winning through the gate (a headless script can't fly the last battle; `VictoryTests` and `LastBattleTests` do it in the world), and the victory reaching a guest in a talk, a battle, a story pause or orbit (`VictoryTests`).

### What's different from UQM

Row 97 (the victory with several players: everyone's game over, won; nothing saved; late guests refused; each client's own screen) and row 50 (the victory ends the game as a loss does). UQM goes on to its slides, credits and out-takes and then its main menu; here the victory's words stand in for the first three until items 7, 8 and 10 *[since items 7 and 8 the slides come first, their pictures and words; since item 10 the credits and the out-takes after them]*, and the port has no main menu, so leaving the screen ends the program *[since item 10 the credits' end does, the words' screen coming only when the credits can't be played; since stage 6a item 5 the port has UQM's main menu, and the game ends back at it, not the program]*.

### Known limits of item 6

- **The ending's screens** are items 7 (the slides' pictures), 8 (their text) and 10 (the credits and the out-takes): until then the victory's words on the game over's screen. *[Since items 7 and 8 the slides play, pictures and words; since item 10 the credits and the out-takes follow them.]*
- **The out-takes' Utwig song field** (`UTWIG_HAVE_ULTRON`, for the audio stage) isn't sent with the victory. *[nor needs to be: the song it picks is in neither the content nor the 3DO music, so the Utwig's own plays either way]*
- **No sounds or music**: the ending's are the audio stage's. *[since stage 6c the game has its sound: `docs/how-to-try/audio.md`]*

## Item 7: the ending's pictures

After the victory (item 6) every player's screen plays UQM's ending as UQM's own slide show player (`intro.c`) plays it, with the host's flagship as the victory sent it. What happens:

1. **Victory's fade.** The screen fades to black over half a second (`fmv.c`'s `Victory`).
2. **The slides.** `slides.ending` (`base/cutscene/ending/ending.txt`) runs its three sequences one after another, each followed by a second's pause (the music's fade, music or not): `victory1` (about 11 s: the flagship flying out of the Sa-Matra, drawn from the host's flagship's slots on the skeleton, as `Present_GenerateSIS` draws it: every drive, jet and module piece in its slot, turned to 49 angles and scaled as it flies, a small craft beside it scaled smoothly), `victory2` (about 14 s: the captain at the window, the countdown, the Sa-Matra's explosion, 239 frames) and `final` (about 3½ minutes: the last slides, fading through black and white). `final`'s words (the angel, the Ur-Quan's fate) are drawn with its pictures (item 8, below).
3. **Keys** (UQM's menu keys as the port has them): Esc or Backspace ends the sequence playing, and the next one starts (Escape three times ends the ending); Enter, Space, Alt or Right skips the wait playing (a `WAIT`, not a `SYNC`, a `DSYNC` or a fade's wait). A key held down counts once. A key pressed as a sequence starts or ends, or in the pause between two, is forgotten, as UQM's `FlushInput` forgets it.
4. **The words.** When the ending is over, the victory's words (item 6) come at once on the black screen; Enter or Esc there leaves, as before. *[since item 10 the credits and the out-takes come instead, the words only if they can't be played]*
5. **An ending that can't play.** If the slides can't be played (a picture or ANI file in the content that won't load, or a victory without the host's flagship), the ending is given up: the log says "Ending: given up (why)" and the victory's words come (at once if the slides had started, after the victory's half-second fade if not) *[since item 10 the credits come instead, at once whenever it's given up: one given up as it starts has no fade before them]*.

Each player's ending runs on their own client's clock from when their screen shows the victory, so a guest may be a slide ahead of the host or behind; their keys are their own. A headless client plays it too, drawing nothing: its log says each sequence's start and end ("Ending: base/cutscene/ending/victory1.txt begins", "... ends (cancelled)", "Ending: over"), and its report gains `ending` (whether it is over, whether it was given up, its clock in UQM's ticks, each sequence's start and end at its tick).

Tried headless (`--host --no-upnp --port 47611 --id host --name Host --save FILE`, a scratch file): `--start-bomb-ship --start-ending 0 --script "none:48,cancel:120,cancel:240,cancel:240,none:200" --quit-after 600` (a script's `cancel` is Esc). The log after the victory's lines:

```
Ending: base/cutscene/ending/ending.txt begins
Ending: base/cutscene/ending/victory1.txt begins
Ending: base/cutscene/ending/victory1.txt ends (cancelled)
Ending: base/cutscene/ending/victory2.txt begins
Ending: base/cutscene/ending/victory2.txt ends (cancelled)
Ending: base/cutscene/ending/final.txt begins
Ending: base/cutscene/ending/final.txt ends (cancelled)
Ending: base/cutscene/ending/ending.txt ends
Ending: over
```

*[since item 8 `final`'s first two lines come before its end (`Ending: "When I awoke, there was an angel / floating above me."`, `Ending: "I knew I was dead."`), and since item 10 the credits begin after `Ending: over` ("Credits: begin", "Credits: out-take zoqfot"); so run again for item 11, the report's ticks a frame or so apart from these (clock 15645, `victory1` 421 to 1361)]*

The report's `ending`: over, its clock at 15655, `victory1` from tick 421 to 1351 (cancelled), `victory2` from 2192 (a second and a tick later) to 5572, `final` from 6413 to 13973, `ending.txt` done at 14814.

Tried windowed (under `xvfb-run -a -s "-screen 0 1280x960x24"`, `--screenshot FILE.png` as each quits), the host `--start-bomb-ship --start-ending 0` quitting at frames 10, 100, 200, 222, 248, 330 and 520: the game fading to black; the bomb ship drawn from its slots, turned upright, flying out of the Sa-Matra (the 320 by 240 screen three times over in the middle of the window, black around); the same ship small and level beside the Sa-Matra; a small craft growing smoothly (bilinear) beside it; the captain at the window with the Sa-Matra bursting and the countdown at 09.4, then the window empty at 01.5. With the script of three Escs and `--quit-after 600`: the victory's words on black *[since item 10 the credits fading in, the Zoq-Fot-Pik's window at the top]*. A guest joined to a headless host (`--start-bomb-ship --start-ending 96`) and quitting at frame 230: its screen the bomb ship leaving the Sa-Matra, its log the first two sequences begun.

### What's different from UQM

Row 97 (the victory with several players): each client plays its own ending, on its own clock, with the host's flagship. The keys are the port's menu keys: Space skips a wait, where UQM's Space ends the sequence; UQM's right Shift and keypad 0 (cancel) and right Ctrl (select) do nothing here. A held key counts once, where UQM's menu keys repeat.

### Known limits of item 7

- **No music**: `MUSIC` is noted (each sequence's file is logged in the player's calls) and left for the audio stage. *[since stage 6c the game has its sound: `docs/how-to-try/audio.md`]*
- **Scaling** is checked by eye: nearest (the flagship) and bilinear (the small craft) are canvas.c's sizes and hot spots and its sampling, but the pixels laid on the screen use the port's blending; exact scaling waits for the visual-fidelity pass with the battle's smooth zoom. The rotation's pixels are UQM's exactly (checked against `RotateFrame`'s).
- **The credits and the out-takes** (item 10) and the intro (item 9) aren't built. *[since item 9 the intro is, and since item 10 the credits and the out-takes, below]*

## Item 8: the slides' text

The ending's slides now carry their words (`final.txt`'s, the only shipped script with text), drawn as UQM's own slide show player (`intro.c`) draws them. What happens in `final`:

1. **The font.** `FONT 0 base/fonts/slides.fon` loads the slides' font (the content's folder of character pictures, loaded as UQM's `_GetFontData` loads it); a show starts with no font and gives back the one it was called with when it ends.
2. **The colours and the place.** `TC`, `TBC` and `TFC` set the words' colour (white), their trace's (black) and the colour they fade from and to (the slide's own: dark blue, grey, orange); `TVA` puts them at the top, middle or bottom of the clip, `TE` traced or plain.
3. **The words.** Each `TFI` puts up a line or two (split at their line breaks, at most 15), centred, the font's line spacing apart: drawn first in the fade colour, then over 440 ticks (55 steps) blended into white traced in black, only within the words' rectangle. Each `TFO` fades the same lines back to the fade colour the same way. Between them the pictures wait (`WAIT`, `SYNC`) as before, so `final` still takes about 3½ minutes.
4. **Keys.** As in item 7: Esc ends the sequence, a fade under way finishing first (UQM's `ScreenTransition` takes no keys); Enter, Space, Alt or Right skips a wait.

A headless client logs each line put up (`TFI`'s and `TEXT`'s words, the lines joined by " / "), and its report's `ending` gains `words` (each with its tick).

Tried headless (`--host --no-upnp --port 47611 --id host --name Host --save FILE`, a scratch file): `--start-bomb-ship --start-ending 0 --script "none:48,cancel:120,cancel:240,none:600" --quit-after 1000` (two Escs: `victory1` and `victory2` cut short, `final` playing). The log after the victory's lines:

```
Ending: base/cutscene/ending/ending.txt begins
Ending: base/cutscene/ending/victory1.txt begins
Ending: base/cutscene/ending/victory1.txt ends (cancelled)
Ending: base/cutscene/ending/victory2.txt begins
Ending: base/cutscene/ending/victory2.txt ends (cancelled)
Ending: base/cutscene/ending/final.txt begins
Ending: "When I awoke, there was an angel / floating above me."
Ending: "I knew I was dead."
Ending: "But if one HAS to die, I thought / to myself..."
Ending: "...this was definitely the RIGHT / way to be dead."
Ending: "That was about the time I heard / Talana's voice..."
Ending: "...telling me to stop babbling / and listen for a moment."
Ending: "She told me that the escape pod / had almost been torn in half."
Ending: "I had been unconscious for over / three weeks..."
```

The report's `ending` at frame 1000: not over, its clock at 34693, `final` begun at 6443, eight words, the first at 9143 and the rest 2,980 to 3,400 ticks apart (12543, 15523, 18923, 22323, 25723, 29123, 32523).

Tried windowed (under `xvfb-run -a -s "-screen 0 1280x960x24"`, the window 1024 by 768 here, so the 320 by 240 screen three times over with a black edge; `--screenshot FILE.png` as each quits), the host with the same two Escs, quitting at frames 266, 300 and 352: at 266 (tick 8993) the angel's slide alone; at 300 (tick 10173) "When I awoke, there was an angel / floating above me." in white traced in black above the angel; at 352 (tick 11989) the same words half way through their `TFO`, fading to dark blue.

### What's different from UQM

Nothing new in the rules: the words, their places, colours and timing are UQM's, call for call. The transition's blend (the new words over the old screen, 255 minus the step's amount) is the port's arithmetic; UQM leaves it to its graphics backend. Each step is shown from its tick at the client's next frame (24 a second), so some of the 55 steps fall between two frames.

### Known limits of item 8

- **The look** is checked by eye: the words are drawn on the 320 by 240 screen in UQM's font and colours, and that screen scaled up whole (nearest); the visual-fidelity pass may change how it's scaled.
- **No music**: `MUSIC` is still the audio stage's. *[since stage 6c the game has its sound: `docs/how-to-try/audio.md`]*
- **The intro** (item 9), whose slides have words too, and **the credits and the out-takes** (item 10) aren't built. *[since item 9 the intro is, and since item 10 the credits and the out-takes, below]*

## Item 9: the intro

A new game now starts as UQM's does (`restart.c`'s `StartGame`, `fmv.c`'s `Introduction`): `slides.intro` (`base/cutscene/intro/intro.txt`) on the host's screen, then a half-second fade to black. What happens:

1. **The host's new game.** The intro plays on the host's screen from its first slide (the Interstellar Frungy League presents, The Ur-Quan Masters with its credits, then the story: "There were many great battles...", about 3½ minutes in all). The game waits for it, held by the host's pause (a guest already there sees "PAUSED by the host"; the host's pause key does nothing until it ends). A loaded game, a testing start (`--start-at`, `--start-orbit` and the other `--start-*`) and `--skip-intro` start without it.
2. **Keys.** As in the ending (item 7): Esc or Backspace ends it (there's one sequence, so one Esc ends the whole intro, its fade to black following); Enter, Space, Alt or Right skips a wait. When it ends the game starts. F1 doesn't open the about screen during the intro, nor during the ending or the game over's words (it would sit under them, taking the next Esc unseen), and an open one closes as they come up (review round 1).
3. **A first join.** The first time a player joins this game, the intro plays on their screen alone, on their own clock and keys; the game goes on for everyone else. When it ends their ship joins as a first-joining guest's does, by where the host is then: undocking from the flagship in hyperspace or a system, in orbit with `--guests-in-orbit`, into the host's battle with `--guests-in-battle`, watching the host's talk or story pause if one is on, or aboard the host's ship with the host's log if the host is hypnotised (row 94).
4. **A rejoin** (a player whose ship is in the game, or in the save) plays no intro.
5. **Leaving mid-intro.** A player who leaves during their intro has no ship made; their next join is a first join again and plays the intro again. While watching, they hold their place among the four players.
6. **The game's end during an intro.** The victory (or a loss) beginning during someone's intro takes over their screen with the ending (or the game-over words); no ship is made.

A headless client plays the intro too, drawing nothing: its log says when it begins and ends and the words it puts up ("Intro: ..."), and its report gains `intro` (as the ending's: over, given up, its clock, the show's start and end, the words).

Tried headless (`--host --no-upnp --port 47611 --id host --name Host --save FILE`, a scratch file that doesn't exist yet, so a new game): `--script "none:72,cancel:1,thrust:100" --quit-after 240`. The log (since 2026-12-23 a new game starts inside Sol: "OuterSystem" for "Hyperspace"):

```
New game
Hosting on port 47611.
Saw host Hyperspace at frame 0
New game: the intro plays on the host's screen, the game waiting for it
The intro begins
Intro: base/cutscene/intro/intro.txt begins
Intro: base/cutscene/intro/intro.txt ends (cancelled)
Intro: over
The intro is over
The host's intro is over: the game starts
```

The report's `intro`: over, not given up, the show begun at 0 and cancelled at 2270, its clock at 3532 (the fade after it, then the game). Without the script, quitting at frame 800, the intro still playing at tick 27700 and its words so far:

```
Intro: "Based on the source code of STAR CONTROL II / (All trademarks belong to their respective owners)"
Intro: "Originally Created by / Fred Ford and Paul Reiche III / in 1992"
Intro: "Set free into the Open Source community / in 2002"
Intro: "There were many great battles..."
Intro: "Earth and her partners in the / Alliance of Free Stars..."
```

at ticks 9510, 12640, 16000, 22790 and 26190. A guest G (`--script "none:48,cancel:1"`) joining a `--skip-intro` host: G's log

```
Joined. The intro plays first; your escort joins when it ends.
The intro begins
Intro: base/cutscene/intro/intro.txt begins
Intro: base/cutscene/intro/intro.txt ends (cancelled)
Intro: over
The intro is over
Joined. Your escort is undocking from the flagship.
Undocking
Undocked. You're flying your escort.
```

and the host's `G (guest-g): Intro`, then `G (guest-g): the intro is over, Joined`. (Run again in review round 1 with the first welcome's new words, the same otherwise.) A guest K quitting during its intro: the host's `guest-k left during the intro, before their ship joined`, and nothing of K's in the save.

Tried windowed (under `xvfb-run -a -s "-screen 0 1280x960x24"`, the window 1024 by 768, `--screenshot FILE.png` as each quits), a new game's host quitting at frames 60, 290 and 680: at 60 (tick 1940) "Interstellar Frungy League presents"; at 290 (tick 9970) The Ur-Quan Masters with "Based on the source code of STAR CONTROL II" under it; at 680 (tick 23500) the galaxy with "There were many great battles..." above it. With the script's Esc at frame 73, quitting at 160: the game, the host's flagship in hyperspace *[since 2026-12-23 inside the Sol system]*. A windowed guest joining a headless `--skip-intro` host, quitting at frame 200: The Ur-Quan Masters fading in on its screen.

### What's different from UQM

Row 98 (the intro with several players): the host's intro holds the game under the host's pause; each player's first join plays it on their screen alone, before their ship joins; a rejoin doesn't. Rows 2, 14 and 94 say the intro comes first. The keys are as in the ending (row 97).

### Known limits of item 9

- **No music**: the intro's `MUSIC` is still the audio stage's. *[since stage 6c the game has its sound: `docs/how-to-try/audio.md`]*
- **The look** is checked by eye, as the ending's.
- **The intro can't be watched again**: UQM's main menu has no way to replay it either (the main menu is the port's own).
- **The credits and the out-takes** (item 10) aren't built. *[since item 10 they are, below]*

## Item 10: the credits and the out-takes

After the ending's slides (played through, cut short by Escs, or given up) every client plays UQM's `Credits (TRUE)`, as `RestartMenu` runs it after `Victory`. What happens:

1. **The credits.** The background (the stars) fades in over half a second and `credits.txt`'s names scroll up over it at 9 pixel lines a second, each line in its font (13, 17 or 45 points) and its columns, white.
2. **The out-takes.** Over the scrolling credits, the fifteen races' out-takes play one after another in UQM's order (the Zoq-Fot-Pik, the Talking Pet, the Orz, the Utwig, the Thraddash, the Supox, the Syreen, the Shofixti, the Pkunk, the Yehat, the Druuge, the Ur-Quan, the VUX, the Kohr-Ah, the Arilou): each race's window at the top of the screen, cut out of the credits, saying its out-take lines with subtitles (the Zoq-Fot-Pik's fourteen, Zoq and Pik in turn), without the flagship's frame, the slider or the reply area. Each race's talk runs on that client alone, against a blank story thrown away after.
3. **Keys during the out-takes.** Esc (or Backspace) skips the lines playing; Left goes a page back (the page before the one showing, from its start; on the first page, that page again), and after the lines have played, in the window's last seconds, it plays their last page again to its end (a Left meanwhile going back a page from it) and then gives the window two more seconds, as UQM's; Right goes a page on while they play, which ends them from their last page (every out-take's lines have several pages, 5 to 17) *[since item 10's review round 1; before, Right did nothing and a Left after the lines gave the window two seconds at once, its subtitles cut short; since its review round 2 Left goes a page back, where it played the lines again from the start, and after the lines plays their last page, where it played them all]*; Up, Down and Enter do nothing.
4. **Then the credits roll on.** Up and Down change the speed (up to 130 lines a second either way; up runs them back toward the start); Enter, Space, Esc or Backspace end them once they've run through, not before. A held key counts once.
5. **The end.** When a client's credits end, the screen fades to black and its program ends *[since stage 6a item 5, its game ends back at the main menu]*. The host's ending lets the guests go, their credits playing on to their own end.
6. **Credits that can't play** (the content failing to load, or a talk throwing) are given up: the log says "Credits: given up (why)" and the victory's words come instead, Enter or Esc leaving as before.

A headless client plays them too, drawing nothing: its log says when they begin, each out-take (and its skips, replays and pages on), when the out-takes are over, when the credits have run through and when they're over; its report gains `credits` (over, given up, its clock in UQM's ticks, its speed, whether the out-takes are over and the credits run through, and each out-take's events with their ticks).

Tried headless (`--host --no-upnp --port 47612 --id host --name Host --save FILE`, a scratch file): `--start-bomb-ship --start-ending 0 --script "none:48,cancel:120,cancel:240,cancel:240,none:3000" --quit-after 2400` (the ending's three Escs, then no key): the log after `Ending: over`

```
Credits: begin
Credits: out-take zoqfot
Credits: out-take talkpet
Credits: out-take orz
```

and the report's `credits` at tick 67890, the rate 9: the Zoq-Fot-Pik's window up at 0, its lines from 440 (the intro's crossfade's time) to the last replay's end at 32885; the Talking Pet's lines from 33325, its end at 63992; the Orz's lines from 64432. With the ending's Escs, then an Esc every two seconds 32 times (`cancel:1,none:47`), sixteen Downs (`down:1,none:2`), `none:1400` and ten Enters two seconds apart (`select:1,none:47`), `--quit-after 5000`: each out-take skipped (`Credits: out-take zoqfot` then `Credits: out-take zoqfot (skip)`, and so on to the Arilou's), then

```
Credits: the out-takes are over
Credits: run through
Credits: over
```

and the program ended on its own at frame 4078, exit code 0, nothing saved; the report's `credits`: over, its clock at 126596, the rate 0 (slowed to a stop at the end), the out-takes' 60 events (each one's begin, lines, skip and end; the Zoq-Fot-Pik's skip at 6614, the Arilou's end at 56209; the clock and these ticks shift by a frame or so (14 ticks a frame) from run to run).

With a guest (`tools/test_network.py`'s new check): the host `--start-bomb-ship --start-ending 96 --script "none:120,cancel:120,cancel:120,cancel:120,cancel:120,none:600" --quit-after 840`, a guest V a second later `--join 127.0.0.1 --port PORT --id guest-v --name V --skip-intro` with the same script and `--quit-after 1080`: each plays its own ending and credits ("Ending: over", "Credits: begin", "Credits: out-take zoqfot", "Credits: out-take zoqfot (skip)", "Credits: out-take talkpet" in V's log); the host quits at 35 s, and V's credits play on (not "The host closed the game.") until V quits; nothing saved. *[since item 10's review round 1 V's script is `none:120,cancel:120,cancel:120,cancel:120,cancel:120,none:300,menuleft:120,none:600`: V's log says "The host has gone; the game's end stays", then its script's Left reaching its credits after it (an out-take's "(replay)"), and V's credits' clock ends well past the host's]*

Tried windowed (under `xvfb-run -a -s "-screen 0 1280x960x24"`, the window 1024 by 768, `--screenshot FILE.png` as each quits), the host `--start-bomb-ship --start-ending 0` with the ending's three Escs: quitting at frame 760, the Zoq-Fot-Pik's window at the top (Zoq, Fot and Pik), "Frungy had nothing to do with it!" in its subtitles, and below it the credits' first lines scrolling up over the stars ("The Ur-Quan Masters port", "CREW", the dotted line, "CORE TEAM" in the big font coming in at the bottom); with the Escs every two seconds after it, quitting at frame 2500: the out-takes over, the credits alone, a column of names in the 17-point font over the stars, the screen three times over in the middle of the window.

### What's different from UQM

Row 99 (the credits and the out-takes with several players: each client's own after its slides, on its own clock and keys; the out-takes run on the client against a blank story; the program ending with them, the guests' playing on once the host has gone; `Credits (FALSE)` ported but unused, the port having no main menu; *since stage 6a item 5, the game ending with them back at the main menu, which plays `Credits (FALSE)` when idle*). Row 97: the victory's words only when the credits can't be played. Row 77: in the out-takes Left pages back and Right on as UQM's do (a story talk's Left plays its lines again from the start and its Right isn't ported). Row 99 also says what the out-takes' timing leaves out: the talking animation's transitions take no time, where UQM's pause the credits a few frames at each.

### Known limits of item 10

- **No music or voices**: the credits' music and the out-takes' speech are the audio stage's; the lines last as their subtitles' pages show them. *[since stage 6c the music plays; the out-takes have no voices in UQM either]*
- **The out-takes' window crossfade** (`CIM_CROSSFADE_WINDOW`) keeps its time with no picture, as the talks' crossfades: the visual-fidelity pass's.
- **The look** is checked by eye: the credits' layout and scroll are checked call for call against UQM's own (`tests/golden/credits.json`), their pixels not.
- **The credits can't be watched again**: the port has no main menu to idle in. *[Since stage 6a item 5 the main menu plays them, without the out-takes, after 20 s idle.]*

## What's different from UQM, in all

Each item's section names its rows of `docs/differences.md`. For the stage as a whole: the Sa-Matra's guards shared by everyone in the system, only a meeting's player put out, and the Talking Pet's compulsion only with the host's bomb ship in the system (row 95); the Sa-Matra's touch, its fleet fixed at the touch by the toucher, so only the bomb ship meets the six and a guest can never start the finale (row 96), `URQUAN_PROTECTING_SAMATRA` the meeting's own (row 36), and the Sa-Matra the last world that starts a talk (row 27, closed); the cavalry and the pep talk as story pauses for everyone, taking no lock, with the host's encounter screen between them (row 17, with rows 2 and 69); the last battle joined by its marker, its rules with several players (row 100, with rows 6, 48 and 52); the genocide held through the finale (row 88); a save in the finale loading into its step (rows 51 and 69; save version 19, row 13); the victory everyone's, nothing saved after it, each client's own ending (rows 50 and 97); the credits and the out-takes on each client (row 99); the intro at a new game and on a first join (rows 98 and 14). The special systems' groups are all made now (row 72, closed).

## Left for the later stages

The plan's "Left for the later stages" has it whole. In short: the music and sounds (the ending's tunes, the credits' music, the out-takes' voices, the Sa-Matra's sounds: the audio stage) *[built in stage 6c: `docs/how-to-try/audio.md`; UQM's out-takes have no voices]*; the out-takes' window crossfade, the slides' exact scaling and the alien window's pacing (the visual-fidelity pass) *[the pacing fixed on 2026-12-23]*; the star map and the hyperspace radar (Delta Crateris is found by its coordinates meanwhile) *[the star map since stage 6b item 7, the radar since item 8]*; the game menu (the encounter screens' game menu entry, the last battle's among them, says it comes in a later stage; the finale is saved by the autosave and the save on quitting meanwhile) and a main menu (the program ends after the credits, and the intro and the credits can't be watched again) *[the main menu since stage 6a item 5: the game ends back at it, and it plays the credits when idle]*. Items 8's, 9's and 10's readings, item 9's last review's two findings and `tools/test_network.py`'s flaky check wait on the owner (`docs/handoff.md`).
