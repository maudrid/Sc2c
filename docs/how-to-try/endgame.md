# How to try it: the endgame

The endgame makes the Sa-Matra's system real, fights the last battle and ends the game in victory (`docs/plans/endgame.md`). It's being built item by item; this page grows with it. Built so far: item 1, the Sa-Matra's guards.

What you can try, each in its item's section below:

- **The Sa-Matra's guards** (item 1). Fly to Delta Crateris (star 313, at 620.0 : 593.5) and find sixteen groups of Ur-Quan and Kohr-Ah ringing its fifth planet, ignoring you. Touch one and hear the Sa-Matra's greeting; fight it or retreat, and you're put back outside the ring, the guard on station at once. Use the Talking Pet there: with the host's bomb ship elsewhere it says you still need a weapon and compels nothing; with the bomb ship in the system it compels the Ur-Quan, and every guard flees.

Each item says what to try, the headless runs that show it (each run as the item was built, its output as it came), what's different from UQM and what's left.

## Set up

As for stage 3c (`docs/how-to-try/stage-3c.md`): build the game (`dotnet build game/Crateris.Game.csproj`) and point `CRATERIS_CONTENT` (or `--content PATH`) at the UQM content package. The commands below are written `godot-mono --headless --path game -- ...`: the Godot 4 .NET (mono) build. Each run is a host: give it `--host --no-upnp --id host --name Host --save FILE`, the save a scratch file of its own (without a `--save`, `--start-state`, `--start-devices` and the like given with no `--start-*` place change the default game). The runs below kept the default clock, 45 s a game day.

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/run_tests.py   # every topic
```

Item 1's tests: `SaMatraTests` (topic `world`: the guards by the frenzy, ignoring the players; a guard's meeting, its talk, its re-form cancelled, only its player put out, another player touching it at once; a Kohr-Ah guard's greeting; a guest leaving mid-battle put out all the same; a guard destroyed whole, the battle won or lost, putting nobody out; a guest retreating while the host fights on put out as they leave, staying so once the guard is destroyed; the Pet used by a guest with the bomb ship elsewhere, then flying there, landed there, in a guard's meeting there and in a guard's battle there; after the compulsion the guards fleeing for everyone, none made after, and the Pet's `HELLO_AFTER_COMPEL_URQUAN`; the guards saved, loaded and made whole again), `SystemGroupTests` (topic `systems`: UQM's own guards replayed frame by frame, below; the reinit with two players' meetings) and `TalkingPetTests` (topic `story`: the place check on the talk's field, every branch).

The recording is remade with `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PACKAGE --only system-groups` (about 15 seconds; code and the masks of a system's sheets): `tests/golden/system-groups.json` gained three scenarios at Delta Crateris (`docs/uqm-data.md`).

## Item 1: the Sa-Matra's guards

Delta Crateris is star 313 (620.0 : 593.5 in hyperspace); the Sa-Matra is its fifth planet's only moon. What there is to do:

1. **The guards.** Coming into the system with nobody there (a fresh making), while the Talking Pet hasn't compelled the Ur-Quan, makes sixteen guard groups of fourteen ships each, as `gensam.c`'s `BuildUrquanGuard` does: twelve Ur-Quan and four Kohr-Ah (in the frenzy, `KOHR_AH_FRENZY`, twelve Kohr-Ah and four Ur-Quan), on station 1600 units round the fifth planet, slowly circling it, ignoring every player. Every making writes them whole, so guards destroyed on one visit are back on the next (once everyone has left the system and someone comes in again). They're the system's groups, shared by everyone there, as any system's are.
2. **Meeting one.** Touching a guard meets it, under its race's lock, with its race's Sa-Matra talk: the Ur-Quan's "You may not approach the ancient Sa-Matra, the symbol of Ur-Quan dominance! ...", the Kohr-Ah's "FILTH! YOU may NOT approach the Sa-Matra. ...", hostile, so a battle follows. As the meeting's player comes back into flight with the guard still there (retreated from its battle, or the battle over with ships of the guard left) they're put 3000 units out from the fifth planet along the line to where they were, outside the ring, and the guard is on station and solid at once (its re-form cancelled, `reinitNpcs`); nobody else in the system is moved. A guard destroyed whole puts nobody out. A battle with a guard turns no race on the players (no group chases there).
3. **The Talking Pet there.** Used in the system (from the Devices list, in flight or in orbit), the Pet's talk:
   - **without the bomb installed**, what's missing, as stage 3c's;
   - **with the bomb installed but the host's bomb ship elsewhere** (the owner's rule, the plan's question 1): "You are not yet ready to face the Ur-Quan in a final confrontation, Captain" and "You still need a weapon of sufficient destructive force to destroy the Sa-Matra", peace, nothing compelled, and the Pet can be used again;
   - **with the bomb ship in the system** (flying, orbiting, landed, or in a meeting, talk or battle there): "I sense the presence of my ancient slaves. ...", three replies, "Employ your powers! Confuse the Ur-Quan!" the way out: "Okay. Now, whatever you do, once I've started DON'T LEAVE THE STAR SYSTEM! ...". As its talk ends (`URQUAN_MESSED_UP`; or as another player's meeting there ends first, during the Pet's closing lines) every guard flees the system, ignoring everyone, untouchable; a guard another player is meeting then flees once that meeting is over (that player isn't put out);
   - **once compelled**, wherever the bomb ship is: "WHAT ARE YOU DOING, IDIOT!! DON'T TALK TO ME! GO ATTACK THE SA-MATRA!!" (`HELLO_AFTER_COMPEL_URQUAN`).
4. **After the compulsion.** The next time the system is made (everyone gone, then someone back) no guard is made. The Sa-Matra's touch itself is item 2's: touching it does nothing yet.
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

Row 95 (new: the guards shared, only the meeting's player put out (not after a guard destroyed whole), any meeting's end cancelling the re-form of every guard nobody else is meeting, the compulsion only with the host's bomb ship in the system, every guard fleeing for everyone as the Pet's talk ends) and row 72 (closed: the special systems' groups all made).

### Known limits of item 1

- **The Sa-Matra's touch** does nothing yet (item 2): touching it leaves the ship touching the moon, as at a world whose talk doesn't start (row 27).
- **The guards circle the ring** as UQM's do; a guard in a meeting stays where it met its player meanwhile, so the guard behind it on the ring can close up on it while the others fly on.
- **The place check is asked as the Pet's talk is made** (as it's used): the bomb ship leaving the system during the talk doesn't change what the Pet says.
- **A meeting in any system that ends without a battle** left the ship's velocity as it was when this item was built (UQM stops the flagship before and after every encounter); the guards' meetings always end in a battle, whose start stops the ship, so it was at rest where it's put out all the same. Since the owner's decision of 2026-11-30 every meeting's ship is stopped going in and coming out, as UQM's (`docs/differences.md` rows 69 and 71), so a talk with a guard leaves it at rest where it's put out too.
