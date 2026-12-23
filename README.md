# Attack on Crateris

A free engine for drop-in co-op play of The Ur-Quan Masters content, for up to 4 players. Built in Godot 4 with C#.

Attack on Crateris is not The Ur-Quan Masters and is not made or endorsed by Toys for Bob, Paul Reiche III, Fred Ford or The Ur-Quan Masters project. It is compatible with The Ur-Quan Masters 0.8.0 content, which the game downloads separately on first run.

**Status:** in development, not yet playtested. The whole story is built: up to 4 players fly hyperspace, star systems and QuasiSpace together, joining and leaving at will; they land on worlds to mine and catch creatures, play UQM's opening at Earth and the allied starbase, meet and talk to every race, fight UQM's battles together with every race's ship, live through UQM's calendar of events and devices, and reach the Sa-Matra, the last battle, the ending and the credits, all as UQM 0.8.0 does it unless co-op needs otherwise (`docs/differences.md`). On first start the game fetches UQM 0.8.0's official content once. Stage 6a brings UQM's menus: the title and main menu, hosting and joining from it, Setup, the game menu with 50 named save slots and their summaries, loading a game with friends connected, and renaming the captain and ship. Stage 6b brings UQM's star map, with each player's spheres of influence and the other players on it, the autopilot it sets, the title, message and status boxes, and the hyperspace radar. Stage 6c brings the music, the sound effects and the voices. Stage 6d brings Super Melee, UQM's ship-against-ship battles: against the computer, two players at one keyboard, or up to four with friends, who join it as they join a game. Still to come: a pass on the look. See `docs/how-to-try/` to try each stage and `docs/design.md` for the plan.

## License

The engine is free software under the GNU General Public License, version 2 or (at your option) any later version; see `COPYING`. Parts of it are ported from The Ur-Quan Masters source code (also GPL). Its MOD music player is ported from the libmikmod that UQM bundles (GNU LGPL, version 2 or later, used under the GPL as the LGPL allows). The Ur-Quan Masters content is licensed separately under CC BY-NC-SA 2.5 and is not included. The project is non-commercial.

## AI-written code

The code in this repository is written by an AI coding assistant (Claude). The project owner designs, reviews and playtests. Every change comes with automated tests and a short "how to try it" note.

## Contributing

Contributions are welcome but optional: forks are fine, and you don't have to send changes back.

## Building

Needs the .NET 8 SDK and the Godot 4.7.2 .NET build. On Linux, `tools/setup-toolchain.sh` installs both (run with sudo).

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
dotnet test                                    # core tests
python3 tools/test_network.py                  # host and guests, end to end
python3 -m unittest discover -s tools/extract  # data checks
godot --path game                              # play: the title, then the main menu
```

The game needs the UQM 0.8.0 content, which it downloads on first start (with your click). Then it shows UQM's title and main menu: New Game hosts a new game (the host screen shows the address and port friends join with) or joins a friend's (type their address, port and your name), Load Game loads a saved one, Super Melee opens UQM's (against the computer, a second player at the same keyboard, or friends, who join it from New Game's Join: `docs/how-to-try/super-melee.md`), Setup sets the window, the sound (the volumes, speech, the 3DO music), the flight and battle keys, a second player's keys and name for Super Melee, your name and the network port (kept in `settings.json` in Godot's user folder), and every game ends back at the menu. In a game, Esc opens the flight menu, whose Starmap opens the star map (Enter sets the autopilot, Esc closes it: `docs/how-to-try/star-map.md`) and whose Game menu saves to a named slot and loads (the host's), quits ("Really Quit?", also F10) and, under Settings, turns the sound and the music off and on and renames your captain and ship; `docs/how-to-try/audio.md` has the sound, and the optional 3DO voices and music; F11 toggles fullscreen. `godot --path game -- --host` hosts at once (the newest autosave) and `godot --path game -- --join ADDRESS` joins a friend's game, skipping the menu (`docs/how-to-try/menus.md`). `python3 tools/test_network.py` uses that copy, or the package named by `CRATERIS_CONTENT`.

## Documents

- `docs/design.md`: design and decisions
- `docs/differences.md`: every deliberate difference from UQM 0.8.0
- `docs/porting-inventory.md`: what is ported from UQM, system by system
- `docs/uqm-data.md`: the UQM data the engine uses and how it is extracted
- `docs/research-lobbies.md`: how other open-source games handle lobbies
- `docs/how-to-try/`: how to try each stage
- `docs/plans/`: plans for upcoming stages
