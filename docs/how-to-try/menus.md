# How to try it: stage 6a, the menus

Stage 6a brings UQM's menus: the save slots, the save/load screen, the game menu, loading into a running game, the main menu, joining from it, Setup and the in-game Settings. The plan, with every decision, is `docs/plans/stage-6.md`; what differs from UQM is in `docs/differences.md` (rows 101 to 111, and 12, 13, 16 and 46 for the pause, the saves, quitting and the starbase).

It's built: the save slots and their summaries (item 1), the save/load screen (item 2), the game menu that opens it (item 3), loading into a running game (item 4), the main menu with the program's flow (item 5), its join and host screens (item 6), Setup with the settings file (item 7), the game menu's Settings, renaming the captain and the flagship (item 8), and the docs (item 9). What it leaves for later stages is at the end of this page.

**The keys at a glance:** at the main menu Up, Down, Enter and Esc; in a game Esc opens the flight or orbit menu, whose Game menu (third in hyperspace and a system, fourth in orbit) opens the game menu, as do the host's encounter screen's third choice and the starbase's Save/Load; **F10** asks "Really Quit?" anywhere in a game; **F11** toggles fullscreen; **F1** is the about screen; **P** (or Pause) is the host's pause; **T** the giving screen. The flight and battle keys are Setup's to change, a second player's for Super Melee (**W S A D**, **V** the weapon, **B** the special) too.

## Set up

As for the content stage (`docs/how-to-try/content-stage.md`):

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
```

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/run_tests.py   # every topic
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/test_network.py
```

The save/load screen's drawing is checked call for call against UQM's own (`tests/golden/gameopt-screens.json`, recorded by running UQM's `PickGame` with each drawing call written down: `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PATH --only gameopt` records it again). Its keys are in `SaveScreenTests`, `TextEntryTests`, `SaveScreenKeysTests` and `SaveScreenScriptTests` (topic `world`), its drawing in `SaveScreenDrawingTests` (topic `drawing`). The network test saves to a slot of a scratch `--saves` folder from the Save screen and reads the slot's summary back, opens the Load screen on it, and checks that a testing start without `--saves` can't save to a slot, with a `--save` file or without. The game menu's keys, "Really Quit?" and the solo host's hold are in `GameMenuTests` (topic `world`), its drawing in `OrbitScreenTextTests` (topic `content`); the network test saves from the game menu opened in each of its five places and reads each slot's place back, has a guest's Save and Load refused, a guest quit, and ends a game with the host's F10. The main menu's model (the title, the fades, the wrap, the idle timeout, the entries, New Game's choice) is in `MainMenuTests` (topic `world`), its drawing in `MainMenuDrawingTests` (topic `content`); the network test starts with no options and drives the menu with `--menu-script` (a new game hosted, quit and another started in the same process, a load, Quit, the idle credits), leaves a lost game's game over by a script's Select, and has a guest's credits run on to its menu after the host's end. The join and host screens' models are in `JoinScreenTests` and `HostScreenTests` (topic `world`, with the main menu's part in `MainMenuTests`), their drawing in `JoinScreenDrawingTests` (topic `content`); the network test's fifth player joins a full game from the join screen and is told so there, its Select going back to the menu, its version-mismatched guest Z ends at its menu saying the mismatch, and each game hosted from the menu shows the host screen first. The settings (the file, a bad one, the key mapping) are in `ClientSettingsTests`, Setup's keys and drawing in `SetupScreenTests` (topic `world`, with the main menu's part in `MainMenuTests`); every network test run has a settings file of its own (`--settings`), one changes the keys, name, port and UPnP in Setup and then hosts on that port, one hosts with that file and `--port`, `--name` and `--no-upnp` (the file unchanged), and the join screen's Connect keeps the address and port. The in-game Settings (the menu, naming through `PlayerSession`, the host's acceptance and refusals, a guest's rename reaching another client in full and delta snapshots) are in `SettingsMenuTests` (topic `world`), the renamed names' starbase drawing in `StarbaseTests` and the Settings menu's drawing in `OrbitScreenTextTests`; the network test's guest G names its captain in hyperspace through the Settings, the host's log and its save keeping it.

## The save/load screen (item 2)

Use a folder of your own for the saves (`--saves DIR`), so the game's own folder isn't touched:

```
godot --path game -- --host --skip-intro --start-docked --saves /tmp/crateris-saves --save-screen save
```

48 frames (2 s) in, the Save screen opens over the space window: the 50 slots, 5 a page, the cursor on slot 0 (then on the last slot used, while the program runs), and beside them the summary of the slot under the cursor, as UQM draws it: the status area, the devices, the cargo, the lander, the resource units, the credits, the date and the place.

- **Up and Down** move a slot, wrapping between 0 and 49; **Left**, **Right**, **PageUp** and **PageDown** move five, as UQM's.
- **Enter** (or **Space**) on a slot names it in place: the line shows the game's date and the slot's old name, the cursor after it. Type the name (up to 63 bytes, no wider than the line's box: a character that won't fit is refused); **Backspace**, **Delete**, **Home**, **End**, **Left** and **Right** edit it; **Up**, **Down**, **PageUp** and **PageDown** step a character through UQM's joystick alphabet. **Enter** saves: "Saving . . ." and the screen closes, the game written to `slot-NN.json` in the saves' folder. **Esc** gives the name up and goes back to the list.
- **Esc** (or **Backspace**) on the list closes the screen.

Open it with `--save-screen load` for the Load screen: an empty slot is refused (nothing happens), and with autosaves in the folder a page of them comes before slot 0 (Up from slot 0), numbered A1 to A3. A load picked shows "Loading . . ." and loads the save into the running game (item 4, below); one that won't load (damaged, or another version's since the list was read) goes back to the list, a notice saying why, the game as it was.

Without `--saves`, a testing start (`--start-docked` here) saves to no slot, even with a `--save` file (that takes only its autosave): a save shows "Unable to save game!" until a key, then the list again.

Headless, keys can be given one a frame with `--save-screen-keys`, for instance:

```
godot --headless --path game -- --host --skip-intro --start-docked --saves /tmp/crateris-saves \
  --save-screen save:30 --save-screen-keys "down,down,select,type:My first save,select" --quit-after 120
```

saves to slot 2, named "My first save" (the log says so; `slot-02.json`'s `summary` holds the name). The keys are `up`, `down`, `left`, `right`, `pageup`, `pagedown`, `select`, `cancel`, `escape`, `home`, `end`, `delete`, `backspace` and `type:TEXT`.

The screen is the host's (a guest's game menu refuses it). Opened by `--save-screen` the game runs on while it's up, the host's ship taking no keys; opened from the game menu, a solo host's game waits (below).

## The game menu (item 3)

```
godot --path game -- --host --skip-intro --start-at 1752:1450 --saves /tmp/crateris-saves
```

Press **Esc** for the hyperspace menu, **Down** twice to Game menu and **Enter**: UQM's game menu opens over it, Save, Load, Quit, Settings and Exit, the cursor on Save (Up and Down, or Left and Right, move round it; **Esc** or Exit closes it). It opens the same way from the system menu, from the orbit menu (its fourth entry), from the host's encounter screen (its third choice, below Hail and Attack) and from Save/Load in the starbase's outfitting or shipyard (`--start-docked`).

- **Save** opens the Save screen (item 2); a save made closes the game menu, back to the menu or screen it came from. **Load** opens the Load screen, guests in the game or not; a load made closes the game menu with it (item 4, below).
- **Settings** opens the in-game Settings over it (item 8, below); leaving them puts the cursor back on Settings.
- **Quit** asks "Really Quit?" with No lit: **Left** and **Right** choose, **Enter** answers, **Esc** is No. Yes ends the game (back at the main menu since item 5, below): the host's saves its autosave and lets the guests go, a guest's leaves. **F10** asks it anywhere, menu or not, but over a name being typed (the Settings' or the save screen's) or the about screen.

While a host alone in the game has the menu, its Save or Load screen or "Really Quit?" up, the game waits (the status says so); with a guest in the game (one watching their intro too) it runs on, and a guest joining lifts the wait. Join as a guest (`--join 127.0.0.1`) and open the game menu there: its Save and Load say only the host saves and loads.

Headless, a `--script` can open the game menu and `--save-screen-keys` alone gives keys to the screen it opens; for instance from the orbit menu:

```
godot --headless --path game -- --host --skip-intro --start-orbit 82:3 --saves /tmp/crateris-saves \
  --script "none:24,down:2,down:2,down:2,select:2,select:2" --save-screen-keys "select,type:In orbit,select" --quit-after 160
```

saves to slot 0 in Earth's orbit. A script's `f10` step asks "Really Quit?" (`f10:2,menuleft:2,select:2` quits), and the host's `guests:N` step waits until the game has exactly N guests (the network test's host opens its menu once its guests have joined).

## Loading in a session (item 4)

The host's Load replaces the running game with the save picked, the server kept open; nobody is asked first. Save a game with a guest in it, then load it in another game with guests in:

```
godot --path game -- --host --skip-intro --start-at 1752:1450 --saves /tmp/crateris-saves
godot --path game -- --join 127.0.0.1 --name A --id guest-a --skip-intro
```

Fly A a little, save to a slot from the host's game menu and quit both (each goes back to its main menu: choose Quit there, or close the windows). Start the host again (`--start-orbit 82:3`, the same `--saves`), join A again and a guest B (`--name B --id guest-b`, without `--skip-intro`: B's first join plays the intro, Esc ends it), then choose the host's game menu's Load and pick the slot:

- The host's screen shows the loaded game (no intro: a loaded game), "Loaded the saved game" in a notice; its autosave goes to the loaded game's id from then on (the old game's isn't written again).
- A, in the save, is told "The host loaded a saved game." and rejoins where the save has its ship ("Welcome back").
- B, new to the save, joins it as a first join: the intro plays on B's screen again (one watching their intro as the host loads starts it over), and B's escort undocks from the host's flagship when it ends.
- Every screen of the old game is gone on everyone's side: a talk, a battle, a menu, the giving screen, a report; ships in a system move on smoothly from the loaded game's frames.
- A guest joining after the load (`--name C --id guest-c`) joins the loaded game, as any join.

Once the game is over (lost or won) Load loads nothing: the game ends back at the main menu, whose Load Game loads one (item 5, below). Headless, the game menu's Load is the testing entry: a host's `--script` opening the game menu and choosing Load, `--save-screen-keys` picking the slot, as the network test does:

```
godot --headless --path game -- --host --skip-intro --start-orbit 82:3 --saves /tmp/crateris-saves \
  --script "guests:2,none:24,down:2,down:2,down:2,select:2,down:2,select:2" --save-screen-keys select --quit-after-join 720
```

A guest's `intro:N` step holds nothing for N frames and then waits until the intro plays on its screen (`none:120,cancel:1,intro:24,none:48,cancel:1` ends whichever intro it's shown, its first or the one the load brings).

## The main menu and the program's flow (item 5)

Start the game with no options:

```
godot --path game
```

(With no content the first-run content screen comes first, as before.) The title shows for 3 seconds, or until a key, then the screen goes black for half a second and UQM's main menu fades in: New Game, Load Game, Super Melee, Setup and Quit, the entry under the cursor lit (its lit frame; UQM's flashing comes with the visual-fidelity pass), and "v0.8.0" in the tiny font at the bottom right.

- **Up and Down** move the cursor, wrapping round the five. Left and Right do nothing but count as a key; Esc does nothing.
- **New Game** asks "Host or join?": Left, Right, Up or Down choose, Enter answers, Esc goes back. **Host** fades out and starts a new game, the host screen first (item 6, below), then the intro (Esc ends it). **Join** opens the join screen (item 6, below).
- **Load Game** fades out to the Load screen (item 2) with its autosaves' page (Up from slot 0). A save picked is hosted (no intro), the host screen first; Esc goes back to the menu, the cursor on New Game.
- **Super Melee** fades out to its host screen, whose Enter opens Super Melee's setup screen (*Super Melee, so far*, below). **Setup** opens Setup (item 7, below).
- **Quit** fades to black and ends the program, asking nothing. Closing the window ends it from anywhere.
- Leave the menu alone for 20 seconds: after a second's wait it fades to black, shows the title and plays the credits (without the out-takes; Enter or Esc ends them at once), then the menu again on New Game.

**Every game ends back at the menu**, each player at their own end:

- The game over's words: Enter or Esc.
- The victory: after the ending's slides and the credits.
- The game menu's Quit or F10, "Really Quit?" answered Yes: the host's game saves its autosave, closes the server and lets the guests go.
- A guest whose host has gone is told "The host closed the game." in a box over the menu; a refused `--join` says why the same way (a join from the join screen says it on the join screen: item 6, below).
- A guest watching the game over or the credits keeps them when the host goes, and comes to the menu at their end.

From the menu a new game or a load starts afresh in the same program. Try it: Host a new game, end the intro, press F10, Left and Enter; at the menu choose Load Game and pick the autosave (A1) to carry on.

The command-line options skip the menu and start as before: `--host` (alone it loads the newest autosave), `--join ADDRESS`, `--load FILE`, `--save FILE`, `--melee` (Super Melee, below) and the testing options (`--start-at`, `--start-orbit` and so on); the game they start still ends at the menu. Headless, a start with no options takes its menu keys from `--menu-script` (one each frame the menu takes keys: `up`, `down`, `left`, `right`, `select`, `cancel`, `key` for any key, `wait:N` for N frames), carried on across visits to the menu; `--script` drives each game it starts, afresh for each, and `--save-screen-keys` the Load screen. A headless run (or one with `--report`) with no `--menu-script` key left ends at the menu, and at the menu's Load screen with no `--save-screen-keys` key left, its exit code the last game's (1 after a failure); a windowed `--quit-after` run stays to its frame limit, the exit code the same. Use a scratch folder for the saves and the user folder:

```
XDG_DATA_HOME=/tmp/crateris-xdg godot --headless --path game -- --saves /tmp/crateris-saves --skip-intro \
  --menu-script "key,select,select,select,down,select,select,up,select" --save-screen-keys "up,select" \
  --script "none:48,f10:1,menuleft:1,select:1" --quit-after 2400
```

hosts a new game from the menu (a `select` closing the host screen, item 6), quits it back to the menu, loads its autosave from Load Game (another `select` for its host screen), quits that too and ends with Quit. `--credits-speed N` runs the credits N times as fast (testing; the network test's guest watches its credits run on after the host's end).

## The join and host screens (item 6)

**Join.** At the main menu choose New Game, then Join: the join screen opens over the menu, in the look of UQM's Super Melee network dialog. Its lines are Host (the host's address), Port, Name, "Connect to remote host" and "Cancel"; Host and Port start as the last join's (kept in the settings, item 7; Port `--port` if given, else the settings' port, 24642 by default), Name as `--name` (or Setup's name, or your system's user name), and each opening after the first starts from what you last typed.

- **Up and Down** move between the lines, wrapping. **Enter** on Host, Port or Name types in it: the text gets a lit box and a cursor at its end; type, Backspace, Delete, Home, End, Left and Right edit; Enter keeps the text, Esc puts it back as it was. A line holds up to 48 bytes.
- The Host line takes `ADDRESS` or `ADDRESS:PORT` (an IPv6 address bare, or `[ADDRESS]:PORT`); a port given there replaces the Port line's.
- **Connect to remote host** checks what you typed (an address, a port from 1 to 65535, a name) and says a problem in a box (Enter or Esc back). Then "Connecting to ADDRESS:PORT..." shows with "Press Esc to cancel.": Esc gives it up, back on the lines. When the host welcomes you the screen closes at once and the game shows (your first join's intro, if it's your first time in that game).
- A refusal or a failure is said in a box on the join screen: the game full (with the host's number of players), a version mismatch, the player already connected, the game over, a bad name, the host unreachable or gone. Enter or Esc goes back to the main menu.
- **Cancel**, or Esc on the lines, goes back to the main menu.

A name longer than a line holds (`--name` takes up to 64 characters) shows cut, but joins whole unless you change the line. The name you type is yours from then on: Connect keeps it in the settings, with the address and port (item 7). `--join ADDRESS[:PORT]` still joins at once, skipping the menu.

**Host.** Whenever you host from the main menu (New Game's Host, a save picked on Load Game, or Super Melee, whose words are below) the host screen shows over black before the game: the port, up to three of this computer's addresses that friends on your network join with (`ADDRESS:PORT`), and what the router said to UPnP: "Asking the router to open the port...", then the port opened with the address friends on the internet join with, or that no router answered or it refused (forward the port by hand). With `--no-upnp` it says UPnP is off. The game has started underneath (friends can join already); alone, its world waits, as under the game menu, and a new game's intro plays once you close the screen with Enter or Esc. `--host` skips the menu and the host screen; the status line says the same things as before.

Try it with two programs, a host from its menu and a guest from its join screen:

```
godot --path game -- --port 24901
godot --path game -- --port 24901 --name Gus
```

On the first choose New Game, Host, and read the host screen; Enter. On the second choose New Game, Join, type `127.0.0.1` in Host and choose Connect to remote host. Start a third with the same `--name` and `--id` as the second (`--id guest-g` on both) to see a refusal on the join screen ("That player is already connected.").

Headless, the join screen takes `--menu-script`'s keys, with `pageup`, `pagedown`, `home`, `end`, `delete`, `backspace` and `type:TEXT` (TEXT's characters one a frame) for the text entries; while it connects the script waits for the host's answer, unless its next step is `cancel`, which gives the connection up (a `wait:N` before it still counts its frames), so `...,select,wait:30,cancel,select` connects, gives up half a second later and connects again. For instance, with a host from the command line:

```
XDG_DATA_HOME=/tmp/crateris-xdg-h godot --headless --path game -- --host --no-upnp --port 24901 --skip-intro \
  --save /tmp/crateris-h.json --quit-after 600 &
XDG_DATA_HOME=/tmp/crateris-xdg-g godot --headless --path game -- --no-upnp --port 24901 --skip-intro --name Gus --id guest-g \
  --menu-script "key,select,right,select,select,type:127.0.0.1,select,down,down,select,backspace,backspace,type:ster,select,down,select,up,select" \
  --script "none:48,f10:1,menuleft:1,select:1" --report /tmp/crateris-g.json --quit-after 900
```

joins as "Gster" (the name edited on the join screen), quits back to the menu and ends with Quit. With `--id host` (the host's own id) on the guest and `--menu-script "key,select,right,select,select,type:127.0.0.1,select,up,up,select,select"` the join is refused on the join screen, its Select goes back to the menu, and the run ends there with code 1; the report's `menu.join_said` has the refusal. A host from the menu shows the host screen, which a `select` closes:

```
XDG_DATA_HOME=/tmp/crateris-xdg godot --headless --path game -- --no-upnp --port 24900 --skip-intro --saves /tmp/crateris-saves \
  --menu-script "key,select,select,select,up,select" --script "none:48,f10:1,menuleft:1,select:1" --quit-after 1200
```

logs "The host screen: Hosting on port 24900. / Friends on your network join with / ..." and, alone, "The game waits while the host has the host screen up" until its `select`. A testing run (headless, or with `--report`) at the host screen with no `--menu-script` key left ends there.

## Setup and the settings (item 7)

At the main menu choose **Setup**: it opens at once over the menu, with six lines, Display, Sound, Controls, Player, Network and Quit Setup. Up and Down move (wrapping), Enter opens a page, Esc goes to Quit Setup and takes it; leaving puts you back on the menu's Setup. Each page ends with Done (Esc takes it), back on the main page.

- **Display**: windowed or fullscreen, the window's scale (100% to 200% of 1024 by 768: the window's size, the game laying itself out in it as in a maximised window), show FPS (the frame rate in the top right corner). Left and Right move the highlight, Enter chooses it, as UQM's. **F11** toggles fullscreen anywhere for the run, as UQM's, without saving it; Setup shows the window as it is, and leaving Setup with a change keeps that too (F11 alone isn't a change; a Display choice made in Setup stays one while it differs from what Setup opened with, F11 after it or not). Leaving Setup sets the window to what its Display line shows, changed or not.
- **Sound** (stage 6c item 9): the music's, effects' and speech's volumes (Left and Right, 5 at a time), positional sound, the 3DO music and speech; a line under them says what the lit one does and when it's heard. `docs/how-to-try/audio.md` has it.
- **Controls**: thrust, down, turn left, turn right, weapon, special and escape, three keys each (`-` an empty one). Left and Right choose a key, Enter waits for the new key (the next you press: it leaves any control that had it), Delete clears it. F1, F10, F11, P, Pause and T are the game's own and are refused, and so is a key Godot can't name back (some layouts' letters, Ö or ß). **Default keys** puts back Up, Down, Left, Right, Enter Space Ctrl, Shift and Escape. The keys apply in flight, on a planet and in battle; the menus keep theirs. Down is for picking ships in Super Melee, where thrust moves up (`--melee` so far: below); a settings file from before it gets the Down arrow for it, unless another control has that key there: then down has none until you give it one.
- **Player 2** (on the Controls page, stage 6d item 9): the name and keys of a second player at the same keyboard, for Super Melee alone. The keys are changed as your own; they start as UQM's second set: W thrust, S down, A and D turn, V weapon, B special, Escape. **Default keys** there puts back these alone. A key can be in both players' sets, and then works for both; the line says so ("(Up: player 1's too)"). An empty name is "Player 2". Done or Esc goes back to Controls.
- **Player**: the name (empty: your system's user name) and the player id; Enter types in them as on the join screen.
- **Network**: the port you host on (and the join screen's Port) and UPnP.

![Setup's Player 2 page: Down has the first player's Up as a second key](../screenshots/stage6d-setup-player2.png)

Leaving Setup applies what changed and writes it to the settings file, `settings.json` in Godot's user folder (on Linux `~/.local/share/godot/app_userdata/Attack on Crateris/settings.json`; `--settings FILE` uses another, for testing). The file also keeps the player id (made at the first start: it used to be `player-id.txt`) and the join screen's last address and port, and Super Melee's last setup. `--name`, `--id`, `--port`, `--no-upnp` and `--positional-sound` hold for their run over the settings and are never written into them; Setup says so beside the line ("--port 24714 holds for this run").

A settings file that can't be read (not JSON, or a field out of range: try `echo '{"port": 0}' > /tmp/crateris-bad.json` and `--settings /tmp/crateris-bad.json`) leaves the defaults for the run: the log says why, a box over the main menu says "The settings couldn't be read: the defaults are used. Setup says why.", and Setup shows the reason at the top. The file isn't written over until you leave Setup with a change (the join screen's Connect keeps its address and port, and the in-game Settings their Sound and Music, for the run only meanwhile); then it is kept beside as `settings.json.STAMP.bad`, and Setup stops showing the reason. A key in the file that can't be taken (an unknown name, a game's own key, a key given twice, a key another control has) is only left out, said in the log and at the top of Setup (until Setup writes the settings), the rest of the file kept; the next save (the player id made at the first start, a Connect, Sound or Music switched in the game, Setup) writes the file without it.

Headless, `--menu-script` drives Setup with the same steps as the join screen, and `bind:NAME` gives the key a control waits for (Godot's key names: `W`, `Kp 8`, `Ctrl`, `Space`). With `CRATERIS_CONTENT` set (a scratch user folder has no content):

```
XDG_DATA_HOME=/tmp/crateris-xdg godot --headless --path game -- --settings /tmp/crateris-settings.json --saves /tmp/crateris-saves \
  --skip-intro --menu-script "key,down,down,down,select,down,down,select,select,bind:W,cancel,down,select,select,type:Tester,select,cancel,down,select,select,backspace,backspace,backspace,backspace,backspace,type:24713,select,down,left,select,cancel,cancel,down,select" \
  --report /tmp/crateris-setup.json
```

sets thrust to W, the name to Tester, the port to 24713 and UPnP off, logs each step ("Setup: Controls: > Thrust: W [slot 1] <  ..."), and on Quit Setup "Setup left: ..." and "Settings saved (Setup): /tmp/crateris-settings.json"; then Quit. The report's `settings` has the file, what was read and saved and the run's own name, id, port and UPnP. Host with that file:

```
XDG_DATA_HOME=/tmp/crateris-xdg godot --headless --path game -- --host --skip-intro --settings /tmp/crateris-settings.json \
  --save /tmp/crateris-setup-host.json --quit-after 48
```

says "Hosting on port 24713." as Tester; with `--port 24714 --name Cli` it hosts on 24714 as Cli, the file unchanged.

## The in-game Settings (item 8)

Open the game menu (Esc, Down twice, Enter in hyperspace; or from the system or orbit menu, the host's encounter screen, or the starbase's Save/Load) and choose **Settings**, its fourth entry: UQM's Settings open in its place with **sound**, **music**, **captain**, **flagship** and **exit menu** (UQM's PC words; there's no Cyborg). The cursor starts on sound; Up and Down (or Left and Right) move round the five; while captain or flagship is lit the status says "Enter name", and on sound and music "Sound ON", "Music OFF" and so on, as UQM's. **Esc**, or Enter on exit menu, goes back to the game menu on Settings.

- **Enter** on sound or music turns your own off or on (since stage 6c item 9: `docs/how-to-try/audio.md`).
- **Enter** on captain or flagship names it as UQM's does: the box starts empty and you type the new name (in the starbase's status area it's drawn in the captain's or the flagship's box, in UQM's colours with its cursor; elsewhere the port doesn't draw that status area, so the status lines show the name as you type, the cursor a `|`). A character that would make the name wider than its box (or past UQM's 15 bytes) isn't taken. **Enter** keeps the name, an empty one too (as UQM's); **Esc** leaves the old name; either goes back to the Settings. Arrows, Home, End, Delete and Backspace edit; Up, Down, PageUp and PageDown work UQM's joystick alphabet at the cursor, as on the save screen.
- The name goes to the host, which renames your own ship's captain or flagship wherever you are (hyperspace, a system, orbit, an encounter, the starbase); every player sees it (the talks use it, the battle's status shows it). At the starbase's outfitting or shipyard the status area's box shows the new name, and outfitting's title over the ship too.
- While the host has paused the game (P), or the story is paused (a time skip with no talk leaves the menus up), a name kept is refused, said in the status lines (a pause starting while the name is on its way to the host refuses it unsaid: the old name stays); a solo host's own menu (the game waiting while it's up) doesn't stop it. A story talk shown to everyone, the ship leaving what the game menu was opened from, or the game's end closes the game menu, the Settings and the name with it, nothing sent.

F2 and F3 no longer rename at the starbase: UQM renames only through the Settings, so the port does too (and F2 and F3 can be bound in Setup's Controls).

Headless, a `--script` step `type:TEXT` types into the name the Settings have up (no commas or colons in it), `select` keeping it; for instance a guest naming its captain in hyperspace:

```
godot --headless --path game -- --join 127.0.0.1 --name G --id guest-g --skip-intro \
  --script "none:96,cancel:2,down:2,down:2,select:2,down:2,down:2,down:2,select:2,down:2,down:2,select:2,type:Gee,select:2,cancel:2,cancel:2" --quit-after 400
```

logs `Naming the captain` and `The captain renamed "Gee"`, and the host `guest-g renamed: captain "Gee"`.

## Left for later

- **Super Melee** with friends: stage 6d's items 8 and 9 (below).
- **Sound:** the main menu's music fade waits in silence (the content has no `music.mainmenu`). Setup's Sound page and the Settings' Sound and Music came with stage 6c.
- **The look:** the main menu's lit entry is its plain lit frame, without UQM's flashing (row 108); Setup is drawn as the content screens are, a plain panel; the status area (where a name typed in the Settings shows, and "Enter name") is drawn only at the starbase, the status lines saying it elsewhere (rows 110, 111). All are the visual-fidelity pass's.
- **Starmap** in the flight and orbit menus still says it comes later: stage 6b. *[since stage 6b item 7 it opens the star map: `docs/how-to-try/star-map.md`; the map takes UQM's `menu.key` keys, where these menus take Space as Select, a difference waiting on the owner (`docs/handoff.md`)]*
- **Waiting on the owner:** an empty name kept in the Settings stays empty, as UQM's text entry keeps it (the stage 6 plan's item 8, reading (fb)); whether to ignore empty names instead is the owner's to say. *[the owner kept it as UQM's, 2026-12-19: the plan's item 8 row]*

## Super Melee, so far (stage 6d items 6 to 9)

Choose **Super Melee** in the main menu: the screen goes black, and the host screen says how friends join it, as for a game; Enter closes it. (`--melee` goes there at once, with no menu and no host screen.) UQM's setup screen fades in, drawn as UQM draws it, with its menu sounds: each side's fleet and team name, the ship picker over them, Load's list, Save. **Battle!** fades to the picks, both sides' boxes over black, then the battle: one picture for everyone, the camera keeping both ships in view, the top side's ship in the upper status slot and the bottom's in the lower, no minimap. A ship destroyed, its side picks the next in a box over the battle, the lost ones crossed out. At the end both boxes show what's left; a key, or four seconds between two computers, fades back to the setup screen. The battle's music plays from its first frame, and the winner's ditty plays on over the game over. UQM's content has no music for the setup screen (`music.meleemenu`: a package that has one is heard).

![The setup screen, picking a ship](../screenshots/stage6d-melee-setup.png)

![A battle: the VUX at the top, the Earthling at the bottom](../screenshots/stage6d-melee-battle.png)

![The game over](../screenshots/stage6d-melee-over.png)

The keys are UQM's: on the setup screen the arrows, Enter and Escape (Escape goes from the menu to the fleets), Delete to empty a slot; in a pick and the battle your flight keys. P or Pause pauses a pick, the battle and the game over, not the setup screen, as in UQM (UQM's "Game paused" box in the middle); F10 asks "Really Quit?", whose Yes gives up a battle, and on the setup screen or at the game over leaves for the main menu. The last setup is kept in the settings file as you leave (the menu says so if it couldn't be written). Two computers left alone start their battle after ten seconds.

### Two at one keyboard (item 9)

Set both sides to **Human Control** (Enter on a side's control goes round them) and choose Battle!. The **bottom** side is the first player's, with their own flight keys: the arrows, Enter, Space or Ctrl for the weapon, Shift for the special. The **top** side is the second player's: **W** thrust, **A** and **D** turn, **V** weapon, **B** special, and in the picks W A S D to move and V to choose. Both can pick and fly at the same moment. Setup's Controls page, under **Player 2**, changes the second player's keys and name.

The setup screen has one cursor, for both teams, moved by the arrows as in UQM; Battle! starts it for both. One player alone, on either side, has the first player's keys. F10 and P are for both; "Really Quit?" and the game over take the menu's keys (the arrows and Enter), as in UQM. Either Shift, either Ctrl and Space are the first player's, so the second's little finger is best kept off the left ones, or the first given other keys in Setup. How many keys at once a keyboard can report is its own affair: if one is lost with several held, give a player others.

With friends in the melee too, two at one computer count as one of its four players, with a side each: the line under the picture says "Player 2", or their name, for the top side. A guest's computer can have two as well: Enter on both sides' controls takes both.

### With friends (item 8)

One player opens Super Melee and gives the others the address and port on the host screen (the port forwarded, as for a game, if the router doesn't do it: UPnP). The others choose **New Game**, then **Join**, type them and connect: they find out it's a melee, and see its setup screen (`--join ADDRESS` does the same). Up to four play, the host with them; one who joins in the middle of a battle watches it.

- **Taking a side:** everyone comes in watching. Go to a side's control (the top right or bottom right button) and press Enter: the side is yours, "Human Control" to you and "Network Control" to the others; Enter again leaves it. Each side is taken and left by itself, so to change sides take the one and leave the other. A side the computer had gets your own last team. The host's Enter goes round Human, the three computers and a friend who's watching. Two or more on a side take turns, ship by ship.
- **The teams:** change, load (from your own team files) or save your own side's; the other side's is its players'. The computer's are the host's. Each player's settings keep only their own teams, never one a friend brought or changed.
- **Battle!:** it starts once everyone on the sides has chosen it. The green line under the fleets says who's still waited for; any change takes the confirmations back, and each battle is confirmed anew.
- **The battle:** you see the others' cursors in the picks, and everyone sees the same battle. The line under the picture (over its top, in a window without room below) says who has each side and whose turn it is. At the end each player on a side presses a key.
- **Leaving:** F10. On a side in a battle, its Yes ends the battle for everyone; watching, at the game over or on the setup screen it takes you alone to your main menu. If a friend drops out, the next player on their side flies on, or the computer (Good). The host leaving ends it for all. Only the host can pause.

![The host at the left, a guest at the right: Battle! confirmed by one, the picks, the battle, the game over](../screenshots/stage6d-melee-guests.png)

To try it on one computer, two windows: `godot --path game -- --melee --name Hal`, then `godot --path game -- --join 127.0.0.1 --name Ann --id ann --settings /tmp/ann.json` (its own settings file, so the two don't share one).

Headless, `--melee-script` gives the keys, `--melee-script2` the second player's ship's beside it (its steps wait for the same things), `--melee-setup FILE` the setup (never kept), and the report's `melee` each battle's result. All go with `--join` too, for a guest's keys and own setup, and with a start at the main menu (`--menu-script "key,down,down,select,select"` goes to Super Melee and past its host screen), the script afresh each time Super Melee is opened. `--fixed-fps 24` (Godot's own option) runs it as fast as it goes:

```
cat > /tmp/melee.json <<'END'
{"top": {"control": "awesome", "name": "Tops", "ships": ["urquan", "utwig", null, null, null, null, null, null, null, null, null, null, null, null]},
 "bottom": {"control": "human", "name": "Bottoms", "ships": ["shofixti", "umgah", null, null, null, null, null, null, null, null, null, null, null, null]}}
END
XDG_DATA_HOME=/tmp/crateris-xdg godot --headless --fixed-fps 24 --path game -- --melee --melee-setup /tmp/melee.json \
  --melee-script "select,until:pick,fire,until:battle,thrust:30,right+thrust:20,fire:10,until:pick,none:5,fire,until:over,none:20,select,until:setup,none:5,f10,none:3,menuleft,select" \
  --settings /tmp/crateris-melee-settings.json --no-upnp --report /tmp/melee-report.json --quit-after 60000
```

The first ship is picked by "?" and flown a little, the second picked and left to its fate; the computer wins, Enter leaves the game over, and F10's Yes on the setup screen ends the run. With `"good"` for the bottom's `"human"`, two computers fight it out: `--melee-script "until:over,until:setup,f10,none:3,menuleft,select"`. `game/scripts/Options.cs` lists the script's steps.
