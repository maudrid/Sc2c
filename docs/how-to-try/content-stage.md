# How to try it: the content stage

The content stage gives the game UQM 0.8.0's own content and uses it where stage 2 drew placeholders. On first start the game gets the official content package, once. Then stars, planets and moons have their UQM names; the orbit screen reads in UQM's words and fonts; every world has its own surface map and turns above it, lit as UQM lights it; the system views and hyperspace are drawn from UQM's sprites; contact with stars and worlds is decided by the sprites' shapes; and flying into a star plays UQM's entry. The plan, with every decision, is `docs/plans/content-stage.md`; what still differs from UQM is in `docs/differences.md`.

![The first-run screen](../screenshots/content-first-run.png)

![Orbiting Luna: the orbit screen's title and the status say where you are by name](../screenshots/content-names-orbit.png)

## Set up

As for stage 1 (`docs/how-to-try/stage-1.md`): install the toolchain once, then

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
```

The content package is never added to the repository. The game keeps its own copy in Godot's user folder after the first start. For the tests and headless runs, point at a copy with `CRATERIS_CONTENT` (the file or its folder) or `--content PATH`.

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test   # 191 tests, about 40 s
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm python3 tools/test_network.py
```

What should happen: `dotnet test` reports 191 passed and none skipped. Without the package, the tests that need it are skipped, each saying so, and the rest pass. The network test prints `ok` lines ending in "all network checks passed". Each part below says which tests check it and how.

## Play it: the whole stage in one go

1. **First start.** Move the game's copy of the package away if you have one (`content/uqm-0.8.0-content.uqm` in `~/.local/share/godot/app_userdata/Attack on Crateris/` on Linux), and start the game (`godot --path game`). The content screen shows the notice. **Download** fetches 11.5 MB, checks it and starts the game; **Use a file I already have...** takes a copy you have. Start again: it goes straight in. *[since stage 6a item 5 "the game" is the title and the main menu, New Game then Host starting a new game; `godot --path game -- --host` starts one at once]*
2. **Sol.** A new game starts inside the Sol system, as UQM's *[since 2026-12-23; before, in hyperspace at Sol]*, drawn from UQM's sprites *[since stage 6a item 5, from the main menu's New Game, Host, or with `--host`]*. *[since endgame item 9 a new game opens with the intro on your screen, the game waiting until it ends (Esc ends it); add `--skip-intro` to start as written (`godot --path game -- --skip-intro`; since stage 6a item 5 `godot --path game -- --host --skip-intro`)]* Fly down off the edge of the view into hyperspace, away a little, turn and fly back: as the ship's nose reaches the star's centre, it turns, shrinks into Sol, and the Sol system appears. The status says "entering Sol" while it plays.
3. **The system.** Sol's outer view has its background stars, the sun and the planets in their colours, lit from the sun's side. Its title is "Sol". Fly into Earth, the third planet: the inner view shows "Earth, Sol (2 moons)", Earth under its red shield, Luna and the starbase.
4. **Luna.** Fly into Luna. "Entering planetary orbit" shows while Luna comes in, then it turns slowly among the stars above its grey cratered map, lit as in UQM. Choose Scan: the title is "Luna" and the report reads "Orbit: 1.00 a.u.", "Atmo: Vacuum", "Temp: -18° c" and the rest in UQM's font. Choose Autoscan: each scan tints the map as it passes. Navigate leaves orbit.
5. **Earth.** Orbit Earth: its own map, reddened, with the shield's halo round the turning planet.
6. **The about screen.** Press **F1** for the content notice; F1 or Esc closes it.
7. **With a friend.** `godot --path game -- --host --name Host` and `godot --path game -- --join 127.0.0.1 --name Guest --id guest-1`: each sees the other's flagship by its sprite, and each sees the other's entry into a star. A guest who joins while the host is entering a star rides in with the flagship and undocks once they've both arrived. Two players orbiting the same world see the same side of it. *[since endgame item 9 the intro plays first, on the host's screen at a new game (the game waiting) and on the guest's at its first join (its escort joining when it ends); Esc ends it, or add `--skip-intro` to each to follow the steps as written]*

To jump straight to a part: `--start-orbit 82:2:1` (Luna), `82:2` (Earth), `82:4` (Jupiter), `0:2:1` (an ordinary system's moon); `--start-at 1752:1430` (hyperspace just south of Sol, for the entry). The two can't be combined.

Compare with UQM 0.8.0 (PC menus) as you go: names, words, maps, the planet, sprites and their places should match at three times UQM's size. What doesn't is listed in `docs/differences.md` (the planet's starting side, row 28; the view not following the drifting ship during the entry, row 24).

The sections below describe each part, how to look at it on its own, and its tests.

## Getting the content

The engine opens the official UQM 0.8.0 content package (`uqm-0.8.0-content.uqm`) in place, refuses any file that isn't the official one (by its SHA-256), and reads files from it by path or by UQM's resource ids. On first start, it asks for the package.

### Try it in the game

To see the first-run screen again, move the game's copy away first: it's `content/uqm-0.8.0-content.uqm` in Godot's user folder (`~/.local/share/godot/app_userdata/Attack on Crateris/` on Linux).

1. Start the game (`godot --path game`). The content screen shows the notice, tick boxes for the optional 3DO voiceovers and music (below), **Download (11.5 MB)**, **Use a file I already have...** and **Quit**. No "I agree": the license doesn't ask for one.
2. **Download** fetches the package from the UQM project's SourceForge page, with a progress bar, checks it and starts the game. Start again and it goes straight in.
3. Or **Use a file I already have...** and pick a `uqm-0.8.0-content.uqm` you have (from an installed UQM 0.8.0, say). It's checked and copied in; your own file is left alone.
4. A file that isn't the official package is refused with a message saying so, and nothing is kept. If the download fails (no connection, no answer, or nothing arriving for 30 seconds), it says why and you can try again. **Cancel** stops a download or copy part way.
5. In the game, **F1** shows the about screen with the content notice; F1 or Esc closes it.

### The 3DO voiceovers and music (optional)

The UQM project also publishes the 3DO version's voiceovers (`uqm-0.8.0-voice.uqm`, 115.2 MB) and music (`uqm-0.8.0-3domusic.uqm`, 19.0 MB), by Toys for Bob, under the same license as the content. The game downloads and keeps them, unchanged, and since stage 6c item 6 loads them as it starts, as UQM does with its default options (Setup's Sound page turns either off, from the next start: stage 6c item 9): the 3DO music plays in place of the base content's where it has a track (hyperspace, QuasiSpace, the systems, orbit, the starbase's screens, the battle and the credits), and the aliens speak their lines in the talks. The sound has a page of its own, `docs/how-to-try/audio.md`.

1. On the first-run screen, tick **3DO voiceovers** or **3DO music** (unticked to start with) before **Download** (or **Use a file I already have...** for the content): the content comes first, then each ticked add-on, each checked against its pinned SHA-256. If an add-on fails, the next is still tried, and the screen then says what went wrong and offers **Continue** (the game doesn't need it) or **Download** to try again, which fetches only what isn't here yet. **Cancel** stops the whole run; once the content is in, **Continue** is offered too.
2. Later, the about screen (**F1**) lists both under "The 3DO voiceovers and music (optional)": each is "here" or has **Download** and **Use a file I already have...** (a copy from an installed UQM's `content/addons` folder, say). The page scrolls.
3. They're kept beside the content in Godot's user folder (`content/uqm-0.8.0-voice.uqm` and `content/uqm-0.8.0-3domusic.uqm`). The game's log says whether each is here, at start or once the first-run screen has finished.

![The about screen's add-ons: the voiceovers not here yet, the music here](../screenshots/content-about-addons.png)

Checked by `ContentInstallerTests` (each add-on's file name, size, SHA-256 and download address; downloading one beside the content and counting it as here only at its size; refusing a wrong one by its own name, downloaded or copied; the first-run screen's order of downloads, `PackageDownloads`: a failed add-on not stopping the rest, a failed content stopping all, cancelling during the content or an add-on stopping the run). With `CRATERIS_ADDONS` naming a folder that holds the real add-ons, a test checks them against their pinned hashes. The screens were checked by screenshots under a virtual display (`--show-about` opens the about screen at start, for that; since endgame item 9 a new game's intro covers it and closes it at once, so to take them again add `--skip-intro` or a testing start such as `--start-docked`), and the first-run screen's whole run by `--first-run-tick uqm-0.8.0-3domusic.uqm --first-run-use PATH` with an empty user folder: the content copied in, the music downloaded from SourceForge after it, and the game started.

A headless host or guest (servers, tests) needs the package given: `--content PATH` (the file or its folder) or `CRATERIS_CONTENT`. Without one it stops at once and says so. Its exit codes say why it stopped: 3 without the package, 4 when the official package couldn't be read, 5 when the save to load can't be (stage 3a), and 6 when the game's own data folder (`data/`, or `CRATERIS_DATA`) couldn't be read, a broken install (audit finding F74), or the package failed past its opening; with a window those show a screen saying why, with Quit.

### Run the tests

```
dotnet test --filter "ContentPackageTests|ResourceIndexTests|ContentInstallerTests|StringTableTests"   # 25 tests
python3 tools/test_network.py
```

`ContentInstallerTests` downloads from a small web server the test runs itself (with redirects, as SourceForge does), and checks a good download is kept unchanged, a wrong one isn't kept and the old copy stays, failures say why (no answer, an error from the server, a dropped connection, nothing arriving for 30 seconds, a folder that can't be written), a download cancelled before or part way leaves nothing behind, a file the player has is checked before it's copied, and a package in use can be replaced. `TheNoticeIsTheOneInTheDesign` keeps the game's notice the same as the one quoted in `docs/design.md`, so a change to the wording goes in the design first.

The test that reads the real package is skipped without it, and says so. To run it, point the tests at the package (the game's own copy is found by itself):

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test
```

(`CRATERIS_CONTENT` can also name the folder the file is in. If it names a file that doesn't exist, the test fails and says so, rather than being skipped.) What should happen: all tests pass, none skipped. `TheOfficialPackageOpensAndEveryIndexedFileIsInIt` checks the file is the official one and that every one of the 963 entries in its resource index names a file in it.

`StringTableTests` checks UQM's string tables are read exactly as UQM's own loader reads them: odd inputs written for the test, byte for byte, and every one of the 51 string tables in the package (by hash, since the text is content). With the package it also reads a few you'd recognise: "Vega" (the first star string), "Orbit: " (the planet report's first label), "Earth" and "Luna".

The network test needs the package too, the same way; it also checks that a headless host without it stops and says how to give it one.

The package is never added to the repository.

## Names

Stars, planets and moons have their UQM names, made by the same code UQM uses:

- A star is its constellation name, with a Greek letter in front if it has one ("Zeta Serpentis", "Sol").
- Sol's planets and its named moons have their own names (Earth, Luna, Titan), as do the Starbase and the Sa-Matra. Every other planet is "Planet I", "Planet II"… by its place from the sun, and an unnamed moon is its planet's name with "-A", "-B"… after it ("Planet III-B").
- The orbit screen's title is UQM's: a world's own name, or its type ("Opalescent World", "Gas Giant").

### Try it in the game

1. Start as a host in orbit around Luna: `godot --path game -- --host --start-orbit 82:2:1`. Choose Scan: the orbit screen's title is "Luna" (as UQM's, it shows while the scan menu is up). With the debug text on (F3) the status says "orbiting Luna, Sol".
2. Choose Navigate to leave orbit: the inner system view's title is "Earth, Sol (2 moons)" and the status says "the Sol system, near Earth".
3. Fly out of the inner system: the outer view's title is "Sol" with its coordinates.
4. Try an ordinary star: `--start-orbit 0:2:1` is "Opalescent World", "Planet III-B, Zeta Serpentis"; leaving orbit shows "Planet III, Zeta Serpentis (4 moons)".
5. With a guest joined, each player's line in the status shows where they are by name too.

![Leaving orbit at Zeta Serpentis: Planet III and its four moons](../screenshots/content-names-inner.png)

The title is drawn in UQM's own font (below).

### Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test --filter NamesTests   # 4 tests
```

`EveryNameIsTheNameUqmGives` checks the name of every one of the 502 stars and the names and titles of every planet and moon against what UQM's own code gives (by hash, as names are content). Two more check a few you'd recognise in plain words: Sol, Earth, Luna and Titan, and "Planet ..." and "-B" for an ordinary system. `NamesAreMadeOnceAndKept` checks names are made once and kept, since the views ask for them every frame. Without the package they're skipped, and say so.

## The orbit screen's words and fonts

The orbit screen shows UQM's own words in UQM's own fonts, where UQM's PC version puts them:

- the title ("Luna", "Opalescent World") centred at the top while the scan menu is up, in UQM's small title font;
- the planet report in UQM's tiny font, labels in dark blue and values in purple, at UQM's positions: "Orbit: 1.00 a.u.", "Atmo: Vacuum", "Temp: -18° c", "Weather: None", "Tectonics: Class 1" on the left, "Mass:", "Radius:", "Gravity:", "Day:", "Tilt:" on the right;
- the menus as UQM's PC menu box, in its font and colours: "scan, starmap, manifest, game, navigate" and "mineral, energy, biological, autoscan, dispatch, exit menu" (the font has only capitals, so they show in capitals, as in UQM). Entries that come later are marked "(later)" beside the box;
- while a scan is drawn, its name above the scan map in its colour ("MINERAL SCAN"), in UQM's small title font, gone when it's done.

Our own text stays in the engine's font: the status on the left, the world and star above the screen, messages and key hints.

![The orbit menu at Planet III-B, Zeta Serpentis](../screenshots/content-orbit-menu.png)

![An auto scan being drawn on Luna, with the report](../screenshots/content-scan-words.png)

### Try it in the game

1. `godot --path game -- --host --start-orbit 82:2:1`: the menu box shows "SCAN, STARMAP, MANIFEST, GAME, NAVIGATE", with "(later)" beside Starmap and Game *[since stage 6a item 3 Game opens the game menu, and since stage 6b item 7 Starmap opens the star map]*.
2. Choose Scan: the report appears around the planet, and the menu shows the scan entries. Choose an entry that comes later (Dispatch): the message under the box says so.
3. Choose Autoscan: each scan's name shows above the map while it's drawn.
4. Compare with UQM 0.8.0 (PC menus): the words, colours, letter shapes and spacing should match; the screen is three times UQM's size.

### Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test --filter "FontTests|OrbitScreenTextTests"   # 11 tests
```

`EveryFontLoadsAsUqmLoadsIt` checks all 29 fonts of the package (32 font resources; some share a font), every one of their 2,503 characters (size, position and every pixel), against what UQM's own font loader makes of them. `TextIsLaidOutAsUqmLaysItOut` checks 1,341 texts laid out in the three fonts the orbit screen uses, against UQM's own layout code: texts of our own that test each odd case (alignment, missing characters, bad UTF-8, UQM's limit of 100 characters) and every menu entry, report label and world type in the game strings. Both use hashes, since fonts are content. `ImagesOfOurOwnLoadAsUqmLoadsThem` and `EveryKindOfImageInThePackageLoadsAsUqmLoadsIt` check the image reader against UQM's own PNG loader: images made for every case it handles (transparency, palettes, interlacing, 16-bit images) and up to 40 of each kind of image in the package. `NumbersAreWrittenAsUqmWritesThemInAnyLocale` checks the report reads "-18° c" even on a computer set to Swedish. `OrbitScreenTextTests` checks the menu numbering against UQM's `menustat.h`, the menu words, and the report and menu box at UQM's positions.

## Planet surfaces

Every world you can orbit shows its own surface map below the planet, as UQM makes it: the same terrain, craters, gas giant bands and storms, in the same colours. Earth shows its own map. Worlds under a shield (Earth in a new game) show the map with the shield's red added, as UQM does. Scans tint the map as UQM does, by adding the scan's colour to it.

The planet above the map turns, as below.

![Earth under its shield: red, with the shield's halo, over its own map](../screenshots/content-surface-earth.png)

### Try it in the game

1. `godot --path game -- --host --start-orbit 82:2:1` (Luna): a grey cratered map below the planet. Choose Scan, then Autoscan: each scan tints the map from the top down as it's drawn.
2. `--start-orbit 82:3` (Mars): rust red, with a great dark scar across it. `--start-orbit 82:4` (Jupiter): bands and storms.
3. `--start-orbit 82:2` (Earth): Earth's own map, all reddish because of the shield around it.
4. Any world: compare with UQM 0.8.0 orbiting the same world. The maps should be identical, pixel for pixel, at three times UQM's size.

### Run the tests

```
dotnet test --filter SurfaceMapTests   # 2 tests, a few seconds; no content needed
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test --filter PlanetSurfacesTests   # 5 tests, about 10 seconds
```

`EveryWorldsHeightMapIsTheOneUqmMakes` makes the height map of every one of the 3,799 worlds that can be orbited (all but Earth) and checks each against what UQM's own generator makes of it. That needs no content: the terrain is made by code alone. `AFewWholeMapsMatchPointForPoint` compares three whole maps point by point, so a difference shows where it is. `EveryWorldsColouredMapIsTheOneUqmDraws` checks every world's coloured map against UQM's own drawing code with the package's colour tables (by hash). `EveryBinaryTableIsReadAsUqmReadsIt` checks all 149 of the package's binary tables against UQM's reader. The rest check Earth's own map, the shield's red, and UQM's additive blending sums.

## The rotating planet

In orbit, the world turns above its map as in UQM: its own surface wrapped round a sphere, tilted by its axial tilt, lit from the side its sun is on (a moon by its planet's sun), with its relief shading the light. It turns one map column at a time, a full turn every 12 seconds, east or west depending on its tilt. It turns by the shared game clock, so players orbiting the same world see the same side of it at the same moment (`docs/differences.md` row 28). The surface and sphere are made off the main thread as orbit starts, so entering orbit doesn't stall a frame; for that moment the placeholder circle shows. A shielded world (Earth in a new game) is drawn reddened inside UQM's red halo.

UQM's own planet drawing is used throughout, with UQM's default (PC) shield, which glows steadily; the 3DO option's pulsing shield isn't ported. As the ship enters orbit the planet comes in from a corner of the screen, growing to its place in a little over a second, as UQM's does *[since 2026-12-23]*; a game loaded in orbit has it there at once.

![Jupiter turning above its map](../screenshots/content-planet-jupiter.png)

### Try it in the game

1. `godot --path game -- --host --start-orbit 82:4` (Jupiter): its bands and great storm turn across the sphere.
2. `--start-orbit 82:2` (Earth): red under its shield, with the halo round it.
3. `--start-orbit 82:2:1` (Luna), then a planet of another system: worlds lit from different sides, depending on where their sun is.
4. Compare with UQM 0.8.0 orbiting the same world: the planet should look the same, at three times UQM's size. (Which side faces you first differs: UQM starts each visit at the same face, Crateris turns by the shared clock.)
5. With a guest (`--join`), orbit the same world from both: both planets show the same side, turning together. *[since endgame item 9 a guest's first join plays the intro on its screen first, its escort joining when it ends (Esc ends it); add `--skip-intro` to the guest to follow the steps as written]*

### Run the tests

```
dotnet test --filter EveryWorldsLightMapIsTheOneUqmMakes   # no content needed
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test --filter PlanetSphereTests   # 4 tests
```

`EveryWorldsLightMapIsTheOneUqmMakes` checks the light map (the relief shading) of all 3,799 generated worlds against UQM's own code. `TheRotatingPlanetIsDrawnAsUqmDrawsIt` checks UQM's own drawing of the planet, for Earth (from its own images) and the first world of each planet type with and without a shield (62 worlds), built by the same code the orbit screen uses, at six points of its turn, pixel for pixel (by hash), and the shield's halo. `ItTurnsAsUqmTurnsIt` checks the direction, the steps and the place on screen; `ItTurnsOnTheSharedClockAtUqmsRate` that the step follows the world time at UQM's 12 seconds a turn.

## Sprites in the views

The placeholders are gone from the system views and hyperspace: everything is drawn from UQM's own sprites, in UQM's colours, three times UQM's size.

- **Hyperspace** has UQM's dark red background, with the stars near you drawn from their sprites by size and colour, and the flagships (yours and other players') turning through their 16 facings. Things are where UQM puts them: your ship sits a little right of and below the screen's middle, as in UQM.
- **A system's outer view** has the system's own background stars, the sun by its size and colour (bigger as you zoom in), and each planet by its image size and colour family, lit from the side its sun is on. They're drawn in UQM's order, so where images overlap, the same one is in front.
- **A planet's inner view** has the planet in the middle and its moons; a shielded planet (Earth in a new game) shows as its red shield, and the starbase and the Sa-Matra are their own images.

Players' names are still written beside their ships (the engine's own), and players in orbit still have their markers beside the world. Another player's ship shows in hyperspace when it's near enough to be on your screen. Thrusting no longer shows a flame: UQM shows thrust only in battle (its ion trails), not in hyperspace or systems. All the sprites are made once as the content is opened (well under a second), so no view stalls the first time it draws something.

![Hyperspace near Sol: the flagship, and a white giant to the south-east](../screenshots/content-sprites-hyperspace.png)

![Sol at the closest zoom: the sun and the inner planets, with the flagship at Earth](../screenshots/content-sprites-outer.png)

![Leaving Earth's orbit: Earth under its shield, Luna and the starbase](../screenshots/content-sprites-inner.png)

### Try it in the game

1. `godot --path game -- --host --start-at 1752:1450`: a new game starts in hyperspace at Sol *[without `--start-at`, since 2026-12-23, inside the Sol system]*. Turn and thrust: the stars come into view as their sprites, and the ship turns through its facings. *[since endgame item 9 a new game opens with the intro on the host's screen, the game waiting until it ends (Esc ends it); add `--skip-intro` to the host to start as written]*
2. Fly into Sol (or start with `--start-orbit 82:2` and choose Navigate): the inner view shows Earth's shield, Luna and the starbase. Fly out to the outer view and zoom in and out by flying towards and away from the sun: the sun and planets change size as UQM's do.
3. Visit a few systems: each has its own background stars, always the same for that system.
4. Compare with UQM 0.8.0: the images, colours and places should match, at three times UQM's size.

### Run the tests

```
dotnet test --filter "SystemSpritesTests|HyperScreenTests"   # 5 tests; no content needed
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test --filter SpritesTests   # 2 tests
```

`EverySystemViewIsStampedAsUqmStampsIt` checks every view of all 502 systems (the outer view at its four zooms and every planet's inner view) against UQM's own `DrawSystem`, stamp by stamp: which image, which frame, where, in which colours and in which order. `EveryStarBackgroundIsUqms` checks every system's background stars against UQM's own `CreateStarBackGround`. `ShieldsStarbasesAndColoursAreUqms` checks Sol by name: Earth's shield, the starbase, the sun's frames. `ColourMapsAreSetAsSetColorMapSetsThem` checks UQM's colour map rules; `TheSpaceSpritesAreDrawnWithUqmsColourMaps` draws every frame of the package's system and hyperspace sheets in every colour they're used in. `HyperScreenTests` checks where the hyperspace screen puts the ship, other ships and stars.

## Contact by shape and entering a star

Whether your ship touches a star, a planet or a moon is decided as UQM decides it: the sprites' real shapes from the content, pixel against pixel, with UQM's own intersection code. A new contact needs the ship's sprite to cover the world's or star's centre; a contact ends once the ship has cleared the whole image. In a system this is UQM's exactly, checked frame by frame against UQM's own flights.

Flying into a star plays UQM's entry: the ship turns to face up, shrinks into the star while drifting onto it, and only then does the system appear (under a second and a half). Other players see your entry where you were, and you see theirs. The ship can't be steered while it plays: no keys are sent, the host ignores them anyway, and its system doesn't start until the entry is over, as in UQM. The status says "entering" the star meanwhile. A friend who joins while you enter a star rides in with your flagship and undocks once you've both arrived. `--start-at` can't be combined with `--start-orbit`, and on a loaded game it only works if the host's ship is in hyperspace (a notice says so otherwise).

![Entering Sol: the flagship shrinking into the star](../screenshots/content-star-entry.png)

### Try it in the game

1. `godot --path game -- --host --start-at 1752:1430`: you start in hyperspace just south of Sol. Thrust north: when the ship's nose reaches the star's centre, it shrinks into Sol, then the Sol system appears.
2. Turn a little first and fly past: a ship that only grazes the star's edge flies on, as in UQM.
3. In Sol, fly at a planet: the inner system opens when your ship covers the planet's centre, a little earlier than before with the bigger real ship.
4. With a guest, watch each other enter a star.

### Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm dotnet test --filter "ContactTests|IpFlightTests|StarEntryTests|SystemTransitionTests"
```

`EveryMaskIsTheOneUqmTests` checks the masks of all 300 frames UQM tests for contact against UQM's own image loader and colour keys. `FramesTouchWhenUqmSaysTheyDo` replays 4,000 intersections (still and moving, in systems and hyperspace) against UQM's own `DrawablesIntersect`: whether, when and where. `FlightMatchesUqmFrameByFrame` replays eight interplanetary flights recorded from UQM's own code with the same shapes. `StarEntryTests` checks the entry's frames and drift. The tests that fly in a system or into a star need the content and are skipped without it.
