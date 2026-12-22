# How to try it: stage 6b, the star map and radar

Stage 6b brings UQM's star map, the autopilot it sets and the hyperspace radar: the hyperspace, system and orbit menus' Starmap opens the map with its stars, grid, fuel circle, spheres of influence, cursor, readout and search; Enter sets the autopilot, which flies the ship there as UQM's does; the title, message and status boxes show the coordinates, the map's readout and the blinking AUTO-PILOT; and the radar shows the stars, encounters and portals round the ship. In co-op each player's map, spheres and radar are their own, the other players, wrecks, containers and battles are on the map and the radar, and the world never pauses for a map. The plan, with every decision, is `docs/plans/stage-6.md` (the 6b items and co-op rules 9 to 13); what differs from UQM is in `docs/differences.md` (rows 112 and 114 to 119, and 89, 90 and 92 for the spheres, finding each other and the menus).

It's built: the autopilot on the host (item 1) and on the wire (item 2), the map's model (item 3), the spheres (item 4), the map's drawing (item 5), the title, message and status boxes (item 6), the map in the game (item 7), the radar (item 8) and the docs (item 9). What it leaves for later stages is at the end of this page.

**The keys at a glance:** in flight Esc opens the hyperspace or system menu, whose first entry is Starmap (the orbit menu's second, after Scan); Enter opens the map. On the map the arrows (or the keypad's 8, 2, 4 and 6) move the cursor, **PageUp** and **PageDown** (or the keypad's + and -) zoom in and out, **Enter** sets the autopilot at the cursor, **/** or **F6** searches by name, **Tab** chooses the next match in the search and the next player, wreck, container or battle outside it, and **Esc** closes the map. These are UQM's `menu.key` bindings (`MenuKeyBindings.Of`), so **Space**, **Right Shift** and the keypad's 0 close the map too, and **Right Ctrl** and the keypad's Enter set the autopilot, where the port's other menus take Space as Select (whether to bring those menus to `menu.key` waits on the owner: `docs/handoff.md`). The flight keys (turn left, turn right, thrust: Setup's) take the autopilot off.

## Set up

As for the content stage (`docs/how-to-try/content-stage.md`):

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
```

The testing options this stage adds (`game/scripts/Options.cs`'s summary has them all):

- `--start-autopilot X:Y` (item 1): the host's ship's autopilot set to that point of its space (universe units), as the map's Enter and closing set it, through the host's checks: after the place (`--start-at`, `--start-quasispace`, `--start-orbit`), from orbit leaving orbit as the map's closing does, the ship's own place clearing it, refused (a "Can't start there" notice) when the host would refuse a map's (not in flight or orbit, the lander down). Like `--start-fuel` it alone changes a loaded game and is saved with it.
- `--start-tracked SHIP[,SHIP]` (item 4): these ships' races' spheres tracked, as a talk with them tracks them (`StartSphereTracking`): every player's copy starts them at strength 1 at their centre, a guest joining later getting them too (`data/ships.json`'s ids, as `--start-allied`'s). Set before `--start-date`, so the days move the fleets from where the tracking found them.
- `--script` steps: `starmap:open`, `starmap:close`, `autopilot:X:Y` and `autopilot:clear` (item 2) send the map's messages to the host, a frame each, with no map opened; `mapkey:NAME:N` holds a key on the player's own map for N frames, NAME as UQM's `menu.key` names it (`Up`, `Down`, `Left`, `Right`, `Return`, `Escape`, `Tab`, `PageUp`, `PageDown`, `/`, `F6`...), and `maptype:TEXT` types TEXT on it, the search's (item 7). `cancel` opens the flight menu in flight and `select` takes its Starmap, as for the other menus.
- The report (`--report FILE`) has `autopilots` (each ship with one set, its point) and `autopilot_words` (AUTO-PILOT or OUT OF FUEL, as the message box has them).

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/run_tests.py   # every topic
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/test_network.py
```

By item:

- **The autopilot** (items 1 and 2): the flight's replays against UQM's own runs (`HyperFlightTests`, `HyperEncounterTests` and `QuasiSpaceTests`, topic `hyperspace`, and `IpFlightTests`, topic `systems`: `hyperspace-flight.json`, `hyperspace-encounters.json`, `quasispace.json` and `ip-flight.json` have scenarios turning, stopping, arriving, cancelled by the keys, off the locked heading, out of fuel, passing a star or a vortex and flying through a system and out); `AutopilotTests` (topic `world`: where it's cleared and kept, a flight over one star into another, the save, `--start-autopilot`); `AutopilotOrderTests` (topic `world`: the host's checks and refusals, orbit left as the map closes, the messages held through a pause); `AutopilotWireTests` (topic `net`: the messages, the snapshot's autopilots, the script's steps, the words).
- **The map's model** (item 3): `StarMapScreenTests` (topic `hyperspace`): 52 scenarios of keys replayed against UQM's own `pstarmap.c` run on the same keys at the same times (`tests/golden/starmap.json`): the cursor, its repeat, the edges, the zoom, the readout, the autopilot, the search.
- **The spheres** (item 4): `SphereWalkTests` (topic `hyperspace`: 28 of UQM's `UpdateMap` walks, `starmap.json`'s `spheres`, replayed redraw by redraw, keys cutting them short), `SpheresTests` (topic `world`: each player's copy, tracking, the update as a map opens, the wire and the save).
- **The drawing** (item 5): `StarMapDrawingTests` (topic `drawing`: 41 scenarios drawn call for call as UQM's `DrawStarMap` draws them, `tests/golden/starmap-draw.json`, and the map drawn again as the ship, its fuel, its autopilot or the portal changes) and `OvalsTests` (2,659 of UQM's ovals, `tests/golden/ovals.json`).
- **The boxes** (item 6): `SisBoxesTests` (topic `drawing`: UQM's `sis.c` run on 16 scripts, `tests/golden/sis-boxes.json`, and the flights' frames).
- **The map in the game** (item 7): `StarMapInGameTests` (topic `hyperspace`: the frames, the walk before the first turn, the others and Tab, the map closing as the ship leaves, the pauses, the keys).
- **The radar** (item 8): `RadarTests` (topic `drawing`: the 28 hyperspace and QuasiSpace scenarios' radars call for call as UQM's `SeedUniverse` draws them, `tests/golden/radar-draw.json`, and the others' blips).

The recordings are remade from the UQM checkout with `python3 tools/extract/golden_uqm.py --uqm ../uqm-0.8.0/sc2 --content PACKAGE --only starmap,ovals,sis-boxes,radar-draw` (with `hyperspace-flight`, `hyperspace-encounters`, `quasispace` and `contact`, which writes `ip-flight.json`, for the autopilot's flights; `docs/uqm-data.md` describes each).

The network test has guest J in QuasiSpace send the map's messages by script (the map opened, a point nearby, the map closed): the host takes them in order, J flies there and the autopilot ends, both seeing it; J sets a far one and leaves on its way, AUTO-PILOT in its report and the point in the host's save. Guest K joins a host whose Ilwrath sphere is tracked (`--start-tracked ilwrath`): K's copy starts it at strength 1, K opens its own map from the hyperspace menu, the sphere walks to its actual 256, K's map keys move the cursor and Enter sets the autopilot there (the host takes it, both see it), and Escape closes the map, back to flight.

## The star map (items 3, 5 and 7)

```
godot --path game -- --host --skip-intro --start-at 1752:1450 --start-tracked ilwrath --saves /tmp/crateris-saves
```

Press **Esc** for the hyperspace menu and **Enter** on Starmap. The map opens over the space window, as UQM draws it: the whole universe at the farthest of five zoom levels, a grid every 500 units, the fuel circle (the ship's reach, a dark grey disc round it), the spheres of influence you know as ovals in each race's colour with its name, all 502 stars, the Arilou's portal while it's open, and your ship's place flashing. The cursor starts on your autopilot's point if one is set, else on your ship.

- **The cursor** moves a display pixel a step; held, it speeds up (UQM's accelerating repeat, every key held sharing one). It snaps to the biggest star under it. The message box names the star (or nothing for empty space), the title box gives the cursor's coordinates, and the status line the fuel the straight trip needs ("Fuel: 12.3").
- **Zoom**: PageUp zooms in on the cursor, PageDown out; the map re-centres as the cursor leaves the display.
- **Enter** sets the autopilot at the cursor (a dotted line from the ship to it) and stays in the map. Enter on your own place (the star, in a system) clears it.
- **Search**: **/** or **F6**, then type a name (`sol`, part of one, or a cluster with its star's prefix: `be cen`); the cursor jumps to the first match and the box shows the name; **Tab** goes to the next match, wrapping round. Backspace, Delete, Home, End, Left and Right edit, and Up, Down, PageUp and PageDown work UQM's joystick alphabet at the text's cursor (Space types a space: only Esc leaves the search); a letter that would make the text wider than the box isn't taken. **Enter** keeps the cursor on the star found, **Esc** puts it back where it was.
- **Esc** closes the map, and the hyperspace menu with it: back to flight (the ship's keys once let go). The title box shows your ship's place again.

The world goes on while the map is open (rule 9): the ship takes no keys but flies on (on its autopilot too) and can be met. The fuel circle, the line and the flashing place follow it as it moves, and the map closes at once if the ship leaves where it was opened (a meeting, a star, a crossing, out of the system, out of orbit). Under the host's pause (P) or a story's the map waits, taking no keys, and the host holds what a guest's map sent meanwhile until it lifts; P (or Pause) outside the search is still the host's pause key.

The same map opens from the system menu (your ship's place is the system's star) and from the orbit menu (Down to Starmap, Enter); from orbit, **Esc** goes back to the orbit menu on Starmap.

## The autopilot (items 1 and 2)

Set a point on the map (Enter) and close it. The ship turns toward the point, stops as it faces it, then thrusts there at its drive's top speed, as UQM's `sis_hyper_preprocess` flies it. **AUTO-PILOT** blinks in the message box (UQM's seven colours); with no fuel aboard **OUT OF FUEL** blinks instead and the ship slows, the autopilot kept (in QuasiSpace no fuel burns and the ship flies on).

- Turning left or right, or thrusting, takes it off; so does arriving.
- Stars on the way aren't entered: only the star at the point is. Set it on a star past another and watch it fly over the first.
- In a system the ship flies straight ahead through the planets, entering none, until it leaves the system. Entering a system and every crossing into or out of QuasiSpace clear it.
- It's kept through orbit, meetings, battles, a save and load, and a player leaving and coming back; a ship that's wrecked loses it.
- **From orbit**, a point set on the map leaves orbit as the map closes, the ship flying off on it (refused while your lander is down: the autopilot is kept, and Navigate leaves orbit later). Try `--start-orbit 82:3`, then Starmap, a point outside Sol, Enter and Esc.
- Change the point after the ship has locked its heading and it steers to the new one (the port unlocks the heading at a new point; UQM as its menu closes).

The autopilot is the ship's, run by the host: a guest's map sends the host its Enter and closing, which the host checks (in flight or orbit, not a wreck, the lander not down, nothing in the way) and holds through a pause. The snapshot carries every ship's autopilot; others' lines aren't drawn on your map (question 19). Headless, `--start-autopilot` does the same as the map's Enter and closing:

```
godot --headless --path game -- --host --skip-intro --start-at 1752:1500 --start-autopilot 2058:475 \
  --save /tmp/crateris-ap.json --quit-after 480
```

logs "Starting on the autopilot to 2058:475" and flies toward it; with `--start-orbit 82:3` instead of `--start-at` it says "Starting on the autopilot to 2058:475, leaving orbit".

## The spheres (item 4)

The map shows the spheres of influence you have seen: each race you (or anyone: tracking is shared story) have talked to, and a few the events track. Each player's are their own, kept by the host and saved with them: they're updated to where the fleets really are only when **your** map opens outside QuasiSpace, as UQM's are. As it opens the map walks each sphere from where you last saw it to where it is now, one at a time, the moving one white, then draws the map; any of the map's keys puts the rest in place at once (a key held as the map opens counts once let go and pressed again). A sphere that has shrunk to nothing leaves your map.

With the command above, the Ilwrath's sphere starts tracked at strength 1 at its centre: the first opening grows it to its actual size, and the next has nothing to walk unless the fleet has moved. A guest who joins later gets it at strength 1 too, and sees it grow at their own first opening; the host's copy isn't changed by the guest's. Meet a race and its sphere appears and grows at your next opening; `--start-date` after `--start-tracked` moves the fleets on from where the tracking found them.

## The others on the map (item 7)

The other players and wrecks, leavers' containers and battle markers in your space are marked over the map with a small diamond in the edge markers' colours (players light green, wrecks grey, containers orange, battles red), labelled as the edge markers are; one off the display gets an arrow at the map's edge. One in a system is at its star. **Tab** (outside the search) puts the cursor on the next of them, white once chosen: its label in the message box, its place in the title box and the fuel line, the cursor following it as it moves. **Enter** sets the autopilot to its place at that moment (question 18: the autopilot is a point; it doesn't follow). A move, the search, or it leaving the map lets it go. The edge markers stay in the flight views.

Try it with a guest:

```
godot --path game -- --host --skip-intro --start-at 1752:1450 --saves /tmp/crateris-saves
godot --path game -- --join 127.0.0.1 --name A --id guest-a --skip-intro
```

Fly A away, then open the host's map, Tab to A, Enter and Esc: the host flies to where A was.

Headless, a guest's script drives its own map (as the network test's K does), with a host to join:

```
godot --headless --path game -- --host --skip-intro --start-at 1752:1450 --start-tracked ilwrath \
  --save /tmp/crateris-k-host.json --quit-after 480 &
godot --headless --path game -- --join 127.0.0.1 --name K --id guest-k --skip-intro \
  --script "none:96,cancel:1,select:1,none:72,mapkey:Right:6,none:2,mapkey:Return:1,none:4,mapkey:Escape:1,none:48" --quit-after 300
```

logs "The star map opened, its spheres walking" (or "The star map opened" with none to walk), "Star map: the autopilot set to X:Y", "The star map closed" and "Back to flight"; the host logs "guest-k opened the star map", "guest-k set the autopilot to X:Y" and "guest-k closed the star map". Leave a frame between two `mapkey` steps: a key pressed as another is let go keeps the repeat's wait going, as UQM's does.

## QuasiSpace's map (items 3, 5 and 7)

```
godot --path game -- --host --skip-intro --start-quasispace 4300:4300 --saves /tmp/crateris-saves
```

The map in QuasiSpace is green with its 16 stars (the Arilou's homeworld bigger), the portal home while it's open; no spheres, no walk, no fuel circle (the fuel line says 0.0), and no search (UQM's plays its failure sound, which waits for the audio stage). The autopilot flies there with no fuel and is cleared as the ship crosses out.

## The title, message and status boxes (item 6)

In hyperspace, QuasiSpace, systems and orbit the title box (the coordinates, or the planet's name in a planet's view and in orbit), the message box (HyperSpace, QuasiSpace or the system's name, AUTO-PILOT, OUT OF FUEL, the map's readout) and the status message (the date) are drawn as UQM's `sis.c` draws them, about the space window. While your map is open its readout owns them; the date waits for its end. The rest of the flight screens' status area is still the status panel's words (row 64).

## The radar (item 8)

In hyperspace and QuasiSpace the radar is drawn where the flight menu's box is, while the menu is closed (the menu, the map and the game menu cover it, as do the giving and rescue screens): a green ground, a grid every 200 units, the stars round the ship by size, every encounter the host sends you (off the screen too), the portals and your ship in the middle, as UQM's `SeedUniverse` draws it. The other players and wrecks are drawn as ship blips, containers and battles as encounter blips, in the edge markers' colours. Through a star's or a meeting's spin it goes on, the encounters with it.

```
godot --path game -- --host --skip-intro --start-at 5800:6100 --start-encounter urquan --saves /tmp/crateris-saves
```

shows an Ur-Quan group's blip coming in.

## What's different from UQM

The world goes on while a map is open (rule 9), so the ship moves and the map follows it (rows 116, 118); each player's spheres are their own (row 115); the autopilot is the ship's, set through the host, flying while the map is open, a new point unlocking the heading (row 112); the map's frames are the view's, 60 a second, and its repeat counts only `menu.key`'s map keys (row 114); the boxes and the radar are each player's own, the AUTO-PILOT blink going on while their menu is open (rows 117, 119); the others on the map and radar, and Tab to choose them, are the port's (rows 90, 118, 119).

## Left for later

- **Sound:** the map's failure sound (a search in QuasiSpace, Tab with nothing matching) and the search's text entry's sounds are worked out but not played: the audio stage, 6c.
- **The look:** the map's fade in (`ScreenTransition`) isn't drawn, and the flight screens' status area round the boxes and the radar is still the status panel (rows 64, 116): the visual-fidelity pass.
- **The other menus' keys:** the port's other menus take Space as Select and Backspace as Cancel where `menu.key` has Space as Cancel and Backspace as the text's key; the map takes `menu.key`'s (`differences.md` row 130, the owner's choice).
- **Not run by hand:** the map with friends in a window, flying to a chosen player, and the spheres' walk are checked by the tests and the network test, not yet by eye (the radar was seen windowed under Xvfb with its grid, stars and ship's blip): for the owner's playtesting.
