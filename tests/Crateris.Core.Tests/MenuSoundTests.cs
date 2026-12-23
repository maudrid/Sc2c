// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Audio;
using Crateris.Core.Combat;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Planetside;
using Crateris.Core.Session;
using Crateris.Core.Starbase;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// The menus', refusals', devices', lander's and report's sounds (stage 6c
/// item 7), as the logging backend plays them: each screen's keys sounding
/// by its own pair (UQM's SetMenuSounds and DoInput: before the key acts,
/// whether or not it does anything), failure on the player's own refusals
/// and none on another's doings, invoked on a device used, all on the
/// menus' channel; the lander's sounds from the wire to its own player, on
/// the game's channels, and a lander report's clicks there too.
/// </summary>
[Trait("Topic", "audio")]
public class MenuSoundTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static SystemCatalog Systems => SystemGroupTests.Systems.Value;
    private const int Sol = 82, Earth = 2, Luna = 1;

    private sealed class Banks : IEffectBanks
    {
        public int? Count(string bank) => bank switch { ClientAudio.MenuBank => 4, ClientAudio.LanderBank => 13, _ => null };

        public long Ticks(SoundRef sound) => 100;
    }

    private sealed class NoMusic : IMusicTracks
    {
        public bool Has(string track) => false;

        public long? Ticks(string track) => null;
    }

    /// <summary>What the logging backend plays of the cues given to it: each menu sound by its name, a game sound by its bank and index.</summary>
    private sealed class Ear
    {
        public ClientAudio Audio { get; } = new(new NoMusic(), new Banks());
        private long _now;
        private int _seen;

        public string Hear(IEnumerable<SoundCue> cues)
        {
            _now += 1000;   // each key's sounds long over by the next
            foreach (var cue in cues)
                Audio.Hear(_now, cue);
            var lines = Audio.Log.Lines.Skip(_seen).ToList();
            _seen = Audio.Log.Lines.Count;
            return string.Join(" ", lines.Select(l =>
            {
                var words = l.Split(' ');
                Assert.True(words[1] == "effect" && words[3] == "play", l);
                var name = words[4] == ClientAudio.MenuBank ? ((MenuSound)int.Parse(words[5])).ToString() : $"{words[4]}:{words[5]}";
                return words[2] == "0" ? name : $"{name}@{words[2]}";   // the menus' channel, or the game's
            }));
        }

        public string Hear(PlayerSession me) => Hear(me.Heard.Take());

        public string Hear(IEnumerable<MenuSound> sounds) => Hear(sounds.Select(s => new SoundCue(SoundCueKind.Menu, Menu: s)));

        /// <summary>The sounds each key plays on the session's screen, "-" for none, in turn.</summary>
        public string Keys(PlayerSession me, params MenuKey[] keys)
        {
            Assert.Equal("", Hear(me));   // nothing waiting before the first
            return string.Join(", ", keys.Select(k =>
            {
                me.PressMenu(k);
                return Hear(me) is { Length: > 0 } s ? s : "-";
            }));
        }
    }

    private static readonly MenuKey[] All =
        { MenuKey.Up, MenuKey.Down, MenuKey.Left, MenuKey.Right, MenuKey.PageUp, MenuKey.PageDown };

    private static ShipSnapshot Ship(string id, bool host, Activity activity = Activity.Hyperspace) =>
        new(id, id, host, host ? ShipKind.Flagship : ShipKind.Escort, 0, 0, 5000, 5000, 0, 0, 0, 100, 100, false, false, activity)
        {
            Hold = new HoldSnapshot(20, 1, 0, new[] { 0, 3, 0, 0, 0, 0, 0, 0 }, 0),
        };

    private static long _frame;

    private static WorldSnapshot World(params ShipSnapshot[] ships) => new(++_frame, 2155, 2, 17, ships);

    private static PlayerSession At(params ShipSnapshot[] ships)
    {
        var s = new PlayerSession(Systems, null, ships[0].Id, 32);
        s.Observe(World(ships));
        return s;
    }

    // ------------------------------------------------------------ the pairs

    [Fact]
    public void EachPairSoundsItsKeysSuccessFirstAsDoInput()
    {
        static string Of(MenuPair p) => string.Join(" ", Enum.GetValues<MenuKey>().Where(k => p.Of(k) is not null).Select(k => $"{k}:{p.Of(k)}"));
        Assert.Equal("", Of(MenuPair.None));
        Assert.Equal("Up:Move Down:Move Left:Move Right:Move Select:Success", Of(MenuPair.Menu));
        Assert.Equal("Up:Move Down:Move Left:Move Right:Move Select:Success PageUp:Move PageDown:Move", Of(MenuPair.List));
        Assert.Equal("Up:Move Down:Move Left:Move Right:Move PageUp:Move PageDown:Move", Of(MenuPair.SaveList));
        Assert.Equal("Up:Move Down:Move Select:Success", Of(MenuPair.Vertical));
        Assert.Equal("Up:Move Down:Move Select:Success Cancel:Success", Of(MenuPair.Crew));
        Assert.Equal("Up:Move Down:Move Select:Success Cancel:Success PageUp:Move PageDown:Move", Of(MenuPair.Fuel));
        Assert.Equal("Select:Success", Of(MenuPair.SelectOnly));
        Assert.Equal("Left:Move Right:Move Select:Success", Of(MenuPair.Confirm));
        // Several keys in a frame: one sound, success before move.
        Assert.Equal(MenuSound.Success, MenuPair.Menu.Of(MenuKeys.Up | MenuKeys.Select));
        // Backspace sounds as Delete (MENU_SOUND_DELETE); the text entry's other keys and characters have none.
        Assert.Equal(MenuSound.Move, new MenuPair(MenuKeys.Delete, MenuKeys.None).Of(TextKey.Backspace));
        Assert.Null(MenuPair.Menu.Of(TextKey.Home));
        Assert.Null(MenuPair.Menu.Of(TextKey.Backspace));
        Assert.Equal(MenuSound.Success, MenuPair.Menu.Of(TextKey.Select));
        Assert.Null(MenuPair.Menu.Of((TextKey?)null));
        // MENU_SOUND_EFFECT's order, the bank's.
        Assert.Equal(new[] { 0, 1, 2, 3 }, new[] { (int)MenuSound.Move, (int)MenuSound.Success, (int)MenuSound.Failure, (int)MenuSound.Invoked });
    }

    // ------------------------------------------------------------ the channels

    [Fact]
    public void MenuSoundsHaveTheirOwnChannelTheLandersAndTheReportsTheGames()
    {
        var ear = new Ear();
        var heard = new HeardSounds();
        heard.Menu(MenuSound.Move);
        heard.Menu(MenuSound.Failure);   // on the same channel, in place of the move
        for (int i = 0; i < 5; ++i)
            heard.ReportClick();
        var cues = heard.Take();
        Assert.Equal(new[] { "menu Move", "menu Failure", "report click" }, cues.Take(3).Select(c => c.ToString()));
        Assert.Equal("Move Failure Move@1 Move@1 Move@1 Move@1 Move@1", ear.Hear(cues));   // the clicks: the bank's first, on one game channel
        Assert.Equal("sounds.lander:9@1 sounds.lander:4@2", ear.Hear(new[]
        {
            new SoundCue(SoundCueKind.Lander, Frame: 3, Lander: LanderSound.Full), new SoundCue(SoundCueKind.Lander, Frame: 4, Lander: LanderSound.Injured),
        }));
        var log = ear.Audio.Log;
        Assert.Equal(new[] { 2, 6, 1, 0, 0 }, log.ByChannel);
        Assert.Equal(("Move:1 Failure:1", "Full:1 Injured:1", 5), (string.Join(" ", log.MenuSounds.Select(m => $"{m.Key}:{m.Value}")),
            string.Join(" ", log.LanderSounds.Select(m => $"{m.Key}:{m.Value}")), log.ReportClicks));
        // With positional effects on they're NotPositional: straight ahead, nothing followed.
        ear.Audio.Positional = true;
        ear.Hear(new[] { new SoundCue(SoundCueKind.Menu, Menu: MenuSound.Move), new SoundCue(SoundCueKind.Lander, Lander: LanderSound.Shoots) });
        string ahead = $"gain {EffectMix.Ahead.Gain:0.###} pan {EffectMix.Ahead.Pan:0.###}";
        Assert.All(log.Lines.TakeLast(2), l => Assert.EndsWith(ahead, l));
        Assert.Equal(0, log.PlacedEffects);
        // A battle's stop stops them too (StopSound: every channel).
        ear.Audio.Hear(5_000_000, new SoundCue(SoundCueKind.Menu, Menu: MenuSound.Move));
        Assert.True(ear.Audio.Channels.Playing(EffectChannels.MenuChannel, 5_000_001));
        ear.Audio.Hear(5_000_001, new SoundCue(SoundCueKind.Stop));
        Assert.False(ear.Audio.Channels.Playing(EffectChannels.MenuChannel, 5_000_001));
        // The tally counts them by their kinds.
        var tally = new SoundCueTally();
        tally.Count(cues);
        Assert.Equal((2, 5, 0), (tally.Cues["Menu"], tally.Cues["ReportClick"], tally.OutOfOrder));
    }

    // ------------------------------------------------------------ the ship's menus

    [Fact]
    public void TheFlightMenusKeysSoundAndItsRefusalsTheEscThatOpensItSilent()
    {
        var ear = new Ear();
        var me = At(Ship("g", false));
        Assert.Equal("-", ear.Keys(me, MenuKey.Down));   // flying: MENU_SOUND_NONE
        Assert.Equal("-", ear.Keys(me, MenuKey.Cancel));   // the hyperspace menu opens
        Assert.NotNull(me.FlightMenu);
        Assert.Equal("Move, Move, Move, Move, -, -, -", ear.Keys(me, All.Append(MenuKey.Cancel).ToArray()));
        Assert.Equal(OrbitMenuItem.Starmap, me.FlightMenu!.Selected);
        // The Manifest, its cargo: category 0 has none (a failure in place of the success), category 1 three.
        Assert.Equal("Move, Success, Success, Success Failure, Move, Success, -",
            ear.Keys(me, MenuKey.Down, MenuKey.Select, MenuKey.Select, MenuKey.Select, MenuKey.Right, MenuKey.Select, MenuKey.Cancel));
        Assert.Equal(new[] { 1 }, me.TakeDiscards());
        // Devices with nothing aboard: the select's own sound. A guest's Roster isn't there yet: a refusal.
        Assert.Equal("Move, Success, Move, Success Failure", ear.Keys(me, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Select));
        // Navigate closes it, sounding; then the flight's silence.
        Assert.Equal("-, Move, Move, Success", ear.Keys(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select));
        Assert.Null(me.FlightMenu);
        // Under the host's pause the menu waits: no key acts, none sounds.
        ear.Keys(me, MenuKey.Cancel);
        me.Observe(World(Ship("g", false)) with { HostPaused = true });
        Assert.Equal("-, -", ear.Keys(me, MenuKey.Down, MenuKey.Select));
        Assert.Equal(OrbitMenuItem.Starmap, me.FlightMenu!.Selected);
    }

    [Fact]
    public void ADevicesUseIsInvokedOrFailsItsListsPageKeysMoving()
    {
        var ear = new Ear();
        var menu = new FlightMenu(false) { Inventory = () => new[] { 3, 13 } };
        menu.Press(MenuKey.Down);
        menu.Press(MenuKey.Select);
        menu.Press(MenuKey.Down);
        Assert.Equal(MenuPair.Menu, menu.SoundPair);
        menu.Press(MenuKey.Select);
        Assert.Equal(MenuPair.List, menu.SoundPair);
        menu.Press(MenuKey.Cancel);
        Assert.Equal(MenuPair.Menu, menu.SoundPair);

        var me = At(Ship("g", false));
        foreach (var outcome in Enum.GetValues<DeviceOutcome>())
        {
            me.DeviceUsed(outcome);
            bool used = outcome is DeviceOutcome.Used or DeviceOutcome.Portal or DeviceOutcome.Flash or DeviceOutcome.ChmmrFreed;
            Assert.Equal((outcome, used ? "Invoked" : "Failure"), (outcome, ear.Hear(me)));
        }
        // An answer for another game's load isn't this player's.
        me.DeviceUsed(DeviceOutcome.Failed, game: 7);
        Assert.Equal("", ear.Hear(me));
    }

    [Fact]
    public void TheRostersCrewChangeHasItsOwnPairAndTheCrewThatCantMoveFails()
    {
        var ear = new Ear();
        var me = At(Ship("h", true));
        var fleet = new HostFleet();
        fleet.Restore(OutfitTests.Rules, new[] { new FleetShip("SPATHI_SHIP", 5, 5, 0) });
        int crew = 30;
        me.Fleet = new ShipyardTests.TestFleet(fleet, () => crew, c => crew = c, () => 50);
        ear.Keys(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Down);
        Assert.Equal("Success, Move, Success", ear.Keys(me, MenuKey.Select, MenuKey.Left, MenuKey.Select));   // the roster; its crew
        Assert.True(me.FlightMenu!.Roster!.ModifyingCrew);
        // Down with its last crew: refused; up takes one; across has no sound here; Esc ends it, sounding as select.
        int had = fleet.InSlot(0)!.Crew;
        Assert.Equal("Move", ear.Keys(me, MenuKey.Up));
        Assert.Equal(had + 1, fleet.InSlot(0)!.Crew);
        crew = 0;
        Assert.Equal("Move Failure", ear.Keys(me, MenuKey.Up));   // none left aboard to give
        Assert.Equal("-, -, Success, -", ear.Keys(me, MenuKey.Left, MenuKey.PageUp, MenuKey.Cancel, MenuKey.Cancel));
        Assert.Null(me.FlightMenu.Roster);
    }

    [ContentFact]
    public void TheOrbitMenusScanAndDispatchSoundASweepCutShortSilentTheirRefusalsFailing()
    {
        var ear = new Ear();
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems, TestContent.Shapes);
        world.PutInOrbit("host", Sol, Earth, Luna);
        var me = new PlayerSession(Systems, null, "host", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(world.Snapshot());
        // Scan; Auto's sweep, any key cutting each type short in silence; the cursor then on Dispatch.
        Assert.Equal("Success, Success, -, -, -", ear.Keys(me, MenuKey.Select, MenuKey.Select, MenuKey.Down, MenuKey.Select, MenuKey.Left));
        Assert.False(me.OrbitMenu!.Scan.Sweeping);
        Assert.Equal(OrbitMenuItem.DispatchLander, me.OrbitMenu.Selected);
        // The site: only select sounds; asked, the menu waits, silent; the host's refusal fails.
        Assert.Equal("Success, -, -, -, Success, -", ear.Keys(me, MenuKey.Select, MenuKey.Up, MenuKey.Left, MenuKey.PageUp, MenuKey.Select, MenuKey.Down));
        Assert.NotNull(me.TakeLandingRequest());
        me.LandingRefused(DispatchRefusal.LanderOut);
        Assert.Equal("Failure", ear.Hear(me));
        Assert.Equal("Success, -", ear.Keys(me, MenuKey.Select, MenuKey.Cancel));   // Esc from the site: silent
        // No lander left aboard: Dispatch refused here.
        var hold = world.Host.Ship.Hold;
        hold.Restore(new HoldState(hold.Crew, 0, new int[8], 0, hold.Upgrades));
        world.Step();
        me.Observe(world.Snapshot());
        Assert.Equal("Success Failure", ear.Keys(me, MenuKey.Select));
        // A shielded world (Earth) can't be scanned.
        world.PutInOrbit("host", Sol, Earth, null);
        world.Step();
        me.Observe(world.Snapshot());
        Assert.True(me.OrbitMenu!.Shielded);
        Assert.Equal("Success, Success Failure", ear.Keys(me, MenuKey.Select, MenuKey.Select));
    }

    // ------------------------------------------------------------ the game menu, Settings, names, "Really Quit?"

    [Fact]
    public void TheGameMenuItsSettingsANameAndReallyQuitSoundAGuestsSaveFails()
    {
        var ear = new Ear();
        var me = At(Ship("g", false));
        Assert.Equal("-, Move, Move, Success", ear.Keys(me, MenuKey.Cancel, MenuKey.Down, MenuKey.Down, MenuKey.Select));
        Assert.Equal("Success Failure, -, Move, Success Failure", ear.Keys(me, MenuKey.Select, MenuKey.PageUp, MenuKey.Down, MenuKey.Select));
        // Quit: "Really Quit?" plays its own; up, down and Esc have none; a held Enter's repeats do nothing.
        Assert.Equal("Move, Success, -, -, Move, Move, -", ear.Keys(me, MenuKey.Down, MenuKey.Select, MenuKey.Up, MenuKey.Down,
            MenuKey.Left, MenuKey.Right, MenuKey.Cancel));
        me.PressMenu(MenuKey.Select, repeat: true);
        me.PressMenu(MenuKey.Down, repeat: true);   // a held arrow's do
        Assert.Equal("Move", ear.Hear(me));
        // Settings, Change Captain: the arrows and Enter by the menu's pair still, a letter silent, one failure for each refused.
        Assert.Equal(GameMenuItem.Settings, me.GameMenu!.Selected);
        Assert.Equal("Success, Move, Move, Move, Move, Success", ear.Keys(me, MenuKey.Select, MenuKey.Down, MenuKey.Up, MenuKey.Down,
            MenuKey.Down, MenuKey.Select));
        Assert.NotNull(me.NameEntry);
        me.PressName(null, "A");
        Assert.Equal("", ear.Hear(me));
        me.PressName(TextKey.Left, null);
        me.PressName(TextKey.Home, null);
        me.PressName(TextKey.Backspace, null);
        Assert.Equal("Move", ear.Hear(me));
        me.PressName(null, new string('x', ShipNames.MaxBytes + 1));
        Assert.Equal("Failure Failure", ear.Hear(me));   // two too many, with the A
        me.PressName(TextKey.Select, null);
        Assert.Equal("Success", ear.Hear(me));
        Assert.Single(me.TakeRenames());
        Assert.Equal("Success", ear.Keys(me, MenuKey.Select));
        me.PressName(TextKey.Cancel, null);
        Assert.Equal("", ear.Hear(me));
        // Under the host's pause the name is refused.
        Assert.Equal("Success", ear.Keys(me, MenuKey.Select));
        me.Observe(World(Ship("g", false)) with { HostPaused = true });
        me.PressName(TextKey.Select, null);
        Assert.Equal("Success Failure", ear.Hear(me));
        Assert.Empty(me.TakeRenames());
        // F10's box opens in silence; its answer sounds.
        me.AskQuit();
        Assert.Equal("Success", ear.Keys(me, MenuKey.Select));
        Assert.False(me.TakeQuit());
    }

    // ------------------------------------------------------------ giving, rescue

    [Fact]
    public void TheGivingScreensKeysSoundAndTheRefusalsOfThePlayersOwnFailNotAnothersDoings()
    {
        var ear = new Ear();
        var me = At(Ship("g", false), Ship("h", true));
        me.ToggleTrade();
        Assert.NotNull(me.Trade);
        Assert.Equal("", ear.Hear(me));
        Assert.Equal("Move, Move, Move, Move, Move, Move, Success, -",
            ear.Keys(me, All.Append(MenuKey.Select).Append(MenuKey.Cancel).ToArray()));
        Assert.Null(me.Trade);
        // A gift refused by the host; and what others do, and gifts that went, in silence.
        me.TradeRefused(TradeRefusal.NoRoom);
        Assert.Equal("Failure", ear.Hear(me));
        me.RescueRefused(RescueRefusal.NoRoom);
        Assert.Equal("Failure", ear.Hear(me));
        me.ShowGift(new Gift("h", "g", 5, new int[8], 0));
        me.ShowBattleNotice(new BattleNotice(BattleNoticeKind.Revived, Other: "h"));
        me.Notify("Anything said");
        Assert.Equal("", ear.Hear(me));
        // T refused: over a menu, alone in the game.
        ear.Keys(me, MenuKey.Cancel);
        me.ToggleTrade();
        Assert.Equal("Failure", ear.Hear(me));
        var alone = At(Ship("g", false));
        alone.ToggleTrade();
        Assert.Equal("Failure", ear.Hear(alone));
        // The rescue screen, as the giving screen.
        me = At(Ship("g", false), Ship("w", false) with { Wrecked = true });
        me.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "w"));
        Assert.NotNull(me.Rescue);
        Assert.Equal("Move, Move, Move, Move, Move, Move, -", ear.Keys(me, All.Append(MenuKey.Cancel).ToArray()));
    }

    // ------------------------------------------------------------ meetings and talks

    [Fact]
    public void TheEncounterScreensChoiceAndTheRepliesSoundOnceEach()
    {
        var ear = new Ear();
        var me = At(Ship("g", false, Activity.Talk));
        var meeting = new MeetingView(3, MeetingStep.Encounter, "SPATHI_SHIP", new[] { new EnemyFleetShip("spathi", 30) });
        me.ShowMeeting(meeting);
        Assert.True(me.Meeting!.OffersChoice);
        // Held while the red alert plays: no key, no sound.
        me.EncounterHeld = true;
        Assert.Equal("-, -", ear.Keys(me, MenuKey.Down, MenuKey.Select));
        me.EncounterHeld = false;
        Assert.Equal("Move, Move, Move, Move, -, -, -", ear.Keys(me, All.Append(MenuKey.Cancel).ToArray()));
        Assert.Equal(EncounterEntry.Hail, me.EncounterCursor);   // left and right move it too, as DoMenuChooser's
        me.PressMenu(MenuKey.Right);
        Assert.Equal(EncounterEntry.Attack, me.EncounterCursor);
        me.PressMenu(MenuKey.Left);
        ear.Hear(me);
        Assert.Equal("Success, -, -", ear.Keys(me, MenuKey.Select, MenuKey.Select, MenuKey.Down));   // chosen: the screen waits

        // The replies: up, down and select; once said, nothing till the next set.
        me = At(Ship("g", false, Activity.Talk));
        var talk = new TalkView(VisitStep.Meeting, "spathi", new[] { "Hello" }, new[] { "Hi", "Bye" }, 5, "g", "");
        me.ShowTalk(talk);
        Assert.Equal("Move, Move, -, -, -, -, -", ear.Keys(me, All.Append(MenuKey.Cancel).ToArray()));
        Assert.Equal("Success, -, -", ear.Keys(me, MenuKey.Select, MenuKey.Select, MenuKey.Up));
        // Another player's replies: a watcher's keys do nothing.
        var watcher = At(Ship("g", false, Activity.Talk));
        watcher.ShowTalk(talk with { Replier = "h" });
        Assert.Equal("-, -", ear.Keys(watcher, MenuKey.Down, MenuKey.Select));
    }

    [ContentFact]
    public void TheCommunicationScreensOwnKeysSoundInItsSummaryAndAtTheClosingLinesTillTheyreReplayed()
    {
        var scripts = ConversationScripts.Load(DataDir);
        var d = scripts["starbas"].Description;
        var screen = TestContent.With(package =>
        {
            var sheets = new AnimationSheets(package);
            return new CommScreen(new AlienWindow(sheets, package, d, 1, 0), d, UqmFont.Load(package, d.Font),
                UqmFont.Load(package, "font.player"), UqmFont.Load(package, "font.tiny"), 0);
        });
        string Sounds(bool closing) => string.Join(" ", Enum.GetValues<MenuKey>().Where(k => screen.SoundOf(k, closing) is not null)
            .Select(k => $"{k}:{screen.SoundOf(k, closing)}"));
        const string pair = "Up:Move Down:Move Select:Success";
        screen.Show(new[] { "One line." }, "", new[] { "Yes", "No" }, 1, 0);
        Assert.True(screen.Talking);
        Assert.Equal(("", ""), (Sounds(false), Sounds(true)));   // TalkSegue's NONE
        screen.Press(MenuKey.Cancel);   // skipped
        Assert.False(screen.Talking);
        Assert.Equal("", Sounds(false));   // at the replies they're the session's
        screen.Press(MenuKey.Cancel);   // the summary: the pair in force stays
        Assert.True(screen.SummaryOpen);
        Assert.Equal(pair, Sounds(false));
        while (screen.SummaryOpen)
            screen.Press(MenuKey.Select);
        // The closing lines (none to reply to): the pair, also in the summary, until they're played again.
        screen.Show(new[] { "Goodbye." }, "", Array.Empty<string>(), 2, 0);
        Assert.Equal("", Sounds(true));
        screen.Press(MenuKey.Left);   // again while they play (the port's): TalkSegue still, the pair set after it
        screen.Press(MenuKey.Cancel);
        Assert.Equal(pair, Sounds(true));
        screen.Press(MenuKey.Cancel);
        Assert.Equal(pair, Sounds(true));
        while (screen.SummaryOpen)
            screen.Press(MenuKey.Select);
        screen.Press(MenuKey.Left);   // SelectReplay: TalkSegue's NONE stays
        screen.Press(MenuKey.Cancel);
        Assert.False(screen.Talking);
        Assert.Equal("", Sounds(true));
        // New lines: afresh.
        screen.Show(new[] { "Farewell." }, "", Array.Empty<string>(), 3, 0);
        screen.Press(MenuKey.Cancel);
        Assert.Equal(pair, Sounds(true));
    }

    // ------------------------------------------------------------ the starbase, the pick screen

    [Fact]
    public void TheStarbasesScreensSoundByTheirOwnPairsAndTheHostsRefusalsFail()
    {
        var ear = new Ear();
        var me = At(Ship("g", false, Activity.Starbase));
        Assert.Equal("-", ear.Keys(me, MenuKey.Down));   // its screen not come yet
        var view = new StarbaseView(StarbaseScreen.Menu, 0, 0, 0, false, 0, YardMode.Menu, ShipyardMenu.Flagship, "", 0);
        void Shows(StarbaseView v, string keys)
        {
            me.ShowStarbase(v);
            Assert.Equal(keys, ear.Keys(me, All.Append(MenuKey.Select).Append(MenuKey.Cancel).ToArray()));
        }
        const string menu = "Move, Move, Move, Move, -, -, Success, -";
        Shows(view, menu);
        Shows(view with { Screen = StarbaseScreen.Outfit, OutfitState = OutfitMenu.Fuel }, menu);
        Shows(view with { Screen = StarbaseScreen.Outfit, OutfitState = OutfitMenu.DoFuel }, "Move, Move, -, -, Move, Move, Success, Success");
        Shows(view with { Screen = StarbaseScreen.Shipyard, YardMode = YardMode.Build }, menu);
        Shows(view with { Screen = StarbaseScreen.Shipyard, YardMode = YardMode.Crew }, "Move, Move, -, -, -, -, Success, Success");
        Assert.Equal(8 * 5 + 1, me.TakeStarbaseKeys().Count);   // each key sent, whatever it sounds
        // The host's count of refusals going up; the commander busy with another; not the same said again.
        me.ShowStarbase(view with { Refusals = 1 });
        Assert.Equal("Failure", ear.Hear(me));
        me.ShowStarbase(view with { Refusals = 1, State = 1 });
        Assert.Equal("", ear.Hear(me));
        me.ShowStarbase(view with { Refusals = 2, State = 1, Busy = "h" });
        Assert.Equal(("Failure", "The commander is talking with h."), (ear.Hear(me), me.Notice));
        me.ShowStarbase(view with { Refusals = 2, State = 1, Busy = "h", OutfitItem = 5 });
        Assert.Equal("", ear.Hear(me));
        // A pause of the host's takes no key.
        me.Observe(World(Ship("g", false, Activity.Starbase)) with { HostPaused = true });
        Assert.Equal("-, -", ear.Keys(me, MenuKey.Down, MenuKey.Select));
        // A visit's first view isn't a refusal, however many were counted before.
        var later = At(Ship("g", false, Activity.Starbase));
        later.ShowStarbase(view with { Refusals = 4 });
        Assert.Equal("", ear.Hear(later));
    }

    private sealed class Pick : IPickShipScreen
    {
        public PickShipMenu? Menu { get; init; }
        public PickLit? Lit => null;
        public PickOutcome Next { get; set; }
        public PickOutcome Press(MenuKey key) => Next;
    }

    [Fact]
    public void ThePickScreenPlaysItsOwnSoundsAsTheCursorMovesOrAShipIsTaken()
    {
        var ear = new Ear();
        var pick = new Pick { Menu = (PickShipMenu)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(PickShipMenu)) };
        var me = At(Ship("h", true, Activity.Battle));
        me.PickScreen = pick;
        Assert.True(me.Picking);
        Assert.Equal("-, -", ear.Keys(me, MenuKey.Select, MenuKey.Cancel));   // no ship there to take
        pick.Next = PickOutcome.Moved;
        Assert.Equal("Move", ear.Keys(me, MenuKey.Left));
        pick.Next = PickOutcome.Chosen;
        Assert.Equal("Success", ear.Keys(me, MenuKey.Select));
    }

    // ------------------------------------------------------------ the star map

    [ContentFact]
    public void TheStarMapsSearchSoundsAndItsFailuresNotItsCursorsNorTheWalks()
    {
        var ear = new Ear();
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems, TestContent.Shapes);
        var names = TestContent.With(p => Names.Load(p));
        world.PutInSystem("host", Sol);
        world.PutInHyperspace("host");
        var me = new PlayerSession(Systems, names, "host", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(world.Snapshot());
        void Run(int frames)
        {
            for (int i = 0; i < frames; ++i)
                me.Advance(1.0 / 60);
        }
        string Tap(string key)
        {
            me.StarMapKeyDown(MenuKeyBindings.Of(key));
            Run(4);
            me.StarMapKeyUp(MenuKeyBindings.Of(key));
            Run(4);
            return ear.Hear(me);
        }
        Assert.Equal("-, Success", ear.Keys(me, MenuKey.Cancel, MenuKey.Select));
        Assert.True(me.StarMapOpen);
        Assert.True(me.StarMap!.Walking);
        Assert.Equal("", Tap("Return"));   // the key cuts the walk short, in silence
        Assert.False(me.StarMap.Walking);
        Assert.Equal("", Tap("Right"));    // the cursor's keys and Enter: MENU_SOUND_NONE
        Assert.Equal("", Tap("Return"));
        Assert.NotEmpty(me.TakeStarMapMessages());
        Assert.Equal("", Tap("/"));        // the search opens
        Assert.True(me.StarMap.Screen.Searching);
        Assert.Equal("Move", Tap("Left"));
        me.StarMapType("zzzzqq");
        Run(4);
        ear.Hear(me);
        Assert.Contains("Failure", Tap("Tab"));    // nothing matches
        Assert.Equal("Success", Tap("Return"));
        Assert.False(me.StarMap.Screen.Searching);
        Assert.Equal("", Tap("Escape"));
        Assert.False(me.StarMapOpen);
    }

    // ------------------------------------------------------------ between games

    private static MainMenu AtMenu()
    {
        var menu = MainMenu.AtStart();
        Assert.Equal(MainMenuPress.Closed, menu.Press(MenuKey.Select));   // the title
        for (int i = 0; i < 1000 && menu.Phase != MainMenuPhase.Menu; ++i)
        {
            menu.Press(MenuKey.Down);   // nothing while it fades
            menu.Advance(35);
        }
        Assert.Empty(menu.TakeSounds());
        return menu;
    }

    private static string Keys(Ear ear, MainMenu menu, params MenuKey[] keys) => string.Join(", ", keys.Select(k =>
    {
        menu.Press(k);
        return ear.Hear(menu.TakeSounds()) is { Length: > 0 } s ? s : "-";
    }));

    [Fact]
    public void TheMainMenuItsChoiceItsPopupAndTheHostScreenSoundAsUqms()
    {
        var ear = new Ear();
        var menu = AtMenu();
        Assert.Equal("Move, Move, -, -, -, -, -", Keys(ear, menu, All.Append(MenuKey.Cancel).ToArray()));
        // New Game's choice, the port's box: any menu's pair.
        Assert.Equal(MainMenuItem.NewGame, menu.Selected);
        Assert.Equal("Success, Move, Move, -", Keys(ear, menu, MenuKey.Select, MenuKey.Left, MenuKey.Down, MenuKey.Cancel));
        // A popup: DoPopupWindow's NONE.
        Assert.Equal("Move, Move", Keys(ear, menu, MenuKey.Down, MenuKey.Down));
        menu.Tell("Not saved.");
        Assert.Equal("-, -", Keys(ear, menu, MenuKey.Down, MenuKey.Select));
        Assert.Equal(MainMenuBox.None, menu.Box);
        // New Game, Host: the fade and the host screen, silent.
        Assert.Equal("Move, Move, Success, Success", Keys(ear, menu, MenuKey.Up, MenuKey.Up, MenuKey.Select, MenuKey.Select));
        menu.Advance(MainMenu.FadeTicks);
        Assert.Equal(MainMenuPhase.Host, menu.Phase);
        menu.Hosting = new HostScreen(1, null, Array.Empty<string>(), false);
        Assert.Equal("-, -", Keys(ear, menu, MenuKey.Down, MenuKey.Select));
        Assert.Equal(MainMenuPhase.Done, menu.Phase);
    }

    [Fact]
    public void SetupAndTheJoinScreenSoundTheirLinesATextEntryItsSelectAndItsRefusals()
    {
        var ear = new Ear();
        var menu = AtMenu();
        menu.NewSetup = () => new SetupScreen(new ClientSettings(), "sys");
        while (menu.Selected != MainMenuItem.Setup)
            menu.Press(MenuKey.Down);
        menu.TakeSounds();
        // The Sound page (stage 6c item 9): its sliders' and choices' arrows and Enter, whether or not they do anything.
        Assert.Equal("Success, Move, -, Move, Success", Keys(ear, menu, MenuKey.Select, MenuKey.Left, MenuKey.PageUp, MenuKey.Down, MenuKey.Select));
        Assert.Equal((SetupPage.Sound, SetupLine.MusicVolume), (menu.Setup!.Page, menu.Setup.Focus));
        Assert.Equal("Move, Move, Success, Move, Move, Move, Move, Success", Keys(ear, menu, MenuKey.Left, MenuKey.Right, MenuKey.Select,
            MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Right, MenuKey.Select));
        Assert.True(menu.Setup.Settings.PositionalSound);
        Assert.Equal("-, Move, Success", Keys(ear, menu, MenuKey.Cancel, MenuKey.Down, MenuKey.Select));
        Assert.Equal(SetupPage.Controls, menu.Setup!.Page);
        // A control's slot waiting for its key: none.
        Assert.Equal("Success, -, -", Keys(ear, menu, MenuKey.Select, MenuKey.Down, MenuKey.Select));
        Assert.Equal(SetupState.Binding, menu.Setup.State);
        menu.BindSetup("F1");   // the game's own key, refused in a popup, whose keys have none
        Assert.Equal(SetupState.Message, menu.Setup.State);
        Assert.Equal("-, -, -", Keys(ear, menu, MenuKey.Down, MenuKey.Select, MenuKey.Cancel));   // the last: back to the first page
        Assert.Equal(SetupPage.Main, menu.Setup.Page);
        Assert.Equal("Move, Success, Success", Keys(ear, menu, MenuKey.Down, MenuKey.Select, MenuKey.Select));
        Assert.Equal((SetupState.Editing, SetupLine.Name), (menu.Setup.State, menu.Setup.Focus));
        Assert.Equal("-, -", Keys(ear, menu, MenuKey.Left, MenuKey.PageDown));
        menu.PressSetup(null, new string('x', SetupScreen.MaxSize + 1));   // two past the buffer (its NUL one of them)
        Assert.Equal("Failure Failure", ear.Hear(menu.TakeSounds()));
        menu.PressSetup(TextKey.Backspace);
        Assert.Equal("", ear.Hear(menu.TakeSounds()));
        Assert.Equal("Success, Move", Keys(ear, menu, MenuKey.Select, MenuKey.Up));

        menu = AtMenu();
        Assert.Equal("Success, Move, Success", Keys(ear, menu, MenuKey.Select, MenuKey.Right, MenuKey.Select));
        Assert.NotNull(menu.Join);
        Assert.Equal("Move, Move, Move, Move", Keys(ear, menu, MenuKey.Down, MenuKey.Up, MenuKey.Left, MenuKey.Right));
        Assert.Equal("Success, -", Keys(ear, menu, MenuKey.Select, MenuKey.Up));
        menu.PressJoin(null, new string('y', JoinScreen.MaxSize));
        Assert.Equal("Failure", ear.Hear(menu.TakeSounds()));
        Assert.Equal("-", Keys(ear, menu, MenuKey.Cancel));
        // Connect with no address: its popup, silent.
        Assert.Equal("Move, Move, Move, Success, -, -", Keys(ear, menu, MenuKey.Down, MenuKey.Down, MenuKey.Down, MenuKey.Select, MenuKey.Down, MenuKey.Select));
        Assert.Equal(JoinState.Lines, menu.Join!.State);
    }

    [Fact]
    public void TheSaveListsKeysMoveItsSelectSoundsByWhatItDoesANameByItsListsPair()
    {
        var ear = new Ear();
        var save = new SaveSummary("game", "old", null, new List<string> { "Host" }, SaveActivity.Hyperspace, null, null, null, 0, 0, null, null,
            50, 1000, 0, 1, new int[8], 0, new ModulesState(new byte[11], new byte[8], new byte[16], 0), 0,
            new List<string>(), new List<int>(), 0, 2155, 3, 4);
        var slots = new SaveSummary?[SaveSlots.SlotCount];
        slots[1] = save;
        string Of(SaveScreen s, SaveKey? key, string? typed = null)
        {
            s.Press(key, typed);
            return ear.Hear(s.Sounds);
        }
        var load = new SaveScreen(false, SavePick.Slot(0), slots, null, null);
        Assert.Equal("Failure", Of(load, SaveKey.Select));   // an empty slot
        Assert.All(new[] { SaveKey.Up, SaveKey.Down, SaveKey.Left, SaveKey.Right, SaveKey.PageUp, SaveKey.PageDown }, k => Assert.Equal("Move", Of(load, k)));
        Assert.Equal("", Of(load, SaveKey.Home));
        while (load.Cursor != SavePick.Slot(1))
            load.Press(SaveKey.Down);
        Assert.Equal("Success", Of(load, SaveKey.Select));
        Assert.Equal("", Of(load, SaveKey.Down));   // "Loading . . ."
        load.Loaded(false);
        Assert.Equal("", Of(load, SaveKey.Escape));

        var saving = new SaveScreen(true, SavePick.Slot(1), slots, null, null);
        Assert.Equal("Success", Of(saving, SaveKey.Select));
        Assert.Equal(SaveScreenState.Naming, saving.State);
        Assert.Equal("Move", Of(saving, SaveKey.Left));   // the list's pair still
        Assert.Equal("", Of(saving, SaveKey.Backspace));
        Assert.Equal("", Of(saving, null, "b"));
        Assert.Equal("Failure", Of(saving, null, new string('c', SaveScreen.NameSize - 3)));   // "old" with one more than fits
        Assert.Equal("", Of(saving, SaveKey.Escape));
        // A naming given up or done leaves the arrows and select (gameopt.c:524): the page keys move in silence from
        // then on, in the next naming too, though they still move the cursor.
        string Pages() => Of(saving, SaveKey.PageUp) + Of(saving, SaveKey.PageDown) + Of(saving, SaveKey.Down) + Of(saving, SaveKey.Up);
        Assert.Equal("MoveMove", Pages());
        Assert.NotEqual(SavePick.Slot(1), saving.Cursor);
        Assert.Equal("Success", Of(saving, SaveKey.Select));
        Assert.Equal(("", "Move"), (Of(saving, SaveKey.PageUp), Of(saving, SaveKey.Left)));
        Assert.Equal("Success", Of(saving, SaveKey.Select));   // the name taken

        // The same for a first naming whose save fails.
        saving = new SaveScreen(true, SavePick.Slot(1), slots, null, null);
        Assert.Equal("MoveMoveMoveMove", Pages());
        saving.Press(SaveKey.Select);
        Assert.Equal("Move", Of(saving, SaveKey.PageUp));   // its own naming: the list's pair still
        Assert.Equal("Success", Of(saving, SaveKey.Select));
        saving.Saved(false);
        Assert.Equal("", Of(saving, SaveKey.Down));   // "Unable to save game!": any key
        Assert.Equal(SaveScreenState.List, saving.State);
        Assert.Equal("MoveMove", Pages());
        // A screen opened again starts afresh.
        saving = new SaveScreen(true, SavePick.Slot(1), slots, null, null);
        Assert.Equal("Move", Of(saving, SaveKey.PageDown));
    }

    // ------------------------------------------------------------ the lander

    [ContentFact]
    public void ALandersSoundsReachItsOwnPlayerAloneFromTheSnapshotsItsReturnToo()
    {
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems, TestContent.Shapes);
        Assert.Equal(JoinResult.Joined, world.Join("guest", "Guest"));
        world.UndockShown("guest");
        // Roto-Dendrons grow here: harmless and rooted.
        var place = new WorldId(46, 1);
        world.PutInOrbit("host", place.Star, place.Planet);
        world.PutInOrbit("guest", place.Star, place.Planet);
        var (host, guest) = (new HeardSounds(), new HeardSounds());
        List<string> atHost = new(), atGuest = new();
        void Run(int frames, Func<string, ShipInput>? keys = null)
        {
            for (int i = 0; i < frames; ++i)
            {
                foreach (var p in world.Players)
                    world.SubmitInput(p.Id, world.Frame + 1, keys?.Invoke(p.Id) ?? ShipInput.None);
                world.Step();
                // As each client is sent it.
                foreach (var (id, heard, list) in new[] { ("host", host, atHost), ("guest", guest, atGuest) })
                {
                    var w = new WireWriter();
                    SnapshotCodec.Encode(w, world.Snapshot(), null, id);
                    heard.Observe(SnapshotCodec.SurfaceSeen(SnapshotCodec.Decode(w.Written), id), id);
                    list.AddRange(heard.Take().Select(c => c.Lander.ToString()));
                }
            }
        }
        Assert.Equal(DispatchRefusal.None, world.Dispatch("host", 484, 148));
        Run(2);
        Assert.Empty(atHost);   // the crew boarding first (AnimateLanderWarmup)
        while (world.Host.Ship.Lander!.Phase == LanderPhase.Launching)
            Run(1);
        Assert.Equal(new[] { "Departs" }, atHost);
        Assert.Empty(atGuest);
        Assert.Equal(DispatchRefusal.None, world.Dispatch("guest", 100, 100));
        while (world.Players.Any(p => p.Ship.Lander!.Phase != LanderPhase.Ground))
            Run(1);
        Assert.Equal("Departs", atGuest[0]);   // then any hazards round it
        Assert.Equal((1, 1), (atHost.Count(s => s == "Departs"), atGuest.Count(s => s == "Departs")));
        // The guest fires: theirs alone. Then a bolt of theirs on a creature, and the canned creature's: theirs too, though
        // the host's lander is the first on the surface.
        atHost.Clear();
        atGuest.Clear();
        var surface = world.SurfaceOf(place)!;
        var theirs = world.Find("guest")!.Ship.Lander!;
        var creature = surface.Elements.First(e => e.Kind == SurfaceElementKind.Creature);
        creature.HitPoints = 3;   // for a hit that doesn't can it
        for (int i = 0; i < 400 && !atGuest.Contains("LifeformCanned"); ++i)
        {
            if (theirs.Facing == 0)
                theirs.PlaceForTest(creature.X, creature.Y + 20);   // below it, facing up
            Run(1, id => id != "guest" ? ShipInput.None : theirs.Facing == 0 ? ShipInput.Fire : ShipInput.Left);
        }
        Assert.Equal(3, atGuest.Count(s => s == "Hits"));
        Assert.True(atGuest.Count(s => s == "Shoots") >= 3);
        Assert.Equal(1, atGuest.Count(s => s == "LifeformCanned"));
        Assert.True(atGuest.IndexOf("LifeformCanned") > atGuest.LastIndexOf("Hits"));
        Assert.DoesNotContain(atHost, s => s is "Shoots" or "Hits" or "LifeformCanned");
        // The take-off: heard as it starts.
        atHost.Clear();
        Run(1, id => id == "host" ? ShipInput.TakeOff : ShipInput.None);
        Run(80);
        Assert.Null(world.Host.Ship.Lander);
        Assert.Equal(1, atHost.Count(s => s == "Returns"));
        Assert.DoesNotContain("Returns", atGuest);
    }
}
