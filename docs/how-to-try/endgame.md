# How to try it: the endgame

The endgame makes the Sa-Matra's system real, fights the last battle and ends the game in victory (`docs/plans/endgame.md`). It's being built item by item; this page grows with it. Built so far: item 1, the Sa-Matra's guards, item 2, the Sa-Matra's touch, item 3, the Sa-Matra as a ship, and item 4, the Sa-Matra drawn.

What you can try, each in its item's section below:

- **The Sa-Matra's guards** (item 1). Fly to Delta Crateris (star 313, at 620.0 : 593.5) and find sixteen groups of Ur-Quan and Kohr-Ah ringing its fifth planet, ignoring you. Touch one and hear the Sa-Matra's greeting; fight it or retreat, and you're put back outside the ring, the guard on station at once. Use the Talking Pet there: with the host's bomb ship elsewhere it says you still need a weapon and compels nothing; with the bomb ship in the system it compels the Ur-Quan, and every guard flees.
- **The Sa-Matra's touch** (item 2). Touch the Sa-Matra (the fifth planet's moon) and meet the Ur-Quan's endless fleet; in a guest's ship, retreat. Once the guards are compelled, the host's bomb ship meets six remnants, three Ur-Quan and three Kohr-Ah, which it can't run from; others can join by the battle's marker. Destroy all six and the ship is told the last battle comes in a later version. `--start-bomb-ship` makes the host's flagship the bomb ship at once.

- **The Sa-Matra as a ship** (item 3). `--start-battle lastbat` fights the last battle headless: the Sa-Matra at the arena's centre with its eight generators, turret and gate, comets and sentinels at the players' ships, no planet or asteroids; destroy the generators and the gate turns black, ending the battle for the bomb's carrier (`--start-bomb-ship`). The world doesn't lead to it yet (item 5).
- **The Sa-Matra drawn** (item 4). Windowed, `--start-battle lastbat` shows the last battle as UQM draws it: the Sa-Matra's hull, its turret's furnace, its gate (a blue force field, black once the generators are gone), the red generators and their deaths, the yellow comets, the green sentinels and their deaths, and the blasts of their hits; the status panel's top half is the Sa-Matra's captain's window alone; and no player's camera ever zooms fully in.

Each item says what to try, the headless runs that show it (each run as the item was built, its output as it came), what's different from UQM and what's left.

## Set up

As for stage 3c (`docs/how-to-try/stage-3c.md`): build the game (`dotnet build game/Crateris.Game.csproj`) and point `CRATERIS_CONTENT` (or `--content PATH`) at the UQM content package. The commands below are written `godot-mono --headless --path game -- ...`: the Godot 4 .NET (mono) build. Each run is a host: give it `--host --no-upnp --id host --name Host --save FILE`, the save a scratch file of its own (without a `--save`, `--start-state`, `--start-devices` and the like given with no `--start-*` place change the default game). The runs below kept the default clock, 45 s a game day.

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/run_tests.py   # every topic
```

Item 1's tests: `SaMatraTests` (topic `world`: the guards by the frenzy, ignoring the players; a guard's meeting, its talk, its re-form cancelled, only its player put out, another player touching it at once; a Kohr-Ah guard's greeting; a guest leaving mid-battle put out all the same; a guard destroyed whole, the battle won or lost, putting nobody out; a guest retreating while the host fights on put out as they leave, staying so once the guard is destroyed; the Pet used by a guest with the bomb ship elsewhere, then flying there, landed there, in a guard's meeting there and in a guard's battle there; after the compulsion the guards fleeing for everyone, none made after, and the Pet's `HELLO_AFTER_COMPEL_URQUAN`; the guards saved, loaded and made whole again), `SystemGroupTests` (topic `systems`: UQM's own guards replayed frame by frame, below; the reinit with two players' meetings) and `TalkingPetTests` (topic `story`: the place check on the talk's field, every branch).

Item 2's tests: `SaMatraTests` (topic `world`: `gensam.c`'s touch by state against `tests/golden/samatra-world.json`; a guest's touch before and after the compulsion meeting the endless fleet and retreating; the bomb ship's touch before it meeting the endless fleet, unable to retreat; the bomb ship's touch after it meeting the six, a guest joining by the marker, the six destroyed, no salvage, the last battle due and told; a compulsion made during a guest's endless-fleet meeting leaving that meeting as it began; the bomb ship's touch waiting on a guest's Ur-Quan lock, then meeting the six; a guest's Kohr-Ah guard's talk not keeping it waiting, an Ur-Quan guard's doing so; in the frenzy after the compulsion, `INIT_FLEE_HUMAN`, `LoserUrquan` and `bye_wars_over` to peace, then `SUBSEQUENT_FLEE_HUMAN`, the six left each time, then Attack fighting them; `--start-bomb-ship`), `WorldTalkTests` (topic `world`: the Sa-Matra's entry and its fleets), `EncounterScreenTests` (topic `drawing`: the remnants' screen, icons mixed) and `MeetingWireTests` (topic `world`: a mixed fleet's meeting round-trips).

Item 3's tests: `SaMatraBattleTests` (topic `combat`: UQM's own last battle replayed frame by frame from `tests/golden/battle-samatra.json`, each frame also through the wire; with several players, only the carrier ending it at the black gate, sentinels chasing each player's ship, a sentinel's crewless target giving way, the knock's cap; the carrier dying as it reaches the gate losing it; the Sa-Matra only as the last battle's side 1, alone; no planet or asteroids, its parts placed on its first frame; its crew unchanged by damage, crew changes and the Syreen's song; no input from the computer; the camera's zoom limit; the world's last battle (no captain's name, refused elsewhere) won by the gate, paying nothing; `--start-battle lastbat` with and without the bomb) and `BattleContentTests` (topic `combat`: its sheets' frames and masks as UQM's loader makes them).

Item 4's tests: `BattleDrawTests` (topic `drawing`: `draw-last`, UQM's own last battle replayed from `tests/golden/battle-samatra.json`, each frame sent as the host sends it to the player the camera follows and drawn by `BattleScreen` as the game's client draws it: the status panel pixel for pixel every frame, the Sa-Matra's captain's window among it, and the space window's calls UQM's at every frame recorded, below; the camera the battle's, never fully in), `BattleScreenTests` (topic `drawing`: another player's own camera never fully in in the last battle, at either zoom, where it is elsewhere; the Sa-Matra's slot its captain's window alone, stamped after the player's slot, nothing more drawn there but an energy change's gauge) and `BattleWireTests` (topic `combat`: the last battle told by its enemy on the wire, to the host and a guest joined by its marker, its parts sent as elements of its own sheets).

The recording is remade with `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PACKAGE --only system-groups` (about 15 seconds; code and the masks of a system's sheets): `tests/golden/system-groups.json` gained three scenarios at Delta Crateris (`docs/uqm-data.md`). Item 4's: `--only battle-draw` (needs the content; about 20 seconds: `draw-last` added to `tests/golden/battle-draw.json`, replaying `battle-samatra.json`'s `samatra-bomb` in the draw build; the two earlier fights re-record unchanged). Item 3's: `--only battle-samatra,battle-masks` (needs the content; about a minute: `tests/golden/battle-samatra.json`, new, and the Sa-Matra's sheets added to `battle-masks.json`; the other battle recordings re-record as before). Item 2's: `--only samatra-world` (a few seconds, code only: `tests/golden/samatra-world.json`, new) and `--only encounter-screens` (needs the content: the remnants' screen added, the earlier scenarios unchanged).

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
- The Pet with the bomb ship elsewhere, two players: the host `--port 24700 --start-at 6200:5925 --start-extinct urquan,blackurq --start-state CHMMR_BOMB_STATE=3,SLYLANDRO_MULTIPLIER=0 --start-devices TALKING_PET_DEVICE,ROSY_SPHERE_DEVICE --script "none:300,give:1,none:5,up:1,none:3,up:1,none:3,menuright:1,none:3,select:1,none:5,give:1,none:1200" --quit-after 1300` (the host's ship, the bomb ship, stays in hyperspace by the star and gives the guest the Pet; the Ur-Quan and the Kohr-Ah made extinct only so no hyperspace group meets the guest on the way in, the guards are made all the same), and four seconds later a guest `--join 127.0.0.1 --port 24700 --name Guest --id guest-1 --script "none:420,thrust:40,none:120,cancel:1,none:5,down:1,none:5,select:1,none:5,down:1,none:5,select:1,none:5,select:1,none:400" --quit-after 1100` (into the star, then the system menu's Manifest, Devices, the Pet). The host's log:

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
2. **After the compulsion** (`URQUAN_MESSED_UP`): the host's bomb ship (the host's flagship with the Chmmr's bomb installed) meets the six remnants, an Ur-Quan and a Kohr-Ah in turn, three of each with full crews; any other ship meets the endless fleet as before. With no guards made the greeting is the Ur-Quan's own visits' (in the frenzy "So... it is the human slave. ... FLEE!", which ends in peace however it's answered: the six left, six afresh at the next touch, unless Attack is picked on the encounter screen).
3. **The fight there pays nothing** and shows no tally (`URQUAN_PROTECTING_SAMATRA`, the meeting's own: everyone else's battles meanwhile pay as ever). Others join by the battle's marker, at the Sa-Matra itself. Flying in, a ship may either enter the marker's reach and join, or touch the moon first (by its approach and speed: the marker sits a little off the moon's centre, its reach 8 pixels, a placeholder setting the game doesn't let the host change), which is a touch of its own, its fleet by the toucher. **Host, beware:** the bomb ship can't retreat from the endless fleet either way in: joining a guest's fight with it there (before the compulsion or after it), or touching the moon itself before the compulsion. The game is then lost: touching the moon too early is UQM's own; joining a guest's fight is the owner's decision (2026-12-04: the bomb ship flies into the same situation as UQM's, which can't escape). Keep the bomb ship clear of the Sa-Matra while a guest fights the endless fleet there.
4. **After a fight there that leaves ships** (the endless fleet retreated from: the bomb ship can't retreat, so the six's fight ends with them destroyed or the game lost), the race of the fleet's first ship turns its guards on the players as the ship comes back into flight, as UQM's do after any battle in a system: the Ur-Quan guards, or the Kohr-Ah ones in the frenzy (the endless fleet's race), the others in the system told they turn on them. A touch that ends without a fight, or with the six destroyed, turns nobody.
5. **The six destroyed**: the last battle is due (with the Yehat rebels' cavalry first, if the civil war has them, the Yehat live and the host's fleet has room). It comes with item 5; until then the ship flies on by the Sa-Matra and its player is told: "The Ur-Quan's last ships at the Sa-Matra are destroyed: the last battle comes in a later version, so the ship flies on." Saving goes on as before.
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

  (Escape held from frame 20; with it held only from frame 120 the flagship was destroyed first, frame 298, and the game was over.)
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

Not tried by hand: destroying the six (a headless script can't win that fight; `SaMatraTests` destroys them with a guest joined by the marker), the lock cases, a guest's touch after the compulsion, the guards turning after a fight that leaves ships, and the bomb ship joining a guest's endless-fleet fight; `SaMatraTests` runs them all. Not run windowed.

### What's different from UQM

Row 96 (new: the touch with several players, its fleet fixed at the touch by the toucher, `URQUAN_PROTECTING_SAMATRA` the meeting's own, the last battle due but not yet started, the bomb ship joining a guest's endless-fleet fight), row 36 (`URQUAN_PROTECTING_SAMATRA` among the fields not shared) and row 27 (the Sa-Matra's talk started).

### Known limits of item 2

- **The last battle** (the cavalry, the Sa-Matra's encounter screen, the Pet's pep talk and the battle) is item 5's: the six destroyed only tell the bomb ship's player, and the ship flies on. Nothing of it is saved: a save afterwards loads as any, and the next touch meets six afresh.
- **The talk's race names the log's lines**: a fleet of Kohr-Ah ships (in the frenzy, or the remnants) is "Ur-Quan ships" in the host's log and the notices, as UQM's talk is the Ur-Quan's (but the notice of a race turning on the players after the fight names the race that turns); the encounter screen shows each ship's own icon.
- **A guest flying in during the bomb ship's fight with the six** may join the six by the marker, or, by its approach and speed, touch the moon first: a touch of its own, meeting an endless fleet of its own (the Ur-Quan's lock is free once a talk's battle has begun).

## Item 3: the Sa-Matra as a ship

The Sa-Matra's battle code (`lastbat.c`) and the last battle's rules, in the engine: not reached through the game (item 5), and as item 3 was built not drawn as UQM draws it (item 4 draws it), so it's tried headless with `--start-battle lastbat` (host), which starts a new game after the opening in the last battle by Earth, paying nothing:

1. **The Sa-Matra** sits at the arena's centre, facing up, unmoving, its crew never changing whatever hits it (no weapon, crew-stealing or not, takes any). On its first frame it places eight generators round itself, its turret and its gate (below the hull). There is no planet and there are no asteroids, and the camera never zooms fully in.
2. **While any generator lives** it launches up to three yellow comets (homing, 2 damage each, each spawning the next as it fades) and up to four green sentinels, which chase a player's ship and knock it back; its gate hurts a player's ship touching it (1 a frame) and destroys players' shots. A generator takes 15 hits.
3. **With every generator gone** the gate turns black and solid. The bomb's carrier (the host's flagship with the Chmmr's bomb installed, `--start-bomb-ship` with `--start-battle lastbat`) touching it ends the battle, won if the flagship is still alive (its last crew lost in that frame, the game is over); any other ship, a guest's or the host's fleet ship, bounces off it and the battle goes on.
4. **No input from the computer**: the Sa-Matra's side does nothing but what `lastbat.c` does by itself.

Tried headless, each host with `--host --no-upnp --port 24760 --id host --name Host --save FILE` (a scratch file), the ship given no keys:

- Without the bomb: `--start-battle lastbat --quit-after 600`:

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

  (Sitting still, the new game's flagship is worn down by the comets and sentinels and the gate stays shut.)
- With the bomb: `--start-bomb-ship --start-battle lastbat --quit-after 1500`:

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

Not tried by hand: destroying the generators and flying into the gate (a headless script can't fly that fight; the recording's `samatra-bomb` does it in UQM's engine and `SaMatraBattleTests` replays it frame by frame, and tests the world's win by the gate). Not run windowed as item 3 was built (item 4's runs are).

### What's different from UQM

Row 52 (the gate ends the battle for the bomb's carrier, the host's flagship flown as itself) and row 48 (a sentinel's target whose crew is gone gives way to the nearest player's ship with crew). The comets, sentinels and gate touch every player's ship, as UQM's touch its one (all are side 0).

### Known limits of item 3

- **Not drawn as UQM draws it** *[drawn as UQM draws it since item 4, below]*: a windowed client stamps the Sa-Matra, its parts, comets and sentinels as it does any battle's elements (seen in a windowed run: a comet and a sentinel near the ship), but the status panel shows the Sa-Matra's captain's window over a crew and energy display, and the players' own cameras still zoom fully in; item 4 draws it as UQM does and checks it against UQM's drawing.
- **Not reached through the game**: only `--start-battle lastbat` starts it; the win ends the battle and nothing follows (item 5 brings the encounter screen, the pep talk and the victory). The logs call it "the lastbat".

## Item 4: the Sa-Matra drawn

The last battle as UQM draws it, on each player's screen: the Sa-Matra's sprites were already loaded with every other ship's (its hull sheet, its weapon sheet of sentinels, comets and blasts, and its special sheet of generators, at the three sizes, and its captain's window), and its elements go to the clients as any battle's. What item 4 adds is checked against UQM's own drawing (`tests/golden/battle-draw.json`'s `draw-last`):

1. **The space window**: the Sa-Matra's hull at the arena's centre; its turret's furnace cycling (the hull sheet's frames 1 to 10) and its gate below it, a blue force field cycling (frames from 11) while generators live, then drawn as a black filled stamp; the eight red generators (the special sheet's frames 0 to 9) and their deaths (9 to 21); the yellow comets (the weapon sheet's 24 to 29); the green sentinels (0 to 5) and their deaths (6 to 11); and the blasts of their hits on the weapon sheet's frames 16 to 29 (a weapon whose sheet has more than 16 frames blasts on its own). Element by element, place, sheet, frame and colour, as UQM's `DrawBatch` draws them.
2. **The status panel**: the top slot is the Sa-Matra's captain's window alone, a picture of the whole slot (its name, "SA-MATRA", in it), stamped as the battle starts in place of a ship's crew and energy display; nothing more is drawn there (no keys, crew or explosion). Its last row is the player's slot's top row, drawn after the player's slot as UQM's is; a player's next ship coming in draws its panel over that row, as UQM's does.
3. **The cameras**: the battle's camera (the one the followed player sees) never zooms fully in, as item 3 made it; since item 4 every other player's own camera keeps the same limit (the smooth zoom at least 2x, the step zoom a step out). A client tells the last battle from its enemy, the Sa-Matra, which is fought nowhere else: nothing new on the wire (protocol 43).

Tried windowed (a host under `xvfb-run`, `--host --no-upnp --port 24761 --id host --name Host --save FILE`, a scratch file, the ship given no keys; `--screenshot FILE.png` taken as it quits):

- With the bomb: `--start-bomb-ship --start-battle lastbat --quit-after 260 --screenshot bomb.png`:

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
- Without the bomb: `--start-battle lastbat --quit-after 260 --screenshot nobomb.png`: the same lines but "Starting in the last battle against the Sa-Matra by Earth, without the bomb" and no bomb line, and the same screen: nothing in the drawing tells the bomb's carrier (the black gate is drawn alike; only the carrier's touch ends the battle).

At the default arena (1.5 times UQM's each way, `differences.md` row 7) the flagship starts farther from the Sa-Matra than the widest view shows, so the camera, between them, shows neither until the ship closes in; the minimap shows both. The Sa-Matra itself, its parts and the black gate were seen by drawing the recorded `samatra-bomb` battle (UQM's arena) through `BattleScreen` frame by frame, as the client does: the generators round the hull with the gate's force field below at frame 200, the hull alone with the gate black once the generators are gone at frame 1,060.

### What's different from UQM

Row 6: another player's own camera in the last battle keeps the battle's zoom limit (UQM has one camera). The arena's size is row 7's, as in every battle.

### Known limits of item 4

- **Not reached through the game**: only `--start-battle lastbat` starts it (item 5 brings it from the world). The logs and status lines still call it "the lastbat".
- **No sounds**: the Sa-Matra's sounds are the audio stage's, as every battle's.
