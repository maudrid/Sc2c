/*
 * Attack on Crateris: Super Melee's own code for battle.c's melee build
 * (-DRECORD_MELEE; docs/plans/stage-6.md, 6d item 2).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * UQM's pickmele.c, ship.c and melee.c are included whole: pickmele.c and
 * ship.c for GetPlayerOrder, melee.c for its StartMelee. battle.h makes
 * GetPlayerOrder the plain order in a build without the network melee, as
 * the recorders are; UQM 0.8.0 is built with it by default, and its
 * GetPlayerOrder (battle.c) then takes the top side (player 1) first when
 * neither side is the network's, which every melee of the port's is. So it
 * is set to that here, for both files that call it.
 *
 * The picks' DoInput (pickmele.c's) runs here until UQM's DoGetMelee has a
 * ship for every side picking. A side flown by keys moves UQM's cursor to
 * each slot it tries, or to the "?", and presses its weapon there
 * (PulsedInputToBattleInput, which selectShipHuman asks); the computer's
 * waits its half second on the clock, which goes on as DoGetMelee sleeps.
 */

#include "uqm/battle.h"
#undef GetPlayerOrder
#define GetPlayerOrder(i) (1 - (i))

#define DoInput pick_input
#include "uqm/supermelee/pickmele.c"
#undef DoInput
#include "uqm/ship.c"
#include "uqm/supermelee/melee.c"
#include "battle_melee.h"
#include <stdio.h>
#include <stdlib.h>

CONTEXT OffScreenContext;
CONTROLLER_INPUT_STATE PulsedInputState;
/* setup.c's: battle.c has set both sides' (PlayerInput). */
bool SetPlayerInputAll (void) { return TRUE; }

/* ---- The clock: only a sleep moves it ---- */

static TimeCount clock_now;
TimeCount GetTimeCounter (void) { return clock_now; }
void SleepThread (TimePeriod period) { clock_now += period; }

/* ---- The ships' master list, in MeleeShip's order ---- */

/* As LoadMasterShipList sorts it by the ships' names (melee-teams.json's
 * recorder runs it, and its "ships" are this). */
static const SPECIES_ID melee_species[NUM_MELEE_SHIPS] = {
	[MELEE_ANDROSYNTH] = ANDROSYNTH_ID, [MELEE_ARILOU] = ARILOU_ID,
	[MELEE_CHENJESU] = CHENJESU_ID, [MELEE_CHMMR] = CHMMR_ID,
	[MELEE_DRUUGE] = DRUUGE_ID, [MELEE_EARTHLING] = EARTHLING_ID,
	[MELEE_ILWRATH] = ILWRATH_ID, [MELEE_KOHR_AH] = KOHR_AH_ID,
	[MELEE_MELNORME] = MELNORME_ID, [MELEE_MMRNMHRM] = MMRNMHRM_ID,
	[MELEE_MYCON] = MYCON_ID, [MELEE_ORZ] = ORZ_ID,
	[MELEE_PKUNK] = PKUNK_ID, [MELEE_SHOFIXTI] = SHOFIXTI_ID,
	[MELEE_SLYLANDRO] = SLYLANDRO_ID, [MELEE_SPATHI] = SPATHI_ID,
	[MELEE_SUPOX] = SUPOX_ID, [MELEE_SYREEN] = SYREEN_ID,
	[MELEE_THRADDASH] = THRADDASH_ID, [MELEE_UMGAH] = UMGAH_ID,
	[MELEE_URQUAN] = UR_QUAN_ID, [MELEE_UTWIG] = UTWIG_ID,
	[MELEE_VUX] = VUX_ID, [MELEE_YEHAT] = YEHAT_ID,
	[MELEE_ZOQFOTPIK] = ZOQFOTPIK_ID,
};

void
melee_init (void)
{
	int i;
	InitQueue (&master_q, NUM_MELEE_SHIPS, sizeof (MASTER_SHIP_INFO));
	for (i = 0; i < NUM_MELEE_SHIPS; ++i)
	{
		HMASTERSHIP h = AllocLink (&master_q);
		MASTER_SHIP_INFO *m = LockMasterShip (&master_q, h);
		RACE_DESC *rd = load_ship (melee_species[i], FALSE);
		m->SpeciesID = melee_species[i];
		m->ShipInfo = rd->ship_info;
		m->Fleet = rd->fleet;
		free_ship (rd, FALSE, FALSE);
		PutQueue (&master_q, h);
	}
}

/* ---- The picks ---- */

#define MAX_PICKS 64
#define MAX_TRIES 16
#define RANDOM_SHIP (-1)
static int pick_tries[NUM_SIDES][MAX_PICKS][MAX_TRIES],
		pick_num_tries[NUM_SIDES][MAX_PICKS], num_picks[NUM_SIDES];
static int pick_at[NUM_SIDES];   /* each side's pick now, */
static int try_at[NUM_SIDES];    /* and its try */

/* The picks made. */
static struct
{
	int frame, random[NUM_SIDES], value[NUM_SIDES], picking[NUM_SIDES],
			tried[NUM_SIDES], tries[NUM_SIDES][MAX_TRIES], taken[NUM_SIDES];
	TimeCount ticks;
} picks[MAX_PICKS];
static int num_picks_made;
static GETMELEE_STATE *picking;

int
melee_read_picks (void)
{
	int side, i, k;
	for (side = 0; side < NUM_SIDES; ++side)
	{
		if (scanf ("%d", &num_picks[side]) != 1 || num_picks[side] < 0
				|| num_picks[side] > MAX_PICKS)
			return 0;
		for (i = 0; i < num_picks[side]; ++i)
		{
			if (scanf ("%d", &pick_num_tries[side][i]) != 1
					|| pick_num_tries[side][i] < 1
					|| pick_num_tries[side][i] > MAX_TRIES)
				return 0;
			for (k = 0; k < pick_num_tries[side][i]; ++k)
				if (scanf ("%d", &pick_tries[side][i][k]) != 1
						|| pick_tries[side][i][k] < RANDOM_SHIP
						|| pick_tries[side][i][k] >= MELEE_FLEET_SIZE)
					return 0;
		}
		pick_at[side] = try_at[side] = 0;
	}
	num_picks_made = 0;
	return 1;
}

/* gameinp.c's PulsedInputToBattleInput, asked by selectShipHuman: the
 * side's key to the slot it tries (the way there without a wrap), then its
 * weapon. A try refused leaves the side picking, and it goes on to its next. */
BATTLE_INPUT_STATE
PulsedInputToBattleInput (COUNT player)
{
	int n = num_picks_made, i = pick_at[player], t, row, col, r, c;

	if (i >= num_picks[player])
		t = RANDOM_SHIP;
	else if (try_at[player] < pick_num_tries[player][i])
		t = pick_tries[player][i][try_at[player]];
	else
	{
		fprintf (stderr, "frame %d: side %d's every try is refused\n",
				melee_frame (), (int) player);
		exit (1);
	}
	row = t == RANDOM_SHIP ? 0 : PickMelee_GetShipRow (t);
	col = t == RANDOM_SHIP ? NUM_PICKMELEE_COLUMNS : PickMelee_GetShipColumn (t);
	r = picking->player[player].row;
	c = picking->player[player].col;
	if (c != col)
		return c > col ? BATTLE_LEFT : BATTLE_RIGHT;
	if (r != row)
		return r > row ? BATTLE_THRUST : BATTLE_DOWN;
	picks[n].tries[player][picks[n].tried[player]++] = t;
	++try_at[player];
	return BATTLE_WEAPON;
}

/* pickmele.c's DoInput: UQM's DoGetMelee until every side has its ship. */
void
pick_input (void *pInputState, BOOLEAN resetInput)
{
	int side, n = num_picks_made;
	TimeCount began = clock_now;

	(void) resetInput;
	picking = pInputState;
	if (n == MAX_PICKS)
	{
		fprintf (stderr, "more than %d picks\n", MAX_PICKS);
		exit (1);
	}
	picks[n].frame = melee_frame ();
	for (side = 0; side < NUM_SIDES; ++side)
	{
		picks[n].random[side] = picking->player[side].randomIndex;
		picks[n].value[side] = GetRaceQueueValue (&race_q[side]);
		picks[n].picking[side] = picking->player[side].selecting;
		picks[n].tried[side] = 0;
	}
	while ((*picking->InputFunc) (picking))
		;
	for (side = 0; side < NUM_SIDES; ++side)
	{
		STARSHIP *s;
		if (!picks[n].picking[side])
			continue;
		s = LockStarShip (&race_q[side], picking->player[side].hBattleShip);
		picks[n].taken[side] = s->index;
		if (picks[n].tried[side] == 0)   /* the computer's */
			picks[n].tries[side][picks[n].tried[side]++] =
					picking->player[side].choice == (COUNT) ~0
					? RANDOM_SHIP : picking->player[side].choice;
		++pick_at[side];
		try_at[side] = 0;
	}
	picks[n].ticks = clock_now - began;
	++num_picks_made;
}

/* ---- The battle ---- */

/* The fleets as they're made, and at the game over. */
static struct
{
	int index, species, cost, captain;
} built[NUM_SIDES][MELEE_FLEET_SIZE];
static int num_built[NUM_SIDES];
static int over_value[NUM_SIDES], over_left[NUM_SIDES][MELEE_FLEET_SIZE],
		num_over_left[NUM_SIDES];
static BYTE planet_type;

/* cons_res.c's load_gravity_well (linked with --wrap), called once the fleets are made (StartMelee): they and
 * the planet's type noted. */
extern void __real_load_gravity_well (BYTE selector);
void
__wrap_load_gravity_well (BYTE selector)
{
	int side;
	for (side = 0; side < NUM_SIDES; ++side)
	{
		HSTARSHIP h, next;
		num_built[side] = 0;
		for (h = GetHeadLink (&race_q[side]); h; h = next)
		{
			STARSHIP *s = LockStarShip (&race_q[side], h);
			int n = num_built[side]++;
			next = _GetSuccLink (s);
			built[side][n].index = s->index;
			built[side][n].species = s->SpeciesID;
			built[side][n].cost = s->ship_cost;
			built[side][n].captain = s->captains_name_index;
		}
	}
	planet_type = selector;
	__real_load_gravity_well (selector);
}

/* MeleeGameOver's wait for a key: what it shows noted, and the key given. */
void
UpdateInputState (void)
{
	int side;
	for (side = 0; side < NUM_SIDES; ++side)
	{
		HSTARSHIP h, next;
		over_value[side] = GetRaceQueueValue (&race_q[side]);
		num_over_left[side] = 0;
		for (h = GetHeadLink (&race_q[side]); h; h = next)
		{
			STARSHIP *s = LockStarShip (&race_q[side], h);
			next = _GetSuccLink (s);
			if (s->SpeciesID != NO_ID)
				over_left[side][num_over_left[side]++] = s->index;
		}
	}
	PulsedInputState.menu[KEY_MENU_SELECT] = 1;
}

void
melee_start (int fleets[NUM_SIDES][MELEE_FLEET_SIZE])
{
	MELEE_STATE state;
	int side, slot;

	memset (&state, 0, sizeof state);
	state.meleeSetup = MeleeSetup_new ();
	/* Team 0 is the top side's, player 1 (FillPickMeleeFrame's !sideI). */
	for (side = 0; side < NUM_SIDES; ++side)
		for (slot = 0; slot < MELEE_FLEET_SIZE; ++slot)
			MeleeSetup_setShip (state.meleeSetup, !side, slot,
					(MeleeShip) fleets[side][slot]);
	PulsedInputState.menu[KEY_MENU_SELECT] = 0;
	clock_now = 0;
	StartMelee (&state);
	MeleeSetup_delete (state.meleeSetup);
}

void
melee_report (void)
{
	int side, i, k;
	printf ("\"planet\": %d, \"fleets\": [", planet_type);
	for (side = 0; side < NUM_SIDES; ++side)
	{
		printf ("%s[", side ? ", " : "");
		for (i = 0; i < num_built[side]; ++i)
			printf ("%s[%d, %d, %d, %d]", i ? ", " : "", built[side][i].index,
					built[side][i].species, built[side][i].cost,
					built[side][i].captain);
		printf ("]");
	}
	printf ("], \"picks\": [");
	for (i = 0; i < num_picks_made; ++i)
	{
		int any = 0;
		printf ("%s[%d, [%d, %d], [%d, %d], %u, [", i ? ", " : "",
				picks[i].frame, picks[i].random[0], picks[i].random[1],
				picks[i].value[0], picks[i].value[1], (unsigned) picks[i].ticks);
		for (side = 0; side < NUM_SIDES; ++side)
		{
			if (!picks[i].picking[side])
				continue;
			printf ("%s[%d, [", any++ ? ", " : "", side);
			for (k = 0; k < picks[i].tried[side]; ++k)
				printf ("%s%d", k ? ", " : "", picks[i].tries[side][k]);
			printf ("], %d]", picks[i].taken[side]);
		}
		printf ("]]");
	}
	printf ("], \"over\": [");
	for (side = 0; side < NUM_SIDES; ++side)
	{
		printf ("%s[%d, [", side ? ", " : "", over_value[side]);
		for (i = 0; i < num_over_left[side]; ++i)
			printf ("%s%d", i ? ", " : "", over_left[side][i]);
		printf ("]]");
	}
	printf ("]");
}
