/*
 * Attack on Crateris: record UQM's own hyperspace flight, frame by frame.
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * Built by tools/extract/golden_uqm.py against the UQM 0.8.0 source and
 * linked with UQM's real ship.c, sis_ship.c, velocity.c, trans.c, sqrt.c
 * and globdata.c. This file includes hyper.c so it can reset MoveSIS's
 * fuel counters the way LoadHyperspace does. Only drawing and status
 * calls are stubbed. The frame loop mirrors process.c: preprocess
 * (input, turning, thrust), move by velocity, then CalcView's scroll
 * towards the ship's place aligned to a whole pixel (PreProcessQueue's
 * Origin, DISPLAY_ALIGN), which calls MoveSIS and recentres the ship.
 *
 * Input on stdin, one scenario per line:
 *   name thrusters jets tanks fuel start_x start_y n  frames flags ...
 * tanks is the number of FUEL_TANK modules (slots 3 onwards).
 * flags: 1 left, 2 right, 4 thrust.
 * A step "-1 x y" (stage 6b item 1) is the star map used between frames,
 * the world paused: its Enter sets the autopilot to (x, y) (universe), its
 * closing clears an autopilot at the ship's own place (pstarmap.c), and
 * the hyperspace menu's closing clears SHIP_AT_MAX_SPEED
 * (sis_hyper_postprocess). A step "-2 x y" sets the autopilot's point to
 * (x, y) as it is, SHIP_AT_MAX_SPEED kept: no menu, no map (neither
 * UQM's map, whose menu unlocks the heading, nor the port's, which unlocks
 * it for a new destination, does this); it reaches sis_hyper_preprocess's
 * test of a point more than a quadrant off the locked heading, which an
 * autopilot set on the map never meets (its flight homes on the point and
 * arrives). Each frame records the autopilot too.
 * Output: one JSON object per scenario.
 */

#include "uqm/hyper.c"
#include "uqm/races.h"
#include "uqm/sis.h"
#include "uqm/units.h"
#include "uqm/velocity.h"
#include <stdio.h>
#include <string.h>

int ScreenWidth = 320, ScreenHeight = 240;
PRIMITIVE DisplayArray[MAX_DISPLAY_PRIMS];  /* read by OBJECT_CLOAKED */

FRAME SetAbsFrameIndex (FRAME f, COUNT i) { (void) i; return f; }
#include <stdlib.h>
void *HMalloc (size_t size) { return malloc (size); }
void *HCalloc (size_t size) { return calloc (1, size); }
void HFree (void *p) { free (p); }

/* Same fuel arithmetic as DeltaSISGauges_fuelDelta and
 * GetFuelTankCapacity (sis.c), without the drawing. */
static DWORD
fuel_capacity (void)
{
	DWORD capacity = FUEL_RESERVE;
	COUNT i;
	for (i = 0; i < NUM_MODULE_SLOTS; i++)
	{
		if (GLOBAL_SIS (ModuleSlots[i]) == FUEL_TANK)
			capacity += FUEL_TANK_CAPACITY;
		else if (GLOBAL_SIS (ModuleSlots[i]) == HIGHEFF_FUELSYS)
			capacity += HEFUEL_TANK_CAPACITY;
	}
	return capacity;
}

void
DeltaSISGauges (SIZE crew, SIZE fuel, int ru)
{
	(void) crew; (void) ru;
	if (fuel == 0)
		return;
	if (fuel < 0 && GLOBAL_SIS (FuelOnBoard) <= (DWORD) -fuel)
		GLOBAL_SIS (FuelOnBoard) = 0;
	else
	{
		GLOBAL_SIS (FuelOnBoard) += fuel;
		if (GLOBAL_SIS (FuelOnBoard) > fuel_capacity ())
			GLOBAL_SIS (FuelOnBoard) = fuel_capacity ();
	}
}

extern void ship_preprocess (ELEMENT *);
extern RACE_DESC *init_sis (void);

#define ORG_JUMP_X ((SIZE)DISPLAY_ALIGN(LOG_SPACE_WIDTH / 75))
#define ORG_JUMP_Y ((SIZE)DISPLAY_ALIGN(LOG_SPACE_HEIGHT / 75))

/* The star map used between frames (a "-1 x y" step): Enter on (x, y),
 * then the map's closing (pstarmap.c's StarMap: an autopilot at the
 * ship's own place cleared) and the hyperspace menu's
 * (sis_hyper_postprocess: SHIP_AT_MAX_SPEED cleared). */
static void
use_map (STARSHIP *ship, int x, int y)
{
	POINT universe;

	GLOBAL (autopilot.x) = x;
	GLOBAL (autopilot.y) = y;
	universe.x = LOGX_TO_UNIVERSE (GLOBAL_SIS (log_x));
	universe.y = LOGY_TO_UNIVERSE (GLOBAL_SIS (log_y));
	if (GLOBAL (autopilot.x) == universe.x
			&& GLOBAL (autopilot.y) == universe.y)
		GLOBAL (autopilot.x) = GLOBAL (autopilot.y) = ~0;
	ship->cur_status_flags &= ~SHIP_AT_MAX_SPEED;
}

static void
run (const char *name, int thrusters, int jets, int tanks, long fuel,
		int sx, int sy,
		int nsteps, const int *frames, const int *flags, const int *ys)
{
	static RACE_DESC rd;
	STARSHIP ship;
	ELEMENT el;
	int i, step, first = 1;

	memset (&GlobData, 0, sizeof GlobData);
	GLOBAL (DisplayArray) = DisplayArray;  /* as InitGlobData does */
	GLOBAL (CurrentActivity) = IN_HYPERSPACE;
	GLOBAL (autopilot.x) = ~0;
	GLOBAL (autopilot.y) = ~0;
	for (i = 0; i < NUM_DRIVE_SLOTS; ++i)
		GLOBAL_SIS (DriveSlots[i]) = i < thrusters ? FUSION_THRUSTER
				: EMPTY_SLOT + 0;
	for (i = 0; i < NUM_JET_SLOTS; ++i)
		GLOBAL_SIS (JetSlots[i]) = i < jets ? TURNING_JETS : EMPTY_SLOT + 1;
	for (i = 0; i < NUM_MODULE_SLOTS; ++i)
		GLOBAL_SIS (ModuleSlots[i]) = EMPTY_SLOT + 2;
	GLOBAL_SIS (ModuleSlots[2]) = CREW_POD;
	for (i = 0; i < tanks; ++i)
		GLOBAL_SIS (ModuleSlots[3 + i]) = FUEL_TANK;
	GLOBAL_SIS (CrewEnlisted) = 50;
	GLOBAL_SIS (FuelOnBoard) = fuel;
	GLOBAL_SIS (log_x) = UNIVERSE_TO_LOGX (sx);
	GLOBAL_SIS (log_y) = UNIVERSE_TO_LOGY (sy);

	/* LoadHyperspace */
	hyper_dx = hyper_dy = hyper_extra = 0;
	fuel_ticks = 1;

	rd = *init_sis ();
	rd.ship_info.energy_level = rd.ship_info.max_energy;

	memset (&ship, 0, sizeof ship);
	ship.RaceDescPtr = &rd;
	memset (&el, 0, sizeof el);
	el.state_flags = PLAYER_SHIP;
	el.pParent = &ship;
	el.next.location.x = LOG_SPACE_WIDTH >> 1;
	el.next.location.y = LOG_SPACE_HEIGHT >> 1;

	printf ("{\"name\": \"%s\", \"thrusters\": %d, \"jets\": %d, "
			"\"tanks\": %d, \"fuel\": %ld, \"start_x\": %d, "
			"\"start_y\": %d, "
			"\"ship\": {\"max_thrust\": %d, \"thrust_increment\": %d, "
			"\"thrust_wait\": %d, \"turn_wait\": %d}, \"input\": [",
			name, thrusters, jets, tanks, fuel, sx, sy,
			rd.characteristics.max_thrust,
			rd.characteristics.thrust_increment,
			rd.characteristics.thrust_wait, rd.characteristics.turn_wait);
	for (step = 0; step < nsteps; ++step)
		if (frames[step] < 0)
			printf ("%s[%d, %d, %d]", step ? ", " : "", frames[step], flags[step],
					ys[step]);
		else
			printf ("%s[%d, %d]", step ? ", " : "", frames[step], flags[step]);
	printf ("], \"frames\": [");

	for (step = 0; step < nsteps; ++step)
	{
		if (frames[step] == -1)
			use_map (&ship, flags[step], ys[step]);
		else if (frames[step] == -2)
		{
			GLOBAL (autopilot.x) = flags[step];
			GLOBAL (autopilot.y) = ys[step];
		}
		for (i = 0; i < frames[step]; ++i)
		{
			SIZE dx, dy, vdx, vdy;

			ship.ship_input_state = flags[step];
			ship_preprocess (&el);

			GetNextVelocityComponents (&el.velocity, &dx, &dy, 1);
			el.next.location.x += dx;
			el.next.location.y += dy;

			/* PreProcessQueue's Origin: the ship's place, aligned to
			 * a whole pixel */
			vdx = (COORD)(LOG_SPACE_WIDTH >> 1)
					- DISPLAY_ALIGN (el.next.location.x);
			vdy = (COORD)(LOG_SPACE_HEIGHT >> 1)
					- DISPLAY_ALIGN (el.next.location.y);
			vdx = WRAP_DELTA_X (vdx);
			vdy = WRAP_DELTA_Y (vdy);
			if (vdx > ORG_JUMP_X) vdx = ORG_JUMP_X;
			else if (vdx < -ORG_JUMP_X) vdx = -ORG_JUMP_X;
			if (vdy > ORG_JUMP_Y) vdy = ORG_JUMP_Y;
			else if (vdy < -ORG_JUMP_Y) vdy = -ORG_JUMP_Y;
			if (vdx || vdy)
				MoveSIS (&vdx, &vdy);
			el.next.location.x += vdx;
			el.next.location.y += vdy;

			GetCurrentVelocityComponents (&el.velocity, &dx, &dy);
			printf ("%s[%d, %d, %d, %ld, %ld, %lu, %d, %d, %d, %d, %d]",
					first ? "" : ", ", ship.ShipFacing, dx, dy,
					(long) GLOBAL_SIS (log_x), (long) GLOBAL_SIS (log_y),
					(unsigned long) GLOBAL_SIS (FuelOnBoard),
					ship.cur_status_flags & (LEFT | RIGHT | THRUST
					| SHIP_AT_MAX_SPEED | SHIP_BEYOND_MAX_SPEED),
					el.turn_wait, el.thrust_wait,
					GLOBAL (autopilot.x), GLOBAL (autopilot.y));
			first = 0;
		}
	}
	printf ("]}\n");
}

int
main (void)
{
	char name[64];
	int thrusters, jets, tanks, sx, sy, n, i;
	long fuel;
	int frames[64], flags[64], ys[64];

	while (scanf ("%63s %d %d %d %ld %d %d %d", name, &thrusters, &jets,
			&tanks, &fuel, &sx, &sy, &n) == 8)
	{
		if (n > 64)
			return 1;
		for (i = 0; i < n; ++i)
		{
			if (scanf ("%d %d", &frames[i], &flags[i]) != 2)
				return 1;
			ys[i] = 0;
			if (frames[i] < 0 && scanf ("%d", &ys[i]) != 1)
				return 1;
		}
		run (name, thrusters, jets, tanks, fuel, sx, sy, n, frames, flags, ys);
	}
	return 0;
}
