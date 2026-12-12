// Attack on Crateris
// Copyright (C) 2026 Attack on Crateris contributors.
//
// This program is free software; you can redistribute it and/or modify
// it under the terms of the GNU General Public License as published by
// the Free Software Foundation; either version 2 of the License, or
// (at your option) any later version.

using System.Text.Json;
using System.Text.Json.Nodes;
using Crateris.Core.Comm;
using Crateris.Core.Content;
using Crateris.Core.Data;
using Crateris.Core.Net;
using Crateris.Core.Session;
using Crateris.Core.Story;
using Crateris.Core.Systems;
using Crateris.Core.World;
using Crateris.Presentation;
using static Crateris.Core.Tests.WorldBattleTests;

namespace Crateris.Core.Tests;

/// <summary>
/// Devices held by ships (the stage 3c plan's item 5, part 1; the owner's
/// answer to its question 5): each ship's devices, the talks' reads and
/// writes of them, the reads outside talks, the hand-over, the leavers'
/// containers, the save and the wire, and the markers to other players,
/// wrecks and containers (question 12).
/// </summary>
[Trait("Topic", "story")]
public class ShipDevicesTests
{
    private static readonly string DataDir = Path.Combine(AppContext.BaseDirectory, "data");
    private static readonly StoryRules Rules = StoryRules.Load(DataDir);
    private static SystemCatalog Systems => SystemGroupTests.Systems.Value;

    // Device numbers (globdata.h's).
    private const int Spawner = 0, Pet = 1, Bomb = 2, Sun = 3, Rosy = 4, Ultron0 = 7, Ultron2 = 9, Maidens = 11,
        Taalo = 17, Artifact2 = 25, LunarBase = 27;

    private static GameWorld NewGame(int guests = 1)
    {
        var world = GameWorld.NewGame(new GameSettings(), NewGameData.Load(DataDir, Systems.Map), "host", "Host", Systems,
            TestContent.Shapes);
        for (int i = 1; i <= guests; ++i)
        {
            string id = guests == 1 ? "guest" : $"g{i}";
            Assert.Equal(JoinResult.Joined, world.Join(id, guests == 1 ? "Guest" : $"Guest {i}"));
            world.UndockShown(id);
        }
        return world;
    }

    private static int Star(GameWorld world, string special) =>
        world.Systems!.Map.Stars.Single(s => s.Special == special).Number;

    // ---------------------------------------------------------------- the talks

    // A recorded start of a script's, its state replaced (UQM's one ship's fields, the TestShip's devices and
    // the story's record from them), the talk started.
    private static Talk Started(ContentPackage package, string script, params (string Field, int Value)[] state)
    {
        var start = JsonNode.Parse(TalkTests.Recorded(script)[0].GetRawText())!.AsObject();
        var fields = new JsonObject();
        foreach (var (f, v) in state)
            fields[f] = v;
        start["state"] = fields;
        return TalkTests.Start(package, script, JsonDocument.Parse(start.ToJsonString()).RootElement);
    }

    [ContentFact]
    public void ATalkReadsTheAnsweringShipsDevicesAndTheStorysRecordWhereItsTheStorysCheck()
    {
        TestContent.With(package =>
        {
            // The Supox: the Ultron found but aboard another ship is read as UQM's once given back (5), so they
            // neither give a second nor ask after its repairs; aboard the answerer's, its repair level.
            var supox = Started(package, "supox", ("ULTRON_CONDITION", 1));
            var ship = (TalkTests.TestShip)supox.Ship;
            Assert.Equal(1, supox.Get("ULTRON_CONDITION"));
            ship.HeldDevices = new SortedSet<int> { Ultron2 };
            Assert.Equal(3, supox.Get("ULTRON_CONDITION"));
            ship.HeldDevices = new SortedSet<int>();
            Assert.Equal(Talk.UltronElsewhere, supox.Get("ULTRON_CONDITION"));
            // The Utwig read the answerer's alone (utwigc.c:800-806): no Ultron, none, whoever else has it.
            var utwig = Started(package, "utwig", ("ULTRON_CONDITION", 1));
            ((TalkTests.TestShip)utwig.Ship).HeldDevices = new SortedSet<int>();
            Assert.Equal(0, utwig.Get("ULTRON_CONDITION"));
            // Given back (5, no device), every talk reads it so.
            var back = Started(package, "utwig", ("ULTRON_CONDITION", 5));
            Assert.Empty(((TalkTests.TestShip)back.Ship).HeldDevices);
            Assert.Equal(5, back.Get("ULTRON_CONDITION"));
            // The Druuge's Trident: sold once (their only check), whoever holds it; the starbase asks the answerer's.
            var druuge = Started(package, "druuge", ("ARTIFACT_2_ON_SHIP", 1));
            ((TalkTests.TestShip)druuge.Ship).HeldDevices = new SortedSet<int>();
            Assert.Equal(1, druuge.Get("ARTIFACT_2_ON_SHIP"));
            var starbase = Started(package, "starbas", ("ARTIFACT_2_ON_SHIP", 1), ("STARBASE_AVAILABLE", 1));
            ((TalkTests.TestShip)starbase.Ship).HeldDevices = new SortedSet<int>();
            Assert.Equal(0, starbase.Get("ARTIFACT_2_ON_SHIP"));
            // Every other device: the answerer's alone, with no shared field to read.
            Assert.Equal(0, starbase.Get("MAIDENS_ON_SHIP"));
            ((TalkTests.TestShip)starbase.Ship).HeldDevices = new SortedSet<int> { Maidens };
            Assert.Equal(1, starbase.Get("MAIDENS_ON_SHIP"));
            // The Chmmr read the bomb aboard a guest's ship as aboard (since stage 3c item 11: only their
            // readiness asks whether the host answers, Talk.HostAnswering; ChmmrTests).
            var chmmr = Started(package, "chmmr", ("UTWIG_BOMB_ON_SHIP", 1), ("TALKING_PET_ON_SHIP", 1));
            var chmmrShip = (TalkTests.TestShip)chmmr.Ship;
            Assert.Equal((1, 1), (chmmr.Get("UTWIG_BOMB_ON_SHIP"), chmmr.Get("TALKING_PET_ON_SHIP")));
            chmmrShip.IsHost = false;
            Assert.Equal((1, 1), (chmmr.Get("UTWIG_BOMB_ON_SHIP"), chmmr.Get("TALKING_PET_ON_SHIP")));
        });
    }

    [ContentFact]
    public void ATalksWritesGoToTheAnsweringShipAndARecordedOnesToTheStoryToo()
    {
        TestContent.With(package =>
        {
            var talk = Started(package, "supox");
            var ship = (TalkTests.TestShip)talk.Ship;
            talk.Set("ULTRON_CONDITION", 1);
            Assert.Equal(new[] { Ultron0 }, ship.HeldDevices);
            Assert.Equal(1, talk.Story.Get("ULTRON_CONDITION"));
            talk.Set("ULTRON_CONDITION", 5);   // given back: no device, the record 5
            Assert.Empty(ship.HeldDevices);
            Assert.Equal(5, talk.Story.Get("ULTRON_CONDITION"));
            talk.Set("MAIDENS_ON_SHIP", 1);
            Assert.Equal(new[] { Maidens }, ship.HeldDevices);
            Assert.Throws<InvalidOperationException>(() => talk.Story.Get("MAIDENS_ON_SHIP"));   // no shared field
            Assert.Throws<InvalidOperationException>(() => talk.Set("MAIDENS_ON_SHIP", 2));      // past its bit
            // The spawner and the Lunar base stay the story's.
            talk.Set("PORTAL_SPAWNER_ON_SHIP", 1);
            Assert.Equal(1, talk.Story.Get("PORTAL_SPAWNER_ON_SHIP"));
            Assert.Equal(new[] { Maidens }, ship.HeldDevices);
            // Each write is recorded as UQM's (the recordings stand).
            Assert.Contains(talk.Events, e => e is StateSet { Field: "MAIDENS_ON_SHIP", Value: 1 });
        });
    }

    [ContentFact]
    public void TheUltronIsOneShipsAndItsRecordTheStorys()
    {
        // The set-up's (and a talk's) Ultron: one ship's device, by its repair level, the story's record with it
        // (the Utwig's and the Pkunk's meetings with it are UtwigSupoxTests' and OrzPkunkTests').
        var world = NewGame();
        world.SetDevice("guest", "ULTRON_CONDITION", 4);
        Assert.Equal((4, 0), (world.Device("guest", "ULTRON_CONDITION"), world.Device("host", "ULTRON_CONDITION")));
        Assert.Equal(new[] { 10 }, world.Find("guest")!.Ship.Hold.Devices);
        Assert.Empty(world.Host.Ship.Hold.Devices);
        Assert.Equal(4, world.Story!.Get("ULTRON_CONDITION"));   // the record
    }

    // ---------------------------------------------------------------- reads outside talks

    [ContentFact]
    public void ProcyonsGuardAndTanakasBrotherReadAnyPlayersShip()
    {
        // genchmmr.c:108 and genshof.c:58, 119: any player's ship holding the Sun Device or the Maidens.
        var world = NewGame();
        var procyon = GameWorld.TalkWorlds.Single(w => w.Special == "CHMMR_DEFINED" && w.Race == "ILWRATH_SHIP");
        Assert.False(world.Story!.HeldByAnyShip("SUN_DEVICE_ON_SHIP"));
        Assert.False(procyon.Guarded(world.Story, () => true));
        world.SetDevice("guest", "SUN_DEVICE_ON_SHIP");
        Assert.True(world.Story.HeldByAnyShip("SUN_DEVICE_ON_SHIP"));
        Assert.True(procyon.Guarded(world.Story, () => true));
        Assert.True(world.AnyShipHolds("SUN_DEVICE_ON_SHIP"));
        Assert.False(world.AnyShipHolds("MAIDENS_ON_SHIP"));
        Assert.Throws<ArgumentException>(() => world.Story.HeldByAnyShip("MOONBASE_ON_SHIP"));   // shared: the story's own
        // A leaver's container isn't a ship.
        world.Leave("guest");
        Assert.False(world.AnyShipHolds("SUN_DEVICE_ON_SHIP"));
    }

    // ---------------------------------------------------------------- the hand-over

    [ContentFact]
    public void ADeviceIsHandedOverCloseByAsFuelIs()
    {
        var world = NewGame();
        world.SetDevice("host", "TALKING_PET_ON_SHIP");
        world.SetDevice("host", "ROSY_SPHERE_ON_SHIP");
        world.Host.Ship.Hold.ResourceUnits = 100;
        Gift Device(int device, string from = "host", string to = "guest", uint units = 0) =>
            new(from, to, units, new int[ShipHold.Categories], 0, Device: device);
        // Not held, or not one a ship holds (the spawner and the Lunar base are everyone's), or no such device.
        Assert.Equal(TradeRefusal.NotEnough, world.Give(Device(Taalo)));
        Assert.Equal(TradeRefusal.Nothing, world.Give(Device(Spawner)));
        Assert.Equal(TradeRefusal.Nothing, world.Give(Device(LunarBase)));
        Assert.Equal(TradeRefusal.Nothing, world.Give(Device(14)));   // a data plate: never listed
        Assert.Equal(TradeRefusal.Nothing, world.Give(Device(60)));
        // Close by (both in hyperspace, within a screen: the guest undocked from the host): it goes, with RU too.
        Assert.Equal(TradeRefusal.None, world.Give(Device(Pet, units: 10)));
        Assert.Equal(new[] { Rosy }, world.Host.Ship.Hold.Devices);
        Assert.Equal(new[] { Pet }, world.Find("guest")!.Ship.Hold.Devices);
        Assert.Contains(Device(Pet, units: 10), world.TakeGifts());
        // The bomb can be carried and handed over by anyone (only used aboard the host's: question 5).
        world.SetDevice("guest", "UTWIG_BOMB_ON_SHIP");
        Assert.Equal(TradeRefusal.None, world.Give(Device(Bomb, "guest", "host")));
        Assert.Equal(1, world.Device("host", "UTWIG_BOMB_ON_SHIP"));
        // One of a kind the receiver holds: refused (the Ultron in another state).
        world.SetDevice("host", "ULTRON_CONDITION", 1);
        PlayerTalkShip.SetDeviceOf(world, world.Find("guest")!, "ULTRON_CONDITION", 3);
        Assert.Equal(TradeRefusal.HasOne, world.Give(Device(Ultron0)));
        // Too far: a screen away in hyperspace, or another system.
        world.Find("guest")!.Ship.Flight.LogX += 100000;
        Assert.Equal(TradeRefusal.DeviceTooFar, world.Give(Device(Rosy)));
        Assert.Equal(TradeRefusal.None, world.Give(Device(0, units: 5) with { Device = Gift.NoDevice }));   // RU go anywhere
        Assert.Equal(new[] { Rosy, Ultron0, Bomb }.OrderBy(d => d), world.Host.Ship.Hold.Devices);
    }

    [Fact]
    public void AGiftCarriesItsDeviceOnTheWire()
    {
        var gift = new Gift("a", "b", 3, new int[ShipHold.Categories], 0, Device: Pet);
        Assert.Equal(gift, Gift.Decode(gift.Encode()));
        var none = gift with { Device = Gift.NoDevice };
        Assert.Equal(none, Gift.Decode(none.Encode()));
        Assert.Throws<InvalidDataException>(() => Gift.Decode((gift with { Device = 9999 }).Encode()));
        Assert.Throws<InvalidDataException>(() => Gift.Decode((gift with { Device = SnapshotCodec.MostDevices }).Encode()));   // as a hold's
        Assert.Equal("the Talking Pet, 3 RU", gift.Describe(d => d == Pet ? "Talking Pet" : null));
        Assert.Equal("a device", (gift with { ResourceUnits = 0 }).Describe());
    }

    [ContentFact]
    public void TheGivingScreensDeviceRowChoosesOneTheShipHoldsAndGivesIt()
    {
        var world = NewGame();
        world.SetDevice("host", "TALKING_PET_ON_SHIP");
        world.SetDevice("host", "MAIDENS_ON_SHIP");
        var snapshot = world.Snapshot();
        var screen = new TradeScreen();
        var shown = screen.Follow(snapshot, "host");
        Assert.Equal((2L, 0, (int?)null), (shown.Have[TradeScreen.DeviceRow], shown.Give[TradeScreen.DeviceRow], shown.Device));
        Assert.True(shown.Near);
        Assert.Null(screen.Press(MenuKey.Up, snapshot, "host"));   // the receiver's row
        Assert.Null(screen.Press(MenuKey.Up, snapshot, "host"));   // round to the devices'
        Assert.Equal(TradeScreen.DeviceRow, screen.Row);
        Assert.Null(screen.Press(MenuKey.Right, snapshot, "host"));
        Assert.Null(screen.Press(MenuKey.Right, snapshot, "host"));
        Assert.Equal(Maidens, screen.Follow(snapshot, "host").Device);
        Assert.Null(screen.Press(MenuKey.Right, snapshot, "host"));   // no more than it holds
        var gift = screen.Press(MenuKey.Select, snapshot, "host")!;
        Assert.Equal(("host", "guest", Maidens, 0u), (gift.From, gift.To, gift.Device, gift.ResourceUnits));
        Assert.Equal(TradeRefusal.None, world.Give(gift));
        Assert.Equal(new[] { Maidens }, world.Find("guest")!.Ship.Hold.Devices);
        Assert.Equal(0, screen.Follow(world.Snapshot(), "host").Give[TradeScreen.DeviceRow]);
    }

    // ---------------------------------------------------------------- containers

    // A ship flown out of a place's reach in hyperspace and back, a frame each.
    private static void FlyOutAndBack(GameWorld world, string id)
    {
        var flight = world.Find(id)!.Ship.Flight;
        flight.LogX += 2000;
        Run(world, 1);
        flight.LogX -= 2000;
        Run(world, 1);
    }

    [ContentFact]
    public void ALeaversDevicesAreLeftInAContainerWhereTheirShipWasForAnotherToTake()
    {
        var world = NewGame();
        var guest = world.Find("guest")!.Ship;
        world.SetDevice("guest", "TALKING_PET_ON_SHIP");
        world.SetDevice("guest", "ROSY_SPHERE_ON_SHIP");
        guest.Flight.LogX += 400;   // a little way from the host, within its screen
        Run(world, 1);
        world.TakeNotices();
        int x = guest.Flight.LogX, y = guest.Flight.LogY;
        world.Leave("guest");
        var c = Assert.Single(world.Containers);
        Assert.Equal(("guest", "Guest", new BattlePlace(null, null, x, y)), (c.Owner, c.OwnerName, c.Place));
        Assert.Equal(new[] { Pet, Rosy }, c.Devices);
        Assert.Empty(guest.Hold.Devices);
        Assert.Equal("Guest left the game: their 2 devices are in a container where their ship was.",
            Assert.Single(world.TakeNotices()).Text);
        // Sent to everyone.
        Assert.Equal(new ContainerSnapshot(c.Id, "Guest", null, null, x, y, 2), Assert.Single(world.Snapshot().Containers!));
        // The host, flying into it from outside its reach, takes what's in it.
        world.DeviceNames = d => d == Pet ? "Talking Pet" : d == Rosy ? "Rosy Sphere" : null;
        world.Host.Ship.Flight.LogX = x - 2000;
        world.Host.Ship.Flight.LogY = y;
        Run(world, 1);
        Assert.Single(world.Containers);
        world.Host.Ship.Flight.LogX = x;
        Run(world, 1);
        Assert.Empty(world.Containers);
        Assert.Equal(new[] { Pet, Rosy }, world.Host.Ship.Hold.Devices);
        Assert.Equal("You took Guest's container: the Talking Pet, the Rosy Sphere.", Assert.Single(world.TakeNotices()).Text);
        Assert.Empty(world.Snapshot().Containers!);
    }

    [ContentFact]
    public void ARejoiningLeaverGetsTheirContainerBackIfItsStillThere()
    {
        var world = NewGame(guests: 2);
        world.SetDevice("g1", "MAIDENS_ON_SHIP");
        world.SetDevice("g2", "SUN_DEVICE_ON_SHIP");
        world.Leave("g1");
        world.Leave("g2");
        Assert.Equal(2, world.Containers.Count);
        // Both lie where the two undocked, by the host: first seen inside their reach, flown out and back, it takes both.
        Run(world, 1);
        Assert.Equal(2, world.Containers.Count);
        FlyOutAndBack(world, "host");
        Assert.Empty(world.Containers);
        Assert.Equal(new[] { Sun, Maidens }, world.Host.Ship.Hold.Devices);
        // Its leaver back while it's there: theirs again.
        var again = NewGame(guests: 2);
        again.SetDevice("g1", "MAIDENS_ON_SHIP");
        again.Leave("g1");
        Assert.Single(again.Containers);
        Assert.Equal(JoinResult.Rejoined, again.Join("g1", "Guest 1"));
        Assert.Empty(again.Containers);
        Assert.Equal(new[] { Maidens }, again.Find("g1")!.Ship.Hold.Devices);
        // Gone meanwhile: nothing comes back.
        again.Leave("g1");
        Run(again, 1);
        FlyOutAndBack(again, "g2");
        Assert.Equal(new[] { Maidens }, again.Find("g2")!.Ship.Hold.Devices);
        Assert.Equal(JoinResult.Rejoined, again.Join("g1", "Guest 1"));
        Assert.Empty(again.Find("g1")!.Ship.Hold.Devices);
    }

    [ContentFact]
    public void TheContainersPlaceIsWhereTheShipWaitsInOrbitAWreckAndTheHostLeavesNone()
    {
        // In orbit: beside the world, in its planet's inner view where the ship is.
        var world = NewGame(guests: 2);
        int sol = Star(world, "SOL_DEFINED");
        world.PutInOrbit("g1", sol, 2, 1);
        world.SetDevice("g1", "VUX_BEAST_ON_SHIP");
        var ip = world.Find("g1")!.Ship.Ip!;
        world.Leave("g1");
        var c = Assert.Single(world.Containers);
        Assert.Equal(new BattlePlace(sol, 2, ip.Location.X, ip.Location.Y), c.Place);
        // A wreck keeps its devices while its player is here; leaving, they're left where it lies.
        var g2 = world.Find("g2")!.Ship;
        world.SetDevice("g2", "AQUA_HELIX_ON_SHIP");
        g2.Destroyed = true;
        g2.Hold.SetCrew(0);
        Assert.True(g2.Wreck);
        Assert.Equal(new[] { 5 }, g2.Hold.Devices);
        world.Leave("g2");
        Assert.Equal(new BattlePlace(null, null, g2.Flight.LogX, g2.Flight.LogY), world.Containers[1].Place);
        Assert.Contains(world.Snapshot().Ships, s => s.Id == "g2" && s.Wrecked);   // the wreck stays
        // The host leaving ends the game: its devices stay aboard.
        world.SetDevice("host", "TAALO_PROTECTOR_ON_SHIP");
        world.Leave("host");
        Assert.Equal(2, world.Containers.Count);
        Assert.Equal(new[] { Taalo }, world.Host.Ship.Hold.Devices);
    }

    [ContentFact]
    public void DevicesAndContainersAreSavedAndAGuestsAreLeftInAContainerAsTheSaveLoads()
    {
        var world = NewGame(guests: 2);
        world.SetDevice("host", "ULTRON_CONDITION", 3);
        world.SetDevice("g1", "MAIDENS_ON_SHIP");
        world.SetDevice("g2", "TAALO_PROTECTOR_ON_SHIP");
        world.Leave("g2");
        string json = HostSave.ToJson(world);
        var node = JsonNode.Parse(json)!;
        Assert.Equal(HostSave.Version, node["version"]!.GetValue<int>());
        Assert.Equal("[9]", node["players"]![0]!["hold"]!["devices"]!.ToJsonString());
        Assert.Equal(3, node["story"]!["fields"]!["ULTRON_CONDITION"]!.GetValue<int>());   // the record
        Assert.Null(node["story"]!["fields"]!["MAIDENS_ON_SHIP"]);
        Assert.Single(node["containers"]!.AsArray());
        var loaded = HostSave.FromJson(json, Systems, TestContent.Shapes);
        Assert.Equal(new[] { Ultron2 }, loaded.Host.Ship.Hold.Devices);
        Assert.Equal(3, loaded.Story!.Get("ULTRON_CONDITION"));
        // g1 is away as the save loads: their Maidens wait in a container where their ship is, g2's as it was.
        Assert.Equal(new[] { ("g1", Maidens), ("g2", Taalo) },
            loaded.Containers.Select(c => (c.Owner, c.Devices.Single())).OrderBy(c => c.Owner));
        Assert.Empty(loaded.Find("g1")!.Ship.Hold.Devices);
        Assert.Equal(JoinResult.Rejoined, loaded.Join("g1", "Guest 1"));
        Assert.Equal(new[] { Maidens }, loaded.Find("g1")!.Ship.Hold.Devices);

        // Refused: a device twice in the game, one a ship can't hold, two of one kind in the game, a container of no player's,
        // a held device's field in the shared story.
        void Refused(Action<JsonNode> change, string says)
        {
            var bad = JsonNode.Parse(json)!;
            change(bad);
            Assert.Contains(says, Assert.Throws<InvalidDataException>(
                () => HostSave.FromJson(bad.ToJsonString(), Systems, TestContent.Shapes)).Message);
        }
        Refused(n => n["players"]![1]!["hold"]!["devices"] = new JsonArray(Ultron2), "held twice");
        Refused(n => n["players"]![1]!["hold"]!["devices"] = new JsonArray(Spawner), "isn't one a ship holds");
        Refused(n => n["players"]![1]!["hold"]!["devices"] = new JsonArray(Ultron0, 8), "a second device of ULTRON_CONDITION");
        // One of a kind in the game, as HeldInGame keeps them (audit finding F60): the host's Ultron, and another
        // ship's or a container's of another state.
        Refused(n => n["players"]![1]!["hold"]!["devices"] = new JsonArray(Ultron0), "a second device of ULTRON_CONDITION");
        Refused(n => n["containers"]![0]!["devices"] = new JsonArray(Ultron0), "a second device of ULTRON_CONDITION");
        Refused(n => n["containers"]![0]!["owner"] = "nobody", "isn't a player");
        Refused(n => n["containers"]![0]!["devices"] = new JsonArray(), "has no device");
        Refused(n => n["containers"]![0]!["star"] = 9999, "isn't in a place");
        Refused(n => n["story"]!["fields"]!["MAIDENS_ON_SHIP"] = 1, "MAIDENS_ON_SHIP isn't shared story state");
    }

    // ---------------------------------------------------------------- review round 1

    private static readonly ConversationScripts Scripts = ConversationScripts.Load(DataDir);

    // The replier's reply by its phrase id, in a visit's talk.
    private static void Say(GameWorld world, string script, string phrase)
    {
        var talk = world.Visit!.Talk!;
        int i = talk.Replies.Select(r => r.Phrase).ToList().IndexOf(Scripts[script].PhraseNumber(phrase));
        Assert.True(i >= 0, $"{phrase} isn't offered");
        Assert.True(world.ChooseReply(world.Visit.Replier.Id, i));
    }

    private static void SavedAndLoaded(GameWorld world, Action<GameWorld> check)
    {
        var loaded = HostSave.FromJson(HostSave.ToJson(world), Systems, TestContent.Shapes);
        check(loaded);
    }

    [ContentFact]
    public void AStarterWhoLeavesMidOpeningLeavesItsDevicesAndNeitherTheSaveNorTheUndoBringsThemBack()
    {
        // Review round 1: the starter's hold is saved and put back as before the visit, but its devices as they
        // are: the container holds them, never the ship too.
        var world = NewGame(guests: 2);
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.EncounterRaces = new HashSet<string>();
        world.SetDevice("g1", "MAIDENS_ON_SHIP");
        int sol = Star(world, "SOL_DEFINED");
        world.PutInOrbit("g1", sol, 2, 1);
        world.Find("g1")!.Ship.Ip!.ReturnFromOrbit();
        world.VisitStarbase(world.Find("g1")!);
        Assert.True(world.Visit is { Opening: true });
        Say(world, "comandr", "yes_this_is_supply_ship");
        world.Leave("g1");
        Assert.Equal("host", world.Visit!.Replier.Id);
        Assert.Equal(new[] { Maidens }, Assert.Single(world.Containers).Devices);
        SavedAndLoaded(world, loaded =>
        {
            Assert.Empty(loaded.Find("g1")!.Ship.Hold.Devices);
            Assert.Equal(new[] { Maidens }, Assert.Single(loaded.Containers).Devices);
        });
        // The opening undone (nobody left to reply): the starter's hold as before it, but its devices in the
        // container still, not aboard too; back, it gets them from there.
        world.Leave("host");
        world.Leave("g2");
        Assert.Null(world.Visit);
        Assert.Empty(world.Find("g1")!.Ship.Hold.Devices);
        Assert.Equal(new[] { Maidens }, Assert.Single(world.Containers).Devices);
        Assert.Equal(JoinResult.Rejoined, world.Join("g1", "Guest 1"));
        Assert.Equal(new[] { Maidens }, world.Find("g1")!.Ship.Hold.Devices);
        Assert.Empty(world.Containers);
    }

    [ContentFact]
    public void AGuestDestroyedInABattleStillRunningLeavesItsDevicesWhereItsWreckWillLieAndTheSaveLoads()
    {
        var world = NewGame(guests: 2);
        world.BattleKit = Kit();
        world.SetDevice("g2", "MAIDENS_ON_SHIP");
        var g2 = world.Find("g2")!.Ship;
        g2.Flight.LogX += 12;   // joined a little way from the marker
        g2.Flight.LogY -= 8;
        var wb = WorldBattleTests.Started(world);
        Kill(wb.Battle, Fighter(wb, "g2").Starship);
        for (int i = 0; i < 300 && Fighter(wb, "g2").Exit != BattleExit.Destroyed; ++i)
            Run(world, 1);
        Assert.Equal(BattleExit.Destroyed, Fighter(wb, "g2").Exit);
        world.Leave("g2");
        Assert.Null(wb.Outcome);
        Assert.Equal(wb.Place, Assert.Single(world.Containers).Place);
        Assert.NotEqual(wb.Place, new BattlePlace(null, null, g2.Flight.LogX, g2.Flight.LogY));
        SavedAndLoaded(world, loaded =>
        {
            Assert.Empty(loaded.Find("g2")!.Ship.Hold.Devices);
            Assert.Equal(new[] { Maidens }, Assert.Single(loaded.Containers).Devices);
        });
        // The battle won: its wreck lies by it.
        Kill(wb.Battle, wb.Enemy);
        RunOut(world, wb);
        Assert.True(g2.Wreck);
        Assert.Equal(new BattlePlace(null, null, g2.Flight.LogX, g2.Flight.LogY), Assert.Single(world.Containers).Place);
    }

    // A game with the races' talks, a guest "g", and a group of a race met by the guest in hyperspace.
    private static (GameWorld World, Meeting Meeting) GuestMeeting()
    {
        var world = SystemGroupTests.NewWorld();
        Assert.Equal(JoinResult.Joined, world.Join("g", "Guest"));
        world.UndockShown("g");
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.DialogueLocks = DialogueLocks.Load(DataDir);
        world.BattleKit = Kit();
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.Clock.FramesIntoDay = -100000;   // no day meanwhile
        world.Clock.FramesIntoRoll = -100000;   // nor roll
        var f = world.Find("g")!.Ship.Flight;
        f.PlaceAtUniverse(5800, 6100);   // far from the others
        f.Stop();
        f.StarJustLeft = null;
        int r = world.Story.Rules.RaceIndex("ILWRATH_SHIP");
        var e = new Hyperspace.HyperEncounter
        {
            Race = r, Roller = "g", OriginX = f.UniverseX, OriginY = f.UniverseY, Radius = 2000,
            LocX = (short)(f.UniverseX + 10), LocY = f.UniverseY,
            LogX = Uqm.Units.UniverseToLogX((short)(f.UniverseX + 10)), LogY = Uqm.Units.UniverseToLogY(f.UniverseY),
        };
        e.Ships.Add(world.Story.Rules.RaceShips[r].Crew);
        world.Encounters!.List.Add(e);
        for (int i = 0; i < 600 && world.MeetingOf("g") is not { Step: not MeetingStep.Spin }; ++i)
            Run(world, 1);
        return (world, world.MeetingOf("g")!);
    }

    [ContentFact]
    public void NoDeviceGoesToOrFromAShipInATalk()
    {
        // Review round 1: a talk reads the devices aboard and may have offered its replies by them (shofixt.c:310),
        // so a gift reaching the host as one starts is refused; anything else may still be given.
        var (world, m) = GuestMeeting();
        Assert.Equal(Activity.Talk, world.Find("g")!.Ship.Activity);
        var gf = world.Find("g")!.Ship.Flight;
        world.Host.Ship.Flight.LogX = gf.LogX + 40;   // close by
        world.Host.Ship.Flight.LogY = gf.LogY;
        world.SetDevice("h", "ROSY_SPHERE_ON_SHIP");
        world.SetDevice("g", "MAIDENS_ON_SHIP");
        world.Host.Ship.Hold.ResourceUnits = 10;
        var none = new int[ShipHold.Categories];
        Assert.Equal(TradeRefusal.InTalk, world.Give(new Gift("h", "g", 0, none, 0, Device: Rosy)));
        Assert.Equal(TradeRefusal.InTalk, world.Give(new Gift("g", "h", 0, none, 0, Device: Maidens)));
        Assert.Equal(TradeRefusal.None, world.Give(new Gift("h", "g", 10, none, 0)));
        Assert.Equal(new[] { Rosy }, world.Host.Ship.Hold.Devices);
        Assert.Equal(new[] { Maidens }, world.Find("g")!.Ship.Hold.Devices);
        Assert.Equal("A device doesn't change ships during a talk.", Gift.Why(TradeRefusal.InTalk));
        // Leaving at the meeting: the container where the ship met the group (the meeting dropped).
        var place = new BattlePlace(null, null, world.Find("g")!.Ship.Flight.LogX, world.Find("g")!.Ship.Flight.LogY);
        world.Leave("g");
        Assert.Null(world.MeetingOf("g"));
        Assert.Equal(place, Assert.Single(world.Containers).Place);
    }

    [ContentFact]
    public void ALeaverDockedOrInAStoryPauseLeavesItsContainerWhereItsShipWaits()
    {
        // Docked: the visit ends as leaving the starbase does, the ship by the starbase, in Earth's inner view.
        var world = NewGame(guests: 2);
        world.TalkLibrary = UrquanMeetingTests.Library.Value;
        world.EncounterRaces = new HashSet<string>();
        world.Story!.Set("STARBASE_AVAILABLE", 1);
        world.CommanderMet = true;
        int sol = Star(world, "SOL_DEFINED");
        var g1 = world.Find("g1")!;
        world.PutInOrbit("g1", sol, 2, 1);
        g1.Ship.Ip!.ReturnFromOrbit();
        world.VisitStarbase(g1);
        Assert.NotNull(g1.Ship.Visit);
        world.SetDevice("g1", "VUX_BEAST_ON_SHIP");
        world.Leave("g1");
        Assert.Null(g1.Ship.Visit);
        Assert.Equal(new BattlePlace(sol, 2, g1.Ship.Ip!.Location.X, g1.Ship.Ip.Location.Y), Assert.Single(world.Containers).Place);
        Assert.Equal(2, g1.Ship.Ip.InnerPlanet);
        // Under a story pause: where the ship waits (nothing moves meanwhile).
        world.SetDevice("g2", "AQUA_HELIX_ON_SHIP");
        var g2 = world.Find("g2")!.Ship;
        Assert.NotNull(world.StartStoryPause(world.Host, "a test's skip", 3));
        Run(world, 1);
        world.Leave("g2");
        Assert.Equal(new BattlePlace(null, null, g2.Flight.LogX, g2.Flight.LogY), world.Containers[1].Place);
    }

    [ContentFact]
    public void AWriteRunningIntoAHeldDevicesBitsReachesTheAnsweringShipEachTime()
    {
        // Review round 1 (the reading of UQM's unchecked SET_GAME_STATE): SHOFIXTI_MAIDENS' bit is followed by
        // MAIDENS_ON_SHIP's; a 2 written into it gives the answering ship the Maidens, every time, as UQM's one
        // GameState would, and leaves nothing in the story's bits.
        TestContent.With(package =>
        {
            var talk = Started(package, "shofixt");
            var ship = (TalkTests.TestShip)talk.Ship;
            talk.Set("SHOFIXTI_MAIDENS", 2);
            Assert.Equal(new[] { Maidens }, ship.HeldDevices);
            ship.HeldDevices = new SortedSet<int>();
            talk.Set("SHOFIXTI_MAIDENS", 2);
            Assert.Equal(new[] { Maidens }, ship.HeldDevices);
            var f = talk.Story.Table["MAIDENS_ON_SHIP"];
            Assert.Equal(0, StoryState.GetBits(talk.Story.Bits, f.StartBit, f.EndBit));
            talk.Set("SHOFIXTI_MAIDENS", 2);   // aboard already: kept
            Assert.Equal(new[] { Maidens }, ship.HeldDevices);
        });
    }

    [ContentFact]
    public void TheGivingScreenKeepsTheDeviceChosenByWhichItIs()
    {
        // Review round 1: another device arriving (one numbered lower) doesn't change the one chosen.
        var world = NewGame();
        world.SetDevice("host", "MAIDENS_ON_SHIP");
        var screen = new TradeScreen();
        var snapshot = world.Snapshot();
        screen.Press(MenuKey.Up, snapshot, "host");
        screen.Press(MenuKey.Up, snapshot, "host");
        screen.Press(MenuKey.Right, snapshot, "host");
        Assert.Equal(Maidens, screen.Follow(snapshot, "host").Device);
        world.SetDevice("host", "TALKING_PET_ON_SHIP");
        snapshot = world.Snapshot();
        var shown = screen.Follow(snapshot, "host");
        Assert.Equal((Maidens, 2), (shown.Device, shown.Give[TradeScreen.DeviceRow]));
        Assert.Equal(Maidens, screen.Press(MenuKey.Select, snapshot, "host")!.Device);
        // One gone meanwhile: none chosen.
        screen.Press(MenuKey.Right, snapshot, "host");
        Assert.Equal(Pet, screen.Follow(snapshot, "host").Device);
        world.SetDevice("host", "TALKING_PET_ON_SHIP", 0);
        Assert.Null(screen.Follow(world.Snapshot(), "host").Device);
        Assert.Null(screen.Press(MenuKey.Select, world.Snapshot(), "host"));
    }

    // ---------------------------------------------------------------- the wire and the client

    [ContentFact]
    public void HoldsDevicesAndContainersGoOnTheWire()
    {
        var world = NewGame(guests: 2);
        world.SetDevice("g1", "TALKING_PET_ON_SHIP");
        world.SetDevice("g1", "EGG_CASE1_ON_SHIP");
        world.SetDevice("g2", "MAIDENS_ON_SHIP");
        world.Leave("g2");
        Run(world, 1);
        var first = world.Snapshot();
        var w = new WireWriter();
        SnapshotCodec.Encode(w, first);
        var full = SnapshotCodec.Decode(w.Written, _ => null, out _)!;
        Assert.Equal(new[] { Pet, 19 }, full.Ships.Single(s => s.Id == "g1").Hold!.HeldDevices);
        Assert.Equal(first.Containers, full.Containers);
        // A delta: the hand-over changes the holds, the container taken goes.
        Assert.Equal(TradeRefusal.None, world.Give(new Gift("g1", "host", 0, new int[ShipHold.Categories], 0, Device: Pet)));
        Run(world, 1);
        FlyOutAndBack(world, "host");
        var next = world.Snapshot();
        Assert.Empty(next.Containers!);
        SnapshotCodec.Encode(w, next, first);
        var delta = SnapshotCodec.Decode(w.Written, f => f == first.Frame ? full : null, out _)!;
        Assert.Empty(delta.Containers!);
        Assert.Equal(new[] { Pet, Maidens }, delta.Ships.Single(s => s.IsHost).Hold!.HeldDevices);
        Assert.Equal(new[] { 19 }, delta.Ships.Single(s => s.Id == "g1").Hold!.HeldDevices);
    }

    [ContentFact]
    public void EachPlayersStatusPanelListsTheContainers()
    {
        var world = NewGame(guests: 2);
        world.SetDevice("g2", "MAIDENS_ON_SHIP");
        world.Leave("g2");
        var names = TestContent.With(p => Names.Load(p));
        var me = new PlayerSession(Systems, names, "g1", TestContent.Shapes.HyperFlagship.Count);
        me.Observe(world.Snapshot());
        var lines = me.StatusLines();
        int at = lines.ToList().IndexOf("Containers (1):");
        Assert.True(at > 0);
        Assert.StartsWith("  Guest 2's container (1 device)  hyperspace ", lines[at + 1]);
    }

    // ---------------------------------------------------------------- the markers (question 12)

    [Fact]
    public void AMarkerIsAnArrowOnTheEdgeOrALabelForOneOnTheScreenNotDrawn()
    {
        const double w = 242, h = 227;
        Assert.Null(EdgeMarkers.Place(new MarkerTarget(MarkerKind.Player, "a", 100, 100, true), w, h, 4));
        var label = EdgeMarkers.Place(new MarkerTarget(MarkerKind.Player, "a", 100, 100, false), w, h, 4)!;
        Assert.Equal((false, 100.0, 100.0), (label.AtEdge, label.X, label.Y));
        // Far to the right: on the right edge, at the middle's height, pointing right.
        var right = EdgeMarkers.Place(new MarkerTarget(MarkerKind.Wreck, "b", 5000, h / 2, true), w, h, 4)!;
        Assert.Equal((true, w - 4, h / 2, 1.0, 0.0), (right.AtEdge, right.X, right.Y, right.DirX, right.DirY));
        // Far up and left: on the edge it leaves the screen by.
        var up = EdgeMarkers.Place(new MarkerTarget(MarkerKind.Container, "c", w / 2 - 10, -5000, false), w, h, 4)!;
        Assert.Equal(4, up.Y, 3);
        Assert.True(up.DirY < 0 && up.DirX < 0 && up.X < w / 2);
    }

    [ContentFact]
    public void InHyperspaceOthersAreMarkedWhereTheyAreOrByTheirSystemsStar()
    {
        var world = NewGame(guests: 2);
        var host = world.Host.Ship.Flight;
        var snapshot = world.Snapshot();
        // Both guests beside the host: drawn, no marker.
        var targets = EdgeMarkers.InHyperspace(snapshot, "host", host.LogX, host.LogY, Systems.Map, s => s.Number.ToString());
        Assert.All(targets, t => Assert.Null(EdgeMarkers.Place(t, IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4)));
        // One far east, the other in Sol's system, its container left far west.
        world.Find("g1")!.Ship.Flight.PlaceAtUniverse((short)(host.UniverseX + 500), host.UniverseY);
        int sol = Star(world, "SOL_DEFINED");
        world.PutInSystem("g2", sol);
        Run(world, 1);
        snapshot = world.Snapshot();
        targets = EdgeMarkers.InHyperspace(snapshot, "host", host.LogX, host.LogY, Systems.Map, s => $"star {s.Number}");
        var g1 = EdgeMarkers.Place(targets.Single(t => t.Label.StartsWith("Guest 1")), IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4)!;
        Assert.True(g1.AtEdge && g1.DirX > 0.99);
        var g2 = targets.Single(t => t.Label.StartsWith("Guest 2"));
        Assert.StartsWith($"Guest 2: star {sol} ", g2.Label);
        var (sx, sy) = HyperScreen.Star(Systems.Map.Stars[sol], host.LogX, host.LogY);
        Assert.True(Math.Abs(sx - g2.X) <= 1 && Math.Abs(sy - g2.Y) <= 1, $"{g2} at ({sx}, {sy})");   // Sol's star, on the screen
        Assert.False(EdgeMarkers.Place(g2, IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4)!.AtEdge);
        // In a system: another player in hyperspace pointed at by the way they lie from the star.
        world.PutInSystem("host", sol);
        Run(world, 1);
        snapshot = world.Snapshot();
        var system = Systems[sol];
        targets = EdgeMarkers.InSystem(snapshot, "host", system, null, world.Host.Ship.Ip!.ZoomRadius, Systems.Map,
            s => "Sol", p => $"planet {p}");
        var east = EdgeMarkers.Place(targets.Single(t => t.Label.StartsWith("Guest 1")), IpGeometry.ScreenWidth, IpGeometry.ScreenHeight, 4)!;
        Assert.True(east.AtEdge && east.DirX > 0.9);
        Assert.Contains(": hyperspace ", east.Label);

        // Audit finding F48: another player in orbit of (or landed on) the world whose inner view this is: drawn at
        // its world by the view, no label of its own; from the outer view likewise; flying in it, not drawn there.
        var orbiting = snapshot with
        {
            Ships = snapshot.Ships.Select(s => s.Id == "g2"
                ? s with { SystemStar = sol, Activity = Activity.Orbit, InnerPlanet = 2, OrbitPlanet = 2, Entry = null }
                : s).ToList(),
        };
        foreach (var (activity, inner) in new[] { (Activity.Orbit, (int?)2), (Activity.Planetside, 2), (Activity.Orbit, null) })
        {
            var shot = orbiting with { Ships = orbiting.Ships.Select(s => s.Id == "g2" ? s with { Activity = activity } : s).ToList() };
            var g = EdgeMarkers.InSystem(shot, "host", system, inner, world.Host.Ship.Ip!.ZoomRadius, Systems.Map, s => "Sol",
                p => $"planet {p}").Single(t => t.Label.StartsWith("Guest 2"));
            Assert.True(g.Drawn, $"{activity} seen from {(inner is null ? "the outer view" : "the inner view")}: {g}");
        }
    }
}
