# How to try it: stage 6a, the menus

Stage 6a brings UQM's menus: the save slots, the save/load screen, the game menu, loading into a running game, the main menu, joining from it and Setup. This page grows with each item as it's built; the plan, with every decision, is `docs/plans/stage-6.md`; what differs from UQM is in `docs/differences.md`.

So far: the save slots and their summaries (item 1), the save/load screen (item 2) and the game menu that opens it (item 3).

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

The save/load screen's drawing is checked call for call against UQM's own (`tests/golden/gameopt-screens.json`, recorded by running UQM's `PickGame` with each drawing call written down: `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PATH --only gameopt` records it again). Its keys are in `SaveScreenTests`, `TextEntryTests`, `SaveScreenKeysTests` and `SaveScreenScriptTests` (topic `world`), its drawing in `SaveScreenDrawingTests` (topic `drawing`). The network test saves to a slot of a scratch `--saves` folder from the Save screen and reads the slot's summary back, opens the Load screen on it, and checks that a testing start without `--saves` can't save to a slot, with a `--save` file or without. The game menu's keys, "Really Quit?" and the solo host's hold are in `GameMenuTests` (topic `world`), its drawing in `OrbitScreenTextTests` (topic `content`); the network test saves from the game menu opened in each of its five places and reads each slot's place back, has a guest's Save and Load refused, a guest quit, and ends a game with the host's F10.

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
- **Settings** says it comes in a later stage (item 8).
- **Quit** asks "Really Quit?" with No lit: **Left** and **Right** choose, **Enter** answers, **Esc** is No. Yes ends the game (until the main menu, item 5): the host's saves its autosave and lets the guests go, a guest's leaves. **F10** asks it anywhere, menu or not, but over a naming line (the starbase's or the save screen's) or the about screen.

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

Fly A a little, save to a slot from the host's game menu and quit both. Start the host again (`--start-orbit 82:3`, the same `--saves`), join A again and a guest B (`--name B --id guest-b`, without `--skip-intro`: B's first join plays the intro, Esc ends it), then choose the host's game menu's Load and pick the slot:

- The host's screen shows the loaded game (no intro: a loaded game), "Loaded the saved game" in a notice; its autosave goes to the loaded game's id from then on (the old game's isn't written again).
- A, in the save, is told "The host loaded a saved game." and rejoins where the save has its ship ("Welcome back").
- B, new to the save, joins it as a first join: the intro plays on B's screen again (one watching their intro as the host loads starts it over), and B's escort undocks from the host's flagship when it ends.
- Every screen of the old game is gone on everyone's side: a talk, a battle, a menu, the giving screen, a report; ships in a system move on smoothly from the loaded game's frames.
- A guest joining after the load (`--name C --id guest-c`) joins the loaded game, as any join.

Once the game is over (lost or won) Load loads nothing (that comes with the main menu, item 5). Headless, the game menu's Load is the testing entry: a host's `--script` opening the game menu and choosing Load, `--save-screen-keys` picking the slot, as the network test does:

```
godot --headless --path game -- --host --skip-intro --start-orbit 82:3 --saves /tmp/crateris-saves \
  --script "guests:2,none:24,down:2,down:2,down:2,select:2,down:2,select:2" --save-screen-keys select --quit-after-join 720
```

A guest's `intro:N` step holds nothing for N frames and then waits until the intro plays on its screen (`none:120,cancel:1,intro:24,none:48,cancel:1` ends whichever intro it's shown, its first or the one the load brings).
