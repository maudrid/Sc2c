// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Melee;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.World;
using Crateris.Presentation;

namespace Crateris.Core.Tests;

/// <summary>
/// Super Melee's screen as a whole (stage 6d item 7), by its keys and painted
/// with the content's pictures: each of its screens over the last, "Really
/// Quit?" and the pause over them, the battle as everyone sees it.
/// </summary>
[Trait("Topic", "melee")]
public sealed class MeleeScreenTests
{
    private const int Bottom = MeleeBattle.Bottom, Top = MeleeBattle.Top;
    private static readonly URect Whole = new(0, 0, ScreenRaster.Width, ScreenRaster.Height);
    private static readonly URect Space = new(0, 0, UqmCanvas.SpaceWidth, UqmCanvas.SpaceHeight);
    // The box in the middle: DoConfirmExit's, 80 by 22 with its shadow.
    private static readonly URect Quit = QuitBox();

    private static URect QuitBox()
    {
        const int w = OrbitScreenText.ConfirmWidth + 4, h = OrbitScreenText.ConfirmHeight + 4;
        return new URect((ScreenRaster.Width - w) / 2, (ScreenRaster.Height - h) / 2, w, h);
    }

    private static readonly MeleeSetup Sides = new(
        new MeleeSide(MeleeControl.Standard, MeleeTeam.Of("Tops", new[] { MeleeShip.Vux, MeleeShip.Spathi })),
        new MeleeSide(MeleeControl.Human, MeleeTeam.Of("Bottoms", new[] { MeleeShip.Syreen, MeleeShip.Orz })));

    private sealed class Shown
    {
        private readonly Dictionary<string, SpriteSheet> _sheets = new();
        private readonly Func<string, SpriteSheet> _load;
        private readonly ColorMaps _maps = new();
        private readonly Dictionary<string, UqmFont> _fonts;
        private readonly ContentPackage _content;
        public readonly GameStrings Strings;
        public readonly MeleeSession Session;
        public MeleeHost Melee => (MeleeHost)Session;
        public readonly MeleeScreen Screen;

        public Shown(ContentPackage p, MeleeSetup? setup = null, bool guest = false)
        {
            _content = p;
            var animations = new AnimationSheets(p);
            _load = s => SpriteSheet.Load(animations, s);
            _maps.Set(BinaryTable.Load(p, "colortable.main")[0]);
            Strings = GameStrings.Load(p);
            _fonts = new[] { "starcon", "tiny", "micro" }.ToDictionary(f => f, f => UqmFont.Load(p, "font." + f));
            var screen = new MeleeSetupScreen(setup ?? Sides, PrebuiltTeams.All(Strings), null, null, null, 0);
            Session = guest ? new MeleeGuest(screen, MeleeSetupScreenTests.Ships, own: false) : new MeleeHost(screen, BattleReplay.Kit.Value, () => 77);
            Screen = new MeleeScreen(Session, Canvas, Raster(), MeleeSetupScreenTests.Ships, Strings, f => _fonts[f], RaceString);
            Session.Advance(0);
        }

        public string RaceString(ShipDescription d, int i) => StringTable.Load(_content, d.RaceStrings!)[i];

        private SpriteSheet Sheet(string s) => _sheets.TryGetValue(s, out var sheet) ? sheet : _sheets[s] = _load(s);

        public SpriteImage Image(string s, int i) => Sheet(s).Render(i, _maps);

        public ScreenRaster Raster() => new(Image, f => _fonts[f]);

        public UqmCanvas Canvas() => new(s => Sheet(s).Count, (s, i) =>
        {
            var f = Image(s, i);
            return new URect(-f.HotSpotX, -f.HotSpotY, f.Width, f.Height);
        }, _fonts.ToDictionary(f => f.Key, f => f.Value.Leading));

        public void Until(Func<bool> done, MeleeScript? script = null)
        {
            for (int frames = 0; !done(); ++frames)
            {
                Assert.True(frames < 4000, $"not there: {Melee.Phase}, {Melee.Pick?.State}");
                script?.Next(Melee);
                Melee.Advance(MeleeHost.FrameTicks);
                Screen.FollowPause();
            }
        }

        public void Play(string keys)
        {
            var script = MeleeScript.Parse(keys);
            Until(() => script.Done, script);
            script.Next(Melee);
        }

        public void Kill(int side)
        {
            var ship = Melee.Battle!.Sides[side].Flying!.Ship;
            ship.RaceDesc!.CrewLevel = 0;
            ship.Ship!.LifeSpan = 0;
            ship.Ship.StateFlags |= ElementFlags.NonSolid;
        }

        public byte[] Now => Screen.Raster.Rgba.ToArray();
    }

    // How many of the pixels in a rectangle differ, but for those in another.
    private static int Differ(byte[] a, byte[] b, URect within, URect? but = null)
    {
        int n = 0;
        for (int y = within.Y; y < within.Y + within.H; ++y)
            for (int x = within.X; x < within.X + within.W; ++x)
            {
                if (but is { } r && x >= r.X && x < r.X + r.W && y >= r.Y && y < r.Y + r.H)
                    continue;
                int i = (y * ScreenRaster.Width + x) * 4;
                if (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2])
                    ++n;
            }
        return n;
    }

    /// <summary>The setup screen's keys, "Really Quit?" over it put back as it goes, and the last picture as it's left.</summary>
    [ContentFact]
    public void TheSetupScreensKeysAndReallyQuitOverIt() => TestContent.With(p =>
    {
        // Battle! flashes, and the panel where it is.
        var it = new Shown(p);
        var panel = new URect(250, 70, 70, 80);
        var opened = it.Now;
        Assert.True(Differ(opened, new byte[opened.Length], Whole) > 30_000);
        it.Play("none:10");
        Assert.Equal(0, Differ(opened, it.Now, Whole, panel));
        it.Play("menuleft,none:3,select,none:2");
        Assert.Equal(MeleeSetupState.Pick, it.Melee.Setup.State);
        Assert.True(Differ(opened, it.Now, Whole, panel) > 5000);   // the ship pick over the fleets
        it.Play("cancel,none:2,cancel,none:3");
        Assert.Equal(MeleeSetupState.Menu, it.Melee.Setup.State);
        Assert.Equal(0, Differ(opened, it.Now, Whole, panel));

        it.Play("down,none:3");   // off Battle!: nothing flashes but the entry
        var before = it.Now;
        it.Play("f10,none:3");
        Assert.NotNull(it.Melee.Quit);
        var no = it.Now;
        Assert.Equal(0, Differ(before, no, Whole, panel with { W = 0 }) - Differ(before, no, Quit));
        Assert.True(Differ(before, no, Quit) > 1000);
        it.Play("menuleft,none:2");
        var yes = it.Now;
        Assert.InRange(Differ(no, yes, Quit), 20, 300);   // the answers' colours
        Assert.Equal(Differ(no, yes, Quit), Differ(no, yes, Whole));
        it.Play("menuleft,none:2");
        Assert.Equal(0, Differ(no, it.Now, Whole));
        it.Play("select,none:1");
        Assert.Null(it.Melee.Quit);
        Assert.Equal(0, Differ(before, it.Now, Whole, new URect(250, 145, 70, 95)));
        // Yes leaves it: its picture, without the box, for the menu to fade out.
        it.Play("f10,none:3,menuleft,select");
        Assert.Equal(MeleePhase.Closed, it.Melee.Phase);
        Assert.Equal(0, Differ(before, it.Now, Quit));
        Assert.Equal(0, Differ(before, it.Now, Whole, new URect(250, 145, 70, 95)));
    });

    /// <summary>The battle over the picks' screen: the top side's ship's panel above, the bottom's below, each ship's own as it comes; no minimap; the setup screen whole after it.</summary>
    [ContentFact]
    public void TheBattleIsOnePictureTheTopSidesShipAbove() => TestContent.With(p =>
    {
        var it = new Shown(p);
        var opened = it.Now;
        var panel = new URect(250, 70, 70, 80);
        it.Play("select,until:pick,none:2");
        Assert.True(Differ(it.Now, new byte[opened.Length], MeleePickDrawing.BoxOf(Top)) > 2000);
        Assert.Equal(0, Differ(it.Now, new byte[opened.Length], new URect(UqmCanvas.SpaceWidth, 0, 64, 240)));   // no panel yet
        it.Play("right,none:2,fire,until:battle");
        it.Until(() => it.Melee.BattleSoFar.Frames >= 1);

        void Panels()
        {
            // What the panels' own drawing gives for the ships that should be there.
            var canvas = it.Canvas();
            var status = new BattleStatus(canvas);
            foreach (var (side, slot) in new[] { (Top, BattleStatus.EnemySlot), (Bottom, BattleStatus.PlayerSlot) })
            {
                var f = it.Melee.Battle!.Sides[side].Flying!;
                var d = MeleeSetupScreenTests.Ships[f.Kind.Id()];
                var s = side == Top ? it.Melee.Shown!.Enemy : it.Melee.Shown!.Fighters[0].Status;
                status.Init(slot, new StatusShip(d.Graphics.Icons, d.Graphics.Captain, s.MaxCrew, s.MaxEnergy,
                        (d.Flags & ShipFlags.CrewImmune) != 0, BattleScreen.PlayerCaptain(f.Kind.Id(), d.Flags), false,
                        it.RaceString(d, 1), it.RaceString(d, f.Ship.CaptainsNameIndex)),
                    new StatusState(s.Crew, s.Energy, s.Flags, s.ElementCrew, s.LifeSpan, s.Gone, s.CaptainSpecial, s.Marks));
            }
            var want = it.Raster();
            want.Paint(canvas.Drawn);
            Assert.True(Differ(want.Rgba, new byte[want.Rgba.Length], new URect(256, 0, 64, 240)) > 5000);
            Assert.Equal(0, Differ(want.Rgba, it.Now, new URect(256, 0, 64, 240)));
        }
        Panels();
        // The space window: the battle's own camera's, call for call, and no minimap over its corner.
        var alone = new BattleScreen(it.Canvas(), (_, _) => new StatusShip(null, null, 1, 1, false, false, false, "", ""), minimap: false);
        var space = it.Raster();
        int compared = 0;
        BattleSnapshot? last = null;
        void Frame()
        {
            if (it.Melee.Shown is not { } b || ReferenceEquals(b, last))
                return;
            last = b;
            space.Paint(alone.Frame(b with { Fighters = Array.Empty<BattleFighterSnapshot>() }, "", BattleSpace.SizeOf)!);
            Assert.Equal(b.Camera, alone.View.Camera);
            if (b.Camera.Frame % 20 != 1)
                return;
            ++compared;
            Assert.Equal(0, Differ(space.Rgba, it.Now, Space));
        }
        Frame();
        it.Melee.Turned += Frame;
        it.Play("none:100");
        Assert.True(compared > 4);

        // F10 and the pause over it, each put back.
        it.Melee.Turned -= Frame;
        var fighting = it.Now;
        Assert.True(it.Melee.TogglePause());
        it.Play("none:10");
        var paused = it.Now;
        var image = it.Image(MeleeScreen.PauseSheet, 0);
        var box = new URect((320 - image.Width) / 2, (240 - image.Height) / 2, image.Width, image.Height);
        Assert.True(Differ(fighting, paused, box) > 500);
        Assert.Equal(0, Differ(fighting, paused, Whole, box));
        // Lifted, and the battle on in the same frame: nothing of the picture's left on it.
        var frame = it.Melee.BattleSoFar.Frames;
        it.Melee.TogglePause();
        it.Melee.Advance(MeleeHost.FrameTicks * 3);
        Assert.True(it.Melee.BattleSoFar.Frames > frame);
        var on = it.Now;
        it.Screen.FollowPause();
        Assert.Equal(0, Differ(on, it.Now, Whole));
        it.Play("f10,none:3");
        fighting = it.Now;
        it.Play("select,none:1");
        Assert.True(Differ(fighting, it.Now, Quit) > 1000);

        // Given up: its last picture stays as it fades, then the setup screen, as it was.
        it.Play("f10,none:3,menuleft,select");
        Assert.Equal(MeleePhase.FromBattle, it.Melee.Phase);
        Assert.True(Differ(it.Now, new byte[opened.Length], new URect(256, 0, 64, 240)) > 5000);
        it.Play("until:setup,none:2");
        Assert.Equal(0, Differ(opened, it.Now, Whole, panel));
    });

    /// <summary>The pause's picture gone from a screen nothing's drawn over again (a pick's), and before the battle's next frame, not over it.</summary>
    [ContentFact]
    public void ThePausesPictureIsTakenAwayBeforeAnythingIsDrawnAgain() => TestContent.With(p =>
    {
        var paused = new Shown(p);
        var straight = new Shown(p);
        var image = paused.Image(MeleeScreen.PauseSheet, 0);
        var box = new URect((320 - image.Width) / 2, (240 - image.Height) / 2, image.Width, image.Height);
        paused.Play("select,until:pick,none:5");
        var pick = paused.Now;
        Assert.True(paused.Melee.TogglePause());
        paused.Play("none:3");
        Assert.True(Differ(pick, paused.Now, box) > 500);
        paused.Melee.TogglePause();
        paused.Play("none:3");
        Assert.Equal(0, Differ(pick, paused.Now, box));

        // The ship left alone in the middle, its trail going out under the picture.
        paused.Play("fire,until:battle");
        straight.Play("select,until:pick,none:5,fire,until:battle");
        var fighting = new[] { paused, straight };
        foreach (var it in fighting)
        {
            it.Until(() => it.Melee.BattleSoFar.Frames >= 20);
            it.Kill(Top);
            it.Melee.Input.BattleKeyDown(0, BattleInput.Thrust);
            it.Until(() => it.Melee.BattleSoFar.Frames >= 45);
            it.Melee.Input.BattleKeyUp(0, BattleInput.Thrust);
        }
        int differed = 0;
        for (int frame = 46; frame < 60; ++frame)
        {
            foreach (var it in fighting)
                it.Until(() => it.Melee.BattleSoFar.Frames >= frame);
            Assert.Equal(paused.Melee.BattleSoFar, straight.Melee.BattleSoFar);
            Assert.Equal(0, Differ(paused.Now, straight.Now, Whole));
            var before = paused.Now;
            Assert.True(paused.Melee.TogglePause());
            paused.Screen.FollowPause();
            paused.Melee.TogglePause();
            foreach (var it in fighting)
                for (int turns = 0, now = it.Melee.BattleSoFar.Frames; it.Melee.BattleSoFar.Frames == now; ++turns)
                {
                    Assert.True(turns < 100);
                    it.Melee.Advance(1);   // no frame of the screen's between
                }
            differed += Differ(before, straight.Now, box) > 0 ? 1 : 0;
            Assert.Equal(0, Differ(paused.Now, straight.Now, Whole));
            paused.Screen.FollowPause();
            Assert.Equal(0, Differ(paused.Now, straight.Now, Whole));
        }
        Assert.True(differed > 3, $"{differed} frames changed what's under the picture");
    });

    /// <summary>A side's next ship has its panel in the slot, and the game over both boxes over the battle's last picture.</summary>
    [ContentFact]
    public void TheNextShipsPanelAndTheGameOver() => TestContent.With(p =>
    {
        var it = new Shown(p);
        it.Play("select,until:pick,fire,until:battle,none:40");
        var slot = new URect(256 + 10, 0, 40, BattleStatus.ShipInfoHeight - 12);   // the race's name and its picture, between the gauges
        var first = it.Now;
        it.Kill(Top);
        it.Until(() => it.Melee.Pick!.State == MeleePickState.Pick);
        Assert.Equal(0, Differ(first, it.Now, slot));   // the last's stays till the next comes
        it.Play("until:battle,none:30");
        Assert.True(Differ(first, it.Now, slot) > 300);
        var playing = it.Now;
        it.Kill(Top);
        it.Until(() => it.Melee.Pick!.State == MeleePickState.Over);
        it.Play("none:2");
        foreach (int side in new[] { Top, Bottom })
            Assert.True(Differ(playing, it.Now, MeleePickDrawing.BoxOf(side)) > 5000);
        Assert.Equal(0, Differ(playing, it.Now, slot));
        Assert.Null(it.Screen.ElementPlace(0));
    });

    /// <summary>A guest who watches sees what the host does, to the pixel: the picks with the cursors, every frame of the battle, the next pick, the game over (stage 6d item 8).</summary>
    [ContentFact]
    public void AGuestSeesTheHostsPictures() => TestContent.With(p =>
    {
        var (host, guest) = (new Shown(p), new Shown(p, guest: true));
        var melee = (MeleeGuest)guest.Session;
        Assert.Equal(JoinResult.Joined, host.Melee.Hello(5, Protocol.EncodeHandshake(new Protocol.Hello("ann", "Ann", false)))!.Result);
        void Step(MeleeScript? script = null)
        {
            script?.Next(host.Melee);
            host.Melee.Advance(MeleeSession.FrameTicks);
            foreach (var (_, state) in host.Melee.StateUpdates())
                melee.ReceiveState(state);
            foreach (var (_, frame) in host.Melee.FrameUpdates())
                melee.ReceiveFrame(frame);
            melee.Advance(MeleeSession.FrameTicks);
            host.Melee.GuestKeys(5, melee.Keys());
        }
        void Play(string keys, Action? each = null)
        {
            var script = MeleeScript.Parse(keys);
            for (int n = 0; !script.Done; ++n)
            {
                Assert.True(n < 4000, $"not there: {host.Melee.Phase}, {melee.Phase}");
                Step(script);
                each?.Invoke();
            }
        }
        Play("none:20");
        // The setup screen: the same but for the controls (the host's side is the network's to her) and the lit entry.
        Assert.Equal(0, Differ(host.Now, guest.Now, new URect(0, 0, 245, ScreenRaster.Height)));
        Play("select,until:pick,left,left,thrust,none:20");
        // The picks: the other's cursor flashes slowly, so all but its slot.
        Assert.Equal((1, 5, false), melee.Pick!.CursorOf(Bottom));
        Assert.InRange(Differ(host.Now, guest.Now, Whole), 0, 700);
        Play("thrust,right,right,right,fire,until:battle,none:4");
        int frames = 0;
        Play("thrust:20,fire:20,none:20", () =>
        {
            Assert.Equal(host.Melee.BattleSoFar.Frames, melee.BattleSoFar.Frames);
            Assert.Equal(0, Differ(host.Now, guest.Now, Whole));
            ++frames;
        });
        Assert.InRange(frames, 60, 70);
        foreach (int side in new[] { Top, Bottom, Bottom })
        {
            host.Kill(side);
            for (int n = 0; host.Melee.Fighting; ++n)
            {
                Assert.True(n < 400, "still fighting");
                Step();
            }
            Play(host.Melee.Pick!.CursorOf(Bottom) is null ? "none:40" : "none:4,fire,none:40");
        }
        Assert.Equal((MeleePickState.Over, MeleePickState.Over), (host.Melee.Pick!.State, melee.Pick.State));
        Assert.Equal(0, Differ(host.Now, guest.Now, Whole));
    });

    /// <summary>Everyone's camera is UQM's, both ships in view as its own is, all through the battles UQM's own code fought.</summary>
    [ContentTheory]
    [InlineData("standard-1")]
    [InlineData("good-2")]
    [InlineData("awesome-3")]
    public void TheCameraIsTheBattlesBothShipsInView(string name)
    {
        MeleeBattleView? shown = null;
        var view = new BattleView();
        int both = 0, frames = 0;
        MeleeReplay.Run(name, melee =>
        {
            shown ??= new MeleeBattleView(melee, 3);
            if (shown.Snapshot() is not { } b)
                return;
            ++frames;
            view.Follow(b, MeleeBattleView.Viewer);
            Assert.False(view.Own);
            Assert.Equal((melee.Battle.Camera, 0, 0), (view.Camera, view.OffsetX, view.OffsetY));
            var me = b.Fighters[0];
            if (b.Enemy.Gone || me.Status.Gone || b.Enemy.Crew == 0 || me.Status.Crew == 0 || frames <= 3)
                return;   // a wreck isn't followed: the camera closes in on who's left; it finds the first two in as many frames
            ++both;
            foreach (var (x, y) in new[] { (b.EnemyX, b.EnemyY), (me.X, me.Y) })
            {
                var c = view.Camera;
                Assert.InRange(c.Display(x, c.OrgX), 0, UqmCanvas.SpaceWidth);
                Assert.InRange(c.Display(y, c.OrgY), 0, UqmCanvas.SpaceHeight);
            }
        });
        Assert.True(both > 100 && frames >= both, $"{both} of {frames}");
    }
}
