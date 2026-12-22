/*
 * Attack on Crateris: what battle.c's melee build (-DRECORD_MELEE) and
 * battle_melee.c share (docs/plans/stage-6.md, 6d item 2).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 */

#include "uqm/battle.h"
#include "uqm/battlecontrols.h"
#include "uqm/supermelee/meleesetup.h"
#include "uqm/supermelee/pickmele.h"

/* battle_melee.c's: the ships' master list, made once; the picks of the
 * sides flown by keys, read from stdin; StartMelee on these fleets (a
 * side's, side 0 the bottom's), and what the picks and the game over were,
 * as JSON. */
void melee_init (void);
int melee_read_picks (void);
void melee_start (int fleets[NUM_SIDES][MELEE_FLEET_SIZE]);
void melee_report (void);

/* battle.c's: the frame a pick is made in. */
int melee_frame (void);
