// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Crateris.Core.Combat;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Starbase;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using Godot;

namespace Crateris.Game;

/// <summary>
/// The Godot node that wires the game up. What the game does is decided
/// without Godot: the host's side by a <see cref="HostSession"/> (the world,
/// guests, input, saves), the local player's by a <see cref="PlayerSession"/>
/// (keys or script, the orbit menus, the screen to show, the status text).
/// This node reads keys, moves messages over Godot's MultiplayerAPI and
/// ENet, reads and writes files, opens the content, and gives the views
/// what to draw. The host steps its world 24 times a second and sends a
/// snapshot to all clients every frame; guests only send input and draw.
/// </summary>
public partial class Main : Node2D
{
    private Options _options = null!;
    private bool _running;   // false once quitting (a bad command line, no content, Finish): the frame methods stop
    private string _playerId = "";
    private string _name = "";
    private SaveSlots _saves = null!;
    private bool _savesNothing;
    private string _dataDir = "";
    private readonly List<string> _log = new();
    private long _frames;
    private double _saveTimer;

    private HostSession? _host;
    private PlayerSession? _player;
    private Protocol.Welcome? _welcome;
    private int _inputDelay;

    // A guest is connected from an accepted welcome until the connection fails or the host leaves.
    private bool _connected;
    // Where a guest's game connects: --join's, or the main menu's join screen's (stage 6a item 6).
    private JoinTarget? _joinTarget;
    private string? _failure;        // the first failure, kept on the screen (Fail)
    private bool _failing;           // quitting after a failure, in a moment
    private bool _quitWhenLetGo;     // a refused client quitting a second after the host lets it go (Fail)
    private bool _finished;
    private long _firstJoinFrame = -1;
    private string _status = "";

    private HyperspaceView _view = null!;
    private SystemView _systemView = null!;
    private OrbitView _orbitView = null!;
    private PlanetsideView _planetsideView = null!;
    private StarMapView _starMapView = null!;   // the star map over the space window (stage 6b item 7)
    private Func<string, bool>? _mapMessageFits;   // the map's message box's width check (StarMapText.MessageFits), headless too
    private ReportView _reportView = null!;
    // Whether the report up was started on the system screen (Procyon's starbase's): only such a one shows there.
    private bool _reportOnSystem;
    private CommView _commView = null!;
    private EncounterView _encounterView = null!;
    private SellingView _sellingView = null!;
    private GivingView _givingView = null!;
    private DevicesView _devicesView = null!;
    private FlightMenuView _flightMenuView = null!;   // the hyperspace and system menus (stage 3c item 8)
    private SisBoxesView _sisBoxesView = null!;   // the title, message and status boxes in flight (stage 6b item 6)
    private OscilloscopeView _scopeView = null!;   // the oscilloscope in the radar's box, in a talk (stage 6c item 8)
    private RadarView _radarView = null!;   // the radar in the status area, in hyperspace and QuasiSpace (stage 6b item 8)
    private GameMenuView _gameMenuView = null!;   // the game menu and "Really Quit?" (stage 6a item 3)
    private OrbitScreenText? _nameText;   // UQM's menus' words and fonts, the Settings' names measured in them (stage 6a item 8)
    private readonly SaveScreenKeys _nameKeys = new();   // the Settings' name's keyboard (stage 6a item 8)
    private ColorRect _flashRect = null!;   // the Sun Device's white flash (stage 3c item 8)
    private StarbaseScreenView _starbaseView = null!;
    private BattleScreenView _battleView = null!;
    private RescueView _rescueView = null!;
    private GameOverView _gameOverView = null!;
    private EndingView _endingView = null!;
    private CreditsView _creditsView = null!;   // the credits and the out-takes, after the ending (the endgame plan's item 10)
    private EndingView _introView = null!;   // the intro (the endgame plan's item 9)
    private bool _introJoinAsked;   // a guest has said its intro is over and waits for the welcome of its join
    private bool _rejoiningLoad;   // a guest told of the host's load in the session, waiting for the welcome of its rejoin
    private Label _hud = null!;
    private Label _paused = null!;
    // The whole screen's fade to black and back (a time skip's, a talk's fade-in: stage 3c item 2).
    private ColorRect _fadeRect = null!;
    private HypnosisLogView _logView = null!;
    private ScreenFade _fade = new();
    private FlightPanelView _panelView = null!;   // UQM's frame and status area, beneath the space window's views
    private MessageStrip _strip = null!;   // the port's own messages, at the window's foot
    private SystemCatalog _systems = null!;

    // What the game reads from the UQM content package (checked as the
    // official one), and the screens that get it on first run and show its notice.
    private Names _names = null!;
    private ContactShapes _shapes = null!;
    private ShipDescriptions _ships = null!;
    private BattleKit _battleKit = null!;
    private TalkLibrary? _talks;
    private readonly Dictionary<string, IReadOnlyList<string>> _reportTexts = new();
    private FirstRunScreen? _firstRun;
    private ContentErrorScreen? _contentError;
    private SaveErrorScreen? _saveError;
    private AboutScreen _about = null!;
    // Keys that went down into the about screen or the lander report: the game's keys wait for each to come up.
    private readonly TakenKeys _taken = new();
    private CanvasLayer _screens = null!;

    private static bool Headless => DisplayServer.GetName() == "headless";

    public override void _Ready()
    {
        try
        {
            _options = Options.Parse(OS.GetCmdlineUserArgs());
        }
        catch (Exception e)
        {
            GD.PrintErr($"Bad command line: {e.Message}");
            Quit(2);
            return;
        }

        _running = true;
        _dataDir = DataDirectory();
        try
        {
            _systems = SystemCatalog.Load(_dataDir);
            _ships = ShipDescriptions.Load(_dataDir);
        }
        catch (Exception e)
        {
            // Nothing is built yet: no frame runs, and the screen saying why is the only one (audit finding F74).
            _running = false;
            CantStart(DataFault(e), new CanvasLayer { Layer = 10 });
            return;
        }
        // The backdrop covers the window as it is (audit finding F38). A control under this Node2D would be laid out on
        // its empty rect, so it sits on a layer of its own, below everything, laid out on the viewport.
        var backdropLayer = new CanvasLayer { Layer = -1 };
        AddChild(backdropLayer);
        var backdrop = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        backdropLayer.AddChild(backdrop);
        // UQM's screen, filling the window: its frame and status area, and over it the space window's views.
        SisScreen.DebugText = _options.DebugText;
        var systemScreenAt = SisScreen.SpaceAt;
        var statusOrigin = SisScreen.StatusAt;
        _panelView = new FlightPanelView(() => _starbaseView.NewStatusArea(YardRace), race => _systems.StoryRules?.RaceIndex(race) ?? -1)
        {
            Visible = false,
        };
        AddChild(_panelView);
        _view = new HyperspaceView(_systems.Map) { Position = systemScreenAt };
        AddChild(_view);
        _systemView = new SystemView(_systems) { Position = systemScreenAt, Visible = false };
        AddChild(_systemView);
        _orbitView = new OrbitView(_systems) { Position = systemScreenAt, Visible = false };
        AddChild(_orbitView);
        _planetsideView = new PlanetsideView(_systems) { Position = systemScreenAt, Visible = false };
        AddChild(_planetsideView);
        // The star map over the space window (stage 6b item 7), under the menus and the boxes.
        _starMapView = new StarMapView { Position = systemScreenAt, Visible = false, Player = () => _player };
        AddChild(_starMapView);
        // The hyperspace and system menus, over those views (stage 3c item 8).
        _flightMenuView = new FlightMenuView { Position = systemScreenAt, Visible = false };
        AddChild(_flightMenuView);
        // The lander report, typed into the scan map's area of the planet-side and orbit views (and of the system
        // view, Procyon's starbase's).
        _reportView = new ReportView
        {
            Position = systemScreenAt + new Vector2(0, (IpGeometry.ScreenHeight - SurfaceMap.Height) * SisScreen.Scale),
            Visible = false,
        };
        _reportView.Failed += text => _player?.Notify(text, PlayerSession.ReportSeconds);
        _reportView.Clicked += () => _player?.Heard.ReportClick();
        AddChild(_reportView);
        _commView = new CommView { Position = systemScreenAt, Visible = false };
        _commView.Paged += (round, lines, page) =>
        {
            if (_host != null)
                _host.PageTalk(_host.HostId, round, lines, page);
            else if (_connected)
                RpcId(1, MethodName.PageTalk, round, lines, (int)page);
        };
        AddChild(_commView);
        // The encounter screen and the battle-won screen, in the same place (stage 3b-1 item 11).
        _encounterView = new EncounterView { Position = systemScreenAt, Visible = false };
        AddChild(_encounterView);
        // The SIS boxes above the system screen and in the status area, in hyperspace, systems and orbit (stage 6b item 6).
        _sisBoxesView = new SisBoxesView(_systems.Map)
        {
            Visible = false,
            // The star map's readout while the player's map is open (stage 6b item 7).
            MapReadout = () => _player?.StarMapReadout is { } r ? new StarMapReadout(r.Title, r.Message, r.Status, r.Flashing) : null,
        };
        AddChild(_sisBoxesView);
        // The radar in its box in the status area, where the flight menu's box is (stage 6b item 8).
        _radarView = new RadarView(_systems.Map)
        {
            Position = statusOrigin + new Vector2(SisScreen.RadarX, SisScreen.RadarY) * SisScreen.Scale,
            Visible = false,
        };
        AddChild(_radarView);
        // The oscilloscope in the same box during a talk (stage 6c item 8).
        _scopeView = new OscilloscopeView
        {
            Position = _radarView.Position,
            Visible = false,
        };
        AddChild(_scopeView);
        // The minerals' count-down, in the status area where the orbit screen's cargo display goes.
        _sellingView = new SellingView
        {
            Position = statusOrigin + new Vector2(MineralSelling.Area.X - UqmCanvas.SpaceWidth, MineralSelling.Area.Y) * SisScreen.Scale,
            Visible = false,
        };
        AddChild(_sellingView);
        // UQM's whole screen.
        _starbaseView = new StarbaseScreenView
        {
            Position = SisScreen.ScreenAt,
            Visible = false,
        };
        _starbaseView.Lost += () =>
        {
            if (_host != null)
                _host.World.RedrawStarbase(_host.HostId);
            else if (_connected)
                RpcId(1, MethodName.StarbaseRedraw);
        };
        AddChild(_starbaseView);
        // The battle (stage 4a item 12): UQM's whole screen, where the starbase's goes.
        _battleView = new BattleScreenView { Position = _starbaseView.Position, Visible = false };
        AddChild(_battleView);
        // The giving screen, in the status area where the cargo display goes, over every view.
        _givingView = new GivingView
        {
            Position = statusOrigin + new Vector2(GivingScreen.Area.X - UqmCanvas.SpaceWidth, GivingScreen.Area.Y) * SisScreen.Scale,
            Visible = false,
        };
        AddChild(_givingView);
        // The rescue screen, where the giving screen goes.
        _rescueView = new RescueView
        {
            Position = statusOrigin + new Vector2(RescueDrawing.Area.X - UqmCanvas.SpaceWidth, RescueDrawing.Area.Y) * SisScreen.Scale,
            Visible = false,
        };
        AddChild(_rescueView);
        // The Manifest's Devices list, in the status area where the cargo display goes, over the orbit view.
        _devicesView = new DevicesView
        {
            Position = statusOrigin + new Vector2(DevicesDisplay.Area.X - UqmCanvas.SpaceWidth, DevicesDisplay.Area.Y) * SisScreen.Scale,
            Visible = false,
        };
        AddChild(_devicesView);
        MakeSaveView(systemScreenAt);   // over the other views
        var layer = new CanvasLayer();
        AddChild(layer);
        _strip = new MessageStrip { Visible = false };
        layer.AddChild(_strip);
        // The debug text (F3, --debug-text), over the space window; long lines wrap.
        _hud = new Label
        {
            Position = systemScreenAt + new Vector2(8, 80),
            Size = new Vector2(330, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Visible = false,
        };
        _hud.AddThemeFontSizeOverride("font_size", 13);
        _hud.AddThemeStyleboxOverride("normal", new StyleBoxFlat
        {
            BgColor = new Color(0, 0, 0, 0.7f), ContentMarginLeft = 6, ContentMarginRight = 6, ContentMarginTop = 4, ContentMarginBottom = 4,
        });
        _hud.AddThemeColorOverride("font_color", Colors.White);
        layer.AddChild(_hud);
        // The host's pause (stage 4a item 10), shown to every player over every screen.
        var pauseLayer = new CanvasLayer { Layer = 100 };
        AddChild(pauseLayer);
        _paused = new Label
        {
            Text = "PAUSED",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = false,
        };
        _paused.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _paused.AddThemeFontSizeOverride("font_size", 48);
        _paused.AddThemeColorOverride("font_color", Colors.White);
        _paused.AddThemeColorOverride("font_outline_color", Colors.Black);
        _paused.AddThemeConstantOverride("outline_size", 12);
        pauseLayer.AddChild(_paused);
        // A story pause's time skip fading every screen to black, and a talk's screen fading in after it
        // (stage 3c item 2): over every screen, under the game over's and the pause's.
        var fadeLayer = new CanvasLayer { Layer = 40 };
        AddChild(fadeLayer);
        _fadeRect = new ColorRect { Color = new Color(0, 0, 0, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _fadeRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        fadeLayer.AddChild(_fadeRect);
        // The Sun Device's flash (stage 3c item 8), over the fade: the user's screen alone.
        _flashRect = new ColorRect { Color = new Color(1, 1, 1, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        _flashRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        fadeLayer.AddChild(_flashRect);
        // The hypnotised player's captain's log (stage 3c item 10), over the fade that took them there.
        var logLayer = new CanvasLayer { Layer = 45 };
        AddChild(logLayer);
        _logView = new HypnosisLogView { Visible = false };
        logLayer.AddChild(_logView);
        // The game over (stage 4a item 12), over every screen but the pause's.
        var gameOverLayer = new CanvasLayer { Layer = 50 };
        AddChild(gameOverLayer);
        _gameOverView = new GameOverView { Visible = false };
        gameOverLayer.AddChild(_gameOverView);
        // The victory's ending (the endgame plan's item 7), over the game over's words until it has played.
        var endingLayer = new CanvasLayer { Layer = 55 };
        AddChild(endingLayer);
        _endingView = new EndingView { Visible = false, Drawing = !Headless, Log = Log };
        endingLayer.AddChild(_endingView);
        _creditsView = new CreditsView { Visible = false, Drawing = !Headless, Log = Log, Speed = _options.CreditsSpeed };
        endingLayer.AddChild(_creditsView);
        // The intro (the endgame plan's item 9): at a new game on the host's screen, and on a guest's first join on
        // theirs, over every screen but the game's end, which takes over from it.
        var introLayer = new CanvasLayer { Layer = 54 };
        AddChild(introLayer);
        _introView = new EndingView { Visible = false, Drawing = !Headless, Log = Log, Label = "Intro" };
        introLayer.AddChild(_introView);
        // The game menu and "Really Quit?" (stage 6a item 3): over every screen (F10 asks anywhere), under the pause's.
        var menuLayer = new CanvasLayer { Layer = 90 };
        AddChild(menuLayer);
        _gameMenuView = new GameMenuView { Visible = false };
        menuLayer.AddChild(_gameMenuView);
        // The title and the main menu (stage 6a item 5): over the game's views and status lines, under the content
        // screens and the about screen (F1 opens it at the menu too), the credits (its idle credits) and the game's end.
        var mainMenuLayer = new CanvasLayer { Layer = 5 };
        AddChild(mainMenuLayer);
        _menuView = new MainMenuView { Visible = false, Drawing = !Headless };
        mainMenuLayer.AddChild(_menuView);
        // Super Melee's screen (stage 6d item 7), under the menu, which fades it out as it's left.
        var meleeLayer = new CanvasLayer { Layer = 4 };
        AddChild(meleeLayer);
        _meleeView = new MeleeView { Visible = false };
        meleeLayer.AddChild(_meleeView);

        _screens = new CanvasLayer { Layer = 10 };
        AddChild(_screens);
        _about = new AboutScreen(ProjectSettings.GlobalizePath("user://")) { Visible = _options.ShowAbout };
        _screens.AddChild(_about);

        // The client's settings (stage 6a item 7): the window, the keys, the name, id, port and UPnP, the command line's
        // --name, --id, --port and --no-upnp holding over them for the run.
        LoadSettings(pauseLayer);
        _name = _options.Name ?? _settings.Name ?? SystemName();
        _playerId = _ownPlayerId = SettingsPlayerId();
        // The saves' folder (stage 6a item 1): the slots and each game's autosave.
        _saves = new SaveSlots(_options.SavesPath ?? ProjectSettings.GlobalizePath("user://saves"));
        ConnectNetworkSignals();

        PrepareContent();
    }

    // ---------------------------------------------------------- content

    /// <summary>
    /// Finds and checks the content package, then starts the game. Hosting
    /// and joining need it (content stage, decision 4): without it a window
    /// shows the first-run screen, and a headless run stops and says how to
    /// give it one.
    /// </summary>
    private void PrepareContent()
    {
        string userFolder = ProjectSettings.GlobalizePath("user://");
        string stored = ContentLocation.StoredPackage(userFolder);
        string? problem = null;
        ContentPackage? found = null;
        try
        {
            if (ContentLocation.Find(_options.ContentPath, userFolder) is { } path)
            {
                found = ContentPackage.Open(path);
                Log($"Content: {path}");
                LoadAddons(found, userFolder);
            }
        }
        catch (ContentPackageException e)
        {
            problem = e.Message;
        }
        if (found != null)
        {
            if (UseContent(found))
                BeginProgram();
            return;
        }

        string why = problem ?? "The UQM 0.8.0 content isn't here yet.";
        if (Headless)
        {
            GD.PrintErr($"{why} Give it with --content PATH or {ContentLocation.EnvironmentVariable}, " +
                $"or start the game once with a window to download it.");
            Quit(3);
            return;
        }
        Log(why);
        _firstRun = new FirstRunScreen(stored, problem, userFolder);
        _firstRun.Installed += path =>
        {
            if (_firstRun is null)
                return;   // already started
            ContentPackage installed;
            try
            {
                // The installer has just checked the file's hash.
                installed = ContentPackage.Open(path, expectedSha256: null);
            }
            catch (ContentPackageException e)
            {
                GD.PrintErr(e.Message);
                _firstRun!.ShowFailure(e.Message);
                return;
            }
            Log($"Content installed: {path}");
            LoadAddons(installed, userFolder);
            _firstRun!.QueueFree();
            _firstRun = null;
            if (UseContent(installed))
                BeginProgram();
        };
        _screens.AddChild(_firstRun);
        AboutOnTop();
        foreach (string addon in _options.FirstRunTick)
            _firstRun.Tick(addon);
        if (_options.FirstRunUse is { } file)
            _firstRun.Choose(file);
    }

    /// <summary>
    /// Reads what the game needs from the opened, checked package: the
    /// names and the shapes that decide contact always, and with a window
    /// what the views draw (a headless server or guest draws nothing). The
    /// package is the official one, so a failure here is a fault (in the
    /// engine, or reading the file), not a wrong file: it's shown, with no
    /// offer to download the same file again, and the game doesn't start.
    /// </summary>
    private bool UseContent(ContentPackage content)
    {
        try
        {
            var sheets = new AnimationSheets(content);   // decoded once, for the shapes and the sprites
            _endingView.UseContent(content, sheets);   // the ending runs headless too (drawing nothing)
            _introView.UseContent(content, sheets);   // the intro too
            _saveView.UseContent(content, sheets);   // the save/load screen too (a testing run's saves)
            _menuView.UseContent(content, sheets);   // the title and the main menu (stage 6a item 5; drawing nothing headless)
            _names = Names.Load(content);
            _nameText = OrbitScreenText.Load(content);   // the Settings' names measured in UQM's fonts, headless too (stage 6a item 8)
            _mapMessageFits = StarMapText.MessageFits(UqmFont.Load(content, "font.tiny"));   // the map's search, headless too (6b item 7)
            _shapes = ContactShapes.Load(sheets);
            // The battle's shapes, for every ship a battle can have and every planet, headless too.
            var planetTypes = _systems.Generator.Types;
            var battleShapes = BattleShapes.Load(sheets, BattleKit.Fighters(_ships), planetTypes);
            _battleKit = BattleKit.Load(_dataDir, _ships,
                new ContentBattleGraphics(new BattleSheets(sheets, battleShapes), planetTypes));
            var scripts = ConversationScripts.Load(_dataDir);
            _talks = TalkLibrary.Load(content, scripts);
            _creditsView.UseContent(content, sheets, scripts, _talks, _systems.StoryRules);   // headless too (drawing nothing)
            var reports = Crateris.Core.Story.StoryWorlds.Reports.ToList();
            if (_options.ShowReport is { } shown && !reports.Contains(shown.Resource))
                reports.Add(shown.Resource);
            foreach (string report in reports)
            {
                var table = StringTable.Load(content, report);
                _reportTexts[report] = Enumerable.Range(0, table.Count).Select(i => table[i]).ToList();
            }
            if (!Headless)
            {
                _view.Sprites = _systemView.Sprites = _orbitView.SystemSheets = new SpriteTextures(new SpaceSprites(content, sheets));
                _orbitView.Text = _planetsideView.Text = _nameText;
                _orbitView.Surfaces = _planetsideView.Surfaces = new PlanetSurfaces(content);
                _orbitView.Sprites = _planetsideView.Sprites = new PlanetsideSprites(content, sheets);
                _flightMenuView.Text = _orbitView.Text;
                _gameMenuView.Text = _orbitView.Text;
                _flightMenuView.Sprites = _orbitView.Sprites;
                _flightMenuView.CategoryWorth = _systems.Generator.Types.CategoryWorth;
                _commView.UseContent(content, sheets, scripts, _names);
                _logView.UseContent(content);
                _starbaseView.UseContent(content, sheets);
                _reportView.UseContent(content, sheets);
                _sellingView.UseContent(content, sheets);
                _givingView.UseContent(content, sheets);
                _devicesView.UseContent(content, sheets);
                _battleView.UseContent(content, sheets, _ships, planetTypes);
                _meleeView.UseContent(content, sheets, _ships, _battleView.Sprites!);
                _encounterView.UseContent(content, sheets, _ships, planetTypes, _names, _systems.Map);
                _view.RaceLook = _systemView.RaceLook = _battleView.RaceLook;
                _systemView.GroupLook = race => _systems.StoryRules is { } r && race >= 0 && race < r.RaceShips.Count
                    ? _battleView.GroupIcon(r.RaceShips[race].Ship) : null;
                _starbaseView.Races = YardRace;
                _panelView.Reset();
                _orbitView.Roster = new RosterPanel(() => _starbaseView.NewStatusArea(YardRace), YardRace,
                    race => _systems.StoryRules?.RaceIndex(race) ?? -1);
                _flightMenuView.Roster = new RosterPanel(() => _starbaseView.NewStatusArea(YardRace), YardRace,
                    race => _systems.StoryRules?.RaceIndex(race) ?? -1);
                _rescueView.UseContent(content);
                _sisBoxesView.UseContent(content, _names);
                _starMapView.UseContent(content, sheets, _systems.StoryRules, _ships, _systems.Map);
                _radarView.UseContent(content, sheets);
                _scopeView.UseContent(content, sheets);
            }
        }
        catch (ContentPackageException e)
        {
            string message = $"The UQM content is the official package, but it couldn't be read: {e.Message}";
            GD.PrintErr(message);
            if (Headless)
                Quit(4);
            else
            {
                _contentError = new ContentErrorScreen(message);
                _screens.AddChild(_contentError);
                AboutOnTop();
            }
            return false;
        }
        catch (Exception e)
        {
            // The game's own data folder's loaders (the battle kit, the conversation scripts) and anything else (a
            // fault reading the content past its opening): a broken install, shown or an exit code, not a dead screen
            // (audit finding F74). Either may be at fault here, so the message names both.
            CantStart($"The game's own data ({_dataDir}) or the UQM content couldn't be read: {e.Message}", _screens);
            return false;
        }
        _systemView.Names = _orbitView.Names = _names;
        _view.Names = _names;   // the markers' stars (stage 3c item 5)
        // The Arilou's portal (stage 3c item 9): ARILOU_SPACE_COUNTER in the snapshot's story.
        _view.ArilouCounter = _systemView.ArilouCounter = _radarView.ArilouCounter = ArilouCounterOf;
        UseAudio(content);   // the sound (stage 6c item 6), headless too (its logging backend)
        return true;
    }

    // ARILOU_SPACE_COUNTER in a snapshot's story (the Arilou's portal open while it's up; stage 3c item 9), 0 without it.
    private int ArilouCounterOf(WorldSnapshot? snapshot) =>
        _systems.StoryRules is { } rules && snapshot?.Story is { } story ? story.Get(rules.Table, "ARILOU_SPACE_COUNTER") : 0;

    // A race's look by its number in avail_race_q (stage 4b item 10): its ship's icons and melee icon, starting crew, cost.
    private YardRace? YardRace(int race)
    {
        if (_systems.StoryRules is not { } rules || race < 0 || race >= rules.RaceShips.Count)
            return null;
        var r = rules.RaceShips[race];
        var g = _ships[r.Ship].Graphics;
        return new YardRace(g.Icons, g.MeleeIcon, r.Crew, r.Cost);
    }

    /// <summary>
    /// A game starts: the command line's (<paramref name="fromMenu"/> false:
    /// --join's, else --host's or --load's), or the main menu's (stage 6a
    /// item 5: a new game hosted, or <paramref name="loaded"/> from
    /// <paramref name="load"/>; item 6: the join screen's, to
    /// <paramref name="join"/>), each with a session of its own (the
    /// --script afresh for each game).
    /// </summary>
    private void StartGame(bool fromMenu = false, HostSession? loaded = null, string? load = null, JoinTarget? join = null)
    {
        _menuGame = fromMenu;
        _playerId = _ownPlayerId;
        ++_gamesStarted;
        _player = new PlayerSession(_systems, _names, _playerId, _shapes.HyperFlagship.Count,
            _options.Script is { } script ? new InputScript(script.Steps) : null)
        {
            StringTables = id => _reportTexts.GetValueOrDefault(id) ?? Array.Empty<string>(),
            ModuleCostScale = _systems.StoryRules?.ModuleCostScale ?? 50,
            SiteStart = fromMenu ? null : _options.StartSite,   // a testing option: the command line's game's alone
            NameFits = _nameText is { } nameText ? nameText.NameFits : null,   // the Settings' names' boxes (stage 6a item 8)
            Joystick = _saveView.Joystick,
            SoundOn = _settings.SoundOn,   // the Settings' Sound and Music (stage 6c item 9), a new game's both on: UseGameSounds
            MusicOn = _settings.MusicOn,
            StarMapMessageFits = _mapMessageFits,   // the star map's search (stage 6b item 7)
            BattleRaceName = ship => _battleView.RaceLook(ship)?.Name ?? ship,
        };
        _player.Logged += Log;
        _player.TradeClosed += TradeClosed;
        _player.RescueOpened += TradeClosed;   // its keys likely held as the ship flies into the wreck: taken too
        if (!fromMenu && _options.ShowReport is { } report)
            _player.ShowReport(new Crateris.Core.Planetside.LanderReport(report.Resource, report.Entry));
        if (fromMenu && join is not null)
        {
            _name = join.Name;   // the name typed on the join screen is the player's from now on
            _joinTarget = join;
            StartClient();
        }
        else if (fromMenu)
        {
            _savesNothing = false;   // the player's own game: saved to its autosave in the saves' folder
            StartHost(loaded, load);
        }
        else if (_options.Join)
        {
            _joinTarget = new JoinTarget(_options.Address, _options.JoinPort ?? HostPort, _name);
            StartClient();
        }
        else
            StartHost();
    }

    /// <summary>The exit code of a run whose game's own data couldn't be read (a broken install: audit finding F74).</summary>
    private const int DataExitCode = 6;

    private string DataFault(Exception e) => $"The game's own data ({_dataDir}) couldn't be read: {e.Message}";

    /// <summary>
    /// The game can't start (its own data unreadable): a headless run prints
    /// why and quits (<see cref="DataExitCode"/>); with a window a screen on
    /// <paramref name="layer"/> says why, and Quit.
    /// </summary>
    private void CantStart(string message, CanvasLayer layer)
    {
        GD.PrintErr(message);
        _log.Add($"[{_frames}] {message}");
        if (Headless)
        {
            Quit(DataExitCode);
            return;
        }
        if (layer.GetParent() is null)
            AddChild(layer);
        _contentError = new ContentErrorScreen(message, DataExitCode);
        layer.AddChild(_contentError);
        if (layer == _screens)
            AboutOnTop();
    }

    private static string DataDirectory()
    {
        string? env = System.Environment.GetEnvironmentVariable("CRATERIS_DATA");
        if (!string.IsNullOrEmpty(env))
            return env;
        return Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"), "..", "data"));
    }

    // ------------------------------------------------------------- host

    private void StartHost()
    {
        // A testing start (--start-battle and the like) is a new game unless --load names one, and never loads an
        // autosave nor writes one unless --saves names the folder. A --host start with neither --load nor --save loads
        // the newest autosave in the saves' folder (stage 6a item 1; the start with no options shows the main menu
        // since item 5).
        _savesNothing = _options.StartsNewGame && _options.SavePath == null && _options.SavesPath == null;
        string? load = _options.LoadPath
                       ?? (_options.SavePath == null && !_options.StartsNewGame ? _saves.NewestAutosavePath() : null);
        HostSession? loaded = null;
        if (load != null)
        {
            // A save is the player's file (another version's, damaged, edited): whatever stops it loading is
            // shown, and nothing is saved over it unasked. A --load file that isn't there is refused, not a new game.
            string? why = null;
            if (!File.Exists(load))
                why = "There's no such file.";
            else
            {
                try
                {
                    loaded = HostSession.Load(File.ReadAllText(load), _name, _systems, _shapes);
                }
                catch (Exception e)
                {
                    why = e.Message;
                }
            }
            if (why != null)
            {
                Unloadable(load, why);
                return;
            }
        }
        StartHost(loaded, load);
    }

    /// <summary>
    /// The save to load can't be (<see cref="StartHost()"/>): a headless host
    /// says why and quits (5); with a window the save error screen says why,
    /// and for the newest autosave offers a new game, the file kept under
    /// another name first so the new game's saves don't write over it.
    /// </summary>
    private void Unloadable(string load, string why)
    {
        string message = $"The saved game {load} can't be loaded: {why}";
        GD.PrintErr(message);
        _log.Add($"[{_frames}] {message}");
        if (Headless)
        {
            Quit(5);
            return;
        }
        bool chosen = _options.LoadPath != null;
        _saveError = new SaveErrorScreen(message, offerNewGame: !chosen);
        _saveError.NewGame += NewGame;
        _screens.AddChild(_saveError);
        AboutOnTop();
        if (_options.BadSaveNewGame && !chosen)
            NewGame();

        void NewGame()
        {
            if (_saveError is null || _player is null)
                return;   // already started, or its game gone
            string kept = $"{load}.{DateTime.Now:yyyyMMdd-HHmmss}.bad";
            try
            {
                // Gone meanwhile (the player moved it): nothing to keep, nothing a new game would write over.
                if (File.Exists(load))
                {
                    File.Move(load, kept);
                    Log($"The unloadable save was kept as {kept}");
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // The new game's saves would write over it: no new game, the screen says why.
                string failed = $"It couldn't be kept as {kept}, so no new game was started: {e.Message}";
                GD.PrintErr(failed);
                _log.Add($"[{_frames}] {failed}");
                _saveError.ShowFailure(failed);
                return;
            }
            _saveError.QueueFree();
            _saveError = null;
            StartHost(null, null);
        }
    }

    /// <summary>The host's game: <paramref name="loaded"/> from <paramref name="load"/>, or a new one.</summary>
    private void StartHost(HostSession? loaded, string? load)
    {
        // The game's own data the host's game reads as it starts: a fault there (a broken install) is shown, or an
        // exit code, and no game starts (audit finding F74).
        NewGameData? newGame;
        DialogueLocks locks;
        try
        {
            newGame = loaded == null ? NewGameData.Load(_dataDir, _systems.Map) : null;
            locks = DialogueLocks.Load(_dataDir);
        }
        catch (Exception e)
        {
            CantStart(DataFault(e), _screens);
            return;
        }
        if (loaded != null)
        {
            _host = loaded;
            _playerId = _player!.PlayerId = _host.HostId;   // the save belongs to its host
            Log($"Loaded {load}");
        }
        else
        {
            var settings = new GameSettings();
            if (_options.SecondsPerDay is { } spd)
                settings = settings with { SecondsPerGameDay = spd };
            _host = HostSession.New(settings, newGame!, _playerId, _name, _systems, _shapes, (uint)System.Environment.TickCount);
            Log("New game");
        }
        UseGameSounds(newGame: loaded is null);
        _host.Logged += Log;
        _host.World.TalkLibrary = _talks;
        _host.World.DeviceNames = d => _names?.Device(d);   // a container taken names its devices (stage 3c item 5)
        _host.World.BattleKit = _battleKit;
        _host.World.DialogueLocks = locks;
        if (_player != null)
        {
            _player.Fleet = _host.World.RosterFor(_host.HostId);   // the roster acts on the host's own fleet (stage 4b item 7)
            _player.PickScreen = _host.World.PickScreenFor(_host.HostId);   // the host's pick screen in a battle (item 8)
            var host = _host;
            _player.GuestCount = () => host.Guests;   // a --script's guests:N steps (the network test's host waits on its guests)
        }
        // A new game starts in the Sol system, as UQM's, unless a testing start puts the host elsewhere.
        if (_menuGame || !_options.PlacesHost)
            _host.BeginInSystem();
        if (!_menuGame)
            ApplyStartOptions(_host);   // the main menu's games are the player's own: no testing start
        _host.Version = _handshakeVersion;
        _inputDelay = _host.World.Settings.InputDelayFrames;

        int port = HostPort;   // --port's, else the settings' (stage 6a item 7)
        // One connection more than the guests a game seats: a newcomer to a full game connects, is told the game
        // is full (JoinResult.Full) and let go, not refused by ENet unseen ("Could not reach host": audit
        // finding F35). The spare also takes a guest's rejoin while its old connection is still timing out.
        var err = OpenServer(port, _host.World.Settings.MaxPlayers);
        // A game the main menu hosts shows the host screen first (stage 6a item 6): the port, the addresses to share and
        // what the router says, which it's given as it comes.
        if (_menu is { Phase: MainMenuPhase.Host } menu)
        {
            menu.Hosting = new HostScreen(port, err != Error.Ok ? err.ToString() : null, IP.GetLocalAddresses(),
                err == Error.Ok && UseUpnp);
            ++_hostScreens;
            Log($"The host screen: {menu.Describe()}");
        }
        if (err == Error.Ok && UseUpnp)
            OpenPortWithUpnp(port);
        _player!.Observe(_host.World.Snapshot());
        // A new game's intro on the host's screen, the game waiting for it (the endgame plan's item 9); not a loaded
        // game's, a testing start's or with --skip-intro. Under the host screen it plays once that closes.
        _introAfterHostScreen = false;
        if (_host.StartsWithIntro(!_menuGame && _options.StartsNewGame, _options.SkipIntro) && _host.BeginHostIntro())
        {
            if (_menu is not null)
                _introAfterHostScreen = true;
            else
            {
                _player.PlayIntro();
                _introView.StartIntro();
            }
        }
    }

    /// <summary>The port opened for the guests of what's hosted, a story game or a melee, as many at once as given; said if it can't be, the host then alone.</summary>
    private Error OpenServer(int port, int connections)
    {
        var peer = new ENetMultiplayerPeer();
        var err = peer.CreateServer(port, connections);
        if (err != Error.Ok)
            SetStatus($"Could not open port {port} ({err}). Playing solo.");
        else
        {
            Multiplayer.MultiplayerPeer = peer;   // its signals connected once (ConnectNetworkSignals)
            SetStatus($"Hosting on port {port}.");
        }
        return err;
    }

    /// <summary>--start-at, --start-orbit and the other --start options (testing): a notice says if they can't be done.</summary>
    private void ApplyStartOptions(HostSession host)
    {
        // Plain settings no --start option depends on, set first so a refused --start option doesn't drop them.
        host.EncounterChoice = _options.EncounterChoice;
        foreach (int reply in _options.MeetingReplies ?? Array.Empty<int>())
            host.MeetingReplies.Enqueue(reply);
        host.GuestsStartInOrbit = _options.GuestsInOrbit;
        host.GuestsJoinBattle = _options.GuestsInBattle;
        try
        {
            // The story as it starts first, so a world's talk at --start-orbit sees it (Procyon's Ilwrath, the Sun Device).
            if (_options.StartState is { } state)
                Log(host.StartWithState(state));
            if (_options.StartDevices is { } devices)
                Log(host.StartWithDevices(devices));
            // The bomb ship after the story and its devices (the Utwig bomb it takes) and before the place, so a
            // touch of the Sa-Matra at --start-orbit is the bomb ship's (the endgame plan's item 2).
            if (_options.StartBombShip)
                Log(host.StartBombShip());
            // The alliances and the fleet before the place too, so a world's talk at --start-orbit sees them and
            // what it gives stays (the Orz at the Taalo moon, the Pkunk's ships: stage 3b-2 item 7).
            if (_options.StartAllied is { } allied)
                Log(host.StartAllied(allied));
            // Races extinct before the place too, so --start-orbit at their homeworld finds the ruins, not their talk.
            if (_options.StartExtinct is { } extinct)
                Log(host.StartExtinct(extinct));
            // Spheres tracked after the races' fates (an extinct race's isn't) and before the days move the fleets.
            if (_options.StartTracked is { } tracked)
                Log(host.StartTracked(tracked));
            if (_options.StartFleet is { } fleet)
                Log(host.StartWithFleet(fleet));
            // The clock moved on after the story and before the place, so its events see the story as set and the
            // host's ship where the game left it (the calendar's location gates).
            if (_options.StartDate is { } date)
                Log(host.StartDate(date));
            if (_options.StartAt is { } at)
                Log(host.StartAt(at.X, at.Y));
            if (_options.StartQuasiSpace is { } quasi)
                Log(host.StartInQuasiSpace(quasi.X, quasi.Y));
            if (_options.StartOrbit is { } o)
                Log(host.StartInOrbit(o.Star, o.Planet, o.Moon));
            // The autopilot after the place, from where the ship is put (stage 6b item 1).
            if (_options.StartAutopilot is { } autopilot)
                Log(host.StartAutopilot(autopilot.X, autopilot.Y));
            // What the host's ship carries, set before the visit, which keeps the hold as it began for its saves and Undo
            // (the story, devices, alliances and fleet are set above, before the place).
            if (_options.StartMinerals is { } minerals)
                Log(host.StartWithMinerals(minerals));
            if (_options.StartUnits is { } units)
                Log(host.StartWithUnits(units));
            if (_options.StartCredits is { } credits)
                Log(host.StartWithCredits(credits));
            if (_options.StartFuel is { } fuel)
                Log(host.StartWithFuel(fuel));
            if (_options.StartVisit)
                Log(host.StartVisit(_options.StartVisitStep));
            if (_options.StartDocked)
                Log(host.StartDocked());
            if (_options.StartBattle is { } race)
                Log(host.StartBattle(race));
            if (_options.StartEncounter is { } encounter)
                Log(host.StartEncounter(encounter));
            // The victory last, wherever the others have put the host (the endgame plan's item 6).
            if (_options.StartEnding is { } endingFrames)
                Log(host.StartEnding(endingFrames));
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            // A notice: the hosting status set after this would hide a status line. (ArgumentOutOfRangeException is an ArgumentException.)
            _player!.Notify($"Can't start there: {e.Message}", 20);
        }
    }

    // The router's forwarding this game opened (OpenPortWithUpnp), taken back as the game ends (audit finding F36).
    private Upnp? _upnp;
    private int _upnpPort;
    // Counts the games ended (ClosePortWithUpnp): a forwarding asked for by a game that has ended since isn't made, and
    // its answer isn't shown (the main menu's next game asks for its own: stage 6a item 5).
    private int _upnpGeneration;
    private readonly object _upnpLock = new();

    // Ask the router to forward the port (OpenRA-style). Runs in the
    // background; failure just leaves the port closed to the internet.
    // The forwarding is taken back as the game ends (ClosePortWithUpnp);
    // a game that crashes leaves it, as a router's own setting would be.
    private void OpenPortWithUpnp(int port)
    {
        int generation;
        lock (_upnpLock)
            generation = _upnpGeneration;
        Task.Run(() =>
        {
            var upnp = new Upnp();
            int result = upnp.Discover(2000, 2, "");
            if (result != (int)Upnp.UpnpResult.Success || upnp.GetGateway() is not { } gw || !gw.IsValidGateway())
                return (UpnpState.NoRouter, "");
            lock (_upnpLock)
            {
                // The game ending while the router was found (or as it opens the port: the lock held through it, so
                // the ending waits for it and then takes it back): no forwarding left behind.
                if (generation != _upnpGeneration)
                    return (UpnpState.Off, "");
                if (upnp.AddPortMapping(port, port, "Attack on Crateris", "UDP") != (int)Upnp.UpnpResult.Success)
                    return (UpnpState.Refused, "");
                (_upnp, _upnpPort) = (upnp, port);
            }
            return (UpnpState.Opened, upnp.QueryExternalAddress() ?? "");
        }).ContinueWith(t =>
        {
            var (state, external) = t.IsFaulted ? (UpnpState.Failed, "") : t.Result;
            bool current;
            lock (_upnpLock)
                current = generation == _upnpGeneration;
            if (IsInstanceValid(this) && current && state != UpnpState.Off)
                CallDeferred(MethodName.UpnpAnswered, generation, port, (int)state, external);
        });
    }

    // The router's answer, on the main thread: the status line, and the host screen if it's up (stage 6a item 6); not
    // if the game that asked has ended meanwhile.
    private void UpnpAnswered(int generation, int port, int state, string external)
    {
        lock (_upnpLock)
            if (generation != _upnpGeneration)
                return;
        SetStatus($"Hosting on port {port}. {HostScreen.UpnpText(port, (UpnpState)state, external)}");
        _menu?.Hosting?.UpnpAnswered((UpnpState)state, external);
    }

    // The port's forwarding taken back from the router (once; it blocks while the router answers).
    private void ClosePortWithUpnp()
    {
        Upnp? upnp;
        lock (_upnpLock)
        {
            ++_upnpGeneration;
            (upnp, _upnp) = (_upnp, null);
        }
        if (upnp is not null && upnp.DeletePortMapping(_upnpPort, "UDP") is var r && r != (int)Upnp.UpnpResult.Success)
            Log($"The router didn't take back port {_upnpPort}'s forwarding ({(Upnp.UpnpResult)r})");
    }

    // How long either end of a guest's connection may leave the other's reliable packets unacknowledged before ENet
    // lets it go (ENet's own default: 5 to 30 s; set on both ends). A guest that only stops sending input is let go
    // sooner by the session (HostSession.DeadSeconds); this frees the slot of one gone altogether, and outlasts a
    // stall of either game shorter than it.
    private const int GuestTimeoutMs = 10000;

    // The host's last frame's time, and a gap since it that counts as the game held up (HostSession.HeldUp).
    private ulong _lastHostFrameMs;
    private const ulong HeldUpMs = 500;

    private void SetStatus(string text)
    {
        _status = text;
        Log(text);
    }

    // The handshake travels as raw packets, not RPCs (protocol 47): Godot numbers RPCs by their sorted names and calls one
    // only with its exact argument count, so a client of another version would never reach the version check, nor its
    // answer the client. The hello comes to the host, every welcome to a guest (from the host alone).
    private void OnPeerPacket(long from, byte[] packet)
    {
        if (Hosting is { } hosted)
            HostHello(hosted, from, packet);
        else if (from == 1 && GuestGame)
            Welcomed(packet);
    }

    /// <summary>
    /// The network's signals, connected once for every game the program
    /// plays (the main menu starts one after another: stage 6a item 5), each
    /// handler acting for the game running, the host's or a guest's.
    /// </summary>
    private void ConnectNetworkSignals()
    {
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        ((SceneMultiplayer)Multiplayer).PeerPacket += OnPeerPacket;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
    }

    private void OnPeerConnected(long peerId)
    {
        if (Hosting is not { } hosted)
            return;
        hosted.Connected(peerId);   // its hello awaited (audit finding F10)
        // A connection that stops acknowledging is let go within GuestTimeoutMs, not ENet's 30 s: a guest whose game or
        // network died frees its slot for its own rejoin even in a full game (audit finding F11).
        (Multiplayer.MultiplayerPeer as ENetMultiplayerPeer)?.GetPeer((int)peerId)?.SetTimeout(32, GuestTimeoutMs, GuestTimeoutMs);
    }

    private void OnPeerDisconnected(long peerId) => Hosting?.GuestLeft(peerId);

    // A guest's game: the hello, a raw packet led by this client's version (protocol 47), says whether this client plays
    // the intro at a first join (the endgame plan's item 9).
    private void OnConnectedToServer()
    {
        if (_host != null || _player is null)
            return;
        // The host's packets may go unacknowledged as long as the host lets this guest's (GuestTimeoutMs), so a stall of the
        // host's game short of that keeps the connection from this side too.
        (Multiplayer.MultiplayerPeer as ENetMultiplayerPeer)?.GetPeer(1)?.SetTimeout(32, GuestTimeoutMs, GuestTimeoutMs);
        SendHello(0);
    }

    private void OnConnectionFailed()
    {
        if (_host == null && _player != null)
            Fail($"Could not reach {_joinTarget}.");
    }

    private void OnServerDisconnected()
    {
        if (!GuestGame)
            return;
        if (_player?.GameOver == true)
        {
            // Let go after the game over (its screen stays till a key leaves) or the victory (its credits play on), each
            // client at its own end, then the main menu (stage 6a item 5).
            _connected = false;
            Log("The host has gone; the game's end stays");
        }
        else
            Fail("The host closed the game.");
        if (_quitWhenLetGo)
        {
            _quitWhenLetGo = false;
            EndGameLater(1.0, _failure, 1);
        }
    }

    // The version this build's handshake says it is: its own, but for --hello-version (testing the mismatch).
    // A game the main menu started is the player's own: its own version, whatever the command line said (stage 6a
    // item 5's review round 2).
    private int _handshakeVersion => _menuGame ? Protocol.Version : _options.HelloVersion ?? Protocol.Version;

    private void SendWelcome(long peer, Protocol.Welcome welcome) =>
        ((SceneMultiplayer)Multiplayer).SendBytes(Protocol.EncodeHandshake(welcome, _handshakeVersion), (int)peer, MultiplayerPeer.TransferModeEnum.Reliable);

    private void HostHello(IHosted hosted, long peer, byte[] packet)
    {
        if (hosted.Hello(peer, packet) is not { } welcome)
            return;
        SendWelcome(peer, welcome);
        // A refused newcomer is let go; a player already on this connection stays.
        if (!Protocol.Accepted(welcome.Result) && !hosted.InGame(peer))
        {
            int game = _gameNumber;   // (not a peer of a later game's server: stage 6a item 5)
            GetTree().CreateTimer(0.5).Timeout += () =>
            {
                if (game == _gameNumber)
                    Multiplayer.MultiplayerPeer?.DisconnectPeer((int)peer);
            };
        }
    }

    // A guest's input, with the game it's for (the load's number, protocol 51: stage 6a item 4).
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void SendInput(long frame, int input, long has, int game) =>
        _host?.GuestInput(Multiplayer.GetRemoteSenderId(), frame, input, has, game);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void UndockShown() => _host?.GuestUndockShown(Multiplayer.GetRemoteSenderId());

    // A guest's intro has ended (the endgame plan's item 9): its ship joins, and the welcome of that join goes back.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void IntroShown()
    {
        long peer = Multiplayer.GetRemoteSenderId();
        if (_host?.GuestIntroShown(peer) is { } welcome)
            SendWelcome(peer, welcome);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RequestLanding(int x, int y)
    {
        if (_host == null)
            return;
        long peer = Multiplayer.GetRemoteSenderId();
        var refusal = _host.GuestDispatch(peer, x, y);
        if (refusal != DispatchRefusal.None && _host.InGame(peer))
            RpcId(peer, MethodName.LandingRefused, (int)refusal);
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ReportRead() => _host?.GuestReportRead(Multiplayer.GetRemoteSenderId());

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void DiscardCargo(int category) => _host?.GuestDiscard(Multiplayer.GetRemoteSenderId(), category);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void LandingRefused(int refusal) => _player?.LandingRefused((DispatchRefusal)refusal);

    // A guest uses a device from its Devices list (stage 3c item 8): the host answers with what came of it.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void UseDevice(int device, int game)
    {
        if (_host == null)
            return;
        long peer = Multiplayer.GetRemoteSenderId();
        // Answered always (NotNow to a peer not in the game, or asking of another game than the host's), so the
        // asker's list never waits on for an answer; the answer carries the game asked of, so a guest that has
        // moved on to a loaded game drops it (stage 6a item 4).
        RpcId(peer, MethodName.DeviceUsed, (int)_host.GuestUseDevice(peer, device, game), game);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void DeviceUsed(int outcome, int game)
    {
        if (System.Enum.IsDefined((DeviceOutcome)outcome))
            _player?.DeviceUsed((DeviceOutcome)outcome, game);
        else
            Log($"Bad device outcome from the host: {outcome}");
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ChooseReply(int round, int index) => _host?.GuestChooseReply(Multiplayer.GetRemoteSenderId(), round, index);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void PageTalk(int round, int lines, int page) => _host?.GuestPageTalk(Multiplayer.GetRemoteSenderId(), round, lines, page);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void EncounterChoice(int meeting, int action) =>
        _host?.GuestEncounterChoice(Multiplayer.GetRemoteSenderId(), meeting, action);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ClosingDone(int meeting) => _host?.GuestClosingDone(Multiplayer.GetRemoteSenderId(), meeting);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void StoryClosingDone(int round) => _host?.GuestStoryClosingDone(Multiplayer.GetRemoteSenderId(), round);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowMeeting(byte[] meeting)
    {
        try
        {
            _player?.ShowMeeting(MeetingView.Decode(meeting));
        }
        catch (InvalidDataException e)
        {
            Log($"Bad meeting from the host: {e.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowTalk(byte[] talk)
    {
        try
        {
            _player?.ShowTalk(TalkView.Decode(talk));
        }
        catch (InvalidDataException e)
        {
            Log($"Bad talk from the host: {e.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void GiveGift(byte[] gift)
    {
        if (_host == null)
            return;
        long peer = Multiplayer.GetRemoteSenderId();
        var refusal = _host.GuestGive(peer, gift);
        if (refusal != TradeRefusal.None && _host.InGame(peer))
            RpcId(peer, MethodName.GiftRefused, (int)refusal);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void GiftRefused(int refusal) => _player?.TradeRefused((TradeRefusal)refusal);

    // A battle's news for this player (stage 4a item 11): its start, end and wreck, a rescue, the game over.
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowBattleNotice(byte[] notice)
    {
        try
        {
            _player?.ShowBattleNotice(BattleNotice.Decode(notice));
        }
        catch (InvalidDataException e)
        {
            Log($"Bad battle notice from the host: {e.Message}");
        }
    }

    // A guest gives a wreck crew (item 12's rescue screen): its rescuer the guest, whatever it says.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void Revive(string wreck, int crew)
    {
        if (_host == null)
            return;
        long peer = Multiplayer.GetRemoteSenderId();
        var refusal = _host.GuestRevive(peer, wreck, crew);
        if (refusal != RescueRefusal.None && _host.InGame(peer))
            RpcId(peer, MethodName.RescueRefused, (int)refusal);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RescueRefused(int refusal) => _player?.RescueRefused((RescueRefusal)refusal);

    // A guest, its ship stopped at a wreck, chooses what to go to there (kind -1: to fly on).
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ChoosePlace(int kind, int number, int moon)
    {
        if (_host == null)
            return;
        long peer = Multiplayer.GetRemoteSenderId();
        var refusal = _host.GuestChoosePlace(peer, kind, number, moon);
        if (refusal != RescueRefusal.None && _host.InGame(peer))
            RpcId(peer, MethodName.RescueRefused, (int)refusal);
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowGift(byte[] gift)
    {
        try
        {
            _player?.ShowGift(Gift.Decode(gift));
        }
        catch (InvalidDataException e)
        {
            Log($"Bad gift from the host: {e.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void StarbaseKey(int key) => _host?.GuestStarbaseKey(Multiplayer.GetRemoteSenderId(), key);

    // A guest's rename from its in-game Settings (stage 6a item 8, protocol 52): the captain's name or the flagship's.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void RenameShip(int game, bool captain, string name) =>
        _host?.GuestRename(Multiplayer.GetRemoteSenderId(), captain, name, game);

    // A guest's star map messages (stage 6b item 2, protocol 53): its map opened or closed, its autopilot set or cleared.
    // The host checks each and answers nothing: the snapshot shows the autopilot.
    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void StarMap(int game, byte[] message) => _host?.GuestStarMap(Multiplayer.GetRemoteSenderId(), message, game);

    [Rpc(MultiplayerApi.RpcMode.AnyPeer, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void StarbaseRedraw() => _host?.GuestStarbaseRedraw(Multiplayer.GetRemoteSenderId());

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void DrawStarbase(byte[] drawing)
    {
        try
        {
            _starbaseView.Receive(StarbaseDrawing.Decode(drawing));
        }
        catch (InvalidDataException e)
        {
            Log($"Bad starbase drawing from the host: {e.Message}");
            _starbaseView.Lose();   // drawn afresh, asked for as the screen next shows
        }
    }

    // The player's ship's journey to the Ur-Quan (stage 3c item 10): -1 none, 0 fading, else the log's entries.
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowJourney(int entries) => _player?.ShowJourney(entries);

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowStarbase(byte[] view)
    {
        try
        {
            _player?.ShowStarbase(StarbaseView.Decode(view));
        }
        catch (InvalidDataException e)
        {
            Log($"Bad starbase screen from the host: {e.Message}");
        }
    }

    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void ShowReport(string resource, int entry, string foundBy) =>
        _player?.ShowReport(new Crateris.Core.Planetside.LanderReport(resource, entry, foundBy == "" ? null : foundBy));

    // The host's save: to the --save file (the command line's game), or else the game's autosave in the saves' folder (stage 6a item 1: the
    // newest three games' kept); none once the flagship is lost or has surrendered (the save before its battle or
    // talk is kept, decision 12), nor from a testing start without --save or --saves (the user folder untouched).
    // A save that can't be made or written is logged and false (the file as it was: SaveFiles writes whole
    // or not at all), never thrown: the frame, the starbase's keys and a quit go on (audit finding F08).
    private bool SaveGame()
    {
        if (_savesNothing || _host == null)
            return false;
        string? json;
        try
        {
            json = _host.SaveJson();
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            Log($"The game couldn't be saved: {e.Message}");
            return false;
        }
        if (json is null)
            return false;
        string? error;
        // The --save file is the command line's game's; a game the main menu started saves to its autosave (item 5).
        if (_options.SavePath is { } file && !_menuGame)
        {
            if (SaveFiles.TryWrite(file, json, out error))
                return true;
            Log($"The game couldn't be saved to {file}: {error}");
            return false;
        }
        if (_saves.TryWriteAutosave(_host.World.GameId, json, out error))
            return true;
        Log($"The game couldn't be saved to {_saves.AutosavePath(_host.World.GameId)}: {error}");
        return false;
    }

    // ----------------------------------------------------------- client

    private void StartClient()
    {
        var peer = new ENetMultiplayerPeer();
        var target = _joinTarget!;
        var err = peer.CreateClient(target.Address, target.Port);
        if (err != Error.Ok)
        {
            Fail($"Could not connect to {target} ({err}).");
            return;
        }
        Multiplayer.MultiplayerPeer = peer;   // its signals connected once (ConnectNetworkSignals)
        SetStatus($"Connecting to {target}...");
    }

    // The hello: a raw packet led by this client's version (protocol 47), saying whether this client plays the intro at
    // a first join (the endgame plan's item 9) and, rejoining after the host's load in the session, the load's number
    // (protocol 51, stage 6a item 4).
    private void SendHello(int game) =>
        ((SceneMultiplayer)Multiplayer).SendBytes(
            Protocol.EncodeHandshake(new Protocol.Hello(_playerId, _name, !_options.SkipIntro, game), _handshakeVersion),
            1, MultiplayerPeer.TransferModeEnum.Reliable);

    /// <summary>
    /// The host has loaded a saved game in the session (stage 6a item 4,
    /// the stage 6 plan's rule 4; reliable, protocol 51): this guest's side
    /// of the old game goes (its session afresh for the load, every view
    /// reset, nothing sent meanwhile), and it says hello again on the same
    /// connection with the load's number, rejoining through the join path;
    /// the welcome of that join says what came of it (a rejoin where the
    /// save has its ship, a first join, the intro first if this client plays
    /// it). Told again before that welcome (a second load), it does it again.
    /// </summary>
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.Reliable)]
    private void GameLoaded(int game)
    {
        if (_host != null || _player is null || _failure != null)
            return;
        Log($"{Protocol.LoadedNotice} (load {game}): rejoining it");
        _connected = false;   // out of the game until the welcome of the rejoin
        _welcome = null;
        _introJoinAsked = false;
        _rejoiningLoad = true;
        ResetForLoadedGame(game);   // (its session says the host loaded a game)
        SendHello(game);
    }

    /// <summary>
    /// Loading in a session (stage 6a item 4): every view of the old game
    /// reset and the player's session afresh for load <paramref name="game"/>
    /// (<see cref="PlayerSession.ForLoadedGame"/>), the host's and each
    /// guest's alike.
    /// </summary>
    private void ResetForLoadedGame(int game)
    {
        TakeSoundCues();   // the old game's cues first, with its views (as EndGame takes them)
        ResetViews();
        _player = _player!.ForLoadedGame(game);
    }

    // Every view of the game reset (a load in the session, a game ended: stage 6a items 4 and 5).
    private void ResetViews()
    {
        _audio?.NewGame(AudioNow);   // the old game's sound over, its meetings' and battles' numbers forgotten
        CloseSaveScreen();
        _loadPending = false;
        _commView.Close();
        _sellingView.Stop();
        _sellingView.ShowCredits(null);
        _reportView.Stop();
        _reportOnSystem = false;
        _battleView.Leave();
        _starbaseView.Lose();
        _introView.Reset();
        _systemView.Reset();   // the frames start again from the save's: the clocks and smoothing taking them
        _orbitView.Reset();
        _panelView.Reset();
        _sisBoxesView.Reset();
        _fade = new ScreenFade();
    }

    // A welcome from the host (a raw packet, protocol 47): one from a host of another version is a refusal saying so.
    private void Welcomed(byte[] packet)
    {
        Protocol.Welcome welcome;
        try
        {
            welcome = Protocol.ReadWelcome(packet, _handshakeVersion);
        }
        catch (InvalidDataException e)
        {
            GD.PushWarning($"Dropped a bad welcome: {e.Message}");
            return;
        }
        switch (Protocol.OnWelcome(welcome, alreadyIn: _connected, watchingIntro: _introJoinAsked))
        {
            case Protocol.WelcomeAction.Ignore:
                Log($"Welcome again: {welcome.Message}");
                return;
            case Protocol.WelcomeAction.Leave:
                Fail(welcome.Message, refused: true);
                return;
        }
        if (welcome.Mode == GameMode.Melee)
        {   // Super Melee (stage 6d item 8), not a story
            (_welcome, _inputDelay, _connected, _status) = (welcome, welcome.InputDelayFrames, true, $"Playing in the game at {_joinTarget}.");
            JoinMelee(welcome);
            return;
        }
        UseGameSounds(newGame: false);   // in the game now; till here, or refused, the menus are heard as they were
        // The host's game, as its loads in the session number it (stage 6a item 4): a client joining after a load
        // takes it up; one that has shown another game (none should) is reset for it as for a load.
        if (_player is not null && !_player.TakeUpGame(welcome.Game))
            ResetForLoadedGame(welcome.Game);
        _welcome = welcome;
        _inputDelay = _welcome.InputDelayFrames;
        _connected = true;
        _introJoinAsked = false;
        _status = $"Playing in the game at {_joinTarget}.";
        // The rejoin after the host's load (stage 6a item 4) says so with what came of it.
        _player?.Notify(_rejoiningLoad ? $"{Protocol.LoadedNotice} {_welcome.Message}" : _welcome.Message);
        _rejoiningLoad = false;
        // A first join's intro (the endgame plan's item 9): on this screen alone, the ship joining when it ends.
        if (welcome.Result == JoinResult.Intro && _player != null)
        {
            _player.PlayIntro();
            _introView.StartIntro();
        }
    }

    private int _badSnapshots;

    // What the snapshots have cost (the report's, for the network test).
    private long _snapshotBytes;
    private int _battleSnapshots;
    // The battle snapshots' busiest (stage 4b item 10): the most bytes one cost, the most captain's-window marks one ship had
    // in one, and the most the player's own ship had.
    private int _mostBattleBytes, _mostMarks, _mostOwnMarks;

    // A snapshot, with the game it's of (the load's number, protocol 51: one of the game before the host's load is dropped).
    [Rpc(MultiplayerApi.RpcMode.Authority, TransferMode = MultiplayerPeer.TransferModeEnum.UnreliableOrdered)]
    private void ReceiveSnapshot(byte[] data, int game)
    {
        if (_player is not null && game != _player.Game)
        {
            _player.ReceiveSnapshot(data, game);   // counted, dropped
            return;
        }
        try
        {
            _player?.ReceiveSnapshot(data, game);
            _snapshotBytes += data.Length;
            if (_player?.Battle is { } battle)
            {
                _battleSnapshots++;
                _mostBattleBytes = Math.Max(_mostBattleBytes, data.Length);
                _mostMarks = Math.Max(_mostMarks, battle.Fighters.Select(f => f.Status).Append(battle.Enemy).Max(st => st.Marks?.Count ?? 0));
                _mostOwnMarks = Math.Max(_mostOwnMarks, battle.FighterOf(_player.PlayerId)?.Status.Marks?.Count ?? 0);
            }
        }
        catch (InvalidDataException e)
        {
            _badSnapshots++;
            GD.PushWarning($"Dropped a bad snapshot: {e.Message}");
        }
    }

    private void Fail(string message, bool refused = false)
    {
        _connected = false;   // nothing more is sent, and the undocking scene stops
        // The first failure stays on the screen: a refusal's reason (a version mismatch, a full game) isn't replaced by
        // "The host closed the game." when the host lets the refused client go a moment later; later ones are logged.
        if (_failure != null)
        {
            Log(message);
            return;
        }
        _failure = message;
        SetStatus(message);
        _melee?.Notify(message, 60);   // (a melee's own line: the status lines are under it)
        // A join from the main menu's join screen (stage 6a item 6) says it there; the game ends under it as below,
        // the screen staying until its Select or Cancel goes back to the main menu.
        if (_menu?.JoinFailed(message) == true)
        {
            _joinSaid = message;
            Log($"The join screen: {message}");
        }
        // A second's grace, the failure on the screen, before the game ends back at the main menu (stage 6a item 5),
        // which says it again; a report shows what the game did after the failure (the network test checks it). A
        // client the host refused (its Leave welcome), still connected, has its second from when the host lets it go
        // (half a second on, HostHello), so its report shows that too (the network test's guest Z); at most 5 s if the
        // host never does. Only a refusal waits so: a client that couldn't be made (CreateClient's error) has Godot's
        // offline peer, which says it's connected, and never hears from a host (endgame item 9's review round 5).
        if (!_failing)
        {
            _failing = true;
            _quitWhenLetGo = refused && _host == null
                && Multiplayer.MultiplayerPeer?.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;
            EndGameLater(_quitWhenLetGo ? 5.0 : 1.0, _failure, 1);
        }
    }

    // ------------------------------------------------------------ frame

    public override void _PhysicsProcess(double delta)
    {
        if (!_running)
            return;
        _frames++;
        if (_menu is not null)
            FollowMainMenu();   // the title, the main menu and its Load screen, the idle credits (stage 6a item 5)
        if (_melee is not null)
            FollowMelee(_melee);   // Super Melee (stage 6d item 6)
        if (_player != null)
        {
            // A guest's script starts once it is in the game, so a slow join
            // doesn't use up its first steps (the network test depends on it).
            // After the victory, once the host has gone, a guest's script goes on, its keys reaching the ending and
            // the credits (nothing is sent: the host is gone).
            // Nor while the main menu is up over the game: the host screen, or the join screen waiting for the welcome
            // (stage 6a item 6).
            bool inGame = _menu is null && (_host != null || (_connected && (_player.Snapshot != null || _player.IntroPlaying))
                                            || (_player.Won && !_connected));
            // No ship keys while the about screen is up (its Esc mustn't take off).
            // Nor while the lander report has them (UQM waits for its keys).
            var keys = _about.Visible || ReportHasKeys || SellingHasKeys || SaveScreenUp ? ShipInput.None
                : ReadKeys(_player.Screen == PlayerScreen.Planetside, _player.Me?.Activity == Activity.Battle);
            var input = inGame ? _player.NextInput(keys) : ShipInput.None;
            if (_player.TakePauseKey() && _host != null)
                _host.TogglePause();   // a script's pause key (a guest's does nothing)
            var landing = inGame ? _player.TakeLandingRequest() : null;
            var discards = inGame ? _player.TakeDiscards() : Array.Empty<int>();
            if (_host != null)
            {
                foreach (int category in discards)
                    _host.World.DiscardCargo(_host.HostId, category);
                if (_player.TakeReportRead())
                    _host.World.ReportRead(_host.HostId);
                if (inGame && _player.TakeDeviceUse() is int device)
                    _player.DeviceUsed(_host.UseDevice(_host.HostId, device), _host.Game);
                if (landing is { } site && _host.Dispatch(_host.HostId, site.X, site.Y) is var refusal
                        && refusal != DispatchRefusal.None)
                    _player.LandingRefused(refusal);
                if (inGame && _player.TakeReply() is var (round, reply))
                    _host.ChooseReply(_host.HostId, round, reply);
                if (inGame && _player.TakeEncounterChoice() is var (meeting, action))
                    _host.ChooseEncounter(_host.HostId, meeting, action);
                if (inGame && _player.TakeClosingDone() is int closed)
                    _host.ClosingDone(_host.HostId, closed);
                if (inGame && _player.TakeStoryClosingDone() is int heard)
                    _host.StoryClosingDone(_host.HostId, heard);
                if (inGame)
                {
                    foreach (var gift in _player.TakeGifts())
                        if (_host.Give(gift) is var why && why != TradeRefusal.None)
                            _player.TradeRefused(why);
                    foreach (var key in _player.TakeStarbaseKeys())
                        _host.StarbaseKey(_host.HostId, key);
                    foreach (var (captain, name) in _player.TakeRenames())
                        _host.Rename(_host.HostId, captain ? null : name, captain ? name : null);
                    foreach (var message in _player.TakeStarMapMessages())
                        _host.OnStarMap(_host.HostId, message);
                    if (_player.TakeRevive() is var (wreck, crew) && _host.Revive(_host.HostId, wreck, crew) is var no
                            && no != RescueRefusal.None)
                        _player.RescueRefused(no);
                    foreach (var thing in _player.TakePlaceChoices())
                        if (_host.ChoosePlace(_host.HostId, thing) is var notThere && notThere != RescueRefusal.None)
                            _player.RescueRefused(notThere);
                }
                // A solo host's world is held while their game menu (with the save/load screen it opened) or "Really
                // Quit?" is up (stage 6a item 3); not under a --save-screen testing screen, the world running on. So
                // it is under the host screen (stage 6a item 6).
                if (_menu is { Phase: MainMenuPhase.Host })
                    _host.MenuHold(true, "the host screen");
                else
                    _host.MenuHold(_player.HoldsWorld);
                _player.WorldHeldForMenu = _host.MenuHeld;
                var snapshot = _host.Step(input);
                _player.Observe(snapshot);
                _player.ShowMeeting(_host.MeetingFor(_host.HostId));
                _player.ShowTalk(_host.TalkFor(_host.HostId));
                _player.ShowJourney(_host.JourneyFor(_host.HostId));
                _starbaseView.Receive(_host.HostStarbaseDrawing());
                _player.ShowStarbase(_host.StarbaseFor(_host.HostId));
                // Each guest gets its own: a delta from what it has, or in
                // full; nothing once it has the latest (after the game over).
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
                {
                    DropConnections(_host);
                    foreach (long peer in _host.GuestPeers)
                        if (_host.SnapshotFor(peer) is { } message)   // none once it has the latest
                            RpcId(peer, MethodName.ReceiveSnapshot, message, _host.Game);
                    // The meeting before its talk (both reliable, in order).
                    foreach (var (peer, view) in _host.MeetingUpdates())
                        RpcId(peer, MethodName.ShowMeeting, view);
                    foreach (var (peer, talk) in _host.TalkUpdates())
                        RpcId(peer, MethodName.ShowTalk, talk);
                    foreach (var (peer, entries) in _host.JourneyUpdates())
                        RpcId(peer, MethodName.ShowJourney, entries);
                    // The drawing before the screen it's for (both reliable, in order).
                    foreach (var (peer, drawing) in _host.StarbaseDrawings())
                        RpcId(peer, MethodName.DrawStarbase, drawing);
                    foreach (var (peer, view) in _host.StarbaseUpdates())
                        RpcId(peer, MethodName.ShowStarbase, view);
                }
                var (ownNotices, guestNotices) = _host.TakeBattleNotices();
                foreach (var notice in ownNotices)
                    _player.ShowBattleNotice(notice);
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
                {
                    foreach (var (peer, notice) in guestNotices)
                        RpcId(peer, MethodName.ShowBattleNotice, notice.Encode());
                }
                var (ownGifts, guestGifts) = _host.TakeGifts();
                foreach (var gift in ownGifts)
                    _player.ShowGift(gift);
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
                {
                    foreach (var (peer, gift) in guestGifts)
                        RpcId(peer, MethodName.ShowGift, gift.Encode());
                }
                var (ownReports, guestReports) = _host.TakeReports();
                foreach (var report in ownReports)
                    _player.ShowReport(report);
                if (Multiplayer.MultiplayerPeer is ENetMultiplayerPeer)
                {
                    foreach (var (peer, report) in guestReports)
                        RpcId(peer, MethodName.ShowReport, report.Resource, report.Entry, report.FoundBy ?? "");
                }
            }
            else if (_connected && _player.Snapshot is { } snap)
            {
                if (landing is { } site)
                    RpcId(1, MethodName.RequestLanding, site.X, site.Y);
                foreach (int category in discards)
                    RpcId(1, MethodName.DiscardCargo, category);
                if (_player.TakeReportRead())
                    RpcId(1, MethodName.ReportRead);
                if (_player.TakeDeviceUse() is int device)
                    RpcId(1, MethodName.UseDevice, device, _player.Game);
                if (_player.TakeReply() is var (round, reply))
                    RpcId(1, MethodName.ChooseReply, round, reply);
                if (_player.TakeEncounterChoice() is var (meeting, action))
                    RpcId(1, MethodName.EncounterChoice, meeting, (int)action);
                if (_player.TakeClosingDone() is int closed)
                    RpcId(1, MethodName.ClosingDone, closed);
                if (_player.TakeStoryClosingDone() is int heard)
                    RpcId(1, MethodName.StoryClosingDone, heard);
                foreach (var key in _player.TakeStarbaseKeys())
                    RpcId(1, MethodName.StarbaseKey, (int)key);
                foreach (var gift in _player.TakeGifts())
                    RpcId(1, MethodName.GiveGift, gift.Encode());
                foreach (var (captain, name) in _player.TakeRenames())
                    RpcId(1, MethodName.RenameShip, _player.Game, captain, name);
                foreach (var message in _player.TakeStarMapMessages())
                    RpcId(1, MethodName.StarMap, _player.Game, message.Encode());
                if (_player.TakeRevive() is var (wreck, crew))
                    RpcId(1, MethodName.Revive, wreck, crew);
                foreach (var thing in _player.TakePlaceChoices())
                    RpcId(1, MethodName.ChoosePlace, thing is { } t ? (int)t.Kind : -1, thing?.Number ?? 0, thing?.Moon ?? -1);
                RpcId(1, MethodName.SendInput, snap.Frame + _inputDelay, (int)input, snap.Frame, _player.Game);
                if (_player.UndockTick())
                    RpcId(1, MethodName.UndockShown);
            }
            FollowIntro(_player);
            FollowGameMenu(_player);   // a quit answered Yes ends the game, back to the main menu (stage 6a item 5)
            // The game's views stay hidden while the main menu is up over the game (stage 6a item 6).
            if (_player != null && _menu is null)
            {
                FollowSaveScreen();
                ShowViews(_player);
            }
        }
        UpdateHud();

        // --quit-after-join is the command line's game's (a testing option), not a game the main menu started.
        if (_host != null && !_menuGame && _options.QuitAfterJoinFrames > 0 && _firstJoinFrame < 0 && _host.Guests > 0)
            _firstJoinFrame = _frames;
        bool quitAfterJoin = _firstJoinFrame >= 0 && _frames >= _firstJoinFrame + _options.QuitAfterJoinFrames;
        // At the frame limit between games, the exit code is the last game's (1 if it ended in a failure: item 5).
        if (!_failing && ((_options.QuitAfterFrames > 0 && _frames >= _options.QuitAfterFrames) || quitAfterJoin))
            Finish(Hosting is null && !GuestGame ? _menuExitCode : 0);
    }

    /// <summary>
    /// The connections of what's hosted that are to go, each frame: those
    /// with no hello in time, or not a hello, and a player's dead old
    /// connection a new one replaced, are closed (audit findings F10 and F11).
    /// </summary>
    private void DropConnections(IHosted hosted)
    {
        if (Multiplayer.MultiplayerPeer is not ENetMultiplayerPeer enet)
            return;
        // Each still connected closed as usual (its slot freed as ENet lets it go: GuestTimeoutMs).
        // A frame long after the last (the host's game held up) read no input meanwhile: the stall is
        // left out of the guests' silences. (A host whose every frame takes that long excuses every gap:
        // only ENet's GuestTimeoutMs lets a dead guest go then.)
        ulong ticks = Time.GetTicksMsec();
        if (_lastHostFrameMs != 0 && ticks - _lastHostFrameMs > HeldUpMs)
            hosted.HeldUp((ticks - _lastHostFrameMs) / 1000.0);
        _lastHostFrameMs = ticks;
        var connected = Multiplayer.GetPeers();
        foreach (long peer in hosted.TakePeersToDrop())
            if (Array.IndexOf(connected, (int)peer) >= 0)
                enet.DisconnectPeer((int)peer);
    }

    /// <summary>
    /// The intro, each frame (the endgame plan's item 9): the menu keys (a
    /// script's too) to it, run to the clock; once over (Esc, run out, or
    /// given up), the host's game starts, or a guest asks for its ship. The
    /// game's end taking over the screen stops it, and asks for nothing.
    /// </summary>
    private void FollowIntro(PlayerSession player)
    {
        if (!player.IntroPlaying)
            return;
        if (player.GameOver)
        {
            _introView.Stop();
            player.IntroOver();
            return;
        }
        foreach (var key in player.TakeEndingKeys())
            if (key switch { MenuKey.Cancel => SlideKey.Cancel, MenuKey.Select => SlideKey.Select, MenuKey.Right => SlideKey.Right, _ => (SlideKey?)null } is SlideKey k)
                _introView.Press(k);
        _introView.Follow();
        if (!_introView.Over)
            return;
        _introView.Stop();
        if (!player.IntroOver())
            return;
        if (_host != null)
            _host.HostIntroShown();
        else if (_connected)
        {
            _introJoinAsked = true;
            RpcId(1, MethodName.IntroShown);
        }
    }

    // The sounds the snapshots carried (stage 6c item 4), taken each frame (TakeSoundCues, stage 6c item 6 playing
    // them) and counted for the report, the game's (EndGame starts them again).
    private readonly SoundCueTally _soundTally = new();

    public override void _Process(double delta)
    {
        if (!_running)
            return;
        TakeSoundCues();
        FollowAudio();
        _player?.Advance(delta, _player.Scripted || _about.Visible || ReportHasKeys || SellingHasKeys ? HeldKeys.None : HeldArrows());
        _orbitView.Advance(delta);
        if (_player != null)
        {
            _orbitView.Show(_player.OrbitMenu, _player.Taken, _player.Snapshot, _player.PlayerId);
            _player.OrbitArriving = !Headless && _orbitView.Arriving;
        }
        _systemView.Advance(delta);
        FollowFps();
        if (_host == null)
            return;
        _saveTimer += delta;
        if (_saveTimer >= 60)
        {
            _saveTimer = 0;
            SaveGame();
        }
    }

    // A key held for the game: not one taken by another screen (TakenKeys) and held since.
    private bool Held(Key key) => Input.IsKeyPressed(key) && _taken.Free((long)key);

    /// <summary>Whether the lander report is up and has the player's keys (shown, and not over: <see cref="ReportView.Active"/>).</summary>
    private bool ReportHasKeys => _reportView.Visible && _reportView.Active;

    /// <summary>Whether the minerals' count-down is up and has the player's keys (until it's put away).</summary>
    private bool SellingHasKeys => _sellingView.Visible && _sellingView.Active;

    // The keys down (physical, with their key), for a count-down starting while one is held: UQM's input sees it held.
    private readonly Dictionary<Key, Key> _down = new();

    public override void _Input(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right or MouseButton.Middle })
            MainMenuClick();
        if (e is InputEventKey { Echo: false } k)
        {
            // Under the about screen, every key going down is taken, its buttons' keys too (the GUI has
            // them first); and a key coming up is let go here, before a button can keep it.
            if (k.Pressed && _about?.Visible == true)   // none when the game couldn't start (F74)
                _taken.Take((long)k.Keycode);
            if (!k.Pressed)
            {
                _taken.Up((long)k.Keycode);
                MeleeKeyUp((k.PhysicalKeycode, k.Location));
            }
            if (k.Pressed)
                _down[k.PhysicalKeycode] = k.Keycode;
            else
                _down.Remove(k.PhysicalKeycode);
        }
    }

    public override void _UnhandledInput(InputEvent e)
    {
        if (!_running)
            return;
        // The lander report takes every key while it's up, going down and
        // coming up (UQM waits for any key), but the about screen's.
        // A key coming up goes to a running report wherever it went down, so it's never left
        // held (the report would wait for it for ever); a key held down repeating goes nowhere.
        if (e is InputEventKey { Pressed: false } up)
        {
            _taken.Up((long)up.Keycode);
            _player?.StarMapKeyUp(MenuKeyBindings.Of(UqmKeyName(up) ?? ""));   // the star map's keys (stage 6b item 7)
            SaveScreenKeyUp(up.Keycode);
            _nameKeys.Up(SaveInput(up.Keycode));
            MainMenuKeyUp(up.Keycode);
            if (_reportView.Active)
                _reportView.KeyUp(up.PhysicalKeycode);   // the key itself, whatever the layout
            if (_sellingView.Active)
                _sellingView.KeyUp(up.PhysicalKeycode);
        }
        // F3: the debug text on or off, anywhere.
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F3 } dk)
        {
            SisScreen.DebugText = !SisScreen.DebugText;
            _taken.Take((long)dk.Keycode);
            GetViewport().SetInputAsHandled();
            return;
        }
        // F11 (UQM's fullscreen key, stage 6a item 7): fullscreen toggled for the run, anywhere.
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 } fk)
        {
            ToggleFullscreen();
            _taken.Take((long)fk.Keycode);
            GetViewport().SetInputAsHandled();
            return;
        }
        // "Really Quit?" (stage 6a item 3): F10 asks it anywhere, for anyone (not over the about screen, which has the
        // keys, nor the Settings' or the save screen's naming line, where keys are typed); while it's up it takes every key, held on afterwards not the game's.
        // Nor under the save or content error screen, which stands for a game not started (its own choices or the
        // window's close leave it; stage 6a item 5's review round 1).
        if (e is InputEventKey { Pressed: true } qk && _player is { Scripted: false } quitter && _menu is null && !_about.Visible && quitter.NameEntry is null
                && _saveScreen?.Screen.State != SaveScreenState.Naming && _saveError is null && _contentError is null)
        {
            if (qk.Keycode == Key.F10 && !qk.Echo)
            {
                quitter.AskQuit();
                _taken.Take((long)qk.Keycode);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (quitter.QuitBox is not null)
            {
                if (MenuKeyOf(qk.Keycode) is MenuKey quitKey)
                    quitter.PressMenu(quitKey, qk.Echo);
                _taken.Take((long)qk.Keycode);
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        // The minerals' count-down takes every key but F1 while it's up, as the report does (any such key sells the rest at once).
        if (e is InputEventKey sk && SellingHasKeys && !_about.Visible && sk.Keycode != Key.F1 && _player is { Scripted: false })
        {
            if (sk.Pressed && !sk.Echo)
            {
                _sellingView.KeyDown(sk.PhysicalKeycode);
                _taken.Take((long)sk.Keycode);
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e is InputEventKey rk && ReportHasKeys && !_about.Visible && rk.Keycode != Key.F1
                && _player is { Scripted: false })
        {
            if (rk.Pressed && !rk.Echo)
            {
                _reportView.KeyDown(rk.PhysicalKeycode);
                _taken.Take((long)rk.Keycode);
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        if (e is not InputEventKey { Pressed: true } k)
            return;
        // F1 opens and closes the about screen; Esc closes it too.
        if ((k.Keycode == Key.F1 || (_about.Visible && k.Keycode == Key.Escape)) && !k.Echo
                && (_player is null || !PlayerSession.CoversAbout(_player.Screen) || _about.Visible))
        {
            _about.Visible = k.Keycode == Key.F1 && !_about.Visible;
            AboutOnTop();
            _taken.Take((long)k.Keycode);
            GetViewport().SetInputAsHandled();
            return;
        }
        // The title, the main menu and what it opens (stage 6a item 5) take the keys between games.
        if (_menu is not null)
        {
            if (!_about.Visible)
                MainMenuKey(k);
            GetViewport().SetInputAsHandled();
            return;
        }
        // Super Melee takes the keys while it's on (stage 6d item 6), but one held since another screen had it.
        if (_melee is not null)
        {
            if (!_about.Visible && _taken.Pass((long)k.Keycode, k.Echo))
                MeleeKey(_melee, k);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_about.Visible || _player == null || _player.Scripted)
            return;
        // The save/load screen up takes every key (stage 6a item 2).
        if (SaveScreenUp)
        {
            SaveScreenKey(k);
            _taken.Take((long)k.Keycode);   // held on once the screen is gone, it doesn't act for the game
            GetViewport().SetInputAsHandled();
            return;
        }
        // Held since it went down into the about screen or the report (its Esc mustn't leave orbit).
        if (!_taken.Pass((long)k.Keycode, k.Echo))
        {
            // A key the star map took, held: its repeats still type in the map's search (the text typed as the
            // system gives it), and do nothing once the map has closed (review round 1).
            if (_player?.StarMapHasKeys == true && k.Unicode >= 32 && k.Unicode != 127)
                _player.StarMapType(char.ConvertFromUtf32((int)k.Unicode));
            GetViewport().SetInputAsHandled();
            return;
        }
        // The Settings' name being typed takes every key, as the save screen's naming does (stage 6a item 8): typed
        // as UQM's text entry takes them, not the game's keys (P, T, F10), the Enter or Esc that ends it taken.
        if (_player.NameEntry is not null)
        {
            if (_nameKeys.Down(SaveInput(k.Keycode), (int)k.Unicode, k.Echo, SaveScreenState.Naming) is var (nameKey, typed))
            {
                _player.PressName(TextKeyOf(nameKey), typed);
                if (_player.NameEntry is null)
                    _taken.Take((long)k.Keycode);   // held on, the Enter or Esc mustn't act on the Settings
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        // The game over's words up: Enter or Esc ends the game (the host's save untouched, the guests let go).
        // Before them, the victory's ending takes UQM's menu keys: Esc (or Backspace) ends the sequence playing;
        // Enter, Space, Alt and Right skip a WAIT. A held key's repeats don't count.
        // The intro (item 9) takes the same keys as the ending: Esc ends it, Enter, Space, Alt and Right skip a WAIT.
        if (_player.Screen == PlayerScreen.Intro)
        {
            if (!k.Echo && EndingKey(k.Keycode) is SlideKey introKey)
                _introView.Press(introKey);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_player.Screen == PlayerScreen.GameOver)
        {
            if (_player.Won && !_endingView.Over)
            {
                if (!k.Echo && EndingKey(k.Keycode) is SlideKey slideKey)
                    _endingView.Press(slideKey);
            }
            else if (_player.Won && _creditsView.Started && !_creditsView.Broken)
            {
                if (!k.Echo && CreditsKeyOf(k.Keycode) is CreditsKey creditsKey)
                    _creditsView.Press(creditsKey);
            }
            else if (_gameOverView.Shown && !k.Echo && k.Keycode is Key.Enter or Key.KpEnter or Key.Escape)
            {
                Log("The game over left: the game ends");
                EndGame(null, 0);   // back to the main menu (stage 6a item 5)
            }
            GetViewport().SetInputAsHandled();
            return;
        }
        // The star map (stage 6b item 7) takes the keys while it's open, by UQM's menu.key (a key's first press; the text
        // typed, its repeats too, for the search), but P or Pause outside the search or under the host's pause (the
        // host's pause). Under the host's pause it takes none (it waits, as the flight menus do), and keys go on to
        // what's over it (a talk shown, the giving or rescue screen). A key it takes is taken from the game till it
        // comes up, so its repeats don't reach what's under the map once it closes (review round 1: Space closing a
        // map opened from orbit, then repeating into the orbit menu's Starmap).
        switch (_player.StarMapKeyFor(k.Keycode is Key.P or Key.Pause, _host != null))
        {
            case StarMapKey.Map:
                if (!k.Echo)
                {
                    _player.StarMapKeyDown(MenuKeyBindings.Of(UqmKeyName(k) ?? ""));
                    _taken.Take((long)k.Keycode);
                }
                if (k.Unicode >= 32 && k.Unicode != 127)
                    _player.StarMapType(char.ConvertFromUtf32((int)k.Unicode));
                GetViewport().SetInputAsHandled();
                return;
            case StarMapKey.Nowhere:
                GetViewport().SetInputAsHandled();
                return;
        }
        // P or Pause: the host pauses the game, or lifts the pause (stage 4a item 10); a guest's does nothing.
        if (k.Keycode is Key.P or Key.Pause && !k.Echo && _host != null)
        {
            _host.TogglePause();
            GetViewport().SetInputAsHandled();
            return;
        }
        // T opens and closes the giving screen (item 9).
        if (k.Keycode == Key.T && !k.Echo && (_host != null || _connected))
        {
            _player.ToggleTrade();
            GetViewport().SetInputAsHandled();
            return;
        }
        MenuKey? key = MenuKeyOf(k.Keycode);
        // A held Enter mustn't say one reply after another, nor a held Enter or Space (firing) pick a ship.
        if (key == MenuKey.Select && k.Echo && _player.IgnoresRepeatedSelect)
            return;
        // The communication screen takes UQM's keys first (skipping the
        // lines, playing them again, the summary); the replies' are the session's.
        if (key is MenuKey ck && _player.Screen == PlayerScreen.Comm)
        {
            var did = _commView.Press(ck, _player.AtClosingLines || _player.AtStoryClosingLines, out var commSound);
            if (commSound is { } played)
                _player.Heard.Menu(played);
            if (did != CommKeyResult.Replies)
            {
                GetViewport().SetInputAsHandled();
                return;
            }
        }
        if (key is MenuKey mk)
        {
            // The pick screen's keys are its own: held on, they mustn't fly the ship picked (Enter fires).
            if (_player.Picking)
                _taken.Take((long)k.Keycode);
            _player.PressMenu(mk, k.Echo);   // a held key's repeat doesn't open the hyperspace or system menu
            if (_player.NameEntry is not null)
                _taken.Take((long)k.Keycode);   // the key that chose Change Captain or Ship: held on, it types nothing
        }
    }

    // A key's name as UQM's keyboard names it (libs/input/sdl/keynames.c), for menu.key's bindings
    // (MenuKeyBindings: the star map's keys, stage 6b item 7); null for a key menu.key doesn't bind.
    private static string? UqmKeyName(InputEventKey k) => k.Keycode switch
    {
        Key.Up => "Up",
        Key.Down => "Down",
        Key.Left => "Left",
        Key.Right => "Right",
        Key.Pageup => "PageUp",
        Key.Pagedown => "PageDown",
        Key.Home => "Home",
        Key.End => "End",
        Key.Enter => "Return",
        Key.KpEnter => "Keypad-Enter",
        Key.Ctrl when k.Location == KeyLocation.Right => "RightControl",
        Key.Shift when k.Location == KeyLocation.Right => "RightShift",
        Key.Alt => k.Location == KeyLocation.Right ? "RightAlt" : "LeftAlt",
        Key.Space => "Space",
        Key.Escape => "Escape",
        Key.Delete => "Delete",
        Key.Backspace => "Backspace",
        Key.Slash => "/",
        Key.F6 => "F6",
        Key.Tab => "Tab",
        >= Key.Kp0 and <= Key.Kp9 => $"Keypad-{(int)(k.Keycode - Key.Kp0)}",
        Key.KpAdd => "Keypad-+",
        Key.KpSubtract => "Keypad--",
        Key.KpPeriod => "Keypad-.",
        _ => null,
    };

    // The menu key a key on the keyboard is (the port's menus' keys).
    private static MenuKey? MenuKeyOf(Key key) => key switch
    {
        Key.Up => MenuKey.Up,
        Key.Down => MenuKey.Down,
        Key.Left => MenuKey.Left,
        Key.Right => MenuKey.Right,
        Key.Enter or Key.KpEnter or Key.Space => MenuKey.Select,
        Key.Escape or Key.Backspace => MenuKey.Cancel,
        Key.Pageup => MenuKey.PageUp,
        Key.Pagedown => MenuKey.PageDown,
        _ => null,
    };

    /// <summary>The arrow keys held, which move the landing site while it's picked.</summary>
    private HeldKeys HeldArrows() =>
        (Held(Key.Up) ? HeldKeys.Up : 0)
        | (Held(Key.Down) ? HeldKeys.Down : 0)
        | (Held(Key.Left) ? HeldKeys.Left : 0)
        | (Held(Key.Right) ? HeldKeys.Right : 0);

    /// <summary>The slide show's key for a key on the keyboard: UQM's menu keys as the port has them, and Alt.</summary>
    private static SlideKey? EndingKey(Key key) => key switch
    {
        Key.Escape or Key.Backspace => SlideKey.Cancel,
        Key.Enter or Key.KpEnter or Key.Space => SlideKey.Select,
        Key.Alt => SlideKey.Special,
        Key.Right or Key.Kp6 => SlideKey.Right,
        _ => null,
    };

    /// <summary>The credits' key for a key on the keyboard (the endgame plan's item 10): UQM's menu keys as the port has them.</summary>
    private static CreditsKey? CreditsKeyOf(Key key) => key switch
    {
        Key.Escape or Key.Backspace => CreditsKey.Cancel,
        Key.Enter or Key.KpEnter or Key.Space => CreditsKey.Select,
        Key.Up or Key.Kp8 => CreditsKey.Up,
        Key.Down or Key.Kp2 => CreditsKey.Down,
        Key.Left or Key.Kp4 => CreditsKey.Left,
        Key.Right or Key.Kp6 => CreditsKey.Right,
        _ => null,
    };

    /// <summary>Shows the screen the session picks, with what it holds.</summary>
    private void ShowViews(PlayerSession player)
    {
        var screen = player.Screen;
        // The red alert holds the encounter screen (stage 6c item 6, rule 18): UQM's InitEncounter plays it before it
        // draws the screen, the flight's screen still up meanwhile, standing still (FlightSnapshot). The music told
        // of a meeting shown since the last frame's sound first, so its screen isn't drawn for a frame before the hold.
        HoldEncounter(player);
        var shown = player.ShownScreen;
        _view.Show(player.FlightSnapshot, player.PlayerId, player.FlightEntries, player.FlightStill);
        _view.Visible = shown == PlayerScreen.Hyperspace;
        _systemView.Visible = shown == PlayerScreen.System;
        // A lander on its way to the planet or back is seen from orbit.
        // (its flight goes on from where it was after a story talk over it).
        var lander = OrbitView.Flies(player.MyLander?.Phase) ? player.MyLander : null;
        bool flies = screen == PlayerScreen.Planetside && lander is not null;
        _orbitView.Lander = lander;
        _orbitView.Visible = screen == PlayerScreen.Orbit || flies;
        _planetsideView.Visible = screen == PlayerScreen.Planetside && !flies;
        _panelView.Visible = !Headless && _panelView.Show(player, _orbitView.CrewToBoard);
        // The player's own lander report, over the scan map's area of the planet-side and orbit views (and of the
        // system view while Procyon's starbase's, shown there, is up).
        if (Headless)
            player.TakeOwnReport();   // nothing to show it on (the session has logged it)
        else if (player.OwnReportFor(screen, _reportView.Ready) is { } reportText)
        {
            _reportView.Show(reportText);
            _reportOnSystem = screen == PlayerScreen.System;
        }
        player.FollowReports(_reportView.Active);
        _reportView.Visible = PlayerSession.ShowsReports(screen)
                              || (screen == PlayerScreen.System && _reportOnSystem && _reportView.Active);
        _commView.Visible = screen == PlayerScreen.Comm;
        _commView.Paused = player.HostPaused;
        if (_commView.Visible)
        {
            // The player's own reply sold their minerals: counted down before the commander's lines (SellMinerals).
            long linesFrom = 0;
            if (player.ShownTalk is { } talk)
            {
                _sellingView.Follow(talk.LinesKey);
                if ((talk.Sale is not null || talk.BioSale is not null) && talk.Replier == player.PlayerId && !Headless)
                {
                    // A key held as it starts is the count-down's, as a key pressed then would be (TakeHeld),
                    // and the game's again only once it's come up; taken as it's to start (if it can't be drawn, till they come up all the same).
                    if (_sellingView.CanCount(talk.LinesKey))
                    {
                        var seen = _taken.TakeHeld(_down.Select(d => ((long)d.Key, (long)d.Value)),
                            _about.Visible || player.Scripted, (long)Key.F1);
                        var held = seen.Select(k => (Key)k).ToList();
                        if (talk.Sale is { } sale)
                            _sellingView.Count(sale, talk.LinesKey, held);
                        else
                            _sellingView.Count(talk.BioSale!, talk.LinesKey, held);   // the Melnorme's (stage 3b-2 item 4)
                    }
                }
                // The Melnorme's talk shows the replier's credits in the status area (SMM_CREDITS).
                _sellingView.ShowCredits(Headless ? null : talk.Credits);
                linesFrom = _sellingView.LinesFrom(talk.LinesKey);
            }
            _commView.Show(player, linesFrom);
        }
        else
        {
            _commView.Close();
            _sellingView.Stop();
        }
        // A meeting's closing lines, or the story's held ones (the Black Ur-Quan's last talk): gone through once
        // played and the last replay's time is up (item 11);
        // every frame, so lines shown again after something else start afresh.
        player.FollowClosing(_commView.Visible && _commView.Busy, 1.0 / Engine.PhysicsTicksPerSecond);
        if (!_commView.Visible || player.ShownTalk is null)
            _sellingView.ShowCredits(null);
        _sellingView.Visible = _commView.Visible && _sellingView.Showing;
        // The encounter screen, drawn once a meeting; the battle-won screen run on with the keys held, and its
        // tally closed at its end (headless, at once: nothing to show it on).
        if (screen == PlayerScreen.BattleWon && Headless)
            player.CloseTally();
        bool encounterUp = screen == PlayerScreen.Encounter && player.Meeting is not null && !player.EncounterHeld;
        if (encounterUp != _encounterUp)
        {
            _encounterUp = encounterUp;
            if (encounterUp)
                Log($"The encounter screen is up: meeting {player.Meeting!.Id}");
        }
        _encounterView.Visible = !Headless && (screen == PlayerScreen.Encounter && player.Meeting is { } met
            ? !player.EncounterHeld && _encounterView.ShowEncounter(met)
            : screen == PlayerScreen.BattleWon && _encounterView.ShowTally(player,
                !player.Scripted && !_about.Visible && _down.Count > 0, !player.Scripted && Held(Key.Escape)));
        // The tally closed into the talk waiting behind it: a key held mustn't skip that talk's lines by its repeats,
        // and the talk's screen is shown at once, so a key pressed before the next frame doesn't answer it unseen.
        if (screen == PlayerScreen.BattleWon && player.Tally is null && player.Me?.Activity == Activity.Talk)
        {
            TradeClosed();
            ShowViews(player);   // (once: the screen is no longer the tally's)
            return;
        }
        _starbaseView.Visible = screen == PlayerScreen.Starbase;
        _starbaseView.Show(player.Starbase);
        // The battle, drawn as the host sends each frame (said in the message strip if it can't be).
        if (screen == PlayerScreen.Battle && !Headless)
            _battleView.Visible = _battleView.Show(player);
        else
        {
            _battleView.Visible = false;
            _battleView.Leave();
        }
        // The time skip's fade and a talk's fade-in, over every screen.
        _fade.Follow(player.Talk, player.StoryPaused, player.TalkShown, (long)(Time.GetTicksMsec() * 840 / 1000), player.JourneyShown);
        _fadeRect.Color = new Color(0, 0, 0, (float)_fade.Black((long)(Time.GetTicksMsec() * 840 / 1000)));
        // The Sun Device's flash on this player's screen (stage 3c item 8).
        _flashRect.Color = new Color(1, 1, 1, (float)DeviceFlashes.SunWhite(player.Flash));
        // The game over, over everything, fading in.
        _gameOverView.Why = player.Loss switch
        {
            GameLoss.Surrendered => GameOverView.Surrendered,
            GameLoss.KohrAhVictorious => GameOverView.KilledAll,
            GameLoss.UtwigBomb => GameOverView.Bomb,
            _ => GameOverView.Lost,
        };
        _gameOverView.BombFlash = player.Loss == GameLoss.UtwigBomb;
        _gameOverView.Won = player.Won;   // the victory's words (the endgame plan's item 6), after the ending's slides
        // The victory's ending (item 7): Victory's fade and the slides with the host's flagship, then the words at
        // once (the ending has faded to black). The menu keys a script presses reach it too. An ending that can't be
        // played (the slide show throwing, or no flagship) is given up and the words come (EndingView.Broken).
        bool ending = screen == PlayerScreen.GameOver && player.Won;
        if (ending && !_endingView.Started)
            _endingView.Start(player.VictoryFlagship);
        // An ending given up as it starts (in this frame) has its credits started before this frame's keys, so a key
        // taken now reaches them.
        if (ending && _endingView.Over && !_creditsView.Started)
            _creditsView.Start();
        // The keys to the slides while they play, to the credits once they've started (in this frame or an earlier
        // one; a key taken in the frame the slides end goes to the slides).
        foreach (var key in player.TakeEndingKeys())
        {
            if (!_endingView.Over)
            {
                if (key switch { MenuKey.Cancel => SlideKey.Cancel, MenuKey.Select => SlideKey.Select, MenuKey.Right => SlideKey.Right, _ => (SlideKey?)null } is SlideKey k)
                    _endingView.Press(k);
            }
            else if (ending && _creditsView.Started && !_creditsView.Broken && key switch
                     {
                         MenuKey.Cancel => CreditsKey.Cancel, MenuKey.Select => CreditsKey.Select, MenuKey.Up => CreditsKey.Up,
                         MenuKey.Down => CreditsKey.Down, MenuKey.Left => CreditsKey.Left, MenuKey.Right => CreditsKey.Right,
                         _ => (CreditsKey?)null,
                     } is CreditsKey c)
                _creditsView.Press(c);
        }
        _endingView.Follow();
        // Then the credits and the out-takes (item 10), as RestartMenu runs them after Victory, whether the slides
        // played or were given up; when they end the program does. They start in the frame the ending ends (it
        // hides itself then), so the stopped game isn't shown between them. Credits that can't be played are given
        // up (CreditsView.Broken), and the victory's words come, as before.
        bool credits = ending && _endingView.Over;
        if (credits && !_creditsView.Started)
            _creditsView.Start();
        if (credits)
            _creditsView.Follow();
        _gameOverView.Instant = ending && _endingView.Started;
        _gameOverView.Follow(screen == PlayerScreen.GameOver && (!ending || (_endingView.Over && _creditsView.Broken)),
            1.0 / Engine.PhysicsTicksPerSecond);
        // A lost game's script's Select or Cancel leaves the game over once its words are shown, as Enter or Esc does
        // (stage 6a item 5); one taken before they show does nothing, as the keyboard's.
        if (player.TakeGameOverLeft() && !player.Won && _gameOverView.Shown)
        {
            Log("The game over left: the game ends");
            EndGame(null, 0);
            return;
        }
        if (ending && _creditsView.Done)
        {
            Log("The credits are over: the game ends");
            EndGame(null, 0);   // back to the main menu (stage 6a item 5), as RestartMenu goes on after Credits (TRUE)
            return;
        }
        // The captain's log while the player's ship is on its journey to the Ur-Quan (stage 3c item 10).
        _logView.Visible = screen == PlayerScreen.HypnosisLog && !Headless;
        if (_logView.Visible)
            _logView.Show(player.JourneyShown ?? 0);
        // The about screen isn't shown under the log, the intro or the game's end (it would take the keys unseen, an Esc
        // only closing it): closed as they come up, and F1 doesn't open it meanwhile (stage 3c item 10's review round 1;
        // the intro and the ending, the endgame plan's item 9, review round 1).
        if (PlayerSession.CoversAbout(screen) && _about.Visible)
            _about.Visible = false;
        if (_planetsideView.Visible)
            _planetsideView.Show(player);
        if (player.FlightSnapshot is { } flown && _systemView.Visible)
            _systemView.Show(flown, player.PlayerId);
        // The giving screen, while it's open, over whichever screen it was opened on (its words in the message strip).
        // One that can't be drawn is closed.
        _givingView.Visible = !Headless && _givingView.Show(player);
        // The rescue screen, over the menus as the giving screen is: they aren't drawn under it, nor the Devices list,
        // which would be drawn above it.
        _rescueView.Visible = !Headless && _rescueView.Show(player);
        _orbitView.MenuCovered = _givingView.Visible || _rescueView.Visible || player.GameMenu is not null;
        // The hyperspace and system menus, while one is open (stage 3c item 8).
        bool flight = screen is PlayerScreen.Hyperspace or PlayerScreen.System && player.FlightMenu is not null;
        _flightMenuView.MenuCovered = _givingView.Visible || _rescueView.Visible || player.GameMenu is not null;
        _flightMenuView.Visible = !Headless && _flightMenuView.Show(player, _systems.StoryRules) && (flight || player.SystemMenuIdle);
        // The star map over the space window while it's open (stage 6b item 7), in flight and orbit.
        _starMapView.Visible = !Headless && player.StarMapOpen && screen is PlayerScreen.Hyperspace or PlayerScreen.System or PlayerScreen.Orbit;
        // The Manifest's Devices list, while it's open in orbit or from those menus. One that can't be drawn is closed.
        _devicesView.Visible = !Headless && !_rescueView.Visible && (screen == PlayerScreen.Orbit || flight) && _devicesView.Show(player);
        // The title, message and status boxes (stage 6b item 6), drawn from this player's ship; the status message
        // not over what covers the status area (the landing's fuel, the cargo display, the roster, the Devices list, the giving, rescue
        // and selling screens), which draws its own there as UQM's does.
        _sisBoxesView.StatusCovered = _givingView.Visible || _rescueView.Visible || _devicesView.Visible || _sellingView.Visible
            || (flight && (player.FlightMenu?.CargoOpen == true || player.FlightMenu?.Roster is not null))
            || (screen == PlayerScreen.Orbit && (player.OrbitMenu?.CargoOpen == true || player.OrbitMenu?.Roster is not null
                || player.OrbitMenu?.Picking == true));
        _sisBoxesView.Visible = !Headless && _sisBoxesView.Show(player);
        // The radar (stage 6b item 8) while the flight menu's closed, not under the giving or rescue screens.
        _radarView.Visible = !Headless && !_givingView.Visible && !_rescueView.Visible && _radarView.Show(player);
        _scopeView.Visible = !Headless && _commView.Visible && !_givingView.Visible && !_rescueView.Visible;
        _scopeView.Paused = player.HostPaused;
        if (_devicesView.Broken && player.OpenMenu?.DeviceList is not null)
        {
            player.CloseDevices();   // not a key: in a story pause the keys are the talk's
            player.Notify("The Devices list couldn't be drawn.");
        }
        if (_rescueView.Broken && player.Rescue is not null)
        {
            player.PressMenu(MenuKey.Cancel);
            player.Notify("The rescue screen couldn't be drawn.");
        }
        if (_givingView.Broken && player.Trade is not null)
        {
            player.ToggleTrade();
            player.Notify("The giving screen couldn't be drawn.");
        }
        // The game menu (and the encounter's) in the status area, and "Really Quit?" in the middle of UQM's screen.
        _gameMenuView.Visible = !Headless && _gameMenuView.Show(player);
    }

    // The keys held as the giving screen closes (the Esc that closed it, an arrow as a talk closed it) are taken
    // there and then, the game's again only once they've come up: their repeats mustn't leave outfitting, the
    // Manifest, or move a reply (a guest's talk comes between frames, before the next key's handled). So are those
    // held as the rescue screen opens (the ship flying into the wreck): their repeats mustn't choose for the
    // player, nor a held Enter give at once.
    private void TradeClosed() =>
        _taken.TakeHeld(_down.Select(d => ((long)d.Key, (long)d.Value)), shut: true, except: (long)Key.F1);

    // The about screen, shown, is over every other: the first-run, content and save error screens are added
    // after it, and it would otherwise show unseen behind them, then over the game as they go (audit finding F34).
    private void AboutOnTop()
    {
        if (_about.Visible && _about.GetIndex() != _screens.GetChildCount() - 1)
            _screens.MoveChild(_about, -1);
    }

    // Whether the player's screen is one that can't be drawn (its content broken): the debug text has it in words.
    private bool Undrawn(PlayerScreen screen) => !SisScreen.DebugText && !Headless && screen switch
    {
        PlayerScreen.Battle => _battleView.Broken,
        PlayerScreen.Encounter => _encounterView.Broken,
        _ => false,
    };

    private void UpdateHud()
    {
        AboutOnTop();
        if (_player != null)
            _player.Status = _status;
        _paused.Visible = _player?.HostPaused == true && _host?.MenuHeld != true && _menu is null && _firstRun == null && _contentError == null && _saveError == null && _player.Screen != PlayerScreen.Intro;
        _paused.Text = _player?.HostPaused == true && _host == null ? "PAUSED by the host" : "PAUSED";
        // Those screens stand alone, and the menu's picture and Super Melee's cover the game's.
        bool alone = _firstRun != null || _contentError != null || _saveError != null || _melee is not null;
        _hud.Visible = SisScreen.DebugText && !alone && _menu is null;
        if (_hud.Visible)
        {
            _hud.Text = _player == null ? _status : string.Join("\n", _player.StatusLines());
            _hud.Size = new Vector2(_hud.Size.X, 0);   // as tall as its text
        }
        if (_player != null)
            _player.MessagesHidden = alone || _menu is not null;
        // The port's messages: the main menu's Load's own; before the game's there, the connection's.
        _strip.Show(alone || (_menu is not null && _menu.Phase != MainMenuPhase.Load) ? Array.Empty<string>()
            : _menu is not null ? new[] { MenuStatus() }
            : _player is null ? new[] { _status }
            : (_rescueView.Visible ? RescueView.Words : _player.Place is not null ? new[] { PlayerSession.PlaceKeys } : _givingView.Visible ? _givingView.Words : Array.Empty<string>())
                .Concat(_player.MessageLines(holdStatus: _host is null && !_connected))
                .Append(Undrawn(_player.Screen) ? "This screen couldn't be drawn. F3: what's on it, in words." : "").ToList());
    }

    // ---------------------------------------------------- quit / report

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            SaveGame();
            KeepMeleeSetup();
            ClosePortWithUpnp();
        }
        else if (what == NotificationApplicationFocusOut)
        {
            _reportView?.LetGo();   // the keys held come up elsewhere
            _sellingView?.LetGo();
            _player?.StarMapLetGo();
            MeleeLetGo();
            _down.Clear();
            _taken.Clear();
        }
    }

    private void Log(string message)
    {
        _log.Add($"[{_frames}] {message}");
        GD.Print(message);
    }

    /// <summary>Quits; nothing more runs a frame meanwhile.</summary>
    private void Quit(int code)
    {
        _running = false;
        ClosePortWithUpnp();
        GetTree().Quit(code);
    }

    /// <summary>
    /// The report's account of the game: the host's or the guest's (mode
    /// "none" if no game has been played), as it stands; kept as the game
    /// ends (<see cref="_lastGameReport"/>) for a report made at the main
    /// menu (stage 6a item 5).
    /// </summary>
    private Dictionary<string, object?> GameReport() => new()
    {
        ["mode"] = _host != null ? "host" : _melee != null ? "melee" : _player != null ? "client" : "none",
        ["player_id"] = _player?.PlayerId ?? _playerId,
        ["welcome"] = _welcome?.Result.ToString(),
        ["notice"] = _player?.Notice ?? "",
        ["talk"] = _player?.Talk,
        ["story_pause"] = _player?.Snapshot?.StoryPause,
        ["host_paused"] = _player?.Snapshot?.HostPaused,
        ["snapshot"] = _player?.Snapshot,
        // Each ship's autopilot as this player was last sent it (stage 6b item 2; the snapshot's tuple has no JSON of its own).
        ["autopilots"] = _player?.Snapshot?.Ships.Where(s => s.Autopilot is not null)
            .ToDictionary(s => s.Id, s => new[] { (int)s.Autopilot!.Value.X, s.Autopilot.Value.Y }),
        ["autopilot_words"] = _player?.AutopilotWords(),
        ["snapshots"] = new
        {
            full = _player?.SnapshotsFull ?? 0,
            deltas = _player?.SnapshotsDelta ?? 0,
            without_base = _player?.SnapshotsWithoutBase ?? 0,
            bad = _badSnapshots,
            bytes = _snapshotBytes,
            in_battle = _battleSnapshots,
            most_battle_bytes = _mostBattleBytes,
            most_marks = _mostMarks,
            most_own_marks = _mostOwnMarks,
        },
        ["battle"] = _player?.Battle is { } b
            ? new
            {
                id = b.Id, enemy = b.Enemy.Ship, ships = b.Fighters.Count, elements = b.Elements.Count,
                // The host's fleet ships and pick screen, as this player is sent them (stage 4b item 9).
                armadas = b.Fighters.Where(f => f.Armada is not null).Select(f => new
                {
                    player = f.PlayerId,
                    ship = f.Status.Ship,
                    picking = f.Armada!.Pick is not null,
                    ships = f.Armada.Ships.Select(s => new
                    {
                        slot = s.Slot, ship = s.Ship, crew = s.Crew, exit = s.Exit?.ToString(), flown = s.Flown, can_pick = s.CanPick,
                    }).ToList(),
                }).ToList(),
            }
            : null,
        // The sounds heard of what the snapshots carried (stage 6c item 4): each kind's count, the banks, any out of order.
        ["sounds"] = new
        {
            cues = new Dictionary<string, int>(_soundTally.Cues),
            banks = _soundTally.Banks.ToList(),
            out_of_order = _soundTally.OutOfOrder,
            late_frames = _player?.Heard.LateFrames ?? 0,
        },
        // What the client's sound played (stage 6c item 6): the logging backend's account, the program's so far.
        ["audio"] = AudioReport(),
        ["battle_notices"] = _player?.BattleNotices.Select(n => n.Kind.ToString()).ToList(),
        // The game over, and whether it was the victory with the host's flagship's slots (the endgame plan's item 6).
        ["game_over"] = _player?.GameOver,
        ["won"] = _player?.Won,
        ["victory_flagship"] = _player?.VictoryFlagship is { } vf
            ? new { drives = vf.Drives!.Select(b => (int)b).ToList(), jets = vf.Jets!.Select(b => (int)b).ToList(), modules = vf.Modules!.Select(b => (int)b).ToList() }
            : null,
        // The victory's ending (item 7): whether it has played through, its clock, each sequence's start and end.
        ["ending"] = _endingView.Report(),
        ["intro"] = _introView.Report(),
        // The credits and the out-takes (item 10): over or given up, their clock and speed, each out-take's events.
        ["credits"] = _creditsView.Report(),
        // Super Melee (stage 6d item 6): where it is, the setup, each battle's result; null in a story game.
        ["melee"] = MeleeReport(),
        // The host's fleet, on the host (stage 4b item 6; the wire sends it in the host's ship since item 9).
        ["fleet"] = _host?.World.Fleet.Ships.Select(f => new { race = f.Race, crew = f.Crew, captain = f.Captain, slot = f.Slot }).ToList(),
    };

    private void Finish(int code)
    {
        if (_finished)
            return;
        _finished = true;
        SaveGame();
        KeepMeleeSetup();
        if (_options.ScreenshotPath != null && !Headless)
            GetViewport().GetTexture().GetImage().SavePng(_options.ScreenshotPath);
        if (_options.ReportPath != null)
        {
            // The game played (or, at the main menu, the last one as it ended: stage 6a item 5), with the run's own.
            var report = Hosting != null || GuestGame ? GameReport() : _lastGameReport ?? GameReport();
            report["frames"] = _frames;
            report["status"] = _status;
            report["log"] = _log;
            report["menu"] = MenuReport();
            report["settings"] = SettingsReport();
            if (!SaveFiles.TryWrite(_options.ReportPath, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }),
                    out string? error))
                Log($"The report couldn't be written to {_options.ReportPath}: {error}");   // the quit goes on
        }
        Multiplayer.MultiplayerPeer?.Close();
        Quit(code);
    }
}
