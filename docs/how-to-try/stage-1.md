# How to try it: stage 1, flying in hyperspace together

Stage 1 is players flying around hyperspace together, joining and leaving at will. There's no UQM content yet (the first-run download comes later), so the view is a placeholder: stars are dots, ships are triangles with names.

![A guest's view: the host's flagship (gold) and the guest's escort (cyan) just after undocking](../screenshots/stage1-guest.png)

## Set up (once)

On Linux, install the .NET 8 SDK and Godot 4.7.2 .NET:

```
sudo tools/setup-toolchain.sh
```

It puts `dotnet` and `godot` in `/usr/local/bin`. If you already have them, any .NET 8+ SDK and the Godot **4.7.2 .NET** build work.

Then build:

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
```

## Run the tests

```
dotnet test                                    # 26 core tests at stage 1; later stages add more (see their pages)
python3 tools/test_network.py                  # real host and guests, about 20 s
python3 -m unittest discover -s tools/extract  # data checks
```

What should happen: `dotnet test` reports 26 passed at stage 1, and more after later stages (each stage's page gives its count), all passing. The network test prints a list of `ok` lines ending in "all network checks passed".

## Play it

**Since the content stage** the game needs the UQM 0.8.0 content to host or join: the first start shows the content screen (Download, or use a file you already have), once. The network test needs it too: start the game once with a window, or set `CRATERIS_CONTENT` to the package (`docs/how-to-try/content-stage.md`).

**Solo (you are the host):** open the project in the Godot editor (`godot --path game`) and press Play, or run `godot --path game`. *[since stage 6a item 5 this shows UQM's title and main menu: choose New Game, then Host, to start a new game; Load Game carries on a saved one; every game ends back at the menu (`docs/how-to-try/menus.md`). `godot --path game -- --host` starts at once, as written here.]* Fly with the arrow keys: left and right turn, up thrusts. *[since endgame item 9 a new game opens with the intro on your screen, the game waiting until it ends (Esc ends it); add `--skip-intro` to start as written (`godot --path game -- --skip-intro`; since stage 6a item 5 that shows the main menu: `godot --path game -- --host --skip-intro`)]*

What should happen:

- Your ship (cyan triangle) starts at Sol, 175.2 : 145.0, with 10.00 fuel of 60. *[since 2026-12-23 a new game starts inside the Sol system, as UQM's: fly down off the outer view's edge to come out here, or add `--start-at 1752:1450` to start in hyperspace as written]*
- Thrusting moves you across the stars and burns fuel: about 0.1 per map unit, as in UQM.
- Letting go of thrust slows you to a stop, as UQM's flagship does in hyperspace.
- The date at the top advances one day every 45 seconds (5 seconds when this stage was built; raised by the owner on 2026-11-29). That's a placeholder rate; the real one is still to be set.
- Turning and top speed feel like UQM's starting flagship. They come from the same code, checked frame by frame.

**With a friend:** the host runs `godot --path game -- --host`, and the friend runs `godot --path game -- --join HOST_ADDRESS`. The port is 24642 (UDP). The host's game asks the router to open it (UPnP) and shows the address to share in the top-left. If that fails, forward UDP 24642 on the host's router, or use Tailscale or ZeroTier and join with the host's private address. *[since stage 6a item 6 the same can be done from the main menu: the host chooses New Game, then Host, and the host screen shows the port and the addresses to share; the friend chooses New Game, then Join, and types the host's address (`docs/how-to-try/menus.md`); `--host` and `--join` still skip the menu. Since stage 6a item 7 the port is Setup's (24642 by default)]* *[since endgame item 9 the intro plays first, on the host's screen at a new game (the game waiting) and on the guest's at its first join (its escort joining when it ends); Esc ends it, or add `--skip-intro` to each to follow the steps as written]*

To try it on one machine, open two terminals:

```
godot --path game -- --host --name Host
godot --path game -- --join 127.0.0.1 --name Guest --id guest-1
```

What should happen:

1. The guest's window says "Joined. Your escort is undocking from the flagship." and shows "Undocking from Host's flagship..." for 2 seconds. Their escort (cyan) appears at the host's flagship (gold).
2. Each player flies their own ship and sees the other move.
3. Close the guest's window. The guest's ship disappears from the host's view.
4. Start the guest again with the same `--id`. It says "Welcome back", with no undocking, and the ship is where it was left, stopped.
5. Close the host's window *[or quit the game: F10, Left, Enter; since stage 6a item 5 that goes back to the main menu, and the guest's to its own]*. The game is saved to Godot's user folder (`~/.local/share/godot/app_userdata/Attack on Crateris/` on Linux), as the game's autosave in its `saves` folder (`saves/auto-ID.json`, one a game, the newest three games kept: since stage 6a item 1). Starting the host again continues the newest saved game, and the guest can rejoin.
6. A fifth player trying to join is told "The game is full (4 players)."

Without `--id`, each machine makes up its own player id once and keeps it in the same user folder *[since stage 6a item 7 in `settings.json`, where Setup's Player page shows it]*, so rejoining just works.

## Known limits of stage 1

- **No UQM content:** no star names, ship art or sound.
- **Hyperspace only:** no solar systems, QuasiSpace, encounters or autopilot. The flagship starts in hyperspace at Sol, rather than inside the Sol system as in UQM *[since 2026-12-23 inside it]*.
- **Placeholder escort:** a guest's escort has the flagship's starting drives, one fuel tank and 10 fuel (its kit, a host setting; since stage 3a it buys more at the starbase, `docs/how-to-try/escort-upgrades.md`).
- **Placeholder undocking scene:** a 2-second message.
- **No pause or chat yet.**

## Bugs

Send the error text, a screenshot and what you expected. The host's and guest's terminals print what they did. Add `--report FILE` to get it as JSON.
