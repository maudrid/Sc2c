// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using Crateris.Core.Combat;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Hyperspace;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Systems;
using Crateris.Core.Uqm;
using Crateris.Core.World;
using Crateris.Presentation;
using static Crateris.Core.Tests.WorldBattleTests;

namespace Crateris.Core.Tests;

/// <summary>
/// A wreck with something else in its place (the owner, 2026-12-24: a wreck
/// right on the starbase, which took the rescuer in instead): the ship stops
/// there whichever it touches first, its held keys not pushing it on, and
/// its player chooses which wreck to rescue, what to go to, or to fly on.
/// </summary>
[Trait("Topic", "combat")]
public class PlaceTests
{
    private const int Starbase = 0;

    private static PlaceThing Wreck(string id) => PlaceThing.OfWreck(id);

    private static PlaceThing World(int planet, int? moon = null) => PlaceThing.OfWorld((planet, moon));

    // g1 (and any of <paramref name="more"/>) lost in a fight fought where its ship stands: wrecks there.
    private static void Lose(GameWorld world, params string[] ids)
    {
        var wb = world.StartBattle(ids[0], Ilwrath);
        foreach (var id in ids.Skip(1))
        {
            Assert.True(world.LetIntoBattle(id));
            Run(world, 1);
        }
        for (int i = 0; i < 60 && !Warped(wb.Battle); ++i)
            Run(world, 1);
        foreach (var id in ids)
            Kill(wb.Battle, Fighter(wb, id).Starship);
        RunOut(world, wb);
        Assert.Equal(ids.Order(), world.Wrecks.Select(w => w.Id).Order());
    }

    // The game allied, the starbase open, with g1 (and more) wrecked right on a world by Earth, the host's ship free of its escape counter.
    private static GameWorld WreckedOn(int moon, int players = 2, params string[] more)
    {
        var world = InSol(players);
        world.TalkLibrary = TestContent.With(p => Comm.TalkLibrary.Load(p, ConversationScripts.Load(DataDir)));
        world.DialogueLocks = Comm.DialogueLocks.Load(DataDir);
        foreach (var f in new[] { "STARBASE_AVAILABLE", "RADIOACTIVES_PROVIDED", "MOONBASE_DESTROYED" })
            world.Story!.Set(f, 1);
        world.CommanderMet = true;
        foreach (var id in more.Prepend("g1"))
        {
            // By way of Luna: the starbase can't be orbited.
            world.PutInOrbit(id, Sol, Earth, Luna);
            var ip = world.Find(id)!.Ship.Ip!;
            ip.ReturnFromOrbit();
            PutAt(world, id, ip.MoonScreen[moon], 0);
            world.Find(id)!.Ship.Ip!.EscapeCounter = 250;   // not into it meanwhile
        }
        Lose(world, more.Prepend("g1").ToArray());
        return world;
    }

    private static int Facing(IpPoint from, IpPoint to) =>
        UqmMath.AngleToFacing(UqmMath.ArcTan((short)(to.X - from.X), (short)(to.Y - from.Y)));

    // The keys that fly a ship at a point of its screen.
    private static ShipInput Towards(IpFlight ip, IpPoint target)
    {
        int turn = (Facing(ip.Screen, target) - ip.Facing) & (UqmMath.Facings - 1);
        return turn == 0 ? ShipInput.Thrust : turn > UqmMath.Facings / 2 ? ShipInput.Left : ShipInput.Right;
    }

    // The host's ship put a way off a world on one side, facing it: Thrust flies it straight in.
    private static void PutOff(GameWorld world, IpPoint target, int side)
    {
        int angle = UqmMath.FacingToAngle(side);
        PutAt(world, "host", new IpPoint((short)(target.X + UqmMath.Cosine(angle, 40)), (short)(target.Y + UqmMath.Sine(angle, 40))),
            (side + UqmMath.Facings / 2) % UqmMath.Facings);
        world.Host.Ship.Place = null;
        world.TakePlaceOffers();
    }

    // The sides of the starbase with no other world between them and it.
    private static IEnumerable<int> FreeSides(IpFlight ip)
    {
        var target = ip.MoonScreen[Starbase];
        var others = ip.Worlds.Where(w => w.Moon != Starbase).Select(w => ip.ScreenOf(w)!.Value).ToList();
        var free = Enumerable.Range(0, UqmMath.Facings).Where(side => Enumerable.Range(0, 41).All(d =>
        {
            int angle = UqmMath.FacingToAngle(side);
            int x = target.X + UqmMath.Cosine(angle, (short)d), y = target.Y + UqmMath.Sine(angle, (short)d);
            return others.All(o => Math.Max(Math.Abs(o.X - x), Math.Abs(o.Y - y)) > 14);
        })).ToList();
        Assert.InRange(free.Count, UqmMath.Facings / 2, UqmMath.Facings);
        return free;
    }

    private static void PutAt(GameWorld world, string id, IpPoint at, int facing)
    {
        var ship = world.Find(id)!.Ship;
        var loc = IpGeometry.DisplayToLocation(at, IpGeometry.MaxZoomRadius);
        ship.Ip = IpFlight.Restore(world.Systems![Sol], IpFlight.AtRest(ship.Ip!.Save()) with
        {
            LocationX = loc.X, LocationY = loc.Y, ScreenX = at.X, ScreenY = at.Y, Facing = facing, WaitIntersect = 0,
        }, 0, 0, TestContent.Shapes);
    }

    // Whether a ship's within some pixels of a world of its view.
    private static bool ByAWorld(IpFlight ip, int reach) => ip.Worlds.Select(w => ip.ScreenOf(w)!.Value)
        .Any(at => Math.Abs(at.X - ip.Screen.X) <= reach && Math.Abs(at.Y - ip.Screen.Y) <= reach);

    private static ShipInput OnlyHost(string id, ShipInput keys) => id == "host" ? keys : ShipInput.None;

    private static PlaceOffer FlyInto(GameWorld world, IpPoint target, int frames = 300)
    {
        for (int i = 0; i < frames; ++i)
        {
            Run(world, 1, id => OnlyHost(id, Towards(world.Host.Ship.Ip!, target)));
            if (world.TakePlaceOffers() is { Count: > 0 } offers)
                return Assert.Single(offers);
            Assert.Equal(Activity.InnerSystem, world.Host.Ship.Activity);
        }
        throw new InvalidOperationException("nothing offered");
    }

    /// <summary>The owner's report: a wreck on the starbase. From every side the rescuer comes from, it stops there, and isn't docked or pushed on by the key it's flying with.</summary>
    [ContentFact]
    public void AWreckOnTheStarbaseStopsTheShipForItsPlayerToChooseFromEverySide()
    {
        var world = WreckedOn(Starbase);
        var host = world.Host.Ship;
        foreach (int side in FreeSides(host.Ip!))
        {
            PutOff(world, host.Ip!.MoonScreen[Starbase], side);
            Run(world, 1);
            var offer = FlyInto(world, host.Ip!.MoonScreen[Starbase]);
            Assert.Equal("host", offer.Player);
            Assert.Equal(new[] { Wreck("g1"), World(Earth, Starbase) }, offer.Things);
            var at = host.Ip.Location;
            // Thrust still held (the player's screen not showing the choice yet): it stays, however long it's held.
            Run(world, 60, id => OnlyHost(id, ShipInput.Thrust));
            Assert.Equal((Activity.InnerSystem, at), (host.Activity, host.Ip.Location));
            Assert.Empty(world.TakePlaceOffers());
        }
        // The wreck chosen: crew given from where the ship stopped.
        Assert.Equal(new[] { "g1" }, world.RescuesFor("host").Select(w => w.Id));
        Assert.Equal(RescueRefusal.None, world.Revive("host", "g1", 5));
        Assert.False(world.Find("g1")!.Ship.Wreck);
        // And then the starbase, still a choice there.
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", World(Earth, Starbase)));
        Run(world, 1);
        Assert.Equal(Activity.Starbase, host.Activity);
        Assert.Null(host.Place);
    }

    [ContentFact]
    public void WithoutAWreckOrTheCrewToRescueItTheStarbaseDocksAsEver()
    {
        foreach (bool wreck in new[] { false, true })
        {
            var world = WreckedOn(Starbase);
            var host = world.Host.Ship;
            if (wreck)
                host.Hold.SetCrew(1);
            else
                Assert.Equal(RescueRefusal.None, world.Revive(NextTo(world), "g1", 1));
            PutOff(world, host.Ip!.MoonScreen[Starbase], 0);
            for (int i = 0; i < 300 && host.Activity != Activity.Starbase; ++i)
                Run(world, 1, id => OnlyHost(id, Towards(host.Ip!, host.Ip!.MoonScreen[Starbase])));
            Assert.Equal(Activity.Starbase, host.Activity);
            Assert.Empty(world.TakePlaceOffers());
        }

        // The host by the wreck, flying free.
        static string NextTo(GameWorld world)
        {
            PutOff(world, world.Host.Ship.Ip!.MoonScreen[Starbase], 0);
            FlyInto(world, world.Host.Ship.Ip!.MoonScreen[Starbase]);
            return "host";
        }
    }

    [ContentFact]
    public void FlyingOnPassesOverWhatsThereUntilTheShipIsWellClear()
    {
        int clear = 0;
        foreach (int side in FreeSides(WreckedOn(Starbase).Host.Ship.Ip!))
        {
            var world = WreckedOn(Starbase);
            var host = world.Host.Ship;
            var starbase = host.Ip!.MoonScreen[Starbase];
            PutOff(world, starbase, side);
            Run(world, 1);
            FlyInto(world, starbase);
            Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", null));
            // Straight on over the starbase and its wreck, asked nothing again; the keys taken at once.
            int frames = 0;
            for (; frames < 200 && host.Place is not null; ++frames)
            {
                Run(world, 1, id => OnlyHost(id, ShipInput.Thrust));
                Assert.NotEqual(Activity.Starbase, host.Activity);
                Assert.Empty(world.TakePlaceOffers());
            }
            Assert.InRange(frames, 5, 199);
            if (host.Activity == Activity.Orbit)
                continue;   // on into Earth or Luna behind it, no wreck there
            ++clear;
            // Back (from the side free of other worlds): asked again.
            PutOff(world, starbase, side);
            Assert.Equal(new[] { Wreck("g1"), World(Earth, Starbase) }, FlyInto(world, starbase).Things);
        }
        Assert.InRange(clear, 4, UqmMath.Facings);
    }

    [ContentFact]
    public void TheKeysMoveTheShipOnOnceTheyveComeUpAndTheTimeToAnswerIsPast()
    {
        // A player whose menu closed unanswered (a story's talk came up) isn't stuck there.
        var world = WreckedOn(Starbase);
        var host = world.Host.Ship;
        PutOff(world, host.Ip!.MoonScreen[Starbase], 0);
        FlyInto(world, host.Ip!.MoonScreen[Starbase]);
        var at = host.Ip!.Location;
        Run(world, 3);
        Run(world, 5, id => OnlyHost(id, ShipInput.Thrust));   // come up, but too soon
        Assert.Equal(at, host.Ip.Location);
        Run(world, 55);
        Run(world, 5, id => OnlyHost(id, ShipInput.Thrust));   // still, 68 frames after the stop
        Assert.Equal(at, host.Ip.Location);
        Run(world, 4);
        Run(world, 5, id => OnlyHost(id, ShipInput.Thrust));
        Assert.NotEqual(at, host.Ip.Location);
        Assert.True(host.Place is { FlyingOn: true });
        Assert.Equal(RescueRefusal.Moved, world.ChoosePlace("host", World(Earth, Starbase)));
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", null));   // an answer too late says nothing
    }

    [ContentFact]
    public void SeveralWrecksOnTheStarbaseAreEachAChoice()
    {
        var world = WreckedOn(Starbase, 4, "g2", "g3");
        var host = world.Host.Ship;
        PutOff(world, host.Ip!.MoonScreen[Starbase], 3);
        var offer = FlyInto(world, host.Ip!.MoonScreen[Starbase]);
        Assert.Equal(new[] { Wreck("g1"), Wreck("g2"), Wreck("g3"), World(Earth, Starbase) }, offer.Things);
        // Any of them, one after another, the ship staying meanwhile.
        foreach (var id in new[] { "g3", "g1" })
        {
            Assert.Equal(RescueRefusal.None, world.Revive("host", id, 2));
            Run(world, 5);
        }
        Assert.Equal(new[] { "g2" }, world.Wrecks.Select(w => w.Id));
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", World(Earth, Starbase)));
        Run(world, 1);
        Assert.Equal(Activity.Starbase, host.Activity);
    }

    [ContentFact]
    public void AMoonsOrbitAndAPlanetsInnerSystemAreChosenTheSame()
    {
        // A wreck on Luna, into orbit there.
        var world = WreckedOn(Luna);
        var host = world.Host.Ship;
        PutOff(world, host.Ip!.MoonScreen[Luna], 5);
        Assert.Equal(new[] { Wreck("g1"), World(Earth, Luna) }, FlyInto(world, host.Ip!.MoonScreen[Luna]).Things);
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", World(Earth, Luna)));
        Run(world, 1);
        Assert.Equal((Activity.Orbit, (int?)Luna), (host.Activity, host.OrbitedWorld!.Value.Moon));

        // A wreck on Mercury in the outer view, into its inner system.
        var outer = InSol(2);
        foreach (var id in new[] { "g1", "host" })
        {
            outer.PutInOrbit(id, Sol, 0, null);
            var ip = outer.Find(id)!.Ship.Ip!;
            ip.ReturnFromOrbit();
            // Off its edge, to the outer view, by the planet.
            for (int i = 0; i < 400 && ip.InnerPlanet is not null; ++i)
                Run(outer, 1, p => p == id ? ShipInput.Thrust : ShipInput.None);
            Assert.Null(ip.InnerPlanet);
            ip.Stop();
        }
        Lose(outer, "g1");
        host = outer.Host.Ship;
        // Out of the planet's reach and back.
        for (int i = 0; i < 200 && ByAWorld(host.Ip!, 30); ++i)
            Run(outer, 1, id => OnlyHost(id, ShipInput.Thrust));
        outer.TakePlaceOffers();
        host.Place = null;
        PlaceOffer? offer = null;
        for (int i = 0; i < 600 && offer is null; ++i)
        {
            Assert.Null(host.Ip!.InnerPlanet);
            Run(outer, 1, id => OnlyHost(id, Towards(host.Ip!, host.Ip!.PlanetScreen[0])));
            offer = outer.TakePlaceOffers().SingleOrDefault();
        }
        Assert.Contains(World(0), offer!.Things);
        Assert.Equal(Wreck("g1"), offer.Things[0]);
        Assert.Equal(RescueRefusal.None, outer.ChoosePlace("host", World(0)));
        Run(outer, 1);
        Assert.Equal((Activity.InnerSystem, (int?)0), (host.Activity, host.Ip!.InnerPlanet));
    }

    // A game in hyperspace by a star, g1's wreck on it, the host's ship a way off it, facing it.
    private static (GameWorld World, Star Star) OnAStar()
    {
        var world = InSol(2);
        var star = world.Systems!.Map.Stars[Sol];
        foreach (var id in new[] { "g1", "host" })
        {
            world.PutInHyperspace(id);
            var ship = world.Find(id)!.Ship;
            ship.AppearFrames = 0;
            ship.Flight.PlaceAtUniverse(star.X, star.Y);
            ship.Flight.StarJustLeft = Sol;
            ship.Flight.Stop();
        }
        world.Host.Ship.Flight.LogX += 1200;
        Lose(world, "g1");
        world.Host.Ship.Flight.StarJustLeft = null;
        world.Host.Ship.Flight.Facing = (ushort)UqmMath.AngleToFacing(UqmMath.ArcTan(-1, 0));
        world.TakePlaceOffers();
        return (world, star);
    }

    private static PlaceOffer FlyOnto(GameWorld world, int frames = 400)
    {
        for (int i = 0; i < frames; ++i)
        {
            Run(world, 1, id => OnlyHost(id, ShipInput.Thrust));
            if (world.TakePlaceOffers() is { Count: > 0 } offers)
                return Assert.Single(offers);
            Assert.Null(world.Host.Ship.Entry);
        }
        throw new InvalidOperationException("nothing offered");
    }

    [ContentFact]
    public void AWreckOnAStarIsAChoiceOfTheStarOrTheWreck()
    {
        var (world, star) = OnAStar();
        var host = world.Host.Ship;
        Assert.Equal(new[] { Wreck("g1"), PlaceThing.OfStar(Sol) }, FlyOnto(world).Things);
        var at = (host.Flight.LogX, host.Flight.LogY);
        Run(world, 40, id => OnlyHost(id, ShipInput.Thrust));
        Assert.Equal((at, null), ((host.Flight.LogX, host.Flight.LogY), host.Entry));
        // Flying on, over the star.
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", null));
        for (int i = 0; i < 200 && host.Place is not null; ++i)
        {
            Run(world, 1, id => OnlyHost(id, ShipInput.Thrust));
            Assert.Null(host.Entry);
        }
        Assert.Null(host.Place);

        // The star.
        (world, star) = OnAStar();
        host = world.Host.Ship;
        FlyOnto(world);
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", PlaceThing.OfStar(Sol)));
        Run(world, 1);
        Assert.Equal((int?)star.Number, host.Entry?.Star);
        for (int i = 0; i < 100 && host.Entry is not null; ++i)
            Run(world, 1);
        Assert.Equal((Activity.OuterSystem, (int?)Sol, null), (host.Activity, host.SystemStar, host.Place));

        // The wreck.
        (world, _) = OnAStar();
        FlyOnto(world);
        Assert.Equal(RescueRefusal.None, world.Revive("host", "g1", 4));
        Assert.False(world.Find("g1")!.Ship.Wreck);
    }

    [ContentFact]
    public void AWreckOnThePortalIsAChoiceOfThePortalOrTheWreck()
    {
        GameWorld Make()
        {
            var (world, _) = OnAStar();
            foreach (var id in new[] { "g1", "host" })
                world.Find(id)!.Ship.Flight.PlaceAtUniverse(StarMap.ArilouPortalX, StarMap.ArilouPortalY);
            world.Host.Ship.Flight.LogX += 1200;
            world.Story!.Set("ARILOU_SPACE", 1);   // OPENING: it stays open
            world.Story.Set("ARILOU_SPACE_COUNTER", 9);
            return world;
        }
        var world = Make();
        var host = world.Host.Ship;
        Assert.Equal(new[] { Wreck("g1"), PlaceThing.OfPortal }, FlyOnto(world).Things);
        Run(world, 40, id => OnlyHost(id, ShipInput.Thrust));
        Assert.Null(host.Entry);
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", PlaceThing.OfPortal));
        for (int i = 0; i < 100 && !host.InQuasiSpace; ++i)
            Run(world, 1);
        Assert.True(host.InQuasiSpace);
        // Closed while its player chooses: refused, still there to choose again.
        world = Make();
        FlyOnto(world);
        world.Story!.Set("ARILOU_SPACE", 0);
        world.Story.Set("ARILOU_SPACE_COUNTER", 0);
        Assert.Equal(RescueRefusal.Moved, world.ChoosePlace("host", PlaceThing.OfPortal));
        Assert.Equal(RescueRefusal.None, world.Revive("host", "g1", 4));
    }

    [Fact]
    public void AWreckInABattlesMarkerIsAChoiceOfTheBattleOrTheWreck()
    {
        GameWorld Make(out WorldBattle battle)
        {
            var world = NewWorld(3);
            Lose(world, "g1");
            battle = world.StartBattle("host", Ilwrath);
            FlyIn(world, "g2");
            Assert.Null(battle.FighterOf("g2"));
            Assert.Equal(new[] { Wreck("g1"), PlaceThing.OfBattle(battle.Id) }, Assert.Single(world.TakePlaceOffers()).Things);
            Run(world, 5);
            Assert.Null(battle.FighterOf("g2"));   // nor on the frames after
            return world;
        }
        var world = Make(out var wb);
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("g2", PlaceThing.OfBattle(wb.Id)));
        Run(world, 1);
        Assert.NotNull(wb.FighterOf("g2"));
        Assert.Null(world.Find("g2")!.Ship.Place);

        world = Make(out wb);
        Assert.Equal(RescueRefusal.None, world.Revive("g2", "g1", 3));
        // The battle over as its player chooses it: gone.
        for (int i = 0; i < 60 && !Warped(wb.Battle); ++i)
            Run(world, 1);
        Kill(wb.Battle, wb.Enemy);
        RunOut(world, wb);
        Assert.Equal(RescueRefusal.Moved, world.ChoosePlace("g2", PlaceThing.OfBattle(wb.Id)));
    }

    [Fact]
    public void OnlyWhatWasOfferedToAShipStillThereCanBeChosen()
    {
        var world = NewWorld(3);
        Lose(world, "g1");
        Assert.Equal(RescueRefusal.Moved, world.ChoosePlace("host", PlaceThing.OfPortal));   // not stopped anywhere
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", null));
        Assert.Equal(RescueRefusal.NoOne, world.ChoosePlace("nobody", null));
        FlyIn(world, "host");
        Assert.Equal(new[] { Wreck("g1") }, Assert.Single(world.TakePlaceOffers()).Things);
        Assert.Equal(RescueRefusal.Moved, world.ChoosePlace("host", PlaceThing.OfPortal));   // not there
        Assert.Equal(RescueRefusal.Moved, world.ChoosePlace("host", Wreck("g1")));   // a wreck is given crew
        Assert.Equal(RescueRefusal.None, world.Revive("host", "g1", 3));
        Assert.True(world.Host.Ship.Place is { FlyingOn: true });   // nothing else there: its keys at once
    }

    [Fact]
    public void AStopIsForgottenAsItsPlayerLeavesThoughTheHostHasPaused()
    {
        foreach (bool paused in new[] { false, true })
        {
            var world = NewWorld(3);
            Lose(world, "g1");
            FlyIn(world, "g2");
            var g2 = world.Find("g2")!.Ship;
            Assert.NotNull(g2.Place);
            world.SetHostPause(paused);
            world.Leave("g2");
            Assert.Equal(JoinResult.Rejoined, world.Join("g2", "Guest 2"));
            Assert.Null(g2.Place);
        }
    }

    /// <summary>A choice refused, its menu closed: the ship's keys are its player's again, not held till the time to answer is past.</summary>
    [ContentFact]
    public void ARefusedChoiceGivesTheKeysBackAtOnce()
    {
        var world = WreckedOn(Starbase);
        var host = world.Host.Ship;
        PutOff(world, host.Ip!.MoonScreen[Starbase], 0);
        FlyInto(world, host.Ip!.MoonScreen[Starbase]);
        var at = host.Ip!.Location;
        Run(world, 3);
        world.SetHostPause(true);
        Assert.Equal(RescueRefusal.HostPaused, world.ChoosePlace("host", World(Earth, Starbase)));
        world.SetHostPause(false);
        Run(world, 3);
        Run(world, 6, id => OnlyHost(id, ShipInput.Thrust));
        Assert.NotEqual(at, host.Ip.Location);
        Assert.Equal(Activity.InnerSystem, host.Activity);
    }

    /// <summary>A guest's star map message on its way as their ship stopped: a course set then doesn't fly it on from under the menu, nor one held through a pause.</summary>
    [ContentFact]
    public void ACourseSetAsTheShipStopsIsRefusedUntilItsPlayerAnswers()
    {
        var (world, star) = OnAStar();
        var host = world.Host.Ship;
        FlyOnto(world);
        var at = (host.Flight.LogX, host.Flight.LogY);
        var course = StarMapMessage.Set((short)(star.X - 500), star.Y);
        Assert.Equal(StarMapRefusal.InTheWay, world.OnStarMap("host", course));
        world.SetHostPause(true);
        Assert.Equal(StarMapRefusal.Held, world.OnStarMap("host", course));
        Run(world, 100);   // however long
        world.SetHostPause(false);
        Run(world, 60);
        Assert.Equal((at, null), ((host.Flight.LogX, host.Flight.LogY), host.Flight.Autopilot));
        Assert.Equal(StarMapRefusal.None, world.OnStarMap("host", StarMapMessage.Opened));   // the rest are taken
        Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", null));
        Assert.Equal(StarMapRefusal.None, world.OnStarMap("host", course));
        Run(world, 60);
        Assert.NotEqual(at, (host.Flight.LogX, host.Flight.LogY));
    }

    /// <summary>A choice made, but refused, or a battle that can't be joined yet: the menu is closed, so a course set then is taken.</summary>
    [ContentFact]
    public void ACourseSetAfterAChoiceThatCameToNothingIsTaken()
    {
        foreach (bool refused in new[] { true, false })
        {
            var (world, star) = OnAStar();
            var host = world.Host.Ship;
            WorldBattle? battle = null;
            if (!refused)
            {
                var g1 = world.Find("g1")!.Ship.Flight;
                Assert.Equal(JoinResult.Joined, world.Join("g2", "Guest 2"));
                world.UndockShown("g2");
                world.PutInHyperspace("g2");
                var g2 = world.Find("g2")!.Ship;
                g2.AppearFrames = 0;
                (g2.Flight.LogX, g2.Flight.LogY, g2.Flight.StarJustLeft) = (g1.LogX, g1.LogY, Sol);
                battle = world.StartBattle("g2", Ilwrath);
            }
            FlyOnto(world);
            if (battle is null)
            {
                world.SetHostPause(true);
                Assert.Equal(RescueRefusal.HostPaused, world.ChoosePlace("host", PlaceThing.OfStar(Sol)));
                world.SetHostPause(false);
            }
            else
            {
                battle.Battle.BattleCounter[0] = byte.MaxValue;   // no room for another ship
                Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", PlaceThing.OfBattle(battle.Id)));
            }
            var at = (host.Flight.LogX, host.Flight.LogY);
            Run(world, 5);
            Assert.Equal((at, null), ((host.Flight.LogX, host.Flight.LogY), battle?.FighterOf("host")));
            Assert.Equal(StarMapRefusal.None, world.OnStarMap("host", StarMapMessage.Set(star.X - 500, star.Y)));
            Run(world, 60);
            Assert.NotEqual(at, (host.Flight.LogX, host.Flight.LogY));
        }
    }

    /// <summary>On the autopilot too: it's off, or it would fly the ship on from under the menu.</summary>
    [ContentFact]
    public void AShipOnItsAutopilotStopsThereAndItsPlayerChooses()
    {
        foreach (bool wreckAlone in new[] { false, true })
        {
            var (world, star) = OnAStar();
            var host = world.Host.Ship;
            if (wreckAlone)
                foreach (var id in new[] { "g1", "host" })
                    world.Find(id)!.Ship.Flight.LogY += 4000;   // clear of the star
            host.Flight.Autopilot = wreckAlone ? ((short)(star.X - 400), host.Flight.UniverseY) : (star.X, star.Y);
            PlaceOffer? offer = null;
            for (int i = 0; i < 600 && offer is null; ++i)
            {
                Run(world, 1);
                Assert.Null(host.Entry);
                offer = world.TakePlaceOffers().SingleOrDefault();
            }
            Assert.Equal(wreckAlone ? new[] { Wreck("g1") } : new[] { Wreck("g1"), PlaceThing.OfStar(Sol) }, offer!.Things);
            var at = (host.Flight.LogX, host.Flight.LogY);
            Run(world, 100);
            Assert.Equal((at, null), ((host.Flight.LogX, host.Flight.LogY), host.Flight.Autopilot));
            Assert.Equal(RescueRefusal.None, world.Revive("host", "g1", 1));
            if (wreckAlone)
                continue;
            Assert.Equal(RescueRefusal.None, world.ChoosePlace("host", PlaceThing.OfStar(Sol)));
            Run(world, 1);
            Assert.Equal((int?)Sol, host.Entry?.Star);
        }
    }

    // ------------------------------------------------------------ the player's screen

    private static ShipSnapshot Ship(string id, bool wreck = false) =>
        new ShipSnapshot(id, id, false, ShipKind.Escort, 0, 0, 0, 0, 0, 0, 0, 0, 0, false, false,
            Activity.InnerSystem, Sol, Earth, 0, 0, 0, 0, 0, 0, null, null, 0, 0, 0, 0)
        {
            Wrecked = wreck,
            Hold = new HoldSnapshot(wreck ? 0 : 10, 0, 0, new int[ShipHold.Categories], 0),
            Modules = new ShipModules(Enumerable.Repeat(ShipModules.EmptyDrive, ShipModules.DriveSlotCount).ToArray(),
                Enumerable.Repeat(ShipModules.EmptyJet, ShipModules.JetSlotCount).ToArray(),
                Enumerable.Repeat(ShipModules.EmptyModule, ShipModules.ModuleSlotCount).ToArray(), 10).Save(),
        };

    private static WorldSnapshot Snapshot(long frame, params ShipSnapshot[] ships) => new(frame, 2155, 1, 1, ships);

    private static BattleNotice Offer(params PlaceThing[] things) => new(BattleNoticeKind.RescueOffer, Other: things[0].Wreck, Things: things);

    private static PlayerSession Session(params string[] wrecks)
    {
        var me = new PlayerSession(WorldBattleTests.Systems.Value, null, "me", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(Snapshot(1, wrecks.Select(w => Ship(w, wreck: true)).Prepend(Ship("me")).ToArray()));
        return me;
    }

    [ContentFact]
    public void TheMenuOffersEachWreckTheStarbaseAndFlyingOn()
    {
        var me = Session("w1", "w2");
        int opened = 0;
        me.RescueOpened += () => opened++;
        me.ShowBattleNotice(Offer(Wreck("w1"), Wreck("w2"), World(Earth, Starbase), World(Earth, Luna), World(Earth), PlaceThing.OfBattle(3)));
        Assert.Equal((1, null), (opened, me.Rescue));
        var menu = Assert.IsType<PlaceMenu>(me.Place);
        Assert.Equal(new[] { "Rescue w1", "Rescue w2", "Go to the starbase", "Go to the moon", "Go to the planet", "Join the battle", "Fly on" },
            menu.Rows(me.Snapshot).Select(me.PlaceWords));
        Assert.Equal(0, menu.Selected);
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));   // the ship waits
        me.ToggleTrade();
        Assert.Equal((null, "Close the menu first."), (me.Trade, me.Notice));

        // The second wreck: its rescue screen, choosing among those here, and Esc back to the menu.
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);
        Assert.Equal("w2", me.Rescue!.Wreck);
        Assert.Equal(new[] { "w1", "w2" }, me.Rescue.Choices(me.Snapshot, "me").Select(s => s.Id));
        me.PressMenu(MenuKey.Cancel);
        Assert.Equal((null, menu, 1), (me.Rescue, me.Place, menu.Selected));
        Assert.Empty(me.TakePlaceChoices());   // still there

        // Crew given: back to the menu without it, before a snapshot says so.
        me.PressMenu(MenuKey.Select);
        me.PressMenu(MenuKey.Select);
        Assert.Equal(("w2", 1), me.TakeRevive());
        Assert.Null(me.Rescue);
        Assert.Equal("Rescue w1", me.PlaceWords(menu.Rows(me.Snapshot)[0]));
        Assert.Equal("Go to the starbase", me.PlaceWords(menu.Rows(me.Snapshot)[1]));
        // Refused after all: it's there again.
        me.RescueRefused(RescueRefusal.NoRoom);
        Assert.Equal("Rescue w2", me.PlaceWords(menu.Rows(me.Snapshot)[1]));
        // Of two given crew one refused, not said which: both back, till a snapshot shows the one revived.
        var both = Session("w1", "w2");
        both.ShowBattleNotice(Offer(Wreck("w1"), Wreck("w2"), World(Earth, Starbase)));
        for (int i = 0; i < 2; ++i)
        {
            both.PressMenu(MenuKey.Select);
            both.PressMenu(MenuKey.Select);
        }
        both.RescueRefused(RescueRefusal.NoRoom);
        both.Observe(Snapshot(2, Ship("me"), Ship("w1", wreck: true), Ship("w2")));
        Assert.Equal(new[] { "Rescue w1", "Go to the starbase", "Fly on" }, both.Place!.Rows(both.Snapshot).Select(both.PlaceWords));
        // The other revived by a friend: gone, the row lit kept on what it was on.
        var lit = menu.Rows(me.Snapshot)[menu.Selected];
        me.Observe(Snapshot(2, Ship("me"), Ship("w1"), Ship("w2", wreck: true)));
        Assert.Equal(lit, menu.Rows(me.Snapshot)[menu.Selected]);
        Assert.Equal("Rescue w2", me.PlaceWords(menu.Rows(me.Snapshot)[0]));

        // The starbase: told the host once, the menu closed, the keys the ship's once they've come up.
        while (menu.Rows(me.Snapshot)[menu.Selected] != World(Earth, Starbase))
            me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);
        Assert.Null(me.Place);
        Assert.Equal(new PlaceThing?[] { World(Earth, Starbase) }, me.TakePlaceChoices());
        Assert.Empty(me.TakePlaceChoices());
        Assert.Equal(ShipInput.None, me.NextInput(ShipInput.Thrust));
        me.NextInput(ShipInput.None);
        Assert.Equal(ShipInput.Thrust, me.NextInput(ShipInput.Thrust));
    }

    /// <summary>An Enter or Esc held a little long does one thing: it gives no crew, nor flies on, on the screen it brings up.</summary>
    [ContentFact]
    public void AKeyHeldOnFromTheMenuToTheRescueScreenOrBackDoesNothingMore()
    {
        var me = Session("w1", "w2");
        me.ShowBattleNotice(Offer(Wreck("w1"), Wreck("w2"), World(Earth, Starbase)));
        void Hold(MenuKey key)
        {
            me.PressMenu(key);
            for (int i = 0; i < 10; ++i)
                me.PressMenu(key, repeat: true);
        }
        Hold(MenuKey.Select);
        Assert.Equal(("w1", (null, 0)), (me.Rescue!.Wreck, (me.TakeRevive()?.Wreck, me.TakePlaceChoices().Count)));
        Hold(MenuKey.Cancel);
        Assert.Equal((null, 0), (me.Rescue, me.TakePlaceChoices().Count));
        Assert.NotNull(me.Place);
        me.PressMenu(MenuKey.Select);
        Hold(MenuKey.Select);
        Assert.Equal(("w1", 1), me.TakeRevive());
        Assert.Null(me.Rescue);
        Assert.NotNull(me.Place);
        // The arrows' repeats move still.
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Down, repeat: true);
        Assert.Equal(2, me.Place!.Selected);
    }

    /// <summary>An away player's ship, a wreck in the snapshots, leaves them as it's revived: so does its row.</summary>
    [ContentFact]
    public void AnAwayPlayersWreckRevivedByAnotherLeavesTheMenu()
    {
        var me = Session("w1", "w2");
        me.ShowBattleNotice(Offer(Wreck("w1"), Wreck("w2")));
        me.Observe(Snapshot(2, Ship("me"), Ship("w2", wreck: true)));
        Assert.Equal(new[] { "Rescue w2", "Fly on" }, me.Place!.Rows(me.Snapshot).Select(me.PlaceWords));
        me.Observe(Snapshot(3, Ship("me")));
        Assert.Null(me.Place);
        Assert.Equal(new PlaceThing?[] { null }, me.TakePlaceChoices());
        // The offer ahead of its snapshots: the one held says nothing.
        me.Observe(Snapshot(4, Ship("me")));
        me.ShowBattleNotice(Offer(Wreck("w1"), Wreck("w2")));
        me.Observe(Snapshot(4, Ship("me")));
        Assert.Equal(3, me.Place!.Rows(me.Snapshot).Count);
    }

    [ContentFact]
    public void AnAwayPlayerRevivedIsNamedThoughTheirShipLeavesTheSnapshots()
    {
        var me = Session();
        me.Observe(Snapshot(2, Ship("me"), Ship("w1", wreck: true) with { Name = "Ann" }));
        me.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "w1"));
        me.PressMenu(MenuKey.Select);
        me.Observe(Snapshot(3, Ship("me")));
        me.ShowBattleNotice(new BattleNotice(BattleNoticeKind.Revived, Crew: 1, Other: "w1", Text: BattleNotice.Rescuer));
        Assert.Equal("You gave Ann's wreck 1 crew: it flies again.", me.Notice);
    }

    [ContentFact]
    public void FlyingOnIsToldTheHostHoweverTheMenuCloses()
    {
        var things = new[] { Wreck("w1"), World(Earth, Starbase) };
        // Esc; "Fly on", the last row, up from the first; the rescue screen alone closed; the game's end.
        foreach (var close in new Action<PlayerSession>[]
        {
            me => me.PressMenu(MenuKey.Cancel),
            me => { me.PressMenu(MenuKey.Up); me.PressMenu(MenuKey.Select); },
            me => me.ShowBattleNotice(new BattleNotice(BattleNoticeKind.GameOver)),
            me => me.Observe(Snapshot(9, Ship("me") with { Activity = Activity.Orbit }, Ship("w1", wreck: true))),
        })
        {
            var me = Session("w1");
            me.ShowBattleNotice(Offer(things));
            Assert.NotNull(me.Place);
            close(me);
            Assert.Equal((null, null), (me.Place, me.Rescue));
            Assert.Equal(new PlaceThing?[] { null }, me.TakePlaceChoices());
        }
        // A wreck alone: its rescue screen at once, as before, the host told as it closes.
        var alone = Session("w1", "w2");
        alone.ShowBattleNotice(new BattleNotice(BattleNoticeKind.RescueOffer, Other: "w1"));
        Assert.Null(alone.Place);
        Assert.Equal(new[] { "w1" }, alone.Rescue!.Choices(alone.Snapshot, "me").Select(s => s.Id));   // the other isn't in reach
        alone.PressMenu(MenuKey.Cancel);
        Assert.Equal(new PlaceThing?[] { null }, alone.TakePlaceChoices());
        // Two wrecks, both given crew: nothing's left, so on.
        var two = Session("w1", "w2");
        two.ShowBattleNotice(Offer(Wreck("w1"), Wreck("w2")));
        for (int i = 0; i < 2; ++i)
        {
            Assert.NotNull(two.Place);
            two.PressMenu(MenuKey.Select);
            two.PressMenu(MenuKey.Select);
            Assert.Equal(i == 0 ? "w1" : "w2", two.TakeRevive()!.Value.Wreck);
        }
        Assert.Null(two.Place);
        Assert.Equal(new PlaceThing?[] { null }, two.TakePlaceChoices());
    }

    [ContentFact]
    public void TheHostsPauseKeepsTheMenu()
    {
        var me = Session("w1");
        me.ShowBattleNotice(Offer(Wreck("w1"), World(Earth, Starbase)));
        me.Observe(Snapshot(2, Ship("me"), Ship("w1", wreck: true)) with { HostPaused = true });
        me.PressMenu(MenuKey.Down);
        me.PressMenu(MenuKey.Select);
        Assert.NotNull(me.Place);
        Assert.Equal("The host has paused the game.", me.Notice);
        Assert.Empty(me.TakePlaceChoices());
    }

    // ------------------------------------------------------------ on the wire and through the host

    [Fact]
    public void AnOfferGoesThroughTheWire()
    {
        foreach (var notice in new[]
        {
            Offer(Wreck("w1"), Wreck("w2"), World(Earth, Starbase), World(4), PlaceThing.OfStar(Sol), PlaceThing.OfPortal, PlaceThing.OfBattle(7)),
            new BattleNotice(BattleNoticeKind.RescueOffer, Other: "w1"),
        })
        {
            var got = BattleNotice.Decode(notice.Encode());
            Assert.Equal(notice.Things, got.Things);
            Assert.Equal(notice with { Things = null }, got with { Things = null });
        }
        var bad = Offer(Wreck("w1"), new PlaceThing((PlaceKind)9)).Encode();
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(bad));
        var many = Offer(Enumerable.Repeat(Wreck("w1"), BattleNotice.MostThings + 1).ToArray()).Encode();
        Assert.Throws<InvalidDataException>(() => BattleNotice.Decode(many));
    }

    [ContentFact]
    public void AGuestsChoiceReachesTheHostsWorld()
    {
        var host = HostSession.New(new GameSettings(), NewGameData.Load(DataDir, WorldBattleTests.Systems.Value.Map), "host", "Host",
            WorldBattleTests.Systems.Value,
            TestContent.Shapes).Alone();
        var world = host.World;
        world.BattleKit = Kit();
        world.EncounterRaces = new HashSet<string>();
        host.Hello(1, "g1", "Guest 1", Protocol.Version);
        host.Hello(2, "g2", "Guest 2", Protocol.Version);
        foreach (var id in new[] { "g1", "g2" })
            world.UndockShown(id);
        foreach (var id in new[] { "g1", "g2" })
        {
            world.PutInOrbit(id, Sol, Earth, Luna);
            world.Find(id)!.Ship.Ip!.ReturnFromOrbit();
        }
        Lose(world, "g1");
        var g2 = world.Find("g2")!.Ship;
        // Away from Luna and back.
        for (int i = 0; i < 200 && ByAWorld(g2.Ip!, 30); ++i)
            Run(world, 1, id => id == "g2" ? ShipInput.Thrust : ShipInput.None);
        BattleNotice? offer = null;
        for (int i = 0; i < 400 && offer is null; ++i)
        {
            world.SubmitInput("g2", world.Frame + 1, Towards(g2.Ip!, g2.Ip!.MoonScreen[Luna]));
            host.Step(ShipInput.None);
            offer = host.TakeBattleNotices().Guests.Where(n => n.Peer == 2).Select(n => n.Notice)
                .FirstOrDefault(n => n.Kind == BattleNoticeKind.RescueOffer);
        }
        Assert.Equal(new[] { Wreck("g1"), World(Earth, Luna) }, offer!.Things);
        Assert.Equal(RescueRefusal.NoOne, host.GuestChoosePlace(9, -1, 0, -1));
        Assert.Equal(RescueRefusal.Moved, host.GuestChoosePlace(2, 999, 0, -1));
        Assert.Equal(RescueRefusal.Moved, host.GuestChoosePlace(2, (int)PlaceKind.World, Earth, Starbase));   // not there
        Assert.Equal(RescueRefusal.None, host.GuestChoosePlace(2, (int)PlaceKind.World, Earth, Luna));
        host.Step(ShipInput.None);
        Assert.Equal(Activity.Orbit, g2.Activity);
    }

    [ContentFact]
    public void TheMenuIsDrawnLowInTheSpaceWindowTheRowChosenLit()
    {
        var text = TestContent.With(OrbitScreenText.Load);
        var rows = new[] { "Rescue Guest 1", "Go to the starbase", "Fly on" };
        var box = text.PlaceBox("What now?", rows, 1);
        Assert.Equal(new[] { OrbitScreenText.ConfirmText, OrbitScreenText.ConfirmText, OrbitScreenText.ConfirmHighlight, OrbitScreenText.ConfirmText },
            box.Texts.Select(t => t.Color));
        var background = box.Rects[^1];
        Assert.Equal(OrbitScreenText.ShadowBoxBackground, background.Color);
        Assert.Equal((OrbitScreenText.ConfirmWidth <= background.Width, 42), (true, background.Height));
        Assert.Equal(UqmCanvas.SpaceHeight - OrbitScreenText.PlaceBoxFoot, background.Y + background.Height);
        // Within the space window, however long a name.
        var wide = text.PlaceBox("What now?", new[] { "Rescue " + new string('W', 200) }, 0).Rects[0];
        Assert.InRange(wide.X, 0, UqmCanvas.SpaceWidth - wide.Width);
    }

}
