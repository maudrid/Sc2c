# How to try it: stage 6d, Super Melee

Super Melee is UQM's ship-against-ship mode, from the main menu: two teams of up to 14 ships, one ship a side in the battle at a time, until a side has none left. There's no story and no saved game. You can play the computer, a friend at the same keyboard, or friends over the network (up to four players, the host with them), or watch two computers fight.

It's built: the teams and their files (item 1), the battle (item 2), the setup screen (items 3 and 4), the picks and the game over (item 5), the host's melee (item 6), its screens, sounds and the main menu's entry (item 7), friends (item 8), two players at one keyboard (item 9) and the docs (item 10). The plan, with every decision, is `docs/plans/stage-6.md` (the 6d items and co-op rules 20 to 27); what differs from UQM is in `docs/differences.md` (rows 137 to 142), the parts you'd notice below.

## The keys at a glance

| Where | Keys |
| --- | --- |
| The setup screen | The arrows move, **Enter** chooses, **Esc** goes back (on the menu it goes to the ships), **Delete** empties a slot, **PageUp** and **PageDown** go through Load's list |
| A pick | Your flight keys: left, right, thrust (up) and down move, the weapon chooses |
| The battle | Your flight keys: turn, thrust, weapon, special |
| The game over | **Enter** or **Esc** |
| Anywhere in it | **F10** asks "Really Quit?" (the arrows and Enter answer) |
| A pick, the battle, the game over | **P** or **Pause** pauses and goes on (the host's alone) |

The flight keys to begin with are the arrows, **Enter**, **Space** or **Ctrl** for the weapon and **Shift** for the special. A second player at the same keyboard has **W** thrust, **S** down, **A** and **D** turn, **V** weapon, **B** special. Both are changed in Setup, on the Controls page and its Player 2 page (`docs/how-to-try/menus.md`).

One thing to watch: on the setup screen and at "Really Quit?" **Space** goes back, as in UQM, where the port's other menus take it as Enter.

## Set up

As for the content stage (`docs/how-to-try/content-stage.md`):

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
```

## Against the computer

Start the game (`godot --path game`) and choose **Super Melee**. A screen says how friends can join; **Enter** closes it. (`godot --path game -- --melee` goes straight in, without the menu or that screen.)

You're on the setup screen, on **Battle!**. The first time, the computer has the top side with "Balanced Team 1" and you the bottom with "Balanced Team 2"; later it's as you left it. Press **Enter** and the fight begins:

1. **The pick.** Both sides' ships come up in two boxes. Your cursor starts on the **?**, which takes one of your ships at random; move to a ship to choose it yourself. The red cross under the **?** gives up the battle. The numbers are what the team was worth at the start (left) and what it's worth now (right, in red). The computer picks after half a second.
2. **The battle.** The top side's ship has the upper panel at the right, the bottom's the lower. The picture keeps both ships in view. There's no running away. When a ship is destroyed, its side picks the next, the lost ones crossed out.
3. **The end.** Both boxes show what's left. **Enter** goes back to the setup screen.

![A battle: the VUX at the top, the Earthling at the bottom](../screenshots/stage6d-melee-battle.png)

![The game over](../screenshots/stage6d-melee-over.png)

**The setup screen's menu** is down the right side: the top side's control, Save and Load, **Battle!**, the bottom side's Load, Save and control, and **Quit**, back to the main menu.

- **A side's control** says who flies it. Enter goes round **Human Control** and the computer's three: **Weak**, **Good** and **Awesome Cyborg** (Weak is "Standard" in the line of names with friends, and in the settings file).
- With a computer on both sides, leave the keys alone for ten seconds and they fight by themselves, again and again (each game over lasts four seconds). Battle! starts it at once.

## The teams

![The setup screen, picking a ship](../screenshots/stage6d-melee-setup.png)

- **To the ships:** **Esc** on the menu goes to the first ship, **Left** to the last place at the top. The arrows move among the ships, down past them to the team's name, and on to the other team. **Esc**, or **Right** at the right edge or on a name, goes back to Battle!.
- **A ship:** **Enter** on a place opens the 25 ships; choose one, or **Esc** to leave it. The panel at the right shows the ship, its crew and its cost. **Delete** empties a place. After either the cursor moves on to the next place, so a team is quickly filled. The number by a team's name is what its ships cost together.
- **The name:** **Enter** on it, type (up to 30 letters, fewer if they're too wide for the line), **Enter** to keep it or **Esc** to leave it as it was. The cursor starts before the old name; **End** goes behind it.
- **Load** lists the 15 teams the game comes with, then your own. **Enter** takes the one the cursor is on, **Esc** none.
- **Save** keeps a team under its name, over one of that name without asking. A team with no ships isn't saved. One whose name has a "/" can't be: a box says "Unable to save game!", as UQM's does, and the log says why.

**What's kept, and where.** Your teams are files in a `teams` folder in Godot's user folder: on Linux `~/.local/share/godot/app_userdata/Attack on Crateris/teams`, on Windows `%APPDATA%\Godot\app_userdata\Attack on Crateris\teams`. They're UQM's own `.mle` files, so teams can be copied from a UQM install and back (UQM's are in `~/.uqm/teams`, on Windows `%APPDATA%\uqm\teams`). To delete a team, delete its file.

The setup as you last had it, both teams and who has each side, is kept in your settings file (`settings.json`, in the same user folder) as you leave Super Melee or close the game. The main menu says so if it couldn't be written.

## Two at one keyboard

Set both sides to **Human Control** and choose Battle!. The **bottom** side is the first player's, with their own flight keys; the **top** side is the second player's, with **W S A D**, **V** and **B**. Both pick and fly at the same time.

- The setup screen has one cursor, moved with the arrows, for both teams, as in UQM. Battle! starts it for both.
- F10 and P are for both. "Really Quit?" takes the menu's keys (the arrows and Enter). So does the game over, which ends on Enter or Esc (or Space, the right Ctrl or the right Shift); the arrows and the flight keys do nothing there.
- Someone playing alone has the first player's keys, on whichever side.
- Either Shift, either Ctrl and Space are the first player's, so the second's little finger is best kept off the left ones, or give the first player other keys in Setup.
- How many keys at once a keyboard can report is its own affair. If one is lost with several held, give a player other keys.

With friends in the melee too, two at one computer count as one of its four players, with a side each: the line at the picture's foot says "Player 2", or the name given in Setup, for the top side. A friend's computer can have two as well: Enter on both sides' controls takes both.

## With friends

Each computer needs the program built from the same version of the code, and UQM's content, which the game offers to download the first time it starts. (A version whose network messages differ is refused, "Version mismatch"; one that differs otherwise isn't, so check.)

One player opens Super Melee and gives the others the address and port on the first screen. Over the internet the port must be open: the game asks the router, and says if it has to be forwarded by hand. It's **UDP 24642**, unless Setup's Network page or `--port` changes it. If the router can't be opened, Tailscale or ZeroTier works too: join with the host's address there. The others choose **New Game**, then **Join**, type them in and connect: they find out it's a melee and see its setup screen. (`godot --path game -- --join ADDRESS` does the same.) Up to four play, the host with them. A friend can come in at any time; in the middle of a battle they watch it.

![The host at the left, a guest at the right: Battle! confirmed by one, the picks, the battle, the game over](../screenshots/stage6d-melee-guests.png)

- **Taking a side.** Everyone comes in watching. Go to a side's control (the top right or bottom right button) and press Enter: the side is yours, "Human Control" to you and "Network Control" to the others. Enter again leaves it. To change sides, take the one and leave the other. If the computer had the side, it gets your own last team. The host's Enter goes round Human, the three computers and a friend who's watching, and so can put someone off a side. Two or more on a side take turns, ship by ship.
- **The teams.** You change, name and load only your own side's; a computer's are the host's. Load has your own team files. Save works for either side, so you can keep a copy of a friend's team. Your settings keep only your own teams, never one a friend brought or changed.
- **Battle!** starts once everyone on the sides has chosen it. The green line under the teams says who's still waited for. Any change takes the confirmations back, and each battle is confirmed anew.
- **The battle.** You see each other's cursors in the picks, and everyone sees the same battle. The line at the picture's foot, beside the status area, says who has each side and whose turn it is (on the setup screen too, one row while its green message is up). At the end each player on a side presses a key; ten seconds after the first it goes on without the rest.
- **The pause** is the host's alone.
- **Leaving: F10.** In a battle, its Yes from the host or anyone on a side ends the battle for everyone, back to the setup screen. A friend who's watching, or anyone but the host at the game over or on the setup screen, goes alone to their main menu. If a friend drops out in a battle, the next player on their side flies on, or the computer (Good). The host leaving ends it for all.

**On one computer, two windows:** start `godot --path game -- --melee --name Hal`, then `godot --path game -- --join 127.0.0.1 --name Ann --id ann --settings /tmp/ann.json` (a settings file of its own, so the two don't share one).

## What's different from UQM

Each battle is UQM's, frame for frame: the tests fight UQM's recorded battles again. What you'd notice round it:

- **No "Net..." buttons.** Friends join the whole game as they join a story game, up to four of them, not one computer to a side. Someone leaving doesn't end the others' melee.
- **Both sides pick at once** when two ships are lost together; UQM asks one after the other. With friends you see their cursor move, where UQM shows it standing still.
- **The music doesn't stop for a death.** It's lowered under the winner's tune, and the next pick doesn't wait for the tune to end. The last one plays on over the game over and the setup screen.
- **No joystick.** UQM's second player starts on one; here they have keys. Setup has two sets of keys instead of UQM's six.
- **A player alone at the top** uses the same keys as at the bottom.
- **No ship info.** The "Ship Info" on the ship picker's frame does nothing. In UQM its key shows a film of the ship turning, which the official content hasn't got: UQM fades to black and back.
- **The ships' edges are sharper** as the picture zooms: UQM blends them (left for the visual-fidelity pass).
- **UQM's rare crash** in a battle, as a dead ship's shot hits something, is gone.

The setup screen is silent but for its keys, as UQM's: the content has no music for it (`music.meleemenu`; a package that has one is heard).

## Testing options

- `--melee`: Super Melee at once, hosted, without the main menu and the host screen. It's a game of its own, so not with `--host`, `--join`, `--load`, `--save` or `--script`.
- `--melee-setup FILE`: opens with FILE's setup, which is never kept. The file is JSON as in the example below: a side's `control` is `human`, `standard`, `good` or `awesome`, its `ships` 14 of `data/ships.json`'s ids or `null`. One that isn't whole stops the program (code 5).
- `--melee-script KEYS`: the keys, instead of the keyboard's: steps by commas. A key's name taps it, `:N` holds it N frames (24 a second), `+` joins two. The menu's keys are `up`, `down`, `menuleft`, `menuright`, `select`, `cancel`, `delete`, `pageup`, `pagedown`, `home`, `end` and `backspace`; the ship's `left`, `right`, `thrust`, `back`, `fire`, `special` and `escape`. `none:N` waits N frames; `until:STATE` waits for `setup`, `pick`, `battle` or `over`, or with friends `joined`, `playing`, `alone` or `ready`. `f10`, `pause` and `type:TEXT` are what they say.
- `--melee-script2 KEYS`: the same beside it, its ship's keys the second player's.
- `--settings FILE`: a settings file of its own; the `teams` folder is then beside FILE, so a testing run leaves your own teams alone.
- `--report FILE`: its `melee` has the players, the setup and each battle's result (seed, frames, how it ended, the winner, each side's ships left and lost).

`--melee-setup` and the scripts also go with `--join` (a guest's own setup and keys) and with a start at the main menu, the script afresh each time Super Melee is opened. `game/scripts/Options.cs` and `src/Crateris.Core/Melee/MeleeScript.cs` have it all. Godot's own `--fixed-fps 24` runs a headless melee as fast as it goes.

For instance (with `CRATERIS_CONTENT` set: a scratch user folder has no content), a player against the computer:

```
cat > /tmp/melee.json <<'END'
{"top": {"control": "awesome", "name": "Tops", "ships": ["urquan", "utwig", null, null, null, null, null, null, null, null, null, null, null, null]},
 "bottom": {"control": "human", "name": "Bottoms", "ships": ["shofixti", "umgah", null, null, null, null, null, null, null, null, null, null, null, null]}}
END
XDG_DATA_HOME=/tmp/crateris-xdg godot --headless --fixed-fps 24 --path game -- --melee --melee-setup /tmp/melee.json \
  --melee-script "select,until:pick,fire,until:battle,thrust:30,right+thrust:20,fire:10,until:pick,none:5,fire,until:over,none:20,select,until:setup,none:5,f10,none:3,menuleft,select" \
  --settings /tmp/crateris-melee-settings.json --no-upnp --report /tmp/melee-report.json --quit-after 60000
```

The first ship is picked by "?" and flown a little, the second picked and left to its fate; the computer wins, Enter leaves the game over, and F10's Yes on the setup screen ends the run. The report's `melee.results` has the battle.

- **Two computers:** with `"good"` for the bottom's `"human"`, and `--melee-script "until:over,until:setup,f10,none:3,menuleft,select"`, they start by themselves after ten seconds and fight it out.
- **Two players:** with `"human"` for the top's `"awesome"`, `--melee-script "select,until:pick,fire,until:battle,fire:200,f10,none:3,menuleft,select,until:setup,none:3,f10,none:3,menuleft,select"` and `--melee-script2 "until:pick,fire,until:battle,right+thrust:100"`, each picks and flies their own ship, and the first gives the battle up.
- **From the main menu:** without `--melee`, and with `--menu-script "key,down,down,select,select"`, which goes to Super Melee and past the host screen.

A host and a guest, each headless in its own folder:

```
XDG_DATA_HOME=/tmp/crateris-xdg-h godot --headless --path game -- --melee --no-upnp --port 24901 --name Hal --settings /tmp/crateris-hal.json \
  --melee-script "until:ready,select,until:pick,fire,until:battle,none:48,f10,none:3,menuleft,select,until:setup,until:alone,none:24,f10,none:3,menuleft,select" \
  --report /tmp/crateris-hal-report.json --quit-after 2400 &
sleep 3
XDG_DATA_HOME=/tmp/crateris-xdg-g godot --headless --path game -- --join 127.0.0.1:24901 --name Ann --id ann --settings /tmp/crateris-ann.json \
  --melee-script "up,up,up,select,down,down,down,until:playing,none:12,select,until:pick,fire,until:battle,until:setup,none:24,f10,none:3,menuleft,select" \
  --report /tmp/crateris-ann-report.json --quit-after 2400
```

Ann takes the top side and confirms, Hal starts the battle, they fight for two seconds, Hal gives it up, Ann leaves, and then Hal.

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/run_tests.py melee
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/test_network.py --only melee,melee-menu,melee-guests,melee-lossy
```

By item:

- **The teams** (item 1): `MeleeTeamTests`, against team files and setups UQM's own `Melee ()` read and wrote (`tests/golden/melee-teams.json`).
- **The battle** (item 2): `MeleeStandardBattleTests`, `MeleeGoodBattleTests`, `MeleeAwesomeBattleTests`, `MeleeFourteenBattleTests` and `MeleePicksBattleTests`, each of UQM's 26 recorded battles frame for frame (`battle-melee.json`), and `MeleePickTests`.
- **The setup screen** (items 3 and 4): `MeleeSetupScreenTests` and `MeleeSetupDrawingTests`, UQM's own screen run on the same keys, turn by turn and drawing call by drawing call (`melee-menu.json`, `melee-menu-draw.json`).
- **The picks and the game over** (item 5): `MeleePickScreenTests` and `MeleePickDrawingTests`, the same way (`melee-pick.json`).
- **In the game** (items 6 and 7): `MeleeHostTests`, `MeleeScreenTests` and `MeleeAudioTests`.
- **Friends** (item 8): `MeleeCodecTests` and `MeleeGuestTests`.
- **Two at one keyboard** (item 9): in `MeleeHostTests` and `MeleeGuestTests`; the keys and Setup's page in `ClientSettingsTests` and `SetupScreenTests` (topic `world`).

The network test plays whole melees headless: `melee` (a host alone, two at one keyboard, damaged settings), `melee-menu` (from the main menu and back, twice), `melee-guests` (a player and a watcher, the player's program killed in the second battle) and `melee-lossy` (a fifth of the packets lost).

## Not tried yet

- **By ear:** nobody has listened to it (`docs/how-to-try/audio.md`).
- **By two people** at one keyboard, or on a keyboard that loses keys when many are held.
- **Over the internet:** friends were tried on one computer, and with packets lost and delayed by the tests.
- With four computers, two people at each and very long names, the line of names can wrap to several lines at the picture's foot. While the setup screen's own message is up there's room for one, cut short if it's too long, and only the newest of the things said shows.
