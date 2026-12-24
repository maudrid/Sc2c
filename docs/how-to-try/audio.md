# How to try it: stage 6c, the sound

Stage 6c gives the game its sound: UQM's music on every screen, or the 3DO version's where its add-on has a track; the battles', menus', landers' and reports' sounds; and, with the voice add-on, the aliens' lines spoken, the words keeping time with them and the oscilloscope drawing them. In co-op each player hears their own screen, with their own options. The plan, with every decision, is `docs/plans/stage-6.md` (the 6c items and co-op rules 14 to 19); what differs from UQM is in `docs/differences.md` (rows 120 to 128 and 131 to 136).

It's built: the add-ons and the sound data (item 1), the MOD player (item 2), the battle's sound events (item 3) and their wire (item 4), the music director (item 5), the Godot backend (item 6), the menus', lander's and reports' sounds (item 7), speech (item 8), and the options and docs (item 9).

**Nobody has listened to it yet.** It was built and checked on a machine kept silent: by tests against UQM's own code, by logs, and by windowed runs with Godot's `Dummy` audio driver. What to listen for, below, is what the code should do; whether it sounds right is for the owner's ears (*Not listened to yet*).

## Set up

As for the content stage (`docs/how-to-try/content-stage.md`):

```
dotnet build game/Crateris.Game.csproj
godot --headless --import --path game
```

The UQM content alone has all the music and the sounds. The 3DO version's music and voices are optional add-ons: get them on the first-run screen or from the about screen (**F1**); one got there is used from the game's next start.

## Setup's Sound page (item 9)

At the main menu choose **Setup**, then **Sound**, its second line:

![Setup's Sound page: the volumes' bars, positional sound, the 3DO music, speech turned off from the next start](../screenshots/stage6c-setup-sound.png)

- **Music volume**, **Effects volume** and **Speech volume**: Left and Right turn them down and up, 5 at a time, from 0% to 100% (all 100% at first, UQM's). Enter does nothing on them.
- **Positional sound** (off at first): a battle's sounds come from the left or the right, louder near and quieter far, as their ships are on your own screen.
- **3DO music** and **Speech** (on at first): whether the add-ons are used, if they're here. Left and Right move the highlight and Enter chooses it, as on Setup's other pages.

The volumes and positional sound are heard once you leave Setup, as UQM's. The 3DO music and speech are loaded as the game starts, as UQM's, so a change to them waits for the next start; the line under the page says so, and the changed line has "(from the game's next start)" beside it until then. The same place says when an add-on isn't here or couldn't be opened, when `--positional-sound` holds for the run, and when the game's own Settings have the sound or the music off.

The options are yours alone: they're kept in your settings file (`settings.json`, `docs/how-to-try/menus.md`), never sent to anyone, and not in a save.

## The in-game Settings' Sound and Music (item 9)

Open the game menu (Esc, Down twice, Enter in hyperspace) and choose **Settings**. The cursor is on **sound**; Enter turns the sound effects off or on and the status says "Sound OFF" or "Sound ON"; **music** is next, the same way.

- **Sound** off silences every effect, the menus' own too, but not the voices; a sound already playing plays out. The key that turns it off is still heard, the one that turns it on isn't (UQM plays the key's sound first).
- **Music** off stops the music at once; on, the screen's music starts again from the top. While it's off no victory ditty plays, and an encounter screen comes up at once, with no red alert to wait for.

UQM keeps these two in its save. Here they're each player's own, a guest's too, kept in the settings file as they're switched, so they hold when you load or join a game. A new game always starts with both on, as UQM's, and so do the menus when the program starts.

## What to listen for

- **Music:** hyperspace, QuasiSpace, a system, orbit (a song by the planet's kind, kept while you're down on it), the starbase, outfitting and the shipyard each have theirs; each race has its own in a talk; the intro, the ending and the credits have theirs. The main menu has none (the content has no song for it). Coming back into a system from orbit the system's song starts if none is playing.
- **A meeting:** the red alert plays once and your encounter screen waits for it; the world doesn't.
- **A battle:** the battle's music never stops for a death. It drops to half under the winner's victory ditty and rises again over a second when the ditty ends; the next pick doesn't wait for the ditty. The last ditty plays on over the screen after the battle, whose own music waits for it.
- **The sounds:** each ship's weapon and special, hits by how hard they are, explosions, crew picked up; in a battle of several players you hear what's within a screen's widest view of your own ship. The menus' moves, choices and refusals; the lander's shot, its hits and what it picks up; the reports' typing.
- **A talk with the voices:** the words turn with the voice, the song is at half volume while the alien speaks, and the oscilloscope (where the radar is) draws the voice. The arrows and Enter work as without voices: a skip cuts the voice, a replay starts it again. Without the voices, or with speech off, the words go at UQM's reading pace, the song at full volume, and the oscilloscope draws the music.
- **The host's pause (P):** the battle's sounds and the voices stop where they are; the music plays on, as UQM's.

Two players in one talk, one with the voices and one without, each see the pages at their own pace; the replier's skip, replay and reply move both.

Shortcuts, windowed (each on a `--save` of its own):

```
godot --path game -- --host --name Host --skip-intro --start-fleet "" --start-battle vux --save /tmp/crateris-a.json          # a battle: its music, the ships' sounds, a ditty
godot --path game -- --host --name Host --skip-intro --start-encounter spathi --save /tmp/crateris-b.json    # the red alert, then a talk (Hail)
godot --path game -- --host --name Host --skip-intro --start-docked --save /tmp/crateris-c.json              # the starbase's screens and the commander
```

## What the logs and the report show

A headless run plays nothing: a logging backend takes the same calls and writes down what would have played. A windowed run under a virtual display should be given `--audio-driver Dummy` before `--path`, so that nothing sounds.

The log says at the start whether each add-on was loaded ("3DO music: loaded", "not here", "here, turned off in Setup", or why it couldn't be) and the options: "Sound: logged only (headless), volumes music 100% effects 100% speech 100%, 3DO music on, speech on, positional effects off". Switches in the Settings log "Settings: Sound OFF" and the file they're saved to.

`--report FILE` has it all under `audio`:

- `backend` (`log` or `godot`), `volumes`, `positional`, `sound_on`, `music_on`, and `music_3do` and `speech`: whether each add-on was loaded (the settings themselves are under `settings`).
- `music` (the tracks started, in order), `ditties`, `music_cues` (how many starts, stops, volumes and fades on each voice).
- `effects` and `effects_by_channel` (UQM's five channels, the menus' first), `placed_effects` (with positional sound), `effects_off` (asked for while Sound was off), `menu_sounds`, `lander_sounds`, `report_clicks`.
- `speech_clips` (each voice clip as it starts), `speech_starts`, `speech_stops`, `speech_pages`, `scope`.
- `lines`: the last 80 lines of the sound's own log, each with its time in 840ths of a second.
- `godot`: in a windowed run, Godot's own account: the driver, each bus with its volume, the voices, the module frames decoded.

For instance (with `CRATERIS_CONTENT` set; the add-ons are taken from Godot's user folder):

```
godot --headless --path game -- --host --no-upnp --port 24791 --name Host --settings /tmp/crateris-set.json --save /tmp/crateris-a.json \
  --start-fleet "" --start-battle ilwrath --script "none:20,fire+special:600" --quit-after 700 --report /tmp/crateris-a-report.json
```

loses the flagship to the Ilwrath: `music` is `music.battle`, `ditties` `ship.ilwrath.ditty`, over a hundred `effects`, and the last lines are "Ditty play ship.ilwrath.ditty", "Music volume 80" (lowered under it), then the end. And

```
echo '{ "music_volume": 40, "speech": false, "music_3do": false }' > /tmp/crateris-quiet.json
godot --headless --path game -- --host --no-upnp --port 24791 --name Host --settings /tmp/crateris-quiet.json --save /tmp/crateris-b.json \
  --start-encounter spathi --script "none:160,select:1,none:200" --quit-after 400 --report /tmp/crateris-b-report.json
```

hails a Spathi: `music.redalert`, then `comm.spathi.music` at its full volume ("Music volume 160"), no `speech_clips`, both add-ons "here, turned off in Setup". Without that settings file, and with the voices here, `speech_clips` has `spathi-038.ogg` and the song is at 80 under it. In a game, `--script "none:60,cancel:2,down:2,down:2,select:2,down:2,down:2,down:2,select:2,select:2,down:2,select:2"` (from hyperspace) opens the Settings and turns Sound off, then Music.

Testing options: `--positional-sound` turns positional sound on for the run, whatever the settings say; `--settings FILE` keeps a run off your own settings.

## Run the tests

```
CRATERIS_CONTENT=~/Downloads/uqm-0.8.0-content.uqm CRATERIS_VOICE=~/Downloads/uqm-0.8.0-voice.uqm \
CRATERIS_MUSIC=~/Downloads/uqm-0.8.0-3domusic.uqm python3 tools/run_tests.py audio music
```

The tests that need an add-on are skipped without its variable. By item: `SoundDataTests` (item 1: the content's and add-ons' sounds), `ModDecoderTests` (topic `music`; item 2: every module sample for sample against UQM's libmikmod), the recorded battles (item 3: each one's sounds against UQM's own) with `RaceShipCoopTests` and `SoundWireTests` (items 3 and 4, topic `combat`), `MusicDirectorTests` (item 5), `ClientAudioTests` (item 6: the channels, positional sound, the volumes at each voice), `MenuSoundTests` (item 7), `SpeechTests` (item 8: the pages against UQM's `trackplayer.c`, the screen, the oscilloscope), and item 9's `SoundOptionsTests` (each option's effect as the logging backend hears it), with the Sound page in `SetupScreenTests`, the file in `ClientSettingsTests` and the switches in `SettingsMenuTests` (topic `world`). In the network test the scenarios `ditties`, `talk`, `menu-guests` and `setup` check each player's own sound, one guest's Sound turned off, and the Sound page's settings held into the next run.

## Not listened to yet

- **Everything, by ear.** Above all: the music's loudness against the effects' and the voices'; the MOD songs beside UQM's own; whether the battle's music lowered under a ditty, not stopped, sounds right; the ditty over the next screen; crackling or gaps on a slow machine; the volume sliders' steps.
- **Positional sound** through two speakers or headphones.
- **The words with the voices:** a player with the voices reads what's said, the voice add-on's own text in the 13 lines where it isn't the base content's (the summary has the base text), but the recordings leave out the captain's and ship's names, which the text has (`differences.md` row 136). Left and Right while the lines play go a page back and on, the voice with them (row 77).
- **Super Melee** (`docs/how-to-try/super-melee.md`): the setup screen's and the picks' sounds, a battle's first shot after its music starts, the winner's ditty on over the game over and the setup screen.
- **Several players** in one talk or battle, each at their own machine.

## Left for later

- **The main menu's music:** UQM's content has none; its fade waits in silence.
- UQM's **subtitles** option (words off while the voices play) isn't offered: the words always show.
