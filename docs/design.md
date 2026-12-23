# Attack on Crateris: Co-op Engine Design & Handover

Oct 31, 2026 · @My Dark Lord

> This file is the source of truth. The earlier artifact copy (https://claude.ai/artifact/NjSyab2rXK5BqKwWEKwayh) is no longer kept up to date.

## Overview

**Attack on Crateris** (short name **Crateris**) is a free, GPLv2-or-later engine for drop-in co-op play of up to 4 players, built in Godot with C#. It plays The Ur-Quan Masters content, which players download separately.

- **Rewrite, not fork.** UQM is single-player throughout: one global game state, one current activity, 2-sided battles. Its netplay covers only Super Melee. Crateris's server must run a separate activity per player, so the core is new code.
- **Port freely.** Because Crateris is GPL, it can port UQM's data and logic directly, including ship stats, the star map, planet generators, events and conversation logic. The earlier two-agent clean-room process is dropped.
- **Solo to co-op and back.** A game starts single-player. Friends drop in and out at any time, and the host's save keeps their progress.

## Licensing

The engine is GPL version 2 or later, the same terms as UQM's code; the content stays CC BY-NC-SA 2.5, and the project must stay non-commercial. Matching UQM lets code flow both ways: Crateris can port UQM code, and UQM and its forks can take Crateris fixes. Users may still choose GPLv3, and builds that include libraries needing GPLv3 (such as Apache-2.0 ones) are released under v3. Godot is MIT, which is compatible.

| Part | License or owner | Rule for Crateris |
| --- | --- | --- |
| Crateris engine | GPLv2 or later | Offer source with every binary. Forks are allowed; pull requests are optional. |
| UQM source code | GPLv2 or later | May be read, ported and translated. Keep copyright notices on ported code. |
| UQM content: voiceovers, dialogue, graphics, sounds, music | CC BY-NC-SA 2.5 | Separate download. Credit, non-commercial, share-alike. |
| UQM documentation | CC BY 2.0 | Usable with credit. |
| "Star Control" trademark | Stardock | Never in names or marketing. |
| Star Control I and II universe, characters, story | Paul Reiche III and Fred Ford | Respect the content license; credit them. |
| "The Ur-Quan Masters" name | Licensed by Reiche and Ford to the fan project | Not the engine's name; "compatible with" is fine. |

### What lives where in UQM 0.8.0

Most gameplay data is in the GPL source, not the content package. Checked in the 0.8.0 source on 2026-10-31. Paths are relative to `sc2/` in the official repository (branch `v0.8.0`); see `docs/porting-inventory.md`.

| Data | Location | Notes |
| --- | --- | --- |
| Ship stats (crew, energy, thrust, mass, weapon cost) | `src/uqm/ships/<race>/<race>.c` | One file per ship, as `#define`s |
| Star map (502 hyperspace stars, plus 16 QuasiSpace entries) | `src/uqm/plandata.c` | `starmap_array` table |
| Special planets and systems | `src/uqm/planets/generate/gen*.c` | One generator per special system |
| Minerals, lifeforms, lander | `src/uqm/planets/` | `elemdata.h`, `lander.c` (`CreatureData`) |
| Story events and deadlines | `src/uqm/gameev.c` | Arilou arrival, Kohr-Ah victory and others |
| Fleet strengths and encounters | `src/uqm/grpinfo.c`, `encount.c` | |
| Conversation logic (branches, conditions, effects) | `src/uqm/comm/<race>/*.c` | The lines are content; the tree is code |
| Prices | e.g. `comm/melnorm/melnorm.c` | |
| Ship text, art, sounds, dialogue lines | Content package, by resource id | e.g. `ship.spathi.text`, `comm.spathi.dialogue` |

Reiche and Ford re-released the game as Free Stars: The Ur-Quan Masters in February 2024 and are developing a commercial sequel, Free Stars: Children of Infinity. Any commercial angle would conflict with them and with the content license.

Not legal advice. Consult a lawyer before public release.

## Co-op design decisions

Every rule below is decided. Values still to set are listed under Open items and should be built as settings.

| Topic | Decision | Implication |
| --- | --- | --- |
| Saving | Host keeps the save | Guests' ships live in the host's save. Only the host saves and loads (since stage 6a): UQM's 50 named slots with their summaries, plus each game's own autosave (every 60 s and on quitting, the newest three games kept); a load in a running game carries the connected guests over into it |
| Drop-in / drop-out | Players join and leave at any time; a game can go solo → co-op → solo | No lobby-only start; joining is a normal in-game event |
| Joining | The first time a player joins a host's game, their new escort starts where the host is. Only the joining player sees a short scene of their ship undocking from the host's flagship; the host and other players aren't interrupted | Needs a basic escort loadout and an undocking scene (new; UQM has none). If the host isn't flying (battle, talk, orbit, planet, starbase), the escort appears at the host's position in the surrounding hyperspace or solar system. Rejoining players return where they left |
| Leaving | Ship, crew and cargo wait in the host's save until that player rejoins | Players need a stable identity per host save |
| Disconnect | Ship vanishes; returns on rejoin | Release any dialogue lock; a dead player's wreck stays |
| Disconnect mid-battle | Counts as a retreat, with the usual fuel cost | Never a loss, as in UQM. Also applies where UQM forbids retreat, because a disconnected ship has to leave |
| Game clock | One shared clock | Story deadlines and fleet movement are shared threats |
| Clock rate | Constant: one fixed rate (seconds per game day, a host setting, 45 s for now) whatever players are doing. Only story pauses and the host's pause stop it. The hyperspace encounters roll on their own beat of real time (a roll every 5 s, a host setting), not on the days | Simple and the same for solo and co-op; more players don't make deadlines come sooner. Differs from UQM, whose rate depends on the activity (see `docs/differences.md`) |
| Story conversations and events | Story conversations and time skips pause the game for everyone and show it to all players; the clock's events run on time and are told to every player (next row), but their last, the Kohr-Ah's having destroyed every race, which shows the Black Ur-Quan's last talk to everyone as a story pause and ends the game. The finale's two talks, the Yehat rebels' cavalry and the Talking Pet's pep talk, are story pauses for everyone too, taking no lock, with the host's encounter screen with the Sa-Matra between them outside any pause, the world running (the endgame plan's question 3, the owner, 2026-11-29) | Replaces the old "crucial events interrupt all" rule. One exception: the Talking Pet's days (5, not UQM's 15) are the hypnotised ship's own journey, its player's screen black with a captain's log while everyone else plays on (the owner, 2026-11-29). `docs/differences.md` rows 2 and 69 |
| Story events with several players | The clock's events run on their day whoever is where: an event UQM holds while "the player" is in a race's system waits while any player is there; one that changes a race being talked to runs anyway, the meeting going on as it began; every event that changes a race is told to every player (the stage 3c plan's questions 1 and 2, the owner, 2026-11-27) | `docs/differences.md` row 88 |
| The endgame | The Talking Pet compels the Sa-Matra's guards only with the host's bomb ship in the system; anyone may touch the Sa-Matra, what a touch brings fixed at the touch: the endless fleet for everyone before the compulsion and for any ship but the bomb ship after it, the six remnants for the bomb ship after it (so only the host can start the finale). The last battle is joined by its marker as any battle, only the bomb ship goes through the gate. The genocide (only it) is held through the finale, from the six's destruction to the last battle's end; a save made in the finale loads into its step (the cavalry's talk or the last battle's encounter screen). The victory is everyone's: the world stops, each client plays UQM's ending slides, credits and out-takes on its own clock, nothing is saved after it, and the game ends. UQM's intro plays at a new game on the host's screen, the game waiting, and on a player's first join on theirs alone (the endgame plan's questions 1 to 7, the owner, 2026-11-29) | `docs/differences.md` rows 95 to 100 (and 2, 14, 51, 69, 88); built in the endgame (`docs/plans/endgame.md`) |
| Who replies in story talks | Whoever started it; others watch | Anyone can make any choice; it affects everyone |
| Dialogue lock | One player per alien race in conversation at a time | Applies to ordinary conversations |
| Pausing | Only the host can pause | Pause freezes combat for everyone |
| Menus | Each player's menus are their own (since stage 6a): the main menu, Setup, the game menu, its save/load screen and Settings. One player's menu doesn't stop the world; a host alone in the game is held while its game menu, "Really Quit?" or the host screen is up | Every run started without options (`--host`, `--join`, `--load` and the like skip it) starts at UQM's title and main menu, and every game ends back there, each client at its own end (a guest's credits or game over play on after the host has gone) |
| Quitting | "Really Quit?" (the game menu's Quit, or F10) for anyone: a guest's quit is a disconnect, its ship waiting in the host's save; the host's saves the autosave and lets everyone go | Both go back to the main menu |
| Settings | Each client's own, in `user://settings.json` (the window, the flight and battle keys, the name and player id, the port and UPnP, the sound's options, Super Melee's last setup, and a second player's name and keys for it), and their melee teams, UQM's `.mle` files in a `teams` folder | Nothing is sent but the name and id at join; the host's game rules stay in the save |
| Super Melee | A hosted game of its own, joined as a story game is, up to 4 players (since stage 6d): each takes a side, shares one, taking turns ship by ship, or watches. One ship a side in UQM's arena, everyone seeing its one camera. Each side's players edit its team, the host a computer's; Battle! waits for everyone on the sides. Only the host pauses; "Really Quit?" by the host or anyone on a side ends the battle for all; a guest who watches leaves by it. A player gone, their side is their next teammate's, else the computer's at Good; the host gone, the melee ends | No story and no save. Each player keeps their own teams and last setup. The rules are `docs/plans/stage-6.md`'s 20 to 27; `docs/differences.md` rows 137 to 142 |
| Two at one keyboard | In Super Melee only: with both sides played at one computer the second player has the top one, with keys of their own (W, S, A, D, V and B at first) | They count as one of the 4 players, with one cursor and one Battle! for both on the setup screen |
| Ships | Host flies the flagship; others captain escorts | Escorts need their own landers, fuel and cargo |
| Escort abilities | Full: land, mine, talk to aliens | Escorts are effectively small flagships |
| Escort upgrades | Smaller module list at the starbase: the flagship's but the high-efficiency fuel system and the bomb's parts, with crew pods, fuel tanks, thrusters and turning jets each capped below the flagship by a host setting | Flagship keeps its unique upgrades. Built (`docs/plans/escort-upgrades.md`); the caps are placeholders (thrusters 8, turning jets 6, fuel tanks 4, crew pods 2). A new escort's kit sells back as the flagship's starting modules do, so joining under new player ids and selling the kits is money without end (about 6,000 resource units an id); accepted (the owner, 2026-11-17: how a player plays is up to them) |
| Host's fleet | Stays as in the original: the allied races' ships UQM calls escorts, the host's only, built, crewed and scrapped by the host at the shipyard | The host flies them as UQM's player does: in a battle the host chooses which ship to send, a fleet ship or the flagship, and the next when it dies or retreats, the flagship the last choice (stage 4b, decision 1). Guests fly their own ships |
| Key story items | Held by ships (since stage 3c item 5; the owner, 2026-11-27): the portal spawner everyone's once anyone has it, every other device one ship's, used by its holder, read by its talks and handed over close by; a leaver's devices left in a container where their ship was. The Utwig bomb is set off only aboard the host's ship, the game over for everyone, and only the host's flagship becomes the bomb ship (the host answering the Chmmr) | Plot checks look at the answering ship; the story's records of found, sold or given are shared (`docs/differences.md` rows 10 and 87) |
| Finding each other | Arrows at the screen's edge point to the other players, wrecks and leavers' containers off the screen, in hyperspace, QuasiSpace and systems (the owner, 2026-11-27); since stage 6b they're on the star map with the battle markers too, Tab choosing one and Enter setting the autopilot to its place then, and on the radar; the arrows stay | New; UQM has one ship (`docs/differences.md` rows 90, 118, 119) |
| Star map | Each player's own, from the hyperspace, system and orbit menus' Starmap, drawn as UQM's (since stage 6b). The world doesn't pause for it: the ship takes no keys, the map follows it as it flies and closes as it leaves where it was opened; under the host's or a story pause the map waits. Other players' autopilot lines aren't shown | Each client runs its own map at 60 frames a second, with UQM's `menu.key` keys; only what changes the world goes to the host (`docs/differences.md` rows 114, 116, 118) |
| Autopilot | The ship's own, run by the host: set from the map (a player's place as it is when chosen), checked by the host, flying while the map is open, cleared where UQM clears it (and as the ship is destroyed), saved with the ship. From orbit it leaves orbit as the map closes, refused with a lander down; a new point unlocks the heading at once | The map's messages are one reliable stream, held through a pause; the snapshot carries every ship's autopilot (`docs/differences.md` row 112) |
| Spheres of influence | Each player's known spheres are their own, updated when their map opens outside QuasiSpace, as UQM's; which races are tracked is shared story: a tracking call starts the race in every player's copy, absent players' too, and a later player gets every tracked race | Kept by the host in the story state by player, saved with the player, sent only to them; the walk to the actual spheres is the client's, a redraw a frame (`docs/differences.md` row 115) |
| Radar | Each player's own, in UQM's box while their flight menu is closed, in hyperspace and QuasiSpace, with the encounters they're sent and the other players, wrecks, containers and battles as blips in the edge markers' colours | Drawn by each client from its snapshot (`docs/differences.md` row 119) |
| Resource units | Separate wallets, transfers allowed | |
| Cargo trading | Players can trade cargo (minerals and bio data) when both are in the same solar system | Not across hyperspace or between systems. The receiver's free storage limits the minerals (less what their lander that is out may still bring up); bio data has no limit, as in UQM |
| Melnorme credits | Separate per player, like resource units; transferable at any time, including during conversations | A player trading with the Melnorme can be topped up by others mid-talk |
| Fuel between players | A player can give fuel from their own tanks to a player close by: within a screen of each other in hyperspace, or in the same system (the owner, 2026-11-22) | New; UQM has one ship. Players can rescue each other (`docs/differences.md` row 79) |
| The Melnorme's rescue | A stranded player with nothing to trade is rescued even while another player trades with the Melnorme: a rescue-only talk takes no lock; the rescue's fields are each player's own (the owner, 2026-11-22) | Nobody waits on another's trading to be rescued (`docs/differences.md` row 80) |
| Splitting rewards | Only battle salvage is split, between the players in the battle when it's won (online: a disconnect leaves the battle). Gifts in talks, such as the starbase's 2,500 resource units, go to whoever answers | The owner's rules (2026-11-12); players can give units to each other |
| Talks | A talk is the ship of whoever answers it: their names, hold, crew and fuel. If the replies pass to another player, the talk goes on with that player's ship | The group as a whole starts the story; the owner's rule (2026-11-12) |
| Battle salvage | Fungible rewards split equally between the players in the battle when it's won. In UQM salvage is only resource units, paid per enemy ship destroyed | Retreated and disconnected players get none, as in UQM, where fleeing earns nothing |
| Targeting | Enemy ships, weapons and specials target the nearest opponent | Matches UQM's `TrackShip`, so most ship code ports unchanged |
| Planet landing | Players on the same planet share one landing screen, each with their own lander | Each mineral, bio or energy node can be taken once |
| Chat | Text chat between players, in every activity | New; UQM has none |
| Notices | A player is told when another player's doing changes their game, e.g. a race's ships holding off because another player is meeting them, and how that meeting ended (the owner, 2026-11-17) | New; UQM has one player. From stage 3b-1 on (`docs/plans/stage-3b.md`, decision 11), each stage adding its events |
| Alien ships' standing | A system's ships of a race stand down toward every player when one player meets them, and turn on everyone after anyone's battle with them there (the owner, 2026-11-17) | Shared, not per player; lasts until every player has left the system (stage 3b, decision 8) |
| Battles | A battle shows as a marker at its location in the solar system or in hyperspace, visible to the other players there. A player joins by flying into the marker, the same way an alien ship that reaches you starts an encounter. All players in the battle fight at once | "Nearby" means reaching the battle in flight; no fixed radius. Bigger arenas |
| Enemy side | One enemy ship at a time, as in the original | Players gang up on it |
| Enemy scaling | None; groups have it easier | Solo players keep original difficulty |
| Battle camera | Own camera per player, plus an arena minimap | Clients render only near their ship |
| Player death | Lose crew; ship becomes a wreck at the death location | Wreck persists for revival |
| Revival | A rescuer flies to the wreck and transfers crew, keeping at least 1 | The rescuer can give all but 1 crew; no higher minimum |
| Flagship destroyed | Game over for the whole group | Flagship can revive escorts, so the group can't get stuck |
| Retreat | As in UQM 0.8.0: allowed only in encounters and the final battle, after the starbase is available, when not carrying the bomb. The ship warps out keeping its crew and can't rejoin that battle. When a player's last ship leaves, that player loses 5 fuel units, down to no lower than 0 | Each player retreats on their own. Host: fleet ships that retreat are out for that battle; the 5-unit cost applies when the flagship leaves |
| Player count | Up to 4 | Keeps hosting feasible on a home connection |

## Architecture

The host runs an authoritative server that owns all state; clients only render and send input. Players can be in different places at once, so the server runs one activity per player: hyperspace, a solar system, a planet surface, the starbase, a conversation or a battle.

```
Host machine
 ├─ Authoritative server  (world state, player state, one activity per player, combat)
 │    └─ Host save        (keeps away players' ships until they rejoin)
 │
 ├─ input / state ─ Host's own client
 ├─ input / state ─ Guest client
 ├─ input / state ─ Guest client
 └─ input / state ─ Guest client
                       (every client loads the UQM 0.8.0 content: art, audio, dialogue lines)
```

Guests connect over the internet to the host's server; the host plays through their own client like everyone else.

- **World state (server):** story flags, alliances, mined-out planets, the game date, alien fleet positions, the shared devices (the portal spawner, the Lunar base) and the leavers' containers, the host's fleet; each ship's hold keeps the devices it holds.
- **Player state (server):** stable player id, location, current activity, ship, modules, crew, fuel, cargo, wallet, alive or wreck, the ship's autopilot, the spheres of influence the player knows. Saved in the host's save even while the player is away.
- **Client:** rendering, input, audio, the battle camera and minimap, player chat, its own menus and settings, its own star map (the spheres' walk among it) and radar.
- **Planets:** generated deterministically from seeds, so the server sends seeds, not planet data.
- **Combat:** runs on the host's server, with clients sending inputs, since any fight can become multiplayer.
- **Story pause:** a story conversation or a time skip moves every player into a shared "watching" state until it ends (not the Talking Pet's days, 5 here, the hypnotised ship's own journey); the clock's events pause nobody but their last, the Kohr-Ah's having destroyed every race, which shows the Black Ur-Quan's last talk to everyone as a story pause and ends the game. The finale's cavalry and pep talk are story pauses too, the host's encounter screen between them outside any pause.

| Choice | Decision |
| --- | --- |
| Engine | Godot 4 with C#: built-in server-authoritative networking, headless dedicated server, MIT license |
| Platforms | Windows and Linux |
| Network | Friends over the internet, host at home; tune combat for typical home-internet lag |
| Networking approach | Keep it simple and cheap. Use Godot's built-in multiplayer (`MultiplayerAPI` with ENet, RPCs, `MultiplayerSynchronizer` / `MultiplayerSpawner`) the same way in every activity. The host runs the whole game; clients send input and show the state they receive. A small fixed input delay instead of client-side prediction, like UQM's Super Melee netplay (default 2 frames, about 83 ms at 24 fps); the delay is a setting. Clients are trusted: no anti-cheat, no lag compensation, no encryption. Requests (buy, transfer, pick up) go through the host only to keep one copy of the data. A frame with no input from a guest repeats its last for half a second (a lost packet), then takes none. A connection with no hello within 10 s is closed (audit finding F10). A guest whose connection died without closing is let go after 5 s with no input (its player leaves as at a disconnect; a stall of the host's own game doesn't count, `HostSession.HeldUp`), and ENet drops a connection that leaves the other end's packets unacknowledged for 10 s (set on both ends, not ENet's own 5 to 30 s), freeing the slot; a rejoin after a second's silence takes the player over at once (audit finding F11: `InputBuffer`, `HostSession.TakePeersToDrop`, `Main`'s `GuestTimeoutMs`). A guest watching the intro sends no input, so its dead connection waits for ENet's 10 s |
| Simulation | The host steps the game 24 times a second (UQM's battle frame rate) in every activity. Ported code is checked against traces recorded from UQM's own C code (`tools/extract/golden_uqm.py`, `tests/golden/`) |
| Code layout | `src/Crateris.Core`: rules and simulation, plain C# with no Godot, tested with `dotnet test`, including the session logic (`Session/`: the host's side, the local player's side, scripted input, star entries, since stage 6a the main menu, the join, host and Setup screens and the client's settings, and since stage 6b the player's star map and UQM's menu input; the map's model, the spheres' walk and the others on the map are in `Hyperspace/`; Super Melee, since stage 6d, is in `Melee/`). `src/Crateris.Presentation`: what UQM draws, worked out without Godot (sprite frames and places, colour maps, fonts, planet surfaces and the rotating planet, the lander's screens, the communication screen, the starbase's screens, and since stage 6b the star map with UQM's ovals, the title, message and status boxes and the radar); a separate assembly, so the simulation can't depend on it. `game/`: the Godot project, which only wires these up: networking, files, keys, and drawing what the sessions and the presentation say. `data/`: extracted UQM data. `tools/`: extractors, setup and the network test |
| Content | On first run, a screen shows the content notice and a Download button; the engine fetches the official UQM 0.8.0 packages and checks them. See "First-run content download" below |

## First-run content download

The engine ships without UQM content. On first run the player sees one screen with the notice below and a **Download** button.

- **What is fetched:** the official UQM 0.8.0 packages from the UQM project's SourceForge downloads (`https://sourceforge.net/projects/sc2/files/UQM/0.8/`): `uqm-0.8.0-content.uqm` (required, 11.5 MB), and optionally `uqm-0.8.0-voice.uqm` (the 3DO voiceovers, 115 MB) and `uqm-0.8.0-3domusic.uqm` (3DO music, 19 MB) as tick boxes, unticked. Since 2026-11-06 (the owner's request, changing content stage decision 2) they can be downloaded now, on the first-run screen or later from the about screen, and are kept unchanged; stage 6c's sound plays them.
- **A file the player already has:** "Use a file I already have" takes a copy of the same package (from an installed UQM, say), with the same check, and copies it in unchanged (content stage, decision 3). The download stays the main path.
- **Needed to play:** hosting or joining needs the content, since the host decides contact by the sprites' shapes (content stage, decision 4).
- **Checks:** each file's SHA-256 is pinned in the engine; a file that doesn't match is deleted and the player is told. Files are stored unchanged, so their own copyright notices stay intact.
- **No "I agree":** CC BY-NC-SA 2.5 needs no acceptance, and section 4a forbids adding terms that restrict it. The button says Download, not Accept.
- **Where else the notice appears:** the credits or about screen, so it stays available after the first run, and the project's download page.

Draft notice text (check with a lawyer before public release):

> **Game content from The Ur-Quan Masters**
>
> To play, Attack on Crateris needs the content of The Ur-Quan Masters 0.8.0: graphics, sounds, music, dialogue and voiceovers. It will be downloaded from the official Ur-Quan Masters project.
>
> The content is copyright © 1992, 1993, 2002 Toys for Bob, Inc. or its respective creators. The game was created by Paul Reiche III and Fred Ford. It is licensed under the Creative Commons Attribution-NonCommercial-ShareAlike 2.5 license (https://creativecommons.org/licenses/by-nc-sa/2.5/). You may not use it commercially.
>
> Attack on Crateris is a separate, free program under the GNU GPL (version 2 or later). It is not made or endorsed by Toys for Bob, Paul Reiche III, Fred Ford or The Ur-Quan Masters project.
>
> [ ] Voiceovers (115 MB)  [ ] 3DO music (19 MB)
>
> **Download (11.5 MB)**

The license requires keeping the copyright notices, crediting the authors and the title, linking the license, and non-commercial use (CC BY-NC-SA 2.5, sections 4a, 4c and 4d, as included in UQM's `COPYING`). UQM's own permission to copy the content "as part of a distribution of The Ur-Quan Masters" doesn't cover Crateris, which is a different program, so Crateris relies on the CC license.

## Fidelity and bugs

Crateris matches vanilla UQM 0.8.0 in solo play, except where co-op rules above change things.

- Keep gameplay quirks that players rely on.
- Fix crashes and clear bugs.
- Log every deliberate difference from 0.8.0 in `docs/differences.md`: what UQM does, what Crateris does, and why.
- When behaviour is unclear, the UQM source is the reference, checked by playing 0.8.0.

## Distribution and donations

The engine is free, with optional donations for development. Creative Commons Denmark's guidance treats voluntary donations as non-commercial and required payment as commercial. That is a regional interpretation, not an official ruling.

- Never gate anything behind donations: no donor-only features, early access or faster downloads.
- Ask for support of the engine work, not the content.
- Keep the content download separate: the engine fetches it from the official UQM project on first run, after the player clicks Download.
- Use a separate donation platform (Ko-fi, GitHub Sponsors or Open Collective), linked rather than in the download flow.
- Credit Reiche, Ford and the UQM project on the download page and in the game.
- The engine's name is **Attack on Crateris**, after the constellation where the game's final battle takes place (a real astronomical name, not a UQM term). Use the short name **Crateris** for code, folders and the executable. Describe it as compatible with The Ur-Quan Masters content.
- Publish the source under GPLv2 or later. Contributions are optional; say so in the README.
- Be open about AI-written code from the start.
- Talk to the UQM community before going public.

## Handover: first tasks for the code session

Start with a porting inventory, then build in four stages. Save this document in the repo as `docs/design.md` so every session sees it.

### Task 1: porting inventory

Clone vanilla UQM 0.8.0 next to this repo and write `docs/porting-inventory.md`, one row per system:

| Column | What goes in it |
| --- | --- |
| System | e.g. hyperspace travel, lander, Melnorme trading |
| UQM location | Source files and content resource ids |
| Kind | Data, logic, or both |
| Co-op change | Port as-is, adapt, or redesign |
| Notes | Single-player assumptions to remove, open questions |

Cover at least: ships and combat, hyperspace and QuasiSpace, solar systems and planets, lander and mining, starbase and shipyard, every race's conversations, story events and the clock, fleets and encounters, save and load, menus and HUD.

### Build order

1. Headless server with players flying around hyperspace together, joining and leaving at will. **Built** (see `docs/how-to-try/stage-1.md`).
2. Solar systems and planets from seeds. **Built** (plan: `docs/plans/stage-2.md`; see `docs/how-to-try/stage-2.md`).
   - Content: the first-run content download and a minimal content reader (names, then planet colour maps). **Built** (plan: `docs/plans/content-stage.md`; see `docs/how-to-try/content-stage.md`).
   - 2b. Landing and mining: the lander, creatures, hazards, cargo and the shared landing screen. **Built** (plan: `docs/plans/stage-2b.md`; see `docs/how-to-try/stage-2b.md`).
3. Story flags, conversations, dialogue locks, story pauses and the devices (held by ships since 3c item 5; the group's in 3a), in three parts (plan: `docs/plans/stage-3.md`):
   - 3a. Talking, the story state and Earth: the conversation engine and screen, story pauses, the dialogue lock, the devices (the group's then, held by ships since 3c item 5), UQM's opening at Earth and the allied starbase, names, wallets and cargo trading. **Built** (plan: `docs/plans/stage-3.md`; see `docs/how-to-try/stage-3a.md`).
   - 3b. Ships in space and the races: alien ships in systems and hyperspace, hailing, the races' conversations, Melnorme trading. After stage 4. **Built**, in two parts (plan: `docs/plans/stage-3b.md`):
     - 3b-1. Ships in space with five races: the clock's events, the races' fleets, encounters in hyperspace and groups in systems, meeting them (the encounter screen, the talk, the battle, the battle-won screen), the Ur-Quan, the drone, the Kohr-Ah, the Ilwrath, the Spathi and the Slylandro probes, the notices of what other players set off. **Built** (see `docs/how-to-try/stage-3b-1.md`).
     - 3b-2. The other races, their talks and homeworlds, and the Melnorme's trading: the other 20 scripts, every race's ships flying and talking, the worlds that start a talk, alliances and ships given and taken, Melnorme credits, trading and the rescue, fuel between players, the rainbow worlds, Tanaka and the Zoq-Fot-Pik scout. **Built** (plan: `docs/plans/stage-3b-2.md`; see `docs/how-to-try/stage-3b-2.md`). It leaves 3c the branches that wait on its devices and events, recorded and reached until then by `--start-devices` and `--start-state`: the plan's "Left for 3c" list.
   - 3c. Story events and devices: the event calendar, energy nodes on story worlds, devices, time skips, cutscenes. After 3b. **Built** (plan: `docs/plans/stage-3c.md`; see `docs/how-to-try/stage-3c.md`): every event of UQM's calendar runs (the Arilou's portal, the Shofixti's return, the Spathi's shield, the Zoq-Fot-Pik's distress, the Yehat's civil war, the five fleet missions, the Kohr-Ah's victory and genocide to the game over at Sol), with the location gates and every change told to every player; story pauses any sequence can take, with the talks' intro fades; devices held by ships, handed over close by, left by a leaver in a container, with edge markers to other players, wrecks and containers; every story world's pickup, ruin, the wreck, the vault and Fwiffo on Pluto; the hyperspace and system menus and every device's use; QuasiSpace and the Arilou at home; the Talking Pet's world, its hypnosis the ship's own journey (15 days as built, 5 since 2026-11-30); the Chmmr freed and the bomb ship built and taken to Earth. Its plan's "Left for the endgame" lists what it leaves: the Sa-Matra and what reaches it there, built by the endgame (5), and the rest, which the endgame's "Left for the later stages" carries for the stages after it.
4. Combat, including joining battles, one enemy at a time, and the minimap. After 3a, before 3b, since most races' conversations can end in a battle. Plan: `docs/plans/stage-4.md`, in two parts:
   - 4a. The battle, together: the battle engine, the flagship and escorts in combat, the Ilwrath and its AI, several players against one enemy (markers, joining, each player's camera and minimap, retreat, wrecks and revival, salvage, game over), the Ilwrath fight in the opening and the host's pause. **Built** (see `docs/how-to-try/stage-4a.md`).
   - 4b. Every race's ship and the host's fleet: the other 24 race ships and their AI, the host's fleet (the shipyard's fleet ships, the roster, the Arilou's gift, the host choosing and flying a fleet ship in battle), the enemy's fleets of several ships. **Built** (plan: `docs/plans/stage-4b.md`; see `docs/how-to-try/stage-4b.md`).
   - The Sa-Matra and the final battle go with the endgame (5), after 3c.

5. The endgame: the Sa-Matra, the last battle and the ending. After 3c. **Built** (plan: `docs/plans/endgame.md`; see `docs/how-to-try/endgame.md`): the Sa-Matra's sixteen guards and the Talking Pet's compulsion with the host's bomb ship in the system; the Sa-Matra's touch, the endless fleet or (the bomb ship's, after the compulsion) the six remnants; the Sa-Matra as a ship (`lastbat.c`) and drawn; the finale in the world (the Yehat rebels' cavalry, the last battle's encounter screen, the Talking Pet's pep talk, the battle joined by its marker, the genocide held, the finale's saves); the victory for everyone, UQM's ending slides with their words, the credits and the fifteen out-takes on every client; UQM's intro at a new game and on a player's first join. It leaves the later stages the music and sounds, the visual-fidelity pass, the star map and radar and the game menu (the plan's "Left for the later stages").

6. The menus, the star map and radar, audio, and Super Melee, in four parts (plan: `docs/plans/stage-6.md`, drafted 2026-12-12 at the owner's request, its questions answered the same day):
   - 6a. The menus. **Built** (see `docs/how-to-try/menus.md`): UQM's 50 save slots with their summaries and each game's autosave; the save/load screen drawn as UQM's; the game menu (Save, Load, Quit, Settings) from the flight and orbit menus, the encounter screen and the starbase, with "Really Quit?" and F10; the host loading a game with its guests carried over; UQM's title and main menu, where every run without options starts and every game ends; joining a friend's game and the host screen; Setup with the client's settings file (the window, the keys, the name, the port; F11's fullscreen alone isn't saved); the in-game Settings renaming the captain and flagship.
   - 6b. The star map, the autopilot and the hyperspace radar. **Built** (see `docs/how-to-try/star-map.md`): the autopilot, each ship's, run by the host as UQM's flies it (passing stars, straight through a system and out), set by the star map's messages, which the host checks and holds through a pause; the star map from the hyperspace, system and orbit menus, its keys, zoom, readout, fuel and search as UQM's, drawn call for call through the canvas with UQM's ovals; each player's own spheres of influence, walked to the actual ones as their map opens; the title, message and status boxes in flight (`sis.c`'s, AUTO-PILOT blinking); the other players, wrecks, containers and battles on the map, Tab choosing one; the radar drawn as `SeedUniverse`'s in its box while the flight menu is closed, the others on it too.
   - 6c. Music, sound effects and speech. **Built** (see `docs/how-to-try/audio.md`): UQM's music, its MOD songs decoded as UQM's own player decodes them, or the 3DO version's where its add-on has a track; the battles', menus', landers' and reports' sounds; the aliens' lines spoken with the voice add-on, their pages and the oscilloscope keeping time with it; each player hearing their own screen, with their own volumes, speech, 3DO music and positional sound (Setup's Sound page) and Sound and Music switches (the in-game Settings).
   - 6d. Super Melee. **Built** (see `docs/how-to-try/super-melee.md`): UQM's setup screen, picks and game over, drawn as UQM draws them; its battle frame for frame, one ship a side; the 15 teams it comes with and the player's own, in UQM's `.mle` files; the computer at three strengths on either side or both; a melee hosted from the main menu, up to four players joining it as they join a game, taking a side, sharing one in turns or watching; two players at one keyboard, the second with keys of their own.

Stage 6 is built. The plans leave the visual-fidelity pass; which comes next, and when, is the owner's to say.

### Working rules

- The code is AI-written; the project owner playtests and reviews rather than writing code.
- Every change comes with automated tests that run headless (`dotnet test`, or Godot with `--headless`).
- Every change comes with a short "how to try it" note: what to run, what to do in game, what should happen.
- After each work item of a stage plan, a code review of that item, before the next item starts.
- Port UQM data into readable data files (JSON in `data/`), keeping GPL notices.
- Build every unset number as a setting.
- Keep `docs/design.md`, `docs/porting-inventory.md`, `docs/differences.md` and `docs/uqm-data.md` current.
- UQM data comes into `data/` only through `tools/extract/extract_uqm.py`, never by hand, so it can be regenerated and checked against the source.

### Development setup

| Where | Setup | Used for |
| --- | --- | --- |
| Code session (cloud) | .NET 8 SDK, Godot 4.7.2 .NET run headless (`tools/setup-toolchain.sh`) | Writing code, `dotnet build`, headless tests and server runs |
| Owner's Linux machine | .NET 8 SDK, Godot 4.7.2 .NET editor, Git (`sudo tools/setup-toolchain.sh` installs the first two) | Pulling changes, playing builds, checking scenes and errors |
| Owner's code editor | VSCodium with godot-tools and the free C# extension (muhammad-sammy, Open VSX) | Reading code and diffs, small fixes |

Bugs found in play go back to the code session with the error text, a screenshot and the expected behaviour.

## Open items

- [x] Pick an original name for the engine: Attack on Crateris (checked for collisions 2026-10-31; still search the USPTO and EUIPO registers and register the domain before going public)
- [x] Decide whether the engine downloads the UQM content itself or players point it at their own copy: it downloads on first run, after a click; a copy the player already has can be used instead, with the same check
- [ ] Set the constant clock rate (seconds per game day) by playtesting (default 45 s per day meanwhile, the owner's choice of 2026-11-29: 5 s, UQM's hyperspace rate, gave too little play before the deadlines, as this clock also runs where UQM's stops)
- [x] Decide whether a rescuer must keep more than 1 crew: no, 1 is enough
- [x] Decide whether cargo can be traded between players: yes, within the same solar system
- [x] Decide who can use the devices and whether the group must be present: devices are held by ships (the owner, 2026-11-27, the stage 3c plan's question 5): the portal spawner every player's once anyone has it, every other device one ship's, used by its holder and handed over close by, the bomb usable only aboard the host's ship; held by ships since stage 3c item 5, their uses in item 8
- [x] List the escort module set: escorts fight with the flagship's battle code and their own modules, their kit has a gun in the nose (a setting), and at the starbase they may buy every module the flagship may but the high-efficiency fuel system and the bomb's parts, at the flagship's prices and by its rules: landers, storage bays, the combat modules (stage 4, decision 3; built in stage 4a), and crew pods, fuel tanks, thrusters and turning jets, each capped below the flagship by a host setting (decided 2026-11-13; built, `docs/plans/escort-upgrades.md`)
- [ ] Set the escorts' caps (`GameSettings.EscortCaps`; placeholders thrusters 8, turning jets 6, fuel tanks 4, crew pods 2) by playtesting
- [x] Mark which conversations and events count as story (pause for all): each conversation's rule is in `src/Crateris.Core/Comm/TalkRules.cs` (stage 3, decision 6), 3b's and 3c's scripts with theirs; the clock's events pause nobody but their last, the Kohr-Ah's having destroyed every race, which shows the Black Ur-Quan's last talk to everyone as a story pause and ends the game: the others run on time and are told to every player (stage 3c, `docs/differences.md` row 88), and the time skips are story pauses but the Talking Pet's days (the owner, 2026-11-29); the finale's cavalry and pep talk are story pauses taking no lock (`TalkRules.LastBattleTalks`, endgame item 5)
- [ ] Draft the server data model and message protocol
- [ ] Contact the UQM community before going public
- [ ] Consult a lawyer before public release

## Backlog

Ideas the owner wants kept but not built now. Each would need a plan decision before it's taken up.

- **Guests' ships with an alien hull (2026-11-13).** A guest's ship gets a hull: an allied race's ship, or the flagship-style one it has now. Outside battle it flies, lands, mines and talks as now, drawn with the race's look (marked so it isn't taken for a hostile alien); in battle it is that race's ship, with UQM's code for it (stage 4b ports every race's ship for players), and nothing is picked when a battle starts. Rules suggested when it was raised: bought at the shipyard with the guest's own units, from the allied races only, at UQM's ship cost; changed only at the starbase, the old hull sold back as a scrapped fleet ship; the crew limit is the race's maximum, the same crew manning the lander; the escort's combat modules only for the flagship-style hull, while fuel tanks, storage bays and landers still work; a ship that dies becomes a wreck and is revived with its hull. Costs about one plan item (the hull in the save and on the wire, the shipyard's choice, the look in systems and hyperspace) on top of stage 4b. Makes battles easier, as several players would fly strong race ships at one enemy.

## Sources

- [UQM 0.8.0 source mirror (MacSourcePorts/uqm)](https://github.com/MacSourcePorts/uqm): `COPYING` for the license split, `src/uqm/` for data locations
- [OpenRA discussion on GPL engine vs mod data](https://github.com/OpenRA/OpenRAModSDK/pull/82)
- [Godot docs: C# basics](https://docs.godotengine.org/en/4.2/tutorials/scripting/c_sharp/c_sharp_basics.html)
- [Godot docs: Compiling with .NET (4.5)](https://docs.godotengine.org/en/4.5/engine_details/development/compiling/compiling_with_dotnet.html)
- [free-vscode-csharp (C# extension for VSCodium)](https://github.com/muhammadsammy/free-vscode-csharp)
- From the original notes: Stardock Systems, Inc. v. Reiche (Wikipedia); Free Stars: Children of Infinity (Wikipedia); The Ur-Quan Masters (Wikipedia); Tetris Holding v. Xio Interactive (Game Developer); Creative Commons Denmark guidance on non-commercial use
