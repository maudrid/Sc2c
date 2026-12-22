#!/usr/bin/env python3
# Attack on Crateris: checks for the data extracted from UQM 0.8.0.
#
# Copyright (C) 2026 Attack on Crateris contributors.
#
# This program is free software; you can redistribute it and/or modify
# it under the terms of the GNU General Public License as published by
# the Free Software Foundation; either version 2 of the License, or
# (at your option) any later version.
#
# This program is distributed in the hope that it will be useful,
# but WITHOUT ANY WARRANTY; without even the implied warranty of
# MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
# GNU General Public License for more details.
"""Checks for data/*.json.

    python3 -m unittest discover -s tools/extract -v

The data checks need nothing but the repo. Set UQM_SC2 to the sc2
directory of UQM 0.8.0 to also re-run the extractor and confirm the
committed files match the source exactly.
"""

import json
import os
import re
import subprocess
import sys
import tempfile
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
DATA = os.path.join(REPO, "data")
FILES = ["starmap", "planet-types", "elements", "lifeforms", "ships",
         "races", "game-state", "new-game", "modules", "constants",
         "events", "conversations", "devices"]


def load(name):
    with open(os.path.join(DATA, name + ".json")) as f:
        return json.load(f)


class Notices(unittest.TestCase):
    def test_every_file_has_gpl_notice_and_source(self):
        for name in FILES:
            d = load(name)
            self.assertIn("GNU General Public License", d["_notice"], name)
            self.assertEqual(d["_source"]["commit"],
                             "199e3748cc41b688a65601e3b7b2a74bdb2c917c",
                             name)


class Starmap(unittest.TestCase):
    def setUp(self):
        self.d = load("starmap")
        self.c = load("constants")["constants"]

    def test_counts(self):
        self.assertEqual(len(self.d["stars"]), 502)
        self.assertEqual(len(self.d["stars"]),
                         self.d["constants"]["NUM_SOLAR_SYSTEMS"])
        self.assertEqual(len(self.d["quasispace"]), 16)
        self.assertEqual(len(self.d["quasispace_exits"]), 15)

    def test_quasispace_exits(self):
        # hyper.h's first and last endpoints, and the Arilou homeworld
        # last of the QuasiSpace stars (ARILOU_HOME_X, ARILOU_HOME_Y: 5000
        # + 3 * RADAR_SCAN_WIDTH / 2, 5000 + 3 * RADAR_SCAN_HEIGHT / 2).
        exits = self.d["quasispace_exits"]
        self.assertEqual((exits[0]["x"], exits[0]["y"]), (4091, 7748))
        self.assertEqual((exits[-1]["x"], exits[-1]["y"]), (5850, 6213))
        home = self.d["quasispace"][-1]
        self.assertEqual((home["x"], home["y"]), (6134, 5900))
        for e in exits:
            self.assertTrue(0 <= e["x"] <= 9999 and 0 <= e["y"] <= 9999)

    def star(self, special):
        return [s for s in self.d["stars"] if s["special"] == special]

    def test_spathiwa_matches_fwiffos_coordinates(self):
        # Fwiffo: "The coordinates of my homeworld, Spathiwa, are
        # 241.6, 368.7" (comm/spathi dialogue).
        (spa,) = self.star("SPATHI_DEFINED")
        self.assertEqual((spa["x"], spa["y"]), (2416, 3687))

    def test_sol_matches_sol_constant(self):
        (sol,) = self.star("SOL_DEFINED")
        self.assertEqual((sol["x"], sol["y"]),
                         (self.c["SOL_X"]["value"], self.c["SOL_Y"]["value"]))

    def test_samatra_at_delta_crateris(self):
        (sam,) = self.star("SAMATRA_DEFINED")
        self.assertEqual((sam["x"], sam["y"]), (6200, 5935))

    def test_coordinates_in_range(self):
        for s in self.d["stars"]:
            self.assertTrue(0 <= s["x"] <= 9999 and 0 <= s["y"] <= 9999)

    def test_ten_rainbow_worlds(self):
        self.assertEqual(len(self.star("RAINBOW_DEFINED")), 10)


class PlanetsAndElements(unittest.TestCase):
    def test_planet_types(self):
        d = load("planet-types")
        types = d["planet_types"]
        self.assertEqual(len(types), d["constants"]["NUMBER_OF_PLANET_TYPES"])
        self.assertEqual(types[0]["type"], "OOLITE_WORLD")
        names = {t["type"] for t in types}
        self.assertEqual(len(names), len(types))
        elements = {e["element"] for e in load("elements")["elements"]}
        for t in types:
            self.assertLessEqual(len(t["useful_elements"]), 8)
            for u in t["useful_elements"]:
                self.assertIn(u["element"], elements)

    def test_planet_battle_sprites(self):
        d = load("planet-types")
        water = [t for t in d["planet_types"] if t["type"] == "WATER_WORLD"][0]
        self.assertEqual(water["battle_sprites"], ["planet.water.large",
                         "planet.water.medium", "planet.water.small"])
        self.assertEqual(d["shielded_battle_sprites"],
                         ["planet.slaveshield.large",
                          "planet.slaveshield.medium",
                          "planet.slaveshield.small"])
        for t in d["planet_types"]:
            self.assertEqual(len(t["battle_sprites"]), 3, t["type"])

    def test_yttric_world_minerals(self):
        t = [t for t in load("planet-types")["planet_types"]
             if t["type"] == "YTTRIC_WORLD"][0]
        self.assertEqual([u["element"] for u in t["useful_elements"]],
                         ["YTTERBIUM", "YTTRIUM"])

    def test_elements(self):
        d = load("elements")
        self.assertEqual(len(d["elements"]), 133)
        self.assertEqual(d["elements"][0]["element"], "HYDROGEN")
        worth = {c["category"]: c["worth"] for c in d["categories"]}
        self.assertEqual(worth, {"COMMON": 1, "CORROSIVE": 2,
                                 "BASE_METAL": 3, "NOBLE": 4,
                                 "RARE_EARTH": 5, "PRECIOUS": 6,
                                 "RADIOACTIVE": 8, "EXOTIC": 25})

    def test_lifeforms(self):
        d = load("lifeforms")
        lf = d["lifeforms"]
        self.assertEqual(len(lf), d["constants"]["NUM_CREATURE_TYPES"] +
                         d["constants"]["NUM_SPECIAL_CREATURE_TYPES"])
        self.assertEqual(lf[0]["label"], "Roto-Dendron")
        self.assertEqual((lf[0]["bio_value"], lf[0]["hit_points"]), (1, 1))
        self.assertEqual(lf[-1]["label"], "Zex's Beauty")
        self.assertEqual(lf[3]["label"], "Whackin' Bush")
        self.assertTrue(all(x["label"] for x in lf))


class Ships(unittest.TestCase):
    def setUp(self):
        self.ships = {s["id"]: s for s in load("ships")["ships"]}

    def test_all_ship_directories(self):
        self.assertEqual(len(self.ships), 28)
        for s in self.ships.values():
            self.assertIsNotNone(s["species"], s["id"])

    def test_spathi_eluder(self):
        s = self.ships["spathi"]
        self.assertEqual((s["crew"], s["max_crew"], s["energy"],
                          s["max_energy"], s["cost"]), (30, 30, 10, 10, 18))
        ch = s["characteristics"]
        self.assertEqual((ch["max_thrust"], ch["thrust_increment"],
                          ch["turn_wait"], ch["ship_mass"]), (48, 12, 1, 5))
        self.assertEqual(s["defines"]["MISSILE_DAMAGE"], 1)
        # DISPLAY_TO_WORLD (30) == 30 << 2
        self.assertEqual(s["defines"]["MISSILE_SPEED"], 120)

    def test_defines_agree_with_race_desc(self):
        for s in self.ships.values():
            d = s["defines"]
            # In UQM the MAX_CREW define is the starting crew; most ships
            # start full, but the Syreen start with 12 of 42.
            if "MAX_CREW" in d:
                self.assertEqual(d["MAX_CREW"], s["crew"], s["id"])
            if "MAX_THRUST" in d:
                self.assertEqual(d["MAX_THRUST"],
                                 s["characteristics"]["max_thrust"], s["id"])

    def test_ur_quan_spheres_around_samatra(self):
        self.assertEqual((self.ships["urquan"]["fleet"]["home_x"],
                          self.ships["urquan"]["fleet"]["home_y"]),
                         (5750, 6000))
        self.assertEqual((self.ships["blackurq"]["fleet"]["home_x"],
                          self.ships["blackurq"]["fleet"]["home_y"]),
                         (6000, 6250))

    def test_races(self):
        races = load("races")["races"]
        cost = {r["race"]: r.get("ship_cost") for r in races}
        self.assertEqual(cost["URQUAN_SHIP"], 3000)
        self.assertEqual(cost["SHOFIXTI_SHIP"], 500)
        # 23 races in the game; the drone/Sa-Matra entry has no cost.
        self.assertEqual(len([r for r in races if "ship_cost" in r]), 23)
        # RACE_IP_SPEED also covers the drone/Sa-Matra entry.
        self.assertEqual(len([r for r in races if "ip_speed" in r]), 24)

    def test_fleet_tables(self):
        races = {r["race"]: r for r in load("races")["races"]}
        order = [r["race"] for r in load("races")["races"]]
        # RACE_HYPERSPACE_PERCENT and RACE_INTERPLANETARY_PERCENT cover the
        # drone's entry too; the makeup, the speed and the colour don't.
        for key, n in (("hyperspace_percent", 24), ("interplanetary_percent", 24),
                       ("encounter_makeup", 23), ("hyper_speed", 23), ("color", 23)):
            have = [r for r in order if key in races[r]]
            self.assertEqual(have, order[:n], key)
        sp = races["SPATHI_SHIP"]
        self.assertEqual((sp["hyperspace_percent"], sp["interplanetary_percent"]), (20, 10))
        self.assertEqual(sp["encounter_makeup"], {"min": 1, "max": 5})
        # LOG_TO_HYPER (48): WORLD_TO_VELOCITY (48) >> 1, a velocity of 32 a unit.
        self.assertEqual(sp["hyper_speed"], 48 * 32 // 2)
        # MAKE_RGB15_INIT (0x0C, 0x05, 0x00): each 5 bits made 8 (CC5TO8).
        self.assertEqual(sp["color"], [0x63, 0x29, 0x00, 0xFF])
        # The Thraddash fly faster in hyperspace than in systems (50 and 28).
        self.assertEqual(races["THRADDASH_SHIP"]["hyper_speed"], 800)
        # The races met anywhere: one ship a group.
        for r in ("MELNORME_SHIP", "SLYLANDRO_SHIP"):
            self.assertEqual(races[r]["encounter_makeup"], {"min": 1, "max": 1}, r)
        self.assertEqual((races["SLYLANDRO_SHIP"]["hyperspace_percent"],
                          races["SLYLANDRO_SHIP"]["interplanetary_percent"]), (2, 5))
        self.assertEqual(races["URQUAN_SHIP"]["hyperspace_percent"], 70)
        for r in ("CHMMR_SHIP", "HUMAN_SHIP", "SHOFIXTI_SHIP", "SYREEN_SHIP"):
            self.assertEqual(races[r]["encounter_makeup"], {"min": 0, "max": 0}, r)
        for r in order:
            for key in ("hyperspace_percent", "interplanetary_percent"):
                if key in races[r]:
                    self.assertTrue(0 <= races[r][key] <= 100, r)
            if "encounter_makeup" in races[r]:
                m = races[r]["encounter_makeup"]
                self.assertTrue(0 <= m["min"] <= m["max"] <= 15, r)
            if "color" in races[r]:
                self.assertEqual(races[r]["color"][3], 255, r)
        c = {k: v["value"] for k, v in load("constants")["constants"].items()}
        self.assertEqual((c["SPHERE_RADIUS_INCREMENT"], c["MAX_FLEET_STRENGTH"],
                          c["INFINITE_RADIUS"]), (11, 254 * 11, 0xFFFF))
        # Every race in the game has a ship whose fleet starts its sphere,
        # the races met anywhere at INFINITE_RADIUS.
        ships = {s["species"]: s for s in load("ships")["ships"]}
        self.assertEqual(ships["SLYLANDRO_ID"]["fleet"]["strength"], c["INFINITE_RADIUS"])
        self.assertEqual(ships["MELNORME_ID"]["fleet"]["strength"], c["INFINITE_RADIUS"])
        self.assertEqual(ships["ILWRATH_ID"]["fleet"], {"strength": 256, "home_x": 48, "home_y": 1700})

    def test_syreen_start_below_max_crew(self):
        s = self.ships["syreen"]
        self.assertEqual((s["crew"], s["max_crew"]), (12, 42))

    def test_flags(self):
        # SHIELD_DEFENSE (races.h) is set by the Utwig and the Yehat only.
        self.assertEqual(self.ships["utwig"]["flags"],
                         ["FIRES_FORE", "POINT_DEFENSE", "SHIELD_DEFENSE"])
        self.assertEqual(self.ships["yehat"]["flags"],
                         ["FIRES_FORE", "SHIELD_DEFENSE"])
        self.assertEqual(self.ships["ilwrath"]["flags"], ["FIRES_FORE"])
        self.assertEqual(self.ships["sis_ship"]["flags"], [])

    def test_graphics(self):
        g = self.ships["sis_ship"]["graphics"]
        self.assertEqual(g["ship"], [f"ship.flagship.graphics.flagship.{v}"
                                     for v in ("large", "medium", "small")])
        self.assertEqual(g["weapon"], [f"ship.flagship.graphics.blaster.{v}"
                                       for v in ("large", "medium", "small")])
        self.assertEqual(g["special"], [None] * 3)
        self.assertEqual((g["captain"], g["icons"], g["melee_icon"]),
                         ("ship.flagship.graphics.captain",
                          "ship.flagship.icons", None))
        g = self.ships["ilwrath"]["graphics"]
        self.assertEqual(g["ship"], [f"ship.ilwrath.graphics.avenger.{v}"
                                     for v in ("large", "medium", "small")])
        self.assertEqual(g["weapon"], [f"ship.ilwrath.graphics.fire.{v}"
                                       for v in ("large", "medium", "small")])
        self.assertEqual((g["captain"], g["icons"], g["melee_icon"]),
                         ("ship.ilwrath.graphics.captain",
                          "ship.ilwrath.icons", "ship.ilwrath.meleeicons"))
        # Each ship's sound bank and victory ditty (6c item 3), named
        # after the race, not the folder: the Earthling's, the Thraddash's;
        # the Sa-Matra has no ditty, the probe neither.
        self.assertEqual((self.ships["human"]["sounds"], self.ships["human"]["ditty"]),
                         ("ship.earthling.sounds", "ship.earthling.ditty"))
        self.assertEqual(self.ships["sis_ship"]["sounds"], "ship.flagship.sounds")
        self.assertEqual(self.ships["thradd"]["ditty"], "ship.thraddash.ditty")
        self.assertEqual((self.ships["lastbat"]["sounds"], self.ships["lastbat"]["ditty"]),
                         ("ship.samatra.sounds", None))
        self.assertEqual((self.ships["probe"]["sounds"], self.ships["probe"]["ditty"]), (None, None))
        # The Umgah's spritz has one size, which load_animation reuses.
        self.assertEqual(self.ships["umgah"]["graphics"]["weapon"],
                         ["ship.umgah.graphics.spritz", None, None])
        for s in self.ships.values():
            g = s["graphics"]
            for key in ("ship", "weapon", "special"):
                self.assertEqual(len(g[key]), 3, s["id"])
                # A big frame or nothing: load_animation needs the big one.
                if g[key][0] is None:
                    self.assertEqual(g[key], [None] * 3, s["id"])


class StateAndRules(unittest.TestCase):
    def test_game_state_bits_are_contiguous(self):
        d = load("game-state")
        bit = 0
        names = set()
        for s in d["states"]:
            self.assertEqual(s["start_bit"], bit, s["name"])
            self.assertNotIn(s["name"], names)
            names.add(s["name"])
            bit += s["bits"]
        self.assertEqual(bit, d["total_bits"])
        self.assertEqual(len(d["states"]), 447)
        for st in d["states"]:
            self.assertEqual(set(st) - {"comment"},
                             {"name", "bits", "start_bit"}, st["name"])

    def test_new_game(self):
        d = load("new-game")
        self.assertEqual(d["start_date"], {"year": 2155, "month": 2,
                                           "day": 17})
        f = d["flagship"]
        self.assertEqual((f["crew"], f["fuel"], f["landers"],
                          f["resource_units"]), (50, 1000, 1, 0))
        self.assertEqual(f["slots"]["module"]["15"], "GUN_WEAPON")
        empty = load("modules")["constants"]["EMPTY_SLOT"]
        self.assertEqual({k: v["value"] for k, v in
                          f["empty_slot_markers"].items()},
                         {"drive": empty, "jet": empty + 1,
                          "module": empty + 2})
        self.assertEqual([e["event"] for e in d["initial_events"]],
                         ["HYPERSPACE_ENCOUNTER_EVENT",
                          "ARILOU_ENTRANCE_EVENT",
                          "KOHR_AH_VICTORIOUS_EVENT", "SLYLANDRO_RAMP_UP"])
        arilou = d["initial_events"][1]
        self.assertEqual((arilou["kind"], arilou["month"], arilou["day"],
                          arilou["year"]), ("ABSOLUTE", 3, 17, 2155))
        self.assertEqual((d["prices"]["crew"], d["prices"]["fuel"]), (3, 20))
        events = {e["event"] for e in load("events")["events"]}
        for e in d["initial_events"]:
            self.assertIn(e["event"], events)

    def test_constants(self):
        c = {k: v["value"] for k, v in load("constants")["constants"].items()}
        self.assertEqual(c["HYPERSPACE_CLOCK_RATE"], 5)
        self.assertEqual(c["INTERPLANETARY_CLOCK_RATE"], 30)
        self.assertEqual(c["RUN_AWAY_FUEL_COST"], 500)
        self.assertEqual(c["ONE_SECOND"] // c["BATTLE_FRAME_RATE"], 24)
        for k, v in c.items():
            self.assertIsNotNone(v, k)

    def test_events(self):
        ev = load("events")["events"]
        self.assertEqual(len(ev), 18)
        self.assertEqual([e["id"] for e in ev], list(range(18)))


class Conversations(unittest.TestCase):
    def test_every_script_and_conversation(self):
        d = load("conversations")
        scripts = {s["script"]: s for s in d["scripts"]}
        self.assertEqual(len(scripts), 27)
        convs = {c["conversation"]: c for c in d["conversations"]}
        self.assertEqual(convs["COMMANDER_CONVERSATION"]["scripts"], ["comandr", "starbas"])
        self.assertEqual(convs["SPATHI_CONVERSATION"]["scripts"], ["spathi", "spahome"])
        # InitCommunication runs a drone's conversation as the Ur-Quan's.
        self.assertEqual(convs["URQUAN_DRONE_CONVERSATION"]["scripts"], ["urquan"])
        self.assertEqual(convs["URQUAN_DRONE_CONVERSATION"]["as"], "URQUAN_CONVERSATION")
        for c in d["conversations"]:
            for s in c["scripts"]:
                self.assertIn(s, scripts)
        for s in d["scripts"]:
            self.assertTrue(s["phrases"], s["script"])
            self.assertEqual(len(set(s["phrases"])), len(s["phrases"]), s["script"])
            self.assertTrue(s["description"]["phrases"].endswith(".dialogue"), s["script"])

    def test_devices(self):
        d = load("devices")["devices"]
        self.assertEqual(28, len(d))
        self.assertEqual(list(range(28)), [x["id"] for x in d])
        unlisted = [x["device"] for x in d if not x["listed"]]
        self.assertEqual(["DATA_PLATE_1_DEVICE", "DATA_PLATE_2_DEVICE", "DATA_PLATE_3_DEVICE",
                          "DESTRUCT_CODE_DEVICE"], unlisted)
        ultron = [x.get("value") for x in d if x.get("field") == "ULTRON_CONDITION"]
        self.assertEqual([1, 2, 3, 4], ultron)
        fields = {s["name"] for s in load("game-state")["states"]}
        for x in d:
            if x["listed"]:
                self.assertIn(x["field"], fields)

    def test_the_commanders_description(self):
        c = next(s for s in load("conversations")["scripts"] if s["script"] == "comandr")["description"]
        # comandr.c: the blink, YOYO_ANIM at ONE_SECOND / 15, restarting every ONE_SECOND * 8 (840 a second).
        self.assertEqual(c["ambient"][0], [1, 3, 4, 56, 0, 0, 6720, 0])
        self.assertEqual(c["talk"], [4, 6, 0, 84, 56, 98, 70, 0])
        self.assertEqual(c["frames"], "comm.commander.graphics")
        self.assertEqual(c["text_align"], 1)
        # init_commander_comm: the subtitles' place, and at a new game (no
        # radioactives yet) the low-power music.
        self.assertEqual((c["text_baseline"], c["text_width"]), ([164, 20], 143))
        self.assertEqual((c["alt_song"], c["song_flags"]), ("comm.commander.lowpower.music", 1))


@unittest.skipUnless(os.environ.get("UQM_SC2"),
                     "set UQM_SC2 to the UQM 0.8.0 sc2 directory")
class MatchesSource(unittest.TestCase):
    def test_extractor_reproduces_committed_data(self):
        with tempfile.TemporaryDirectory() as out:
            subprocess.run([sys.executable, "-I",
                            os.path.join(HERE, "extract_uqm.py"),
                            "--uqm", os.environ["UQM_SC2"], "--out", out],
                           check=True, capture_output=True)
            for name in FILES:
                with open(os.path.join(out, name + ".json")) as f:
                    fresh = json.load(f)
                self.assertEqual(fresh, load(name), name)

    def test_defines_must_be_integer_constants(self):
        sys.path.insert(0, HERE)
        import extract_uqm
        with tempfile.TemporaryDirectory() as build:
            uqm = extract_uqm.Uqm(os.environ["UQM_SC2"], build)
            self.assertEqual(uqm.eval_ints(["DISPLAY_TO_WORLD (30)"],
                                           ["uqm/units.h"], constant=True),
                             [120])
            # A string, a float and an address (of printf, which run_c's
            # <stdio.h> declares) all compile as ordinary values, so the
            # refusal is the constant check's, not a compile error of its own.
            for bad in ['"text"', "1.5", "&printf"]:
                self.assertEqual(len(uqm.eval_ints([bad], [])), 1, bad)
                with self.assertRaises(RuntimeError, msg=bad):
                    uqm.eval_ints([bad], [], constant=True)

    def test_initial_events_match_gameev(self):
        path = os.path.join(os.environ["UQM_SC2"], "src/uqm/gameev.c")
        with open(path) as f:
            text = f.read()
        body = text[text.index("AddInitialGameEvents (void)"):]
        body = body[:body.index("}")]
        calls = re.findall(r"AddEvent\s*\(([^;]*)\);", body)
        names = [c.split(",")[-1].strip() for c in calls]
        self.assertEqual(names, [e["event"] for e in
                                 load("new-game")["initial_events"]])


if __name__ == "__main__":
    unittest.main()
