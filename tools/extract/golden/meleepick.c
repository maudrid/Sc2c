/*
 * Attack on Crateris: record UQM's Super Melee picks and game over driven
 * by keys (pickmele.c: each side's cursor, its flash, the sounds, the boxes
 * drawn), for the C# port (docs/plans/stage-6.md, 6d item 5).
 *
 * Copyright (C) 2026 Attack on Crateris contributors.
 *
 * This program is free software; you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation; either version 2 of the License, or
 * (at your option) any later version.
 *
 * UQM's pickmele.c is included whole, with UQM's real flash.c, confirm.c
 * ("Really Quit?"), gameinp.c (the keys' repeat, F10), util.c and
 * libs/graphics/widgets.c (DrawShadowedBox) linked. The ships, the strings,
 * the clock, the keys and the drawing are golden/meleemenu.c's (built with
 * MELEE_PICK, RECORD_DRAW), with UQM's own StartMelee.
 *
 * pickmele.c is built with NETPLAY, for the side a player elsewhere picks
 * for (selectShipNetwork, updateMeleeSelection, the slow flash), over a
 * network of this program's: always connected, a pick heard when
 * pickmele.c's netInput asks. The rest of UQM is built without, so the
 * top side goes first (battle.c's GetPlayerOrder with no network side).
 *
 * This program's own: Battle, which goes as battle.c's does as far as the
 * picks see it: InitShips' clip rectangle and cleared screen, the first
 * picks, then the battle's turns through DoInput (a frame, 1/24 s, each),
 * with ships dying as the steps say; a side's next pick while both have
 * ships, else the end; given up (CHECK_ABORT), back to the setup screen
 * with no game over. And TFB_Random: a counter's.
 *
 * The clock moves by UQM's own sleeps (a pick's turn sleeps 1/120 s before
 * it looks at the keys, "Really Quit?"'s 1/30 s after) and by what the steps
 * say besides.
 *
 * Usage: meleepick DIR STRINGS FRAMES < STEPS
 *   DIR, STRINGS and FRAMES as golden/meleemenu.c's. STEPS: a line for each
 *   player, 0 (the bottom side) first: "CONTROL NAME SHIPS", its
 *   PlayerControl, its team's name in hex and its 14 ships, comma-separated
 *   (255 none). Then a line a turn: "DT EVENTS", DT the ticks more than the
 *   last turn slept ("-": none, but 14 after a turn that slept none, the
 *   game over's); EVENTS space-separated:
 *   +MASK, -MASK, =MASK the menu keys as golden/meleemenu.c's; b+P:MASK,
 *   b-P:MASK, b=P:MASK player P's battle keys (BATTLE_INPUT_STATE's bits);
 *   x F10 pressed and let go; k:P:SLOT player P's ship in SLOT dies in this
 *   turn of the battle (or the next; one a turn); n:P:SLOT the pick of player P, elsewhere (65535 for
 *   a random one). The steps may run out before the melee is over.
 *
 * Output: a JSON line for each turn (written as the next is asked for), and
 * one before the fade in, where no turn is asked for: {"turn": whether it
 * took a step; "t": the time it began; "state": "fade", "pick", "battle", "over" or
 * "confirm" ("Really Quit?" up), as the turn left it, and at the end
 * "setup" (back to the setup screen) or "quit" (the melee left);
 * "sides": null, or while a pick lasts and in the turn that ends it each
 * player's [row, col, done, slot] (slot -1 until done; null for a player
 * not picking); "sounds"; "slept": the ticks its sleeps took; "draw": as golden/meleemenu.c's, and ["box", P, x, y, CLIP, CALLS]
 * DrawPickMeleeFrame's stamp, CALLS all that was drawn into that side's box
 * so far; ["flash", x, y, w, h, FACTOR, CLIP] a flash's rectangle drawn at
 * FACTOR (DrawMode.factor, additive on black) of what "save" kept; "kept"
 * pictures are put back by "restore"}.
 */

#define MELEESETUP_INTERNAL
#include "supermelee/meleesetup.h"
#define PICKMELE_INTERNAL
#define NETPLAY 1
#include "supermelee/pickmele.h"
#undef NETPLAY

#include "meleemenu.c"

#undef GetPlayerOrder
#define GetPlayerOrder(i) (1 - (i))

/* ------------------------------------------------------------ a network of this program's */

typedef struct { struct getmelee_struct *getMeleeState; } BattleStateData;
#define NetConnection void
static void *netConnections[NUM_PLAYERS];
static BattleStateData net_state;
static int remote_side = -1, remote_ship;   /* a pick on its way */

#define NetConnection_getStateData(conn) ((void) (conn), &net_state)
#define NetConnection_isConnected(conn) 1
#define negotiateReadyConnections(notify, state) 1
#define setStateConnections(state) ((void) 0)
#define Netplay_Notify_shipSelected(conn, index) ((void) 0)
#define allConnected() 1
#define flushPacketQueues() ((void) 0)
static void netInput (void);

#define UQM_SUPERMELEE_NETPLAY_NETMELEE_H_
#define UQM_SUPERMELEE_NETPLAY_NETMISC_H_
#define UQM_SUPERMELEE_NETPLAY_NOTIFY_H_
#define NETPLAY 1
#include "supermelee/pickmele.c"
#undef NETPLAY

/* As a SelectShip packet comes in. */
static void
netInput (void)
{
	if (remote_side < 0)
		return;
	if (!updateMeleeSelection (net_state.getMeleeState, remote_side, remote_ship))
	{
		fprintf (stderr, "a pick from elsewhere refused at %lu\n", (unsigned long) now);
		exit (3);
	}
	remote_side = -1;
}

/* ------------------------------------------------------------ the rest pickmele.c and Battle call */

BYTE battle_counter[NUM_SIDES];
QUEUE race_q[NUM_PLAYERS];
InputContext *PlayerInput[NUM_PLAYERS];

static BattleInputHandlers by_keys = { 0, (SelectShipFunction) selectShipHuman },
		by_computer = { 0, (SelectShipFunction) selectShipComputer },
		by_network = { 0, (SelectShipFunction) selectShipNetwork };

bool
SetPlayerInputAll (void)
{
	int i;
	for (i = 0; i < NUM_PLAYERS; ++i)
	{
		PlayerInput[i] = calloc (1, sizeof (InputContext));
		PlayerInput[i]->playerNr = i;
		PlayerInput[i]->handlers = PlayerControl[i] & NETWORK_CONTROL ? &by_network
				: PlayerControl[i] & COMPUTER_CONTROL ? &by_computer : &by_keys;
		netConnections[i] = PlayerControl[i] & NETWORK_CONTROL ? &net_state : 0;
		PlayerControls[i] = CONTROL_TEMPLATE_KB_1 + i;
	}
	return true;
}

DWORD
TFB_Random (void)
{
	static DWORD n;
	n = n * 1103515245 + 12345;
	return n >> 8;
}

DrawMode SetContextDrawMode (DrawMode m) { DrawMode old = cur->mode; cur->mode = m; return old; }
FRAME SetContextFontEffect (FRAME f) { (void) f; return 0; }
CONTEXT CreateContextAux (void) { return calloc (1, sizeof (struct context_desc)); }
void SetSystemRect (const RECT *r) { (void) r; }
void ClearSystemRect (void) {}
void PauseFlash (void) {}
void ContinueFlash (void) {}
COUNT PlayingTrack (void) { return 0; }
void Async_process (void) {}

/* ------------------------------------------------------------ the drawing into other pictures */

/* BuildPickMeleeFrame's has two frames, flash.c's one. */
static const char *made_name (int frames) { return frames == 2 ? "box" : "flash"; }

static struct calls boxes[NUM_SIDES];   /* what each side's box has drawn into it */

static struct calls *
drawn_to (void)
{
	if (cur == &offscreen_ctx && cur->to && !strcmp (picture_of (cur->to)->name, "box"))
		return &boxes[GetFrameIndex (cur->to)];
	return &drawn;
}

static struct picture *
to_flash (void)
{
	return cur->to && !strcmp (picture_of (cur->to)->name, "flash") ? picture_of (cur->to) : 0;
}

static int
stamp_of_the_picks (const STAMP *s, const struct picture *p, POINT at)
{
	struct picture *flash = to_flash ();
	int side = GetFrameIndex (s->frame);
	if (flash)   /* flash.c's Flash_makeFrame: what it kept, at some strength */
	{
		if (strcmp (p->name, "saved") || at.x || at.y || cur->mode.kind != DRAW_ADDITIVE)
			exit (3);
		flash->factor = cur->mode.factor;
	}
	else if (!strcmp (p->name, "flash"))
		draw_emit ("[\"flash\", %d, %d, %d, %d, %d, %s]", at.x, at.y, p->w, p->h, p->factor, clip4 ());
	else if (!strcmp (p->name, "box"))
		draw_emit ("[\"box\", %d, %d, %d, %s, [%.*s]]", side, at.x, at.y, clip4 (), (int) boxes[side].len, boxes[side].s);
	else
		return 0;
	return 1;
}

/* ------------------------------------------------------------ the steps */

struct step { int dt; char *events; };
static struct step steps[MAX_STEPS];
static int num_steps, next_step;

static const char *state;   /* where DoInput or the game over is */
static int confirming;      /* "Really Quit?" is up over it */
static GETMELEE_STATE *picking, last_pick;
static int pick_ended, turn_taken, slept;
static int at_once;         /* the next turn follows without a sleep */
static TimeCount began;     /* the turn */
static int dying[NUM_PLAYERS];   /* the ships dying in this turn of the battle: a slot and one */

static void
emit_sides (const GETMELEE_STATE *gms)
{
	int i;
	printf ("[");
	for (i = 0; i < NUM_PLAYERS; ++i)
	{
		int slot = -1;
		printf ("%s", i ? ", " : "");
		if (!gms->player[i].selecting)
		{
			printf ("null");
			continue;
		}
		if (gms->player[i].done && gms->player[i].hBattleShip)
			slot = LockStarShip (&race_q[i], gms->player[i].hBattleShip)->index;
		printf ("[%d, %d, %s, %d]", gms->player[i].row, gms->player[i].col, gms->player[i].done ? "true" : "false", slot);
	}
	printf ("]");
}

/* What has happened since the last: a turn, or what went before the first. */
static void
emit (const char *left)
{
	printf ("{\"turn\": %s, \"t\": %lu, \"state\": \"%s\", \"sides\": ", turn_taken ? "true" : "false", (unsigned long) began, left);
	if (picking)
		emit_sides (picking);
	else if (pick_ended)
		emit_sides (&last_pick);
	else
		printf ("null");
	printf (", \"sounds\": [%s], \"slept\": %d, \"draw\": [%.*s]}\n", sounds, slept, (int) drawn.len, drawn.len ? drawn.s : "");
	sounds[0] = '\0';
	drawn.len = 0;
	turn_taken = pick_ended = slept = 0;
	at_once = 1;
}

void
SleepThread (TimePeriod d)
{
	now += d;
	slept += d;
}

DWORD
FadeScreen (ScreenFadeType fade, SIZE time)
{
	(void) fade;
	return now + time;
}

/* The fades' (StartMelee's before the battle and after it, the first picks'). */
void
SleepThreadUntil (TimeCount t)
{
	if (state && !strcmp (state, "fade"))
	{
		slept = t - now;
		emit (state);
		state = "pick";
	}
	now = t;
	began = now;
}

static void
next_turn (void)
{
	char *tok;
	struct step *s;
	int side, mask, unpaced = !at_once && !slept && !strcmp (state, "over");
	if (turn_taken)
		emit (confirming ? "confirm" : state);
	at_once = 0;
	if (next_step == num_steps)
		exit (0);   /* a walk's end, wherever it is */
	s = &steps[next_step++];
	now += s->dt >= 0 ? s->dt : unpaced ? 14 : 0;
	began = now;
	slept = 0;
	turn_taken = 1;
	for (tok = strtok (s->events, " "); tok; tok = strtok (NULL, " "))
	{
		if (tok[0] == 'x')
			ImmediateInputState.menu[KEY_EXIT] = START_BIT;
		else if (tok[0] == 'b' && sscanf (tok + 2, "%d:%d", &side, &mask) == 2)
		{
			static const int key[] = { KEY_LEFT, KEY_RIGHT, KEY_UP, KEY_WEAPON, KEY_SPECIAL, KEY_ESCAPE, KEY_DOWN };
			int i;
			for (i = 0; i < 7; ++i)   /* as key_down and key_up */
			{
				volatile int *k = &ImmediateInputState.key[PlayerControls[side]][key[i]];
				if (!(mask & (1 << i)))
					continue;
				if (tok[1] != '-')
					*k = (*k + 1) | START_BIT;
				if (tok[1] != '+' && (*k & COUNT_MASK))
					*k = ((*k & COUNT_MASK) - 1) | (*k & START_BIT);
			}
		}
		else if (tok[0] == 'k' && sscanf (tok + 2, "%d:%d", &side, &mask) == 2)
			dying[side] = mask + 1;
		else if (tok[0] == 'n' && sscanf (tok + 2, "%d:%d", &side, &mask) == 2)
		{
			remote_side = side;
			remote_ship = mask;
		}
		else
		{
			mask = atoi (tok + 1);
			if (tok[0] == '+' || tok[0] == '=')
				key_down (mask);
			if (tok[0] == '-' || tok[0] == '=')
				key_up (mask);
		}
	}
}

void __real_UpdateInputState (void);
BOOLEAN __real_DoConfirmExit (void);

void
__wrap_UpdateInputState (void)
{
	next_turn ();
	__real_UpdateInputState ();
}

BOOLEAN
__wrap_DoConfirmExit (void)
{
	BOOLEAN yes;
	confirming = at_once = 1;
	yes = __real_DoConfirmExit ();
	confirming = 0;
	return yes;
}

/* gameinp.c's MenuKeysToSoundFlags, for the menu keys whose sounds the setup screen leaves set (arrows and select). */
static MENU_SOUND_FLAGS
sound_flags (void)
{
	const int *k = PulsedInputState.menu;
	return (k[KEY_MENU_UP] ? MENU_SOUND_UP : 0) | (k[KEY_MENU_DOWN] ? MENU_SOUND_DOWN : 0)
			| (k[KEY_MENU_LEFT] ? MENU_SOUND_LEFT : 0) | (k[KEY_MENU_RIGHT] ? MENU_SOUND_RIGHT : 0)
			| (k[KEY_MENU_SELECT] ? MENU_SOUND_SELECT : 0);
}

/* gameinp.c's DoInput, a turn a step. */
void
__wrap_DoInput (void *pInputState, BOOLEAN resetInput)
{
	const char *before = state;
	GETMELEE_STATE *gms = pInputState;
	if (gms->InputFunc == DoGetMelee)
	{
		state = "pick";
		picking = net_state.getMeleeState = gms;
	}
	if (resetInput)
		FlushInput ();
	do
	{
		MENU_SOUND_FLAGS f, s0, s1;
		UpdateInputState ();
		f = sound_flags ();
		GetMenuSounds (&s0, &s1);
		if (f & (s0 | s1))
			PlayMenuSound ((f & s1) ? MENU_SOUND_SUCCESS : MENU_SOUND_MOVE);
	} while ((*(BOOLEAN (**) (void *)) pInputState) (pInputState));
	if (resetInput)
		FlushInput ();
	if (picking == gms)
	{
		last_pick = *gms;
		picking = net_state.getMeleeState = 0;
		pick_ended = 1;
		state = "battle";
	}
	else
		state = before;
}

/* ------------------------------------------------------------ the battle, as far as the picks see it */

static BOOLEAN
battle_turn (BATTLE_STATE *bs)
{
	int i;
	HSTARSHIP ship;
	(void) bs;
	SetMenuSounds (MENU_SOUND_NONE, MENU_SOUND_NONE);
	if (GLOBAL (CurrentActivity) & CHECK_ABORT)   /* ProcessInput */
	{
		GLOBAL (CurrentActivity) &= ~IN_BATTLE;
		return FALSE;
	}
	for (i = 0; i < NUM_PLAYERS; ++i)
	{
		HSTARSHIP h, next;
		int died = 0;
		if (!dying[i])
			continue;
		for (h = GetHeadLink (&race_q[i]); h; h = next)
		{
			STARSHIP *s = LockStarShip (&race_q[i], h);
			next = _GetSuccLink (s);
			if (s->index == dying[i] - 1 && s->SpeciesID != NO_ID)
			{
				MeleeShipDeath (s);
				--battle_counter[i];
				died = 1;
			}
		}
		if (!died)
			dying[i] = 0;
		else
			break;
	}
	for (i = 0; i < NUM_PLAYERS; ++i)
		if (!battle_counter[i])   /* battle.c's end, or tactrans.c's */
			GLOBAL (CurrentActivity) &= ~IN_BATTLE;
	SetContext (SpaceContext);
	for (i = 0; i < NUM_PLAYERS && !dying[i]; ++i)
		;
	if (i < NUM_PLAYERS && (GLOBAL (CurrentActivity) & IN_BATTLE))
	{
		dying[i] = 0;
		/* The battle's part of this turn, then the pick, whose first turn is at once. */
		emit ("battle");
		if (!GetNextMeleeStarShip (i, &ship) || !ship)   /* none: given up in the turn a pick was heard */
			GLOBAL (CurrentActivity) |= CHECK_ABORT;   /* ship.c, new_ship */
	}
	if (!(GLOBAL (CurrentActivity) & IN_BATTLE))
		return FALSE;
	SleepThread (BATTLE_FRAME_RATE);
	return TRUE;
}

BOOLEAN
Battle (BattleFrameCallback *callback)
{
	HSTARSHIP ships[NUM_PLAYERS];
	BATTLE_STATE bs;
	RECT r = { { SAFE_X, SAFE_Y }, { SPACE_WIDTH, SPACE_HEIGHT } };
	(void) callback;
	/* init.c's InitShips. */
	SetContext (SpaceContext);
	SetContextClipRect (&r);
	SetContextBackGroundColor (BLACK_COLOR);
	SetContext (ScreenContext);
	SetContextBackGroundColor (BLACK_COLOR);
	ClearDrawable ();
	SetContext (SpaceContext);

	GLOBAL (CurrentActivity) |= IN_BATTLE;
	battle_counter[0] = CountLinks (&race_q[0]);
	battle_counter[1] = CountLinks (&race_q[1]);
	state = "fade";
	if (!GetInitialMeleeStarShips (ships))
		GLOBAL (CurrentActivity) |= CHECK_ABORT;
	else
	{
		state = "battle";
		bs.InputFunc = battle_turn;
		bs.frame_cb = 0;
		SleepThread (BATTLE_FRAME_RATE);
		DoInput (&bs, FALSE);
	}
	state = "setup";
	if (GLOBAL (CurrentActivity) & CHECK_ABORT)
		GLOBAL (CurrentActivity) &= ~CHECK_ABORT;
	else
	{
		emit ("battle");
		state = "over";
		MeleeGameOver ();
		state = GLOBAL (CurrentActivity) & CHECK_ABORT ? "quit" : "setup";
	}
	emit (state);
	return FALSE;
}

int
main (int argc, char *argv[])
{
	static char line[65536];
	MELEE_STATE ms;
	int i, slot;

	if (argc != 4)
		return 1;
	read_names (argv[2]);
	for (i = 0; i < GAMESTR_COUNT; ++i)
	{
		char name[16];
		snprintf (name, sizeof name, "{gs:%d}", i);
		SetAbsStringTableIndex (GameStrings, i)->data = strdup (name);
	}
	LoadMasterShipList (NULL);
	read_pictures (argv[3]);
	memset (&ms, 0, sizeof ms);
	ms.meleeSetup = MeleeSetup_new ();
	for (i = 0; i < NUM_PLAYERS; ++i)
	{
		char hex[256], name[128], ships[256], *s;
		int control;
		if (!fgets (line, sizeof line, stdin) || sscanf (line, "%d %255s %255s", &control, hex, ships) != 3)
			return 1;
		PlayerControl[i] = control;
		from_hex (name, hex);
		/* Team 0 is the top side's, player 1. */
		MeleeSetup_setTeamName (ms.meleeSetup, !i, name);
		for (slot = 0, s = strtok (ships, ","); slot < MELEE_FLEET_SIZE && s; ++slot, s = strtok (NULL, ","))
			MeleeSetup_setShip (ms.meleeSetup, !i, slot, (MeleeShip) atoi (s));
		InitQueue (&race_q[i], MELEE_FLEET_SIZE, sizeof (STARSHIP));
	}
	while (fgets (line, sizeof line, stdin))
	{
		int n = 0;
		line[strcspn (line, "\n")] = '\0';
		if (num_steps == MAX_STEPS)
			return 1;
		steps[num_steps].dt = -1;
		if (line[0] != '-')
			sscanf (line, "%d%n", &steps[num_steps].dt, &n);
		else
			n = 1;
		steps[num_steps++].events = strdup (line + n);
	}
	/* As the setup screen's turn that starts the battle leaves the menus. */
	GLOBAL (CurrentActivity) = SUPER_MELEE;
	SetMenuSounds (MENU_SOUND_ARROWS, MENU_SOUND_SELECT);
	SetDefaultMenuRepeatDelay ();
	BuildPickMeleeFrame ();
	drawn.len = 0;
	StartMelee (&ms);
	return 0;
}
