# How to try it: stage 6a, the menus

Stage 6a brings UQM's menus: the save slots, the save/load screen, the game menu, loading into a running game, the main menu, joining from it and Setup. This page grows with each item as it's built; the plan, with every decision, is `docs/plans/stage-6.md`; what differs from UQM is in `docs/differences.md`.

So far: the save slots and their summaries (item 1) and the save/load screen (item 2). The game menu that opens the screen is item 3's, so for now a testing option opens it.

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

The save/load screen's drawing is checked call for call against UQM's own (`tests/golden/gameopt-screens.json`, recorded by running UQM's `PickGame` with each drawing call written down: `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PATH --only gameopt` records it again). Its keys are in `SaveScreenTests`, `TextEntryTests`, `SaveScreenKeysTests` and `SaveScreenScriptTests` (topic `world`), its drawing in `SaveScreenDrawingTests` (topic `drawing`). The network test saves to a slot of a scratch `--saves` folder from the Save screen and reads the slot's summary back, opens the Load screen on it, and checks that a testing start without `--saves` can't save to a slot, with a `--save` file or without.

## The save/load screen (item 2)

Use a folder of your own for the saves (`--saves DIR`), so the game's own folder isn't touched:

```
godot --path game -- --host --skip-intro --start-docked --saves /tmp/crateris-saves --save-screen save
```

48 frames (2 s) in, the Save screen opens over the space window: the 50 slots, 5 a page, the cursor on slot 0 (then on the last slot used, while the program runs), and beside them the summary of the slot under the cursor, as UQM draws it: the status area, the devices, the cargo, the lander, the resource units, the credits, the date and the place.

- **Up and Down** move a slot, wrapping between 0 and 49; **Left**, **Right**, **PageUp** and **PageDown** move five, as UQM's.
- **Enter** (or **Space**) on a slot names it in place: the line shows the game's date and the slot's old name, the cursor after it. Type the name (up to 63 bytes, no wider than the line's box: a character that won't fit is refused); **Backspace**, **Delete**, **Home**, **End**, **Left** and **Right** edit it; **Up**, **Down**, **PageUp** and **PageDown** step a character through UQM's joystick alphabet. **Enter** saves: "Saving . . ." and the screen closes, the game written to `slot-NN.json` in the saves' folder. **Esc** gives the name up and goes back to the list.
- **Esc** (or **Backspace**) on the list closes the screen.

Open it with `--save-screen load` for the Load screen: an empty slot is refused (nothing happens), and with autosaves in the folder a page of them comes before slot 0 (Up from slot 0), numbered A1 to A3. Loading into the running game comes with item 4: a load picked shows "Loading . . ." for a second and goes back to the list, the status saying so.

Without `--saves`, a testing start (`--start-docked` here) saves to no slot, even with a `--save` file (that takes only its autosave): a save shows "Unable to save game!" until a key, then the list again.

Headless, keys can be given one a frame with `--save-screen-keys`, for instance:

```
godot --headless --path game -- --host --skip-intro --start-docked --saves /tmp/crateris-saves \
  --save-screen save:30 --save-screen-keys "down,down,select,type:My first save,select" --quit-after 120
```

saves to slot 2, named "My first save" (the log says so; `slot-02.json`'s `summary` holds the name). The keys are `up`, `down`, `left`, `right`, `pageup`, `pagedown`, `select`, `cancel`, `escape`, `home`, `end`, `delete`, `backspace` and `type:TEXT`.

The screen is the host's (a guest's game menu will refuse it, item 3); the game runs on while it's up for now (the solo host's hold is item 3's), the host's ship taking no keys.
